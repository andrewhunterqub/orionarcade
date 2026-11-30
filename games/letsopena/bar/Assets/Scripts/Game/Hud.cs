using System;
using System.Collections.Generic;
using Loab.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Loab.Game
{
    /// <summary>All UI, built in code with UI Toolkit. Split across Hud*.cs files.</summary>
    public sealed partial class Hud
    {
        readonly GameRunner _run;
        readonly UIDocument _doc;
        readonly VisualElement _root;
        Sim.Game G => _run.G;

        // Persistent chrome
        VisualElement _top, _tabs, _side, _sideBody, _feed, _goal, _mentor, _actions, _inspector, _overlay;
        Label _tooltip, _thought, _sign, _plaque;
        readonly Label[] _posterLbl = new Label[3]; Label _aboardLbl;
        readonly Label[] _shopLbl = new Label[WorldView.ShopsShown];
        (Label lbl, string text, float size)[] _buildSigns = new (Label, string, float)[0];
        ScrollView _sideScroll;
        Label _goalLabel;
        Label _barName, _dayText, _cash, _rating, _rep, _custLabel, _custVal, _clock, _goalText, _hint;
        Button _openBtn;
        VisualElement _speedBox, _stats, _camBox, _walkHint, _repStat, _ratingStat; Button _walkBtn;

        /// First-person walkabout (E13) switched on or off.
        public void OnWalkChanged(bool on)
        {
            _walkBtn.text = on ? "Back to model" : "Walk";
            _walkBtn.EnableInClassList("btn-primary", on);
            foreach (var c in _camBox.Children()) if (c != _walkBtn) c.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            _walkHint.Clear();
            _walkHint.Add(Lbl(Application.isMobilePlatform ? "Drag on the left to walk, on the right to look around." : "W A S D or the arrow keys to walk, drag to look, Q and E to turn. Esc to come back.", "card-sub"));
            _walkHint.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on) { CloseSide(); _walkHintUntil = Time.unscaledTime + 6f; }
        }
        float _walkHintUntil;
        readonly List<Button> _speedBtns = new List<Button>();
        readonly List<(VisualElement el, float until)> _toasts = new List<(VisualElement, float)>();
        string _tab;
        bool _dirty;
        float _hintUntil;
        Button _behindBtn, _happyBtn, _collectBtn, _lastOrdersBtn;
        public bool TextFocused;
        int _tooltipFrame;

        public static readonly string Star = "★", EmptyStar = "☆";

        public Hud(GameRunner run)
        {
            _run = run;
            var go = new GameObject("UI");
            _doc = go.AddComponent<UIDocument>();
            var ps = Resources.Load<PanelSettings>("UI/PanelSettings");
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                ps.themeStyleSheet = Resources.Load<ThemeStyleSheet>("UI/LoabTheme");
            }
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1366, 800);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.6f; // replaced by ApplyAspect() once the panel exists
            _doc.panelSettings = ps;
            _root = _doc.rootVisualElement;
            _root.styleSheets.Add(Resources.Load<StyleSheet>("UI/Loab"));
            _root.AddToClassList("root");
            _root.EnableInClassList("mobile", Application.isMobilePlatform); // compact layout for the bigger phone UI (task X3)
            _largeText = PlayerPrefs.GetInt("loab_large_text", 0) == 1;
            ps.scale = UiScale(_largeText, false);
            _root.EnableInClassList("cb", PlayerPrefs.GetInt("loab_cb", 0) == 1); // colour-blind friendly palette (task U2)
            _root.pickingMode = PickingMode.Ignore;
            BuildGrain();
            BuildChrome();
            ApplyAspect();
        }

        // ---- Aspect-ratio aware layout (task Z6) ----
        // Landscape screens use a 1366x800 layout, scaled by whichever side is the tighter fit: narrower than
        // 16:10 (a 4:3 tablet, say) fits the width so nothing runs off the side, and wider (16:9, 21:9, a
        // phone on its side) fits the height so nothing runs off the bottom. Portrait screens (a tablet held
        // upright) switch to an 800x1366 layout fitted to the width, and the "ar-tall" class rearranges the
        // panels for it (see Loab.uss).
        int _aspectW, _aspectH;
        void ApplyAspect()
        {
            int w = Screen.width, h = Screen.height;
            if (w == _aspectW && h == _aspectH) return;
            _aspectW = w; _aspectH = h;
            float a = h > 0 ? (float)w / h : 1.7f;
            bool tall = a < 1f;
            var ps = _doc.panelSettings;
            ps.referenceResolution = tall ? new Vector2Int(800, 1366) : new Vector2Int(1366, 800);
            ps.match = tall || a < 1366f / 800f ? 0f : 1f;
            _tall = tall;
            ps.scale = UiScale(_largeText, tall);
            _root.EnableInClassList("ar-tall", tall);
            _root.EnableInClassList("ar-wide", a > 2.2f);
        }

        // Paper-grain overlay (visual brief, task V3): a faint, fixed speckle over the world, under the panels,
        // so the flat-shaded scene reads like a printed illustration. Turned off on the lowest device tier.
        VisualElement _grain;
        void BuildGrain()
        {
            const int W = 1024, H = 640;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "loab-grain" };
            var px = new Color32[W * H];
            var rng = new System.Random(1977);
            for (int i = 0; i < px.Length; i++)
            {
                double v = rng.NextDouble() - 0.5;
                byte a = (byte)(System.Math.Abs(v) * 2 * 16); // at most about 6% opacity
                // Mostly dark flecks: light ones read as TV static on the night scene.
                px[i] = v > 0 ? new Color32(255, 248, 235, (byte)(a * 0.35f)) : new Color32(40, 28, 20, a);
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            _grain = new VisualElement { name = "grain", pickingMode = PickingMode.Ignore };
            _grain.style.position = Position.Absolute;
            _grain.style.left = 0; _grain.style.right = 0; _grain.style.top = 0; _grain.style.bottom = 0;
            _grain.style.backgroundImage = new StyleBackground(tex);
            _root.Add(_grain);
        }

        public void SetGrain(bool on) { if (_grain != null) _grain.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

        // =====================================================================================
        //  Element helpers
        // =====================================================================================

        static VisualElement El(params string[] cls)
        {
            var e = new VisualElement();
            foreach (var c in cls) e.AddToClassList(c);
            return e;
        }

        static Label Lbl(string text, params string[] cls)
        {
            var l = new Label(text);
            foreach (var c in cls) if (!string.IsNullOrEmpty(c)) l.AddToClassList(c);
            return l;
        }

        static Button Btn(string text, Action onClick, params string[] cls)
        {
            var b = new Button(onClick) { text = text };
            b.AddToClassList("btn");
            foreach (var c in cls) b.AddToClassList(c);
            return b;
        }

        static VisualElement Row(params VisualElement[] kids)
        {
            var r = El("row");
            foreach (var k in kids) if (k != null) r.Add(k);
            return r;
        }

        static VisualElement Bar(float frac, Color? colour = null, float width = -1)
        {
            var bg = El("bar-bg");
            if (width > 0) { bg.style.width = width; bg.style.flexGrow = 0; }
            var fill = El("bar-fill");
            fill.style.width = Length.Percent(Mathf.Clamp01(frac) * 100f);
            if (colour.HasValue) fill.style.backgroundColor = colour.Value;
            bg.Add(fill);
            return bg;
        }

        static Color Col(uint rgb) => WorldView.ToColor(rgb);
        // Good and bad bar fills follow the colour-blind setting (blue and orange instead of green and red).
        Color GoodCol => ColourBlind ? Col(0x6eb4ff) : Col(0x78dc8c);
        Color BadCol => ColourBlind ? Col(0xffaa3c) : Col(0xff6e64);

        public static string Stars(float rating)
        {
            int full = Mathf.Clamp(Mathf.RoundToInt(rating), 0, 5);
            return new string(Star[0], full) + (full < 5 ? "<color=#5a4a3a>" + new string(Star[0], 5 - full) + "</color>" : "");
        }

        static string Money(float v) => (v < 0 ? "-£" : "£") + Mathf.Abs(v).ToString("#,0");

        static VisualElement Spacer() { var e = new VisualElement(); e.style.flexGrow = 1; return e; }

        // =====================================================================================
        //  Chrome
        // =====================================================================================

        void BuildChrome()
        {
            _sign = Lbl("", "sign");
            _sign.pickingMode = PickingMode.Ignore;
            _root.Add(_sign); // first children, so every other piece of UI draws over them
            _plaque = Lbl("", "sign", "plaque");
            _plaque.pickingMode = PickingMode.Ignore;
            _root.Add(_plaque);
            _buildSigns = new (Label, string, float)[] { (Lbl("", "sign", "sign-neon"), "OPEN LATE", 0.17f), (Lbl("", "sign", "sign-warm"), "FUNCTIONS", 0.16f), (Lbl("", "sign", "sign-warm"), "ROOMS", 0.18f) };
            foreach (var (l, _, _) in _buildSigns) { l.pickingMode = PickingMode.Ignore; l.style.display = DisplayStyle.None; _root.Add(l); }
            // Street front: poster headlines and the A-board's chalked special.
            for (int i = 0; i < _posterLbl.Length; i++) { _posterLbl[i] = Lbl("", "sign"); _posterLbl[i].pickingMode = PickingMode.Ignore; _posterLbl[i].style.display = DisplayStyle.None; _root.Add(_posterLbl[i]); }
            for (int i = 0; i < _shopLbl.Length; i++) { _shopLbl[i] = Lbl("", "sign", "sign-warm"); _shopLbl[i].pickingMode = PickingMode.Ignore; _shopLbl[i].style.display = DisplayStyle.None; _root.Add(_shopLbl[i]); }
            _aboardLbl = Lbl("", "sign", "chalk"); _aboardLbl.pickingMode = PickingMode.Ignore; _aboardLbl.style.display = DisplayStyle.None; _root.Add(_aboardLbl);

            _top = El("topbar");
            _barName = Lbl("", "barname");
            _dayText = Lbl("", "daytext");
            _top.Add(_barName);
            _top.Add(_dayText);
            _top.Add(Spacer());
            _speedBox = El("speed");
            _clock = Lbl("18:00", "clock");
            _speedBox.Add(_clock);
            foreach (var (label, mult) in new[] { ("||", 0f), ("1x", 1f), ("2x", 2f), ("4x", 4f) })
            {
                var m = mult;
                var b = Btn(label, () => { if (m == 0) _run.Paused = !_run.Paused; else { _run.SpeedMult = m; _run.Paused = false; } }, "btn-small");
                b.style.width = 40;
                _speedBtns.Add(b);
                _speedBox.Add(b);
            }
            _speedBox.Add(Btn("Skip to close", () => _run.SkipToClose(), "btn-small"));
            _top.Add(_speedBox);
            _top.Add(Spacer());
            _stats = El("row");
            _custVal = Lbl("", "stat-value"); _custLabel = Lbl("customers", "stat-label");
            _stats.Add(Stat(_custVal, _custLabel));
            _rep = Lbl("", "stat-value"); _repStat = Stat(_rep, Lbl("reputation", "stat-label")); _stats.Add(_repStat);
            _rating = Lbl("", "stat-value", "stars"); _ratingStat = Stat(_rating, Lbl("BarHopper", "stat-label")); _stats.Add(_ratingStat);
            _cash = Lbl("", "stat-value", "cash"); _stats.Add(Stat(_cash, Lbl("cash", "stat-label")));
            _top.Add(_stats);
            var menuBtn = Btn("Menu", () => ShowPause(), "btn-small");
            menuBtn.style.marginLeft = 14;
            _top.Add(menuBtn);
            _root.Add(_top);

            _tabs = El("tabs");
            foreach (var t in new[] { "Build", "Vibe", "Drinks", "Staff", "Events", "Promote", "Money", "Reviews" })
            {
                var name = t;
                var b = Btn(t, () => ToggleTab(name), "tab");
                b.name = "tab-" + t;
                _tabs.Add(b);
            }
            _root.Add(_tabs);

            _side = El("panel", "side");
            _sideScroll = new ScrollView(ScrollViewMode.Vertical);
            _sideScroll.style.flexGrow = 1;
            _sideScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _sideBody = new VisualElement();
            _sideScroll.Add(_sideBody);
            _side.Add(_sideScroll);
            _side.style.display = DisplayStyle.None;
            _root.Add(_side);

            _goal = El("panel", "goal");
            _goalLabel = Lbl("CURRENT GOAL", "goal-label");
            _goal.Add(_goalLabel);
            _goalText = Lbl("", "goal-text");
            _goal.Add(_goalText);
            _root.Add(_goal);

            _openBtn = Btn("OPEN DOORS", () => _run.OpenDoors(), "btn-primary", "open-btn");
            _root.Add(_openBtn);

            _camBox = El("row");
            _camBox.style.position = Position.Absolute;
            _camBox.style.right = 18; _camBox.style.bottom = 90;
            AddCam("<", () => _run.Rig.Rotate(-1), "Rotate view (Q)");
            AddCam(">", () => _run.Rig.Rotate(1), "Rotate view (E)");
            AddCam("+", () => _run.Rig.ZoomBy(-0.15f), "Zoom in");
            AddCam("-", () => _run.Rig.ZoomBy(0.15f), "Zoom out");
            _walkBtn = Btn("Walk", () => { if (_run.Walking) _run.StopWalk(); else _run.StartWalk(); }, "btn-small", "cam-btn");
            _walkBtn.style.height = 30; _walkBtn.style.minWidth = 56; _walkBtn.style.fontSize = 13;
            _walkBtn.tooltip = "Walk round your bar at eye height (Esc to come back)";
            _camBox.Add(_walkBtn);
            _root.Add(_camBox);
            _walkHint = El("panel", "walk-hint");
            _walkHint.style.display = DisplayStyle.None;
            _walkHint.pickingMode = PickingMode.Ignore;
            _root.Add(_walkHint);

            _actions = El("actions");
            _happyBtn = Btn("Happy Hour\n(1 hour, once a night)", () => { var e = G.Svc?.StartHappyHour(); if (e != null) Flash(e); else _run.Audio.Play("coin"); }, "action");
            _collectBtn = Btn("Collect glasses", () => { var e = G.Svc?.CollectGlasses(); if (e != null) Flash(e); else _run.Audio.Play("place"); }, "action");
            _behindBtn = Btn("Help behind\nthe bar", () => { if (G.Svc != null) G.Svc.SetOwnerBehindBar(!G.Svc.OwnerBehindBar); }, "action");
            var emerg = Btn("Emergency\ndelivery", () => ShowEmergency(), "action");
            _lastOrdersBtn = Btn("Last orders\n(close early)", () => { var e = G.Svc?.CallLastOrdersEarly(); if (e != null) Flash(e); else _run.Audio.Play("bell"); }, "action");
            _lastOrdersBtn.tooltip = "Call last orders now and close 30 minutes later. Fewer drinks sold, but it calms a rowdy night.";
            _rushBtn = Btn("RUSH HOUR!\nJump in and pour", () => StartRush(), "action", "btn-primary");
            _rushBtn.tooltip = $"When {Sim.Service.RushQueue}+ are queuing: 30 seconds of pouring yourself. Pick the drink each customer wants; every right one is served on the spot.";
            _rushBtn.style.display = DisplayStyle.None;
            _actions.Add(_rushBtn);
            _doorBtn = Btn("Work the door\n(check IDs)", () => StartDoor(), "action");
            _doorBtn.tooltip = "30 seconds on the door checking IDs. Over-18s with valid ID only. Get it right and troublemakers think twice; let the wrong people in and you could be fined.";
            _actions.Add(_happyBtn); _actions.Add(_collectBtn); _actions.Add(_behindBtn); _actions.Add(emerg); _actions.Add(_doorBtn); _actions.Add(_lastOrdersBtn);
            _root.Add(_actions);
            _rushPanel = El("panel", "rush");
            _rushPanel.style.display = DisplayStyle.None;
            _root.Add(_rushPanel);
            _doorPanel = El("panel", "rush", "door");
            _doorPanel.style.display = DisplayStyle.None;
            _root.Add(_doorPanel);
            _crisisPanel = El("panel", "crisis");
            _crisisPanel.style.display = DisplayStyle.None;
            _root.Add(_crisisPanel);

            _feed = El("feed");
            _feed.pickingMode = PickingMode.Ignore;
            _root.Add(_feed);

            _inspector = El("panel", "inspector");
            _inspector.style.display = DisplayStyle.None;
            _root.Add(_inspector);


            _thought = Lbl("", "thought");
            _thought.pickingMode = PickingMode.Ignore;
            _thought.style.display = DisplayStyle.None;
            _root.Add(_thought);

            _tooltip = Lbl("", "tooltip");
            _tooltip.pickingMode = PickingMode.Ignore;
            _tooltip.style.display = DisplayStyle.None;
            _root.Add(_tooltip);

            _hint = Lbl("", "toast");
            _hint.style.position = Position.Absolute;
            _hint.style.bottom = 90; _hint.style.alignSelf = Align.Center;
            _hint.style.left = Length.Percent(35); _hint.style.right = Length.Percent(35);
            _hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            _hint.style.display = DisplayStyle.None;
            _hint.pickingMode = PickingMode.Ignore;
            _root.Add(_hint);

            _overlay = El("overlay");
            _overlay.style.display = DisplayStyle.None;
            _root.Add(_overlay);

            _mentor = El("panel", "mentor");
            _mentor.style.display = DisplayStyle.None;
            _root.Add(_mentor);
            SetMode();
        }

        static VisualElement Stat(Label value, Label label)
        {
            var s = El("stat");
            s.Add(value); s.Add(label);
            return s;
        }

        void SetMode()
        {
            bool inGame = G != null && _overlayKind != "title";
            bool prep = inGame && G.Phase == Phase.Prep;
            bool service = inGame && G.Phase == Phase.Service;
            _top.style.display = inGame ? DisplayStyle.Flex : DisplayStyle.None;
            _tabs.style.display = prep ? DisplayStyle.Flex : DisplayStyle.None;
            _openBtn.style.display = prep ? DisplayStyle.Flex : DisplayStyle.None;
            _actions.style.display = service ? DisplayStyle.Flex : DisplayStyle.None;
            _camBox.style.display = prep || service ? DisplayStyle.Flex : DisplayStyle.None;
            _speedBox.style.display = service ? DisplayStyle.Flex : DisplayStyle.None;
            // Phones: the clock and speed buttons need the room during service, so reputation and rating step aside.
            bool squeeze = service && _root.ClassListContains("mobile");
            _repStat.style.display = squeeze ? DisplayStyle.None : DisplayStyle.Flex;
            _ratingStat.style.display = squeeze ? DisplayStyle.None : DisplayStyle.Flex;
            _dayText.style.display = squeeze ? DisplayStyle.None : DisplayStyle.Flex;
            bool sideOpen = prep && (_tab != null || _run.Selected != null);
            bool hasGoal = G.CurrentGoal != null || (G.Scenario != null && G.S.scenarioResult == 0) || (Challenges.Active(G) && !string.IsNullOrEmpty(G.S.weekly));
            _goal.style.display = (prep || service) && hasGoal && !sideOpen && !(service && _tall) ? DisplayStyle.Flex : DisplayStyle.None;
            _goal.style.bottom = service ? 80 : 12; // above the night's action buttons, which now fill the row
            if (!prep) { _side.style.display = DisplayStyle.None; _tab = null; UpdateTabButtons(); }
            if (!service) { _inspector.style.display = DisplayStyle.None; _thought.style.display = DisplayStyle.None; }
            _feed.style.display = service ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // =====================================================================================
        //  Lifecycle hooks from the runner
        // =====================================================================================

        public void OnGameLoaded()
        {
            CloseOverlay();
            ClearToasts();
            OnPrep();
        }

        public void OnPrep()
        {
            CloseOverlay();
            SetMode();
            MarkDirty();
            if (G.Phase == Phase.GameOver || G.S.bankrupt || G.S.retired) { G.Phase = Phase.GameOver; ShowGameOver(); }
            else if (G.S.pendingCard != null) ShowCard();
            if (G.S.day == 0) Tip("prep");
            else if (G.S.day == 1) Tip("vibe");
            else if (G.S.day == 2) Tip("stock");
            else if (G.S.day == 3) Tip("events");
            else if (G.S.cash < 1500) Tip("cash");
            if (Calendar.Today(G.S) != null) Tip("calendar");
            if (G.LastNight != null && G.LastNight.thoughts.Exists(t => t.Contains("slow") || t.Contains("gave up"))) Tip("staff");
            if (G.LastNight != null && G.LastNight.problem != null && G.LastNight.problem.StartsWith("Full house")) Tip("full_house");
            if (!G.S.garden && G.S.reputation >= Economy.GardenRep && G.S.cash >= Economy.GardenCost) Tip("garden");
            if (G.SecondVenueUnlocked && G.S.cash >= Sim.Game.SecondVenueCost) Tip("second_bar");
            if (!G.S.kitchen && G.S.reputation >= Economy.KitchenRep && G.S.cash >= Economy.KitchenCost) Tip("prestige");
            if (G.S.venues > 1) Tip("new_district");
        }

        public void OnServiceStart()
        {
            HideMentor(false);
            _tipQueue.Remove("prep"); _tipQueue.Remove("vibe"); _tipQueue.Remove("stock"); _tipQueue.Remove("events"); _tipQueue.Remove("cash");
            CloseOverlay();
            ClearToasts();
            SetMode();
            if (G.Svc != null) foreach (var m in G.Svc.Messages) Toast(m);
            Tip("service");
        }

        public void OnReport()
        {
            HideMentor(false);
            _tipQueue.Remove("service");
            SetMode();
            ShowReport();
        }

        public void OnSelected()
        {
            if (_run.Selected != null) { _tab = null; UpdateTabButtons(); }
            MarkDirty();
        }

        public void MarkDirty() => _dirty = true;
        public bool ModalOpen => _overlayKind != null;
        public bool TitleOpen => _overlayKind == "title";

        bool _photo;
        bool _photoHidden => false;
        public void TogglePhotoMode()
        {
            _photo = !_photo;
            foreach (var child in _root.Children()) child.visible = !_photo || child == _sign || child == _plaque;
            if (!_photo) SetMode();
        }

        // =====================================================================================
        //  Per-frame
        // =====================================================================================

        public void Update()
        {
            ApplyAspect(); // the window, the phone's orientation or fullscreen can change at any time
            LoabBoard.Update(); // leaderboard replies (E8)
            if (_walkHint != null && _walkHint.style.display == DisplayStyle.Flex && Time.unscaledTime > _walkHintUntil) _walkHint.style.display = DisplayStyle.None;
            if (_visitBanner != null && _visitBanner.style.display == DisplayStyle.Flex && (G == null || G.S.mode != 4 || TitleOpen)) _visitBanner.style.display = DisplayStyle.None;
            if (_grain != null) _grain.style.opacity = 1f - 0.6f * WorldView.Night01; // fainter once the lights go down
            if (G == null) return;
            var s = G.S;
            _barName.text = s.barName;
            var dist = Content.District(s.district);
            _dayText.text = $"{Content.DayNames[s.DayOfWeek]}  -  Week {s.Week}, {Content.Seasons[s.Season]}  -  {s.weather}" + (dist != null ? $"  -  {dist.Name}" : "");
            _dayText.tooltip = Economy.SeasonNote(s) ?? $"{Content.Seasons[s.Season]}, {s.weather.ToLowerInvariant()}.";
            _cash.text = Money(s.cash);
            _cash.EnableInClassList("neg", s.cash < 0);
            _rating.text = $"{Stars(s.rating)} {s.rating:0.0}";
            _rep.text = $"{s.reputation:0}";
            // Every number explains itself (brief 13.1, task U4).
            int daysToRent = (6 - s.DayOfWeek + 7) % 7;
            _cash.tooltip = $"Cash in the bank. Rent of {Money(Economy.WeeklyRent(s))} is due {(daysToRent == 0 ? "tonight" : daysToRent == 1 ? "tomorrow night" : $"on Sunday, in {daysToRent} days")}."
                            + (s.loanBalance > 0 ? $" Loan: {Money(s.loanBalance)} left at {Money(s.loanDaily)} a night." : "");
            if ((int)s.reputation != _repTipFor) // only rebuilt when reputation changes, not every frame
            {
                _repTipFor = (int)s.reputation;
                var nextUnlock = G.UpcomingUnlocks(1);
                _rep.tooltip = $"Reputation {s.reputation:0}/100. Your plinth: {Sim.Game.PlinthNames[Sim.Game.PlinthTier(s.reputation)]}."
                               + (nextUnlock.Count > 0 ? $" Next unlock at {nextUnlock[0].rep}: {nextUnlock[0].items[0].Name}." : "")
                               + " It grows with good nights and great events, and drops after bad ones.";
            }
            _rating.tooltip = $"Your BarHopper rating: the average of your latest reviews ({s.reviewCount} so far). One bad night won't sink it; a bad week will.";
            var gl = G.CurrentGoal;
            var sc = G.Scenario;
            if (sc != null)
            {
                _goalLabel.text = $"SCENARIO: {sc.Name.ToUpperInvariant()}  -  {G.ScenarioDaysLeft} DAYS LEFT";
                _goalText.text = $"{sc.GoalText}\n{sc.Progress(G)}";
            }
            else
            {
                _goalLabel.text = "CURRENT GOAL";
                if (gl != null) _goalText.text = gl.Reward > 0 ? $"{gl.Text}  (+£{gl.Reward})" : gl.Text;
                else if (Challenges.Active(G) && Challenges.Get(s.weekly) is ChallengeDef wc)
                {
                    _goalLabel.text = "MAGGIE'S WEEKLY CHALLENGE";
                    _goalText.text = $"{Challenges.Describe(G)}  (+£{wc.Reward + Challenges.StreakBonus(s.weeklyStreak):#,0})\n{Challenges.ProgressText(G)}";
                }
            }
            if (G.Phase == Phase.Service && G.Svc != null)
            {
                var svc = G.Svc;
                _clock.text = Service.Clock(Mathf.Min(svc.T, svc.CloseAt));
                _custVal.text = $"{svc.Inside}/{svc.Capacity}";
                _custLabel.text = "inside";
                _custVal.tooltip = $"Customers inside now / how many the room holds. {svc.Arrivals} have come in tonight; above about 90% full, people start finding it too crowded.";
                for (int i = 0; i < _speedBtns.Count; i++)
                {
                    bool on = i == 0 ? _run.Paused : !_run.Paused && Mathf.Approximately(_run.SpeedMult, i == 1 ? 1 : i == 2 ? 2 : 4);
                    _speedBtns[i].EnableInClassList("btn-on", on);
                }
                _happyBtn.SetEnabled(!svc.HappyHourUsed && svc.T < svc.LastOrdersAt);
                _lastOrdersBtn.SetEnabled(svc.T >= 180 && svc.T < svc.LastOrdersAt);
                _happyBtn.text = svc.HappyHour ? "Happy Hour\nON" : svc.HappyHourUsed ? "Happy Hour\nused" : $"Happy Hour\n({s.happyHourDiscount}% off, 1 hour)";
                _collectBtn.text = svc.CollectCooldown > 0 ? "Collect glasses\n(washing...)" : $"Collect glasses\n({CountGlasses(svc)} dirty)";
                _behindBtn.text = svc.OwnerBehindBar ? "Behind the bar\n(you're serving)" : "Help behind\nthe bar";
                _behindBtn.EnableInClassList("btn-on", svc.OwnerBehindBar);
                bool rushing = Time.unscaledTime < _rushUntil;
                if (svc.RushAvailable) _rushOfferUntil = Time.unscaledTime + 20f; // keep the offer up a while, so it doesn't flicker as the queue moves
                _rushBtn.style.display = !rushing && _doorUntil < 0 && !svc.Finished && Time.unscaledTime < _rushOfferUntil ? DisplayStyle.Flex : DisplayStyle.None;
                UpdateRush(svc);
                UpdateCrisis(svc);
                UpdateDoor(svc);
                UpdateInspector(svc);
                UpdateBadges(svc);
            }
            else
            {
                if (_badges.Count > 0) UpdateBadges(null);
                float exp = Economy.ExpectedTotal(s, G.V);
                _custVal.text = $"~{exp:0}";
                _custLabel.text = "expected tonight";
                var cal = Calendar.Today(s);
                _custVal.tooltip = $"A rough forecast: {Content.DayNames[s.DayOfWeek]}s, {s.weather.ToLowerInvariant()} weather, your vibe, reputation and awareness"
                                   + (cal != null ? $", and {cal.Name}" : "") + (s.events.Exists(e => e.day == s.day) ? ", plus tonight's event" : "") + ".";
            }

            // Bar name on the hanging sign outside (a screen-space label pinned to the board).
            bool showSign = _overlayKind != "title" && _root.panel != null && !_photoHidden && !_run.Rig.FirstPerson; // flat labels don't work at eye height (E13)
            if (showSign)
            {
                var sp = WorldToPanel(WorldView.SignPos(s));
                _sign.text = s.barName;
                _sign.style.left = sp.x; _sign.style.top = sp.y;
                float ppu = _root.layout.height / _run.Rig.VisibleHeight; // panel pixels per world unit (at the focus)
                _sign.style.fontSize = Mathf.Clamp(0.16f * ppu, 5, 30);
                _sign.style.width = 1.25f * ppu;
                var pp = WorldToPanel(WorldView.PlaquePos(s));
                _plaque.text = s.barName;
                _plaque.style.left = pp.x; _plaque.style.top = pp.y;
                _plaque.style.fontSize = Mathf.Clamp(0.3f * ppu, 8, 40);
                _plaque.style.width = 3.3f * ppu;
                _plaque.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
                _sign.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            }
            // Words on the late-licence board and next door's windows (prestige builds).
            for (int i = 0; i < _buildSigns.Length; i++)
            {
                var (lbl, text, size) = _buildSigns[i];
                bool on = showSign && (i == 0 ? s.lateLicence : i == 1 ? s.functionRoom : s.rooms);
                lbl.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) continue;
                var wp = i == 0 ? WorldView.LateSignPos(s) : i == 1 ? WorldView.FunctionSignPos(s) : WorldView.RoomsSignPos(s);
                var bp = WorldToPanel(wp);
                float ppu = _root.layout.height / _run.Rig.VisibleHeight;
                lbl.text = text;
                lbl.style.left = bp.x; lbl.style.top = bp.y;
                lbl.style.fontSize = Mathf.Clamp(size * ppu, 5, 26);
                lbl.style.width = 3f * ppu;
                lbl.style.whiteSpace = WhiteSpace.NoWrap;
                lbl.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            }
            _sign.style.display = showSign ? DisplayStyle.Flex : DisplayStyle.None;
            // Sign lettering by style (street front): cream on a board, gold leaf on gilt, glowing on neon.
            _sign.style.color = s.signStyle == 2 ? (StyleColor)Col(s.neonColor != 0 ? s.neonColor : Sim.Frontage.Neons[0]) : s.signStyle == 1 ? (StyleColor)Col(0xD4AF37) : new StyleColor(StyleKeyword.Null);
            _run.Rig.FrontWalls(out bool facingFront, out _, out _, out _); // posters and the A-board face the street: only label them from the front
            var spots = _run.World._posterSpots;
            for (int i = 0; i < _posterLbl.Length; i++)
            {
                bool on = showSign && facingFront && i < spots.Count;
                _posterLbl[i].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) continue;
                var (wp, label, ink) = spots[i];
                var pp = WorldToPanel(wp + Vector3.up * 0.15f);
                float ppu2 = _root.layout.height / _run.Rig.VisibleHeight;
                _posterLbl[i].text = label;
                _posterLbl[i].style.left = pp.x; _posterLbl[i].style.top = pp.y;
                _posterLbl[i].style.fontSize = Mathf.Clamp(0.07f * ppu2, 4, 16);
                _posterLbl[i].style.color = Col(ink);
                _posterLbl[i].style.whiteSpace = WhiteSpace.NoWrap;
                _posterLbl[i].style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            }
            // Next door's shops (E4): their names on the fascias.
            for (int i = 0; i < _shopLbl.Length; i++)
            {
                var sh = s.street != null && i < s.street.Count ? s.street[i] : null;
                bool on = showSign && facingFront && sh != null;
                _shopLbl[i].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) continue;
                var pp = WorldToPanel(WorldView.ShopSignPos(i) + new Vector3(0, 0, -0.05f));
                float ppu4 = _root.layout.height / _run.Rig.VisibleHeight;
                _shopLbl[i].text = sh.kind == "boarded" ? "TO LET" : sh.name.ToUpperInvariant();
                _shopLbl[i].style.left = pp.x; _shopLbl[i].style.top = pp.y;
                _shopLbl[i].style.fontSize = Mathf.Clamp(0.12f * ppu4, 4, 18);
                _shopLbl[i].style.whiteSpace = WhiteSpace.NoWrap;
                _shopLbl[i].style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            }
            var ap = _run.World._aboardPos;
            bool abOn = showSign && facingFront && s.aboard && !float.IsNaN(ap.x);
            _aboardLbl.style.display = abOn ? DisplayStyle.Flex : DisplayStyle.None;
            if (abOn)
            {
                var sd = Sim.Food.Dish(s.special);
                var pp = WorldToPanel(ap);
                float ppu3 = _root.layout.height / _run.Rig.VisibleHeight;
                _aboardLbl.text = sd != null ? "TODAY\n" + sd.Name : s.posters.Count > 0 ? Sim.Frontage.Poster(s.posters[0])?.Label ?? "COME IN" : "COME IN\nWE'RE OPEN";
                _aboardLbl.style.left = pp.x; _aboardLbl.style.top = pp.y;
                _aboardLbl.style.fontSize = Mathf.Clamp(0.07f * ppu3, 4, 14);
                _aboardLbl.style.width = 0.5f * ppu3;
                _aboardLbl.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            }
            _plaque.style.display = showSign ? DisplayStyle.Flex : DisplayStyle.None;

            for (int i = _toasts.Count - 1; i >= 0; i--)
                if (Time.unscaledTime > _toasts[i].until) { _toasts[i].el.RemoveFromHierarchy(); _toasts.RemoveAt(i); }

            if (Time.unscaledTime > _hintUntil) _hint.style.display = DisplayStyle.None;
            if (Time.frameCount - _tooltipFrame > 4) _tooltip.style.display = DisplayStyle.None;

            if (_dirty && !Input.GetMouseButton(0))
            {
                _dirty = false;
                RefreshSide();
                SetMode();
            }
            var fe = _root.focusController?.focusedElement as VisualElement;
            TextFocused = fe != null && (fe is TextField || fe.GetFirstAncestorOfType<TextField>() != null);
        }

        static int CountGlasses(Service svc)
        {
            int n = 0;
            foreach (var i in svc.Incidents) if (!i.resolved && i.kind == IncidentKind.Glasses) n += i.count;
            return n;
        }

        public bool IsOverUI(Vector2 screenPos)
        {
            var panel = _root.panel;
            if (panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
            var picked = panel.Pick(p);
            return picked != null && picked != _root;
        }

        Vector2 WorldToPanel(Vector3 world)
        {
            var sp = _run.Rig.Cam.WorldToScreenPoint(world);
            return RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(sp.x, Screen.height - sp.y));
        }

        void AddCam(string label, Action act, string tip)
        {
            var b = Btn(label, act, "btn-small");
            b.style.width = 34; b.style.height = 30; b.tooltip = tip;
            _camBox.Add(b);
        }

        int _repTipFor = -1;
        public bool ColourBlind => _root.ClassListContains("cb");
        public void SetColourBlind(bool on)
        {
            _root.EnableInClassList("cb", on);
            PlayerPrefs.SetInt("loab_cb", on ? 1 : 0);
        }

        // Phones and tablets (task X3): the HUD is laid out for a 1366x800 screen, which leaves buttons
        // around 10 CSS pixels tall on a phone held sideways. Scale it up so they're comfortable to tap.
        bool _largeText, _tall;
        // The phone boost is for landscape, where a 1366x800 layout shrinks a lot on a phone. A tablet held
        // upright uses the 800-wide portrait layout, which is already big enough (task Z6).
        static float UiScale(bool largeText, bool tall)
        {
            float s = Application.isMobilePlatform && !tall ? 1.6f : 1f; // phones fit to height (task Z6), so a bit more to keep the same size
            return largeText ? s * 1.18f : s;
        }

        // ---- Live crises (E7): a choice card mid-service, then a status line until it's over ----
        VisualElement _crisisPanel; Sim.Crisis _crisisShown; int _crisisState = -1;

        void UpdateCrisis(Sim.Service svc)
        {
            var c = svc.Crisis;
            if (c == null || c.over || svc.Finished) { if (_crisisPanel.style.display == DisplayStyle.Flex) _crisisPanel.style.display = DisplayStyle.None; _crisisShown = null; return; }
            int state = c.Deciding ? 0 : 1;
            if (_crisisShown != c) { _run.SpeedMult = 1; _run.Audio.Play("error", 0.3f); } // slow down so there's time to decide
            if (_crisisShown != c || _crisisState != state)
            {
                _crisisShown = c; _crisisState = state;
                _crisisPanel.Clear();
                _crisisPanel.style.display = DisplayStyle.Flex;
                _crisisPanel.EnableInClassList("crisis-compact", state == 1);
                var t = Lbl(c.title.ToUpperInvariant(), "section"); t.name = "crisis-timer"; _crisisPanel.Add(t);
                if (state == 0)
                {
                    _crisisPanel.Add(Lbl(c.text, "body"));
                    var row = Row();
                    for (int i = 0; i < c.options.Length; i++)
                    {
                        int opt = i;
                        var b = Btn("", () => { var e = G.Svc?.ChooseCrisis(opt); if (e != null) { Flash(e); _run.Audio.Play("error", 0.4f); } else _run.Audio.Play("click"); }, "option", "crisis-choice");
                        b.tooltip = c.details[i];
                        b.Add(Lbl(c.options[i], "option-label"));
                        b.Add(Lbl(c.details[i], "option-detail"));
                        if (i == 0) b.AddToClassList("btn-primary");
                        row.Add(b);
                    }
                    _crisisPanel.Add(row);
                }
            }
            var timer = _crisisPanel.Q<Label>("crisis-timer");
            if (timer == null) return;
            if (state == 0) timer.text = $"{c.title.ToUpperInvariant()}   decide in {Mathf.Max(0, c.decideBy - svc.T):0} min";
            else if (c.fixedAt >= 0) timer.text = c.kind == "inspector" ? $"Inspector looking round: {Mathf.Max(0, c.fixedAt - svc.T):0} min left. Clear spills, glasses and troublemakers!"
                : c.kind == "power" ? (svc.Candlelit ? $"Candlelit acoustic set: lights back in about {Mathf.Max(0, c.fixedAt - svc.T):0} min" : $"In the dark: lights back in about {Mathf.Max(0, c.fixedAt - svc.T):0} min")
                : c.kind == "flood" ? $"Cellar flooded, taps off: back in about {Mathf.Max(0, c.fixedAt - svc.T):0} min"
                : c.choice == 1 ? "Bottles at a quarter off until the final whistle" : $"Replacement keg arriving in about {Mathf.Max(0, c.fixedAt - svc.T):0} min";
        }

        // ---- Hands-on rush hour (stretch goal S5) ----
        Button _rushBtn; VisualElement _rushPanel;
        float _rushUntil = -1, _rushOfferUntil = -1; int _rushCombo, _rushBest, _rushStartServed, _rushOrderSeed;
        Customer _rushShown;
        public const float RushSeconds = 30f;

        void StartRush()
        {
            var svc = G.Svc; if (svc == null) return;
            _rushUntil = Time.unscaledTime + RushSeconds;
            _rushCombo = 0; _rushBest = 0; _rushStartServed = svc.RushServed; _rushShown = null;
            _run.Audio.Play("bell");
            _rushPanel.style.display = DisplayStyle.Flex;
        }

        void UpdateRush(Sim.Service svc)
        {
            if (_rushUntil < 0) return;
            float left = _rushUntil - Time.unscaledTime;
            if (left <= 0 || svc.Finished)
            {
                int poured = svc.RushServed - _rushStartServed;
                _rushUntil = -1; _rushPanel.style.display = DisplayStyle.None; _skill = 0;
                Flash(poured > 0 ? $"Rush hour over: you poured {poured} drink{(poured == 1 ? "" : "s")}, best streak {_rushBest}." : "Rush hour over. The staff carry on.");
                return;
            }
            if (_skill != 0) { UpdateSkill(svc, left); return; }
            var (who, drink) = svc.NextRushOrder();
            if (who == _rushShown && _rushPanel.childCount > 0)
            {
                var timer = _rushPanel.Q<Label>("rush-timer");
                if (timer != null) timer.text = $"RUSH HOUR  {left:0}s" + (_rushCombo > 1 ? $"   streak ×{_rushCombo}" : "");
                return;
            }
            _rushShown = who;
            _rushPanel.Clear();
            var t = Lbl($"RUSH HOUR  {left:0}s", "section"); t.name = "rush-timer"; _rushPanel.Add(t);
            if (who == null && (GameRunner.IsQa("pint") || GameRunner.IsQa("shake"))) // visual check of the pour and the shake (E12)
            {
                bool pint = GameRunner.IsQa("pint");
                var qd = Content.Drinks.Find(x => pint ? Sim.Service.IsKeg(x) : x.Cat == Sim.DrinkCat.Cocktail);
                if (qd != null) { StartSkill(qd); return; }
            }
            if (who == null) { _rushPanel.Add(Lbl("Nobody waiting right now...", "body")); return; }
            _rushPanel.Add(Lbl($"{who.name} wants a {drink.Name}", "card-title"));
            var row = Row(); row.AddToClassList("wrap");
            foreach (var d in svc.RushChoices(drink, ++_rushOrderSeed))
            {
                var dd = d;
                row.Add(Btn(dd.Name, () =>
                {
                    if (G.Svc == null) return;
                    if (dd.Id == drink.Id && (Sim.Service.IsKeg(dd) || dd.Cat == Sim.DrinkCat.Cocktail)) { StartSkill(dd); return; } // the hands-on part (E12)
                    if (G.Svc.RushPour(dd.Id)) { _rushCombo++; _rushBest = Mathf.Max(_rushBest, _rushCombo); _run.Audio.Play(_rushCombo >= 3 ? "coin" : "till", 0.5f); }
                    else { _rushCombo = 0; _run.Audio.Play("error", 0.4f); }
                    _rushShown = null; // next order
                }, "btn", "rush-choice"));
            }
            _rushPanel.Add(row);
        }

        // ---- E12: the perfect pint and the cocktail shake, inside rush hour ----
        int _skill; Sim.DrinkDef _skillDrink; float _fill, _shakeStart, _skillDoneAt = -1; bool _holding;
        readonly List<float> _shakeOffs = new List<float>();
        VisualElement _pintFill, _shakeRing; Label _skillMsg; readonly List<VisualElement> _shakeDots = new List<VisualElement>();

        void StartSkill(Sim.DrinkDef d)
        {
            _skillDrink = d; _fill = 0; _holding = false; _skillDoneAt = -1; _shakeOffs.Clear(); _shakeDots.Clear();
            _skill = Sim.Service.IsKeg(d) ? 1 : 2;
            _rushPanel.Clear();
            var t = Lbl("RUSH HOUR", "section"); t.name = "rush-timer"; _rushPanel.Add(t);
            if (_skill == 1)
            {
                _rushPanel.Add(Lbl($"Pull a perfect {d.Name}: hold to pour, let go in the gold band.", "body"));
                var glass = El("pint-glass");
                var band = El("pint-band");
                band.style.bottom = Length.Percent(Sim.Service.PintSweetLow * 100f);
                band.style.height = Length.Percent((Sim.Service.PintSweetHigh - Sim.Service.PintSweetLow) * 100f);
                _pintFill = El("pint-fill");
                glass.Add(_pintFill); glass.Add(band);
                var hold = El("btn", "btn-primary", "skill-hold");
                hold.Add(Lbl("HOLD TO POUR", "option-label"));
                hold.RegisterCallback<PointerDownEvent>(e => { if (_skillDoneAt < 0) { _holding = true; hold.CapturePointer(e.pointerId); _run.Audio.Play("pour", 0.3f); } });
                hold.RegisterCallback<PointerUpEvent>(e => { hold.ReleasePointer(e.pointerId); if (_holding) { _holding = false; FinishSkill(Sim.Service.PintQuality(_fill), Sim.Service.PintVerdict(Sim.Service.PintQuality(_fill))); } });
                _rushPanel.Add(Row(glass, hold));
            }
            else
            {
                _shakeStart = Time.unscaledTime + 0.9f; // a count-in before the first beat
                _rushPanel.Add(Lbl($"Shake the {d.Name}: tap SHAKE each time the ring flashes. Four beats.", "body"));
                _shakeRing = El("shake-ring");
                var dots = Row();
                for (int i = 0; i < 4; i++) { var dot = El("shake-dot"); _shakeDots.Add(dot); dots.Add(dot); }
                var shake = Btn("SHAKE!", () => ShakeTap(), "btn", "btn-primary", "skill-hold");
                var col = El("skill-col"); col.Add(_shakeRing); col.Add(dots);
                _rushPanel.Add(Row(col, shake));
            }
            _skillMsg = Lbl("", "card-title"); _rushPanel.Add(_skillMsg);
        }

        void ShakeTap()
        {
            if (_skill != 2 || _skillDoneAt >= 0 || _shakeOffs.Count >= 4) return;
            float t = Time.unscaledTime - _shakeStart;
            int beat = Mathf.Clamp(Mathf.RoundToInt(t / Sim.Service.ShakeBeat), 0, 3);
            if (beat < _shakeOffs.Count) beat = _shakeOffs.Count;
            float off = t - beat * Sim.Service.ShakeBeat;
            _shakeOffs.Add(off);
            _shakeDots[_shakeOffs.Count - 1].EnableInClassList(Mathf.Abs(off) < 0.08f ? "shake-good" : "shake-meh", true);
            _run.Audio.Play("clink0", 0.35f);
            if (_shakeOffs.Count >= 4) { float q = Sim.Service.ShakeQuality(_shakeOffs); FinishSkill(q, Sim.Service.ShakeVerdict(q)); }
        }

        void FinishSkill(float q, string verdict)
        {
            _skillDoneAt = Time.unscaledTime;
            bool ok = G.Svc != null && G.Svc.RushPour(_skillDrink.Id, q);
            if (ok) { _rushCombo++; _rushBest = Mathf.Max(_rushBest, _rushCombo); _run.Audio.Play(q >= 0.75f ? "coin" : "till", 0.5f); }
            else { _rushCombo = 0; _run.Audio.Play("error", 0.4f); verdict = "Someone else served them first."; }
            if (_skillMsg != null) _skillMsg.text = verdict;
        }

        void UpdateSkill(Sim.Service svc, float left)
        {
            var timer = _rushPanel.Q<Label>("rush-timer");
            if (timer != null) timer.text = $"RUSH HOUR  {left:0}s" + (_rushCombo > 1 ? $"   streak ×{_rushCombo}" : "");
            if (_skillDoneAt >= 0) { if (Time.unscaledTime - _skillDoneAt > 0.9f) { _skill = 0; _rushShown = null; } return; }
            if (_skill == 1)
            {
                if (_holding) _fill += Time.unscaledDeltaTime * 0.62f;
                if (_pintFill != null) _pintFill.style.height = Length.Percent(Mathf.Min(1f, _fill) * 100f);
                _pintFill?.EnableInClassList("pint-over", _fill > 1f);
                if (_fill > 1.05f) { _holding = false; FinishSkill(-1f, Sim.Service.PintVerdict(-1f)); }
            }
            else
            {
                float t = Time.unscaledTime - _shakeStart;
                float near = t < -0.05f ? 1f : Mathf.Abs(t / Sim.Service.ShakeBeat - Mathf.Round(t / Sim.Service.ShakeBeat)) * Sim.Service.ShakeBeat;
                bool flash = t > -0.08f && t < 3 * Sim.Service.ShakeBeat + 0.08f && near < 0.08f;
                _shakeRing?.EnableInClassList("shake-flash", flash);
                if (t > 3 * Sim.Service.ShakeBeat + 0.45f) // missed the rest
                {
                    float q = Sim.Service.ShakeQuality(_shakeOffs);
                    FinishSkill(q, Sim.Service.ShakeVerdict(q));
                }
            }
        }

        // ---- E12: checking IDs on the door ----
        Button _doorBtn; VisualElement _doorPanel;
        float _doorUntil = -1, _doorNextAt; int _doorIndex, _doorStartCorrect, _doorStartChecks; Sim.IdCase _doorCase;
        public const float DoorSeconds = 30f;

        void StartDoor()
        {
            var svc = G.Svc; if (svc == null) return;
            var e = svc.StartDoorShift(); if (e != null) { Flash(e); return; }
            _doorUntil = Time.unscaledTime + DoorSeconds; _doorCase = null; _doorNextAt = 0;
            _doorStartCorrect = svc.DoorCorrect; _doorStartChecks = svc.DoorChecks;
            _doorPanel.style.display = DisplayStyle.Flex;
            _run.Audio.Play("door", 0.4f);
        }

        void UpdateDoor(Sim.Service svc)
        {
            _doorBtn.SetEnabled(svc.DoorShifts < Sim.Service.DoorShiftsPerNight && svc.T < svc.LastOrdersAt && _rushUntil < 0 && _doorUntil < 0);
            _doorBtn.text = $"Work the door\n(check IDs, {Sim.Service.DoorShiftsPerNight - svc.DoorShifts} left)";
            if (_doorUntil < 0) return;
            float left = _doorUntil - Time.unscaledTime;
            if (left <= 0 || svc.Finished)
            {
                _doorUntil = -1; _doorPanel.style.display = DisplayStyle.None;
                int n = svc.DoorChecks - _doorStartChecks, right = svc.DoorCorrect - _doorStartCorrect;
                Flash(n > 0 ? $"Door shift over: {right} of {n} calls right." : "Door shift over.");
                return;
            }
            var timer = _doorPanel.Q<Label>("door-timer");
            if (timer != null) timer.text = $"ON THE DOOR  {left:0}s   {svc.DoorCorrect - _doorStartCorrect}/{svc.DoorChecks - _doorStartChecks} right";
            if (_doorCase != null || Time.unscaledTime < _doorNextAt) return;
            _doorCase = svc.NextIdCase(_doorIndex++);
            var c = _doorCase;
            _doorPanel.Clear();
            var t = Lbl("ON THE DOOR", "section"); t.name = "door-timer"; _doorPanel.Add(t);
            _doorPanel.Add(Lbl($"Tonight is {svc.Today:ddd d MMM yyyy}. Over-18s with valid ID only.", "card-sub"));
            var card = El("id-card");
            card.Add(Lbl(c.card, "card-sub"));
            card.Add(Lbl(c.name, "card-title"));
            card.Add(Lbl($"Born  {c.born:d MMM yyyy}", "body"));
            card.Add(Lbl($"Expires  {c.expires:d MMM yyyy}", "body"));
            _doorPanel.Add(card);
            _doorPanel.Add(Lbl(c.looks, "card-sub"));
            var result = Lbl("", "card-title"); _doorPanel.Add(result);
            void Decide(bool letIn)
            {
                if (_doorCase != c || G.Svc == null) return;
                bool right = letIn == !c.ShouldRefuse(G.Svc.Today);
                result.text = G.Svc.JudgeId(c, letIn);
                result.EnableInClassList("good", right); result.EnableInClassList("bad", !right);
                _run.Audio.Play(right ? "till" : "error", 0.4f);
                _doorCase = null; _doorNextAt = Time.unscaledTime + 1.1f;
            }
            _doorPanel.Add(Row(Btn("Let them in", () => Decide(true), "btn", "btn-primary", "rush-choice"), Btn("Turn away", () => Decide(false), "btn", "rush-choice")));
        }

        public void SetLargeText(bool on)
        {
            _largeText = on;
            _doc.panelSettings.scale = UiScale(on, _tall);
            PlayerPrefs.SetInt("loab_large_text", on ? 1 : 0);
        }

        public void SetCursorHint(string text, Vector2 screenPos)
        {
            if (_root.panel == null) return;
            var p = RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
            _tooltipFrame = Time.frameCount;
            _tooltip.text = text;
            _tooltip.style.left = p.x + 18;
            _tooltip.style.top = p.y + 14;
            _tooltip.style.display = DisplayStyle.Flex;
        }

        public void Flash(string text)
        {
            _hint.text = text;
            _hint.style.display = DisplayStyle.Flex;
            _hintUntil = Time.unscaledTime + 2.8f;
        }

        public void Toast(ServiceMessage m)
        {
            var t = Lbl($"{Service.Clock(m.time)}  {m.text}", "toast");
            if (m.kind == 1) t.AddToClassList("toast-good");
            if (m.kind == 2) t.AddToClassList("toast-bad");
            if (m.kind == 3) t.AddToClassList("toast-event");
            _feed.Insert(0, t);
            _toasts.Add((t, Time.unscaledTime + (m.kind == 2 ? 9f : 7f)));
            while (_feed.childCount > 6) { var last = _feed[_feed.childCount - 1]; last.RemoveFromHierarchy(); _toasts.RemoveAll(x => x.el == last); }
            if (m.kind == 2) _run.Audio.Play("error", 0.25f);
        }

        void ClearToasts() { _feed.Clear(); _toasts.Clear(); }

        // =====================================================================================
        //  Tabs & side panel
        // =====================================================================================

        static readonly string[] TabNames = { "Build", "Vibe", "Drinks", "Staff", "Events", "Promote", "Money", "Reviews" };

        /// Keyboard shortcut for a tab (task Y4): index 0..7 in the tab column's order.
        public void ToggleTabByIndex(int i) { if (i >= 0 && i < TabNames.Length) ToggleTab(TabNames[i]); }

        void ToggleTab(string tab)
        {
            _run.Audio.Play("click");
            if (_tab == tab) { CloseSide(); return; }
            _tab = tab;
            Tip("tab_" + tab.ToLowerInvariant()); // first time on each tab, Maggie explains it (task U1)
            _side.style.display = DisplayStyle.Flex;
            UpdateTabButtons();
            SetMode();
            _sideScroll.scrollOffset = Vector2.zero;
            RefreshSide();
        }

        public void CloseSide()
        {
            _tab = null;
            _side.style.display = DisplayStyle.None;
            UpdateTabButtons();
            SetMode();
        }

        void UpdateTabButtons()
        {
            foreach (var child in _tabs.Children())
                child.EnableInClassList("tab-on", child.name == "tab-" + _tab);
        }

        void RefreshSide()
        {
            if (G == null || G.Phase != Phase.Prep)
            {
                return;
            }
            // Item selection panel takes over the side panel when something's selected in the world.
            if (_run.Selected != null && _tab == null)
            {
                _side.style.display = DisplayStyle.Flex;
                var off = _sideScroll.scrollOffset;
                _sideBody.Clear();
                BuildSelected(_sideBody);
                return;
            }
            if (_tab == null) { _side.style.display = DisplayStyle.None; return; }
            var offset = _sideScroll.scrollOffset;
            _sideBody.Clear();
            switch (_tab)
            {
                case "Build": BuildBuild(_sideBody); break;
                case "Vibe": BuildVibe(_sideBody); break;
                case "Drinks": BuildDrinks(_sideBody); break;
                case "Staff": BuildStaff(_sideBody); break;
                case "Events": BuildEvents(_sideBody); break;
                case "Promote": BuildPromote(_sideBody); break;
                case "Money": BuildMoney(_sideBody); break;
                case "Reviews": BuildReviews(_sideBody); break;
            }
            _sideScroll.schedule.Execute(() => _sideScroll.scrollOffset = offset);
        }

        // =====================================================================================
        //  Mentor tips
        // =====================================================================================

        public void Tip(string key)
        {
            if (G == null || G.S.seenTips.Contains(key) || !Mentor.Tips.ContainsKey(key)) return;
            if (_overlayKind == "title" || _overlayKind == "card" || _mentor.style.display == DisplayStyle.Flex)
            {
                if (!_tipQueue.Contains(key)) _tipQueue.Add(key);
                return;
            }
            var text = Mentor.Tips[key];
            _mentorKey = key;
            G.S.seenTips.Add(key);
            _mentor.Clear();
            var portrait = Lbl("M", "portrait");
            _mentor.Add(portrait);
            var col = El("col", "grow");
            col.Add(Lbl(Mentor.Name + ", the old landlady", "section"));
            var body = Lbl(text, "body");
            body.style.fontSize = 14;
            col.Add(body);
            var ok = Btn("Got it", () => { _mentor.style.display = DisplayStyle.None; _run.Audio.Play("click"); FlushPendingTip(); }, "btn-primary");
            var skip = Btn("Skip all tips", () =>
            {
                foreach (var k in Mentor.Tips.Keys) if (!G.S.seenTips.Contains(k)) G.S.seenTips.Add(k);
                _tipQueue.Clear();
                _mentor.style.display = DisplayStyle.None;
                _run.Audio.Play("click");
            }, "btn-small");
            skip.tooltip = "Maggie won't offer any more tips in this game.";
            var buttons = Row(skip, Spacer(), ok);
            col.Add(buttons);
            _mentor.Add(col);
            _mentor.style.display = DisplayStyle.Flex;
        }

        readonly List<string> _tipQueue = new List<string>();
        string _mentorKey;

        /// <summary>Hide Maggie. If requeue, her current tip comes back once the way is clear.</summary>
        void HideMentor(bool requeue)
        {
            if (_mentor.style.display != DisplayStyle.Flex) return;
            _mentor.style.display = DisplayStyle.None;
            if (requeue && _mentorKey != null)
            {
                G.S.seenTips.Remove(_mentorKey);
                _tipQueue.Insert(0, _mentorKey);
            }
        }

        void FlushPendingTip()
        {
            if (_tipQueue.Count == 0) return;
            var k = _tipQueue[0]; _tipQueue.RemoveAt(0);
            Tip(k);
        }

        // =====================================================================================
        //  Customer inspector (service)
        // =====================================================================================

        Customer _inspectedShown;
        readonly List<Label> _badges = new List<Label>();

        Label Badge(int i)
        {
            while (_badges.Count <= i)
            {
                var b = Lbl("", "badge");
                b.pickingMode = PickingMode.Ignore;
                _root.Insert(2, b); // under the panels, over the world
                _badges.Add(b);
            }
            return _badges[i];
        }

        /// <summary>Crisp UI badges for moods and problems, pinned over the 3D scene.</summary>
        void UpdateBadges(Service svc)
        {
            int n = 0;
            if (svc != null && !_photo)
            {
                foreach (var c in svc.Customers)
                {
                    if (n >= 60) break;
                    string text = null, cls = null;
                    if (c.rowdy) { text = "!"; cls = "badge-bad"; }
                    else if (c.mood < 32 && c.state != CState.Leaving) { text = "?"; cls = "badge-warn"; }
                    else if (c.mood > 80) { text = "+"; cls = "badge-good"; }
                    if (text == null || !_run.World.TryHeadPos(c, out var head)) continue;
                    var p = WorldToPanel(head);
                    var b = Badge(n++);
                    b.text = text;
                    b.EnableInClassList("badge-bad", cls == "badge-bad");
                    b.EnableInClassList("badge-warn", cls == "badge-warn");
                    b.EnableInClassList("badge-good", cls == "badge-good");
                    b.EnableInClassList("badge-wide", false);
                    b.style.left = p.x; b.style.top = p.y;
                    b.style.display = DisplayStyle.Flex;
                }
                foreach (var inc in svc.Incidents)
                {
                    if (n >= 70 || inc.resolved || inc.kind != IncidentKind.Toilet) continue;
                    var it = G.S.Item(inc.itemUid);
                    if (it == null) continue;
                    var p = WorldToPanel(WorldView.ItemCentre(it) + Vector3.up * 2.4f);
                    var b = Badge(n++);
                    b.text = "WC";
                    b.EnableInClassList("badge-bad", true);
                    b.EnableInClassList("badge-warn", false);
                    b.EnableInClassList("badge-good", false);
                    b.EnableInClassList("badge-wide", true);
                    b.style.left = p.x; b.style.top = p.y;
                    b.style.display = DisplayStyle.Flex;
                }
            }
            for (int i = n; i < _badges.Count; i++) _badges[i].style.display = DisplayStyle.None;
        }

        void UpdateInspector(Service svc)
        {
            var c = _run.Inspected;
            if (c != null && (c.state == CState.Gone || !svc.Customers.Contains(c))) { _run.Inspected = c = null; }
            if (c == null)
            {
                _inspector.style.display = DisplayStyle.None;
                // Show a random customer's thought now and then so the room feels alive.
                ShowAmbientThought(svc);
                return;
            }
            _inspector.style.display = DisplayStyle.Flex;
            if (_inspectedShown != c || Time.frameCount % 15 == 0)
            {
                _inspectedShown = c;
                _inspector.Clear();
                var head = Row(Lbl(c.name, "card-title"), Spacer(), Btn("x", () => _run.Inspected = null, "btn-small"));
                _inspector.Add(head);
                _inspector.Add(Lbl(c.regular != null ? $"Regular  -  {c.def.Name}  -  {c.regular.visits} visits" : c.def.Name, "card-sub"));
                _inspector.Add(Row(Lbl("Mood", "slider-label"), Bar(c.mood / 100f, c.mood < 35 ? BadCol : c.mood < 60 ? Col(0xffd166) : GoodCol)));
                _inspector.Add(Row(Lbl("Thirst", "slider-label"), Bar(c.thirst, Col(0x4cc9f0))));
                _inspector.Add(Row(Lbl("Toilet", "slider-label"), Bar(c.bladder, Col(0xc8a2ff))));
                _inspector.Add(Lbl($"Drinks: {c.drinks}   Spent: £{c.spent:0.00}   Budget left: £{Mathf.Max(0, c.budget - c.spent):0}", "card-sub"));
                _inspector.Add(Lbl("Doing: " + Describe(c), "card-sub"));
                if (c.drink != null) _inspector.Add(Lbl("Drinking: " + c.drink.Name, "card-sub"));
                var th = c.thought ?? "Just enjoying the evening.";
                var b = Lbl("\"" + th + "\"", "body");
                b.style.marginTop = 6; b.style.fontSize = 13;
                _inspector.Add(b);
            }
            PlaceThought(c, c.thought);
        }

        static string Describe(Customer c) => c.state switch
        {
            CState.ToBar => "Heading to the bar",
            CState.Queue => "Queuing at the bar",
            CState.Ordering => "Being served",
            CState.ToSeat => "Looking for a seat",
            CState.Seated => "Sitting down",
            CState.Standing => "Standing around",
            CState.ToToilet or CState.ToiletQueue => "Queuing for the loo",
            CState.InToilet => "In the loo",
            CState.ToGame or CState.Playing => "Playing games",
            CState.Leaving => "Heading home",
            _ => "Arriving",
        };

        Customer _ambient;
        float _ambientUntil;

        void ShowAmbientThought(Service svc)
        {
            if (_ambient != null && (Time.unscaledTime > _ambientUntil || !svc.Customers.Contains(_ambient))) _ambient = null;
            if (_ambient == null && svc.Customers.Count > 0 && UnityEngine.Random.value < 0.01f)
            {
                var c = svc.Customers[UnityEngine.Random.Range(0, svc.Customers.Count)];
                if (c.thought != null && c.thoughtTime > 0 && c.state != CState.InToilet) { _ambient = c; _ambientUntil = Time.unscaledTime + 4f; }
            }
            if (_ambient != null) PlaceThought(_ambient, _ambient.thought);
            else _thought.style.display = DisplayStyle.None;
        }

        void PlaceThought(Customer c, string text)
        {
            if (string.IsNullOrEmpty(text) || c.state == CState.InToilet) { _thought.style.display = DisplayStyle.None; return; }
            var p = WorldToPanel(new Vector3(c.x, 2.2f, c.y));
            _thought.text = text;
            _thought.style.left = p.x - 60;
            _thought.style.top = p.y - 44;
            _thought.style.display = DisplayStyle.Flex;
        }

        void ShowEmergency()
        {
            if (G.Svc == null) return;
            var m = Modal("Emergency delivery", "A van can be here in about 20 minutes, at 60% over the usual price. What do you need?");
            var list = El("col");
            foreach (var me in G.S.menu)
            {
                if (!me.onMenu) continue;
                var d = Content.Drink(me.id);
                float cost = d.CaseSize * d.UnitCost * Economy.CostMult(G.S) * 1.6f;
                var id = me.id;
                var b = Btn($"{d.Name}  -  {me.stock} left  -  £{cost:0}", () => { var e = G.Svc.EmergencyDelivery(id); if (e != null) Flash(e); CloseOverlay(); }, "option");
                if (me.stock < 20) b.AddToClassList("btn-bad");
                list.Add(b);
            }
            m.Add(list);
            m.Add(Btn("Never mind", CloseOverlay, "option"));
        }
    }
}
