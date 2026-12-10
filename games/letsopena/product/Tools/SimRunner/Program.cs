using System;
using System.Linq;
using Make.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.Testing;

// Headless checks for Let's Make A Product! (build step P1):
//   dotnet run -c Release -- test              this game's tests and the shared [series] checks
//   dotnet run -c Release -- play [days] [seed]   a scripted studio, printing each day
//   dotnet run -c Release -- career            when the scripted studio reaches each goal
static class Program
{
    static int Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0] : "test";
        if (cmd == "career") return Harness.CareerReport(seed => MakeGame.NewCareer(seed), g => Script((MakeGame)g));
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
        if (s.cash > 6000 && s.applicants.Count > 0 && s.staff.Count < s.items.Count(i => i.id == "desk") && g.ActiveProjects >= s.staff.Count)
            g.Hire(s.applicants.OrderByDescending(a => a.skill).First().uid);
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
            if (print) Console.WriteLine($"Day {g.S.day + 1,3} fees £{r.fees,6:0} out £{r.boughtIn + r.fixes + r.wages + r.rent,6:0} cash £{g.S.cash,7:0} rep {g.S.reputation,3:0} rating {g.S.rating:0.0} ({g.S.reviewCount}) staff {g.S.staff.Count} jobs {g.ActiveProjects} done {g.S.delivered} clean {g.S.deliveredClean}  {string.Join(" | ", r.moments.Take(3))}");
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
        return Harness.Summary();
    }
}
