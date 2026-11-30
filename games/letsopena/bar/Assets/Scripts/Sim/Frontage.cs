using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    /// A window poster: what it advertises, and who notices.
    public sealed class PosterDef
    {
        public string Id, Label, Blurb;
        public uint Color, Ink;
        public float[] Pull;          // extra draw per crowd (order of Content.Segments), e.g. 0.04 = 4%
        public Func<GameState, string> Needs; // why it can't go up yet, or null
    }

    /// The street front (owner request, Sunday): façade paint, door colour, sign style, window posters, an
    /// A-board, planters, hanging baskets and lights. Mostly looks, plus a little kerb appeal: a front that
    /// looks cared for brings a few more people in, and posters speak to the crowd they're aimed at.
    public static class Frontage
    {
        public const int PaintCost = 250, SmallCost = 80, MaxPosters = 3;

        public static readonly uint[] Facades = { 0x1f3b2c, 0x1f3b5c, 0x2b2b2b, 0x7a1f2b, 0xE8E0CC, 0xB5532E, 0x6b4226, 0x3a6b6b, 0x4a1f3d, 0xC9A26B };
        public static readonly string[] FacadeNames = { "Racing green", "Navy", "Black", "Oxblood", "Cream", "Terracotta", "Mahogany", "Teal", "Plum", "Ochre" };
        public static readonly uint[] Doors = { 0x7a1f2b, 0x1f3b5c, 0x2b2b2b, 0xC9A26B, 0x2a9d8f, 0xE9C46A, 0x3D8A7A };
        public static readonly string[] SignStyles = { "Hanging board", "Gilt board", "Neon" };
        public static readonly string[] PlanterStyles = { "None", "Box hedges", "Flowers", "Olive trees" };
        public static readonly uint[] Neons = { 0xFF4FA3, 0x4CC9F0, 0xFFD166, 0x7CFF6B, 0xB388FF };

        static float[] P(float st = 0, float yp = 0, float lo = 0, float sp = 0, float cr = 0, float aw = 0, float to = 0, float co = 0) => new[] { st, yp, lo, sp, cr, aw, to, co };

        public static readonly List<PosterDef> Posters = new List<PosterDef>
        {
            new PosterDef { Id = "quiz", Label = "QUIZ NIGHT", Blurb = "Brains welcome", Color = 0x1f3b5c, Ink = 0xFFD166, Pull = P(st: 0.05f, lo: 0.03f, aw: 0.02f) },
            new PosterDef { Id = "live", Label = "LIVE MUSIC", Blurb = "Bands at the weekend", Color = 0x2b2b2b, Ink = 0xFF4FA3, Pull = P(st: 0.03f, cr: 0.06f, yp: 0.02f) },
            new PosterDef { Id = "sports", Label = "LIVE SPORT", Blurb = "Every game on the big screen", Color = 0x1E8449, Ink = 0xFFFFFF, Pull = P(sp: 0.08f, lo: 0.02f), Needs = s => s.items.Exists(i => Content.Item(i.id)?.Fn == ItemFn.Screen) ? null : "Needs a screen in the bar" },
            new PosterDef { Id = "ale", Label = "REAL ALE", Blurb = "Proper beer, properly kept", Color = 0x6b4226, Ink = 0xF5F1E8, Pull = P(lo: 0.05f, to: 0.02f, aw: 0.02f) },
            new PosterDef { Id = "cocktails", Label = "COCKTAILS", Blurb = "Shaken, not stirred", Color = 0x4a1f3d, Ink = 0x4CC9F0, Pull = P(yp: 0.05f, co: 0.04f, cr: 0.02f) },
            new PosterDef { Id = "food", Label = "FOOD SERVED", Blurb = "Kitchen open till 9", Color = 0xC9A26B, Ink = 0x2b1b10, Pull = P(co: 0.04f, to: 0.04f, aw: 0.03f, lo: 0.02f), Needs = s => Food.Tier(s) > 0 ? null : "Needs a kitchen" },
            new PosterDef { Id = "happy", Label = "HAPPY HOUR", Blurb = "Two for one, 5 till 7", Color = 0xE63946, Ink = 0xFFFFFF, Pull = P(st: 0.06f, aw: 0.04f) },
            new PosterDef { Id = "dogs", Label = "DOGS WELCOME", Blurb = "Water bowls by the door", Color = 0x3D8A7A, Ink = 0xFFFFFF, Pull = P(lo: 0.03f, to: 0.02f, co: 0.02f) },
            new PosterDef { Id = "karaoke", Label = "KARAOKE", Blurb = "Every Friday, no mercy", Color = 0xB388FF, Ink = 0x2b2b2b, Pull = P(st: 0.04f, yp: 0.02f, aw: 0.02f) },
        };
        public static PosterDef Poster(string id) => Posters.Find(p => p.Id == id);

        /// How cared-for the front looks, 0..1: paint, flowers, lights, a chalkboard, a sign that isn't the default.
        public static float KerbAppeal(GameState s)
        {
            float a = 0;
            if (s.facadeColor != 0) a += 0.2f;
            if (s.planterStyle >= 2) a += 0.15f; // the default box hedges count as nothing: an untouched front plays as before
            if (s.baskets) a += 0.15f;
            if (s.festoon) a += 0.15f;
            if (s.lanterns) a += 0.08f;
            if (s.aboard) a += 0.12f;
            if (s.signStyle != 0 || s.signColor != 0) a += 0.07f;
            if (s.awningColor != 0) a += 0.08f;
            return Math.Min(1f, a);
        }

        /// Up to 5% more passers-by step in with a lovely front.
        public static float FootMult(GameState s) => 1f + 0.05f * KerbAppeal(s);

        /// Posters speak to the crowds they're aimed at.
        public static float SegMult(GameState s, int seg)
        {
            if (s.posters == null || s.posters.Count == 0) return 1f;
            float m = 1f;
            foreach (var id in s.posters) { var p = Poster(id); if (p != null && seg < p.Pull.Length) m += p.Pull[seg]; }
            return m;
        }
    }
}
