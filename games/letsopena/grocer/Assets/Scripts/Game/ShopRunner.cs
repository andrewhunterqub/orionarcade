using System;
using Shop.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Shop.Game
{
    /// Owns the shop game: boots the scene, runs the clock, turns clicks into building, saves (series task G1).
    /// The clock, saves, input and building are the engine's PremisesRunner; this is just the shop's parts.
    public sealed class ShopRunner : PremisesRunner
    {
        public ShopGame G;
        public ShopView World;
        public ShopHud Ui;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<ShopRunner>() != null) return;
            new GameObject("Shop").AddComponent<ShopRunner>();
        }

        void Awake()
        {
            BootScene();
            G = ShopGame.NewCareer((ulong)DateTime.Now.Ticks);
            MakeRig(G.S, 0.8f);
            World = ShopView.Create(Rig, G);
            Ui = new ShopHud(this);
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
                var s = LoadState<ShopState>();
                if (s == null) return false;
                if (s.awareness == null || s.awareness.Length != ShopContent.Crowds.Count) s.awareness = new float[ShopContent.Crowds.Count];
                foreach (var rd in ShopContent.Ranges) if (s.Line(rd.Id) == null) s.stock.Add(new StockLine { id = rd.Id });
                Switch(new ShopGame(s));
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Couldn't load: " + e.Message); return false; }
        }

        public void NewCareer(int difficulty)
        {
            Switch(ShopGame.NewCareer((ulong)DateTime.Now.Ticks, difficulty));
            Save();
        }

        void Switch(ShopGame g)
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
        protected override PremisesGame MakeCareer(ulong seed, int difficulty) => ShopGame.NewCareer(seed, difficulty);
        protected override void Bind(PremisesGame g) => Switch((ShopGame)g);
    }
}
