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

    /// The bakery game: the plan (build, bake plan, staff, orders), the bake and the shop, and the books (series tasks B1-B6).
    public sealed class BakeGame : PremisesGame
    {
        static BakeGame() { BakePack.Ensure(); }

        public BakeState S;
        public Phase Phase;
        public BakeDay Day;
        public BakeRecord LastDay;
        public const float Rent = 140f;

        public static readonly List<Goal> GoalList = new List<Goal>
        {
            Goal.Of<BakeGame>("Bake and open for your first day", 0, g => g.S.history.Count >= 1),
            Goal.Of<BakeGame>("Sell 150 bakes in a day", 400, g => g.LastDay != null && g.LastDay.sold >= 150),
            Goal.Of<BakeGame>("Sell 120+ with less than 10% wasted", 500, g => g.LastDay != null && g.LastDay.sold >= 120 && g.LastDay.wasted <= g.LastDay.baked * 0.1f),
            Goal.Of<BakeGame>("Take on a wholesale order (Shop tab)", 300, g => g.S.wholesale.Count > 0),
            Goal.Of<BakeGame>("Make £300 profit in a day", 1000, g => g.LastDay != null && g.LastDay.profit >= 300),
            Goal.Of<BakeGame>("Sell 300 bakes in a day", 1500, g => g.LastDay != null && g.LastDay.sold >= 300),
        };
        public override IList<Goal> Goals => GoalList;

        public BakeGame(BakeState s) : base(s)
        {
            S = s;
            Phase = Phase.Prep;
            if (S.applicants.Count == 0) Applicants();
        }

        // ---- This game's side of the shared rules (engine PremisesGame) ----
        public override IList<GameEvent> Events => BakeEvents.All;
        // Hands-on (shared timing bar).
        public override int AssistWaiting => Phase == Phase.Open && Day != null ? Day.AssistWaiting : 0;
        public override string AssistText => "{0} in the queue. Serve one yourself?";
        public override string AssistHow => "Press Serve (or P) when the marker is over the green.";
        public override string AssistButton => "Serve";
        public override string Assist(float quality) => Day?.Assist(quality);
        public override IList<Scenario> Scenarios => ScenarioList;
        static readonly List<Scenario> ScenarioList = new List<Scenario>
        {
            Scenario.Rescue("the bakery", 3.0f, 28),
            Scenario.Profit(2300, 14),
        };
        protected override IEnumerable<Trophy> GameTrophies => new[]
        {
            new Trophy("sellout", "Sold out", "Sell 300 bakes in a day.", g => ((BakeGame)g).LastDay?.sold >= 300),
            new Trophy("nowaste", "Nothing wasted", "A day with at least 100 bakes sold and none thrown away.", g => ((BakeGame)g).LastDay is BakeRecord r && r.sold >= 100 && r.wasted == 0),
        };
        public override bool IsOpen => Phase == Phase.Open;
        public override bool InReport => Phase == Phase.Report;
        protected override string BuildBlocked => Phase == Phase.Open ? "Wait until you've closed" : null;
        protected override int[] ApplicantRoles => new[] { Roles.Baker, Roles.Counter, Roles.Baker, Roles.Driver };
        protected override uint Uniform => 0xf2ead8;
        protected override float WageBase => 38f;
        protected override float WageStep => 2f;
        protected override int MaxStaff => 8;
        protected override string TooManyStaff => "That's enough staff for a bakery this size";
        protected override string CantSell(PlacedItem it)
        {
            if (it.id == "counter" && Last(it)) return "You need a counter";
            if (it.id == "oven" && Last(it)) return "You need an oven";
            return null;
        }
        protected override string CantFire(StaffMember m)
        {
            if (m.role == Roles.Baker && OnlyOne(m)) return "Someone has to bake";
            return null;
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


        // =====================================================================================
        //  Staff
        // =====================================================================================


        // =====================================================================================
        //  The day
        // =====================================================================================

        public override string Open()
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
            if (_expDay != S.day * 1000 + Today("demand")) { _expDay = S.day * 1000 + Today("demand"); _exp = new BakeDay(this, new Rng(1)).ExpectedTotal(); }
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
            rec.profit = rec.takings + rec.wholesale - rec.cogs - rec.wages - rec.rent;
            S.cash += rec.profit;
            AddReviews(rec.reviews);
            S.reputation = Math.Max(0, Math.Min(100, S.reputation + (rec.satisfaction - 55f) / 12f));
            S.customersTotal += rec.served; S.takingsTotal += rec.takings + rec.wholesale;
            if (rec.sold > S.bestDay) S.bestDay = rec.sold;
            if (rec.wasted > rec.baked / 4 && rec.baked > 0) rec.moments.Add($"{rec.wasted} bakes went unsold. Plan a smaller bake, or mark down earlier.");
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
            foreach (var c in BakeContent.Wholesale)
                if (c.UnlockDay == S.day) LastDay?.moments.Add($"{c.Name} would like a standing order: {c.Blurb} See the Shop tab.");
            RollEvent();
        }

    }

    static class Ext
    {
        public static int Sum(this List<int> l) { int t = 0; foreach (var v in l) t += v; return t; }
    }
}
