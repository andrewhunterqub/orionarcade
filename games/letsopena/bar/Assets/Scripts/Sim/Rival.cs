using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    /// <summary>A rival bar across the road that fights back (stretch goal S1).</summary>
    [Serializable]
    public class RivalBar
    {
        public string name = "";
        public float strength;      // 0..100: how much of the street it pulls
        public string theme = "";   // a theme it has copied from you
        public bool matchUndercut;  // cheap pints on match nights
        public int opened = -1, lastPoach = -99, lastCampaign = -99;
    }

    public static class Rivals
    {
        public const int OpensOnDay = 21, CampaignCost = 800;
        static readonly string[] Names = { "The Gilded Pint", "The Brass Monkey", "Lucky Seven", "The Neon Duck", "Barrel & Co.", "The Crown & Cushion" };

        public static bool Active(GameState s) => s.rival != null && !string.IsNullOrEmpty(s.rival.name);
        public static float Rating(GameState s) => Math.Min(4.8f, 3f + s.rival.strength / 40f);

        /// Footfall left after the rival takes its share: up to 10% at full strength, 5% more if it has copied your theme.
        public static float FootfallMult(GameState s, VibeReport v)
        {
            if (!Active(s)) return 1f;
            float m = 1f - s.rival.strength / 100f * 0.10f;
            if (!string.IsNullOrEmpty(s.rival.theme) && v?.ActiveTheme != null && v.ActiveTheme.Def.Id == s.rival.theme) m *= 0.95f;
            return m;
        }

        /// The score needed to win Bar of the Year: the judges' usual bar, or the rival's season if that's higher.
        public static int AwardsNeeded(GameState s) => Math.Max(Director.AwardsWinScore, Active(s) ? (int)Math.Round(100 + s.rival.strength * 0.35f) : 0);

        /// Opens the rival, and once a week (on rent night) lets it make a move. Adds lines to the night's report.
        public static void Weekly(Game g, Rng r, List<string> moments)
        {
            var s = g.S;
            if (s.mode != 0) return;
            if (!Active(s))
            {
                if (s.day < OpensOnDay) return;
                s.rival = new RivalBar { name = Names[(int)(s.seed % (ulong)Names.Length)], strength = 30, opened = s.day };
                moments.Insert(0, $"{s.rival.name} has opened across the road. Cheap pints, loud music, and they're watching what you do.");
                return;
            }
            if (s.DayOfWeek != 6) return;
            var rv = s.rival;
            // Drift: they gain on a bar that's slipping and lose ground to one that's clearly better.
            if (s.rating > Rating(s) + 0.3f) rv.strength -= 4; else if (s.rating < Rating(s)) rv.strength += 4; else rv.strength += 1;
            // One move a week.
            var moves = new List<(string id, float w)> { ("advertise", 1f) };
            if (g.V?.ActiveTheme != null && rv.theme != g.V.ActiveTheme.Def.Id) moves.Add(("copy", 1.5f));
            if (!rv.matchUndercut && s.GetFlag(EventKinds.FlagKey[EventKinds.Match] + "_hosted") > 0) moves.Add(("match", 1f));
            var unhappy = s.staff.FindAll(m => m.morale < 45);
            if (s.staff.Count > 1 && unhappy.Count > 0 && s.day - rv.lastPoach >= 28) moves.Add(("poach", 1.2f));
            var weights = new List<float>(); foreach (var mv in moves) weights.Add(mv.w);
            switch (moves[r.WeightedIndex(weights)].id)
            {
                case "advertise":
                    rv.strength += 5;
                    moments.Add($"{rv.name} has posters up all over the neighbourhood.");
                    break;
                case "copy":
                    rv.theme = g.V.ActiveTheme.Def.Id;
                    moments.Add($"{rv.name} has redone their bar as a {g.V.ActiveTheme.Def.Name}. Sound familiar? Your {g.V.ActiveTheme.Def.Name} crowd is split between you.");
                    break;
                case "match":
                    rv.matchUndercut = true;
                    moments.Add($"{rv.name} is doing £2 pints on match nights now. Your screenings will feel it.");
                    break;
                case "poach":
                    unhappy.Sort((a, b) => a.morale.CompareTo(b.morale));
                    var who = unhappy[0];
                    s.staff.Remove(who);
                    rv.lastPoach = s.day; rv.strength += 3;
                    moments.Add($"{rv.name} poached {who.name}. Unhappy staff are easy pickings.");
                    break;
            }
            rv.strength = Math.Max(0, Math.Min(100, rv.strength));
        }

        /// The player's answer: a counter-campaign that knocks the rival back. Once a week.
        public static string Counter(Game g)
        {
            var s = g.S;
            if (!Active(s)) return "There's no rival to take on";
            if (s.day - s.rival.lastCampaign < 7) return "You've already run a campaign this week";
            if (s.cash < CampaignCost && s.difficulty > 0) return "Not enough cash";
            g.Spend(CampaignCost, "Counter-campaign");
            s.rival.lastCampaign = s.day;
            s.rival.strength = Math.Max(0, s.rival.strength - 12);
            s.rival.matchUndercut = false;
            return null;
        }
    }
}
