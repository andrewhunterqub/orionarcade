using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Cafe.Sim
{
    public enum GState { Walking, Queue, Ordering, Waiting, ToSeat, Seated, Leaving, Gone }

    /// One customer's visit (series task C3): in, queue, order, wait for it, take it away or find a seat, leave.
    public sealed class Guest
    {
        public int id, seg, party = 1;            // party: how many of them (each has a drink and a seat)
        public GState state;
        public float x, y;                        // position in cells (y runs from the door at 0 to the back)
        public List<Cell> path; public int pathAt;
        public GState after;                      // what to do on arrival
        public float timer, queued, waited;       // minutes
        public bool takeaway, laptop, servedAll;
        public List<string> order = new List<string>();
        public int pending;                       // items still being made
        public float spent;
        public int seatItem = -1, seatSlot;
        public float sat = 70;
        public string note;                       // their thought, for the inspector
        public float faceX, faceY;
    }

    public sealed class Job { public Guest g; public string product; public float left; public int station; }

    /// A staff member during the day: where they stand and what they're doing.
    public sealed class Worker
    {
        public StaffMember m;
        public float x, y, tx, ty;
        public Job job;
        public string doing = "";
    }

    /// The café's open hours (series task C3), ticked in game minutes from 07:00 to 17:00.
    public sealed class CafeDay
    {
        public const float Speed = 1.25f;          // cells per game minute
        readonly CafeGame _g;
        readonly CafeState _s;
        readonly Rng _r;
        public float Minute = CafeContent.Open;
        public readonly List<Guest> Guests = new List<Guest>();
        public readonly List<Worker> Workers = new List<Worker>();
        public readonly DayRecord Rec;
        public bool Closed => Minute >= CafeContent.Close && Guests.Count == 0;
        public bool LastOrders => Minute >= CafeContent.Close;
        readonly List<Guest> _queue = new List<Guest>();
        readonly List<Job> _jobs = new List<Job>();
        List<Cell> _line;                          // queue spots, the till first
        Cell _till; readonly List<Cell> _pickup = new List<Cell>();
        PlacedItem _counter;
        readonly List<(PlacedItem it, int slot, float x, float y, float fx, float fy, Guest who)> _seats = new List<(PlacedItem, int, float, float, float, float, Guest)>();
        readonly float[] _spawnAcc;
        int _nextId = 1;
        float _satSum; int _satN;
        readonly Dictionary<string, int> _complaints = new Dictionary<string, int>();
        public float WeatherFoot = 1f, WeatherSitIn;

        // ---- Lending a hand (series task C5): when drinks back up, the player can pour one themselves ----
        public int DrinksWaiting { get { int n = 0; foreach (var j in _jobs) if (j.station == 0) n++; return n; } }
        public int PerfectPours, Pours;

        /// The player pours the next waiting drink. quality 0..1 from the latte-art meter: a great pour delights
        /// the customer, a poor one goes down the sink and back in the queue.
        public string Pour(float quality)
        {
            var j = _jobs.Find(x => x.station == 0);
            if (j == null) return null;
            Pours++;
            if (quality < 0.35f) { j.left += 0.4f; return "Spilled it. Back in the queue."; }
            _jobs.Remove(j);
            var g = j.g;
            string name = CafeContent.Product(j.product).Name.ToLowerInvariant();
            if (quality >= 0.8f) { PerfectPours++; g.sat += 8; g.note = "Look at that leaf in the foam!"; }
            g.pending--;
            if (g.pending <= 0) Collected(g);
            return quality >= 0.8f ? $"Perfect {name}: a rosetta on top." : $"One {name}, done.";
        }

        public CafeDay(CafeGame g, Rng r)
        {
            _g = g; _s = g.S; _r = r;
            Rec = new DayRecord { day = _s.day, weather = _s.weather };
            for (int i = 0; i < CafeContent.Segments.Count; i++) Rec.segCounts.Add(0);
            _spawnAcc = new float[CafeContent.Segments.Count];
            WeatherFoot = _s.weather == "Rain" ? 0.85f : _s.weather == "Sunny" ? 1.1f : 1f;
            WeatherSitIn = _s.weather == "Rain" ? 0.25f : _s.weather == "Sunny" ? -0.1f : 0f;
            BuildSpots();
            foreach (var m in _s.staff) if (Catalog.Role(m.role).WorksService && !m.OffOn(_s.DayOfWeek))
                {
                    var w = new Worker { m = m };
                    StaffHome(w, Workers.Count); w.x = w.tx; w.y = w.ty;
                    Workers.Add(w);
                }
        }

        void BuildSpots()
        {
            var L = _g.L;
            _counter = _s.items.Find(i => Catalog.Item(i.id)?.Fn == ItemFn.Counter);
            if (_counter == null) return;
            var sp = Layout.ServicePoints(_counter).FindAll(c => L.Walkable(c) && L.InBounds(c));
            if (sp.Count == 0) return;
            _till = sp[0];
            for (int i = 1; i < sp.Count; i++) _pickup.Add(sp[i]);
            if (_pickup.Count == 0) _pickup.Add(_till);
            var path = L.Path(L.Door, _till);
            _line = new List<Cell> { _till };
            if (path != null) for (int i = path.Count - 2; i >= 0; i--) _line.Add(path[i]);
            _line.Add(L.Door);
            // Seats: every slot of every seat item, with the cell next to it to walk to.
            foreach (var it in _s.items)
            {
                var d = Catalog.Item(it.id);
                if (d == null || d.Fn != ItemFn.Seat) continue;
                var app = L.Approaches(it);
                if (app.Count == 0) continue;
                for (int k = 0; k < d.Capacity; k++)
                {
                    SeatPos(it, d, k, out float sx, out float sy, out float fx, out float fy);
                    _seats.Add((it, k, sx, sy, fx, fy, null));
                }
            }
        }

        /// Where seat `slot` of an item is, in cells, and which way the sitter faces (towards the item's centre).
        public static void SeatPos(PlacedItem it, ItemDef d, int slot, out float x, out float y, out float fx, out float fy)
        {
            Layout.Size(d, it.rot, out int w, out int h);
            float cx = it.x + (w - 1) / 2f, cy = it.y + (h - 1) / 2f;
            int n = Math.Max(1, d.Capacity);
            bool oneRow = d.Model == "sofa" || d.Model == "armchair" || d.Model == "hightable";
            bool alongX = w >= h;
            float along, across;
            if (n == 1) { along = 0; across = 0; }
            else if (oneRow) { along = (slot - (n - 1) / 2f) * (Math.Max(w, h) / (float)n); across = 0; }
            else
            {
                int perSide = (n + 1) / 2, side = slot % 2, k = slot / 2;
                float len = Math.Max(w, h);
                along = perSide == 1 ? 0 : (k - (perSide - 1) / 2f) * (len / perSide);
                across = (side == 0 ? -1 : 1) * Math.Max(0.32f, Math.Min(w, h) / 2f - 0.12f);
            }
            x = cx + (alongX ? along : across); y = cy + (alongX ? across : along);
            fx = cx - x; fy = cy - y;
            if (Math.Abs(fx) + Math.Abs(fy) < 0.01f) { var f = Layout.Facing(it.rot); fx = f.x; fy = f.y; }
        }

        void StaffHome(Worker w, int i)
        {
            if (_counter == null) { w.tx = 1; w.ty = _s.gridH - 2; return; }
            var d = Catalog.Item(_counter.id);
            Layout.Size(d, _counter.rot, out int cw, out int ch);
            var f = Layout.Facing(_counter.rot);
            // Behind the counter: the opposite side from the customers.
            float bx = _counter.x + (cw - 1) / 2f - f.x * (f.x != 0 ? (cw + 1) / 2f : 0);
            float by = _counter.y + (ch - 1) / 2f - f.y * (f.y != 0 ? (ch + 1) / 2f : 0);
            float spread = (i - (Workers.Count) / 2f) * 0.9f;
            w.tx = bx + (f.y != 0 ? spread : 0); w.ty = by + (f.x != 0 ? spread : 0);
        }

        public bool CanOpen(out string why)
        {
            why = null;
            if (_counter == null || _line == null) { why = "You need a serving counter customers can reach."; return false; }
            if (!_s.items.Exists(i => Catalog.Item(i.id)?.Fn == ItemFn.Station && i.id == "espresso")) { why = "You need an espresso machine."; return false; }
            if (Workers.Count == 0) { why = "Nobody's working today. Hire a barista on the Staff tab."; return false; }
            if (!_s.menu.Exists(m => m.on)) { why = "Put something on the menu."; return false; }
            return true;
        }

        // =====================================================================================
        //  The day
        // =====================================================================================

        public void Tick(float dt)
        {
            if (dt <= 0) return;
            Minute += dt;
            if (!LastOrders) Spawn(dt);
            Serve(dt);
            Make(dt);
            for (int i = Guests.Count - 1; i >= 0; i--) Step(Guests[i], dt);
            Guests.RemoveAll(g => g.state == GState.Gone);
            foreach (var w in Workers) Move(ref w.x, ref w.y, w.tx, w.ty, dt * 2.5f);
        }

        /// How many of each kind of customer come today, before the room or the prices have a say.
        public float Expected(int seg)
        {
            var d = CafeContent.Segments[seg];
            float aware = 0.35f + 1.6f * _s.awareness[seg];
            float rating = _s.reviewCount < 5 ? 1f : 0.7f + _s.rating / 10f;
            if (_s.loyalty) aware *= 1.12f; // stamp cards bring them back
            return 140f * d.Share * aware * rating * d.Days[_s.DayOfWeek] * WeatherFoot;
        }

        public int ExpectedTotal() { float t = 0; for (int i = 0; i < CafeContent.Segments.Count; i++) t += Expected(i); return (int)Math.Round(t); }

        void Spawn(float dt)
        {
            int hour = Math.Max(0, Math.Min(9, (int)(Minute - CafeContent.Open) / 60));
            for (int i = 0; i < CafeContent.Segments.Count; i++)
            {
                var d = CafeContent.Segments[i];
                float hw = 0; foreach (var v in d.Hours) hw += v;
                float perMin = Expected(i) * d.Hours[hour] / hw / 60f;
                _spawnAcc[i] += perMin * dt;
                while (_spawnAcc[i] >= 1f) { _spawnAcc[i] -= 1f; Arrive(i); }
            }
        }

        void Arrive(int seg)
        {
            var d = CafeContent.Segments[seg];
            var L = _g.L;
            // The queue's out of the door: most walk on by.
            if (_queue.Count >= (_line?.Count ?? 0) + 2 && _r.Chance(0.8)) { Complain("queue out of the door"); Rec.walkouts++; return; }
            var g = new Guest { id = _nextId++, seg = seg, x = L.Outside.x, y = -1.5f };
            g.takeaway = _r.Chance(Math.Max(0, Math.Min(1, d.Takeaway - WeatherSitIn)));
            g.laptop = d.Id == "remote" || (d.Id == "students" && _r.Chance(0.5));
            if (_r.Chance(d.Group)) g.party = _r.Chance(0.2) ? 3 : 2;
            Rec.customers += g.party;
            Rec.segCounts[seg] += g.party;
            Guests.Add(g);
            JoinQueue(g);
        }

        void JoinQueue(Guest g)
        {
            _queue.Add(g);
            g.state = GState.Queue;
            WalkTo(g, QueueSpot(_queue.Count - 1), GState.Queue);
        }

        Cell QueueSpot(int i) => _line == null ? _g.L.Door : _line[Math.Min(i, _line.Count - 1)];

        void WalkTo(Guest g, Cell c, GState then)
        {
            var from = new Cell((int)Math.Round(g.x), (int)Math.Round(g.y));
            if (from.y < 0) from = _g.L.Outside;
            g.path = _g.L.Path(from, c) ?? new List<Cell> { c };
            g.pathAt = 0;
            g.after = then;
            g.state = GState.Walking;
        }

        // Counter staff take orders at the till, one at a time.
        Guest _ordering; float _orderLeft;
        void Serve(float dt)
        {
            foreach (var q in _queue) if (q.state == GState.Queue || q.state == GState.Walking) q.queued += dt;
            // Walk-outs: past their patience in the line.
            for (int i = _queue.Count - 1; i >= 0; i--)
            {
                var q = _queue[i];
                if (q == _ordering) continue;
                if (q.queued > CafeContent.Segments[q.seg].Patience * (i == 0 ? 1.6f : 1f) + 2f)
                {
                    _queue.RemoveAt(i);
                    q.sat = 10; q.note = "Too long a queue. I'll get one at the station."; Complain("slow queue");
                    Rec.walkouts++; Leave(q, false);
                }
            }
            for (int i = 0; i < _queue.Count; i++) if (_queue[i].state == GState.Queue) { var spot = QueueSpot(i); if (Math.Abs(_queue[i].x - spot.x) + Math.Abs(_queue[i].y - spot.y) > 0.6f) WalkTo(_queue[i], spot, GState.Queue); }

            if (_ordering == null)
            {
                if (_queue.Count == 0 || _queue[0].state != GState.Queue) return;
                var till = TillWorker();
                if (till == null) return;
                if (Math.Abs(_queue[0].x - _till.x) + Math.Abs(_queue[0].y - _till.y) > 0.6f) return;
                _ordering = _queue[0];
                _ordering.state = GState.Ordering;
                _orderLeft = (0.45f + 0.2f * _ordering.party) * (1.25f - till.m.skill / 40f);
                till.doing = "Taking an order";
                return;
            }
            _orderLeft -= dt;
            if (_orderLeft > 0) return;
            var g = _ordering; _ordering = null;
            _queue.Remove(g);
            Order(g);
        }

        Worker TillWorker()
        {
            Worker best = null;
            foreach (var w in Workers) if (w.job == null && (w.m.role == Roles.Counter || best == null && w.m.role == Roles.Barista)) best = w.m.role == Roles.Counter ? w : best ?? w;
            return best;
        }

        void Order(Guest g)
        {
            var d = CafeContent.Segments[g.seg];
            bool cabinet = _s.items.Exists(i => Catalog.Item(i.id)?.Fn == ItemFn.Display);
            bool kitchen = _s.items.Exists(i => i.id == "toaster") && Workers.Exists(w => w.m.role == Roles.Kitchen || w.m.role == Roles.Barista);
            bool lunch = Minute >= 11.5f * 60 && Minute <= 14.5f * 60;
            float budget = d.Budget * (0.8f + 0.4f * _r.NextF());
            if (_s.laptopPolicy == 2 && g.laptop) budget += 2f;
            // A drink first (nearly everyone), then maybe something to eat.
            for (int k = 0; k < g.party; k++)
            {
                float b = budget;
                var drink = Pick(new[] { Cat.Coffee, Cat.Tea }, d, b, cabinet, kitchen);
                if (drink != null) { g.order.Add(drink.id); b -= drink.price; }
                bool hungry = _r.Chance(lunch ? 0.65 : 0.4) || g.laptop && _r.Chance(0.4);
                if (hungry && b > 1.5f)
                {
                    var food = Pick(lunch ? new[] { Cat.Food, Cat.Bakery } : new[] { Cat.Bakery, Cat.Food }, d, b + 1f, cabinet, kitchen);
                    if (food != null) g.order.Add(food.id);
                    else if (!cabinet && !kitchen) Complain("nothing to eat");
                }
            }
            if (g.order.Count == 0) { g.sat = 25; g.note = "Nothing I fancy at those prices."; Complain("prices"); Leave(g, false); return; }
            foreach (var id in g.order)
            {
                var m = _s.Menu(id); var p = CafeContent.Product(id);
                bool free = _s.loyalty && (p.Cat == Cat.Coffee || p.Cat == Cat.Tea) && _r.Chance(0.09);
                float paid = free ? 0f : m.price;
                if (free) { Rec.freeCoffees++; g.sat += 6; g.note = "Tenth stamp: this one's on the house!"; }
                g.spent += paid; m.soldToday++;
                Rec.takings += paid; Rec.cogs += p.Cost;
                float priceIdx = m.price / p.Price;
                g.sat -= Math.Max(0, priceIdx - 1f) * 70f * d.PriceSense;
                g.sat += Math.Max(0, 1f - priceIdx) * 25f;
                if (priceIdx > 1.25f) Complain("prices");
                if (p.Cat == Cat.Bakery) continue;   // straight from the cabinet
                g.pending++;
                _jobs.Add(new Job { g = g, product = id, left = p.Prep, station = p.Cat == Cat.Food ? 1 : 0 });
            }
            Rec.served += g.party;
            g.state = GState.Waiting;
            var spot = _pickup[_r.Range(0, _pickup.Count)];
            WalkTo(g, spot, GState.Waiting);
            if (g.pending == 0) Collected(g);
        }

        sealed class Choice { public string id; public float price; }

        Choice Pick(Cat[] cats, CafeSegment d, float budget, bool cabinet, bool kitchen)
        {
            var opts = new List<Choice>(); var w = new List<float>();
            foreach (var m in _s.menu)
            {
                if (!m.on) continue;
                var p = CafeContent.Product(m.id);
                if (p == null || Array.IndexOf(cats, p.Cat) < 0) continue;
                if (p.Cat == Cat.Bakery && !cabinet) continue;
                if (p.Cat == Cat.Food && !kitchen) continue;
                if (m.price > budget * 1.15f) continue;
                float pref = d.Prefs[(int)p.Cat] * (Array.IndexOf(cats, p.Cat) == 0 ? 1f : 0.6f);
                float value = (float)Math.Pow(p.Price / Math.Max(0.5f, m.price), 1.5f * d.PriceSense + 0.3f);
                opts.Add(new Choice { id = m.id, price = m.price }); w.Add(pref * value);
            }
            if (opts.Count == 0) return null;
            return opts[_r.WeightedIndex(w)];
        }

        // Baristas make drinks (one each, and only as many at once as there are machines); kitchen hands make food.
        void Make(float dt)
        {
            int machines = _s.items.FindAll(i => i.id == "espresso").Count;
            int busy = 0; foreach (var w in Workers) if (w.job != null && w.job.station == 0) busy++;
            foreach (var w in Workers)
            {
                if (w.job == null)
                {
                    bool canDrinks = w.m.role == Roles.Barista && busy < machines;
                    bool canFood = w.m.role == Roles.Kitchen || (w.m.role == Roles.Barista && !Workers.Exists(o => o.m.role == Roles.Kitchen));
                    var j = _jobs.Find(x => (x.station == 0 && canDrinks) || (x.station == 1 && canFood));
                    if (j == null) { if (w.doing != "Taking an order" || _ordering == null) w.doing = ""; continue; }
                    _jobs.Remove(j);
                    w.job = j;
                    j.left *= 1.3f - w.m.skill / 40f;
                    if (j.station == 0) busy++;
                    w.doing = "Making a " + CafeContent.Product(j.product).Name.ToLowerInvariant();
                    // Step up to a machine (or the kitchen corner) while making it.
                    var at = _s.items.FindAll(i => j.station == 0 ? i.id == "espresso" : i.id == "toaster");
                    if (at.Count > 0)
                    {
                        var it = at[(busy + w.m.uid) % at.Count];
                        var f = Layout.Facing(it.rot);
                        Layout.Size(Catalog.Item(it.id), it.rot, out int iw, out int ih);
                        w.tx = it.x + (iw - 1) / 2f + f.x * 0.9f; w.ty = it.y + (ih - 1) / 2f + f.y * 0.9f;
                    }
                }
                w.job.left -= dt;
                if (w.job.left > 0) continue;
                var g = w.job.g;
                if (w.job.station == 0) busy--;
                w.job = null; w.doing = "";
                StaffHome(w, Workers.IndexOf(w));
                g.pending--;
                if (g.pending <= 0) Collected(g);
            }
        }

        void Collected(Guest g)
        {
            g.servedAll = true;
            var d = CafeContent.Segments[g.seg];
            if (g.waited > 4f) { g.sat -= (g.waited - 4f) * 3f; Complain("slow drinks"); }
            if (g.queued > d.Patience * 0.5f) g.sat -= (g.queued - d.Patience * 0.5f) * 3f;
            if (g.takeaway) { g.note = g.sat >= 60 ? "Just what I needed." : "Took a while."; Leave(g, true); return; }
            // Find a seat: the comfiest free one nearby.
            int best = -1; float bestScore = float.MinValue;
            for (int i = 0; i < _seats.Count; i++)
            {
                if (_seats[i].who != null) continue;
                if (g.party > 1 && FreeOn(_seats[i].it.uid) < g.party) continue;
                var dd = Catalog.Item(_seats[i].it.id);
                float score = dd.Comfort * (0.5f + d.Cosy) - Math.Abs(_seats[i].x - g.x) * 0.1f - Math.Abs(_seats[i].y - g.y) * 0.1f + _r.NextF();
                if (g.laptop && dd.Model == "longtable") score += 2;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            if (best < 0) { g.sat -= 20; g.note = "Nowhere to sit, so it's a takeaway."; Complain("nowhere to sit"); Rec.noSeat++; Leave(g, true); return; }
            var s = _seats[best]; s.who = g; _seats[best] = s;
            for (int i = 0, more = g.party - 1; i < _seats.Count && more > 0; i++)
                if (_seats[i].who == null && _seats[i].it.uid == s.it.uid) { var o = _seats[i]; o.who = g; _seats[i] = o; more--; }
            g.seatItem = s.it.uid; g.seatSlot = s.slot;
            g.faceX = s.fx; g.faceY = s.fy;
            var app = _g.L.Approaches(s.it);
            Cell target = app[0]; float bd = float.MaxValue;
            foreach (var c in app) { float dd2 = Math.Abs(c.x - s.x) + Math.Abs(c.y - s.y); if (dd2 < bd) { bd = dd2; target = c; } }
            WalkTo(g, target, GState.ToSeat);
            g.timer = _r.Range(d.DwellMin, d.DwellMax);
            bool lunch = Minute >= 11.5f * 60 && Minute <= 14.5f * 60;
            if (g.laptop && _s.laptopPolicy == 1 && lunch) { g.timer *= 0.35f; g.sat -= 15; g.note = "No laptops at lunch? I'll work elsewhere."; }
        }

        void Step(Guest g, float dt)
        {
            if (g.state == GState.Waiting || (g.state == GState.Walking && g.after == GState.Waiting)) g.waited += dt;
            switch (g.state)
            {
                case GState.Walking:
                    if (g.path == null || g.pathAt >= g.path.Count) { Arrived(g); break; }
                    var c = g.path[g.pathAt];
                    if (Move(ref g.x, ref g.y, c.x, c.y, Speed * dt)) g.pathAt++;
                    break;
                case GState.Seated:
                    g.timer -= dt;
                    if (g.timer <= 0 || (LastOrders && Minute > CafeContent.Close + 10)) { FreeSeat(g); Finish(g); Leave(g, true); }
                    break;
                case GState.Leaving:
                    if (Move(ref g.x, ref g.y, _g.L.Outside.x + (g.id % 2 == 0 ? 3 : -3), -1.5f, Speed * dt)) g.state = GState.Gone;
                    break;
            }
        }

        void Arrived(Guest g)
        {
            switch (g.after)
            {
                case GState.ToSeat:
                    var s = _seats.Find(x => x.who == g);
                    g.x = s.x; g.y = s.y; g.state = GState.Seated;
                    _s.cleanliness = Math.Max(0, _s.cleanliness - 0.12f * g.party);
                    break;
                case GState.Leaving: g.state = GState.Leaving; break;
                default: g.state = g.after; break;
            }
        }

        int FreeOn(int uid) { int n = 0; foreach (var x in _seats) if (x.who == null && x.it.uid == uid) n++; return n; }

        /// Where the rest of a party sit (for drawing them): the other slots they hold.
        public void PartySeats(Guest g, List<(float x, float y, float fx, float fy)> into)
        {
            into.Clear();
            foreach (var x in _seats) if (x.who == g) into.Add((x.x, x.y, x.fx, x.fy));
        }

        void FreeSeat(Guest g)
        {
            for (int i = 0; i < _seats.Count; i++) if (_seats[i].who == g) { var s = _seats[i]; s.who = null; _seats[i] = s; }
        }

        // How the stay went, beyond the queue and the prices: the room, the music, the toilets, the floor.
        void Finish(Guest g)
        {
            var d = CafeContent.Segments[g.seg];
            var it = _s.Item(g.seatItem);
            if (it != null) g.sat += Catalog.Item(it.id).Comfort * 1.5f * (0.4f + d.Cosy);
            int decor = 0; foreach (var i in _s.items) { var dd = Catalog.Item(i.id); if (dd.Fn == ItemFn.Decor) decor += Math.Max(1, dd.Comfort); }
            g.sat += Math.Min(14, decor * 1.2f) * (0.5f + d.Cosy);
            g.sat += _s.music == 0 ? -4f * d.Lively : _s.music == 1 ? 3f + 2f * d.Cosy : 8f * d.Lively;
            g.sat += (_s.cleanliness - 70f) * 0.25f;
            if (_s.cleanliness < 45) Complain("dirty tables");
            if (!_s.items.Exists(i => Catalog.Item(i.id).Fn == ItemFn.Toilet) && d.DwellMax > 30) { g.sat -= 10; Complain("no toilets"); }
            if (g.laptop && _s.laptopPolicy == 2) g.sat -= 5;
        }

        void Leave(Guest g, bool counts)
        {
            g.sat = Math.Max(0, Math.Min(100, g.sat));
            if (counts)
            {
                _satSum += g.sat * g.party; _satN += g.party;
                float aw = (g.sat >= 65 ? 0.0045f : g.sat < 40 ? -0.004f : 0.001f) * (_s.loyalty && g.sat >= 65 ? 1.3f : 1f);
                _s.awareness[g.seg] = Math.Max(0, Math.Min(1, _s.awareness[g.seg] + aw));
                if (_r.Chance(1.0 / 14)) Review(g);
            }
            else { _satSum += g.sat * g.party; _satN += g.party; _s.awareness[g.seg] = Math.Max(0, _s.awareness[g.seg] - 0.003f); }
            _queue.Remove(g);
            g.path = null;
            var outside = _g.L.Outside;
            WalkTo(g, outside, GState.Leaving);
        }

        void Review(Guest g)
        {
            var d = CafeContent.Segments[g.seg];
            int stars = Math.Max(1, Math.Min(5, 1 + (int)(g.sat / 21f)));
            string text = stars >= 5 ? Pick5() : stars == 4 ? "Lovely spot. " + (g.takeaway ? "Quick and friendly." : "Comfy seats and a good brew.")
                : stars == 3 ? "Fine. " + (Worst() ?? "Nothing special.") : "Disappointing. " + (Worst() ?? "Wouldn't rush back.");
            var rv = new Review { day = _s.day, stars = stars, author = CafeContent.FirstNames[_r.Range(0, CafeContent.FirstNames.Length)] + " " + CafeContent.LastInitials[_r.Range(0, CafeContent.LastInitials.Length)] + ".", segment = d.Name, text = text };
            Rec.reviews.Add(rv);
        }
        string Pick5() => _r.Pick(new[] { "Best flat white on the high street.", "My new favourite. The cakes!", "Warm, friendly and the coffee's spot on.", "Found my new office. Don't tell anyone." });

        string Worst()
        {
            string k = null; int n = 0;
            foreach (var kv in _complaints) if (kv.Value > n) { n = kv.Value; k = kv.Key; }
            return k switch
            {
                "slow queue" => "The queue barely moved.",
                "slow drinks" => "Waited ages for my drink.",
                "prices" => "A bit pricey.",
                "nowhere to sit" => "Couldn't find a seat.",
                "dirty tables" => "Tables could do with a wipe.",
                "no toilets" => "No loos!",
                "nothing to eat" => "Wish they did food.",
                "queue out of the door" => "Queue out of the door.",
                _ => null,
            };
        }

        void Complain(string k) { _complaints.TryGetValue(k, out int n); _complaints[k] = n + 1; }

        static bool Move(ref float x, ref float y, float tx, float ty, float step)
        {
            float dx = tx - x, dy = ty - y, dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist <= step || dist < 1e-4f) { x = tx; y = ty; return true; }
            x += dx / dist * step; y += dy / dist * step; return false;
        }

        /// The day's books, once everyone has gone.
        public DayRecord Finish()
        {
            Rec.satisfaction = _satN > 0 ? _satSum / _satN : 0;
            Rec.pours = Pours; Rec.perfectPours = PerfectPours;
            string best = null; int bestN = 0;
            foreach (var m in _s.menu) if (m.soldToday > bestN) { bestN = m.soldToday; best = m.id; }
            Rec.best = best != null ? $"{CafeContent.Product(best).Name} ({bestN} sold)" : null;
            Rec.worst = Worst();
            return Rec;
        }
    }
}
