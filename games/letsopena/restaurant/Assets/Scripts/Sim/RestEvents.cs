using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Rest.Sim
{
    /// The restaurant's morning events (series task R5, on the engine's shared event system): things that happen before
    /// you open, each with a choice. "demand" changes how many come in today; the rest are shared effects.
    public static class RestEvents
    {
        static string Buzz(PremisesGame g, float amount, string text)
        {
            var a = ((RestGame)g).S.awareness;
            for (int i = 0; i < a.Length; i++) a[i] = System.Math.Min(1f, a[i] + amount);
            return text;
        }
        static string Busy(PremisesGame g, int pct, string text) { g.SetToday("demand", pct); return text; }
        static bool Is(ItemDef d, string id) => d.Id == id;
        static EventChoice C(string label, System.Func<PremisesGame, string> apply) => new EventChoice(label, apply);
        public static readonly List<GameEvent> All = new List<GameEvent>
        {
            new GameEvent { Id = "critic", Title = "A critic is in town", Body = "A booking for one, under a name nobody recognises, ordering the tasting menu. Sol thinks it's the City Food Guide.", FromDay = 6, Once = true, Chance = 0.6f, Choices = new[] {
                C("Pull out all the stops (£150 of the best ingredients)", g => g.Reputation(0.4f, Buzz(g, 0.08f, g.Pay(150, "Every plate goes out perfect. The write-up is kind.")))),
                C("Cook as normal", g => g.Reputation(0.1f, "A decent review: \"Reliable, unfussy, good value.\"")) } },
            new GameEvent { Id = "extractor", Title = "The extractor fan's died", Body = "The kitchen's filling with smoke and the range is hard to work at.", When = g => g.Has(d => Is(d, "range")), Choices = new[] {
                C("Emergency repair (£250)", g => g.Pay(250, "Fixed by lunchtime. The kitchen can breathe again.")),
                C("Prop the back door open and hope", g => g.Morale(-10, Busy(g, -20, "Service is slow and the kitchen is miserable."))) } },
            new GameEvent { Id = "noshow", Title = "A party cancels", Body = "A table of twelve has cancelled an hour before their booking.", Choices = new[] {
                C("Keep their deposit (+£120)", g => g.Reputation(-0.05f, g.Pay(-120, "They grumble online, but the money helps."))),
                C("Let it go", g => g.Reputation(0.05f, "They promise to rebook. Goodwill in the bank.")) } },
            new GameEvent { Id = "allergy", Title = "An allergy scare", Body = "A guest's nut allergy didn't make it onto the ticket. They spotted it in time, but they're shaken.", Choices = new[] {
                C("Comp the meal and apologise (£80)", g => g.Reputation(0.05f, g.Pay(80, "They leave grateful. You add an allergy check at the pass."))),
                C("Insist it was their job to say", g => g.Reputation(-0.25f, "The review is not kind.")) } },
            new GameEvent { Id = "festival", Title = "Food festival in the park", Body = "There's a food festival round the corner and the streets are full of hungry people.", Choices = new[] {
                C("Put a menu board out (£40)", g => g.Pay(40, Busy(g, 30, "A full room all evening."))),
                C("Business as usual", g => Busy(g, 12, "A few festival-goers drift in.")) } },
        };
    }
}
