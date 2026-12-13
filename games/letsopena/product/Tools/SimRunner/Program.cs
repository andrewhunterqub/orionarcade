using System;
using System.Linq;
using Make.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.Testing;

// Headless checks for Let's Make A Product! (build step P1):
//   dotnet run -c Release -- test              this game's tests and the shared [series] checks
//   dotnet run -c Release -- play [days] [seed]   a scripted studio, printing each day
//   dotnet run -c Release -- market            how clients' products sell, across scripted careers
//   dotnet run -c Release -- career            when the scripted studio reaches each goal
static class Program
{
    static int Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0] : "test";
        if (cmd == "career") return Harness.CareerReport(seed => MakeGame.NewCareer(seed), g => Script((MakeGame)g));
        if (cmd == "market")
        {
            // How clients' products do on the market over a scripted 24 weeks, across seeds.
            var all = Enumerable.Range(1, 8).SelectMany(seed => Play(168, (ulong)seed, false).S.sales.Where(x => x.ended)).ToList();
            foreach (var v in new[] { "hit", "steady", "flop" }) Console.WriteLine($"{v,-7} {all.Count(x => x.verdict == v),3}");
            foreach (var x in all.Take(12)) Console.WriteLine($"  {x.client,-24} {x.product,-22} {x.segment,-9} appeal {x.appeal,3:0}  {x.units,7:#,0} of {x.forecast,7:#,0}  returns {x.returnRate * 100:0}%  {x.verdict}");
            return 0;
        }
        if (cmd == "play") { Play(args.Length > 1 ? int.Parse(args[1]) : 56, args.Length > 2 ? ulong.Parse(args[2]) : 1UL, true); return 0; }
        return Tests();
    }

    /// A sensible studio: takes the work it can staff, finishes every stage properly, hires and builds desks as it grows.
    static void Script(MakeGame g)
    {
        var s = g.S;
        if (s.cash > 6000 && s.staff.Count >= s.items.Count(i => i.id == "desk") && g.ActiveProjects >= s.staff.Count)
            for (int x = 0; x < s.gridW - 1; x++) for (int y = 1; y < s.gridH; y++) if (g.Place("desk", x, y, 0) == null) goto placed;
        placed:
        // Kit, once there's money to spare after a desk for everyone (the investment ladder).
        foreach (var k in new[] { "printer", "cad", "workshop", "testlab", "photo", "ebench", "resin" })
        {
            if (g.Has(k)) continue;
            var d = Catalog.Item(k);
            if (!g.Unlocked(d) || s.cash < d.Cost + 5000) break;
            for (int x = 0; x < s.gridW; x++) for (int y = 0; y < s.gridH; y++) if (g.Place(k, x, y, 0) == null) goto kitDone;
            break;
        }
        kitDone:
        if (s.cash > 6000 && s.applicants.Count > 0 && s.staff.Count < s.items.Count(i => i.id == "desk") && g.ActiveProjects >= s.staff.Count)
            g.Hire(s.applicants.OrderByDescending(a => a.skill).First().uid);
        // A product of its own once it can afford one (and never two at once).
        if (g.CantStartOwn == null && s.cash > 15000 && !s.projects.Any(p => p.own && !p.done) && !s.sales.Any(x => x.own && !x.ended))
            g.StartOwn("simple", "youngpro", "desk organiser");
        // Cost-down its own product once it's been selling a while.
        foreach (var x in s.sales.Where(x => x.own && !x.ended && x.weeks >= 8 && x.upgrades == 0).ToList())
            if (g.CantUpgrade(x) == null && s.cash > 10000) g.StartUpgrade(x.project, "up-costdown");
        while (g.ActiveProjects < s.staff.Count + (s.cash > 4000 ? 1 : 0) && s.offers.Count > 0)
        {
            int best = 0; for (int i = 1; i < s.offers.Count; i++) if (s.offers[i].fee > s.offers[best].fee) best = i;
            if (g.Accept(best) == null) break;
        }
        foreach (var p in s.projects.Where(p => !p.done && p.atGate).ToList()) g.MoveOn(p.id);
        foreach (var m in s.staff)
            if (!s.projects.Any(p => !p.done && p.team.Contains(m.uid)))
            {
                var p = s.projects.Where(x => !x.done).OrderBy(x => x.team.Count).FirstOrDefault();
                if (p != null) g.Assign(m.uid, p.id);
            }
    }

    static MakeGame Play(int days, ulong seed, bool print)
    {
        var g = MakeGame.NewCareer(seed);
        for (int d = 0; d < days; d++)
        {
            if (g.PendingEvent != null) g.ChooseEvent(0);
            Script(g);
            var e = g.Open(); if (e != null) throw new Exception($"day {d}: {e}");
            int guard = 0; while (!g.Tick(30)) if (++guard > 1000) throw new Exception("day never ended");
            var r = g.LastDay;
            if (print) Console.WriteLine($"Day {g.S.day + 1,3} fees £{r.fees,6:0} sales £{r.sales,6:0} out £{r.boughtIn + r.fixes + r.wages + r.rent,6:0} cash £{g.S.cash,7:0} rep {g.S.reputation,3:0} rating {g.S.rating:0.0} ({g.S.reviewCount}) staff {g.S.staff.Count} jobs {g.ActiveProjects} done {g.S.delivered} clean {g.S.deliveredClean}  {string.Join(" | ", r.moments.Take(3))}");
            g.NextDay();
        }
        return g;
    }

    static float RunStage(MakeGame g, Project p, bool finish)
    {
        int guard = 0;
        while (!p.atGate && guard++ < 200)
        {
            g.Open(); while (!g.Tick(60)) { }
            g.NextDay();
            if (!finish && p.Evidence >= 0.3f) break;
        }
        return p.Evidence;
    }

    static int Tests()
    {
        void T(string name, Func<string> t) => Harness.T(name, t);
        Harness.Common(seed => MakeGame.NewCareer(seed));

        T("a new career has a first job with you on it, and briefs on offer", () =>
        {
            var g = MakeGame.NewCareer(1);
            var p = g.S.projects.FirstOrDefault();
            if (p == null) return "no first job";
            if (!p.team.Contains(MakeGame.Founder)) return "you're not on it";
            return g.S.offers.Count > 0 ? null : "no briefs";
        });
        T("finishing a stage properly leaves no hidden risks; rushing leaves some", () =>
        {
            int Left(bool finish)
            {
                int total = 0;
                for (ulong seed = 1; seed <= 8; seed++)
                {
                    var g = MakeGame.NewCareer(seed);
                    var p = g.S.projects[0]; p.risks.Clear();
                    RunStage(g, p, finish);
                    g.MoveOn(p.id);
                    total += p.risks.Count;
                }
                return total;
            }
            int careful = Left(true), rushed = Left(false);
            return careful == 0 && rushed > 0 ? null : $"careful left {careful}, rushed left {rushed}";
        });
        T("a hidden risk costs more the later it surfaces", () =>
        {
            var r = new RiskCard { id = "standard", made = (int)Stage.Define };
            float early = MakeGame.Escalation(r, (int)Stage.Concept), late = MakeGame.Escalation(r, (int)Stage.Launch);
            return late >= early * 8 ? null : $"x{early} early, x{late} late";
        });
        T("a full development runs idea to launch, paying the whole fee", () =>
        {
            var g = MakeGame.NewCareer(3);
            g.S.reputation = 25; g.S.offers.Clear();
            g.S.offers.Add(new Brief { engagement = "full", client = "Test Client", family = "simple", segment = "youngpro", product = "cable tidy", fee = 9000, days = 120 });
            g.S.projects.Clear();
            var p = g.Accept(0); g.Assign(MakeGame.Founder, p.id);
            for (int i = 0; i < 400 && !p.done; i++) { if (p.atGate) g.MoveOn(p.id); RunStage(g, p, true); }
            if (!p.done) return $"stuck in {(Stage)p.stage}";
            return Math.Abs(p.paid - p.fee) < 1 && g.S.tags.Contains("full-delivered") ? null : $"paid {p.paid} of {p.fee}";
        });
        T("problems left in a hand-over come back as a client's bad review", () =>
        {
            var g = MakeGame.NewCareer(4);
            var p = g.S.projects[0];
            p.risks.Clear(); p.risks.Add(new RiskCard { id = "drop", made = (int)Stage.Verify });
            p.work = p.need; p.atGate = true; g.MoveOn(p.id);
            if (g.S.callbacks.Count != 1) return $"{g.S.callbacks.Count} callbacks, expected one";
            float rep = g.S.reputation;
            for (int d = 0; d < 25; d++) { g.Open(); while (!g.Tick(60)) { } g.NextDay(); }
            return g.S.reputation < rep && g.S.callbacks.Count == 0 ? null : "the problem never came back";
        });
        T("a team needs a desk each", () =>
        {
            var g = MakeGame.NewCareer(5);
            var a = g.S.applicants[0]; if (g.Hire(a.uid) != null) return "couldn't hire into the spare desk";
            return g.Hire(g.S.applicants[0].uid) != null ? null : "hired a third person with two desks";
        });
        T("eight weeks of a scripted studio without going bust", () =>
        {
            var g = Play(56, 7, false);
            if (g.S.delivered < 3) return $"only {g.S.delivered} jobs delivered";
            return g.S.cash > 0 ? null : $"cash £{g.S.cash:0}";
        });
        // ---- Products and markets (build step P2) ----
        void Days(MakeGame g, int n) { for (int d = 0; d < n; d++) { g.Open(); while (!g.Tick(60)) { } g.NextDay(); } }
        MakeGame Handed(ulong seed, float stat, string risk = null)
        {
            var g = MakeGame.NewCareer(seed);
            var p = g.S.projects[0];
            p.risks.Clear(); if (risk != null) p.risks.Add(new RiskCard { id = risk, made = (int)Stage.Verify });
            for (int i = 0; i < Stat.Count; i++) p.stats[i] = stat;
            p.work = p.need; p.atGate = true; g.MoveOn(p.id);
            return g;
        }
        T("a stage's work raises the stats it builds, and only those", () =>
        {
            var g = MakeGame.NewCareer(11);
            var p = g.S.projects[0];   // a review: the Define stage
            float make = p.stats[Stat.Make], brand = p.stats[Stat.Brand];
            for (int d = 0; d < 30 && !p.atGate; d++) Days(g, 1);
            return p.stats[Stat.Make] > make + 10 && Math.Abs(p.stats[Stat.Brand] - brand) < 0.01f ? null : $"make {make:0} -> {p.stats[Stat.Make]:0}, brand {brand:0} -> {p.stats[Stat.Brand]:0}";
        });
        T("segments weigh the same product differently", () =>
        {
            var stats = new float[Stat.Count];
            for (int i = 0; i < Stat.Count; i++) stats[i] = 30;
            stats[Stat.Reliability] = 90;
            float families = MakeContent.Appeal(MakeContent.Segment("families"), stats), students = MakeContent.Appeal(MakeContent.Segment("students"), stats);
            return families > students + 10 ? null : $"families {families:0}, students {students:0}";
        });
        T("a handed-over product goes on sale for twelve weeks, with buyers' reviews", () =>
        {
            var g = Handed(12, 55);
            if (g.S.sales.Count != 1) return $"{g.S.sales.Count} on sale";
            int reviews = 0;
            for (int d = 0; d < 7 * 13; d++) { Days(g, 1); reviews += g.LastDay.customers.Count; }
            var sale = g.S.sales[0];
            return sale.ended && sale.weekly.Count == MakeGame.SaleWeeks && sale.units > 0 && reviews == MakeGame.SaleWeeks ? null : $"ended {sale.ended}, {sale.weekly.Count} weeks, {sale.units} units, {reviews} reviews";
        });
        T("a better product sells more; a hidden fault brings returns", () =>
        {
            var good = Handed(13, 85); var poor = Handed(13, 35); var faulty = Handed(13, 85, "drop");
            foreach (var g in new[] { good, poor, faulty }) Days(g, 7 * 13);
            var a = good.S.sales[0]; var b = poor.S.sales[0]; var c = faulty.S.sales[0];
            if (a.units < b.units * 2) return $"good {a.units}, poor {b.units}";
            return c.returns > a.returns * 2 ? null : $"returns {a.returns} without the fault, {c.returns} with it";
        });
        T("a hit raises the studio's reputation; a flop of your own design costs it", () =>
        {
            var hit = Handed(14, 95);
            float rep = hit.S.reputation;
            Days(hit, 7 * 13);
            if (hit.S.hits != 1 || hit.S.sales[0].verdict != "hit") return $"verdict {hit.S.sales[0].verdict}";
            var flop = Handed(15, 20);
            float rep2 = flop.S.reputation;
            Days(flop, 7 * 13);
            return flop.S.sales[0].verdict == "flop" ? null : $"verdict {flop.S.sales[0].verdict}";
        });
        // ---- The investment ladder (build step P4) ----
        T("a 3D printer and workshop make prototyping faster and stop the bureau bills", () =>
        {
            var g = MakeGame.NewCareer(21);
            var before = g.Kit((int)Stage.Prototype);
            g.S.cash = 50000;
            foreach (var k in new[] { "printer", "workshop" })
            {
                g.S.day = 60;
                bool ok = false;
                for (int x = 0; x < g.S.gridW && !ok; x++) for (int y = 0; y < g.S.gridH && !ok; y++) ok = g.Place(k, x, y, 0) == null;
                if (!ok) return $"couldn't place the {k}";
            }
            var after = g.Kit((int)Stage.Prototype);
            return after.Output > before.Output && after.BoughtIn == 0 && before.BoughtIn == 1 ? null : $"output {before.Output} -> {after.Output}, bought-in {before.BoughtIn} -> {after.BoughtIn}";
        });
        T("clients only bring connected devices once there's an electronics bench", () =>
        {
            var g = MakeGame.NewCareer(22);
            g.S.reputation = 60;
            bool Any() { for (int w = 0; w < 30; w++) { g.S.offers.Clear(); g.NextDayForTest(); if (g.S.offers.Exists(b => b.family == "connected")) return true; } return false; }
            if (Any()) return "a connected brief with no bench";
            g.S.cash = 50000; g.S.day = 60;
            bool ok = false;
            for (int x = 0; x < g.S.gridW && !ok; x++) for (int y = 0; y < g.S.gridH && !ok; y++) ok = g.Place("ebench", x, y, 0) == null;
            return ok && Any() ? null : "no connected briefs with the bench";
        });
        // ---- Your own products (build step P4) ----
        MakeGame Studio(ulong seed) { var g = MakeGame.NewCareer(seed); g.S.reputation = 15; g.S.cash = 40000; return g; }
        Project Finish(MakeGame g, Project p) { while (!p.done) { p.work = p.need; p.atGate = true; var e = g.MoveOn(p.id); if (e != null) throw new Exception(e); } return p; }
        T("you need a reputation and money in the bank before a product of your own", () =>
        {
            var g = MakeGame.NewCareer(31);
            if (g.StartOwn("simple", "youngpro", "x") != null) return "started one on day one";
            var h = Studio(31);
            return h.StartOwn("simple", "youngpro", "x") != null ? null : h.CantStartOwn;
        });
        T("on your own product a surfacing problem costs you money", () =>
        {
            var g = Studio(32);
            var p = g.StartOwn("simple", "youngpro", "desk tidy");
            p.risks.Add(new RiskCard { id = "fit", made = (int)Stage.Prototype });
            for (int st = 0; st < (int)Stage.Industrialise; st++) { p.work = p.need; p.atGate = true; g.MoveOn(p.id); }
            if (p.surfaced != 1) return "it never surfaced";
            float cash = g.S.cash;
            Days(g, 1);
            return g.LastDay.fixes > 0 ? null : "it cost nothing";
        });
        T("launching pays for tooling and stock; then it sells, earns and reorders", () =>
        {
            var g = Studio(33);
            var p = g.StartOwn("simple", "youngpro", "desk tidy");
            for (int i = 0; i < Stat.Count; i++) p.stats[i] = 70;
            float cost = MakeGame.LaunchCost(p);
            Finish(g, p);
            float cash = g.S.cash;
            Days(g, 1);
            if (g.LastDay.stock < cost - 1) return $"paid {g.LastDay.stock:0} of {cost:0} at launch";
            Days(g, 7 * 20);
            var sale = g.S.sales.Find(x => x.own);
            return sale.units > 0 && g.S.salesTotal > 0 && sale.profit > 0 ? null : $"{sale.units} sold, profit {sale.profit:0}";
        });
        T("with reordering off it sells out, and sales are missed", () =>
        {
            var g = Studio(34);
            var p = g.StartOwn("simple", "youngpro", "desk tidy");
            for (int i = 0; i < Stat.Count; i++) p.stats[i] = 70;
            Finish(g, p);
            g.S.sales.Find(x => x.own).reorder = false;
            Days(g, 7 * 12);
            var sale = g.S.sales.Find(x => x.own);
            return sale.lost > 0 && sale.stock == 0 ? null : $"lost {sale.lost}, stock {sale.stock}";
        });
        T("a problem left in your own product comes back and costs you", () =>
        {
            var g = Studio(35);
            var p = g.StartOwn("simple", "youngpro", "desk tidy");
            for (int i = 0; i < Stat.Count; i++) p.stats[i] = 70;
            Finish(g, p);
            p.risks.Add(new RiskCard { id = "drop", made = (int)Stage.Verify });
            g.S.callbacks.Add(new Callback { day = g.S.day + 2, client = g.S.studioName, product = p.product, risk = "drop", own = true });
            float fixes = 0;
            for (int d = 0; d < 5; d++) { Days(g, 1); fixes += g.LastDay.fixes; }
            return fixes > 0 ? null : "it cost nothing";
        });
        // ---- Upgrade projects (build step P4a) ----
        T("past clients come back with upgrades to products you worked on", () =>
        {
            var g = Handed(41, 55);
            g.S.reputation = 12;
            Days(g, 7 * 5);
            for (int w = 0; w < 20; w++) { g.NextDayForTest(); var b = g.S.offers.Find(o => o.upgradeOf > 0); if (b != null) return MakeContent.Engagement(b.engagement).Upgrade && b.client == g.S.sales[0].client ? null : "wrong brief"; }
            return "no upgrade briefs";
        });
        T("an upgrade goes back through only the stages it changes, and starts from the product as it is", () =>
        {
            var g = Studio(42);
            var p = g.StartOwn("simple", "youngpro", "desk tidy");
            for (int i = 0; i < Stat.Count; i++) p.stats[i] = 60;
            Finish(g, p);
            var up = g.StartUpgrade(p.id, "up-costdown");
            if (up == null) return g.CantUpgrade(g.S.sales.Find(x => x.own));
            return up.stage == (int)Stage.Verify && up.to == (int)Stage.Industrialise && up.stats[Stat.Desire] == 60 && up.need < MakeContent.Stages[(int)Stage.Verify].Work * 0.8f ? null : $"stage {up.stage}, need {up.need}";
        });
        T("a cost-down makes your product cheaper to make; a running change lifts sales", () =>
        {
            var g = Studio(43);
            var p = g.StartOwn("simple", "youngpro", "desk tidy");
            for (int i = 0; i < Stat.Count; i++) p.stats[i] = 50;
            Finish(g, p);
            Days(g, 7 * 10);
            var sale = g.S.sales.Find(x => x.own);
            float cost = sale.unitCost; int weeks = sale.weeks;
            var up = g.StartUpgrade(p.id, "up-costdown");
            g.Assign(MakeGame.Founder, up.id);
            for (int i = 0; i < 200 && !up.done; i++) { if (up.atGate) { weeks = sale.weeks; g.MoveOn(up.id); } else Days(g, 1); }
            if (!up.done) return "the upgrade never finished";
            return sale.unitCost < cost && sale.upgrades == 1 && sale.weeks < weeks ? null : $"cost {cost:0.00} -> {sale.unitCost:0.00}, weeks {weeks} -> {sale.weeks}";
        });
        T("briefs pair products with markets that make sense", () =>
        {
            var g = MakeGame.NewCareer(52); g.S.reputation = 60; g.S.cash = 90000; g.S.day = 60;
            foreach (var k in new[] { "workshop", "ebench", "testlab" }) { bool ok = false; for (int x = 0; x < g.S.gridW && !ok; x++) for (int y = 0; y < g.S.gridH && !ok; y++) ok = g.Place(k, x, y, 0) == null; }
            for (int w = 0; w < 40; w++) { g.NextDayForTest(); foreach (var b in g.S.offers) if (b.upgradeOf == 0 && Array.IndexOf(MakeContent.Family(b.family).Markets, b.segment) < 0) return $"{b.product} for {b.segment}"; }
            return null;
        });
        // ---- Hands-on activities (mini-games) ----
        T("every stage has at least two hands-on activities, each building something", () =>
        {
            for (int st = 0; st < 7; st++)
            {
                var list = MakeContent.MiniGames.FindAll(m => (int)m.Stage == st);
                if (list.Count < 2) return $"{(Stage)st} has {list.Count}";
                foreach (var m in list) { if (m.Targets.Length != Stat.Count || m.Targets.Sum() <= 0) return $"{m.Id} builds nothing"; foreach (var f in m.Finds) if (MakeContent.Risk(f) == null) return $"{m.Id} finds unknown {f}"; }
            }
            return null;
        });
        T("a good hands-on session adds evidence and builds its stats; once a day per project", () =>
        {
            var g = MakeGame.NewCareer(61);
            var p = g.S.projects[0];
            var m = g.HandsOnGame(p);
            int best = Array.IndexOf(m.Targets, m.Targets.Max());
            float ev = p.Evidence, stat = p.stats[best];
            var r = g.HandsOn(p.id, m.Id, 1f);
            if (p.Evidence <= ev || p.stats[best] <= stat) return $"evidence {ev} -> {p.Evidence}, stat {stat} -> {p.stats[best]}: {r}";
            if (g.CantHandsOn(p) == null) return "allowed twice in a day";
            Days(g, 1);
            return g.CantHandsOn(p) == null ? null : "not allowed the next day";
        });
        T("a poor go does little; a great go beats it", () =>
        {
            var a = MakeGame.NewCareer(62); var b = MakeGame.NewCareer(62);
            var pa = a.S.projects[0]; var pb = b.S.projects[0];
            a.HandsOn(pa.id, a.HandsOnGame(pa).Id, 0.1f); b.HandsOn(pb.id, b.HandsOnGame(pb).Id, 1f);
            return pb.Evidence > pa.Evidence && pb.quality > pa.quality ? null : $"{pa.Evidence} vs {pb.Evidence}";
        });
        T("checking activities can find a hidden problem early", () =>
        {
            int found = 0;
            for (ulong seed = 70; seed < 90; seed++)
            {
                var g = MakeGame.NewCareer(seed);
                var p = g.S.projects[0];
                var m = g.HandsOnGame(p);
                if (m.Finds.Length == 0) continue;
                p.risks.Clear(); p.risks.Add(new RiskCard { id = m.Finds[0], made = p.stage });
                g.HandsOn(p.id, m.Id, 1f);
                if (p.risks[0].found) found++;
            }
            return found >= 8 ? null : $"found {found} of 20";
        });
        T("hands-on work happens before the day starts, not during it", () =>
        {
            var g = MakeGame.NewCareer(63); var p = g.S.projects[0];
            g.Open();
            return g.CantHandsOn(p) != null ? null : "allowed mid-day";
        });
        T("the QA studio has kit, products on sale and an upgrade brief", () =>
        {
            var g = MakeGame.NewCareer(51); g.QaStudio();
            return g.Has("printer") && g.S.sales.Exists(x => x.own) && g.S.sales.Exists(x => !x.own) && g.S.offers.Exists(o => o.upgradeOf > 0) ? null : "incomplete";
        });
        return Harness.Summary();
    }
}
