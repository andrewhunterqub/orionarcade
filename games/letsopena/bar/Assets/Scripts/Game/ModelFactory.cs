using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Orion.LetsOpenA.View;
using static Orion.LetsOpenA.View.ModelKit;
using static Orion.LetsOpenA.View.FurnitureLibrary;
using Orion.LetsOpenA;

namespace Loab.Game
{
    // Builds every bar prop at runtime out of Unity primitives with flat-coloured materials.
    // Conventions: 1 cell = 1 unit, model centred on the root origin, y = 0 is the floor,
    // front faces local -z. Seating parts line up with Service.SeatPos.
    public static class ModelFactory
    {

        // =====================================================================================
        //  Public API
        // =====================================================================================


        public static GameObject Build(ItemDef def)
        {
            var root = new GameObject(def != null ? def.Id : "item");
            if (def == null) return root;
            var t = root.transform;
            switch (def.Model)
            {
                case "bar": BuildBar(t, def); break;
                case "barrel": Barrel(t, def); break;
                case "darts": Darts(t, def); break;
                case "pool": Pool(t, def); break;
                case "foosball": Foosball(t, def); break;
                case "boardgames": BoardGames(t, def); break;
                case "arcade": Arcade(t, def); break;
                case "pinball": Pinball(t, def); break;
                case "stage": Stage(t, def); break;
                case "jukebox": Jukebox(t, def); break;
                case "discoball": DiscoBall(t, def); break;
                case "flamingo": Flamingo(t, def); break;
                case "tapwall": TapWall(t, def); break;
                case "kegs": Kegs(t, def); break;
                case "winerack": WineRack(t, def); break;
                case "still": CopperStill(t, def); break;
                case "trophies": TrophyCabinet(t, def); break;
                case "photobooth": PhotoBooth(t, def); break;
                default:
                    // Shared furniture (series task E12b) lives in the engine's library.
                    if (!FurnitureLibrary.TryBuild(t, def))
                        Box(t, 0, 0.4f, 0, Mathf.Max(0.1f, def.W - 0.1f), 0.8f, Mathf.Max(0.1f, def.H - 0.1f), M(def.Color));
                    break;
            }

            if (MergeMeshes) Merge(root);
            // One pick collider on the root covering the footprint.
            float top = 0.05f;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
                top = Mathf.Max(top, r.bounds.max.y - t.position.y);
            var bc = root.AddComponent<BoxCollider>();
            bc.size = V(Mathf.Max(0.1f, def.W), top, Mathf.Max(0.1f, def.H));
            bc.center = V(0, top * 0.5f, 0);
            return root;
        }

        // =====================================================================================
        //  Bar counter (3x2)
        // =====================================================================================

