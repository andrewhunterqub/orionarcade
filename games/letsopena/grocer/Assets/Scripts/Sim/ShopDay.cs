using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Shop.Sim
{
    public enum BState { Walking, Browsing, Queue, Paying, Leaving, Gone }

    /// A shopper with a list (series task G3): walks to the right fixture for each thing, takes what's there,
    /// queues at a till, pays and goes.
    public sealed class Basket
    {
        public int id, crowd;
        public BState state;
        public float x, y;
        public List<Cell> path; public int pathAt; public BState after;
        public readonly List<string> list = new List<string>();
        public int listAt, units, missed;
        public float spent, timer, queued, sat = 70;
        public bool holding;
    }

    public sealed class Clerk
    {
        public StaffMember m;
        public float x, y, tx, ty;
        public string doing = "";
    }

    /// The shop's day (series task G3), 08:00 to 20:00.
    public sealed class ShopDay
    {
        public const float Speed = 1.3f;
        readonly ShopGame _g; readonly ShopState _s; readonly Rng _r;
        public float Minute = ShopContent.Open;
        public readonly List<Basket> Baskets = new List<Basket>();
        public readonly List<Clerk> Staff = new List<Clerk>();
        public readonly ShopRecord Rec;
        readonly float[] _acc;
        readonly List<Basket> _queue = new List<Basket>();
        readonly List<(PlacedItem it, Cell till)> _tills = new List<(PlacedItem, Cell)>();
        readonly Dictionary<Basket, float> _paying = new Dictionary<Basket, float>();
        List<Cell> _line;
        float _satSum; int _satN;
        bool _late;                          // no shelf stacker: the delivery isn't out until 10
        readonly Dictionary<string, int> _complaints = new Dictionary<string, int>();
        public bool Closed => Minute >= ShopContent.Close && Baskets.Count == 0;
        public bool LastOrders => Minute >= ShopContent.Close;

        public ShopDay(ShopGame g, Rng r)
        {
            _g = g; _s = g.S; _r = r;
            Rec = new ShopRecord { day = _s.day, weather = _s.weather };
            _acc = new float[ShopContent.Crowds.Count];
            foreach (var it in _s.items)
            {
                if (Catalog.Item(it.id)?.Fn != ItemFn.Counter) continue;
                var sp = Layout.ServicePoints(it).FindAll(c => _g.L.InBounds(c) && _g.L.Walkable(c));
                if (sp.Count > 0) _tills.Add((it, sp[0]));
            }
            if (_tills.Count > 0)
            {
                var path = _g.L.Path(_g.L.Door, _tills[0].till);
                _line = new List<Cell> { _tills[0].till };
                if (path != null) for (int i = path.Count - 2; i >= 0; i--) _line.Add(path[i]);
                _line.Add(_g.L.Door);
            }
            int t = 0;
            foreach (var m in _s.staff)
            {
                if (m.OffOn(_s.DayOfWeek)) continue;
                var c = new Clerk { m = m };
                if (m.role == Roles.Till && t < _tills.Count) { var it = _tills[t++].it; var f = Layout.Facing(it.rot); c.tx = it.x + 0.5f - f.x; c.ty = it.y - f.y; }
                else { c.tx = 1 + Staff.Count; c.ty = 1; }
                c.x = c.tx; c.y = c.ty; Staff.Add(c);
            }
            foreach (var l in _s.stock) { l.soldToday = 0; l.missedToday = 0; }
        }

        public bool CanOpen(out string why)
        {
            why = null;
            if (_tills.Count == 0) { why = "You need a till customers can reach."; return false; }
            if (!_s.staff.Exists(m => m.role == Roles.Till && !m.OffOn(_s.DayOfWeek))) { why = "Nobody's on the till. Hire till staff on the Staff tab."; return false; }
            return true;
        }

        /// The morning delivery: what was ordered goes on the shelves, as far as there's room, and is paid for.
        public void Deliver()
        {
            _late = !_s.staff.Exists(m => m.role == Roles.Stacker && !m.OffOn(_s.DayOfWeek));
            for (int f = 0; f < 4; f++)
            {
                var fix = (Fixture)f;
                int cap = ShopGame.Capacity(_s, fix);
                int used = 0; foreach (var l in _s.stock) if (ShopContent.Range(l.id).Fixture == fix) used += l.stock;
                int room = Math.Max(0, cap - used);
                int want = 0; foreach (var l in _s.stock) if (ShopContent.Range(l.id).Fixture == fix && ShopContent.Range(l.id).UnlockDay <= _s.day) want += Math.Max(0, l.order);
                float fit = want > 0 ? Math.Min(1f, room / (float)want) : 1f;
                if (fit < 0.99f && want > 0) Rec.moments.Add($"Not enough {ShopContent.FixtureNames[f].ToLowerInvariant()} for the whole delivery: some went back.");
                foreach (var l in _s.stock)
                {
                    var rd = ShopContent.Range(l.id);
                    if (rd.Fixture != fix || rd.UnlockDay > _s.day) continue;
                    int got = (int)Math.Floor(Math.Max(0, l.order) * fit);
                    l.deliveredLast = got;
                    Rec.stockCost += got * rd.Cost;
                    _pending[l.id] = got;
                }
            }
            if (!_late) ShelveDelivery();
        }

        readonly Dictionary<string, int> _pending = new Dictionary<string, int>();
        void ShelveDelivery()
        {
            foreach (var kv in _pending) { var l = _s.Line(kv.Key); if (l != null) l.stock += kv.Value; }
            _pending.Clear();
        }

        public float Expected(int c)
        {
            var d = ShopContent.Crowds[c];
            float aware = 0.35f + 1.6f * _s.awareness[c];
            float rating = _s.reviewCount < 5 ? 1f : 0.7f + _s.rating / 10f;
            float weather = _s.weather == "Rain" ? 0.9f : 1f;
            float offer = !string.IsNullOrEmpty(_s.offer) && d.Wants.TryGetValue(_s.offer, out var wv) ? 1f + 0.06f * wv : 1f;
            return 380f * d.Share * aware * rating * d.Days[_s.DayOfWeek] * weather * _g.DemandToday * offer;
        }
        public int ExpectedTotal() { float t = 0; for (int i = 0; i < ShopContent.Crowds.Count; i++) t += Expected(i); return (int)Math.Round(t); }

        public void Tick(float dt)
        {
            Minute += dt;
            if (_late && Minute >= 10 * 60) { _late = false; ShelveDelivery(); }
            if (!LastOrders) Arrivals(dt);
            Tills(dt);
            for (int i = Baskets.Count - 1; i >= 0; i--) Step(Baskets[i], dt);
            Baskets.RemoveAll(b => b.state == BState.Gone);
            foreach (var c in Staff) { if (c.m.role == Roles.Stacker) { c.tx = 1 + (float)(Math.Sin(Minute * 0.05f) + 1) * (_s.gridW - 3) / 2f; c.ty = 2 + (float)(Math.Cos(Minute * 0.03f) + 1) * 2f; c.doing = "Filling shelves"; } Move(ref c.x, ref c.y, c.tx, c.ty, dt * 1.2f); }
        }

        void Arrivals(float dt)
        {
            int hour = Math.Max(0, Math.Min(11, (int)(Minute - ShopContent.Open) / 60));
            for (int i = 0; i < ShopContent.Crowds.Count; i++)
            {
                var d = ShopContent.Crowds[i];
                float hw = 0; foreach (var v in d.Hours) hw += v;
                _acc[i] += Expected(i) * d.Hours[hour] / hw / 60f * dt;
                while (_acc[i] >= 1f) { _acc[i] -= 1f; Arrive(i); }
            }
        }

        void Arrive(int c)
        {
            var d = ShopContent.Crowds[c];
            if (_queue.Count > (_line?.Count ?? 0) + 3 && _r.Chance(0.6)) { Rec.walkouts++; Complain("queue"); return; }
            var b = new Basket { id = Rec.customers + 1, crowd = c, x = _g.L.Outside.x, y = -1.5f };
            // Their list: ranges in the shop, weighted by what they like.
            var ids = new List<string>(); var w = new List<float>();
            foreach (var kv in d.Wants) { var rd = ShopContent.Range(kv.Key); if (rd != null && rd.UnlockDay <= _s.day) { ids.Add(kv.Key); w.Add(kv.Value * (kv.Key == _s.offer ? 2f : 1f)); } }
            int n = Math.Min(ids.Count, _r.Range(d.ListMin, d.ListMax + 1));
            for (int k = 0; k < n; k++) { int i = _r.WeightedIndex(w); b.list.Add(ids[i]); w[i] = 0; }
            Rec.customers++;
            Baskets.Add(b);
            NextAisle(b);
        }

        // Walk to the nearest fixture that holds the next thing on the list.
        void NextAisle(Basket b)
        {
            while (b.listAt < b.list.Count)
            {
                var rd = ShopContent.Range(b.list[b.listAt]);
                PlacedItem best = null; float bestD = float.MaxValue; Cell bestCell = default;
                foreach (var it in _s.items)
                {
                    if (ShopContent.FixtureOf(it.id) != rd.Fixture) continue;
                    foreach (var c in _g.L.Approaches(it)) { float dd = Math.Abs(c.x - b.x) + Math.Abs(c.y - b.y); if (dd < bestD) { bestD = dd; best = it; bestCell = c; } }
                }
                if (best == null) { b.missed++; Rec.missed++; _s.Line(rd.Id).missedToday++; Complain("no " + rd.Name.ToLowerInvariant()); b.listAt++; continue; }
                WalkTo(b, bestCell, BState.Browsing);
                return;
            }
            // Done shopping: to the till, or out if the basket's empty.
            if (b.units == 0) { b.sat = Math.Min(b.sat, 25); Leave(b, false); return; }
            _queue.Add(b);
            WalkTo(b, Spot(_queue.Count - 1), BState.Queue);
        }

        Cell Spot(int i) => _line == null ? _g.L.Door : _line[Math.Min(i, _line.Count - 1)];

        void Browse(Basket b)
        {
            var d = ShopContent.Crowds[b.crowd];
            var l = _s.Line(b.list[b.listAt]);
            var rd = ShopContent.Range(l.id);
            int want = _r.Range(d.UnitsMin, d.UnitsMax + 1);
            bool deal = l.id == _s.offer;
            float price = rd.Cost * (1f + l.markup) * (deal ? ShopGame.OfferPrice : 1f);
            if (deal) { want += 1; b.sat += 2; }   // a bargain: one more in the basket
            // Dear prices: they buy less, or nothing.
            float tooDear = deal ? 0 : Math.Max(0, l.markup - 0.75f) * 2.2f * d.PriceSense;
            if (_r.Chance(Math.Min(0.8, tooDear))) { want = Math.Max(0, want - 1); b.sat -= 6; Complain("prices"); }
            int got = Math.Min(want, l.stock);
            if (want > 0 && got == 0) { b.missed++; Rec.missed++; l.missedToday++; b.sat -= 10; Complain("empty shelves"); if (Rec.gap == null) Rec.gap = rd.Name; }
            l.stock -= got; l.soldToday += got;
            b.units += got; b.spent += got * price;
            b.listAt++;
            NextAisle(b);
        }

        void Tills(float dt)
        {
            foreach (var q in _queue) q.queued += dt;
            for (int i = _queue.Count - 1; i >= 0; i--)
            {
                var q = _queue[i];
                if (_paying.ContainsKey(q)) continue;
                if (q.queued > ShopContent.Crowds[q.crowd].Patience * 1.5f + 3f)
                {
                    _queue.RemoveAt(i); q.sat = 15; Complain("queue"); Rec.walkouts++;
                    // Abandoned baskets go back on the shelves.
                    q.units = 0; q.spent = 0; Leave(q, false);
                }
            }
            int tillsOpen = 0; foreach (var c in Staff) if (c.m.role == Roles.Till) tillsOpen++;
            tillsOpen = Math.Min(tillsOpen, _tills.Count);
            for (int i = 0; i < _queue.Count && _paying.Count < tillsOpen; i++)
            {
                var q = _queue[i];
                if (_paying.ContainsKey(q) || q.state != BState.Queue || i >= tillsOpen) continue;
                var spot = _tills[_paying.Count % _tills.Count].till;
                _paying[q] = 0.35f + 0.06f * q.units;
                q.state = BState.Paying;
                WalkTo(q, spot, BState.Paying);
            }
            foreach (var q in new List<Basket>(_paying.Keys))
            {
                if (q.state != BState.Paying) continue;
                _paying[q] -= dt;
                if (_paying[q] > 0) continue;
                _paying.Remove(q); _queue.Remove(q);
                Pay(q);
            }
            for (int i = 0; i < _queue.Count; i++) if (_queue[i].state == BState.Queue) { var sp = Spot(i); if (Math.Abs(_queue[i].x - sp.x) + Math.Abs(_queue[i].y - sp.y) > 0.6f) WalkTo(_queue[i], sp, BState.Queue); }
        }

        // ---- Hands-on (shared timing bar): put the next one through a till yourself ----
        public int AssistWaiting { get { int n = 0; foreach (var q in _queue) if (!_paying.ContainsKey(q) && q.state == BState.Queue) n++; return n; } }
        public string Assist(float quality)
        {
            var q = _queue.Find(x => !_paying.ContainsKey(x) && x.state == BState.Queue);
            if (q == null) return null;
            if (quality < 0.35f) { q.sat -= 4; return "The scanner beeps at you twice. They wait a bit longer."; }
            _queue.Remove(q); q.sat += 8 * quality;
            Pay(q);
            return quality >= 0.8f ? "Scanned, packed and a cheery goodbye." : "Through the till.";
        }

        void Pay(Basket b)
        {
            var d = ShopContent.Crowds[b.crowd];
            Rec.takings += b.spent; Rec.units += b.units; Rec.served++;
            b.sat -= Math.Max(0, b.queued - d.Patience * 0.6f) * 3f;
            b.sat += b.missed == 0 ? 6 : 0;
            int decor = 0; foreach (var it in _s.items) { var dd = Catalog.Item(it.id); if (dd.Fn == ItemFn.Decor) decor += Math.Max(1, dd.Comfort); }
            b.sat += Math.Min(8, decor * 1.5f);
            b.holding = true;
            Leave(b, true);
        }

        void Step(Basket b, float dt)
        {
            switch (b.state)
            {
                case BState.Walking:
                    if (b.path == null || b.pathAt >= b.path.Count) { Arrived(b); break; }
                    var c = b.path[b.pathAt];
                    if (Move(ref b.x, ref b.y, c.x, c.y, Speed * dt)) b.pathAt++;
                    break;
                case BState.Browsing:
                    b.timer -= dt;
                    if (b.timer <= 0) Browse(b);
                    break;
                case BState.Leaving:
                    if (Move(ref b.x, ref b.y, _g.L.Outside.x + (b.id % 2 == 0 ? 3 : -3), -1.5f, Speed * dt)) b.state = BState.Gone;
                    break;
            }
        }

        void Arrived(Basket b)
        {
            b.state = b.after;
            if (b.state == BState.Browsing) b.timer = 0.4f + 0.2f * _r.NextF();
        }

        void WalkTo(Basket b, Cell c, BState then)
        {
            var from = new Cell((int)Math.Round(b.x), (int)Math.Round(b.y));
            if (from.y < 0) from = _g.L.Outside;
            b.path = _g.L.Path(from, c) ?? new List<Cell> { c }; b.pathAt = 0; b.after = then; b.state = BState.Walking;
        }

        void Leave(Basket b, bool counts)
        {
            b.sat = Math.Max(0, Math.Min(100, b.sat - (b.list.Count > 0 ? 25f * b.missed / b.list.Count : 0)));
            _satSum += b.sat; _satN++;
            float aw = counts ? (b.sat >= 65 ? 0.004f : b.sat < 40 ? -0.004f : 0.001f) : -0.003f;
            _s.awareness[b.crowd] = Math.Max(0, Math.Min(1, _s.awareness[b.crowd] + aw));
            if (counts && _r.Chance(1.0 / 20)) Review(b);
            _queue.Remove(b);
            var o = _g.L.Outside;
            var from = new Cell((int)Math.Round(b.x), (int)Math.Round(b.y));
            b.path = _g.L.Path(from, o) ?? new List<Cell> { o }; b.pathAt = 0; b.after = BState.Leaving; b.state = BState.Walking;
        }

        void Review(Basket b)
        {
            var d = ShopContent.Crowds[b.crowd];
            int stars = Math.Max(1, Math.Min(5, 1 + (int)(b.sat / 21f)));
            string text = stars >= 5 ? _r.Pick(new[] { "Always got what I need. Lovely staff.", "The best corner shop for miles.", "Great veg, fair prices, never a queue.", "A proper local shop." })
                : stars == 4 ? "Good little shop. " + (Worst() ?? "Handy.") : stars == 3 ? "Fine. " + (Worst() ?? "Does the job.") : "Not great. " + (Worst() ?? "I'll go to the supermarket.");
            Rec.reviews.Add(new Review { day = _s.day, stars = stars, author = ShopContent.FirstNames[_r.Range(0, ShopContent.FirstNames.Length)] + " " + ShopContent.LastInitials[_r.Range(0, ShopContent.LastInitials.Length)] + ".", segment = d.Name, text = text });
        }

        string Worst()
        {
            string k = null; int n = 0;
            foreach (var kv in _complaints) if (kv.Value > n) { n = kv.Value; k = kv.Key; }
            if (k == null) return null;
            if (k == "queue") return "The queue was ridiculous.";
            if (k == "prices") return "A bit dear.";
            if (k == "empty shelves") return "Half the shelves were empty.";
            if (k.StartsWith("no ")) return $"They don't even sell {k.Substring(3)}.";
            return null;
        }

        void Complain(string k) { _complaints.TryGetValue(k, out int n); _complaints[k] = n + 1; }

        static bool Move(ref float x, ref float y, float tx, float ty, float step)
        {
            float dx = tx - x, dy = ty - y, dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist <= step || dist < 1e-4f) { x = tx; y = ty; return true; }
            x += dx / dist * step; y += dy / dist * step; return false;
        }

        public ShopRecord Finish()
        {
            if (_late) ShelveDelivery();
            Rec.satisfaction = _satN > 0 ? _satSum / _satN : 0;
            StockLine best = null; foreach (var l in _s.stock) if (best == null || l.soldToday > best.soldToday) best = l;
            Rec.best = best != null && best.soldToday > 0 ? $"{ShopContent.Range(best.id).Name} ({best.soldToday} sold)" : null;
            return Rec;
        }
    }
}
