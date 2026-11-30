using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Hotel.Sim
{
    public enum Phase { Prep, Open, Report }

    /// Let's Open A Hotel! in the series (series task H1).
    public sealed class HotelPack : GamePack
    {
        public override string Slug => "hotel";
        public override string Title => "Let's Open A Hotel!";
        protected override void Load() => HotelContent.Load();
        public static void Ensure() => Install(new HotelPack());
    }

    public sealed class Goal
    {
        public string Text; public int Reward;
        public Func<HotelGame, bool> Done;
    }

    /// The hotel game: rates, rooms and staff; a day of check-outs, housekeeping and check-ins; the night's
    /// takings (series tasks H1-H8).
    public sealed class HotelGame
    {
        static HotelGame() { HotelPack.Ensure(); }

        public HotelState S;
        public Layout L;
        public Phase Phase;
        public HotelDay Day;
        public HotelRecord LastDay;
        public Rng R;
        public const float Rent = 180f;

        public static readonly List<Goal> Goals = new List<Goal>
        {
            new Goal { Text = "Welcome your first guests", Reward = 0, Done = g => g.S.history.Count >= 1 },
            new Goal { Text = "Fill every room for a night", Reward = 800, Done = g => g.LastDay != null && g.LastDay.rooms > 0 && g.LastDay.roomsSold >= g.LastDay.rooms },
            new Goal { Text = "Reach 4 stars with at least 15 reviews", Reward = 1000, Done = g => g.S.rating >= 4f && g.S.reviewCount >= 15 },
            new Goal { Text = "Build a family room or a suite", Reward = 600, Done = g => g.S.items.Exists(i => i.id == "family" || i.id == "suite") },
            new Goal { Text = "Make £600 profit in a day", Reward = 1500, Done = g => g.LastDay != null && g.LastDay.profit >= 600 },
            new Goal { Text = "Run ten rooms at 80% occupancy", Reward = 2500, Done = g => g.LastDay != null && g.LastDay.rooms >= 10 && g.LastDay.Occupancy >= 0.8f },
        };
        public Goal CurrentGoal => S.goalIndex < Goals.Count ? Goals[S.goalIndex] : null;

        public HotelGame(HotelState s)
        {
            S = s;
            R = new Rng(s.seed + (ulong)s.day * 7919UL);
            L = new Layout(S);
            Phase = Phase.Prep;
            if (S.applicants.Count == 0) Applicants();
        }

        public static HotelGame NewCareer(ulong seed, int difficulty = 1)
        {
            var s = new HotelState { seed = seed, difficulty = difficulty, cash = difficulty == 0 ? 16000 : difficulty == 2 ? 8000 : 12000, rating = 3f, reputation = 10, gridW = 16, gridH = 12, doorX = 7, floor = "carpet", wall = "ivory" };
            for (int i = 0; i < s.awareness.Length; i++) s.awareness[i] = 0.15f;
            // A faded townhouse: five rooms along the back, reception and a breakfast room at the front.
            void Put(string id, int x, int y, int rot = 0) => s.items.Add(new PlacedItem { uid = s.nextUid++, id = id, x = x, y = y, rot = rot });
            Put("single", 0, 9); Put("single", 3, 9); Put("double", 6, 9); Put("double", 9, 9); Put("double", 12, 9);
            Put("desk", 9, 3, 0);
            Put("sofa", 13, 3, 0);
            Put("breakfast", 1, 2); Put("breakfast", 4, 2);
            Put("plant", 15, 7); Put("plant", 0, 7);
            var g = new HotelGame(s);
            var r = g.MakeStaff(Roles.Reception, 10); r.name = "Margot"; s.staff.Add(r);
            var h = g.MakeStaff(Roles.Housekeeper, 9); h.name = "Teo"; s.staff.Add(h);
            g.NewWeather();
            return g;
        }

        public int RoomCount() => S.items.FindAll(i => HotelContent.KindOf(i.id) != null).Count;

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
            if (S.stays.Exists(st => st.room == uid)) return "There are guests in that room";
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
            if (it.id == "desk" && S.items.FindAll(i => i.id == "desk").Count == 1) return "You need a reception desk";
            if (S.stays.Exists(st => st.room == uid)) return "There are guests in that room";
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
                name = HotelContent.FirstNames[R.Range(0, HotelContent.FirstNames.Length)],
                skill = skill, speed = skill, charm = R.Range(4, 17), stamina = R.Range(6, 17), morale = 75,
                shirt = 0x1f3b5c, skin = R.Pick(new uint[] { 0xf1c27d, 0xe0ac69, 0xc68642, 0x8d5524, 0xffdbac }), hair = R.Pick(new uint[] { 0x2b1d14, 0x6b4226, 0xd9b26b, 0x1a1a1a, 0xa0522d }),
            };
            m.wage = (int)Math.Round((50 + skill * 2.4f) * Catalog.Role(role).WageMult);
            return m;
        }

        void Applicants()
        {
            S.applicants.Clear();
            int[] roles = { Roles.Reception, Roles.Housekeeper, Roles.Porter, Roles.Cook, Roles.Housekeeper };
            for (int i = 0; i < 4; i++) S.applicants.Add(MakeStaff(roles[R.Range(0, roles.Length)], R.Range(4, 17)));
        }

        public string Hire(int uid)
        {
            var a = S.applicants.Find(x => x.uid == uid);
            if (a == null) return "They've taken another job";
            if (S.staff.Count >= 12) return "That's enough staff for a hotel this size";
            S.applicants.Remove(a); S.staff.Add(a);
            return null;
        }

        public string Fire(int uid)
        {
            var m = S.Staff(uid);
            if (m == null) return "Gone";
            if (m.role == Roles.Reception && S.staff.FindAll(x => x.role == Roles.Reception).Count == 1) return "Someone has to run reception";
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
            var day = new HotelDay(this, new Rng(S.seed ^ (ulong)(S.day + 1) * 104729UL));
            if (!day.CanOpen(out var why)) return why;
            day.TakeBookings();
            Day = day;
            Phase = Phase.Open;
            return null;
        }

        int _expDay = -1, _exp;
        /// Roughly how many customers today, for the top bar (worked out once a day: it builds a whole day).
        public int Expected()
        {
            if (_expDay != S.day) { _expDay = S.day; int keep = S.nextStay; var d = new HotelDay(this, new Rng(S.seed + (ulong)S.day)); d.TakeBookings(); _exp = d.Booked; S.nextStay = keep; }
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
            float energy = rec.roomsSold * 6f;
            rec.cleaning += energy;
            rec.profit = rec.roomTakings + rec.breakfastTakings - rec.cleaning - rec.wages - rec.rent;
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
            S.guestsTotal += rec.arrivals; S.takingsTotal += rec.roomTakings + rec.breakfastTakings;
            if (rec.turnedAway > 3 && rec.roomsSold >= rec.rooms) rec.moments.Add($"Full tonight: {rec.turnedAway} enquiries turned away. Time for more rooms, or a higher rate?");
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
            if (S.day == 4) LastDay?.moments.Add("The builders say the old store room could become a family room (Build, Rooms).");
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
