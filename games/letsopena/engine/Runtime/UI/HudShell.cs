using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Orion.LetsOpenA.UI.UiKit;

namespace Orion.LetsOpenA.UI
{
    /// The shared game screen (series task E13): the top bar (name, day, clock, stats), the tabs and their side
    /// panel, the goal box, the open button and speed buttons, toasts and modal overlays. A game subclasses it
    /// and fills the tabs. Class names match the series stylesheet.
    public abstract class HudShell
    {
        protected readonly UIDocument _doc;
        protected readonly VisualElement _root, _top, _tabs, _side, _overlay, _goal, _actions, _feed, _speedBox;
        protected readonly ScrollView _sideBody;
        protected readonly Label _name, _dayText, _clock, _goalText;
        protected Button _openBtn;
        protected string _tab;
        protected bool _dirty;
        readonly List<(VisualElement el, float until)> _toasts = new List<(VisualElement, float)>();
        float _nextRefresh;
        /// Fits the UI to any screen shape (landscape, portrait, ultra-wide, phone): see AspectFit.
        protected AspectFit Fit;

        protected HudShell(string styleSheet, IEnumerable<string> tabs)
        {
            var go = new GameObject("UI");
            _doc = go.AddComponent<UIDocument>();
            var ps = Resources.Load<PanelSettings>("UI/PanelSettings");
            if (ps == null) { ps = ScriptableObject.CreateInstance<PanelSettings>(); ps.themeStyleSheet = Resources.Load<ThemeStyleSheet>("UI/LoabTheme"); }
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1366, 800);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.6f;
            ps.scale = UiScale(false, false);
            _doc.panelSettings = ps;
            _root = _doc.rootVisualElement;
            _root.styleSheets.Add(Resources.Load<StyleSheet>("UI/Series"));   // the shared layout (engine)
            _root.styleSheets.Add(Resources.Load<StyleSheet>(styleSheet));    // this game's palette
            _root.AddToClassList("root");
            _root.EnableInClassList("mobile", Application.isMobilePlatform);
            _root.pickingMode = PickingMode.Ignore;
            _root.Add(Grain());

            _top = El("topbar"); _root.Add(_top);
            _name = Lbl("", "barname"); _top.Add(_name);
            _dayText = Lbl("", "daytext"); _top.Add(_dayText);
            _top.Add(Spacer());
            _clock = Lbl("", "clock"); _top.Add(_clock);

            _tabs = El("tabs"); _root.Add(_tabs);
            foreach (var t in tabs)
            {
                var tt = t;
                var b = new Button(() => ToggleTab(tt)) { text = t, name = "tab-" + t };
                b.AddToClassList("tab");
                _tabs.Add(b);
            }

            _side = El("side", "panel"); _side.style.display = DisplayStyle.None; _root.Add(_side);
            _sideBody = new ScrollView(ScrollViewMode.Vertical); _sideBody.style.flexGrow = 1; _side.Add(_sideBody);

            _goal = El("goal", "panel"); _root.Add(_goal);
            _goal.Add(Lbl("CURRENT GOAL", "goal-label"));
            _goalText = Lbl("", "goal-text"); _goal.Add(_goalText);

            _actions = El("actions"); _root.Add(_actions);
            _speedBox = El("speed"); _actions.Add(_speedBox);

            _feed = El("feed"); _root.Add(_feed);
            _overlay = El("overlay"); _overlay.style.display = DisplayStyle.None; _root.Add(_overlay);
            Fit = new AspectFit(_doc, _root, PlayerPrefs.GetInt((GamePack.Current?.Slug ?? "game") + "_large_text", 0) == 1);
        }

        // ---- The series (task X3): links from each title screen to the other games ----

        public static readonly (string slug, string name)[] SeriesGames =
        {
            ("loab", "Bar"), ("cafe", "Café"), ("restaurant", "Restaurant"), ("bakery", "Bakery"), ("grocer", "Shop"), ("gym", "Gym"), ("hotel", "Hotel"),
        };

        /// "More in the series" with a button for each other game (opens it in the arcade).
        public static VisualElement SeriesRow(string current)
        {
            var box = El("col");
            box.style.alignItems = Align.Center; box.style.marginTop = 10;
            box.Add(Lbl("MORE IN THE LET'S OPEN A... SERIES", "section"));
            var row = El("row", "wrap");
            row.style.justifyContent = Justify.Center;
            foreach (var (slug, name) in SeriesGames)
            {
                if (slug == current) continue;
                var url = "https://arcade.oriondesign.xyz/play.html?game=" + slug;
                row.Add(Btn(name, () => Application.OpenURL(url), "btn-small"));
            }
            box.Add(row);
            return box;
        }

