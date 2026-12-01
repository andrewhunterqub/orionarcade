using System;
using System.Linq;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Shop.Sim;
using UnityEngine;
using UnityEngine.UIElements;
using static Orion.LetsOpenA.UI.UiKit;

namespace Shop.Game
{
    /// The shop's UI (series task G1) on the engine's HudShell: tabs (stock above all), the title and the day's report.
    public sealed class ShopHud : HudShell
    {
        readonly ShopRunner _run;
        readonly Label _cash, _rating, _coversVal, _coversLbl;
        ShopGame G => _run.G;

        public ShopHud(ShopRunner run) : base("UI/Shop", new[] { "Build", "Stock", "Staff", "Shop", "Money" })
        {
            _run = run;
            _coversVal = AddStat(""); _coversLbl = (Label)_coversVal.parent.ElementAt(1);
            _rating = AddStat("rating", "stars");
            _cash = AddStat("cash", "cash");
            AddTopButton("Menu", () => ShowTitle());
            foreach (var (label, mult) in new[] { ("1x", 1f), ("2x", 2f), ("4x", 4f) })
            {
                var m = mult;
                AddSpeed(label, () => { _run.Speed = m; MarkDirty(); });
            }
            AddSpeed("Skip to close", () => _run.SkipDay());
            SetOpenButton("OPEN UP", () => { _run.OpenUp(); if (G.IsOpen) CloseSide(); MarkDirty(); });
        }

        public void Update()
        {
            var s = G.S;
            _name.text = s.shopName;
            _dayText.text = $"{ShopContent.DayNames[s.DayOfWeek]}  -  Week {s.Week}, {ShopContent.Seasons[s.Season]}  -  {s.weather}";
            _cash.text = Money(s.cash);
            _cash.EnableInClassList("neg", s.cash < 0);
            _rating.text = s.reviewCount == 0 ? "-" : $"{Stars(s.rating)} {s.rating:0.0}";
            bool open = G.Phase == Phase.Open;
            _clock.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open)
            {
                var d = G.Day;
                _clock.text = G.Clock(Math.Min(d.Minute, ShopContent.Close));
                _coversVal.text = d.Rec.served.ToString(); _coversLbl.text = "served today";
            }
            else { _coversVal.text = "~" + G.Expected(); _coversLbl.text = "customers expected"; }
            _openBtn.style.display = G.Phase == Phase.Prep ? DisplayStyle.Flex : DisplayStyle.None;
            _speedBox.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            int i = 0; foreach (var c in _speedBox.Children()) { if (i < 3) c.EnableInClassList("btn-on", Mathf.Approximately(_run.Speed, new[] { 1f, 2f, 4f }[i])); i++; }
            UpdateHandsOn(G);
            ShowGoal(G, "Every goal done. Keep the shelves full and the queue moving.");
            UpdateShell(_run.Placing);
        }

        protected override void OnCloseSide() => _run.CancelPlace();

        protected override void FillTab(string t)
        {
            switch (t)
            {
                case "Build": BuildTab(); break;
                case "Stock": StockTab(); break;
                case "Staff": StaffTab(); break;
                case "Shop": ShopTab(); break;
                case "Money": MoneyTab(); break;
            }
        }

        void BuildTab()
        {
            BuildPanel(G, _run, new[] { "Tills", "Displays", "Decor", "Lighting" });
        }

        /// "Offer" on a range: puts it on special offer (one at a time); pressed again takes it off.
        Button OfferButton(string id)
        {
            bool on = G.S.offer == id;
            var b = Btn(on ? "On offer" : "Offer", () => { var e = G.SetOffer(on ? "" : id); if (e != null) Flash(e); MarkDirty(); }, "btn-small");
            b.EnableInClassList("btn-on", on);
            return b;
        }

