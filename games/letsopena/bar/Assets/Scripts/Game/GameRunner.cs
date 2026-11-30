using System;
using Loab.Sim;
using UnityEngine;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;

namespace Loab.Game
{
    /// <summary>Owns the Game, drives the real-time Service phase and turns pointer input into commands.</summary>
    public sealed class GameRunner : MonoBehaviour
    {
        public const string SaveKey = "loab_save_v1";

        public Sim.Game G;
        public WorldView World;
        public CameraRig Rig;
        public Hud Ui;
        public Sfx Audio;
        public TiltShift Blur;

        // Interaction state
        public string PlaceId;      // item being placed from the catalogue
        public int PlaceRot;
        public PlacedItem Selected;
        public bool Moving;         // moving the selected item
        public Customer Inspected;
        public float SpeedMult = 1f;
        /// Night length setting (task U2): 1 = six real minutes at 1x, 0.6 = ten minutes.
        public float Pace = 1f;
        public bool Paused;

        Vector2 _downPos;
        bool _down, _dragging;
        float _pinchDist;
        float _tickAcc;
        int _lastEventPhase;
        int _hoverX = int.MinValue, _hoverY;
        bool _hoverOk;
        string _hoverErr;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<GameRunner>() != null) return;
            new GameObject("LOAB").AddComponent<GameRunner>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.shadowDistance = 100;
            QualitySettings.pixelLightCount = 8;
            QualitySettings.shadows = ShadowQuality.All;
            ModelFactory.Init(Resources.Load<Material>("Materials/Lit"), Resources.Load<Material>("Materials/Glow"));
            Audio = gameObject.AddComponent<Sfx>();
            // Start with a fresh career in the background of the title screen so there's something to look at.
            G = Sim.Game.NewCareer((ulong)DateTime.Now.Ticks, 1);
            BuildScene();
            Ui = new Hud(this);
            Ui.ShowTitle();
        }

        void BuildScene()
        {
            var s = G.S;
            var centre = new Vector3((s.gridW - 1) / 2f, 0, (s.gridH - 1) / 2f);
            Rig = CameraRig.Create(centre, new Vector3(-2, 0, -4), new Vector3(s.gridW + 1, 0, s.gridH + 1));
            Blur = Rig.Cam.gameObject.AddComponent<TiltShift>();
            Blur.Mat = Resources.Load<Material>("Materials/TiltShift");
            Blur.Enabled = PlayerPrefs.GetInt("loab_blur", 1) == 1;
            WorldView.CharView.StopMotion = PlayerPrefs.GetInt("loab_stopmo", 0) == 1;
            Pace = PlayerPrefs.GetInt("loab_long_nights", 0) == 1 ? 0.6f : 1f;
            World = WorldView.Create(G, Rig);
        }

        // =====================================================================================
        //  Game lifecycle
        // =====================================================================================

        // Career, scenario and sandbox each get their own save slot, so trying one never wipes another.
        public static string KeyFor(int mode) => mode == 0 ? SaveKey : mode == 2 ? "loab_save_scenario" : mode == 3 ? "loab_save_daily" : "loab_save_sandbox";
        public int LastMode => PlayerPrefs.GetInt("loab_last_mode", 0);
        public bool HasSaveFor(int mode) => PlayerPrefs.HasKey(KeyFor(mode));
        public bool HasSave => HasSaveFor(LastMode);

        // Visual-check shortcuts (?qa=late, ?qa=prestige, ?qa=winter) for testing late-game screens.
        // Set this to false before a wider launch (owner item D8): one line turns them all off.
        public const bool QaHooksEnabled = true;
        public static bool IsQa(string name) => QaHook(name);
        static bool QaHook(string name) => QaHooksEnabled && Application.absoluteURL != null && Application.absoluteURL.Contains("qa=" + name);

        public void NewCareer(int difficulty)
        {
            var g = Sim.Game.NewCareer((ulong)DateTime.Now.Ticks, difficulty);
            // "?qa=late" in the page URL (visual checks only, task X1): start late in the career with money
            // and reputation, so the late-game screens (beer garden, second bar) can be reached in a test walk.
            if (QaHook("late"))
            {
                g.S.day = 7 * 19; g.S.reputation = 88; g.S.cash = 50000;
                for (int i = 0; i < g.S.items.Count; i += 2) g.S.items[i].wear = 80; // half the furniture well worn, to check wear tinting
                g.Recompute();
            }
            if (QaHook("prestige")) { g.S.garden = g.S.kitchen = g.S.rooftop = g.S.brewery = g.S.lateLicence = g.S.functionRoom = g.S.rooms = true; g.S.day = 3 * 28 + 3; g.S.weather = "Sunny"; g.Recompute(); } // visual check of the prestige builds
            if (QaHook("awards")) { g.S.day = 3 * 28 + 22; g.S.rating = 4.8f; g.S.reputation = 90; g.S.tags.AddRange(new[] { "Great Service", "Hidden Gem", "Best Comedy Night" }); g.S.pendingCard = "awards"; g.Recompute(); } // the ceremony, won
            if (QaHook("rush") || QaHook("pint") || QaHook("shake")) Sim.Service.RushQueueMin = 1; // rush hour offered as soon as anyone queues
            foreach (var k in new[] { "inspector", "flood", "power", "keg" }) if (QaHook("crisis-" + k)) Sim.Service.ForceCrisis = k; // E7: a crisis an hour into every night
            if (QaHook("custom")) // the customisation options on show: a painted bar, zones and a frontage
            {
                foreach (var it in g.S.items) if (Content.Item(it.id)?.Fn == ItemFn.BarCounter || it.id == "pub_table") it.tint = 0x1f3b5c;
                g.S.barFloor = "victorian"; g.S.featureWall = "damask"; g.S.signColor = 0x7a1f2b; g.S.awningColor = 0x7a1f2b;
                g.S.facadeColor = 0x1f3b2c; g.S.doorColor = 0x7a1f2b; g.S.signStyle = 1; g.S.planterStyle = 2; g.S.baskets = g.S.festoon = g.S.lanterns = g.S.aboard = true;
                g.S.posters.AddRange(new[] { "quiz", "ale", "dogs" });
                g.Recompute();
            }
            if (QaHook("pride")) { g.S.day = 3 * 28 + 11; g.S.weather = "Sunny"; g.Recompute(); } // a city week: rainbow bunting
            if (QaHook("snow")) { g.S.day = 28 + 5; g.S.weather = "Rain"; g.Recompute(); }          // winter rain falls as snow; the markets are up
            if (QaHook("street")) { g.S.day = 7 * 10; g.S.reputation = 55; Sim.Neighbourhood.Init(g.S, new Rng(5)); g.S.gentrify = 0.55f; g.Recompute(); } // E4: the street card
            if (QaHook("food")) // Phase 8: a galley kitchen, a chef, a floor runner and six dishes on
            {
                g.S.galley = true; g.S.reputation = 30; g.S.cash = 20000;
                var ch = Sim.Economy.MakeApplicant(g.S, new Rng(9), Sim.Roles.Chef, 13); ch.wage = 110; g.S.staff.Add(ch);
                var fl = Sim.Economy.MakeApplicant(g.S, new Rng(10), Sim.Roles.Floor, 11); fl.wage = 70; g.S.staff.Add(fl);
                foreach (var id in new[] { "burger", "fish_chips", "pie", "loaded_fries", "wings", "curry" }) g.ToggleDish(id);
                g.Recompute();
            }
            if (QaHook("veteran")) // Phase 9: a finished career with trophies, a weekly challenge and the Retire button
            {
                g.S.day = 7 * 30; g.S.reputation = 82; g.S.cash = 60000; g.S.goalIndex = Sim.Goals.Career.Count; g.S.stats.nights = 200;
                g.S.trophies.AddRange(new[] { "first_night", "big_night", "takings_2k", "ten_k", "rep_50", "theme", "events_25", "viral", "pints_25", "bar_of_year", "year", "regulars_25" });
                g.S.weekly = "big_night"; g.S.weeklyStart = g.S.day; g.S.weeklyTarget = 2400; g.S.weeklyStreak = 3;
                g.Recompute();
            }
            if (QaHook("winter")) { g.S.day = 28 + 10; g.Recompute(); } // visual check of winter decorations
            if (QaHook("worn")) { foreach (var it in g.S.items) it.wear = 80; g.S.cleanliness = 30; g.Recompute(); } // first-person wear decals at their heaviest
            G = g;
            Ui.Tip("welcome");
            Load(g);
        }

        public void NewScenario(string id)
        {
            var g = Sim.Game.NewScenario(id, (ulong)DateTime.Now.Ticks);
            G = g;
            Load(g);
        }

        /// Today's daily challenge (E8), by the UTC date so everyone plays the same night.
        public void NewDaily() { var g = Sim.Game.NewDaily(DateTime.UtcNow.Date); G = g; Load(g); }

        /// Walk round a bar another player shared (E9). Never saved.
        public LoabBoard.SharedBar Visiting;
        public void LoadGame(Sim.Game g) { G = g; Load(g); }
        public void Visit(Sim.Game g, LoabBoard.SharedBar bar) { Visiting = bar; G = g; Load(g); Ui.ShowVisitBanner(); }

        public void NewSandbox() => Load(Sim.Game.NewSandbox((ulong)DateTime.Now.Ticks));

        public bool Continue(int mode = -1)
        {
            if (mode < 0) mode = LastMode;
            try
            {
                var json = PlayerPrefs.GetString(KeyFor(mode), null);
                if (string.IsNullOrEmpty(json)) return false;
                var s = JsonUtility.FromJson<GameState>(json);
                if (s == null || s.items == null || s.items.Count == 0) return false;
                Load(new Sim.Game(s));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Couldn't load save: " + e.Message);
                return false;
            }
        }

        /// Swaps in a different game in the same save slot (the second venue, task P5).
        public void SwitchTo(Sim.Game g) => Load(g);

        void Load(Sim.Game g)
        {
            if (Rig != null && Rig.FirstPerson) StopWalk();
            G = g;
            G.Changed += () => Ui?.MarkDirty();
            World.Bind(G);
            Rig.Target = new Vector3((g.S.gridW - 1) / 2f, 0, (g.S.gridH - 1) / 2f - 1.6f);
            Rig.SetBounds(new Vector3(-2, 0, -4), new Vector3(g.S.gridW + 1, 0, g.S.gridH + 1));
            ClearInteraction();
            Paused = false; SpeedMult = 1;
            Ui.OnGameLoaded();
            Save();
            Resources.UnloadUnusedAssets(); // frees the previous model's combined meshes
        }

        public void Save()
        {
            // Only save at a day boundary (Prep) or game over. Saving on the report would replay that night on load.
            if (G == null || (G.Phase != Phase.Prep && G.Phase != Phase.GameOver)) return;
            if (G.S.mode == 4) return; // visiting someone else's bar (E9): look, don't keep
            try
            {
                PlayerPrefs.SetString(KeyFor(G.S.mode), JsonUtility.ToJson(G.S));
                PlayerPrefs.SetInt("loab_last_mode", G.S.mode);
                PlayerPrefs.Save();
            }
            catch (Exception e) { Debug.LogWarning("Save failed: " + e.Message); }
        }

        /// <summary>The room got bigger: rebuild the model and re-centre the camera.</summary>
        public void OnExpanded()
        {
            ClearInteraction();
            World.Bind(G);
            var s = G.S;
            Rig.Target = new Vector3((s.gridW - 1) / 2f, 0, (s.gridH - 1) / 2f - 1.6f);
            Rig.SetBounds(new Vector3(-2, 0, -4), new Vector3(s.gridW + 1, 0, s.gridH + 1));
            Rig.Zoom = Mathf.Min(CameraRig.MaxDist, Rig.Zoom * (s.gridW / 16f));
            Audio.Play("fanfare", 0.5f);
            Ui.Flash("The wall's down! You've got room to grow.");
            Save();
            Resources.UnloadUnusedAssets();
        }

        // ---- Device tiers (visual brief 16.2): step quality down if the frame rate can't keep up.
        int _tier = 2;
        // "?quality=high" in the page URL keeps full quality (for screenshots and visual checks on slow machines).
        static readonly bool PinnedQuality = Application.absoluteURL != null && Application.absoluteURL.Contains("quality=high");
        float _dtAvg = 1f / 60f, _tierTimer;

        void AutoQuality()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.25f);
            _dtAvg = Mathf.Lerp(_dtAvg, dt, 0.02f);
            _tierTimer += dt;
            if (_tierTimer < 6f || _tier == 0 || Time.realtimeSinceStartup < 20f || PinnedQuality) return;
            _tierTimer = 0;
            if (_dtAvg > 1f / 28f)
            {
                _tier--;
                if (_tier == 1) { QualitySettings.pixelLightCount = 4; QualitySettings.shadows = ShadowQuality.HardOnly; QualitySettings.shadowDistance = 60; }
                else { QualitySettings.pixelLightCount = 2; QualitySettings.shadows = ShadowQuality.Disable; Blur.Enabled = false; Ui?.SetGrain(false); WorldView.HalosOn = false; }
                Debug.Log($"LOAB: lowered quality to tier {_tier} (avg {1f / _dtAvg:0} fps)");
            }
        }

        public void SetBlur(bool on)
        {
            Blur.Enabled = on;
            PlayerPrefs.SetInt("loab_blur", on ? 1 : 0);
        }

        /// <summary>Tilt-shift rules from the visual brief (5.2): stronger when zoomed in, gentle while building.</summary>
        void UpdateBlur()
        {
            float t = Rig.ZoomT;
            bool building = G.Phase == Phase.Prep && (PlaceId != null || Moving);
            float strength = Mathf.Lerp(0.55f, 1f, t);
            float band = Mathf.Lerp(0.3f, 0.15f, t);
            if (building) { strength *= 0.3f; band = 0.35f; }
            if (Rig.FirstPerson) { strength = 0f; band = 0.5f; } // no miniature lens at eye height (E13)
            Blur.Strength = Mathf.Lerp(Blur.Strength, strength, 0.15f);
            Blur.Band = Mathf.Lerp(Blur.Band, band, 0.15f);
            Blur.Softness = Mathf.Lerp(0.3f, 0.2f, t);
            Blur.Spread = Mathf.Lerp(1.1f, 1.8f, t);
            // The sharp band follows what you're looking at (brief 5.1).
            float focus = 0.5f;
            Vector3? subject = null;
            if (G.Phase == Phase.Service && World.EventLive) subject = World.StagePos + Vector3.up;
            else if (Inspected != null) subject = new Vector3(Inspected.x, 1f, Inspected.y);
            else if (Selected != null) subject = WorldView.ItemCentre(Selected);
            if (subject.HasValue)
            {
                var sp = Rig.Cam.WorldToViewportPoint(subject.Value);
                if (sp.z > 0) focus = Mathf.Clamp(sp.y, 0.25f, 0.75f);
            }
            Blur.Focus = Mathf.Lerp(Blur.Focus, focus, 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.3f * 3f));
        }

        public void DeleteSave() { if (G != null) PlayerPrefs.DeleteKey(KeyFor(G.S.mode)); PlayerPrefs.Save(); }

        public void OpenDoors()
        {
            ClearInteraction();
            Save(); // keep tonight's Prep decisions
            var err = G.OpenDoors();
            if (err != null) { Ui.Flash(err); return; }
            Paused = false; SpeedMult = 1;
            Audio.Play("bell");
            if (G.Phase == Phase.Service) Ui.OnServiceStart();
            else Ui.OnReport();
        }

        public void SkipToClose()
        {
            if (G.Phase != Phase.Service) return;
            G.Svc.RunToEnd();
            G.Svc.SoundCues.Clear(); // don't play a whole night's cues at once
            G.EndServiceIfDone();
            if (G.Phase == Phase.Report) { ClearInteraction(); Audio.Play("till"); Ui.OnReport(); }
        }

        /// <summary>Leave to the title. Mid-service, the night is abandoned and the game reloads from the last save.</summary>
        public void QuitToTitle()
        {
            Paused = false;
            if (G.S.mode == 4) { Audio.Ambience(0); Audio.Music(null, 0); Visiting = null; Ui.ShowVisitBanner(); Ui.ShowTitle(); return; } // a visit is never saved
            if (G.Phase == Phase.Service)
            {
                Audio.Ambience(0);
                Audio.Music(null, 0);
                if (!Continue(G.S.mode)) Load(Sim.Game.NewCareer((ulong)DateTime.Now.Ticks, 1));
            }
            else Save();
            Ui.ShowTitle();
        }

        public void NextDay()
        {
            G.NextDay();
            Save();
            Ui.OnPrep();
        }

        // =====================================================================================
        //  Interaction
        // =====================================================================================

        public void ClearInteraction()
        {
            PlaceId = null; Moving = false; Selected = null; Inspected = null;
            World?.HideGhost(); World?.Select(null);
            _hoverX = int.MinValue;
        }

        public void BeginPlace(string itemId)
        {
            ClearInteraction();
            PlaceId = itemId;
            PlaceRot = 0;
        }

        public void BeginMove()
        {
            if (Selected == null) return;
            Moving = true;
            PlaceRot = Selected.rot;
        }

        public void RotateSelectedOrGhost()
        {
            if (PlaceId != null || Moving) { PlaceRot = (PlaceRot + 1) % 4; _hoverX = int.MinValue; return; }
            if (Selected != null)
            {
                var err = G.Execute(new MoveCmd { Uid = Selected.uid, X = Selected.x, Y = Selected.y, Rot = (Selected.rot + 1) % 4 });
                if (err != null) Ui.Flash(err); else { Selected = G.S.Item(Selected.uid); World.Select(Selected); Audio.Play("place"); }
            }
        }

        public void SellSelected()
        {
            if (Selected == null) return;
            var err = G.Execute(new SellCmd { Uid = Selected.uid });
            if (err != null) { Ui.Flash(err); return; }
            Audio.Play("till");
            ClearInteraction();
        }

        void Update()
        {
            if (G == null) return;
            HandleKeys();
            if (!Walking) HandlePointer();
            if (G.Phase == Phase.Service && !Ui.TitleOpen) TickService();
            UpdateGhost();
            UpdateBlur();
            AutoQuality();
            if (G != null && G.Phase == Phase.Prep) Audio.Music(G.S.music, 0.12f); // a quiet preview while you plan
            if (G != null) Audio.Outdoors(G.S.weather, G.S.Season == 1, G.Phase == Phase.Service, !Ui.TitleOpen && G.Phase != Phase.GameOver); // weather and the street (E14)
            Ui.Update();
        }

        void TickService()
        {
            var svc = G.Svc;
            if (svc == null) return;
            if (!Paused)
            {
                // 1x = one game minute per real second (a 6-minute evening).
                _tickAcc += Time.deltaTime * SpeedMult * Pace / Service.Tick;
                int steps = Mathf.Min((int)_tickAcc, 400);
                _tickAcc -= steps;
                int before = svc.Messages.Count;
                float takings = svc.Takings;
                int served = svc.Served, arrivals = svc.Arrivals;
                for (int i = 0; i < steps && !svc.Finished; i++) svc.Step();
                if (svc.Served > served) Audio.Served(UnityEngine.Random.value < 0.6f);           // glass clinks follow the service (E14)
                if (svc.Arrivals > arrivals && UnityEngine.Random.value < 0.5f) Audio.Play("door", 0.1f);
                for (int i = before; i < svc.Messages.Count; i++) Ui.Toast(svc.Messages[i]);
                foreach (var cue in svc.SoundCues) { Audio.Play(cue, 0.45f); if (cue == "goal") Audio.Play("cheer", 0.55f); }
                svc.SoundCues.Clear();
                if (svc.EventPhase == 4 && _lastEventPhase != 4 && (svc.EventOutcome == "Hit" || svc.EventOutcome == "Viral hit")) Audio.Play("cheer", 0.7f);
                _lastEventPhase = svc.EventPhase;
                if (svc.Takings > takings && Time.frameCount % 3 == 0) Audio.Play("till", 0.25f);
            }
            // The crowd: a murmur, or a roar when it's packed and lively (E14).
            float energy = svc.V.Axes[Sim.Axis.Energy] / 100f + svc.RowdyNow * 0.08f + (svc.Event != null && svc.EventPhase >= 1 && svc.EventPhase <= 3 && svc.Event.kind == Sim.EventKinds.Match ? 0.3f : 0f) - (svc.Candlelit ? 0.3f : 0f);
            Audio.Crowd(svc.Inside, energy);
            // The bar's own music under the crowd, scaled by its volume setting (task V1). Bands and the match take over.
            bool liveAct = svc.Event != null && svc.EventPhase >= 1 && svc.EventPhase <= 3 && (svc.Event.kind == Sim.EventKinds.LiveMusic || svc.Event.kind == Sim.EventKinds.Match);
            // A musical act plays its own genre, loud, over the room (stretch goal: live music you can hear).
            var liveGenre = svc.LiveGenre;
            if (svc.PowerOut) Audio.Music(svc.Candlelit ? "folk" : null, svc.Candlelit ? 0.4f : 0); // dead speakers; candles mean a guitar
            else if (liveGenre != null) Audio.Music(liveGenre, 0.55f + (svc.Event?.act?.quality ?? 50) / 100f * 0.4f);
            else Audio.Music(G.S.music, liveAct ? 0.15f : 0.35f + G.S.volume / 100f * 0.65f);
            G.EndServiceIfDone();
            if (G.Phase == Phase.Report) { Audio.Ambience(0); Audio.Music(G.S.music, 0.2f); Audio.Play("till"); ClearInteraction(); Ui.OnReport(); }
        }

        // ---- First-person walkabout (E13) ----
        public bool Walking => Rig.FirstPerson;
        Vector2 _walkTouchStart, _lookLast; int _walkFinger = -1, _lookFinger = -1; bool _mouseLook;

        public void StartWalk()
        {
            if (G == null) return;
            ClearInteraction();
            var door = G.L.Door;
            Rig.EnterFirstPerson(new Vector3(door.x, 0, 1.2f), 0f);
            WorldView.WalkDetail = _tier >= 2 && !QaHook("flat"); // ?qa=flat walks without the extra detail, for comparison
            if (WorldView.WalkDetail) World.SetWalkQuality(true);
            Ui.OnWalkChanged(true);
        }

        public void StopWalk() { Rig.ExitFirstPerson(); World.SetWalkQuality(false); Ui.OnWalkChanged(false); }

        bool CanStand(Vector3 p)
        {
            var c = new Cell(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            if (!G.L.InBounds(c)) return c.y < 0 && Mathf.Abs(c.x - G.L.Door.x) <= 1 && p.z > -1.6f; // step out onto the pavement by the door
            return G.L.Walkable(c);
        }

        void WalkStep(Vector2 move)
        {
            if (move.sqrMagnitude < 0.0001f) return;
            float speed = 2.6f * Time.unscaledDeltaTime;
            var yaw = Quaternion.Euler(0, Rig.FpYaw, 0);
            var d = yaw * new Vector3(move.x, 0, move.y) * speed;
            var p = Rig.FpPos;
            // Slide along whatever's in the way: try both axes, then each one.
            if (CanStand(p + d)) p += d;
            else if (CanStand(p + new Vector3(d.x, 0, 0))) p.x += d.x;
            else if (CanStand(p + new Vector3(0, 0, d.z))) p.z += d.z;
            Rig.FpPos = p;
        }

        void HandleWalk()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { StopWalk(); return; }
            var move = new Vector2((Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0),
                                   (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0));
            if (Input.GetKey(KeyCode.Q)) Rig.FpYaw -= 90f * Time.unscaledDeltaTime;
            if (Input.GetKey(KeyCode.E)) Rig.FpYaw += 90f * Time.unscaledDeltaTime;
            if (Input.touchCount > 0)
            {
                // Touch: the left half of the screen is a joystick, the right half looks around.
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var t = Input.GetTouch(i);
                    if (t.phase == TouchPhase.Began && !Ui.IsOverUI(t.position))
                    {
                        if (t.position.x < Screen.width * 0.5f && _walkFinger < 0) { _walkFinger = t.fingerId; _walkTouchStart = t.position; }
                        else if (_lookFinger < 0) { _lookFinger = t.fingerId; _lookLast = t.position; }
                    }
                    if (t.fingerId == _walkFinger)
                    {
                        if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) _walkFinger = -1;
                        else move += Vector2.ClampMagnitude((t.position - _walkTouchStart) / (Screen.height * 0.12f), 1f);
                    }
                    if (t.fingerId == _lookFinger)
                    {
                        if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) _lookFinger = -1;
                        else { Rig.Look((t.position - _lookLast) * 1.4f); _lookLast = t.position; }
                    }
                }
            }
            else
            {
                // Mouse: drag to look.
                if (Input.GetMouseButtonDown(0) && !Ui.IsOverUI(Input.mousePosition)) { _mouseLook = true; _lookLast = Input.mousePosition; }
                if (Input.GetMouseButtonUp(0)) _mouseLook = false;
                if (_mouseLook) { Vector2 mp = Input.mousePosition; Rig.Look((mp - _lookLast) * 1.2f); _lookLast = mp; }
            }
            WalkStep(Vector2.ClampMagnitude(move, 1f));
        }

        void HandleKeys()
        {
            if (Ui.TextFocused) return;
            if (Walking) { HandleWalk(); return; }
            if (Input.GetKeyDown(KeyCode.Escape)) { if (PlaceId != null || Moving || Selected != null || Inspected != null) ClearInteraction(); else Ui.CloseSide(); }
            if (Input.GetKeyDown(KeyCode.R)) RotateSelectedOrGhost();
            if (Input.GetKeyDown(KeyCode.H)) Ui.TogglePhotoMode();
            if (G.Phase == Phase.Report && !Ui.TitleOpen && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && G.S.pendingCard == null && !G.S.bankrupt && !(G.IsDaily && G.S.scenarioResult == 1)) NextDay();
            if (Input.GetKeyDown(KeyCode.Q)) Rig.Rotate(-1);
            if (Input.GetKeyDown(KeyCode.E)) Rig.Rotate(1);
            if (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace)) SellSelected();
            if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.LeftCommand)) && Input.GetKeyDown(KeyCode.Z)) { G.Undo(); ClearInteraction(); }
            if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.LeftCommand)) && Input.GetKeyDown(KeyCode.Y)) { G.Redo(); ClearInteraction(); }
            // Tabs from the keyboard (task Y4): 1-8 while preparing, Shift+1-8 at any time
            // (during service, plain 1-3 set the speed).
            if (!Ui.ModalOpen && !Ui.TitleOpen && !Ui.TextFocused)
            {
                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (G.Phase == Phase.Prep || shift)
                    for (int k = 0; k < 8; k++)
                        if (Input.GetKeyDown(KeyCode.Alpha1 + k)) Ui.ToggleTabByIndex(k);
            }
            if (G.Phase == Phase.Service && !Ui.ModalOpen && !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift))
            {
                if (Input.GetKeyDown(KeyCode.Space)) Paused = !Paused;
                if (Input.GetKeyDown(KeyCode.Alpha1)) { SpeedMult = 1; Paused = false; }
                if (Input.GetKeyDown(KeyCode.Alpha2)) { SpeedMult = 2; Paused = false; }
                if (Input.GetKeyDown(KeyCode.Alpha3)) { SpeedMult = 4; Paused = false; }
            }
            // Keyboard panning
            var pan = new Vector2((Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0),
                                  (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0));
            if (pan.sqrMagnitude > 0) Rig.Pan(-pan * Time.unscaledDeltaTime * 600f);
        }

        void HandlePointer()
        {
            // Pinch zoom
            if (Input.touchCount == 2)
            {
                var a = Input.GetTouch(0).position; var b = Input.GetTouch(1).position;
                float d = Vector2.Distance(a, b);
                if (_pinchDist > 0) Rig.ZoomBy((_pinchDist - d) / 400f);
                _pinchDist = d;
                _down = false; _dragging = false;
                return;
            }
            _pinchDist = 0;

            Vector2 pos = Input.mousePosition;
            bool overUi = Ui.IsOverUI(pos);
            float wheel = Input.mouseScrollDelta.y;
            if (!overUi && Mathf.Abs(wheel) > 0.01f) Rig.ZoomBy(-wheel * 0.12f);

            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)) { _dragging = true; _downPos = pos; _down = false; }
            if ((Input.GetMouseButton(1) || Input.GetMouseButton(2)) && _dragging)
            {
                Rig.Pan(pos - _downPos); _downPos = pos;
                return;
            }
            if (Input.GetMouseButtonUp(1)) { if ((PlaceId != null || Moving) && !_dragging) ClearInteraction(); _dragging = false; }
            if (Input.GetMouseButtonUp(2)) _dragging = false;

            if (Input.GetMouseButtonDown(0) && !overUi) { _down = true; _dragging = false; _downPos = pos; }
            if (_down && Input.GetMouseButton(0))
            {
                if (!_dragging && (pos - _downPos).magnitude > 8f && PlaceId == null && !Moving) _dragging = true;
                if (_dragging) { Rig.Pan(pos - _downPos); _downPos = pos; }
            }
            if (_down && Input.GetMouseButtonUp(0))
            {
                _down = false;
                if (!_dragging) Click(pos);
                _dragging = false;
            }
        }

        void Click(Vector2 screen)
        {
            if (PlaceId != null || Moving) { ConfirmGhost(); return; }
            var ray = Rig.Cam.ScreenPointToRay(screen);
            var hits = Physics.RaycastAll(ray, 200f);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            if (G.Phase == Phase.Service)
            {
                foreach (var h in hits)
                {
                    var inc = h.collider.GetComponentInParent<IncidentTag>();
                    if (inc != null) { bool plate = G.Svc.Incidents.Exists(x => x.id == inc.Id && x.kind == IncidentKind.Plate); if (G.Svc.ResolveIncident(inc.Id)) { Audio.Play(plate ? "clink0" : "mop"); } return; }
                    var ag = h.collider.GetComponentInParent<AgentTag>();
                    if (ag != null && ag.Customer != null)
                    {
                        var ri = G.Svc.IncidentForCustomer(ag.Customer);
                        if (ri != null && ag.Customer.rowdy) { G.Svc.ResolveIncident(ri.id); Audio.Play("whistle"); return; }
                        Inspected = ag.Customer;
                        Audio.Play("click");
                        return;
                    }
                    if (ag != null && ag.Staff != null && !ag.Staff.IsOwner)
                    {
                        var err = G.Svc.SwitchDuty(ag.Staff);
                        if (err != null) Ui.Flash(err); else Audio.Play("click");
                        return;
                    }
                    var itag = h.collider.GetComponentInParent<ItemTag>();
                    if (itag != null && G.Svc.ToiletBlocked(itag.Uid))
                    {
                        var ti = G.Svc.Incidents.Find(i => !i.resolved && i.kind == IncidentKind.Toilet && i.itemUid == itag.Uid);
                        if (ti != null) { G.Svc.ResolveIncident(ti.id); Audio.Play("mop"); return; }
                    }
                }
                Inspected = null;
                return;
            }
            if (G.Phase != Phase.Prep) return;
            foreach (var h in hits)
            {
                var itag = h.collider.GetComponentInParent<ItemTag>();
                if (itag != null)
                {
                    Selected = G.S.Item(itag.Uid);
                    World.Select(Selected);
                    Ui.OnSelected();
                    Audio.Play("click");
                    return;
                }
            }
            ClearInteraction();
            Ui.OnSelected();
        }

        void UpdateHover()
        {
            if (_dragging || Time.frameCount % 3 != 0) return;
            Vector2 pos = Input.mousePosition;
            if (Ui.IsOverUI(pos)) return;
            var ray = Rig.Cam.ScreenPointToRay(pos);
            if (!Physics.Raycast(ray, out var hit, 200f)) return;
            if (G.Phase == Phase.Service)
            {
                var ag = hit.collider.GetComponentInParent<AgentTag>();
                if (ag != null && ag.Customer != null)
                {
                    var c = ag.Customer;
                    Ui.SetCursorHint(c.rowdy ? c.name + " is getting rowdy. Click to have a word." : c.name + " (" + c.def.Name.ToLowerInvariant() + "). Click for details.", pos);
                    return;
                }
                if (ag != null && ag.Staff != null && !ag.Staff.IsOwner && ag.Staff.m != null)
                {
                    Ui.SetCursorHint($"{ag.Staff.m.name} ({(ag.Staff.Duty == 0 ? "on the bar" : "on the floor")}): click to move them {(ag.Staff.Duty == 0 ? "onto the floor" : "behind the bar")}", pos);
                    return;
                }
                if (hit.collider.GetComponentInParent<IncidentTag>() != null) Ui.SetCursorHint("Click to sort this out (collect, mop or fix)", pos);
            }
            else if (G.Phase == Phase.Prep)
            {
                var itag = hit.collider.GetComponentInParent<ItemTag>();
                var it = itag != null ? G.S.Item(itag.Uid) : null;
                if (it != null) Ui.SetCursorHint(Content.Item(it.id).Name + "  -  click to move, rotate or sell", pos);
            }
        }

        void UpdateGhost()
        {
            string id = PlaceId ?? (Moving && Selected != null ? Selected.id : null);
            if (id == null && !Walking && (G.Phase == Phase.Prep || G.Phase == Phase.Service)) UpdateHover(); // no hover hints while walking
            if (id == null || G.Phase != Phase.Prep) { World.HideGhost(); return; }
            Vector2 pos = Input.mousePosition;
            if (Ui.IsOverUI(pos) || !Rig.ScreenToGround(pos, out var world)) { World.HideGhost(); return; }
            var d = Content.Item(id);
            Layout.Size(d, PlaceRot, out int w, out int h);
            int x = Mathf.RoundToInt(world.x - (w - 1) / 2f);
            int y = Mathf.RoundToInt(world.z - (h - 1) / 2f);
            if (x != _hoverX || y != _hoverY)
            {
                _hoverX = x; _hoverY = y;
                _hoverErr = Moving ? new MoveCmd { Uid = Selected.uid, X = x, Y = y, Rot = PlaceRot }.Validate(G)
                                   : new PlaceCmd { Id = id, X = x, Y = y, Rot = PlaceRot }.Validate(G);
                _hoverOk = _hoverErr == null;
            }
            World.ShowGhost(id, x, y, PlaceRot, _hoverOk);
            Ui.SetCursorHint(_hoverOk ? (Moving ? "Click to move here" : $"Click to place (£{d.Cost:#,0})  -  R to rotate, right-click to cancel") : _hoverErr, pos);
        }

        void ConfirmGhost()
        {
            if (_hoverX == int.MinValue) return;
            string err;
            if (Moving)
            {
                err = G.Execute(new MoveCmd { Uid = Selected.uid, X = _hoverX, Y = _hoverY, Rot = PlaceRot });
                if (err == null) { Moving = false; Selected = G.S.Item(Selected.uid); World.Select(Selected); Audio.Play("place"); }
            }
            else
            {
                err = G.Execute(new PlaceCmd { Id = PlaceId, X = _hoverX, Y = _hoverY, Rot = PlaceRot });
                if (err == null)
                {
                    Audio.Play("place");
                    // Keep placing the same thing (handy for stools) unless it was a big item or cash ran out.
                    var d = Content.Item(PlaceId);
                    if (d.W * d.H >= 4 || (G.S.cash < d.Cost && G.S.difficulty > 0)) ClearInteraction();
                }
            }
            if (err != null) { Ui.Flash(err); Audio.Play("error"); }
            _hoverX = int.MinValue;
        }
    }
}
