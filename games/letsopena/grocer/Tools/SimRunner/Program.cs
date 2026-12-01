using System;
using System.Linq;
using Orion.LetsOpenA;
using Orion.LetsOpenA.Testing;
using Shop.Sim;

// Headless checks for Let's Open A Shop! (series task G8):
//   dotnet run -c Release -- test                 quick tests (exit code 1 on failure)
//   dotnet run -c Release -- play [days] [seed]   a scripted shopkeeper, printing each day
static class Program
{
    static int Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0] : "test";
        if (cmd == "career") return Harness.CareerReport(seed => ShopGame.NewCareer(seed), g => Script((ShopGame)g));
        if (cmd == "scenarios") return Harness.ScenarioReport(seed => ShopGame.NewCareer(seed), g => Script((ShopGame)g));
        if (cmd == "play") { Play(args.Length > 1 ? int.Parse(args[1]) : 28, args.Length > 2 ? ulong.Parse(args[2]) : 1UL, true); return 0; }
        return Tests();
    }

    static ShopGame Play(int days, ulong seed, bool print)
    {
        var g = ShopGame.NewCareer(seed);
        for (int d = 0; d < days; d++)
        {
            Script(g);
            var err = g.Open();
            if (err != null) throw new Exception($"Day {d}: couldn't open: {err}");
            int guard = 0;
            while (!g.Tick(0.5f)) if (++guard > 40000) throw new Exception("Day never ended");
            var r = g.LastDay;
            if (print) Console.WriteLine($"Day {g.S.day + 1,3} {g.S.weather,-6} cust {r.customers,3} served {r.served,3} out {r.walkouts,3} units {r.units,4} missed {r.missed,3} spoiled {r.spoiled,3} stolen {r.stolen,2} takings £{r.takings,5:0} stock £{r.stockCost,5:0} profit £{r.profit,5:0} sat {r.satisfaction,3:0} rating {g.S.rating:0.0} cash £{g.S.cash,6:0} staff {g.S.staff.Count} {string.Join(" | ", r.moments)}");
            g.NextDay();
        }
        return g;
    }

    /// A sensible shopkeeper: reorders what sold (plus a bit, plus what was missed), adds fixtures and staff as it grows.
    static void Script(ShopGame g)
    {
        var s = g.S;
        int Count(int role) => s.staff.Count(m => m.role == role);
        void HireRole(int role) { var a = s.applicants.Where(x => x.role == role).OrderByDescending(x => x.skill).FirstOrDefault(); if (a != null) g.Hire(a.uid); }
        var last = s.history.LastOrDefault();
        foreach (var l in s.stock)
        {
            var rd = ShopContent.Range(l.id);
            if (rd.UnlockDay > s.day) continue;
            if (rd.UnlockDay == s.day && l.order == 0) { l.order = 15; continue; }
            if (last == null) continue;
            int target = (int)((l.soldToday + l.missedToday * 2) * 1.15f) + 4;
            l.order = Math.Max(0, target - (int)(l.stock * (1f - rd.Spoil)));
        }
        if (s.day >= 1 && Count(Roles.Stacker) == 0) HireRole(Roles.Stacker);
        if (s.day >= 5 && Count(Roles.Security) == 0 && s.cash > 2500) HireRole(Roles.Security);
        if (last != null && last.walkouts > 10 && Count(Roles.Till) < 2 && s.cash > 1200) HireRole(Roles.Till);
        if (Count(Roles.Till) >= 2 && s.items.Count(i => i.id == "till") < 2 && s.cash > 1500) g.Place("till", 10, 1, 0);
        foreach (Fixture f in Enum.GetValues(typeof(Fixture)))
        {
            int need = s.stock.Where(l => ShopContent.Range(l.id).Fixture == f).Sum(l => l.stock + l.order);
            if (need > ShopGame.Capacity(s, f) && s.cash > 2000)
            {
                string id = f switch { Fixture.Shelf => "shelf", Fixture.Fridge => "fridge", Fixture.Produce => "produce", _ => "breadrack" };
                foreach (var (x, y) in new[] { (10, 4), (10, 6), (5, 9), (0, 7), (9, 9) }) if (g.Place(id, x, y, 0) == null) break;
            }
        }
    }

    static int Tests()
    {
        void T(string name, Func<string> t) => Harness.T(name, t);
        Harness.Common(seed => ShopGame.NewCareer(seed));
        T("new career opens", () => ShopGame.NewCareer(7).Open());
        T("starting layout is valid", () => ShopGame.NewCareer(1).L.CheckReachability());
        T("a day ends and books balance", () =>
        {
            var g = ShopGame.NewCareer(3); float cash = g.S.cash; g.Open();
            int n = 0; while (!g.Tick(0.5f)) if (++n > 40000) return "never ended";
            var r = g.LastDay;
            if (r.served < 40) return $"only {r.served} served";
            return Math.Abs(g.S.cash - (cash + r.profit + Harness.GoalRewards(g))) > 0.01f ? "cash doesn't match profit" : null;
        });
        T("fresh stock spoils overnight", () => { var g = ShopGame.NewCareer(4); g.Open(); g.Day.Minute = ShopContent.Close; int n = 0; while (!g.Tick(0.5f) && ++n < 40000) { } return g.LastDay.spoiled > 0 ? null : "nothing spoiled"; });
        T("deliveries respect fixture space", () => { var g = ShopGame.NewCareer(5); foreach (var l in g.S.stock) l.order = 500; g.Open(); int cap = ShopGame.Capacity(g.S, Fixture.Shelf); g.Tick(1000); int on = g.S.stock.Where(l => ShopContent.Range(l.id).Fixture == Fixture.Shelf).Sum(l => l.stock + l.soldToday); return on <= cap + 1 ? null : $"{on} on {cap} of shelving"; });
        T("four weeks without going bust", () => { var g = Play(28, 11, false); return g.S.cash < 0 ? $"cash £{g.S.cash:0}" : null; });
        T("goals progress", () => { var g = Play(21, 5, false); return g.S.goalIndex >= 2 ? null : $"goal index {g.S.goalIndex}"; });
        T("several seeds play a fortnight", () => { for (ulong sd = 20; sd < 26; sd++) Play(14, sd, false); return null; });
        T("a special offer sells more of that range", () =>
        {
            int Sold(string offer)
            {
                var g = ShopGame.NewCareer(6); int n = 0;
                if (offer != null) { var e = g.SetOffer(offer); if (e != null) throw new Exception(e); }
                for (int d = 0; d < 5; d++) { g.S.Line("bread").stock = 600; g.Open(); int k = 0; while (!g.Tick(0.5f)) if (++k > 40000) break; n += g.S.Line("bread").soldToday; g.NextDay(); if (g.PendingEvent != null) g.ChooseEvent(0); }
                return n;
            }
            int plain = Sold(null), deal = Sold("bread");
            Console.WriteLine($"  bread over five days: {plain} normally, {deal} on offer");
            return deal > plain ? null : $"{deal} on offer vs {plain}";
        });
        return Harness.Summary();
    }
}
