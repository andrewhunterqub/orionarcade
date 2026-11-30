using System.Collections.Generic;
using Loab.Sim;
using UnityEngine;
using Orion.LetsOpenA.View;

namespace Loab.Game
{
    /// <summary>Character marker so clicks on a body resolve to the customer/staff it belongs to.</summary>
    public sealed class AgentTag : MonoBehaviour { public Customer Customer; public StaffAgent Staff; }
    public sealed class ItemTag : MonoBehaviour { public int Uid; }
    public sealed class IncidentTag : MonoBehaviour { public int Id; }

    /// <summary>Renders the Game state: room, furniture, people, mess. Reads the sim; never changes it.</summary>
    public sealed class WorldView : MonoBehaviour
    {
        Sim.Game _g;
        Transform _roomRoot, _itemRoot, _agentRoot, _fxRoot;
        readonly List<Renderer> _floorTiles = new List<Renderer>();
        readonly List<(Transform t, int side, Transform cap)> _walls = new List<(Transform, int, Transform)>();
        readonly Dictionary<int, GameObject> _items = new Dictionary<int, GameObject>();
        readonly Dictionary<int, string> _itemKey = new Dictionary<int, string>();
        readonly Dictionary<Customer, CharView> _customers = new Dictionary<Customer, CharView>();
        readonly Dictionary<StaffAgent, CharView> _staff = new Dictionary<StaffAgent, CharView>();
        readonly Dictionary<int, GameObject> _incidents = new Dictionary<int, GameObject>();
        readonly List<CharView> _pool = new List<CharView>();
        readonly List<Light> _lights = new List<Light>();
        Light _sun;
        float _power = 1f;
        string _floorKey, _wallKey;
        public static Vector3 SignPos(GameState s) => new Vector3(s.doorX + 0.85f, 2.35f, -0.82f);
        GameObject _ghost, _selectFrame;
        string _ghostId;
        bool _ghostOk;
        public CameraRig Rig;
        Service _lastSvc;
        readonly List<CharView> _idleStaff = new List<CharView>();
        CharView _performer;
        Light _spot;
        Vector3 _stagePos;
        bool _eventLive;

        public static WorldView Create(Sim.Game g, CameraRig rig)
        {
            var go = new GameObject("World");
            var w = go.AddComponent<WorldView>();
            w.Rig = rig;
            w._roomRoot = new GameObject("Room").transform; w._roomRoot.SetParent(go.transform);
            w._itemRoot = new GameObject("Items").transform; w._itemRoot.SetParent(go.transform);
            w._agentRoot = new GameObject("People").transform; w._agentRoot.SetParent(go.transform);
            w._fxRoot = new GameObject("Fx").transform; w._fxRoot.SetParent(go.transform);
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(go.transform);
            w._sun = sunGo.AddComponent<Light>();
            w._sun.type = LightType.Directional;
            w._sun.shadows = LightShadows.Soft;
            w._sun.shadowStrength = 0.55f;
            sunGo.transform.rotation = Quaternion.Euler(55f, -30f, 0);
            w.Bind(g);
            return w;
        }

        public void Bind(Sim.Game g)
        {
            _g = g;
            foreach (Transform c in _roomRoot) Destroy(c.gameObject);
            foreach (var kv in _items) ModelFactory.DestroyModel(kv.Value);
            _items.Clear(); _itemKey.Clear(); _floorTiles.Clear(); _walls.Clear(); _facadeSkins.Clear(); _posterSpots.Clear(); _aboardPos = new Vector3(float.NaN, 0, 0);
            _lights.Clear(); _wearBand.Clear();
            ClearAgents();
            _floorKey = _wallKey = null;
            BuildRoom();
            SyncItems();
        }

        // =====================================================================================
        //  Room
        // =====================================================================================

        // Visual brief palette (section 7.2): the frame never changes with the bar's theme.
        const uint FoamBoard = 0xFBE3CF, PlinthWood = 0x4A3326, Pavement = 0xCFC7BB, Kerb = 0xB3AA9C, WhiteCard = 0xF4F1EC, CardShade = 0xDAD4CA;
        static readonly Color StudioDayTop = new Color32(0xD9, 0xE3, 0xEA, 255), StudioDayFloor = new Color32(0x9F, 0xB2, 0xC0, 255);
        static readonly Color StudioNightTop = new Color32(0x2A, 0x34, 0x40, 255), StudioNightFloor = new Color32(0x14, 0x1A, 0x21, 255);

        Renderer _studioFloor;
        static Material _studioMat;
        Light _fill;
        float _night, _nightStart = -99f;
        bool _wasService;
        readonly List<Light> _practical = new List<Light>();

        /// First-person quality test (Monday): textured floors and walls, and sharper, longer shadows with the bar's
        /// own lamps casting soft shadows, only while walking. Off on machines that have already dropped quality.
        public static bool WalkDetail = true;
        bool _walkLit; ShadowResolution _shRes; float _shDist; int _shCasc, _pxLights;

        // ---- Wear decals (owner idea, Monday): multiply quads for dirt, stains, cracks, scuffs and rings ----
        Transform _decalRoot;
        static MaterialPropertyBlock _decalMpb;

        void Decal(Decals.Kind k, Vector3 pos, Quaternion rot, Vector2 size, float strength, Vector2? tiling = null)
        {
            var mat = Decals.Mat(k);
            if (mat == null || strength <= 0.02f) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Decal_" + k;
            q.transform.SetParent(_decalRoot, false);
            q.transform.localPosition = pos; q.transform.localRotation = rot; q.transform.localScale = new Vector3(size.x, size.y, 1);
            var rd = q.GetComponent<Renderer>();
            rd.sharedMaterial = mat; rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rd.receiveShadows = false;
            if (_decalMpb == null) _decalMpb = new MaterialPropertyBlock();
            _decalMpb.Clear(); _decalMpb.SetFloat("_Strength", Mathf.Clamp01(strength));
            if (tiling.HasValue) _decalMpb.SetVector("_MainTex_ST", new Vector4(tiling.Value.x, tiling.Value.y, 0, 0));
            rd.SetPropertyBlock(_decalMpb);
        }

        /// Lays the decals for the bar as it is now: dirtier bars get more, worn tables get rings and scratches.
        void BuildWearDecals()
        {
            if (_decalRoot != null) Destroy(_decalRoot.gameObject);
            _decalRoot = new GameObject("WearDecals").transform;
            _decalRoot.SetParent(_roomRoot, false);
            var s = _g.S;
            float w = s.gridW, h = s.gridH, grime = Mathf.Clamp01((100f - s.cleanliness) / 70f);
            var r = new System.Random((int)(s.seed % 100000) + s.day);
            float Rand() => (float)r.NextDouble();
            var flat = Quaternion.Euler(90, 0, 0);
            // Grime along the skirting of every wall, inside: worse in a dirty bar, never quite gone.
            float gs = 0.25f + 0.55f * grime;
            Decal(Decals.Kind.Grime, new Vector3((w - 1) / 2f, 0.2f, h - 0.5f - 0.01f), Quaternion.identity, new Vector2(w, 0.4f), gs, new Vector2(w / 2f, 1));
            Decal(Decals.Kind.Grime, new Vector3(-0.5f + 0.01f, 0.2f, (h - 1) / 2f), Quaternion.Euler(0, 90, 0), new Vector2(h, 0.4f), gs, new Vector2(h / 2f, 1));
            Decal(Decals.Kind.Grime, new Vector3(w - 0.5f - 0.01f, 0.2f, (h - 1) / 2f), Quaternion.Euler(0, -90, 0), new Vector2(h, 0.4f), gs, new Vector2(h / 2f, 1));
            Decal(Decals.Kind.Grime, new Vector3((w - 1) / 2f, 0.2f, -0.5f + 0.01f), Quaternion.Euler(0, 180, 0), new Vector2(w, 0.4f), gs, new Vector2(w / 2f, 1));
            // Sticky stains on the floor: by the bar counters and the tables, more when it's grubby.
            var spots = new List<Vector3>();
            foreach (var it in s.items)
            {
                var d = Content.Item(it.id);
                if (d == null) continue;
                if (d.Fn == ItemFn.BarCounter || d.Fn == ItemFn.Seat) spots.Add(ItemCentre(it));
            }
            int stains = Mathf.RoundToInt(2 + grime * 14);
            for (int i = 0; i < stains && spots.Count > 0; i++)
            {
                var c = spots[r.Next(spots.Count)] + new Vector3(Rand() * 2.4f - 1.2f, 0, Rand() * 2.4f - 1.2f);
                if (c.x < -0.3f || c.z < -0.3f || c.x > w - 0.7f || c.z > h - 0.7f) continue;
                float sz = 0.35f + Rand() * 0.55f;
                Decal(Decals.Kind.Stain, new Vector3(c.x, 0.004f + i * 0.0004f, c.z), flat * Quaternion.Euler(0, 0, Rand() * 360f), new Vector2(sz, sz), 0.45f + 0.45f * grime);
            }
            // Cracks up the plaster and scuffs at knee height: a lived-in room, more so when the furniture's worn.
            float avgWear = 0; foreach (var it in s.items) avgWear += it.wear; avgWear = s.items.Count > 0 ? avgWear / s.items.Count : 0;
            int cracks = 1 + Mathf.RoundToInt(avgWear / 30f);
            for (int i = 0; i < cracks; i++)
            {
                float x = 0.5f + Rand() * (w - 2);
                Decal(Decals.Kind.Crack, new Vector3(x, 1.6f + Rand() * 0.8f, h - 0.5f - 0.012f), Quaternion.Euler(0, 0, Rand() * 40f - 20f), new Vector2(0.7f, 0.9f), 0.7f);
            }
            for (int i = 0; i < 3 + Mathf.RoundToInt(grime * 5); i++)
            {
                bool left = Rand() < 0.5f; float z = 0.5f + Rand() * (h - 2);
                Decal(Decals.Kind.Scuff, new Vector3(left ? -0.5f + 0.012f : w - 0.5f - 0.012f, 0.35f + Rand() * 0.5f, z), Quaternion.Euler(0, left ? 90 : -90, 0), new Vector2(0.9f, 0.5f), 0.5f + 0.4f * grime);
            }
            // Glass rings and scratches on worn table and bar tops (laid just above the top of the model).
            foreach (var it in s.items)
            {
                if (it.wear < 35 || !_items.TryGetValue(it.uid, out var go) || go == null) continue;
                var d = Content.Item(it.id);
                bool top = d.Fn == ItemFn.BarCounter || it.id.Contains("table");
                if (!top) continue;
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                // The working surface only: the highest part below 1.3 m (a bar's back shelving would otherwise lift the rings to the ceiling).
                Bounds b = default; bool any = false;
                foreach (var rr in rs)
                {
                    if (rr.sharedMaterial == _haloMat || rr.bounds.max.y > _roomRoot.position.y + 1.3f) continue;
                    if (!any || rr.bounds.max.y > b.max.y - 0.02f) { if (!any || rr.bounds.max.y > b.max.y + 0.02f) b = rr.bounds; else b.Encapsulate(rr.bounds); any = true; }
                }
                if (!any) continue;
                var local = _roomRoot.InverseTransformPoint(new Vector3(b.center.x, b.max.y + 0.003f, b.center.z));
                Decal(Decals.Kind.Rings, local, flat, new Vector2(b.size.x * 0.8f, b.size.z * 0.8f), Mathf.Clamp01((it.wear - 30f) / 60f) * 0.9f);
            }
        }

        readonly Dictionary<Renderer, Material[]> _flatMats = new Dictionary<Renderer, Material[]>();

