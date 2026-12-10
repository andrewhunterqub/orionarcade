using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Orion.LetsOpenA.View;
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
            ("loab", "Bar"), ("cafe", "Café"), ("restaurant", "Restaurant"), ("bakery", "Bakery"), ("grocer", "Shop"), ("gym", "Gym"), ("hotel", "Hotel"), ("product", "Product"),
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
            row.Add(Btn("All of them", () => Application.OpenURL("https://arcade.oriondesign.xyz/?tag=lets-open-a"), "btn-small"));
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
            _tab = t; _side.style.display = DisplayStyle.Flex; _goal.style.display = DisplayStyle.None; ShowTab(t);
        }

        /// The goal box sits where the side panel's bottom is, so it hides while a panel is open.
        public void OpenTab(string t) { _tab = t; _side.style.display = DisplayStyle.Flex; _goal.style.display = DisplayStyle.None; MarkDirty(); }

        public void CloseSide() { _tab = null; _side.style.display = DisplayStyle.None; _goal.style.display = DisplayStyle.Flex; OnCloseSide(); }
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

        // ---- Shared tabs (series task E13): Build and Staff work the same in every game ----

        string _buildCat;

        /// The Build tab: the selected item (move, rotate, sell), the categories, and a card for each item.
        protected void BuildPanel(PremisesGame g, PremisesRunner run, string[] categories, string closedHint = "You can't build while you're open. Plan for tomorrow.")
        {
            Add(Lbl("Build", "side-title"));
            if (run.SelectedUid != 0 && g.State.Item(run.SelectedUid) is PlacedItem sel)
            {
                var d = Catalog.Item(sel.id);
                var card = El("card", "card-sel");
                card.Add(Lbl(d.Name, "card-title"));
                card.Add(Lbl(d.Blurb, "card-sub"));
                card.Add(Row(Lbl("Wear", "row-label"), Bar(sel.wear / 100f, sel.wear > 60 ? new Color(0.9f, 0.4f, 0.35f) : (Color?)null)));
                if (sel.wear >= 5) card.Add(Row(Spacer(), Btn($"Repair ({Money(g.RepairCost(sel))})", () => { var e = g.Repair(sel.uid); if (e != null) Flash(e); else Flash($"{d.Name}: good as new.", true); MarkDirty(); }, "btn-small")));
                card.Add(Row(Btn("Move", () => run.StartMove(sel.uid), "btn-small"), Btn("Rotate", () => { var e = g.Move(sel.uid, sel.x, sel.y, (sel.rot + 1) % 4); if (e != null) Flash(e); MarkDirty(); }, "btn-small"),
                    Btn($"Sell (+{Money(g.SellValue(sel))})", () => { var e = g.Sell(sel.uid); if (e != null) Flash(e); else run.Deselect(); MarkDirty(); }, "btn-small", "btn-bad")));
                Add(card);
            }
            if (g.IsOpen) Add(Lbl(closedHint, "hint"));
            Add(Lbl(Application.isMobilePlatform ? "Tap something, then tap the floor to place it. Tap a placed item to move, rotate or sell it here." : "Pick something, then click the floor to place it. R or right-click rotates, Esc cancels.", "hint"));
            var cats = new List<string>();
            foreach (var c in categories) if (Catalog.Items.Exists(x => x.Category == c)) cats.Add(c);
            if (_buildCat == null || !cats.Contains(_buildCat)) _buildCat = cats.Count > 0 ? cats[0] : null;
            var row = El("row", "wrap");
            foreach (var c in cats)
            {
                var cc = c;
                var b = Btn(c, () => { _buildCat = cc; MarkDirty(); }, "btn-small");
                b.EnableInClassList("btn-on", _buildCat == c);
                row.Add(b);
            }
            Add(row);
            var grid = El("row", "wrap"); Add(grid);
            foreach (var d in Catalog.Items)
            {
                if (d.Category != _buildCat) continue;
                var dd = d;
                bool unlocked = g.Unlocked(d);
                var card = El("card", "item-card");
                if (!unlocked) card.AddToClassList("card-locked");
                if (run.PlaceId == d.Id) card.AddToClassList("card-sel");
                var title = Lbl(d.Name, "card-title"); title.style.flexShrink = 1; title.style.whiteSpace = WhiteSpace.Normal;   // long names wrap, the price stays
                card.Add(Row(title, Spacer(), Lbl(unlocked ? Money(d.Cost) : $"Day {d.UnlockRep + 1}", "price")));
                // "Seats" for seating; kit, rooms and the like say how many it takes (one-person kit says nothing).
                string cap = d.Fn == ItemFn.Seat ? $"Seats {d.Capacity}" + (d.Comfort > 0 ? $"  -  comfort {d.Comfort}" : "") : d.Capacity > 1 ? $"For {d.Capacity} people" : null;
                if (d.Capacity > 0 && cap != null) card.Add(Lbl(cap, "card-sub"));
                card.Add(Lbl(d.Blurb, "card-sub"));
                if (unlocked) card.RegisterCallback<ClickEvent>(_ => { run.StartPlace(dd.Id); MarkDirty(); });
                card.style.width = Length.Percent(48); card.style.marginRight = Length.Percent(2);
                grid.Add(card);
            }
        }

        /// The Staff tab: who works here (let go), and who's looking for work (hire). `about` explains the roles.
        protected void StaffPanel(PremisesGame g, string about, string startsLine = "{0} starts today.")
        {
            Add(Lbl("Staff", "side-title"));
            Add(Lbl($"Wages {Money(g.WagesPerDay())} a day. " + about, "hint"));
            foreach (var m in g.State.staff)
            {
                var mm = m;
                var card = PersonCard(m);
                card.Add(Row(Spacer(), Btn("Let go", () => { var e = g.Fire(mm.uid); if (e != null) Flash(e); MarkDirty(); }, "btn-small", "btn-bad")));
                Add(card);
            }
            Add(Lbl("LOOKING FOR WORK", "section"));
            if (g.State.applicants.Count == 0) Add(Lbl("Nobody today. New faces tomorrow.", "hint"));
            foreach (var a in g.State.applicants)
            {
                var aa = a;
                var card = PersonCard(a);
                card.Add(Row(Spacer(), Btn("Hire", () => { var e = g.Hire(aa.uid); if (e != null) Flash(e); else Flash(string.Format(startsLine, aa.name), true); MarkDirty(); }, "btn-small", "btn-good")));
                Add(card);
            }
        }

        static VisualElement PersonCard(StaffMember m)
        {
            var card = El("card");
            card.Add(Row(Lbl(m.name, "card-title"), Lbl("  " + Catalog.RoleName(m.role), "card-sub"), Spacer(), Lbl(Money(m.wage) + "/day", "price")));
            card.Add(Row(Lbl("Skill", "row-label"), Bar(m.skill / 20f)));
            return card;
        }

        // ---- Shared report pieces ----

        /// A big number over a small label, for the end-of-day report's row of figures.
        protected static void Kpi(VisualElement row, string big, string small, string cls = null)
        {
            var k = El("kpi"); k.Add(Lbl(big, "big-num", cls)); k.Add(Lbl(small, "card-sub")); row.Add(k);
        }

        static readonly string[] BadNews = { "Not enough", "nervous", "final demand", "overdrawn", "went missing", "went unsold", "has quit", "fined", "couldn't", "slipped away", "walked out", "complain" };
        static readonly string[] GoodNews = { "Goal done", "New on", "New ", "Trophy", "People are", "Chef's new", "would like a standing order", "levelled up", "Back in the black" };

        /// One of the report's notes: good news in green, warnings in red, the rest plain.
        protected static Label Moment(string text)
        {
            foreach (var w in BadNews) if (text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return Lbl(text, "body", "bad-text");
            foreach (var w in GoodNews) if (text.StartsWith(w, StringComparison.Ordinal) || text.Contains(w)) return Lbl(text, "body", "good-text");
            return Lbl(text, "body");
        }

        /// "REVIEWS" and the first few of them (stars, who, what they said).
        protected static void Reviews(VisualElement into, List<Review> reviews, int max = 4)
        {
            if (reviews.Count == 0) return;
            into.Add(Lbl("REVIEWS", "section"));
            for (int i = 0; i < reviews.Count && i < max; i++)
            {
                var rv = reviews[i];
                var c = El("review");
                c.Add(Lbl($"{Stars(rv.stars)}  {rv.author} ({rv.segment})", "review-head"));
                c.Add(Lbl(rv.text, "review-text"));
                into.Add(c);
            }
        }

        // ---- Shared title and new-game screens ----

        /// The title screen: logo, tagline, Continue (if there's a save), New, How to play, and the series links.
        protected void TitleScreen(string title, string tagline, PremisesRunner run, Func<bool> cont, string newLabel, Action onNew, Action onHelp)
        {
            _showTitle = () => TitleScreen(title, tagline, run, cont, newLabel, onNew, onHelp);
            var col = El("title-grid");
            col.Add(Lbl(title, "title-logo"));
            col.Add(Lbl(tagline, "title-tag"));
            if (run.HasSave) col.Add(Btn("Continue", () => { if (cont()) CloseOverlay(); else Flash("Couldn't load your save"); }, "btn-primary", "title-btn"));
            col.Add(Btn(newLabel, onNew, run.HasSave ? "btn" : "btn-primary", "title-btn"));
            if (run.HasDaily) col.Add(Btn("Daily challenge", () => ShowDailyIntro(run), "title-btn"));
            if (run.Scenarios != null && run.Scenarios.Count > 0) col.Add(Btn("Scenarios", () => ShowScenarios(run), "title-btn"));
            col.Add(Btn("How to play", onHelp, "title-btn"));
            col.Add(Lbl("Early access: an Orion Arcade original, in the Let's Open A... series. Progress saves in your browser.", "hint"));
            col.Add(SeriesRow(GamePack.Current?.Slug));
            Screen0().Add(col);
        }

        Action _showTitle;
        /// Back to this game's title screen (as last shown).
        public void BackToTitle() { if (_showTitle != null) _showTitle(); else CloseOverlay(); }

        void ShowDailyIntro(PremisesRunner run)
        {
            var best = run.DailyBest;
            var m = Modal("Daily challenge", $"Today's challenge is the same for everyone who plays it: the same place, the same staff, the same weather and the same surprises. You have {PremisesRunner.DailyDays} days. Finish with as much cash as you can." +
                (best != null ? $"\n\nYour best today: {Money(best.Value)}." : "") + "\n\nA new one every day. It saves separately, so your career is safe.");
            m.Add(Btn("Start", () => { run.StartDaily(); CloseOverlay(); MarkDirty(); }, "btn-primary", "option"));
            m.Add(Btn("Back", BackToTitle, "option"));
        }

        void ShowScenarios(PremisesRunner run)
        {
            var m = Modal("Scenarios", "Set-piece starts with a target and a deadline. They save separately, so your career is safe.", true);
            foreach (var sc in run.Scenarios)
            {
                var s2 = sc;
                bool won = run.ScenarioWon(sc.Id);
                var card = El("card");
                card.Add(Row(Lbl((won ? "<color=#f0c050>★</color> " : "") + sc.Name, "card-title"), Spacer(), Lbl(won ? "Won" : $"{sc.Days} days", won ? "good-text" : "card-sub")));
                card.Add(Lbl(sc.Brief, "card-sub"));
                card.Add(Lbl(sc.Target, "body"));
                card.Add(Row(Spacer(), Btn("Play", () => { run.StartScenario(s2.Id); CloseOverlay(); MarkDirty(); }, "btn-small", "btn-good")));
                m.Add(card);
            }
            m.Add(Btn("Back", BackToTitle, "option"));
        }

        /// A scenario has ended: won (in how many days) or out of time; try again or back to the title.
        public void ShowScenarioResult(Scenario sc, bool won, int days, Action again)
        {
            var m = Modal(won ? sc.Name + ": won!" : sc.Name + ": out of time", won ? $"You did it in {days} day{(days == 1 ? "" : "s")}. {sc.Target}" : $"Not this time. {sc.Target}");
            m.Add(Btn(won ? "Play it again" : "Try again", () => { again(); CloseOverlay(); MarkDirty(); }, "btn-primary", "option"));
            m.Add(Btn("Back to the title", BackToTitle, "option"));
        }

        /// The end of a season: how it went, and the town's small-business awards.
        public void ShowSeasonReview(PremisesGame.SeasonSummary r)
        {
            var m = Modal($"{r.Season}, year {r.Year}: the season in review", null, true);
            var row = El("row", "wrap");
            Kpi(row, (r.Profit >= 0 ? "+" : "") + Money(r.Profit), "trading profit", r.Profit >= 0 ? "good-text" : "bad-text");
            Kpi(row, $"{r.Rating:0.0}★", (r.RatingChange >= 0 ? "up " : "down ") + $"{Math.Abs(r.RatingChange):0.0} this season", r.RatingChange >= 0 ? "good-text" : "bad-text");
            Kpi(row, r.Reviews.ToString(), "reviews");
            Kpi(row, r.Trophies.ToString(), "trophies");
            m.Add(row);
            string[] award = { null, "Highly commended", "Bronze", "Silver", "Gold" };
            if (r.Award > 0)
                m.Add(Lbl($"<b>{award[r.Award]}</b> in the town's Small Business Awards for {r.Season.ToLowerInvariant()}." + (r.Award == 4 ? " The best in town." : ""), "body", r.Award >= 3 ? "good-text" : null));
            else
                m.Add(Lbl("No award this season. The judges want a rating of 3.3★ or more (and a profit for bronze and up).", "body"));
            m.Add(Lbl("Gold needs 4.5★, silver 4.1★, bronze 3.7★, all with a profit over the season.", "card-sub"));
            m.Add(Btn("On to the next season", () => CloseOverlay(), "btn-primary", "option"));
        }

        /// The end of the daily challenge: the score, today's best, play again or back to the title.
        public void ShowDailyResult(int score, int? beatenBy, Action again)
        {
            var m = Modal("Daily challenge: done", null, true);
            var row = El("row", "wrap");
            Kpi(row, Money(score), "your finish", score >= 0 ? "good-text" : "bad-text");
            if (beatenBy != null) Kpi(row, Money(beatenBy.Value), "your best today");
            m.Add(row);
            m.Add(Lbl(beatenBy == null ? "Your best today. A new challenge tomorrow." : "Not quite your best today. Have another go?", "body"));
            m.Add(Btn("Play again", () => { again(); CloseOverlay(); MarkDirty(); }, "btn-primary", "option"));
            m.Add(Btn("Back to the title", BackToTitle, "option"));
        }

        /// The part of "How to play" every game in the series shares.
        protected static VisualElement SeriesHelp()
        {
            var box = El("col");
            box.Add(Lbl("ALSO IN EVERY LET'S OPEN A... GAME", "section"));
            box.Add(Lbl("Lend a hand: when a queue builds up, a bar appears at the bottom. Press P (or the button) when the marker is over the green to do a job yourself.\n\n" +
                "Mornings: now and then something happens before you open (a breakdown, a critic, a festival) and you choose what to do.\n\n" +
                "Goals and trophies: the goal box shows what to aim for next; trophies are on the Money tab. Every 28 days the season ends with a review and the town's Small Business Awards.\n\n" +
                "Daily challenge and scenarios (on the title screen): the same start for everyone today, or set pieces with a target and a deadline. They save separately from your career.", "body"));
            return box;
        }

        /// "A new ..." with the three difficulties; start(difficulty) begins the career.
        protected void NewGameModal(string title, string body, Action<int> start, Action back)
        {
            var m = Modal(title, body);
            string[] names = { "Relaxed (more cash)", "Standard", "Hard (less cash)" };
            for (int i = 0; i < 3; i++)
            {
                int ii = i;
                var o = Btn("", () => start(ii), i == 1 ? "btn-primary" : "btn", "option");
                o.Add(Lbl(names[i], "option-label"));
                m.Add(o);
            }
            m.Add(Btn("Back", back, "option"));
        }

        // ---- Morning events (shared) ----

        /// Shows the event waiting this morning: its story and a button per choice, then what happened.
        /// It can only be closed by choosing. onDone runs after (to save).
        public void ShowEvent(PremisesGame g, Action onDone)
        {
            var e = g.PendingEvent;
            if (e == null) return;
            var m = Modal(e.Title, e.Body);
            for (int i = 0; i < e.Choices.Length; i++)
            {
                int ii = i;
                var o = Btn("", () =>
                {
                    var outcome = g.ChooseEvent(ii);
                    var done = Modal(e.Title, outcome);
                    done.Add(Btn("OK", () => { CloseOverlay(); MarkDirty(); }, "btn-primary", "option"));
                    onDone?.Invoke();
                }, i == 0 ? "btn-primary" : "btn", "option");
                o.Add(Lbl(e.Choices[i].Label, "option-label"));
                m.Add(o);
            }
        }

        /// The goal box: the current goal and its reward, or allDone once they're all done.
        protected void ShowGoal(PremisesGame g, string allDone)
        {
            if (g.CurrentScenario is Scenario sc) { _goalText.text = $"{sc.Target} (day {Math.Min(g.State.day + 1, sc.Days)} of {sc.Days})"; return; }
            if (g.State.mode == 3) { _goalText.text = $"Daily challenge: day {Math.Min(g.State.day + 1, PremisesRunner.DailyDays)} of {PremisesRunner.DailyDays}. Finish with as much cash as you can."; return; }
            var goal = g.CurrentGoal;
            _goalText.text = goal != null ? goal.Text + (goal.Reward > 0 ? $"  (+{Money(goal.Reward)})" : "") + $"\n<size=80%><color=#9a8a78>Goal {g.GoalsDone + 1} of {g.GoalCount}</color></size>" : allDone;
        }

        // ---- Hands-on (shared): the timing bar for helping out mid-day ----

        VisualElement _hands, _handsBand, _handsDot;
        Label _handsMsg, _handsHow;
        Button _handsBtn;
        float _handsT, _handsTarget = 0.5f, _handsHide;
        Sfx _sfx;

        void BuildHandsOn()
        {
            _hands = El("panel", "hands-on");   // height from the bottom is in the stylesheet (higher in portrait)
            _hands.style.position = Position.Absolute; _hands.style.left = Length.Percent(50);
            _hands.style.marginLeft = -180; _hands.style.width = 360;   // centred on its fixed width
            _hands.style.display = DisplayStyle.None;
            _handsMsg = Lbl("", "card-title"); _hands.Add(_handsMsg);
            _handsHow = Lbl("", "card-sub"); _hands.Add(_handsHow);
            var track = El("bar-bg"); track.style.height = 22; track.style.marginTop = 8; track.style.marginBottom = 8;
            _handsBand = new VisualElement(); _handsBand.style.position = Position.Absolute; _handsBand.style.top = 0; _handsBand.style.bottom = 0;
            _handsBand.style.width = Length.Percent(16); _handsBand.style.backgroundColor = new Color(0.47f, 0.86f, 0.55f, 0.85f);
            _handsDot = new VisualElement(); _handsDot.style.position = Position.Absolute; _handsDot.style.top = -3; _handsDot.style.bottom = -3;
            _handsDot.style.width = 8; _handsDot.style.backgroundColor = new Color(0.95f, 0.9f, 0.8f);
            track.Add(_handsBand); track.Add(_handsDot);
            _hands.Add(track);
            _handsBtn = Btn("Help", () => DoHandsOn(_handsGame), "btn-primary");
            _hands.Add(_handsBtn);
            AddLayer(_hands);
        }

        PremisesGame _handsGame;
        /// QA (play.html?...&qa=handson): the panel shows all day, so it can be checked.
        static readonly bool QaHandsOn = Application.absoluteURL != null && Application.absoluteURL.Contains("qa=handson");
        float HandsPos => 0.5f + 0.5f * Mathf.Sin(_handsT * 2.6f);

        /// Press: scores the marker against the green and does one job. Returns the quality, or -1 if nothing to do.
        public float DoHandsOn(PremisesGame g)
        {
            if (g == null || !g.IsOpen || g.AssistWaiting == 0) return -1;
            float miss = Mathf.Abs(HandsPos - _handsTarget);
            float q = Mathf.Clamp01(1f - Mathf.Max(0, miss - 0.06f) / 0.3f);
            var msg = g.Assist(q);
            if (msg != null)
            {
                Flash(msg, q >= 0.35f);
                if (_sfx == null) _sfx = UnityEngine.Object.FindAnyObjectByType<Sfx>();
                _sfx?.Play(q >= 0.8f ? "coin" : q >= 0.35f ? "place" : "error", 0.5f);
            }
            _handsTarget = 0.15f + 0.7f * UnityEngine.Random.value;
            _handsHide = Time.unscaledTime + 3f;
            MarkDirty();
            return q;
        }

        /// Call every frame: shows the panel while two or more jobs are waiting (and for a moment after helping).
        protected void UpdateHandsOn(PremisesGame g)
        {
            _handsGame = g;
            if (_hands == null) BuildHandsOn();
            int n = g.IsOpen ? g.AssistWaiting : 0;
            bool want = n >= 2 || (Time.unscaledTime < _handsHide && n > 0) || (g.IsOpen && QaHandsOn);
            _hands.style.display = want ? DisplayStyle.Flex : DisplayStyle.None;
            if (!want) return;
            _handsT += Time.unscaledDeltaTime;
            _handsDot.style.left = Length.Percent(HandsPos * 100f - 1f);
            _handsBand.style.left = Length.Percent((_handsTarget - 0.08f) * 100f);
            _handsMsg.text = string.Format(g.AssistText, n);
            _handsHow.text = g.AssistHow;
            _handsBtn.text = g.AssistButton;
        }

        // ---- Trophies (shared) ----

        /// A "Trophies (3 of 9)" button for the Money tab; opens the list.
        protected VisualElement TrophyButton(PremisesGame g)
        {
            var all = g.AllTrophies; int have = 0;
            foreach (var t in all) if (g.HasTrophy(t.Id)) have++;
            return Btn($"Trophies ({have} of {all.Count})", () => ShowTrophies(g), "btn-small");
        }

        public void ShowTrophies(PremisesGame g)
        {
            var m = Modal("Trophies", null, true);
            foreach (var t in g.AllTrophies)
            {
                bool got = g.HasTrophy(t.Id);
                var card = El("card");
                if (!got) card.AddToClassList("card-locked");
                card.Add(Row(Lbl((got ? "<color=#f0c050>★</color> " : "<color=#5a4a3a>★</color> ") + t.Name, "card-title"), Spacer(), Lbl(got ? "Earned" : "Not yet", got ? "good-text" : "card-sub")));
                card.Add(Lbl(t.Desc, "card-sub"));
                m.Add(card);
            }
            m.Add(Btn("Close", () => CloseOverlay(), "btn-primary", "option"));
        }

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