        static void BuildBar(Transform t, ItemDef d)
        {
            bool neon = d.Id == "bar_neon", deco = d.Id == "bar_deco";
            var body = M(d.Color);
            var panel = M(Shade(d.Color, 0.78f));
            var topM = M(neon ? 0x15151cu : deco ? 0x111111u : d.Color2);
            var accent = neon ? G(d.Color2, 2.2f) : M(d.Color2);
            var chrome = M(Chrome);

            // Front counter: z -0.95..-0.15, top at ~1.06.
            BevelBox(t, 0, 0.5f, -0.56f, 2.86f, 1.0f, 0.72f, body, 0.03f);
            BevelBox(t, 0, 1.03f, -0.55f, 2.92f, 0.06f, 0.8f, topM, 0.02f);
            for (int i = -1; i <= 1; i++) Box(t, i * 0.95f, 0.48f, -0.925f, 0.8f, 0.58f, 0.02f, panel);
            Box(t, 0, 0.88f, -0.93f, 2.86f, 0.06f, 0.03f, accent);
            if (neon)
            {
                Box(t, 0, 0.06f, -0.93f, 2.86f, 0.04f, 0.03f, accent);       // underglow
                Box(t, 0, 1.0f, -0.955f, 2.92f, 0.025f, 0.02f, accent);      // top edge tube
            }
            if (deco)
            {
                var brass = M(Brass);
                Rod(t, V(-1.38f, 0.18f, -0.96f), V(1.38f, 0.18f, -0.96f), 0.045f, brass); // foot rail
                Box(t, -1.1f, 0.1f, -0.94f, 0.04f, 0.16f, 0.04f, brass);
                Box(t, 1.1f, 0.1f, -0.94f, 0.04f, 0.16f, 0.04f, brass);
                Box(t, 0, 1.0f, -0.955f, 2.92f, 0.03f, 0.02f, brass);              // brass top edge
            }

            // Beer taps: two T-bar fonts with coloured handles.
            uint[] handles = { 0xd62828, 0xffd166, 0x1a1a1a, 0x2e86de, 0xf2f2f2, 0x6ab04c };
            for (int f = 0; f < 2; f++)
            {
                float x = f == 0 ? -0.85f : 0.05f;
                Cyl(t, x, 1.21f, -0.32f, 0.07f, 0.3f, chrome);
                Box(t, x, 1.33f, -0.32f, 0.38f, 0.06f, 0.06f, chrome);
                for (int h = -1; h <= 1; h++)
                    Box(t, x + h * 0.13f, 1.43f, -0.34f, 0.035f, 0.15f, 0.035f, M(handles[f * 3 + h + 1]));
            }
            // Till.
            Box(t, 0.95f, 1.14f, -0.38f, 0.32f, 0.16f, 0.26f, M(0x2a2a2a));
            BoxR(t, V(0.95f, 1.29f, -0.33f), V(0.26f, 0.15f, 0.03f), M(0x7ad0e0), V(20, 0, 0));

            // Back bar along the rear edge (z ~0.71..0.95); bartender strip in between left empty.
            Box(t, 0, 0.45f, 0.83f, 2.86f, 0.9f, 0.24f, body);
            Box(t, 0, 1.5f, 0.93f, 2.86f, 1.2f, 0.04f, M(deco ? 0xb8ccd6u : Shade(d.Color, 0.7f)));
            Box(t, 0, 1.35f, 0.85f, 2.86f, 0.04f, 0.2f, topM);
            Box(t, 0, 1.8f, 0.85f, 2.86f, 0.04f, 0.2f, topM);
            Box(t, 0, 2.13f, 0.85f, 2.92f, 0.06f, 0.24f, deco ? M(Brass) : body);
            if (neon) Box(t, 0, 1.33f, 0.745f, 2.8f, 0.025f, 0.025f, accent);

            // Bottles.
            uint[] bottleCols = { 0x2e7d32, 0x8b4513, 0xd4a64a, 0x9ec5d6, 0xc0392b, 0x6c3483, 0xf2f2f2 };
            float[] xs = { -1.2f, -0.7f, -0.15f, 0.45f, 1.1f };
            for (int row = 0; row < 2; row++)
            {
                float baseY = row == 0 ? 0.9f : 1.37f;
                for (int i = 0; i < xs.Length; i++)
                {
                    float h = 0.24f + ((i + row) % 3) * 0.04f;
                    Cyl(t, xs[i] + row * 0.15f, baseY + h * 0.5f, 0.84f, 0.08f, h, M(bottleCols[(i + row * 3) % bottleCols.Length]));
                }
            }
        }

        // =====================================================================================
        //  Seating
        // =====================================================================================





        static void Barrel(Transform t, ItemDef d)
        {
            var wood = M(d.Color);
            var hoop = M(d.Color2);
            Cyl(t, 0, 0.45f, 0, 0.48f, 0.9f, wood);
            Cyl(t, 0, 0.45f, 0, 0.53f, 0.5f, wood);
            Cyl(t, 0, 0.2f, 0, 0.545f, 0.04f, hoop);
            Cyl(t, 0, 0.7f, 0, 0.545f, 0.04f, hoop);
            Cyl(t, 0, 0.905f, 0, 0.46f, 0.02f, M(Shade(d.Color, 1.3f)));
            foreach (var s in Seats(d)) Stool(t, s.x, s.z, 0.7f, 0.22f, wood, hoop);
        }





