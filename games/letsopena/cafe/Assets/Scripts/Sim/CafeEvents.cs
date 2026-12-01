using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Cafe.Sim
{
    /// The café's morning events (series task C6, on the engine's shared event system): things that happen before
    /// you open, each with a choice. "demand" changes how many come in today; the rest are shared effects.
    public static class CafeEvents
    {
        static string Buzz(PremisesGame g, float amount, string text)
        {
            var a = ((CafeGame)g).S.awareness;
            for (int i = 0; i < a.Length; i++) a[i] = System.Math.Min(1f, a[i] + amount);
            return text;
        }
        static string Busy(PremisesGame g, int pct, string text) { g.SetToday("demand", pct); return text; }
        static bool Is(ItemDef d, string id) => d.Id == id;
        static EventChoice C(string label, System.Func<PremisesGame, string> apply) => new EventChoice(label, apply);
        public static readonly List<GameEvent> All = new List<GameEvent>
        {
            new GameEvent { Id = "machine", Title = "The machine's playing up", Body = "Robin says the espresso machine's pressure keeps dropping. It'll pull shots, slowly.", When = g => g.Has(d => Is(d, "espresso")), Choices = new[] {
                C("Call the engineer (£180)", g => g.Wear(d => Is(d, "espresso"), -40, g.Pay(180, "The engineer's in and out by seven. Good as new."))),
                C("Nurse it through the day", g => g.Reputation(-0.05f, Busy(g, -20, "The queue crawls all morning and a few people give up on you."))) } },
            new GameEvent { Id = "market", Title = "Market day", Body = "There's a street market outside today. The pavement's going to be packed.", Choices = new[] {
                C("Put out a sandwich board (£40)", g => g.Pay(40, Busy(g, 35, "The board does its job: a steady stream all day."))),
                C("Business as usual", g => Busy(g, 15, "A few market-goers wander in.")) } },
            new GameEvent { Id = "milk", Title = "No milk", Body = "The milk delivery hasn't turned up and the dairy isn't answering.", Choices = new[] {
                C("Run to the supermarket (£60)", g => g.Pay(60, "Twelve pints at shop prices. Nobody notices a thing.")),
                C("Black coffee and oat milk only", g => g.Reputation(-0.1f, Busy(g, -25, "Not your most popular day. Plenty of people walk straight back out."))) } },
            new GameEvent { Id = "blogger", Title = "A food blogger's coming in", Body = "Someone with a lot of followers has posted that they're trying the café this afternoon.", FromDay = 5, Once = true, Chance = 0.6f, Choices = new[] {
                C("Save them the best table and a slice of cake (£15)", g => g.Reputation(0.3f, Buzz(g, 0.06f, g.Pay(15, "A glowing write-up. People start mentioning it at the counter.")))),
                C("Treat them like anyone else", g => g.Reputation(0.1f, Buzz(g, 0.02f, "A fair review: \"Solid coffee, friendly staff.\""))) } },
            new GameEvent { Id = "roadworks", Title = "Roadworks outside", Body = "The council has dug up the pavement outside the door. Barriers everywhere.", Choices = new[] {
                C("Hand out flyers further up the street (£50)", g => g.Pay(50, Busy(g, -10, "The flyers help. It's still quieter than usual."))),
                C("Ride it out", g => Busy(g, -30, "A quiet, dusty day.")) } },
        };
    }
}
