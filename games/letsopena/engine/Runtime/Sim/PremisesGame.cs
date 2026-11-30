using System;
using System.Collections.Generic;

namespace Orion.LetsOpenA
{
    /// The rules every premises shares (series task E3/E13): building (place, move, sell, finishes), staff (applicants,
    /// hiring, letting go, wages), the weather, star ratings from reviews, and the clock. A game subclasses it with its
    /// own day and books; the bits that differ between games (wages, uniforms, what can't be sold) are overrides.
    public abstract class PremisesGame
    {
        public readonly PremisesState Base;
        public Layout L;
        public Rng R;

        protected PremisesGame(PremisesState s)
        {
            Base = s;
            R = new Rng(s.seed + (ulong)s.day * 7919UL);
            L = new Layout(s);
        }

        // ---- The day cycle every game has (prep, open, report, next morning) ----

        public PremisesState State => Base;
        public abstract bool IsOpen { get; }
        public abstract bool InReport { get; }
        /// Opens for the day: null, or why not ("You need a counter").
        public abstract string Open();
        /// Advances an open day by game minutes; true once the day has ended (the report is ready).
        public abstract bool Tick(float minutes);
        public abstract void NextDay();
        /// Why building isn't allowed right now (e.g. while open), or null.
        public string BuildBlockedReason => BuildBlocked;

        // ---- What each game says about itself ----

        /// Null if building is allowed right now, else why not ("Wait until you've closed").
        protected abstract string BuildBlocked { get; }
        /// Roles that turn up looking for work (repeats make a role more common).
        protected abstract int[] ApplicantRoles { get; }
        protected virtual string[] FirstNames => Names.FirstNames;
        protected virtual uint Uniform => 0x3D8A7A;
        protected virtual float WageBase => 38f;
        protected virtual float WageStep => 2f;
        protected virtual int MaxStaff => 8;
        protected virtual string TooManyStaff => "That's enough staff for a place this size";
        /// Why this item can't be sold (the last counter, an occupied room), or null.
        protected virtual string CantSell(PlacedItem it) => null;
        /// Why this item can't be moved right now, or null.
        protected virtual string CantMove(PlacedItem it) => null;
        /// Why this person can't be let go (the last cook), or null.
        protected virtual string CantFire(StaffMember m) => null;

        // ---- Building ----

        public bool Unlocked(ItemDef d) => d.UnlockRep <= Base.day;

        public string Place(string id, int x, int y, int rot)
        {
            if (BuildBlocked != null) return BuildBlocked;
            var d = Catalog.Item(id);
            if (d == null) return "Unknown item";
            if (!Unlocked(d)) return $"Available from day {d.UnlockRep + 1}";
            if (Base.cash < d.Cost) return "Not enough cash";
            var err = L.CanPlace(id, x, y, rot);
            if (err != null) return err;
            Base.cash -= d.Cost;
            Base.items.Add(new PlacedItem { uid = Base.nextUid++, id = id, x = x, y = y, rot = rot });
            L.Rebuild(); L.ClearPathCache();
            return null;
        }

        public string Move(int uid, int x, int y, int rot)
        {
            if (BuildBlocked != null) return BuildBlocked;
            var it = Base.Item(uid);
            if (it == null) return "Gone";
            var why = CantMove(it);
            if (why != null) return why;
            var err = L.CanPlace(it.id, x, y, rot, uid);
            if (err != null) return err;
            it.x = x; it.y = y; it.rot = rot;
            L.Rebuild(); L.ClearPathCache();
            return null;
        }

        public int SellValue(PlacedItem it) => (int)Math.Round(Catalog.Item(it.id).Cost * 0.5f * (1f - it.wear / 200f));

        public string Sell(int uid)
        {
            if (BuildBlocked != null) return BuildBlocked;
            var it = Base.Item(uid);
            if (it == null) return "Gone";
            var why = CantSell(it);
            if (why != null) return why;
            Base.cash += SellValue(it);
            Base.items.Remove(it);
            L.Rebuild(); L.ClearPathCache();
            return null;
        }

