using System;
using System.Collections.Generic;
using System.Linq;
using Make.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Orion.LetsOpenA.UI.UiKit;

namespace Make.Game
{
    /// Let's Make A Product!'s screens (build step P3), on the engine's HudShell: the Projects board, client briefs,
    /// gate screens with Andrew as mentor and links to Orion's guide to each stage, and the shared Build, Staff and
    /// Money tabs, title, report, events, trophies, daily challenge and scenarios.
    public sealed class MakeHud : HudShell
    {
        readonly MakeRunner _run;
        readonly Label _cash, _rating, _rep, _jobs;
        int _newsShown;
        MakeGame G => _run.G;

        public const string Orion = "https://oriondesign.xyz/";
        public const string StageGuide = "https://oriondesign.xyz/idea-to-manufacture/#stage-";

        public MakeHud(MakeRunner run) : base("UI/Make", new[] { "Projects", "Briefs", "Staff", "Build", "Money" })
        {
            _run = run;
            _jobs = AddStat("projects");
            _rep = AddStat("reputation");
            _rating = AddStat("rating", "stars");
            _cash = AddStat("cash", "cash");
            AddTopButton("Menu", () => ShowTitle());
            foreach (var (label, mult) in new[] { ("1x", 1f), ("2x", 2f), ("4x", 4f) })
            {
                var m = mult;
                AddSpeed(label, () => { _run.Speed = m; MarkDirty(); });
            }
            AddSpeed("Skip to the end of the day", () => _run.SkipDay());
            SetOpenButton("START THE DAY", () => { _run.OpenUp(); if (G.IsOpen) CloseSide(); MarkDirty(); });
        }

        // =====================================================================================
        //  Every frame
        // =====================================================================================

        public void Update()
        {
            var s = G.S;
            _name.text = s.studioName;
            _dayText.text = $"{MakeContent.DayNames[s.DayOfWeek]}  -  Week {s.Week}, {Names.Seasons[s.Season]}";
            _cash.text = Money(s.cash);
            _cash.EnableInClassList("neg", s.cash < 0);
            _rating.text = s.reviewCount == 0 ? "-" : $"{Stars(s.rating)} {s.rating:0.0}";
            _rep.text = $"{s.reputation:0}";
            _jobs.text = $"{G.ActiveProjects}/{G.MaxProjects}";
            bool open = G.Phase == Phase.Open;
            _clock.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open) _clock.text = G.Clock(Math.Min(G.Minute, MakeGame.DayEnd));
            _openBtn.style.display = G.Phase == Phase.Prep ? DisplayStyle.Flex : DisplayStyle.None;
            _speedBox.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            int i = 0; foreach (var c in _speedBox.Children()) { if (i < 3) c.EnableInClassList("btn-on", Mathf.Approximately(_run.Speed, new[] { 1f, 2f, 4f }[i])); i++; }
            // Anything new from moving a project on (risks surfacing, hand-overs) shows as a toast.
            if (_newsShown > G.News.Count) _newsShown = 0;
            while (_newsShown < G.News.Count && G.Phase == Phase.Prep) { var n = G.News[_newsShown++]; Flash(n, !n.Contains("lawyer") && !n.Contains("fail") && !n.Contains("crack")); }
            UpdateHandsOn(G);
            _mini?.Tick(Time.unscaledDeltaTime);
            ShowGoal(G, "Every goal done. Keep making good products.");
            UpdateShell(_run.Placing);
        }

        // =====================================================================================
        //  Tabs
        // =====================================================================================

        protected override void OnCloseSide() => _run.CancelPlace();

        protected override void FillTab(string t)
        {
            switch (t)
            {
                case "Projects": ProjectsTab(); break;
                case "Briefs": BriefsTab(); break;
                case "Staff": StaffPanel(G, "Researchers suit Discover; designers Define and Concept; engineers and model makers Prototype; test engineers Verify (and find hidden problems); manufacturing engineers Industrialise; brand and marketing Launch. Put people on projects from the Projects tab.", "{0} starts today."); break;
                case "Build": BuildPanel(G, _run, new[] { "Desks", "Kit", "Seating", "Decor", "Lighting" }); break;
                case "Money": MoneyTab(); break;
            }
        }

