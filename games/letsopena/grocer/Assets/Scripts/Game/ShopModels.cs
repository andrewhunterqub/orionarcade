using UnityEngine;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using static Orion.LetsOpenA.View.ModelKit;

namespace Shop.Game
{
    /// The shop's own models (series task G7): the till, shelving, the chiller, the produce stand and the bread
    /// rack, with packaging made from coloured blocks. Decor comes from the engine's furniture library.
    public static class ShopModels
    {
        public static GameObject Build(ItemDef d)
        {
            var root = new GameObject(d.Id);
            var t = root.transform;
            switch (d.Model)
            {
                case "till": Till(t, d); break;
                case "shelfunit": Shelves(t, d); break;
                case "fridge": Fridge(t, d); break;
                case "produce": Produce(t, d); break;
                case "breadrack": Bread(t, d); break;
                default:
                    if (!FurnitureLibrary.TryBuild(t, d))
                        Box(t, 0, 0.4f, 0, Mathf.Max(0.1f, d.W - 0.1f), 0.8f, Mathf.Max(0.1f, d.H - 0.1f), M(d.Color));
                    break;
            }
            if (MergeMeshes) Merge(root);
            PremisesView.PickCollider(root, d);
            return root;
        }

        static readonly uint[] Packs = { 0xc0392b, 0x2a9d8f, 0xe9a23b, 0x3a6ea5, 0x9b5de5, 0x6ab04c, 0xf2f2f2, 0xe5989b, 0x2b2b2b };

        static void Till(Transform t, ItemDef d)
        {
            float w = d.W - 0.06f;
            BevelBox(t, 0, 0.45f, 0.1f, w, 0.9f, 0.6f, M(d.Color), 0.02f);
            Box(t, -0.3f, 0.92f, 0.1f, 0.9f, 0.04f, 0.5f, M(0x222222));            // the belt
            Box(t, 0.55f, 1.05f, 0.15f, 0.36f, 0.22f, 0.3f, M(0x2b2b2b));           // the till
            Box(t, 0.55f, 1.25f, 0.2f, 0.3f, 0.18f, 0.03f, Glow(0x8fd3ff, 0.7f));
            for (int i = 0; i < 5; i++) Box(t, -w / 2f + 0.1f, 0.25f + i * 0.14f, -0.26f, 0.1f, 0.1f, 0.06f, M(Packs[i]));  // sweets by the till
            Box(t, 0, 2.2f, 0.1f, 0.5f, 0.3f, 0.06f, Glow(d.Color2, 0.6f));          // "Pay here"
        }

        static void Shelves(Transform t, ItemDef d)
        {
            float w = d.W - 0.06f;
            var frame = M(d.Color);
            Box(t, 0, 0.8f, 0, w, 1.6f, 0.06f, frame);                                // the spine (double-sided)
            Box(t, 0, 0.06f, 0, w, 0.12f, 0.8f, frame);
            for (int side = -1; side <= 1; side += 2)
                for (int s = 0; s < 4; s++)
                {
                    float y = 0.25f + s * 0.38f;
                    Box(t, 0, y, side * 0.2f, w, 0.03f, 0.36f, frame);
                    for (int i = 0; i < 7; i++)
                    {
                        float x = -w / 2f + 0.15f + i * (w - 0.3f) / 6f;
                        uint c = Packs[(i * 3 + s * 2 + (side > 0 ? 1 : 0)) % Packs.Length];
                        float h = 0.16f + ((i + s) % 3) * 0.05f;
                        Box(t, x, y + h / 2f + 0.02f, side * 0.22f, 0.2f, h, 0.24f, M(c));
                    }
                }
            Box(t, 0, 1.65f, 0, w, 0.12f, 0.82f, M(d.Color2));                       // the aisle header
        }

        static void Fridge(Transform t, ItemDef d)
        {
            float w = d.W - 0.06f;
            BevelBox(t, 0, 0.95f, 0.1f, w, 1.9f, 0.7f, M(d.Color), 0.02f);
            Box(t, 0, 1.0f, -0.26f, w - 0.1f, 1.5f, 0.02f, M(0xdff1f7));
            Box(t, 0, 1.82f, -0.25f, w - 0.1f, 0.05f, 0.03f, Glow(d.Color2, 0.8f));
            for (int s = 0; s < 4; s++)
                for (int i = 0; i < 6; i++)
                {
                    float x = -w / 2f + 0.18f + i * (w - 0.36f) / 5f;
                    uint c = s == 0 ? 0xf2f2f2 : Packs[(i + s * 2) % Packs.Length];
                    Box(t, x, 0.42f + s * 0.36f, -0.05f, 0.18f, 0.2f, 0.18f, M(c));
                }
        }

        static void Produce(Transform t, ItemDef d)
        {
            float w = d.W - 0.06f;
            var wood = M(d.Color);
            // Tiered crates, tilted towards the customer.
            for (int tier = 0; tier < 2; tier++)
            {
                float y = 0.5f + tier * 0.35f, z = -0.15f + tier * 0.3f;
                Box(t, 0, y, z, w, 0.06f, 0.4f, wood);
                for (int i = 0; i < 4; i++)
                {
                    float x = -w / 2f + 0.25f + i * (w - 0.5f) / 3f;
                    Box(t, x, y + 0.08f, z, 0.42f, 0.1f, 0.36f, wood);
                    uint c = new uint[] { 0x6ab04c, 0xc0392b, 0xe9a23b, 0xf1c40f, 0x8e44ad, 0x27ae60 }[(i + tier * 3) % 6];
                    for (int k = 0; k < 4; k++) Sph(t, x - 0.1f + (k % 2) * 0.2f, y + 0.18f, z - 0.08f + (k / 2) * 0.16f, 0.14f, 0.13f, 0.14f, M(c));
                }
            }
            Box(t, -w / 2f + 0.05f, 0.35f, 0.15f, 0.06f, 0.7f, 0.6f, wood);
            Box(t, w / 2f - 0.05f, 0.35f, 0.15f, 0.06f, 0.7f, 0.6f, wood);
        }

        static void Bread(Transform t, ItemDef d)
        {
            var wood = M(d.Color);
            Box(t, 0, 0.8f, 0.3f, 0.9f, 1.6f, 0.06f, wood);
            for (int s = 0; s < 3; s++)
            {
                float y = 0.35f + s * 0.45f;
                Box(t, 0, y, 0.1f, 0.9f, 0.04f, 0.4f, wood);
                for (int i = 0; i < 3; i++) Sph(t, -0.28f + i * 0.28f, y + 0.09f, 0.08f, 0.24f, 0.14f, 0.18f, M(new uint[] { 0xd9a05b, 0xb5824a, 0xe8c98a }[(i + s) % 3]));
            }
        }
    }
}