        // ---- Building the chrome (from the subclass's constructor) ----

        /// A stat in the top bar (value over a small label); returns the value label to update.
        protected Label AddStat(string label, params string[] cls)
        {
            var v = Lbl("", "stat-value"); foreach (var c in cls) v.AddToClassList(c);
            _top.Add(Stat(v, Lbl(label, "stat-label")));
            return v;
        }
        protected Button AddTopButton(string text, Action onClick) { var b = Btn(text, onClick, "btn-small"); _top.Add(b); return b; }
        protected Button AddSpeed(string text, Action onClick) { var b = Btn(text, onClick, "btn-small"); _speedBox.Add(b); return b; }
        protected Button SetOpenButton(string text, Action onClick) { _openBtn = Btn(text, onClick, "btn-primary", "open-btn"); _actions.Add(_openBtn); return _openBtn; }
        /// Adds a floating element under the overlays (so modals stay on top).
        protected void AddLayer(VisualElement e) => _root.Insert(_root.IndexOf(_overlay), e);

        // ---- Every frame ----

        /// Call from the subclass's Update: expires toasts, highlights the open tab and refreshes it now and then.
        protected void UpdateShell(bool holdRefresh)
        {
            Fit.Apply(); // the window, the phone's orientation or fullscreen can change at any time
            foreach (var b in _tabs.Children()) b.EnableInClassList("tab-on", b.name == "tab-" + _tab);
            for (int k = _toasts.Count - 1; k >= 0; k--) if (Time.unscaledTime > _toasts[k].until) { _toasts[k].el.RemoveFromHierarchy(); _toasts.RemoveAt(k); }
            if (_tab != null && (_dirty || Time.unscaledTime > _nextRefresh) && !holdRefresh) { _dirty = false; _nextRefresh = Time.unscaledTime + 1f; ShowTab(_tab); }
        }

        public bool PointerOverUi(Vector2 screen)
        {
            var panel = _root.panel;
            if (panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            var picked = panel.Pick(p);
            return picked != null && picked != _root;
        }

        public bool OverlayOpen => _overlay.style.display == DisplayStyle.Flex;
        public void MarkDirty() => _dirty = true;

        public void Flash(string text, bool good = false)
        {
            var t = Lbl(text, "toast", good ? "toast-good" : "toast-bad");
            _feed.Add(t);
            _toasts.Add((t, Time.unscaledTime + 4f));
        }

        public static string Stars(float r)
        {
            int full = Mathf.Clamp(Mathf.RoundToInt(r), 0, 5);
            return new string('★', full) + (full < 5 ? "<color=#5a4a3a>" + new string('★', 5 - full) + "</color>" : "");
        }

        // ---- Tabs ----

        protected void ToggleTab(string t)
        {
            if (_tab == t) { CloseSide(); return; }
            _tab = t; _side.style.display = DisplayStyle.Flex; ShowTab(t);
        }

        public void OpenTab(string t) { _tab = t; _side.style.display = DisplayStyle.Flex; MarkDirty(); }

        public void CloseSide() { _tab = null; _side.style.display = DisplayStyle.None; OnCloseSide(); }
        protected virtual void OnCloseSide() { }

        void ShowTab(string t)
        {
            float scroll = _sideBody.scrollOffset.y;
            _sideBody.Clear();
            FillTab(t);
            _sideBody.schedule.Execute(() => _sideBody.scrollOffset = new Vector2(0, scroll));
        }

        /// Fills the side panel for tab t (with Add).
        protected abstract void FillTab(string t);
        protected void Add(VisualElement e) => _sideBody.Add(e);

        // ---- Overlays ----

        protected VisualElement Modal(string title, string body, bool wide = false)
        {
            _overlay.Clear();
            _overlay.style.display = DisplayStyle.Flex;
            var panel = El("panel", wide ? "modal-wide" : "modal");
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexShrink = 1;
            panel.Add(scroll);
            if (title != null) scroll.Add(Lbl(title, "modal-title"));
            if (body != null) scroll.Add(Lbl(body, "body"));
            _overlay.Add(panel);
            return scroll;
        }

        /// A full-screen overlay to fill yourself (e.g. the title screen).
        protected VisualElement Screen0()
        {
            _overlay.Clear();
            _overlay.style.display = DisplayStyle.Flex;
            return _overlay;
        }

        public void CloseOverlay() { _overlay.Clear(); _overlay.style.display = DisplayStyle.None; }
    }
}
