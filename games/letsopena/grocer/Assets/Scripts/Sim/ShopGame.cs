using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Shop.Sim
{
    public enum Phase { Prep, Open, Report }

    /// Let's Open A Shop! in the series (series task G1).
    public sealed class ShopPack : GamePack
    {
        public override string Slug => "grocer";
        public override string Title => "Let's Open A Shop!";
        protected override void Load() => ShopContent.Load();
        public static void Ensure() => Install(new ShopPack());
    }

    /// The shop game: the evening's order and the layout, the day, the books (series tasks G1-G6).
    public sealed class ShopGame : PremisesGame
    {
        static ShopGame() { ShopPack.Ensure(); }

        public ShopState S;
        public Phase Phase;
        public ShopDay Day;
        public ShopRecord LastDay;
        public const float Rent = 150f;

        public static readonly List<Goal> GoalList = new List<Goal>
        {
            Goal.Of<ShopGame>("Open for your first day", 0, g => g.S.history.Count >= 1),
            Goal.Of<ShopGame>("Serve 150 customers in a day", 400, g => g.LastDay != null && g.LastDay.served >= 150),
            Goal.Of<ShopGame>("Serve 120+ with fewer than 20 missed items", 500, g => g.LastDay != null && g.LastDay.served >= 120 && g.LastDay.missed < 20),
            Goal.Of<ShopGame>("Make £300 profit in a day", 1000, g => g.LastDay != null && g.LastDay.profit >= 300),
            Goal.Of<ShopGame>("Reach 4 stars with at least 20 reviews", 800, g => g.S.rating >= 4f && g.S.reviewCount >= 20),
            Goal.Of<ShopGame>("Serve 300 customers in a day", 1500, g => g.LastDay != null && g.LastDay.served >= 300),
        };

        /// How many units the fixtures of one kind hold between them.
        public static int Capacity(ShopState s, Fixture f) { int n = 0; foreach (var it in s.items) if (ShopContent.FixtureOf(it.id) == f) n++; return n * ShopContent.FixtureCap[(int)f]; }
        public override IList<Goal> Goals => GoalList;

        public ShopGame(ShopState s) : base(s)
        {
            S = s;
            Phase = Phase.Prep;
            if (S.applicants.Count == 0) Applicants();
        }

        // ---- Special offer (task G4) ----

        /// The offer price is three quarters of the usual price.
        public const float OfferPrice = 0.75f;

        /// Puts a range on offer (or takes it off with null/""). Only between days.
        public string SetOffer(string id)
        {
            if (Phase == Phase.Open) return "Change the offer before you open";
            if (!string.IsNullOrEmpty(id) && S.Line(id) == null) return "Unknown range";
            S.offer = id ?? "";
            return null;
        }

        // ---- This game's side of the shared rules (engine PremisesGame) ----
        public override IList<GameEvent> Events => ShopEvents.All;
        // Hands-on (shared timing bar).
        public override int AssistWaiting => Phase == Phase.Open && Day != null ? Day.AssistWaiting : 0;
        public override string AssistText => "{0} waiting at the tills. Open one yourself?";
        public override string AssistHow => "Press Scan (or P) when the marker is over the green.";
        public override string AssistButton => "Scan";
        public override string Assist(float quality) => Day?.Assist(quality);
        public override IList<Scenario> Scenarios => ScenarioList;
        static readonly List<Scenario> ScenarioList = new List<Scenario>
        {
            Scenario.Rescue("the shop", 2.7f, 35),
            Scenario.Profit(5000, 14),
        };
        protected override IEnumerable<Trophy> GameTrophies => new[]
        {
            new Trophy("busy", "Pillar of the parade", "Serve 250 customers in a day.", g => ((ShopGame)g).S.bestDay >= 250),
            new Trophy("stocked", "Everything in stock", "A day with 200 served and nobody leaving without something they came for.", g => ((ShopGame)g).LastDay is ShopRecord r && r.served >= 200 && r.missed == 0),
        };
        public override bool IsOpen => Phase == Phase.Open;
        public override bool InReport => Phase == Phase.Report;
        protected override string BuildBlocked => Phase == Phase.Open ? "Wait until you've closed" : null;
        protected override int[] ApplicantRoles => new[] { Roles.Till, Roles.Stacker, Roles.Till, Roles.Security };
        protected override uint Uniform => 0x2e7d32;
        protected override float WageBase => 38f;
        protected override float WageStep => 2f;
        protected override int MaxStaff => 8;
        protected override string TooManyStaff => "That's enough staff for a shop this size";
        protected override string CantSell(PlacedItem it)
        {
            if (it.id == "till" && Last(it)) return "You need a till";
            return null;
        }
        protected override string CantFire(StaffMember m)
        {
            if (m.role == Roles.Till && OnlyOne(m)) return "Someone has to work the till";
            return null;
        }

        public static ShopGame NewCareer(ulong seed, int difficulty = 1)
        {
            var s = new ShopState { seed = seed, difficulty = difficulty, cash = difficulty == 0 ? 7000 : difficulty == 2 ? 3500 : 5000, rating = 3f, reputation = 10, gridW = 12, gridH = 10, doorX = 5, floor = "lino", wall = "white" };
            for (int i = 0; i < s.awareness.Length; i++) s.awareness[i] = 0.12f;
            foreach (var r in ShopContent.Ranges) s.stock.Add(new StockLine { id = r.Id, stock = r.UnlockDay == 0 ? (r.Fixture == Fixture.Shelf ? 70 : 45) : 0, order = r.UnlockDay == 0 ? (r.Fixture == Fixture.Shelf ? 40 : 55) : 0, markup = r.Fixture == Fixture.Shelf ? 0.6f : 0.7f });
            // A tired corner shop: one till by the door, a few aisles, the fridges at the back.
            void Put(string id, int x, int y, int rot = 0) => s.items.Add(new PlacedItem { uid = s.nextUid++, id = id, x = x, y = y, rot = rot });
            Put("till", 8, 1, 0);
            Put("produce", 1, 1, 0);
            Put("breadrack", 3, 1, 0);
            Put("shelf", 2, 4, 0); Put("shelf", 2, 6, 2);
            Put("shelf", 7, 4, 0); Put("shelf", 7, 6, 2);
            Put("fridge", 3, 9, 0); Put("fridge", 7, 9, 0);
            Put("rug", 5, 1, 0);
            // Opening stock and the first order fit the fixtures you start with (the first delivery used to overflow the
            // produce stand and bread rack): each range gets its share of the room, a little under half on display and half ordered.
            for (int f = 0; f < 4; f++)
            {
                var lines = s.stock.FindAll(l => ShopContent.Range(l.id).Fixture == (Fixture)f && ShopContent.Range(l.id).UnlockDay == 0);
                if (lines.Count == 0) continue;
                int share = Capacity(s, (Fixture)f) / lines.Count;
                foreach (var l in lines) { l.stock = Math.Min(l.stock, (int)(share * 0.45f)); l.order = Math.Min(l.order, (int)(share * 0.5f)); }
            }
            var g = new ShopGame(s);
            var till = g.MakeStaff(Roles.Till, 10); till.name = "Asha"; s.staff.Add(till);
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
            var day = new ShopDay(this, new Rng(S.seed ^ (ulong)(S.day + 1) * 104729UL));
            if (!day.CanOpen(out var why)) return why;
            day.Deliver();
            Day = day;
            Phase = Phase.Open;
            return null;
        }

        int _expDay = -1, _exp;
        /// Roughly how many customers today, for the top bar (worked out once a day: it builds a whole day).
        public int Expected()
        {
            if (_expDay != S.day * 1000 + Today("demand")) { _expDay = S.day * 1000 + Today("demand"); _exp = new ShopDay(this, new Rng(1)).ExpectedTotal(); }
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
            // Overnight: what's left of the fresh stuff goes off, and without security some stock walks out.
            bool security = S.staff.Exists(m => m.role == Roles.Security);
            foreach (var l in S.stock)
            {
                var rd = ShopContent.Range(l.id);
                int off = (int)Math.Round(l.stock * rd.Spoil); l.stock -= off; l.spoiledLast = off; rec.spoiled += off;
                if (!security && l.stock > 0) { int gone = (int)Math.Round(l.stock * 0.02f + (R.Chance(0.1) ? 2 : 0)); gone = Math.Min(gone, l.stock); l.stock -= gone; rec.stolen += gone; }
            }
            if (rec.stolen > 8) rec.moments.Add($"{rec.stolen} items went missing today. Security would put a stop to it.");
            rec.profit = rec.takings - rec.stockCost - rec.wages - rec.rent;
            S.cash += rec.profit;
            AddReviews(rec.reviews);
            S.reputation = Math.Max(0, Math.Min(100, S.reputation + (rec.satisfaction - 55f) / 12f));
            S.customersTotal += rec.served; S.takingsTotal += rec.takings;
            if (rec.served > S.bestDay) S.bestDay = rec.served;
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
            foreach (var r in ShopContent.Ranges)
                if (r.UnlockDay == S.day) LastDay?.moments.Add($"A supplier's offering {r.Name.ToLowerInvariant()}: set an order on the Stock tab.");
            RollEvent();
        }

    }

    static class Ext
    {
        public static int Sum(this List<int> l) { int t = 0; foreach (var v in l) t += v; return t; }
    }
}
