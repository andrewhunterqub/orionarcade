using System;
using Orion.LetsOpenA.UI;
using UnityEngine;

namespace Orion.LetsOpenA.View
{
    /// The shared game loop's input side (series task E13): camera control (drag, wheel, pinch, Q/E), building
    /// (placement ghost, R or right-click to rotate, click to place or move), selecting items, and saves keyed by
    /// the game's slug. A game subclasses it, sets World/Ui/Rig, and supplies the rules through the abstract members.
    public abstract class PremisesRunner : MonoBehaviour
    {
        public CameraRig Rig;
        public Sfx Audio;
        public bool TextFocused;
        public string PlaceId; protected int _placeRot, _moveUid;
        public int SelectedUid;
        public bool Placing => PlaceId != null;
        Vector2 _downPos; bool _down, _dragging; float _pinch;

        protected abstract PremisesView View { get; }
        protected abstract HudShell Hud { get; }
        protected abstract PremisesState State { get; }
        protected abstract Layout Grid { get; }
        /// Null if building is allowed right now, or why not ("Wait until you've closed").
        protected abstract string CanBuild { get; }
        protected abstract string Place(string id, int x, int y, int rot);
        protected abstract string MoveItem(int uid, int x, int y, int rot);
        /// Game-specific keys (open the doors, a mini-game ...), checked every frame when nothing's typing.
        protected virtual void GameKeys() { }
        protected virtual void OnBuilt() { }
        protected virtual void OnItemClicked(int uid) => Hud.OpenTab("Build");

        // ---- Saves: one key per game, so games sharing a browser never meet (series task E14) ----

        public string SaveKey => (GamePack.Current?.Slug ?? "game") + "_save_v1";
        public bool HasSave => PlayerPrefs.HasKey(SaveKey);
        protected void SaveState(PremisesState s) { PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(s)); PlayerPrefs.Save(); }
        protected T LoadState<T>() where T : PremisesState
        {
            try { return JsonUtility.FromJson<T>(PlayerPrefs.GetString(SaveKey)); }
            catch (Exception e) { Debug.LogWarning("Couldn't load: " + e.Message); return null; }
        }

        // ---- Building ----

        public void StartPlace(string id)
        {
            var why = CanBuild;
            if (why != null) { Hud.Flash(why); return; }
            PlaceId = id; _moveUid = 0; _placeRot = 0;
        }

        public void StartMove(int uid)
        {
            var it = State.Item(uid);
            if (it == null) return;
            PlaceId = it.id; _moveUid = uid; _placeRot = it.rot;
        }

        public void CancelPlace() { PlaceId = null; _moveUid = 0; if (View != null) View.Ghost(null, 0, 0, 0, false); }
        public void Deselect() { SelectedUid = 0; if (View != null) View.Select(0); }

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

        /// Call every frame from the game's Update.
        protected void HandleInput()
        {
            if (TextFocused || Hud.OverlayOpen) return;
            Vector2 mouse = Input.mousePosition;
            bool overUi = Hud.PointerOverUi(mouse);
            if (Input.GetKeyDown(KeyCode.Escape)) { if (Placing) CancelPlace(); else Deselect(); }
            if (Placing && (Input.GetKeyDown(KeyCode.R) || Input.GetMouseButtonDown(1))) _placeRot = (_placeRot + 1) % 4;
            if (Input.GetKeyDown(KeyCode.Q)) Rig.Rotate(-1);
            if (Input.GetKeyDown(KeyCode.E)) Rig.Rotate(1);
            GameKeys();

            if (Placing && !overUi && FloorCell(mouse, out int gx, out int gy))
            {
                string err = _moveUid != 0 ? Grid.CanPlace(PlaceId, gx, gy, _placeRot, _moveUid) : Grid.CanPlace(PlaceId, gx, gy, _placeRot);
                View.Ghost(PlaceId, gx, gy, _placeRot, err == null);
            }
            else if (Placing) View.Ghost(null, 0, 0, 0, false);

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
                string err = _moveUid != 0 ? MoveItem(_moveUid, x, y, _placeRot) : Place(PlaceId, x, y, _placeRot);
                if (err != null) { Hud.Flash(err); Audio?.Play("error", 0.4f); return; }
                Audio?.Play("place", 0.5f);
                if (_moveUid != 0) { var uid = _moveUid; CancelPlace(); SelectedUid = uid; View.Select(uid); }
                Hud.MarkDirty();
                OnBuilt();
                return;
            }
            var ray = Rig.Cam.ScreenPointToRay(screen);
            if (Physics.Raycast(ray, out var hit, 200f) && hit.collider.GetComponentInParent<ItemPick>() is ItemPick pick)
            {
                SelectedUid = pick.Uid; View.Select(pick.Uid);
                OnItemClicked(pick.Uid);
                return;
            }
            Deselect(); Hud.MarkDirty();
        }
    }
}
