using System.Collections.Generic;
using UnityEngine;
using static Orion.LetsOpenA.View.ModelKit;

namespace Orion.LetsOpenA.View
{
    /// The shared furniture library (series task E12b): models that suit any premises, built from an ItemDef
    /// (size, capacity, colours). Seating, tables, toilets, screens and speakers, lighting, plants and decor.
    /// A game's own models (the bar's counter, taps, pool table ...) stay in that game.
    /// Seat positions mirror the sim's seat slots.
    public static class FurnitureLibrary
    {
        /// Builds the model named by d.Model under t, or returns false if it isn't a library model.
        public static bool TryBuild(Transform t, ItemDef d)
        {
            switch (d.Model)
            {
                case "pubtable": PubTable(t, d); return true;
                case "longtable": LongTable(t, d); return true;
                case "stool": BarStool(t, d); return true;
                case "hightable": HighTable(t, d); return true;
                case "plastic": Plastic(t, d); return true;
                case "beanbag": Beanbag(t, d); return true;
                case "booth": Booth(t, d); return true;
                case "armchair": Couch(t, d, 0.86f, 1, false); return true;
                case "sofa": Couch(t, d, 1.9f, 3, true); return true;
                case "toilets": Toilets(t, d); return true;
                case "piano": Piano(t, d); return true;
                case "tv": Tv(t, d); return true;
                case "projector": Projector(t, d); return true;
                case "speaker": Speaker(t, d); return true;
                case "edison": Edison(t, d); return true;
                case "candles": Candles(t, d); return true;
                case "neon": Neon(t, d); return true;
                case "festoon": Festoon(t, d); return true;
                case "chandelier": Chandelier(t, d); return true;
                case "plant": Plant(t, d); return true;
                case "fern": Fern(t, d); return true;
                case "frames": Frames(t, d); return true;
                case "bookshelf": Bookshelf(t, d); return true;
                case "curtains": Curtains(t, d); return true;
                case "pipes": Pipes(t, d); return true;
                case "chalkboard": Chalkboard(t, d); return true;
                case "fishtank": FishTank(t, d); return true;
                case "fireplace": Fireplace(t, d); return true;
                case "rug": Rug(t, d); return true;
                case "dogbed": DogBed(t, d); return true;
                default: return false;
            }
        }

        // Local seat positions (rotation 0), mirroring Service.SeatPos.
        public static Vector3[] Seats(ItemDef d)
        {
            int w = d.W, h = d.H, n = Mathf.Max(1, d.Capacity);
            bool oneRow = d.Model == "sofa" || d.Model == "armchair" || d.Model == "beanbag" || d.Model == "stool";
            bool alongX = w >= h;
            var res = new Vector3[n];
            for (int slot = 0; slot < n; slot++)
            {
                float along, across;
                if (n == 1) { along = 0; across = 0; }
                else if (oneRow)
                {
                    along = (slot - (n - 1) / 2f) * (Mathf.Max(w, h) / (float)n);
                    across = 0;
                }
                else
                {
                    int perSide = (n + 1) / 2, side = slot % 2, k = slot / 2;
                    float len = Mathf.Max(w, h);
                    along = perSide == 1 ? 0 : (k - (perSide - 1) / 2f) * (len / perSide);
                    across = (side == 0 ? -1 : 1) * Mathf.Max(0.32f, Mathf.Min(w, h) / 2f - 0.12f);
                }
                res[slot] = alongX ? V(along, 0, across) : V(across, 0, along);
            }
            return res;
        }

        public static float SeatHeight(ItemDef def)
        {
            if (def == null) return 0.45f;
            switch (def.Model)
            {
                case "stool":
                case "hightable": return 0.75f;
                case "barrel": return 0.7f;
                case "beanbag": return 0.25f;
                default: return 0.45f; // pubtable, longtable, plastic, booth, armchair, sofa
            }
        }

        public static void NeonSeg(Transform t, float x, float y, float sx, float sy, Material m, float rotZ = 0f) =>
            BoxR(t, V(x, y, 0.015f), V(sx, sy, 0.02f), m, V(0, 0, rotZ));

        public static void PubTable(Transform t, ItemDef d)
        {
            var wood = M(d.Color);
            var dark = M(d.Color2);
            BevelBox(t, 0, 0.74f, 0, 1.0f, 0.06f, 0.86f, wood, 0.02f);
            Cyl(t, 0, 0.36f, 0, 0.1f, 0.7f, dark);
            Cyl(t, 0, 0.02f, 0, 0.5f, 0.04f, dark);
            foreach (var s in Seats(d)) Stool(t, s.x, s.z, 0.45f, 0.26f, wood, dark);
        }

