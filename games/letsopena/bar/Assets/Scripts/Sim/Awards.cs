using System;
using System.Collections.Generic;
using System.Linq;

namespace Loab.Sim
{
    /// The yearly City Bar Awards (long game, owner request): every year at the end of summer, in the years the
    /// career's own Bar of the Year goal isn't running, the bar is judged in five categories on that year's work.
    public static class Awards
    {
        public sealed class Category { public string Id, Name; public int Prize; public Func<GameState, float> Score; public float Needed; public string Why; }

        static IEnumerable<NightRecord> ThisYear(GameState s) => s.history.Where(h => h.day > s.day - 112);

        public static readonly List<Category> Categories = new List<Category>
        {
            new Category { Id = "boty", Name = "Bar of the Year", Prize = 5000, Score = s => Director.AwardsScore(s), Needed = -1, Why = "rating, reputation, happy customers and what they say" },
            new Category { Id = "food", Name = "Best Pub Food", Prize = 1000, Needed = 70, Why = "a kitchen people talk about",
                Score = s => Food.Tier(s) == 0 ? 0 : s.coversAvg * 1.5f + (s.tags.Contains("Great Food") ? 40 : 0) + s.rating * 6 },
            new Category { Id = "music", Name = "Best Music Venue", Prize = 1000, Needed = 4, Why = "live music nights that went down well this year",
                Score = s => ThisYear(s).Count(h => h.eventName != null && h.eventName.StartsWith(EventKinds.Names[EventKinds.LiveMusic]) && (h.eventOutcome == "Hit" || h.eventOutcome == "Viral hit")) },
            new Category { Id = "community", Name = "Community Pub", Prize = 1000, Needed = 60, Why = "regulars and locals who call it their local",
                Score = s => s.regulars.Count * 1.6f + s.awareness[(int)Seg.Locals] * 40 },
            new Category { Id = "kept", Name = "Best Kept Pub", Prize = 1000, Needed = 0.75f, Why = "a front and a floor that are looked after",
                Score = s => Frontage.KerbAppeal(s) * 0.6f + s.cleanliness / 100f * 0.4f },
        };

        static int Year(GameState s) => s.day / 112 + 1;
        public static bool CardDue(GameState s) => s.mode == 0 && s.Season == 3 && s.day % 28 >= 21
            && !(Goals.Career.Count > s.goalIndex && Goals.Career[s.goalIndex].Text.Contains("Bar of the Year"))
            && s.GetFlag("cityawards_year") != Year(s) && s.stats.nights >= 56;

        /// The ceremony: judge every category, pay the prizes, and leave the results for tonight's report.
        public static void Attend(Game g)
        {
            var s = g.S;
            s.SetFlag("cityawards_year", Year(s));
            s.SetFlag("cityawards_day", s.day);
            int won = 0, bits = 0;
            for (int i = 0; i < Categories.Count; i++)
            {
                var c = Categories[i];
                float score = c.Score(s), need = c.Needed < 0 ? Rivals.AwardsNeeded(s) : c.Needed;
                if (score < need) continue;
                won++; bits |= 1 << i;
                s.cash += c.Prize;
                s.reputation = Math.Min(100, s.reputation + (c.Id == "boty" ? 6 : 2));
                s.SetFlag("award_" + c.Id, s.GetFlag("award_" + c.Id) + 1);
                if (c.Id == "boty") { s.SetFlag("bar_of_year", 1); g.AddTagPublic("Bar of the Year"); }
            }
            s.SetFlag("cityawards_won", bits);
            if (won >= 3) s.SetFlag("award_sweep", 1);
        }

        /// Tonight's report after a ceremony morning.
        public static void Announce(GameState s, List<string> moments)
        {
            if (s.GetFlag("cityawards_day") != s.day || s.GetFlag("cityawards_year") == 0) return;
            int bits = s.GetFlag("cityawards_won");
            var won = new List<string>(); var lost = new List<string>();
            for (int i = 0; i < Categories.Count; i++) (((bits >> i) & 1) == 1 ? won : lost).Add(Categories[i].Name);
            moments.Insert(0, won.Count == 0
                ? "The City Bar Awards: nothing this year. The judges wanted more " + Categories[0].Why + ". Next summer."
                : $"The City Bar Awards, year {s.GetFlag("cityawards_year")}: you won {string.Join(", ", won)}!" + (won.Count >= 3 ? " A clean sweep of the night." : "") + (lost.Count > 0 ? $" ({string.Join(", ", lost)} went elsewhere.)" : ""));
            s.SetFlag("cityawards_day", -1);
        }
    }
}
