using UnityEngine;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using static Orion.LetsOpenA.View.ModelKit;

namespace Rest.Game
{
    /// The restaurant's own models (series task R7): the pass, the range and the prep bench. Everything else
    /// (tables, booths, candles, chandeliers ...) comes from the engine's furniture library.
    public static class RestModels
    {
        public static GameObject Build(ItemDef d)
        {
            var root = new GameObject(d.Id);
            var t = root.transform;
            switch (d.Model)
            {
                case "pass": Pass(t, d); break;
                case "range": Range(t, d); break;
                case "prepbench": Prep(t, d); break;
                default:
                    if (!FurnitureLibrary.TryBuild(t, d))
                        Box(t, 0, 0.4f, 0, Mathf.Max(0.1f, d.W - 0.1f), 0.8f, Mathf.Max(0.1f, d.H - 0.1f), M(d.Color));
                    break;
            }
            if (MergeMeshes) Merge(root);
            PremisesView.PickCollider(root, d);
            return root;
        }

        static void Pass(Transform t, ItemDef d)
        {
            float w = d.W - 0.06f;
            var steel = M(d.Color); var dark = M(d.Color2);
            BevelBox(t, 0, 0.5f, 0, w, 1.0f, 0.8f, steel, 0.02f);
            Box(t, 0, 1.02f, 0, w + 0.04f, 0.04f, 0.86f, M(0xd8d8d8));
            // Heat lamps over the pass and a few plates waiting.
            for (int i = 0; i < d.W; i++)
            {
                float x = -w / 2f + 0.5f + i;
                Rod(t, V(x, 1.04f, 0.3f), V(x, 1.75f, 0.3f), 0.03f, dark);
                Box(t, x, 1.72f, 0.05f, 0.5f, 0.06f, 0.5f, dark);
                Box(t, x, 1.68f, 0.05f, 0.4f, 0.02f, 0.4f, Glow(0xff9a4a, 0.9f));
                Cyl(t, x - 0.15f, 1.05f, -0.1f, 0.26f, 0.02f, M(0xf5f1e8));
            }
            Box(t, w / 2f - 0.3f, 1.12f, 0.25f, 0.28f, 0.16f, 0.2f, M(0x2b2b2b)); // the ticket printer
        }

        static void Range(Transform t, ItemDef d)
        {
            float w = d.W - 0.06f;
            var steel = M(d.Color); var black = M(d.Color2);
            BevelBox(t, 0, 0.45f, 0, w, 0.9f, 0.8f, steel, 0.02f);
            Box(t, 0, 0.45f, -0.41f, w - 0.2f, 0.5f, 0.02f, black);            // oven doors
            Rod(t, V(-w / 2f + 0.2f, 0.75f, -0.45f), V(w / 2f - 0.2f, 0.75f, -0.45f), 0.025f, M(0xc8c8c8));
            for (int i = 0; i < 4; i++)
            {
                float x = -w / 2f + 0.3f + i * (w - 0.6f) / 3f;
                Cyl(t, x, 0.91f, 0.05f, 0.26f, 0.02f, black);
                Cyl(t, x, 0.92f, 0.05f, 0.16f, 0.01f, Glow(0x4a8cff, 0.6f));    // a gas ring alight
            }
            Cyl(t, -0.3f, 1.0f, 0.05f, 0.3f, 0.14f, M(0x9a9a9a));                // a pan
            Box(t, 0, 1.75f, 0.2f, w, 0.3f, 0.5f, steel);                         // the extractor hood
        }

        static void Prep(Transform t, ItemDef d)
        {
            float w = d.W - 0.06f;
            BevelBox(t, 0, 0.45f, 0, w, 0.9f, 0.8f, M(d.Color), 0.02f);
            Box(t, -0.3f, 0.93f, 0, 0.6f, 0.04f, 0.4f, M(d.Color2));             // a chopping board
            Sph(t, 0.3f, 0.98f, 0.1f, 0.2f, 0.14f, 0.2f, M(0xc0392b));            // tomatoes
            Sph(t, 0.5f, 0.98f, -0.05f, 0.18f, 0.12f, 0.18f, M(0x6ab04c));
            Box(t, 0, 1.6f, 0.3f, w, 0.04f, 0.3f, M(0xc8c8c8));                   // a rail of pans
        }
    }
}
