using System;
using System.Collections.Generic;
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
        Vector2 _downPos; bool _down, _dragging, _qaEvent, _qaSeason; float _pinch;

        /// Game minutes per real second at 1x is 2; the speed buttons multiply it.
        public float Speed = 1f;

        protected abstract PremisesView View { get; }
        protected abstract HudShell Hud { get; }
        /// The game's rules (the subclass keeps its own typed reference too).
        protected abstract PremisesGame Game { get; }
        /// Shows the end-of-day report (the day has just ended and been saved).
        protected abstract void ShowReport();
        protected virtual PremisesState State => Game.State;
        protected virtual Layout Grid => Game.L;
        /// Null if building is allowed right now, or why not ("Wait until you've closed").
        protected virtual string CanBuild => Game.BuildBlockedReason;
        protected virtual string Place(string id, int x, int y, int rot) => Game.Place(id, x, y, rot);
        protected virtual string MoveItem(int uid, int x, int y, int rot) => Game.Move(uid, x, y, rot);
        /// Game-specific keys (a mini-game ...), checked every frame when nothing's typing. Space opens by default.
        protected virtual void GameKeys()
        {
            if (Input.GetKeyDown(KeyCode.Space) && !Game.IsOpen && !Game.InReport) OpenUp();
            if (Input.GetKeyDown(KeyCode.P)) Hud.DoHandsOn(Game);
        }
        protected virtual void OnBuilt() => Save();

        // ---- Starting up (series task E13): the same scene set-up for every game ----

        /// Frame rate, shadows, the shared materials and the sound; call first in Awake.
        protected void BootScene()
        {
            Application.targetFrameRate = 60;
            QualitySettings.shadowDistance = 60;
            QualitySettings.shadows = ShadowQuality.All;
            ModelKit.Init(Resources.Load<Material>("Materials/Lit"), Resources.Load<Material>("Materials/Glow"));
            Audio = gameObject.AddComponent<Sfx>();
        }

        /// A camera looking at the premises from the front, zoomed in by the given factor.
        protected void MakeRig(PremisesState s, float zoom = 0.8f)
        {
            var centre = new Vector3((s.gridW - 1) / 2f, 0, (s.gridH - 1) / 2f - 1.2f);
            Rig = CameraRig.Create(centre, new Vector3(-2, 0, -4), new Vector3(s.gridW + 1, 0, s.gridH + 1));
            Rig.Zoom = Mathf.Min(CameraRig.MaxDist, Rig.Zoom * zoom);
        }

        // ---- The clock: prep, open, report, next morning ----

        /// Opens the doors; flashes why not if it can't.
        public void OpenUp()
        {
            if (Game.PendingEvent != null) { Hud.ShowEvent(Game, Save); return; }
            var e = Game.Open();
            if (e != null) Hud.Flash(e); else OnOpened();
        }

        public void OnOpened() { Speed = 1f; Deselect(); CancelPlace(); Audio.Play("bell", 0.5f); }

        public void SkipDay()
        {
            int guard = 0;
            while (Game.IsOpen && !Game.Tick(0.5f) && ++guard < 20000) { }
            if (Game.InReport) DayOver();
        }

        protected void DayOver()
        {
            var trophies = Game.CheckTrophies();
            Save();
            Audio.Play("till", 0.5f);
            ShowReport();
            foreach (var t in trophies) Hud.Flash("Trophy: " + t.Name + "!", true);
        }

        public void NextDay()
        {
            Game.NextDay();
            if (Game.SeasonJustEnded) Hud.ShowSeasonReview(Game.LastSeason());
            Game.MarkSeasonStart();
            Save(); Hud.MarkDirty(); DailyCheck(); ScenarioCheck();
        }

        /// Call every frame: runs the clock while open (paused under a modal).
        protected void TickClock()
        {
            // Enter on the end-of-day report: on to the next morning (the report's own button does the same).
            // Not Space: the same frame's keys would then open the doors straight away.
            if (Game.InReport && Hud.OverlayOpen && !TextFocused && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            { Hud.CloseOverlay(); NextDay(); return; }
            if (!Game.IsOpen && !Game.InReport) Game.MarkSeasonStart();   // a new career's first season
            // QA (play.html?...&qa=seasonend): a new career jumps to the last day of autumn, so the review shows tonight.
            if (!_qaSeason && Game.State.day == 0 && Game.State.mode == 0 && !Hud.OverlayOpen && Application.absoluteURL != null && Application.absoluteURL.Contains("qa=seasonend"))
            { _qaSeason = true; Game.State.day = 27; Hud.MarkDirty(); }
            if (Game.IsOpen && !Hud.OverlayOpen && Game.Tick(Time.deltaTime * 2f * Speed)) DayOver();
            // QA (play.html?...&qa=event): the first event waits on day one, so the event screen can be checked.
            if (!_qaEvent && !Hud.OverlayOpen && Game.State.day == 0 && Game.Events != null && Application.absoluteURL != null && Application.absoluteURL.Contains("qa=event"))
            { _qaEvent = true; Game.ForceEvent(Game.Events[0].Id); }
            // A morning event waiting (after the report, or in a save just loaded): ask before anything else.
            if (!Game.IsOpen && !Game.InReport && !Hud.OverlayOpen && Game.PendingEvent != null) { CancelPlace(); Hud.ShowEvent(Game, Save); }
        }

        /// Saves between days (never mid-day).
        public void Save()
        {
            if (Game.IsOpen) return;
            SaveState(Game.State);
        }
        protected virtual void OnItemClicked(int uid) => Hud.OpenTab("Build");

        // ---- Saves: one key per game, so games sharing a browser never meet (series task E14) ----

        static string Slug => GamePack.Current?.Slug ?? "game";
        public string SaveKey => Slug + "_save_v1";
        /// The daily challenge saves apart from the career (it never overwrites your career save).
        public string DailyKey => Slug + "_daily_v1";
        public bool HasSave => PlayerPrefs.HasKey(SaveKey);
        public string ScenarioKey => Slug + "_scenario_v1";
        protected void SaveState(PremisesState s) { PlayerPrefs.SetString(s.mode == 3 ? DailyKey : s.mode == 2 ? ScenarioKey : SaveKey, JsonUtility.ToJson(s)); PlayerPrefs.Save(); }
        protected T LoadState<T>() where T : PremisesState => LoadStateFrom<T>(SaveKey);
        protected T LoadStateFrom<T>(string key) where T : PremisesState
        {
            try { return JsonUtility.FromJson<T>(PlayerPrefs.GetString(key)); }
            catch (Exception e) { Debug.LogWarning("Couldn't load: " + e.Message); return null; }
        }

        // ---- The daily challenge (shared): the same start for everyone today, seven days, finish with the most cash ----

        public const int DailyDays = 7;
        public static int DailyDate { get { var d = DateTime.UtcNow; return d.Year * 10000 + d.Month * 100 + d.Day; } }
        static ulong DailySeed => (ulong)DailyDate * 2654435761UL + 12345UL;
        public bool InDaily => Game != null && Game.State.mode == 3;
        string DailyBestKey => Slug + "_daily_best_" + DailyDate;
        /// Today's best finish on this browser, or null if not played yet.
        public int? DailyBest => PlayerPrefs.HasKey(DailyBestKey) ? PlayerPrefs.GetInt(DailyBestKey) : (int?)null;

        /// A new game from a seed and difficulty (for the daily challenge); null if this game has no daily.
        protected virtual PremisesGame MakeCareer(ulong seed, int difficulty) => null;
        /// Switches the runner, view and HUD over to g.
        protected virtual void Bind(PremisesGame g) { }
        bool? _hasDaily;
        public bool HasDaily => _hasDaily ??= MakeCareer(1, 1) != null;

        /// Starts today's challenge from the beginning (the same start every time today).
        public void StartDaily()
        {
            var g = MakeCareer(DailySeed, 1);
            g.State.mode = 3;
            g.State.SetFlag("daily_date", DailyDate);
            // QA (play.html?...&qa=dailyend): start on the last day, so the result screen can be checked.
            if (Application.absoluteURL != null && Application.absoluteURL.Contains("qa=dailyend")) g.State.day = DailyDays - 1;
            Bind(g);
            Save();
        }

        // ---- Scenarios (shared): a set-up start, a target and a deadline ----

        public IList<Scenario> Scenarios => _scenarios ??= MakeCareer(1, 1)?.Scenarios;
        IList<Scenario> _scenarios;
        public bool ScenarioWon(string id) => PlayerPrefs.GetInt(Slug + "_scenario_won_" + id, 0) == 1;

        public void StartScenario(string id)
        {
            var g = MakeCareer((ulong)DateTime.Now.Ticks, 1);
            if (!g.StartScenario(id)) return;
            Bind(g);
            Save();
        }

        void ScenarioCheck()
        {
            if (Game.State.mode != 2) return;
            var sc = Game.CurrentScenario;
            int r = Game.CheckScenario();
            if (sc == null || r == 0) return;
            Game.State.pendingCard = null;
            if (r == 1) { PlayerPrefs.SetInt(Slug + "_scenario_won_" + sc.Id, 1); }
            PlayerPrefs.DeleteKey(ScenarioKey); PlayerPrefs.Save();
            Hud.ShowScenarioResult(sc, r == 1, Game.State.day, () => StartScenario(sc.Id));
        }

        /// Called after each night in the challenge: after the seventh, the result.
        void DailyCheck()
        {
            if (!InDaily || Game.State.day < DailyDays) return;
            Game.State.pendingCard = null;
            int score = (int)Math.Round(Game.State.cash);
            var best = DailyBest;
            bool newBest = best == null || score > best.Value;
            if (newBest) { PlayerPrefs.SetInt(DailyBestKey, score); PlayerPrefs.Save(); }
            PlayerPrefs.DeleteKey(DailyKey);
            Hud.ShowDailyResult(score, newBest ? (int?)null : best, StartDaily);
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
