using System;
using System.Linq;
using Cafe.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.Testing;

// Headless checks for Let's Open A Café! (series task C9):
//   dotnet run -c Release -- test        quick tests (exit code 1 on failure)
//   dotnet run -c Release -- play [days] [seed]   a scripted player, printing each day
static class Program
{
    static int Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0] : "test";
        if (cmd == "career") return Harness.CareerReport(seed => CafeGame.NewCareer(seed), g => Script((CafeGame)g));
        if (cmd == "scenarios") return Harness.ScenarioReport(seed => CafeGame.NewCareer(seed), g => Script((CafeGame)g));
        if (cmd == "play") { Play(args.Length > 1 ? int.Parse(args[1]) : 28, args.Length > 2 ? ulong.Parse(args[2]) : 1UL, true); return 0; }
        return Tests();
    }

    /// A sensible player: hires as the queue grows, adds a cabinet, more seats and a second machine, cleans.
    static CafeGame Play(int days, ulong seed, bool print)
    {
        var g = CafeGame.NewCareer(seed);
        for (int d = 0; d < days; d++)
        {
            Script(g);
            var err = g.Open();
            if (err != null) throw new Exception($"Day {d}: couldn't open: {err}");
            int guard = 0;
            while (!g.Tick(0.5f)) if (++guard > 20000) throw new Exception("Day never ended");
            var r = g.LastDay;
            if (print) Console.WriteLine($"Day {g.S.day + 1,3} {g.S.weather,-6} served {r.served,3}/{r.customers,3} walkouts {r.walkouts,3} noSeat {r.noSeat,3} takings £{r.takings,6:0} profit £{r.profit,6:0} sat {r.satisfaction,3:0} rating {g.S.rating:0.0} ({g.S.reviewCount}) cash £{g.S.cash,7:0} staff {g.S.staff.Count} {string.Join(" | ", r.moments)}");
            g.NextDay();
        }
        return g;
    }

    static void Script(CafeGame g)
    {
        var s = g.S;
        int Count(int role) => s.staff.Count(m => m.role == role);
        void HireRole(int role) { var a = s.applicants.Where(x => x.role == role).OrderByDescending(x => x.skill).FirstOrDefault(); if (a != null) g.Hire(a.uid); }
        var last = s.history.LastOrDefault();
        if (s.day >= 1 && Count(Roles.Counter) == 0) HireRole(Roles.Counter);
        if (s.day >= 2 && !s.items.Any(i => i.id == "cabinet")) g.Place("cabinet", 7, 6, 0);
        if (s.day >= 2) foreach (var m in s.menu) if (CafeContent.Product(m.id).Cat == Cat.Bakery && CafeContent.Product(m.id).UnlockDay <= s.day) m.on = true;
        if (s.day >= 4 && Count(Roles.Cleaner) == 0 && s.cash > 2500) HireRole(Roles.Cleaner);
        if (last != null && last.noSeat > 8 && s.cash > 1500) { foreach (var (x, y) in new[] { (8, 3), (10, 3), (3, 3), (8, 4) }) if (g.Place("table2", x, y, 0) == null) break; }
        if (last != null && last.walkouts > 10 && Count(Roles.Barista) < 3 && s.cash > 1500) HireRole(Roles.Barista);
        if (Count(Roles.Barista) >= 2 && s.items.Count(i => i.id == "espresso") < 2 && s.cash > 2500) g.Place("espresso", 4, 7, 2);
        if (s.day >= 5 && !s.items.Any(i => i.id == "sofa") && s.cash > 2000) g.Place("sofa", 1, 7, 0);
        if (s.day >= 6 && s.items.Count(i => Catalog.Item(i.id).Fn == ItemFn.Decor) < 5 && s.cash > 1200) { g.Place("frames", 0, 3, 0); g.Place("fern", 11, 3, 0); g.Place("bookshelf", 2, 8, 0); }
        if (s.music == 0 && s.day >= 3) s.music = 1;
        if (s.day >= 3) s.loyalty = true;
    }

    static int Tests()
    {
        void T(string name, Func<string> t) => Harness.T(name, t);
        Harness.Common(seed => CafeGame.NewCareer(seed));
        T("new career opens", () => { var g = CafeGame.NewCareer(7); return g.Open(); });
        T("starting layout is valid", () => g0().L.CheckReachability());
        T("a day ends and books balance", () =>
        {
            var g = CafeGame.NewCareer(3); float cash = g.S.cash; g.Open();
            int n = 0; while (!g.Tick(0.5f)) if (++n > 20000) return "never ended";
            var r = g.LastDay;
            if (r.served <= 10) return $"only {r.served} served";
            if (Math.Abs(g.S.cash - (cash + r.profit + Harness.GoalRewards(g))) > 0.01f) return "cash doesn't match profit";
            return null;
        });
        T("four weeks without going bust", () =>
        {
            var g = Play(28, 11, false);
            if (g.S.cash < 0) return $"cash £{g.S.cash:0}";
            if (g.S.history.Last().served < 60) return $"only {g.S.history.Last().served} served on day 28";
            return null;
        });
        T("goals progress", () => { var g = Play(21, 5, false); return g.S.goalIndex >= 3 ? null : $"goal index {g.S.goalIndex}"; });
        T("several seeds play a fortnight", () => { for (ulong sd = 20; sd < 26; sd++) Play(14, sd, false); return null; });
        T("can't build while open", () => { var g = CafeGame.NewCareer(9); g.Open(); return g.Place("plant", 11, 0, 0) != null ? null : "placed while open"; });
        T("no counter, no opening", () => { var g = CafeGame.NewCareer(9); g.S.items.RemoveAll(i => i.id == "counter"); g.L.Rebuild(); return g.Open() != null ? null : "opened without a counter"; });
        T("lending a hand pours a waiting drink", () =>
        {
            var g = CafeGame.NewCareer(4); g.Open();
            int n = 0; while (g.Day.DrinksWaiting == 0 && n++ < 4000) g.Tick(0.25f);
            if (g.Day.DrinksWaiting == 0) return "no drinks ever waited";
            int before = g.Day.DrinksWaiting;
            var msg = g.Day.Pour(1f);
            if (msg == null || !msg.StartsWith("Perfect")) return "pour said: " + msg;
            if (g.Day.PerfectPours != 1) return "perfect pour not counted";
            return g.Day.DrinksWaiting == before - 1 ? null : "drink still waiting";
        });
        T("free Wi-Fi brings in more remote workers", () =>
        {
            float Remote(bool wifi) { var g = CafeGame.NewCareer(4); g.S.wifi = wifi; return new CafeDay(g, new Rng(1)).Expected(CafeContent.Segments.FindIndex(x => x.Id == "remote")); }
            return Remote(true) > Remote(false) * 1.2f ? null : $"{Remote(true):0.0} with, {Remote(false):0.0} without";
        });
        return Harness.Summary();
    }

    static CafeGame g0() => CafeGame.NewCareer(1);
}
