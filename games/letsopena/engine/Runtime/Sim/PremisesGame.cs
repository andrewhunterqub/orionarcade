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
            Spent(d.Cost);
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
            Spent(-SellValue(it));
            Base.items.Remove(it);
            L.Rebuild(); L.ClearPathCache();
            return null;
        }

        /// Money put into building (less what selling got back): a scenario's profit leaves it out.
        public int BuildingSpend => Base.GetFlag("building_spend");
        void Spent(float amount) => Base.SetFlag("building_spend", BuildingSpend + (int)Math.Round(amount));

        /// What a repair costs: up to a third of the price, in proportion to the wear.
        public int RepairCost(PlacedItem it) => (int)Math.Ceiling(Catalog.Item(it.id).Cost * 0.33f * it.wear / 100f);

        /// Repairs an item back to as-new (between days).
        public string Repair(int uid)
        {
            if (BuildBlocked != null) return BuildBlocked;
            var it = Base.Item(uid);
            if (it == null) return "Gone";
            if (it.wear < 5) return "It's as good as new";
            int cost = RepairCost(it);
            if (Base.cash < cost) return "Not enough cash";
            Base.cash -= cost; it.wear = 0;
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
            Spent(st.Cost);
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

        // ---- Morning events (shared): rolled each morning, one at a time, with a few days between them ----

        /// This game's events (null for none).
        public virtual IList<GameEvent> Events => null;
        /// Days between one event and the next.
        protected virtual int EventGap => 3;
        /// Chance of an event on a morning one is allowed (each event's Chance weighs which one it is).
        protected virtual float EventChance => 0.35f;

        /// The event waiting for a choice this morning, or null (saved in the state, so a reload keeps it).
        public GameEvent PendingEvent
        {
            get
            {
                if (string.IsNullOrEmpty(Base.pendingCard) || Events == null) return null;
                foreach (var e in Events) if (e.Id == Base.pendingCard) return e;
                return null;
            }
        }

        /// Call at the end of NextDay. Uses its own random numbers, so the day itself plays out as before.
        protected void RollEvent()
        {
            Base.flags.RemoveAll(f => f.key.Contains("@") && int.TryParse(f.key.Substring(f.key.IndexOf('@') + 1), out int d) && d < Base.day);
            if (Events == null || PendingEvent != null) return;
            if (Base.cardHistory.Count > 0 && Base.day - Base.GetFlag("last_event_day") < EventGap) return;
            var r = new Rng(Base.seed * 31UL + (ulong)Base.day * 104729UL + 17UL);
            var options = new List<GameEvent>();
            foreach (var e in Events)
            {
                if (Base.day < e.FromDay) continue;
                if (e.Once && Base.cardHistory.Contains(e.Id)) continue;
                if (e.When != null && !e.When(this)) continue;
                options.Add(e);
            }
            if (options.Count == 0 || r.NextF() >= EventChance) return;
            float total = 0; foreach (var e in options) total += e.Chance;
            float x = r.NextF() * total;
            foreach (var e in options) { x -= e.Chance; if (x <= 0) { Base.pendingCard = e.Id; return; } }
            Base.pendingCard = options[options.Count - 1].Id;
        }

        /// Makes a specific event wait (tests, QA).
        public void ForceEvent(string id) => Base.pendingCard = id;

        /// Picks choice i of the waiting event; returns what happened (or why not).
        public string ChooseEvent(int i)
        {
            var e = PendingEvent;
            if (e == null) return "Nothing to decide";
            if (i < 0 || i >= e.Choices.Length) return "No such choice";
            Base.pendingCard = null;
            Base.cardHistory.Add(e.Id);
            if (Base.cardHistory.Count > 60) Base.cardHistory.RemoveAt(0);
            Base.SetFlag("last_event_day", Base.day);
            return e.Choices[i].Apply(this);
        }

        // ---- What events can do (shared effects; a game's own effects cast to its type) ----

        /// A flag that only lasts today (e.g. "demand" +30, "slow" 25).
        public void SetToday(string key, int value) => Base.SetFlag(key + "@" + Base.day, value);
        public int Today(string key) => Base.GetFlag(key + "@" + Base.day);
        /// How busy today is compared with normal (events: a festival nearby, roadworks outside). Day sims multiply by it.
        public float DemandToday => Math.Max(0.1f, 1f + Today("demand") / 100f);

        public string Pay(float amount, string text) { Base.cash -= amount; return text; }
        public string Morale(float delta, string text)
        {
            foreach (var m in Base.staff) m.morale = Math.Max(0, Math.Min(100, m.morale + delta));
            return text;
        }
        /// Nudges the star rating (as if a review or two came in), within 1..5.
        public string Reputation(float delta, string text) { Base.rating = Math.Max(1f, Math.Min(5f, Base.rating + delta)); return text; }
        /// Wears (or repairs, with a negative amount) every item that matches.
        public string Wear(Func<ItemDef, bool> which, float amount, string text)
        {
            foreach (var it in Base.items) { var d = Catalog.Item(it.id); if (d != null && which(d)) it.wear = Math.Max(0, Math.Min(100, it.wear + amount)); }
            return text;
        }
        public bool Has(Func<ItemDef, bool> which) => Base.items.Exists(it => { var d = Catalog.Item(it.id); return d != null && which(d); });

        // ---- Goals (shared): one at a time in the goal box, paid out at closing ----

        /// This game's own goals, in order (the shared long-game goals follow them).
        public virtual IList<Goal> Goals => null;
        public List<Goal> AllGoals
        {
            get
            {
                if (Goals == null) return null;
                var l = new List<Goal>(Goals);
                if (Base.mode == 0) l.AddRange(Goal.CareerCommon);   // careers only
                return l;
            }
        }
        /// The goal box shows the first goal not yet done; goals further down the list still count (and pay)
        /// if you get there first, so one hard goal never holds the whole career up.
        public Goal CurrentGoal { get { var all = AllGoals; return all != null && Base.goalIndex < all.Count ? all[Base.goalIndex] : null; } }
        public bool GoalDone(int i) => i < Base.goalIndex || Base.tags.Contains("goal:" + i);
        public int GoalsDone { get { int n = 0; for (int i = 0; i < GoalCount; i++) if (GoalDone(i)) n++; return n; } }
        public int GoalCount => AllGoals?.Count ?? 0;

        /// Call at closing (after the day's record is in place): pays out every goal now done.
        protected void CheckGoals(List<string> moments)
        {
            var all = AllGoals;
            if (all == null) return;
            for (int i = Base.goalIndex; i < all.Count; i++)
            {
                if (GoalDone(i) || !all[i].Done(this)) continue;
                Base.cash += all[i].Reward;
                moments.Add($"Goal done: {all[i].Text}" + (all[i].Reward > 0 ? $". +£{all[i].Reward}" : "."));
                Base.tags.Add("goal:" + i);
            }
            while (Base.goalIndex < all.Count && GoalDone(Base.goalIndex)) { Base.tags.Remove("goal:" + Base.goalIndex); Base.goalIndex++; }
        }

        // ---- Scenarios (shared) ----

        public virtual IList<Scenario> Scenarios => null;
        public Scenario CurrentScenario
        {
            get
            {
                if (Base.mode != 2 || Scenarios == null) return null;
                foreach (var sc in Scenarios) if (sc.Id == Base.scenario) return sc;
                return null;
            }
        }

        /// Turns this fresh game into scenario `id`.
        public bool StartScenario(string id)
        {
            if (Scenarios == null) return false;
            foreach (var sc in Scenarios)
                if (sc.Id == id) { sc.Setup?.Invoke(this); Base.mode = 2; Base.scenario = id; Base.scenarioResult = 0; L.Rebuild(); return true; }
            return false;
        }

        /// After each night: 1 won, 2 out of days, 0 still going (and sets scenarioResult).
        public int CheckScenario()
        {
            var sc = CurrentScenario;
            if (sc == null || Base.scenarioResult != 0) return Base.scenarioResult;
            if (sc.Won(this)) Base.scenarioResult = 1;
            else if (Base.day >= sc.Days) Base.scenarioResult = 2;
            return Base.scenarioResult;
        }

        // ---- Hands-on (shared mini-game: a timing bar, series tasks C5, R5, B5, G5, Y5, H7) ----

        /// How many jobs the player could help with right now (the panel shows from two).
        public virtual int AssistWaiting => 0;
        /// The panel's heading; {0} is the number waiting ("{0} drinks waiting. Lend a hand?").
        public virtual string AssistText => "{0} waiting. Lend a hand?";
        public virtual string AssistHow => "Press when the marker is over the green (or P).";
        public virtual string AssistButton => "Help";
        /// Does one job at quality 0..1 (from the timing bar); returns what happened, or null if nothing to do.
        public virtual string Assist(float quality) => null;

        // ---- Seasons (shared): a review every 28 days ----

        /// Notes where things stood at the start of this season (once per season), to compare at its end.
        public void MarkSeasonStart()
        {
            int key = Base.day / 28 + 1;
            if (Base.GetFlag("season_mark") == key) return;
            Base.SetFlag("season_mark", key);
            Base.SetFlag("season_cash", (int)Math.Round(Base.cash));
            Base.SetFlag("season_rating", (int)Math.Round(Base.rating * 100));
            Base.SetFlag("season_reviews", Base.reviewCount);
            Base.SetFlag("season_trophies", Base.tags.FindAll(t => t.StartsWith("trophy:")).Count);
            Base.SetFlag("season_spend", BuildingSpend);
        }

        /// True on the morning a new season starts (the day after the 28th).
        public bool SeasonJustEnded => Base.mode == 0 && Base.day > 0 && Base.day % 28 == 0 && Base.GetFlag("season_mark") == Base.day / 28;

        public struct SeasonSummary
        {
            public string Season; public int Year;
            public float Profit, Rating, RatingChange; public int Reviews, Trophies;
            /// 0 none, 1 highly commended, 2 bronze, 3 silver, 4 gold.
            public int Award;
        }

        /// The season just ended, compared with its start. Profit leaves out what went into the building.
        public SeasonSummary LastSeason()
        {
            int ended = Base.day - 1;
            var r = new SeasonSummary
            {
                Season = Names.Seasons[(ended / 28) % 4], Year = ended / 112 + 1,
                Profit = Base.cash - Base.GetFlag("season_cash") + (BuildingSpend - Base.GetFlag("season_spend")),
                Rating = Base.rating, RatingChange = Base.rating - Base.GetFlag("season_rating") / 100f,
                Reviews = Base.reviewCount - Base.GetFlag("season_reviews"),
                Trophies = Base.tags.FindAll(t => t.StartsWith("trophy:")).Count - Base.GetFlag("season_trophies"),
            };
            r.Award = Base.rating >= 4.5f && r.Profit > 0 ? 4 : Base.rating >= 4.1f && r.Profit > 0 ? 3 : Base.rating >= 3.7f && r.Profit > 0 ? 2 : Base.rating >= 3.3f ? 1 : 0;
            return r;
        }

        // ---- Trophies (shared): checked as each day closes ----

        /// This game's own trophies, added to the common ones.
        protected virtual IEnumerable<Trophy> GameTrophies => null;

        public List<Trophy> AllTrophies
        {
            get
            {
                var l = new List<Trophy>(Trophy.Common);
                var own = GameTrophies; if (own != null) l.AddRange(own);
                return l;
            }
        }

        /// Days finished so far (today counts once its report is up).
        public int DaysDone => Base.day + (InReport ? 1 : 0);

        public bool HasTrophy(string id) => Base.tags.Contains("trophy:" + id);

        /// Awards any trophies now earned; returns the new ones (for the toast).
        public List<Trophy> CheckTrophies()
        {
            var got = new List<Trophy>();
            foreach (var t in AllTrophies)
                if (!HasTrophy(t.Id) && t.Earned(this)) { Base.tags.Add("trophy:" + t.Id); got.Add(t); }
            return got;
        }

        public string Clock(float minute) { int h = (int)(minute / 60), m = (int)(minute % 60); return $"{h:00}:{m:00}"; }
    }
}
