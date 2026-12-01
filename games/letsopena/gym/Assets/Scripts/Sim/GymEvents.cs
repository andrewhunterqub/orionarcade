using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Gym.Sim
{
    /// The gym's morning events (series task Y4, on the engine's shared event system): things that happen before
    /// you open, each with a choice. "demand" changes how many come in today; the rest are shared effects.
    public static class GymEvents
    {
        static string Buzz(PremisesGame g, float amount, string text)
        {
            var a = ((GymGame)g).S.awareness;
            for (int i = 0; i < a.Length; i++) a[i] = System.Math.Min(1f, a[i] + amount);
            return text;
        }
        static string Busy(PremisesGame g, int pct, string text) { g.SetToday("demand", pct); return text; }
        static bool Is(ItemDef d, string id) => d.Id == id;
        static EventChoice C(string label, System.Func<PremisesGame, string> apply) => new EventChoice(label, apply);
        /// A rival takes a few members from every crowd.
        static string Rival(PremisesGame g, string text)
        {
            var m = ((GymGame)g).S.members;
            for (int i = 0; i < m.Length; i++) m[i] *= 0.95f;
            return text;
        }
        public static readonly List<GameEvent> All = new List<GameEvent>
        {
            new GameEvent { Id = "showers", Title = "Cold showers", Body = "The boiler's playing up and the showers are freezing.", Choices = new[] {
                C("Plumber today (£160)", g => g.Pay(160, "Hot water by lunchtime.")),
                C("Put a sign on the door", g => g.Morale(-5, g.Reputation(-0.15f, "Lots of grumbling in the changing rooms."))) } },
            new GameEvent { Id = "heatwave", Title = "Heatwave", Body = "It's going to be 31° and the gym has no air conditioning.", When = g => g.Base.Season == 3, Chance = 2f, Choices = new[] {
                C("Buy big fans (£120)", g => g.Pay(120, Busy(g, -5, "Hot, but bearable."))),
                C("Prop the doors open", g => Busy(g, -25, "Only the keenest turn up.")) } },
            new GameEvent { Id = "rival", Title = "A budget gym opens", Body = "A cut-price chain has opened down the road with a £10 a month offer.", FromDay = 10, Once = true, Chance = 0.6f, Choices = new[] {
                C("Run a bring-a-friend week (£150)", g => g.Pay(150, Buzz(g, 0.05f, "Members bring friends and you hold your own."))),
                C("Ignore it", g => Rival(g, "A few members try the new place and don't come back.")) } },
            new GameEvent { Id = "injury", Title = "An injury", Body = "A member hurt their back on the leg press. They say it slipped.", Choices = new[] {
                C("Service every machine (£200)", g => g.Wear(d => d.Fn == ItemFn.Station, -30, g.Pay(200, "Everything checked and oiled. Members notice."))),
                C("Put an \"at your own risk\" sign up", g => g.Reputation(-0.1f, "It doesn't go down well.")) } },
            new GameEvent { Id = "influencer", Title = "A fitness influencer", Body = "A local fitness influencer wants to film a workout here.", FromDay = 4, Once = true, Chance = 0.6f, Choices = new[] {
                C("Let them, and give them a free month", g => g.Reputation(0.1f, Buzz(g, 0.07f, "The video does well. New faces at the desk."))),
                C("No filming in the gym", g => g.Morale(3, "Members like the privacy.")) } },
        };
    }
}
