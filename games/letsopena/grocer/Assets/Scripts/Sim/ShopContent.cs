using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Shop.Sim
{
    /// Where a range lives in the shop (series task G1): ambient shelves, fridges, the produce stand, the bread rack.
    public enum Fixture { Shelf, Fridge, Produce, Bread }

    /// A range of stock (series task G2): what a unit costs from the wholesaler, how much of it spoils overnight.
    public sealed class RangeDef
    {
        public string Id, Name;
        public Fixture Fixture;
        public float Cost;              // per unit from the wholesaler
        public float Spoil;             // share of what's left that goes off overnight
        public int UnlockDay;
        public uint Color;
    }

    public sealed class Shoppers
    {
        public string Id, Name, Plural, Blurb;
        public float Share, PriceSense, Patience;
        public int ListMin, ListMax;    // how many ranges on their list
        public int UnitsMin, UnitsMax;  // how much of each
        public Dictionary<string, float> Wants;
        public float[] Hours;           // 08..19
        public float[] Days;
        public uint Color;
    }

    public static class Roles
    {
        public const int Till = 0, Stacker = 1, Security = 2, Count = 3;
        public static void Register()
        {
            if (Catalog.Roles.Count > 0) return;
            Catalog.Roles.Add(new RoleDef { Id = "till", Name = "Till staff" });
            Catalog.Roles.Add(new RoleDef { Id = "stacker", Name = "Shelf stacker", WageMult = 0.9f });
            Catalog.Roles.Add(new RoleDef { Id = "security", Name = "Security", WageMult = 1.1f });
        }
        public static string Name(int r) => Catalog.RoleName(r);
    }

    public static class ShopContent
    {
        public const int Open = 8 * 60, Close = 20 * 60;
        public static readonly string[] DayNames = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        public static readonly string[] Seasons = { "Autumn", "Winter", "Spring", "Summer" };
        public static readonly string[] FixtureNames = { "Shelves", "Fridges", "Produce stand", "Bread rack" };
        /// Units one fixture holds.
        public static readonly int[] FixtureCap = { 140, 100, 90, 60 };

        public static readonly List<RangeDef> Ranges = new List<RangeDef>
        {
            R("fruitveg", "Fruit and veg", Fixture.Produce, 0.90f, 0.3f, 0, 0x6ab04c),
            R("bread", "Bread and rolls", Fixture.Bread, 1.10f, 1f, 0, 0xd9a05b),
            R("dairy", "Milk, butter and cheese", Fixture.Fridge, 1.30f, 0.15f, 0, 0xf2f2f2),
            R("chilled", "Ready meals and sandwiches", Fixture.Fridge, 2.60f, 0.35f, 0, 0x3a6ea5),
            R("cupboard", "Tins, pasta and cereal", Fixture.Shelf, 1.10f, 0f, 0, 0xc0392b),
            R("drinks", "Soft drinks and water", Fixture.Shelf, 0.75f, 0f, 0, 0x2a9d8f),
            R("snacks", "Crisps and sweets", Fixture.Shelf, 0.65f, 0f, 0, 0xe9a23b),
            R("household", "Household and toiletries", Fixture.Shelf, 1.80f, 0f, 0, 0x9b5de5),
            R("deli", "Local cheese and deli", Fixture.Fridge, 3.50f, 0.2f, 6, 0xC9A26B),
            R("flowers", "Flowers", Fixture.Produce, 2.90f, 0.4f, 9, 0xe5989b),
        };
        static RangeDef R(string id, string name, Fixture f, float cost, float spoil, int unlock, uint col) => new RangeDef { Id = id, Name = name, Fixture = f, Cost = cost, Spoil = spoil, UnlockDay = unlock, Color = col };
        public static RangeDef Range(string id) => Ranges.Find(r => r.Id == id);

        static Dictionary<string, float> W(params (string, float)[] w) { var d = new Dictionary<string, float>(); foreach (var (k, v) in w) d[k] = v; return d; }

        // Hours: 08 09 10 11 12 13 14 15 16 17 18 19
        public static readonly List<Shoppers> Crowds = new List<Shoppers>
        {
            new Shoppers { Id = "topup", Name = "Top-up shopper", Plural = "Top-up shoppers", Blurb = "Milk, bread and something for tea. Quick, regular and loyal to whoever's always stocked.",
                Share = 0.34f, PriceSense = 0.5f, Patience = 5f, ListMin = 2, ListMax = 4, UnitsMin = 1, UnitsMax = 2,
                Wants = W(("dairy", 1.5f), ("bread", 1.4f), ("fruitveg", 0.8f), ("chilled", 0.8f), ("cupboard", 0.6f), ("snacks", 0.5f), ("drinks", 0.5f), ("household", 0.3f)),
                Hours = new[] { 1.2f, 0.9f, 0.8f, 0.9f, 1f, 0.9f, 0.8f, 0.9f, 1.2f, 1.6f, 1.6f, 1.1f }, Days = new[] { 1f, 1f, 1f, 1f, 1.1f, 1.2f, 1.1f }, Color = 0x3a6ea5 },
            new Shoppers { Id = "families", Name = "Family", Plural = "Families", Blurb = "A proper shop for the week. Big baskets, watch every price.",
                Share = 0.16f, PriceSense = 0.85f, Patience = 8f, ListMin = 4, ListMax = 7, UnitsMin = 2, UnitsMax = 4,
                Wants = W(("fruitveg", 1.3f), ("dairy", 1.2f), ("cupboard", 1.3f), ("bread", 1f), ("household", 1f), ("drinks", 0.9f), ("snacks", 0.9f), ("chilled", 0.6f)),
                Hours = new[] { 0.3f, 0.6f, 1f, 1.2f, 1f, 0.9f, 0.9f, 1f, 1.2f, 1.4f, 1f, 0.5f }, Days = new[] { 0.7f, 0.7f, 0.8f, 0.8f, 1.1f, 1.8f, 1.6f }, Color = 0xe9a23b },
            new Shoppers { Id = "older", Name = "Older local", Plural = "Older locals", Blurb = "Comes in every morning for the paper and a chat. Hates a messy shop.",
                Share = 0.16f, PriceSense = 0.7f, Patience = 9f, ListMin = 1, ListMax = 3, UnitsMin = 1, UnitsMax = 2,
                Wants = W(("bread", 1.2f), ("dairy", 1.2f), ("fruitveg", 1f), ("cupboard", 0.7f), ("flowers", 0.6f), ("household", 0.4f)),
                Hours = new[] { 1.8f, 2f, 1.8f, 1.2f, 0.8f, 0.6f, 0.6f, 0.5f, 0.4f, 0.3f, 0.2f, 0.1f }, Days = new[] { 1f, 1f, 1f, 1f, 1f, 1f, 0.8f }, Color = 0x8c7a6b },
            new Shoppers { Id = "students", Name = "Student", Plural = "Students", Blurb = "Pasta, crisps, energy drinks. Late, skint and fond of a meal deal.",
                Share = 0.14f, PriceSense = 0.9f, Patience = 6f, ListMin = 2, ListMax = 3, UnitsMin = 1, UnitsMax = 3,
                Wants = W(("cupboard", 1.3f), ("snacks", 1.5f), ("drinks", 1.4f), ("chilled", 1f), ("bread", 0.5f)),
                Hours = new[] { 0.1f, 0.2f, 0.4f, 0.6f, 0.9f, 1f, 1.1f, 1.2f, 1.2f, 1.4f, 1.6f, 1.8f }, Days = new[] { 1f, 1f, 1f, 1.1f, 1.2f, 0.9f, 1f }, Color = 0x9b5de5 },
            new Shoppers { Id = "commuters", Name = "Commuter", Plural = "Commuters", Blurb = "A sandwich at lunch, something for dinner on the way home. In and out.",
                Share = 0.12f, PriceSense = 0.4f, Patience = 4f, ListMin = 1, ListMax = 2, UnitsMin = 1, UnitsMax = 2,
                Wants = W(("chilled", 1.6f), ("drinks", 1f), ("snacks", 0.8f), ("bread", 0.6f), ("dairy", 0.5f)),
                Hours = new[] { 1.2f, 0.6f, 0.2f, 0.3f, 1.4f, 1.4f, 0.4f, 0.3f, 0.8f, 2f, 1.6f, 0.6f }, Days = new[] { 1.2f, 1.2f, 1.2f, 1.2f, 1.1f, 0.4f, 0.3f }, Color = 0x3a5a85 },
            new Shoppers { Id = "foodies", Name = "Food lover", Plural = "Food lovers", Blurb = "Here for the local cheese and the good tomatoes. Will pay for quality.",
                Share = 0.08f, PriceSense = 0.25f, Patience = 7f, ListMin = 2, ListMax = 4, UnitsMin = 1, UnitsMax = 2,
                Wants = W(("deli", 1.8f), ("fruitveg", 1.3f), ("bread", 1f), ("flowers", 1f), ("dairy", 0.8f)),
                Hours = new[] { 0.3f, 0.6f, 1f, 1.2f, 1.2f, 1f, 1f, 1f, 1.1f, 1.2f, 0.8f, 0.4f }, Days = new[] { 0.8f, 0.8f, 0.9f, 0.9f, 1.2f, 1.6f, 1.2f }, Color = 0x6b8f71 },
        };

        static bool _loaded;
        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            Catalog.CounterCategory = "Tills";
            Roles.Register();
            Item("till", "Till", "till", ItemFn.Counter, 2, 1, 900, 0, 0, 0x4a4a4a, 0x2e7d32, "Where they pay. One person on each till.");
            Item("shelf", "Shelving", "shelfunit", ItemFn.Display, 2, 1, 450, 0, 0, 0xd8d8d8, 0x2e7d32, "Shelves for tins, drinks, snacks and household. Holds about 140 items.");
            Item("fridge", "Chiller", "fridge", ItemFn.Display, 2, 1, 1400, 0, 0, 0xe8e8e8, 0x8fd3ff, "Milk, cheese and ready meals. Holds about 100 items.");
            Item("produce", "Produce stand", "produce", ItemFn.Display, 2, 1, 600, 0, 0, 0x8a5a33, 0x6ab04c, "Crates of fruit and veg out front. Holds about 90.");
            Item("breadrack", "Bread rack", "breadrack", ItemFn.Display, 1, 1, 350, 0, 0, 0x8a5a33, 0xd9a05b, "Loaves and rolls. Holds about 60.");
            Item("plant", "Potted plant", "plant", ItemFn.Decor, 1, 1, 90, 0, 1, 0x6b4226, 0x3a7a3a, "A bit of green.");
            Item("chalkboard", "Offers board", "chalkboard", ItemFn.Decor, 1, 1, 140, 0, 1, 0x222222, 0xf2f2f2, "This week's deals in chalk.");
            Item("edison", "Pendant lights", "edison", ItemFn.Decor, 1, 1, 180, 0, 1, 0x222222, 0xffd9a0, "Warmer than the strip lights.", 0, false, true);
            Item("rug", "Doormat", "rug", ItemFn.Decor, 2, 1, 80, 0, 1, 0x6b4226, 0x8a5a33, "Wipe your feet.", 0, true);
            Style(Catalog.Floors, "lino", "Lino", 0, 0xd8d2c4, 0xccc5b6);
            Style(Catalog.Floors, "checker", "Black and white tiles", 700, 0xe8e8e8, 0x222222);
            Style(Catalog.Floors, "boards", "Wooden boards", 900, 0xb9805a, 0xae7650);
            Style(Catalog.Floors, "concrete", "Polished concrete", 600, 0x9a9a9a, 0x8c8c8c);
            Style(Catalog.Walls, "white", "White paint", 0, 0xf2f0ea, 0xf2f0ea);
            Style(Catalog.Walls, "green", "Grocer green", 400, 0x2e5e3e, 0x2e5e3e);
            Style(Catalog.Walls, "brick", "Bare brick", 900, 0xA8573A, 0x8a4a30);
            Style(Catalog.Walls, "tiles", "Metro tiles", 800, 0xf2f2f2, 0xdcdcdc);
        }

        static void Item(string id, string name, string model, ItemFn fn, int w, int h, int cost, int capacity, int comfort, uint c1, uint c2, string blurb, int unlockDay = 0, bool walkable = false, bool glow = false) =>
            Catalog.AddItem(new ItemDef { Id = id, Name = name, Model = model, Fn = fn, W = w, H = h, Cost = cost, Capacity = capacity, Comfort = comfort, Color = c1, Color2 = c2, Blurb = blurb, UnlockRep = unlockDay, Walkable = walkable, Glow = glow, Vibe = new float[Axis.Count], Themes = new string[0] });
        static void Style(List<StyleDef> list, string id, string name, int cost, uint c1, uint c2) =>
            list.Add(new StyleDef { Id = id, Name = name, Cost = cost, Color = c1, Color2 = c2, Vibe = new float[Axis.Count], Themes = new string[0] });

        public static Fixture? FixtureOf(string itemId) => itemId switch { "shelf" => Fixture.Shelf, "fridge" => Fixture.Fridge, "produce" => Fixture.Produce, "breadrack" => Fixture.Bread, _ => (Fixture?)null };

        public static readonly string[] FirstNames = { "Ava", "Ben", "Chloe", "Dev", "Ella", "Finn", "Grace", "Hamza", "Isla", "Jack", "Kiera", "Leo", "Maya", "Niall", "Orla", "Priya", "Quinn", "Rosa", "Sam", "Tom", "Uma", "Vik", "Wren", "Zara" };
        public static readonly string[] LastInitials = { "A", "B", "C", "D", "F", "G", "H", "K", "L", "M", "N", "O", "P", "R", "S", "T", "W" };
    }
}
