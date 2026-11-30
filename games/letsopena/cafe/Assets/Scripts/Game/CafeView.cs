using System.Collections.Generic;
using Cafe.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using UnityEngine;
using static Orion.LetsOpenA.View.ModelKit;

namespace Cafe.Game
{
    /// The café in 3D (series task C8): the room and shopfront, the furniture, customers and staff.
    /// Reuses the engine's model kit, furniture library and camera.
    public sealed class CafeView : MonoBehaviour
    {
        public CameraRig Rig;
        CafeGame _g;
        Transform _room, _items, _people;
        Light _sun;
        string _roomKey;
        readonly Dictionary<int, GameObject> _itemGo = new Dictionary<int, GameObject>();
        readonly Dictionary<int, string> _itemKey = new Dictionary<int, string>();
        readonly Dictionary<int, Person[]> _guests = new Dictionary<int, Person[]>();
        readonly Dictionary<int, Person> _staff = new Dictionary<int, Person>();
        GameObject _ghost; Renderer _ghostR;
        GameObject _sel;
        readonly List<(float x, float y, float fx, float fy)> _partySeats = new List<(float, float, float, float)>();

        public static CafeView Create(CameraRig rig, CafeGame g)
        {
            var go = new GameObject("World");
            var v = go.AddComponent<CafeView>();
            v.Rig = rig;
            v._room = new GameObject("Room").transform; v._room.SetParent(go.transform);
            v._items = new GameObject("Items").transform; v._items.SetParent(go.transform);
            v._people = new GameObject("People").transform; v._people.SetParent(go.transform);
            var sun = new GameObject("Sun"); sun.transform.SetParent(go.transform);
            v._sun = sun.AddComponent<Light>();
            v._sun.type = LightType.Directional; v._sun.shadows = LightShadows.Soft; v._sun.shadowStrength = 0.5f;
            v._sun.intensity = 1.05f; v._sun.color = new Color(1f, 0.97f, 0.92f);
            sun.transform.rotation = Quaternion.Euler(55f, -30f, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.68f, 0.68f, 0.7f);
            rig.Cam.backgroundColor = new Color(0.80f, 0.86f, 0.88f);
            rig.Cam.clearFlags = CameraClearFlags.SolidColor;
            v.Bind(g);
            return v;
        }

        public void Bind(CafeGame g)
        {
            _g = g;
            foreach (var kv in _itemGo) DestroyModel(kv.Value);
            _itemGo.Clear(); _itemKey.Clear();
            foreach (var kv in _guests) foreach (var p in kv.Value) Destroy(p.Root);
            _guests.Clear();
            foreach (var kv in _staff) Destroy(kv.Value.Root);
            _staff.Clear();
            _roomKey = null;
        }

        void LateUpdate()
        {
            if (_g == null) return;
            SyncRoom();
            SyncItems();
            SyncPeople();
        }

        public static Vector3 ItemCentre(PlacedItem it)
        {
            var d = Catalog.Item(it.id);
            Layout.Size(d, it.rot, out int w, out int h);
            return new Vector3(it.x + (w - 1) / 2f, 0, it.y + (h - 1) / 2f);
        }

        // =====================================================================================
        //  Room
        // =====================================================================================

