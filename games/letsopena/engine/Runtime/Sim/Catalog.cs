using System;
using System.Collections.Generic;

namespace Orion.LetsOpenA
{
    // Vibe axes, each 0..100. Item/setting contributions are signed offsets.
    public static class Axis
    {
        public const int Energy = 0, Polish = 1, Era = 2, Intimacy = 3, Quirk = 4, Count = 5;
        public static readonly string[] Names = { "Energy", "Polish", "Era", "Intimacy", "Quirk" };
        public static readonly string[] Low = { "Chilled", "Rough & ready", "Classic", "Big & open", "Conventional" };
        public static readonly string[] High = { "Lively", "Upmarket", "Modern", "Cosy", "Weird & wonderful" };
    }

    /// What a placed item does. Counter = where customers are served (the bar's bar, a café's counter).
    /// Station = makes products (a coffee machine, an oven); Display = shows stock to sell (a pastry cabinet).
    /// New functions go on the end so existing games keep their numbers (series task E5).
    public enum ItemFn { Decor, Counter, Seat, Toilet, Games, Stage, Screen, Jukebox, Speaker, Station, Display }

    public sealed class ItemDef
    {
        /// A copy with its main colour painted (looks only; the item plays the same).
        public ItemDef Painted(uint color) { var c = (ItemDef)MemberwiseClone(); c.Color = color; return c; }
        public string Id, Name, Model, Blurb;
        public ItemFn Fn;
        public int W, H, Cost, Capacity, Comfort, Ent, UnlockRep;
        public float[] Vibe;
        public string[] Themes;
        public uint Color, Color2;
        public bool Walkable, Hidden, Glow;
        /// The Build tab it's listed under: Cat if the game gives one (e.g. "Kit"), otherwise by what it does.
        public string Cat;
        public string Category => Cat ?? Fn switch
        {
            ItemFn.Counter => Catalog.CounterCategory,
            ItemFn.Seat => "Seating",
            ItemFn.Toilet => "Toilets",
            ItemFn.Games => "Games",
            ItemFn.Stage or ItemFn.Speaker or ItemFn.Jukebox => "Stage & Music",
            ItemFn.Screen => "Screens",
            ItemFn.Station => Catalog.StationCategory,
            ItemFn.Display => "Displays",
            _ => Glow ? "Lighting" : "Decor",
        };
    }

    public sealed class StyleDef
    {
        public string Id, Name;
        public int Cost, UnlockRep;
        public float[] Vibe;
        public string[] Themes;
        public uint Color, Color2;
    }

    public sealed class SupplierDef
    {
        public string Id, Name, Blurb;
        public float Quality, Reliability;
    }

    public sealed class TraitDef
    {
        public string Id, Name, Blurb;
    }

    public sealed class ThemeDef
    {
        public string Id, Name, Blurb;
    }

    /// <summary>A district you can open a second premises in (bar task P5): its own crowd mix, rent and footfall.</summary>
    public sealed class DistrictDef
    {
        public string Id, Name, Blurb;
        public float[] ShareMult;   // per segment, multiplies Share (order of the game's segments)
        public float RentMult = 1f, FootMult = 1f;
        public string Floor = "boards", Wall = "cream"; // how the bare unit is fitted out when you move in
    }

    /// A staff role (series task E4). StaffMember.role is an index into Catalog.Roles, so a game must never
    /// reorder its roles once players have saves.
    public sealed class RoleDef
    {
        public string Id, Name;
        public bool WorksService = true;   // on the floor while open (cleaners work after closing)
        public float WageMult = 1f;        // relative to a fair wage for their skills (chefs cost more)
    }

    /// The content every game shares the shape of (series task E3): items, floor and wall finishes, suppliers,
    /// staff traits, themes. A game's pack fills it when it's installed; the engine reads it from here.
    public static class Catalog
    {
        public static readonly List<ItemDef> Items = new List<ItemDef>();
        public static readonly List<StyleDef> Floors = new List<StyleDef>();
        public static readonly List<StyleDef> Walls = new List<StyleDef>();
        public static readonly List<SupplierDef> Suppliers = new List<SupplierDef>();
        public static readonly List<TraitDef> Traits = new List<TraitDef>();
        public static readonly List<ThemeDef> Themes = new List<ThemeDef>();
        public static readonly List<RoleDef> Roles = new List<RoleDef>();
        static readonly Dictionary<string, ItemDef> _items = new Dictionary<string, ItemDef>();

        /// What the build menu calls the serving counter: "Bar", "Counter", "Reception" ...
        public static string CounterCategory = "Counter";
        public static string StationCategory = "Equipment";

        public static void AddItem(ItemDef d) { Items.Add(d); _items[d.Id] = d; }
        public static ItemDef Item(string id) => id != null && _items.TryGetValue(id, out var d) ? d : null;
        public static StyleDef Floor(string id) => Floors.Find(f => f.Id == id) ?? Floors[0];
        public static StyleDef Wall(string id) => Walls.Find(f => f.Id == id) ?? Walls[0];
        public static SupplierDef Supplier(string id) => Suppliers.Find(s => s.Id == id);
        public static TraitDef Trait(string id) => Traits.Find(t => t.Id == id);
        public static ThemeDef Theme(string id) => Themes.Find(t => t.Id == id);
        public static RoleDef Role(int i) => Roles.Count == 0 ? null : Roles[Math.Max(0, Math.Min(Roles.Count - 1, i))];
        public static string RoleName(int i) => Role(i)?.Name ?? "Staff";
    }

    /// A game in the series (series task E3): what it's called, where it saves, and how its content gets into
    /// the engine. Each game has one pack (the bar: BarPack), installed before anything else runs.
    public abstract class GamePack
    {
        public static GamePack Current { get; private set; }

        /// The arcade slug, also the prefix for save keys and leaderboards ("loab" for the bar).
        public abstract string Slug { get; }
        public abstract string Title { get; }

        /// Fill the Catalog and set the engine's labels. Called once.
        protected abstract void Load();

        public static void Install(GamePack pack)
        {
            if (Current != null) return;
            Current = pack;
            pack.Load();
        }
    }
}
