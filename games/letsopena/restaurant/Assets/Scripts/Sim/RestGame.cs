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
    public sealed class RestGame : PremisesGame
    {
        static RestGame() { RestPack.Ensure(); }

        public RestState S;
        public Phase Phase;
        public RestDay Day;
        public ServiceRecord LastDay;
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

        public RestGame(RestState s) : base(s)
        {
            S = s;
            Phase = Phase.Prep;
            if (S.applicants.Count == 0) Applicants();
        }

        // ---- This game's side of the shared rules (engine PremisesGame) ----
        public override IList<GameEvent> Events => RestEvents.All;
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
