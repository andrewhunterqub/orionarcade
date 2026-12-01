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
            SetOpenButton("START SERVICE", () => { _run.OpenUp(); if (G.IsOpen) CloseSide(); MarkDirty(); });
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
            UpdateHandsOn(G);
            ShowGoal(G, "Every goal done. Chase that third star.");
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

        void BuildTab()
        {
            BuildPanel(G, _run, new[] { "Seating", "The pass", "Kitchen", "Decor", "Lighting", "Toilets", "Stage & Music" }, "You can't build during service. Plan for tomorrow.");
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
            StaffPanel(G, "Chefs cook (one per range at a time), waiters seat, take orders, run plates and bring the bill, the porter washes up and keeps the kitchen moving.");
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
            Add(TrophyButton(G));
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
            Add(Lbl("MENU ENGINEERING", "section"));
            Add(Lbl("Each dish against the rest of its course: how often it's ordered (a running average) and what it makes over its ingredients.", "hint"));
            string[] what = { "Star: popular and profitable. Keep it.", "Plough horse: popular but earns little. Try a little more on the price.", "Puzzle: earns well but few order it. Worth pushing.", "Dog: unpopular and earns little. Think about dropping it." };
            string[] cls = { "good-text", null, null, "bad-text" };
            foreach (var (m, d, c, margin) in G.MenuEngineering())
            {
                var card = El("card");
                card.Add(Row(Lbl(d.Name, "card-title"), Lbl("  " + RestContent.CourseNames[(int)d.Course], "card-sub"), Spacer(), Lbl($"{m.soldAvg:0.0} a day, {Money(margin)} each", "price")));
                card.Add(Lbl(what[(int)c], "card-sub", cls[(int)c]));
                Add(card);
            }
        }

        // =====================================================================================

        public void ShowTitle()
        {
            TitleScreen("Let's Open A Restaurant!", "Take over a tired neighbourhood bistro. Seat them, feed them,\nand win a star in the City Food Guide.", _run, _run.Continue, "New restaurant", ShowNew, ShowHelp);
        }

        void ShowNew()
        {
            NewGameModal("A new restaurant", "Marlowe's has a kitchen at the back, a chef called Sol, a waiter called Jo and nine tables that have seen better days. The street's hungry. Make it the place to eat.", d => { _run.NewCareer(d); CloseOverlay(); ShowIntro(); }, ShowTitle);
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
            m.Add(SeriesHelp());
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        public void ShowReport(ServiceRecord r)
        {
            var m = Modal($"{RestContent.DayNames[r.day % 7]}, day {r.day + 1}: service over", null, true);
            var kpis = El("row", "wrap");
            void K(string big, string small, string cls = null) => Kpi(kpis, big, small, cls);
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
            Reviews(m, r.reviews);
            m.Add(Btn("Next day", () => { CloseOverlay(); _run.NextDay(); }, "btn-primary", "option"));
        }
    }
}
