using UnityEngine;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using static Orion.LetsOpenA.View.ModelKit;

namespace Cafe.Game
{
    /// The café's own models (series task C8): the counter, the espresso machine, the pastry cabinet and the
    /// kitchen corner. Everything else comes from the engine's furniture library.
    /// Conventions as the kit: 1 cell = 1 unit, centred on the root, y = 0 the floor, front faces local -z.
    public static class CafeModels
    {
        public static GameObject Build(ItemDef d)
        {
            var root = new GameObject(d.Id);
            var t = root.transform;
            switch (d.Model)
            {
                case "cafecounter": Counter(t, d); break;
                case "espresso": Espresso(t, d); break;
                case "pastrycase": Cabinet(t, d); break;
                case "kitchen": Kitchen(t, d); break;
                default:
                    if (!FurnitureLibrary.TryBuild(t, d))
                        Box(t, 0, 0.4f, 0, Mathf.Max(0.1f, d.W - 0.1f), 0.8f, Mathf.Max(0.1f, d.H - 0.1f), M(d.Color));
                    break;
            }
            if (MergeMeshes) Merge(root);
            float top = 0.05f;
            foreach (var r in root.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y - t.position.y);
            var bc = root.AddComponent<BoxCollider>();
            bc.size = V(Mathf.Max(0.1f, d.W), top, Mathf.Max(0.1f, d.H));
            bc.center = V(0, top * 0.5f, 0);
            return root;
        }

        static void Counter(Transform t, ItemDef d)
        {
            float w = d.W - 0.06f, depth = d.H - 0.2f;
            var wood = M(d.Color); var top = M(d.Color2); var dark = M(Shade(d.Color, 0.7f));
            BevelBox(t, 0, 0.5f, 0, w, 1.0f, depth, wood, 0.03f);
            BevelBox(t, 0, 1.03f, -0.02f, w + 0.08f, 0.06f, depth + 0.12f, top, 0.02f);
            // Panels on the customers' side.
            for (int i = 0; i < d.W; i++) Box(t, -w / 2f + 0.5f + i, 0.5f, -depth / 2f - 0.01f, 0.78f, 0.7f, 0.02f, dark);
            // The till and a tip jar.
            Box(t, w / 2f - 0.45f, 1.16f, 0.05f, 0.34f, 0.2f, 0.28f, M(0x2b2b2b));
            Box(t, w / 2f - 0.45f, 1.3f, 0.12f, 0.3f, 0.16f, 0.03f, Glow(0x8fd3ff, 0.8f));
            Cyl(t, -w / 2f + 0.35f, 1.14f, -0.12f, 0.14f, 0.18f, M(0xdfeff5));
            // Cups stacked on the back edge.
            for (int i = 0; i < 4; i++) Cyl(t, -0.3f + i * 0.16f, 1.1f + (i % 2) * 0.0f, 0.22f, 0.1f, 0.09f, M(0xf2f2f2));
        }

        static void Espresso(Transform t, ItemDef d)
        {
            var steel = M(d.Color); var black = M(d.Color2);
            // A bench to stand it on, then the machine.
            BevelBox(t, 0, 0.45f, 0.05f, 0.9f, 0.9f, 0.7f, M(0x6b4226), 0.02f);
            BevelBox(t, 0, 1.12f, 0.12f, 0.7f, 0.44f, 0.46f, steel, 0.04f);
            Box(t, 0, 1.36f, 0.12f, 0.72f, 0.04f, 0.48f, black);
            for (int i = -1; i <= 1; i += 2)
            {
                Cyl(t, i * 0.18f, 0.95f, -0.12f, 0.1f, 0.06f, black);         // group heads
                Rod(t, V(i * 0.18f, 0.94f, -0.12f), V(i * 0.18f, 0.94f, -0.3f), 0.025f, black); // portafilter handles
                Cyl(t, i * 0.18f, 0.93f, -0.05f, 0.09f, 0.07f, M(0xf2f2f2));   // a cup waiting
            }
            Rod(t, V(0.32f, 1.2f, -0.1f), V(0.36f, 1.0f, -0.18f), 0.02f, steel); // steam wand
            Box(t, 0, 1.2f, -0.115f, 0.3f, 0.12f, 0.01f, Glow(0xffb347, 0.6f));
            // The grinder beside it.
            Cyl(t, -0.32f, 1.05f, 0.2f, 0.16f, 0.3f, black);
            Cyl(t, -0.32f, 1.28f, 0.2f, 0.18f, 0.16f, M(0x6b4226));
        }

        static void Cabinet(Transform t, ItemDef d)
        {
            float w = d.W - 0.1f;
            var wood = M(d.Color);
            BevelBox(t, 0, 0.45f, 0, w, 0.9f, 0.8f, wood, 0.03f);
            // Glass case on top, a light inside and the bakes on two shelves.
            var glass = M(0xcfe6ee);
            Box(t, 0, 1.2f, 0, w - 0.06f, 0.02f, 0.74f, glass);
            Box(t, 0, 0.92f, -0.36f, w - 0.06f, 0.56f, 0.02f, glass);
            Box(t, -w / 2f + 0.04f, 0.92f, 0, 0.02f, 0.56f, 0.72f, glass);
            Box(t, w / 2f - 0.04f, 0.92f, 0, 0.02f, 0.56f, 0.72f, glass);
            Box(t, 0, 1.18f, 0.05f, w - 0.2f, 0.02f, 0.5f, Glow(0xfff1c9, 0.6f));
            uint[] bakes = { 0xd9a05b, 0x6b3a1e, 0xf2d0a0, 0xe5989b, 0xC9A26B, 0x7a4a2a };
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 5; i++)
                {
                    float x = -w / 2f + 0.25f + i * (w - 0.5f) / 4f;
                    var c = M(bakes[(i + row * 3) % bakes.Length]);
                    if ((i + row) % 2 == 0) Sph(t, x, 0.72f + row * 0.24f, -0.05f + row * 0.1f, 0.2f, 0.1f, 0.14f, c);
                    else Box(t, x, 0.71f + row * 0.24f, -0.05f + row * 0.1f, 0.2f, 0.08f, 0.14f, c);
                }
        }

        static void Kitchen(Transform t, ItemDef d)
        {
            float w = d.W - 0.08f;
            var steel = M(d.Color);
            BevelBox(t, 0, 0.45f, 0, w, 0.9f, 0.8f, steel, 0.02f);
            Box(t, -w / 4f, 0.97f, 0, 0.6f, 0.12f, 0.45f, M(d.Color2));      // panini press
            Box(t, -w / 4f, 1.06f, 0.05f, 0.62f, 0.06f, 0.42f, steel);
            Cyl(t, w / 4f, 0.95f, 0, 0.32f, 0.04f, M(0x222222));             // a hob ring
            Cyl(t, w / 4f, 1.08f, 0, 0.3f, 0.22f, M(0xb0b0b0));              // the soup pot
            BevelBox(t, 0, 1.6f, 0.3f, w, 0.5f, 0.2f, M(0xf2f2f2), 0.02f);   // a shelf of tubs
        }
    }
}
