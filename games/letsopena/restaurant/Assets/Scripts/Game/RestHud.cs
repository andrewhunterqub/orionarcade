using System;
using System.Linq;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Rest.Sim;
using UnityEngine;
using UnityEngine.UIElements;
using static Orion.LetsOpenA.UI.UiKit;

namespace Rest.Game
{
    /// The restaurant's UI (series task R1) on the engine's HudShell: tabs, the title and the service report.
    public sealed class RestHud : HudShell
    {
        readonly RestRunner _run;
        readonly Label _cash, _rating, _coversVal, _coversLbl, _guide;
        RestGame G => _run.G;

        public RestHud(RestRunner run) : base("UI/Restaurant", new[] { "Build", "Menu", "Staff", "Room", "Money" })
        {
            _run = run;
            _coversVal = AddStat(""); _coversLbl = (Label)_coversVal.parent.ElementAt(1);
            _guide = AddStat("food guide", "stars");
            _rating = AddStat("rating", "stars");
            _cash = AddStat("cash", "cash");
            AddTopButton("Menu", () => ShowTitle());
            foreach (var (label, mult) in new[] { ("1x", 1f), ("2x", 2f), ("4x", 4f) })
            {
                var m = mult;
                AddSpeed(label, () => { _run.Speed = m; MarkDirty(); });
            }
            AddSpeed("Skip to close", () => _run.SkipDay());
            SetOpenButton("START SERVICE", () => { var e = G.Open(); if (e != null) Flash(e); else { CloseSide(); _run.OnOpened(); } MarkDirty(); });
        }

        public void Update()
        {
            var s = G.S;
            _name.text = s.restName;
            _dayText.text = $"{RestContent.DayNames[s.DayOfWeek]}  -  Week {s.Week}, {RestContent.Seasons[s.Season]}  -  {s.weather}";
            _cash.text = Money(s.cash);
            _cash.EnableInClassList("neg", s.cash < 0);
            _rating.text = s.reviewCount == 0 ? "-" : $"{Stars(s.rating)} {s.rating:0.0}";
            _guide.text = s.guideStars == 0 ? "none yet" : new string('✦', s.guideStars);
            bool open = G.Phase == Phase.Open;
            _clock.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open)
            {
                var d = G.Day;
                _clock.text = d.Between ? "Afternoon" : G.Clock(Math.Min(d.Minute, RestContent.Close));
                _coversVal.text = (d.Rec.covers - d.Rec.walkouts).ToString(); _coversLbl.text = "covers today";
            }
            else { _coversVal.text = "~" + G.Expected(); _coversLbl.text = "covers expected"; }
            _openBtn.style.display = G.Phase == Phase.Prep ? DisplayStyle.Flex : DisplayStyle.None;
            _speedBox.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            int i = 0; foreach (var c in _speedBox.Children()) { if (i < 3) c.EnableInClassList("btn-on", Mathf.Approximately(_run.Speed, new[] { 1f, 2f, 4f }[i])); i++; }
            var goal = G.CurrentGoal;
            _goalText.text = goal != null ? goal.Text + (goal.Reward > 0 ? $"  (+{Money(goal.Reward)})" : "") : "Every goal done. Chase that third star.";
            UpdateShell(_run.Placing);
        }

        protected override void OnCloseSide() => _run.CancelPlace();

        protected override void FillTab(string t)
        {
            switch (t)
            {
                case "Build": BuildTab(); break;
                case "Menu": MenuTab(); break;
                case "Staff": StaffTab(); break;
                case "Room": RoomTab(); break;
                case "Money": MoneyTab(); break;
            }
        }

