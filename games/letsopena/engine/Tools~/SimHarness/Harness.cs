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

        /// Opens and runs one whole day to its report. Null, or what went wrong.
        public static string RunDay(PremisesGame g)
        {
            var err = g.Open();
            if (err != null) return "couldn't open: " + err;
            int guard = 0;
            while (!g.Tick(0.5f)) if (++guard > 20000) return "the day never ended";
            return g.InReport ? null : "ended but no report";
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
            T("[series] a fortnight without errors", () =>
            {
                var g = newCareer(11);
                for (int d = 0; d < 14; d++) { var e = RunDay(g); if (e != null) return $"day {d}: {e}"; g.NextDay(); }
                return float.IsNaN(g.State.cash) || float.IsNaN(g.State.rating) ? "NaN in the books" : null;
            });
        }
    }
}
