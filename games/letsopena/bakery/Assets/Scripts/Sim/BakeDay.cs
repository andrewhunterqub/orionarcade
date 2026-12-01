using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Bake.Sim
{
    public enum SState { Walking, Queue, Paying, Leaving, Gone }

    public sealed class Shopper
    {
        public int id, crowd;
        public SState state;
        public float x, y;
        public List<Cell> path; public int pathAt; public SState after;
        public float queued, sat = 70;
        public readonly List<string> bought = new List<string>();
        public bool holding;
    }

    public sealed class Worker
    {
        public StaffMember m;
        public float x, y, tx, ty;
        public string doing = "";
    }

    /// A bakery day (series tasks B2-B3): the bake from 04:00 (the plan, limited by ovens and bakers), the
    /// wholesale run at 07:00, then the shop until 15:00, with what's left marked down or wasted.
    public sealed class BakeDay
    {
        public const float Speed = 1.25f;
        readonly BakeGame _g; readonly BakeState _s; readonly Rng _r;
        public float Minute = BakeContent.BakeStart;
        public readonly List<Shopper> Shoppers = new List<Shopper>();
        public readonly List<Worker> Staff = new List<Worker>();
        public readonly BakeRecord Rec;
        readonly List<Shopper> _queue = new List<Shopper>();
        readonly float[] _acc;
        List<Cell> _line; Cell _till;
        PlacedItem _counter;
        Shopper _paying; float _payLeft;
        float _satSum; int _satN; float _quality;
        readonly Dictionary<string, int> _complaints = new Dictionary<string, int>();
        public bool Baking => Minute < BakeContent.Open;
        public bool Closed => Minute >= BakeContent.Close && Shoppers.Count == 0;
        public bool LastOrders => Minute >= BakeContent.Close;
        public string BakeNote;               // what the ovens couldn't fit

        public BakeDay(BakeGame g, Rng r)
        {
            _g = g; _s = g.S; _r = r;
            Rec = new BakeRecord { day = _s.day, weather = _s.weather };
            _acc = new float[BakeContent.Crowds.Count];
            _counter = _s.items.Find(i => Catalog.Item(i.id)?.Fn == ItemFn.Counter);
            if (_counter != null)
            {
                var sp = Layout.ServicePoints(_counter).FindAll(c => _g.L.InBounds(c) && _g.L.Walkable(c));
                if (sp.Count > 0)
                {
                    _till = sp[sp.Count / 2];
                    var path = _g.L.Path(_g.L.Door, _till);
                    _line = new List<Cell> { _till };
                    if (path != null) for (int i = path.Count - 2; i >= 0; i--) _line.Add(path[i]);
                    _line.Add(_g.L.Door);
                }
            }
            foreach (var m in _s.staff) if (!m.OffOn(_s.DayOfWeek) && Catalog.Role(m.role).WorksService) { var w = new Worker { m = m }; Home(w, Staff.Count, true); w.x = w.tx; w.y = w.ty; Staff.Add(w); }
        }

        // ---- The bake ----

        /// Oven and baker minutes needed for the plan, against what the bakehouse has (04:00 to 07:00).
        public static void Capacity(BakeState s, out float ovenNeed, out float ovenHave, out float handsNeed, out float handsHave)
        {
            int ovens = s.items.FindAll(i => i.id == "oven").Count;
            bool mixer = s.items.Exists(i => i.id == "mixer");
            ovenHave = ovens * 3 * 180f; // three decks, a tray on each
            handsHave = 0;
            foreach (var m in s.staff) if (m.role == Roles.Baker && !m.OffOn(s.DayOfWeek)) handsHave += 180f * (0.75f + m.skill / 40f);
            ovenNeed = 0; handsNeed = 0;
            foreach (var l in s.lines)
            {
                if (l.plan <= 0) continue;
                var b = BakeContent.Bake(l.id);
                float trays = (float)Math.Ceiling(l.plan / (float)b.PerTray);
                ovenNeed += trays * b.Bake;
                handsNeed += trays * (mixer ? 6f : 9f);
            }
        }

        public bool CanOpen(out string why)
        {
            why = null;
            if (_counter == null || _line == null) { why = "You need a shop counter customers can reach."; return false; }
            if (!_s.items.Exists(i => i.id == "oven")) { why = "You need an oven."; return false; }
            if (!_s.staff.Exists(m => m.role == Roles.Baker && !m.OffOn(_s.DayOfWeek))) { why = "Nobody's baking. Hire a baker on the Staff tab."; return false; }
            int planned = 0; foreach (var l in _s.lines) planned += Math.Max(0, l.plan);
            if (planned == 0) { why = "Plan a bake first, on the Bake tab."; return false; }
            return true;
        }

        /// Bakes the plan, in plan order, as far as the ovens and bakers allow. Costs are paid for what's baked.
        public void DoBake()
        {
            Capacity(_s, out float ovenNeed, out float ovenHave, out float handsNeed, out float handsHave);
            float fit = Math.Min(1f, Math.Min(ovenNeed > 0 ? ovenHave / ovenNeed : 1f, handsNeed > 0 ? handsHave / handsNeed : 1f));
            if (fit < 0.999f) BakeNote = ovenHave / Math.Max(1, ovenNeed) < handsHave / Math.Max(1, handsNeed) ? "The ovens couldn't fit the whole plan" : "Not enough hands to bake the whole plan";
            float skill = 0; int bakers = 0;
            foreach (var m in _s.staff) if (m.role == Roles.Baker && !m.OffOn(_s.DayOfWeek)) { skill += m.skill; bakers++; }
            skill = bakers > 0 ? skill / bakers : 8;
            bool prover = _s.items.Exists(i => i.id == "prover");
            float q = 0; int n = 0;
            foreach (var l in _s.lines)
            {
                l.baked = (int)Math.Floor(Math.Max(0, l.plan) * fit); l.sold = 0; l.wholesale = 0; l.left = l.baked;
                if (l.baked == 0) continue;
                var b = BakeContent.Bake(l.id);
                Rec.baked += l.baked; Rec.cogs += l.baked * b.Cost;
                float lq = 48 + skill * 1.6f + (b.Proved && prover ? 10 : 0);
                q += lq * l.baked; n += l.baked;
            }
            _quality = n > 0 ? q / n : 60; Rec.quality = _quality;
            Wholesale();
        }

        // ---- Wholesale at 07:00: the driver takes the standing orders; short deliveries upset them ----
        void Wholesale()
        {
            bool driver = _s.staff.Exists(m => m.role == Roles.Driver);
            for (int i = 0; i < _s.wholesale.Count; i++)
            {
                var c = BakeContent.Wholesale.Find(x => x.Id == _s.wholesale[i]);
                if (c == null) continue;
                var l = _s.Line(c.Item);
                int qty = driver ? Math.Min(c.Qty, l?.left ?? 0) : 0;
                if (l != null) { l.left -= qty; l.wholesale = qty; }
                Rec.wholesale += qty * c.Price;
                while (_s.wholesaleMisses.Count <= i) _s.wholesaleMisses.Add(0);
                if (qty < c.Qty)
                {
                    _s.wholesaleMisses[i]++;
                    Rec.moments.Add(driver ? $"{c.Name} got {qty} of their {c.Qty} {BakeContent.Bake(c.Item).Name.ToLowerInvariant()}s. They're not pleased." : $"No driver: {c.Name}'s order didn't go out.");
                }
                else _s.wholesaleMisses[i] = Math.Max(0, _s.wholesaleMisses[i] - 1);
            }
            for (int i = _s.wholesale.Count - 1; i >= 0; i--)
                if (i < _s.wholesaleMisses.Count && _s.wholesaleMisses[i] >= 3)
                {
                    var c = BakeContent.Wholesale.Find(x => x.Id == _s.wholesale[i]);
                    Rec.moments.Add($"{c?.Name ?? "A customer"} has cancelled their standing order after too many short deliveries.");
                    _s.wholesaleLost.Add(_s.wholesale[i]); _s.wholesale.RemoveAt(i); _s.wholesaleMisses.RemoveAt(i);
                }
        }

        void Home(Worker w, int i, bool baking)
        {
            if (baking && w.m.role == Roles.Baker)
            {
                var ovens = _s.items.FindAll(it => it.id == "oven" || it.id == "mixer" || it.id == "prover");
                if (ovens.Count > 0) { var it = ovens[i % ovens.Count]; var f = Layout.Facing(it.rot); Layout.Size(Catalog.Item(it.id), it.rot, out int ww, out int hh); w.tx = it.x + (ww - 1) / 2f + f.x * 0.9f; w.ty = it.y + (hh - 1) / 2f + f.y * 0.9f; return; }
            }
            if (_counter == null) { w.tx = 1; w.ty = _s.gridH - 2; return; }
            Layout.Size(Catalog.Item(_counter.id), _counter.rot, out int cw, out int ch);
            var fc = Layout.Facing(_counter.rot);
            float bx = _counter.x + (cw - 1) / 2f - fc.x * (fc.x != 0 ? (cw + 1) / 2f : 0);
            float by = _counter.y + (ch - 1) / 2f - fc.y * (fc.y != 0 ? (ch + 1) / 2f : 0);
            w.tx = bx + (fc.y != 0 ? (i % 3 - 1) * 0.9f : 0); w.ty = by + (fc.x != 0 ? (i % 3 - 1) * 0.9f : 0);
        }

        // ---- The shop ----

        public void Tick(float dt)
        {
            bool wasBaking = Baking;
            Minute += Baking ? dt * 3f : dt; // the bake goes by quickly
            if (wasBaking && !Baking)
            {
                DoBake();
                for (int i = 0; i < Staff.Count; i++) Home(Staff[i], i, false);
            }
            if (Baking) { foreach (var w in Staff) { if (w.m.role == Roles.Baker) w.doing = "Baking"; Move(ref w.x, ref w.y, w.tx, w.ty, dt * 3f); } return; }
            if (!LastOrders) Arrivals(dt);
            Till(dt);
            for (int i = Shoppers.Count - 1; i >= 0; i--) Step(Shoppers[i], dt);
            Shoppers.RemoveAll(s => s.state == SState.Gone);
            foreach (var w in Staff) Move(ref w.x, ref w.y, w.tx, w.ty, dt * 3f);
        }

        public float Expected(int c)
        {
            var d = BakeContent.Crowds[c];
            float aware = 0.35f + 1.6f * _s.awareness[c];
            float rating = _s.reviewCount < 5 ? 1f : 0.7f + _s.rating / 10f;
            float weather = _s.weather == "Rain" ? 0.85f : _s.weather == "Sunny" ? 1.05f : 1f;
            return 200f * d.Share * aware * rating * d.Days[_s.DayOfWeek] * weather * _g.DemandToday;
        }
        public int ExpectedTotal() { float t = 0; for (int i = 0; i < BakeContent.Crowds.Count; i++) t += Expected(i); return (int)Math.Round(t); }

        void Arrivals(float dt)
        {
            int hour = Math.Max(0, Math.Min(7, (int)(Minute - BakeContent.Open) / 60));
            for (int i = 0; i < BakeContent.Crowds.Count; i++)
            {
                var d = BakeContent.Crowds[i];
                float hw = 0; foreach (var v in d.Hours) hw += v;
                _acc[i] += Expected(i) * d.Hours[hour] / hw / 60f * dt;
                while (_acc[i] >= 1f) { _acc[i] -= 1f; Arrive(i); }
            }
        }

        void Arrive(int c)
        {
            if (_line == null) return;
            if (_queue.Count >= _line.Count + 2 && _r.Chance(0.8)) { Rec.walkouts++; Complain("queue out of the door"); return; }
            var s = new Shopper { id = Rec.customers + 1, crowd = c, x = _g.L.Outside.x, y = -1.5f };
            Rec.customers++;
            Shoppers.Add(s); _queue.Add(s);
            WalkTo(s, Spot(_queue.Count - 1), SState.Queue);
        }

        Cell Spot(int i) => _line[Math.Min(i, _line.Count - 1)];

        Worker TillWorker()
        {
            Worker best = null;
            foreach (var w in Staff) if (w.m.role == Roles.Counter) return w; else if (w.m.role == Roles.Baker && best == null) best = w;
            return best;
        }

        void Till(float dt)
        {
            foreach (var q in _queue) q.queued += dt;
            for (int i = _queue.Count - 1; i >= 0; i--)
            {
                var q = _queue[i];
                if (q == _paying) continue;
                if (q.queued > BakeContent.Crowds[q.crowd].Patience * (i == 0 ? 1.5f : 1f) + 2f) { _queue.RemoveAt(i); q.sat = 15; Complain("slow queue"); Rec.walkouts++; Leave(q, false); }
            }
            for (int i = 0; i < _queue.Count; i++) if (_queue[i].state == SState.Queue) { var sp = Spot(i); if (Math.Abs(_queue[i].x - sp.x) + Math.Abs(_queue[i].y - sp.y) > 0.6f) WalkTo(_queue[i], sp, SState.Queue); }
            if (_paying == null)
            {
                if (_queue.Count == 0 || _queue[0].state != SState.Queue) return;
                if (Math.Abs(_queue[0].x - _till.x) + Math.Abs(_queue[0].y - _till.y) > 0.6f) return;
                var w = TillWorker(); if (w == null) return;
                _paying = _queue[0]; _paying.state = SState.Paying;
                _payLeft = (w.m.role == Roles.Counter ? 0.55f : 0.8f) * (1.25f - w.m.skill / 40f);
                w.doing = "Serving";
                return;
            }
            _payLeft -= dt;
            if (_payLeft > 0) return;
            var s = _paying; _paying = null; _queue.Remove(s);
            Buy(s);
        }

        // ---- Hands-on (shared timing bar): serve the next in the queue yourself ----
        public int AssistWaiting { get { int n = 0; foreach (var q in _queue) if (q != _paying && q.state == SState.Queue) n++; return n; } }
        public string Assist(float quality)
        {
            var q = _queue.Find(x => x != _paying && x.state == SState.Queue);
            if (q == null) return null;
            if (quality < 0.35f) { q.sat -= 4; return "You drop the tongs. They wait a bit longer."; }
            _queue.Remove(q); q.sat += 8 * quality;
            Buy(q);
            return quality >= 0.8f ? "Served with a smile and a broken biscuit for the little one." : "Served.";
        }

        void Buy(Shopper s)
        {
            var d = BakeContent.Crowds[s.crowd];
            int want = _r.Range(d.ItemsMin, d.ItemsMax + 1);
            bool late = Minute >= 13 * 60 && _s.markdown;
            int shelves = _s.items.FindAll(i => i.id == "shelves").Count;
            int missed = 0;
            for (int k = 0; k < want; k++)
            {
                // What they'd like most, then whether it's left.
                var opts = new List<BakeLine>(); var w = new List<float>();
                foreach (var l in _s.lines)
                {
                    var b = BakeContent.Bake(l.id);
                    if (b.UnlockDay > _s.day) continue;
                    float price = late ? l.price * 0.5f : l.price;
                    float value = (float)Math.Pow(b.Price / Math.Max(0.3f, price), 1.2f * d.PriceSense + 0.3f);
                    opts.Add(l); w.Add(d.Prefs[(int)b.Kind] * value * (b.Kind == Kind.Bread ? 1f + 0.1f * shelves : 1f));
                }
                if (opts.Count == 0) break;
                var pick = opts[_r.WeightedIndex(w)];
                if (pick.left <= 0)
                {
                    // Sold out: try something else of the same kind, else go without.
                    var kind = BakeContent.Bake(pick.id).Kind;
                    pick = _s.lines.Find(l => l.left > 0 && BakeContent.Bake(l.id).Kind == kind && BakeContent.Bake(l.id).UnlockDay <= _s.day);
                    if (pick == null) { missed++; continue; }
                }
                float paid = late ? pick.price * 0.5f : pick.price;
                pick.left--; pick.sold++;
                Rec.takings += paid; Rec.sold++;
                s.bought.Add(pick.id);
                var bd = BakeContent.Bake(pick.id);
                float pi = paid / bd.Price;
                s.sat -= Math.Max(0, pi - 1f) * 45f * d.PriceSense;
            }
            if (missed > 0) { s.sat -= 12 * missed; Complain("sold out"); Rec.disappointed++; if (Rec.soldOut == null) Rec.soldOut = Minute < 12 * 60 ? "before noon" : "after noon"; }
            if (s.bought.Count == 0) { s.sat = Math.Min(s.sat, 25); Leave(s, false); return; }
            Rec.served++;
            s.sat += (_quality - 70f) * 0.5f;
            s.sat -= Math.Max(0, s.queued - BakeContent.Crowds[s.crowd].Patience * 0.5f) * 3f;
            int decor = 0; foreach (var it in _s.items) { var dd = Catalog.Item(it.id); if (dd.Fn == ItemFn.Decor) decor += Math.Max(1, dd.Comfort); }
            s.sat += Math.Min(10, decor * 1.5f);
            s.holding = true;
            Leave(s, true);
        }

        void Step(Shopper s, float dt)
        {
            if (s.state == SState.Walking)
            {
                if (s.path == null || s.pathAt >= s.path.Count) { s.state = s.after; return; }
                var c = s.path[s.pathAt];
                if (Move(ref s.x, ref s.y, c.x, c.y, Speed * dt)) s.pathAt++;
            }
            else if (s.state == SState.Leaving)
            {
                if (Move(ref s.x, ref s.y, _g.L.Outside.x + (s.id % 2 == 0 ? 3 : -3), -1.5f, Speed * dt)) s.state = SState.Gone;
            }
        }

        void WalkTo(Shopper s, Cell c, SState then)
        {
            var from = new Cell((int)Math.Round(s.x), (int)Math.Round(s.y));
            if (from.y < 0) from = _g.L.Outside;
            s.path = _g.L.Path(from, c) ?? new List<Cell> { c }; s.pathAt = 0; s.after = then; s.state = SState.Walking;
        }

        void Leave(Shopper s, bool counts)
        {
            s.sat = Math.Max(0, Math.Min(100, s.sat));
            _satSum += s.sat; _satN++;
            float aw = counts ? (s.sat >= 65 ? 0.0045f : s.sat < 40 ? -0.004f : 0.001f) : -0.003f;
            _s.awareness[s.crowd] = Math.Max(0, Math.Min(1, _s.awareness[s.crowd] + aw));
            if (counts && _r.Chance(1.0 / 16)) Review(s);
            _queue.Remove(s);
            s.path = null;
            var o = _g.L.Outside; s.path = _g.L.Path(new Cell((int)Math.Round(s.x), (int)Math.Round(s.y)), o) ?? new List<Cell> { o }; s.pathAt = 0; s.after = SState.Leaving; s.state = SState.Walking;
        }

        void Review(Shopper s)
        {
            var d = BakeContent.Crowds[s.crowd];
            int stars = Math.Max(1, Math.Min(5, 1 + (int)(s.sat / 21f)));
            string text = stars >= 5 ? _r.Pick(new[] { "The sourdough is worth the queue.", "Best croissants in town, no contest.", "Warm bread at 7am. Heaven.", "Friendly, fresh and fair prices." })
                : stars == 4 ? "Lovely bakery. " + (Worst() ?? "Will be back.") : stars == 3 ? "Fine. " + (Worst() ?? "Nothing special.") : "Disappointing. " + (Worst() ?? "Won't rush back.");
            Rec.reviews.Add(new Review { day = _s.day, stars = stars, author = BakeContent.FirstNames[_r.Range(0, BakeContent.FirstNames.Length)] + " " + BakeContent.LastInitials[_r.Range(0, BakeContent.LastInitials.Length)] + ".", segment = d.Name, text = text });
        }

        string Worst()
        {
            string k = null; int n = 0;
            foreach (var kv in _complaints) if (kv.Value > n) { n = kv.Value; k = kv.Key; }
            return k switch { "sold out" => "Sold out of what I wanted.", "slow queue" => "The queue barely moved.", "queue out of the door" => "Queue out of the door.", _ => null };
        }

        void Complain(string k) { _complaints.TryGetValue(k, out int n); _complaints[k] = n + 1; }

        static bool Move(ref float x, ref float y, float tx, float ty, float step)
        {
            float dx = tx - x, dy = ty - y, dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist <= step || dist < 1e-4f) { x = tx; y = ty; return true; }
            x += dx / dist * step; y += dy / dist * step; return false;
        }

        public BakeRecord Finish()
        {
            Rec.satisfaction = _satN > 0 ? _satSum / _satN : 0;
            foreach (var l in _s.lines) Rec.wasted += Math.Max(0, l.left);
            BakeLine best = null; foreach (var l in _s.lines) if (best == null || l.sold > best.sold) best = l;
            Rec.best = best != null && best.sold > 0 ? $"{BakeContent.Bake(best.id).Name} ({best.sold} sold)" : null;
            if (BakeNote != null) Rec.moments.Insert(0, BakeNote + ".");
            return Rec;
        }
    }
}
