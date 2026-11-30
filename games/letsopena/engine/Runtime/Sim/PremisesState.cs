using System;
using System.Collections.Generic;

namespace Orion.LetsOpenA
{
    // Persistent records every premises shares (series task E3). Public fields and Lists only, so Unity's
    // JsonUtility can save them. Field names are part of the save format: don't rename them.

    [Serializable]
    public class PlacedItem
    {
        public int uid;
        public string id;
        public int x, y, rot; // rot 0..3, footprint swaps W/H on odd rotations
        public float wear;    // 0 = new, 100 = knackered
        public uint tint;     // painted colour (0 = as it came); owner request: make the place your own
    }

    [Serializable]
    public class StaffMember
    {
        public int uid;
        public string name;
        public int role; // index into the game's roles (the bar: 0 bartender, 1 floor ...)
        public int speed, charm, skill, stamina; // 1..20
        public List<string> traits = new List<string>();
        public int wage;      // per night
        public float morale;  // 0..100
        public int xp, level;
        public int nightsWorked;
        public uint shirt, skin, hair;
        // Rota (task S3): bit n set = not working on day-of-week n (0 = Monday). streak = nights worked in a row.
        public int daysOff, streak;
        public bool HasTrait(string t) => traits.Contains(t);
        public bool OffOn(int dayOfWeek) => (daysOff & (1 << dayOfWeek)) != 0;
    }

    [Serializable]
    public class Review
    {
        public int day;
        public int stars;
        public string author, segment, text;
    }

    [Serializable]
    public class Flag
    {
        public string key;
        public int value;
    }

    [Serializable]
    public class DirectorCardState
    {
        public string id;
        public int day;
    }

    /// What every premises saves: the day, money and standing, the layout, staff, reviews, progression and
    /// today's weather and card. Each game's save extends it (the bar: GameState).
    [Serializable]
    public class PremisesState
    {
        public int mode;            // 0 career, 1 sandbox, 2 scenario, 3 daily challenge (E8), 4 visiting a shared bar (E9)
        public string scenario;     // scenario id when mode == 2
        public int scenarioResult;  // 0 running, 1 won, 2 out of time
        public int difficulty = 1;  // 0 relaxed, 1 standard, 2 hardcore
        public ulong seed;
        public int day;             // 0 = Monday week 1, autumn
        public float cash;
        public float reputation;    // 0..100
        public float rating;        // stars 1..5 (rolling)
        public int reviewCount;
        public int gridW = 16, gridH = 11;
        public int doorX = 7;       // door is on the y = 0 edge
        public List<PlacedItem> items = new List<PlacedItem>();
        public int nextUid = 1;

        // Finishes and the street front (shared by every game; field names kept from the bar for its saves).
        // barFloor is the floor around the serving counter; "" = same as the room.
        public string floor = "boards";
        public string wall = "cream";
        public string barFloor = "", featureWall = "";
        public uint signColor, awningColor;
        public uint facadeColor, doorColor, neonColor;
        public int signStyle;                  // 0 hanging board, 1 gilt board, 2 neon
        public int planterStyle = 1;           // 0 none, 1 box hedges, 2 flowers, 3 olive trees
        public bool baskets, festoon, lanterns, aboard;
        public List<string> posters = new List<string>(); // posters in the window
        public int lighting = 60;   // 0 dim .. 100 bright
        public List<StaffMember> staff = new List<StaffMember>();
        public List<StaffMember> applicants = new List<StaffMember>();
        public List<Review> reviews = new List<Review>();
        public List<string> tags = new List<string>();
        public int goalIndex;
        public List<string> unlockedItems = new List<string>();
        public List<Flag> flags = new List<Flag>();
        public List<string> seenTips = new List<string>();
        public string weather = "Cloudy";
        public string pendingCard;  // director card awaiting a choice
        public List<string> cardHistory = new List<string>();

        public int Week => day / 7 + 1;
        public int DayOfWeek => day % 7;
        public int Season => (day / 28) % 4;

        public int GetFlag(string key)
        {
            foreach (var f in flags) if (f.key == key) return f.value;
            return 0;
        }

        public void SetFlag(string key, int value)
        {
            foreach (var f in flags) if (f.key == key) { f.value = value; return; }
            flags.Add(new Flag { key = key, value = value });
        }

        public PlacedItem Item(int uid) => items.Find(i => i.uid == uid);
        public StaffMember Staff(int uid) => staff.Find(s => s.uid == uid);
    }
}
