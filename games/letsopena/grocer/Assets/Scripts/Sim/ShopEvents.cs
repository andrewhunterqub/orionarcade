using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Shop.Sim
{
    /// The shop's morning events (series task G5, on the engine's shared event system): things that happen before
    /// you open, each with a choice. "demand" changes how many come in today; the rest are shared effects.
    public static class ShopEvents
    {
        static string Buzz(PremisesGame g, float amount, string text)
        {
            var a = ((ShopGame)g).S.awareness;
            for (int i = 0; i < a.Length; i++) a[i] = System.Math.Min(1f, a[i] + amount);
            return text;
        }
        static string Busy(PremisesGame g, int pct, string text) { g.SetToday("demand", pct); return text; }
        static bool Is(ItemDef d, string id) => d.Id == id;
        static EventChoice C(string label, System.Func<PremisesGame, string> apply) => new EventChoice(label, apply);
        public static readonly List<GameEvent> All = new List<GameEvent>
        {
            new GameEvent { Id = "fridge", Title = "A fridge has died", Body = "One of the chillers is reading 12°. Everything in it needs moving.", When = g => g.Has(d => Is(d, "fridge")), Choices = new[] {
                C("Engineer today (£200)", g => g.Wear(d => Is(d, "fridge"), -40, g.Pay(200, "Cold again by ten."))),
                C("Squeeze the stock into the others", g => g.Reputation(-0.1f, Busy(g, -10, "Gaps on the shelves and a few warm yoghurts."))) } },
            new GameEvent { Id = "recall", Title = "A product recall", Body = "A supplier has recalled a batch of chicken slices. You stock them.", Choices = new[] {
                C("Clear the shelves and put a notice up", g => g.Reputation(0.05f, "Customers notice you were on it.")),
                C("Wait for the official letter", g => g.Reputation(-0.2f, "Someone spots them on your shelf and posts about it.")) } },
            new GameEvent { Id = "snow", Title = "Snow forecast", Body = "The forecast says snow tonight. People are already buying bread and milk like it's the end of the world.", When = g => g.Base.Season == 1, Chance = 2f, Choices = new[] {
                C("Order extra stock (£250)", g => g.Pay(250, Busy(g, 40, "You're the only shop with bread left. A very busy day."))),
                C("Carry on as normal", g => Busy(g, 15, "You sell out of the basics by lunch.")) } },
            new GameEvent { Id = "match", Title = "Big match tonight", Body = "There's a cup final on TV tonight. Crisps, dips and drinks.", Choices = new[] {
                C("Build a match-night display (£40)", g => g.Pay(40, Busy(g, 25, "The display's empty by six."))),
                C("Leave it", g => Busy(g, 10, "A late rush for crisps.")) } },
            new GameEvent { Id = "shoplifter", Title = "A regular shoplifter", Body = "Staff recognise someone who's been taking things for weeks.", Choices = new[] {
                C("Ban them, politely", g => g.Morale(5, "They don't come back. The team feel backed up.")),
                C("Keep an eye on them", g => g.Pay(35, "Another packet of steaks goes missing.")) } },
        };
    }
}
