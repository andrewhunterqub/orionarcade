using System;
using System.Linq;
using Gym.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.Testing;

// Headless checks for Let's Open A Gym! (series task Y8): memberships move slowly, so the checks run long.
//   dotnet run -c Release -- test                 quick tests (exit code 1 on failure)
//   dotnet run -c Release -- play [days] [seed]   a scripted owner, printing each day
static class Program
{
    static int Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0] : "test";
        if (cmd == "career") return Harness.CareerReport(seed => GymGame.NewCareer(seed), g => Script((GymGame)g));
        if (cmd == "scenarios") return Harness.ScenarioReport(seed => GymGame.NewCareer(seed), g => Script((GymGame)g));
        if (cmd == "play") { Play(args.Length > 1 ? int.Parse(args[1]) : 28, args.Length > 2 ? ulong.Parse(args[2]) : 1UL, true); return 0; }
        return Tests();
    }

    static GymGame Play(int days, ulong seed, bool print)
    {
        var g = GymGame.NewCareer(seed);
        for (int d = 0; d < days; d++)
        {
            Script(g);
            var err = g.Open();
            if (err != null) throw new Exception($"Day {d}: couldn't open: {err}");
            int guard = 0;
            while (!g.Tick(0.5f)) if (++guard > 40000) throw new Exception("Day never ended");
            var r = g.LastDay;
            if (print && (d % 4 == 0 || d == days - 1)) Console.WriteLine($"Day {g.S.day + 1,3} {(GymContent.January(g.S.day) ? "JAN" : "   ")} members {r.members,4} (+{r.joined} -{r.left}) NY {g.S.members[5],4:0} visits {r.visits,3} waited {r.waited,3} gave up {r.gaveUp,3} classes {r.classes} fees £{r.fees,5:0} pt £{r.ptIncome,4:0} profit £{r.profit,5:0} sat {r.satisfaction,3:0} rating {g.S.rating:0.0} cash £{g.S.cash,7:0} staff {g.S.staff.Count} {string.Join(" | ", r.moments)}");
            g.NextDay();
        }
        return g;
    }

    static void Script(GymGame g)
    {
        foreach (var it in g.S.items) if (it.wear > 60 && g.S.cash > 2000) g.Repair(it.uid);   // keep the kit serviced
        var s = g.S;
        int Count(int role) => s.staff.Count(m => m.role == role);
        void HireRole(int role) { var a = s.applicants.Where(x => x.role == role).OrderByDescending(x => x.skill).FirstOrDefault(); if (a != null) g.Hire(a.uid); }
        var last = s.history.LastOrDefault();
        if (s.day >= 2 && Count(Roles.Cleaner) == 0) HireRole(Roles.Cleaner);
        if (s.day >= 5 && Count(Roles.Trainer) == 0 && s.cash > 2000) HireRole(Roles.Trainer);
        if (s.day >= 3) s.classTimes[1] = true;
        if (last != null && last.gaveUp > 8 && s.cash > 2500)
        {
            foreach (var (id, x, y) in new[] { ("treadmill", 4, 4), ("bike", 4, 7), ("treadmill", 0, 4), ("bench", 9, 1), ("rack", 11, 1), ("bike", 0, 7) })
                if (g.Place(id, x, y, 0) == null) break;
        }
        if (s.day >= 10 && s.music == 1) s.music = 2;
    }

    static int Tests()
    {
        void T(string name, Func<string> t) => Harness.T(name, t);
        Harness.Common(seed => GymGame.NewCareer(seed));
        T("new career opens", () => GymGame.NewCareer(7).Open());
        T("starting layout is valid", () => GymGame.NewCareer(1).L.CheckReachability());
        T("a day ends and books balance", () =>
        {
            var g = GymGame.NewCareer(3); float cash = g.S.cash; g.Open();
            int n = 0; while (!g.Tick(0.5f)) if (++n > 40000) return "never ended";
            var r = g.LastDay;
            if (r.visits < 30) return $"only {r.visits} visits";
            return Math.Abs(g.S.cash - (cash + r.profit + Harness.GoalRewards(g))) > 0.01f ? "cash doesn't match profit" : null;
        });
        T("a dear fee loses members", () =>
        {
            var a = GymGame.NewCareer(5); var b = GymGame.NewCareer(5); b.S.fee = 60;
            for (int d = 0; d < 21; d++) foreach (var g in new[] { a, b }) { g.Open(); int n = 0; while (!g.Tick(0.5f) && ++n < 40000) { } g.NextDay(); }
            return b.S.MembersTotal() < a.S.MembersTotal() ? null : $"£60: {b.S.MembersTotal()}, £32: {a.S.MembersTotal()}";
        });
        T("January brings joiners", () => { var g = Play(60, 6, false); return g.S.GetFlag("ny_peak") > 20 ? null : $"New Year peak {g.S.GetFlag("ny_peak")}"; });
        T("a year without going bust", () => { var g = Play(112, 11, false); return g.S.cash < 0 ? $"cash £{g.S.cash:0}" : null; });
        T("several seeds play a fortnight", () => { for (ulong sd = 20; sd < 25; sd++) Play(14, sd, false); return null; });
        T("a smoothie bar sells smoothies", () =>
        {
            var g = GymGame.NewCareer(5);
            g.S.day = 7; g.S.cash = 50000;
            bool placed = false;
            for (int x = 1; x < g.S.gridW - 3 && !placed; x++) for (int y = 1; y < g.S.gridH - 1 && !placed; y++) if (g.Place("smoothie", x, y, 0) == null) placed = true;
            if (!placed) return "nowhere to put it";
            g.Open(); int k = 0; while (!g.Tick(0.5f)) if (++k > 40000) return "never ended";
            var r = g.LastDay;
            return r.bar > 0 && r.bar > r.barCost ? null : $"takings {r.bar}, cost {r.barCost}";
        });
        return Harness.Summary();
    }
}
