using System;
using System.Linq;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Gym.Sim;
using UnityEngine;
using UnityEngine.UIElements;
using static Orion.LetsOpenA.UI.UiKit;

namespace Gym.Game
{
    /// The gym's UI (series task Y1) on the engine's HudShell: tabs (members above all), the title and the day's report.
    public sealed class GymHud : HudShell
    {
        readonly GymRunner _run;
        readonly Label _cash, _rating, _coversVal, _coversLbl;
        GymGame G => _run.G;

        public GymHud(GymRunner run) : base("UI/Gym", new[] { "Build", "Members", "Staff", "Gym", "Money" })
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
            SetOpenButton("OPEN THE DOORS", () => { var e = G.Open(); if (e != null) Flash(e); else { CloseSide(); _run.OnOpened(); } MarkDirty(); });
        }

        public void Update()
        {
            var s = G.S;
            _name.text = s.gymName;
            _dayText.text = $"{GymContent.DayNames[s.DayOfWeek]}  -  Week {s.Week}, {GymContent.Seasons[s.Season]}  -  {s.weather}";
            _cash.text = Money(s.cash);
            _cash.EnableInClassList("neg", s.cash < 0);
            _rating.text = s.reviewCount == 0 ? "-" : $"{Stars(s.rating)} {s.rating:0.0}";
            bool open = G.Phase == Phase.Open;
            _clock.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open)
            {
                var d = G.Day;
                _clock.text = G.Clock(Math.Min(d.Minute, GymContent.Close));
                _coversVal.text = d.Rec.visits.ToString(); _coversLbl.text = "visits today";
            }
            else { _coversVal.text = s.MembersTotal().ToString(); _coversLbl.text = "members"; }
            _openBtn.style.display = G.Phase == Phase.Prep ? DisplayStyle.Flex : DisplayStyle.None;
            _speedBox.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            int i = 0; foreach (var c in _speedBox.Children()) { if (i < 3) c.EnableInClassList("btn-on", Mathf.Approximately(_run.Speed, new[] { 1f, 2f, 4f }[i])); i++; }
            var goal = G.CurrentGoal;
            _goalText.text = goal != null ? goal.Text + (goal.Reward > 0 ? $"  (+{Money(goal.Reward)})" : "") : "Every goal done. Keep them coming back.";
            UpdateShell(_run.Placing);
        }

        protected override void OnCloseSide() => _run.CancelPlace();

        protected override void FillTab(string t)
        {
            switch (t)
            {
                case "Build": BuildTab(); break;
                case "Members": MembersTab(); break;
                case "Staff": StaffTab(); break;
                case "Gym": GymTab(); break;
                case "Money": MoneyTab(); break;
            }
        }

        string _buildCat = "Kit";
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
            if (G.Phase == Phase.Open) Add(Lbl("You can't build while you're open. Plan for tomorrow.", "hint"));
            Add(Lbl("Pick something, then click the floor to place it. R or right-click rotates, Esc cancels.", "hint"));
            var row = El("row", "wrap");
            foreach (var c in new[] { "Kit", "Reception", "Toilets", "Decor", "Stage & Music" })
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

        void MembersTab()
        {
            var st = G.S;
            Add(Lbl("Members", "side-title"));
            Add(Lbl($"{st.MembersTotal()} members paying {Money(st.fee)} a month ({Money(st.MembersTotal() * st.fee / GymContent.MonthDays)} a day). Happy members stay and tell their friends; a packed, grubby gym loses them.", "hint"));
            Add(Lbl("MONTHLY FEE", "section"));
            Add(Row(Btn("-", () => { st.fee = Mathf.Max(10f, st.fee - 1f); MarkDirty(); }, "btn-small"), Lbl($"  {Money(st.fee)} a month  ", "price"), Btn("+", () => { st.fee += 1f; MarkDirty(); }, "btn-small"), Spacer(), Lbl($"the going rate is {Money(GymGame.ReferenceFee)}", "card-sub")));
            Add(Lbl("CLASSES", "section"));
            Add(Lbl("Each class needs the studio and an instructor on shift. Class-goers come for them.", "hint"));
            string[] times = { "07:00", "12:30", "18:00", "19:30" };
            var row = El("row", "wrap");
            for (int i = 0; i < 4; i++) { int ii = i; var b = Btn(times[i], () => { st.classTimes[ii] = !st.classTimes[ii]; MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", st.classTimes[i]); row.Add(b); }
            Add(row);
            Add(Lbl("WHO'S A MEMBER", "section"));
            for (int i = 0; i < GymContent.Crowds.Count; i++)
            {
                var d = GymContent.Crowds[i];
                float mood = st.mood[i];
                Add(Row(Lbl($"{d.Plural}", "row-label"), Lbl($"{st.members[i]:0}", "price"), Spacer(), Bar(mood / 100f, mood < 50 ? new Color(1f, 0.43f, 0.39f) : (Color?)null, 120), Lbl(mood >= 75 ? " happy" : mood >= 60 ? " fine" : mood >= 45 ? " grumbling" : " cancelling", "card-sub")));
                Add(Lbl(d.Blurb, "drink-meta"));
            }
            if (GymContent.January(st.day)) Add(Lbl("It's January: New Year joiners are signing up. Keep them happy or they'll be gone by February.", "hint"));
        }

        void StaffTab()
        {
            Add(Lbl("Staff", "side-title"));
            Add(Lbl($"Wages {Money(G.WagesPerDay())} a day. The front desk checks people in, instructors teach the classes, personal trainers sell sessions (£30 each), a cleaner keeps the kit and changing rooms fit to use.", "hint"));
            foreach (var m in G.S.staff)
            {
                var mm = m;
                var card = El("card");
                card.Add(Row(Lbl(m.name, "card-title"), Lbl("  " + Gym.Sim.Roles.Name(m.role), "card-sub"), Spacer(), Lbl(Money(m.wage) + "/day", "price")));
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
                card.Add(Row(Lbl(a.name, "card-title"), Lbl("  " + Gym.Sim.Roles.Name(a.role), "card-sub"), Spacer(), Lbl(Money(a.wage) + "/day", "price")));
                card.Add(Row(Lbl("Skill", "row-label"), Bar(a.skill / 20f)));
                card.Add(Row(Spacer(), Btn("Hire", () => { var e = G.Hire(aa.uid); if (e != null) Flash(e); else Flash($"{aa.name} starts today.", true); MarkDirty(); }, "btn-small", "btn-good")));
                Add(card);
            }
        }

        void GymTab()
        {
            var s = G.S;
            Add(Lbl("Your gym", "side-title"));
            var nameRow = Row(Lbl("Name", "slider-label"));
            var field = new TextField { value = s.gymName, maxLength = 28 };
            field.style.flexGrow = 1;
            field.RegisterCallback<FocusInEvent>(_ => _run.TextFocused = true);
            field.RegisterCallback<FocusOutEvent>(_ => { _run.TextFocused = false; if (!string.IsNullOrWhiteSpace(field.value)) s.gymName = field.value.Trim(); });
            nameRow.Add(field);
            Add(nameRow);
            Add(Lbl("MUSIC", "section"));
            string[] mu = { "None", "Radio", "Workout mixes" };
            var mr = El("row", "wrap");
            for (int i = 0; i < 3; i++) { int ii = i; var b = Btn(mu[i], () => { s.music = ii; MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.music == i); mr.Add(b); }
            Add(mr);
            Add(Lbl("CLEANLINESS", "section"));
            Add(Row(Bar(s.cleanliness / 100f), Lbl($" {s.cleanliness:0}%", "card-sub")));
            Add(Lbl("FLOOR", "section"));
            foreach (var f in Catalog.Floors) { var ff = f; var b = Btn($"{f.Name}" + (s.floor == f.Id ? "  (yours)" : f.Cost > 0 ? $"  {Money(f.Cost)}" : ""), () => { var e = G.SetFloor(ff.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.floor == f.Id); Add(b); }
            Add(Lbl("WALLS", "section"));
            foreach (var f in Catalog.Walls) { var ff = f; var b = Btn($"{f.Name}" + (s.wall == f.Id ? "  (yours)" : f.Cost > 0 ? $"  {Money(f.Cost)}" : ""), () => { var e = G.SetWall(ff.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.wall == f.Id); Add(b); }
        }

        void MoneyTab()
        {
            var s = G.S;
            Add(Lbl("Money", "side-title"));
            Add(Lbl($"Rent {Money(GymGame.Rent)} a day, wages {Money(G.WagesPerDay())} a day, about £3 a day to keep each piece of kit running.", "hint"));
            if (s.history.Count == 0) { Add(Lbl("Open for a day to see the books.", "hint")); return; }
            foreach (var r in Enumerable.Reverse(s.history).Take(10))
            {
                var card = El("card");
                card.Add(Row(Lbl($"{GymContent.DayNames[r.day % 7]}, day {r.day + 1}", "card-title"), Spacer(), Lbl((r.profit >= 0 ? "+" : "") + Money(r.profit), r.profit >= 0 ? "good-text" : "bad-text")));
                card.Add(Lbl($"{r.members} members (+{r.joined} -{r.left}), {r.visits} visits, {r.gaveUp} gave up waiting  -  fees {Money(r.fees)}, PT {Money(r.ptIncome)}, kit {Money(r.upkeep)}, wages {Money(r.wages)}, rent {Money(r.rent)}", "card-sub"));
                Add(card);
            }
        }

        // =====================================================================================

        public void ShowTitle()
        {
            var col = Screen0();
            var grid = El("title-grid"); col.Add(grid);
            grid.Add(Lbl("Let's Open A Gym!", "title-logo"));
            grid.Add(Lbl("Keep the kit working, the classes full\nand the members coming back past February.", "title-tag"));
            if (_run.HasSave) grid.Add(Btn("Continue", () => { if (_run.Continue()) CloseOverlay(); else Flash("Couldn't load your gym"); }, "btn-primary", "title-btn"));
            grid.Add(Btn("New gym", () => ShowNew(), _run.HasSave ? "btn" : "btn-primary", "title-btn"));
            grid.Add(Btn("How to play", () => ShowHelp(), "title-btn"));
            grid.Add(Lbl("Early access: an Orion Arcade original, in the Let's Open A... series. Progress saves in your browser.", "hint"));
            grid.Add(SeriesRow(GamePack.Current?.Slug));
        }

        void ShowNew()
        {
            var m = Modal("A new gym", "Ironworks Gym, above a carpet shop: six cardio machines, a rack, two benches, a studio and 210 members who've seen better. Kai runs the desk and Bex teaches the classes.");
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
            var m = Modal("6am", "The gym's open 6 till 10. Members come in at the morning and evening peaks, find a free treadmill, rack or class, work out and go. If there's nothing free they wait, then give up.\n\n" +
                "Fees come in every day from every member. Happy members stay and bring friends; a rammed, grubby gym loses them, and nobody joins a gym where you can't get on a treadmill.\n\n" +
                "Tips: watch the Members tab for who's grumbling. More kit, a cleaner and a personal trainer all pay for themselves. January brings a rush of New Year joiners: keep them.");
            m.Add(Btn("Let's go", () => CloseOverlay(), "btn-primary", "option"));
        }

        void ShowHelp()
        {
            var m = Modal("How to play", "Drag to move the camera, scroll or pinch to zoom, Q and E to turn.\n\n" +
                "Members visit through the day: regulars, lifters, class-goers, older members, students and (in January) New Year joiners. Each wants cardio, weights or a class. Put in enough kit for the peaks, run classes when they want them, and keep the place clean.\n\n" +
                "The monthly fee is your income: a dear fee puts off joiners and drives members away; a cheap one fills the gym. Every few weeks, check who's happy on the Members tab.\n\n" +
                "Wages, rent and kit upkeep are paid every day: watch the Money tab.");
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        public void ShowReport(GymRecord r)
        {
            var m = Modal($"{GymContent.DayNames[r.day % 7]}, day {r.day + 1}: lights off", null, true);
            var kpis = El("row", "wrap");
            void K(string big, string small, string cls = null) { var k = El("kpi"); k.Add(Lbl(big, "big-num", cls)); k.Add(Lbl(small, "card-sub")); kpis.Add(k); }
            K(r.members.ToString(), "members");
            K($"+{r.joined} -{r.left}", "joined, left", r.left > r.joined ? "bad-text" : "good-text");
            K(r.visits.ToString(), "visits");
            K(r.gaveUp.ToString(), "gave up waiting", r.gaveUp > r.visits / 5 ? "bad-text" : null);
            K((r.profit >= 0 ? "+" : "") + Money(r.profit), "profit", r.profit >= 0 ? "good-text" : "bad-text");
            K($"{r.satisfaction:0}%", "happiness");
            m.Add(kpis);
            m.Add(Lbl($"Fees {Money(r.fees)} + personal training {Money(r.ptIncome)} - kit {Money(r.upkeep)} - wages {Money(r.wages)} - rent {Money(r.rent)}", "card-sub"));
            if (r.busiest != null) m.Add(Lbl("Busiest: " + r.busiest + ".", "body"));
            if (r.classes > 0) m.Add(Lbl($"{r.classes} classes, {r.classPlaces} places taken.", "body"));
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
            m.Add(Btn("Next morning", () => { CloseOverlay(); _run.NextDay(); }, "btn-primary", "option"));
        }
    }
}
