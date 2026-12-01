using System;
using System.Linq;
using Hotel.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.Testing;

// Headless checks for Let's Open A Hotel! (series task H10):
//   dotnet run -c Release -- test                 quick tests (exit code 1 on failure)
//   dotnet run -c Release -- play [days] [seed]   a scripted hotelier, printing each day
static class Program
{
    static int Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0] : "test";
        if (cmd == "career") return Harness.CareerReport(seed => HotelGame.NewCareer(seed), g => Script((HotelGame)g));
        if (cmd == "scenarios") return Harness.ScenarioReport(seed => HotelGame.NewCareer(seed), g => Script((HotelGame)g));
        if (cmd == "play") { Play(args.Length > 1 ? int.Parse(args[1]) : 28, args.Length > 2 ? ulong.Parse(args[2]) : 1UL, true); return 0; }
        return Tests();
    }

    static HotelGame Play(int days, ulong seed, bool print)
    {
        var g = HotelGame.NewCareer(seed);
        for (int d = 0; d < days; d++)
        {
            Script(g);
            var err = g.Open();
            if (err != null) throw new Exception($"Day {d}: couldn't open: {err}");
            int guard = 0;
            while (!g.Tick(0.5f)) if (++guard > 40000) throw new Exception("Day never ended");
            var r = g.LastDay;
            if (print) Console.WriteLine($"Day {g.S.day + 1,3} in {r.arrivals,2} out {r.departures,2} away {r.turnedAway,2} sold {r.roomsSold,2}/{r.rooms,2} ({r.Occupancy * 100,3:0}%) waited {r.waited,2} bkfst {r.breakfasts,2} rooms £{r.roomTakings,5:0} bkfst £{r.breakfastTakings,4:0} costs £{r.cleaning,4:0} profit £{r.profit,5:0} sat {r.satisfaction,3:0} rating {g.S.rating:0.0} ({g.S.reviewCount}) cash £{g.S.cash,6:0} staff {g.S.staff.Count} {string.Join(" | ", r.moments)}");
            g.NextDay();
        }
        return g;
    }

    static void Script(HotelGame g)
    {
        var s = g.S;
        int Count(int role) => s.staff.Count(m => m.role == role);
        void HireRole(int role) { var a = s.applicants.Where(x => x.role == role).OrderByDescending(x => x.skill).FirstOrDefault(); if (a != null) g.Hire(a.uid); }
        var last = s.history.LastOrDefault();
        if (s.day >= 1 && Count(Roles.Cook) == 0) HireRole(Roles.Cook);
        if (s.day >= 3 && Count(Roles.Porter) == 0 && s.cash > 4000) HireRole(Roles.Porter);
        if (last != null && last.waited > 2 && Count(Roles.Housekeeper) < 3) HireRole(Roles.Housekeeper);
        if (s.day >= 4 && !s.items.Any(i => i.id == "family") && s.cash > 9000) g.Place("family", 0, 5, 0);
        if (last != null && last.turnedAway > 3 && last.Occupancy > 0.85f && s.cash > 8000) foreach (var (x, y) in new[] { (12, 5), (4, 5) }) if (g.Place("double", x, y, 0) == null) break;
        if (s.day >= 8 && !s.items.Any(i => i.id == "chandelier") && s.cash > 3000) g.Place("chandelier", 6, 5, 0);
    }

    static int Tests()
    {
        void T(string name, Func<string> t) => Harness.T(name, t);
        Harness.Common(seed => HotelGame.NewCareer(seed));
        T("new career opens", () => HotelGame.NewCareer(7).Open());
        T("starting layout is valid", () => HotelGame.NewCareer(1).L.CheckReachability());
        T("a day ends and books balance", () =>
        {
            var g = HotelGame.NewCareer(3); float cash = g.S.cash; g.Open();
            int n = 0; while (!g.Tick(0.5f)) if (++n > 40000) return "never ended";
            var r = g.LastDay;
            if (r.arrivals < 1) return "nobody arrived";
            return Math.Abs(g.S.cash - (cash + r.profit + Harness.GoalRewards(g))) > 0.01f ? "cash doesn't match profit" : null;
        });
        T("guests stay several nights and leave", () =>
        {
            var g = Play(6, 4, false);
            return g.S.history.Sum(h => h.departures) > 0 && g.S.history.Sum(h => h.roomsSold) > g.S.history.Sum(h => h.arrivals) ? null : "no multi-night stays";
        });
        T("the expected count doesn't change the save", () => { var g = HotelGame.NewCareer(2); int before = g.S.nextStay; g.Expected(); return g.S.nextStay == before ? null : "nextStay moved"; });
        T("can't sell an occupied room", () => { var g = Play(2, 5, false); var st = g.S.stays.FirstOrDefault(); return st == null || g.Sell(st.room) != null ? null : "sold a room with guests in it"; });
        T("four weeks without going bust", () => { var g = Play(28, 11, false); return g.S.cash < 0 ? $"cash £{g.S.cash:0}" : null; });
        T("several seeds play a fortnight", () => { for (ulong sd = 20; sd < 25; sd++) Play(14, sd, false); return null; });
        return Harness.Summary();
    }
}
