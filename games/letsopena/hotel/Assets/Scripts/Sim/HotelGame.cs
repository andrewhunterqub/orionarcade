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

    /// The hotel game: rates, rooms and staff; a day of check-outs, housekeeping and check-ins; the night's
    /// takings (series tasks H1-H8).
    public sealed class HotelGame : PremisesGame
    {
        static HotelGame() { HotelPack.Ensure(); }

        public HotelState S;
        public Phase Phase;
        public HotelDay Day;
        public HotelRecord LastDay;
        public const float Rent = 180f;

        public static readonly List<Goal> GoalList = new List<Goal>
        {
            Goal.Of<HotelGame>("Welcome your first guests", 0, g => g.S.history.Count >= 1),
            Goal.Of<HotelGame>("Fill every room for a night", 800, g => g.LastDay != null && g.LastDay.rooms > 0 && g.LastDay.roomsSold >= g.LastDay.rooms),
            Goal.Of<HotelGame>("Reach 4 stars with at least 15 reviews", 1000, g => g.S.rating >= 4f && g.S.reviewCount >= 15),
            Goal.Of<HotelGame>("Build a family room or a suite", 600, g => g.S.items.Exists(i => i.id == "family" || i.id == "suite")),
            Goal.Of<HotelGame>("Make £600 profit in a day", 1500, g => g.LastDay != null && g.LastDay.profit >= 600),
            Goal.Of<HotelGame>("Run ten rooms at 80% occupancy", 2500, g => g.LastDay != null && g.LastDay.rooms >= 10 && g.LastDay.Occupancy >= 0.8f),
        };
        public override IList<Goal> Goals => GoalList;

        public HotelGame(HotelState s) : base(s)
        {
            S = s;
            Phase = Phase.Prep;
            if (S.applicants.Count == 0) Applicants();
        }

        // ---- This game's side of the shared rules (engine PremisesGame) ----
        public override IList<GameEvent> Events => HotelEvents.All;
        // Hands-on (shared timing bar).
        public override int AssistWaiting => Phase == Phase.Open && Day != null ? Day.AssistWaiting : 0;
        public override string AssistText => "{0} waiting at reception. Take the next one?";
        public override string AssistHow => "Press Next guest (or P) when the marker is over the green.";
        public override string AssistButton => "Next guest";
        public override string Assist(float quality) => Day?.Assist(quality);
        public override IList<Scenario> Scenarios => ScenarioList;
        static readonly List<Scenario> ScenarioList = new List<Scenario>
        {
            Scenario.Rescue("The Albany", 2.8f, 42),
            Scenario.Profit(3500, 21),
        };
        protected override IEnumerable<Trophy> GameTrophies => new[]
        {
            new Trophy("full", "No vacancies", "Every room sold for the night (with at least eight rooms).", g => ((HotelGame)g).LastDay is HotelRecord r && r.rooms >= 8 && r.roomsSold >= r.rooms),
            new Trophy("guests", "Three hundred guests", "Welcome 300 guests.", g => ((HotelGame)g).S.guestsTotal >= 300),
        };
        public override bool IsOpen => Phase == Phase.Open;
        public override bool InReport => Phase == Phase.Report;
        protected override string BuildBlocked => Phase == Phase.Open ? "Wait until you've closed" : null;
        protected override int[] ApplicantRoles => new[] { Roles.Reception, Roles.Housekeeper, Roles.Porter, Roles.Cook, Roles.Housekeeper };
        protected override uint Uniform => 0x1f3b5c;
        protected override float WageBase => 50f;
        protected override float WageStep => 2.4f;
        protected override int MaxStaff => 12;
        protected override string TooManyStaff => "That's enough staff for a hotel this size";
        protected override string CantSell(PlacedItem it)
        {
            if (it.id == "desk" && Last(it)) return "You need a reception desk";
            if (S.stays.Exists(st => st.room == it.uid)) return "There are guests in that room";
            return null;
        }
        protected override string CantFire(StaffMember m)
        {
            if (m.role == Roles.Reception && OnlyOne(m)) return "Someone has to run reception";
            return null;
        }
        protected override string CantMove(PlacedItem it)
        {
            if (S.stays.Exists(st => st.room == it.uid)) return "There are guests in that room";
            return null;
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


        // =====================================================================================
        //  Staff
        // =====================================================================================


        // =====================================================================================
        //  The day
        // =====================================================================================

        public override string Open()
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
            if (_expDay != S.day * 1000 + Today("demand")) { _expDay = S.day * 1000 + Today("demand"); int keep = S.nextStay; var d = new HotelDay(this, new Rng(S.seed + (ulong)S.day)); d.TakeBookings(); _exp = d.Booked; S.nextStay = keep; }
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
            float energy = rec.roomsSold * 6f;
            rec.cleaning += energy;
            rec.profit = rec.roomTakings + rec.breakfastTakings - rec.cleaning - rec.wages - rec.rent;
            S.cash += rec.profit;
            AddReviews(rec.reviews);
            S.reputation = Math.Max(0, Math.Min(100, S.reputation + (rec.satisfaction - 55f) / 12f));
            S.guestsTotal += rec.arrivals; S.takingsTotal += rec.roomTakings + rec.breakfastTakings;
            if (rec.turnedAway > 3 && rec.roomsSold >= rec.rooms) rec.moments.Add($"Full tonight: {rec.turnedAway} enquiries turned away. Time for more rooms, or a higher rate?");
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
            if (S.day == 4) LastDay?.moments.Add("The builders say the old store room could become a family room (Build, Rooms).");
            RollEvent();
        }

    }

    static class Ext
    {
        public static int Sum(this List<int> l) { int t = 0; foreach (var v in l) t += v; return t; }
    }
}
