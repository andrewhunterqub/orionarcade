using System;

namespace Orion.LetsOpenA
{
    /// A goal in the "CURRENT GOAL" box (shared): done when Done says so at closing, then the reward is paid
    /// and the next goal comes up. A game lists its goals in order with Goal.Of.
    public sealed class Goal
    {
        public string Text;
        public int Reward;
        public Func<PremisesGame, bool> Done;

        /// A goal written against the game's own type: Goal.Of<CafeGame>("Serve 80 in a day", 500, g => g.LastDay.served >= 80).
        public static Goal Of<T>(string text, int reward, Func<T, bool> done) where T : PremisesGame
            => new Goal { Text = text, Reward = reward, Done = g => done((T)g) };

        /// The long game every career shares, after the game's own goals.
        public static readonly System.Collections.Generic.List<Goal> CareerCommon = new System.Collections.Generic.List<Goal>
        {
            new Goal { Text = "Have £15,000 in the bank", Reward = 1500, Done = g => g.State.cash >= 15000 },
            new Goal { Text = "Make it through your first year", Reward = 3000, Done = g => g.DaysDone >= 112 },
            new Goal { Text = "Hold four stars with at least 60 reviews", Reward = 2500, Done = g => g.State.rating >= 4f && g.State.reviewCount >= 60 },
            new Goal { Text = "Have £40,000 in the bank", Reward = 5000, Done = g => g.State.cash >= 40000 },
            new Goal { Text = "Reach 4.5 stars with at least 150 reviews", Reward = 5000, Done = g => g.State.rating >= 4.5f && g.State.reviewCount >= 150 },
        };
    }
}
