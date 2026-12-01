using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Rest.Sim
{
    public enum PState { Walking, AtDoor, Seated, Ordered, Eating, WantBill, Leaving, Gone }

    /// A party of diners (series task R3): wait at the door, get seated, order, eat each course, pay, leave.
    public sealed class Party
    {
        public int id, crowd, size;
        public PState state;
        public float x, y;
        public List<Cell> path; public int pathAt; public PState after;
        public float timer, waitDoor, waitOrder, waitFood;
        public int table = -1;                     // item uid
        public readonly List<Course> courses = new List<Course>();
        public int courseAt;                       // which of `courses` is next
        public readonly List<string> order = new List<string>();
        public float sat = 72, spent, quality; public int qN;
        public string note;
        public bool fed;                           // has a plate in front of them
    }

    public enum TaskKind { Seat, TakeOrder, Run, Bill }
    public sealed class WTask { public TaskKind kind; public Party p; public float made; }
    public sealed class Ticket { public Party p; public Course c; public float left; public bool ready; public float readyAt; }

    public sealed class Hand
    {
        public StaffMember m;
        public float x, y, tx, ty;
        public WTask task; public int step; public float busy;   // waiter: walking to the job, then doing it
        public Ticket cooking;
        public string doing = "";
    }

    /// One day of service (series task R3): lunch 12:00-15:00 and dinner 18:00-22:00, ticked in game minutes.
    public sealed class RestDay
    {
        public const float Speed = 1.3f;
        readonly RestGame _g; readonly RestState _s; readonly Rng _r;
        public float Minute = RestContent.LunchOpen;
        public readonly List<Party> Parties = new List<Party>();
        public readonly List<Hand> Staff = new List<Hand>();
        public readonly ServiceRecord Rec;
        readonly List<WTask> _tasks = new List<WTask>();
        readonly List<Ticket> _tickets = new List<Ticket>();
        readonly List<Party> _door = new List<Party>();
        readonly float[] _acc;
        readonly Dictionary<string, int> _complaints = new Dictionary<string, int>();
        PlacedItem _pass; Cell _passSpot;
        int _nextId = 1; float _satSum; int _satN; float _qSum; int _qN;
        public bool Between => Minute >= RestContent.LunchClose && Minute < RestContent.DinnerOpen;
        public bool Closed => Minute >= RestContent.Close && Parties.Count == 0;
        public bool InService => (Minute >= RestContent.LunchOpen && Minute < RestContent.LunchClose) || (Minute >= RestContent.DinnerOpen && Minute < RestContent.Close);

        public RestDay(RestGame g, Rng r)
        {
            _g = g; _s = g.S; _r = r;
            Rec = new ServiceRecord { day = _s.day, weather = _s.weather };
            for (int i = 0; i < RestContent.Crowds.Count; i++) Rec.crowdCounts.Add(0);
            _acc = new float[RestContent.Crowds.Count];
            _pass = _s.items.Find(i => Catalog.Item(i.id)?.Fn == ItemFn.Counter);
            if (_pass != null)
            {
                var sp = Layout.ServicePoints(_pass).FindAll(c => _g.L.InBounds(c) && _g.L.Walkable(c));
                if (sp.Count > 0) _passSpot = sp[sp.Count / 2];
            }
            foreach (var m in _s.staff)
                if (!m.OffOn(_s.DayOfWeek)) { var h = new Hand { m = m }; Home(h, Staff.Count); h.x = h.tx; h.y = h.ty; Staff.Add(h); }
        }

        public bool CanOpen(out string why)
        {
            why = null;
            if (_pass == null) { why = "You need the pass: where plates wait for a waiter."; return false; }
            if (!_s.items.Exists(i => i.id == "range")) { why = "You need a kitchen range."; return false; }
            if (!Staff.Exists(h => h.m.role == Roles.Chef)) { why = "Nobody's cooking. Hire a chef on the Staff tab."; return false; }
            if (!Staff.Exists(h => h.m.role == Roles.Waiter)) { why = "Nobody's serving. Hire a waiter on the Staff tab."; return false; }
            if (!_s.menu.Exists(m => m.on && RestContent.Dish(m.id).Course == Course.Main)) { why = "Put at least one main course on the menu."; return false; }
            if (!_s.items.Exists(i => Catalog.Item(i.id).Fn == ItemFn.Seat)) { why = "You need tables."; return false; }
            return true;
        }

        void Home(Hand h, int i)
        {
            if (h.m.role == Roles.Chef || h.m.role == Roles.Porter)
            {
                var ranges = _s.items.FindAll(it => it.id == "range" || it.id == "prep");
                var it0 = ranges.Count > 0 ? ranges[i % ranges.Count] : _pass;
                if (it0 != null) { var f = Layout.Facing(it0.rot); Layout.Size(Catalog.Item(it0.id), it0.rot, out int w, out int hh); h.tx = it0.x + (w - 1) / 2f + f.x * 0.9f + (h.m.role == Roles.Porter ? 1f : 0); h.ty = it0.y + (hh - 1) / 2f + f.y * 0.9f; }
                return;
            }
            h.tx = _passSpot.x + (i % 3 - 1) * 0.6f; h.ty = _passSpot.y - 0.3f;
        }

        // =====================================================================================

        public void Tick(float dt)
        {
            Minute += dt;
            // The quiet afternoon: once lunch has gone home, skip to dinner.
            if (Between && Parties.Count == 0) Minute = RestContent.DinnerOpen;
            if (InService) Arrivals(dt);
            Door(dt);
            Kitchen(dt);
            Waiters(dt);
            for (int i = Parties.Count - 1; i >= 0; i--) Step(Parties[i], dt);
            Parties.RemoveAll(p => p.state == PState.Gone);
            foreach (var h in Staff) Move(ref h.x, ref h.y, h.tx, h.ty, dt * 3f);
        }

        public float Expected(int c)
        {
            var d = RestContent.Crowds[c];
            float aware = 0.35f + 1.6f * _s.awareness[c];
            float rating = _s.reviewCount < 5 ? 1f : 0.65f + _s.rating / 9f;
            float weather = _s.weather == "Rain" ? 0.9f : 1f;
            return 34f * d.Share * aware * rating * d.Days[_s.DayOfWeek] * weather * (1f + 0.15f * _s.guideStars) * _g.DemandToday; // parties a day
        }
        public int ExpectedCovers() { float t = 0; for (int i = 0; i < RestContent.Crowds.Count; i++) { var d = RestContent.Crowds[i]; t += Expected(i) * (d.PartyMin + d.PartyMax) / 2f; } return (int)Math.Round(t); }

        void Arrivals(float dt)
        {
            bool lunch = Minute < RestContent.LunchClose;
            float span = lunch ? RestContent.LunchClose - RestContent.LunchOpen : RestContent.Close - RestContent.DinnerOpen;
            // A peak in the middle of each service.
            float mid = lunch ? 13f * 60 : 19.5f * 60;
            float peak = 1.4f - Math.Min(1f, Math.Abs(Minute - mid) / (span * 0.6f)) * 0.8f;
            for (int i = 0; i < RestContent.Crowds.Count; i++)
            {
                var d = RestContent.Crowds[i];
                float share = lunch ? d.Lunch : 1f - d.Lunch;
                _acc[i] += Expected(i) * share / span * peak * dt;
                while (_acc[i] >= 1f) { _acc[i] -= 1f; Arrive(i); }
            }
        }

        void Arrive(int c)
        {
            var d = RestContent.Crowds[c];
            if (_door.Count >= 4 && _r.Chance(0.7)) { Rec.turnedAway++; Complain("no tables"); return; }
            var p = new Party { id = _nextId++, crowd = c, size = _r.Range(d.PartyMin, d.PartyMax + 1), x = _g.L.Outside.x, y = -1.5f };
            p.courses.Add(Course.Main);
            if (_r.Chance(d.StarterP)) p.courses.Insert(0, Course.Starter);
            if (_r.Chance(d.DessertP)) p.courses.Add(Course.Dessert);
            Rec.parties++; Rec.covers += p.size; Rec.crowdCounts[c] += p.size;
            Parties.Add(p);
            _door.Add(p);
            WalkTo(p, _g.L.Door, PState.AtDoor);
        }

        // Seating: the smallest free table that fits the party, as soon as a waiter can show them over.
        void Door(float dt)
        {
            for (int i = _door.Count - 1; i >= 0; i--)
            {
                var p = _door[i];
                if (p.state != PState.AtDoor) continue;
                p.waitDoor += dt;
                if (p.waitDoor > RestContent.Crowds[p.crowd].Patience)
                {
                    _door.RemoveAt(i); p.sat = 15; p.note = "We waited ages at the door. Somewhere else, then."; Complain("waited at the door");
                    Rec.walkouts++; Leave(p, false);
                }
            }
            foreach (var p in _door.ToArray())
            {
                if (p.state != PState.AtDoor || p.table >= 0) continue;
                var t = FreeTable(p);
                if (t == null) break; // first come, first served
                p.table = t.uid;
                _door.Remove(p);
                var app = _g.L.Approaches(t);
                var cell = app.Count > 0 ? app[0] : _g.L.Door;
                WalkTo(p, cell, PState.Seated);
                p.sat -= Math.Max(0, p.waitDoor - 3f) * 3f;
            }
        }

        PlacedItem FreeTable(Party p)
        {
            PlacedItem best = null; int bestCap = int.MaxValue;
            foreach (var it in _s.items)
            {
                var d = Catalog.Item(it.id);
                if (d.Fn != ItemFn.Seat || d.Capacity < p.size || d.Capacity >= bestCap) continue;
                if (Parties.Exists(o => o.table == it.uid)) continue;
                best = it; bestCap = d.Capacity;
            }
            return best;
        }

        // The kitchen: chefs cook a course for a whole table at once, as many at a time as there are ranges.
        void Kitchen(float dt)
        {
            int ranges = _s.items.FindAll(i => i.id == "range").Count;
            bool prep = _s.items.Exists(i => i.id == "prep");
            bool porter = Staff.Exists(h => h.m.role == Roles.Porter);
            int cooking = 0; foreach (var h in Staff) if (h.cooking != null) cooking++;
            foreach (var h in Staff)
            {
                if (h.m.role != Roles.Chef) continue;
                if (h.cooking == null)
                {
                    if (cooking >= ranges) { h.doing = "Waiting for a free range"; continue; }
                    var t = _tickets.Find(x => !x.ready && !Staff.Exists(o => o.cooking == x));
                    if (t == null) { h.doing = ""; continue; }
                    h.cooking = t; cooking++;
                    float longest = 0; foreach (var id in t.p.order) { var dd = RestContent.Dish(id); if (dd.Course == t.c) longest = Math.Max(longest, dd.Cook); }
                    t.left = longest * (1f + 0.12f * (t.p.size - 1)) * (1.3f - h.m.skill / 40f) * (prep ? 0.85f : 1f) * (porter ? 1f : 1.15f);
                    h.doing = $"Cooking {RestContent.CourseNames[(int)t.c].ToLowerInvariant()} for table of {t.p.size}";
                }
                h.cooking.left -= dt;
                if (h.cooking.left > 0) continue;
                var done = h.cooking; h.cooking = null; cooking--; h.doing = "";
                Plate(done, h.m.skill);
            }
            _s.cleanliness = Math.Max(0, _s.cleanliness - dt * (porter ? 0.005f : 0.02f));
        }

        /// A course is ready at the pass: how good it is (the dishes, the cook, the ingredients), then a waiter runs it.
        void Plate(Ticket done, float skill)
        {
            done.ready = true; done.readyAt = Minute;
            foreach (var id in done.p.order) { var dd = RestContent.Dish(id); if (dd.Course != done.c) continue; float q = dd.Quality * (0.75f + skill / 40f) * (0.85f + 0.1f * _s.produce); done.p.quality += q; done.p.qN++; }
            _tasks.Add(new WTask { kind = TaskKind.Run, p = done.p, made = Minute });
        }

        // ---- Hands-on (shared timing bar): cook the next ticket on the pass yourself ----
        public int AssistWaiting { get { int n = 0; foreach (var t in _tickets) if (!t.ready && !Staff.Exists(o => o.cooking == t)) n++; return n; } }
        public string Assist(float quality)
        {
            var t = _tickets.Find(x => !x.ready && !Staff.Exists(o => o.cooking == x));
            if (t == null) return null;
            if (quality < 0.35f) return "Burnt it. That one goes back on the stove.";
            Plate(t, 6 + 14 * quality);
            string course = RestContent.CourseNames[(int)t.c].ToLowerInvariant();
            return quality >= 0.8f ? $"A beautiful {course} for table of {t.p.size}, straight to the pass." : $"The {course} for table of {t.p.size} is up.";
        }

        // Waiters take the oldest job: take an order, run plates from the pass, bring the bill.
        void Waiters(float dt)
        {
            foreach (var h in Staff)
            {
                if (h.m.role != Roles.Waiter) continue;
                if (h.task == null)
                {
                    if (_tasks.Count == 0) { Home(h, Staff.IndexOf(h)); h.doing = ""; continue; }
                    h.task = _tasks[0]; _tasks.RemoveAt(0); h.step = 0;
                    h.doing = h.task.kind switch { TaskKind.TakeOrder => "Taking an order", TaskKind.Run => "Running plates", TaskKind.Bill => "Bringing the bill", _ => "" };
                }
                var t = h.task;
                var tab = _s.Item(t.p.table);
                if (tab == null || t.p.state == PState.Leaving || t.p.state == PState.Gone) { h.task = null; continue; }
                var tc = TableCentre(tab);
                if (t.kind == TaskKind.Run && h.step == 0)
                {
                    h.tx = _passSpot.x; h.ty = _passSpot.y;
                    if (Near(h, h.tx, h.ty)) h.step = 1;
                    continue;
                }
                h.tx = tc.x + 0.6f; h.ty = tc.y - 0.6f;
                if (!Near(h, h.tx, h.ty)) continue;
                if (h.busy <= 0) h.busy = t.kind == TaskKind.TakeOrder ? 1.2f + 0.15f * t.p.size : 0.6f;
                h.busy -= dt * (0.7f + h.m.skill / 33f);
                if (h.busy > 0) continue;
                h.busy = 0; h.task = null;
                switch (t.kind)
                {
                    case TaskKind.TakeOrder: TakeOrder(t.p); break;
                    case TaskKind.Run: Serve(t.p); break;
                    case TaskKind.Bill: Pay(t.p); break;
                }
            }
        }

        static bool Near(Hand h, float x, float y) => Math.Abs(h.x - x) + Math.Abs(h.y - y) < 0.15f;
        static (float x, float y) TableCentre(PlacedItem it) { Layout.Size(Catalog.Item(it.id), it.rot, out int w, out int h); return (it.x + (w - 1) / 2f, it.y + (h - 1) / 2f); }

        void TakeOrder(Party p)
        {
            var d = RestContent.Crowds[p.crowd];
            p.sat -= Math.Max(0, p.waitOrder - 6f) * 2.5f;
            if (p.waitOrder > 10f) Complain("slow to take our order");
            float budget = d.Budget * (0.85f + 0.3f * _r.NextF());
            foreach (var c in p.courses)
            {
                for (int k = 0; k < p.size; k++)
                {
                    var opts = new List<MenuDish>(); var w = new List<float>();
                    foreach (var m in _s.menu)
                    {
                        if (!m.on) continue;
                        var dd = RestContent.Dish(m.id);
                        if (dd.Course != c || dd.UnlockDay > _s.day) continue;
                        float value = (float)Math.Pow(dd.Price / Math.Max(1f, m.price), 1.2f * d.PriceSense + 0.3f);
                        opts.Add(m); w.Add(value * (0.5f + dd.Quality / 100f * d.FoodieP));
                    }
                    if (opts.Count == 0) continue;
                    var pick = opts[_r.WeightedIndex(w)];
                    p.order.Add(pick.id);
                }
            }
            // Price against what they expected to spend a head.
            float bill = 0; foreach (var id in p.order) bill += _s.Menu(id).price;
            float perHead = bill / p.size;
            if (perHead > budget * 1.15f) { p.sat -= Math.Min(25f, (perHead / budget - 1f) * 60f * d.PriceSense); Complain("prices"); }
            else if (perHead < budget * 0.8f) p.sat += 5;
            p.state = PState.Ordered; p.waitFood = 0;
            NextCourse(p);
        }

        void NextCourse(Party p)
        {
            while (p.courseAt < p.courses.Count && !p.order.Exists(id => RestContent.Dish(id).Course == p.courses[p.courseAt])) p.courseAt++;
            if (p.courseAt >= p.courses.Count) { p.state = PState.WantBill; _tasks.Add(new WTask { kind = TaskKind.Bill, p = p, made = Minute }); return; }
            p.state = PState.Ordered; p.waitFood = 0;
            _tickets.Add(new Ticket { p = p, c = p.courses[p.courseAt] });
        }

        void Serve(Party p)
        {
            _tickets.RemoveAll(t => t.p == p && t.ready);
            var d = RestContent.Crowds[p.crowd];
            float allow = p.courses[p.courseAt] == Course.Main ? 18f : 10f;
            if (p.waitFood > allow) { p.sat -= (p.waitFood - allow) * 1.6f; Complain("slow kitchen"); }
            foreach (var id in p.order) if (RestContent.Dish(id).Course == p.courses[p.courseAt]) { var m = _s.Menu(id); m.soldToday++; Rec.courses++; }
            p.fed = true; p.state = PState.Eating; p.timer = d.Linger * (0.8f + 0.4f * _r.NextF());
            Rec.courses += 0;
        }

        void Pay(Party p)
        {
            var d = RestContent.Crowds[p.crowd];
            float bill = 0, cost = 0;
            foreach (var id in p.order) { bill += _s.Menu(id).price; cost += RestContent.Dish(id).Cost * (0.85f + 0.15f * _s.produce); }
            float drinks = p.size * (d.Budget > 35 ? 7.5f : 4.5f);
            // Stock, plus the running cost of each cover: linen, energy, breakages, card fees.
            Rec.takings += bill + drinks; Rec.cogs += cost + drinks * 0.3f + p.size * 3.5f; p.spent = bill + drinks;
            // The food itself, then the room.
            if (p.qN > 0) { float q = p.quality / p.qN; _qSum += q * p.size; _qN += p.size; p.sat += (q - 62f) * (0.25f + 0.45f * d.FoodieP); if (q < 55) Complain("the food"); }
            Ambience(p, d);
            Leave(p, true);
        }

        void Ambience(Party p, Diners d)
        {
            var tab = _s.Item(p.table);
            if (tab != null) p.sat += Catalog.Item(tab.id).Comfort * 1.2f * (0.5f + Math.Max(d.Romance, d.Family));
            int decor = 0; bool candles = false;
            foreach (var it in _s.items) { var dd = Catalog.Item(it.id); if (dd.Fn == ItemFn.Decor) decor += Math.Max(1, dd.Comfort); if (it.id == "candles") candles = true; }
            p.sat += Math.Min(14, decor) * 0.8f;
            if (candles) p.sat += 6 * d.Romance;
            p.sat += _s.music == 1 ? 4f + 3f * d.Romance : _s.music == 2 ? 5f * (1f - d.Romance) - 3f * d.Romance : -2f;
            p.sat += (_s.cleanliness - 70f) * 0.25f;
            if (_s.cleanliness < 45) Complain("a grubby room");
            if (!_s.items.Exists(i => Catalog.Item(i.id).Fn == ItemFn.Toilet)) { p.sat -= 10; Complain("no toilets"); }
        }

        void Step(Party p, float dt)
        {
            switch (p.state)
            {
                case PState.Walking:
                    if (p.path == null || p.pathAt >= p.path.Count) { Arrived(p); break; }
                    var c = p.path[p.pathAt];
                    if (Move(ref p.x, ref p.y, c.x, c.y, Speed * dt)) p.pathAt++;
                    break;
                case PState.Seated: p.waitOrder += dt; break;
                case PState.Ordered: p.waitFood += dt; break;
                case PState.Eating:
                    p.timer -= dt;
                    if (p.timer <= 0) { p.fed = false; p.courseAt++; NextCourse(p); }
                    break;
                case PState.Leaving:
                    if (Move(ref p.x, ref p.y, _g.L.Outside.x + (p.id % 2 == 0 ? 3 : -3), -1.5f, Speed * dt)) p.state = PState.Gone;
                    break;
            }
        }

        void Arrived(Party p)
        {
            if (p.after == PState.Seated)
            {
                p.state = PState.Seated;
                var tab = _s.Item(p.table);
                if (tab != null) { var (cx, cy) = TableCentre(tab); p.x = cx; p.y = cy; }
                _tasks.Add(new WTask { kind = TaskKind.TakeOrder, p = p, made = Minute });
                return;
            }
            p.state = p.after;
        }

        void WalkTo(Party p, Cell c, PState then)
        {
            var from = new Cell((int)Math.Round(p.x), (int)Math.Round(p.y));
            if (from.y < 0) from = _g.L.Outside;
            p.path = _g.L.Path(from, c) ?? new List<Cell> { c }; p.pathAt = 0; p.after = then; p.state = PState.Walking;
        }

        void Leave(Party p, bool counts)
        {
            p.sat = Math.Max(0, Math.Min(100, p.sat));
            _satSum += p.sat * p.size; _satN += p.size;
            float aw = counts ? (p.sat >= 68 ? 0.012f : p.sat < 42 ? -0.01f : 0.002f) : -0.008f;
            _s.awareness[p.crowd] = Math.Max(0, Math.Min(1, _s.awareness[p.crowd] + aw));
            if (counts && _r.Chance(0.3)) Review(p);
            _door.Remove(p);
            p.table = -1; p.fed = false;
            p.path = null;
            WalkTo(p, _g.L.Outside, PState.Leaving);
        }

        void Review(Party p)
        {
            var d = RestContent.Crowds[p.crowd];
            int stars = p.sat >= 90 ? 5 : p.sat >= 76 ? 4 : p.sat >= 58 ? 3 : p.sat >= 40 ? 2 : 1; // restaurant critics are harder to please
            string text = stars >= 5 ? _r.Pick(new[] { "Faultless from start to finish.", "The best meal we've had in months.", "Book now. Thank us later.", "Every plate was a joy." })
                : stars == 4 ? "Lovely evening. " + (Worst() == null ? "We'll be back." : Worst())
                : stars == 3 ? "Decent. " + (Worst() ?? "Nothing memorable.") : "Disappointing. " + (Worst() ?? "Won't return.");
            Rec.reviews.Add(new Review { day = _s.day, stars = stars, author = RestContent.FirstNames[_r.Range(0, RestContent.FirstNames.Length)] + " " + RestContent.LastInitials[_r.Range(0, RestContent.LastInitials.Length)] + ".", segment = d.Name, text = text });
        }

        string Worst()
        {
            string k = null; int n = 0;
            foreach (var kv in _complaints) if (kv.Value > n) { n = kv.Value; k = kv.Key; }
            return k switch
            {
                "waited at the door" => "We waited too long for a table.",
                "no tables" => "Fully booked when we turned up.",
                "slow to take our order" => "It took an age to order.",
                "slow kitchen" => "The kitchen was slow.",
                "prices" => "Pricey for what it was.",
                "the food" => "The food let it down.",
                "a grubby room" => "The room needed a clean.",
                "no toilets" => "No toilets!",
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

        public ServiceRecord Finish()
        {
            Rec.satisfaction = _satN > 0 ? _satSum / _satN : 0;
            Rec.foodScore = _qN > 0 ? _qSum / _qN : 0;
            string best = null; int bestN = 0;
            foreach (var m in _s.menu) if (m.soldToday > bestN) { bestN = m.soldToday; best = m.id; }
            Rec.best = best != null ? $"{RestContent.Dish(best).Name} ({bestN} sold)" : null;
            Rec.worst = Worst();
            return Rec;
        }
    }
}
