using System;
using System.Collections.Generic;

namespace Orion.LetsOpenA
{
    /// A scenario (the scenario part of series tasks C7, R6, B6, G6, Y6, H8, made shared): a set-up start, a
    /// target and a deadline. Every game gets "The rescue" and "Make a profit" (with its own numbers) and can add
    /// its own. Won is checked each night; running out of days loses.
    public sealed class Scenario
    {
        public string Id, Name, Brief, Target;
        public int Days;
        /// Changes the fresh start (less cash, bad reviews, worn furniture ...).
        public Action<PremisesGame> Setup;
        public Func<PremisesGame, bool> Won;

        /// A run-down place with poor reviews: get the rating up to `stars` within `days`.
        public static Scenario Rescue(string place, float stars, int days, float cash = 1500) => new Scenario
        {
            Id = "rescue", Name = "The rescue", Days = days,
            Brief = $"The last owner let {place} go: £{cash:#,0} in the bank, a two-star rating from years of bad reviews, and furniture that's seen better days.",
            Target = $"Get back to {stars:0.0} stars within {days} days.",
            Setup = g =>
            {
                g.State.cash = cash; g.State.rating = 2f; g.State.reviewCount = 40;
                foreach (var it in g.State.items) it.wear = 70;
            },
            Won = g => g.State.rating >= stars,
        };

        /// Cash made since the scenario started, not counting what went into the building.
        public static float TradingProfit(PremisesGame g) => g.State.cash - g.State.GetFlag("scenario_start_cash") + (g.BuildingSpend - g.State.GetFlag("scenario_start_spend"));

        /// Make `amount` profit (cash above where you started) within `days`.
        public static Scenario Profit(float amount, int days) => new Scenario
        {
            Id = "profit", Name = "Make it pay", Days = days,
            Brief = "The bank has lent you the money to get started, and they want to see it working before they lend any more. Money you put into the building doesn't count against you.",
            Target = $"Make £{amount:#,0} trading profit within {days} days.",
            Setup = g => { g.State.SetFlag("scenario_start_cash", (int)g.State.cash); g.State.SetFlag("scenario_start_spend", g.BuildingSpend); },
            Won = g => TradingProfit(g) >= amount,
        };
    }
}
