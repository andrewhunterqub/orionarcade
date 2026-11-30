using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Rest.Sim
{
    public enum Course { Starter, Main, Dessert }

    public sealed class DishDef
    {
        public string Id, Name;
        public Course Course;
        public float Cost, Price, Cook; // ingredient cost, default price, minutes on the range
        public int Quality;             // 0..100, how good it can be in a skilled kitchen
        public bool Veg;
        public int UnlockDay;
    }

    /// Who eats out (series task R1): when, in what size of party, how many courses, how long they linger.
    public sealed class Diners
    {
        public string Id, Name, Plural, Blurb;
        public float Share, Budget, PriceSense, Patience; // budget per head; patience: minutes waiting at the door
        public int PartyMin, PartyMax;
        public float StarterP, DessertP, FoodieP;          // chance of a starter, a dessert; how much quality matters
        public float Linger;                                // minutes per course at the table
        public float Lunch;                                 // share of their visits at lunch (the rest at dinner)
        public float[] Days;
        public float Romance, Family;                       // what they like in a room (candlelight and booths, space and high chairs)
        public uint Color;
    }

    public static class Roles
    {
        public const int Chef = 0, Waiter = 1, Porter = 2, Count = 3;
        public static void Register()
        {
            if (Catalog.Roles.Count > 0) return;
            Catalog.Roles.Add(new RoleDef { Id = "chef", Name = "Chef", WageMult = 1.35f });
            Catalog.Roles.Add(new RoleDef { Id = "waiter", Name = "Waiter" });
            Catalog.Roles.Add(new RoleDef { Id = "porter", Name = "Kitchen porter", WorksService = true, WageMult = 0.85f });
        }
        public static string Name(int r) => Catalog.RoleName(r);
    }

    public static class RestContent
    {
        public const int LunchOpen = 12 * 60, LunchClose = 15 * 60, DinnerOpen = 18 * 60, Close = 22 * 60;
        public static readonly string[] DayNames = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        public static readonly string[] Seasons = { "Autumn", "Winter", "Spring", "Summer" };
        public static readonly string[] CourseNames = { "Starters", "Mains", "Desserts" };

        public static readonly List<DishDef> Dishes = new List<DishDef>
        {
            D("soup", "Soup of the day", Course.Starter, 1.2f, 6.5f, 3, 60, true),
            D("calamari", "Salt and pepper squid", Course.Starter, 2.4f, 8.5f, 5, 70),
            D("burrata", "Burrata and heritage tomatoes", Course.Starter, 3.0f, 9.5f, 2, 78, true),
            D("terrine", "Ham hock terrine", Course.Starter, 2.2f, 8.0f, 2, 72, false, 7),
            D("risotto", "Wild mushroom risotto", Course.Main, 3.2f, 15.5f, 14, 74, true),
            D("steak", "Ribeye, chips and peppercorn", Course.Main, 9.0f, 27.0f, 12, 82),
            D("fish", "Hake, mussels and samphire", Course.Main, 6.0f, 21.0f, 11, 80),
            D("burger", "House burger and fries", Course.Main, 3.5f, 15.0f, 9, 64),
            D("lamb", "Slow-cooked lamb shoulder", Course.Main, 7.0f, 24.0f, 8, 84, false, 10),
            D("brownie", "Warm brownie and ice cream", Course.Dessert, 1.3f, 7.0f, 3, 66, true),
            D("tart", "Lemon tart", Course.Dessert, 1.5f, 7.5f, 2, 74, true),
            D("cheese", "Cheese board", Course.Dessert, 3.5f, 10.0f, 2, 76, true, 5),
        };
        static DishDef D(string id, string name, Course c, float cost, float price, float cook, int q, bool veg = false, int unlock = 0) =>
            new DishDef { Id = id, Name = name, Course = c, Cost = cost, Price = price, Cook = cook, Quality = q, Veg = veg, UnlockDay = unlock };
        public static DishDef Dish(string id) => Dishes.Find(d => d.Id == id);

        public static readonly List<Diners> Crowds = new List<Diners>
        {
            new Diners { Id = "couples", Name = "Couple", Plural = "Couples", Blurb = "Date night. They want candlelight, a quiet table and all three courses.",
                Share = 0.24f, Budget = 38f, PriceSense = 0.4f, Patience = 12f, PartyMin = 2, PartyMax = 2, StarterP = 0.7f, DessertP = 0.6f, FoodieP = 0.6f, Linger = 22f, Lunch = 0.15f,
                Days = new[] { 0.6f, 0.7f, 0.9f, 1.0f, 1.5f, 1.7f, 1.0f }, Romance = 1f, Family = 0f, Color = 0xb5426b },
            new Diners { Id = "families", Name = "Family", Plural = "Families", Blurb = "Two grown-ups and the kids. Quick, kind and somewhere to put the buggy.",
                Share = 0.2f, Budget = 22f, PriceSense = 0.8f, Patience = 9f, PartyMin = 3, PartyMax = 5, StarterP = 0.2f, DessertP = 0.8f, FoodieP = 0.2f, Linger = 16f, Lunch = 0.55f,
                Days = new[] { 0.6f, 0.6f, 0.7f, 0.7f, 0.9f, 1.4f, 1.9f }, Romance = -0.3f, Family = 1f, Color = 0xe9a23b },
            new Diners { Id = "business", Name = "Business diner", Plural = "Business lunches", Blurb = "Expense accounts at lunchtime. Fast service, a good table, the steak.",
                Share = 0.16f, Budget = 42f, PriceSense = 0.15f, Patience = 7f, PartyMin = 2, PartyMax = 4, StarterP = 0.5f, DessertP = 0.25f, FoodieP = 0.4f, Linger = 15f, Lunch = 0.85f,
                Days = new[] { 1.3f, 1.3f, 1.3f, 1.3f, 1.0f, 0.2f, 0.1f }, Romance = 0f, Family = -0.2f, Color = 0x3a5a85 },
            new Diners { Id = "friends", Name = "Friend", Plural = "Groups of friends", Blurb = "A birthday, a catch-up, a long table. Loud, happy and here for the night.",
                Share = 0.18f, Budget = 32f, PriceSense = 0.55f, Patience = 11f, PartyMin = 4, PartyMax = 6, StarterP = 0.6f, DessertP = 0.5f, FoodieP = 0.3f, Linger = 24f, Lunch = 0.2f,
                Days = new[] { 0.5f, 0.6f, 0.8f, 1.0f, 1.6f, 1.8f, 0.9f }, Romance = 0f, Family = 0.2f, Color = 0x6b8f71 },
            new Diners { Id = "foodies", Name = "Food lover", Plural = "Food lovers", Blurb = "They've read the reviews. Quality first; they'll pay for it and tell everyone.",
                Share = 0.12f, Budget = 50f, PriceSense = 0.2f, Patience = 14f, PartyMin = 1, PartyMax = 2, StarterP = 0.9f, DessertP = 0.8f, FoodieP = 1f, Linger = 20f, Lunch = 0.35f,
                Days = new[] { 0.8f, 0.8f, 0.9f, 1.0f, 1.2f, 1.3f, 1.0f }, Romance = 0.4f, Family = 0f, Color = 0x9b5de5 },
            new Diners { Id = "tourists", Name = "Tourist", Plural = "Tourists", Blurb = "Passing by with a guidebook. Drawn in by a busy room and a good sign.",
                Share = 0.1f, Budget = 30f, PriceSense = 0.5f, Patience = 8f, PartyMin = 2, PartyMax = 4, StarterP = 0.4f, DessertP = 0.5f, FoodieP = 0.5f, Linger = 18f, Lunch = 0.5f,
                Days = new[] { 0.8f, 0.8f, 0.8f, 0.9f, 1.1f, 1.4f, 1.3f }, Romance = 0.2f, Family = 0.2f, Color = 0x2a9d8f },
        };

        static bool _loaded;
        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            Catalog.CounterCategory = "The pass";
            Catalog.StationCategory = "Kitchen";
            Roles.Register();
            Item("pass", "The pass", "pass", ItemFn.Counter, 3, 1, 1200, 0, 0, 0xb0b0b0, 0x3a3a3a, "Where finished plates wait for a waiter. Waiters work from here.");
            Item("range", "Kitchen range", "range", ItemFn.Station, 2, 1, 2400, 0, 0, 0x9a9a9a, 0x222222, "Burners and an oven. Each range lets one more chef cook at a time.");
            Item("prep", "Prep bench", "prepbench", ItemFn.Station, 2, 1, 900, 0, 0, 0xc8c8c8, 0x6b4226, "More space to plate up: chefs work faster with one.", 4);
            Item("table2", "Table for two", "pubtable", ItemFn.Seat, 1, 1, 320, 2, 2, 0xf2f2f2, 0x4a2e18, "A small square table. Couples love the corners.");
            Item("table4", "Table for four", "pubtable", ItemFn.Seat, 2, 2, 520, 4, 2, 0xf2f2f2, 0x4a2e18, "White cloth, four chairs.");
            Item("long", "Long table", "longtable", ItemFn.Seat, 3, 2, 760, 6, 2, 0x8a5a33, 0x4a2e18, "Seats six: birthdays and big families.");
            Item("booth", "Booth", "booth", ItemFn.Seat, 2, 2, 980, 4, 5, 0x7a1f2b, 0x4a2e18, "Cosy and private. The best seat in the house.");
            Item("toilets", "Toilets", "toilets", ItemFn.Toilet, 2, 2, 1200, 0, 0, 0x5a3a5a, 0xf2f2f2, "Diners stay a while. They'll need these.");
            Item("plant", "Potted plant", "plant", ItemFn.Decor, 1, 1, 90, 0, 1, 0x6b4226, 0x3a7a3a, "A bit of green.");
            Item("frames", "Paintings", "frames", ItemFn.Decor, 1, 1, 180, 0, 1, 0x2b1d14, 0xC9A26B, "Art on the walls.");
            Item("candles", "Candles", "candles", ItemFn.Decor, 1, 1, 80, 0, 2, 0xf2ead8, 0xffd9a0, "Couples notice. So do the reviews.", 0, false, true);
            Item("chandelier", "Chandelier", "chandelier", ItemFn.Decor, 2, 2, 900, 0, 3, 0xC9A26B, 0xffe2a8, "A bit of glamour overhead.", 6, false, true);
            Item("fireplace", "Fireplace", "fireplace", ItemFn.Decor, 2, 1, 1400, 0, 4, 0x8a8a8a, 0xff8c3a, "Warmth on a winter night.", 8);
            Item("bookshelf", "Wine shelf", "bookshelf", ItemFn.Decor, 2, 1, 400, 0, 2, 0x4a2e18, 0x7a1f2b, "Bottles on show.");
            Item("rug", "Rug", "rug", ItemFn.Decor, 2, 2, 160, 0, 1, 0x7a1f2b, 0xC9A26B, "Softens the room.", 0, true);
            Item("piano", "Piano", "piano", ItemFn.Speaker, 2, 1, 1600, 0, 3, 0x1a1a1a, 0xf2f2f2, "Live music on the weekends.", 10);

            Style(Catalog.Floors, "boards", "Oak boards", 0, 0x9a6a3b, 0x8a5d33);
            Style(Catalog.Floors, "parquet", "Herringbone parquet", 1400, 0x7a4a2a, 0x6a3f22);
            Style(Catalog.Floors, "checker", "Black and white tiles", 900, 0xe8e8e8, 0x222222);
            Style(Catalog.Floors, "carpet", "Deep red carpet", 1100, 0x6a1e2a, 0x601a26);
            Style(Catalog.Floors, "terrazzo", "Terrazzo", 1300, 0xd9d2c5, 0xcfc6b8);
            Style(Catalog.Walls, "cream", "Cream paint", 0, 0xe8dcc8, 0xe8dcc8);
            Style(Catalog.Walls, "green", "Bottle green", 400, 0x2f5d50, 0x2f5d50);
            Style(Catalog.Walls, "brick", "Bare brick", 900, 0xA8573A, 0x8a4a30);
            Style(Catalog.Walls, "panelling", "Dark panelling", 1200, 0x4a2e18, 0x3d2614);
            Style(Catalog.Walls, "damask", "Damask wallpaper", 1000, 0x7a1f2b, 0x6a1a24);
        }

        static void Item(string id, string name, string model, ItemFn fn, int w, int h, int cost, int capacity, int comfort, uint c1, uint c2, string blurb, int unlockDay = 0, bool walkable = false, bool glow = false) =>
            Catalog.AddItem(new ItemDef { Id = id, Name = name, Model = model, Fn = fn, W = w, H = h, Cost = cost, Capacity = capacity, Comfort = comfort, Color = c1, Color2 = c2, Blurb = blurb, UnlockRep = unlockDay, Walkable = walkable, Glow = glow, Vibe = new float[Axis.Count], Themes = new string[0] });

        static void Style(List<StyleDef> list, string id, string name, int cost, uint c1, uint c2) =>
            list.Add(new StyleDef { Id = id, Name = name, Cost = cost, Color = c1, Color2 = c2, Vibe = new float[Axis.Count], Themes = new string[0] });

        public static readonly string[] FirstNames = { "Ava", "Ben", "Chloe", "Dev", "Ella", "Finn", "Grace", "Hamza", "Isla", "Jack", "Kiera", "Leo", "Maya", "Niall", "Orla", "Priya", "Quinn", "Rosa", "Sam", "Tom", "Uma", "Vik", "Wren", "Zara" };
        public static readonly string[] LastInitials = { "A", "B", "C", "D", "F", "G", "H", "K", "L", "M", "N", "O", "P", "R", "S", "T", "W" };
    }
}
