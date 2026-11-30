using UnityEngine;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using static Orion.LetsOpenA.View.ModelKit;

namespace Gym.Game
{
    /// The gym's own models (series task Y7): the desk, treadmills, bikes, rowers, racks, benches and the studio.
    public static class GymModels
    {
        public static GameObject Build(ItemDef d)
        {
            var root = new GameObject(d.Id);
            var t = root.transform;
            switch (d.Model)
            {
                case "frontdesk": Desk(t, d); break;
                case "treadmill": Treadmill(t, d); break;
                case "bike": Bike(t, d); break;
                case "rower": Rower(t, d); break;
                case "rack": Rack(t, d); break;
                case "bench": Bench(t, d); break;
                case "studio": Studio(t, d); break;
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
            Box(t, 0, 1.12f, 0.1f, w + 0.06f, 0.04f, 0.66f, M(0xe0e0e0));
            Box(t, 0, 0.7f, -0.21f, w - 0.2f, 0.12f, 0.02f, Glow(d.Color2, 0.9f));     // a light strip
            Box(t, 0.6f, 1.3f, 0.2f, 0.4f, 0.28f, 0.04f, M(0x222222));
            Box(t, 0.6f, 1.3f, 0.18f, 0.36f, 0.24f, 0.01f, Glow(0x8fd3ff, 0.6f));
            Box(t, -0.6f, 1.2f, 0.1f, 0.3f, 0.12f, 0.2f, M(0xf2f2f2));                  // towels
        }

        static void Treadmill(Transform t, ItemDef d)
        {
            var dark = M(d.Color);
            Box(t, 0, 0.12f, 0.15f, 0.7f, 0.18f, 1.6f, dark);
            Box(t, 0, 0.22f, 0.15f, 0.56f, 0.02f, 1.5f, M(0x1a1a1a));                    // the belt
            Rod(t, V(-0.32f, 0.2f, -0.55f), V(-0.32f, 1.25f, -0.62f), 0.05f, dark);
            Rod(t, V(0.32f, 0.2f, -0.55f), V(0.32f, 1.25f, -0.62f), 0.05f, dark);
            Box(t, 0, 1.3f, -0.64f, 0.7f, 0.3f, 0.12f, dark);
            Box(t, 0, 1.33f, -0.58f, 0.5f, 0.18f, 0.01f, Glow(d.Color2, 0.7f));
        }

        static void Bike(Transform t, ItemDef d)
        {
            var dark = M(d.Color);
            Box(t, 0, 0.06f, 0, 0.5f, 0.1f, 0.9f, dark);
            Rod(t, V(0, 0.1f, 0.25f), V(0, 0.62f, 0.2f), 0.06f, dark);                   // seat post
            Box(t, 0, 0.66f, 0.2f, 0.24f, 0.06f, 0.3f, M(0x222222));
            Rod(t, V(0, 0.1f, -0.25f), V(0, 1.05f, -0.32f), 0.06f, dark);
            Box(t, 0, 1.08f, -0.32f, 0.5f, 0.05f, 0.08f, dark);                           // bars
            Cyl(t, 0, 0.35f, -0.05f, 0.42f, 0.08f, M(d.Color2)).transform.localRotation = Quaternion.Euler(0, 0, 90);
        }

        static void Rower(Transform t, ItemDef d)
        {
            Box(t, 0, 0.18f, 0.2f, 0.18f, 0.08f, 1.7f, M(d.Color));                     // the rail
            Box(t, 0, 0.28f, 0.3f, 0.32f, 0.06f, 0.3f, M(d.Color2));                    // the seat
            Cyl(t, 0, 0.35f, -0.6f, 0.5f, 0.3f, M(d.Color2)).transform.localRotation = Quaternion.Euler(0, 0, 90); // the flywheel
            Box(t, 0, 0.8f, -0.55f, 0.24f, 0.16f, 0.06f, Glow(0x8fd3ff, 0.5f));
        }

        static void Rack(Transform t, ItemDef d)
        {
            var steel = M(d.Color); var red = M(d.Color2);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2) Box(t, x * 0.6f, 1.15f, z * 0.45f, 0.08f, 2.3f, 0.08f, steel);
            Box(t, 0, 2.28f, -0.45f, 1.3f, 0.08f, 0.08f, steel); Box(t, 0, 2.28f, 0.45f, 1.3f, 0.08f, 0.08f, steel);
            Rod(t, V(-0.95f, 1.35f, -0.3f), V(0.95f, 1.35f, -0.3f), 0.04f, M(0xc8c8c8));  // the bar
            Cyl(t, -0.8f, 1.35f, -0.3f, 0.45f, 0.06f, red).transform.localRotation = Quaternion.Euler(0, 0, 90);
            Cyl(t, 0.8f, 1.35f, -0.3f, 0.45f, 0.06f, red).transform.localRotation = Quaternion.Euler(0, 0, 90);
            Box(t, 0, 0.02f, 0, 1.9f, 0.04f, 1.9f, M(0x2b2b2b));                         // platform
        }

        static void Bench(Transform t, ItemDef d)
        {
            var dark = M(d.Color);
            Box(t, -0.2f, 0.42f, 0, 1.1f, 0.1f, 0.32f, dark);
            Box(t, -0.6f, 0.2f, 0, 0.08f, 0.4f, 0.3f, M(0x8a8a8a)); Box(t, 0.2f, 0.2f, 0, 0.08f, 0.4f, 0.3f, M(0x8a8a8a));
            // A dumbbell rack along the back.
            Box(t, 0.65f, 0.45f, 0, 0.3f, 0.9f, 0.7f, M(0x8a8a8a));
            for (int i = 0; i < 3; i++) { Cyl(t, 0.65f, 0.25f + i * 0.3f, -0.2f, 0.14f, 0.14f, dark).transform.localRotation = Quaternion.Euler(0, 0, 90); Cyl(t, 0.65f, 0.25f + i * 0.3f, 0.2f, 0.14f, 0.14f, dark).transform.localRotation = Quaternion.Euler(0, 0, 90); }
        }

        static void Studio(Transform t, ItemDef d)
        {
            float w = d.W, h = d.H;
            Box(t, 0, 0.015f, 0, w - 0.05f, 0.03f, h - 0.05f, M(d.Color));               // sprung floor
            for (int i = 0; i < 6; i++)
            {
                float x = -w / 2f + 0.6f + (i % 3) * (w - 1.2f) / 2f, z = -h / 2f + 0.8f + (i / 3) * (h - 1.6f);
                Box(t, x, 0.04f, z, 0.6f, 0.02f, 1.4f, M(d.Color2));                    // mats
            }
            Box(t, 0, 1.1f, h / 2f - 0.05f, w - 0.2f, 1.8f, 0.04f, M(0xcfe6ee));          // the mirror wall
        }
    }
}
