using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Gym.Sim
{
    public enum Phase { Prep, Open, Report }

    /// Let's Open A Gym! in the series (series task Y1).
    public sealed class GymPack : GamePack
    {
        public override string Slug => "gym";
        public override string Title => "Let's Open A Gym!";
        protected override void Load() => GymContent.Load();
        public static void Ensure() => Install(new GymPack());
    }

    /// The gym game: the floor, the kit, the classes and the fee; each day's visits; members joining and
    /// leaving (series tasks Y1-Y6).
    public sealed class GymGame : PremisesGame
    {
        static GymGame() { GymPack.Ensure(); }

        public GymState S;
        public Phase Phase;
        public GymDay Day;
        public GymRecord LastDay;
        public const float Rent = 160f;
        public const float ReferenceFee = 32f;

        public static readonly List<Goal> GoalList = new List<Goal>
        {
            Goal.Of<GymGame>("Open for your first day", 0, g => g.S.history.Count >= 1),
            Goal.Of<GymGame>("Reach 300 members", 600, g => g.S.MembersTotal() >= 300),
            Goal.Of<GymGame>("Run three classes in a day", 400, g => g.LastDay != null && g.LastDay.classes >= 3),
            Goal.Of<GymGame>("Make £200 profit in a day", 1000, g => g.LastDay != null && g.LastDay.profit >= 200),
            Goal.Of<GymGame>("Keep 80% of your New Year joiners into spring", 1500, g => g.S.day % 112 >= 64 && g.S.day % 112 < 70 && g.S.members[5] >= 0.8f * g.S.GetFlag("ny_peak") && g.S.GetFlag("ny_peak") > 20),
            Goal.Of<GymGame>("Reach 600 members", 2000, g => g.S.MembersTotal() >= 600),
        };
        public override IList<Goal> Goals => GoalList;

        public GymGame(GymState s) : base(s)
        {
            S = s;
            Phase = Phase.Prep;
            if (S.applicants.Count == 0) Applicants();
        }

        // ---- This game's side of the shared rules (engine PremisesGame) ----
        public override IList<GameEvent> Events => GymEvents.All;
        // Hands-on (shared timing bar).
        public override int AssistWaiting => Phase == Phase.Open && Day != null ? Day.AssistWaiting : 0;
        public override string AssistText => "{0} waiting for the kit. Help them out?";
        public override string AssistHow => "Press Help (or P) when the marker is over the green.";
        public override string AssistButton => "Help";
        public override string Assist(float quality) => Day?.Assist(quality);
        public override IList<Scenario> Scenarios => ScenarioList;
        static readonly List<Scenario> ScenarioList = new List<Scenario>
        {
            Scenario.Rescue("Ironworks Gym", 3.8f, 28),
            Scenario.Profit(1800, 42),
            new Scenario { Id = "members", Name = "Grow the club", Days = 28, Brief = "The landlord will only renew the lease if the gym is busy.",
                Target = "Reach 400 members within 28 days.", Won = g => ((GymGame)g).S.MembersTotal() >= 400 },
        };
        protected override IEnumerable<Trophy> GameTrophies => new[]
        {
            new Trophy("members", "Thousand club", "Reach 1,000 members.", g => ((GymGame)g).S.bestMembers >= 1000),
            new Trophy("classes", "Fully booked", "Fill 60 class places in a day.", g => ((GymGame)g).LastDay?.classPlaces >= 60),
        };
        public override bool IsOpen => Phase == Phase.Open;
        public override bool InReport => Phase == Phase.Report;
        protected override string BuildBlocked => Phase == Phase.Open ? "Wait until you've closed" : null;
        protected override int[] ApplicantRoles => new[] { Roles.Desk, Roles.Instructor, Roles.Trainer, Roles.Trainer, Roles.Cleaner };
        protected override uint Uniform => 0x2b2b2b;
        protected override float WageBase => 38f;
        protected override float WageStep => 2f;
        protected override int MaxStaff => 10;
        protected override string TooManyStaff => "That's enough staff for a gym this size";
        protected override string CantSell(PlacedItem it)
        {
            if (it.id == "desk" && Last(it)) return "You need a front desk";
            return null;
        }
        protected override string CantFire(StaffMember m)
        {
            if (m.role == Roles.Desk && OnlyOne(m)) return "Someone has to run the desk";
            return null;
        }

        public static GymGame NewCareer(ulong seed, int difficulty = 1)
        {
            var s = new GymState { seed = seed, difficulty = difficulty, cash = difficulty == 0 ? 9000 : difficulty == 2 ? 4500 : 6500, rating = 3f, reputation = 10, gridW = 14, gridH = 10, doorX = 6, floor = "rubber", wall = "white" };
            float[] start = { 80, 30, 45, 25, 30, 0 };
            for (int i = 0; i < 6; i++) { s.members[i] = start[i] * (difficulty == 2 ? 0.8f : 1f); s.mood[i] = 62; s.awareness[i] = 0.12f; }
            // An old weights gym above a carpet shop: a desk, some cardio, a rack, a studio and the changing rooms.
            void Put(string id, int x, int y, int rot = 0) => s.items.Add(new PlacedItem { uid = s.nextUid++, id = id, x = x, y = y, rot = rot });
            Put("desk", 5, 1, 0);
            Put("treadmill", 1, 4); Put("treadmill", 2, 4); Put("treadmill", 3, 4);
            Put("bike", 1, 7); Put("bike", 2, 7); Put("bike", 3, 7);
            Put("rack", 9, 4); Put("bench", 9, 7); Put("bench", 12, 4, 1);
            Put("studio", 6, 6);
            Put("lockers", 12, 8);
            Put("water", 0, 1);
            var g = new GymGame(s);
            var desk = g.MakeStaff(Roles.Desk, 10); desk.name = "Kai"; s.staff.Add(desk);
            var inst = g.MakeStaff(Roles.Instructor, 11); inst.name = "Bex"; s.staff.Add(inst);
            g.NewWeather();
            return g;
        }

        public int ClassesPerDay() { int n = 0; foreach (var b in S.classTimes) if (b) n++; return n; }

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
            var day = new GymDay(this, new Rng(S.seed ^ (ulong)(S.day + 1) * 104729UL));
            if (!day.CanOpen(out var why)) return why;
            Day = day;
            Phase = Phase.Open;
            return null;
        }

        int _expDay = -1, _exp;
        /// Roughly how many customers today, for the top bar (worked out once a day: it builds a whole day).
        public int Expected()
        {
            if (_expDay != S.day * 1000 + Today("demand")) { _expDay = S.day * 1000 + Today("demand"); _exp = new GymDay(this, new Rng(1)).ExpectedTotal(); }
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
            // Fees come in every day (a month's fee spread over 28 days); trainers sell sessions; kit costs upkeep.
            int members = S.MembersTotal();
            rec.fees = members * S.fee / GymContent.MonthDays;
            int trainers = S.staff.FindAll(m => m.role == Roles.Trainer).Count;
            rec.pt = Math.Min(trainers * 5, members / 25); rec.ptIncome = rec.pt * 30f;
            int kit = 0; foreach (var it in S.items) if (GymContent.WorkoutOf(it.id) != null) kit++;
            rec.upkeep = kit * 3f;
            rec.profit = rec.fees + rec.ptIncome + rec.bar - rec.barCost - rec.upkeep - rec.wages - rec.rent;
            S.cash += rec.profit;
            Membership(rec);
            AddReviews(rec.reviews);
            S.reputation = Math.Max(0, Math.Min(100, S.reputation + (rec.satisfaction - 55f) / 12f));
            if (S.MembersTotal() > S.bestMembers) S.bestMembers = S.MembersTotal();
            bool cleaner = S.staff.Exists(m => m.role == Roles.Cleaner);
            S.cleanliness = Math.Min(100, S.cleanliness + (cleaner ? 30 : 6));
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
            if (GymContent.January(S.day) && !GymContent.January(S.day - 1)) LastDay?.moments.Add("It's January. Half the town has decided to get fit: expect a rush of New Year joiners, and keep them coming back.");
            RollEvent();
        }

        /// Joiners and leavers each day (series task Y2): word of mouth and price bring people in; a bad mood, a dear
        /// fee and plain February drift take them away.
        void Membership(GymRecord rec)
        {
            float priceF = (float)Math.Pow(ReferenceFee / Math.Max(10f, S.fee), 1.3f);
            float rating = S.reviewCount < 5 ? 1f : 0.6f + S.rating / 8f;
            bool jan = GymContent.January(S.day);
            // How the place feels overall: word gets round, and a rammed, grumpy gym stops attracting anyone.
            float avgMood = 0, n = 0;
            for (int i = 0; i < 6; i++) if (S.members[i] > 1) { avgMood += (S.mood[i] <= 0 ? 60 : S.mood[i]) * S.members[i]; n += S.members[i]; }
            avgMood = n > 0 ? avgMood / n : 60;
            float buzz = Math.Max(0.05f, Math.Min(1.4f, (avgMood - 38f) / 30f));
            // People look round before they join: a packed floor puts them off.
            float places = 0; foreach (var it in S.items) { var w = GymContent.WorkoutOf(it.id); if (w != null) places += w == Workout.Class ? 3 : 1; }
            float busy = places > 0 ? rec.visits / (places * 9f) : 3f;
            buzz *= Math.Max(0.1f, Math.Min(1.2f, 1.6f - busy));
            for (int i = 0; i < GymContent.Crowds.Count; i++)
            {
                var d = GymContent.Crowds[i];
                // Joiners: people who've heard of you, put off by price.
                float join = (0.6f + 6f * S.awareness[i]) * d.Share * 6f * (d.Id == "newyear" ? Math.Max(buzz, 0.7f) : buzz) /* New Year joiners sign up on impulse */ * rating * (float)Math.Pow(priceF, d.PriceSense) * (jan ? (d.Id == "newyear" ? 8f : 1.4f) : d.Id == "newyear" ? 0f : 1f);
                join *= 0.8f + 0.4f * R.NextF();
                // Leavers: a monthly churn rate made worse by a bad mood and a dear fee.
                float mood = S.mood[i] <= 0 ? 60 : S.mood[i];
                float moodF = mood >= 75 ? 0.5f : mood >= 62 ? 1f : mood >= 50 ? 2.5f : mood >= 40 ? 5f : 8f;
                float feeF = (float)Math.Pow(Math.Max(10f, S.fee) / ReferenceFee, d.PriceSense * 1.5f);
                float after = d.Id == "newyear" && !jan ? 2.2f : 1f; // February
                float leave = S.members[i] * d.Churn / GymContent.MonthDays * moodF * feeF * after;
                S.members[i] = Math.Max(0, S.members[i] + join - leave);
                rec.joined += (int)Math.Round(join); rec.left += (int)Math.Round(leave);
                // Word of mouth.
                S.awareness[i] = Math.Max(0, Math.Min(1, S.awareness[i] * 0.995f + (mood >= 65 ? 0.004f : mood < 45 ? -0.003f : 0.001f)));
            }
            if (S.members[5] > S.GetFlag("ny_peak")) S.SetFlag("ny_peak", (int)S.members[5]);
            rec.members = S.MembersTotal();
        }

    }

    static class Ext
    {
        public static int Sum(this List<int> l) { int t = 0; foreach (var v in l) t += v; return t; }
    }
}
