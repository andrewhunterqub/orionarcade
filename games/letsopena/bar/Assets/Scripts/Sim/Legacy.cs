using System;
using System.Linq;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    /// Retiring and the legacy (long game, owner request): end a career on your own terms (or sell to a brewery),
    /// get a career score for the Hall of Fame, and start the next career with one perk from the last.
    public static class Legacy
    {
        public static readonly string[] PerkIds = { "name", "savings", "recipe", "bartender" };
        public static readonly string[] PerkNames = { "A known name", "Savings", "A famous recipe", "A loyal bartender" };
        public static readonly string[] PerkBlurbs =
        {
            "People remember you: start with 12 more reputation and a little more awareness everywhere.",
            "You put some by: start with £3,000 more in the bank.",
            "Your Whisky Sour went with you: start with it on the menu as a signature cocktail.",
            "Your best bartender follows you to the new place: skilled, quick and loyal.",
        };
        public const int RetireAfterNights = 28;

        /// The career score: what you built, what people thought of it, and what you collected.
        public static int Score(GameState s)
        {
            var st = s.stats;
            float score = Math.Max(0, st.profit) / 10f + s.cash / 20f + s.reputation * 100f + s.rating * 500f
                        + s.trophies.Count * 500f + s.regulars.Count * 40f + (s.venues > 1 ? 5000 : 0)
                        + s.GetFlag("weekly_total") * 300f + st.nights * 10f + s.GetFlag("buyout") / 10f;
            return (int)Math.Round(score);
        }

        public static void ApplyPerk(Game g, string perk)
        {
            var s = g.S;
            switch (perk)
            {
                case "name":
                    s.reputation = Math.Min(100, s.reputation + 12);
                    for (int i = 0; i < s.awareness.Length; i++) s.awareness[i] = Math.Min(1f, s.awareness[i] + 0.05f);
                    break;
                case "savings": s.cash += 3000; break;
                case "recipe":
                {
                    string id = Content.SignatureId(2, 0, 0);
                    if (!s.signatures.Contains(id)) s.signatures.Add(id);
                    var e = s.Menu(id);
                    if (e != null) { e.onMenu = true; e.price = Content.Drink(id).DefaultPrice; e.stock = Content.Drink(id).CaseSize; }
                    break;
                }
                case "bartender":
                {
                    var m = Economy.MakeApplicant(s, new Rng(s.seed + 77UL), Roles.Bartender, 15);
                    m.morale = 90; if (!m.traits.Contains("calm")) m.traits.Add("calm");
                    s.staff.Add(m);
                    break;
                }
                default: return;
            }
            s.legacyPerk = perk;
            g.Recompute();
        }

        /// Retire (or sell up): the career ends here, with a score.
        public static int Retire(Game g, int buyout)
        {
            var s = g.S;
            if (buyout > 0) { s.cash += buyout; s.SetFlag("buyout", buyout); }
            s.retired = true;
            int score = Score(s);
            s.SetFlag("retire_score", score);
            g.Phase = Phase.GameOver;
            return score;
        }

        /// A brewery wants to buy the bar: about half a year's profit at the current rate, plus the name.
        public static int BuyoutOffer(GameState s) => (int)Math.Round((Math.Max(0, Economy.LastWeek(s).Profit) * 26 + 40000 + s.reputation * 300) / 1000f) * 1000;
    }
}
