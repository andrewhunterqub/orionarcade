using System.Collections.Generic;
using Make.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using UnityEngine;
using static Orion.LetsOpenA.View.ModelKit;

namespace Make.Game
{
    /// The studio in 3D: the engine's PremisesView draws the room and the furniture (shared library); this adds the
    /// team, each at a desk while the day's on and gathered by the door before it starts.
    public sealed class MakeView : PremisesView
    {
        MakeGame _g;
        readonly Dictionary<int, Person> _people = new Dictionary<int, Person>();

        public static MakeView Create(CameraRig rig, MakeGame g)
        {
            var v = Create<MakeView>(rig);
            v.Awning = 0x1F2A44; v.AwningStripe = 0x36B7A7; v.Frame = 0x1F2A44; v.SignGlow = 0x7FCAC1;   // Orion Design: space blue and teal
            v.Bind(g);
            return v;
        }

        public void Bind(MakeGame g) { _g = g; BindState(g.S); }

        /// A studio desk: a worktop with a monitor and keyboard, and an office chair in front (local -z is the front).
        protected override GameObject BuildModel(ItemDef d)
        {
            if (d.Id != "desk")
            {
                if (d.Cat != "Kit") return base.BuildModel(d);
                var k = new GameObject(d.Id);
                KitModel(k.transform, d);
                if (MergeMeshes) Merge(k);
                return k;
            }
            var root = new GameObject(d.Id);
            var t = root.transform;
            var top = M(0xd8c8a8); var steel = M(0x2b2f36); var screen = M(0x1c2430); var glow = M(0x7FCAC1); var seat = M(0x3E5E9A);
            float len = d.W - 0.2f;
            BevelBox(t, 0, 0.73f, 0.12f, len, 0.05f, 0.62f, top, 0.015f);
            foreach (var sx in new[] { -1f, 1f }) Box(t, sx * (len / 2f - 0.06f), 0.355f, 0.12f, 0.05f, 0.71f, 0.56f, steel);
            Box(t, 0.15f, 0.76f, 0.34f, 0.24f, 0.02f, 0.16f, steel);           // monitor foot
            Box(t, 0.15f, 0.88f, 0.36f, 0.05f, 0.24f, 0.04f, steel);           // monitor neck
            Box(t, 0.15f, 1.06f, 0.33f, 0.78f, 0.44f, 0.04f, screen);          // monitor
            Box(t, 0.15f, 1.06f, 0.31f, 0.72f, 0.38f, 0.01f, glow);            // the CAD on it
            Box(t, 0.15f, 0.765f, 0.0f, 0.46f, 0.02f, 0.15f, steel);           // keyboard
            Box(t, -0.62f, 0.77f, 0.05f, 0.24f, 0.03f, 0.3f, M(0xf2f0ea));     // sketch pad
            // Chair, pulled in.
            Box(t, 0.15f, 0.45f, -0.5f, 0.46f, 0.07f, 0.44f, seat);
            Box(t, 0.15f, 0.72f, -0.73f, 0.44f, 0.46f, 0.06f, seat);
            Box(t, 0.15f, 0.22f, -0.5f, 0.05f, 0.44f, 0.05f, steel);
            Box(t, 0.15f, 0.03f, -0.5f, 0.5f, 0.03f, 0.06f, steel);
            Box(t, 0.15f, 0.03f, -0.5f, 0.06f, 0.03f, 0.5f, steel);
            if (MergeMeshes) Merge(root);
            return root;
        }

