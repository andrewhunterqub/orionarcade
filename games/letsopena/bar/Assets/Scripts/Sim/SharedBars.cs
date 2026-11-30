using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    [Serializable] public class SharedItem { public string id; public int x, y, rot; public uint tint; }

    /// A bar as other players see it (Phase 7, E9): the room, the furniture and its paint, the finishes,
    /// the frontage and the mood. No money, staff or history: only what you'd see walking in.
    [Serializable]
    public class SharedLayout
    {
        public int v = 1;
        public string barName = "", floor = "", wall = "", barFloor = "", featureWall = "", district = "", music = "", theme = "";
        public int gridW, gridH, lighting, volume;
        public uint signColor, awningColor;
        public uint facadeColor, doorColor, neonColor;          // the street front
        public int signStyle, planterStyle = 1;
        public bool baskets, festoon, lanterns, aboard;
        public List<string> posters = new List<string>();
        public List<SharedItem> items = new List<SharedItem>();

        public const int MaxItems = 400;

        public static SharedLayout From(GameState s, string themeName)
        {
            var l = new SharedLayout
            {
                barName = s.barName, floor = s.floor, wall = s.wall, barFloor = s.barFloor ?? "", featureWall = s.featureWall ?? "",
                district = s.district ?? "", music = s.music, theme = themeName ?? "", gridW = s.gridW, gridH = s.gridH,
                lighting = s.lighting, volume = s.volume, signColor = s.signColor, awningColor = s.awningColor,
                facadeColor = s.facadeColor, doorColor = s.doorColor, neonColor = s.neonColor, signStyle = s.signStyle, planterStyle = s.planterStyle,
                baskets = s.baskets, festoon = s.festoon, lanterns = s.lanterns, aboard = s.aboard, posters = new List<string>(s.posters),
            };
            foreach (var it in s.items) l.items.Add(new SharedItem { id = it.id, x = it.x, y = it.y, rot = it.rot, tint = it.tint });
            return l;
        }

        /// Null when it's safe to build; otherwise why not. Shared data comes from other players, so check everything.
        public string Validate()
        {
            if (v != 1) return "This bar was shared from a newer version of the game";
            if (gridW < 10 || gridW > 32 || gridH < 8 || gridH > 24) return "The room is the wrong size";
            if (items == null || items.Count == 0 || items.Count > MaxItems) return "The bar is empty or too full";
            if (!items.Exists(i => Content.Item(i.id)?.Fn == ItemFn.BarCounter)) return "There's no bar counter";
            foreach (var i in items)
            {
                if (i == null || Content.Item(i.id) == null) return "It uses furniture this version doesn't have";
                if (i.x < 0 || i.y < 0 || i.x >= gridW || i.y >= gridH || i.rot < 0 || i.rot > 3) return "Some furniture is outside the room";
            }
            return null;
        }

        /// A sandbox copy to walk round (mode 4, never saved) or to keep (sandbox, mode 1). Items that don't fit are left out.
        public Game Build(ulong seed, bool keep, out int skipped)
        {
            skipped = 0;
            var g0 = Game.NewSandbox(seed);
            var s = g0.S;
            s.mode = keep ? 1 : 4;
            s.barName = Clip(barName, 40, "A shared bar");
            s.gridW = gridW; s.gridH = gridH;
            s.floor = Content.Floors.Exists(f => f.Id == floor) ? floor : s.floor;
            s.wall = Content.Walls.Exists(f => f.Id == wall) ? wall : s.wall;
            s.barFloor = Content.Floors.Exists(f => f.Id == barFloor) ? barFloor : "";
            s.featureWall = Content.Walls.Exists(f => f.Id == featureWall) ? featureWall : "";
            s.district = Content.District(district) != null ? district : "";
            s.music = Content.Music.Exists(m => m.Id == music) ? music : s.music;
            s.lighting = Math.Max(0, Math.Min(100, lighting)); s.volume = Math.Max(0, Math.Min(100, volume));
            s.signColor = signColor & 0xffffff; s.awningColor = awningColor & 0xffffff;
            s.facadeColor = facadeColor & 0xffffff; s.doorColor = doorColor & 0xffffff; s.neonColor = neonColor & 0xffffff;
            s.signStyle = Math.Max(0, Math.Min(2, signStyle)); s.planterStyle = Math.Max(0, Math.Min(3, planterStyle));
            s.baskets = baskets; s.festoon = festoon; s.lanterns = lanterns; s.aboard = aboard;
            s.posters = new List<string>();
            if (posters != null) foreach (var p in posters) if (Frontage.Poster(p) != null && !s.posters.Contains(p) && s.posters.Count < Frontage.MaxPosters) s.posters.Add(p);
            s.items.Clear();
            var g = new Game(s);
            // Bars and rugs first so everything else finds its place around them.
            var order = new List<SharedItem>(items);
            order.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            foreach (var i in order)
            {
                if (g.L.CanPlace(i.id, i.x, i.y, i.rot) != null) { skipped++; continue; }
                s.items.Add(new PlacedItem { uid = s.nextUid++, id = i.id, x = i.x, y = i.y, rot = i.rot, tint = i.tint & 0xffffff, wear = 15 });
                g.L.Rebuild();
            }
            g.Recompute();
            return g;
        }

        static int Rank(SharedItem i) { var d = Content.Item(i.id); return d.Fn == ItemFn.BarCounter ? 0 : d.Walkable ? 1 : 2; }
        static string Clip(string v, int n, string fallback) { v = (v ?? "").Replace("\n", " ").Trim(); return v.Length == 0 ? fallback : v.Length > n ? v.Substring(0, n) : v; }
    }
}
