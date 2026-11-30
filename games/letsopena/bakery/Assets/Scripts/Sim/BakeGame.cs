using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Bake.Sim
{
    public enum Phase { Prep, Open, Report }

    /// Let's Open A Bakery! in the series (series task B1).
    public sealed class BakePack : GamePack
    {
        public override string Slug => "bakery";
        public override string Title => "Let's Open A Bakery!";
        protected override void Load() => BakeContent.Load();
        public static void Ensure() => Install(new BakePack());
    }

    public sealed class Goal
    {
        public string Text; public int Reward;
        public Func<BakeGame, bool> Done;
    }

    /// The bakery game: the plan (build, bake plan, staff, orders), the bake and the shop, and the books (series tasks B1-B6).
    public sealed class BakeGame
    {
        static BakeGame() { BakePack.Ensure(); }

        public BakeState S;
        public Layout L;
        public Phase Phase;
        public BakeDay Day;
        public BakeRecord LastDay;
        public Rng R;
        public const float Rent = 140f;

        public static readonly List<Goal> Goals = new List<Goal>
        {
            new Goal { Text = "Bake and open for your first day", Reward = 0, Done = g => g.S.history.Count >= 1 },
            new Goal { Text = "Sell 150 bakes in a day", Reward = 400, Done = g => g.LastDay != null && g.LastDay.sold >= 150 },
            new Goal { Text = "Sell 120+ with less than 10% wasted", Reward = 500, Done = g => g.LastDay != null && g.LastDay.sold >= 120 && g.LastDay.wasted <= g.LastDay.baked * 0.1f },
            new Goal { Text = "Take on a wholesale order (Shop tab)", Reward = 300, Done = g => g.S.wholesale.Count > 0 },
            new Goal { Text = "Make £300 profit in a day", Reward = 1000, Done = g => g.LastDay != null && g.LastDay.profit >= 300 },
            new Goal { Text = "Sell 300 bakes in a day", Reward = 1500, Done = g => g.LastDay != null && g.LastDay.sold >= 300 },
        };
        public Goal CurrentGoal => S.goalIndex < Goals.Count ? Goals[S.goalIndex] : null;

        public BakeGame(BakeState s)
        {
            S = s;
            R = new Rng(s.seed + (ulong)s.day * 7919UL);
            L = new Layout(S);
            Phase = Phase.Prep;
            if (S.applicants.Count == 0) Applicants();
        }

        public static BakeGame NewCareer(ulong seed, int difficulty = 1)
        {
            var s = new BakeState { seed = seed, difficulty = difficulty, cash = difficulty == 0 ? 8000 : difficulty == 2 ? 4000 : 6000, rating = 3f, reputation = 10, gridW = 12, gridH = 9, doorX = 5, floor = "tiles", wall = "cream" };
            for (int i = 0; i < s.awareness.Length; i++) s.awareness[i] = 0.12f;
            int Plan(string id) => id switch { "white" => 24, "sourdough" => 12, "baguette" => 20, "croissant" => 32, "painchoc" => 16, "sausage" => 24, "cupcake" => 12, "brownie" => 12, _ => 0 };
            foreach (var b in BakeContent.Bakes) s.lines.Add(new BakeLine { id = b.Id, price = b.Price, plan = b.UnlockDay == 0 ? Plan(b.Id) : 0 });
            // An old family bakery: the shop at the front, the bakehouse behind.
            void Put(string id, int x, int y, int rot = 0) => s.items.Add(new PlacedItem { uid = s.nextUid++, id = id, x = x, y = y, rot = rot });
            Put("counter", 4, 4, 0);
            Put("shelves", 4, 5, 0);
            Put("oven", 1, 8, 0);
            Put("table2", 9, 1); Put("table2", 11, 1);
            Put("chalkboard", 0, 1);
            Put("plant", 0, 4);
            var g = new BakeGame(s);
            var baker = g.MakeStaff(Roles.Baker, 11); baker.name = "Mo"; s.staff.Add(baker);
            var counter = g.MakeStaff(Roles.Counter, 8); counter.name = "Lou"; s.staff.Add(counter);
            g.NewWeather();
            return g;
        }

        // ---- Wholesale orders (series task B4) ----
        public bool OrderAvailable(Customer c) => c.UnlockDay <= S.day && !S.wholesale.Contains(c.Id) && !S.wholesaleLost.Contains(c.Id);
        public string TakeOrder(string id)
        {
            var c = BakeContent.Wholesale.Find(x => x.Id == id);
            if (c == null || !OrderAvailable(c)) return "That order isn't available";
            S.wholesale.Add(id); S.wholesaleMisses.Add(0);
            var l = S.Line(c.Item); if (l != null) l.plan += c.Qty;
            return null;
        }
        public string DropOrder(string id)
        {
            int i = S.wholesale.IndexOf(id);
            if (i < 0) return null;
            S.wholesale.RemoveAt(i); if (i < S.wholesaleMisses.Count) S.wholesaleMisses.RemoveAt(i);
            S.wholesaleLost.Add(id);
            return null;
        }

        // =====================================================================================
        //  Building
        // =====================================================================================

        public bool Unlocked(ItemDef d) => d.UnlockRep <= S.day;

        public string Place(string id, int x, int y, int rot)
        {
            if (Phase == Phase.Open) return "Wait until you've closed";
            var d = Catalog.Item(id);
            if (d == null) return "Unknown item";
            if (!Unlocked(d)) return $"Available from day {d.UnlockRep + 1}";
            if (S.cash < d.Cost) return "Not enough cash";
            var err = L.CanPlace(id, x, y, rot);
            if (err != null) return err;
            S.cash -= d.Cost;
            S.items.Add(new PlacedItem { uid = S.nextUid++, id = id, x = x, y = y, rot = rot });
            L.Rebuild(); L.ClearPathCache();
            return null;
        }

        public string Move(int uid, int x, int y, int rot)
        {
            if (Phase == Phase.Open) return "Wait until you've closed";
            var it = S.Item(uid);
            if (it == null) return "Gone";
            var err = L.CanPlace(it.id, x, y, rot, uid);
            if (err != null) return err;
            it.x = x; it.y = y; it.rot = rot;
            L.Rebuild(); L.ClearPathCache();
            return null;
        }

        public int SellValue(PlacedItem it) => (int)Math.Round(Catalog.Item(it.id).Cost * 0.5f * (1f - it.wear / 200f));

        public string Sell(int uid)
        {
            if (Phase == Phase.Open) return "Wait until you've closed";
            var it = S.Item(uid);
            if (it == null) return "Gone";
            if (it.id == "counter" && S.items.FindAll(i => i.id == "counter").Count == 1) return "You need a counter";
            if (it.id == "oven" && S.items.FindAll(i => i.id == "oven").Count == 1) return "You need an oven";
            S.cash += SellValue(it);
            S.items.Remove(it);
            L.Rebuild(); L.ClearPathCache();
            return null;
        }

        public string SetFloor(string id) => Finish(id, true);
        public string SetWall(string id) => Finish(id, false);
        string Finish(string id, bool floor)
        {
            var st = (floor ? Catalog.Floors : Catalog.Walls).Find(f => f.Id == id);
            if (st == null) return "Unknown finish";
            if ((floor ? S.floor : S.wall) == id) return null;
            if (S.cash < st.Cost) return "Not enough cash";
            S.cash -= st.Cost;
            if (floor) S.floor = id; else S.wall = id;
            return null;
        }

        // =====================================================================================
        //  Staff
        // =====================================================================================

        public StaffMember MakeStaff(int role, int skill)
        {
            var m = new StaffMember
            {
                uid = S.nextUid++, role = role,
                name = BakeContent.FirstNames[R.Range(0, BakeContent.FirstNames.Length)],
                skill = skill, speed = skill, charm = R.Range(4, 17), stamina = R.Range(6, 17), morale = 75,
                shirt = 0xf2ead8, skin = R.Pick(new uint[] { 0xf1c27d, 0xe0ac69, 0xc68642, 0x8d5524, 0xffdbac }), hair = R.Pick(new uint[] { 0x2b1d14, 0x6b4226, 0xd9b26b, 0x1a1a1a, 0xa0522d }),
            };
            m.wage = (int)Math.Round((38 + skill * 2f) * Catalog.Role(role).WageMult);
            return m;
        }

        void Applicants()
        {
            S.applicants.Clear();
            int[] roles = { Roles.Baker, Roles.Counter, Roles.Baker, Roles.Driver };
            for (int i = 0; i < 4; i++) S.applicants.Add(MakeStaff(roles[R.Range(0, roles.Length)], R.Range(4, 17)));
        }

        public string Hire(int uid)
        {
            var a = S.applicants.Find(x => x.uid == uid);
            if (a == null) return "They've taken another job";
            if (S.staff.Count >= 8) return "That's enough staff for a bakery this size";
            S.applicants.Remove(a); S.staff.Add(a);
            return null;
        }

        public string Fire(int uid)
        {
            var m = S.Staff(uid);
            if (m == null) return "Gone";
            if (m.role == Roles.Baker && S.staff.FindAll(x => x.role == Roles.Baker).Count == 1) return "Someone has to bake";
            S.staff.Remove(m);
            return null;
        }

        public float WagesPerDay() { float w = 0; foreach (var m in S.staff) w += m.wage; return w; }

        // =====================================================================================
        //  The day
        // =====================================================================================

        public string Open()
        {
            if (Phase != Phase.Prep) return "Already open";
            var day = new BakeDay(this, new Rng(S.seed ^ (ulong)(S.day + 1) * 104729UL));
            if (!day.CanOpen(out var why)) return why;
            Day = day;
            Phase = Phase.Open;
            return null;
        }

        int _expDay = -1, _exp;
        /// Roughly how many customers today, for the top bar (worked out once a day: it builds a whole day).
        public int Expected()
        {
            if (_expDay != S.day) { _expDay = S.day; _exp = new BakeDay(this, new Rng(1)).ExpectedTotal(); }
            return _exp;
        }

        /// Advances the day by game minutes. Returns true when the café has closed and everyone's gone.
        public bool Tick(float minutes)
        {
            if (Phase != Phase.Open || Day == null) return false;
            Day.Tick(minutes);
            if (!Day.Closed) return false;
            EndDay();
            return true;
        }

        public void EndDay()
        {
            var rec = Day.Finish();
            rec.wages = WagesPerDay();
            rec.rent = Rent;
            rec.profit = rec.takings + rec.wholesale - rec.cogs - rec.wages - rec.rent;
            S.cash += rec.profit;
            foreach (var rv in rec.reviews)
            {
                S.reviews.Add(rv);
                int n = Math.Min(60, S.reviewCount);
                S.rating = (S.rating * n + rv.stars) / (n + 1);
                S.reviewCount++;
            }
            if (S.reviews.Count > 60) S.reviews.RemoveRange(0, S.reviews.Count - 60);
            S.reputation = Math.Max(0, Math.Min(100, S.reputation + (rec.satisfaction - 55f) / 12f));
            S.customersTotal += rec.served; S.takingsTotal += rec.takings + rec.wholesale;
            if (rec.sold > S.bestDay) S.bestDay = rec.sold;
            if (rec.wasted > rec.baked / 4 && rec.baked > 0) rec.moments.Add($"{rec.wasted} bakes went unsold. Plan a smaller bake, or mark down earlier.");
            foreach (var it in S.items) { var d = Catalog.Item(it.id); if (d.Fn == ItemFn.Seat || d.Fn == ItemFn.Station) it.wear = Math.Min(100, it.wear + 0.4f); }
            for (int i = 0; i < S.awareness.Length; i++) S.awareness[i] = Math.Max(0, S.awareness[i] * 0.995f + 0.002f);
            foreach (var m in S.staff) m.nightsWorked++;
            // Goals: celebrate and pay out.
            var goal = CurrentGoal;
            LastDay = rec;
            while (goal != null && goal.Done(this))
            {
                S.cash += goal.Reward;
                rec.moments.Add($"Goal done: {goal.Text}" + (goal.Reward > 0 ? $". +£{goal.Reward}" : "."));
                S.goalIndex++;
                goal = CurrentGoal;
            }
            if (S.cash < -2000) rec.moments.Add("The bank's getting nervous. Cut costs or raise prices.");
            S.history.Add(rec);
            if (S.history.Count > 28) S.history.RemoveAt(0);
            Phase = Phase.Report;
        }

        public void NextDay()
        {
            if (Phase != Phase.Report) return;
            S.day++;
            R = new Rng(S.seed + (ulong)S.day * 7919UL);
            Phase = Phase.Prep;
            Day = null;
            NewWeather();
            Applicants();
            foreach (var c in BakeContent.Wholesale)
                if (c.UnlockDay == S.day) LastDay?.moments.Add($"{c.Name} would like a standing order: {c.Blurb} See the Shop tab.");
        }

        void NewWeather()
        {
            float r = R.NextF();
            int season = S.Season;
            float rain = season == 1 ? 0.45f : season == 3 ? 0.15f : 0.3f, sun = season == 3 ? 0.5f : season == 1 ? 0.1f : 0.25f;
            S.weather = r < rain ? "Rain" : r < rain + sun ? "Sunny" : "Cloudy";
        }

        public string Clock(float minute) { int h = (int)(minute / 60), m = (int)(minute % 60); return $"{h:00}:{m:00}"; }
    }

    static class Ext
    {
        public static int Sum(this List<int> l) { int t = 0; foreach (var v in l) t += v; return t; }
    }
}
