using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Cafe.Sim
{
    public enum Phase { Prep, Open, Report }

    /// Let's Open A Café! in the series (series task C1).
    public sealed class CafePack : GamePack
    {
        public override string Slug => "cafe";
        public override string Title => "Let's Open A Café!";
        protected override void Load() => CafeContent.Load();
        public static void Ensure() => Install(new CafePack());
    }

    /// The café game: the morning's prep (build, menu, staff), the day, and the books (series tasks C1-C3).
    public sealed class CafeGame : PremisesGame
    {
        static CafeGame() { CafePack.Ensure(); }

        public CafeState S;
        public Phase Phase;
        public CafeDay Day;
        public DayRecord LastDay;
        public const float Rent = 110f;
        public const float WifiPerDay = 6f;

        public static readonly List<Goal> GoalList = new List<Goal>
        {
            Goal.Of<CafeGame>("Open for your first day", 0, g => g.S.history.Count >= 1),
            Goal.Of<CafeGame>("Serve 80 customers in one day", 500, g => g.LastDay != null && g.LastDay.served >= 80),
            Goal.Of<CafeGame>("Put in a pastry cabinet and sell 30 bakes in a day", 400, g => g.S.menu.FindAll(m => CafeContent.Product(m.id).Cat == Cat.Bakery).ConvertAll(m => m.soldToday).Sum() >= 30),
            Goal.Of<CafeGame>("Reach 4 stars with at least 20 reviews", 800, g => g.S.rating >= 4f && g.S.reviewCount >= 20),
            Goal.Of<CafeGame>("Make £400 profit in a day", 1000, g => g.LastDay != null && g.LastDay.profit >= 400),
            Goal.Of<CafeGame>("Serve 200 customers in one day", 1500, g => g.LastDay != null && g.LastDay.served >= 200),
        };
        public override IList<Goal> Goals => GoalList;

        public CafeGame(CafeState s) : base(s)
        {
            S = s;
            Phase = Phase.Prep;
            if (S.applicants.Count == 0) Applicants();
        }

        // ---- This game's side of the shared rules (engine PremisesGame) ----
        public override IList<GameEvent> Events => CafeEvents.All;
        // Hands-on: pour drinks yourself when they back up (latte art if it's perfect).
        public override int AssistWaiting => Phase == Phase.Open && Day != null && !Day.LastOrders ? Day.DrinksWaiting : 0;
        public override string AssistText => "{0} drinks waiting. Lend a hand?";
        public override string AssistHow => "Press Pour (or P) when the jug is over the green.";
        public override string AssistButton => "Pour";
        public override string Assist(float quality) => Day?.Pour(quality);
        public override IList<Scenario> Scenarios => ScenarioList;
        static readonly List<Scenario> ScenarioList = new List<Scenario>
        {
            Scenario.Rescue("The Corner Café", 3.4f, 28),
            Scenario.Profit(1500, 14),
            new Scenario { Id = "rush", Name = "The new offices", Days = 21, Brief = "A huge office block has opened across the road. Hundreds of people want coffee before nine.",
                Target = "Serve 150 customers in a day within 21 days.", Setup = g => g.State.cash = 9000, Won = g => ((CafeGame)g).S.bestDay >= 150 },
        };
        protected override IEnumerable<Trophy> GameTrophies => new[]
        {
            new Trophy("rush", "Rush hour hero", "Serve 150 customers in a day.", g => ((CafeGame)g).S.bestDay >= 150),
            new Trophy("art", "Latte artist", "Pour five perfect latte-art drinks in a day.", g => ((CafeGame)g).LastDay?.perfectPours >= 5),
        };
        public override bool IsOpen => Phase == Phase.Open;
        public override bool InReport => Phase == Phase.Report;
        protected override string BuildBlocked => Phase == Phase.Open ? "Wait until you've closed" : null;
        protected override int[] ApplicantRoles => new[] { Roles.Barista, Roles.Counter, Roles.Barista, Roles.Kitchen, Roles.Cleaner };
        protected override uint Uniform => 0x3D8A7A;
        protected override float WageBase => 38f;
        protected override float WageStep => 2f;
        protected override int MaxStaff => 8;
        protected override string TooManyStaff => "That's enough staff for a café this size";
        protected override string CantSell(PlacedItem it)
        {
            if (it.id == "counter" && Last(it)) return "You need a counter";
            if (it.id == "espresso" && Last(it)) return "You need an espresso machine";
            return null;
        }
        protected override string CantFire(StaffMember m)
        {
            if (Base.staff.Count == 1) return "Someone has to make the coffee";
            return null;
        }

        public static CafeGame NewCareer(ulong seed, int difficulty = 1)
        {
            var s = new CafeState { seed = seed, difficulty = difficulty, cash = difficulty == 0 ? 9000 : difficulty == 2 ? 4500 : 6500, rating = 3f, reputation = 10, gridW = 12, gridH = 9, doorX = 5, floor = "boards", wall = "cream" };
            for (int i = 0; i < s.awareness.Length; i++) s.awareness[i] = 0.12f;
            foreach (var p in CafeContent.Products) s.menu.Add(new MenuItem { id = p.Id, price = p.Price, on = p.UnlockDay == 0 && p.Cat != Cat.Food });
            // A tired café: a counter, one machine, a few tables and the toilets.
            void Put(string id, int x, int y, int rot = 0) => s.items.Add(new PlacedItem { uid = s.nextUid++, id = id, x = x, y = y, rot = rot });
            Put("counter", 4, 6, 0);
            Put("espresso", 5, 8, 0);
            Put("toilets", 10, 7, 0);
            Put("table4", 1, 1);
            Put("table2", 8, 1);
            Put("table2", 10, 1);
            Put("window", 1, 4, 1);
            Put("plant", 0, 8);
            var g = new CafeGame(s);
            var first = g.MakeStaff(Roles.Barista, 10);
            first.name = "Robin";
            s.staff.Add(first);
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
            var day = new CafeDay(this, new Rng(S.seed ^ (ulong)(S.day + 1) * 104729UL));
            if (!day.CanOpen(out var why)) return why;
            foreach (var m in S.menu) m.soldToday = 0;
            Day = day;
            Phase = Phase.Open;
            return null;
        }

        int _expDay = -1, _exp;
        /// Roughly how many customers today, for the top bar (worked out once a day: it builds a whole day).
        public int Expected()
        {
            if (_expDay != S.day * 1000 + Today("demand")) { _expDay = S.day * 1000 + Today("demand"); _exp = new CafeDay(this, new Rng(1)).ExpectedTotal(); }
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
            rec.rent = Rent + (S.wifi ? WifiPerDay : 0);   // the Wi-Fi bill goes in with the rent
            rec.profit = rec.takings - rec.cogs - rec.wages - rec.rent;
            S.cash += rec.takings - rec.cogs - rec.wages - rec.rent;
            AddReviews(rec.reviews);
            S.reputation = Math.Max(0, Math.Min(100, S.reputation + (rec.satisfaction - 55f) / 12f));
            S.customersTotal += rec.served; S.takingsTotal += rec.takings;
            if (rec.served > S.bestDay) S.bestDay = rec.served;
            // Overnight: the cleaner gets the place back in shape; without one, you mop up yourself.
            bool cleaner = S.staff.Exists(m => m.role == Roles.Cleaner);
            S.cleanliness = Math.Min(100, S.cleanliness + (cleaner ? 45 : 18));
            foreach (var it in S.items) { var d = Catalog.Item(it.id); if (d.Fn == ItemFn.Seat || d.Fn == ItemFn.Station) it.wear = Math.Min(100, it.wear + 0.4f); }
            for (int i = 0; i < S.awareness.Length; i++) S.awareness[i] = Math.Max(0, S.awareness[i] * 0.995f + 0.002f);
            foreach (var m in S.staff) m.nightsWorked++;
            // Goals: celebrate and pay out.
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
            foreach (var p in CafeContent.Products)
                if (p.UnlockDay == S.day && S.Menu(p.Id) != null) LastDay?.moments.Add($"New on the menu board: {p.Name}.");
            RollEvent();
        }

    }

    static class Ext
    {
        public static int Sum(this List<int> l) { int t = 0; foreach (var v in l) t += v; return t; }
    }
}