        void SyncRoom()
        {
            var s = _g.S;
            string key = $"{s.gridW}x{s.gridH}|{s.floor}|{s.wall}|{s.doorX}|{s.cafeName}";
            if (key == _roomKey) return;
            _roomKey = key;
            foreach (Transform c in _room) Destroy(c.gameObject);
            int w = s.gridW, h = s.gridH;
            var floor = Catalog.Floor(s.floor); var wall = Catalog.Wall(s.wall);
            // Base and the pavement out front.
            Box(_room, (w - 1) / 2f, -0.35f, (h - 1) / 2f - 1.5f, w + 3f, 0.5f, h + 5f, M(0xd9d0c0));
            Box(_room, (w - 1) / 2f, -0.06f, -2.3f, w + 3f, 0.1f, 3.4f, M(0xb8b3aa));
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    bool alt = s.floor == "checker" ? ((x + y) & 1) == 1 : s.floor == "boards" || s.floor == "parquet" ? (x & 1) == 1 : ((x * 7 + y * 3) % 5) == 0;
                    Box(_room, x, -0.05f, y, 1f, 0.1f, 1f, M(alt ? floor.Color2 : floor.Color));
                }
            const float wh = 3f, t = 0.25f;
            var wm = M(wall.Color);
            Box(_room, (w - 1) / 2f, wh / 2f, h - 0.5f + t / 2f, w + 2 * t, wh, t, wm);              // back
            Box(_room, -0.5f - t / 2f, 0.3f, (h - 1) / 2f, t, 0.6f, h, wm);                          // left: cut away so you can see in
            Box(_room, w - 0.5f + t / 2f, wh / 2f, (h - 1) / 2f, t, wh, h, wm);                        // right
            // The shopfront: a low wall, big windows, the door, an awning and a sign.
            var frame = M(0x2b3a36);
            float fz = -0.5f - t / 2f;
            // Low, like the bar's front, so the room shows: a sill, a few mullions and the fascia above.
            for (int x = 0; x < w; x++)
            {
                if (x == s.doorX) continue;
                Box(_room, x, 0.3f, fz, 1f, 0.6f, t, frame);
                Box(_room, x, 0.62f, fz, 1f, 0.04f, t + 0.06f, M(0xe8dcc8));
            }
            Box(_room, s.doorX - 0.5f, 0.6f, fz, 0.1f, 1.2f, 0.1f, frame);
            Box(_room, s.doorX + 0.5f, 0.6f, fz, 0.1f, 1.2f, 0.1f, frame);
            Box(_room, -0.5f, 0.6f, fz, 0.1f, 1.2f, 0.1f, frame);
            Box(_room, w - 0.5f, 0.6f, fz, 0.1f, 1.2f, 0.1f, frame);
            var awning = M(0x3D8A7A); var stripe = M(0xf2ead8);
            for (int x = 0; x < w; x++) Box(_room, x, 1.32f, fz - 0.5f, 1f, 0.05f, 0.8f, (x & 1) == 0 ? awning : stripe);
            Box(_room, s.doorX, 1.7f, fz - 0.05f, 2.4f, 0.4f, 0.08f, M(0x2b1d14));
            Box(_room, s.doorX, 1.7f, fz - 0.1f, 2.0f, 0.22f, 0.02f, Glow(0xf2cd96, 0.5f));
            // A couple of pavement tables and a planter so the front looks lived in.
            Box(_room, 1f, 0.35f, -1.8f, 1.6f, 0.7f, 0.4f, M(0x6b4226));
            Sph(_room, 1f, 0.85f, -1.8f, 1.4f, 0.5f, 0.35f, M(0x4e8a4e));
            Box(_room, w - 2f, 0.35f, -1.8f, 1.6f, 0.7f, 0.4f, M(0x6b4226));
            Sph(_room, w - 2f, 0.85f, -1.8f, 1.4f, 0.5f, 0.35f, M(0x4e8a4e));
        }

        // =====================================================================================
        //  Furniture
        // =====================================================================================

