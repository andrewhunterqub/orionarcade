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
    }
}
