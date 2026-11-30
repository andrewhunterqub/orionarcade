using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    /// <summary>
    /// Regulars with stories (stretch goal S2). A regular who keeps coming back may start a little arc that
    /// plays out over their visits: a first date that ends in an engagement party, a quiz team's league
    /// season, a busker who makes it. Each stage adds a moment to the night's report; the last one pays off.
    /// </summary>
    public sealed class StoryDef
    {
        public string Id, Title;
        public string[] Stages;              // "{0}" is the regular's name
        public Action<GameState, Service> Payoff; // on the final stage
        public string PayoffText;            // shown with the final stage
    }

    public static class Stories
    {
        public const int StartVisits = 4, VisitsPerStage = 3;
        public const double StartChance = 0.15;

        public static readonly List<StoryDef> All = new List<StoryDef>
        {
            new StoryDef { Id = "romance", Title = "A love story",
                Stages = new[] { "{0} is on a first date in the corner. It seems to be going well.",
                                 "{0} and their date are back at the same table. Holding hands.",
                                 "{0} just proposed at the bar. They said yes! The whole room cheered.",
                                 "{0}'s engagement party was here tonight." },
                PayoffText = "+£600 in party takings", Payoff = (s, v) => v.Takings += 600 },
            new StoryDef { Id = "quiz", Title = "The quiz league",
                Stages = new[] { "{0} has started a quiz team. They're calling themselves The Usual Suspects.",
                                 "{0}'s team won a round of the city quiz league.",
                                 "{0}'s team are top of the league, and they're telling everyone where they drink.",
                                 "{0}'s team won the city quiz league, and the trophy lives behind your bar now." },
                PayoffText = "+3 reputation", Payoff = (s, v) => s.reputation = Math.Min(100, s.reputation + 3) },
            new StoryDef { Id = "busker", Title = "From busker to headliner",
                Stages = new[] { "{0} played a song on the old guitar by the door. Not bad at all.",
                                 "{0} has a proper gig across town. They thanked you on social media.",
                                 "{0} is on the radio. Your bar got a mention.",
                                 "{0} sold out the city arena and told the crowd where it all started." },
                PayoffText = "creatives and students hear about you", Payoff = (s, v) => { Aware(s, Seg.Creatives, 0.1f); Aware(s, Seg.Students, 0.06f); } },
            new StoryDef { Id = "novelist", Title = "The novel",
                Stages = new[] { "{0} sits in the window and writes. Every night.",
                                 "{0} says the book is about a bar. Suspiciously like this one.",
                                 "{0} has a publisher!",
                                 "{0}'s novel is out, set in a bar that's obviously yours. Visitors are coming to see it." },
                PayoffText = "tourists hear about you", Payoff = (s, v) => Aware(s, Seg.Tourists, 0.1f) },
            new StoryDef { Id = "parent", Title = "A new arrival",
                Stages = new[] { "{0} is on the alcohol-free tonight. Expecting, apparently.",
                                 "{0} is here with a pram. Everyone's cooing.",
                                 "{0} wet the baby's head here tonight, with half the street.",
                                 "{0} asked if you'd be a godparent. You said yes." },
                PayoffText = "+£250, and locals hear about you", Payoff = (s, v) => { v.Takings += 250; Aware(s, Seg.Locals, 0.06f); } },
            new StoryDef { Id = "retirement", Title = "Forty years on the docks",
                Stages = new[] { "{0} is counting down to retirement after forty years on the docks.",
                                 "{0}'s last week at work. They've booked the back for Friday.",
                                 "{0}'s retirement do was here. Speeches, tears and a lot of bitter.",
                                 "{0} has retired. Now they're here every afternoon, holding court." },
                PayoffText = "+£400, and a regular for life", Payoff = (s, v) => v.Takings += 400 },
        };

        public static StoryDef Get(string id) => string.IsNullOrEmpty(id) ? null : All.Find(d => d.Id == id);

        static void Aware(GameState s, Seg seg, float add) { int i = (int)seg; if (i < s.awareness.Length) s.awareness[i] = Math.Min(1f, s.awareness[i] + add); }

        /// Called when a regular walks in. Starts or advances their story; returns the moment text, if any.
        public static string OnVisit(GameState s, Service v, Regular r, Rng R)
        {
            if (string.IsNullOrEmpty(r.story))
            {
                if (r.storyDone || r.visits < StartVisits || !R.Chance(StartChance)) return null;
                // A story nobody else is living right now.
                var free = All.FindAll(d => !s.regulars.Exists(o => o != r && o.story == d.Id));
                if (free.Count == 0) return null;
                var def = free[R.Range(0, free.Count)];
                r.story = def.Id; r.storyStage = 0; r.storyVisits = 0;
                return string.Format(def.Stages[0], r.name);
            }
            var d = Get(r.story);
            if (d == null) { r.story = null; return null; }
            if (++r.storyVisits < VisitsPerStage) return null;
            r.storyVisits = 0;
            r.storyStage++;
            string text = string.Format(d.Stages[Math.Min(r.storyStage, d.Stages.Length - 1)], r.name);
            if (r.storyStage >= d.Stages.Length - 1)
            {
                d.Payoff?.Invoke(s, v);
                text += $" ({d.PayoffText})";
                r.story = null; r.storyDone = true; r.loyalty = 1f;
                s.SetFlag("stories_done", s.GetFlag("stories_done") + 1);
            }
            return text;
        }
    }
}
