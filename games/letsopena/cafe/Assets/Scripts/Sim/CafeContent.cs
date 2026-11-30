using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Cafe.Sim
{
    /// What the café sells (series task C2). Coffee and tea come off the machine, bakes from the cabinet,
    /// food from the kitchen.
    public enum Cat { Coffee, Tea, Bakery, Food }

    public sealed class ProductDef
    {
        public string Id, Name;
        public Cat Cat;
        public float Cost, Price, Prep;  // unit cost, default price, minutes to make
        public int UnlockDay;            // 0 = on the menu from the start
    }

    /// A kind of customer (series task C2): when they come, what they want, how long they stay.
    public sealed class CafeSegment
    {
        public string Id, Name, Plural, Blurb;
        public float Share;              // share of passing trade
        public float Budget;             // what they expect to spend
        public float PriceSense;         // 0..1, how much prices put them off
        public float Patience;           // minutes they'll queue
        public float Takeaway;           // chance they take it away
        public float DwellMin, DwellMax; // minutes they sit
        public float[] Prefs;            // per Cat
        public float[] Hours;            // arrival weight per hour from 07:00 to 16:00
        public float[] Days;             // Mon..Sun
        public float Cosy, Lively;       // what they like in a room (comfy seats and decor, buzz and music)
        public float Group;              // chance they come as a pair (or three)
        public uint Color;
    }

    public static class Roles
    {
        public const int Barista = 0, Counter = 1, Kitchen = 2, Cleaner = 3, Count = 4;
        public static void Register()
        {
            if (Catalog.Roles.Count > 0) return;
            Catalog.Roles.Add(new RoleDef { Id = "barista", Name = "Barista" });
            Catalog.Roles.Add(new RoleDef { Id = "counter", Name = "Counter staff" });
            Catalog.Roles.Add(new RoleDef { Id = "kitchen", Name = "Kitchen hand", WageMult = 1.1f });
            Catalog.Roles.Add(new RoleDef { Id = "cleaner", Name = "Cleaner", WorksService = false });
        }
        public static string Name(int r) => Catalog.RoleName(r);
    }

    public static class CafeContent
    {
        public const int Open = 7 * 60, Close = 17 * 60; // 07:00 to 17:00
        public static readonly string[] DayNames = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        public static readonly string[] Seasons = { "Autumn", "Winter", "Spring", "Summer" };
        public static readonly string[] CatNames = { "Coffee", "Tea & more", "Bakes", "Food" };

        public static readonly List<ProductDef> Products = new List<ProductDef>
        {
            P("espresso", "Espresso", Cat.Coffee, 0.35f, 2.20f, 0.8f),
            P("americano", "Americano", Cat.Coffee, 0.40f, 2.80f, 1.0f),
            P("flatwhite", "Flat white", Cat.Coffee, 0.55f, 3.20f, 1.4f),
            P("latte", "Latte", Cat.Coffee, 0.60f, 3.30f, 1.5f),
            P("cappuccino", "Cappuccino", Cat.Coffee, 0.60f, 3.30f, 1.5f),
            P("mocha", "Mocha", Cat.Coffee, 0.75f, 3.60f, 1.8f, 7),
            P("tea", "Pot of tea", Cat.Tea, 0.25f, 2.40f, 0.8f),
            P("hotchoc", "Hot chocolate", Cat.Tea, 0.60f, 3.20f, 1.4f),
            P("chai", "Chai latte", Cat.Tea, 0.65f, 3.40f, 1.5f, 14),
            P("croissant", "Croissant", Cat.Bakery, 0.70f, 2.50f, 0.3f),
            P("brownie", "Brownie", Cat.Bakery, 0.80f, 2.90f, 0.3f),
            P("cake", "Slice of cake", Cat.Bakery, 1.10f, 3.60f, 0.4f),
            P("scone", "Scone, jam and cream", Cat.Bakery, 0.90f, 3.20f, 0.5f, 10),
            P("toastie", "Cheese toastie", Cat.Food, 1.40f, 5.50f, 4f),
            P("soup", "Soup of the day", Cat.Food, 1.20f, 5.00f, 2f),
            P("sandwich", "Club sandwich", Cat.Food, 1.90f, 6.50f, 4f, 7),
        };
        static ProductDef P(string id, string name, Cat c, float cost, float price, float prep, int unlock = 0) =>
            new ProductDef { Id = id, Name = name, Cat = c, Cost = cost, Price = price, Prep = prep, UnlockDay = unlock };
        public static ProductDef Product(string id) => Products.Find(p => p.Id == id);

        // Hours: 07 08 09 10 11 12 13 14 15 16
        public static readonly List<CafeSegment> Segments = new List<CafeSegment>
        {
            new CafeSegment { Id = "commuters", Group = 0.05f, Name = "Commuter", Plural = "Commuters", Blurb = "On the way to work. Fast or not at all, and nearly always to take away.",
                Share = 0.30f, Budget = 4f, PriceSense = 0.5f, Patience = 4f, Takeaway = 0.9f, DwellMin = 8, DwellMax = 15,
                Prefs = new[] { 1f, 0.3f, 0.35f, 0.05f }, Hours = new[] { 2.6f, 3f, 1.6f, 0.4f, 0.2f, 0.3f, 0.2f, 0.2f, 0.4f, 0.8f }, Days = new[] { 1.2f, 1.2f, 1.2f, 1.2f, 1.1f, 0.3f, 0.2f },
                Cosy = 0f, Lively = 0.2f, Color = 0x3a6ea5 },
            new CafeSegment { Id = "remote", Group = 0.05f, Name = "Remote worker", Plural = "Remote workers", Blurb = "A laptop, one flat white and a table for the whole morning. Loyal, if you let them stay.",
                Share = 0.14f, Budget = 6f, PriceSense = 0.4f, Patience = 8f, Takeaway = 0.05f, DwellMin = 70, DwellMax = 160,
                Prefs = new[] { 1f, 0.5f, 0.5f, 0.6f }, Hours = new[] { 0.2f, 0.8f, 1.6f, 1.6f, 1.2f, 1.0f, 1.0f, 1.2f, 0.9f, 0.4f }, Days = new[] { 1.1f, 1.1f, 1.1f, 1.1f, 1f, 0.5f, 0.3f },
                Cosy = 0.6f, Lively = -0.4f, Color = 0x6b8f71 },
            new CafeSegment { Id = "parents", Group = 0.55f, Name = "Parent", Plural = "Parents", Blurb = "After the school run, with a buggy and a toddler. They need space, and cake.",
                Share = 0.14f, Budget = 8f, PriceSense = 0.6f, Patience = 7f, Takeaway = 0.2f, DwellMin = 25, DwellMax = 50,
                Prefs = new[] { 0.8f, 0.7f, 1f, 0.5f }, Hours = new[] { 0f, 0.2f, 1.6f, 1.8f, 1.2f, 0.8f, 0.6f, 0.9f, 1.4f, 0.6f }, Days = new[] { 1f, 1f, 1f, 1f, 1f, 1.2f, 1f },
                Cosy = 0.5f, Lively = 0f, Color = 0xc97b84 },
            new CafeSegment { Id = "students", Group = 0.5f, Name = "Student", Plural = "Students", Blurb = "Revising in pairs, nursing one drink each. Count every penny.",
                Share = 0.12f, Budget = 4.5f, PriceSense = 0.9f, Patience = 9f, Takeaway = 0.25f, DwellMin = 40, DwellMax = 100,
                Prefs = new[] { 0.9f, 0.7f, 0.6f, 0.4f }, Hours = new[] { 0f, 0.1f, 0.5f, 1f, 1.3f, 1.2f, 1.4f, 1.6f, 1.6f, 1.2f }, Days = new[] { 1f, 1f, 1f, 1f, 0.8f, 0.9f, 1.1f },
                Cosy = 0.3f, Lively = 0.4f, Color = 0x9b5de5 },
            new CafeSegment { Id = "shoppers", Group = 0.45f, Name = "Shopper", Plural = "Shoppers", Blurb = "A break from the high street. A latte, a cake and somewhere to put the bags.",
                Share = 0.18f, Budget = 7f, PriceSense = 0.5f, Patience = 6f, Takeaway = 0.35f, DwellMin = 15, DwellMax = 35,
                Prefs = new[] { 0.9f, 0.6f, 0.9f, 0.7f }, Hours = new[] { 0f, 0.1f, 0.4f, 1.2f, 1.6f, 1.8f, 1.6f, 1.6f, 1.3f, 0.6f }, Days = new[] { 0.7f, 0.7f, 0.8f, 0.9f, 1.1f, 1.9f, 1.5f },
                Cosy = 0.2f, Lively = 0.3f, Color = 0xe9a23b },
            new CafeSegment { Id = "retirees", Group = 0.5f, Name = "Retiree", Plural = "Retirees", Blurb = "Regular as clockwork: a pot of tea, a scone and a proper chat. Hate noise.",
                Share = 0.12f, Budget = 6f, PriceSense = 0.7f, Patience = 10f, Takeaway = 0.05f, DwellMin = 30, DwellMax = 60,
                Prefs = new[] { 0.5f, 1.2f, 1f, 0.6f }, Hours = new[] { 0f, 0.2f, 1.2f, 1.8f, 1.6f, 1.2f, 0.8f, 1.0f, 0.8f, 0.2f }, Days = new[] { 1f, 1f, 1.1f, 1f, 1f, 0.9f, 1.1f },
                Cosy = 0.7f, Lively = -0.6f, Color = 0x8c7a6b },
        };

        public static int SegIndex(string id) => Segments.FindIndex(s => s.Id == id);

        static bool _loaded;
        /// Fills the engine's Catalog with the café's items, finishes and roles.
        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            Catalog.CounterCategory = "Counter";
            Catalog.StationCategory = "Coffee & kitchen";
            Roles.Register();

            // Counters, machines and displays (the café's own models)
            Item("counter", "Serving counter", "cafecounter", ItemFn.Counter, 3, 1, 1400, 0, 0, 0x6b4226, 0xe8dcc8, "The till and the pick-up point. Baristas work behind it.");
            Item("espresso", "Espresso machine", "espresso", ItemFn.Station, 1, 1, 1800, 0, 0, 0xc8c8c8, 0x222222, "Each machine lets one more barista make drinks at the same time.");
            Item("cabinet", "Pastry cabinet", "pastrycase", ItemFn.Display, 2, 1, 900, 0, 0, 0x6b4226, 0xf5f1e8, "Put the bakes on show. Without one, you can't sell bakes.");
            Item("toaster", "Kitchen corner", "kitchen", ItemFn.Station, 2, 1, 1600, 0, 0, 0xb0b0b0, 0x444444, "A panini press, a hob and a fridge: toasties, soup and sandwiches.", 3);
            // Seating (the shared furniture library)
            Item("table2", "Bistro table", "pubtable", ItemFn.Seat, 1, 1, 260, 2, 2, 0x2b2b2b, 0x6b4226, "A little round table for two.");
            Item("table4", "Café table", "pubtable", ItemFn.Seat, 2, 2, 420, 4, 2, 0x6b4226, 0x2b2b2b, "Four chairs round a wooden table.");
            Item("window", "Window bar", "hightable", ItemFn.Seat, 2, 1, 340, 2, 1, 0xC9A26B, 0x222222, "Stools along the window. Good for a quick one and watching the street.");
            Item("bench", "Long table", "longtable", ItemFn.Seat, 3, 2, 650, 6, 2, 0x8a5a33, 0x6b4226, "Shared table for groups and laptops.");
            Item("sofa", "Sofa", "sofa", ItemFn.Seat, 2, 1, 700, 3, 6, 0x7a4a3a, 0x5a3a2a, "Somewhere to sink into. Remote workers and retirees love it.");
            Item("armchair", "Armchair", "armchair", ItemFn.Seat, 1, 1, 380, 1, 6, 0x3D8A7A, 0x2a2a2a, "A comfy corner seat.");
            Item("booth", "Booth", "booth", ItemFn.Seat, 2, 2, 900, 4, 5, 0x7a1f2b, 0x4a2e18, "A cosy booth. Parents and friends fight over it.", 5);
            Item("toilets", "Toilets", "toilets", ItemFn.Toilet, 2, 2, 1200, 0, 0, 0x5a8fb5, 0xf2f2f2, "Customers who stay a while need them.");
            // Decor (the shared furniture library)
            Item("plant", "Potted plant", "plant", ItemFn.Decor, 1, 1, 90, 0, 1, 0x6b4226, 0x3a7a3a, "Green and calming.");
            Item("fern", "Hanging fern", "fern", ItemFn.Decor, 1, 1, 120, 0, 1, 0x6b4226, 0x3a7a3a, "Green and calming.");
            Item("frames", "Picture frames", "frames", ItemFn.Decor, 1, 1, 150, 0, 1, 0x2b1d14, 0xC9A26B, "Local art on the walls.");
            Item("bookshelf", "Bookshelf", "bookshelf", ItemFn.Decor, 2, 1, 300, 0, 2, 0x4a2e18, 0x9a6a3b, "Swap a book, stay for another coffee.");
            Item("chalkboard", "Chalkboard menu", "chalkboard", ItemFn.Decor, 1, 1, 140, 0, 1, 0x222222, 0xf2f2f2, "Today's specials in chalk.");
            Item("rug", "Rug", "rug", ItemFn.Decor, 2, 2, 160, 0, 1, 0xA8573A, 0xC9A26B, "Warms up a corner.", 0, true);
            Item("edison", "Edison bulbs", "edison", ItemFn.Decor, 1, 1, 180, 0, 1, 0x222222, 0xffd9a0, "Warm filament light.", 0, false, true);
            Item("festoon", "Festoon lights", "festoon", ItemFn.Decor, 2, 1, 200, 0, 1, 0x222222, 0xffd9a0, "Strings of little bulbs.", 0, false, true);
            Item("speaker", "Speaker", "speaker", ItemFn.Speaker, 1, 1, 250, 0, 0, 0x222222, 0x444444, "A bit of music makes a room feel alive.");
            Item("dogbed", "Dog bed and bowl", "dogbed", ItemFn.Decor, 1, 1, 60, 0, 1, 0x8a5a33, 0xA8573A, "Dog walkers notice. So do the dogs.");

            Style(Catalog.Floors, "boards", "Honey oak boards", 0, 0xB9805A, 0xAE7650);
            Style(Catalog.Floors, "checker", "Black and white tiles", 700, 0xe8e8e8, 0x222222);
            Style(Catalog.Floors, "terrazzo", "Terrazzo", 1100, 0xd9d2c5, 0xcfc6b8);
            Style(Catalog.Floors, "concrete", "Polished concrete", 600, 0x8c8c8c, 0x828282);
            Style(Catalog.Floors, "parquet", "Herringbone parquet", 1200, 0x7a4a2a, 0x6a3f22);
            Style(Catalog.Walls, "cream", "Cream paint", 0, 0xe8dcc8, 0xe8dcc8);
            Style(Catalog.Walls, "green", "Sage green", 300, 0x8fa88a, 0x8fa88a);
            Style(Catalog.Walls, "brick", "Bare brick", 900, 0xA8573A, 0x8a4a30);
            Style(Catalog.Walls, "tiles", "White metro tiles", 800, 0xf2f2f2, 0xdcdcdc);
            Style(Catalog.Walls, "panelling", "Wood panelling", 1000, 0x6b4226, 0x5a3a20);
        }

        static void Item(string id, string name, string model, ItemFn fn, int w, int h, int cost, int capacity, int comfort, uint c1, uint c2, string blurb, int unlockDay = 0, bool walkable = false, bool glow = false)
        {
            Catalog.AddItem(new ItemDef
            {
                Id = id, Name = name, Model = model, Fn = fn, W = w, H = h, Cost = cost, Capacity = capacity, Comfort = comfort,
                Color = c1, Color2 = c2, Blurb = blurb, UnlockRep = unlockDay, Walkable = walkable, Glow = glow,
                Vibe = new float[Axis.Count], Themes = new string[0],
            });
        }

        static void Style(List<StyleDef> list, string id, string name, int cost, uint c1, uint c2) =>
            list.Add(new StyleDef { Id = id, Name = name, Cost = cost, Color = c1, Color2 = c2, Vibe = new float[Axis.Count], Themes = new string[0] });

        public static readonly string[] FirstNames = { "Ava", "Ben", "Chloe", "Dev", "Ella", "Finn", "Grace", "Hamza", "Isla", "Jack", "Kiera", "Leo", "Maya", "Niall", "Orla", "Priya", "Quinn", "Rosa", "Sam", "Tom", "Uma", "Vik", "Wren", "Zara" };
        public static readonly string[] LastInitials = { "A", "B", "C", "D", "F", "G", "H", "K", "L", "M", "N", "O", "P", "R", "S", "T", "W" };
    }
}