        string _buildCat = "Seating";
        void BuildTab()
        {
            Add(Lbl("Build", "side-title"));
            if (_run.SelectedUid != 0 && G.S.Item(_run.SelectedUid) is PlacedItem sel)
            {
                var d = Catalog.Item(sel.id);
                var card = El("card", "card-sel");
                card.Add(Lbl(d.Name, "card-title"));
                card.Add(Lbl(d.Blurb, "card-sub"));
                card.Add(Row(Btn("Move", () => _run.StartMove(sel.uid), "btn-small"), Btn("Rotate", () => { var e = G.Move(sel.uid, sel.x, sel.y, (sel.rot + 1) % 4); if (e != null) Flash(e); MarkDirty(); }, "btn-small"),
                    Btn($"Sell (+{Money(G.SellValue(sel))})", () => { var e = G.Sell(sel.uid); if (e != null) Flash(e); else _run.Deselect(); MarkDirty(); }, "btn-small", "btn-bad")));
                Add(card);
            }
            if (G.Phase == Phase.Open) Add(Lbl("You can't build during service. Plan for tomorrow.", "hint"));
            Add(Lbl("Pick something, then click the floor to place it. R or right-click rotates, Esc cancels.", "hint"));
            var row = El("row", "wrap");
            foreach (var c in new[] { "Seating", "The pass", "Kitchen", "Decor", "Lighting", "Toilets", "Stage & Music" })
            {
                if (!Catalog.Items.Exists(x => x.Category == c)) continue;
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
                bool unlocked = G.Unlocked(d);
                var card = El("card", "item-card");
                if (!unlocked) card.AddToClassList("card-locked");
                if (_run.PlaceId == d.Id) card.AddToClassList("card-sel");
                card.Add(Row(Lbl(d.Name, "card-title"), Spacer(), Lbl(unlocked ? Money(d.Cost) : $"Day {d.UnlockRep + 1}", "price")));
                if (d.Capacity > 0) card.Add(Lbl($"Seats {d.Capacity}" + (d.Comfort > 0 ? $"  -  comfort {d.Comfort}" : ""), "card-sub"));
                card.Add(Lbl(d.Blurb, "card-sub"));
                if (unlocked) card.RegisterCallback<ClickEvent>(_ => { _run.StartPlace(dd.Id); MarkDirty(); });
                card.style.width = Length.Percent(48); card.style.marginRight = Length.Percent(2);
                grid.Add(card);
            }
        }

        void MenuTab()
        {
            Add(Lbl("Menu", "side-title"));
            Add(Lbl("A short menu cooks faster; a dear one has to be worth it. Food lovers care about quality, families about price.", "hint"));
            for (int c = 0; c < 3; c++)
            {
                Add(Lbl(RestContent.CourseNames[c].ToUpperInvariant(), "section"));
                foreach (var m in G.S.menu)
                {
                    var d = RestContent.Dish(m.id);
                    if ((int)d.Course != c) continue;
                    var mm = m;
                    if (d.UnlockDay > G.S.day) { Add(Row(Lbl(d.Name, "drink-name"), Spacer(), Lbl($"from day {d.UnlockDay + 1}", "card-sub"))); continue; }
                    var on = Btn(m.on ? "On" : "Off", () => { mm.on = !mm.on; MarkDirty(); }, "btn-small", m.on ? "toggle-on" : "toggle-off");
                    var r = Row(on, Lbl(d.Name + (d.Veg ? " (v)" : ""), "drink-name"), Spacer(),
                        Btn("-", () => { mm.price = Mathf.Max(1f, Mathf.Round((mm.price - 0.5f) * 2f) / 2f); MarkDirty(); }, "btn-small"),
                        Lbl($"£{m.price:0.00}", "price"),
                        Btn("+", () => { mm.price = Mathf.Round((mm.price + 0.5f) * 2f) / 2f; MarkDirty(); }, "btn-small"));
                    r.AddToClassList("drink-row");
                    Add(r);
                    Add(Lbl($"costs £{d.Cost:0.00}  -  {d.Cook:0} min on the range  -  quality {d.Quality}  -  usual £{d.Price:0.00}" + (m.soldToday > 0 ? $"  -  {m.soldToday} sold today" : ""), "drink-meta"));
                }
            }
        }

        void StaffTab()
        {
            Add(Lbl("Staff", "side-title"));
            Add(Lbl($"Wages {Money(G.WagesPerDay())} a day. Chefs cook (one per range at a time), waiters seat, take orders, run plates and bring the bill, the porter washes up and keeps the kitchen moving.", "hint"));
            foreach (var m in G.S.staff)
            {
                var mm = m;
                var card = El("card");
                card.Add(Row(Lbl(m.name, "card-title"), Lbl("  " + Rest.Sim.Roles.Name(m.role), "card-sub"), Spacer(), Lbl(Money(m.wage) + "/day", "price")));
                card.Add(Row(Lbl("Skill", "row-label"), Bar(m.skill / 20f)));
                card.Add(Row(Spacer(), Btn("Let go", () => { var e = G.Fire(mm.uid); if (e != null) Flash(e); MarkDirty(); }, "btn-small", "btn-bad")));
                Add(card);
            }
            Add(Lbl("LOOKING FOR WORK", "section"));
            if (G.S.applicants.Count == 0) Add(Lbl("Nobody today. New faces tomorrow.", "hint"));
            foreach (var a in G.S.applicants)
            {
                var aa = a;
                var card = El("card");
                card.Add(Row(Lbl(a.name, "card-title"), Lbl("  " + Rest.Sim.Roles.Name(a.role), "card-sub"), Spacer(), Lbl(Money(a.wage) + "/day", "price")));
                card.Add(Row(Lbl("Skill", "row-label"), Bar(a.skill / 20f)));
                card.Add(Row(Spacer(), Btn("Hire", () => { var e = G.Hire(aa.uid); if (e != null) Flash(e); else Flash($"{aa.name} starts today.", true); MarkDirty(); }, "btn-small", "btn-good")));
                Add(card);
            }
        }

