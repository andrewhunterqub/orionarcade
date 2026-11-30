using System;
using Cafe.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Cafe.Game
{
    /// Owns the café game: boots the scene, runs the clock, turns clicks into building, saves (series task C1).
    public sealed class CafeRunner : MonoBehaviour
    {
        public const string SaveKey = "cafe_save_v1"; // the café's own key: games in the arcade share a browser store (E14)
        public CafeGame G;
        public CafeView World;
        public CameraRig Rig;
        public CafeHud Ui;
        public Sfx Audio;
        public float Speed = 1f;                      // game minutes per real second at 1x: 2
        public bool TextFocused;

        public string PlaceId; int _placeRot; int _moveUid;
        public int SelectedUid;
        public bool Placing => PlaceId != null;
        Vector2 _downPos; bool _down, _dragging; float _pinch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<CafeRunner>() != null) return;
            new GameObject("Cafe").AddComponent<CafeRunner>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.shadowDistance = 60;
            QualitySettings.shadows = ShadowQuality.All;
            ModelKit.Init(Resources.Load<Material>("Materials/Lit"), Resources.Load<Material>("Materials/Glow"));
            Audio = gameObject.AddComponent<Sfx>();
            G = CafeGame.NewCareer((ulong)DateTime.Now.Ticks);
            var s = G.S;
            var centre = new Vector3((s.gridW - 1) / 2f, 0, (s.gridH - 1) / 2f - 1.2f);
            Rig = CameraRig.Create(centre, new Vector3(-2, 0, -4), new Vector3(s.gridW + 1, 0, s.gridH + 1));
            Rig.Zoom = Mathf.Min(CameraRig.MaxDist, Rig.Zoom * 0.8f);
            World = CafeView.Create(Rig, G);
            Ui = new CafeHud(this);
            Ui.ShowTitle();
        }

        // =====================================================================================
        //  Saves
        // =====================================================================================

        public bool HasSave => PlayerPrefs.HasKey(SaveKey);

        public bool Continue()
        {
            try
            {
                var s = JsonUtility.FromJson<CafeState>(PlayerPrefs.GetString(SaveKey));
                if (s == null) return false;
                if (s.awareness == null || s.awareness.Length != CafeContent.Segments.Count) s.awareness = new float[CafeContent.Segments.Count];
                foreach (var p in CafeContent.Products) if (s.Menu(p.Id) == null) s.menu.Add(new MenuItem { id = p.Id, price = p.Price, on = false });
                Switch(new CafeGame(s));
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Couldn't load: " + e.Message); return false; }
        }

        public void NewCareer(int difficulty)
        {
            Switch(CafeGame.NewCareer((ulong)DateTime.Now.Ticks, difficulty));
            Save();
        }

        void Switch(CafeGame g)
        {
            G = g;
            CancelPlace(); Deselect();
            World.Bind(g);
            Speed = 1f;
        }

        public void Save()
        {
            if (G.Phase == Phase.Open) return;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(G.S));
            PlayerPrefs.Save();
        }

        // =====================================================================================
        //  The clock
        // =====================================================================================

        public void OnOpened() { Speed = 1f; Deselect(); CancelPlace(); Audio.Play("bell", 0.5f); }

        public void SkipDay()
        {
            int guard = 0;
            while (G.Phase == Phase.Open && !G.Tick(0.5f) && ++guard < 20000) { }
            if (G.Phase == Phase.Report) DayOver();
        }

        void DayOver()
        {
            Save();
            Audio.Play("till", 0.5f);
            Ui.ShowReport(G.LastDay);
        }

        public void NextDay() { G.NextDay(); Save(); Ui.MarkDirty(); }

        void Update()
        {
            if (G.Phase == Phase.Open && !Ui.OverlayOpen)
            {
                float minutes = Time.deltaTime * 2f * Speed;
                if (G.Tick(minutes)) DayOver();
            }
            HandleInput();
            Ui.Update();
        }

        // =====================================================================================
        //  Building
        // =====================================================================================

        public void StartPlace(string id)
        {
            if (G.Phase == Phase.Open) { Ui.Flash("Wait until you've closed"); return; }
            PlaceId = id; _moveUid = 0; _placeRot = 0;
        }

        public void StartMove(int uid)
        {
            var it = G.S.Item(uid);
            if (it == null) return;
            PlaceId = it.id; _moveUid = uid; _placeRot = it.rot;
        }

        public void CancelPlace() { PlaceId = null; _moveUid = 0; World?.Ghost(null, 0, 0, 0, false); }
        public void Deselect() { SelectedUid = 0; World?.Select(0); }

        bool FloorCell(Vector2 screen, out int x, out int y)
        {
            x = y = 0;
            var ray = Rig.Cam.ScreenPointToRay(screen);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float t = -ray.origin.y / ray.direction.y;
            if (t < 0) return false;
            var p = ray.origin + ray.direction * t;
            var d = PlaceId != null ? Catalog.Item(PlaceId) : null;
            int w = 1, h = 1;
            if (d != null) Layout.Size(d, _placeRot, out w, out h);
            x = Mathf.RoundToInt(p.x - (w - 1) / 2f); y = Mathf.RoundToInt(p.z - (h - 1) / 2f);
            return true;
        }

        void HandleInput()
        {
            if (TextFocused) return;
            if (Ui.OverlayOpen) return;
            Vector2 mouse = Input.mousePosition;
            bool overUi = Ui.PointerOverUi(mouse);
            if (Input.GetKeyDown(KeyCode.Escape)) { if (Placing) CancelPlace(); else Deselect(); }
            if (Placing && (Input.GetKeyDown(KeyCode.R) || Input.GetMouseButtonDown(1))) _placeRot = (_placeRot + 1) % 4;
            if (Input.GetKeyDown(KeyCode.Q)) Rig.Rotate(-1);
            if (Input.GetKeyDown(KeyCode.E)) Rig.Rotate(1);
            if (Input.GetKeyDown(KeyCode.P)) Ui.DoPour();
            if (Input.GetKeyDown(KeyCode.Space) && G.Phase == Phase.Prep) { var e = G.Open(); if (e != null) Ui.Flash(e); else OnOpened(); }

            // Placement ghost
            if (Placing && !overUi && FloorCell(mouse, out int gx, out int gy))
            {
                string err = _moveUid != 0 ? G.L.CanPlace(PlaceId, gx, gy, _placeRot, _moveUid) : G.L.CanPlace(PlaceId, gx, gy, _placeRot);
                World.Ghost(PlaceId, gx, gy, _placeRot, err == null);
            }
            else if (Placing) World.Ghost(null, 0, 0, 0, false);

            // Camera: wheel and pinch zoom, drag to pan.
            float wheel = Input.mouseScrollDelta.y;
            if (!overUi && Mathf.Abs(wheel) > 0.01f) Rig.ZoomBy(-wheel * 0.12f);
            if (Input.touchCount == 2)
            {
                float d = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
                if (_pinch > 0) Rig.ZoomBy((_pinch - d) / 400f);
                _pinch = d; _down = false; return;
            }
            _pinch = 0;
            if (Input.GetMouseButtonDown(0) && !overUi) { _down = true; _dragging = false; _downPos = mouse; }
            if (_down && Input.GetMouseButton(0))
            {
                if (!_dragging && (mouse - _downPos).magnitude > 12f) _dragging = true;
                if (_dragging) { Rig.Pan(mouse - _downPos); _downPos = mouse; }
            }
            if (_down && Input.GetMouseButtonUp(0))
            {
                _down = false;
                if (!_dragging && !overUi) Click(mouse);
            }
        }

        void Click(Vector2 screen)
        {
            if (Placing)
            {
                if (!FloorCell(screen, out int x, out int y)) return;
                string err = _moveUid != 0 ? G.Move(_moveUid, x, y, _placeRot) : G.Place(PlaceId, x, y, _placeRot);
                if (err != null) { Ui.Flash(err); Audio.Play("error", 0.4f); return; }
                Audio.Play("place", 0.5f);
                if (_moveUid != 0) { var uid = _moveUid; CancelPlace(); SelectedUid = uid; World.Select(uid); }
                Ui.MarkDirty();
                Save();
                return;
            }
            var ray = Rig.Cam.ScreenPointToRay(screen);
            if (Physics.Raycast(ray, out var hit, 200f) && hit.collider.GetComponentInParent<ItemPick>() is ItemPick pick)
            {
                SelectedUid = pick.Uid; World.Select(pick.Uid);
                Ui.OpenTab("Build");
                return;
            }
            Deselect(); Ui.MarkDirty();
        }
    }
}