        void ProjectsTab()
        {
            var s = G.S;
            Add(Lbl("Projects", "side-title"));
            var active = s.projects.Where(p => !p.done).ToList();
            if (active.Count == 0) { Add(Lbl("No projects on. Take on a client brief (Briefs tab).", "hint")); OnSale(); return; }
            Add(Lbl("Each stage ends with a gate. Move on when the evidence is in, or earlier if you must: what you haven't checked stays hidden in the product, and costs more the later it turns up.", "hint"));
            foreach (var p in active)
            {
                var pp = p;
                var st = MakeContent.Stages[p.stage];
                var card = El("card");
                if (p.own)
                {
                    var up = p.upgradeOf > 0 ? MakeContent.Engagement(p.engagement) : null;
                    card.Add(Row(Lbl(up != null ? $"{up.Name}: your {p.product}" : $"Your own {p.product}", "card-title"), Spacer(), Lbl("yours", "price")));
                    card.Add(Lbl($"Stage {p.stage - p.from + 1} of {p.to - p.from + 1}: {st.Name}  -  no deadline, and every bill is yours", "card-sub"));
                }
                else
                {
                    card.Add(Row(Lbl($"{Cap(p.product)} for {p.client}", "card-title"), Spacer(), Lbl(Money(p.fee), "price")));
                    card.Add(Lbl($"{MakeContent.Engagement(p.engagement).Name}  -  stage {p.stage - p.from + 1} of {p.to - p.from + 1}: {st.Name}  -  due day {p.dueDay + 1}" + (s.day > p.dueDay ? " (late)" : ""), "card-sub"));
                }
                card.Add(Row(Lbl("Evidence", "row-label"), Bar(p.Evidence)));
                card.Add(Row(Lbl("Quality", "row-label"), Bar(p.quality / 100f)));
                // What the product's like, in the terms its market cares about most.
                var seg = MakeContent.Segment(p.segment);
                card.Add(Lbl($"For {seg.Name.ToLowerInvariant()}: appeal {MakeGame.Appeal(p):0} (they care about {seg.Says})", "card-sub"));
                foreach (var k in MakeContent.TopWants(seg, 3)) card.Add(Row(Lbl(Make.Sim.Stat.Names[k], "row-label"), Bar(p.stats[k] / 100f)));
                if (p.found + p.surfaced > 0) card.Add(Lbl($"{p.found} problem{(p.found == 1 ? "" : "s")} found and fixed early" + (p.surfaced > 0 ? $", {p.surfaced} turned up the hard way" : ""), "card-sub"));
                // Who's on it: a button per person, on or off.
                var team = El("row", "wrap");
                foreach (var m in s.staff)
                {
                    var mm = m;
                    bool on = p.team.Contains(m.uid);
                    var b = Btn($"{m.name} ({Roles.Name(m.role)})", () => { G.Assign(mm.uid, on ? 0 : pp.id); MarkDirty(); }, "btn-small");
                    b.EnableInClassList("btn-on", on);
                    team.Add(b);
                }
                card.Add(team);
                var hands = G.HandsOnGame(p);
                var gateRow = Row();
                if (hands != null && G.CantHandsOn(p) == null) gateRow.Add(Btn($"Hands-on: {hands.Name}", () => ShowHandsOn(pp), "btn-small", "btn-primary"));
                gateRow.Add(Spacer());
                gateRow.Add(Btn(p.atGate ? "Gate: ready to move on" : "Gate", () => ShowGate(pp), "btn-small", p.atGate ? "btn-good" : "btn"));
                card.Add(gateRow);
                Add(card);
            }
            OnSale();
        }

