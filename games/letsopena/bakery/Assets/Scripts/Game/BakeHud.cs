using System;
using System.Linq;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Bake.Sim;
using UnityEngine;
using UnityEngine.UIElements;
using static Orion.LetsOpenA.UI.UiKit;

namespace Bake.Game
{
    /// The bakery's UI (series task B1) on the engine's HudShell: tabs (the bake plan above all), the title and the day's report.
    public sealed class BakeHud : HudShell
    {
        readonly BakeRunner _run;
        readonly Label _cash, _rating, _coversVal, _coversLbl;
        BakeGame G => _run.G;

        public BakeHud(BakeRunner run) : base("UI/Bakery", new[] { "Build", "Bake", "Staff", "Shop", "Money" })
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
            SetOpenButton("BAKE AND OPEN", () => { var e = G.Open(); if (e != null) Flash(e); else { CloseSide(); _run.OnOpened(); } MarkDirty(); });
        }

        public void Update()
        {
            var s = G.S;
            _name.text = s.bakeryName;
            _dayText.text = $"{BakeContent.DayNames[s.DayOfWeek]}  -  Week {s.Week}, {BakeContent.Seasons[s.Season]}  -  {s.weather}";
            _cash.text = Money(s.cash);
            _cash.EnableInClassList("neg", s.cash < 0);
            _rating.text = s.reviewCount == 0 ? "-" : $"{Stars(s.rating)} {s.rating:0.0}";
            bool open = G.Phase == Phase.Open;
            _clock.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open)
            {
                var d = G.Day;
                _clock.text = (d.Baking ? "Baking " : "") + G.Clock(Math.Min(d.Minute, BakeContent.Close));
                _coversVal.text = d.Rec.sold.ToString(); _coversLbl.text = "sold today";
            }
            else { _coversVal.text = "~" + G.Expected(); _coversLbl.text = "customers expected"; }
            _openBtn.style.display = G.Phase == Phase.Prep ? DisplayStyle.Flex : DisplayStyle.None;
            _speedBox.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            int i = 0; foreach (var c in _speedBox.Children()) { if (i < 3) c.EnableInClassList("btn-on", Mathf.Approximately(_run.Speed, new[] { 1f, 2f, 4f }[i])); i++; }
            var goal = G.CurrentGoal;
            _goalText.text = goal != null ? goal.Text + (goal.Reward > 0 ? $"  (+{Money(goal.Reward)})" : "") : "Every goal done. Keep the town in bread.";
            UpdateShell(_run.Placing);
        }

        protected override void OnCloseSide() => _run.CancelPlace();

        protected override void FillTab(string t)
        {
            switch (t)
            {
                case "Build": BuildTab(); break;
                case "Bake": BakeTab(); break;
                case "Staff": StaffTab(); break;
                case "Shop": ShopTab(); break;
                case "Money": MoneyTab(); break;
            }
        }

        void BuildTab()
        {
            BuildPanel(G, _run, new[] { "Counter", "Bakehouse", "Displays", "Seating", "Decor", "Lighting" });
        }

        void BakeTab()
        {
            var st = G.S;
            Add(Lbl("Tomorrow's bake", "side-title"));
            Add(Lbl("How many of each to bake before opening. Too few and people leave without; too many and it's wasted. Prices are per item.", "hint"));
            BakeDay.Capacity(st, out float on, out float oh, out float hn, out float hh);
            Add(Row(Lbl("Oven space", "row-label"), Bar(oh > 0 ? on / oh : 1f, on > oh ? new Color(1f, 0.43f, 0.39f) : (Color?)null), Lbl($" {on / Math.Max(1, oh) * 100:0}%", "card-sub")));
            Add(Row(Lbl("Bakers' time", "row-label"), Bar(hh > 0 ? hn / hh : 1f, hn > hh ? new Color(1f, 0.43f, 0.39f) : (Color?)null), Lbl($" {hn / Math.Max(1, hh) * 100:0}%", "card-sub")));
            if (on > oh || hn > hh) Add(Lbl("Over 100% won't all get baked: add an oven, a mixer or another baker, or bake less.", "hint"));
            for (int k = 0; k < 4; k++)
            {
                Add(Lbl(BakeContent.KindNames[k].ToUpperInvariant(), "section"));
                foreach (var l in st.lines)
                {
                    var b = BakeContent.Bake(l.id);
                    if ((int)b.Kind != k) continue;
                    var ll = l;
                    if (b.UnlockDay > st.day) { Add(Row(Lbl(b.Name, "drink-name"), Spacer(), Lbl($"from day {b.UnlockDay + 1}", "card-sub"))); continue; }
                    int step = Math.Max(1, b.PerTray / 2);
                    Add(Row(Lbl(b.Name, "drink-name"), Spacer(),
                        Btn("-", () => { ll.plan = Math.Max(0, ll.plan - step); MarkDirty(); }, "btn-small"), Lbl($"{l.plan,3}", "price"), Btn("+", () => { ll.plan += step; MarkDirty(); }, "btn-small"),
                        Lbl("  ", "card-sub"),
                        Btn("-", () => { ll.price = Mathf.Max(0.5f, Mathf.Round((ll.price - 0.1f) * 10f) / 10f); MarkDirty(); }, "btn-small"), Lbl($"£{l.price:0.00}", "price"), Btn("+", () => { ll.price = Mathf.Round((ll.price + 0.1f) * 10f) / 10f; MarkDirty(); }, "btn-small")));
                    string last = l.baked > 0 ? $"  -  last time: {l.sold} of {l.baked} sold" + (l.wholesale > 0 ? $", {l.wholesale} to orders" : "") + (l.left <= 0 ? ", sold out" : $", {l.left} left") : "";
                    Add(Lbl($"{b.PerTray} a tray, {b.Bake:0} min  -  costs £{b.Cost:0.00}" + last, "drink-meta"));
                }
            }
        }

        void StaffTab()
        {
            StaffPanel(G, "Bakers bake from 4am (and serve if nobody else is on the counter), counter staff serve the queue, a driver takes the wholesale orders out at 7.");
        }

        void ShopTab()
        {
            var s = G.S;
            Add(Lbl("Your bakery", "side-title"));
            var nameRow = Row(Lbl("Name", "slider-label"));
            var field = new TextField { value = s.bakeryName, maxLength = 28 };
            field.style.flexGrow = 1;
            field.RegisterCallback<FocusInEvent>(_ => _run.TextFocused = true);
            field.RegisterCallback<FocusOutEvent>(_ => { _run.TextFocused = false; if (!string.IsNullOrWhiteSpace(field.value)) s.bakeryName = field.value.Trim(); });
            nameRow.Add(field);
            Add(nameRow);
            Add(Lbl("MARKDOWN", "section"));
            Add(Lbl("Half price on whatever's left after 1pm: less waste, less money per bake.", "hint"));
            Add(Btn(s.markdown ? "Half price after 1pm: on" : "Half price after 1pm: off", () => { s.markdown = !s.markdown; MarkDirty(); }, "btn-small", s.markdown ? "toggle-on" : "toggle-off"));
            Add(Lbl("WHOLESALE ORDERS", "section"));
            Add(Lbl("Standing orders go out at 7am with your driver, at trade prices. Their quantity is added to the bake plan. Three short deliveries and they'll go elsewhere.", "hint"));
            foreach (var c in BakeContent.Wholesale)
            {
                var cc = c;
                var card = El("card");
                card.Add(Row(Lbl(c.Name, "card-title"), Spacer(), Lbl($"{c.Qty} x £{c.Price:0.00}", "price")));
                card.Add(Lbl(c.Blurb, "card-sub"));
                if (s.wholesale.Contains(c.Id)) card.Add(Row(Lbl("Delivering every morning.", "good-text"), Spacer(), Btn("Stop", () => { G.DropOrder(cc.Id); MarkDirty(); }, "btn-small", "btn-bad")));
                else if (s.wholesaleLost.Contains(c.Id)) card.Add(Lbl("They've gone elsewhere.", "bad-text"));
                else if (c.UnlockDay > s.day) card.Add(Lbl($"They might ask from day {c.UnlockDay + 1}.", "card-sub"));
                else card.Add(Row(Spacer(), Btn("Take it on", () => { var e = G.TakeOrder(cc.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small", "btn-good")));
                Add(card);
            }
            Add(Lbl("FLOOR", "section"));
            foreach (var f in Catalog.Floors) { var ff = f; var b = Btn($"{f.Name}" + (s.floor == f.Id ? "  (yours)" : f.Cost > 0 ? $"  {Money(f.Cost)}" : ""), () => { var e = G.SetFloor(ff.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.floor == f.Id); Add(b); }
            Add(Lbl("WALLS", "section"));
            foreach (var f in Catalog.Walls) { var ff = f; var b = Btn($"{f.Name}" + (s.wall == f.Id ? "  (yours)" : f.Cost > 0 ? $"  {Money(f.Cost)}" : ""), () => { var e = G.SetWall(ff.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.wall == f.Id); Add(b); }
        }

        void MoneyTab()
        {
            var s = G.S;
            Add(Lbl("Money", "side-title"));
            Add(Lbl($"Rent {Money(BakeGame.Rent)} a day, wages {Money(G.WagesPerDay())} a day. Ingredients are paid for everything you bake, sold or not.", "hint"));
            if (s.history.Count == 0) { Add(Lbl("Bake and open for a day to see the books.", "hint")); return; }
            foreach (var r in Enumerable.Reverse(s.history).Take(10))
            {
                var card = El("card");
                card.Add(Row(Lbl($"{BakeContent.DayNames[r.day % 7]}, day {r.day + 1}", "card-title"), Spacer(), Lbl((r.profit >= 0 ? "+" : "") + Money(r.profit), r.profit >= 0 ? "good-text" : "bad-text")));
                card.Add(Lbl($"{r.sold} of {r.baked} sold, {r.wasted} wasted, {r.served} customers, {r.walkouts} walked out  -  shop {Money(r.takings)}, orders {Money(r.wholesale)}, ingredients {Money(r.cogs)}, wages {Money(r.wages)}, rent {Money(r.rent)}", "card-sub"));
                Add(card);
            }
            Add(Lbl("WHO KNOWS ABOUT YOU", "section"));
            for (int i = 0; i < BakeContent.Crowds.Count; i++) Add(Row(Lbl(BakeContent.Crowds[i].Plural, "row-label"), Bar(s.awareness[i])));
        }

        // =====================================================================================

        public void ShowTitle()
        {
            TitleScreen("Let's Open A Bakery!", "Bake before dawn, sell out by lunch.\nKeep the whole town in bread.", _run, _run.Continue, "New bakery", ShowNew, ShowHelp);
        }

        void ShowNew()
        {
            NewGameModal("A new bakery", "Hollins & Daughter has baked on this street for sixty years. The last Hollins has retired, and it's yours: one deck oven, a baker called Mo, Lou on the counter, and a town that misses proper bread.", d => { _run.NewCareer(d); CloseOverlay(); ShowIntro(); }, ShowTitle);
        }

        void ShowIntro()
        {
            var m = Modal("4am", "The bake starts at 4 and the shop opens at 7. Before you open, check tomorrow's bake on the Bake tab: how many of each, and whether your oven and bakers can manage it.\n\n" +
                "Commuters want croissants early, office workers want sausage rolls at lunch, locals want a loaf, and families come on Saturday for cake. Sell out and they leave without; overbake and it's wasted.\n\n" +
                "Tips: after a day or two, bake more of what sold out and less of what was left. From day 5 the café on the corner wants a standing order (Shop tab).");
            m.Add(Btn("Fire up the oven", () => CloseOverlay(), "btn-primary", "option"));
        }

        void ShowHelp()
        {
            var m = Modal("How to play", "Drag to move the camera, scroll or pinch to zoom, Q and E to turn.\n\n" +
                "Each morning your bakers bake the plan from the Bake tab, as far as the ovens and their hands allow. At 7 the shop opens: customers queue at the counter for what they want, and if it's sold out they pick something similar or leave without.\n\n" +
                "More ovens and bakers bake more; a proving cabinet makes better bread; a mixer saves time; bread shelves sell more loaves. Whatever's left at closing is wasted, unless you mark it down after 1pm.\n\n" +
                "Ingredients, wages and rent are paid every day: watch the Money tab.");
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        public void ShowReport(BakeRecord r)
        {
            var m = Modal($"{BakeContent.DayNames[r.day % 7]}, day {r.day + 1}: closed", null, true);
            var kpis = El("row", "wrap");
            void K(string big, string small, string cls = null) => Kpi(kpis, big, small, cls);
            K($"{r.sold}/{r.baked}", "sold");
            K(r.wasted.ToString(), "wasted", r.wasted > r.baked / 5 ? "bad-text" : null);
            K((r.walkouts + r.disappointed).ToString(), "went without", r.walkouts + r.disappointed > 15 ? "bad-text" : null);
            K(Money(r.takings + r.wholesale), "takings");
            K((r.profit >= 0 ? "+" : "") + Money(r.profit), "profit", r.profit >= 0 ? "good-text" : "bad-text");
            K($"{r.quality:0}", "bake quality");
            m.Add(kpis);
            m.Add(Lbl($"Shop {Money(r.takings)} + orders {Money(r.wholesale)} - ingredients {Money(r.cogs)} - wages {Money(r.wages)} - rent {Money(r.rent)}", "card-sub"));
            if (r.best != null) m.Add(Lbl("Best seller: " + r.best, "body"));
            if (r.soldOut != null) m.Add(Lbl($"Things sold out {r.soldOut}: {r.disappointed} customers couldn't get what they came for.", "body"));
            foreach (var mo in r.moments) m.Add(Lbl(mo, "body", "good-text"));
            Reviews(m, r.reviews);
            m.Add(Btn("Next morning", () => { CloseOverlay(); _run.NextDay(); }, "btn-primary", "option"));
        }
    }
}
