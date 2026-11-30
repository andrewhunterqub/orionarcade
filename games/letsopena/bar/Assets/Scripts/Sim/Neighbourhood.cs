using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    /// One unit on your street (E4).
    [Serializable]
    public class StreetShop
    {
        public string kind = "";
        public string name = "";
        public int opened;
    }

    public sealed class ShopKind
    {
        public string Id, Label, Blurb;
        public float[] Seg;          // added to each segment's share (order of Content.Segments)
        public float Push;           // how much it moves the street up (+) or down (-) each week
        public float Trend;          // where it turns up: 0 = a run-down street, 1 = a trendy one
        public string[] Names;
        public uint Color;           // the shop sign
    }

    /// The living neighbourhood (Phase 7, E4): shops open and close around you, the street drifts up
    /// (or down), the crowds and the rent follow, and the council and the locals have their say.
    public static class Neighbourhood
    {
        public const int Slots = 4, StartsOnDay = 7;
        static float[] S8(float st = 0, float yp = 0, float lo = 0, float sp = 0, float cr = 0, float aw = 0, float to = 0, float co = 0) => new[] { st, yp, lo, sp, cr, aw, to, co };

        public static readonly List<ShopKind> Kinds = new List<ShopKind>
        {
            new ShopKind { Id = "coffee", Label = "Coffee roastery", Blurb = "flat whites and laptops", Seg = S8(yp: 0.12f, cr: 0.12f), Push = 0.04f, Trend = 0.75f, Names = new[] { "Bean There", "Grind House", "Daily Roast", "Flat White Co." }, Color = 0x6b4a2b },
            new ShopKind { Id = "vintage", Label = "Vintage clothes", Blurb = "secondhand and proud", Seg = S8(cr: 0.15f, st: 0.04f), Push = 0.03f, Trend = 0.6f, Names = new[] { "Second Skin", "Moth & Rust", "Re:Wear" }, Color = 0x9b5d8a },
            new ShopKind { Id = "gym", Label = "Boutique gym", Blurb = "spin classes at dawn", Seg = S8(yp: 0.10f, aw: 0.05f), Push = 0.03f, Trend = 0.8f, Names = new[] { "Pulse", "Iron & Oak", "FORM" }, Color = 0x2a6f97 },
            new ShopKind { Id = "hotel", Label = "Boutique hotel", Blurb = "guests looking for a nightcap", Seg = S8(to: 0.30f, co: 0.10f), Push = 0.04f, Trend = 0.85f, Names = new[] { "The Lodge", "Hotel Marlowe", "No. 12" }, Color = 0x1f3b5c },
            new ShopKind { Id = "offices", Label = "Office block", Blurb = "five hundred people who finish at six", Seg = S8(aw: 0.25f, yp: 0.10f), Push = 0.02f, Trend = 0.55f, Names = new[] { "Quayside House", "The Exchange", "Hub One" }, Color = 0x5a6a7a },
            new ShopKind { Id = "venue", Label = "Music venue", Blurb = "gig crowds before and after", Seg = S8(cr: 0.20f, st: 0.10f), Push = 0.01f, Trend = 0.45f, Names = new[] { "The Basement", "Sound House", "The Boiler Room" }, Color = 0x7a1f2b },
            new ShopKind { Id = "halls", Label = "Student halls", Blurb = "three hundred freshers, very thirsty", Seg = S8(st: 0.30f), Push = -0.01f, Trend = 0.3f, Names = new[] { "Unite Point", "Brook Halls", "College Court" }, Color = 0x4f7942 },
            new ShopKind { Id = "bookies", Label = "Bookmaker", Blurb = "the racing's always on", Seg = S8(sp: 0.15f, lo: 0.10f), Push = -0.02f, Trend = 0.15f, Names = new[] { "Lucky Strike", "Paddy's", "Odds On" }, Color = 0x2e7d32 },
            new ShopKind { Id = "chippy", Label = "Chip shop", Blurb = "chips after closing", Seg = S8(lo: 0.10f, st: 0.08f), Push = -0.01f, Trend = 0.25f, Names = new[] { "The Codfather", "Frying Nemo", "Batter Days" }, Color = 0xc8a24a },
            new ShopKind { Id = "boarded", Label = "Boarded up", Blurb = "an empty unit", Seg = S8(-0.03f, -0.03f, -0.03f, -0.03f, -0.03f, -0.03f, -0.03f, -0.03f), Push = -0.02f, Trend = 0f, Names = new[] { "To let" }, Color = 0x6e6e6e },
        };
        public static ShopKind Kind(string id) => Kinds.Find(k => k.Id == id) ?? Kinds[Kinds.Count - 1];

        public static bool Active(GameState s) => s.street != null && s.street.Count > 0;

        public static string Stage(float g) => g < 0.2f ? "Down at heel" : g < 0.4f ? "Mixed" : g < 0.6f ? "Up and coming" : g < 0.8f ? "Trendy" : "Gentrified";

        /// Multiplies a segment's share of passers-by: the shops on the street, and who the street now attracts.
        public static float ShareMult(GameState s, int seg)
        {
            if (!Active(s)) return 1f;
            float add = 0;
            foreach (var sh in s.street) add += Kind(sh.kind).Seg[seg];
            float shift = s.gentrify - 0.35f;
            var sg = (Seg)seg;
            float tilt = sg == Seg.Students || sg == Seg.Locals || sg == Seg.SportsFans ? -0.35f * shift : 0.35f * shift;
            return Math.Max(0.3f, (1f + add) * (1f + tilt));
        }

        /// Rent follows the street up (never down below the lease).
        public static float RentMult(GameState s) => Active(s) ? 1f + 0.3f * Math.Max(0, s.gentrify - 0.35f) : 1f;

        /// A late-night levy pays for street wardens and lighting: people feel safer coming out.
        public static float FootMult(GameState s) => Active(s) && s.GetFlag("nb_levy") == 1 ? 1.04f : 1f;

        public static void Init(GameState s, Rng r)
        {
            s.street = new List<StreetShop>();
            var d = Content.District(s.district);
            s.gentrify = s.district == "financial" ? 0.55f : s.district == "harbour" ? 0.45f : s.district == "campus" ? 0.3f : 0.25f;
            for (int i = 0; i < Slots; i++)
            {
                var k = i == 3 ? Kind("boarded") : Pick(s, r);
                s.street.Add(new StreetShop { kind = k.Id, name = k.Names[r.Range(0, k.Names.Length)], opened = s.day });
            }
        }

        static ShopKind Pick(GameState s, Rng r)
        {
            var opts = new List<ShopKind>(); var w = new List<float>();
            foreach (var k in Kinds)
            {
                if (k.Id == "boarded" || s.street.Exists(x => x.kind == k.Id)) continue;
                opts.Add(k);
                w.Add((float)Math.Exp(-Math.Pow((k.Trend - s.gentrify) / 0.22f, 2)) + 0.05f);
            }
            return opts[Math.Max(0, r.WeightedIndex(w))];
        }

        /// Once a week (rent night): the street changes a little. Adds lines to the night's report.
        public static void Weekly(Game g, Rng r, List<string> moments)
        {
            var s = g.S;
            if (s.mode != 0 || s.day < StartsOnDay) return;
            if (!Active(s))
            {
                Init(s, r);
                moments.Add($"Your street: {Describe(s)}. Keep an eye on who moves in; the Promote tab has the details.");
                return;
            }
            if (s.DayOfWeek != 6) return;
            int stageBefore = StageIndex(s.gentrify);
            float push = 0; foreach (var sh in s.street) push += Kind(sh.kind).Push;
            s.gentrify = Math.Max(0f, Math.Min(1f, s.gentrify + 0.006f + 0.008f * s.reputation / 100f + push * 0.25f));

            // A unit changes hands now and then.
            if (r.Chance(0.3))
            {
                int boarded = s.street.FindIndex(x => x.kind == "boarded");
                if (boarded >= 0 && r.Chance(0.75))
                {
                    var k = Pick(s, r);
                    var sh = s.street[boarded];
                    sh.kind = k.Id; sh.name = k.Names[r.Range(0, k.Names.Length)]; sh.opened = s.day;
                    moments.Add($"New on your street: {sh.name}, a {k.Label.ToLowerInvariant()} ({k.Blurb}).");
                }
                else
                {
                    // The shop least suited to where the street is heading closes.
                    int worst = -1; float worstFit = -1;
                    for (int i = 0; i < s.street.Count; i++)
                    {
                        var k = Kind(s.street[i].kind);
                        if (k.Id == "boarded" || s.day - s.street[i].opened < 28) continue;
                        float misfit = Math.Abs(k.Trend - s.gentrify);
                        if (misfit > worstFit) { worstFit = misfit; worst = i; }
                    }
                    if (worst >= 0 && worstFit > 0.15f)
                    {
                        var sh = s.street[worst];
                        moments.Add(s.gentrify > Kind(sh.kind).Trend ? $"{sh.name} has closed: priced out as the street goes upmarket." : $"{sh.name} has closed. The street's struggling.");
                        sh.kind = "boarded"; sh.name = "To let"; sh.opened = s.day;
                    }
                }
            }

            int stage = StageIndex(s.gentrify);
            if (stage != stageBefore)
            {
                moments.Add(stage > stageBefore
                    ? $"The neighbourhood is now \"{Stage(s.gentrify)}\". New crowds are walking past, and the landlord has noticed: rent is up."
                    : $"The neighbourhood is slipping: now \"{Stage(s.gentrify)}\". Cheaper crowds, quieter streets.");
                if (stage >= 2 && s.GetFlag("nb_council") == 0) s.SetFlag("nb_council", 1); // the council consultation card can turn up
                if (stage >= 4 && s.GetFlag("nb_petition") == 0) s.SetFlag("nb_petition", 1);
            }
            if (s.GetFlag("nb_levy") == 1) { s.cash -= LevyPerWeek; s.SetFlag("nb_levy_paid", s.GetFlag("nb_levy_paid") + LevyPerWeek); moments.Add($"Late-night levy: £{LevyPerWeek} for the street wardens."); }
        }

        public const int LevyPerWeek = 40;

        static int StageIndex(float g) => g < 0.2f ? 0 : g < 0.4f ? 1 : g < 0.6f ? 2 : g < 0.8f ? 3 : 4;

        public static string Describe(GameState s)
        {
            var parts = new List<string>();
            foreach (var sh in s.street) parts.Add(sh.kind == "boarded" ? "an empty unit" : $"{sh.name} ({Kind(sh.kind).Label.ToLowerInvariant()})");
            return string.Join(", ", parts);
        }
    }
}
