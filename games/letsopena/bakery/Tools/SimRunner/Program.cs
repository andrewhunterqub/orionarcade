using System;
using System.Linq;
using Bake.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.Testing;

// Headless checks for Let's Open A Bakery! (series task B8):
//   dotnet run -c Release -- test                 quick tests (exit code 1 on failure)
//   dotnet run -c Release -- play [days] [seed]   a scripted player, printing each day
static class Program
{
    static int Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0] : "test";
        if (cmd == "career") return Harness.CareerReport(seed => BakeGame.NewCareer(seed), g => Script((BakeGame)g));
        if (cmd == "scenarios") return Harness.ScenarioReport(seed => BakeGame.NewCareer(seed), g => Script((BakeGame)g));
        if (cmd == "play") { Play(args.Length > 1 ? int.Parse(args[1]) : 28, args.Length > 2 ? ulong.Parse(args[2]) : 1UL, true); return 0; }
        return Tests();
    }

    static BakeGame Play(int days, ulong seed, bool print)
    {
        var g = BakeGame.NewCareer(seed);
        for (int d = 0; d < days; d++)
        {
            Script(g);
            var err = g.Open();
            if (err != null) throw new Exception($"Day {d}: couldn't open: {err}");
            int guard = 0;
            while (!g.Tick(0.5f)) if (++guard > 40000) throw new Exception("Day never ended");
            var r = g.LastDay;
            if (print) Console.WriteLine($"Day {g.S.day + 1,3} {g.S.weather,-6} cust {r.customers,3} served {r.served,3} out {r.walkouts,2} sad {r.disappointed,2} baked {r.baked,3} sold {r.sold,3} waste {r.wasted,3} q {r.quality,3:0} takings £{r.takings,5:0} whs £{r.wholesale,4:0} profit £{r.profit,5:0} sat {r.satisfaction,3:0} rating {g.S.rating:0.0} cash £{g.S.cash,6:0} staff {g.S.staff.Count} {string.Join(" | ", r.moments)}");
            g.NextDay();
        }
        return g;
    }

    /// A sensible baker: bakes more of what sold out and less of what was wasted, takes on orders with a driver.
    static void Script(BakeGame g)
    {
        var s = g.S;
        int Count(int role) => s.staff.Count(m => m.role == role);
        void HireRole(int role) { var a = s.applicants.Where(x => x.role == role).OrderByDescending(x => x.skill).FirstOrDefault(); if (a != null) g.Hire(a.uid); }
        var last = s.history.LastOrDefault();
        if (last != null)
            foreach (var l in s.lines)
            {
                if (BakeContent.Bake(l.id).UnlockDay > s.day) continue;
                if (l.plan == 0 && BakeContent.Bake(l.id).UnlockDay == s.day) { l.plan = 12; continue; }
                if (l.baked > 0 && l.left <= 0 && l.baked >= l.plan) l.plan = (int)(l.plan * 1.2f) + 2;   // only if the ovens fitted it all
                else if (l.left > 3) l.plan = Math.Max(4, l.plan - l.left / 2);
            }
        if (s.day >= 4 && !s.items.Any(i => i.id == "prover") && s.cash > 2500) g.Place("prover", 3, 8, 0);
        if (s.day >= 6 && !s.items.Any(i => i.id == "mixer") && s.cash > 2500) g.Place("mixer", 4, 8, 0);
        BakeDay.Capacity(s, out float on, out float oh, out float hn, out float hh);
        if (on > oh * 1.05f && s.items.Count(i => i.id == "oven") < 3 && s.cash > 3500) g.Place("oven", 6, 8, 0);
        if (hn > hh * 1.05f && Count(Roles.Baker) < 3 && s.cash > 1500) HireRole(Roles.Baker);
        if (s.day >= 4 && Count(Roles.Driver) == 0) HireRole(Roles.Driver);
        if (Count(Roles.Driver) > 0) foreach (var c in BakeContent.Wholesale) if (g.OrderAvailable(c)) g.TakeOrder(c.Id);
    }

    static int Tests()
    {
        void T(string name, Func<string> t) => Harness.T(name, t);
        Harness.Common(seed => BakeGame.NewCareer(seed));
        T("new career opens", () => BakeGame.NewCareer(7).Open());
        T("starting layout is valid", () => BakeGame.NewCareer(1).L.CheckReachability());
        T("a day ends and books balance", () =>
        {
            var g = BakeGame.NewCareer(3); float cash = g.S.cash; g.Open();
            int n = 0; while (!g.Tick(0.5f)) if (++n > 40000) return "never ended";
            var r = g.LastDay;
            if (r.sold < 40) return $"only {r.sold} sold";
            if (r.baked != r.sold + r.wasted + g.S.lines.Sum(l => l.wholesale)) return "bakes don't add up";
            return Math.Abs(g.S.cash - (cash + r.profit + Harness.GoalRewards(g))) > 0.01f ? "cash doesn't match profit" : null;
        });
        T("an empty plan won't open", () => { var g = BakeGame.NewCareer(2); foreach (var l in g.S.lines) l.plan = 0; return g.Open() != null ? null : "opened with nothing baked"; });
        T("ovens limit the bake", () => { var g = BakeGame.NewCareer(2); foreach (var l in g.S.lines) l.plan *= 4; g.Open(); int n = 0; while (!g.Tick(0.5f) && ++n < 40000) { } return g.LastDay.baked < g.S.lines.Sum(l => l.plan) ? null : "baked everything"; });
        T("four weeks without going bust", () => { var g = Play(28, 11, false); return g.S.cash < 0 ? $"cash £{g.S.cash:0}" : null; });
        T("goals progress", () => { var g = Play(21, 5, false); return g.S.goalIndex >= 3 ? null : $"goal index {g.S.goalIndex}"; });
        T("several seeds play a fortnight", () => { for (ulong sd = 20; sd < 26; sd++) Play(14, sd, false); return null; });
        return Harness.Summary();
    }
}
