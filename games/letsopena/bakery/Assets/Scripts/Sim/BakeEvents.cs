using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Bake.Sim
{
    /// The bakery's morning events (series task B5, on the engine's shared event system): things that happen before
    /// you open, each with a choice. "demand" changes how many come in today; the rest are shared effects.
    public static class BakeEvents
    {
        static string Buzz(PremisesGame g, float amount, string text)
        {
            var a = ((BakeGame)g).S.awareness;
            for (int i = 0; i < a.Length; i++) a[i] = System.Math.Min(1f, a[i] + amount);
            return text;
        }
        static string Busy(PremisesGame g, int pct, string text) { g.SetToday("demand", pct); return text; }
        static bool Is(ItemDef d, string id) => d.Id == id;
        static EventChoice C(string label, System.Func<PremisesGame, string> apply) => new EventChoice(label, apply);
        public static readonly List<GameEvent> All = new List<GameEvent>
        {
            new GameEvent { Id = "oven", Title = "The oven won't heat", Body = "The deck oven won't get past 150°. The first bake is due in an hour.", When = g => g.Has(d => Is(d, "oven")), Choices = new[] {
                C("Call the engineer out (£220)", g => g.Wear(d => Is(d, "oven"), -40, g.Pay(220, "Back up to temperature by four. Only a little late."))),
                C("Bake what you can in batches", g => g.Reputation(-0.05f, Busy(g, -20, "Half-empty shelves. People don't stop when the window looks bare."))) } },
            new GameEvent { Id = "flour", Title = "Short flour order", Body = "The mill has sent half of this week's flour.", Choices = new[] {
                C("Top up from the cash-and-carry (£90)", g => g.Pay(90, "Dearer, but the shelves are full.")),
                C("Make do", g => Busy(g, -15, "A thinner range today.")) } },
            new GameEvent { Id = "powercut", Title = "Power cut", Body = "The power went off at three and came back at five. The dough's way behind.", Choices = new[] {
                C("Pay the team to push on (£120)", g => g.Morale(-5, g.Pay(120, "A frantic morning, but you open on time."))),
                C("Open late", g => Busy(g, -30, "You open at nine and miss the commuters.")) } },
            new GameEvent { Id = "cake", Title = "A wedding cake", Body = "A couple have been let down by another baker. Their wedding is on Saturday.", FromDay = 5, Chance = 0.6f, Choices = new[] {
                C("Take it on (+£260, a late night)", g => g.Morale(-8, g.Reputation(0.15f, g.Pay(-260, "Three tiers, finished at midnight. The photos are lovely.")))),
                C("Say you're fully booked", g => "They find someone else.") } },
            new GameEvent { Id = "fete", Title = "School fair", Body = "The school down the road has its fair today.", Choices = new[] {
                C("Donate a cake for the raffle (£20)", g => g.Pay(20, Buzz(g, 0.04f, Busy(g, 25, "Half the parents come in afterwards.")))),
                C("Leave it", g => Busy(g, 12, "A few parents call in on the way home.")) } },
        };
    }
}
