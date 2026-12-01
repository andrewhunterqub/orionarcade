using System;
using System.Collections.Generic;
using System.Linq;
using Cafe.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Orion.LetsOpenA.UI.UiKit;

namespace Cafe.Game
{
    /// The café's UI (series task C1): title, top bar, tabs, the day's report, built with the engine's UiKit.
    public sealed class CafeHud : HudShell
    {
        readonly CafeRunner _run;
        readonly Label _cash, _rating, _custVal, _custLbl;
        CafeGame G => _run.G;

        public CafeHud(CafeRunner run) : base("UI/Cafe", new[] { "Build", "Menu", "Staff", "Café", "Money" })
        {
            _run = run;
            _custVal = AddStat(""); _custLbl = (Label)_custVal.parent.ElementAt(1);
            _rating = AddStat("rating", "stars");
            _cash = AddStat("cash", "cash");
            AddTopButton("Menu", () => ShowTitle());
            foreach (var (label, mult) in new[] { ("1x", 1f), ("2x", 2f), ("4x", 4f) })
            {
                var m = mult;
                AddSpeed(label, () => { _run.Speed = m; MarkDirty(); });
            }
            AddSpeed("Skip to close", () => _run.SkipDay());
            SetOpenButton("OPEN THE DOORS", () => { _run.OpenUp(); if (G.IsOpen) CloseSide(); MarkDirty(); });
        }

        // ---- Lending a hand (series task C5): a latte-art pour when drinks back up ----
        // =====================================================================================
        //  Every frame
        // =====================================================================================

        public void Update()
        {
            var s = G.S;
            _name.text = s.cafeName;
            _dayText.text = $"{CafeContent.DayNames[s.DayOfWeek]}  -  Week {s.Week}, {CafeContent.Seasons[s.Season]}  -  {s.weather}";
            _cash.text = Money(s.cash);
            _cash.EnableInClassList("neg", s.cash < 0);
            _rating.text = s.reviewCount == 0 ? "-" : $"{Stars(s.rating)} {s.rating:0.0}";
            bool open = G.Phase == Phase.Open;
            _clock.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open) { _clock.text = G.Clock(Math.Min(G.Day.Minute, CafeContent.Close)); _custVal.text = G.Day.Rec.served.ToString(); _custLbl.text = "served today"; }
            else { _custVal.text = "~" + G.Expected(); _custLbl.text = "expected today"; }
            _openBtn.style.display = G.Phase == Phase.Prep ? DisplayStyle.Flex : DisplayStyle.None;
            _speedBox.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            int i = 0; foreach (var c in _speedBox.Children()) { if (i < 3) c.EnableInClassList("btn-on", Mathf.Approximately(_run.Speed, new[] { 1f, 2f, 4f }[i])); i++; }
            UpdateHandsOn(G);
            ShowGoal(G, "Every goal done. Keep building the best café in town.");
            UpdateShell(_run.Placing);
        }

        // =====================================================================================
        //  Side panel
        // =====================================================================================

        protected override void OnCloseSide() => _run.CancelPlace();

        protected override void FillTab(string t)
        {
            switch (t)
            {
                case "Build": BuildTab(); break;
                case "Menu": MenuTab(); break;
                case "Staff": StaffTab(); break;
                case "Café": CafeTab(); break;
                case "Money": MoneyTab(); break;
            }
        }


        void BuildTab()
        {
            BuildPanel(G, _run, new[] { "Seating", "Counter", "Coffee & kitchen", "Displays", "Decor", "Lighting", "Toilets", "Stage & Music" });
        }

        void MenuTab()
        {
            Add(Lbl("Menu", "side-title"));
            Add(Lbl("Set your prices. Cheaper brings people back; dearer pays the bills. Bakes need a pastry cabinet, food needs a kitchen corner.", "hint"));
            bool cabinet = G.S.items.Exists(i => Catalog.Item(i.id).Fn == ItemFn.Display);
            bool kitchen = G.S.items.Exists(i => i.id == "toaster");
            for (int c = 0; c < 4; c++)
            {
                Add(Lbl(CafeContent.CatNames[c].ToUpperInvariant(), "section"));
                if (c == (int)Cat.Bakery && !cabinet) Add(Lbl("Add a pastry cabinet (Build, Displays) to sell bakes.", "hint"));
                if (c == (int)Cat.Food && !kitchen) Add(Lbl("Add a kitchen corner (Build, Coffee & kitchen) to serve food.", "hint"));
                foreach (var m in G.S.menu)
                {
                    var p = CafeContent.Product(m.id);
                    if ((int)p.Cat != c) continue;
                    var mm = m;
                    if (p.UnlockDay > G.S.day) { Add(Row(Lbl(p.Name, "drink-name"), Spacer(), Lbl($"from day {p.UnlockDay + 1}", "card-sub"))); continue; }
                    var on = Btn(m.on ? "On" : "Off", () => { mm.on = !mm.on; MarkDirty(); }, "btn-small", m.on ? "toggle-on" : "toggle-off");
                    float margin = (m.price - p.Cost) / Math.Max(0.01f, m.price);
                    var r = Row(on, Lbl(p.Name, "drink-name"), Spacer(),
                        Btn("-", () => { mm.price = Mathf.Max(0.5f, Mathf.Round((mm.price - 0.1f) * 10f) / 10f); MarkDirty(); }, "btn-small"),
                        Lbl($"£{m.price:0.00}", "price"),
                        Btn("+", () => { mm.price = Mathf.Round((mm.price + 0.1f) * 10f) / 10f; MarkDirty(); }, "btn-small"));
                    r.AddToClassList("drink-row");
                    Add(r);
                    Add(Lbl($"costs £{p.Cost:0.00}  -  {margin * 100f:0}% margin  -  usual price £{p.Price:0.00}" + (m.soldToday > 0 ? $"  -  {m.soldToday} sold today" : ""), "drink-meta"));
                }
            }
        }

