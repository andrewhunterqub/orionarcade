using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Gym.Sim
{
    public enum VState { Walking, Waiting, Working, Leaving, Gone }

    /// One member's visit (series task Y2): check in, find a free piece of kit (or a class), work out, change, go.
    public sealed class Visit
    {
        public int id, crowd;
        public VState state;
        public float x, y;
        public List<Cell> path; public int pathAt; public VState after;
        public Workout want; public int kit = -1, slot; public float timer, waited;
        public int done;               // workouts done this visit (some do two)
        public float sat = 70;
        public float faceX, faceY;
    }

    public sealed class Coach
    {
        public StaffMember m;
        public float x, y, tx, ty;
        public string doing = "";
    }

    /// A day at the gym (series tasks Y2-Y3), 06:00 to 22:00.
    public sealed class GymDay
    {
        public const float Speed = 1.4f;
        public static readonly float[] ClassStarts = { 7 * 60, 12.5f * 60, 18 * 60, 19.5f * 60 };
        readonly GymGame _g; readonly GymState _s; readonly Rng _r;
        public float Minute = GymContent.Open;
        public readonly List<Visit> Visits = new List<Visit>();
        public readonly List<Coach> Staff = new List<Coach>();
        public readonly GymRecord Rec;
        readonly float[] _acc;
        readonly Dictionary<int, Visit[]> _use = new Dictionary<int, Visit[]>();   // kit uid -> who's on each place
        readonly float[] _satSum = new float[6]; readonly int[] _satN = new int[6];
        readonly Dictionary<string, int> _complaints = new Dictionary<string, int>();
        readonly int[] _byHour = new int[16];
        bool _instructor;
        public bool Closed => Minute >= GymContent.Close && Visits.Count == 0;
        public bool LastOrders => Minute >= GymContent.Close - 30;

        public GymDay(GymGame g, Rng r)
        {
            _g = g; _s = g.S; _r = r;
            Rec = new GymRecord { day = _s.day, weather = _s.weather, members = _s.MembersTotal() };
            _acc = new float[GymContent.Crowds.Count];
            foreach (var it in _s.items) { var w = GymContent.WorkoutOf(it.id); if (w != null) _use[it.uid] = new Visit[Math.Max(1, Catalog.Item(it.id).Capacity)]; }
            foreach (var m in _s.staff)
            {
                if (m.OffOn(_s.DayOfWeek) || !Catalog.Role(m.role).WorksService) continue;
                var c = new Coach { m = m };
                Home(c, Staff.Count); c.x = c.tx; c.y = c.ty; Staff.Add(c);
                if (m.role == Roles.Instructor) _instructor = true;
            }
        }

        void Home(Coach c, int i)
        {
            if (c.m.role == Roles.Desk)
            {
                var desk = _s.items.Find(it => it.id == "desk");
                if (desk != null) { var f = Layout.Facing(desk.rot); c.tx = desk.x + 1 - f.x; c.ty = desk.y - f.y; return; }
            }
            if (c.m.role == Roles.Instructor)
            {
                var st = _s.items.Find(it => it.id == "studio");
                if (st != null) { c.tx = st.x + 1; c.ty = st.y + 2; return; }
            }
            c.tx = 1 + i * 1.2f; c.ty = _s.gridH - 2;
        }

        public bool CanOpen(out string why)
        {
            why = null;
            if (!_s.items.Exists(i => i.id == "desk")) { why = "You need a front desk."; return false; }
            if (!_s.items.Exists(i => GymContent.WorkoutOf(i.id) != null)) { why = "You need some kit."; return false; }
            if (!Staff.Exists(c => c.m.role == Roles.Desk)) { why = "Nobody's on the front desk. Hire someone on the Staff tab."; return false; }
            return true;
        }

        public float ClassOn(float minute)
        {
            for (int i = 0; i < ClassStarts.Length; i++) if (_s.classTimes[i] && minute >= ClassStarts[i] - 10 && minute < ClassStarts[i] + 45) return ClassStarts[i];
            return -1;
        }

        public void Tick(float dt)
        {
            Minute += dt;
            if (!LastOrders) Arrivals(dt);
            for (int i = Visits.Count - 1; i >= 0; i--) Step(Visits[i], dt);
            Visits.RemoveAll(v => v.state == VState.Gone);
            int hour = Math.Max(0, Math.Min(15, (int)(Minute - GymContent.Open) / 60));
            int inside = 0; foreach (var v in Visits) if (v.state == VState.Working || v.state == VState.Waiting) inside++;
            _byHour[hour] = Math.Max(_byHour[hour], inside);
            foreach (var c in Staff)
            {
                if (c.m.role == Roles.Trainer)
                {
                    // Trainers follow a client round the floor.
                    var client = Visits.Find(v => v.state == VState.Working && v.want != Workout.Class && v.id % 4 == c.m.uid % 4);
                    if (client != null) { c.tx = client.x + 0.8f; c.ty = client.y; c.doing = "With a client"; } else { Home(c, Staff.IndexOf(c)); c.doing = ""; }
                }
                if (c.m.role == Roles.Instructor) c.doing = ClassOn(Minute) > 0 ? "Teaching a class" : "";
                Move(ref c.x, ref c.y, c.tx, c.ty, dt * 2f);
            }
        }

        public float Expected(int c)
        {
            var d = GymContent.Crowds[c];
            float weekend = _s.DayOfWeek >= 5 ? 0.75f : 1.05f;
            float january = GymContent.January(_s.day) ? 1.2f : 1f;
            return _s.members[c] * d.Visits / 7f * weekend * january * _g.DemandToday;
        }
        public int ExpectedTotal() { float t = 0; for (int i = 0; i < GymContent.Crowds.Count; i++) t += Expected(i); return (int)Math.Round(t); }

        void Arrivals(float dt)
        {
            int hour = Math.Max(0, Math.Min(15, (int)(Minute - GymContent.Open) / 60));
            for (int i = 0; i < GymContent.Crowds.Count; i++)
            {
                var d = GymContent.Crowds[i];
                float hw = 0; foreach (var v in d.Hours) hw += v;
                _acc[i] += Expected(i) * d.Hours[hour] / hw / 60f * dt;
                while (_acc[i] >= 1f) { _acc[i] -= 1f; Arrive(i); }
            }
        }

        void Arrive(int c)
        {
            var d = GymContent.Crowds[c];
            var v = new Visit { id = Rec.visits + 1, crowd = c, x = _g.L.Outside.x, y = -1.5f };
            Rec.visits++;
            // Class-goers aim for a class if one's on (or about to be) and there's an instructor.
            float classAt = ClassOn(Minute);
            float wC = d.Cardio, wW = d.Weights, wK = (_instructor && classAt > 0 && _s.items.Exists(i => i.id == "studio")) ? d.Classes * 2f : 0f;
            if (d.Classes > 0.5f && wK == 0) Complain("no class on");
            float pick = _r.NextF() * (wC + wW + wK);
            v.want = pick < wC ? Workout.Cardio : pick < wC + wW ? Workout.Weights : Workout.Class;
            Visits.Add(v);
            FindKit(v);
        }

        void FindKit(Visit v)
        {
            // The nearest free place on the right kind of kit.
            int best = -1, bestSlot = 0; float bestD = float.MaxValue;
            foreach (var kv in _use)
            {
                var it = _s.Item(kv.Key);
                if (it == null || GymContent.WorkoutOf(it.id) != v.want) continue;
                for (int k = 0; k < kv.Value.Length; k++)
                {
                    if (kv.Value[k] != null) continue;
                    float dd = Math.Abs(it.x - v.x) + Math.Abs(it.y - v.y);
                    if (dd < bestD) { bestD = dd; best = kv.Key; bestSlot = k; }
                    break;
                }
            }
            if (best < 0)
            {
                // Nothing free: wait by the door end of the floor for a bit.
                v.state = VState.Waiting; v.timer = 0;
                if (v.path == null) WalkTo(v, new Cell(_g.L.Door.x, Math.Min(2, _s.gridH - 1)), VState.Waiting);
                return;
            }
            v.kit = best; v.slot = bestSlot; _use[best][bestSlot] = v;
            var item = _s.Item(best);
            var d = Catalog.Item(item.id);
            Cell target;
            if (v.want == Workout.Class) target = new Cell(item.x + bestSlot % 3, item.y + bestSlot / 3 % 3);
            else { var app = _g.L.Approaches(item); target = app.Count > 0 ? app[0] : _g.L.Door; }
            var f = Layout.Facing(item.rot); v.faceX = -f.x; v.faceY = -f.y;
            WalkTo(v, target, VState.Working);
            v.timer = GymContent.Crowds[v.crowd].Session * (0.8f + 0.4f * _r.NextF()) * (v.want == Workout.Class ? 0.8f : 1f);
        }

        void Step(Visit v, float dt)
        {
            switch (v.state)
            {
                case VState.Walking:
                    if (v.path == null || v.pathAt >= v.path.Count) { v.state = v.after; if (v.state == VState.Working && v.kit >= 0) Settle(v); break; }
                    var c = v.path[v.pathAt];
                    if (Move(ref v.x, ref v.y, c.x, c.y, Speed * dt)) v.pathAt++;
                    break;
                case VState.Waiting:
                    v.waited += dt;
                    if (v.waited > 6f)
                    {
                        // Give up on this, try something else once, then go home.
                        Rec.gaveUp++; Complain("couldn't get on the kit");
                        v.sat -= 30 * GymContent.Crowds[v.crowd].CrowdHate;
                        if (v.done == 0 && v.want != Workout.Cardio) { v.want = Workout.Cardio; v.waited = 0; FindKit(v); }
                        else Finish(v);
                    }
                    else if ((int)(v.waited * 4) % 2 == 0) FindKitIfFree(v);
                    break;
                case VState.Working:
                    v.timer -= dt;
                    if (v.timer <= 0) Done(v);
                    break;
                case VState.Leaving:
                    if (Move(ref v.x, ref v.y, _g.L.Outside.x + (v.id % 2 == 0 ? 3 : -3), -1.5f, Speed * dt)) v.state = VState.Gone;
                    break;
            }
        }

        // ---- Hands-on (shared timing bar): help someone who's waiting for the kit ----
        public int AssistWaiting { get { int n = 0; foreach (var v in Visits) if (v.state == VState.Waiting) n++; return n; } }
        public string Assist(float quality)
        {
            var v = Visits.Find(x => x.state == VState.Waiting);
            if (v == null) return null;
            if (quality < 0.35f) return "They'd rather wait for the machine.";
            v.waited = 0; v.sat += 10 * quality;
            return quality >= 0.8f ? "You set them up with a circuit on the mats while they wait. They love it." : "You show them a stretch routine while they wait.";
        }

        void FindKitIfFree(Visit v)
        {
            foreach (var kv in _use)
            {
                var it = _s.Item(kv.Key);
                if (it == null || GymContent.WorkoutOf(it.id) != v.want) continue;
                foreach (var who in kv.Value) if (who == null) { if (v.waited > 0.5f) Rec.waited++; FindKit(v); return; }
            }
        }

        void Settle(Visit v)
        {
            var it = _s.Item(v.kit);
            if (it == null) return;
            if (v.want != Workout.Class) { Layout.Size(Catalog.Item(it.id), it.rot, out int w, out int h); v.x = it.x + (w - 1) / 2f; v.y = it.y + (h - 1) / 2f; }
            if (v.want == Workout.Class) Rec.classPlaces++;
        }

        void Done(Visit v)
        {
            if (v.kit >= 0 && _use.TryGetValue(v.kit, out var places)) for (int k = 0; k < places.Length; k++) if (places[k] == v) places[k] = null;
            // Kit wears with use (task Y4); worn kit puts people off. Repair it from the Build tab.
            if (v.kit >= 0 && _s.Item(v.kit) is PlacedItem used)
            {
                used.wear = Math.Min(100, used.wear + 0.03f);
                if (used.wear > 50) { v.sat -= (used.wear - 50) / 5f; if (used.wear > 70) Complain("worn-out kit"); }
            }
            v.kit = -1; v.done++;
            v.sat -= Math.Max(0, v.waited - 1f) * 5f * GymContent.Crowds[v.crowd].CrowdHate;
            // Lifters and regulars often add some cardio.
            if (v.done == 1 && v.want == Workout.Weights && _r.Chance(0.4)) { v.want = Workout.Cardio; v.waited = 0; v.timer = 0; FindKit(v); return; }
            Finish(v);
        }

        void Finish(Visit v)
        {
            if (v.kit >= 0 && _use.TryGetValue(v.kit, out var places)) for (int k = 0; k < places.Length; k++) if (places[k] == v) places[k] = null;
            v.kit = -1;
            var d = GymContent.Crowds[v.crowd];
            bool lockers = _s.items.Exists(i => i.id == "lockers");
            if (!lockers) { v.sat -= 15; Complain("no changing rooms"); }
            // The smoothie bar (task Y5): a happy visitor sometimes buys one on the way out.
            if (_s.items.Exists(i => i.id == "smoothie") && v.sat > 45 && _r.Chance(0.2 + 0.1 * Math.Min(1f, (v.sat - 45f) / 40f))) { Rec.bar += GymContent.SmoothiePrice; Rec.barCost += GymContent.SmoothieCost; }
            v.sat += (_s.cleanliness - 70f) * 0.3f;
            if (_s.cleanliness < 45) Complain("dirty kit");
            v.sat += _s.music == 2 ? 5f : _s.music == 1 ? 2f : -3f;
            int decor = 0; foreach (var it in _s.items) { var dd = Catalog.Item(it.id); if (dd.Fn == ItemFn.Decor || dd.Fn == ItemFn.Speaker) decor += Math.Max(1, dd.Comfort); }
            v.sat += Math.Min(8, decor * 1.5f);
            if (v.done > 0) v.sat += 6; else v.sat = Math.Min(v.sat, 30); // came all this way and couldn't work out
            v.sat = Math.Max(0, Math.Min(100, v.sat));
            _satSum[v.crowd] += v.sat; _satN[v.crowd]++;
            _s.cleanliness = Math.Max(0, _s.cleanliness - 0.06f);
            if (_r.Chance(1.0 / 25)) Review(v);
            WalkTo(v, _g.L.Outside, VState.Leaving);
        }

        void WalkTo(Visit v, Cell c, VState then)
        {
            var from = new Cell((int)Math.Round(v.x), (int)Math.Round(v.y));
            if (from.y < 0) from = _g.L.Outside;
            v.path = _g.L.Path(from, c) ?? new List<Cell> { c }; v.pathAt = 0; v.after = then; v.state = VState.Walking;
        }

        void Review(Visit v)
        {
            var d = GymContent.Crowds[v.crowd];
            int stars = Math.Max(1, Math.Min(5, 1 + (int)(v.sat / 21f)));
            string text = stars >= 5 ? _r.Pick(new[] { "Never have to wait for a rack. Brilliant.", "Friendly, clean and the classes are great.", "Best gym I've been a member of.", "Worth every penny." })
                : stars == 4 ? "Good gym. " + (Worst() ?? "Happy member.") : stars == 3 ? "It's fine. " + (Worst() ?? "Does the job.") : "Thinking of cancelling. " + (Worst() ?? "Not worth it.");
            Rec.reviews.Add(new Review { day = _s.day, stars = stars, author = GymContent.FirstNames[_r.Range(0, GymContent.FirstNames.Length)] + " " + GymContent.LastInitials[_r.Range(0, GymContent.LastInitials.Length)] + ".", segment = d.Name, text = text });
        }

        string Worst()
        {
            string k = null; int n = 0;
            foreach (var kv in _complaints) if (kv.Value > n) { n = kv.Value; k = kv.Key; }
            return k switch { "couldn't get on the kit" => "Always waiting for kit at peak times.", "no changing rooms" => "No showers!", "dirty kit" => "The place needs a clean.", "no class on" => "Not enough classes.", _ => null };
        }

        void Complain(string k) { _complaints.TryGetValue(k, out int n); _complaints[k] = n + 1; }

        static bool Move(ref float x, ref float y, float tx, float ty, float step)
        {
            float dx = tx - x, dy = ty - y, dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist <= step || dist < 1e-4f) { x = tx; y = ty; return true; }
            x += dx / dist * step; y += dy / dist * step; return false;
        }

        public GymRecord Finish()
        {
            float all = 0; int n = 0;
            for (int i = 0; i < 6; i++)
            {
                if (_satN[i] == 0) continue;
                float m = _satSum[i] / _satN[i];
                _s.mood[i] = _s.mood[i] <= 0 ? m : _s.mood[i] * 0.8f + m * 0.2f;
                all += _satSum[i]; n += _satN[i];
            }
            Rec.satisfaction = n > 0 ? all / n : 0;
            for (int i = 0; i < ClassStarts.Length; i++) if (_s.classTimes[i] && _instructor && _s.items.Exists(x => x.id == "studio")) Rec.classes++;
            int bh = 0; for (int i = 1; i < 16; i++) if (_byHour[i] > _byHour[bh]) bh = i;
            Rec.busiest = $"{6 + bh}:00, {_byHour[bh]} people working out";
            Rec.worst = Worst();
            return Rec;
        }
    }
}
