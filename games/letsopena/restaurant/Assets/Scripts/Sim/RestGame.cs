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

    /// The restaurant game: the morning's prep (build, menu, staff), lunch and dinner, and the books (series tasks R1-R3).
    public sealed class RestGame : PremisesGame
    {
        static RestGame() { RestPack.Ensure(); }

        public RestState S;
        public Phase Phase;
        public RestDay Day;
        public ServiceRecord LastDay;
        public const float Rent = 260f;

        public static readonly List<Goal> GoalList = new List<Goal>
        {
            Goal.Of<RestGame>("Open for your first service", 0, g => g.S.history.Count >= 1),
            Goal.Of<RestGame>("Serve 40 covers in a day", 600, g => g.LastDay != null && g.LastDay.covers - g.LastDay.walkouts >= 40),
            Goal.Of<RestGame>("Reach 4 stars with at least 15 reviews", 900, g => g.S.rating >= 4f && g.S.reviewCount >= 15),
            Goal.Of<RestGame>("Make £600 profit in a day", 1200, g => g.LastDay != null && g.LastDay.profit >= 600),
            Goal.Of<RestGame>("Earn a star in the City Food Guide", 2000, g => g.S.guideStars >= 1),
            Goal.Of<RestGame>("Serve 120 covers in a day", 2500, g => g.LastDay != null && g.LastDay.covers - g.LastDay.walkouts >= 120),
        };
        public override IList<Goal> Goals => GoalList;

        public RestGame(RestState s) : base(s)
        {
            S = s;
            Phase = Phase.Prep;
            if (S.applicants.Count == 0) Applicants();
        }

        // ---- Menu engineering (task R4): which dishes earn their place ----

        public enum DishClass { Star, PloughHorse, Puzzle, Dog }

        /// For each course, every dish on the menu classed by popularity (above 70% of an equal share of the
        /// course's sales) and margin (above the course's average margin).
        public List<(MenuDish m, DishDef d, DishClass c, float margin)> MenuEngineering()
        {
            var list = new List<(MenuDish, DishDef, DishClass, float)>();
            foreach (Course course in Enum.GetValues(typeof(Course)))
            {
                var on = S.menu.FindAll(m => m.on && RestContent.Dish(m.id) is DishDef d && d.Course == course && d.UnlockDay <= S.day);
                if (on.Count == 0) continue;
                float total = 0, marginSum = 0;
                foreach (var m in on) { total += m.soldAvg; marginSum += m.price - RestContent.Dish(m.id).Cost; }
                float popLine = 0.7f * total / on.Count, marginLine = marginSum / on.Count;
                foreach (var m in on)
                {
                    var d = RestContent.Dish(m.id);
                    float margin = m.price - d.Cost;
                    bool popular = m.soldAvg >= popLine, earns = margin >= marginLine;
                    list.Add((m, d, popular ? (earns ? DishClass.Star : DishClass.PloughHorse) : (earns ? DishClass.Puzzle : DishClass.Dog), margin));
                }
            }
            return list;
        }

        // ---- This game's side of the shared rules (engine PremisesGame) ----
        public override IList<GameEvent> Events => RestEvents.All;
        // Hands-on (shared timing bar).
        public override int AssistWaiting => Phase == Phase.Open && Day != null ? Day.AssistWaiting : 0;
        public override string AssistText => "{0} tickets waiting on the pass. Lend a hand?";
        public override string AssistHow => "Press Cook (or P) when the marker is over the green.";
        public override string AssistButton => "Cook";
        public override string Assist(float quality) => Day?.Assist(quality);
        public override IList<Scenario> Scenarios => ScenarioList;
        static readonly List<Scenario> ScenarioList = new List<Scenario>
        {
            Scenario.Rescue("Marlowe's", 4.0f, 28),
            Scenario.Profit(4000, 14),
            new Scenario { Id = "guide", Name = "Chasing a star", Days = 56, Brief = "You've been told the City Food Guide's inspectors are eating out in your part of town this season.",
                Target = "Win a star in the City Food Guide within 56 days.", Setup = g => g.State.cash = 20000, Won = g => ((RestGame)g).S.guideStars >= 1 },
        };
        protected override IEnumerable<Trophy> GameTrophies => new[]
        {
            new Trophy("guide", "In the guide", "Win a star in the City Food Guide.", g => ((RestGame)g).S.guideStars >= 1),
            new Trophy("full", "Packed house", "Serve 120 covers in a service.", g => ((RestGame)g).S.bestCovers >= 120),
        };
        public override bool IsOpen => Phase == Phase.Open;
        public override bool InReport => Phase == Phase.Report;
        protected override string BuildBlocked => Phase == Phase.Open ? "Wait until you've closed" : null;
        protected override int[] ApplicantRoles => new[] { Roles.Chef, Roles.Waiter, Roles.Waiter, Roles.Chef, Roles.Porter };
        protected override uint Uniform => 0x1a1a1a;
        protected override float WageBase => 62f;
        protected override float WageStep => 3f;
        protected override int MaxStaff => 10;
        protected override string TooManyStaff => "That's enough staff for a restaurant this size";
        protected override string CantSell(PlacedItem it)
        {
            if (it.id == "pass" && Last(it)) return "You need the pass";
            if (it.id == "range" && Last(it)) return "You need a range";
            return null;
        }
        protected override string CantFire(StaffMember m)
        {
            if (m.role == Roles.Chef && OnlyOne(m)) return "Someone has to cook";
            return null;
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


        // =====================================================================================
        //  Staff
        // =====================================================================================


        // =====================================================================================
        //  The day
        // =====================================================================================

        public override string Open()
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
            if (_expDay != S.day * 1000 + Today("demand")) { _expDay = S.day * 1000 + Today("demand"); _exp = new RestDay(this, new Rng(1)).ExpectedCovers(); }
            return _exp;
        }

        /// Advances the day by game minutes. Returns true when the café has closed and everyone's gone.
        public override bool Tick(float minutes)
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
            AddReviews(rec.reviews);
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
            foreach (var m in S.menu) m.soldAvg = m.on ? m.soldAvg * 0.7f + m.soldToday * 0.3f : m.soldAvg * 0.7f;
            LastDay = rec;
            if (S.cash < -2000) rec.moments.Add("The bank's getting nervous. Cut costs or raise prices.");
            S.history.Add(rec);
            if (S.history.Count > 28) S.history.RemoveAt(0);
            CheckGoals(rec.moments);   // after the day is in the history (so "your first day" counts today)
            Phase = Phase.Report;
        }

        public override void NextDay()
        {
            if (Phase != Phase.Report) return;
            S.day++;
            Reseed();
            Phase = Phase.Prep;
            Day = null;
            NewWeather();
            Applicants();
            foreach (var d in RestContent.Dishes)
                if (d.UnlockDay == S.day && S.Menu(d.Id) != null) LastDay?.moments.Add($"Chef's new dish is ready: {d.Name}.");
            RollEvent();
        }

    }

    static class Ext
    {
        public static int Sum(this List<int> l) { int t = 0; foreach (var v in l) t += v; return t; }
    }
}