        void StaffTab()
        {
            StaffPanel(G, "Baristas make drinks (one per espresso machine at a time), counter staff take orders, kitchen hands make food, cleaners tidy up after closing.", "{0} starts tomorrow morning. Well, today.");
        }

        void CafeTab()
        {
            var s = G.S;
            Add(Lbl("Your café", "side-title"));
            var nameRow = Row(Lbl("Name", "slider-label"));
            var field = new TextField { value = s.cafeName, maxLength = 28 };
            field.style.flexGrow = 1;
            field.RegisterCallback<FocusInEvent>(_ => _run.TextFocused = true);
            field.RegisterCallback<FocusOutEvent>(_ => { _run.TextFocused = false; if (!string.IsNullOrWhiteSpace(field.value)) s.cafeName = field.value.Trim(); });
            nameRow.Add(field);
            Add(nameRow);
            Add(Lbl("LAPTOPS", "section"));
            Add(Lbl("Remote workers are loyal, but one flat white can hold a table all morning.", "hint"));
            string[] lp = { "Laptops welcome", "No laptops 12 till 2", "Minimum spend for laptops" };
            var lr = El("row", "wrap");
            for (int i = 0; i < 3; i++) { int ii = i; var b = Btn(lp[i], () => { s.laptopPolicy = ii; MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.laptopPolicy == i); lr.Add(b); }
            Add(lr);
            Add(Lbl("WI-FI", "section"));
            Add(Lbl($"Free Wi-Fi ({Money(CafeGame.WifiPerDay)} a day, with the rent) brings in more remote workers, and anyone on a laptop stays longer. Good for a quiet morning; a problem when every table's taken.", "hint"));
            var wb = Btn(s.wifi ? "Free Wi-Fi: on" : "Free Wi-Fi: off", () => { s.wifi = !s.wifi; MarkDirty(); }, "btn-small");
            wb.EnableInClassList("btn-on", s.wifi);
            Add(Row(wb));
            Add(Lbl("LOYALTY CARDS", "section"));
            Add(Lbl("Stamp cards: every tenth coffee is free, but people come back more often and tell their friends.", "hint"));
            var lc = Btn(s.loyalty ? "Stamp cards: on" : "Stamp cards: off", () => { s.loyalty = !s.loyalty; MarkDirty(); }, "btn-small", s.loyalty ? "toggle-on" : "toggle-off");
            Add(lc);
            Add(Lbl("MUSIC", "section"));
            string[] mu = { "None", "Acoustic", "Upbeat" };
            var mr = El("row", "wrap");
            for (int i = 0; i < 3; i++) { int ii = i; var b = Btn(mu[i], () => { s.music = ii; MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.music == i); mr.Add(b); }
            Add(mr);
            Add(Lbl("FLOOR", "section"));
            foreach (var f in Catalog.Floors) { var ff = f; var b = Btn($"{f.Name}" + (s.floor == f.Id ? "  (yours)" : f.Cost > 0 ? $"  {Money(f.Cost)}" : ""), () => { var e = G.SetFloor(ff.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.floor == f.Id); Add(b); }
            Add(Lbl("WALLS", "section"));
            foreach (var f in Catalog.Walls) { var ff = f; var b = Btn($"{f.Name}" + (s.wall == f.Id ? "  (yours)" : f.Cost > 0 ? $"  {Money(f.Cost)}" : ""), () => { var e = G.SetWall(ff.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.wall == f.Id); Add(b); }
            Add(Lbl("CLEANLINESS", "section"));
            Add(Row(Bar(s.cleanliness / 100f), Lbl($" {s.cleanliness:0}%", "card-sub")));
            Add(Lbl(s.staff.Exists(m => m.role == Roles.Cleaner) ? "Your cleaner sorts the place out after closing." : "Without a cleaner you mop up yourself, and it shows.", "hint"));
        }

        void MoneyTab()
        {
            var s = G.S;
            Add(Lbl("Money", "side-title"));
            Add(TrophyButton(G));
            Add(Lbl($"Rent {Money(CafeGame.Rent)} a day, wages {Money(G.WagesPerDay())} a day.", "hint"));
            if (s.history.Count == 0) { Add(Lbl("Open for a day to see the books.", "hint")); return; }
            foreach (var r in Enumerable.Reverse(s.history).Take(10))
            {
                var card = El("card");
                card.Add(Row(Lbl($"{CafeContent.DayNames[r.day % 7]}, day {r.day + 1}", "card-title"), Spacer(), Lbl((r.profit >= 0 ? "+" : "") + Money(r.profit), r.profit >= 0 ? "good-text" : "bad-text")));
                card.Add(Lbl($"{r.served} served, {r.walkouts} walked out  -  takings {Money(r.takings)}, stock {Money(r.cogs)}, wages {Money(r.wages)}, rent {Money(r.rent)}  -  {r.weather}", "card-sub"));
                Add(card);
            }
            Add(Lbl("WHO COMES IN", "section"));
            for (int i = 0; i < CafeContent.Segments.Count; i++)
            {
                var seg = CafeContent.Segments[i];
                Add(Row(Lbl(seg.Plural, "row-label"), Bar(s.awareness[i])));
            }
            Add(Lbl("How many of each crowd know about you. Happy customers tell their friends.", "hint"));
        }

        // =====================================================================================
        //  Overlays
        // =====================================================================================


        public void ShowTitle()
        {
            TitleScreen("Let's Open A Café!", "Take on a tired high-street café and make it the place\neveryone wants their morning coffee.", _run, _run.Continue, "New café", ShowNewCafe, ShowHelp);
        }

        void ShowNewCafe()
        {
            NewGameModal("A new café", "You've taken the lease on The Corner Café: a counter, one tired espresso machine and a few tables on a busy high street. Make it somewhere people want to be.", d => { _run.NewCareer(d); CloseOverlay(); ShowIntro(); }, ShowTitle);
        }

        void ShowIntro()
        {
            var m = Modal("Morning!", "It's 6:30 and the shutters are still down. Robin, your barista, is warming up the machine.\n\n" +
                "Get the place ready on the tabs on the left: furniture on Build, prices on Menu, people on Staff. When you're ready, open the doors. Commuters come early and want it fast; remote workers, parents and shoppers come later and want somewhere to sit.\n\n" +
                "Tips: a counter assistant to take orders frees your barista to make drinks, and a pastry cabinet (Build, Displays) lets you sell the bakes people keep asking for.");
            m.Add(Btn("Let's go", () => CloseOverlay(), "btn-primary", "option"));
        }

        void ShowHelp()
        {
            var m = Modal("How to play", "Drag to move the camera, scroll or pinch to zoom, Q and E to turn.\n\n" +
                "Each day runs from 7am to 5pm. Customers queue at the counter, order, wait for their drinks and either take them away or find a seat. If the queue is too long they walk out.\n\n" +
                "More baristas and espresso machines make drinks faster. A pastry cabinet sells bakes; a kitchen corner (from day 4) does toasties and soup. Comfy seats, decor, music and a clean room make people happy, and happy customers bring their friends.\n\n" +
                "Watch the Money tab: rent and wages are paid every day.");
            m.Add(SeriesHelp());
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        public void ShowReport(DayRecord r)
        {
            var s = G.S;
            var m = Modal($"{CafeContent.DayNames[r.day % 7]}, day {r.day + 1}: closed", null, true);
            var kpis = El("row", "wrap");
            void K(string big, string small, string cls = null) => Kpi(kpis, big, small, cls);
            K(r.served.ToString(), "served");
            K(r.walkouts.ToString(), "walked out", r.walkouts > r.served / 5 ? "bad-text" : null);
            K(Money(r.takings), "takings");
            K((r.profit >= 0 ? "+" : "") + Money(r.profit), "profit", r.profit >= 0 ? "good-text" : "bad-text");
            K($"{r.satisfaction:0}%", "happiness");
            m.Add(kpis);
            m.Add(Lbl($"Takings {Money(r.takings)} - stock {Money(r.cogs)} - wages {Money(r.wages)} - rent {Money(r.rent)}", "card-sub"));
            if (r.best != null) m.Add(Lbl("Best seller: " + r.best, "body"));
            if (r.worst != null) m.Add(Lbl("Biggest complaint: " + r.worst, "body"));
            if (r.freeCoffees > 0) m.Add(Lbl($"{r.freeCoffees} free coffee{(r.freeCoffees == 1 ? "" : "s")} on stamp cards.", "body"));
            if (r.pours > 0) m.Add(Lbl($"You poured {r.pours} drink{(r.pours == 1 ? "" : "s")} yourself" + (r.perfectPours > 0 ? $", {r.perfectPours} with perfect latte art." : "."), "body"));
            if (r.noSeat > 0) m.Add(Lbl($"{r.noSeat} wanted to sit in but couldn't find a seat.", "body"));
            foreach (var mo in r.moments) m.Add(Moment(mo));
            Reviews(m, r.reviews);
            m.Add(Btn("Next morning", () => { CloseOverlay(); _run.NextDay(); }, "btn-primary", "option"));
        }
    }
}