        /// The investment ladder's kit, from boxes: a stand or bench with the machine on it.
        static void KitModel(Transform t, ItemDef d)
        {
            var body = M(d.Color); var accent = M(d.Color2); var steel = M(0x2b2f36); var wood = M(0x8a6a48);
            void Bench(float len) { BevelBox(t, 0, 0.86f, 0, len, 0.05f, 0.7f, wood, 0.015f); foreach (var sx in new[] { -1f, 1f }) Box(t, sx * (len / 2f - 0.06f), 0.42f, 0, 0.06f, 0.84f, 0.62f, steel); }
            switch (d.Id)
            {
                case "cad":     // a tower and a big screen on a small stand
                    Box(t, 0, 0.36f, 0, 0.7f, 0.72f, 0.6f, steel);
                    Box(t, -0.22f, 0.98f, 0.05f, 0.2f, 0.5f, 0.42f, body);
                    Box(t, 0.12f, 1.05f, 0.12f, 0.5f, 0.34f, 0.04f, M(0x1c2430));
                    Box(t, 0.12f, 1.05f, 0.1f, 0.46f, 0.3f, 0.01f, accent);
                    break;
                case "printer": // an open frame with a part on the bed
                case "resin":   // a box with a tinted lid
                    Box(t, 0, 0.36f, 0, 0.7f, 0.72f, 0.6f, steel);
                    if (d.Id == "printer")
                    {
                        foreach (var sx in new[] { -1f, 1f }) Box(t, sx * 0.24f, 1.0f, 0, 0.04f, 0.56f, 0.04f, body);
                        Box(t, 0, 1.27f, 0, 0.52f, 0.04f, 0.06f, body);
                        Box(t, 0.05f, 1.18f, 0, 0.08f, 0.12f, 0.08f, M(0x202020));
                        Box(t, 0, 0.76f, 0, 0.44f, 0.04f, 0.4f, body);
                        Box(t, 0.02f, 0.84f, 0.02f, 0.14f, 0.12f, 0.12f, accent);
                    }
                    else { Box(t, 0, 0.88f, 0, 0.4f, 0.32f, 0.36f, body); Box(t, 0, 1.17f, 0, 0.36f, 0.26f, 0.32f, accent); }
                    break;
                case "workshop":
                    Bench(d.W - 0.15f);
                    Box(t, -0.45f, 1.12f, 0, 0.6f, 0.48f, 0.5f, accent);     // CNC
                    Box(t, -0.45f, 1.12f, -0.26f, 0.4f, 0.28f, 0.02f, M(0x1c2430));
                    Box(t, 0.4f, 0.98f, 0, 0.5f, 0.2f, 0.36f, M(0xe8e4dc));   // sewing machine
                    Box(t, 0.52f, 1.16f, 0, 0.12f, 0.2f, 0.3f, M(0xe8e4dc));
                    break;
                case "ebench":
                    Bench(d.W - 0.15f);
                    Box(t, -0.4f, 1.02f, 0.15f, 0.44f, 0.28f, 0.32f, body);  // scope
                    Box(t, -0.4f, 1.04f, -0.02f, 0.3f, 0.18f, 0.01f, accent);
                    Box(t, 0.3f, 0.94f, 0.12f, 0.3f, 0.12f, 0.24f, M(0xc04030)); // power supply
                    Box(t, 0.15f, 0.895f, -0.15f, 0.4f, 0.01f, 0.25f, M(0x2a6a3a)); // board
                    break;
                case "testlab":
                    Box(t, -0.45f, 1.1f, 0, 0.08f, 2.2f, 0.08f, steel);    // drop tower
                    Box(t, 0.05f, 1.1f, 0, 0.08f, 2.2f, 0.08f, steel);
                    Box(t, -0.2f, 2.2f, 0, 0.6f, 0.08f, 0.2f, steel);
                    Box(t, -0.2f, 1.5f, 0, 0.24f, 0.16f, 0.16f, accent);
                    Box(t, -0.2f, 0.03f, 0, 0.7f, 0.06f, 0.7f, M(0x404040));
                    Box(t, 0.55f, 0.75f, 0.35f, 0.75f, 1.5f, 0.75f, body);   // climate chamber
                    Box(t, 0.55f, 0.85f, -0.03f, 0.5f, 0.9f, 0.02f, accent);
                    Box(t, 0.55f, 0.85f, -0.045f, 0.3f, 0.4f, 0.01f, M(0x9ac8e8));
                    break;
                case "photo":
                    Box(t, 0, 0.9f, 0.4f, d.W - 0.2f, 1.8f, 0.04f, body);     // backdrop
                    Box(t, 0, 0.02f, 0.05f, d.W - 0.2f, 0.04f, 0.7f, body);
                    Box(t, 0, 0.5f, 0.1f, 0.4f, 0.4f, 0.4f, M(0xe0e0e0));     // plinth
                    Box(t, 0, 0.78f, 0.1f, 0.16f, 0.16f, 0.16f, M(0x2F5D8A)); // the product
                    foreach (var sx in new[] { -1f, 1f })
                    {
                        Box(t, sx * 0.75f, 0.7f, -0.3f, 0.03f, 1.4f, 0.03f, steel);
                        Box(t, sx * 0.75f, 1.45f, -0.3f, 0.4f, 0.4f, 0.08f, accent);   // softbox
                    }
                    break;
            }
        }

        protected override string RoomKey => _g?.S.studioName ?? "";

        protected override void ClearPeople()
        {
            foreach (var kv in _people) Destroy(kv.Value.Root);
            _people.Clear();
        }

        protected override void SyncPeople()
        {
            if (_g == null) return;
            var desks = _g.S.items.FindAll(i => i.id == "desk");
            var alive = new HashSet<int>();
            int k = 0;
            foreach (var m in _g.S.staff)
            {
                alive.Add(m.uid);
                if (!_people.TryGetValue(m.uid, out var p))
                {
                    p = Person.Create(PeopleRoot);
                    p.Dress(m.uid == MakeGame.Founder ? 0x36B7A7u : m.shirt, m.skin, m.hair, true);
                    _people[m.uid] = p;
                }
                bool busy = _g.S.projects.Exists(pr => !pr.done && pr.team.Contains(m.uid));
                Vector3 pos, face;
                if (k < desks.Count)
                {
                    // In front of their desk, facing it.
                    var c = ItemCentre(desks[k]);
                    var f = Layout.Facing(desks[k].rot);
                    // On the chair (0.15 along the desk, 0.5 in front) while working; standing beside it otherwise.
                    var along = Quaternion.Euler(0, 90f * desks[k].rot, 0) * Vector3.right;
                    pos = c + along * 0.15f + new Vector3(f.x, 0, f.y) * (busy && _g.IsOpen ? 0.5f : 0.95f);
                    face = new Vector3(-f.x, 0, -f.y);
                }
                else { pos = new Vector3(_g.S.doorX + 0.6f * k, 0, 1.2f); face = Vector3.zero; }
                bool sat = busy && _g.IsOpen && k < desks.Count;
                p.Laptop(false);
                p.Place(pos, face, sat, false);
                k++;
            }
            var gone = new List<int>();
            foreach (var kv in _people) if (!alive.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone) { Destroy(_people[id].Root); _people.Remove(id); }
        }
    }
}
