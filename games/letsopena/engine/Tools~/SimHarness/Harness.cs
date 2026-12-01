using System;

namespace Orion.LetsOpenA.Testing
{
    /// The headless test kit every series game's SimRunner shares (series task E17): a pass/fail counter, a
    /// day-runner, and the checks every premises game should pass whatever it sells. Lives in Tools~ so Unity
    /// never compiles it; each SimRunner.csproj includes it.
    public static class Harness
    {
        static int _pass, _fail;

        public static void T(string name, Func<string> t)
        {
            try { var e = t(); if (e == null) { _pass++; Console.WriteLine("PASS " + name); } else { _fail++; Console.WriteLine("FAIL " + name + ": " + e); } }
            catch (Exception ex) { _fail++; Console.WriteLine("FAIL " + name + ": " + ex); }
        }

        /// Prints "n passed, m failed" and returns the process exit code (1 if anything failed).
        public static int Summary()
        {
            Console.WriteLine($"{_pass} passed, {_fail} failed");
            return _fail == 0 ? 0 : 1;
        }

        /// What the goals done so far have paid (so a test can check cash = start + profit + rewards).
        public static float GoalRewards(PremisesGame g) { float t = 0; for (int i = 0; i < g.GoalCount; i++) if (g.GoalDone(i)) t += g.AllGoals[i].Reward; return t; }

        /// Opens and runs one whole day to its report. Null, or what went wrong.
        public static string RunDay(PremisesGame g)
        {
            var err = g.Open();
            if (err != null) return "couldn't open: " + err;
            int guard = 0;
            while (!g.Tick(0.5f)) if (++guard > 20000) return "the day never ended";
            return g.InReport ? null : "ended but no report";
        }

        /// Plays every scenario with the game's scripted player over a few seeds and prints how often it wins
        /// and how fast (for tuning targets): dotnet run -c Release -- scenarios
        public static int ScenarioReport(Func<ulong, PremisesGame> newCareer, Action<PremisesGame> script)
        {
            var g0 = newCareer(1);
            if (g0.Scenarios == null) { Console.WriteLine("No scenarios"); return 0; }
            foreach (var sc in g0.Scenarios)
            {
                int wins = 0; var days = new System.Collections.Generic.List<int>(); var reached = new System.Collections.Generic.List<string>();
                for (ulong seed = 1; seed <= 5; seed++)
                {
                    var g = newCareer(seed); g.StartScenario(sc.Id);
                    while (g.CheckScenario() == 0)
                    {
                        if (g.PendingEvent != null) g.ChooseEvent(0);
                        script(g);
                        if (RunDay(g) != null) break;
                        g.NextDay();
                    }
                    if (g.State.scenarioResult == 1) { wins++; days.Add(g.State.day); }
                    reached.Add($"{g.State.rating:0.0}★ £{Scenario.TradingProfit(g):0}");
                }
                Console.WriteLine($"{sc.Id,-10} {wins}/5 won" + (days.Count > 0 ? $", in {string.Join(", ", days)} days (limit {sc.Days})" : $" (limit {sc.Days})") + "  reached: " + string.Join(" | ", reached));
            }
            return 0;
        }

        /// Plays a career with the scripted player and prints when each goal was done: dotnet run -c Release -- career
        public static int CareerReport(Func<ulong, PremisesGame> newCareer, Action<PremisesGame> script, int days = 168)
        {
            var g = newCareer(3);
            int last = 0;
            for (int d = 0; d < days; d++)
            {
                if (g.PendingEvent != null) g.ChooseEvent(0);
                script(g);
                if (RunDay(g) != null) break;
                g.NextDay();
                for (int i = 0; i < g.GoalCount; i++) if (g.GoalDone(i) && (last & (1 << i)) == 0) { last |= 1 << i; Console.WriteLine($"day {g.State.day,3}: done \"{g.AllGoals[i].Text}\""); }
            }
            Console.WriteLine($"{g.GoalsDone} of {g.GoalCount} goals in {days} days; next: {g.CurrentGoal?.Text ?? "none"} (cash £{g.State.cash:0}, {g.State.rating:0.0}★ from {g.State.reviewCount})");
            return 0;
        }

