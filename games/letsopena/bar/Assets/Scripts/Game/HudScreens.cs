using System.Collections.Generic;
using System.Linq;
using Loab.Sim;
using UnityEngine;
using UnityEngine.UIElements;
using Orion.LetsOpenA.UI;
using static Orion.LetsOpenA.UI.UiKit;
using Orion.LetsOpenA;

namespace Loab.Game
{
    public sealed partial class Hud
    {
        string _overlayKind;

        VisualElement Modal(string title, string body, bool wide = false)
        {
            _overlay.Clear();
            _overlay.style.display = DisplayStyle.Flex;
            _overlayKind = "modal";
            var panel = El("panel", wide ? "modal-wide" : "modal");
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexShrink = 1;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            panel.Add(scroll);
            if (title != null) scroll.Add(Lbl(title, "modal-title"));
            if (body != null) scroll.Add(Lbl(body, "body"));
            _overlay.Add(panel);
            return scroll;
        }

        // Second venue (task P5): pick a district and a name, then the run switches to the new bar.
        void ShowSecondVenue()
        {
            var s = G.S;
            float est = G.ManagedIncomeEstimate();
            var m = Modal("A second bar", $"Your manager takes over {s.barName}" + (est > 0 ? $" and sends you about {Money(est)} a week." : ". It isn't making a profit at the moment, so don't count on money from it.") + $" You keep your cash (less the {Money(Sim.Game.SecondVenueCost)} fit-out), your recipes and everything you've unlocked, and start again in a bare unit. A known name helps, but the new room has to earn its own reputation. There's no going back.");
            var nameRow = Row(Lbl("Bar name", "slider-label"));
            var field = new TextField { value = "The Anchor II", maxLength = 28 };
            field.style.flexGrow = 1;
            nameRow.Add(field);
            m.Add(nameRow);
            foreach (var d in Content.Districts)
            {
                var dd = d;
                var o = Btn("", () =>
                {
                    var (err, next) = G.OpenSecondVenue(dd.Id, field.value);
                    if (err != null) { Flash(err); return; }
                    CloseOverlay();
                    _run.SwitchTo(next);
                    Flash($"{next.S.barName} is yours. Time to build.");
                }, "option");
                o.Add(Lbl(d.Name, "option-label"));
                o.Add(Lbl(d.Blurb + $" Rent ×{d.RentMult:0.##}.", "option-detail"));
                m.Add(o);
            }
            m.Add(Btn("Not yet", () => CloseOverlay(), "option"));
        }

        public void CloseOverlay()
        {
            _overlay.Clear();
            _overlay.style.display = DisplayStyle.None;
            _overlayKind = null;
            SetMode();
            FlushPendingTip();
        }

        // =====================================================================================
        //  Title
        // =====================================================================================

        public void ShowTitle()
        {
            _overlay.Clear();
            _overlay.style.display = DisplayStyle.Flex;
            _overlayKind = "title";
            SetMode();
            var col = El("col");
            col.style.alignItems = Align.Center;
            col.Add(Lbl("Let's Open A Bar!", "title-logo"));
            col.Add(Lbl("Build the bar you've always talked about,\nand find out if you'd actually be any good at running it.", "title-tag"));
            var menu = col; // the buttons go in a grid: one column on big screens, two on a phone
            var grid = El("title-grid");
            col.Add(grid);
            col = grid;
            if (_run.HasSave)
            {
                string what = _run.LastMode == 3 ? "Continue daily challenge" : _run.LastMode == 2 ? "Continue scenario" : _run.LastMode == 1 ? "Continue sandbox" : "Continue";
                col.Add(Btn(what, () => { if (!_run.Continue()) Flash("Couldn't load your save"); }, "btn-primary", "title-btn"));
            }
            if (_run.LastMode != 0 && _run.HasSaveFor(0))
                col.Add(Btn("Continue career", () => { if (!_run.Continue(0)) Flash("Couldn't load your career"); }, "title-btn"));
            col.Add(Btn("New career", () => ShowNewCareer(), _run.HasSave ? "btn" : "btn-primary", "title-btn"));
            col.Add(Btn("Daily challenge", () => ShowDaily(), "title-btn"));
            col.Add(Btn("Scenarios", () => ShowScenarios(), "title-btn"));
            col.Add(Btn("Visit other bars", () => ShowBars(), "title-btn"));
            col.Add(Btn("Hall of Fame", () => ShowHallOfFame(), "title-btn"));
            col.Add(Btn("Sandbox (unlimited cash)", () => _run.NewSandbox(), "title-btn"));
            col.Add(Btn("How to play", () => ShowHelp(true), "title-btn"));
            // What's new (task Z7): flagged for returning players until they've read this version's notes.
            bool unread = _run.HasSave && PlayerPrefs.GetInt("loab_news_seen", 0) < NewsVersion;
            col.Add(Btn(unread ? "What's new  ●" : "What's new", () => ShowNews(), unread ? "btn-primary" : "btn", "title-btn"));
            var foot = Lbl("An Orion Arcade original. Progress saves automatically in your browser.", "hint");
            foot.style.marginTop = 16;
            menu.Add(foot);
            menu.Add(HudShell.SeriesRow("loab")); // the rest of the Let's Open A... series (task X3)
            col = menu;
            _overlay.Add(col);
        }

