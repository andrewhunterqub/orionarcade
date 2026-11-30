using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Bake.Sim
{
    public enum Kind { Bread, Pastry, Savoury, Cake }

    public sealed class BakeDef
    {
        public string Id, Name;
        public Kind Kind;
        public float Cost, Price;       // ingredients per item, default price
        public int PerTray;             // items in one oven tray
        public float Bake;              // minutes in the oven per tray
        public bool Proved;             // better with a proving cabinet
        public int UnlockDay;
        public uint Color;              // for the shelves
    }

    /// Who comes to a bakery (series task B1): when, what they're after, how many things they buy.
    public sealed class Shoppers
    {
        public string Id, Name, Plural, Blurb;
        public float Share, PriceSense, Patience;
        public float[] Prefs;           // per Kind
        public int ItemsMin, ItemsMax;
        public float[] Hours;           // 07..14
        public float[] Days;
        public uint Color;
    }

    public static class Roles
    {
        public const int Baker = 0, Counter = 1, Driver = 2, Count = 3;
        public static void Register()
        {
            if (Catalog.Roles.Count > 0) return;
            Catalog.Roles.Add(new RoleDef { Id = "baker", Name = "Baker", WageMult = 1.15f });
            Catalog.Roles.Add(new RoleDef { Id = "counter", Name = "Counter staff" });
            Catalog.Roles.Add(new RoleDef { Id = "driver", Name = "Delivery driver", WorksService = false });
        }
        public static string Name(int r) => Catalog.RoleName(r);
    }

    /// A standing wholesale order (series task B4): a café or restaurant nearby takes some of your bake every morning.
    public sealed class Customer
    {
        public string Id, Name, Blurb;
        public string Item; public int Qty; public float Price;
        public int UnlockDay;
    }

    public static class BakeContent
    {
        public const int BakeStart = 4 * 60, Open = 7 * 60, Close = 15 * 60;
        public static readonly string[] DayNames = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        public static readonly string[] Seasons = { "Autumn", "Winter", "Spring", "Summer" };
        public static readonly string[] KindNames = { "Bread", "Pastries", "Savouries", "Cakes" };

        public static readonly List<BakeDef> Bakes = new List<BakeDef>
        {
            B("white", "White bloomer", Kind.Bread, 0.45f, 2.40f, 8, 35, true, 0, 0xe8c98a),
            B("sourdough", "Sourdough", Kind.Bread, 0.80f, 4.20f, 6, 40, true, 0, 0xb5824a),
            B("baguette", "Baguette", Kind.Bread, 0.30f, 1.90f, 10, 22, true, 0, 0xd9a05b),
            B("focaccia", "Rosemary focaccia", Kind.Bread, 0.70f, 3.50f, 6, 25, true, 6, 0xd4b06a),
            B("croissant", "Croissant", Kind.Pastry, 0.40f, 1.80f, 16, 18, true, 0, 0xd9a05b),
            B("painchoc", "Pain au chocolat", Kind.Pastry, 0.50f, 2.10f, 16, 18, true, 0, 0xb8803a),
            B("cinnamon", "Cinnamon bun", Kind.Pastry, 0.45f, 2.60f, 12, 22, true, 3, 0xc98a4a),
            B("sausage", "Sausage roll", Kind.Savoury, 0.60f, 2.80f, 12, 25, false, 0, 0xc9905a),
            B("quiche", "Quiche slice", Kind.Savoury, 0.90f, 3.80f, 8, 35, false, 5, 0xe8d08a),
            B("cupcake", "Cupcake", Kind.Cake, 0.40f, 2.50f, 12, 18, false, 0, 0xe5989b),
            B("brownie", "Brownie", Kind.Cake, 0.50f, 2.60f, 12, 25, false, 0, 0x5a3420),
            B("victoria", "Victoria sponge slice", Kind.Cake, 0.55f, 3.40f, 10, 30, false, 4, 0xf2e2c0),
        };
        static BakeDef B(string id, string name, Kind k, float cost, float price, int perTray, float bake, bool proved, int unlock, uint col) =>
            new BakeDef { Id = id, Name = name, Kind = k, Cost = cost, Price = price, PerTray = perTray, Bake = bake, Proved = proved, UnlockDay = unlock, Color = col };
        public static BakeDef Bake(string id) => Bakes.Find(b => b.Id == id);

        // Hours: 07 08 09 10 11 12 13 14
        public static readonly List<Shoppers> Crowds = new List<Shoppers>
        {
            new Shoppers { Id = "commuters", Name = "Commuter", Plural = "Commuters", Blurb = "A croissant on the way to the train. Early, quick and not hanging about.",
                Share = 0.26f, PriceSense = 0.5f, Patience = 4f, Prefs = new[] { 0.2f, 1f, 0.6f, 0.1f }, ItemsMin = 1, ItemsMax = 2,
                Hours = new[] { 3f, 3f, 1.2f, 0.3f, 0.2f, 0.2f, 0.2f, 0.2f }, Days = new[] { 1.2f, 1.2f, 1.2f, 1.2f, 1.1f, 0.3f, 0.2f }, Color = 0x3a6ea5 },
            new Shoppers { Id = "locals", Name = "Local", Plural = "Locals", Blurb = "A loaf for the week and a chat. Loyal if you're always stocked.",
                Share = 0.3f, PriceSense = 0.6f, Patience = 7f, Prefs = new[] { 1.2f, 0.4f, 0.3f, 0.3f }, ItemsMin = 2, ItemsMax = 3,
                Hours = new[] { 0.4f, 1.2f, 1.8f, 1.8f, 1.4f, 1f, 0.8f, 0.6f }, Days = new[] { 1f, 0.9f, 1f, 1f, 1.1f, 1.5f, 1.2f }, Color = 0x8c7a6b },
            new Shoppers { Id = "office", Name = "Office worker", Plural = "Office lunches", Blurb = "Something hot and savoury at lunchtime, and a treat for the afternoon.",
                Share = 0.2f, PriceSense = 0.45f, Patience = 5f, Prefs = new[] { 0.2f, 0.3f, 1.2f, 0.6f }, ItemsMin = 1, ItemsMax = 2,
                Hours = new[] { 0f, 0.1f, 0.2f, 0.4f, 1.2f, 3f, 2.4f, 0.6f }, Days = new[] { 1.2f, 1.2f, 1.2f, 1.2f, 1f, 0.2f, 0.1f }, Color = 0x3a5a85 },
            new Shoppers { Id = "families", Name = "Family", Plural = "Families", Blurb = "Weekend treats: cupcakes, buns and a big loaf. Price-conscious.",
                Share = 0.14f, PriceSense = 0.8f, Patience = 6f, Prefs = new[] { 0.6f, 0.7f, 0.4f, 1.2f }, ItemsMin = 2, ItemsMax = 5,
                Hours = new[] { 0.2f, 0.6f, 1.4f, 1.8f, 1.6f, 1f, 0.8f, 0.6f }, Days = new[] { 0.6f, 0.6f, 0.6f, 0.7f, 0.9f, 2f, 1.8f }, Color = 0xe9a23b },
            new Shoppers { Id = "foodies", Name = "Bread lover", Plural = "Bread lovers", Blurb = "They queue for good sourdough and they'll cross town for it. Quality first.",
                Share = 0.1f, PriceSense = 0.2f, Patience = 10f, Prefs = new[] { 1.5f, 0.8f, 0.3f, 0.3f }, ItemsMin = 1, ItemsMax = 2,
                Hours = new[] { 0.6f, 1.6f, 1.8f, 1.4f, 1f, 0.6f, 0.4f, 0.2f }, Days = new[] { 0.8f, 0.8f, 0.8f, 0.9f, 1.1f, 1.8f, 1.4f }, Color = 0x9b5de5 },
        };

        public static readonly List<Customer> Wholesale = new List<Customer>
        {
            new Customer { Id = "cornercafe", Name = "The Corner Café", Blurb = "Two dozen croissants every morning.", Item = "croissant", Qty = 24, Price = 1.05f, UnlockDay = 4 },
            new Customer { Id = "marlowes", Name = "Marlowe's restaurant", Blurb = "Eight sourdough loaves a day for the bread baskets.", Item = "sourdough", Qty = 8, Price = 2.60f, UnlockDay = 7 },
            new Customer { Id = "deli", Name = "Market Street Deli", Blurb = "Twenty baguettes for the sandwich counter.", Item = "baguette", Qty = 20, Price = 1.05f, UnlockDay = 10 },
        };

        static bool _loaded;
        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            Catalog.CounterCategory = "Counter";
            Catalog.StationCategory = "Bakehouse";
            Roles.Register();
            Item("counter", "Shop counter", "bakecounter", ItemFn.Counter, 3, 1, 1300, 0, 0, 0x8a5a33, 0xf2ead8, "The till, and a glass front full of cakes.");
            Item("oven", "Deck oven", "oven", ItemFn.Station, 2, 1, 2600, 0, 0, 0x6b6b6b, 0x2b2b2b, "Three decks: three trays at a time, from 4am until opening.");
            Item("prover", "Proving cabinet", "prover", ItemFn.Station, 1, 1, 1100, 0, 0, 0xc8c8c8, 0xfff1c9, "Slow, warm proving: better bread and pastry.", 2);
            Item("mixer", "Spiral mixer", "mixer", ItemFn.Station, 1, 1, 900, 0, 0, 0xc8c8c8, 0x3D8A7A, "Bakers get through the dough faster.", 3);
            Item("shelves", "Bread shelves", "breadshelf", ItemFn.Display, 2, 1, 700, 0, 0, 0x8a5a33, 0xd9a05b, "Loaves on show behind the counter. More on show sells more.");
            Item("table2", "Little table", "pubtable", ItemFn.Seat, 1, 1, 240, 2, 2, 0x2b2b2b, 0x8a5a33, "A seat for a bun and a breather.");
            Item("plant", "Potted plant", "plant", ItemFn.Decor, 1, 1, 90, 0, 1, 0x6b4226, 0x3a7a3a, "A bit of green.");
            Item("chalkboard", "Chalkboard", "chalkboard", ItemFn.Decor, 1, 1, 140, 0, 1, 0x222222, 0xf2f2f2, "Today's bakes in chalk.");
            Item("frames", "Old photos", "frames", ItemFn.Decor, 1, 1, 150, 0, 1, 0x2b1d14, 0xC9A26B, "The bakery through the years.");
            Item("festoon", "Festoon lights", "festoon", ItemFn.Decor, 2, 1, 200, 0, 1, 0x222222, 0xffd9a0, "Warm little bulbs.", 0, false, true);
            Item("dogbed", "Water bowl", "dogbed", ItemFn.Decor, 1, 1, 60, 0, 1, 0x8a5a33, 0xA8573A, "Dog walkers notice.");
            Style(Catalog.Floors, "tiles", "Quarry tiles", 0, 0xA8573A, 0x9a4d33);
            Style(Catalog.Floors, "checker", "Black and white tiles", 700, 0xe8e8e8, 0x222222);
            Style(Catalog.Floors, "boards", "Scrubbed boards", 800, 0xc9a26b, 0xbd9762);
            Style(Catalog.Floors, "terrazzo", "Terrazzo", 1100, 0xd9d2c5, 0xcfc6b8);
            Style(Catalog.Walls, "cream", "Cream paint", 0, 0xf2e6cc, 0xf2e6cc);
            Style(Catalog.Walls, "tiles", "White metro tiles", 800, 0xf2f2f2, 0xdcdcdc);
            Style(Catalog.Walls, "brick", "Bare brick", 900, 0xA8573A, 0x8a4a30);
            Style(Catalog.Walls, "duck", "Duck-egg blue", 400, 0xa8c8c4, 0xa8c8c4);
        }

        static void Item(string id, string name, string model, ItemFn fn, int w, int h, int cost, int capacity, int comfort, uint c1, uint c2, string blurb, int unlockDay = 0, bool walkable = false, bool glow = false) =>
            Catalog.AddItem(new ItemDef { Id = id, Name = name, Model = model, Fn = fn, W = w, H = h, Cost = cost, Capacity = capacity, Comfort = comfort, Color = c1, Color2 = c2, Blurb = blurb, UnlockRep = unlockDay, Walkable = walkable, Glow = glow, Vibe = new float[Axis.Count], Themes = new string[0] });
        static void Style(List<StyleDef> list, string id, string name, int cost, uint c1, uint c2) =>
            list.Add(new StyleDef { Id = id, Name = name, Cost = cost, Color = c1, Color2 = c2, Vibe = new float[Axis.Count], Themes = new string[0] });

        public static readonly string[] FirstNames = { "Ava", "Ben", "Chloe", "Dev", "Ella", "Finn", "Grace", "Hamza", "Isla", "Jack", "Kiera", "Leo", "Maya", "Niall", "Orla", "Priya", "Quinn", "Rosa", "Sam", "Tom", "Uma", "Vik", "Wren", "Zara" };
        public static readonly string[] LastInitials = { "A", "B", "C", "D", "F", "G", "H", "K", "L", "M", "N", "O", "P", "R", "S", "T", "W" };
    }
}