        /// The series-wide checks: a new career opens and is reachable, building and selling refunds half,
        /// you can't build while open, hiring and letting go work, the clock and weeks roll on.
        public static void Common(Func<ulong, PremisesGame> newCareer)
        {
            T("[series] new career opens", () => newCareer(7).Open());
            T("[series] starting layout is reachable", () => newCareer(1).L.CheckReachability());
            T("[series] a day runs to its report and the next morning comes", () =>
            {
                var g = newCareer(3); int day = g.State.day;
                var e = RunDay(g); if (e != null) return e;
                g.NextDay();
                return g.State.day == day + 1 && !g.IsOpen && !g.InReport ? null : "didn't move on to the next morning";
            });
            T("[series] no building while open", () =>
            {
                var g = newCareer(4); g.Open();
                var it = g.State.items[0];
                return g.Sell(it.uid) != null ? null : "sold something mid-day";
            });
            T("[series] hire and let go", () =>
            {
                var g = newCareer(5);
                if (g.State.applicants.Count == 0) return "no applicants on day one";
                var a = g.State.applicants[0];
                int n = g.State.staff.Count;
                var e = g.Hire(a.uid); if (e != null) return "hire: " + e;
                if (g.State.staff.Count != n + 1) return "not on the staff";
                e = g.Fire(a.uid); if (e != null) return "let go: " + e;
                return g.State.staff.Count == n ? null : "still on the staff";
            });
            T("[series] every event choice applies", () =>
            {
                var g0 = newCareer(2);
                if (g0.Events == null) return null;
                foreach (var e in g0.Events)
                    for (int i = 0; i < e.Choices.Length; i++)
                    {
                        var g = newCareer(2);
                        g.ForceEvent(e.Id);
                        if (g.PendingEvent != e) return $"{e.Id} didn't wait";
                        float cash = g.State.cash;
                        var text = g.ChooseEvent(i);
                        if (string.IsNullOrEmpty(text)) return $"{e.Id}/{i}: no outcome text";
                        if (g.PendingEvent != null) return $"{e.Id}/{i}: still waiting";
                        if (float.IsNaN(g.State.cash) || float.IsNaN(g.State.rating)) return $"{e.Id}/{i}: NaN";
                        var err = RunDay(g); if (err != null) return $"{e.Id}/{i}: {err}";
                    }
                return null;
            });
            T("[series] events turn up, not too often", () =>
            {
                var g = newCareer(13);
                if (g.Events == null) return null;
                int n = 0;
                for (int d = 0; d < 56; d++)
                {
                    if (g.PendingEvent != null) { n++; g.ChooseEvent(d % g.PendingEvent.Choices.Length); }
                    var e = RunDay(g); if (e != null) return $"day {d}: {e}";
                    g.NextDay();
                }
                return n >= 3 && n <= 18 ? null : $"{n} events in 8 weeks";
            });
            T("[series] trophies: the first comes after day one, none twice", () =>
            {
                var g = newCareer(6);
                if (g.CheckTrophies().Count != 0) return "a trophy before opening";
                var e = RunDay(g); if (e != null) return e;
                var got = g.CheckTrophies();
                if (!got.Exists(t => t.Id == "open")) return "no 'Doors open' trophy";
                g.NextDay();
                return g.CheckTrophies().Count == 0 ? null : "awarded twice";
            });
            T("[series] daily challenge is fair: the same seed plays out the same", () =>
            {
                float Week(ulong seed)
                {
                    var g = newCareer(seed);
                    g.State.mode = 3;
                    for (int d = 0; d < 7; d++)
                    {
                        if (g.PendingEvent != null) g.ChooseEvent(0);
                        var e = RunDay(g); if (e != null) throw new Exception($"day {d}: {e}");
                        g.NextDay();
                    }
                    return g.State.cash;
                }
                float a = Week(20261201UL), b = Week(20261201UL);
                return Math.Abs(a - b) < 0.01f ? null : $"£{a:0} vs £{b:0}";
            });
            T("[series] scenarios set up and end", () =>
            {
                var g0 = newCareer(8);
                if (g0.Scenarios == null) return null;
                foreach (var sc in g0.Scenarios)
                {
                    var g = newCareer(8);
                    if (!g.StartScenario(sc.Id)) return $"{sc.Id}: didn't start";
                    if (g.CurrentScenario != sc) return $"{sc.Id}: not current";
                    if (g.CheckScenario() != 0) return $"{sc.Id}: over before it started";
                    int guard = 0;
                    while (g.CheckScenario() == 0 && ++guard <= sc.Days + 1)
                    {
                        if (g.PendingEvent != null) g.ChooseEvent(0);
                        var e = RunDay(g); if (e != null) return $"{sc.Id}: {e}";
                        g.NextDay();
                    }
                    if (g.CheckScenario() == 0) return $"{sc.Id}: never ended";
                }
                return null;
            });
            T("[series] hands-on: helping out through a day works", () =>
            {
                var g = newCareer(9);
                int helped = 0, missed = 0, guard = 0;
                for (int d = 0; d < 5; d++)
                {
                    var e = g.Open(); if (e != null) return "couldn't open: " + e;
                    while (!g.Tick(0.5f))
                    {
                        if (++guard > 100000) return "a day never ended";
                        if (g.AssistWaiting > 0 && guard % 6 == 0)
                        {
                            bool good = guard % 5 != 0;
                            var msg = g.Assist(good ? 0.9f : 0.1f);
                            if (msg == null) return "nothing happened with jobs waiting";
                            if (good) helped++; else missed++;
                        }
                    }
                    g.NextDay();
                    if (g.PendingEvent != null) g.ChooseEvent(0);
                }
                if (float.IsNaN(g.State.cash) || float.IsNaN(g.State.rating)) return "NaN in the books";
                return helped > 0 ? null : "never anything to help with in five days";
            });
            T("[series] a season ends with a review", () =>
            {
                var g = newCareer(14);
                g.MarkSeasonStart();
                for (int d = 0; d < 28; d++)
                {
                    if (g.PendingEvent != null) g.ChooseEvent(0);
                    var e = RunDay(g); if (e != null) return $"day {d}: {e}";
                    g.NextDay();
                    if (d < 27 && g.SeasonJustEnded) return $"season ended early, on day {d}";
                }
                if (!g.SeasonJustEnded) return "no season end after 28 days";
                var r = g.LastSeason();
                g.MarkSeasonStart();
                if (g.SeasonJustEnded) return "still ending after marking the new season";
                if (r.Season != "Autumn" || r.Year != 1) return $"reviewed {r.Season} year {r.Year}";
                return r.Reviews > 0 ? null : "no reviews counted";
            });
            T("[series] repairs put worn things right", () =>
            {
                var g = newCareer(15);
                var it = g.State.items[0]; it.wear = 80;
                int cost = g.RepairCost(it); float cash = g.State.cash;
                if (cost <= 0) return "a repair costs nothing";
                var e = g.Repair(it.uid); if (e != null) return e;
                if (it.wear != 0) return "still worn";
                if (Math.Abs(g.State.cash - (cash - cost)) > 0.01f) return "wrong charge";
                return g.Repair(it.uid) != null ? null : "repaired something as good as new";
            });
            T("[series] a fortnight without errors", () =>
            {
                var g = newCareer(11);
                for (int d = 0; d < 14; d++) { var e = RunDay(g); if (e != null) return $"day {d}: {e}"; g.NextDay(); }
                return float.IsNaN(g.State.cash) || float.IsNaN(g.State.rating) ? "NaN in the books" : null;
            });
        }
    }
}
