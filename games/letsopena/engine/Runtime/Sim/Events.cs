using System;
using System.Collections.Generic;

namespace Orion.LetsOpenA
{
    /// A morning event (series tasks C6, R5, B5, G5, Y4, H7, made shared): something happens before you open
    /// (the machine's playing up, a food critic is in town, a burst pipe) and you pick what to do about it.
    /// Each game lists its own; the engine rolls them, saves the one waiting, shows it and applies the choice.
    public sealed class GameEvent
    {
        public string Id, Title, Body;
        /// How likely this one is compared with the game's other events (1 = normal).
        public float Chance = 1f;
        /// Not before this day (day 0 is the first).
        public int FromDay = 3;
        /// Only ever happens once in a career.
        public bool Once;
        /// Extra condition (e.g. "only if you've got a kitchen"), or null.
        public Func<PremisesGame, bool> When;
        public EventChoice[] Choices;
    }

    public sealed class EventChoice
    {
        public string Label;
        /// Applies the choice and returns what happened ("You call the engineer: £180, fixed by opening time.").
        public Func<PremisesGame, string> Apply;
        public EventChoice(string label, Func<PremisesGame, string> apply) { Label = label; Apply = apply; }
    }
}
