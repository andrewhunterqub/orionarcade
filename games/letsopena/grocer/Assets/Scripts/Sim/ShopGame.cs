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

    public sealed class Goal
    {
        public string Text; public int Reward;
        public Func<ShopGame, bool> Done;
    }

    /// The shop game: the evening's order and the layout, the day, the books (series tasks G1-G6).
    public sealed class ShopGame
    {
        static ShopGame() { ShopPack.Ensure(); }

        public ShopState S;
        public Layout L;
        public Phase Phase;
        public ShopDay Day;
        public ShopRecord LastDay;
        public Rng R;
        public const float Rent = 150f;

        public static readonly List<Goal> Goals = new List<Goal>
        {
            new Goal { Text = "Open for your first day", Reward = 0, Done = g => g.S.history.Count >= 1 },
            new Goal { Text = "Serve 150 customers in a day", Reward = 400, Done = g => g.LastDay != null && g.LastDay.served >= 150 },
            new Goal { Text = "Serve 120+ with fewer than 20 missed items", Reward = 500, Done = g => g.LastDay != null && g.LastDay.served >= 120 && g.LastDay.missed < 20 },
            new Goal { Text = "Make £300 profit in a day", Reward = 1000, Done = g => g.LastDay != null && g.LastDay.profit >= 300 },
            new Goal { Text = "Reach 4 stars with at least 20 reviews", Reward = 800, Done = g => g.S.rating >= 4f && g.S.reviewCount >= 20 },
            new Goal { Text = "Serve 300 customers in a day", Reward = 1500, Done = g => g.LastDay != null && g.LastDay.served >= 300 },
        };

        /// How many units the fixtures of one kind hold between them.
        public static int Capacity(ShopState s, Fixture f) { int n = 0; foreach (var it in s.items) if (ShopContent.FixtureOf(it.id) == f) n++; return n * ShopContent.FixtureCap[(int)f]; }
        public Goal CurrentGoal => S.goalIndex < Goals.Count ? Goals[S.goalIndex] : null;

        public ShopGame(ShopState s)
        {
            S = s;
            R = new Rng(s.seed + (ulong)s.day * 7919UL);
            L = new Layout(S);
            Phase = Phase.Prep;
            if (S.applicants.Count == 0) Applicants();
        }

        public static ShopGame NewCareer(ulong seed, int difficulty = 1)
        {
            var s = new ShopState { seed = seed, difficulty = difficulty, cash = difficulty == 0 ? 7000 : difficulty == 2 ? 3500 : 5000, rating = 3f, reputation = 10, gridW = 12, gridH = 10, doorX = 5, floor = "lino", wall = "white" };
            for (int i = 0; i < s.awareness.Length; i++) s.awareness[i] = 0.12f;
            foreach (var r in ShopContent.Ranges) s.stock.Add(new StockLine { id = r.Id, stock = r.UnlockDay == 0 ? 40 : 0, order = r.UnlockDay == 0 ? (r.Fixture == Fixture.Shelf ? 30 : 45) : 0, markup = r.Fixture == Fixture.Shelf ? 0.6f : 0.7f });
            // A tired corner shop: one till by the door, a few aisles, the fridges at the back.
            void Put(string id, int x, int y, int rot = 0) => s.items.Add(new PlacedItem { uid = s.nextUid++, id = id, x = x, y = y, rot = rot });
            Put("till", 8, 1, 0);
            Put("produce", 1, 1, 0);
            Put("breadrack", 3, 1, 0);
            Put("shelf", 2, 4, 0); Put("shelf", 2, 6, 2);
            Put("shelf", 7, 4, 0); Put("shelf", 7, 6, 2);
            Put("fridge", 3, 9, 2); Put("fridge", 7, 9, 2);
            Put("rug", 5, 1, 0);
            var g = new ShopGame(s);
            var till = g.MakeStaff(Roles.Till, 10); till.name = "Asha"; s.staff.Add(till);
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
            if (it.id == "till" && S.items.FindAll(i => i.id == "till").Count == 1) return "You need a till";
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
                name = ShopContent.FirstNames[R.Range(0, ShopContent.FirstNames.Length)],
                skill = skill, speed = skill, charm = R.Range(4, 17), stamina = R.Range(6, 17), morale = 75,
                shirt = 0x2e7d32, skin = R.Pick(new uint[] { 0xf1c27d, 0xe0ac69, 0xc68642, 0x8d5524, 0xffdbac }), hair = R.Pick(new uint[] { 0x2b1d14, 0x6b4226, 0xd9b26b, 0x1a1a1a, 0xa0522d }),
            };
            m.wage = (int)Math.Round((38 + skill * 2f) * Catalog.Role(role).WageMult);
            return m;
        }

        void Applicants()
        {
            S.applicants.Clear();
            int[] roles = { Roles.Till, Roles.Stacker, Roles.Till, Roles.Security };
            for (int i = 0; i < 4; i++) S.applicants.Add(MakeStaff(roles[R.Range(0, roles.Length)], R.Range(4, 17)));
        }

        public string Hire(int uid)
        {
            var a = S.applicants.Find(x => x.uid == uid);
            if (a == null) return "They've taken another job";
            if (S.staff.Count >= 8) return "That's enough staff for a shop this size";
            S.applicants.Remove(a); S.staff.Add(a);
            return null;
        }

        public string Fire(int uid)
        {
            var m = S.Staff(uid);
            if (m == null) return "Gone";
            if (m.role == Roles.Till && S.staff.FindAll(x => x.role == Roles.Till).Count == 1) return "Someone has to work the till";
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
            if (_expDay != S.day) { _expDay = S.day; _exp = new ShopDay(this, new Rng(1)).ExpectedTotal(); }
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
            foreach (var rv in rec.reviews)
            {
                S.reviews.Add(rv);
                int n = Math.Min(60, S.reviewCount);
                S.rating = (S.rating * n + rv.stars) / (n + 1);
                S.reviewCount++;
            }
            if (S.reviews.Count > 60) S.reviews.RemoveRange(0, S.reviews.Count - 60);
            S.reputation = Math.Max(0, Math.Min(100, S.reputation + (rec.satisfaction - 55f) / 12f));
            S.customersTotal += rec.served; S.takingsTotal += rec.takings;
            if (rec.served > S.bestDay) S.bestDay = rec.served;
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
            foreach (var r in ShopContent.Ranges)
                if (r.UnlockDay == S.day) LastDay?.moments.Add($"A supplier's offering {r.Name.ToLowerInvariant()}: set an order on the Stock tab.");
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
