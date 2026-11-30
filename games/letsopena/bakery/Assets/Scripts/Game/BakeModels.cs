using UnityEngine;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using static Orion.LetsOpenA.View.ModelKit;

namespace Bake.Game
{
    /// The bakery's own models (series task B7): the shop counter, the deck oven, the proving cabinet, the mixer
    /// and the bread shelves. Everything else comes from the engine's furniture library.
    public static class BakeModels
    {
        public static GameObject Build(ItemDef d)
        {
            var root = new GameObject(d.Id);
            var t = root.transform;
            switch (d.Model)
            {
                case "bakecounter": Counter(t, d); break;
                case "oven": Oven(t, d); break;
                case "prover": Prover(t, d); break;
                case "mixer": Mixer(t, d); break;
                case "breadshelf": Shelf(t, d); break;
                default:
                    if (!FurnitureLibrary.TryBuild(t, d))
                        Box(t, 0, 0.4f, 0, Mathf.Max(0.1f, d.W - 0.1f), 0.8f, Mathf.Max(0.1f, d.H - 0.1f), M(d.Color));
                    break;
            }
            if (MergeMeshes) Merge(root);
            PremisesView.PickCollider(root, d);
            return root;
        }

        static readonly uint[] Crusts = { 0xd9a05b, 0xb5824a, 0xe8c98a, 0xc98a4a, 0x8a5a33, 0xe5989b, 0x5a3420 };

        static void Counter(Transform t, ItemDef d)
        {
            float w = d.W - 0.06f;
            BevelBox(t, 0, 0.45f, 0.1f, w, 0.9f, 0.6f, M(d.Color), 0.03f);
            BevelBox(t, 0, 0.93f, 0.1f, w + 0.06f, 0.05f, 0.68f, M(d.Color2), 0.02f);
            // A glass case of cakes on the customers' side.
            var glass = M(0xcfe6ee);
            Box(t, 0, 0.6f, -0.32f, w, 0.02f, 0.06f, glass);
            Box(t, 0, 0.55f, -0.24f, w - 0.1f, 0.5f, 0.02f, glass);
            for (int i = 0; i < 6; i++)
            {
                float x = -w / 2f + 0.3f + i * (w - 0.6f) / 5f;
                Cyl(t, x, 0.5f, -0.05f, 0.24f, 0.12f, M(Crusts[(i + 3) % Crusts.Length]));
            }
            Box(t, w / 2f - 0.35f, 1.06f, 0.2f, 0.3f, 0.2f, 0.26f, M(0x2b2b2b)); // the till
            Box(t, -w / 2f + 0.4f, 1.02f, 0.2f, 0.5f, 0.12f, 0.3f, M(0xC9A26B)); // a basket of rolls
            for (int i = 0; i < 4; i++) Sph(t, -w / 2f + 0.25f + i * 0.1f, 1.1f, 0.2f, 0.12f, 0.08f, 0.1f, M(0xd9a05b));
        }

        static void Oven(Transform t, ItemDef d)
        {
            float w = d.W - 0.06f;
            var steel = M(d.Color); var black = M(d.Color2);
            BevelBox(t, 0, 0.95f, 0.05f, w, 1.9f, 0.8f, steel, 0.03f);
            for (int deck = 0; deck < 3; deck++)
            {
                float y = 0.45f + deck * 0.52f;
                Box(t, 0, y, -0.36f, w - 0.2f, 0.36f, 0.02f, black);
                Box(t, 0, y, -0.37f, w - 0.4f, 0.16f, 0.01f, Glow(0xff8c3a, 0.5f));
                Rod(t, V(-w / 2f + 0.25f, y + 0.22f, -0.4f), V(w / 2f - 0.25f, y + 0.22f, -0.4f), 0.025f, M(0xc8c8c8));
            }
            // Peel and a rack of loaves cooling beside it.
            Rod(t, V(w / 2f - 0.1f, 0.2f, -0.45f), V(w / 2f - 0.1f, 1.5f, -0.45f), 0.03f, M(0x8a5a33));
            Box(t, w / 2f - 0.1f, 1.5f, -0.45f, 0.3f, 0.02f, 0.24f, M(0x8a5a33));
        }

        static void Prover(Transform t, ItemDef d)
        {
            BevelBox(t, 0, 0.9f, 0.05f, 0.86f, 1.8f, 0.8f, M(d.Color), 0.03f);
            Box(t, 0, 1.0f, -0.36f, 0.7f, 1.4f, 0.02f, M(0xe8f2f5));
            for (int i = 0; i < 4; i++) Box(t, 0, 0.5f + i * 0.32f, -0.2f, 0.6f, 0.08f, 0.4f, M(0xf2e6cc));
            Box(t, 0, 1.82f, -0.36f, 0.3f, 0.06f, 0.02f, Glow(d.Color2, 0.6f));
        }

        static void Mixer(Transform t, ItemDef d)
        {
            Cyl(t, 0, 0.4f, 0, 0.7f, 0.8f, M(d.Color));
            Cyl(t, 0, 0.9f, 0, 0.6f, 0.3f, M(0xe0e0e0));
            Box(t, 0.3f, 1.1f, 0, 0.16f, 0.9f, 0.3f, M(d.Color2));
            Box(t, 0.05f, 1.5f, 0, 0.6f, 0.2f, 0.3f, M(d.Color2));
            Sph(t, 0, 1.0f, 0, 0.45f, 0.18f, 0.45f, M(0xf2e6cc)); // dough
        }

        static void Shelf(Transform t, ItemDef d)
        {
            float w = d.W - 0.06f;
            var wood = M(d.Color);
            Box(t, 0, 0.9f, 0.3f, w, 1.8f, 0.06f, wood);
            for (int s = 0; s < 4; s++)
            {
                float y = 0.3f + s * 0.45f;
                Box(t, 0, y, 0.12f, w, 0.04f, 0.36f, wood);
                for (int i = 0; i < 5; i++)
                {
                    float x = -w / 2f + 0.2f + i * (w - 0.4f) / 4f;
                    var c = M(Crusts[(i + s) % Crusts.Length]);
                    if ((i + s) % 3 == 0) Rod(t, V(x - 0.12f, y + 0.08f, 0.1f), V(x + 0.12f, y + 0.08f, 0.1f), 0.09f, c);
                    else Sph(t, x, y + 0.09f, 0.1f, 0.24f, 0.14f, 0.18f, c);
                }
            }
        }
    }
}
