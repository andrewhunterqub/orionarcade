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

    public sealed class Goal
    {
        public string Text; public int Reward;
        public Func<GymGame, bool> Done;
    }

    /// The gym game: the floor, the kit, the classes and the fee; each day's visits; members joining and
    /// leaving (series tasks Y1-Y6).
    public sealed class GymGame
    {
        static GymGame() { GymPack.Ensure(); }

        public GymState S;
        public Layout L;
        public Phase Phase;
        public GymDay Day;
        public GymRecord LastDay;
        public Rng R;
        public const float Rent = 160f;
        public const float ReferenceFee = 32f;

        public static readonly List<Goal> Goals = new List<Goal>
        {
            new Goal { Text = "Open for your first day", Reward = 0, Done = g => g.S.history.Count >= 1 },
            new Goal { Text = "Reach 300 members", Reward = 600, Done = g => g.S.MembersTotal() >= 300 },
            new Goal { Text = "Run three classes in a day", Reward = 400, Done = g => g.LastDay != null && g.LastDay.classes >= 3 },
            new Goal { Text = "Make £200 profit in a day", Reward = 1000, Done = g => g.LastDay != null && g.LastDay.profit >= 200 },
            new Goal { Text = "Keep 80% of your New Year joiners into spring", Reward = 1500, Done = g => g.S.day % 112 >= 64 && g.S.day % 112 < 70 && g.S.members[5] >= 0.8f * g.S.GetFlag("ny_peak") && g.S.GetFlag("ny_peak") > 20 },
            new Goal { Text = "Reach 600 members", Reward = 2000, Done = g => g.S.MembersTotal() >= 600 },
        };
        public Goal CurrentGoal => S.goalIndex < Goals.Count ? Goals[S.goalIndex] : null;

        public GymGame(GymState s)
        {
            S = s;
            R = new Rng(s.seed + (ulong)s.day * 7919UL);
            L = new Layout(S);
            Phase = Phase.Prep;
            if (S.applicants.Count == 0) Applicants();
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
            if (it.id == "desk" && S.items.FindAll(i => i.id == "desk").Count == 1) return "You need a front desk";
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
                name = GymContent.FirstNames[R.Range(0, GymContent.FirstNames.Length)],
                skill = skill, speed = skill, charm = R.Range(4, 17), stamina = R.Range(6, 17), morale = 75,
                shirt = 0x2b2b2b, skin = R.Pick(new uint[] { 0xf1c27d, 0xe0ac69, 0xc68642, 0x8d5524, 0xffdbac }), hair = R.Pick(new uint[] { 0x2b1d14, 0x6b4226, 0xd9b26b, 0x1a1a1a, 0xa0522d }),
            };
            m.wage = (int)Math.Round((38 + skill * 2f) * Catalog.Role(role).WageMult);
            return m;
        }

        void Applicants()
        {
            S.applicants.Clear();
            int[] roles = { Roles.Desk, Roles.Instructor, Roles.Trainer, Roles.Trainer, Roles.Cleaner };
            for (int i = 0; i < 4; i++) S.applicants.Add(MakeStaff(roles[R.Range(0, roles.Length)], R.Range(4, 17)));
        }

        public string Hire(int uid)
        {
            var a = S.applicants.Find(x => x.uid == uid);
            if (a == null) return "They've taken another job";
            if (S.staff.Count >= 10) return "That's enough staff for a gym this size";
            S.applicants.Remove(a); S.staff.Add(a);
            return null;
        }

        public string Fire(int uid)
        {
            var m = S.Staff(uid);
            if (m == null) return "Gone";
            if (m.role == Roles.Desk && S.staff.FindAll(x => x.role == Roles.Desk).Count == 1) return "Someone has to run the desk";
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
            if (_expDay != S.day) { _expDay = S.day; _exp = new GymDay(this, new Rng(1)).ExpectedTotal(); }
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
            // Fees come in every day (a month's fee spread over 28 days); trainers sell sessions; kit costs upkeep.
            int members = S.MembersTotal();
            rec.fees = members * S.fee / GymContent.MonthDays;
            int trainers = S.staff.FindAll(m => m.role == Roles.Trainer).Count;
            rec.pt = Math.Min(trainers * 5, members / 25); rec.ptIncome = rec.pt * 30f;
            int kit = 0; foreach (var it in S.items) if (GymContent.WorkoutOf(it.id) != null) kit++;
            rec.upkeep = kit * 3f;
            rec.profit = rec.fees + rec.ptIncome - rec.upkeep - rec.wages - rec.rent;
            S.cash += rec.profit;
            Membership(rec);
            foreach (var rv in rec.reviews)
            {
                S.reviews.Add(rv);
                int n = Math.Min(60, S.reviewCount);
                S.rating = (S.rating * n + rv.stars) / (n + 1);
                S.reviewCount++;
            }
            if (S.reviews.Count > 60) S.reviews.RemoveRange(0, S.reviews.Count - 60);
            S.reputation = Math.Max(0, Math.Min(100, S.reputation + (rec.satisfaction - 55f) / 12f));
            if (S.MembersTotal() > S.bestMembers) S.bestMembers = S.MembersTotal();
            bool cleaner = S.staff.Exists(m => m.role == Roles.Cleaner);
            S.cleanliness = Math.Min(100, S.cleanliness + (cleaner ? 30 : 6));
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
            if (GymContent.January(S.day) && !GymContent.January(S.day - 1)) LastDay?.moments.Add("It's January. Half the town has decided to get fit: expect a rush of New Year joiners, and keep them coming back.");
        }

        void NewWeather()
        {
            float r = R.NextF();
            int season = S.Season;
            float rain = season == 1 ? 0.45f : season == 3 ? 0.15f : 0.3f, sun = season == 3 ? 0.5f : season == 1 ? 0.1f : 0.25f;
            S.weather = r < rain ? "Rain" : r < rain + sun ? "Sunny" : "Cloudy";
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

        public string Clock(float minute) { int h = (int)(minute / 60), m = (int)(minute % 60); return $"{h:00}:{m:00}"; }
    }

    static class Ext
    {
        public static int Sum(this List<int> l) { int t = 0; foreach (var v in l) t += v; return t; }
    }
}
