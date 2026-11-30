using UnityEngine;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using static Orion.LetsOpenA.View.ModelKit;

namespace Hotel.Game
{
    /// The hotel's own models (series task H9): the reception desk and the guest rooms, built as low-walled units
    /// (cut away so you can see in) with beds, a bathroom corner and a door on the corridor side.
    public static class HotelModels
    {
        public static GameObject Build(ItemDef d)
        {
            var root = new GameObject(d.Id);
            var t = root.transform;
            switch (d.Model)
            {
                case "reception": Desk(t, d); break;
                case "room": Room(t, d); break;
                default:
                    if (!FurnitureLibrary.TryBuild(t, d))
                        Box(t, 0, 0.4f, 0, Mathf.Max(0.1f, d.W - 0.1f), 0.8f, Mathf.Max(0.1f, d.H - 0.1f), M(d.Color));
                    break;
            }
            if (MergeMeshes) Merge(root);
            PremisesView.PickCollider(root, d);
            return root;
        }

        static void Desk(Transform t, ItemDef d)
        {
            float w = d.W - 0.06f;
            BevelBox(t, 0, 0.55f, 0.1f, w, 1.1f, 0.6f, M(d.Color), 0.03f);
            BevelBox(t, 0, 1.12f, 0.08f, w + 0.08f, 0.06f, 0.7f, M(0xe8e4dc), 0.02f);   // marble top
            Box(t, 0, 0.55f, -0.21f, w - 0.3f, 0.6f, 0.02f, M(d.Color2));                // brass panel
            Cyl(t, -w / 2f + 0.4f, 1.2f, 0.1f, 0.12f, 0.08f, M(d.Color2));               // the bell
            Sph(t, -w / 2f + 0.4f, 1.26f, 0.1f, 0.12f, 0.08f, 0.12f, M(d.Color2));
            // Key pigeonholes on the wall behind.
            Box(t, 0, 1.7f, 0.42f, w - 0.4f, 0.9f, 0.1f, M(0x4a2e18));
            for (int r = 0; r < 3; r++) for (int c = 0; c < 6; c++) Box(t, -w / 2f + 0.5f + c * (w - 1f) / 5f, 1.4f + r * 0.28f, 0.36f, 0.16f, 0.2f, 0.02f, M(0x2b1d14));
        }

        static void Room(Transform t, ItemDef d)
        {
            float w = d.W - 0.1f, h = d.H - 0.1f;
            var wall = M(d.Color); var trim = M(0x2b1d14);
            Box(t, 0, 0.02f, 0, w, 0.04f, h, M(ModelKit.Shade(d.Color2, 0.55f)));          // carpet
            Box(t, 0, 0.5f, h / 2f, w, 1.0f, 0.1f, wall);                                   // back wall (low)
            Box(t, -w / 2f, 0.5f, 0, 0.1f, 1.0f, h, wall);
            Box(t, w / 2f, 0.5f, 0, 0.1f, 1.0f, h, wall);
            // Front wall with a door gap on the right.
            Box(t, -0.35f, 0.5f, -h / 2f, w - 0.8f, 1.0f, 0.1f, wall);
            Box(t, w / 2f - 0.42f, 0.95f, -h / 2f, 0.04f, 0.1f, 0.12f, trim);
            // The bathroom corner.
            Box(t, -w / 2f + 0.5f, 0.5f, -h / 2f + 0.55f, 0.9f, 1.0f, 0.06f, M(0xf2f2f2));
            Box(t, -w / 2f + 0.95f, 0.5f, -h / 2f + 0.3f, 0.06f, 1.0f, 0.5f, M(0xf2f2f2));
            Box(t, -w / 2f + 0.3f, 0.25f, -h / 2f + 0.25f, 0.4f, 0.5f, 0.3f, M(0xdfeff5));  // shower tray glimpse
            int kind = d.Id == "single" ? 0 : d.Id == "double" ? 1 : d.Id == "family" ? 2 : 3;
            var spread = M(d.Color2); var linen = M(0xf8f6f0); var frame = M(0x4a2e18);
            void Bed(float x, float z, float bw)
            {
                Box(t, x, 0.22f, z, bw, 0.3f, 1.5f, frame);
                Box(t, x, 0.42f, z - 0.05f, bw - 0.06f, 0.12f, 1.36f, spread);
                Box(t, x, 0.5f, z + 0.55f, bw - 0.16f, 0.1f, 0.28f, linen);                  // pillows
                Box(t, x, 0.65f, z + 0.78f, bw + 0.1f, 0.7f, 0.08f, frame);                   // headboard
            }
            float bz = h / 2f - 0.85f;
            if (kind == 0) Bed(0.3f, bz, 0.9f);
            else if (kind == 1) { Bed(0.3f, bz, 1.5f); Box(t, 0.3f + 1.0f, 0.3f, bz + 0.5f, 0.4f, 0.6f, 0.4f, frame); }
            else if (kind == 2) { Bed(-0.2f, bz, 1.5f); Bed(1.15f, bz, 0.8f); Bed(1.15f, bz - 1.6f + 0.2f, 0.8f); }
            else
            {
                Bed(0.6f, bz, 1.8f);
                Box(t, -0.6f, 0.3f, -0.4f, 1.2f, 0.4f, 0.6f, M(0x1f3b5c));                // a sofa
                Box(t, -0.6f, 0.55f, -0.15f, 1.2f, 0.5f, 0.15f, M(0x1f3b5c));
                Box(t, 0.6f, 0.25f, -0.6f, 0.8f, 0.04f, 0.5f, M(0xC9A26B));                // a coffee table
                Sph(t, w / 2f - 0.3f, 1.4f, h / 2f - 0.3f, 0.25f, 0.25f, 0.25f, Glow(0xffe2a8, 1f));
            }
            Box(t, w / 2f - 0.25f, 0.3f, bz + 0.6f, 0.35f, 0.6f, 0.35f, frame);             // bedside table
            Sph(t, w / 2f - 0.25f, 0.72f, bz + 0.6f, 0.18f, 0.2f, 0.18f, Glow(0xffd9a0, 0.6f));
        }
    }
}