        public static void LongTable(Transform t, ItemDef d)
        {
            var wood = M(d.Color);
            var bench = M(d.Color2);
            var seats = Seats(d);
            float acr = seats.Length > 1 ? Mathf.Abs(seats[0].z) : 0.38f;
            float len = d.W - 0.2f, legX = len / 2f - 0.3f;
            BevelBox(t, 0, 0.74f, 0, len, 0.06f, 0.42f, wood, 0.02f);
            Box(t, -legX, 0.355f, 0, 0.08f, 0.71f, 0.32f, wood);
            Box(t, legX, 0.355f, 0, 0.08f, 0.71f, 0.32f, wood);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, 0, 0.42f, s * acr, len, 0.06f, 0.22f, bench);
                Box(t, -legX, 0.195f, s * acr, 0.06f, 0.39f, 0.18f, bench);
                Box(t, legX, 0.195f, s * acr, 0.06f, 0.39f, 0.18f, bench);
            }
        }

        public static void BarStool(Transform t, ItemDef d)
        {
            Stool(t, 0, 0, 0.75f, 0.36f, M(d.Color2), M(d.Color), 0f, true);
            Cyl(t, 0, 0.77f, 0, 0.3f, 0.04f, M(Shade(d.Color2, 1.15f))); // puffy cushion top
        }

        public static void HighTable(Transform t, ItemDef d)
        {
            var frame = M(d.Color);
            var top = M(d.Color2);
            Cyl(t, 0, 1.03f, 0, 0.44f, 0.04f, top);
            Cyl(t, 0, 0.51f, 0, 0.06f, 1.0f, frame);
            Cyl(t, 0, 0.015f, 0, 0.34f, 0.03f, frame);
            foreach (var s in Seats(d)) Stool(t, s.x, s.z, 0.75f, 0.22f, frame, top, 0f, true);
        }

        public static void Plastic(Transform t, ItemDef d)
        {
            var white = M(d.Color);
            var acc = M(d.Color2);
            Cyl(t, 0, 0.7f, 0, 0.5f, 0.04f, white);
            Cyl(t, 0, 0.35f, 0, 0.05f, 0.7f, white);
            Rod(t, V(0, 0.72f, 0), V(0, 1.9f, 0), 0.025f, M(Metal));
            Cyl(t, 0, 1.86f, 0, 0.88f, 0.08f, acc);
            Sph(t, 0, 1.9f, 0, 0.06f, 0.06f, 0.06f, white);
            foreach (var s in Seats(d))
            {
                float sign = s.z >= 0 ? 1f : -1f;
                Box(t, s.x, 0.43f, s.z, 0.34f, 0.04f, 0.22f, white);
                Box(t, s.x, 0.64f, s.z + sign * 0.1f, 0.34f, 0.3f, 0.03f, white);
                Box(t, s.x - 0.15f, 0.21f, s.z, 0.03f, 0.42f, 0.2f, white);
                Box(t, s.x + 0.15f, 0.21f, s.z, 0.03f, 0.42f, 0.2f, white);
            }
        }

        public static void Beanbag(Transform t, ItemDef d)
        {
            var seats = Seats(d);
            for (int i = 0; i < seats.Length; i++)
            {
                var m = M(i % 2 == 0 ? d.Color : d.Color2);
                float x = seats[i].x;
                Sph(t, x, 0.15f, 0, 0.46f, 0.3f, 0.5f, m);
                Sph(t, x, 0.3f, 0.14f, 0.4f, 0.34f, 0.24f, m);
            }
        }

        public static void Booth(Transform t, ItemDef d)
        {
            var leather = M(d.Color);
            var wood = M(d.Color2);
            var seats = Seats(d);
            float acr = seats.Length > 1 ? Mathf.Abs(seats[0].z) : 0.88f;
            float wdt = d.W - 0.1f;
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, 0, 0.155f, s * (acr - 0.13f), wdt, 0.31f, 0.3f, wood);
                BevelBox(t, 0, 0.38f, s * (acr - 0.13f), wdt, 0.14f, 0.3f, leather, 0.04f);
                BevelBox(t, 0, 0.83f, s * (acr + 0.05f), wdt, 0.76f, 0.08f, leather, 0.03f);
                Box(t, 0, 1.23f, s * (acr + 0.05f), wdt + 0.04f, 0.05f, 0.12f, wood);
            }
            BevelBox(t, 0, 0.74f, 0, wdt - 0.4f, 0.06f, 0.7f, wood, 0.02f);
            Cyl(t, 0, 0.36f, 0, 0.12f, 0.7f, M(Black));
            Box(t, 0, 0.02f, 0, 0.6f, 0.04f, 0.4f, M(Black));
            Cyl(t, 0.35f, 0.79f, 0, 0.08f, 0.04f, M(Brass));
            Sph(t, 0.35f, 0.86f, 0, 0.12f, 0.1f, 0.12f, M(0xffe0a0));
        }

        public static void Couch(Transform t, ItemDef d, float wdt, int cushions, bool chester)
        {
            var fab = M(d.Color);
            var cushion = M(Shade(d.Color, 1.12f));
            var leg = M(d.Color2);
            float hw = wdt / 2f, aw = 0.16f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Cyl(t, sx * (hw - 0.08f), 0.04f, -0.3f, 0.07f, 0.08f, leg);
                Cyl(t, sx * (hw - 0.08f), 0.04f, 0.3f, 0.07f, 0.08f, leg);
            }
            Box(t, 0, 0.22f, 0, wdt, 0.28f, 0.8f, fab);
            float inner = wdt - 2 * aw, cw = inner / cushions;
            for (int i = 0; i < cushions; i++)
                Box(t, -inner / 2f + cw * (i + 0.5f), 0.405f, -0.06f, cw - 0.02f, 0.09f, 0.6f, cushion);
            Box(t, 0, 0.66f, 0.31f, wdt, 0.6f, 0.18f, fab);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float ax = sx * (hw - aw / 2f);
                Box(t, ax, 0.5f, -0.02f, aw, 0.28f, 0.76f, fab);
                CylR(t, V(ax, 0.64f, -0.02f), 0.2f, 0.76f, fab, V(90, 0, 0)); // rolled arm
            }
            if (chester)
            {
                CylR(t, V(0, 0.96f, 0.31f), 0.18f, wdt, fab, V(0, 0, 90));
                var btn = M(Shade(d.Color, 0.6f));
                for (int i = -1; i <= 1; i++) Sph(t, i * inner / 3f, 0.62f, 0.215f, 0.05f, 0.05f, 0.03f, btn);
                for (int s = -1; s <= 1; s += 2) Sph(t, s * inner / 6f, 0.8f, 0.215f, 0.05f, 0.05f, 0.03f, btn);
            }
        }

        public static void Toilets(Transform t, ItemDef d)
        {
            var wall = M(d.Color);
            var door = M(d.Color2);
            var trim = M(Shade(d.Color, 0.75f));
            float wdt = d.W - 0.1f, dep = d.H - 0.14f;
            Box(t, 0, 1.1f, 0.02f, wdt, 2.2f, dep, wall);
            Box(t, 0, 2.24f, 0.02f, wdt + 0.04f, 0.08f, dep + 0.04f, door);
            int n = Mathf.Clamp(d.Capacity, 1, 4);
            float span = wdt - 0.1f, cell = span / n, front = 0.02f - dep / 2f;
            for (int i = 0; i < n; i++)
            {
                float x = -span / 2f + cell * (i + 0.5f), dw = cell - 0.12f;
                Box(t, x, 0.95f, front - 0.015f, dw, 1.7f, 0.04f, door);
                Sph(t, x + dw / 2f - 0.07f, 0.95f, front - 0.045f, 0.05f, 0.05f, 0.05f, M(Chrome));
                Box(t, x, 1.6f, front - 0.04f, 0.1f, 0.06f, 0.01f, M(0x3ddc84)); // vacant indicator
            }
            for (int i = 1; i < n; i++) Box(t, -span / 2f + cell * i, 0.95f, front - 0.015f, 0.04f, 1.9f, 0.05f, trim);
            Box(t, 0, 1.98f, front - 0.02f, 0.5f, 0.22f, 0.03f, M(White));
            Part(t, PrimitiveType.Capsule, V(-0.09f, 1.98f, front - 0.04f), V(0.06f, 0.07f, 0.02f), M(0x2e86de));
            Part(t, PrimitiveType.Capsule, V(0.09f, 1.98f, front - 0.04f), V(0.08f, 0.07f, 0.02f), M(0xd62828));
        }

        public static void Piano(Transform t, ItemDef d)
        {
            var body = M(d.Color);
            float wdt = d.W - 0.5f;
            Box(t, 0, 0.66f, 0.17f, wdt, 1.26f, 0.46f, body);
            Box(t, 0, 1.31f, 0.15f, wdt + 0.06f, 0.04f, 0.52f, body);
            Box(t, 0, 0.72f, -0.2f, wdt - 0.08f, 0.1f, 0.3f, body);
            Box(t, 0, 0.785f, -0.22f, wdt - 0.18f, 0.03f, 0.18f, M(d.Color2));
            var blk = M(0x111111);
            float span = wdt - 0.28f;
            for (int i = 0; i < 9; i++)
                Box(t, -span / 2f + span * (i + 0.5f) / 9f, 0.81f, -0.18f, 0.035f, 0.025f, 0.1f, blk);
            for (int s = -1; s <= 1; s += 2) Cyl(t, s * (wdt / 2f - 0.1f), 0.34f, -0.2f, 0.06f, 0.68f, body);
            BoxR(t, V(0, 1.0f, -0.08f), V(0.36f, 0.24f, 0.02f), M(Cream), V(-10, 0, 0));
            Cyl(t, wdt / 2f - 0.15f, 1.4f, 0.2f, 0.06f, 0.14f, M(Brass));
            Sph(t, wdt / 2f - 0.15f, 1.5f, 0.2f, 0.05f, 0.08f, 0.05f, M(0xfff1c1));
            // Bench.
            var bench = M(Shade(d.Color, 1.3f));
            Box(t, 0, 0.45f, -0.37f, 0.8f, 0.06f, 0.24f, bench);
            Box(t, -0.34f, 0.21f, -0.37f, 0.05f, 0.42f, 0.2f, bench);
            Box(t, 0.34f, 0.21f, -0.37f, 0.05f, 0.42f, 0.2f, bench);
        }

        public static void Tv(Transform t, ItemDef d)
        {
            var frame = M(d.Color);
            Box(t, 0, 0.02f, 0.1f, 0.6f, 0.04f, 0.36f, frame);
            Box(t, 0, 0.7f, 0.12f, 0.08f, 1.36f, 0.06f, frame);
            Box(t, 0, 1.48f, 0.05f, 0.95f, 0.58f, 0.06f, frame);
            Box(t, 0, 1.48f, 0.012f, 0.87f, 0.5f, 0.02f, G(0x3cb043, 1.2f));          // the pitch
            Box(t, 0, 1.48f, 0.0f, 0.015f, 0.5f, 0.006f, G(White, 1.4f));
            Box(t, -0.3f, 1.68f, -0.002f, 0.2f, 0.06f, 0.006f, G(d.Color2, 1.8f));     // score bug
            Box(t, 0, 1.15f, 0.05f, 0.6f, 0.07f, 0.08f, M(0x222222));                  // soundbar
        }

        public static void Projector(Transform t, ItemDef d)
        {
            var white = M(d.Color);
            var black = M(Black);
            var metal = M(Metal);
            float px = d.W / 2f - 0.12f;
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(t, V(s * px, 0.04f, 0.2f), V(s * px, 2.25f, 0.2f), 0.05f, metal);
                Box(t, s * px, 0.02f, 0.2f, 0.07f, 0.04f, 0.5f, black);
            }
            float sw = px * 2f - 0.1f;
            CylR(t, V(0, 2.2f, 0.2f), 0.1f, sw + 0.08f, black, V(0, 0, 90));
            Box(t, 0, 1.55f, 0.22f, sw, 1.2f, 0.02f, white);
            Box(t, 0, 1.6f, 0.205f, sw - 0.14f, 0.92f, 0.01f, G(0x3cb043, 1.2f));
            Box(t, 0, 1.6f, 0.198f, 0.02f, 0.92f, 0.004f, G(White, 1.4f));
            Box(t, -sw / 2f + 0.3f, 1.98f, 0.197f, 0.3f, 0.08f, 0.004f, G(d.Color2, 1.8f));
            CylR(t, V(0, 0.95f, 0.22f), 0.05f, sw, black, V(0, 0, 90));
            // Projector on a little stand.
            Box(t, 0, 0.25f, -0.3f, 0.3f, 0.5f, 0.26f, M(DarkWood));
            Box(t, 0, 0.56f, -0.3f, 0.28f, 0.12f, 0.22f, M(0x333333));
            CylR(t, V(0, 0.56f, -0.18f), 0.08f, 0.04f, G(White, 2f), V(90, 0, 0));
        }

        public static void Speaker(Transform t, ItemDef d)
        {
            var black = M(Black);
            for (int k = 0; k < 3; k++)
            {
                float a = (90f + 120f * k) * Mathf.Deg2Rad;
                Rod(t, V(Mathf.Cos(a) * 0.32f, 0.015f, Mathf.Sin(a) * 0.32f), V(0, 0.6f, 0), 0.03f, black);
            }
            Rod(t, V(0, 0.5f, 0), V(0, 1.22f, 0), 0.045f, M(Metal));
            Box(t, 0, 1.55f, 0, 0.46f, 0.7f, 0.36f, M(d.Color));
            var face = V(90, 0, 0);
            CylR(t, V(0, 1.45f, -0.18f), 0.3f, 0.03f, M(d.Color2), face);
            CylR(t, V(0, 1.45f, -0.195f), 0.1f, 0.02f, M(0x222222), face);
            CylR(t, V(0, 1.76f, -0.185f), 0.12f, 0.02f, M(d.Color2), face);
            Box(t, 0, 1.91f, 0, 0.2f, 0.03f, 0.05f, black); // handle
        }

        public static void Edison(Transform t, ItemDef d)
        {
            var black = M(Black);
            var brass = M(Brass);
            var bulb = G(d.Color, 2f);
            Cyl(t, 0, 0.02f, 0, 0.4f, 0.04f, black);
            Rod(t, V(0, 0.04f, 0), V(0, 2.3f, 0), 0.05f, black);
            Rod(t, V(-0.42f, 2.3f, 0), V(0.42f, 2.3f, 0), 0.07f, M(0x5a3a22));
            float[] xs = { -0.36f, -0.16f, 0.16f, 0.36f };
            float[] ys = { 1.85f, 1.7f, 1.95f, 1.78f };
            for (int i = 0; i < 4; i++)
            {
                Rod(t, V(xs[i], 2.27f, 0), V(xs[i], ys[i] + 0.12f, 0), 0.012f, black);
                Cyl(t, xs[i], ys[i] + 0.09f, 0, 0.06f, 0.06f, brass);
                Sph(t, xs[i], ys[i], 0, 0.12f, 0.16f, 0.12f, bulb);
            }
        }

        public static void Candles(Transform t, ItemDef d)
        {
            var wood = M(DarkWood);
            Cyl(t, 0, 0.62f, 0, 0.55f, 0.04f, wood);
            Cyl(t, 0, 0.31f, 0, 0.07f, 0.6f, wood);
            Cyl(t, 0, 0.02f, 0, 0.36f, 0.04f, wood);
            Cyl(t, 0, 0.65f, 0, 0.36f, 0.02f, M(Brass));
            var wax = M(d.Color);
            var flame = G(d.Color2, 2.2f);
            float[,] c = { { -0.08f, -0.05f, 0.22f }, { 0.07f, -0.06f, 0.15f }, { 0f, 0.08f, 0.3f }, { 0.11f, 0.07f, 0.1f }, { -0.11f, 0.07f, 0.12f } };
            for (int i = 0; i < 5; i++)
            {
                float x = c[i, 0], z = c[i, 1], h = c[i, 2];
                Cyl(t, x, 0.66f + h / 2f, z, 0.07f, h, wax);
                Sph(t, x, 0.66f + h + 0.04f, z, 0.04f, 0.07f, 0.04f, flame);
            }
        }

        public static void Neon(Transform t, ItemDef d)
        {
            Box(t, 0, 0.02f, 0.05f, 0.5f, 0.04f, 0.3f, M(Black));
            Rod(t, V(0, 0.04f, 0.05f), V(0, 1.3f, 0.05f), 0.05f, M(Metal));
            Box(t, 0, 1.5f, 0.05f, 0.86f, 0.4f, 0.04f, M(0x1a1a1a));
            var m = G(d.Color, 2.2f);
            float lw = 0.15f, lh = 0.24f, s = 0.028f, y = 1.5f;
            // O
            float o = -0.3f;
            NeonSeg(t, o - lw / 2 + s / 2, y, s, lh, m); NeonSeg(t, o + lw / 2 - s / 2, y, s, lh, m);
            NeonSeg(t, o, y + lh / 2 - s / 2, lw, s, m); NeonSeg(t, o, y - lh / 2 + s / 2, lw, s, m);
            // P
            o = -0.1f;
            NeonSeg(t, o - lw / 2 + s / 2, y, s, lh, m); NeonSeg(t, o, y + lh / 2 - s / 2, lw, s, m);
            NeonSeg(t, o, y, lw, s, m); NeonSeg(t, o + lw / 2 - s / 2, y + lh / 4, s, lh / 2, m);
            // E
            o = 0.1f;
            NeonSeg(t, o - lw / 2 + s / 2, y, s, lh, m); NeonSeg(t, o, y + lh / 2 - s / 2, lw, s, m);
            NeonSeg(t, o - lw * 0.1f, y, lw * 0.8f, s, m); NeonSeg(t, o, y - lh / 2 + s / 2, lw, s, m);
            // N
            o = 0.3f;
            NeonSeg(t, o - lw / 2 + s / 2, y, s, lh, m); NeonSeg(t, o + lw / 2 - s / 2, y, s, lh, m);
            float dx = lw - s;
            NeonSeg(t, o, y, s, Mathf.Sqrt(dx * dx + lh * lh), m, Mathf.Atan2(dx, lh) * Mathf.Rad2Deg);
        }

        public static void Festoon(Transform t, ItemDef d)
        {
            var wood = M(DarkWood);
            var black = M(Black);
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(t, V(s * 0.42f, 0.02f, 0), V(s * 0.42f, 2.2f, 0), 0.045f, wood);
                Box(t, s * 0.42f, 0.02f, 0, 0.16f, 0.04f, 0.3f, wood);
                Sph(t, s * 0.42f, 2.22f, 0, 0.07f, 0.07f, 0.07f, M(Brass));
            }
            System.Func<float, float> sag = x => 1.92f + 0.24f * (x / 0.42f) * (x / 0.42f);
            for (int i = 0; i < 4; i++)
            {
                float x0 = -0.42f + 0.21f * i, x1 = x0 + 0.21f;
                Rod(t, V(x0, sag(x0), 0), V(x1, sag(x1), 0), 0.012f, black);
            }
            var bulb = G(d.Color, 2f);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.3f + 0.15f * i;
                Sph(t, x, sag(x) - 0.07f, 0, 0.09f, 0.11f, 0.09f, bulb);
            }
        }

        public static void Chandelier(Transform t, ItemDef d)
        {
            var brass = M(d.Color);
            // Arc-lamp style brass stand so it can sit anywhere on the floor.
            Cyl(t, 0.3f, 0.03f, 0.3f, 0.3f, 0.06f, brass);
            Rod(t, V(0.3f, 0.06f, 0.3f), V(0.3f, 2.45f, 0.3f), 0.05f, brass);
            Rod(t, V(0.3f, 2.45f, 0.3f), V(0, 2.45f, 0), 0.04f, brass);
            Sph(t, 0.3f, 2.48f, 0.3f, 0.07f, 0.07f, 0.07f, brass);
            Rod(t, V(0, 2.45f, 0), V(0, 2.08f, 0), 0.02f, brass);
            Sph(t, 0, 1.98f, 0, 0.16f, 0.24f, 0.16f, brass);
            Cyl(t, 0, 1.9f, 0, 0.62f, 0.03f, brass);
            var candle = M(Cream);
            var flame = G(d.Color2, 2f);
            for (int k = 0; k < 5; k++)
            {
                float a = (k * 72f + 18f) * Mathf.Deg2Rad;
                float x = Mathf.Cos(a) * 0.26f, z = Mathf.Sin(a) * 0.26f;
                Cyl(t, x, 1.96f, z, 0.04f, 0.1f, candle);
                Sph(t, x, 2.04f, z, 0.06f, 0.09f, 0.06f, flame);
            }
            var crystal = G(0xe6f4ff, 0.6f);
            for (int k = 0; k < 4; k++)
            {
                float a = (k * 90f + 45f) * Mathf.Deg2Rad;
                Sph(t, Mathf.Cos(a) * 0.18f, 1.82f, Mathf.Sin(a) * 0.18f, 0.05f, 0.08f, 0.05f, crystal);
            }
            Sph(t, 0, 1.8f, 0, 0.07f, 0.12f, 0.07f, crystal);
        }

        public static void Plant(Transform t, ItemDef d)
        {
            var pot = M(d.Color2);
            var leaf = M(d.Color);
            var leaf2 = M(Shade(d.Color, 1.25f));
            Cyl(t, 0, 0.21f, 0, 0.42f, 0.42f, pot);
            Cyl(t, 0, 0.43f, 0, 0.48f, 0.06f, pot);
            Cyl(t, 0, 0.45f, 0, 0.4f, 0.02f, M(0x3b2a1a));
            var top = V(0.03f, 1.25f, 0.02f);
            Rod(t, V(0, 0.44f, 0), top, 0.08f, M(0x7a5a3a));
            for (int i = 0; i < 7; i++)
            {
                float yaw = i * 360f / 7f, a = yaw * Mathf.Deg2Rad;
                var dir = V(Mathf.Sin(a), 0, Mathf.Cos(a));
                Part(t, PrimitiveType.Sphere, top + dir * 0.22f + V(0, -0.07f, 0), V(0.2f, 0.05f, 0.5f), i % 2 == 0 ? leaf : leaf2, V(25, yaw, 0));
            }
            Sph(t, top.x, top.y + 0.03f, top.z, 0.2f, 0.18f, 0.2f, leaf);
        }

        public static void Fern(Transform t, ItemDef d)
        {
            var wood = M(d.Color2);
            var leaf = M(d.Color);
            var leaf2 = M(Shade(d.Color, 1.2f));
            Cyl(t, 0, 0.8f, 0, 0.5f, 0.04f, wood);
            Cyl(t, 0, 0.3f, 0, 0.4f, 0.03f, wood);
            for (int k = 0; k < 3; k++)
            {
                float a = (90f + 120f * k) * Mathf.Deg2Rad;
                Rod(t, V(Mathf.Cos(a) * 0.24f, 0, Mathf.Sin(a) * 0.24f), V(Mathf.Cos(a) * 0.19f, 0.8f, Mathf.Sin(a) * 0.19f), 0.04f, wood);
            }
            Cyl(t, 0, 0.94f, 0, 0.32f, 0.24f, M(Cream));
            for (int i = 0; i < 7; i++)
            {
                float yaw = i * 360f / 7f + 10f, a = yaw * Mathf.Deg2Rad;
                var dir = V(Mathf.Sin(a), 0, Mathf.Cos(a));
                Part(t, PrimitiveType.Sphere, V(0, 1.03f, 0) + dir * 0.2f, V(0.14f, 0.05f, 0.5f), i % 2 == 0 ? leaf : leaf2, V(40, yaw, 0));
            }
            Sph(t, 0, 1.1f, 0, 0.3f, 0.16f, 0.3f, leaf);
        }

        public static void Frames(Transform t, ItemDef d)
        {
            var leg = M(0x3a2a1a);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, s * 0.33f, 0.85f, 0.09f, 0.05f, 1.7f, 0.05f, leg);
                Box(t, s * 0.33f, 0.02f, 0.09f, 0.07f, 0.04f, 0.5f, leg);
            }
            Box(t, 0, 0.5f, 0.09f, 0.62f, 0.04f, 0.03f, leg);
            Box(t, 0, 1.3f, 0.05f, 0.62f, 0.56f, 0.05f, M(d.Color));
            Box(t, 0, 1.3f, 0.02f, 0.5f, 0.44f, 0.02f, M(d.Color2));
            const float fz = 0.006f;
            switch (d.Id)
            {
                case "photos":
                    var sil = M(Shade(d.Color2, 0.6f));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Box(t, s * 0.1f, 1.24f, fz, 0.12f, 0.2f, 0.01f, sil);
                        Sph(t, s * 0.1f, 1.39f, fz, 0.08f, 0.08f, 0.01f, sil);
                    }
                    break;
                case "mirror":
                    BoxR(t, V(-0.1f, 1.34f, fz), V(0.04f, 0.3f, 0.005f), M(White), V(0, 0, 30));
                    BoxR(t, V(0.0f, 1.36f, fz), V(0.02f, 0.2f, 0.005f), M(White), V(0, 0, 30));
                    Box(t, 0, 1.15f, fz, 0.36f, 0.04f, 0.005f, M(Brass));
                    break;
                case "fish":
                    Part(t, PrimitiveType.Capsule, V(-0.03f, 1.3f, fz), V(0.12f, 0.17f, 0.04f), M(0x8fa36b), V(0, 0, 90));
                    BoxR(t, V(0.17f, 1.3f, fz), V(0.09f, 0.09f, 0.03f), M(0x8fa36b), V(0, 0, 45));
                    Sph(t, -0.15f, 1.32f, -0.012f, 0.025f, 0.025f, 0.01f, M(0x111111));
                    break;
                case "pennants":
                    for (int i = -1; i <= 1; i++)
                        BoxR(t, V(i * 0.14f, 1.3f, fz), V(0.1f, 0.1f, 0.005f), M(i == 0 ? White : 0xffd166), V(0, 0, 45));
                    Box(t, 0, 1.4f, fz, 0.44f, 0.015f, 0.005f, M(White));
                    break;
                case "gallery_prints":
                    Box(t, -0.1f, 1.36f, fz, 0.18f, 0.22f, 0.005f, M(0xe76f51));
                    Box(t, 0.08f, 1.24f, fz, 0.2f, 0.14f, 0.005f, M(0x2a9d8f));
                    Sph(t, 0.12f, 1.42f, fz, 0.12f, 0.12f, 0.005f, M(0xe9c46a));
                    break;
                case "records":
                    for (int s = -1; s <= 1; s += 2)
                    {
                        CylR(t, V(s * 0.12f, 1.3f, fz), 0.2f, 0.01f, M(0x111111), V(90, 0, 0));
                        CylR(t, V(s * 0.12f, 1.3f, fz - 0.007f), 0.07f, 0.006f, M(s < 0 ? 0xd62828u : 0x2e86deu), V(90, 0, 0));
                    }
                    break;
            }
        }

        public static void Bookshelf(Transform t, ItemDef d)
        {
            var wood = M(d.Color);
            Box(t, 0, 1.0f, 0.43f, 0.88f, 2.0f, 0.04f, wood);
            Box(t, -0.42f, 1.0f, 0.25f, 0.04f, 2.0f, 0.4f, wood);
            Box(t, 0.42f, 1.0f, 0.25f, 0.04f, 2.0f, 0.4f, wood);
            Box(t, 0, 1.98f, 0.25f, 0.92f, 0.04f, 0.42f, wood);
            Box(t, 0, 0.05f, 0.25f, 0.84f, 0.1f, 0.4f, wood);
            float[] shelves = { 0.6f, 1.1f, 1.55f };
            foreach (var y in shelves) Box(t, 0, y, 0.25f, 0.8f, 0.03f, 0.38f, wood);
            uint[] cols = { d.Color2, 0x2a4d69, 0xe9c46a, 0x386641, 0x6d597a };
            float[] bases = { 0.1f, 0.615f, 1.115f };
            float[] widths = { 0.24f, 0.28f, 0.2f };
            for (int r = 0; r < 3; r++)
            {
                float x = -0.38f;
                for (int b = 0; b < 3; b++)
                {
                    float w = widths[(b + r) % 3], h = 0.32f + ((b + r * 2) % 3) * 0.04f;
                    Box(t, x + w / 2f, bases[r] + h / 2f, 0.27f, w - 0.02f, h, 0.28f, M(cols[(b + r * 2) % cols.Length]));
                    x += w + 0.01f;
                }
            }
            Sph(t, 0.18f, 1.65f, 0.25f, 0.16f, 0.16f, 0.16f, M(0x9ec5d6)); // globe
            BoxR(t, V(-0.18f, 1.72f, 0.27f), V(0.06f, 0.3f, 0.24f), M(cols[1]), V(0, 0, 12)); // leaning book
        }

        public static void Curtains(Transform t, ItemDef d)
        {
            var fabric = M(d.Color);
            var fold = M(Shade(d.Color, 0.8f));
            var brass = M(d.Color2);
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(t, V(s * 0.44f, 0.04f, 0.1f), V(s * 0.44f, 2.35f, 0.1f), 0.04f, brass);
                Box(t, s * 0.44f, 0.02f, 0.1f, 0.08f, 0.04f, 0.4f, brass);
            }
            Rod(t, V(-0.46f, 2.32f, 0.05f), V(0.46f, 2.32f, 0.05f), 0.04f, brass);
            Box(t, 0, 2.22f, 0.02f, 0.86f, 0.18f, 0.06f, fabric);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 3; i++)
                {
                    float x = s * (0.38f - 0.11f * i);
                    Cyl(t, x, 1.08f, 0.05f - (i % 2) * 0.03f, 0.13f, 2.08f, i % 2 == 0 ? fabric : fold);
                }
                Sph(t, s * 0.3f, 0.95f, 0.0f, 0.1f, 0.1f, 0.1f, brass); // tie-back
            }
        }

        public static void Pipes(Transform t, ItemDef d)
        {
            var pipe = M(d.Color);
            var cop = M(d.Color2);
            const float z = 0.05f, pd = 0.09f;
            Box(t, 0, 0.03f, z, 0.8f, 0.06f, 0.5f, M(0x333333));
            Rod(t, V(-0.3f, 0.06f, z), V(-0.3f, 1.7f, z), pd, pipe);
            Rod(t, V(0.3f, 0.06f, z), V(0.3f, 1.2f, z), pd, pipe);
            Rod(t, V(-0.3f, 1.7f, z), V(0.1f, 1.7f, z), pd, pipe);
            Rod(t, V(0.1f, 1.7f, z), V(0.1f, 1.38f, z), pd, pipe);
            Rod(t, V(0.3f, 1.2f, z), V(-0.3f, 1.2f, z), pd, pipe);
            Sph(t, -0.3f, 1.7f, z, 0.13f, 0.13f, 0.13f, cop);
            Sph(t, 0.1f, 1.7f, z, 0.13f, 0.13f, 0.13f, cop);
            Sph(t, 0.3f, 1.2f, z, 0.13f, 0.13f, 0.13f, cop);
            Sph(t, -0.3f, 1.2f, z, 0.13f, 0.13f, 0.13f, cop);
            CylR(t, V(0.1f, 1.38f, z), 0.16f, 0.06f, cop, Vector3.zero);                 // pipe end flange
            Rod(t, V(-0.3f, 0.6f, z), V(0.3f, 0.6f, z), 0.06f, cop);
            Rod(t, V(0, 1.2f, z), V(0, 1.2f, -0.07f), 0.03f, M(Metal));
            CylR(t, V(0, 1.2f, -0.08f), 0.2f, 0.03f, M(0xc0392b), V(90, 0, 0));         // valve wheel
            CylR(t, V(0.3f, 0.9f, -0.0f), 0.17f, 0.04f, cop, V(90, 0, 0));
            CylR(t, V(0.3f, 0.9f, -0.015f), 0.14f, 0.02f, M(White), V(90, 0, 0));       // gauge face
            Box(t, 0.3f, 0.92f, -0.03f, 0.012f, 0.05f, 0.005f, M(0xd62828));
        }

        public static void Chalkboard(Transform t, ItemDef d)
        {
            var wood = M(MidWood);
            var board = M(d.Color);
            var chalk = M(d.Color2);
            var f = Group(t, V(0, 0.5f, -0.1f), V(14, 0, 0));
            Box(f, 0, 0, 0, 0.62f, 0.98f, 0.04f, wood);
            Box(f, 0, 0.02f, -0.022f, 0.52f, 0.8f, 0.01f, board);
            Box(f, 0, 0.3f, -0.03f, 0.34f, 0.04f, 0.005f, chalk);
            Box(f, -0.02f, 0.16f, -0.03f, 0.4f, 0.02f, 0.005f, chalk);
            Box(f, -0.06f, 0.08f, -0.03f, 0.32f, 0.02f, 0.005f, chalk);
            Box(f, 0.0f, 0.0f, -0.03f, 0.36f, 0.02f, 0.005f, chalk);
            Box(f, -0.12f, -0.22f, -0.03f, 0.08f, 0.12f, 0.005f, M(0xffd166));
            Box(f, -0.12f, -0.145f, -0.03f, 0.08f, 0.03f, 0.005f, chalk);
            Sph(f, 0.12f, -0.22f, -0.03f, 0.08f, 0.08f, 0.005f, M(0xff6fb5));
            var b = Group(t, V(0, 0.5f, 0.1f), V(-14, 0, 0));
            Box(b, 0, 0, 0, 0.62f, 0.98f, 0.04f, wood);
            Box(b, 0, 0.02f, 0.022f, 0.52f, 0.8f, 0.01f, board);
        }

        public static void FishTank(Transform t, ItemDef d)
        {
            var frame = M(0x1a1a1a);
            float wdt = d.W - 0.2f, dep = d.H - 0.4f, fz = -dep / 2f - 0.008f;
            Box(t, 0, 0.35f, 0, wdt, 0.7f, dep + 0.1f, M(d.Color2));
            Box(t, 0, 1.1f, 0, wdt - 0.1f, 0.78f, dep, G(d.Color, 0.9f));
            Box(t, 0, 1.52f, 0, wdt - 0.02f, 0.06f, dep + 0.08f, frame);
            Box(t, 0, 0.72f, 0, wdt - 0.02f, 0.04f, dep + 0.08f, frame);
            for (int s = -1; s <= 1; s += 2)
                Box(t, s * (wdt / 2f - 0.065f), 1.1f, -dep / 2f + 0.01f, 0.04f, 0.78f, 0.04f, frame);
            Box(t, 0, 0.8f, fz + 0.003f, wdt - 0.1f, 0.12f, 0.01f, M(0xd9c9a3));
            var weed = M(0x2d6a4f);
            Box(t, -0.6f, 0.98f, fz, 0.06f, 0.36f, 0.01f, weed);
            Box(t, -0.5f, 0.92f, fz, 0.05f, 0.24f, 0.01f, weed);
            Box(t, 0.62f, 0.96f, fz, 0.06f, 0.32f, 0.01f, weed);
            float[,] fish = { { -0.2f, 1.2f }, { 0.25f, 1.05f }, { 0.42f, 1.3f } };
            uint[] fc = { 0xff8c42, 0xffd166, 0xff4d6d };
            for (int i = 0; i < 3; i++)
            {
                var m = G(fc[i], 1.2f);
                Sph(t, fish[i, 0], fish[i, 1], fz - 0.002f, 0.14f, 0.08f, 0.01f, m);
                BoxR(t, V(fish[i, 0] + 0.08f, fish[i, 1], fz - 0.002f), V(0.06f, 0.06f, 0.01f), m, V(0, 0, 45));
            }
            Sph(t, 0.05f, 1.36f, fz, 0.04f, 0.04f, 0.01f, G(White, 1.2f));
            Sph(t, 0.08f, 1.26f, fz, 0.03f, 0.03f, 0.01f, G(White, 1.2f));
        }

        public static void Fireplace(Transform t, ItemDef d)
        {
            var brick = M(d.Color);
            var wood = M(DarkWood);
            float wdt = d.W - 0.2f;
            Box(t, 0, 0.58f, 0.2f, wdt, 1.16f, 0.45f, brick);
            Box(t, 0, 0.42f, -0.04f, 0.9f, 0.7f, 0.04f, M(0x151010));
            Box(t, 0, 1.2f, 0.13f, wdt + 0.1f, 0.08f, 0.55f, wood);
            Box(t, 0, 1.85f, 0.25f, wdt * 0.6f, 1.2f, 0.34f, brick);
            Box(t, 0, 0.03f, -0.3f, wdt - 0.2f, 0.06f, 0.36f, M(Metal));
            var log = M(0x5a3a22);
            CylR(t, V(0, 0.12f, -0.12f), 0.1f, 0.6f, log, V(0, 15, 90));
            CylR(t, V(0, 0.13f, -0.13f), 0.1f, 0.6f, log, V(0, -15, 90));
            Sph(t, -0.14f, 0.3f, -0.12f, 0.18f, 0.32f, 0.12f, G(d.Color2, 2.2f));
            Sph(t, 0.13f, 0.28f, -0.12f, 0.16f, 0.28f, 0.12f, G(d.Color2, 2.2f));
            Sph(t, 0, 0.36f, -0.14f, 0.12f, 0.3f, 0.1f, G(0xffd166, 2.4f));
            // Mantel bits: clock and two vases.
            Box(t, 0, 1.35f, 0.0f, 0.2f, 0.22f, 0.1f, wood);
            CylR(t, V(0, 1.37f, -0.055f), 0.14f, 0.01f, M(Cream), V(90, 0, 0));
            for (int s = -1; s <= 1; s += 2) Cyl(t, s * (wdt / 2f - 0.15f), 1.32f, 0.05f, 0.08f, 0.16f, M(Brass));
        }

        public static void Rug(Transform t, ItemDef d)
        {
            float w = d.W - 0.1f, h = d.H - 0.1f;
            Box(t, 0, 0.01f, 0, w, 0.02f, h, M(d.Color2));
            Box(t, 0, 0.013f, 0, w - 0.2f, 0.026f, h - 0.2f, M(d.Color));
            BoxR(t, V(0, 0.016f, 0), V(0.6f, 0.032f, 0.6f), M(d.Color2), V(0, 45, 0));
            BoxR(t, V(0, 0.019f, 0), V(0.32f, 0.038f, 0.32f), M(Shade(d.Color, 0.7f)), V(0, 45, 0));
        }

        public static void DogBed(Transform t, ItemDef d)
        {
            var bed = M(d.Color);
            var dog = M(d.Color2);
            var ear = M(Shade(d.Color2, 0.6f));
            Box(t, 0, 0.04f, 0, 0.8f, 0.08f, 0.76f, bed);
            Box(t, 0, 0.1f, -0.02f, 0.6f, 0.06f, 0.5f, M(Cream));
            Part(t, PrimitiveType.Capsule, V(0, 0.12f, 0.28f), V(0.18f, 0.38f, 0.18f), bed, V(0, 0, 90));
            Part(t, PrimitiveType.Capsule, V(-0.32f, 0.12f, 0.0f), V(0.16f, 0.3f, 0.16f), bed, V(90, 0, 0));
            Part(t, PrimitiveType.Capsule, V(0.32f, 0.12f, 0.0f), V(0.16f, 0.3f, 0.16f), bed, V(90, 0, 0));
            // Biscuit, curled up asleep.
            Sph(t, 0.03f, 0.22f, 0.0f, 0.42f, 0.22f, 0.3f, dog);
            Sph(t, -0.18f, 0.25f, -0.1f, 0.18f, 0.16f, 0.18f, dog);
            Sph(t, -0.27f, 0.23f, -0.15f, 0.1f, 0.08f, 0.1f, M(Shade(d.Color2, 1.15f)));
            Sph(t, -0.31f, 0.24f, -0.18f, 0.035f, 0.035f, 0.035f, M(0x111111));
            Part(t, PrimitiveType.Sphere, V(-0.13f, 0.31f, -0.04f), V(0.06f, 0.03f, 0.1f), ear, V(0, 30, 20));
            Part(t, PrimitiveType.Sphere, V(-0.23f, 0.31f, -0.02f), V(0.06f, 0.03f, 0.1f), ear, V(0, -20, -20));
            Part(t, PrimitiveType.Capsule, V(0.24f, 0.2f, -0.1f), V(0.05f, 0.09f, 0.05f), dog, V(70, -30, 0));
        }
    }
}
