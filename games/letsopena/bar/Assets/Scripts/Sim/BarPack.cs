using Orion.LetsOpenA;

namespace Loab.Sim
{
    /// Let's Open A Bar! as a game in the series (series task E3): its content goes into the engine's Catalog.
    /// Installed by Game's static constructor, so nothing (Unity or the SimRunner) can run before it.
    public sealed class BarPack : GamePack
    {
        public override string Slug => "loab";
        public override string Title => "Let's Open A Bar!";

        protected override void Load()
        {
            Catalog.CounterCategory = "Bar";
            Roles.Register();
            _ = Content.Items.Count; // runs Content's static constructor, which fills the Catalog
        }

        public static void Ensure() => Install(new BarPack());
    }
}