        void SyncItems()
        {
            var seen = new HashSet<int>();
            foreach (var it in _g.S.items)
            {
                seen.Add(it.uid);
                string key = $"{it.id}|{it.x}|{it.y}|{it.rot}";
                if (_itemGo.TryGetValue(it.uid, out var go))
                {
                    if (_itemKey[it.uid] == key) continue;
                    if (_itemKey[it.uid].Split('|')[0] == it.id)
                    {
                        go.transform.position = ItemCentre(it);
                        go.transform.rotation = Quaternion.Euler(0, 90f * it.rot, 0);
                        _itemKey[it.uid] = key;
                        continue;
                    }
                    DestroyModel(go);
                }
                var d = Catalog.Item(it.id);
                go = CafeModels.Build(d);
                go.transform.SetParent(_items);
                go.transform.position = ItemCentre(it);
                go.transform.rotation = Quaternion.Euler(0, 90f * it.rot, 0);
                go.AddComponent<ItemPick>().Uid = it.uid;
                if (d.Glow)
                {
                    var l = new GameObject("Glow").AddComponent<Light>();
                    l.transform.SetParent(go.transform, false);
                    l.transform.localPosition = new Vector3(0, 2.2f, 0);
                    l.type = LightType.Point; l.range = 3.5f; l.intensity = 0.8f; l.color = new Color(1f, 0.85f, 0.6f);
                }
                _itemGo[it.uid] = go; _itemKey[it.uid] = key;
            }
            var gone = new List<int>();
            foreach (var kv in _itemGo) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var uid in gone) { DestroyModel(_itemGo[uid]); _itemGo.Remove(uid); _itemKey.Remove(uid); }
        }

        /// Shows where an item would go: green if it fits, red if not. Null id hides it.
        public void Ghost(string id, int x, int y, int rot, bool ok)
        {
            if (id == null) { if (_ghost != null) _ghost.SetActive(false); return; }
            var d = Catalog.Item(id);
            if (_ghost == null)
            {
                _ghost = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(_ghost.GetComponent<Collider>());
                _ghostR = _ghost.GetComponent<Renderer>();
                _ghostR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _ghost.SetActive(true);
            Layout.Size(d, rot, out int w, out int h);
            _ghost.transform.position = new Vector3(x + (w - 1) / 2f, 0.04f, y + (h - 1) / 2f);
            _ghost.transform.localScale = new Vector3(w - 0.04f, 0.06f, h - 0.04f);
            _ghostR.sharedMaterial = Glow(ok ? 0x3ddc84u : 0xff4d4du, 0.6f);
        }

        public void Select(int uid)
        {
            if (_sel != null) Destroy(_sel);
            var it = _g.S.Item(uid);
            if (it == null) return;
            var d = Catalog.Item(it.id);
            Layout.Size(d, it.rot, out int w, out int h);
            _sel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(_sel.GetComponent<Collider>());
            _sel.transform.position = ItemCentre(it) + Vector3.up * 0.03f;
            _sel.transform.localScale = new Vector3(w + 0.1f, 0.04f, h + 0.1f);
            _sel.GetComponent<Renderer>().sharedMaterial = Glow(0xffd166, 0.7f);
        }

        // =====================================================================================
        //  People
        // =====================================================================================

        void SyncPeople()
        {
            var day = _g.Day;
            var alive = new HashSet<int>();
            if (day != null)
            {
                foreach (var gst in day.Guests)
                {
                    alive.Add(gst.id);
                    if (!_guests.TryGetValue(gst.id, out var ps))
                    {
                        ps = new Person[gst.party];
                        var seg = CafeContent.Segments[gst.seg];
                        for (int i = 0; i < gst.party; i++)
                        {
                            ps[i] = Person.Create(_people);
                            uint hash = (uint)(gst.id * 2654435761u + i * 97u);
                            ps[i].Dress(Tint(seg.Color, hash), SkinOf(hash), HairOf(hash >> 3), false);
                            ps[i].Laptop(gst.laptop && i == 0);
                        }
                        _guests[gst.id] = ps;
                    }
                    bool seated = gst.state == GState.Seated;
                    if (seated) day.PartySeats(gst, _partySeats);
                    for (int i = 0; i < ps.Length; i++)
                    {
                        Vector3 pos; Vector3 face;
                        if (seated && i < _partySeats.Count) { var sp = _partySeats[i]; pos = new Vector3(sp.x, 0, sp.y); face = new Vector3(sp.fx, 0, sp.fy); }
                        else
                        {
                            float off = (i - (ps.Length - 1) / 2f) * 0.45f;
                            pos = new Vector3(gst.x + off, 0, gst.y - i * 0.15f);
                            face = Vector3.zero;
                        }
                        ps[i].Place(pos, face, seated, gst.servedAll || gst.state == GState.Seated || gst.state == GState.Leaving && gst.servedAll);
                    }
                }
                foreach (var w in day.Workers)
                {
                    if (!_staff.TryGetValue(w.m.uid, out var p))
                    {
                        p = Person.Create(_people);
                        p.Dress(0x3D8A7A, w.m.skin, w.m.hair, true, apron: true);
                        _staff[w.m.uid] = p;
                    }
                    p.Place(new Vector3(w.x, 0, w.y), Vector3.zero, false, w.job != null);
                }
            }
            var dead = new List<int>();
            foreach (var kv in _guests) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead) { foreach (var p in _guests[id]) Destroy(p.Root); _guests.Remove(id); }
            if (day == null && _staff.Count > 0) { foreach (var kv in _staff) Destroy(kv.Value.Root); _staff.Clear(); }
        }

        static uint Tint(uint c, uint hash)
        {
            float f = 0.8f + (hash % 40) / 100f;
            return Shade(c, f);
        }
        static uint SkinOf(uint h) => new uint[] { 0xf1c27d, 0xe0ac69, 0xc68642, 0x8d5524, 0xffdbac, 0xd9a066 }[h % 6];
        static uint HairOf(uint h) => new uint[] { 0x2b1d14, 0x6b4226, 0xd9b26b, 0x1a1a1a, 0xa0522d, 0x9a9a9a }[h % 6];

        /// A simple figure: body, head, hair, eyes, an apron for staff, and a cup or a laptop.
        public sealed class Person
        {
            public GameObject Root;
            Transform _cup, _laptop, _apron;
            Renderer _shirt, _head, _hair;
            Vector3 _pos; bool _placed; float _bob;

            public static Person Create(Transform parent)
            {
                var p = new Person { Root = new GameObject("Person") };
                var t = p.Root.transform; t.SetParent(parent);
                p._shirt = Part(t, PrimitiveType.Capsule, new Vector3(0, 0.55f, 0), new Vector3(0.42f, 0.5f, 0.32f), Mat(0x888888)).GetComponent<Renderer>();
                p._head = Part(t, PrimitiveType.Sphere, new Vector3(0, 1.22f, 0), new Vector3(0.34f, 0.36f, 0.34f), Mat(0xf1c27d)).GetComponent<Renderer>();
                p._hair = Part(t, PrimitiveType.Sphere, new Vector3(0, 1.32f, 0.03f), new Vector3(0.36f, 0.24f, 0.36f), Mat(0x2b1b10)).GetComponent<Renderer>();
                var head = p._head.transform;
                Part(head, PrimitiveType.Sphere, new Vector3(-0.18f, 0.05f, -0.42f), new Vector3(0.12f, 0.14f, 0.1f), Mat(0x111111));
                Part(head, PrimitiveType.Sphere, new Vector3(0.18f, 0.05f, -0.42f), new Vector3(0.12f, 0.14f, 0.1f), Mat(0x111111));
                p._apron = Part(t, PrimitiveType.Cube, new Vector3(0, 0.5f, -0.15f), new Vector3(0.36f, 0.5f, 0.05f), Mat(0x2b2b2b)).transform;
                p._cup = Part(t, PrimitiveType.Cylinder, new Vector3(0.24f, 0.78f, -0.12f), new Vector3(0.09f, 0.07f, 0.09f), Mat(0xf2f2f2)).transform;
                Part(p._cup, PrimitiveType.Cylinder, new Vector3(0, 1.02f, 0), new Vector3(1.02f, 0.15f, 1.02f), Mat(0x6b3a1e));
                p._laptop = new GameObject("Laptop").transform; p._laptop.SetParent(t, false);
                Part(p._laptop, PrimitiveType.Cube, new Vector3(0, 0.76f, -0.42f), new Vector3(0.36f, 0.02f, 0.25f), Mat(0x9a9a9a));
                Part(p._laptop, PrimitiveType.Cube, new Vector3(0, 0.88f, -0.31f), new Vector3(0.36f, 0.24f, 0.02f), Mat(0x9a9a9a), new Vector3(-15, 0, 0));
                p._apron.gameObject.SetActive(false); p._cup.gameObject.SetActive(false); p._laptop.gameObject.SetActive(false);
                return p;
            }

            public void Dress(uint shirt, uint skin, uint hair, bool tall, bool apron = false)
            {
                _shirt.sharedMaterial = Mat(shirt); _head.sharedMaterial = Mat(skin); _hair.sharedMaterial = Mat(hair);
                Root.transform.localScale = Vector3.one * (tall ? 1f : 0.93f);
                _apron.gameObject.SetActive(apron);
            }

            bool _hasLaptop;
            public void Laptop(bool on) => _hasLaptop = on;

            public void Place(Vector3 pos, Vector3 face, bool seated, bool holding)
            {
                var t = Root.transform;
                if (!_placed) { _pos = pos; _placed = true; }
                var move = pos - _pos;
                _pos = Vector3.Lerp(_pos, pos, 1f - Mathf.Exp(-Time.deltaTime * 12f));
                if (move.sqrMagnitude > 0.0004f) { _bob += Time.deltaTime * 12f; if (!seated) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(new Vector3(-move.x, 0, -move.z)), Time.deltaTime * 10f); }
                if (seated && face.sqrMagnitude > 0.001f) t.rotation = Quaternion.LookRotation(new Vector3(-face.x, 0, -face.z));
                float y = seated ? -0.12f : Mathf.Abs(Mathf.Sin(_bob)) * 0.04f;
                t.position = _pos + Vector3.up * y;
                _cup.gameObject.SetActive(holding && !(seated && _hasLaptop));
                _laptop.gameObject.SetActive(seated && _hasLaptop);
            }
        }
    }

    public sealed class ItemPick : MonoBehaviour { public int Uid; }
}