        void StockTab()
        {
            var st = G.S;
            Add(Lbl("Stock", "side-title"));
            Add(Lbl("Set tomorrow's order for each range. It arrives first thing (by 10 without a shelf stacker) and you pay for it on delivery. Fresh things go off overnight. The markup is on top of what you pay.", "hint"));
            Add(Lbl(string.IsNullOrEmpty(G.S.offer) ? "Special offer: put one range on offer (a quarter off). It brings in more of the people who want it and fills their baskets, for less margin." : $"On offer: {ShopContent.Range(G.S.offer).Name}, a quarter off. More come in for it; you make less on each one.", "hint"));
            for (int f = 0; f < 4; f++)
            {
                var fix = (Fixture)f;
                int cap = ShopGame.Capacity(st, fix), used = 0, coming = 0;
                foreach (var l in st.stock) if (ShopContent.Range(l.id).Fixture == fix) { used += l.stock; coming += l.order; }
                Add(Lbl(ShopContent.FixtureNames[f].ToUpperInvariant(), "section"));
                Add(Row(Lbl($"{used} + {coming} ordered of {cap}", "row-label"), Bar(cap > 0 ? (used + coming) / (float)cap : 1f, used + coming > cap ? new Color(1f, 0.43f, 0.39f) : (Color?)null)));
                if (cap == 0) Add(Lbl($"No {ShopContent.FixtureNames[f].ToLowerInvariant()} yet: build one to sell these.", "hint"));
                foreach (var l in st.stock)
                {
                    var rd = ShopContent.Range(l.id);
                    if (rd.Fixture != fix) continue;
                    var ll = l;
                    if (rd.UnlockDay > st.day) { Add(Row(Lbl(rd.Name, "drink-name"), Spacer(), Lbl($"from day {rd.UnlockDay + 1}", "card-sub"))); continue; }
                    Add(Lbl(rd.Name, "drink-name"));
                    Add(Row(Lbl("Order", "card-sub"),
                        Btn("-", () => { ll.order = Math.Max(0, ll.order - 10); MarkDirty(); }, "btn-small"), Lbl($"{l.order,3}", "price"), Btn("+", () => { ll.order += 10; MarkDirty(); }, "btn-small"),
                        Spacer(), Lbl("Markup", "card-sub"),
                        Btn("-", () => { ll.markup = Mathf.Max(0f, Mathf.Round((ll.markup - 0.05f) * 20f) / 20f); MarkDirty(); }, "btn-small"), Lbl($"+{l.markup * 100:0}%", "price"), Btn("+", () => { ll.markup = Mathf.Round((ll.markup + 0.05f) * 20f) / 20f; MarkDirty(); }, "btn-small"),
                        Spacer(), OfferButton(ll.id)));
                    Add(Lbl($"{l.stock} on the shelves, costs £{rd.Cost:0.00}, sells at £{rd.Cost * (1f + l.markup):0.00}" + (G.S.offer == l.id ? $" (£{rd.Cost * (1f + l.markup) * ShopGame.OfferPrice:0.00} on offer)" : "") + (rd.Spoil > 0 ? $", {rd.Spoil * 100:0}% goes off overnight" : "") + (l.soldToday + l.missedToday > 0 ? $"  -  today: {l.soldToday} sold, {l.missedToday} wanted but gone" : ""), "drink-meta"));
                }
            }
        }

        void StaffTab()
        {
            StaffPanel(G, "Till staff work one till each, a shelf stacker gets the delivery out by opening time (otherwise it's 10am), security stops stock walking out of the door.");
        }

