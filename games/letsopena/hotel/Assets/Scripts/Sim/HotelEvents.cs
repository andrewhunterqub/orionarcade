using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Hotel.Sim
{
    /// The hotel's morning events (series task H7, on the engine's shared event system): things that happen before
    /// you open, each with a choice. "demand" changes how many come in today; the rest are shared effects.
    public static class HotelEvents
    {
        static string Buzz(PremisesGame g, float amount, string text)
        {
            var a = ((HotelGame)g).S.awareness;
            for (int i = 0; i < a.Length; i++) a[i] = System.Math.Min(1f, a[i] + amount);
            return text;
        }
        static string Busy(PremisesGame g, int pct, string text) { g.SetToday("demand", pct); return text; }
        static bool Is(ItemDef d, string id) => d.Id == id;
        static EventChoice C(string label, System.Func<PremisesGame, string> apply) => new EventChoice(label, apply);
        public static readonly List<GameEvent> All = new List<GameEvent>
        {
            new GameEvent { Id = "pipe", Title = "A burst pipe", Body = "Water is coming through a bedroom ceiling.", Choices = new[] {
                C("Emergency plumber (£300)", g => g.Pay(300, "Fixed and dried out by check-in.")),
                C("Patch it yourself", g => g.Reputation(-0.2f, g.Pay(40, "It holds. Mostly. One guest mentions the damp in their review."))) } },
            new GameEvent { Id = "conference", Title = "A conference in town", Body = "There's a conference at the university and every hotel in town is filling up.", Choices = new[] {
                C("Advertise on the booking sites (£80)", g => g.Pay(80, Busy(g, 45, "Your rooms go fast."))),
                C("Let them find you", g => Busy(g, 20, "A few extra bookings come in.")) } },
            new GameEvent { Id = "famous", Title = "A famous guest", Body = "An actor wants a room for two nights and total privacy.", FromDay = 6, Once = true, Chance = 0.6f, Choices = new[] {
                C("Promise discretion", g => g.Reputation(0.3f, Buzz(g, 0.04f, "They leave a lovely note, and tell their friends."))),
                C("Tip off the local paper", g => g.Reputation(-0.2f, Buzz(g, 0.1f, "Photos in the paper. Everyone knows your name, but the actor won't be back."))) } },
            new GameEvent { Id = "noise", Title = "Noise complaints", Body = "A stag party kept a whole corridor awake until three.", Choices = new[] {
                C("Refund the other guests a night (£90)", g => g.Reputation(0.05f, g.Pay(90, "Apologies accepted."))),
                C("Apologise and leave it", g => g.Reputation(-0.2f, "Two bad reviews by lunchtime.")) } },
            new GameEvent { Id = "wedding", Title = "A wedding party", Body = "A wedding nearby needs rooms for the guests.", Choices = new[] {
                C("Offer a group rate", g => Busy(g, 35, "Full of wedding guests and confetti.")),
                C("Stick to the normal rates", g => Busy(g, 15, "A couple of the guests book with you.")) } },
        };
    }
}
