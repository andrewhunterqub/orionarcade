using System;
using Bake.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Bake.Game
{
    /// Owns the bakery game: boots the scene, runs the clock, turns clicks into building, saves (series task B1).
    /// The clock, saves, input and building are the engine's PremisesRunner; this is just the bakery's parts.
    public sealed class BakeRunner : PremisesRunner
    {
        public BakeGame G;
        public BakeView World;
        public BakeHud Ui;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<BakeRunner>() != null) return;
            new GameObject("Bakery").AddComponent<BakeRunner>();
        }

        void Awake()
        {
            BootScene();
            G = BakeGame.NewCareer((ulong)DateTime.Now.Ticks);
            MakeRig(G.S, 0.8f);
            World = BakeView.Create(Rig, G);
            Ui = new BakeHud(this);
            Ui.ShowTitle();
        }

        void Update()
        {
            TickClock();
            HandleInput();
            Ui.Update();
        }

        // ---- Saves (older saves get any lists added since) ----

        public bool Continue()
        {
            try
            {
                var s = LoadState<BakeState>();
                if (s == null) return false;
                if (s.awareness == null || s.awareness.Length != BakeContent.Crowds.Count) s.awareness = new float[BakeContent.Crowds.Count];
                foreach (var b in BakeContent.Bakes) if (s.Line(b.Id) == null) s.lines.Add(new BakeLine { id = b.Id, price = b.Price });
                Switch(new BakeGame(s));
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Couldn't load: " + e.Message); return false; }
        }

        public void NewCareer(int difficulty)
        {
            Switch(BakeGame.NewCareer((ulong)DateTime.Now.Ticks, difficulty));
            Save();
        }

        void Switch(BakeGame g)
        {
            G = g;
            CancelPlace(); Deselect();
            World.Bind(g);
            Speed = 1f;
        }

        // ---- The engine's hooks ----

        protected override PremisesView View => World;
        protected override HudShell Hud => Ui;
        protected override PremisesGame Game => G;
        protected override void ShowReport() => Ui.ShowReport(G.LastDay);
        protected override PremisesGame MakeCareer(ulong seed, int difficulty) => BakeGame.NewCareer(seed, difficulty);
        protected override void Bind(PremisesGame g) => Switch((BakeGame)g);
    }
}