        const int NewsVersion = 8;
        static readonly (string title, string text)[] News =
        {
            ("The long game", "Finished the career? Maggie sets a new challenge every week. Fill a trophy cabinet (34 to win), go back to the City Bar Awards every summer, and when you're ready, retire (or sell to a brewery) for a career score in your Hall of Fame. Your next career can carry one thing over."),
            ("Food", "Bar snacks from night one, then a galley kitchen and a chef. Plates come out to the pass and get run to the tables. Prep the right amount, pick a special, put on a Sunday roast, host a supper club, and impress the restaurant critic. The full kitchen adds roasts and desserts."),
            ("Street front", "Paint the outside, pick a door colour and a sign style (hanging board, gilt or neon), add planters, hanging baskets, festoon lights, lanterns and an A-board, and put posters in the window. A cared-for front brings a few more people in. See the Promote tab."),
            ("Next door", "Your street's shops now show on the building next door, and change as the neighbourhood does."),
            ("Daily challenge", "A new Friday night every day, the same for everyone. Make the most of it and see how you rank on today's leaderboard (sign in to the arcade to post a score)."),
            ("Things go wrong", "The inspector walks in, the cellar floods, the power cuts out, a keg bursts in the second half of the final. Decide fast: a candlelit acoustic set might be the best night you ever have."),
            ("Hands on", "In rush hour, pull the perfect pint and shake cocktails on the beat. Work the door yourself and check IDs: get it right and trouble stays outside."),
            ("Your own drinks", "Name your Cocktail Lab creations, see what your bartender thinks of a recipe, and brew house beers once you've built the microbrewery. The drinks writer will review them."),
            ("Your street", "Shops open and close around you. As the street goes upmarket the crowds change and the rent goes up; the council and the regulars will have their say. See the Promote tab."),
            ("Listen", "The crowd murmurs, then roars on a big night. Rain on the windows, thunder in a storm, glasses clinking at the bar."),
            ("Make it yours", "Paint any piece of furniture from a 16-colour chart (click it in the bar), lay a different floor around the bar, give the back wall a feature finish, and choose your sign and awning colours on the Promote tab. Six new floors and six new wall finishes too."),
            ("Rush hour", "When the queue gets long, hit RUSH HOUR and pour drinks yourself for 30 seconds. Pick the right one and they're served on the spot."),
            ("The bar across the road", "A rival opens in week four. It copies your look, undercuts your match nights and poaches unhappy staff. Fight back from the Promote tab."),
            ("Regulars with stories", "Your regulars have lives: first dates, quiz leagues, a busker on the way up. Follow them in the Reviews tab."),
            ("City weeks", "Beer festival, Christmas markets, a food festival, Pride and a summer festival bring the city to your door, with snow in winter."),
            ("Bands you can hear", "Booked acts play their own music, and the room cheers the good songs."),
            ("Awards night", "Bar of the Year is now a proper ceremony. Good luck."),
            ("Sitting outside", "Garden and rooftop customers now head out through the back door and sit at the tables. Watch them come back in for the next round."),
            ("More to build", "A late licence (busier Fridays and Saturdays), a function room (private hire on Mondays and Tuesdays) and rooms upstairs for guests."),
            ("Kitchen, rooftop and brewery", "Big late-game builds in the Build tab: a kitchen (food on every bill), a rooftop terrace (50 more in good weather) and a microbrewery (sells to other pubs). Each costs money every night to run."),
            ("Expand in instalments", "Can't find £15,000 to knock through next door? Pay a £4,000 deposit and the rest over 40 nights."),
            ("Good value travels", "Pricing below normal now spreads the word faster and slowly builds your reputation, as long as people are enjoying themselves."),
            ("The top is harder", "Reputation grows more slowly above 70. The best bars in the city earn it."),
            ("Winter on the street", "A tree and coloured lights outside in the winter months."),
            ("Beer gardens", "Turn the yard into a beer garden from the Build tab: 40 more customers and a big summer draw. Rain empties it; in winter you'll want heaters."),
            ("A second bar", "Win Bar of the Year (or reach reputation 85) and the Money tab lets you open a second bar in the Old Harbour, the University Quarter or the Financial District, each with its own crowd, while a manager runs the first. Act 4 goals follow you there."),
            ("Cocktail Lab", "Invent up to three signature cocktails in the Drinks tab. They sell better than anything off the shelf."),
            ("Staff rota and door staff", "Give people nights off, hire door security for crowded weekends, and follow the bartender recommendation in the Staff tab."),
            ("New scenarios", "The Sun Trap and Quayside join the list, along with Match Day, Dry January and The Inheritance."),
            ("Phones and tablets", "Bigger buttons on phones, a portrait layout for tablets held upright, and pinch to zoom."),
            ("Career stats and shortcuts", "Your lifetime numbers are in the Money tab. Keys 1 to 8 open the tabs while you prepare."),
            ("Looks", "Soft glows on lamps at night, rounded edges on the furniture, a paper-grain finish, and a colour-blind friendly palette in the menu."),
        };

        void ShowNews()
        {
            PlayerPrefs.SetInt("loab_news_seen", NewsVersion);
            var m = Modal("What's new", "The latest changes to the bar.");
            foreach (var (title, text) in News)
            {
                var c = El("card");
                c.Add(Lbl(title, "card-title"));
                c.Add(Lbl(text, "card-sub"));
                m.Add(c);
            }
            m.Add(Btn("Back", () => ShowTitle(), "btn-primary", "option"));
        }

