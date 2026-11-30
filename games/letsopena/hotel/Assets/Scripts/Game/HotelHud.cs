using System;
using System.Linq;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Hotel.Sim;
using UnityEngine;
using UnityEngine.UIElements;
using static Orion.LetsOpenA.UI.UiKit;

namespace Hotel.Game
{
    /// The hotel's UI (series task H1) on the engine's HudShell: tabs (rooms and rates above all), the title and the day's report.
    public sealed class HotelHud : HudShell
    {
        readonly HotelRunner _run;
        readonly Label _cash, _rating, _coversVal, _coversLbl;
        HotelGame G => _run.G;

        public HotelHud(HotelRunner run) : base("UI/Hotel", new[] { "Build", "Rooms", "Staff", "Hotel", "Money" })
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
            SetOpenButton("START THE DAY", () => { var e = G.Open(); if (e != null) Flash(e); else { CloseSide(); _run.OnOpened(); } MarkDirty(); });
        }

        public void Update()
        {
            var s = G.S;
            _name.text = s.hotelName;
            _dayText.text = $"{HotelContent.DayNames[s.DayOfWeek]}  -  Week {s.Week}, {HotelContent.Seasons[s.Season]}  -  {s.weather}";
            _cash.text = Money(s.cash);
            _cash.EnableInClassList("neg", s.cash < 0);
            _rating.text = s.reviewCount == 0 ? "-" : $"{Stars(s.rating)} {s.rating:0.0}";
            bool open = G.Phase == Phase.Open;
            _clock.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open)
            {
                var d = G.Day;
                _clock.text = G.Clock(Math.Min(d.Minute, HotelContent.DayEnd));
                _coversVal.text = $"{s.stays.Count}/{G.RoomCount()}"; _coversLbl.text = "rooms taken";
            }
            else { _coversVal.text = $"{s.stays.FindAll(x => x.nightsLeft > 0).Count + G.Expected()}/{G.RoomCount()}"; _coversLbl.text = "rooms tonight"; }
            _openBtn.style.display = G.Phase == Phase.Prep ? DisplayStyle.Flex : DisplayStyle.None;
            _speedBox.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            int i = 0; foreach (var c in _speedBox.Children()) { if (i < 3) c.EnableInClassList("btn-on", Mathf.Approximately(_run.Speed, new[] { 1f, 2f, 4f }[i])); i++; }
            var goal = G.CurrentGoal;
            _goalText.text = goal != null ? goal.Text + (goal.Reward > 0 ? $"  (+{Money(goal.Reward)})" : "") : "Every goal done. Chase the five-star reviews.";
            UpdateShell(_run.Placing);
        }

        protected override void OnCloseSide() => _run.CancelPlace();

        protected override void FillTab(string t)
        {
            switch (t)
            {
                case "Build": BuildTab(); break;
                case "Rooms": RoomsTab(); break;
                case "Staff": StaffTab(); break;
                case "Hotel": HotelTab(); break;
                case "Money": MoneyTab(); break;
            }
        }

        string _buildCat = "Rooms";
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
            foreach (var c in new[] { "Rooms", "Reception", "Seating", "Decor", "Lighting", "Stage & Music" })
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

        void RoomsTab()
        {
            var st = G.S;
            Add(Lbl("Rooms", "side-title"));
            Add(Lbl("Set a rate for each kind of room. Guests book in the morning for tonight, if a room they like is free at a price they'll pay. Rooms must be turned round by housekeeping before the next guests check in at 2.", "hint"));
            Add(Lbl("RATES A NIGHT", "section"));
            for (int k = 0; k < 4; k++)
            {
                int kk = k;
                int have = st.items.FindAll(i => HotelContent.KindOf(i.id) == (RoomKind)k).Count;
                Add(Row(Lbl($"{HotelContent.RoomNames[k]} ({have})", "drink-name"), Spacer(),
                    Btn("-", () => { st.rates[kk] = Mathf.Max(30f, st.rates[kk] - 5f); MarkDirty(); }, "btn-small"), Lbl($"{Money(st.rates[k])}", "price"), Btn("+", () => { st.rates[kk] += 5f; MarkDirty(); }, "btn-small")));
                Add(Lbl($"sleeps {HotelContent.Sleeps[k]}  -  the going rate is about {Money(HotelContent.RackRate[k])}", "drink-meta"));
            }
            Add(Lbl("WHO'S STAYING", "section"));
            if (st.stays.Count == 0) Add(Lbl("Nobody yet.", "hint"));
            foreach (var x in st.stays)
            {
                var it = st.Item(x.room);
                Add(Lbl($"{x.name} ({HotelContent.Crowds[x.crowd].Name.ToLowerInvariant()}{(x.party > 1 ? $", party of {x.party}" : "")}): {(it != null ? HotelContent.RoomNames[(int)HotelContent.KindOf(it.id).Value].ToLowerInvariant() : "a room")}, {Money(x.rate)} a night, {x.nightsLeft} more night{(x.nightsLeft == 1 ? "" : "s")}" + (x.breakfast ? ", with breakfast" : ""), "drink-meta"));
            }
            int dirty = st.roomStatus.FindAll(r => r.dirty && st.Item(r.uid) != null).Count;
            if (dirty > 0) Add(Lbl($"{dirty} room{(dirty == 1 ? "" : "s")} still to be turned round.", "hint"));
        }

        void StaffTab()
        {
            Add(Lbl("Staff", "side-title"));
            Add(Lbl($"Wages {Money(G.WagesPerDay())} a day. Receptionists check guests in and out, housekeepers turn rooms round (from 9) before the 2pm check-ins, a porter carries the bags, a cook runs breakfast from 7 till 10.", "hint"));
            foreach (var m in G.S.staff)
            {
                var mm = m;
                var card = El("card");
                card.Add(Row(Lbl(m.name, "card-title"), Lbl("  " + Hotel.Sim.Roles.Name(m.role), "card-sub"), Spacer(), Lbl(Money(m.wage) + "/day", "price")));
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
                card.Add(Row(Lbl(a.name, "card-title"), Lbl("  " + Hotel.Sim.Roles.Name(a.role), "card-sub"), Spacer(), Lbl(Money(a.wage) + "/day", "price")));
                card.Add(Row(Lbl("Skill", "row-label"), Bar(a.skill / 20f)));
                card.Add(Row(Spacer(), Btn("Hire", () => { var e = G.Hire(aa.uid); if (e != null) Flash(e); else Flash($"{aa.name} starts today.", true); MarkDirty(); }, "btn-small", "btn-good")));
                Add(card);
            }
        }

        void HotelTab()
        {
            var s = G.S;
            Add(Lbl("Your hotel", "side-title"));
            var nameRow = Row(Lbl("Name", "slider-label"));
            var field = new TextField { value = s.hotelName, maxLength = 28 };
            field.style.flexGrow = 1;
            field.RegisterCallback<FocusInEvent>(_ => _run.TextFocused = true);
            field.RegisterCallback<FocusOutEvent>(_ => { _run.TextFocused = false; if (!string.IsNullOrWhiteSpace(field.value)) s.hotelName = field.value.Trim(); });
            nameRow.Add(field);
            Add(nameRow);
            Add(Lbl("BREAKFAST", "section"));
            Add(Lbl("7 till 10 in the breakfast room, if you have a cook and tables. Most guests want it.", "hint"));
            Add(Row(Btn(s.breakfast ? "Breakfast: on" : "Breakfast: off", () => { s.breakfast = !s.breakfast; MarkDirty(); }, "btn-small", s.breakfast ? "toggle-on" : "toggle-off"), Spacer(),
                Btn("-", () => { s.breakfastPrice = Mathf.Max(0f, s.breakfastPrice - 1f); MarkDirty(); }, "btn-small"), Lbl($"{Money(s.breakfastPrice)} a head", "price"), Btn("+", () => { s.breakfastPrice += 1f; MarkDirty(); }, "btn-small")));
            Add(Lbl("FLOOR", "section"));
            foreach (var f in Catalog.Floors) { var ff = f; var b = Btn($"{f.Name}" + (s.floor == f.Id ? "  (yours)" : f.Cost > 0 ? $"  {Money(f.Cost)}" : ""), () => { var e = G.SetFloor(ff.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.floor == f.Id); Add(b); }
            Add(Lbl("WALLS", "section"));
            foreach (var f in Catalog.Walls) { var ff = f; var b = Btn($"{f.Name}" + (s.wall == f.Id ? "  (yours)" : f.Cost > 0 ? $"  {Money(f.Cost)}" : ""), () => { var e = G.SetWall(ff.Id); if (e != null) Flash(e); MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", s.wall == f.Id); Add(b); }
        }

        void MoneyTab()
        {
            var s = G.S;
            Add(Lbl("Money", "side-title"));
            Add(Lbl($"Rent {Money(HotelGame.Rent)} a day, wages {Money(G.WagesPerDay())} a day. Each occupied room costs about £6 a night in energy, and each turnover costs laundry.", "hint"));
            if (s.history.Count == 0) { Add(Lbl("Run a day to see the books.", "hint")); return; }
            foreach (var r in Enumerable.Reverse(s.history).Take(10))
            {
                var card = El("card");
                card.Add(Row(Lbl($"{HotelContent.DayNames[r.day % 7]}, day {r.day + 1}", "card-title"), Spacer(), Lbl((r.profit >= 0 ? "+" : "") + Money(r.profit), r.profit >= 0 ? "good-text" : "bad-text")));
                card.Add(Lbl($"{r.roomsSold}/{r.rooms} rooms ({r.Occupancy * 100:0}%), {r.arrivals} in, {r.departures} out, {r.turnedAway} turned away  -  rooms {Money(r.roomTakings)}, breakfast {Money(r.breakfastTakings)}, laundry and energy {Money(r.cleaning)}, wages {Money(r.wages)}, rent {Money(r.rent)}", "card-sub"));
                Add(card);
            }
            Add(Lbl("WHO KNOWS ABOUT YOU", "section"));
            for (int i = 0; i < HotelContent.Crowds.Count; i++) Add(Row(Lbl(HotelContent.Crowds[i].Plural, "row-label"), Bar(s.awareness[i])));
        }

        // =====================================================================================

        public void ShowTitle()
        {
            var col = Screen0();
            var grid = El("title-grid"); col.Add(grid);
            grid.Add(Lbl("Let's Open A Hotel!", "title-logo"));
            grid.Add(Lbl("Fill the rooms, turn them round in time\nand earn the five-star reviews.", "title-tag"));
            if (_run.HasSave) grid.Add(Btn("Continue", () => { if (_run.Continue()) CloseOverlay(); else Flash("Couldn't load your hotel"); }, "btn-primary", "title-btn"));
            grid.Add(Btn("New hotel", () => ShowNew(), _run.HasSave ? "btn" : "btn-primary", "title-btn"));
            grid.Add(Btn("How to play", () => ShowHelp(), "title-btn"));
            grid.Add(Lbl("Early access: an Orion Arcade original, in the Let's Open A... series. Progress saves in your browser.", "hint"));
            grid.Add(SeriesRow(GamePack.Current?.Slug));
        }

        void ShowNew()
        {
            var m = Modal("A new hotel", "The Albany: a faded townhouse with five rooms along the back, a reception desk, a breakfast room and a lot of potential. Margot runs reception and Teo does the rooms.");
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
            var m = Modal("Good morning", "Each day: breakfast from 7, check-outs by 11, housekeeping turns the rooms round, and new guests check in from 2. Bookings for tonight come in each morning, for rooms they like at a price they'll pay.\n\n" +
                "Rooms earn their rate every night they're occupied. Guests stay one to four nights, and review you when they leave: the room, the lobby, breakfast and how long they waited all count.\n\n" +
                "Tips: hire a breakfast cook on the Staff tab straight away. If guests are waiting for rooms, you need more housekeepers. When you're full and turning people away, build more rooms or raise your rates.");
            m.Add(Btn("Open the doors", () => CloseOverlay(), "btn-primary", "option"));
        }

        void ShowHelp()
        {
            var m = Modal("How to play", "Drag to move the camera, scroll or pinch to zoom, Q and E to turn.\n\n" +
                "Business travellers come midweek for singles, couples at weekends for doubles and suites, families in the holidays for family rooms, tourists in summer, and luxury guests for the suite. Set the rates on the Rooms tab.\n\n" +
                "Housekeepers must turn a room round between guests; if it's not ready at check-in, guests wait in the lobby. Breakfast needs a cook and tables. A porter helps with the bags.\n\n" +
                "Wages, rent, laundry and energy are paid every day: watch the Money tab.");
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        public void ShowReport(HotelRecord r)
        {
            var m = Modal($"{HotelContent.DayNames[r.day % 7]}, day {r.day + 1}: goodnight", null, true);
            var kpis = El("row", "wrap");
            void K(string big, string small, string cls = null) { var k = El("kpi"); k.Add(Lbl(big, "big-num", cls)); k.Add(Lbl(small, "card-sub")); kpis.Add(k); }
            K($"{r.roomsSold}/{r.rooms}", "rooms sold");
            K($"{r.Occupancy * 100:0}%", "occupancy", r.Occupancy < 0.5f ? "bad-text" : r.Occupancy >= 0.9f ? "good-text" : null);
            K($"{r.arrivals} / {r.departures}", "in / out");
            K(Money(r.roomTakings + r.breakfastTakings), "takings");
            K((r.profit >= 0 ? "+" : "") + Money(r.profit), "profit", r.profit >= 0 ? "good-text" : "bad-text");
            K(r.departures > 0 ? $"{r.satisfaction:0}%" : "-", "guest happiness");
            m.Add(kpis);
            m.Add(Lbl($"Rooms {Money(r.roomTakings)} + breakfast {Money(r.breakfastTakings)} - laundry and energy {Money(r.cleaning)} - wages {Money(r.wages)} - rent {Money(r.rent)}", "card-sub"));
            if (r.turnedAway > 0) m.Add(Lbl($"{r.turnedAway} enquiries couldn't find a room they wanted at your rates.", "body"));
            if (r.waited > 0) m.Add(Lbl($"{r.waited} arrivals had to wait for their room to be ready.", "body"));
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
