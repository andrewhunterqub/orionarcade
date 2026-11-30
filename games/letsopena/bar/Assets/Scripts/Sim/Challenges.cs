using System;
using System.Collections.Generic;
using System.Linq;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    /// Maggie's weekly challenges (post-career, owner request): once the acts are done, a fresh objective
    /// every Monday, scaled from the bar's own recent nights, with cash and reputation for finishing it.
    public sealed class ChallengeDef
    {
        public string Id;
        public Func<GameState, bool> Fits;                  // suits this bar right now
        public Func<GameState, int> Target;                  // set on Monday from recent form
        public Func<string, int, string> Text;               // (unused id, target) -> what to do
        public Func<Game, int, int> Progress;                // how far through the week's target
        public int Reward = 1500;
    }

    public static class Challenges
    {
        public const string Flag = "wk_";
        public static int StreakBonus(int streak) => Math.Min(5, streak) * 250;

        static IEnumerable<NightRecord> ThisWeek(GameState s) => s.history.Where(h => h.day >= s.weeklyStart);
        static IEnumerable<NightRecord> Recent(GameState s, int nights) => s.history.Skip(Math.Max(0, s.history.Count - nights));
        static int Round(float v, int to) => Math.Max(to, (int)Math.Round(v / to) * to);

        public static readonly List<ChallengeDef> All = new List<ChallengeDef>
        {
            new ChallengeDef { Id = "big_night", Fits = s => true,
                Target = s => Round(Recent(s, 28).Select(h => h.takings).DefaultIfEmpty(1000).Max() * 1.12f, 50),
                Text = (_, t) => $"Take £{t:#,0} in a single night (a new record)",
                Progress = (g, t) => (int)ThisWeek(g.S).Select(h => h.takings).DefaultIfEmpty(0).Max() },
            new ChallengeDef { Id = "profit_week", Fits = s => true, Reward = 2000,
                Target = s => Round(Math.Max(1500, Economy.LastWeek(s).Profit) * 1.15f, 100),
                Text = (_, t) => $"Make £{t:#,0} profit this week",
                Progress = (g, t) => (int)ThisWeek(g.S).Sum(h => h.profit) },
            new ChallengeDef { Id = "packed", Fits = s => true,
                Target = s => Round(Recent(s, 14).Select(h => h.customers).DefaultIfEmpty(80).Max() * 1.1f, 5),
                Text = (_, t) => $"Serve {t} customers in one night",
                Progress = (g, t) => ThisWeek(g.S).Select(h => h.customers).DefaultIfEmpty(0).Max() },
            new ChallengeDef { Id = "no_walkouts", Fits = s => true,
                Target = s => 2,
                Text = (_, t) => "Get through Friday and Saturday with nobody walking out",
                Progress = (g, t) => ThisWeek(g.S).Count(h => (h.day % 7 == 4 || h.day % 7 == 5) && h.walkouts == 0 && h.customers > 0) },
            new ChallengeDef { Id = "happy", Fits = s => true,
                Target = s => 3,
                Text = (_, t) => $"Three nights this week at 75% satisfaction or better",
                Progress = (g, t) => ThisWeek(g.S).Count(h => h.satisfaction >= 75) },
            new ChallengeDef { Id = "events", Fits = s => s.agency.Count > 0,
                Target = s => 3,
                Text = (_, t) => "Host three event nights this week, at least one a hit",
                Progress = (g, t) => { var ev = ThisWeek(g.S).Where(h => !string.IsNullOrEmpty(h.eventName)).ToList(); return ev.Any(h => h.eventOutcome == "Hit" || h.eventOutcome == "Viral hit") ? Math.Min(3, ev.Count) : Math.Min(2, ev.Count); } },
            new ChallengeDef { Id = "regulars", Fits = s => true,
                Target = s => 3,
                Text = (_, t) => "Win over three new regulars this week",
                Progress = (g, t) => g.S.regulars.Count - g.S.GetFlag(Flag + "regs0") },
            new ChallengeDef { Id = "students", Fits = s => s.awareness[(int)Seg.Students] > 0.2f,
                Target = s => Round(Recent(s, 14).Select(h => h.segCounts.Count > 0 ? h.segCounts[(int)Seg.Students] : 0).DefaultIfEmpty(20).Max() * 1.2f + 5, 5),
                Text = (_, t) => $"Pull in {t} students in one night",
                Progress = (g, t) => ThisWeek(g.S).Select(h => h.segCounts.Count > 0 ? h.segCounts[(int)Seg.Students] : 0).DefaultIfEmpty(0).Max() },
            new ChallengeDef { Id = "couples", Fits = s => s.awareness[(int)Seg.Couples] > 0.15f,
                Target = s => Round(Recent(s, 14).Select(h => h.segCounts.Count > 0 ? h.segCounts[(int)Seg.Couples] : 0).DefaultIfEmpty(10).Max() * 1.25f + 4, 2),
                Text = (_, t) => $"A date-night crowd: {t} couples in one night",
                Progress = (g, t) => ThisWeek(g.S).Select(h => h.segCounts.Count > 0 ? h.segCounts[(int)Seg.Couples] : 0).DefaultIfEmpty(0).Max() },
            new ChallengeDef { Id = "plates", Fits = s => Food.Tier(s) > 0 && s.staff.Exists(m => m.role == Roles.Chef),
                Target = s => Round(Math.Max(40, s.coversAvg * 7 * 1.15f), 10),
                Text = (_, t) => $"Send out {t} plates of food this week",
                Progress = (g, t) => g.S.GetFlag(Flag + "plates") },
            new ChallengeDef { Id = "roasts", Fits = s => Food.RoastOn(s),
                Target = s => 30,
                Text = (_, t) => $"Serve {t} Sunday roasts (or roasts any night) this week",
                Progress = (g, t) => g.S.GetFlag(Flag + "roasts") },
            new ChallengeDef { Id = "cocktails", Fits = s => s.menu.Exists(m => m.onMenu && Content.Drink(m.id)?.Cat == DrinkCat.Cocktail),
                Target = s => 60,
                Text = (_, t) => $"Sell {t} cocktails this week",
                Progress = (g, t) => g.S.GetFlag(Flag + "cocktails") },
        };

        public static ChallengeDef Get(string id) => All.Find(c => c.Id == id);
        public static bool Active(Game g) => g.S.mode == 0 && g.S.goalIndex >= Goals.Career.Count;

        public static string Describe(Game g)
        {
            var c = Get(g.S.weekly);
            if (c == null) return null;
            return c.Text(c.Id, g.S.weeklyTarget);
        }

        public static string ProgressText(Game g)
        {
            var c = Get(g.S.weekly);
            if (c == null) return "";
            if (g.S.GetFlag(Flag + "done") > 0) return "Done! Reward paid.";
            int p = Math.Max(0, c.Progress(g, g.S.weeklyTarget));
            int left = 6 - g.S.DayOfWeek;
            return $"{Math.Min(p, g.S.weeklyTarget):#,0} / {g.S.weeklyTarget:#,0}  -  {(left <= 0 ? "last night" : $"{left + 1} nights left")}" + (g.S.weeklyStreak > 1 ? $"  -  streak {g.S.weeklyStreak}" : "");
        }

        /// Each morning: a new challenge on Monday (or the first morning after the acts end).
        public static void Morning(Game g, Rng r)
        {
            var s = g.S;
            if (!Active(g)) return;
            if (!string.IsNullOrEmpty(s.weekly) && s.DayOfWeek != 0) return;
            if (!string.IsNullOrEmpty(s.weekly) && s.weeklyStart == s.day) return;
            var pool = All.Where(c => c.Fits(s) && c.Id != s.weekly).ToList();
            var pick = pool[r.Range(0, pool.Count)];
            s.weekly = pick.Id; s.weeklyStart = s.day; s.weeklyTarget = pick.Target(s);
            foreach (var k in new[] { "plates", "roasts", "cocktails", "done" }) s.SetFlag(Flag + k, 0);
            s.SetFlag(Flag + "regs0", s.regulars.Count);
        }

        /// After each night: count what this week's challenge needs, and pay out when it's done.
        public static void AfterNight(Game g, Service svc, NightRecord rec)
        {
            var s = g.S;
            if (!Active(g) || string.IsNullOrEmpty(s.weekly)) return;
            if (svc != null)
            {
                s.SetFlag(Flag + "plates", s.GetFlag(Flag + "plates") + svc.Covers);
                int roasts = 0, cocktails = 0;
                foreach (var f in s.food) if (Food.Dish(f.id)?.Course == Course.Roast) roasts += f.soldTonight;
                foreach (var m in s.menu) if (Content.Drink(m.id)?.Cat == DrinkCat.Cocktail) cocktails += m.soldTonight;
                s.SetFlag(Flag + "roasts", s.GetFlag(Flag + "roasts") + roasts);
                s.SetFlag(Flag + "cocktails", s.GetFlag(Flag + "cocktails") + cocktails);
            }
            var c = Get(s.weekly);
            if (c == null || s.GetFlag(Flag + "done") > 0) return;
            if (c.Progress(g, s.weeklyTarget) >= s.weeklyTarget)
            {
                s.SetFlag(Flag + "done", 1);
                s.weeklyStreak++;
                int pay = c.Reward + StreakBonus(s.weeklyStreak - 1);
                s.cash += pay; s.reputation += 1.5f * Economy.FameDamping(s.reputation);
                s.SetFlag("weekly_total", s.GetFlag("weekly_total") + 1);
                rec.moments.Insert(0, $"Weekly challenge done: {Describe(g)}. +£{pay:#,0}" + (s.weeklyStreak > 1 ? $" (a {s.weeklyStreak}-week streak!)" : "") + ".");
            }
            else if (s.DayOfWeek == 6)
            {
                rec.moments.Add($"This week's challenge slipped away: {Describe(g)}. A new one tomorrow.");
                s.weeklyStreak = 0;
            }
        }
    }
}
