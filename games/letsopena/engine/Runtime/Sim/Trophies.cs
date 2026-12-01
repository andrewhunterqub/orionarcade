using System;
using System.Collections.Generic;

namespace Orion.LetsOpenA
{
    /// Trophies (the trophy part of series tasks C7, R6, B6, G6, Y6, H8, made shared): checked when each day closes,
    /// kept in the save. Every game gets the common ones; a game adds its own with PremisesGame.GameTrophies.
    public sealed class Trophy
    {
        public string Id, Name, Desc;
        public Func<PremisesGame, bool> Earned;
        public Trophy(string id, string name, string desc, Func<PremisesGame, bool> earned) { Id = id; Name = name; Desc = desc; Earned = earned; }

        /// The ones every premises can earn.
        public static readonly List<Trophy> Common = new List<Trophy>
        {
            new Trophy("open", "Doors open", "Get through your first day.", g => g.DaysDone >= 1),
            new Trophy("week", "First week", "Keep going for a week.", g => g.DaysDone >= 7),
            new Trophy("month", "A month in", "Four weeks in business.", g => g.DaysDone >= 28),
            new Trophy("year", "Through the seasons", "A whole year: autumn, winter, spring and summer.", g => g.DaysDone >= 112),
            new Trophy("four", "Four stars", "A rating of four stars or more, from at least 20 reviews.", g => g.State.rating >= 4f && g.State.reviewCount >= 20),
            new Trophy("five", "Five stars", "A rating of 4.7 or more, from at least 40 reviews.", g => g.State.rating >= 4.7f && g.State.reviewCount >= 40),
            new Trophy("team", "A proper team", "Five or more people on the staff.", g => g.State.staff.Count >= 5),
            new Trophy("bank", "Money in the bank", "£25,000 in cash.", g => g.State.cash >= 25000),
            new Trophy("crises", "Calm in a crisis", "Deal with ten morning events.", g => g.State.cardHistory.Count >= 10),
        };
    }
}