        // =====================================================================================
        //  Toilets
        // =====================================================================================


        // =====================================================================================
        //  Games
        // =====================================================================================

        static void Darts(Transform t, ItemDef d)
        {
            var wood = M(0x5a3a22);
            Box(t, 0, 0.03f, 0.15f, 0.6f, 0.06f, 0.5f, wood);
            Box(t, 0, 0.85f, 0.3f, 0.1f, 1.6f, 0.08f, wood);
            Box(t, 0, 1.6f, 0.24f, 0.72f, 0.72f, 0.06f, wood);
            var face = V(90, 0, 0);
            CylR(t, V(0, 1.6f, 0.19f), 0.54f, 0.03f, M(d.Color), face);
            CylR(t, V(0, 1.6f, 0.17f), 0.42f, 0.02f, M(0xe8dcc0), face);
            CylR(t, V(0, 1.6f, 0.155f), 0.3f, 0.02f, M(d.Color2), face);
            CylR(t, V(0, 1.6f, 0.14f), 0.17f, 0.02f, M(0x2a7a3a), face);
            CylR(t, V(0, 1.6f, 0.125f), 0.06f, 0.02f, M(d.Color2), face);
            Rod(t, V(0.07f, 1.66f, 0.13f), V(0.07f, 1.66f, -0.02f), 0.015f, M(0xffd166));
            Rod(t, V(-0.1f, 1.52f, 0.13f), V(-0.1f, 1.52f, -0.02f), 0.015f, M(0x2e86de));
            Box(t, 0, 1.06f, 0.22f, 0.4f, 0.24f, 0.03f, M(0x222222));
            Box(t, 0, 1.06f, 0.2f, 0.3f, 0.02f, 0.01f, M(White));
            Box(t, 0, 0.005f, -0.4f, 0.6f, 0.01f, 0.04f, M(White)); // oche
        }

