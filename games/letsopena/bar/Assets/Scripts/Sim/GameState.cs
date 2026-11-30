using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    // Everything persistent lives here. Public fields + Lists only so Unity's JsonUtility can save it.

    [Serializable]
    public class MenuEntry
    {
        public string id;
        public bool onMenu;
        public float price;
        public int stock;
        // Demand tracking for restocking (task T4): served + wanted-but-out tonight, and a running average.
        public int soldTonight, missedTonight;
        public float demandAvg;
    }

    [Serializable]
    public class Act
    {
        public int uid;
        public int kind;       // 0 quizmaster, 1 comedian
        public string name, style;
        public int fee, quality, reliability, following;
        public float volatility;
    }

    [Serializable]
    public class BookedEvent
    {
        public int uid;
        public int day;        // absolute day index
        public int kind;       // 0 quiz, 1 comedy
        public Act act;
        public int promo;      // £ spent
        public int ticket;     // £ per head (comedy) / entry (quiz)
    }

    [Serializable]
    public class Regular
    {
        public int uid;
        public string name;
        public int seg;
        public string favDrink;
        public int visits;
        public float loyalty; // 0..1
        public string lastVisitNote;
        // Their story, if they have one (stretch goal S2): which arc, how far along, visits since the last step.
        public string story;
        public int storyStage, storyVisits;
        public bool storyDone;
    }

    /// <summary>Lifetime numbers for the career stats card (task Y3). History only keeps 42 nights, so these count up.</summary>
    [Serializable]
    public class CareerStats
    {
        public int nights, customers, drinks, events, hits, turnedAway;
        public float takings, profit;
        public float bestTakings; public int bestTakingsDay = -1;
        public int bestCustomers; public int bestCustomersDay = -1;
        public int firstDay = -1;
    }

    [Serializable]
    public class NightRecord
    {
        public int day;
        public int customers, turnedAway, servedDrinks, walkouts;
        public float takings, costs, wages, cogs, profit, satisfaction;
        public float rent, utilities, loan, other; // cost breakdown (task T6); other = fines, emergency deliveries, the dog
        public float sideIncome, buildUpkeep;      // food, brewery trade, private hire and rooms; running the garden and prestige builds
        // Tonight's verdict (task L5): the best thing, the biggest problem and what would fix it.
        public string highlight, problem, fix;
        public float[] vibe = new float[Axis.Count];
        public float rating;
        public string eventName, eventOutcome;
        public List<string> moments = new List<string>();
        public List<string> thoughts = new List<string>();
        public List<int> segCounts = new List<int>();
        public List<Review> reviews = new List<Review>();
        public List<string> stockOuts = new List<string>();
        public string weather;
        public int incidents, spills, rowdy;
    }

    /// The bar's save: the shared premises fields live in the engine's PremisesState (series task E3).
    [Serializable]
    public class GameState : PremisesState
    {
        public int version = SaveMigration.Current;
        public string barName = "The Crooked Anchor";

        public float[] awareness = new float[Content.Segments.Count]; // per segment 0..1

        // Layout & style
        public string floor = "boards";
        public string wall = "cream";
        // Zones (owner request): a different floor around the bar, and a feature finish on the back wall. "" = same as the room.
        public string barFloor = "", featureWall = "";
        public uint signColor, awningColor;
        // The street front (owner request): 0 = the default look throughout.
        public uint facadeColor, doorColor, neonColor;
        public int signStyle;                  // 0 hanging board, 1 gilt board, 2 neon
        public int planterStyle = 1;           // 0 none, 1 box hedges, 2 flowers, 3 olive trees
        public bool baskets, festoon, lanterns, aboard;
        public List<string> posters = new List<string>(); // frontage (owner request): pub sign board colour (0 = bottle green), awning (0 = none)
        public string music = "radio";
        public int lighting = 60;   // 0 dim .. 100 bright
        public int volume = 50;
        public bool responsibleService = true;
        public bool garden, gardenHeaters; // beer garden behind the bar (task O1)
        public bool galley;                    // the early galley kitchen (Phase 8, F2); kitchen = the full kitchen
        public List<FoodEntry> food = new List<FoodEntry>(); // the food menu (F1)
        public int prepCovers = -1;            // hot portions prepped for tonight; -1 = auto from recent demand (F4)
        public int produce = 1;                // 0 basic, 1 local, 2 premium ingredients (F4)
        public float coversAvg;                // hot dishes wanted per night, running average (F4)
        public string special = "";
        // Maggie's weekly challenges (after the career acts): this week's id, when it started, its target and the streak.
        public string weekly = "";
        public List<string> trophies = new List<string>(); // the trophy cabinet (long game)
        public bool retired;                   // the career ended by retiring or selling up (long game)
        public string legacyPerk = "";         // the perk this career started with
        public int weeklyStart, weeklyTarget, weeklyStreak;            // today's special (F6): a hot dish on the menu, "" = none
        public bool kitchen, rooftop, brewery; // late-game prestige builds (owner decision D7, option a)
        public bool lateLicence, functionRoom, rooms; // more prestige builds (owner follow-up 1a)
        // Second venue (task P5): the district of this bar ("" = the original), and the first bar, now run by a manager.
        public string district = "";
        public List<StreetShop> street = new List<StreetShop>(); // the living neighbourhood (E4); empty until week 2 of a career
        public float gentrify;                                    // 0 down at heel .. 1 gentrified
        public int venues = 1;
        public string firstBarName = "";
        public float managedIncome; // paid in each week with the rent
        public CareerStats stats = new CareerStats(); // lifetime numbers (task Y3), carried to a second bar

        // Menu & stock
        public List<MenuEntry> menu = new List<MenuEntry>();
        public List<string> signatures = new List<string>(); // Cocktail Lab creations on the books (task K4)
        public List<string> houseBeers = new List<string>(); // microbrewery recipes on the books (E3)
        public List<string> drinkNames = new List<string>(); // "id|name" for drinks the player has named (E3)
        public List<string> drinksReviewed = new List<string>(); // house creations the drinks writer has covered (E3)
        public int cleanGlasses = 80;
        public float lineQuality = 80; // beer line cleanliness 0..100
        public float cleanliness = 85;  // start-of-night cleanliness

        // People
        public List<Regular> regulars = new List<Regular>();

        // Events
        public List<Act> agency = new List<Act>();
        public List<BookedEvent> events = new List<BookedEvent>();
        public int happyHourStart = -1; // hour (17..22), -1 = none
        // Residencies (brief 7.4): a hit act can become a weekly fixture.
        public Act residencyAct = new Act();
        public int residencyDay = -1;   // day of week, -1 = none
        public Act residencyOffer = new Act();
        public int residencyOfferDay = -1;
        public int happyHourDiscount = 30;

        // Reputation
        public List<NightRecord> history = new List<NightRecord>();

        // Progression
        public int loansTaken;
        public float loanBalance;
        public float loanDaily;
        public bool bankrupt;

        // Today
        public float rivalPressure; // 0..1, reduces footfall
        public RivalBar rival = new RivalBar(); // the bar across the road (stretch goal S1); empty name = not open yet
        public int rivalDays;
        public float socialPostBoost;
        public bool postedToday;
        public bool closedTonight;
        public float todaysExtraCosts;


        public MenuEntry Menu(string drinkId) => menu.Find(m => m.id == drinkId);
    }
}
