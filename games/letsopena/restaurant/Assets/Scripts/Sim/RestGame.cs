using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Rest.Sim
{
    public enum Phase { Prep, Open, Report }

    /// Let's Open A Restaurant! in the series (series task R1).
    public sealed class RestPack : GamePack
    {
        public override string Slug => "restaurant";
        public override string Title => "Let's Open A Restaurant!";
        protected override void Load() => RestContent.Load();
        public static void Ensure() => Install(new RestPack());
    }

    public sealed class Goal
    {
        public string Text; public int Reward;
        public Func<RestGame, bool> Done;
    }

    /// The restaurant game: the morning's prep (build, menu, staff), lunch and dinner, and the books (series tasks R1-R3).
    public sealed class RestGame
    {
        static RestGame() { RestPack.Ensure(); }

        public RestState S;
        public Layout L;
        public Phase Phase;
        public RestDay Day;
        public ServiceRecord LastDay;
        public Rng R;
        public const float Rent = 260f;

        public static readonly List<Goal> Goals = new List<Goal>
        {
            new Goal { Text = "Open for your first service", Reward = 0, Done = g => g.S.history.Count >= 1 },
            new Goal { Text = "Serve 40 covers in a day", Reward = 600, Done = g => g.LastDay != null && g.LastDay.covers - g.LastDay.walkouts >= 40 },
            new Goal { Text = "Reach 4 stars with at least 15 reviews", Reward = 900, Done = g => g.S.rating >= 4f && g.S.reviewCount >= 15 },
            new Goal { Text = "Make £600 profit in a day", Reward = 1200, Done = g => g.LastDay != null && g.LastDay.profit >= 600 },
            new Goal { Text = "Earn a star in the City Food Guide", Reward = 2000, Done = g => g.S.guideStars >= 1 },
            new Goal { Text = "Serve 120 covers in a day", Reward = 2500, Done = g => g.LastDay != null && g.LastDay.covers - g.LastDay.walkouts >= 120 },
        };
        public Goal CurrentGoal => S.goalIndex < Goals.Count ? Goals[S.goalIndex] : null;

        public RestGame(RestState s)
        {
            S = s;
            R = new Rng(s.seed + (ulong)s.day * 7919UL);
            L = new Layout(S);
            Phase = Phase.Prep;
            if (S.applicants.Count == 0) Applicants();
        }

        public static RestGame NewCareer(ulong seed, int difficulty = 1)
        {
            var s = new RestState { seed = seed, difficulty = difficulty, cash = difficulty == 0 ? 14000 : difficulty == 2 ? 7000 : 10000, rating = 3f, reputation = 10, gridW = 14, gridH = 10, doorX = 6, floor = "boards", wall = "cream" };
            for (int i = 0; i < s.awareness.Length; i++) s.awareness[i] = 0.12f;
            foreach (var d in RestContent.Dishes) s.menu.Add(new MenuDish { id = d.Id, price = d.Price, on = d.UnlockDay == 0 });
            // A neighbourhood bistro that's seen better days: the kitchen at the back, a few tables.
            void Put(string id, int x, int y, int rot = 0) => s.items.Add(new PlacedItem { uid = s.nextUid++, id = id, x = x, y = y, rot = rot });
            Put("range", 2, 9, 0);
            Put("pass", 5, 8, 0);
            Put("toilets", 12, 8, 0);
            Put("table4", 1, 1); Put("table4", 4, 1);
            Put("table2", 9, 1); Put("table2", 11, 1);
            Put("table2", 9, 4); Put("table2", 11, 4);
            Put("table4", 1, 4);
            Put("plant", 0, 7);
            var g = new RestGame(s);
            var chef = g.MakeStaff(Roles.Chef, 11); chef.name = "Sol"; s.staff.Add(chef);
            var waiter = g.MakeStaff(Roles.Waiter, 9); waiter.name = "Jo"; s.staff.Add(waiter);
            g.NewWeather();
            return g;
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
            if (it.id == "pass" && S.items.FindAll(i => i.id == "pass").Count == 1) return "You need the pass";
            if (it.id == "range" && S.items.FindAll(i => i.id == "range").Count == 1) return "You need a range";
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
                name = RestContent.FirstNames[R.Range(0, RestContent.FirstNames.Length)],
                skill = skill, speed = skill, charm = R.Range(4, 17), stamina = R.Range(6, 17), morale = 75,
                shirt = 0x1a1a1a, skin = R.Pick(new uint[] { 0xf1c27d, 0xe0ac69, 0xc68642, 0x8d5524, 0xffdbac }), hair = R.Pick(new uint[] { 0x2b1d14, 0x6b4226, 0xd9b26b, 0x1a1a1a, 0xa0522d }),
            };
            m.wage = (int)Math.Round((62 + skill * 3f) * Catalog.Role(role).WageMult);
            return m;
        }

        void Applicants()
        {
            S.applicants.Clear();
            int[] roles = { Roles.Chef, Roles.Waiter, Roles.Waiter, Roles.Chef, Roles.Porter };
            for (int i = 0; i < 4; i++) S.applicants.Add(MakeStaff(roles[R.Range(0, roles.Length)], R.Range(4, 17)));
        }

        public string Hire(int uid)
        {
            var a = S.applicants.Find(x => x.uid == uid);
            if (a == null) return "They've taken another job";
            if (S.staff.Count >= 10) return "That's enough staff for a restaurant this size";
            S.applicants.Remove(a); S.staff.Add(a);
            return null;
        }

        public string Fire(int uid)
        {
            var m = S.Staff(uid);
            if (m == null) return "Gone";
            if (m.role == Roles.Chef && S.staff.FindAll(x => x.role == Roles.Chef).Count == 1) return "Someone has to cook";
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
            var day = new RestDay(this, new Rng(S.seed ^ (ulong)(S.day + 1) * 104729UL));
            if (!day.CanOpen(out var why)) return why;
            foreach (var m in S.menu) m.soldToday = 0;
            Day = day;
            Phase = Phase.Open;
            return null;
        }

        int _expDay = -1, _exp;
        /// Roughly how many covers today, for the top bar (worked out once a day: it builds a whole day).
        public int Expected()
        {
            if (_expDay != S.day) { _expDay = S.day; _exp = new RestDay(this, new Rng(1)).ExpectedCovers(); }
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
            rec.profit = rec.takings - rec.cogs - rec.wages - rec.rent;
            S.cash += rec.takings - rec.cogs - rec.wages - rec.rent;
            foreach (var rv in rec.reviews)
            {
                S.reviews.Add(rv);
                int n = Math.Min(60, S.reviewCount);
                S.rating = (S.rating * n + rv.stars) / (n + 1);
                S.reviewCount++;
            }
            if (S.reviews.Count > 60) S.reviews.RemoveRange(0, S.reviews.Count - 60);
            S.reputation = Math.Max(0, Math.Min(100, S.reputation + (rec.satisfaction - 55f) / 12f));
            S.coversTotal += rec.covers - rec.walkouts; S.takingsTotal += rec.takings;
            if (rec.covers > S.bestCovers) S.bestCovers = rec.covers;
            // Overnight: the porter deep-cleans; without one, you do it yourself.
            bool porter = S.staff.Exists(m => m.role == Roles.Porter);
            S.cleanliness = Math.Min(100, S.cleanliness + (porter ? 40 : 20));
            // The City Food Guide (fictional) visits unannounced: great food and happy diners earn stars.
            if (S.day >= 6 && R.Chance(0.12))
            {
                int want = rec.foodScore >= 78 && rec.satisfaction >= 72 ? 3 : rec.foodScore >= 72 && rec.satisfaction >= 66 ? 2 : rec.foodScore >= 66 && rec.satisfaction >= 60 ? 1 : 0;
                if (want > S.guideStars) { S.guideStars = want; rec.moments.Add($"The City Food Guide's inspector ate here today. You've been awarded {want} star{(want == 1 ? "" : "s")}!"); }
                else if (want < S.guideStars) { S.guideStars = want; rec.moments.Add(want == 0 ? "The City Food Guide's inspector came back. You've lost your star." : $"The City Food Guide's inspector came back. You're down to {want} star{(want == 1 ? "" : "s")}."); }
                else rec.moments.Add("A quiet diner with a notebook ate alone tonight. The City Food Guide, perhaps?");
            }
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
            foreach (var d in RestContent.Dishes)
                if (d.UnlockDay == S.day && S.Menu(d.Id) != null) LastDay?.moments.Add($"Chef's new dish is ready: {d.Name}.");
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
