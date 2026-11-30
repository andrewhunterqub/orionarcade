using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Gym.Sim
{
    /// What a member came to do (series task Y1): each piece of kit serves one kind of workout.
    public enum Workout { Cardio, Weights, Class }

    /// Who joins a gym (series task Y2): how often they come, when, what they do, how fussy they are.
    public sealed class Members
    {
        public string Id, Name, Plural, Blurb;
        public float Share;               // share of new joiners
        public float Visits;              // visits a week
        public float Cardio, Weights, Classes;
        public float Session;             // minutes on the kit
        public float CrowdHate;           // how much a busy gym puts them off
        public float PriceSense;
        public float Churn;               // base chance a month that they cancel
        public float[] Hours;             // 06..21
        public uint Color;
    }

    public static class Roles
    {
        public const int Desk = 0, Instructor = 1, Trainer = 2, Cleaner = 3, Count = 4;
        public static void Register()
        {
            if (Catalog.Roles.Count > 0) return;
            Catalog.Roles.Add(new RoleDef { Id = "desk", Name = "Front desk" });
            Catalog.Roles.Add(new RoleDef { Id = "instructor", Name = "Class instructor", WageMult = 1.1f });
            Catalog.Roles.Add(new RoleDef { Id = "trainer", Name = "Personal trainer", WageMult = 1.2f });
            Catalog.Roles.Add(new RoleDef { Id = "cleaner", Name = "Cleaner", WorksService = false, WageMult = 0.85f });
        }
        public static string Name(int r) => Catalog.RoleName(r);
    }

    public static class GymContent
    {
        public const int Open = 6 * 60, Close = 22 * 60;
        public const int MonthDays = 28;
        public static readonly string[] DayNames = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        public static readonly string[] Seasons = { "Autumn", "Winter", "Spring", "Summer" };
        /// "January" in the game's 112-day year: the last week of winter, after the New Year (Let's Open A Bar's calendar).
        public static bool January(int day) { int d = day % 112; return d >= 50 && d < 64; }

        // Hours: 06 07 08 09 10 11 12 13 14 15 16 17 18 19 20 21
        public static readonly List<Members> Crowds = new List<Members>
        {
            new Members { Id = "regulars", Name = "Regular", Plural = "Regulars", Blurb = "Three times a week, every week. Want their kit free and the place clean.",
                Share = 0.3f, Visits = 3.2f, Cardio = 0.5f, Weights = 0.6f, Classes = 0.3f, Session = 55, CrowdHate = 0.6f, PriceSense = 0.4f, Churn = 0.06f,
                Hours = new[] { 1.6f, 1.8f, 1f, 0.5f, 0.4f, 0.4f, 0.8f, 0.6f, 0.4f, 0.4f, 0.6f, 1.4f, 2f, 1.8f, 1f, 0.4f }, Color = 0x3a6ea5 },
            new Members { Id = "lifters", Name = "Lifter", Plural = "Lifters", Blurb = "Racks and benches, long sessions, evenings. Hate queueing for a rack.",
                Share = 0.16f, Visits = 4.5f, Cardio = 0.15f, Weights = 1.2f, Classes = 0f, Session = 75, CrowdHate = 0.8f, PriceSense = 0.3f, Churn = 0.05f,
                Hours = new[] { 0.4f, 0.6f, 0.4f, 0.3f, 0.3f, 0.4f, 0.6f, 0.5f, 0.4f, 0.5f, 0.8f, 1.6f, 2.2f, 2.2f, 1.6f, 0.8f }, Color = 0x2b2b2b },
            new Members { Id = "classgoers", Name = "Class-goer", Plural = "Class-goers", Blurb = "Spin, yoga, circuits: here for the classes and the people.",
                Share = 0.2f, Visits = 2.6f, Cardio = 0.2f, Weights = 0.1f, Classes = 1.4f, Session = 50, CrowdHate = 0.4f, PriceSense = 0.5f, Churn = 0.07f,
                Hours = new[] { 0.8f, 1.2f, 0.8f, 1f, 1.2f, 0.8f, 1f, 0.6f, 0.4f, 0.4f, 0.6f, 1.2f, 1.8f, 1.6f, 0.8f, 0.2f }, Color = 0xc97b84 },
            new Members { Id = "seniors", Name = "Older member", Plural = "Older members", Blurb = "Mornings, gentle cardio and the over-60s class. Loyal if you're kind.",
                Share = 0.12f, Visits = 3f, Cardio = 1f, Weights = 0.2f, Classes = 0.6f, Session = 45, CrowdHate = 0.5f, PriceSense = 0.7f, Churn = 0.04f,
                Hours = new[] { 0.4f, 1f, 1.8f, 2.2f, 2f, 1.4f, 0.8f, 0.6f, 0.6f, 0.4f, 0.3f, 0.2f, 0.1f, 0.1f, 0f, 0f }, Color = 0x8c7a6b },
            new Members { Id = "students", Name = "Student", Plural = "Students", Blurb = "Cheap membership, irregular visits, any time at all.",
                Share = 0.12f, Visits = 2.4f, Cardio = 0.6f, Weights = 0.8f, Classes = 0.3f, Session = 50, CrowdHate = 0.4f, PriceSense = 1f, Churn = 0.1f,
                Hours = new[] { 0.1f, 0.2f, 0.4f, 0.8f, 1.2f, 1.2f, 1.2f, 1.2f, 1.2f, 1.2f, 1.2f, 1.2f, 1.2f, 1.4f, 1.4f, 1f }, Color = 0x9b5de5 },
            new Members { Id = "newyear", Name = "New Year joiner", Plural = "New Year joiners", Blurb = "Signed up on January 2nd with big plans. Keep them busy or they're gone by February.",
                Share = 0.1f, Visits = 3.5f, Cardio = 0.9f, Weights = 0.4f, Classes = 0.8f, Session = 40, CrowdHate = 0.7f, PriceSense = 0.6f, Churn = 0.3f,
                Hours = new[] { 0.6f, 1f, 0.8f, 0.6f, 0.6f, 0.6f, 0.8f, 0.6f, 0.5f, 0.5f, 0.8f, 1.4f, 2f, 1.6f, 0.8f, 0.3f }, Color = 0xaadc46 },
        };

        static bool _loaded;
        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            Catalog.CounterCategory = "Reception";
            Catalog.StationCategory = "Kit";
            Roles.Register();
            Item("desk", "Front desk", "frontdesk", ItemFn.Counter, 3, 1, 1200, 0, 0, 0x2b2b2b, 0x46a0e6, "Check-in and new members.");
            Item("treadmill", "Treadmill", "treadmill", ItemFn.Station, 1, 2, 1900, 1, 0, 0x2b2b2b, 0x46a0e6, "Cardio for one. The first thing people queue for in January.");
            Item("bike", "Exercise bike", "bike", ItemFn.Station, 1, 1, 900, 1, 0, 0x2b2b2b, 0xaadc46, "Cheap cardio, takes little room.");
            Item("rower", "Rowing machine", "rower", ItemFn.Station, 1, 2, 1100, 1, 0, 0x6b4226, 0x2b2b2b, "Cardio for one, much loved by the serious.", 5);
            Item("rack", "Squat rack", "rack", ItemFn.Station, 2, 2, 1600, 1, 0, 0x2b2b2b, 0xc0392b, "The lifters' favourite. One at a time.");
            Item("bench", "Bench and dumbbells", "bench", ItemFn.Station, 2, 1, 900, 1, 0, 0x2b2b2b, 0x8a8a8a, "Weights for one.");
            Item("studio", "Studio floor", "studio", ItemFn.Station, 3, 3, 2400, 12, 0, 0x6b4226, 0xaadc46, "Mats and mirrors for classes of twelve. Needs an instructor.", 0, true);
            Item("lockers", "Changing rooms", "toilets", ItemFn.Toilet, 2, 2, 1500, 0, 0, 0x3a3a3a, 0xf2f2f2, "Showers and lockers. Nobody stays a member without them.");
            Item("water", "Water fountain", "dogbed", ItemFn.Decor, 1, 1, 120, 0, 1, 0x8a8a8a, 0x46a0e6, "Free water: small thing, big difference.");
            Item("plant", "Potted plant", "plant", ItemFn.Decor, 1, 1, 90, 0, 1, 0x6b4226, 0x3a7a3a, "A bit of green.");
            Item("speaker", "Speaker", "speaker", ItemFn.Speaker, 1, 1, 250, 0, 1, 0x222222, 0x444444, "Music to lift to.");
            Item("frames", "Motivational posters", "frames", ItemFn.Decor, 1, 1, 120, 0, 1, 0x2b2b2b, 0xaadc46, "No pain, no gain.");
            Style(Catalog.Floors, "rubber", "Rubber matting", 0, 0x3a3a3a, 0x333333);
            Style(Catalog.Floors, "boards", "Sprung boards", 1200, 0xc9a26b, 0xbd9762);
            Style(Catalog.Floors, "concrete", "Polished concrete", 600, 0x8c8c8c, 0x828282);
            Style(Catalog.Walls, "white", "White paint", 0, 0xeeeeee, 0xeeeeee);
            Style(Catalog.Walls, "brick", "Bare brick", 900, 0xA8573A, 0x8a4a30);
            Style(Catalog.Walls, "charcoal", "Charcoal", 400, 0x3a3a3a, 0x3a3a3a);
            Style(Catalog.Walls, "blue", "Electric blue", 400, 0x2a6fb0, 0x2a6fb0);
        }

        public static Workout? WorkoutOf(string itemId) => itemId switch { "treadmill" or "bike" or "rower" => Workout.Cardio, "rack" or "bench" => Workout.Weights, "studio" => Workout.Class, _ => (Workout?)null };

        static void Item(string id, string name, string model, ItemFn fn, int w, int h, int cost, int capacity, int comfort, uint c1, uint c2, string blurb, int unlockDay = 0, bool walkable = false, bool glow = false) =>
            Catalog.AddItem(new ItemDef { Id = id, Name = name, Model = model, Fn = fn, W = w, H = h, Cost = cost, Capacity = capacity, Comfort = comfort, Color = c1, Color2 = c2, Blurb = blurb, UnlockRep = unlockDay, Walkable = walkable, Glow = glow, Vibe = new float[Axis.Count], Themes = new string[0] });
        static void Style(List<StyleDef> list, string id, string name, int cost, uint c1, uint c2) =>
            list.Add(new StyleDef { Id = id, Name = name, Cost = cost, Color = c1, Color2 = c2, Vibe = new float[Axis.Count], Themes = new string[0] });

        public static readonly string[] FirstNames = { "Ava", "Ben", "Chloe", "Dev", "Ella", "Finn", "Grace", "Hamza", "Isla", "Jack", "Kiera", "Leo", "Maya", "Niall", "Orla", "Priya", "Quinn", "Rosa", "Sam", "Tom", "Uma", "Vik", "Wren", "Zara" };
        public static readonly string[] LastInitials = { "A", "B", "C", "D", "F", "G", "H", "K", "L", "M", "N", "O", "P", "R", "S", "T", "W" };
    }
}