        void ShopTab()
        {
            var s = G.S;
            Add(Lbl("Your shop", "side-title"));
            var nameRow = Row(Lbl("Name", "slider-label"));
            var field = new TextField { value = s.shopName, maxLength = 28 };
            field.style.flexGrow = 1;
            field.RegisterCallback<FocusInEvent>(_ => _run.TextFocused = true);
            field.RegisterCallback<FocusOutEvent>(_ => { _run.TextFocused = false; if (!string.IsNullOrWhiteSpace(field.value)) s.shopName = field.value.Trim(); });
            nameRow.Add(field);
            Add(nameRow);
            Add(Lbl("FLOOR", "section"));
            foreach (var f in Catalog.Floors) { var ff = f; var b = Btn($"{f.Name}" + (s.floor == f.Id ? "  (yours)" : f.Cost > 0 ? $"  {Money(f.Cost)}" : ""), () => { var e = G.SetFloor(ff.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.floor == f.Id); Add(b); }
            Add(Lbl("WALLS", "section"));
            foreach (var f in Catalog.Walls) { var ff = f; var b = Btn($"{f.Name}" + (s.wall == f.Id ? "  (yours)" : f.Cost > 0 ? $"  {Money(f.Cost)}" : ""), () => { var e = G.SetWall(ff.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.wall == f.Id); Add(b); }
        }

        void MoneyTab()
        {
            var s = G.S;
            Add(Lbl("Money", "side-title"));
            Add(TrophyButton(G));
            Add(Lbl($"Rent {Money(ShopGame.Rent)} a day, wages {Money(G.WagesPerDay())} a day. Stock is paid for when it's delivered.", "hint"));
            if (s.history.Count == 0) { Add(Lbl("Open for a day to see the books.", "hint")); return; }
            foreach (var r in Enumerable.Reverse(s.history).Take(10))
            {
                var card = El("card");
                card.Add(Row(Lbl($"{ShopContent.DayNames[r.day % 7]}, day {r.day + 1}", "card-title"), Spacer(), Lbl((r.profit >= 0 ? "+" : "") + Money(r.profit), r.profit >= 0 ? "good-text" : "bad-text")));
                card.Add(Lbl($"{r.served} customers, {r.walkouts} walked out, {r.missed} items wanted but gone, {r.spoiled} spoiled, {r.stolen} stolen  -  takings {Money(r.takings)}, stock {Money(r.stockCost)}, wages {Money(r.wages)}, rent {Money(r.rent)}", "card-sub"));
                Add(card);
            }
            Add(Lbl("WHO KNOWS ABOUT YOU", "section"));
            for (int i = 0; i < ShopContent.Crowds.Count; i++) Add(Row(Lbl(ShopContent.Crowds[i].Plural, "row-label"), Bar(s.awareness[i])));
        }

        // =====================================================================================

        public void ShowTitle()
        {
            TitleScreen("Let's Open A Shop!", "Stock the shelves, fill the fridges and keep the queue moving.\nBe the corner shop everyone relies on.", _run, _run.Continue, "New shop", ShowNew, ShowHelp);
        }

        void ShowNew()
        {
            NewGameModal("A new shop", "Patel's Corner Shop: one till, four aisles, two fridges and a produce stand by the door. Asha will work the till. The street needs a shop that always has milk.", d => { _run.NewCareer(d); CloseOverlay(); ShowIntro(); }, ShowTitle);
        }

        void ShowIntro()
        {
            var m = Modal("Opening time", "The shop's open 8 till 8. Customers come in with a list, find each thing on the right shelf, fridge or stand, and queue at the till. If it's not there, they go without, and remember.\n\n" +
                "Every evening, set tomorrow's order on the Stock tab: enough to last the day, but fresh things go off overnight, and there's only so much room on your fixtures.\n\n" +
                "Tips: a shelf stacker gets the delivery out by opening time. A second till (and someone on it) stops the queue going out of the door.");
            m.Add(Btn("Open the shutters", () => CloseOverlay(), "btn-primary", "option"));
        }

        void ShowHelp()
        {
            var m = Modal("How to play", "Drag to move the camera, scroll or pinch to zoom, Q and E to turn.\n\n" +
                "Customers walk the aisles with a list, take what's on the shelves and queue at the till. Order stock each evening on the Stock tab; it's paid for on delivery and has to fit on your fixtures. Fruit, veg, bread and chilled food go off overnight.\n\n" +
                "Set your markups: corner shops can charge a bit more, but go too far and baskets shrink. Without security, a little stock walks out every day.\n\n" +
                "Stock, wages and rent are paid every day: watch the Money tab.");
            m.Add(SeriesHelp());
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        public void ShowReport(ShopRecord r)
        {
            var m = Modal($"{ShopContent.DayNames[r.day % 7]}, day {r.day + 1}: shutters down", null, true);
            var kpis = El("row", "wrap");
            void K(string big, string small, string cls = null) => Kpi(kpis, big, small, cls);
            K(r.served.ToString(), "customers");
            K(r.walkouts.ToString(), "walked out", r.walkouts > r.served / 6 ? "bad-text" : null);
            K(r.missed.ToString(), "items missing", r.missed > 30 ? "bad-text" : null);
            K(Money(r.takings), "takings");
            K((r.profit >= 0 ? "+" : "") + Money(r.profit), "profit", r.profit >= 0 ? "good-text" : "bad-text");
            K($"{r.satisfaction:0}%", "happiness");
            m.Add(kpis);
            m.Add(Lbl($"Takings {Money(r.takings)} - stock delivered {Money(r.stockCost)} - wages {Money(r.wages)} - rent {Money(r.rent)}", "card-sub"));
            if (r.best != null) m.Add(Lbl("Best seller: " + r.best, "body"));
            if (r.gap != null) m.Add(Lbl($"First thing to run out: {r.gap}.", "body"));
            if (r.spoiled > 0) m.Add(Lbl($"{r.spoiled} fresh items went off overnight.", "body"));
            foreach (var mo in r.moments) m.Add(Lbl(mo, "body", "good-text"));
            Reviews(m, r.reviews);
            m.Add(Btn("Next day", () => { CloseOverlay(); _run.NextDay(); }, "btn-primary", "option"));
        }
    }
}
