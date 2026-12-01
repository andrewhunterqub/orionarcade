using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Hotel.Sim
{
    public enum HState { InRoom, Walking, Breakfast, CheckingOut, Arriving, CheckingIn, Waiting, Out, Gone }

    /// A guest on the move (series task H3): the stay they belong to, and what they're doing now.
    public sealed class Mover
    {
        public Stay stay;
        public HState state, after;
        public float x, y, timer, wait;
        public List<Cell> path; public int pathAt;
        public bool leaving, arriving, ate;
        public int table = -1;
    }

    public sealed class Hand
    {
        public StaffMember m;
        public float x, y, tx, ty;
        public int room = -1; public float left;
        public string doing = "";
    }

    /// A day at the hotel (series tasks H3-H5), 06:00 to 23:00: breakfast, check-outs, housekeeping, check-ins.
    public sealed class HotelDay
    {
        public const float Speed = 1.3f;
        readonly HotelGame _g; readonly HotelState _s; readonly Rng _r;
        public float Minute = HotelContent.DayStart;
        public readonly List<Mover> Movers = new List<Mover>();
        public readonly List<Hand> Staff = new List<Hand>();
        public readonly HotelRecord Rec;
        readonly List<Stay> _arrivals = new List<Stay>();          // tonight's bookings, not yet arrived
        readonly List<Mover> _deskQueue = new List<Mover>();
        Mover _atDesk; float _deskLeft;
        PlacedItem _desk; Cell _deskSpot;
        readonly Dictionary<string, int> _complaints = new Dictionary<string, int>();
        float _satSum; int _satN;
        bool _cook;
        public bool Closed => Minute >= HotelContent.DayEnd && _arrivals.Count == 0 && Movers.TrueForAll(m => m.state == HState.InRoom || m.state == HState.Gone);

        public HotelDay(HotelGame g, Rng r)
        {
            _g = g; _s = g.S; _r = r;
            Rec = new HotelRecord { day = _s.day, weather = _s.weather };
            _desk = _s.items.Find(i => i.id == "desk");
            if (_desk != null) { var sp = Layout.ServicePoints(_desk).FindAll(c => _g.L.InBounds(c) && _g.L.Walkable(c)); if (sp.Count > 0) _deskSpot = sp[sp.Count / 2]; }
            foreach (var m in _s.staff)
            {
                if (m.OffOn(_s.DayOfWeek)) continue;
                var h = new Hand { m = m }; Home(h, Staff.Count); h.x = h.tx; h.y = h.ty; Staff.Add(h);
                if (m.role == Roles.Cook) _cook = true;
            }
            foreach (var st in _s.stays) { var mv = new Mover { stay = st, state = HState.InRoom }; Door(st.room, out mv.x, out mv.y); Movers.Add(mv); }
            Rec.rooms = Rooms().Count;
        }

        public List<PlacedItem> Rooms() => _s.items.FindAll(i => HotelContent.KindOf(i.id) != null);

        void Home(Hand h, int i)
        {
            if (h.m.role == Roles.Reception && _desk != null) { var f = Layout.Facing(_desk.rot); h.tx = _desk.x + 1 - f.x; h.ty = _desk.y - f.y; return; }
            if (h.m.role == Roles.Cook) { var t = _s.items.Find(x => x.id == "breakfast"); if (t != null) { h.tx = t.x - 0.8f; h.ty = t.y + 0.5f; return; } }
            h.tx = (_desk?.x ?? 2) + 3 + i * 0.8f; h.ty = (_desk?.y ?? 2) + 0.5f;
        }

        bool Door(int roomUid, out float x, out float y)
        {
            x = _g.L.Door.x; y = _g.L.Door.y;
            var it = _s.Item(roomUid);
            if (it == null) return false;
            var app = _g.L.Approaches(it);
            if (app.Count == 0) return false;
            var c = app[app.Count / 2]; x = c.x; y = c.y; return true;
        }

        public bool CanOpen(out string why)
        {
            why = null;
            if (_desk == null) { why = "You need a reception desk."; return false; }
            if (Rooms().Count == 0) { why = "You need some rooms."; return false; }
            if (!Staff.Exists(h => h.m.role == Roles.Reception)) { why = "Nobody's on reception. Hire a receptionist on the Staff tab."; return false; }
            return true;
        }

        // =====================================================================================
        //  Bookings: in the morning, tonight's arrivals for the rooms that will be free
        // =====================================================================================

        public void TakeBookings()
        {
            var free = new List<PlacedItem>();
            foreach (var it in Rooms()) if (!_s.stays.Exists(st => st.room == it.uid && st.nightsLeft > 0)) free.Add(it);
            bool summer = _s.Season == 3;
            float rating = _s.reviewCount < 5 ? 1f : 0.6f + _s.rating / 8f;
            for (int c = 0; c < HotelContent.Crowds.Count; c++)
            {
                var d = HotelContent.Crowds[c];
                float want = 6f * d.Share * (0.4f + 2.2f * _s.awareness[c]) * rating * d.Days[_s.DayOfWeek] * (summer ? d.Summer : 1f) * _g.DemandToday;
                int n = (int)Math.Floor(want + _r.NextF());
                for (int k = 0; k < n; k++)
                {
                    // Their favourite kind of room that's free and they'll pay for.
                    PlacedItem pick = null; float best = 0;
                    foreach (var it in free)
                    {
                        var kind = HotelContent.KindOf(it.id).Value;
                        if (HotelContent.Sleeps[(int)kind] < d.Party && kind != RoomKind.Suite) continue;
                        float rate = _s.rates[(int)kind];
                        float value = d.RoomWants[(int)kind] * (float)Math.Pow(Math.Max(0.2f, d.Budget / Math.Max(20f, rate)), 1f + 2f * d.PriceSense);
                        if (rate > d.Budget * 1.6f) value = 0;
                        if (value > best) { best = value; pick = it; }
                    }
                    if (pick == null || _r.NextF() > Math.Min(1f, best)) { Rec.turnedAway++; continue; }
                    free.Remove(pick);
                    var kd = HotelContent.KindOf(pick.id).Value;
                    var st = new Stay { id = _s.nextStay++, room = pick.uid, crowd = c, party = d.Party, nights = _r.Range(d.NightsMin, d.NightsMax + 1), rate = _s.rates[(int)kd], breakfast = _r.Chance(d.Breakfast),
                        name = HotelContent.FirstNames[_r.Range(0, HotelContent.FirstNames.Length)] + " " + HotelContent.LastInitials[_r.Range(0, HotelContent.LastInitials.Length)] + "." };
                    st.nightsLeft = st.nights;
                    if (st.rate > d.Budget) st.sat -= Math.Min(20, (st.rate / d.Budget - 1f) * 40f * d.PriceSense);
                    _arrivals.Add(st);
                }
            }
            _arrivals.Sort((a, b) => _r.NextF() < 0.5f ? -1 : 1);
        }

        public int Booked => _arrivals.Count;

        // =====================================================================================

        public void Tick(float dt)
        {
            Minute += dt;
            // Late at night, anyone still waiting gets their room, ready or not.
            if (Minute >= HotelContent.DayEnd) foreach (var m in Movers) if (m.state == HState.Waiting) { _s.Room(m.stay.room).dirty = false; m.stay.sat -= 15; Complain("rooms not ready"); ToRoom(m); }
            Breakfast();
            CheckOuts();
            Housekeeping(dt);
            CheckIns();
            Desk(dt);
            foreach (var m in Movers) Step(m, dt);
            Movers.RemoveAll(m => m.state == HState.Gone);
            foreach (var h in Staff) Move(ref h.x, ref h.y, h.tx, h.ty, dt * 2.5f);
        }

        void Breakfast()
        {
            if (!_s.breakfast || !_cook || Minute < 7 * 60 || Minute > 10 * 60) return;
            var tables = _s.items.FindAll(i => i.id == "breakfast");
            if (tables.Count == 0) return;
            foreach (var m in Movers)
            {
                if (m.state != HState.InRoom || m.ate || !m.stay.breakfast || m.arriving) continue;
                if (_r.NextF() > 0.02f) continue; // they come down over the three hours
                int seated = Movers.FindAll(o => o.state == HState.Breakfast || (o.state == HState.Walking && o.after == HState.Breakfast)).Count;
                if (seated >= tables.Count * 2) continue;
                m.ate = true;
                var t = tables[_r.Range(0, tables.Count)]; m.table = t.uid;
                var app = _g.L.Approaches(t);
                WalkTo(m, app.Count > 0 ? app[_r.Range(0, app.Count)] : _g.L.Door, HState.Breakfast);
                m.timer = 25;
            }
        }

        void CheckOuts()
        {
            if (Minute < 8 * 60) return;
            foreach (var m in Movers)
            {
                if (m.state != HState.InRoom || m.leaving || m.stay.nightsLeft > 0) continue;
                // Out by eleven: they drift down between 8 and 11, breakfast first if they're having it.
                if (m.stay.breakfast && !m.ate && _cook && _s.breakfast && Minute < 9.5f * 60) continue;
                if (Minute < HotelContent.CheckOut && _r.NextF() > 0.03f) continue;
                m.leaving = true;
                _deskQueue.Add(m);
                WalkTo(m, DeskSpot(_deskQueue.Count - 1), HState.CheckingOut);
            }
        }

        Cell DeskSpot(int i) { var c = _deskSpot; return new Cell(c.x, Math.Max(0, c.y - Math.Min(i, 3))); }

        void CheckIns()
        {
            if (Minute < HotelContent.CheckIn) return;
            // Arrivals spread over the afternoon and evening.
            float share = Math.Min(1f, (Minute - HotelContent.CheckIn) / (21f * 60 - HotelContent.CheckIn));
            int due = (int)Math.Ceiling(share * (_arrivals.Count + Rec.arrivals)) - Rec.arrivals;
            for (int i = 0; i < due && _arrivals.Count > 0; i++)
            {
                var st = _arrivals[0]; _arrivals.RemoveAt(0);
                Rec.arrivals++;
                var m = new Mover { stay = st, arriving = true, x = _g.L.Outside.x, y = -1.5f };
                Movers.Add(m);
                _deskQueue.Add(m);
                WalkTo(m, DeskSpot(_deskQueue.Count - 1), HState.CheckingIn);
            }
        }

        void Desk(float dt)
        {
            foreach (var m in _deskQueue) m.wait += dt;
            if (_atDesk == null)
            {
                var next = _deskQueue.Find(m => m.state == HState.CheckingIn || m.state == HState.CheckingOut);
                if (next == null) return;
                var rec = Staff.Find(h => h.m.role == Roles.Reception);
                if (rec == null) return;
                _atDesk = next;
                _deskLeft = (next.state == HState.CheckingIn ? 3f : 2f) * (1.3f - rec.m.skill / 40f);
                return;
            }
            _deskLeft -= dt;
            if (_deskLeft > 0) return;
            var g = _atDesk; _atDesk = null; _deskQueue.Remove(g);
            FinishDesk(g);
        }

        void FinishDesk(Mover g)
        {
            var d = HotelContent.Crowds[g.stay.crowd];
            if (g.wait > 6) { g.stay.sat -= (g.wait - 6) * 2f; Complain("queue at reception"); }
            g.wait = 0;
            if (g.state == HState.CheckingIn)
            {
                // To the room, if it's ready.
                if (_s.Room(g.stay.room).dirty) { g.state = HState.Waiting; Rec.waited++; WaitInLobby(g); return; }
                ToRoom(g);
            }
            else
            {
                Depart(g);
            }
        }

        // ---- Hands-on (shared timing bar): check the next guest in or out yourself ----
        public int AssistWaiting { get { int n = 0; foreach (var m in _deskQueue) if (m != _atDesk && (m.state == HState.CheckingIn || m.state == HState.CheckingOut)) n++; return n; } }
        public string Assist(float quality)
        {
            var g = _deskQueue.Find(m => m != _atDesk && (m.state == HState.CheckingIn || m.state == HState.CheckingOut));
            if (g == null) return null;
            if (quality < 0.35f) { g.stay.sat -= 3; return "The card machine won't connect. They wait a bit longer."; }
            bool arriving = g.state == HState.CheckingIn;
            _deskQueue.Remove(g); g.stay.sat += 6 * quality;
            FinishDesk(g);
            return arriving ? (quality >= 0.8f ? "Checked in, with directions to the best breakfast in town." : "Checked in.") : (quality >= 0.8f ? "Checked out, with a promise to come back." : "Checked out.");
        }

        void WaitInLobby(Mover m)
        {
            var sofa = _s.items.Find(i => i.id == "sofa");
            var c = sofa != null && _g.L.Approaches(sofa).Count > 0 ? _g.L.Approaches(sofa)[0] : new Cell(_deskSpot.x + 2, _deskSpot.y);
            WalkTo(m, c, HState.Waiting);
        }

        void ToRoom(Mover m)
        {
            Door(m.stay.room, out float x, out float y);
            WalkTo(m, new Cell((int)Math.Round(x), (int)Math.Round(y)), HState.InRoom);
            if (m.arriving)
            {
                _s.stays.Add(m.stay);
                bool porter = Staff.Exists(h => h.m.role == Roles.Porter);
                if (porter) m.stay.sat += 4; else if (m.stay.party >= 2) { m.stay.sat -= 3; Complain("no help with bags"); }
                m.arriving = false;
            }
        }

        // Housekeepers turn rooms round after check-out, then tidy the rooms of guests staying on.
        void Housekeeping(float dt)
        {
            foreach (var h in Staff)
            {
                if (h.m.role != Roles.Housekeeper) continue;
                if (h.room < 0)
                {
                    if (Minute < 9 * 60 || Minute > 17 * 60) { h.doing = ""; Home(h, Staff.IndexOf(h)); continue; }
                    var dirty = _s.roomStatus.Find(r => r.dirty && _s.Item(r.uid) != null && !Staff.Exists(o => o.room == r.uid) && !Movers.Exists(mv => mv.stay.room == r.uid && mv.state == HState.InRoom));
                    if (dirty == null) { h.doing = ""; continue; }
                    h.room = dirty.uid; h.left = 25f * (1.3f - h.m.skill / 40f);
                    Door(h.room, out h.tx, out h.ty);
                    h.doing = "Turning a room round";
                    continue;
                }
                h.left -= dt;
                if (h.left > 0) continue;
                _s.Room(h.room).dirty = false;
                var it = _s.Item(h.room);
                if (it != null) Rec.cleaning += HotelContent.CleanCost[(int)HotelContent.KindOf(it.id).Value];
                h.room = -1;
                // Anyone waiting for this room can go up.
                foreach (var m in Movers) if (m.state == HState.Waiting && !_s.Room(m.stay.room).dirty) ToRoom(m);
            }
            // No housekeeper: rooms are turned round late in the day by whoever's free (slowly).
            if (!Staff.Exists(h => h.m.role == Roles.Housekeeper) && Minute > 16 * 60)
                foreach (var r in _s.roomStatus) if (r.dirty && _r.NextF() < 0.01f * dt) { r.dirty = false; Complain("rooms not ready"); }
            foreach (var m in Movers) if (m.state == HState.Waiting) { m.wait += dt; if (m.wait > 40) { m.stay.sat -= 0.3f * dt; Complain("rooms not ready"); } }
        }

        void Depart(Mover m)
        {
            var st = m.stay;
            var d = HotelContent.Crowds[st.crowd];
            var it = _s.Item(st.room);
            if (it != null) { var kind = HotelContent.KindOf(it.id).Value; st.sat += Catalog.Item(it.id).Comfort * 2f; if (d.RoomWants[(int)kind] < 0.5f) st.sat -= 6; }
            int decor = 0; foreach (var i in _s.items) { var dd = Catalog.Item(i.id); if (dd.Fn == ItemFn.Decor || dd.Fn == ItemFn.Speaker) decor += Math.Max(1, dd.Comfort); }
            st.sat += Math.Min(14, decor * 1.2f);
            if (st.breakfast) { if (m.ate || (_cook && _s.breakfast)) st.sat += 4; else { st.sat -= 8; Complain("no breakfast"); } }
            st.sat = Math.Max(0, Math.Min(100, st.sat));
            _satSum += st.sat; _satN++;
            float aw = st.sat >= 70 ? 0.012f : st.sat < 45 ? -0.01f : 0.002f;
            _s.awareness[st.crowd] = Math.Max(0, Math.Min(1, _s.awareness[st.crowd] + aw));
            if (_r.Chance(0.45)) Review(st);
            _s.stays.Remove(st);
            _s.Room(st.room).dirty = true;
            Rec.departures++;
            WalkTo(m, _g.L.Outside, HState.Out);
        }

        void Review(Stay st)
        {
            var d = HotelContent.Crowds[st.crowd];
            int stars = st.sat >= 88 ? 5 : st.sat >= 74 ? 4 : st.sat >= 58 ? 3 : st.sat >= 42 ? 2 : 1;
            string text = stars >= 5 ? _r.Pick(new[] { "A perfect stay. We'll be back.", "Beautiful room, wonderful staff.", "The best breakfast in the city.", "Felt like coming home." })
                : stars == 4 ? "A lovely stay. " + (Worst() ?? "Would recommend.") : stars == 3 ? "Fine for a night or two. " + (Worst() ?? "") : "Disappointing. " + (Worst() ?? "Not again.");
            Rec.reviews.Add(new Review { day = _s.day, stars = stars, author = st.name, segment = d.Name, text = text.Trim() });
        }

        string Worst()
        {
            string k = null; int n = 0;
            foreach (var kv in _complaints) if (kv.Value > n) { n = kv.Value; k = kv.Key; }
            return k switch { "queue at reception" => "A long wait at reception.", "rooms not ready" => "Our room wasn't ready when we arrived.", "no breakfast" => "No breakfast!", "no help with bags" => "Nobody to help with the bags.", _ => null };
        }

        void Complain(string k) { _complaints.TryGetValue(k, out int n); _complaints[k] = n + 1; }

        void Step(Mover m, float dt)
        {
            switch (m.state)
            {
                case HState.Walking:
                    if (m.path == null || m.pathAt >= m.path.Count) { m.state = m.after; if (m.state == HState.Breakfast) Rec.breakfasts += m.stay.party; break; }
                    var c = m.path[m.pathAt];
                    if (Move(ref m.x, ref m.y, c.x, c.y, Speed * dt)) m.pathAt++;
                    break;
                case HState.Breakfast:
                    m.timer -= dt;
                    if (m.timer <= 0) { m.table = -1; if (m.stay.nightsLeft <= 0) { m.leaving = true; _deskQueue.Add(m); WalkTo(m, DeskSpot(_deskQueue.Count - 1), HState.CheckingOut); } else { Door(m.stay.room, out float x, out float y); WalkTo(m, new Cell((int)Math.Round(x), (int)Math.Round(y)), HState.InRoom); } }
                    break;
                case HState.Out:
                    if (Move(ref m.x, ref m.y, _g.L.Outside.x + (m.stay.id % 2 == 0 ? 3 : -3), -1.5f, Speed * dt)) m.state = HState.Gone;
                    break;
            }
        }

        void WalkTo(Mover m, Cell c, HState then)
        {
            var from = new Cell((int)Math.Round(m.x), (int)Math.Round(m.y));
            if (from.y < 0) from = _g.L.Outside;
            m.path = _g.L.Path(from, c) ?? new List<Cell> { c }; m.pathAt = 0; m.after = then; m.state = HState.Walking;
        }

        static bool Move(ref float x, ref float y, float tx, float ty, float step)
        {
            float dx = tx - x, dy = ty - y, dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist <= step || dist < 1e-4f) { x = tx; y = ty; return true; }
            x += dx / dist * step; y += dy / dist * step; return false;
        }

        /// The night's books: every occupied room pays its rate; the night counts down for everyone staying.
        public HotelRecord Finish()
        {
            foreach (var st in _s.stays)
            {
                Rec.roomTakings += st.rate; Rec.roomsSold++;
                st.nightsLeft--;
            }
            if (_s.breakfast && _cook) Rec.breakfastTakings = Rec.breakfasts * _s.breakfastPrice;
            Rec.satisfaction = _satN > 0 ? _satSum / _satN : 0;
            Rec.worst = Worst();
            return Rec;
        }
    }
}