        /// One of the item's kind left, so it's the last one (for CantSell).
        protected bool Last(PlacedItem it) => Base.items.FindAll(i => i.id == it.id).Count == 1;

        public string SetFloor(string id) => Finish(id, true);
        public string SetWall(string id) => Finish(id, false);
        string Finish(string id, bool floor)
        {
            var st = (floor ? Catalog.Floors : Catalog.Walls).Find(f => f.Id == id);
            if (st == null) return "Unknown finish";
            if ((floor ? Base.floor : Base.wall) == id) return null;
            if (Base.cash < st.Cost) return "Not enough cash";
            Base.cash -= st.Cost;
            if (floor) Base.floor = id; else Base.wall = id;
            return null;
        }

        // ---- Staff ----

        public StaffMember MakeStaff(int role, int skill)
        {
            var m = new StaffMember
            {
                uid = Base.nextUid++, role = role,
                name = FirstNames[R.Range(0, FirstNames.Length)],
                skill = skill, speed = skill, charm = R.Range(4, 17), stamina = R.Range(6, 17), morale = 75,
                shirt = Uniform, skin = R.Pick(new uint[] { 0xf1c27d, 0xe0ac69, 0xc68642, 0x8d5524, 0xffdbac }), hair = R.Pick(new uint[] { 0x2b1d14, 0x6b4226, 0xd9b26b, 0x1a1a1a, 0xa0522d }),
            };
            m.wage = (int)Math.Round((WageBase + skill * WageStep) * Catalog.Role(role).WageMult);
            return m;
        }

        /// A fresh set of people looking for work (each morning).
        protected void Applicants()
        {
            Base.applicants.Clear();
            var roles = ApplicantRoles;
            for (int i = 0; i < 4; i++) Base.applicants.Add(MakeStaff(roles[R.Range(0, roles.Length)], R.Range(4, 17)));
        }

        public string Hire(int uid)
        {
            var a = Base.applicants.Find(x => x.uid == uid);
            if (a == null) return "They've taken another job";
            if (Base.staff.Count >= MaxStaff) return TooManyStaff;
            Base.applicants.Remove(a); Base.staff.Add(a);
            return null;
        }

        public string Fire(int uid)
        {
            var m = Base.Staff(uid);
            if (m == null) return "Gone";
            var why = CantFire(m);
            if (why != null) return why;
            Base.staff.Remove(m);
            return null;
        }

        /// True if this is the only one on the staff with that role (for CantFire).
        protected bool OnlyOne(StaffMember m) => Base.staff.FindAll(x => x.role == m.role).Count == 1;

        public float WagesPerDay() { float w = 0; foreach (var m in Base.staff) w += m.wage; return w; }

        // ---- The days ----

        /// Tomorrow's weather, by season: more rain in winter, more sun in summer.
        protected void NewWeather()
        {
            float r = R.NextF();
            int season = Base.Season;
            float rain = season == 1 ? 0.45f : season == 3 ? 0.15f : 0.3f, sun = season == 3 ? 0.5f : season == 1 ? 0.1f : 0.25f;
            Base.weather = r < rain ? "Rain" : r < rain + sun ? "Sunny" : "Cloudy";
        }

        /// Today's reviews into the star rating (a rolling average over the last 60) and the list (the last 60 kept).
        protected void AddReviews(List<Review> reviews)
        {
            foreach (var rv in reviews)
            {
                Base.reviews.Add(rv);
                int n = Math.Min(60, Base.reviewCount);
                Base.rating = (Base.rating * n + rv.stars) / (n + 1);
                Base.reviewCount++;
            }
            if (Base.reviews.Count > 60) Base.reviews.RemoveRange(0, Base.reviews.Count - 60);
        }

        /// Starts a new day's random numbers (reproducible from the seed and the day).
        protected void Reseed() => R = new Rng(Base.seed + (ulong)Base.day * 7919UL);

        public string Clock(float minute) { int h = (int)(minute / 60), m = (int)(minute % 60); return $"{h:00}:{m:00}"; }
    }
}
