using System;
using System.Linq;
using Orion.LetsOpenA;
using Orion.LetsOpenA.Testing;
using Rest.Sim;

// Headless checks for Let's Open A Restaurant! (series task R8):
//   dotnet run -c Release -- test                 quick tests (exit code 1 on failure)
//   dotnet run -c Release -- play [days] [seed]   a scripted player, printing each day
static class Program
{
    static int Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0] : "test";
        if (cmd == "career") return Harness.CareerReport(seed => RestGame.NewCareer(seed), g => Script((RestGame)g));
        if (cmd == "scenarios") return Harness.ScenarioReport(seed => RestGame.NewCareer(seed), g => Script((RestGame)g));
        if (cmd == "play") { Play(args.Length > 1 ? int.Parse(args[1]) : 28, args.Length > 2 ? ulong.Parse(args[2]) : 1UL, true); return 0; }
        return Tests();
    }

    static RestGame Play(int days, ulong seed, bool print)
    {
        var g = RestGame.NewCareer(seed);
        for (int d = 0; d < days; d++)
        {
            Script(g);
            var err = g.Open();
            if (err != null) throw new Exception($"Day {d}: couldn't open: {err}");
            int guard = 0;
            while (!g.Tick(0.5f)) if (++guard > 40000) throw new Exception("Day never ended");
            var r = g.LastDay;
            if (print) Console.WriteLine($"Day {g.S.day + 1,3} {g.S.weather,-6} parties {r.parties,3} covers {r.covers,3} walkouts {r.walkouts,2} away {r.turnedAway,2} food {r.foodScore,3:0} takings £{r.takings,6:0} profit £{r.profit,6:0} sat {r.satisfaction,3:0} rating {g.S.rating:0.0} ({g.S.reviewCount}) stars {g.S.guideStars} cash £{g.S.cash,7:0} staff {g.S.staff.Count} {string.Join(" | ", r.moments)}");
            g.NextDay();
        }
        return g;
    }

    static void Script(RestGame g)
    {
        var s = g.S;
        int Count(int role) => s.staff.Count(m => m.role == role);
        void HireRole(int role) { var a = s.applicants.Where(x => x.role == role).OrderByDescending(x => x.skill).FirstOrDefault(); if (a != null) g.Hire(a.uid); }
        var last = s.history.LastOrDefault();
        if (s.day >= 1 && Count(Roles.Waiter) < 2) HireRole(Roles.Waiter);
        if (s.day >= 2 && Count(Roles.Porter) == 0) HireRole(Roles.Porter);
        if (s.day >= 3 && !s.items.Any(i => i.id == "candles")) { g.Place("candles", 13, 3, 0); g.Place("candles", 0, 3, 0); }
        if (s.day >= 3 && s.music == 0) s.music = 1;
        if (last != null && last.walkouts + last.turnedAway > 6 && s.cash > 2500 && Count(Roles.Chef) < 3) HireRole(Roles.Chef);
        if (Count(Roles.Chef) >= 2 && s.items.Count(i => i.id == "range") < 2 && s.cash > 3000) g.Place("range", 0, 9, 0);
        if (last != null && last.turnedAway > 4 && s.cash > 2000) foreach (var (x, y) in new[] { (6, 3), (4, 5), (7, 5) }) if (g.Place("table4", x, y, 0) == null) break;
        if (s.day >= 5 && !s.items.Any(i => i.id == "prep") && s.cash > 2500) g.Place("prep", 8, 9, 0);
        if (s.day >= 6 && s.cash > 3000 && !s.items.Any(i => i.id == "frames")) { g.Place("frames", 13, 5, 0); g.Place("bookshelf", 10, 9, 0); }
    }

    static int Tests()
    {
        void T(string name, Func<string> t) => Harness.T(name, t);
        Harness.Common(seed => RestGame.NewCareer(seed));
        T("new career opens", () => RestGame.NewCareer(7).Open());
        T("starting layout is valid", () => RestGame.NewCareer(1).L.CheckReachability());
        T("a day ends and books balance", () =>
        {
            var g = RestGame.NewCareer(3); float cash = g.S.cash; g.Open();
            int n = 0; while (!g.Tick(0.5f)) if (++n > 40000) return "never ended";
            var r = g.LastDay;
            if (r.courses <= 10) return $"only {r.courses} plates";
            if (Math.Abs(g.S.cash - (cash + r.profit + Harness.GoalRewards(g))) > 0.01f) return "cash doesn't match profit";
            return null;
        });
        T("four weeks without going bust", () => { var g = Play(28, 11, false); return g.S.cash < 0 ? $"cash £{g.S.cash:0}" : null; });
        T("goals progress", () => { var g = Play(21, 5, false); return g.S.goalIndex >= 2 ? null : $"goal index {g.S.goalIndex}"; });
        T("several seeds play a fortnight", () => { for (ulong sd = 20; sd < 26; sd++) Play(14, sd, false); return null; });
        T("no chef, no opening", () => { var g = RestGame.NewCareer(9); g.S.staff.RemoveAll(m => m.role == Roles.Chef); return g.Open() != null ? null : "opened without a chef"; });
        T("menu engineering classes every dish on the menu", () =>
        {
            var g = Play(7, 4, false);
            var me = g.MenuEngineering();
            int on = g.S.menu.Count(m => m.on && RestContent.Dish(m.id).UnlockDay <= g.S.day);
            if (me.Count != on) return $"{me.Count} classed, {on} on the menu";
            if (!me.Any(x => x.c == RestGame.DishClass.Star)) return "no stars at all";
            return me.All(x => x.m.soldAvg >= 0) ? null : "negative sales";
        });
        return Harness.Summary();
    }
}