        static void Pool(Transform t, ItemDef d)
        {
            var cloth = M(d.Color);
            var wood = M(d.Color2);
            var black = M(0x111111);
            Box(t, 0, 0.66f, 0, 1.85f, 0.2f, 0.88f, wood);
            Box(t, 0, 0.77f, 0, 1.7f, 0.04f, 0.74f, cloth);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, 0, 0.79f, s * 0.41f, 1.85f, 0.06f, 0.08f, wood);
                Box(t, s * 0.885f, 0.79f, 0, 0.08f, 0.06f, 0.88f, wood);
                Box(t, s * 0.78f, 0.28f, -0.32f, 0.12f, 0.56f, 0.12f, wood);
                Box(t, s * 0.78f, 0.28f, 0.32f, 0.12f, 0.56f, 0.12f, wood);
            }
            for (int i = -1; i <= 1; i++)
                for (int s = -1; s <= 1; s += 2)
                    Cyl(t, i * 0.83f, 0.8f, s * 0.36f, 0.08f, 0.025f, black);
            Sph(t, -0.45f, 0.82f, 0.02f, 0.07f, 0.07f, 0.07f, M(White));
            Sph(t, 0.4f, 0.82f, 0, 0.07f, 0.07f, 0.07f, M(0xd62828));
            Sph(t, 0.47f, 0.82f, 0.05f, 0.07f, 0.07f, 0.07f, M(0xffd166));
            Sph(t, 0.47f, 0.82f, -0.05f, 0.07f, 0.07f, 0.07f, black);
            Rod(t, V(-0.75f, 0.83f, 0.22f), V(0.25f, 0.83f, 0.12f), 0.025f, M(0xd9b382));
        }

        static void Foosball(Transform t, ItemDef d)
        {
            var body = M(0x333333);
            var line = M(d.Color2);
            Box(t, 0, 0.78f, 0, 1.4f, 0.24f, 0.72f, body);
            Box(t, 0, 0.9f, 0, 1.3f, 0.02f, 0.62f, M(d.Color));
            Box(t, 0, 0.912f, 0, 0.02f, 0.006f, 0.62f, line);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Box(t, sx * 0.6f, 0.33f, -0.28f, 0.1f, 0.66f, 0.1f, body);
                Box(t, sx * 0.6f, 0.33f, 0.28f, 0.1f, 0.66f, 0.1f, body);
            }
            var rod = M(Chrome);
            var handle = M(Black);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.45f + 0.3f * i;
                var team = M(i % 2 == 0 ? 0xd62828u : 0x2e86deu);
                Rod(t, V(x, 0.98f, -0.47f), V(x, 0.98f, 0.47f), 0.025f, rod);
                float hz = i % 2 == 0 ? -0.43f : 0.43f;
                CylR(t, V(x, 0.98f, hz), 0.05f, 0.08f, handle, V(90, 0, 0));
                Box(t, x, 0.94f, -0.15f, 0.04f, 0.1f, 0.05f, team);
                Box(t, x, 0.94f, 0.15f, 0.04f, 0.1f, 0.05f, team);
            }
        }

        static void BoardGames(Transform t, ItemDef d)
        {
            var wood = M(d.Color);
            Box(t, 0, 0.8f, 0.42f, 0.84f, 1.6f, 0.04f, wood);
            Box(t, -0.41f, 0.8f, 0.24f, 0.04f, 1.6f, 0.4f, wood);
            Box(t, 0.41f, 0.8f, 0.24f, 0.04f, 1.6f, 0.4f, wood);
            Box(t, 0, 1.58f, 0.24f, 0.86f, 0.04f, 0.42f, wood);
            Box(t, 0, 0.05f, 0.24f, 0.78f, 0.1f, 0.38f, wood);
            Box(t, 0, 0.58f, 0.24f, 0.78f, 0.03f, 0.36f, wood);
            Box(t, 0, 1.08f, 0.24f, 0.78f, 0.03f, 0.36f, wood);
            uint[] cols = { d.Color2, 0xd62828, 0x2e86de, 0x6ab04c, 0x9b5de5, 0xf2f2f2 };
            // Stacks of flat game boxes.
            float[] ys = { 0.1f, 0.595f, 1.095f };
            for (int s = 0; s < 3; s++)
            {
                float y = ys[s];
                Box(t, -0.17f, y + 0.05f, 0.24f, 0.36f, 0.1f, 0.3f, M(cols[(s * 2) % cols.Length]));
                Box(t, -0.17f, y + 0.14f, 0.24f, 0.32f, 0.08f, 0.28f, M(cols[(s * 2 + 1) % cols.Length]));
                Box(t, 0.2f, y + 0.18f, 0.24f, 0.3f, 0.36f, 0.08f, M(cols[(s * 2 + 3) % cols.Length])); // standing box
            }
            Box(t, -0.15f, 1.66f, 0.2f, 0.1f, 0.1f, 0.1f, M(White)); // a big die on top
            Sph(t, 0.15f, 1.65f, 0.22f, 0.12f, 0.1f, 0.12f, M(d.Color2));
        }

        static void Arcade(Transform t, ItemDef d)
        {
            var body = M(d.Color);
            var acc = M(d.Color2);
            Box(t, 0, 0.5f, 0.05f, 0.62f, 1.0f, 0.6f, body);
            Box(t, 0, 1.03f, -0.12f, 0.62f, 0.08f, 0.36f, M(Shade(d.Color, 1.6f)));
            Cyl(t, -0.12f, 1.11f, -0.2f, 0.025f, 0.1f, M(Black));
            Sph(t, -0.12f, 1.17f, -0.2f, 0.065f, 0.065f, 0.065f, M(0xd62828));
            Cyl(t, 0.06f, 1.075f, -0.2f, 0.05f, 0.02f, acc);
            Cyl(t, 0.16f, 1.075f, -0.18f, 0.05f, 0.02f, M(0xff3fa4));
            Box(t, 0, 1.42f, 0.15f, 0.62f, 0.78f, 0.4f, body);
            Box(t, 0, 1.4f, -0.055f, 0.5f, 0.42f, 0.02f, G(0x2541b2, 1.1f));
            Box(t, 0.06f, 1.43f, -0.068f, 0.08f, 0.08f, 0.006f, G(0xffd166, 1.8f));
            Box(t, -0.1f, 1.3f, -0.068f, 0.06f, 0.04f, 0.006f, G(0xff3fa4, 1.8f));
            Box(t, 0, 1.92f, 0.1f, 0.64f, 0.22f, 0.5f, body);
            Box(t, 0, 1.92f, -0.155f, 0.56f, 0.15f, 0.02f, G(d.Color2, 1.8f));
            for (int s = -1; s <= 1; s += 2)
                BoxR(t, V(s * 0.315f, 0.95f, 0.05f), V(0.01f, 1.2f, 0.08f), acc, V(25, 0, 0));
        }

        static void Pinball(Transform t, ItemDef d)
        {
            var body = M(d.Color);
            var chrome = M(Chrome);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Box(t, sx * 0.2f, 0.41f, -0.34f, 0.05f, 0.82f, 0.05f, chrome);
                Box(t, sx * 0.2f, 0.43f, 0.34f, 0.05f, 0.86f, 0.05f, chrome);
            }
            BoxR(t, V(0, 0.93f, -0.02f), V(0.5f, 0.2f, 0.84f), body, V(-5, 0, 0));
            BoxR(t, V(0, 1.035f, -0.02f), V(0.44f, 0.01f, 0.78f), G(d.Color2, 0.7f), V(-5, 0, 0));
            Cyl(t, -0.1f, 1.06f, 0.12f, 0.08f, 0.03f, G(0xff3fa4, 1.8f));
            Cyl(t, 0.1f, 1.065f, 0.16f, 0.08f, 0.03f, G(0x4cc9f0, 1.8f));
            Cyl(t, 0, 1.05f, 0.0f, 0.08f, 0.03f, G(0xd62828, 1.8f));
            Box(t, 0, 1.36f, 0.36f, 0.52f, 0.64f, 0.14f, body);
            Box(t, 0, 1.38f, 0.285f, 0.44f, 0.46f, 0.02f, G(d.Color2, 1.5f));
            BoxR(t, V(0, 1.4f, 0.272f), V(0.18f, 0.18f, 0.006f), G(0xff3fa4, 2f), V(0, 0, 45));
            Box(t, 0, 0.88f, -0.445f, 0.14f, 0.08f, 0.01f, chrome);
        }

        // =====================================================================================
        //  Stage & music
        // =====================================================================================

        static void Stage(Transform t, ItemDef d)
        {
            float wdt = d.W - 0.1f, dep = d.H - 0.1f;
            var black = M(Black);
            var metal = M(Metal);
            Box(t, 0, 0.165f, 0, wdt, 0.33f, dep, M(d.Color));
            Box(t, 0, 0.34f, 0, wdt, 0.02f, dep, M(d.Color2));
            Box(t, 0, 0.3f, -dep / 2f - 0.005f, wdt, 0.04f, 0.01f, M(Brass));
            // Mic stand.
            Cyl(t, 0, 0.365f, -0.45f, 0.22f, 0.03f, black);
            Rod(t, V(0, 0.38f, -0.45f), V(0, 1.45f, -0.45f), 0.025f, metal);
            Rod(t, V(0, 1.45f, -0.45f), V(0, 1.52f, -0.6f), 0.02f, metal);
            Sph(t, 0, 1.54f, -0.63f, 0.07f, 0.07f, 0.1f, M(0x333333));
            // Comedian's stool and a monitor wedge.
            Stool(t, 0.55f, -0.15f, 0.72f, 0.3f, M(0xa33a2a), black, 0.35f, true);
            BoxR(t, V(-0.7f, 0.46f, -0.7f), V(0.42f, 0.2f, 0.26f), black, V(20, 0, 0));
            // Lighting truss.
            float px = wdt / 2f - 0.1f, pz = dep / 2f - 0.1f;
            Rod(t, V(-px, 0.35f, pz), V(-px, 2.4f, pz), 0.07f, black);
            Rod(t, V(px, 0.35f, pz), V(px, 2.4f, pz), 0.07f, black);
            Rod(t, V(-px - 0.04f, 2.4f, pz), V(px + 0.04f, 2.4f, pz), 0.08f, black);
            float[] spots = { -0.8f, 0f, 0.8f };
            uint[] lens = { 0xfff1c1, 0xff6fb5, 0x4cc9f0 };
            for (int i = 0; i < spots.Length; i++)
            {
                var c = V(spots[i], 2.22f, pz - 0.05f);
                CylR(t, c, 0.16f, 0.24f, M(0x2a2a2a), V(45, 0, 0));
                CylR(t, c + V(0, -0.085f, -0.085f), 0.13f, 0.02f, G(lens[i], 2f), V(45, 0, 0));
            }
        }


        static void Jukebox(Transform t, ItemDef d)
        {
            var body = M(d.Color);
            var face = V(90, 0, 0);
            Box(t, 0, 0.04f, 0.1f, 0.8f, 0.08f, 0.54f, M(Black));
            Box(t, 0, 0.64f, 0.1f, 0.76f, 1.12f, 0.5f, body);
            CylR(t, V(0, 1.2f, 0.1f), 0.76f, 0.5f, body, face);
            CylR(t, V(0, 1.2f, -0.16f), 0.66f, 0.04f, G(d.Color2, 2f), face);
            CylR(t, V(0, 1.2f, -0.175f), 0.5f, 0.04f, M(Shade(d.Color, 0.55f)), face);
            Box(t, 0, 1.14f, -0.2f, 0.36f, 0.22f, 0.02f, G(0xfff1c1, 1.4f));
            for (int s = -1; s <= 1; s += 2)
                Box(t, s * 0.31f, 0.62f, -0.165f, 0.07f, 0.95f, 0.03f, G(0xff3fa4, 2f));
            Box(t, 0, 0.4f, -0.16f, 0.44f, 0.4f, 0.02f, M(Brass));
            Box(t, 0, 0.78f, -0.17f, 0.44f, 0.06f, 0.04f, G(0x4cc9f0, 1.6f));
        }


        // =====================================================================================
        //  Screens
        // =====================================================================================



        // =====================================================================================
        //  Lighting
        // =====================================================================================






        static void DiscoBall(Transform t, ItemDef d)
        {
            var black = M(Black);
            Cyl(t, 0, 0.02f, 0, 0.42f, 0.04f, black);
            Rod(t, V(0, 0.04f, 0), V(0, 1.65f, 0), 0.04f, M(Chrome));
            Cyl(t, 0, 1.7f, 0, 0.1f, 0.1f, black);
            var c = V(0, 1.99f, 0);
            float r = 0.225f;
            Part(t, PrimitiveType.Sphere, c, Vector3.one * (r * 2f), G(d.Color, 1.1f));
            uint[] cols = { White, 0xff6fb5, 0x4cc9f0 };
            for (int k = 0; k < 6; k++)
            {
                float a = k * 60f * Mathf.Deg2Rad, e = (k % 2 == 0 ? 25f : -20f) * Mathf.Deg2Rad;
                var p = c + r * V(Mathf.Cos(e) * Mathf.Sin(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos(a));
                Part(t, PrimitiveType.Cube, p, Vector3.one * 0.07f, G(cols[k % 3], 2.4f), V(0, k * 60f, 0));
            }
        }


        // =====================================================================================
        //  Decor
        // =====================================================================================




        // ---- Craft Beer Hall and Lounge pieces (task K1) ----------------------------------------------

        // A dark board against the wall with a row of chrome taps and chalk labels.
        static void TapWall(Transform t, ItemDef d)
        {
            var board = M(d.Color);
            var chrome = M(d.Color2);
            var chalk = M(0xf1f1f1);
            const float z = 0.38f;
            Box(t, 0, 1.2f, z, 1.86f, 1.5f, 0.06f, board);
            Box(t, 0, 0.45f, z - 0.12f, 1.86f, 0.9f, 0.3f, M(Shade(d.Color, 1.4f)));       // drip tray cabinet
            Box(t, 0, 0.91f, z - 0.14f, 1.8f, 0.03f, 0.34f, chrome);
            for (int i = 0; i < 8; i++)
            {
                float x = -0.77f + i * 0.22f;
                Rod(t, V(x, 1.0f, z - 0.04f), V(x, 1.0f, z - 0.2f), 0.035f, chrome);
                Box(t, x, 1.12f, z - 0.2f, 0.03f, 0.16f, 0.03f, M(i % 3 == 0 ? 0xe9c46au : i % 3 == 1 ? 0xb5651du : 0x2a2a2au)); // tap handles
                Box(t, x, 1.45f, z - 0.035f, 0.16f, 0.07f, 0.005f, chalk);
            }
            Box(t, 0, 1.82f, z - 0.035f, 1.2f, 0.12f, 0.005f, M(0xffd166));
        }

        // A pyramid of steel kegs.
        static void Kegs(Transform t, ItemDef d)
        {
            var steel = M(d.Color);
            var band = M(d.Color2);
            Vector3[] at = { V(-0.2f, 0.25f, -0.15f), V(0.2f, 0.25f, -0.15f), V(0, 0.25f, 0.22f), V(0, 0.75f, 0.0f) };
            foreach (var p in at)
            {
                Cyl(t, p.x, p.y, p.z, 0.38f, 0.5f, steel);
                Cyl(t, p.x, p.y + 0.17f, p.z, 0.395f, 0.04f, band);
                Cyl(t, p.x, p.y - 0.17f, p.z, 0.395f, 0.04f, band);
            }
        }

        // Floor-to-ceiling wine shelving: a wooden frame with rows of bottle ends.
        static void WineRack(Transform t, ItemDef d)
        {
            var wood = M(d.Color);
            var wine = M(d.Color2);
            var white = M(0xe9e2c8);
            const float z = 0.3f;
            Box(t, 0, 1.1f, z + 0.12f, 1.86f, 2.2f, 0.05f, wood);
            for (int s = -1; s <= 1; s += 2) Box(t, s * 0.91f, 1.1f, z, 0.05f, 2.2f, 0.3f, wood);
            Box(t, 0, 2.18f, z, 1.86f, 0.05f, 0.3f, wood);
            for (int row = 0; row < 6; row++)
            {
                float y = 0.25f + row * 0.34f;
                Box(t, 0, y - 0.11f, z, 1.78f, 0.03f, 0.3f, wood);
                for (int i = 0; i < 9; i++)
                {
                    float x = -0.8f + i * 0.2f;
                    var m = (i + row) % 4 == 0 ? white : wine;
                    CylR(t, V(x, y, z - 0.14f), 0.08f, 0.06f, m, V(90, 0, 0));
                }
            }
        }

        // ---- K2 hero pieces ---------------------------------------------------------------------------

        // A copper pot still: a round pot, a neck and a coiled pipe on a wooden stand.
        static void CopperStill(Transform t, ItemDef d)
        {
            var copper = M(d.Color);
            var wood = M(d.Color2);
            Box(t, 0, 0.15f, 0, 0.8f, 0.3f, 0.8f, wood);
            Sph(t, 0, 0.62f, 0, 0.62f, 0.62f, 0.62f, copper);
            Cyl(t, 0, 1.05f, 0, 0.22f, 0.35f, copper);
            Sph(t, 0, 1.28f, 0, 0.3f, 0.26f, 0.3f, copper);
            Rod(t, V(0, 1.35f, 0), V(0.32f, 1.25f, 0.1f), 0.07f, copper);
            Rod(t, V(0.32f, 1.25f, 0.1f), V(0.32f, 0.55f, 0.1f), 0.07f, copper);
            for (int i = 0; i < 4; i++) CylR(t, V(0.32f, 0.65f + i * 0.14f, 0.1f), 0.2f, 0.04f, copper, V(0, 0, 0));
        }

        // A glass-fronted cabinet of trophies.
        static void TrophyCabinet(Transform t, ItemDef d)
        {
            var wood = M(d.Color);
            var gold = M(d.Color2);
            const float z = 0.25f;
            Box(t, 0, 0.95f, z + 0.13f, 0.86f, 1.9f, 0.04f, wood);
            for (int s = -1; s <= 1; s += 2) Box(t, s * 0.42f, 0.95f, z, 0.04f, 1.9f, 0.3f, wood);
            Box(t, 0, 1.88f, z, 0.88f, 0.04f, 0.3f, wood);
            Box(t, 0, 0.06f, z, 0.84f, 0.12f, 0.3f, wood);
            float[] shelves = { 0.62f, 1.2f };
            foreach (var y in shelves) Box(t, 0, y, z, 0.8f, 0.03f, 0.28f, wood);
            float[] rows = { 0.14f, 0.64f, 1.22f };
            for (int r = 0; r < 3; r++)
                for (int i = -1; i <= 1; i++)
                {
                    float x = i * 0.24f, y = rows[r];
                    Cyl(t, x, y + 0.04f, z, 0.1f, 0.08f, wood);
                    Cyl(t, x, y + 0.16f, z, 0.04f, 0.16f, gold);
                    Sph(t, x, y + 0.3f, z, 0.16f, 0.12f, 0.16f, gold);
                }
            Box(t, 0, 0.95f, z - 0.15f, 0.8f, 1.8f, 0.01f, M(0xcfe8ff));
        }

        // A photo booth: a red box with a curtain, a little screen and a light.
        static void PhotoBooth(Transform t, ItemDef d)
        {
            var body = M(d.Color);
            var trim = M(d.Color2);
            Box(t, 0, 1.0f, 0.05f, 0.9f, 2.0f, 0.8f, body);
            Box(t, 0, 2.05f, 0.05f, 0.94f, 0.1f, 0.84f, trim);
            Box(t, -0.2f, 1.0f, -0.36f, 0.44f, 1.6f, 0.03f, M(0x2b1b10));      // curtain
            Box(t, 0.28f, 1.35f, -0.36f, 0.22f, 0.16f, 0.03f, G(0x4cc9f0, 1.6f)); // screen
            Box(t, 0.28f, 1.7f, -0.36f, 0.22f, 0.12f, 0.03f, trim);
            Box(t, 0.28f, 1.05f, -0.36f, 0.12f, 0.2f, 0.03f, M(0x111111));      // photo slot
        }

        static void Flamingo(Transform t, ItemDef d)
        {
            Box(t, 0, 0.02f, 0.06f, 0.5f, 0.04f, 0.3f, M(Black));
            Rod(t, V(0, 0.04f, 0.06f), V(0, 0.95f, 0.06f), 0.05f, M(Metal));
            Box(t, 0, 1.4f, 0.06f, 0.7f, 0.9f, 0.04f, M(0x1a1a1a));
            var neon = G(d.Color, 2.2f);
            const float z = 0.025f;
            Part(t, PrimitiveType.Sphere, V(0.06f, 1.3f, z), V(0.3f, 0.17f, 0.04f), neon, V(0, 0, -12));
            Rod(t, V(-0.06f, 1.34f, z), V(-0.13f, 1.55f, z), 0.03f, neon);
            Rod(t, V(-0.13f, 1.55f, z), V(-0.05f, 1.72f, z), 0.03f, neon);
            Sph(t, -0.05f, 1.75f, z, 0.08f, 0.08f, 0.04f, neon);
            Rod(t, V(-0.07f, 1.75f, z), V(-0.15f, 1.69f, z), 0.025f, G(0xffd166, 2f));
            Rod(t, V(0.05f, 1.22f, z), V(0.05f, 0.98f, z), 0.02f, neon);
            Rod(t, V(0.1f, 1.22f, z), V(0.14f, 1.1f, z), 0.02f, neon);
            Rod(t, V(0.14f, 1.1f, z), V(0.05f, 1.1f, z), 0.02f, neon);
            Part(t, PrimitiveType.Sphere, V(0.2f, 1.33f, z), V(0.1f, 0.05f, 0.03f), neon, V(0, 0, 25)); // tail flick
        }








    }
}