        void ShowNewCareer()
        {
            var m = Modal("New career", "You've quit the day job and taken the lease on The Crooked Anchor, a tired old bar in the Docklands. Maggie, the retired landlady, will show you the ropes.");
            var nameRow = Row(Lbl("Bar name", "slider-label"));
            var field = new TextField { value = "The Crooked Anchor", maxLength = 28 };
            field.style.flexGrow = 1;
            nameRow.Add(field);
            m.Add(nameRow);
            // A legacy perk from a retired career (long game).
            var hof = HallOfFame();
            if (hof.Count > 0)
            {
                m.Add(Lbl("LEGACY: CARRY ONE THING OVER FROM YOUR LAST CAREER", "section"));
                var pr = Row(); pr.AddToClassList("wrap");
                pr.Add(Toggle("None", _perk == "", () => { _perk = ""; ShowNewCareer(); }));
                for (int i = 0; i < Legacy.PerkIds.Length; i++) { var id = Legacy.PerkIds[i]; var t = Toggle(Legacy.PerkNames[i], _perk == id, () => { _perk = id; ShowNewCareer(); }); t.tooltip = Legacy.PerkBlurbs[i]; pr.Add(t); }
                m.Add(pr);
                if (_perk != "") m.Add(Lbl(Legacy.PerkBlurbs[System.Array.IndexOf(Legacy.PerkIds, _perk)], "hint"));
            }
            void Start(int diff)
            {
                _run.NewCareer(diff);
                if (_perk != "") { Legacy.ApplyPerk(G, _perk); _perk = ""; }
                G.Rename(field.value);
                _run.Save();
            }
            var relaxed = Btn("", () => Start(0), "option");
            relaxed.Add(Lbl("Relaxed", "option-label")); relaxed.Add(Lbl("Patient customers, fewer incidents, no bankruptcy. Just build and enjoy.", "option-detail"));
            m.Add(relaxed);
            var standard = Btn("", () => Start(1), "option", "btn-primary");
            standard.Add(Lbl("Standard", "option-label")); standard.Add(Lbl("The intended challenge. Bills are real. Run out of cash and the bank gets involved.", "option-detail"));
            m.Add(standard);
            var hard = Btn("", () => Start(2), "option");
            hard.Add(Lbl("Hardcore", "option-label")); hard.Add(Lbl("Impatient punters, rowdier nights, no mercy.", "option-detail"));
            m.Add(hard);
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        // ---- Daily challenge and leaderboard (E8) ----
        string DailyBoard => Scenarios.DailyId(System.DateTime.UtcNow.Date);

        void ShowDaily()
        {
            var def = Scenarios.Get(DailyBoard);
            var m = Modal(def.Name, "A new night every day, the same for everyone. One Friday: make as much as you can and keep people happy.");
            m.Add(Lbl(def.Blurb, "body"));
            var goal = Lbl("Score: " + def.GoalText.Replace("Score as high as you can in one night: ", ""), "body");
            goal.style.color = new Color(1f, 0.82f, 0.4f);
            m.Add(goal);
            m.Add(Btn("Play tonight's challenge", () => _run.NewDaily(), "btn-primary", "option"));
            m.Add(Lbl("TODAY'S LEADERBOARD", "section"));
            var board = El("col"); m.Add(board);
            board.Add(Lbl("Loading...", "card-sub"));
            LoabBoard.Fetch(DailyBoard, r => FillBoard(board, r));
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        void FillBoard(VisualElement into, LoabBoard.Result r, bool afterScore = false)
        {
            into.Clear();
            if (r.error != null) { into.Add(Lbl(r.error.Contains("permission") ? "The leaderboard isn't switched on yet (the arcade's database needs its new rules)." + (afterScore ? " Your score is above." : "") : r.error, "card-sub")); return; }
            if (r.top.Count == 0) { into.Add(Lbl("No scores yet today. Be the first!", "card-sub")); return; }
            for (int i = 0; i < r.top.Count; i++)
            {
                var e = r.top[i];
                var row = Row(Lbl($"{i + 1}.", "card-sub"), Lbl(e.name, e.me ? "card-title" : "body"), Spacer(), Lbl($"{e.score:#,0}", e.me ? "card-title" : "body"));
                row.tooltip = e.detail;
                into.Add(row);
            }
        }

        VisualElement DailyResultCard(NightRecord n)
        {
            var c = El("card");
            int score = Scenarios.DailyScore(n);
            var head = Lbl($"TONIGHT'S SCORE: {score:#,0}", "big-num"); head.style.fontSize = 24; head.AddToClassList("good-text");
            c.Add(head);
            c.Add(Lbl(Scenarios.DailyScoreText(n), "card-sub"));
            var board = El("col");
            string detail = $"{G.S.barName}: £{n.profit:#,0} profit, {n.customers} customers, {n.satisfaction:0}% happy";
            void Post()
            {
                board.Clear(); board.Add(Lbl("Posting your score...", "card-sub"));
                LoabBoard.Submit(DailyBoard, score, detail, r =>
                {
                    FillBoard(board, r, true);
                    if (r.error == null && r.best > score) board.Insert(0, Lbl($"Your best today is still {r.best:#,0}.", "card-sub"));
                    else if (r.error == null) _run.Audio.Play("coin", 0.5f);
                });
            }
            if (LoabBoard.SignedIn) Post();
            else
            {
                board.Add(Lbl("Sign in to the arcade to put your score on today's leaderboard.", "card-sub"));
                board.Add(Row(Btn("Sign in", () => LoabBoard.SignIn(), "btn-small"), Btn("I've signed in: post it", () => { if (LoabBoard.SignedIn) Post(); else Flash("Not signed in yet"); }, "btn-small")));
                LoabBoard.Fetch(DailyBoard, r => { if (!LoabBoard.SignedIn) { var keep = new List<VisualElement>(board.Children()); FillBoard(board, r, true); for (int i = keep.Count - 1; i >= 0; i--) board.Insert(0, keep[i]); } });
            }
            c.Add(Lbl("TODAY'S LEADERBOARD", "section"));
            c.Add(board);
            c.Add(Row(Btn("Back to title", () => { _run.NextDay(); ShowTitle(); }, "btn-small"), Btn("Try again", () => _run.NewDaily(), "btn-small")));
            return c;
        }

        // ---- Visit and rate other players' bars (E9) ----
        void ShowBars()
        {
            var m = Modal("Visit other bars", "Bars other players have shared. Walk round, watch a night, rate them, or copy one into your sandbox. Share your own from the menu while you play.");
            var list = El("col"); m.Add(list);
            list.Add(Lbl("Loading...", "card-sub"));
            LoabBoard.ListBars(r =>
            {
                list.Clear();
                if (r.error != null) { list.Add(Lbl(r.error.Contains("permission") ? "Sharing isn't switched on yet (the arcade's database needs its new rules)." : r.error, "card-sub")); return; }
                if (r.bars.Count == 0) { list.Add(Lbl("Nobody has shared a bar yet. Be the first: open the menu while you play and choose Share my bar.", "card-sub")); return; }
                foreach (var b in r.bars)
                {
                    var bar = b;
                    var o = Btn("", () => OpenSharedBar(bar.uid), "option");
                    o.Add(Lbl(bar.name + (bar.mine ? "  (yours)" : ""), "option-label"));
                    o.Add(Lbl($"by {bar.owner}" + (string.IsNullOrEmpty(bar.tags) ? "" : $"  -  {bar.tags}"), "option-detail"));
                    list.Add(o);
                }
            });
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        void OpenSharedBar(string uid)
        {
            Flash("Opening the door...");
            LoabBoard.GetBar(uid, r =>
            {
                if (r.error != null || r.bar == null) { Flash(r.error ?? "Couldn't open that bar"); return; }
                SharedLayout layout = null;
                try { layout = JsonUtility.FromJson<SharedLayout>(r.bar.data); } catch { }
                var why = layout == null ? "That bar couldn't be read" : layout.Validate();
                if (why != null) { Flash(why); return; }
                var g = layout.Build((ulong)System.DateTime.Now.Ticks, false, out int skipped);
                _run.Visit(g, r.bar);
                if (skipped > 0) Flash($"{skipped} piece{(skipped == 1 ? "" : "s")} of furniture didn't fit and were left out.");
            });
        }

        void ShareMyBar()
        {
            if (!LoabBoard.SignedIn) { CloseOverlay(); LoabBoard.SignIn(); Flash("Sign in to the arcade, then share again from the menu."); return; }
            var theme = G.V?.ActiveTheme?.Def.Name ?? "";
            var district = Content.District(G.S.district)?.Name ?? "";
            var tags = string.Join(" - ", new[] { theme, district }.Where(x => x.Length > 0));
            var data = JsonUtility.ToJson(SharedLayout.From(G.S, theme));
            Flash("Sharing...");
            LoabBoard.ShareBar(G.S.barName, data, tags, r =>
            {
                if (r.error != null) Flash(r.error.Contains("permission") ? "Sharing isn't switched on yet (the arcade's database needs its new rules)." : r.error);
                else { _run.Audio.Play("fanfare", 0.4f); Flash($"{G.S.barName} is shared. Other players can visit it from the title screen."); }
            });
            CloseOverlay();
        }

        VisualElement _visitBanner;
        public void ShowVisitBanner()
        {
            if (_visitBanner == null) { _visitBanner = El("panel", "visit-banner"); _root.Add(_visitBanner); }
            var b = _run.Visiting;
            _visitBanner.Clear();
            if (b == null || G == null || G.S.mode != 4) { _visitBanner.style.display = DisplayStyle.None; return; }
            _visitBanner.style.display = DisplayStyle.Flex;
            _visitBanner.Add(Lbl($"Visiting {b.name}, by {b.owner}" + (b.count > 0 ? $"   {b.avg:0.0}★ from {b.count}" : "   not rated yet"), "card-title"));
            var row = Row();
            if (!b.mine)
            {
                row.Add(Lbl(b.myStars > 0 ? "Your rating:" : "Rate it:", "card-sub"));
                for (int i = 1; i <= 5; i++)
                {
                    int st = i;
                    var sb = Btn(st <= b.myStars ? "★" : "☆", () =>
                    {
                        if (!LoabBoard.SignedIn) { LoabBoard.SignIn(); Flash("Sign in to the arcade to rate bars."); return; }
                        LoabBoard.RateBar(b.uid, st, r =>
                        {
                            if (r.error != null) { Flash(r.error.Contains("permission") ? "Rating isn't switched on yet." : r.error); return; }
                            b.avg = b.count > 0 && b.myStars > 0 ? (b.avg * b.count - b.myStars + st) / b.count : (b.avg * b.count + st) / (b.count + 1);
                            if (b.myStars == 0) b.count++;
                            b.myStars = st; _run.Audio.Play("coin", 0.4f); ShowVisitBanner();
                        });
                    }, "btn-small", "star-btn");
                    row.Add(sb);
                }
            }
            row.Add(Spacer());
            row.Add(Btn("Copy to my sandbox", () =>
            {
                SharedLayout layout = null;
                try { layout = JsonUtility.FromJson<SharedLayout>(b.data); } catch { }
                if (layout == null || layout.Validate() != null) { Flash("Couldn't copy that bar"); return; }
                var g = layout.Build((ulong)System.DateTime.Now.Ticks, true, out _);
                g.S.barName = b.name;
                _run.Visiting = null; _run.LoadGame(g); ShowVisitBanner();
                Flash("Copied into your sandbox. Make it your own.");
            }, "btn-small"));
            row.Add(Btn("Leave", () => { _run.Visiting = null; ShowVisitBanner(); _run.QuitToTitle(); }, "btn-small"));
            _visitBanner.Add(row);
        }

        void ShowScenarios()
        {
            var m = Modal("Scenarios", "Short challenges with a deadline. Each one starts a fresh bar.");
            foreach (var sc in Scenarios.All)
            {
                var id = sc.Id;
                var b = Btn("", () => _run.NewScenario(id), "option");
                b.Add(Lbl($"{sc.Name}  ({sc.Days} days)", "option-label"));
                b.Add(Lbl(sc.Blurb, "option-detail"));
                var goal = Lbl("Goal: " + sc.GoalText, "option-detail");
                goal.style.color = new Color(1f, 0.82f, 0.4f);
                b.Add(goal);
                m.Add(b);
            }
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        void ShowHelp(bool fromTitle)
        {
            var m = Modal("How to play", null, true);
            void H(string head, string text) { m.Add(Lbl(head, "section")); m.Add(Lbl(text, "body")); }
            H("THE DAY", "Each day has a PREP phase (time stands still: build, set prices, hire, book events) and a SERVICE phase (6pm to midnight, in real time). Then you read the nightly report and do it all again.");
            H("BUILDING", "Open the Build tab, pick an item and click the floor to place it. R rotates. Click a placed item to move, rotate or sell it. Customers must be able to reach the bar, seats, toilets and games.");
            H("VIBE", "Everything you choose (furniture, floor, walls, music, lighting, prices) shapes your bar's Vibe across five axes. Each type of customer has a Vibe they love. Collect enough matching items to get a theme recognised.");
            H("SERVICE", "Watch people come in, queue, drink and chat. Click spills, blocked toilets and rowdy customers (red !) to deal with them. Orange ? means someone is unhappy; green + means they love it. Click anyone to see what they're thinking. Use Happy Hour, Help behind the bar and Emergency delivery when it gets hectic.");
            H("GROWING", "Good nights earn good BarHopper reviews, which build reputation and bring bigger crowds and better staff. Book quizzes, comedy and open mic nights, keep regulars happy, and work through Maggie's goals.");
            H("MODES", "Career is the full story from your first night. Scenarios are short challenges with a deadline. Sandbox gives you unlimited cash to build the bar of your dreams.");
            H("THE MODEL", "Your bar is a little scale model on its plinth. In the day it sits in a bright studio; when the doors open the lights go down and the bar glows. The soft blur at the top and bottom of the screen is the miniature lens: turn it off in the menu if you prefer.");
            H("CONTROLS", "Drag or WASD to pan, scroll or pinch to zoom, Q/E to rotate the view. Space pauses service, 1/2/3 change speed. Ctrl+Z undoes building. Enter moves on from the nightly report. H hides the interface for photos.");
            m.Add(Btn("Close", () => { if (fromTitle) ShowTitle(); else CloseOverlay(); }, "btn-primary", "option"));
        }

        void ShowShortcuts()
        {
            var m = Modal("Keyboard shortcuts", null);
            (string key, string what)[] keys =
            {
                ("W A S D / arrows", "Pan the camera"),
                ("Q / E", "Rotate the view"),
                ("Mouse wheel", "Zoom"),
                ("R", "Rotate the selected item"),
                ("Delete / Backspace", "Sell the selected item"),
                ("Ctrl+Z / Ctrl+Y", "Undo / redo building"),
                ("Space", "Pause or resume service"),
                ("1 / 2 / 3", "Service speed 1x / 2x / 4x"),
                ("1 to 8", "Open a tab while preparing (Shift+1 to 8 during service)"),
                ("Enter", "Next day (from the report)"),
                ("H", "Hide the interface (photo mode)"),
                ("Esc", "Cancel placing or close the side panel"),
            };
            foreach (var (key, what) in keys) m.Add(Row(Lbl(key, "card-title"), Spacer(), Lbl(what, "body")));
            m.Add(Btn("Back", () => ShowPause(), "btn-primary", "option"));
        }

        void ShowPause()
        {
            var m = Modal("Paused", null);
            bool wasPaused = _run.Paused;
            _run.Paused = true;
            m.Add(Btn("Resume", () => { _run.Paused = wasPaused; CloseOverlay(); }, "btn-primary", "option"));
            m.Add(Btn("How to play", () => ShowHelp(false), "option"));
            if (G != null && (G.S.mode == 0 || G.S.mode == 1)) m.Add(Btn("Share my bar with other players", () => ShareMyBar(), "option"));
            m.Add(Btn(_run.Audio.Muted ? "Sound: OFF" : "Sound: ON", () => { _run.Audio.Muted = !_run.Audio.Muted; ShowPause(); }, "option"));
            m.Add(Btn(_doc.panelSettings.scale > 1.01f ? "Text size: LARGE" : "Text size: normal", () => { SetLargeText(_doc.panelSettings.scale <= 1.01f); ShowPause(); }, "option"));
            m.Add(Btn(_run.Blur.Enabled ? "Miniature blur: ON" : "Miniature blur: OFF", () => { _run.SetBlur(!_run.Blur.Enabled); ShowPause(); }, "option"));
            m.Add(Btn(WorldView.CharView.StopMotion ? "Stop-motion figures: ON" : "Stop-motion figures: OFF", () =>
            {
                WorldView.CharView.StopMotion = !WorldView.CharView.StopMotion;
                PlayerPrefs.SetInt("loab_stopmo", WorldView.CharView.StopMotion ? 1 : 0);
                ShowPause();
            }, "option"));
            m.Add(Btn(_run.Pace < 0.99f ? "Night length: 10 minutes" : "Night length: 6 minutes", () =>
            {
                _run.Pace = _run.Pace < 0.99f ? 1f : 0.6f;
                PlayerPrefs.SetInt("loab_long_nights", _run.Pace < 0.99f ? 1 : 0);
                ShowPause();
            }, "option"));
            m.Add(Btn(ColourBlind ? "Colour-blind friendly colours: ON" : "Colour-blind friendly colours: OFF", () => { SetColourBlind(!ColourBlind); ShowPause(); }, "option"));
            m.Add(Btn("Keyboard shortcuts", () => ShowShortcuts(), "option"));
            m.Add(Btn(G.Phase == Phase.Service ? "Quit to title (abandons tonight)" : "Save and quit to title", () => _run.QuitToTitle(), "option"));
            if (G.Phase == Phase.Service) m.Add(Lbl("Your progress is saved at the start of each day.", "hint"));
        }

        // =====================================================================================
        //  Director cards
        // =====================================================================================

        public void ShowCard()
        {
            if (G.S.pendingCard == "loan") { ShowLoan(); return; }
            var card = Director.Get(G.S.pendingCard);
            if (card == null) { G.S.pendingCard = null; return; }
            HideMentor(true);
            var m = Modal(card.Title, card.Format != null ? card.Format(G) : card.Text);
            _overlayKind = "card";
            for (int i = 0; i < card.Options.Count; i++)
            {
                int idx = i;
                var o = card.Options[i];
                var b = Btn("", () =>
                {
                    bool ceremony = card.Id == "awards" && idx == 0;
                    var err = G.ChooseCard(idx);
                    if (err != null) { Flash(err); return; }
                    _run.Audio.Play("click");
                    if (ceremony) { ShowCeremony(); return; } // the Bar of the Year night (stretch goal S7)
                    if (G.Phase == Phase.GameOver) { _run.Save(); ShowGameOver(); return; } // sold up (the buy-out offer)
                    CloseOverlay();
                    Tip("card");
                    MarkDirty();
                }, "option", i == 0 ? "btn-primary" : "btn");
                b.Add(Lbl(o.Label, "option-label"));
                b.Add(Lbl(o.Detail, "option-detail"));
                var why = o.CanChoose?.Invoke(G);
                if (why != null) { b.SetEnabled(false); b.Add(Lbl(why, "option-detail")); }
                m.Add(b);
            }
        }

        // ---- The Bar of the Year ceremony (stretch goal S7): nominees, a drumroll and the envelope ----
        static readonly string[] RivalBars = { "The Gilded Lily", "Hops & Glory", "The Velvet Fox", "Barrel & Bone", "The Night Owl", "Copper & Cask", "The Rusty Anchor", "Salt & Smoke", "The Lantern Rooms", "Ginger's" };

        void ShowCeremony()
        {
            var s = G.S;
            int score = s.GetFlag("awards_score");
            int needed = Rivals.AwardsNeeded(s);
            bool won = score >= needed;
            var rng = new System.Random((int)(s.seed % 100000) + s.day);
            var rivals = RivalBars.Where(n => n != s.rival?.name).OrderBy(_ => rng.Next()).Take(3).ToList();
            if (Rivals.Active(s)) rivals[0] = s.rival.name; // the bar across the road is always in the running (S1)
            var nominees = new List<string>(rivals) { s.barName };
            nominees = nominees.OrderBy(_ => rng.Next()).ToList();
            string winner = won ? s.barName : rivals[0];

            var m = Modal("The City Bar Awards", null);
            _overlayKind = "card";
            var col = El("col"); col.style.alignItems = Align.Center;
            m.Add(col);
            var sub = Lbl("Bar of the Year", "section"); col.Add(sub);
            var steps = new List<(long at, System.Action act)>();
            void At(long ms, System.Action a) => steps.Add((ms, a));
            At(0, () => _run.Audio.Play("bell"));
            At(900, () => col.Add(Lbl("The nominees are...", "body")));
            for (int i = 0; i < nominees.Count; i++)
            {
                string n = nominees[i];
                At(1700 + i * 700, () => { var l = Lbl(n, "card-title"); if (n == s.barName) l.AddToClassList("good-text"); col.Add(l); _run.Audio.Play("click"); });
            }
            long envelope = 1700 + nominees.Count * 700 + 400;
            At(envelope, () => { col.Add(Lbl("And the winner is...", "body")); _run.Audio.Play("drumroll", 0.7f); });
            At(envelope + 2300, () =>
            {
                var big = Lbl(winner, "big-num"); big.style.fontSize = 30; big.style.color = new Color(1f, 0.82f, 0.4f);
                col.Add(big);
                if (won) { _run.Audio.Play("fanfare", 0.6f); _run.Audio.Play("cheer", 0.8f); Confetti(m); }
                else _run.Audio.Play("applause", 0.6f);
            });
            At(envelope + 3300, () =>
            {
                col.Add(Lbl(won ? "Maggie, in tears at your table: \"Thirty years I ran that bar and never got near this. Go and get it, love.\""
                                : $"Not this year. The judges scored you {score}; you needed {needed}. Maggie squeezes your arm: \"Next summer.\"", "body"));
                var back = Btn("Back to the bar", () => { CloseOverlay(); MarkDirty(); }, "btn-primary", "option");
                col.Add(back);
            });
            foreach (var (at, act) in steps) m.schedule.Execute(act).StartingIn(at);
        }

        // A burst of confetti over the ceremony card.
        void Confetti(VisualElement host)
        {
            uint[] cols = { 0xFFD166, 0xEF476F, 0x06D6A0, 0x118AB2, 0xF78C6B };
            var rng = new System.Random(7);
            for (int i = 0; i < 60; i++)
            {
                var p = new VisualElement { pickingMode = PickingMode.Ignore };
                p.style.position = Position.Absolute;
                p.style.width = 6; p.style.height = 10;
                p.style.backgroundColor = Col(cols[i % cols.Length]);
                float x = (float)rng.NextDouble() * 100f, speed = 120f + (float)rng.NextDouble() * 160f, spin = (float)rng.NextDouble() * 360f;
                p.style.left = Length.Percent(x); p.style.top = -12;
                host.Add(p);
                float y = -12, born = Time.unscaledTime;
                p.schedule.Execute(() =>
                {
                    float age = Time.unscaledTime - born;
                    y = -12 + age * speed;
                    p.style.top = y;
                    p.style.rotate = new Rotate(spin + age * 300f);
                    if (age > 3.5f) p.RemoveFromHierarchy();
                }).Every(16).Until(() => p.parent == null);
            }
        }

        void ShowLoan()
        {
            var m = Modal("The bank is calling", $"You're {Money(-G.S.cash)} overdrawn. The bank will offer one emergency loan: £3,000 now, repaid at £90 a night until £3,600 is paid back. Say no, and it's over.");
            var take = Btn("", () => { G.TakeEmergencyLoan(); _run.Save(); CloseOverlay(); MarkDirty(); }, "option", "btn-primary");
            take.Add(Lbl("Take the loan", "option-label")); take.Add(Lbl("A second chance. Don't waste it.", "option-detail"));
            m.Add(take);
            var no = Btn("", () => { G.S.bankrupt = true; G.Phase = Phase.GameOver; _run.Save(); ShowGameOver(); }, "option");
            no.Add(Lbl("Hand back the keys", "option-label")); no.Add(Lbl("Close the bar for good.", "option-detail"));
            m.Add(no);
        }

        // ---- Retiring and the Hall of Fame (long game) ----
        string _perk = "";
        [System.Serializable] sealed class HofEntry { public string bar, date, how; public int score, nights, trophies; }
        [System.Serializable] sealed class HofList { public System.Collections.Generic.List<HofEntry> list = new System.Collections.Generic.List<HofEntry>(); }

        System.Collections.Generic.List<HofEntry> HallOfFame()
        {
            try { var l = JsonUtility.FromJson<HofList>(PlayerPrefs.GetString("loab_hof", "")); if (l?.list != null) return l.list; } catch { }
            return new System.Collections.Generic.List<HofEntry>();
        }

        void AddToHallOfFame(GameState s, int score)
        {
            if (s.GetFlag("hof_added") > 0) return;
            s.SetFlag("hof_added", 1);
            var l = new HofList { list = HallOfFame() };
            l.list.Add(new HofEntry { bar = s.barName, date = System.DateTime.Now.ToString("d MMM yyyy"), how = s.GetFlag("buyout") > 0 ? $"sold for £{s.GetFlag("buyout"):#,0}" : "retired", score = score, nights = s.stats.nights, trophies = s.trophies.Count });
            l.list.Sort((a, b) => b.score.CompareTo(a.score));
            if (l.list.Count > 10) l.list.RemoveRange(10, l.list.Count - 10);
            PlayerPrefs.SetString("loab_hof", JsonUtility.ToJson(l)); PlayerPrefs.Save();
        }

        void ShowRetirement()
        {
            var s = G.S;
            int score = s.GetFlag("retire_score") > 0 ? s.GetFlag("retire_score") : Legacy.Score(s);
            AddToHallOfFame(s, score);
            var st = s.stats;
            var m = Modal(s.GetFlag("buyout") > 0 ? "Sold!" : "Time to hang up the bar towel",
                $"After {st.nights:#,0} nights, {s.barName} " + (s.GetFlag("buyout") > 0 ? $"belongs to a brewery now, and £{s.GetFlag("buyout"):#,0} belongs to you." : "is in someone else's hands.")
                + $" You served {st.customers:#,0} customers, made {Money(st.profit)} profit, won {s.trophies.Count} trophies and left with a reputation of {s.reputation:0}.");
            var big = Lbl($"CAREER SCORE: {score:#,0}", "big-num"); big.style.fontSize = 26; big.AddToClassList("good-text");
            m.Add(big);
            m.Add(Lbl("HALL OF FAME", "section"));
            int rank = 1;
            foreach (var e in HallOfFame())
            {
                bool me = e.bar == s.barName && e.score == score;
                m.Add(HofRow(rank++, e, me));
            }
            // The shared Hall of Fame (long game, option 9): every arcade player's retired careers.
            m.Add(Lbl("ARCADE HALL OF FAME", "section"));
            var world = El("col"); m.Add(world);
            string detail = $"{s.barName}: {st.nights} nights, {s.trophies.Count} trophies" + (s.GetFlag("buyout") > 0 ? ", sold" : ", retired");
            void Post()
            {
                world.Clear(); world.Add(Lbl("Posting your score...", "card-sub"));
                LoabBoard.Submit("halloffame", score, detail, r => { FillBoard(world, r, true); if (r.error == null) _run.Audio.Play("coin", 0.5f); });
            }
            if (LoabBoard.SignedIn && s.GetFlag("hof_posted") == 0) { s.SetFlag("hof_posted", 1); Post(); }
            else if (LoabBoard.SignedIn) LoabBoard.Fetch("halloffame", r => FillBoard(world, r, true));
            else
            {
                world.Add(Lbl("Sign in to the arcade to put this career on the shared Hall of Fame.", "card-sub"));
                world.Add(Row(Btn("Sign in", () => LoabBoard.SignIn(), "btn-small"), Btn("I've signed in: post it", () => { if (LoabBoard.SignedIn) { s.SetFlag("hof_posted", 1); Post(); } else Flash("Not signed in yet"); }, "btn-small")));
            }
            m.Add(Btn("Start a new career, with a legacy", () => { _run.DeleteSave(); ShowNewCareer(); }, "btn-primary", "option"));
            m.Add(Btn("Back to title", () => { _run.DeleteSave(); ShowTitle(); }, "option"));
        }

        /// One Hall of Fame line: rank, bar and score on top, the details underneath (so the score never gets cut off).
        VisualElement HofRow(int rank, HofEntry e, bool me)
        {
            var col = El("col");
            col.Add(Row(Lbl($"{rank}.", "card-sub"), Lbl(e.bar, me ? "card-title" : "body"), Spacer(), Lbl($"{e.score:#,0}", me ? "card-title" : "body")));
            col.Add(Lbl($"{e.how}, {e.nights} nights, {e.trophies} trophies, {e.date}", "card-sub"));
            return col;
        }

        void ShowHallOfFame()
        {
            var m = Modal("Hall of Fame", "Retired careers and their scores. Retire from the Money tab once you've run a bar for four weeks, or sell up when a brewery makes an offer.");
            m.Add(Lbl("YOUR CAREERS", "section"));
            var mine = HallOfFame();
            if (mine.Count == 0) m.Add(Lbl("No retired careers yet.", "card-sub"));
            int rank = 1;
            foreach (var e in mine) m.Add(HofRow(rank++, e, false));
            m.Add(Lbl("ARCADE HALL OF FAME", "section"));
            var world = El("col"); m.Add(world);
            world.Add(Lbl("Loading...", "card-sub"));
            LoabBoard.Fetch("halloffame", r => FillBoard(world, r));
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        void ConfirmRetire()
        {
            var m = Modal("Retire?", $"Hand over the keys to {G.S.barName} and end this career. You'll get a career score for the Hall of Fame, and your next career can carry one thing over.");
            m.Add(Lbl($"Your score if you retire now: {Legacy.Score(G.S):#,0}", "card-title"));
            m.Add(Btn("Retire", () => { Legacy.Retire(G, 0); _run.Save(); ShowGameOver(); }, "btn-primary", "option"));
            m.Add(Btn("Not yet", () => CloseOverlay(), "option"));
        }

        public void ShowGameOver()
        {
            var s = G.S;
            if (s.retired) { ShowRetirement(); return; }
            var m = Modal("Last orders", $"{s.barName} has closed its doors after {s.day + 1} nights. You served {s.history.Sum(h => h.customers):#,0} customers and earned {s.reviewCount} reviews along the way. Every great landlord has a failed bar somewhere in their past.");
            m.Add(Btn("Start a new career", () => { _run.DeleteSave(); ShowNewCareer(); }, "btn-primary", "option"));
            m.Add(Btn("Back to title", () => { _run.DeleteSave(); ShowTitle(); }, "option"));
        }

        // =====================================================================================
        //  Nightly report
        // =====================================================================================

        // Tonight's verdict (task L5): the best thing, the biggest problem and what to do about it.
        VisualElement VerdictCard(NightRecord n)
        {
            if (string.IsNullOrEmpty(n.highlight) && string.IsNullOrEmpty(n.problem)) return null;
            var c = El("card");
            c.Add(Lbl("TONIGHT'S VERDICT", "section"));
            if (!string.IsNullOrEmpty(n.highlight))
            {
                var good = Lbl("Best: " + n.highlight, "body", "good-text");
                c.Add(good);
            }
            if (!string.IsNullOrEmpty(n.problem))
            {
                var bad = Lbl("Problem: " + n.problem, "body", "bad-text");
                c.Add(bad);
                if (!string.IsNullOrEmpty(n.fix)) c.Add(Lbl($"{Mentor.Name}: \"{n.fix}\"", "card-sub"));
            }
            return c;
        }

        // A small bar chart of recent nights, newest on the right, with tonight's value.
        VisualElement TrendRow(string label, System.Collections.Generic.List<float> values, uint color, string now)
        {
            var row = Row();
            var name = Lbl(label, "slider-label");
            name.style.width = 90;
            row.Add(name);
            var bars = Row();
            bars.style.alignItems = Align.FlexEnd;
            bars.style.height = 22;
            bars.style.flexGrow = 1;
            float max = Mathf.Max(0.0001f, values.Max());
            for (int i = 0; i < values.Count; i++)
            {
                var b = new VisualElement();
                b.style.width = 10;
                b.style.marginRight = 3;
                b.style.height = Mathf.Max(2f, 22f * Mathf.Max(0, values[i]) / max);
                b.style.backgroundColor = Col(color);
                b.style.opacity = i == values.Count - 1 ? 1f : 0.55f;
                b.tooltip = values[i].ToString("0.#");
                bars.Add(b);
            }
            row.Add(bars);
            var v = Lbl(now, "card-sub");
            v.style.width = 64;
            v.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(v);
            return row;
        }

        // Sunday's report: where the week's money went (task T6).
        VisualElement WeeklyStatementCard(GameState s)
        {
            var w = Economy.LastWeek(s);
            var c = El("card");
            c.Add(Lbl("WEEKLY STATEMENT", "section"));
            void Line(string label, float amount, bool cost)
            {
                if (cost && amount < 0.5f) return;
                var r = Row(Lbl(label, "body"), Spacer(), Lbl(cost ? "-" + Money(amount) : Money(amount), "body"));
                c.Add(r);
            }
            Line("Takings", w.Takings, false);
            if (w.Side > 0.5f) Line("  of which food, trade, hire and rooms", w.Side, false);
            Line("Drinks from suppliers", w.Drinks, true);
            Line("Wages", w.Wages, true);
            Line("Rent", w.Rent, true);
            Line("Utilities", w.Utilities, true);
            Line("Running the garden and builds", w.Builds, true);
            Line("Loan repayments", w.Loan, true);
            Line("Other (fines, emergency deliveries, the dog)", w.Other, true);
            var total = Lbl(Money(w.Profit), "card-title");
            total.AddToClassList(w.Profit >= 0 ? "cash" : "neg");
            c.Add(Row(Lbl($"Profit over {w.Nights} nights", "card-title"), Spacer(), total));
            if (w.HasPrev)
            {
                float diff = w.Profit - w.PrevProfit;
                c.Add(Lbl(diff >= 0 ? $"Up {Money(diff)} on last week." : $"Down {Money(-diff)} on last week.", "card-sub"));
            }
            if (w.BestNightDay >= 0)
                c.Add(Lbl($"{w.Customers:#,0} customers this week. Best night: {Content.DayNames[w.BestNightDay % 7]} ({Money(w.BestNightTakings)}). {s.regulars.Count} regulars.", "card-sub"));
            var ahead = s.events.Where(e => e.day > s.day && e.day <= s.day + 7).OrderBy(e => e.day).ToList();
            string coming = ahead.Count > 0
                ? "Coming up: " + string.Join(", ", ahead.Select(e => $"{Economy.EventName(e.kind)} on {Content.DayNames[e.day % 7]}"))
                : "Nothing booked for next week yet. Events build regulars.";
            if (s.residencyDay >= 0) coming += $" Residency every {Content.DayNames[s.residencyDay]}.";
            c.Add(Lbl(coming, "card-sub"));
            c.Add(Lbl("Rent is paid on Sunday nights, so Sunday's own profit often looks low.", "hint"));
            return c;
        }

        public void ShowReport()
        {
            var n = G.LastNight;
            if (n == null) return;
            var s = G.S;
            var m = Modal($"{Content.DayNames[n.day % 7]} night at {s.barName}", null, true);
            _run.Audio.Play(n.profit > 0 ? "fanfare" : "error", 0.4f);

            if (s.pendingCard != "loan")
            {
                var quick = Row(Lbl($"{s.weather}  -  {Content.Seasons[s.Season]}, week {s.Week}", "hint"), Spacer(), (G.IsDaily && s.scenarioResult == 1 ? Btn("Back to title", () => { _run.NextDay(); ShowTitle(); }, "btn-primary") : Btn("Next day (Enter)", () => _run.NextDay(), "btn-primary")));
                m.Add(quick);
            }
            var kpis = Row();
            kpis.Add(Kpi(n.customers.ToString(), "customers"));
            kpis.Add(Kpi(n.servedDrinks.ToString(), "drinks served"));
            kpis.Add(Kpi(Money(n.takings), "takings"));
            var profit = Kpi(Money(n.profit), "profit");
            profit.Q<Label>().AddToClassList(n.profit >= 0 ? "cash" : "neg");
            kpis.Add(profit);
            kpis.Add(Kpi($"{n.satisfaction:0}%", "satisfaction"));
            var rt = Kpi($"{s.rating:0.0}", "BarHopper");
            rt.Q<Label>().AddToClassList("stars");
            kpis.Add(rt);
            m.Add(kpis);

            var cols = Row();
            cols.style.alignItems = Align.FlexStart;
            var left = El("col"); left.style.width = Length.Percent(50); left.style.paddingRight = 10;
            var right = El("col"); right.style.width = Length.Percent(50);
            cols.Add(left); cols.Add(right);
            m.Add(cols);

            var sc = G.Scenario;
            if (sc != null && G.ScenarioJustEnded && G.IsDaily) left.Add(DailyResultCard(n));
            else if (sc != null && G.ScenarioJustEnded)
            {
                var c = El("card");
                bool won = s.scenarioResult == 1;
                var head = Lbl(won ? $"SCENARIO COMPLETE: {sc.Name}!" : $"OUT OF TIME: {sc.Name}", "big-num");
                head.style.fontSize = 22;
                head.AddToClassList(won ? "good-text" : "bad-text");
                c.Add(head);
                c.Add(Lbl(won ? $"Done in {G.ScenarioDay + 1} of {sc.Days} days. You can keep running the bar, or head back to the title for another challenge."
                              : $"{sc.Progress(G)}. Close, but the deadline has passed. Keep playing for fun, or try again.", "body"));
                // Move on to the next morning first, so the result is saved.
                c.Add(Row(Btn("Back to title", () => { _run.NextDay(); ShowTitle(); }, "btn-small"), Btn("Try another scenario", () => { _run.NextDay(); ShowScenarios(); }, "btn-small")));
                left.Add(c);
                if (won) _run.Audio.Play("cheer", 0.8f);
            }
            var verdict = VerdictCard(n);
            if (verdict != null) left.Add(verdict);
            if (n.rent > 0) left.Add(WeeklyStatementCard(s));
            if (G.GoalsDoneLastNight.Count > 0)
            {
                left.Add(Lbl("GOALS COMPLETE", "section"));
                foreach (var gi in G.GoalsDoneLastNight)
                {
                    var g = Goals.Career[int.Parse(gi)];
                    var c = El("card");
                    c.Add(Lbl($"{g.Text}" + (g.Reward > 0 ? $"   +£{g.Reward}" : ""), "card-title"));
                    c.Add(Lbl($"{Mentor.Name}: \"{g.Mentor}\"", "card-sub"));
                    left.Add(c);
                }
            }
            if (n.eventName != null)
            {
                left.Add(Lbl("EVENT", "section"));
                left.Add(Lbl($"{n.eventName}: {n.eventOutcome}", "body"));
            }
            left.Add(Lbl("WHAT PEOPLE THOUGHT", "section"));
            if (n.thoughts.Count == 0) left.Add(Lbl("Nobody came, so nobody thought anything.", "hint"));
            foreach (var t in n.thoughts) left.Add(Lbl("- " + t, "body"));
            if (n.moments.Count > 0)
            {
                left.Add(Lbl("MOMENTS", "section"));
                foreach (var mo in n.moments.Take(8)) left.Add(Lbl("- " + mo, "body"));
            }
            if (n.stockOuts.Count > 0) left.Add(Lbl("Ran out of: " + string.Join(", ", n.stockOuts), "chip-bad"));
            if (n.turnedAway > 0) left.Add(Lbl($"{n.turnedAway} people were turned away because you were full.", "chip-bad"));

            right.Add(Lbl("MONEY", "section"));
            void Line(string a, float v, bool hideZero = false) { if (hideZero && Mathf.Abs(v) < 0.5f) return; var r = Row(Lbl(a, "body"), Spacer(), Lbl(Money(v), "body")); r.style.marginBottom = -6; right.Add(r); }
            Line("Takings at the bar (inc. tickets)", n.takings - n.sideIncome);
            Line("Food, trade, hire and rooms", n.sideIncome, true);
            Line("Cost of drinks and food", -n.cogs);
            Line("Wages", -n.wages);
            Line("Rent (weekly)", -n.rent, true);
            Line("Utilities", -n.utilities, true);
            Line("Running the garden and builds", -n.buildUpkeep, true);
            Line("Loan repayment", -n.loan, true);
            Line("Other", -n.other, true);
            float unexplained = n.costs - n.cogs - n.wages - n.rent - n.utilities - n.buildUpkeep - n.loan - n.other;
            Line("Bills", -unexplained, true); // nights saved before the breakdown existed
            Line("Profit", n.profit);

            var recent = s.history.Skip(Mathf.Max(0, s.history.Count - 7)).ToList();
            if (recent.Count >= 2)
            {
                right.Add(Lbl("LAST 7 NIGHTS", "section"));
                right.Add(TrendRow("Takings", recent.Select(h => h.takings).ToList(), 0x4cc9f0, Money(n.takings)));
                right.Add(TrendRow("Customers", recent.Select(h => (float)h.customers).ToList(), 0xffd166, n.customers.ToString()));
                right.Add(TrendRow("Satisfaction", recent.Select(h => h.satisfaction).ToList(), 0x6ee7a8, $"{n.satisfaction:0}%"));
                right.Add(TrendRow("Rating", recent.Select(h => h.rating).ToList(), 0xff9f1c, $"{n.rating:0.0}"));
            }

            right.Add(Lbl("WHO CAME", "section"));
            if (n.segCounts.Count > 0 && n.customers > 0)
            {
                for (int i = 0; i < n.segCounts.Count && i < Content.Segments.Count; i++)
                {
                    var d = Content.Segments[i];
                    var cnt = Lbl($"{n.segCounts[i]}", "card-sub"); cnt.style.width = 30; cnt.style.unityTextAlign = TextAnchor.MiddleRight;
                    right.Add(Row(Lbl(d.Plural, "row-label"), Bar(n.segCounts[i] / (float)Mathf.Max(1, n.customers), Col(d.Color)), cnt));
                }
            }
            right.Add(Lbl("NEW REVIEWS ON BARHOPPER", "section"));
            if (n.reviews.Count == 0) right.Add(Lbl("No new reviews tonight.", "hint"));
            foreach (var r in n.reviews.Take(6)) right.Add(ReviewCard(r));

            if (s.tags.Count > 0)
            {
                var tags = Row(); tags.AddToClassList("wrap");
                foreach (var t in s.tags) tags.Add(Lbl(t, "chip", IsBadTag(t) ? "chip-bad" : "chip-good"));
                right.Add(Lbl("YOUR REPUTATION TAGS", "section"));
                right.Add(tags);
            }

            var next = G.IsDaily && s.scenarioResult == 1 ? Btn("Back to title", () => { _run.NextDay(); ShowTitle(); }, "btn-primary", "option")
                : Btn(s.pendingCard == "loan" ? "Talk to the bank" : $"Next day: {Content.DayNames[(n.day + 1) % 7]}", () => { _run.NextDay(); }, "btn-primary", "option");
            next.style.marginTop = 12;
            m.Add(next);
            Tip("report");
        }

        static bool IsBadTag(string t) => Economy.IsBadTag(t);

        VisualElement Kpi(string value, string label)
        {
            var k = El("card", "kpi");
            k.Add(Lbl(value, "big-num"));
            k.Add(Lbl(label, "stat-label"));
            return k;
        }

        VisualElement ReviewCard(Review r)
        {
            var c = El("card", "review");
            var head = Row(Lbl(Stars(r.stars), "stars"), Lbl($"  {r.author}  -  {r.segment}", "review-head"));
            c.Add(head);
            c.Add(Lbl(r.text, "review-text"));
            return c;
        }
    }
}