        /// Furniture and the bar get wood, metal, brass and fabric while walking; their flat materials come back after.
        void DetailItem(GameObject go, bool on)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r.sharedMaterial == _haloMat) continue;
                if (on)
                {
                    if (_flatMats.ContainsKey(r)) continue;
                    var flat = r.sharedMaterials;
                    _flatMats[r] = flat;
                    var mats = new Material[flat.Length];
                    for (int i = 0; i < flat.Length; i++) mats[i] = SurfaceDetail.ForPart(flat[i]);
                    r.sharedMaterials = mats;
                }
                else if (_flatMats.TryGetValue(r, out var flat)) r.sharedMaterials = flat;
            }
        }

        public void SetWalkQuality(bool on)
        {
            if (on == _walkLit) return;
            _walkLit = on;
            if (on)
            {
                _shRes = QualitySettings.shadowResolution; _shDist = QualitySettings.shadowDistance; _shCasc = QualitySettings.shadowCascades; _pxLights = QualitySettings.pixelLightCount;
                QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
                QualitySettings.shadowDistance = 30f;
                QualitySettings.shadowCascades = 2;
                QualitySettings.pixelLightCount = Mathf.Max(_pxLights, 8);
                foreach (var l in _practical) if (l != null) { l.shadows = LightShadows.Soft; l.shadowStrength = 0.7f; }
                _sun.shadowStrength = 0.8f;
                foreach (var go in _items.Values) DetailItem(go, true);
                BuildWearDecals();
            }
            else
            {
                QualitySettings.shadowResolution = _shRes; QualitySettings.shadowDistance = _shDist; QualitySettings.shadowCascades = _shCasc; QualitySettings.pixelLightCount = _pxLights;
                foreach (var l in _practical) if (l != null) l.shadows = LightShadows.None;
                foreach (var go in _items.Values) DetailItem(go, false);
                if (_decalRoot != null) { Destroy(_decalRoot.gameObject); _decalRoot = null; }
                _flatMats.Clear();
            }
        }
        bool _practicalDirty = true;
        public static Vector3 PlaquePos(GameState s) => new Vector3((s.gridW - 1) / 2f, -0.36f, -3.17f);

        // Beer garden (task O1): a lawn on a plinth extension behind the back wall, picnic benches and festoon lights.
        void BuildGarden(Transform st, float w, float maxZ)
        {
            float z0 = maxZ, depth = 3.2f, cx = (w - 1) / 2f;
            Part(st, PrimitiveType.Cube, new Vector3(cx, -0.38f, z0 + depth / 2f), new Vector3(w + 2.5f, 0.7f, depth), ModelFactory.Mat(PlinthWood));
            Part(st, PrimitiveType.Cube, new Vector3(cx, -0.02f, z0 + depth / 2f), new Vector3(w + 2.48f, 0.04f, depth - 0.02f), ModelFactory.Mat(0x7fb069));
            // Low fence along the back
            Part(st, PrimitiveType.Cube, new Vector3(cx, 0.35f, z0 + depth - 0.1f), new Vector3(w + 2.4f, 0.7f, 0.06f), ModelFactory.Mat(0x8a6a42));
            var wood = ModelFactory.Mat(0xc9a26b);
            for (int i = 0; i < 3; i++)
            {
                float x = cx - w * 0.3f + i * w * 0.3f, z = z0 + 1.5f;
                Part(st, PrimitiveType.Cube, new Vector3(x, 0.72f, z), new Vector3(1.8f, 0.06f, 0.7f), wood);
                Part(st, PrimitiveType.Cube, new Vector3(x, 0.42f, z - 0.55f), new Vector3(1.8f, 0.05f, 0.25f), wood);
                Part(st, PrimitiveType.Cube, new Vector3(x, 0.42f, z + 0.55f), new Vector3(1.8f, 0.05f, 0.25f), wood);
                Part(st, PrimitiveType.Cube, new Vector3(x - 0.7f, 0.36f, z), new Vector3(0.08f, 0.72f, 1.3f), wood);
                Part(st, PrimitiveType.Cube, new Vector3(x + 0.7f, 0.36f, z), new Vector3(0.08f, 0.72f, 1.3f), wood);
                // Parasol
                Part(st, PrimitiveType.Cylinder, new Vector3(x, 1.3f, z), new Vector3(0.05f, 0.6f, 0.05f), ModelFactory.Mat(0xeeeeee));
                Part(st, PrimitiveType.Cylinder, new Vector3(x, 1.95f, z), new Vector3(1.6f, 0.04f, 1.6f), ModelFactory.Mat(i % 2 == 0 ? 0x2a9d8fu : 0xe76f51u));
            }
            // Festoon lights strung across the garden
            var glow = ModelFactory.Glow(0xFFD27A, 2f);
            for (int i = 0; i <= 10; i++)
            {
                float x = cx - w / 2f - 0.8f + i * (w + 1.6f) / 10f;
                float sag = Mathf.Sin(i / 10f * Mathf.PI) * 0.35f;
                Part(st, PrimitiveType.Sphere, new Vector3(x, 2.5f - sag, z0 + 2.6f), new Vector3(0.12f, 0.12f, 0.12f), glow);
                Halo(st, new Vector3(x, 2.5f - sag, z0 + 2.6f), 0.7f, 0xFFD27A, 0.8f);
            }
        }

        void BuildRoom()
        {
            var s = _g.S;
            // Everything that never moves goes under one root and is statically batched at the end.
            var st = new GameObject("Static").transform;
            st.SetParent(_roomRoot);
            _staticRoot = st;
            for (int x = 0; x < s.gridW; x++)
                for (int y = 0; y < s.gridH; y++)
                {
                    var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(tile.GetComponent<Collider>());
                    tile.transform.SetParent(st);
                    tile.transform.localPosition = new Vector3(x, -0.05f, y);
                    tile.transform.localScale = new Vector3(1f, 0.1f, 1f);
                    _floorTiles.Add(tile.GetComponent<Renderer>());
                }
            float w = s.gridW, h = s.gridH, wallH = 3f, t = 0.25f;
            float dx = s.doorX;
            AddWall(new Vector3((dx - 0.5f - 0.5f) / 2f - 0.25f, wallH / 2, -0.5f - t / 2), new Vector3(dx + t, wallH, t), 0);
            AddWall(new Vector3((dx + 0.5f + w - 0.5f) / 2f + 0.125f, wallH / 2, -0.5f - t / 2), new Vector3(w - dx - 1 + t, wallH, t), 0);
            AddWall(new Vector3(dx, wallH - 0.4f, -0.5f - t / 2), new Vector3(1f, 0.8f, t), 0); // lintel over the door
            AddWall(new Vector3((w - 1) / 2f, wallH / 2, h - 0.5f + t / 2), new Vector3(w + t * 2, wallH, t), 2);
            AddWall(new Vector3(-0.5f - t / 2, wallH / 2, (h - 1) / 2f), new Vector3(t, wallH, h), 1);
            AddWall(new Vector3(w - 0.5f + t / 2, wallH / 2, (h - 1) / 2f), new Vector3(t, wallH, h), 3);

            // ---- The plinth (brief 9.1): the model's base, one unit beyond the footprint, with pavement in front.
            float minX = -1.75f, maxX = w + 0.75f, minZ = -3.15f, maxZ = h + 0.75f;
            var pc = new Vector3((minX + maxX) / 2f, 0, (minZ + maxZ) / 2f);
            var pz = new Vector3(maxX - minX, 0, maxZ - minZ);
            _plinth = Part(st, PrimitiveType.Cube, new Vector3(pc.x, -0.38f, pc.z), new Vector3(pz.x, 0.7f, pz.z), ModelFactory.Mat(PlinthWood)).GetComponent<Renderer>();
            _rainBox = new Bounds(new Vector3(pc.x, 2.5f, pc.z), new Vector3(pz.x, 5f, pz.z));
            Part(st, PrimitiveType.Cube, new Vector3(pc.x, -0.025f, pc.z), new Vector3(pz.x - 0.02f, 0.03f, pz.z - 0.02f), ModelFactory.Mat(Pavement));
            Part(st, PrimitiveType.Cube, new Vector3(pc.x, -0.0f, minZ + 0.18f), new Vector3(pz.x - 0.02f, 0.05f, 0.14f), ModelFactory.Mat(Kerb));
            // Foam-board trim where the model's ground meets the plinth
            Part(st, PrimitiveType.Cube, new Vector3(pc.x, -0.035f, minZ - 0.005f), new Vector3(pz.x + 0.02f, 0.05f, 0.03f), ModelFactory.Mat(FoamBoard));
            // Name plaque on the front (cream card on a darker mount)
            _plaqueMount = Part(st, PrimitiveType.Cube, new Vector3(pc.x, -0.36f, minZ - 0.01f), new Vector3(3.6f, 0.46f, 0.03f), ModelFactory.Mat(0x2b1d14)).GetComponent<Renderer>();
            _plaqueCard = Part(st, PrimitiveType.Cube, new Vector3(pc.x, -0.36f, minZ - 0.025f), new Vector3(3.4f, 0.36f, 0.02f), ModelFactory.Mat(0xFFF1C9)).GetComponent<Renderer>();
            _plinthTier = -1;

            // ---- Studio (brief 9.3): seamless floor that catches the plinth's soft shadow.
            var studio = Part(st, PrimitiveType.Cube, new Vector3(pc.x, -0.78f, pc.z), new Vector3(400f, 0.05f, 400f), ModelFactory.Mat(0x9FB2C0));
            _studioFloor = studio.GetComponent<Renderer>();
            if (_studioMat == null) _studioMat = new Material(ModelFactory.Mat(0x9FB2C0));
            _studioFloor.sharedMaterial = _studioMat;

            // ---- Neighbouring buildings as white-card massing models (brief 9.2)
            if (s.gridW + Sim.Game.ExpandCols <= Sim.Game.MaxWidth)
            {
                RightMassCentre = new Vector3(maxX + 0.2f + Sim.Game.ExpandCols / 2f, 0, (h - 1) / 2f + 0.5f); RightMassSize = new Vector3(Sim.Game.ExpandCols - 0.4f, 2.9f, h + 0.6f);
            }
            else
            {
                RightMassCentre = new Vector3(maxX + 4.6f, 0, (h - 1) / 2f + 1.2f); RightMassSize = new Vector3(5f, 2.8f, h);
            }
            Massing(RightMassCentre, RightMassSize, dx);
            Massing(new Vector3((w - 1) / 2f - 2f, 0, maxZ + 4.2f + (s.garden ? 3.4f : 0f)), new Vector3(9f, 2.4f, 4.5f), dx);
            if (s.garden) BuildGarden(st, w, maxZ);
            BuildPrestige(st, s, w, h, maxZ);
            BuildLateFunctionRooms(st, s);

            // ---- Pavement furniture
            Part(st, PrimitiveType.Cube, new Vector3(dx, 0.005f, -0.25f), new Vector3(0.9f, 0.02f, 0.5f), ModelFactory.Mat(0xA8573A));
            Part(st, PrimitiveType.Cylinder, new Vector3(dx - 3f, 1.4f, -2.6f), new Vector3(0.12f, 1.4f, 0.12f), ModelFactory.Mat(0x2b2b2b));
            Part(st, PrimitiveType.Sphere, new Vector3(dx - 3f, 2.9f, -2.6f), new Vector3(0.4f, 0.4f, 0.4f), ModelFactory.Glow(0xFFD27A, 2f));
            Halo(st, new Vector3(dx - 3f, 2.9f, -2.6f), 1.8f, 0xFFD27A);
            // The pub sign on its post (brief 7.1), in the chosen style (street front): a hanging board, a
            // gilt-edged board on a scrolled bracket, or a neon sign in a dark box.
            Part(st, PrimitiveType.Cube, new Vector3(dx + 1.4f, 1.5f, -0.75f), new Vector3(0.1f, 3f, 0.1f), ModelFactory.Mat(0x2b1b10));
            Part(st, PrimitiveType.Cube, new Vector3(dx + 1.0f, 2.95f, -0.75f), new Vector3(0.9f, 0.08f, 0.08f), ModelFactory.Mat(0x2b1b10));
            uint board = s.signColor != 0 ? s.signColor : 0x3D8A7Au; // frontage (owner request)
            if (s.signStyle == 2)
            {
                uint neon = s.neonColor != 0 ? s.neonColor : Sim.Frontage.Neons[0];
                Part(st, PrimitiveType.Cube, new Vector3(dx + 0.85f, 2.35f, -0.75f), new Vector3(1.6f, 0.9f, 0.12f), ModelFactory.Mat(0x141414));
                var g = ModelFactory.Glow(neon, 2.6f);
                Part(st, PrimitiveType.Cube, new Vector3(dx + 0.85f, 2.75f, -0.82f), new Vector3(1.45f, 0.04f, 0.03f), g);
                Part(st, PrimitiveType.Cube, new Vector3(dx + 0.85f, 1.95f, -0.82f), new Vector3(1.45f, 0.04f, 0.03f), g);
                Part(st, PrimitiveType.Cube, new Vector3(dx + 0.15f, 2.35f, -0.82f), new Vector3(0.04f, 0.82f, 0.03f), g);
                Part(st, PrimitiveType.Cube, new Vector3(dx + 1.55f, 2.35f, -0.82f), new Vector3(0.04f, 0.82f, 0.03f), g);
                Halo(st, new Vector3(dx + 0.85f, 2.35f, -0.9f), 1.6f, neon, 0.7f);
            }
            else
            {
                bool gilt = s.signStyle == 1;
                uint trim = gilt ? 0xD4AF37u : 0xFFF1C9u;
                float bw = gilt ? 1.7f : 1.5f, bh = gilt ? 0.95f : 0.85f;
                Part(st, PrimitiveType.Cube, new Vector3(dx + 0.85f, 2.35f, -0.75f), new Vector3(bw, bh, 0.06f), ModelFactory.Mat(board));
                Part(st, PrimitiveType.Cube, new Vector3(dx + 0.85f, 2.35f, -0.79f), new Vector3(bw - 0.12f, bh - 0.12f, 0.02f), ModelFactory.Mat(trim));
                Part(st, PrimitiveType.Cube, new Vector3(dx + 0.85f, 2.35f, -0.8f), new Vector3(bw - 0.18f, bh - 0.18f, 0.02f), ModelFactory.Mat(board));
                if (gilt)
                {
                    // A scrolled iron bracket and a lamp lighting the board.
                    Part(st, PrimitiveType.Cylinder, new Vector3(dx + 1.0f, 3.05f, -0.75f), new Vector3(0.22f, 0.02f, 0.22f), ModelFactory.Mat(0x2b2b2b)).transform.localRotation = Quaternion.Euler(90, 0, 0);
                    var lp = new Vector3(dx + 0.85f, 3.0f, -1.05f);
                    Part(st, PrimitiveType.Cube, lp, new Vector3(0.18f, 0.06f, 0.12f), ModelFactory.Glow(0xFFD27A, 2f));
                    Halo(st, lp + Vector3.down * 0.3f, 1.1f, 0xFFD27A, 0.5f);
                }
            }
            BuildStreetFront(st, s, dx, minX, maxX, w);
            // An awning over the front window, left of the door (the pub sign hangs to its right): alternating
            // stripes, tilted down towards the street.
            if (s.awningColor != 0)
            {
                var aw = new GameObject("Awning").transform;
                aw.SetParent(st, false);
                aw.localPosition = new Vector3(Mathf.Max(0.8f, dx - 2.1f), 2.45f, -1.05f);
                aw.localRotation = Quaternion.Euler(-22f, 0, 0);
                for (int k = 0; k < 6; k++)
                    Part(aw, PrimitiveType.Cube, new Vector3(-1.05f + k * 0.42f, 0, 0), new Vector3(0.42f, 0.04f, 0.7f), ModelFactory.Mat(k % 2 == 0 ? s.awningColor : 0xF5F1E8u));
                Part(aw, PrimitiveType.Cube, new Vector3(0, -0.08f, -0.34f), new Vector3(2.52f, 0.16f, 0.03f), ModelFactory.Mat(s.awningColor)); // valance
                // Two poles down to the pavement, so it reads as a canopy even when the front wall is cut away.
                float ax = Mathf.Max(0.8f, dx - 2.1f);
                foreach (float px in new[] { ax - 1.2f, ax + 1.2f })
                    Part(st, PrimitiveType.Cylinder, new Vector3(px, 1.15f, -1.36f), new Vector3(0.05f, 1.15f, 0.05f), ModelFactory.Mat(0x2b2b2b));
            }
            // Planters either side of the door, in the chosen style (street front).
            foreach (var px in new[] { dx - 1.4f, dx + 2.6f })
            {
                if (s.planterStyle == 0 || px < minX + 0.4f || px > maxX - 0.4f) continue;
                if (s.planterStyle == 3)
                {
                    // An olive tree in a round terracotta pot.
                    Part(st, PrimitiveType.Cylinder, new Vector3(px, 0.22f, -1.15f), new Vector3(0.5f, 0.22f, 0.5f), ModelFactory.Mat(0xB5532E));
                    Part(st, PrimitiveType.Cylinder, new Vector3(px, 0.75f, -1.15f), new Vector3(0.06f, 0.35f, 0.06f), ModelFactory.Mat(0x6b5a45));
                    Part(st, PrimitiveType.Sphere, new Vector3(px, 1.2f, -1.15f), new Vector3(0.62f, 0.5f, 0.62f), ModelFactory.Mat(0x8A9A6B));
                    continue;
                }
                Part(st, PrimitiveType.Cube, new Vector3(px, 0.2f, -1.15f), new Vector3(0.7f, 0.4f, 0.45f), ModelFactory.Mat(0x8a5a3a));
                if (s.planterStyle == 2)
                {
                    // Flowers: a mound of green dotted with colour (seasonal: no blooms in winter).
                    Part(st, PrimitiveType.Sphere, new Vector3(px, 0.47f, -1.15f), new Vector3(0.62f, 0.22f, 0.38f), ModelFactory.Mat(0x4f8f4f));
                    if (s.Season != 1)
                    {
                        uint[] bl = { 0xE63946, 0xFFD166, 0xF4A261, 0xC77DFF, 0xFFFFFF };
                        for (int k = 0; k < 7; k++)
                            Part(st, PrimitiveType.Sphere, new Vector3(px - 0.27f + k * 0.09f, 0.56f + (k % 2) * 0.04f, -1.15f + ((k * 37) % 5 - 2) * 0.05f), Vector3.one * 0.09f, ModelFactory.Mat(bl[k % bl.Length]));
                    }
                    continue;
                }
                Part(st, PrimitiveType.Sphere, new Vector3(px - 0.15f, 0.5f, -1.15f), new Vector3(0.38f, 0.32f, 0.38f), ModelFactory.Mat(0x6CC070));
                Part(st, PrimitiveType.Sphere, new Vector3(px + 0.17f, 0.52f, -1.12f), new Vector3(0.34f, 0.36f, 0.34f), ModelFactory.Mat(0x5aab5e));
            }
            // Winter decorations (task Z8): a tree on the pavement and coloured bulbs strung from the lamp to the
            // sign. Not batched, so LateUpdate can show them only in winter.
            _festive = new GameObject("Festive").transform;
            _festive.SetParent(_roomRoot, false);
            {
                float tx = Mathf.Min(dx + 4.3f, maxX - 0.6f);
                Part(_festive, PrimitiveType.Cylinder, new Vector3(tx, 0.15f, -2.3f), new Vector3(0.18f, 0.15f, 0.18f), ModelFactory.Mat(0x6b4226));
                // Six narrowing tiers read as a cone (there's no cone primitive).
                float[] tiers = { 1.0f, 0.84f, 0.68f, 0.52f, 0.36f, 0.2f };
                for (int i = 0; i < tiers.Length; i++)
                    Part(_festive, PrimitiveType.Cylinder, new Vector3(tx, 0.42f + i * 0.24f, -2.3f), new Vector3(tiers[i], 0.11f, tiers[i]), ModelFactory.Mat(i % 2 == 0 ? 0x1f6b3a : 0x23784a));
                float topY = 0.42f + tiers.Length * 0.24f;
                Part(_festive, PrimitiveType.Sphere, new Vector3(tx, topY, -2.3f), new Vector3(0.16f, 0.16f, 0.16f), ModelFactory.Glow(0xFFD166, 2f));
                Halo(_festive, new Vector3(tx, topY, -2.3f), 0.8f, 0xFFD166, 0.8f);
                uint[] bauble = { 0xE63946, 0xFFD166, 0x4CC9F0, 0xF4A261 };
                for (int i = 0; i < 10; i++)
                {
                    int tier = i % 5;
                    float ang = i * 2.4f, r = tiers[tier] * 0.5f; // on the rim of the tier
                    Part(_festive, PrimitiveType.Sphere, new Vector3(tx + Mathf.Cos(ang) * r, 0.42f + tier * 0.24f - 0.04f, -2.3f + Mathf.Sin(ang) * r), Vector3.one * 0.09f, ModelFactory.Glow(bauble[i % 4], 1.2f));
                }
                // Bulbs from the lamp to the sign post.
                Vector3 a0 = new Vector3(dx - 3f, 2.6f, -2.6f), a1 = new Vector3(dx + 1.4f, 2.7f, -0.75f);
                for (int i = 1; i < 12; i++)
                {
                    float k = i / 12f;
                    var p = Vector3.Lerp(a0, a1, k) + Vector3.down * Mathf.Sin(k * Mathf.PI) * 0.35f;
                    Part(_festive, PrimitiveType.Sphere, p, Vector3.one * 0.09f, ModelFactory.Glow(bauble[i % 4], 1.8f));
                }
            }

            // City-wide weeks (stretch goal S8): bunting (rainbow for Pride) and Christmas market stalls,
            // shown by LateUpdate only while the week is on.
            _cityDress.Clear();
            foreach (var kind in new[] { "bunting", "pride", "market" })
            {
                var root = new GameObject("City_" + kind).transform;
                root.SetParent(_roomRoot, false);
                _cityDress[kind] = root;
                if (kind == "market")
                {
                    foreach (var (sx, col) in new[] { (dx - 5.2f, 0xC0392Bu), (dx + 6.3f, 0x1E8449u) }) // clear of the winter tree at dx + 4.3
                    {
                        if (sx < minX + 0.6f || sx > maxX - 0.6f) continue;
                        Part(root, PrimitiveType.Cube, new Vector3(sx, 0.45f, -2.3f), new Vector3(1.4f, 0.9f, 0.7f), ModelFactory.Mat(0x8a5a3a));       // counter
                        Part(root, PrimitiveType.Cube, new Vector3(sx - 0.65f, 1.1f, -2.3f), new Vector3(0.06f, 1.3f, 0.06f), ModelFactory.Mat(0x5a3a22));
                        Part(root, PrimitiveType.Cube, new Vector3(sx + 0.65f, 1.1f, -2.3f), new Vector3(0.06f, 1.3f, 0.06f), ModelFactory.Mat(0x5a3a22));
                        for (int k = 0; k < 4; k++) // striped awning
                            Part(root, PrimitiveType.Cube, new Vector3(sx - 0.56f + k * 0.375f, 1.78f, -2.3f), new Vector3(0.375f, 0.06f, 0.9f), ModelFactory.Mat(k % 2 == 0 ? col : 0xF5F1E8u));
                        for (int k = 0; k < 5; k++)
                            Part(root, PrimitiveType.Sphere, new Vector3(sx - 0.6f + k * 0.3f, 1.72f, -2.75f), Vector3.one * 0.07f, ModelFactory.Glow(0xFFD27A, 1.8f));
                    }
                    continue;
                }
                uint[] cols = kind == "pride" ? new[] { 0xE40303u, 0xFF8C00u, 0xFFED00u, 0x008026u, 0x004DFFu, 0x750787u }
                                              : new[] { 0xE63946u, 0xF1FAEEu, 0x457B9Du, 0xFFD166u };
                // Flags strung from the street lamp to the pub sign, then along the front of the building.
                var runs = new[] { (new Vector3(dx - 3f, 2.7f, -2.6f), new Vector3(dx + 1.4f, 2.9f, -0.75f)), (new Vector3(minX + 0.3f, 2.9f, -0.85f), new Vector3(maxX - 0.3f, 2.9f, -0.85f)) };
                int n = 0;
                foreach (var (a, b) in runs)
                {
                    int count = Mathf.Max(6, Mathf.RoundToInt(Vector3.Distance(a, b) / 0.45f));
                    for (int i = 0; i <= count; i++)
                    {
                        float k = i / (float)count;
                        var p = Vector3.Lerp(a, b, k) + Vector3.down * Mathf.Sin(k * Mathf.PI) * 0.3f;
                        var flag = Part(root, PrimitiveType.Cube, p + Vector3.down * 0.1f, new Vector3(0.16f, 0.2f, 0.01f), ModelFactory.Mat(cols[n++ % cols.Length]));
                        flag.transform.rotation = Quaternion.LookRotation(b - a) * Quaternion.Euler(0, 90, 45);
                    }
                }
            }

            var lampLight = new GameObject("StreetLamp").AddComponent<Light>();
            lampLight.transform.SetParent(_roomRoot);
            lampLight.transform.localPosition = new Vector3(dx - 3f, 2.6f, -2.6f);
            lampLight.type = LightType.Point; lampLight.range = 5; lampLight.intensity = 0f; lampLight.color = new Color(1f, 0.82f, 0.48f);
            _practicalLamp = lampLight;

            // Soft fill from behind the camera keeps characters readable in moody bars (brief 10.3)
            if (_fill == null)
            {
                _fill = new GameObject("Fill").AddComponent<Light>();
                _fill.type = LightType.Directional;
                _fill.shadows = LightShadows.None;
                _fill.color = new Color(1f, 0.93f, 0.85f);
                _fill.transform.SetParent(Rig.Cam.transform, false);
            }
            _practicalDirty = true;
            StaticBatchingUtility.Combine(st.gameObject);
        }

        Light _practicalLamp;
        Transform _festive; // winter decorations (task Z8)
        readonly Dictionary<string, Transform> _cityDress = new Dictionary<string, Transform>(); // city-wide weeks (S8)
        Transform _staticRoot;
        Renderer _plinth, _plaqueMount, _plaqueCard;
        int _plinthTier = -1;
        Bounds _rainBox;
        readonly List<Transform> _rain = new List<Transform>();
        bool _snowing;
        public bool EventLive => _eventLive;
        public Vector3 StagePos => _stagePos;

        // Plinth progression (brief 9.1): cardboard -> painted MDF -> stained oak -> walnut -> marble.
        static readonly uint[] PlinthColours = { 0xC8A47A, 0x8C9AAB, 0x7A4E2C, 0x4A3326, 0xE9E5DF };
        static readonly uint[] PlaqueCards = { 0xFFF1C9, 0xFFFFFF, 0xF3E3C0, 0xD4A64A, 0xE2B85C };
        static readonly uint[] PlaqueMounts = { 0x9C7B55, 0x5d6b7a, 0x3a2416, 0x2b1d14, 0x6b6b6b };

        void SyncPlinth()
        {
            int tier = Sim.Game.PlinthTier(_g.S.reputation);
            if (tier == _plinthTier || _plinth == null) return;
            _plinthTier = tier;
            _plinth.sharedMaterial = ModelFactory.Mat(PlinthColours[tier]);
            _plaqueMount.sharedMaterial = ModelFactory.Mat(PlaqueMounts[tier]);
            _plaqueCard.sharedMaterial = tier >= 3 ? ModelFactory.Glow(PlaqueCards[tier], 0.25f) : ModelFactory.Mat(PlaqueCards[tier]);
        }

        // Rain as fine clear threads falling onto the model (brief 13).
        void SyncRain()
        {
            bool wet = (_g.S.weather == "Rain" || _g.S.weather == "Storm") && _g.Phase != Phase.Report;
            int want = wet ? (_g.S.weather == "Storm" ? 140 : 80) : 0;
            // In winter the rain falls as snow (stretch goal S8): slow white flakes that drift.
            bool snow = _g.S.Season == 1;
            if (snow != _snowing)
            {
                _snowing = snow;
                var mat = snow ? ModelFactory.Mat(0xF4F7FB) : ModelFactory.Mat(0xBFD4E6);
                foreach (var t in _rain) { t.localScale = snow ? Vector3.one * 0.05f : new Vector3(0.012f, 0.32f, 0.012f); t.GetComponent<Renderer>().sharedMaterial = mat; }
            }
            if (_rain.Count < want)
            {
                var m = ModelFactory.Mat(0xBFD4E6);
                while (_rain.Count < want)
                {
                    var d = Part(_fxRoot, PrimitiveType.Cube, RandomRainPos(true), _snowing ? Vector3.one * 0.05f : new Vector3(0.012f, 0.32f, 0.012f), _snowing ? ModelFactory.Mat(0xF4F7FB) : m);
                    d.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _rain.Add(d.transform);
                }
            }
            for (int i = 0; i < _rain.Count; i++)
            {
                bool on = i < want;
                var t = _rain[i];
                if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
                if (!on) continue;
                var p = t.position;
                if (_snowing) { p.y -= Time.deltaTime * 1.1f; p.x += Mathf.Sin(Time.time * 1.3f + i) * Time.deltaTime * 0.3f; }
                else p.y -= Time.deltaTime * 9f;
                if (p.y < 0.05f) p = RandomRainPos(false);
                t.position = p;
            }
        }

        Vector3 RandomRainPos(bool anyHeight)
        {
            // Only outside the building: the model has no roof, but the rain shouldn't fall on the customers.
            var b = _rainBox;
            float w = _g.S.gridW, h = _g.S.gridH;
            for (int tries = 0; tries < 20; tries++)
            {
                float x = Random.Range(b.min.x, b.max.x), z = Random.Range(b.min.z, b.max.z);
                bool inside = x > -0.9f && x < w - 0.1f && z > -0.9f && z < h - 0.1f;
                if (!inside) return new Vector3(x, anyHeight ? Random.Range(0.1f, b.max.y) : b.max.y, z);
            }
            return new Vector3(b.min.x + 0.3f, b.max.y, b.min.z + 0.3f);
        }

        // Prestige builds made visible (owner decision D7a): a kitchen pass in the back wall, a terrace on the
        // roof of the building behind, and copper brewing tanks beside the bar.
        /// The rest of the street front (owner request): the door, window posters on the front wall's stub, an A-board,
        /// hanging baskets, lanterns either side of the door and festoon lights from the lamp post.
        void BuildStreetFront(Transform st, GameState s, float dx, float minX, float maxX, float w)
        {
            const float face = -0.785f; // just outside the front wall
            if (s.doorColor != 0)
            {
                // The door, swung open against the façade to the left of the doorway.
                var door = Part(st, PrimitiveType.Cube, new Vector3(dx - 0.5f - 0.45f, 1.0f, face - 0.03f), new Vector3(0.9f, 2.0f, 0.06f), ModelFactory.Mat(s.doorColor));
                Part(st, PrimitiveType.Cube, new Vector3(dx - 0.5f - 0.45f, 1.45f, face - 0.065f), new Vector3(0.6f, 0.7f, 0.01f), ModelFactory.Mat(0x9fc5d6)); // glass
                Part(st, PrimitiveType.Sphere, new Vector3(dx - 0.5f - 0.15f, 1.0f, face - 0.08f), Vector3.one * 0.07f, ModelFactory.Mat(0xD4AF37));        // handle
            }
            // Window posters at knee height on the outside of the front wall, so they show even when it's cut away.
            float[] slots = { dx - 2.4f, dx + 1.75f, dx - 3.15f, dx + 3.5f, dx - 3.9f, dx + 4.25f };
            int placed = 0;
            foreach (var id in s.posters)
            {
                var p = Sim.Frontage.Poster(id);
                if (p == null) continue;
                float x = float.NaN;
                for (int k = placed; k < slots.Length; k++)
                {
                    float c = slots[k];
                    bool onWall = (c > -0.5f && c < dx - 0.75f) || (c > dx + 0.75f && c < w - 0.75f);
                    if (onWall) { x = c; placed = k + 1; break; }
                }
                if (float.IsNaN(x)) break;
                Part(st, PrimitiveType.Cube, new Vector3(x, 0.4f, face), new Vector3(0.44f, 0.56f, 0.015f), ModelFactory.Mat(p.Color));
                Part(st, PrimitiveType.Cube, new Vector3(x, 0.55f, face - 0.01f), new Vector3(0.34f, 0.08f, 0.01f), ModelFactory.Mat(p.Ink)); // headline
                Part(st, PrimitiveType.Cube, new Vector3(x, 0.38f, face - 0.01f), new Vector3(0.26f, 0.04f, 0.01f), ModelFactory.Mat(p.Ink));
                Part(st, PrimitiveType.Cube, new Vector3(x, 0.28f, face - 0.01f), new Vector3(0.3f, 0.04f, 0.01f), ModelFactory.Mat(p.Ink));
                _posterSpots.Add((new Vector3(x, 0.4f, face - 0.02f), p.Label, p.Ink));
            }
            if (s.aboard)
            {
                // A chalkboard A-frame on the pavement: two boards leaning together.
                var ab = new GameObject("ABoard").transform; ab.SetParent(st, false);
                ab.localPosition = new Vector3(dx - 0.9f, 0, -2.0f);
                ab.localRotation = Quaternion.Euler(0, 20, 0);
                foreach (float sgn in new[] { -1f, 1f })
                {
                    var b = Part(ab, PrimitiveType.Cube, new Vector3(0, 0.45f, sgn * 0.14f), new Vector3(0.55f, 0.9f, 0.03f), ModelFactory.Mat(0x6b4226));
                    b.transform.localRotation = Quaternion.Euler(sgn * 14f, 0, 0);
                    var chalk = Part(ab, PrimitiveType.Cube, new Vector3(0, 0.47f, sgn * 0.16f), new Vector3(0.45f, 0.72f, 0.01f), ModelFactory.Mat(0x2b2f2b));
                    chalk.transform.localRotation = Quaternion.Euler(sgn * 14f, 0, 0);
                    for (int k = 0; k < 3; k++)
                    {
                        var l = Part(ab, PrimitiveType.Cube, new Vector3(0, 0.66f - k * 0.17f, sgn * 0.175f + sgn * k * 0.04f * Mathf.Sin(14f * Mathf.Deg2Rad)), new Vector3(0.34f - k * 0.06f, 0.035f, 0.005f), ModelFactory.Mat(k == 0 ? 0xFFD166u : 0xF5F1E8u));
                        l.transform.localRotation = Quaternion.Euler(sgn * 14f, 0, 0);
                    }
                }
                _aboardPos = ab.TransformPoint(new Vector3(0, 0.75f, -0.3f));
            }
            if (s.baskets)
            {
                // Hanging baskets: from the sign's arm and the lamp post (and the awning poles if there are any).
                var spots = new List<Vector3> { new Vector3(dx + 1.75f, 2.55f, -0.75f), new Vector3(dx - 2.75f, 2.2f, -2.6f) };
                uint[] bl = s.Season == 1 ? new uint[] { 0x2f6b3a, 0xE63946 } : new uint[] { 0xE63946, 0xFFD166, 0xC77DFF, 0xF4A261, 0xFFFFFF };
                foreach (var b in spots)
                {
                    Part(st, PrimitiveType.Cylinder, b + Vector3.up * 0.25f, new Vector3(0.01f, 0.25f, 0.01f), ModelFactory.Mat(0x2b2b2b));
                    Part(st, PrimitiveType.Sphere, b, new Vector3(0.42f, 0.3f, 0.42f), ModelFactory.Mat(0x4f8f4f));
                    for (int k = 0; k < 6; k++) { float a = k * 1.05f; Part(st, PrimitiveType.Sphere, b + new Vector3(Mathf.Cos(a) * 0.17f, -0.05f + (k % 2) * 0.08f, Mathf.Sin(a) * 0.17f), Vector3.one * 0.1f, ModelFactory.Mat(bl[k % bl.Length])); }
                }
            }
            if (s.lanterns)
            {
                // Two lanterns on short posts either side of the door.
                foreach (float lx in new[] { dx - 0.75f, dx + 0.75f })
                {
                    Part(st, PrimitiveType.Cylinder, new Vector3(lx, 0.75f, -1.0f), new Vector3(0.05f, 0.75f, 0.05f), ModelFactory.Mat(0x2b2b2b));
                    Part(st, PrimitiveType.Cube, new Vector3(lx, 1.62f, -1.0f), new Vector3(0.2f, 0.26f, 0.2f), ModelFactory.Mat(0x2b2b2b));
                    Part(st, PrimitiveType.Cube, new Vector3(lx, 1.62f, -1.0f), new Vector3(0.15f, 0.2f, 0.22f), ModelFactory.Glow(0xFFC46B, 2.2f));
                    Halo(st, new Vector3(lx, 1.62f, -1.0f), 0.9f, 0xFFC46B, 0.6f);
                }
            }
            if (s.festoon)
            {
                // Festoon lights: warm bulbs from the lamp post to the sign post, and on across the front to a pole.
                float far = Mathf.Min(maxX - 0.4f, dx + 5.2f);
                Part(st, PrimitiveType.Cylinder, new Vector3(far, 1.4f, -2.2f), new Vector3(0.06f, 1.4f, 0.06f), ModelFactory.Mat(0x2b2b2b));
                var runs = new[] { (new Vector3(dx - 3f, 2.75f, -2.6f), new Vector3(dx + 1.4f, 2.85f, -0.75f)), (new Vector3(dx + 1.4f, 2.85f, -0.75f), new Vector3(far, 2.75f, -2.2f)) };
                foreach (var (a0, a1) in runs)
                {
                    int n = Mathf.Max(6, Mathf.RoundToInt(Vector3.Distance(a0, a1) / 0.4f));
                    for (int i = 1; i < n; i++)
                    {
                        float k = i / (float)n;
                        var p = Vector3.Lerp(a0, a1, k) + Vector3.down * Mathf.Sin(k * Mathf.PI) * 0.3f;
                        Part(st, PrimitiveType.Sphere, p, Vector3.one * 0.08f, ModelFactory.Glow(0xFFD9A0, 2.2f));
                        if (i % 3 == 0) Halo(st, p, 0.45f, 0xFFD9A0, 0.35f);
                    }
                }
            }
        }
        public readonly List<(Vector3 pos, string label, uint ink)> _posterSpots = new List<(Vector3, string, uint)>();
        public Vector3 _aboardPos = new Vector3(float.NaN, 0, 0);

        GameObject _chefFig;

        /// A chef in the hatch (Phase 8, F8): whites and a tall hat, framed by the pass.
        void BuildChef(Transform st, float kx, float kz)
        {
            _chefFig = new GameObject("Chef");
            _chefFig.transform.SetParent(st, false);
            var t = _chefFig.transform;
            Part(t, PrimitiveType.Cylinder, new Vector3(kx - 0.15f, 1.55f, kz - 0.02f), new Vector3(0.34f, 0.22f, 0.12f), ModelFactory.Mat(0xF2F2F2));  // whites
            Part(t, PrimitiveType.Sphere, new Vector3(kx - 0.15f, 1.86f, kz - 0.04f), new Vector3(0.24f, 0.24f, 0.16f), ModelFactory.Mat(0xE0AC69)); // head
            Part(t, PrimitiveType.Cylinder, new Vector3(kx - 0.15f, 2.02f, kz - 0.04f), new Vector3(0.2f, 0.1f, 0.14f), ModelFactory.Mat(0xFFFFFF));  // toque
            _chefFig.SetActive(false);
        }

        void BuildPrestige(Transform st, GameState s, float w, float h, float maxZ)
        {
            _chefFig = null;
            if (s.galley && !s.kitchen)
            {
                // The galley kitchen (Phase 8): a small hatch in the back wall with one heat lamp.
                float kx = w / 2f + 1.5f, kz = h - 0.53f;
                var steel = ModelFactory.Mat(0xB8BEC4);
                Part(st, PrimitiveType.Cube, new Vector3(kx, 1.7f, kz), new Vector3(0.9f, 0.7f, 0.06f), ModelFactory.Mat(0x2a2a2a));
                Part(st, PrimitiveType.Cube, new Vector3(kx, 1.33f, kz - 0.1f), new Vector3(1.0f, 0.05f, 0.24f), steel);
                Part(st, PrimitiveType.Cube, new Vector3(kx, 2.08f, kz - 0.04f), new Vector3(1.0f, 0.07f, 0.12f), steel);
                var lamp = new Vector3(kx, 1.98f, kz - 0.1f);
                Part(st, PrimitiveType.Cube, lamp, new Vector3(0.24f, 0.05f, 0.1f), ModelFactory.Glow(0xFF9A3C, 1.6f));
                Halo(st, lamp + Vector3.down * 0.1f, 0.5f, 0xFF9A3C, 0.5f);
                BuildChef(st, kx, kz);
            }
            if (s.kitchen)
            {
                float kx = w / 2f + 1.5f, kz = h - 0.53f; // just in front of the back wall's inner face (h - 0.5)
                BuildChef(st, kx, kz);
                var steel = ModelFactory.Mat(0xB8BEC4);
                Part(st, PrimitiveType.Cube, new Vector3(kx, 1.75f, kz), new Vector3(1.6f, 0.9f, 0.06f), ModelFactory.Mat(0x2a2a2a));        // the hatch
                Part(st, PrimitiveType.Cube, new Vector3(kx, 1.27f, kz - 0.12f), new Vector3(1.75f, 0.06f, 0.3f), steel);                    // the pass shelf
                Part(st, PrimitiveType.Cube, new Vector3(kx, 2.24f, kz - 0.05f), new Vector3(1.75f, 0.08f, 0.16f), steel);                   // lintel
                for (int i = -1; i <= 1; i++)
                {
                    var lamp = new Vector3(kx + i * 0.5f, 2.1f, kz - 0.12f);
                    Part(st, PrimitiveType.Cube, lamp, new Vector3(0.22f, 0.05f, 0.12f), ModelFactory.Glow(0xFF9A3C, 1.8f));                // heat lamps
                    Halo(st, lamp + Vector3.down * 0.1f, 0.6f, 0xFF9A3C, 0.6f);
                    Part(st, PrimitiveType.Cylinder, new Vector3(kx + i * 0.5f, 1.33f, kz - 0.14f), new Vector3(0.28f, 0.02f, 0.28f), ModelFactory.Mat(0xF5F1E8)); // plates
                }
            }
            if (s.rooftop)
            {
                // The building behind: centre and size as in BuildRoom's massing call.
                var c = new Vector3((w - 1) / 2f - 2f, 0, maxZ + 4.2f + (s.garden ? 3.4f : 0f));
                float top = -0.755f + 2.4f;
                Part(st, PrimitiveType.Cube, new Vector3(c.x, top + 0.03f, c.z), new Vector3(8.4f, 0.06f, 3.9f), ModelFactory.Mat(0x9C6B44)); // decking
                var rail = ModelFactory.Mat(0x2b2b2b);
                Part(st, PrimitiveType.Cube, new Vector3(c.x, top + 0.5f, c.z - 1.95f), new Vector3(8.4f, 0.05f, 0.05f), rail);
                Part(st, PrimitiveType.Cube, new Vector3(c.x - 4.2f, top + 0.5f, c.z), new Vector3(0.05f, 0.05f, 3.9f), rail);
                Part(st, PrimitiveType.Cube, new Vector3(c.x + 4.2f, top + 0.5f, c.z), new Vector3(0.05f, 0.05f, 3.9f), rail);
                for (int i = 0; i < 3; i++)
                {
                    float x = c.x - 2.8f + i * 2.8f;
                    Part(st, PrimitiveType.Cylinder, new Vector3(x, top + 0.38f, c.z), new Vector3(0.7f, 0.04f, 0.7f), ModelFactory.Mat(0x6b4a2e));
                    Part(st, PrimitiveType.Cylinder, new Vector3(x, top + 0.9f, c.z), new Vector3(0.04f, 0.55f, 0.04f), ModelFactory.Mat(0xeeeeee));
                    Part(st, PrimitiveType.Cylinder, new Vector3(x, top + 1.45f, c.z), new Vector3(1.3f, 0.03f, 1.3f), ModelFactory.Mat(i == 1 ? 0xF4A261u : 0x264653u));
                }
                for (int i = 0; i <= 8; i++)
                {
                    var p = new Vector3(c.x - 4f + i, top + 1.7f - Mathf.Sin(i / 8f * Mathf.PI) * 0.25f, c.z - 1.8f);
                    Part(st, PrimitiveType.Sphere, p, Vector3.one * 0.1f, ModelFactory.Glow(0xFFD27A, 2f));
                }
            }
            if (s.brewery)
            {
                var copper = ModelFactory.Mat(0xB87333);
                for (int i = 0; i < 3; i++)
                {
                    // On the plinth strip between the left wall (outer face x = -0.75) and the edge (x = -1.75).
                    var p = new Vector3(-1.25f, 0, 2.5f + i * 1.4f);
                    Part(st, PrimitiveType.Cylinder, p + Vector3.up * 1.0f, new Vector3(0.8f, 0.85f, 0.8f), copper);
                    Part(st, PrimitiveType.Sphere, p + Vector3.up * 1.85f, new Vector3(0.8f, 0.4f, 0.8f), copper);
                    Part(st, PrimitiveType.Cylinder, p + Vector3.up * 0.08f, new Vector3(0.7f, 0.08f, 0.7f), ModelFactory.Mat(0x3a3a3a));
                }
                Part(st, PrimitiveType.Cube, new Vector3(-1.25f, 2.2f, 3.9f), new Vector3(0.07f, 0.07f, 2.9f), ModelFactory.Mat(0x8a5a2b)); // pipework
            }
        }

        // ---- The last three prestige builds, made visible (owner request): a neon "open late" board by the door;
        // next door's ground-floor windows lit for the function room, and its upper windows for the rooms.
        // The words are screen labels pinned to these points (see Hud), like the pub sign.
        public static Vector3 RightMassCentre, RightMassSize;

        // ---- The trophy cabinet on the model (long game): a shelf on the back wall, one cup per trophy (up to 15) ----
        Transform _trophyRoot; int _trophyCount = -1;

        void SyncTrophies()
        {
            int n = _g.S.trophies?.Count ?? 0;
            if (n == _trophyCount && _trophyRoot != null) return;
            _trophyCount = n;
            if (_trophyRoot != null) Destroy(_trophyRoot.gameObject);
            _trophyRoot = new GameObject("Trophies").transform;
            _trophyRoot.SetParent(_roomRoot, false);
            if (n == 0) return;
            float h = _g.S.gridH, z = h - 0.62f, x0 = 0.6f;
            Part(_trophyRoot, PrimitiveType.Cube, new Vector3(x0 + 1.4f, 2.25f, z), new Vector3(3.0f, 0.06f, 0.24f), ModelFactory.Mat(0x5a3a22));  // the shelf
            Part(_trophyRoot, PrimitiveType.Cube, new Vector3(x0 + 1.4f, 2.62f, z + 0.1f), new Vector3(3.0f, 0.7f, 0.02f), ModelFactory.Mat(0x2b1d14)); // a dark backing
            int shown = Mathf.Min(15, n);
            for (int i = 0; i < shown; i++)
            {
                var t = Sim.Trophies.Get(_g.S.trophies[i]);
                uint col = t != null ? Sim.Trophies.TierColors[t.Tier] : 0xFFD166u;
                float x = x0 + 0.1f + i * 0.19f;
                var mat = ModelFactory.Mat(col);
                Part(_trophyRoot, PrimitiveType.Cube, new Vector3(x, 2.31f, z), new Vector3(0.1f, 0.06f, 0.1f), ModelFactory.Mat(0x2b2b2b));   // base
                Part(_trophyRoot, PrimitiveType.Cylinder, new Vector3(x, 2.38f, z), new Vector3(0.03f, 0.05f, 0.03f), mat);                    // stem
                Part(_trophyRoot, PrimitiveType.Sphere, new Vector3(x, 2.48f, z), new Vector3(0.12f, 0.1f, 0.12f), mat);                       // cup
            }
        }

        // ---- Your street on the model (E4): the first two units are next door's ground floor ----
        Transform _shopRoot; string _shopKey;
        public const int ShopsShown = 2;
        public static Vector3 ShopSignPos(int i) => new Vector3(RightMassCentre.x + (i == 0 ? -1 : 1) * RightMassSize.x / 4f, 0.92f, RightMassCentre.z - RightMassSize.z / 2f - 0.06f);

        void SyncShops()
        {
            var st = _g.S.street;
            string key = st == null ? "" : string.Join(",", st.ConvertAll(x => x.kind + ":" + x.name));
            if (key == _shopKey && _shopRoot != null) return;
            _shopKey = key;
            if (_shopRoot != null) Destroy(_shopRoot.gameObject);
            _shopRoot = new GameObject("Shops").transform;
            _shopRoot.SetParent(_roomRoot, false);
            if (st == null) return;
            float w = RightMassSize.x / 2f - 0.35f, z = RightMassCentre.z - RightMassSize.z / 2f - 0.03f;
            for (int i = 0; i < Mathf.Min(ShopsShown, st.Count); i++)
            {
                var k = Sim.Neighbourhood.Kind(st[i].kind);
                var c = ShopSignPos(i);
                if (k.Id == "boarded")
                {
                    // Boarded up: plywood over the window and a faded fascia.
                    Part(_shopRoot, PrimitiveType.Cube, new Vector3(c.x, 0.45f, z - 0.01f), new Vector3(w * 0.55f, 0.75f, 0.02f), ModelFactory.Mat(0xA0805A));
                    var x1 = Part(_shopRoot, PrimitiveType.Cube, new Vector3(c.x, 0.45f, z - 0.025f), new Vector3(0.05f, 0.85f, 0.01f), ModelFactory.Mat(0x7a5a3a)); x1.transform.localRotation = Quaternion.Euler(0, 0, 35);
                    var x2 = Part(_shopRoot, PrimitiveType.Cube, new Vector3(c.x, 0.45f, z - 0.025f), new Vector3(0.05f, 0.85f, 0.01f), ModelFactory.Mat(0x7a5a3a)); x2.transform.localRotation = Quaternion.Euler(0, 0, -35);
                    Part(_shopRoot, PrimitiveType.Cube, new Vector3(c.x, c.y, z), new Vector3(w, 0.24f, 0.04f), ModelFactory.Mat(0x9a9a9a));
                    continue;
                }
                // A shopfront: fascia in the shop's colour, a lit window and a short striped awning.
                Part(_shopRoot, PrimitiveType.Cube, new Vector3(c.x, c.y, z), new Vector3(w, 0.26f, 0.04f), ModelFactory.Mat(k.Color));
                Part(_shopRoot, PrimitiveType.Cube, new Vector3(c.x, 0.45f, z - 0.005f), new Vector3(w * 0.55f, 0.66f, 0.015f), ModelFactory.Glow(0xFFE6B0, 0.6f));
                var aw = new GameObject("ShopAwning").transform; aw.SetParent(_shopRoot, false);
                aw.localPosition = new Vector3(c.x, 0.76f, z - 0.2f); aw.localRotation = Quaternion.Euler(-25f, 0, 0);
                int n = 5;
                for (int j = 0; j < n; j++) Part(aw, PrimitiveType.Cube, new Vector3(-w * 0.3f + j * w * 0.6f / (n - 1), 0, 0), new Vector3(w * 0.6f / n, 0.03f, 0.36f), ModelFactory.Mat(j % 2 == 0 ? k.Color : 0xF5F1E8u));
            }
        }
        // Hung from the street lamp on a short arm (the front wall is cut away when it faces the camera).
        public static Vector3 LateSignPos(GameState s) => new Vector3(s.doorX - 2.2f, 2.0f, -2.6f);
        public static Vector3 FunctionSignPos(GameState s) => new Vector3(RightMassCentre.x, -0.755f + 1.85f, RightMassCentre.z - RightMassSize.z / 2f - 0.05f);
        public static Vector3 RoomsSignPos(GameState s) => new Vector3(RightMassCentre.x, -0.755f + RightMassSize.y + 0.25f, RightMassCentre.z - RightMassSize.z / 2f - 0.05f);

        void BuildLateFunctionRooms(Transform st, GameState s)
        {
            if (s.lateLicence)
            {
                var p = LateSignPos(s);
                Part(st, PrimitiveType.Cube, new Vector3(s.doorX - 2.65f, 2.3f, -2.6f), new Vector3(0.9f, 0.05f, 0.05f), ModelFactory.Mat(0x2b2b2b)); // arm off the lamp post
                Part(st, PrimitiveType.Cube, p + new Vector3(0, 0, 0.03f), new Vector3(1.3f, 0.42f, 0.04f), ModelFactory.Mat(0x15151c));
                var neon = ModelFactory.Glow(0xFF4FA3, 2.2f);
                Part(st, PrimitiveType.Cube, p + new Vector3(0, 0.2f, 0), new Vector3(1.3f, 0.03f, 0.03f), neon);
                Part(st, PrimitiveType.Cube, p + new Vector3(0, -0.2f, 0), new Vector3(1.3f, 0.03f, 0.03f), neon);
                Halo(st, p, 1.6f, 0xFF4FA3, 0.5f);
            }
            float baseY = -0.755f, zf = RightMassCentre.z - RightMassSize.z / 2f - 0.025f;
            var warm = ModelFactory.Glow(0xFFC870, 1.1f);
            for (int i = 0; i < 2; i++)
            {
                float x = RightMassCentre.x - RightMassSize.x / 4f + i * RightMassSize.x / 2f;
                if (s.functionRoom)
                {
                    Part(st, PrimitiveType.Cube, new Vector3(x, baseY + 1.2f, zf), new Vector3(RightMassSize.x / 4f, 0.7f, 0.02f), warm);
                    Halo(st, new Vector3(x, baseY + 1.2f, zf - 0.1f), 1.2f, 0xFFC870, 0.5f);
                }
                if (s.rooms)
                {
                    Part(st, PrimitiveType.Cube, new Vector3(x, baseY + 2.5f, zf), new Vector3(RightMassSize.x / 4f, 0.7f, 0.02f), warm);
                    Halo(st, new Vector3(x, baseY + 2.5f, zf - 0.1f), 1.2f, 0xFFC870, 0.5f);
                }
            }
        }

        void Massing(Vector3 centre, Vector3 size, float doorX)
        {
            float baseY = -0.755f;
            var root = new GameObject("WhiteCardBuilding").transform;
            root.SetParent(_staticRoot);
            root.localPosition = centre;
            Part(root, PrimitiveType.Cube, new Vector3(0, baseY + size.y / 2f, 0), size, ModelFactory.Mat(WhiteCard));
            // Window cut-outs on the street face and the side facing the bar
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                    Part(root, PrimitiveType.Cube, new Vector3(-size.x / 4f + i * size.x / 2f, baseY + 1.2f + j * 1.3f, -size.z / 2f - 0.01f),
                        new Vector3(size.x / 4f, 0.7f, 0.02f), ModelFactory.Mat(CardShade));
            Part(root, PrimitiveType.Cube, new Vector3(0, baseY + 0.55f, -size.z / 2f - 0.01f), new Vector3(0.8f, 1.1f, 0.02f), ModelFactory.Mat(CardShade));
            Part(root, PrimitiveType.Cube, new Vector3(0, baseY + 0.02f, -size.z / 2f - 0.6f), new Vector3(size.x + 0.4f, 0.04f, 1.2f), ModelFactory.Mat(WhiteCard));
        }

        void AddWall(Vector3 pos, Vector3 scale, int side)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(wall.GetComponent<Collider>());
            wall.transform.SetParent(_roomRoot);
            wall.transform.localPosition = pos;
            wall.transform.localScale = scale;
            // Foam-board cap on the cut edge (brief 4.2)
            var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(_roomRoot);
            cap.GetComponent<Renderer>().sharedMaterial = ModelFactory.Mat(FoamBoard);
            _walls.Add((wall.transform, side, cap.transform));
            if (side == 0)
            {
                // Façade paint (street front): a thin skin on the outside face that follows the wall as it's cut.
                var skin = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(skin.GetComponent<Collider>());
                skin.transform.SetParent(wall.transform, false);
                skin.transform.localPosition = new Vector3(0, 0, -0.6f);
                skin.transform.localScale = new Vector3(1.004f, 1.002f, 0.2f);
                skin.SetActive(false);
                _facadeSkins.Add(skin.GetComponent<Renderer>());
            }
        }
        readonly List<Renderer> _facadeSkins = new List<Renderer>();

        // ---- Halos (visual brief, task V3): soft additive glows around lamps, bulbs and glowing kit.
        static Material _haloMat;
        public static bool HalosOn = true;
        public static float Night01; // 0 in daylight, 1 once the lights are down for service
        static void Halo(Transform parent, Vector3 localPos, float size, uint rgb, float strength = 1f)
        {
            if (_haloMat == null) _haloMat = Resources.Load<Material>("Materials/Halo");
            if (_haloMat == null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Halo";
            Destroy(go.GetComponent<Collider>());
            // Static scenery is batched (world-space vertices), which would break the camera-facing trick,
            // so halos on it hang off the room root instead.
            var world = parent.TransformPoint(localPos);
            if (parent.name == "Static" && parent.parent != null) parent = parent.parent;
            go.transform.SetParent(parent, false);
            go.transform.position = world;
            float ps = Mathf.Max(0.0001f, parent.lossyScale.x);
            go.transform.localScale = Vector3.one * (size / ps);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = _haloMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_Color", ToColor(rgb) * strength);
            r.SetPropertyBlock(mpb);
        }

        static GameObject Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        void RebuildPractical()
        {
            _practicalDirty = false;
            foreach (var l in _practical) if (l != null) Destroy(l.gameObject);
            _practical.Clear();
            // Warm pools of light over the bar and the tables: the evening's real light sources (brief 10.2)
            foreach (var it in _g.S.items)
            {
                var d = Content.Item(it.id);
                if (d.Fn == ItemFn.BarCounter) AddPractical(ItemCentre(it) + Vector3.up * 2.1f, 5.5f, 1.25f);
            }
            foreach (var it in _g.S.items)
            {
                if (_practical.Count >= 8) break;
                var d = Content.Item(it.id);
                if (d.Fn == ItemFn.Seat && d.Capacity >= 2) AddPractical(ItemCentre(it) + Vector3.up * 1.7f, 3.4f, 0.9f);
            }
        }

        void AddPractical(Vector3 pos, float range, float weight)
        {
            var l = new GameObject("Practical").AddComponent<Light>();
            l.transform.SetParent(_fxRoot);
            l.transform.position = pos;
            l.type = LightType.Point;
            l.range = range;
            l.color = new Color32(0xFF, 0xD2, 0x7A, 255);
            l.shadows = LightShadows.None;
            l.intensity = 0;
            l.bounceIntensity = weight; // stash the weight; bounce isn't used without GI
            // The bar's own lights are the hero (brief 10): keep them per-pixel on every tier.
            l.renderMode = weight >= 1.2f ? LightRenderMode.ForcePixel : LightRenderMode.Auto;
            _practical.Add(l);
        }

        static string BarCellsKey(GameState s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var it in s.items) if (Content.Item(it.id)?.Fn == ItemFn.BarCounter) sb.Append(it.x).Append(',').Append(it.y).Append(',').Append(it.rot).Append(';');
            return sb.ToString();
        }

        /// Cells within two of any bar counter's footprint (x * 1000 + y).
        static HashSet<int> BarArea(GameState s)
        {
            var set = new HashSet<int>();
            foreach (var it in s.items)
            {
                var d = Content.Item(it.id);
                if (d == null || d.Fn != ItemFn.BarCounter) continue;
                Layout.Size(d, it.rot, out int w, out int h);
                for (int x = it.x - 2; x < it.x + w + 2; x++)
                    for (int y = it.y - 2; y < it.y + h + 2; y++)
                        if (x >= 0 && y >= 0 && x < s.gridW && y < s.gridH) set.Add(x * 1000 + y);
            }
            return set;
        }

        void SyncStyle()
        {
            var s = _g.S;
            // Zones: tiles within two cells of a bar counter take the bar-area floor; the back wall takes the feature finish.
            bool detail = Rig.FirstPerson && WalkDetail; // first-person surface detail (Monday test)
            string fk = s.floor + "|" + s.barFloor + "|" + BarCellsKey(s) + "|" + detail;
            if (_floorKey != fk)
            {
                _floorKey = fk;
                var f = Content.Floor(s.floor);
                var bf = string.IsNullOrEmpty(s.barFloor) ? null : Content.Floor(s.barFloor);
                var nearBar = bf != null ? BarArea(s) : null;
                int i = 0;
                for (int x = 0; x < s.gridW; x++)
                    for (int y = 0; y < s.gridH; y++)
                    {
                        var use = nearBar != null && nearBar.Contains(x * 1000 + y) ? bf : f;
                        uint col = ((x + y) & 1) == 0 ? use.Color : use.Color2;
                        _floorTiles[i++].sharedMaterial = detail ? SurfaceDetail.For(SurfaceDetail.FloorKind(use.Id), col, Vector2.one) : ModelFactory.Mat(col);
                    }
            }
            string wk = s.wall + "|" + s.featureWall + "|" + s.facadeColor + "|" + detail;
            if (_wallKey != wk)
            {
                _wallKey = wk;
                var wl = Content.Wall(s.wall);
                var fw = string.IsNullOrEmpty(s.featureWall) ? null : Content.Wall(s.featureWall);
                foreach (var (t, side, cap) in _walls)
                {
                    var use = side == 2 && fw != null ? fw : wl;
                    var sc = t.localScale; float len = Mathf.Max(sc.x, sc.z);
                    t.GetComponent<Renderer>().sharedMaterial = detail ? SurfaceDetail.For(SurfaceDetail.WallKind(use.Id), use.Color, new Vector2(Mathf.Round(len), 3f)) : ModelFactory.Mat(use.Color);
                }
                foreach (var sk in _facadeSkins) { if (sk == null) continue; sk.gameObject.SetActive(s.facadeColor != 0); if (s.facadeColor != 0) sk.sharedMaterial = ModelFactory.Mat(s.facadeColor); }
            }
            // Cut away the walls facing the camera, down to about knee height (brief 4.2), with foam caps.
            Rig.FrontWalls(out bool south, out bool west, out bool north, out bool east);
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f);
            foreach (var (t, side, cap) in _walls)
            {
                bool cut = (side == 0 && south) || (side == 1 && west) || (side == 2 && north) || (side == 3 && east);
                bool lintel = t.localScale.x <= 1.01f && t.localPosition.y > 2f;
                if (lintel)
                {
                    t.gameObject.SetActive(!cut);
                    cap.gameObject.SetActive(!cut);
                    cap.localPosition = t.localPosition + Vector3.up * (t.localScale.y / 2f + 0.02f);
                    cap.localScale = new Vector3(t.localScale.x + 0.02f, 0.04f, t.localScale.z + 0.02f);
                    continue;
                }
                float targetH = cut ? 0.75f : 3f;
                var sc = t.localScale;
                sc.y = Mathf.Lerp(sc.y, targetH, k);
                t.localScale = sc;
                var p = t.localPosition; p.y = sc.y / 2f; t.localPosition = p;
                cap.localPosition = new Vector3(p.x, sc.y + 0.02f, p.z);
                cap.localScale = new Vector3(sc.x + 0.03f, 0.04f, sc.z + 0.03f);
            }

            // ---- Day / night (brief 10): cool even daylight for Prep; at Service the studio darkens and the
            // bar's own lights come on one by one, like a curtain rising.
            bool service = _g.Phase == Phase.Service;
            if (service && !_wasService) _nightStart = Time.unscaledTime;
            _wasService = service;
            _night = Mathf.MoveTowards(_night, service ? 1f : 0f, Time.unscaledDeltaTime / 2.5f);
            float n = Mathf.SmoothStep(0, 1, _night);
            Night01 = n;
            float L = s.lighting / 100f;
            Shader.SetGlobalFloat("_HaloStrength", HalosOn ? Mathf.Lerp(0.12f, 0.6f, n) : 0f);

            var cam = Rig.Cam;
            cam.backgroundColor = Color.Lerp(Color.Lerp(StudioDayTop, StudioDayFloor, 0.35f), Color.Lerp(StudioNightTop, StudioNightFloor, 0.4f), n);
            if (_studioFloor != null) _studioFloor.sharedMaterial.color = Color.Lerp(StudioDayFloor, StudioNightFloor, n);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            var dayAmb = new Color(0.66f, 0.68f, 0.72f) * (0.92f + 0.16f * L);
            var nightAmb = Color.Lerp(new Color(0.25f, 0.19f, 0.17f), new Color(0.44f, 0.35f, 0.29f), L);
            // Power cut (E7): the lights die; candles give a low warm flicker.
            var csvc = service ? _g.Svc : null;
            float powerTarget = csvc != null && csvc.PowerOut ? (csvc.Candlelit ? 0.4f : 0.12f) : 1f;
            _power = Mathf.MoveTowards(_power, powerTarget, Time.unscaledDeltaTime * (powerTarget < _power ? 6f : 1.2f));
            if (_power < 0.999f) nightAmb = Color.Lerp(nightAmb * 0.45f, nightAmb, _power);
            RenderSettings.ambientLight = Color.Lerp(dayAmb, nightAmb, n);
            _sun.intensity = Mathf.Lerp(1.05f, 0.16f, n);
            _sun.color = Color.Lerp(new Color(1f, 0.98f, 0.95f), new Color(0.55f, 0.65f, 0.95f), n);
            _sun.shadowStrength = Mathf.Lerp(0.5f, 0.2f, n);
            if (_fill != null) _fill.intensity = Mathf.Lerp(0.12f, 0.3f, n);

            SyncPlinth();
            SyncRain();
            if (_practicalDirty) RebuildPractical();
            float since = Time.unscaledTime - _nightStart;
            for (int i = 0; i < _practical.Count; i++)
            {
                var l = _practical[i];
                bool on = service && since > 0.4f + i * 0.3f;
                float target = on ? (1.1f + 0.9f * L) * l.bounceIntensity * 1.7f : 0f;
                if (_power < 0.999f) target *= _power * (csvc != null && csvc.Candlelit ? 0.85f + 0.15f * Mathf.PerlinNoise(Time.unscaledTime * 3f, i) : 1f);
                l.intensity = Mathf.MoveTowards(l.intensity, target, Time.unscaledDeltaTime * (_power < 0.5f ? 12f : 3f));
            }
            if (_practicalLamp != null) _practicalLamp.intensity = Mathf.Lerp(0f, 1.5f, n);
            foreach (var gl in _lights) if (gl != null) gl.intensity = Mathf.Lerp(0.5f, 1.4f, n) * Mathf.Lerp(0.1f, 1f, _power);
        }

        // =====================================================================================
        //  Items
        // =====================================================================================

        public static Vector3 ItemCentre(PlacedItem it)
        {
            var d = Content.Item(it.id);
            Layout.Size(d, it.rot, out int w, out int h);
            return new Vector3(it.x + (w - 1) / 2f, 0, it.y + (h - 1) / 2f);
        }

        readonly Dictionary<int, int> _wearBand = new Dictionary<int, int>();
        readonly Dictionary<int, uint> _itemTint = new Dictionary<int, uint>(); // painted colour each model was built with
        static MaterialPropertyBlock _mpb;

        /// <summary>Worn furniture looks faded and a bit grubby (visual brief 8: simplified wear cues, not grime).</summary>
        void ApplyWear(GameObject go, int band, int uid)
        {
            _wearBand[uid] = band;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r.sharedMaterial == _haloMat) continue;
                var mats = r.sharedMaterials; // merged items have one submesh per material (task X6)
                for (int i = 0; i < mats.Length; i++)
                {
                    if (band == 0) { r.SetPropertyBlock(null, i); continue; }
                    var m = mats[i];
                    if (m == null || m.IsKeywordEnabled("_EMISSION")) { r.SetPropertyBlock(null, i); continue; } // lamps and screens stay bright
                    var c = m.color;
                    float grey = c.grayscale;
                    float fade = band == 2 ? 0.45f : 0.22f;
                    var worn = Color.Lerp(c, new Color(grey, grey * 0.96f, grey * 0.9f), fade) * (band == 2 ? 0.8f : 0.9f);
                    worn.a = 1;
                    _mpb.Clear();
                    _mpb.SetColor("_Color", worn);
                    r.SetPropertyBlock(_mpb, i);
                }
            }
        }

        void SyncItems()
        {
            var seen = new HashSet<int>();
            foreach (var it in _g.S.items)
            {
                seen.Add(it.uid);
                string key = $"{it.id}:{it.x}:{it.y}:{it.rot}";
                int wearBand = it.wear >= 70 ? 2 : it.wear >= 45 ? 1 : 0;
                // A repaint rebuilds the model in its new colour.
                if (_items.TryGetValue(it.uid, out var painted) && (!_itemTint.TryGetValue(it.uid, out uint tt) || tt != it.tint))
                {
                    foreach (var l in painted.GetComponentsInChildren<Light>()) _lights.Remove(l);
                    ModelFactory.DestroyModel(painted);
                    _items.Remove(it.uid); _itemKey.Remove(it.uid); _wearBand.Remove(it.uid);
                }
                if (_items.TryGetValue(it.uid, out var go))
                {
                    if (!_wearBand.TryGetValue(it.uid, out int wb) || wb != wearBand) ApplyWear(go, wearBand, it.uid);
                    if (_itemKey[it.uid] == key) continue;
                    go.transform.position = ItemCentre(it);
                    go.transform.rotation = Quaternion.Euler(0, 90f * it.rot, 0);
                    _itemKey[it.uid] = key;
                    _practicalDirty = true;
                    continue;
                }
                var d = Content.Item(it.id);
                go = ModelFactory.Build(it.tint != 0 ? d.Painted(it.tint) : d);
                _itemTint[it.uid] = it.tint;
                go.transform.SetParent(_itemRoot);
                go.transform.position = ItemCentre(it);
                go.transform.rotation = Quaternion.Euler(0, 90f * it.rot, 0);
                go.AddComponent<ItemTag>().Uid = it.uid;
                if (d.Glow && _lights.Count < 12)
                {
                    var l = new GameObject("Glow").AddComponent<Light>();
                    l.transform.SetParent(go.transform, false);
                    l.transform.localPosition = new Vector3(0, d.Fn == ItemFn.Screen ? 1.2f : 1.6f, 0);
                    l.type = LightType.Point;
                    l.range = 3.2f;
                    l.intensity = 1.1f;
                    l.color = ToColor(d.Color2);
                    l.shadows = LightShadows.None;
                    _lights.Add(l);
                    Halo(go.transform, l.transform.localPosition * 0.8f, d.Fn == ItemFn.Screen ? 1.6f : 1.2f, d.Color2, 0.7f);
                }
                _items[it.uid] = go;
                if (_walkLit) DetailItem(go, true); // placed while walking
                _itemKey[it.uid] = key;
                _practicalDirty = true;
                ApplyWear(go, wearBand, it.uid);
            }
            var remove = new List<int>();
            foreach (var kv in _items) if (!seen.Contains(kv.Key)) remove.Add(kv.Key);
            foreach (var uid in remove)
            {
                foreach (var l in _items[uid].GetComponentsInChildren<Light>()) _lights.Remove(l);
                ModelFactory.DestroyModel(_items[uid]);
                _items.Remove(uid); _itemKey.Remove(uid);
                _practicalDirty = true;
            }
        }

        /// <summary>Where to pin a UI badge above a customer (the rendered figure, so seats and queues line up).</summary>
        public bool TryHeadPos(Customer c, out Vector3 pos)
        {
            if (_customers.TryGetValue(c, out var v) && v.Root.activeSelf) { pos = v.Root.transform.position + Vector3.up * 1.95f; return true; }
            pos = default;
            return false;
        }

        public GameObject ItemObject(int uid) => _items.TryGetValue(uid, out var go) ? go : null;

        public static Color ToColor(uint rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        // =====================================================================================
        //  Build ghost & selection
        // =====================================================================================

        public void ShowGhost(string itemId, int x, int y, int rot, bool ok)
        {
            if (_ghost == null || _ghostId != itemId || _ghostOk != ok)
            {
                if (_ghost != null) ModelFactory.DestroyModel(_ghost);
                var d = Content.Item(itemId);
                _ghost = ModelFactory.Build(d);
                foreach (var c in _ghost.GetComponentsInChildren<Collider>()) Destroy(c);
                var m = ModelFactory.Glow(ok ? 0x3ddc84 : 0xff4d4d, 0.5f);
                foreach (var r in _ghost.GetComponentsInChildren<Renderer>())
                {
                    var arr = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < arr.Length; i++) arr[i] = m;
                    r.sharedMaterials = arr;
                }
                _ghostId = itemId; _ghostOk = ok;
            }
            var temp = new PlacedItem { id = itemId, x = x, y = y, rot = rot };
            _ghost.transform.position = ItemCentre(temp) + Vector3.up * 0.02f;
            _ghost.transform.rotation = Quaternion.Euler(0, 90f * rot, 0);
            _ghost.SetActive(true);
        }

        public void HideGhost() { if (_ghost != null) _ghost.SetActive(false); }

        public void Select(PlacedItem it)
        {
            if (_selectFrame == null)
            {
                _selectFrame = new GameObject("Selection");
                var m = ModelFactory.Glow(0xffd166, 1.4f);
                for (int i = 0; i < 4; i++)
                {
                    var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(bar.GetComponent<Collider>());
                    bar.transform.SetParent(_selectFrame.transform);
                    bar.GetComponent<Renderer>().sharedMaterial = m;
                }
            }
            if (it == null) { _selectFrame.SetActive(false); return; }
            var d = Content.Item(it.id);
            Layout.Size(d, it.rot, out int w, out int h);
            var c = ItemCentre(it);
            _selectFrame.transform.position = c + Vector3.up * 0.03f;
            var bars = _selectFrame.transform;
            float t = 0.07f;
            bars.GetChild(0).localPosition = new Vector3(0, 0, -h / 2f); bars.GetChild(0).localScale = new Vector3(w + t, 0.04f, t);
            bars.GetChild(1).localPosition = new Vector3(0, 0, h / 2f); bars.GetChild(1).localScale = new Vector3(w + t, 0.04f, t);
            bars.GetChild(2).localPosition = new Vector3(-w / 2f, 0, 0); bars.GetChild(2).localScale = new Vector3(t, 0.04f, h + t);
            bars.GetChild(3).localPosition = new Vector3(w / 2f, 0, 0); bars.GetChild(3).localScale = new Vector3(t, 0.04f, h + t);
            _selectFrame.SetActive(true);
        }

        // =====================================================================================
        //  People
        // =====================================================================================

        void ClearAgents()
        {
            foreach (var kv in _customers) Recycle(kv.Value);
            foreach (var kv in _staff) Recycle(kv.Value);
            _customers.Clear(); _staff.Clear();
            foreach (var kv in _incidents) Destroy(kv.Value);
            _incidents.Clear();
            if (_performer != null) _performer.Root.SetActive(false);
            if (_spot != null) _spot.gameObject.SetActive(false);
            _eventLive = false;
        }

        CharView Rent()
        {
            CharView v;
            if (_pool.Count > 0) { v = _pool[_pool.Count - 1]; _pool.RemoveAt(_pool.Count - 1); v.Root.SetActive(true); }
            else v = CharView.Create(_agentRoot);
            return v;
        }

        void Recycle(CharView v) { v.Root.SetActive(false); v.Tag.Customer = null; v.Tag.Staff = null; _pool.Add(v); }

        void LateUpdate()
        {
            if (_g == null) return;
            if (_festive != null) { bool winter = _g.S.Season == 1; if (_festive.gameObject.activeSelf != winter) _festive.gameObject.SetActive(winter); }
            var cityWeek = Calendar.Today(_g.S)?.City;
            foreach (var kv in _cityDress) if (kv.Value != null && kv.Value.gameObject.activeSelf != (kv.Key == cityWeek)) kv.Value.gameObject.SetActive(kv.Key == cityWeek);
            SyncShops();
            SyncTrophies();
            SyncStyle();
            SyncItems();
            var svc = _g.Phase == Phase.Service ? _g.Svc : null;
            if (svc != _lastSvc) { ClearAgents(); _lastSvc = svc; }
            if (svc != null) SyncService(svc);
            else SyncIdleStaff();
        }

        void SyncIdleStaff()
        {
            // In Prep, show the team standing around the bar so the place doesn't look abandoned.
            int i = 0;
            var bars = _g.S.items.FindAll(it => Content.Item(it.id).Fn == ItemFn.BarCounter);
            while (_idleStaff.Count < _g.S.staff.Count) _idleStaff.Add(Rent());
            while (_idleStaff.Count > _g.S.staff.Count) { Recycle(_idleStaff[_idleStaff.Count - 1]); _idleStaff.RemoveAt(_idleStaff.Count - 1); }
            foreach (var m in _g.S.staff)
            {
                var v = _idleStaff[i];
                v.Dress(m.role == Roles.Door ? 0x1b1b22u : m.shirt, m.skin, m.hair, true, m.role == Roles.Bartender);
                Vector3 pos;
                if (m.role == 0 && bars.Count > 0)
                {
                    var bp = Layout.ServicePoints(bars[0]);
                    var f = Layout.Facing(bars[0].rot);
                    var c = bp[Mathf.Min(i, bp.Count - 1)];
                    pos = new Vector3(c.x - f.x * 2f, 0, c.y - f.y * 2f);
                    v.Place(pos, new Vector3(f.x, 0, f.y), false, 0, false);
                }
                else
                {
                    pos = new Vector3(_g.S.doorX + 1 + i * 0.6f, 0, 1.5f);
                    v.Place(pos, Vector3.back, false, 0, false);
                }
                v.SetMood(-1, false, false);
                i++;
            }
        }

        void SyncService(Service svc)
        {
            foreach (var v in _idleStaff) Recycle(v);
            _idleStaff.Clear();
            // Customers
            var alive = new HashSet<Customer>(svc.Customers);
            var drop = new List<Customer>();
            foreach (var kv in _customers) if (!alive.Contains(kv.Key)) drop.Add(kv.Key);
            foreach (var c in drop) { Recycle(_customers[c]); _customers.Remove(c); }
            foreach (var c in svc.Customers)
            {
                if (!_customers.TryGetValue(c, out var v))
                {
                    v = Rent();
                    v.Dress(c.shirt, c.skin, c.hair, c.tall, false, (int)c.seg);
                    v.Tag.Customer = c;
                    v.Snap = true;
                    _customers[c] = v;
                }
                PlaceCustomer(svc, c, v);
            }
            // Staff
            foreach (var a in svc.Staff)
            {
                if (!_staff.TryGetValue(a, out var v))
                {
                    v = Rent();
                    v.Dress(!a.IsOwner && a.m.role == Roles.Door ? 0x1b1b22u : a.m.shirt, a.IsOwner ? 0xf1c27d : a.m.skin, a.IsOwner ? 0x4a3020 : a.m.hair, true, a.Duty == Roles.Bartender || a.IsOwner);
                    v.Tag.Staff = a;
                    v.Snap = true;
                    _staff[a] = v;
                }
                bool show = a.present && (!a.IsOwner || svc.OwnerBehindBar);
                v.Root.SetActive(show);
                if (!show) continue;
                var pos = new Vector3(a.x, 0, a.y);
                Vector3 face = Vector3.back;
                if (a.Duty == Roles.Bartender || a.IsOwner)
                {
                    if (a.barPoint >= 0 && a.barPoint < svc.BarPoints.Count)
                    {
                        var bp = svc.BarPoints[a.barPoint];
                        face = new Vector3(bp.cell.x - bp.sx, 0, bp.cell.y - bp.sy).normalized;
                    }
                }
                v.Place(pos, face, a.serving != null || a.task != null, 0, false);
                v.SetMood(-1, false, a.serving != null);
            }
            SyncPerformer(svc);
            if (_chefFig != null) _chefFig.SetActive(svc.Chefs.Count > 0 && !svc.Finished);
            // Incidents
            var live = new HashSet<int>();
            foreach (var inc in svc.Incidents)
            {
                if (inc.resolved || inc.kind == IncidentKind.Rowdy) continue;
                if (inc.kind == IncidentKind.Glasses && inc.count <= 0) continue;
                live.Add(inc.id);
                if (!_incidents.TryGetValue(inc.id, out var go))
                {
                    go = BuildIncident(inc);
                    _incidents[inc.id] = go;
                }
                if (inc.kind == IncidentKind.Glasses)
                {
                    int n = Mathf.Min(6, inc.count);
                    for (int i = 0; i < go.transform.childCount; i++) go.transform.GetChild(i).gameObject.SetActive(i < n);
                }
                if (inc.kind == IncidentKind.Plate)
                {
                    // On the bar at the pass until someone picks it up; it steams while it's hot.
                    go.SetActive(inc.count == 0);
                    if (svc.BarPoints.Count > 0)
                    {
                        var bp = svc.BarPoints[svc.BarPoints.Count - 1];
                        var pos = new Vector3(Mathf.Lerp(bp.cell.x, bp.sx, 0.55f), 1.12f, Mathf.Lerp(bp.cell.y, bp.sy, 0.55f));
                        int k = 0; foreach (var o in svc.Incidents) { if (o == inc) break; if (!o.resolved && o.kind == IncidentKind.Plate && o.count == 0) k++; }
                        go.transform.position = pos + new Vector3((k % 3 - 1) * 0.36f, 0, (k / 3) * 0.3f);
                    }
                    var steam = go.transform.childCount > 2 ? go.transform.GetChild(2) : null;
                    if (steam != null) { bool hot = svc.T - inc.time < Service.PlateColdAfter; steam.gameObject.SetActive(hot); steam.localPosition = new Vector3(0, 0.25f + Mathf.Repeat(Time.time * 0.4f + inc.id * 0.3f, 0.3f), 0); }
                    continue;
                }
                if (inc.kind != IncidentKind.Spill)
                {
                    float bob = Mathf.Sin(Time.time * 4f + inc.id) * 0.08f;
                    if (inc.kind == IncidentKind.Toilet) go.transform.position = new Vector3(go.transform.position.x, 2.4f + bob, go.transform.position.z);
                }
            }
            var gone = new List<int>();
            foreach (var kv in _incidents) if (!live.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone) { Destroy(_incidents[id]); _incidents.Remove(id); }
        }

        void SyncPerformer(Service svc)
        {
            _eventLive = svc.Event != null && svc.Event.kind != EventKinds.Match && (svc.EventPhase == 1 || svc.EventPhase == 3); // the match is on the screens
            if (_performer == null)
            {
                _performer = CharView.Create(_agentRoot);
                _performer.Dress(0x9b5de5, 0xc68642, 0x111111, true, false);
                _spot = new GameObject("Spotlight").AddComponent<Light>();
                _spot.type = LightType.Spot; _spot.range = 7; _spot.spotAngle = 45; _spot.intensity = 3f;
                _spot.color = new Color(1f, 0.93f, 0.8f);
                _spot.transform.SetParent(_fxRoot);
            }
            _performer.Root.SetActive(_eventLive);
            _spot.gameObject.SetActive(_eventLive);
            if (!_eventLive) return;
            var stage = _g.S.items.Find(i => Content.Item(i.id).Fn == ItemFn.Stage);
            Vector3 face; float lift = 0;
            if (stage != null)
            {
                var f = Layout.Facing(stage.rot);
                _stagePos = ItemCentre(stage) - new Vector3(f.x, 0, f.y) * 0.1f;
                face = new Vector3(f.x, 0, f.y);
                lift = 0.35f;
            }
            else if (svc.BarPoints.Count > 0)
            {
                var bp = svc.BarPoints[svc.BarPoints.Count / 2];
                var away = new Vector3(bp.cell.x - bp.sx, 0, bp.cell.y - bp.sy).normalized;
                _stagePos = new Vector3(bp.cell.x, 0, bp.cell.y) + away * 1.2f;
                face = away;
            }
            else { _stagePos = new Vector3(_g.S.gridW / 2f, 0, _g.S.gridH / 2f); face = Vector3.back; }
            _performer.Place(_stagePos, face, true, 0, false);
            _performer.Root.transform.position += Vector3.up * lift;
            _performer.SetMood(-1, false, false);
            if (svc.Event != null && svc.Event.kind >= 1)
                _spot.color = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.05f, 1f), 0.35f, 1f);
            else _spot.color = new Color(1f, 0.93f, 0.8f);
            _spot.transform.position = _stagePos + Vector3.up * 3.6f - face * 1.2f;
            _spot.transform.LookAt(_stagePos + Vector3.up * 0.8f);
        }

        static Material _spill;
        static Material SpillMat()
        {
            if (_spill == null) { _spill = new Material(ModelFactory.Mat(0xB0701E)); _spill.SetFloat("_Glossiness", 0.9f); }
            return _spill;
        }

        GameObject BuildIncident(Incident inc)
        {
            var root = new GameObject("Incident");
            root.transform.SetParent(_fxRoot);
            root.AddComponent<IncidentTag>().Id = inc.id;
            switch (inc.kind)
            {
                case IncidentKind.Spill:
                {
                    root.transform.position = new Vector3(inc.cell.x + 0.1f, 0.01f, inc.cell.y - 0.1f);
                    Part(root.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.75f, 0.01f, 0.55f), SpillMat());
                    Part(root.transform, PrimitiveType.Cylinder, new Vector3(0.22f, 0.005f, 0.12f), new Vector3(0.3f, 0.012f, 0.25f), SpillMat());
                    var col = root.AddComponent<BoxCollider>(); col.size = new Vector3(1f, 0.3f, 1f); col.center = new Vector3(0, 0.15f, 0);
                    break;
                }
                case IncidentKind.Glasses:
                {
                    Vector3 pos;
                    float hgt = 0.02f;
                    var it = inc.itemUid != 0 ? _g.S.Item(inc.itemUid) : null;
                    if (it != null) { pos = ItemCentre(it); hgt = it.id == "high_table" ? 1.05f : 0.78f; if (it.id is "sofa" or "chesterfield" or "armchair" or "beanbags" or "bar_stool") hgt = 0.02f; }
                    else pos = new Vector3(inc.cell.x, 0, inc.cell.y);
                    root.transform.position = pos + Vector3.up * hgt;
                    var m = ModelFactory.Mat(0xcfe8ef);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 2.1f;
                        Part(root.transform, PrimitiveType.Cylinder, new Vector3(Mathf.Cos(a) * 0.18f, 0.08f, Mathf.Sin(a) * 0.18f), new Vector3(0.1f, 0.08f, 0.1f), m);
                    }
                    var gc = root.AddComponent<BoxCollider>(); gc.size = new Vector3(0.7f, 0.4f, 0.7f); gc.center = new Vector3(0, 0.1f, 0);
                    break;
                }
                case IncidentKind.Plate:
                {
                    var dish = inc.customer?.dish;
                    uint food = dish == null ? 0xC8893Au : dish.Course == Course.Dessert ? 0x7B3F2Au : dish.Veg ? 0x8FB339u : dish.Course == Course.Small ? 0xE0B040u : 0xB5651Du;
                    Part(root.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.34f, 0.015f, 0.34f), ModelFactory.Mat(0xF5F1E8));          // the plate
                    Part(root.transform, PrimitiveType.Sphere, new Vector3(0, 0.05f, 0), new Vector3(0.2f, 0.08f, 0.18f), ModelFactory.Mat(food));     // the food
                    Part(root.transform, PrimitiveType.Sphere, new Vector3(0, 0.3f, 0), new Vector3(0.08f, 0.12f, 0.08f), ModelFactory.Mat(0xFFFFFF)); // steam
                    var col = root.AddComponent<BoxCollider>(); col.size = new Vector3(0.6f, 0.6f, 0.6f); col.center = new Vector3(0, 0.2f, 0);
                    break;
                }
                case IncidentKind.Toilet:
                {
                    var it = _g.S.Item(inc.itemUid);
                    root.transform.position = (it != null ? ItemCentre(it) : new Vector3(inc.cell.x, 0, inc.cell.y)) + Vector3.up * 2.4f;
                    // The visible marker is a UI badge (Hud); this just keeps a click target over the toilets.
                    var col = root.AddComponent<BoxCollider>(); col.size = new Vector3(1.2f, 1.6f, 1.2f);
                    break;
                }
            }
            return root;
        }

        void PlaceCustomer(Service svc, Customer c, CharView v)
        {
            bool hide = c.state == CState.InToilet;
            v.Root.SetActive(!hide);
            if (hide) return;
            Vector3 pos = new Vector3(c.x, c.elev, c.y);
            Vector3 face = Vector3.zero;
            bool seated = false;
            float seatH = 0;
            switch (c.state)
            {
                case CState.Seated:
                    if (c.outdoorSeat >= 0 && c.outdoorSeat < svc.OutdoorSeats.Count)
                    {
                        // Garden bench or rooftop chair (owner request: outdoor customers sit out there).
                        var os = svc.OutdoorSeats[c.outdoorSeat];
                        pos = new Vector3(os.x, os.elev, os.y);
                        face = new Vector3(os.fx, 0, os.fy);
                        seated = true; seatH = 0.45f;
                    }
                    else if (c.seatSlot >= 0)
                    {
                        var it = _g.S.Item(c.seatItem);
                        if (it != null)
                        {
                            Service.SeatPos(it, c.seatSlot, out float sx, out float sy, out float fx, out float fy);
                            pos = new Vector3(sx, 0, sy);
                            face = new Vector3(fx, 0, fy);
                            seated = true;
                            seatH = ModelFactory.SeatHeight(Content.Item(it.id));
                        }
                    }
                    break;
                case CState.Queue:
                case CState.Ordering:
                    if (c.barPoint >= 0 && c.barPoint < svc.BarPoints.Count)
                    {
                        var bp = svc.BarPoints[c.barPoint];
                        int idx = bp.queue.IndexOf(c);
                        var f = new Vector3(bp.cell.x - bp.sx, 0, bp.cell.y - bp.sy).normalized; // away from the bar
                        pos = new Vector3(bp.cell.x, 0, bp.cell.y) + f * (Mathf.Max(0, idx) * 0.55f - 0.15f);
                        face = -f;
                    }
                    break;
                case CState.Playing:
                    if (c.gameItem != 0)
                    {
                        var it = _g.S.Item(c.gameItem);
                        if (it != null) { var ctr = ItemCentre(it); face = (ctr - pos).normalized; }
                    }
                    break;
                case CState.ToiletQueue:
                    if (c.toiletItem != 0)
                    {
                        var it = _g.S.Item(c.toiletItem);
                        if (it != null) { var ctr = ItemCentre(it); face = (ctr - pos).normalized; }
                    }
                    break;
            }
            if (_eventLive && c.watching && (c.state == CState.Seated || c.state == CState.Standing))
                face = (_stagePos - pos).normalized;
            // Bobbing along when the music's good (stretch goal: live music you can hear).
            if (c.watching && c.state == CState.Standing && svc.LiveGenre != null && svc.EventPerf > 50)
                pos.y += Mathf.Abs(Mathf.Sin(Time.time * 6f + c.id * 1.7f)) * 0.05f * Mathf.Clamp01((svc.EventPerf - 50f) / 30f);
            bool moving = c.state is CState.ToBar or CState.ToSeat or CState.ToGame or CState.ToToilet or CState.Leaving or CState.Standing;
            v.Place(pos, face, moving, seated ? seatH : 0, seated);
            v.SetDrink(c.drink != null && c.state != CState.Ordering && c.foodState != 2);
            v.SetPlate(c.foodState == 2 && (c.state == CState.Seated || c.state == CState.Standing) ? c.dish : null);
            v.SetMood(c.mood, c.rowdy, false);
        }

        public bool ShowMoods = true;

        public sealed class CharView
        {
            public GameObject Root;
            public AgentTag Tag;
            Transform _plate, _plateFood; Renderer _plateFoodR; uint _plateCol;
            Transform _body, _head, _hair, _apron, _drink, _marker, _alert, _backpack, _tie, _cap, _scarf, _beanie;
            Renderer _shirtR, _headR, _hairR, _markerR;
            Vector3 _pos, _lastTarget;
            float _bobT;
            public bool Snap;

            public static CharView Create(Transform parent)
            {
                var v = new CharView();
                v.Root = new GameObject("Person");
                v.Root.transform.SetParent(parent);
                v.Tag = v.Root.AddComponent<AgentTag>();
                var col = v.Root.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0, 0.8f, 0); col.height = 1.7f; col.radius = 0.3f;
                v._body = Part(v.Root.transform, PrimitiveType.Capsule, new Vector3(0, 0.55f, 0), new Vector3(0.42f, 0.5f, 0.32f), ModelFactory.Mat(0x888888)).transform;
                v._shirtR = v._body.GetComponent<Renderer>();
                v._head = Part(v.Root.transform, PrimitiveType.Sphere, new Vector3(0, 1.22f, 0), new Vector3(0.34f, 0.36f, 0.34f), ModelFactory.Mat(0xf1c27d)).transform;
                v._headR = v._head.GetComponent<Renderer>();
                v._hair = Part(v.Root.transform, PrimitiveType.Sphere, new Vector3(0, 1.32f, 0.03f), new Vector3(0.36f, 0.24f, 0.36f), ModelFactory.Mat(0x2b1b10)).transform;
                v._hairR = v._hair.GetComponent<Renderer>();
                // Eyes, so you can tell which way people face
                Part(v._head, PrimitiveType.Sphere, new Vector3(-0.18f, 0.05f, -0.42f), new Vector3(0.12f, 0.14f, 0.1f), ModelFactory.Mat(0x111111));
                Part(v._head, PrimitiveType.Sphere, new Vector3(0.18f, 0.05f, -0.42f), new Vector3(0.12f, 0.14f, 0.1f), ModelFactory.Mat(0x111111));
                v._apron = Part(v.Root.transform, PrimitiveType.Cube, new Vector3(0, 0.5f, -0.15f), new Vector3(0.36f, 0.5f, 0.05f), ModelFactory.Mat(0x1a1a1a)).transform;
                v._drink = Part(v.Root.transform, PrimitiveType.Cylinder, new Vector3(0.24f, 0.78f, -0.12f), new Vector3(0.1f, 0.1f, 0.1f), ModelFactory.Mat(0xE39B2E)).transform;
                // Beer reads by its cream foam cap from above (brief 8)
                Part(v._drink, PrimitiveType.Cylinder, new Vector3(0, 1.05f, 0), new Vector3(1.08f, 0.22f, 1.08f), ModelFactory.Mat(0xFFF1C9));
                // A plate of food in front of them while they eat (Phase 8, F8).
                v._plate = Part(v.Root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.74f, -0.46f), new Vector3(0.36f, 0.015f, 0.36f), ModelFactory.Mat(0xF5F1E8)).transform;
                v._plateFood = Part(v._plate, PrimitiveType.Sphere, new Vector3(0f, 2.5f, 0f), new Vector3(0.55f, 4.5f, 0.5f), ModelFactory.Mat(0xB5651D)).transform;
                v._plateFoodR = v._plateFood.GetComponent<Renderer>();
                v._plate.gameObject.SetActive(false);
                // Segment silhouettes (brief 11.2): backpack, tie, flat cap, scarf, beanie
                v._backpack = Part(v.Root.transform, PrimitiveType.Cube, new Vector3(0, 0.7f, 0.2f), new Vector3(0.32f, 0.36f, 0.16f), ModelFactory.Mat(0x34345a)).transform;
                v._tie = Part(v.Root.transform, PrimitiveType.Cube, new Vector3(0, 0.82f, -0.165f), new Vector3(0.07f, 0.28f, 0.02f), ModelFactory.Mat(0x1a1a1a)).transform;
                v._cap = Part(v.Root.transform, PrimitiveType.Cylinder, new Vector3(0, 1.39f, -0.02f), new Vector3(0.38f, 0.04f, 0.4f), ModelFactory.Mat(0x6b5a45)).transform;
                Part(v._cap, PrimitiveType.Cube, new Vector3(0, 0, -0.55f), new Vector3(0.7f, 1f, 0.35f), ModelFactory.Mat(0x6b5a45));
                v._scarf = Part(v.Root.transform, PrimitiveType.Cylinder, new Vector3(0, 1.0f, 0), new Vector3(0.36f, 0.05f, 0.3f), ModelFactory.Mat(0xf2f2f2)).transform;
                v._beanie = Part(v.Root.transform, PrimitiveType.Sphere, new Vector3(0, 1.36f, 0.01f), new Vector3(0.37f, 0.27f, 0.37f), ModelFactory.Mat(0xE9C46A)).transform;
                v._marker = Part(v.Root.transform, PrimitiveType.Cube, new Vector3(0, 1.75f, 0), new Vector3(0.14f, 0.14f, 0.14f), ModelFactory.Glow(0x3ddc84, 1.2f)).transform;
                v._marker.localRotation = Quaternion.Euler(45, 0, 45);
                v._markerR = v._marker.GetComponent<Renderer>();
                v._alert = new GameObject("Alert").transform;
                v._alert.SetParent(v.Root.transform, false);
                v._alert.localPosition = new Vector3(0, 2.0f, 0);
                Part(v._alert, PrimitiveType.Cube, new Vector3(0, 0.12f, 0), new Vector3(0.14f, 0.38f, 0.14f), ModelFactory.Glow(0xff3b3b, 2f));
                Part(v._alert, PrimitiveType.Cube, new Vector3(0, -0.2f, 0), new Vector3(0.14f, 0.12f, 0.14f), ModelFactory.Glow(0xff3b3b, 2f));
                return v;
            }

            public void Dress(uint shirt, uint skin, uint hair, bool tall, bool apron, int seg = -1)
            {
                // Segment silhouettes: the newer crowds reuse the same props in new combinations (task K5).
                _backpack.gameObject.SetActive(seg == (int)Seg.Students || seg == (int)Seg.Tourists);
                _tie.gameObject.SetActive(seg == (int)Seg.YoungPros || seg == (int)Seg.AfterWork);
                _cap.gameObject.SetActive(seg == (int)Seg.Locals || seg == (int)Seg.Tourists);
                _scarf.gameObject.SetActive(seg == (int)Seg.SportsFans || seg == (int)Seg.Couples);
                _beanie.gameObject.SetActive(seg == (int)Seg.Creatives);
                _hair.gameObject.SetActive(seg != (int)Seg.Locals && seg != (int)Seg.Creatives && seg != (int)Seg.Tourists);
                _shirtR.sharedMaterial = ModelFactory.Mat(shirt);
                _headR.sharedMaterial = ModelFactory.Mat(skin);
                _hairR.sharedMaterial = ModelFactory.Mat(hair);
                Root.transform.localScale = Vector3.one * (tall ? 1.0f : 0.92f);
                _apron.gameObject.SetActive(apron);
                _drink.gameObject.SetActive(false);
            }

            public void SetDrink(bool on) => _drink.gameObject.SetActive(on);

            public void SetPlate(DishDef dish)
            {
                bool on = dish != null;
                if (_plate.gameObject.activeSelf != on) _plate.gameObject.SetActive(on);
                if (!on) return;
                uint col = dish.Course == Course.Dessert ? 0x7B3F2Au : dish.Veg ? 0x8FB339u : dish.Course == Course.Small ? 0xE0B040u : 0xB5651Du;
                if (col != _plateCol) { _plateCol = col; _plateFoodR.sharedMaterial = ModelFactory.Mat(col); }
            }

            public void SetMood(float mood, bool rowdy, bool busy)
            {
                _alert.gameObject.SetActive(false);
                bool showMarker = false;
                _marker.gameObject.SetActive(showMarker);
                if (showMarker) _markerR.sharedMaterial = ModelFactory.Glow(mood < 25 ? 0xff4d4d : mood < 40 ? 0xffb347 : 0x3ddc84, 1.3f);
                if (rowdy) _alert.localRotation = Quaternion.Euler(0, Time.time * 180f, 0);
            }

            /// <summary>Optional stop-motion look (visual brief 11.3): figures step at 12 fps, camera stays smooth.</summary>
            public static bool StopMotion;
            float _lastStep = -1;

            public void Place(Vector3 target, Vector3 face, bool moving, float seatH, bool seated)
            {
                if (StopMotion && !Snap)
                {
                    float step = Mathf.Floor(Time.unscaledTime * 12f);
                    if (step == _lastStep) return;
                    _lastStep = step;
                }
                if (Snap) { _pos = target; Snap = false; }
                float k = 1f - Mathf.Exp(-Time.deltaTime * 14f);
                _pos = Vector3.Lerp(_pos, target, k);
                var delta = target - _lastTarget;
                _lastTarget = target;
                Vector3 dir = face;
                if (dir.sqrMagnitude < 0.01f && delta.sqrMagnitude > 0.0001f) dir = delta.normalized;
                if (dir.sqrMagnitude > 0.01f)
                {
                    // models face -z
                    var q = Quaternion.LookRotation(-dir, Vector3.up);
                    Root.transform.rotation = Quaternion.Slerp(Root.transform.rotation, q, 1f - Mathf.Exp(-Time.deltaTime * 10f));
                }
                bool walking = moving && delta.sqrMagnitude > 0.00001f;
                if (walking) _bobT += Time.deltaTime * 12f;
                float bob = walking ? Mathf.Abs(Mathf.Sin(_bobT)) * 0.06f : 0f;
                float y = seated ? Mathf.Max(0, seatH - 0.42f) : 0f;
                Root.transform.position = new Vector3(_pos.x, _pos.y + y + bob, _pos.z); // _pos.y: rooftop height
                _body.localScale = seated ? new Vector3(0.42f, 0.42f, 0.36f) : new Vector3(0.42f, 0.5f, 0.32f);
            }
        }
    }
}