        void RoomTab()
        {
            var s = G.S;
            Add(Lbl("Your restaurant", "side-title"));
            var nameRow = Row(Lbl("Name", "slider-label"));
            var field = new TextField { value = s.restName, maxLength = 28 };
            field.style.flexGrow = 1;
            field.RegisterCallback<FocusInEvent>(_ => _run.TextFocused = true);
            field.RegisterCallback<FocusOutEvent>(_ => { _run.TextFocused = false; if (!string.IsNullOrWhiteSpace(field.value)) s.restName = field.value.Trim(); });
            nameRow.Add(field);
            Add(nameRow);
            Add(Lbl("INGREDIENTS", "section"));
            Add(Lbl("Better produce costs more and tastes better. The food guide notices.", "hint"));
            string[] pr = { "Basic", "Local", "Premium" };
            var prow = El("row", "wrap");
            for (int i = 0; i < 3; i++) { int ii = i; var b = Btn(pr[i], () => { s.produce = ii; MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.produce == i); prow.Add(b); }
            Add(prow);
            Add(Lbl("MUSIC", "section"));
            string[] mu = { "None", "Jazz", "Upbeat" };
            var mr = El("row", "wrap");
            for (int i = 0; i < 3; i++) { int ii = i; var b = Btn(mu[i], () => { s.music = ii; MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.music == i); mr.Add(b); }
            Add(mr);
            Add(Lbl("FLOOR", "section"));
            foreach (var f in Catalog.Floors) { var ff = f; var b = Btn($"{f.Name}" + (s.floor == f.Id ? "  (yours)" : f.Cost > 0 ? $"  {Money(f.Cost)}" : ""), () => { var e = G.SetFloor(ff.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.floor == f.Id); Add(b); }
            Add(Lbl("WALLS", "section"));
            foreach (var f in Catalog.Walls) { var ff = f; var b = Btn($"{f.Name}" + (s.wall == f.Id ? "  (yours)" : f.Cost > 0 ? $"  {Money(f.Cost)}" : ""), () => { var e = G.SetWall(ff.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.wall == f.Id); Add(b); }
            Add(Lbl("CLEANLINESS", "section"));
            Add(Row(Bar(s.cleanliness / 100f), Lbl($" {s.cleanliness:0}%", "card-sub")));
        }

        void MoneyTab()
        {
            var s = G.S;
            Add(Lbl("Money", "side-title"));
            Add(Lbl($"Rent {Money(RestGame.Rent)} a day, wages {Money(G.WagesPerDay())} a day. Each cover also costs about £3.50 to serve (linen, energy, breakages).", "hint"));
            if (s.history.Count == 0) { Add(Lbl("Run a service to see the books.", "hint")); return; }
            foreach (var r in Enumerable.Reverse(s.history).Take(10))
            {
                var card = El("card");
                card.Add(Row(Lbl($"{RestContent.DayNames[r.day % 7]}, day {r.day + 1}", "card-title"), Spacer(), Lbl((r.profit >= 0 ? "+" : "") + Money(r.profit), r.profit >= 0 ? "good-text" : "bad-text")));
                card.Add(Lbl($"{r.covers - r.walkouts} covers, {r.walkouts} walked out, {r.turnedAway} parties turned away  -  takings {Money(r.takings)}, costs {Money(r.cogs)}, wages {Money(r.wages)}, rent {Money(r.rent)}", "card-sub"));
                Add(card);
            }
            Add(Lbl("WHO KNOWS ABOUT YOU", "section"));
            for (int i = 0; i < RestContent.Crowds.Count; i++) Add(Row(Lbl(RestContent.Crowds[i].Plural, "row-label"), Bar(s.awareness[i])));
        }

        // =====================================================================================

        public void ShowTitle()
        {
            var col = Screen0();
            var grid = El("title-grid"); col.Add(grid);
            grid.Add(Lbl("Let's Open A Restaurant!", "title-logo"));
            grid.Add(Lbl("Take over a tired neighbourhood bistro. Seat them, feed them,\nand win a star in the City Food Guide.", "title-tag"));
            if (_run.HasSave) grid.Add(Btn("Continue", () => { if (_run.Continue()) CloseOverlay(); else Flash("Couldn't load your restaurant"); }, "btn-primary", "title-btn"));
            grid.Add(Btn("New restaurant", () => ShowNew(), _run.HasSave ? "btn" : "btn-primary", "title-btn"));
            grid.Add(Btn("How to play", () => ShowHelp(), "title-btn"));
            grid.Add(Lbl("Early access: an Orion Arcade original, in the Let's Open A... series. Progress saves in your browser.", "hint"));
            grid.Add(SeriesRow(GamePack.Current?.Slug));
        }

        void ShowNew()
        {
            var m = Modal("A new restaurant", "Marlowe's has a kitchen at the back, a chef called Sol, a waiter called Jo and nine tables that have seen better days. The street's hungry. Make it the place to eat.");
            string[] names = { "Relaxed (more cash)", "Standard", "Hard (less cash)" };
            for (int i = 0; i < 3; i++)
            {
                int ii = i;
                var o = Btn("", () => { _run.NewCareer(ii); CloseOverlay(); ShowIntro(); }, i == 1 ? "btn-primary" : "btn", "option");
                o.Add(Lbl(names[i], "option-label"));
                m.Add(o);
            }
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        void ShowIntro()
        {
            var m = Modal("Service!", "Lunch runs from 12 till 3, dinner from 6 till 10.\n\n" +
                "Parties wait at the door until a table that fits them is free. A waiter takes their order, the chef cooks each course on the range, and the waiter runs the plates from the pass. Then they eat, maybe order dessert, and pay.\n\n" +
                "Tips: one waiter can't do it all, so hire a second on the Staff tab. Candles and jazz win over couples. Families want space and fair prices.");
            m.Add(Btn("Let's cook", () => CloseOverlay(), "btn-primary", "option"));
        }

        void ShowHelp()
        {
            var m = Modal("How to play", "Drag to move the camera, scroll or pinch to zoom, Q and E to turn.\n\n" +
                "Each day has a lunch and a dinner service. Bigger parties need bigger tables; if nothing fits, they wait at the door, and if they wait too long they leave.\n\n" +
                "More chefs and ranges cook faster; more waiters take orders and run plates faster; a porter keeps the kitchen clean and quick. Better produce and skilled chefs make better food, and the City Food Guide visits unannounced.\n\n" +
                "Rent, wages and the cost of every cover are paid each day: watch the Money tab.");
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        public void ShowReport(ServiceRecord r)
        {
            var m = Modal($"{RestContent.DayNames[r.day % 7]}, day {r.day + 1}: service over", null, true);
            var kpis = El("row", "wrap");
            void K(string big, string small, string cls = null) { var k = El("kpi"); k.Add(Lbl(big, "big-num", cls)); k.Add(Lbl(small, "card-sub")); kpis.Add(k); }
            K((r.covers - r.walkouts).ToString(), "covers");
            K((r.walkouts + r.turnedAway).ToString(), "lost", r.walkouts + r.turnedAway > 5 ? "bad-text" : null);
            K(Money(r.takings), "takings");
            K((r.profit >= 0 ? "+" : "") + Money(r.profit), "profit", r.profit >= 0 ? "good-text" : "bad-text");
            K($"{r.foodScore:0}", "food score");
            K($"{r.satisfaction:0}%", "happiness");
            m.Add(kpis);
            m.Add(Lbl($"Takings {Money(r.takings)} - food, drink and running costs {Money(r.cogs)} - wages {Money(r.wages)} - rent {Money(r.rent)}", "card-sub"));
            if (r.best != null) m.Add(Lbl("Most ordered: " + r.best, "body"));
            if (r.worst != null) m.Add(Lbl("Biggest complaint: " + r.worst, "body"));
            foreach (var mo in r.moments) m.Add(Lbl(mo, "body", "good-text"));
            if (r.reviews.Count > 0)
            {
                m.Add(Lbl("REVIEWS", "section"));
                foreach (var rv in r.reviews.Take(4))
                {
                    var c = El("review");
                    c.Add(Lbl($"{Stars(rv.stars)}  {rv.author} ({rv.segment})", "review-head"));
                    c.Add(Lbl(rv.text, "review-text"));
                    m.Add(c);
                }
            }
            m.Add(Btn("Next day", () => { CloseOverlay(); _run.NextDay(); }, "btn-primary", "option"));
        }
    }
}
