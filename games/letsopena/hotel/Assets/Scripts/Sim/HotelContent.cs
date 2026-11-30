using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Hotel.Sim
{
    public enum RoomKind { Single, Double, Family, Suite }

    /// Who stays (series task H1): when, for how long, which rooms they want, what they'll pay a night.
    public sealed class Guests
    {
        public string Id, Name, Plural, Blurb;
        public float Share, Budget, PriceSense;        // budget: a night, for the room
        public int NightsMin, NightsMax, Party;
        public float[] RoomWants;                     // per RoomKind
        public float Breakfast;                       // chance they want breakfast
        public float[] Days;                          // arrivals by day of week
        public float Summer;                          // how much more they come in summer
        public uint Color;
    }

    public static class Roles
    {
        public const int Reception = 0, Housekeeper = 1, Porter = 2, Cook = 3, Count = 4;
        public static void Register()
        {
            if (Catalog.Roles.Count > 0) return;
            Catalog.Roles.Add(new RoleDef { Id = "reception", Name = "Receptionist" });
            Catalog.Roles.Add(new RoleDef { Id = "housekeeper", Name = "Housekeeper", WageMult = 0.9f });
            Catalog.Roles.Add(new RoleDef { Id = "porter", Name = "Porter", WageMult = 0.85f });
            Catalog.Roles.Add(new RoleDef { Id = "cook", Name = "Breakfast cook", WageMult = 1.05f });
        }
        public static string Name(int r) => Catalog.RoleName(r);
    }

    public static class HotelContent
    {
        public const int DayStart = 6 * 60, DayEnd = 23 * 60;
        public const int CheckOut = 11 * 60, CheckIn = 14 * 60;
        public static readonly string[] DayNames = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        public static readonly string[] Seasons = { "Autumn", "Winter", "Spring", "Summer" };
        public static readonly string[] RoomNames = { "Single", "Double", "Family room", "Suite" };
        public static readonly float[] RackRate = { 85, 130, 175, 280 };   // a sensible starting price a night
        public static readonly int[] Sleeps = { 1, 2, 4, 2 };
        public static readonly float[] CleanCost = { 8, 10, 14, 18 };     // laundry and supplies per turnover

        public static readonly List<Guests> Crowds = new List<Guests>
        {
            new Guests { Id = "business", Name = "Business traveller", Plural = "Business travellers", Blurb = "Monday to Thursday, one or two nights, early breakfast and a quick check-in.",
                Share = 0.3f, Budget = 145f, PriceSense = 0.3f, NightsMin = 1, NightsMax = 2, Party = 1, RoomWants = new[] { 1f, 0.8f, 0f, 0.15f }, Breakfast = 0.8f,
                Days = new[] { 1.6f, 1.6f, 1.4f, 1.2f, 0.5f, 0.2f, 0.9f }, Summer = 0.8f, Color = 0x3a5a85 },
            new Guests { Id = "couples", Name = "Couple", Plural = "Couples on a break", Blurb = "A weekend away. A nice double, a good breakfast, somewhere to remember.",
                Share = 0.28f, Budget = 175f, PriceSense = 0.45f, NightsMin = 2, NightsMax = 3, Party = 2, RoomWants = new[] { 0f, 1f, 0f, 0.5f }, Breakfast = 0.9f,
                Days = new[] { 0.4f, 0.4f, 0.5f, 0.9f, 2.2f, 1.6f, 0.4f }, Summer = 1.3f, Color = 0xb5426b },
            new Guests { Id = "families", Name = "Family", Plural = "Families", Blurb = "School holidays and weekends. A family room, and breakfast for four.",
                Share = 0.16f, Budget = 190f, PriceSense = 0.7f, NightsMin = 2, NightsMax = 4, Party = 4, RoomWants = new[] { 0f, 0.2f, 1f, 0f }, Breakfast = 0.85f,
                Days = new[] { 0.6f, 0.5f, 0.5f, 0.7f, 1.6f, 1.6f, 0.8f }, Summer = 1.8f, Color = 0xe9a23b },
            new Guests { Id = "tourists", Name = "Tourist", Plural = "Tourists", Blurb = "Seeing the city. Value for money, central, out all day.",
                Share = 0.18f, Budget = 115f, PriceSense = 0.75f, NightsMin = 1, NightsMax = 3, Party = 2, RoomWants = new[] { 0.4f, 1f, 0.2f, 0f }, Breakfast = 0.5f,
                Days = new[] { 0.9f, 0.9f, 0.9f, 1f, 1.2f, 1.2f, 1f }, Summer = 1.7f, Color = 0x2a9d8f },
            new Guests { Id = "luxury", Name = "Luxury guest", Plural = "Luxury guests", Blurb = "Only the suite will do, and everything in it had better be perfect.",
                Share = 0.08f, Budget = 340f, PriceSense = 0.15f, NightsMin = 1, NightsMax = 3, Party = 2, RoomWants = new[] { 0f, 0.2f, 0f, 1f }, Breakfast = 0.9f,
                Days = new[] { 0.8f, 0.8f, 0.8f, 1f, 1.4f, 1.4f, 0.8f }, Summer = 1.2f, Color = 0x9b5de5 },
        };

        static bool _loaded;
        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            Catalog.CounterCategory = "Reception";
            Catalog.StationCategory = "Rooms";
            Roles.Register();
            Item("desk", "Reception desk", "reception", ItemFn.Counter, 3, 1, 1500, 0, 0, 0x2b1d14, 0xC9A26B, "Check-in, check-out and keys.");
            Item("single", "Single room", "room", ItemFn.Station, 3, 3, 4500, 1, 1, 0xe8dcc8, 0x3a5a85, "One bed, one guest. Business travellers' favourite.");
            Item("double", "Double room", "room", ItemFn.Station, 3, 3, 6000, 2, 2, 0xe8dcc8, 0xb5426b, "A double bed and a little sofa.");
            Item("family", "Family room", "room", ItemFn.Station, 4, 3, 8000, 4, 2, 0xe8dcc8, 0xe9a23b, "A double and two singles. Families look for these.", 4);
            Item("suite", "Suite", "room", ItemFn.Station, 4, 4, 14000, 2, 5, 0xf2ead8, 0x9b5de5, "A big bed, a sitting room, a bath with a view.", 8);
            Item("breakfast", "Breakfast table", "pubtable", ItemFn.Seat, 2, 2, 450, 4, 2, 0xf2f2f2, 0x4a2e18, "Breakfast is served 7 till 10, if you have a cook.");
            Item("sofa", "Lobby sofa", "sofa", ItemFn.Seat, 2, 1, 700, 3, 6, 0x1f3b5c, 0x14283f, "Somewhere to wait for a room.");
            Item("plant", "Potted palm", "plant", ItemFn.Decor, 1, 1, 120, 0, 1, 0x6b4226, 0x3a7a3a, "A touch of grandeur.");
            Item("chandelier", "Chandelier", "chandelier", ItemFn.Decor, 2, 2, 1200, 0, 3, 0xC9A26B, 0xffe2a8, "Makes an entrance.", 0, false, true);
            Item("frames", "Paintings", "frames", ItemFn.Decor, 1, 1, 220, 0, 1, 0x2b1d14, 0xC9A26B, "Local scenes on the walls.");
            Item("rug", "Lobby rug", "rug", ItemFn.Decor, 2, 2, 260, 0, 1, 0x7a1f2b, 0xC9A26B, "Softens the lobby.", 0, true);
            Item("fireplace", "Lobby fireplace", "fireplace", ItemFn.Decor, 2, 1, 1600, 0, 4, 0x8a8a8a, 0xff8c3a, "A real welcome on a cold night.", 6);
            Item("piano", "Lobby piano", "piano", ItemFn.Speaker, 2, 1, 1800, 0, 3, 0x1a1a1a, 0xf2f2f2, "A little class in the evenings.", 10);
            Style(Catalog.Floors, "carpet", "Hotel carpet", 0, 0x1f3b5c, 0x1a3350);
            Style(Catalog.Floors, "marble", "Marble", 2400, 0xe8e4dc, 0xd8d2c8);
            Style(Catalog.Floors, "parquet", "Parquet", 1600, 0x7a4a2a, 0x6a3f22);
            Style(Catalog.Floors, "checker", "Black and white tiles", 900, 0xe8e8e8, 0x222222);
            Style(Catalog.Walls, "ivory", "Ivory paint", 0, 0xf2ead8, 0xf2ead8);
            Style(Catalog.Walls, "navy", "Navy", 500, 0x1f3b5c, 0x1f3b5c);
            Style(Catalog.Walls, "damask", "Damask wallpaper", 1200, 0x7a1f2b, 0x6a1a24);
            Style(Catalog.Walls, "panelling", "Oak panelling", 1500, 0x6b4226, 0x5a3a20);
        }

        public static RoomKind? KindOf(string itemId) => itemId switch { "single" => RoomKind.Single, "double" => RoomKind.Double, "family" => RoomKind.Family, "suite" => RoomKind.Suite, _ => (RoomKind?)null };

        static void Item(string id, string name, string model, ItemFn fn, int w, int h, int cost, int capacity, int comfort, uint c1, uint c2, string blurb, int unlockDay = 0, bool walkable = false, bool glow = false) =>
            Catalog.AddItem(new ItemDef { Id = id, Name = name, Model = model, Fn = fn, W = w, H = h, Cost = cost, Capacity = capacity, Comfort = comfort, Color = c1, Color2 = c2, Blurb = blurb, UnlockRep = unlockDay, Walkable = walkable, Glow = glow, Vibe = new float[Axis.Count], Themes = new string[0] });
        static void Style(List<StyleDef> list, string id, string name, int cost, uint c1, uint c2) =>
            list.Add(new StyleDef { Id = id, Name = name, Cost = cost, Color = c1, Color2 = c2, Vibe = new float[Axis.Count], Themes = new string[0] });

        public static readonly string[] FirstNames = { "Ava", "Ben", "Chloe", "Dev", "Ella", "Finn", "Grace", "Hamza", "Isla", "Jack", "Kiera", "Leo", "Maya", "Niall", "Orla", "Priya", "Quinn", "Rosa", "Sam", "Tom", "Uma", "Vik", "Wren", "Zara" };
        public static readonly string[] LastInitials = { "A", "B", "C", "D", "F", "G", "H", "K", "L", "M", "N", "O", "P", "R", "S", "T", "W" };
    }
}
