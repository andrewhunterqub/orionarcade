using System.Collections.Generic;
using UnityEngine;
using static Orion.LetsOpenA.View.ModelKit;

namespace Orion.LetsOpenA.View
{
    /// A premises in 3D (series tasks E12c-d): the room, the shopfront and the street, the furniture, the
    /// placement ghost and selection. A game subclasses it to draw its own people and supply its own models.
    public abstract class PremisesView : MonoBehaviour
    {
        public CameraRig Rig;
        protected PremisesState S;
        protected Transform RoomRoot, ItemRoot, PeopleRoot;
        Transform _room => RoomRoot;
        Transform _items => ItemRoot;
        Light _sun;
        string _roomKey;
        readonly Dictionary<int, GameObject> _itemGo = new Dictionary<int, GameObject>();
        readonly Dictionary<int, string> _itemKey = new Dictionary<int, string>();
        GameObject _ghost; Renderer _ghostR;
        GameObject _sel;

        /// Shopfront colours: the awning stripes, the window frames and the glow of the sign.
        public uint Awning = 0x3D8A7A, AwningStripe = 0xf2ead8, Frame = 0x2b3a36, SignGlow = 0xf2cd96;

        public static T Create<T>(CameraRig rig) where T : PremisesView
        {
            var go = new GameObject("World");
            var v = go.AddComponent<T>();
            v.Rig = rig;
            v.RoomRoot = new GameObject("Room").transform; v.RoomRoot.SetParent(go.transform);
            v.ItemRoot = new GameObject("Items").transform; v.ItemRoot.SetParent(go.transform);
            v.PeopleRoot = new GameObject("People").transform; v.PeopleRoot.SetParent(go.transform);
            var sun = new GameObject("Sun"); sun.transform.SetParent(go.transform);
            v._sun = sun.AddComponent<Light>();
            v._sun.type = LightType.Directional; v._sun.shadows = LightShadows.Soft; v._sun.shadowStrength = 0.5f;
            v._sun.intensity = 1.05f; v._sun.color = new Color(1f, 0.97f, 0.92f);
            sun.transform.rotation = Quaternion.Euler(55f, -30f, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.68f, 0.68f, 0.7f);
            rig.Cam.backgroundColor = new Color(0.80f, 0.86f, 0.88f);
            rig.Cam.clearFlags = CameraClearFlags.SolidColor;
            return v;
        }

        /// Shows a (new) save: everything is rebuilt from it.
        public void BindState(PremisesState s)
        {
            S = s;
            foreach (var kv in _itemGo) DestroyModel(kv.Value);
            _itemGo.Clear(); _itemKey.Clear();
            _roomKey = null;
            ClearPeople();
        }

        protected virtual void LateUpdate()
        {
            if (S == null) return;
            SyncRoom();
            SyncItems();
            SyncPeople();
        }

        /// The model for an item: the game's own, or the shared furniture library.
        protected virtual GameObject BuildModel(ItemDef d)
        {
            var root = new GameObject(d.Id);
            if (!FurnitureLibrary.TryBuild(root.transform, d))
                Box(root.transform, 0, 0.4f, 0, Mathf.Max(0.1f, d.W - 0.1f), 0.8f, Mathf.Max(0.1f, d.H - 0.1f), M(d.Color));
            if (MergeMeshes) Merge(root);
            return root;
        }

        /// One collider on the root over the footprint, so clicks pick the item.
        public static void PickCollider(GameObject root, ItemDef d)
        {
            float top = 0.05f;
            foreach (var r in root.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y - root.transform.position.y);
            var bc = root.AddComponent<BoxCollider>();
            bc.size = new Vector3(Mathf.Max(0.1f, d.W), top, Mathf.Max(0.1f, d.H));
            bc.center = new Vector3(0, top * 0.5f, 0);
        }

        /// Anything else that should rebuild the room when it changes (e.g. the premises' name).
        protected virtual string RoomKey => "";
        protected abstract void SyncPeople();
        protected abstract void ClearPeople();

        public static Vector3 ItemCentre(PlacedItem it)
        {
            var d = Catalog.Item(it.id);
            Layout.Size(d, it.rot, out int w, out int h);
            return new Vector3(it.x + (w - 1) / 2f, 0, it.y + (h - 1) / 2f);
        }

        // =====================================================================================
        //  Room
        // =====================================================================================

        protected virtual void SyncRoom()
        {
            var s = S;
            string key = $"{s.gridW}x{s.gridH}|{s.floor}|{s.wall}|{s.doorX}|{RoomKey}";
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
            var frame = M(Frame);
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
            var awning = M(Awning); var stripe = M(AwningStripe);
            for (int x = 0; x < w; x++) Box(_room, x, 1.32f, fz - 0.5f, 1f, 0.05f, 0.8f, (x & 1) == 0 ? awning : stripe);
            Box(_room, s.doorX, 1.7f, fz - 0.05f, 2.4f, 0.4f, 0.08f, M(0x2b1d14));
            Box(_room, s.doorX, 1.7f, fz - 0.1f, 2.0f, 0.22f, 0.02f, Glow(SignGlow, 0.5f));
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
            foreach (var it in S.items)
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
                go = BuildModel(d);
                if (go.GetComponent<Collider>() == null) PickCollider(go, d);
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
            var it = S.Item(uid);
            if (it == null) return;
            var d = Catalog.Item(it.id);
            Layout.Size(d, it.rot, out int w, out int h);
            _sel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(_sel.GetComponent<Collider>());
            _sel.transform.position = ItemCentre(it) + Vector3.up * 0.03f;
            _sel.transform.localScale = new Vector3(w + 0.1f, 0.04f, h + 0.1f);
            _sel.GetComponent<Renderer>().sharedMaterial = Glow(0xffd166, 0.7f);
        }

    }

    public sealed class ItemPick : MonoBehaviour { public int Uid; }
}
