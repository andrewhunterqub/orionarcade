using System;
using System.Collections.Generic;
using System.Linq;

namespace Loab.Sim
{
    public sealed class TrophyDef
    {
        public string Id, Name, Desc;
        public int Tier;                   // 0 bronze, 1 silver, 2 gold
        public Func<Game, bool> Earned;
    }

    /// The trophy cabinet (long game, owner request): achievements across a career, kept on the save,
    /// shown on the Money tab and as cups on a shelf behind the bar.
    public static class Trophies
    {
        static int F(Game g, string k) => g.S.GetFlag(k);
        static TrophyDef T(string id, string name, int tier, string desc, Func<Game, bool> earned) => new TrophyDef { Id = id, Name = name, Tier = tier, Desc = desc, Earned = earned };

        public static readonly List<TrophyDef> All = new List<TrophyDef>
        {
            // Running the bar
            T("first_night", "Open for business", 0, "Open the doors for the first time.", g => g.S.stats.nights >= 1),
            T("hundred_nights", "Part of the furniture", 1, "Open 100 nights.", g => g.S.stats.nights >= 100),
            T("year", "A year behind the bar", 2, "Run the bar for a full year (112 nights).", g => g.S.stats.nights >= 112),
            T("big_night", "Rammed", 0, "Serve 150 customers in a single night.", g => g.S.stats.bestCustomers >= 150),
            T("huge_night", "One in, one out", 1, "Serve 250 customers in a single night.", g => g.S.stats.bestCustomers >= 250),
            T("takings_2k", "Ka-ching", 0, "Take £2,000 in a single night.", g => g.S.stats.bestTakings >= 2000),
            T("takings_5k", "Record breaker", 2, "Take £5,000 in a single night.", g => g.S.stats.bestTakings >= 5000),
            T("ten_k", "Money in the bank", 0, "Have £10,000 in the bank.", g => g.S.cash >= 10000),
            T("hundred_k", "Six figures", 2, "Have £100,000 in the bank.", g => g.S.cash >= 100000),
            T("customers_10k", "Ten thousand served", 1, "Welcome 10,000 customers over your career.", g => g.S.stats.customers >= 10000),
            // Reputation
            T("rep_50", "Known in the area", 0, "Reach reputation 50.", g => g.S.reputation >= 50),
            T("rep_90", "Legendary", 2, "Reach reputation 90.", g => g.S.reputation >= 90),
            T("rating_45", "Five-star service", 1, "Hold a 4.5★ BarHopper rating with 60+ reviews.", g => g.S.rating >= 4.5f && g.S.reviewCount >= 60),
            T("bar_of_year", "Bar of the Year", 2, "Win Bar of the Year at the city awards.", g => F(g, "bar_of_year") > 0),
            T("regulars_25", "Everybody knows your name", 1, "Earn 25 regulars.", g => g.S.regulars.Count >= 25),
            T("theme", "Found your look", 0, "Get a bar theme recognised.", g => g.V?.ActiveTheme != null),
            // Nights out
            T("events_25", "Never a dull night", 1, "Host 25 event nights.", g => g.S.stats.events >= 25),
            T("viral", "Gone viral", 1, "Have an event night go viral.", g => EventKinds.ViralTag.Any(t => g.S.tags.Contains(t))),
            T("candlelit", "Unplugged", 1, "Turn a power cut into a candlelit acoustic set.", g => F(g, "tot_candle") > 0),
            T("inspector", "Spotless", 1, "Get top marks from the licensing inspector.", g => F(g, "tot_inspect_top") > 0),
            T("crises_5", "Cool under pressure", 0, "Deal with 5 crises mid-service.", g => F(g, "tot_crises") >= 5),
            // Hands on
            T("pints_25", "Perfect pour", 0, "Pull 25 perfect pints in rush hour.", g => F(g, "tot_pints") >= 25),
            T("pints_250", "Master of the tap", 2, "Pull 250 perfect pints.", g => F(g, "tot_pints") >= 250),
            T("ids_50", "Nobody gets past", 0, "Get 50 ID checks right on the door.", g => F(g, "tot_ids") >= 50),
            // Food and drink
            T("plates_500", "Feeding the five hundred", 1, "Send out 500 plates of food.", g => F(g, "tot_plates") >= 500),
            T("great_food", "Great Food", 2, "Earn the Great Food tag.", g => g.S.tags.Contains("Great Food")),
            T("supper", "Supper club host", 0, "Host a supper club.", g => F(g, "tot_supper") > 0),
            T("signature", "House special", 0, "Create a signature cocktail.", g => g.S.signatures.Count > 0),
            // Growing
            T("second_bar", "Empire builder", 2, "Open a second bar.", g => g.S.venues > 1),
            T("weekly_10", "Maggie's favourite", 1, "Complete 10 weekly challenges.", g => F(g, "weekly_total") >= 10),
            T("award_food", "Best Pub Food", 1, "Win Best Pub Food at the City Bar Awards.", g => F(g, "award_food") > 0),
            T("award_music", "Best Music Venue", 1, "Win Best Music Venue at the City Bar Awards.", g => F(g, "award_music") > 0),
            T("award_community", "Community Pub", 1, "Win Community Pub at the City Bar Awards.", g => F(g, "award_community") > 0),
            T("award_sweep", "Clean sweep", 2, "Win three or more categories at one City Bar Awards.", g => F(g, "award_sweep") > 0),
        };

        public static TrophyDef Get(string id) => All.Find(t => t.Id == id);
        public static readonly string[] TierNames = { "Bronze", "Silver", "Gold" };
        public static readonly uint[] TierColors = { 0xCD7F32, 0xC0C0C0, 0xFFD166 };

        /// After each night: count the running totals, then award anything newly earned (careers only).
        public static void AfterNight(Game g, Service svc, NightRecord rec)
        {
            var s = g.S;
            if (s.mode != 0) return;
            if (svc != null)
            {
                void Add(string k, int n) { if (n > 0) s.SetFlag(k, s.GetFlag(k) + n); }
                Add("tot_pints", svc.PerfectPints);
                Add("tot_ids", svc.DoorCorrect);
                Add("tot_plates", svc.Covers);
                if (svc.SupperGuests > 0) Add("tot_supper", 1);
                if (svc.Crisis != null && svc.Crisis.over)
                {
                    Add("tot_crises", 1);
                    if (svc.Crisis.kind == "power" && svc.Crisis.choice == 0) Add("tot_candle", 1);
                    if (svc.Crisis.kind == "inspector" && svc.Crisis.outcome != null && svc.Crisis.outcome.StartsWith("Top marks")) Add("tot_inspect_top", 1);
                }
            }
            foreach (var t in All)
            {
                if (s.trophies.Contains(t.Id) || !t.Earned(g)) continue;
                s.trophies.Add(t.Id);
                rec.moments.Insert(0, $"New trophy: {t.Name} ({TierNames[t.Tier].ToLowerInvariant()}). {t.Desc}");
            }
        }
    }
}