        /// Clients' products on sale after hand-over: how they're selling against the client's forecast.
        void OnSale()
        {
            var s = G.S;
            if (s.sales.Count == 0) return;
            Add(Lbl("ON SALE", "section"));
            Add(Lbl("Your own products, and your clients' after hand-over. Figures come in on Fridays. A hit does wonders for your reputation; a flop of your own design doesn't.", "hint"));
            foreach (var x in Enumerable.Reverse(s.sales).Take(8))
            {
                var card = El("card");
                string state = x.own && !x.ended ? $"week {x.weeks}" + (x.verdict == "hit" ? ", a hit" : "") : !x.ended ? $"week {x.weeks} of {MakeGame.SaleWeeks}" : x.verdict == "hit" ? "a hit" : x.verdict == "flop" ? "didn't sell" : x.own ? "finished" : "sold steadily";
                card.Add(Row(Lbl(x.own ? $"Your own {x.product}" : $"{Cap(x.product)} for {x.client}", "card-title"), Spacer(), Lbl(state, x.verdict == "hit" ? "good-text" : x.verdict == "flop" ? "bad-text" : "card-sub")));
                card.Add(Lbl($"{x.units:#,0} sold of {x.forecast:#,0} forecast (first twelve weeks)  -  {x.returns:#,0} returned  -  {Money(x.revenue)} of sales  -  appeal {x.appeal:0}", "card-sub"));
                if (x.own)
                {
                    card.Add(Lbl($"Profit so far {Money(x.profit)}  -  {x.stock:#,0} in stock" + (x.incoming > 0 ? $", {x.incoming:#,0} on the way" : "") + $"  -  {Money(x.unitCost)} each to make" + (x.lost > 0 ? $"  -  {x.lost:#,0} sales missed when it sold out" : ""), "card-sub", x.profit >= 0 ? "good-text" : null));
                    if (!x.ended) { var xx = x; var b = Btn(x.reorder ? "Reordering automatically (tap to stop)" : "Not reordering (tap to start)", () => { xx.reorder = !xx.reorder; MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", x.reorder); card.Add(b); }
                    if (x.upgrades > 0) card.Add(Lbl($"{x.upgrades} upgrade{(x.upgrades == 1 ? "" : "s")} put in", "card-sub"));
                    if (G.CantUpgrade(x) == null) card.Add(Btn("Improve it (upgrade project)", () => ShowUpgrades(x), "btn-small"));
                }
                card.Add(Row(Lbl("Forecast", "row-label"), Bar(x.forecast <= 0 ? 0 : Math.Min(1f, x.units / x.forecast))));
                Add(card);
            }
        }

        void BriefsTab()
        {
            var s = G.S;
            Add(Lbl("Client briefs", "side-title"));
            OwnProduct();
            Add(Lbl($"New briefs every Monday. You can run {G.MaxProjects} projects at once (one more than your team). Bigger jobs and harder products come as your reputation grows (now {s.reputation:0}).", "hint"));
            var waiting = G.FamiliesWaitingOnKit();
            if (waiting.Count > 0) Add(Lbl("Clients won't bring you " + string.Join(", ", waiting.ConvertAll(f => $"{f.Name.ToLowerInvariant()} (needs the {Catalog.Item(f.Needs).Name.Split(':')[0].ToLowerInvariant()})")) + " until you have the kit (Build, Kit).", "hint"));
            if (s.offers.Count == 0) { Add(Lbl("Nothing on offer. New briefs on Monday.", "hint")); return; }
            for (int i = 0; i < s.offers.Count; i++)
            {
                int ii = i;
                var b = s.offers[i];
                var e = MakeContent.Engagement(b.engagement);
                var f = MakeContent.Family(b.family);
                var seg = MakeContent.Segments.Find(x => x.Id == b.segment);
                var card = El("card");
                card.Add(Row(Lbl($"{e.Name}: {b.product}", "card-title"), Spacer(), Lbl(Money(b.fee), "price")));
                card.Add(Lbl($"{b.client}  -  {f.Name}, for {seg?.Name.ToLowerInvariant()} (they care about {seg?.Says})  -  {b.days} days", "card-sub"));
                if (b.upgradeOf > 0) card.Add(Lbl("A past client, back with a product you worked on. Repeat clients add to your reputation.", "card-sub", "good-text"));
                card.Add(Lbl(e.Blurb + $" Stages: {MakeContent.Stages[(int)e.From].Name}" + (e.To != e.From ? $" to {MakeContent.Stages[(int)e.To].Name}." : "."), "card-sub"));
                card.Add(Row(Spacer(), Btn("Take it on", () => { var err = G.AcceptBrief(ii); if (err != null) Flash(err); else { Flash($"{b.client}'s {b.product}: put someone on it in Projects.", true); OpenTab("Projects"); } MarkDirty(); }, "btn-small", "btn-good")));
                Add(card);
            }
        }

        string _ownFam, _ownSeg;

        /// The upgrades you could make to one of your own products on sale (DESIGN.md 9a).
        void ShowUpgrades(Sale x)
        {
            var orig = G.S.projects.Find(p => p.id == x.project);
            var m = Modal($"Improve your {x.product}", "An upgrade starts from the product as it is and goes back through only the stages it changes. It goes in as a running change: new stock at the new cost, and a lift in sales. Skip the re-testing and you'll leave new problems in it.", true);
            if (orig != null)
            {
                var seg = MakeContent.Segment(x.segment);
                m.Add(Lbl($"Now: appeal {x.appeal:0} to {seg.Name.ToLowerInvariant()}, {Money(x.unitCost)} each to make, {x.returnRate * 100:0}% returned.", "body"));
                foreach (var k in MakeContent.TopWants(seg, 3)) m.Add(Row(Lbl(Make.Sim.Stat.Names[k], "row-label"), Bar(orig.stats[k] / 100f)));
            }
            foreach (var e in MakeContent.Upgrades)
            {
                var ee = e;
                float tool = MakeContent.Family(x.family).Tooling * e.ToolShare;
                string stages = MakeContent.Stages[(int)e.From].Name + (e.To != e.From ? $" to {MakeContent.Stages[(int)e.To].Name}" : "");
                var card = El("card");
                card.Add(Row(Lbl(e.Name, "card-title"), Spacer(), Lbl(Money(tool), "price")));
                card.Add(Lbl($"{e.Blurb} ({stages}.)", "card-sub"));
                card.Add(Row(Spacer(), Btn("Start it", () => { var p = G.StartUpgrade(x.project, ee.Id); if (p == null) Flash(G.CantUpgrade(x) ?? "Can't start it now"); else { CloseOverlay(); Flash($"{ee.Name}: put someone on it in Projects.", true); OpenTab("Projects"); } MarkDirty(); }, "btn-small", "btn-good")));
                m.Add(card);
            }
            m.Add(Btn("Not now", () => CloseOverlay(), "option"));
        }

        /// Starting a product of your own: pick a product family and who it's for.
        void OwnProduct()
        {
            var s = G.S;
            var why = G.CantStartOwn;
            if (why != null && s.launched == 0 && s.projects.TrueForAll(p => !p.own)) { Add(Lbl($"Your own products: {why}.", "hint")); return; }
            var card = El("card");
            card.Add(Lbl("A product of your own", "card-title"));
            if (why != null) { card.Add(Lbl(why + ".", "card-sub")); Add(card); return; }
            card.Add(Lbl($"Your idea, your money, your margin: all seven stages with no fee coming in, then tooling and stock to pay for at launch. You keep {MakeGame.NetShare * 100:0}% of every sale after the shops take theirs.", "card-sub"));
            var fams = G.OwnFamilies();
            if (_ownFam == null || !fams.Exists(f => f.Id == _ownFam)) _ownFam = fams[0].Id;
            var row = El("row", "wrap");
            foreach (var f in fams) { var ff = f; var b = Btn(f.Name, () => { _ownFam = ff.Id; MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", f.Id == _ownFam); row.Add(b); }
            card.Add(Lbl("WHAT", "section")); card.Add(row);
            if (_ownSeg == null) _ownSeg = MakeContent.Segments[0].Id;
            var row2 = El("row", "wrap");
            foreach (var g in MakeContent.Segments) { var gg = g; var b = Btn(g.Name, () => { _ownSeg = gg.Id; MarkDirty(); }, "btn-small"); b.EnableInClassList("btn-on", g.Id == _ownSeg); row2.Add(b); }
            card.Add(Lbl("WHO FOR", "section")); card.Add(row2);
            var fam = MakeContent.Family(_ownFam); var seg = MakeContent.Segment(_ownSeg);
            card.Add(Lbl($"{seg.Name} care about {seg.Says}. A {fam.Name.ToLowerInvariant()} sells for about {Money(fam.Price)}; tooling up costs about {Money(fam.Tooling)}.", "card-sub"));
            card.Add(Row(Spacer(), Btn("Start it", () =>
            {
                var name = fam.Products[UnityEngine.Random.Range(0, fam.Products.Length)];
                var p = G.StartOwn(_ownFam, _ownSeg, name);
                if (p == null) Flash("Can't start it now"); else { Flash($"Your own {name}: put someone on it in Projects.", true); OpenTab("Projects"); }
                MarkDirty();
            }, "btn-small", "btn-good")));
            Add(card);
        }

        void MoneyTab()
        {
            var s = G.S;
            Add(Lbl("Money", "side-title"));
            Add(TrophyButton(G));
            Add(Lbl($"Rent {Money(MakeGame.Rent)} a day, wages {Money(G.WagesPerDay())} a day. Fees are paid as each stage passes its gate, the rest when you hand over. Prototyping and testing are bought in (a print bureau, a test house) until you have the kit for them (Build, Kit).", "hint"));
            if (s.launched > 0) Add(Lbl($"Your own products: {Money(G.OwnProfit)} profit so far, after tooling and stock.", "hint", G.OwnProfit >= 0 ? "good-text" : "bad-text"));
            Add(Row(Lbl("Reputation", "row-label"), Bar(s.reputation / 100f), Lbl($" {s.reputation:0}", "card-sub")));
            if (s.history.Count == 0) { Add(Lbl("Work a day to see the books.", "hint")); return; }
            foreach (var r in Enumerable.Reverse(s.history).Take(10))
            {
                var card = El("card");
                card.Add(Row(Lbl($"{MakeContent.DayNames[r.day % 7]}, day {r.day + 1}", "card-title"), Spacer(), Lbl((r.profit >= 0 ? "+" : "") + Money(r.profit), r.profit >= 0 ? "good-text" : "bad-text")));
                card.Add(Lbl($"Fees {Money(r.fees)}" + (r.sales != 0 ? $", sales {Money(r.sales)}" : "") + $"  -  bought-in work {Money(r.boughtIn)}" + (r.stock > 0 ? $", tooling and stock {Money(r.stock)}" : "") + (r.fixes > 0 ? $", putting things right {Money(r.fixes)}" : "") + $", wages {Money(r.wages)}, rent {Money(r.rent)}", "card-sub"));
                Add(card);
            }
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        // =====================================================================================
        //  Gates (Andrew at every one)
        // =====================================================================================

        // =====================================================================================
        //  Hands-on activities (the mini-games)
        // =====================================================================================

        MiniGame _mini;

        void ShowHandsOn(Project p)
        {
            var def = G.HandsOnGame(p);
            var game = def == null ? null : MiniGame.Create(def.Id);
            if (game == null) { Flash(G.CantHandsOn(p) ?? "Nothing to do hands-on here"); return; }
            var st = MakeContent.Stages[p.stage];
            var m = Modal($"{def.Name}: {p.product} for {p.client}", null, true);
            m.Add(Lbl($"{st.Name} stage, hands-on", "hint"));
            m.Add(Lbl(def.Blurb, "body"));
            m.Add(Lbl("How to play: " + game.How, "card-sub"));
            if (!string.IsNullOrEmpty(def.Andrew)) m.Add(Lbl($"Andrew: \"{def.Andrew}\"", "card-sub", "good-text"));
            m.Add(Lbl("Do it well and the project moves on faster, gets better, and you might catch a problem while it's cheap to fix. One session per project a day.", "hint"));
            m.Add(Btn("Start", () => PlayHandsOn(p, def, game), "btn-primary", "option"));
            m.Add(Btn("Not now", () => CloseOverlay(), "option"));
        }

        void PlayHandsOn(Project p, MiniGameDef def, MiniGame game)
        {
            var m = Modal($"{def.Name}: {p.product}", null, true);
            float diff = Mathf.Clamp01((MakeContent.Family(p.family).Complexity - 0.8f) / 1.7f);
            game.Build(m, diff);
            game.Done = score => ShowHandsOnResult(p, def, game, score);
            m.Add(Btn("Give up", () => { _mini = null; CloseOverlay(); }, "option"));
            _mini = game;
        }

        void ShowHandsOnResult(Project p, MiniGameDef def, MiniGame game, float score)
        {
            _mini = null;
            string said = G.HandsOn(p.id, def.Id, score);
            var m = Modal($"{def.Name}: {score * 100:0}%", null, true);
            var bar = Bar(score);
            m.Add(bar);
            m.Add(Lbl(game.Summary, "card-sub"));
            m.Add(Lbl(said, "body", score >= 0.6f ? "good-text" : score < 0.35f ? "bad-text" : null));
            m.Add(Btn("Back to the studio", () => { CloseOverlay(); MarkDirty(); }, "btn-primary", "option"));
            _run.Save();
            MarkDirty();
        }

        void ShowGate(Project p)
        {
            var st = MakeContent.Stages[p.stage];
            var m = Modal($"{st.Name} gate: {p.product} for {p.client}", null, true);
            m.Add(Lbl($"\"{st.Question}\"", "goal-text"));
            m.Add(Lbl($"Ready to move on when {st.ReadyWhen}.", "body"));
            m.Add(Row(Lbl("Evidence", "row-label"), Bar(p.Evidence), Lbl($" {p.Evidence * 100:0}%", "card-sub")));
            m.Add(Mentor(Andrew(p)));
            bool last = p.stage >= p.to;
            if (G.IsOpen) m.Add(Lbl("You can move on at the end of the day.", "hint"));
            else
            {
                string go = last && p.own && p.upgradeOf > 0 ? $"Put it in: {Money(MakeGame.OwnCost(p))} for new tooling" : last ? (p.own ? $"Launch it: {Money(MakeGame.LaunchCost(p))} for tooling and {MakeGame.FirstOrder(p):#,0} to start with" : "Hand it over to the client") : $"Move on to {MakeContent.Stages[p.stage + 1].Name}";
                m.Add(Btn(p.Evidence >= 0.99f ? go : go + " (early)", () => { var e = G.MoveOn(p.id); if (e != null) Flash(e); CloseOverlay(); _run.Save(); MarkDirty(); }, p.Evidence >= 0.99f ? "btn-primary" : "btn", "option"));
            }
            m.Add(Btn("Keep working on it", () => CloseOverlay(), "option"));
            m.Add(Btn($"Read more: Orion's guide to {st.Name} (opens oriondesign.xyz)", () => Application.OpenURL(StageGuide + st.Anchor), "btn-small"));
        }

        /// Andrew's line at a gate (draft: Andrew approves every line before release, DESIGN.md 13).
        static string Andrew(Project p)
        {
            float e = p.Evidence;
            if (e >= 0.99f) return "The evidence is in. That's the point of a gate: you know what you're moving on with.";
            if (e >= 0.6f) return $"You're {e * 100:0}% of the way there. Moving on now saves a few days, but whatever you haven't checked comes with you, and it'll cost more when it turns up.";
            return p.stage switch
            {
                0 => "Who did you actually hear that from? Polite interest isn't demand.",
                1 => "What does it cost to make, really? If the target cost isn't written down, it isn't a target.",
                2 => "Is that the only idea you looked at? The first one rarely survives contact with the second.",
                3 => "Has anyone who isn't on the team tried to use it?",
                4 => "It worked on the bench. Has it been dropped, frozen and left in the sun?",
                5 => "Better to find it in the first-off samples than in the warehouse.",
                _ => "Who answers the phone when a customer has a problem?",
            };
        }

        static VisualElement Mentor(string line)
        {
            var c = El("card");
            c.Add(Lbl("Andrew, Orion Design", "card-title"));
            c.Add(Lbl(line, "body"));
            return c;
        }

        // =====================================================================================
        //  Title, intro, help, report
        // =====================================================================================

        public void ShowTitle()
        {
            TitleScreen("Let's Make A Product!", "From a hunch to the shelf: research, concepts, prototypes,\ntesting, tooling and launch.", _run, _run.Continue, "New studio", ShowNew, ShowHelp);
            var grid = _overlay.Q(className: "title-grid");
            if (grid == null) return;
            var row = El("row", "wrap");
            row.style.justifyContent = Justify.Center;
            row.Add(Btn("Made with Orion Design", () => Application.OpenURL(Orion), "btn-small"));
            row.Add(Btn("Got a real product idea? Talk to Orion", () => Application.OpenURL(Orion + "contact/"), "btn-small"));
            grid.Add(row);
        }

        void ShowNew()
        {
            NewGameModal("A new studio", "A spare room, two desks, a laptop and your first client. Prototypes and tests are bought in for now. Do good work, build a reputation, and the bigger jobs will come.", d => { _run.NewCareer(d); CloseOverlay(); ShowIntro(); }, ShowTitle);
        }

        void ShowIntro()
        {
            var m = Modal("Your first morning", null);
            m.Add(Mentor("Hi, I'm Andrew. I've spent years taking products from an idea to something you can make, cost, test and launch, and I'll be at every gate with you.\n\n" +
                "Your first client wants a second view on their phone stand. You're already on it. Each day, start the day and the team works on their projects. When a stage's evidence is in, open its gate and move on.\n\n" +
                "The one rule: you can always move on early, but whatever you haven't checked stays in the product, hidden, and it costs far more when it turns up later. Better choices now prevent expensive reversals later."));
            m.Add(Btn("Let's get started", () => { CloseOverlay(); OpenTab("Projects"); }, "btn-primary", "option"));
        }

        void ShowHelp()
        {
            var m = Modal("How to play", "Drag to move the camera, scroll or pinch to zoom, Q and E to turn.\n\n" +
                "Take on client briefs (Briefs tab) and put people on them (Projects tab). Each day the team works on their projects. Every project goes through Orion Design's stages: Discover, Define, Concept, Prototype, Verify, Industrialise and Launch. Client jobs cover some or all of them.\n\n" +
                "Each stage ends with a gate. When the evidence bar is full, move on. You can move on early to save time, but anything unchecked is left in the product as a hidden problem. Good work and testing find hidden problems while they're cheap to fix; the ones you miss turn up later, cost more the later they do, and clients remember.\n\n" +
                "People suit different stages: researchers Discover, designers Define and Concept, engineers and model makers Prototype, test engineers Verify, manufacturing engineers Industrialise, brand and marketing Launch. Everyone needs a desk, and the spare room holds three.");
            m.Add(SeriesHelp());
            m.Add(Btn("Orion Design's guide to the stages (opens oriondesign.xyz)", () => Application.OpenURL("https://oriondesign.xyz/idea-to-manufacture/"), "option"));
            m.Add(Btn("Back", () => ShowTitle(), "option"));
        }

        public void ShowReport(DayRecord r)
        {
            var m = Modal($"{MakeContent.DayNames[r.day % 7]}, day {r.day + 1}: end of the day", null, true);
            var kpis = El("row", "wrap");
            void K(string big, string small, string cls = null) => Kpi(kpis, big, small, cls);
            K(Money(r.fees), "fees");
            if (r.sales != 0 || G.S.launched > 0) K(Money(r.sales), "own sales");
            K(Money(r.boughtIn + r.fixes + r.stock + r.wages + r.rent), "costs");
            K((r.profit >= 0 ? "+" : "") + Money(r.profit), "profit", r.profit >= 0 ? "good-text" : "bad-text");
            K(G.ActiveProjects.ToString(), "projects on");
            K($"{G.S.reputation:0}", "reputation");
            m.Add(kpis);
            foreach (var mo in r.moments) m.Add(Moment(mo));
            Reviews(m, r.reviews);
            if (r.customers.Count > 0)
            {
                m.Add(Lbl("WHAT BUYERS ARE SAYING", "section"));
                foreach (var rv in r.customers.Take(4))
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
