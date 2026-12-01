using System;
using Cafe.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Cafe.Game
{
    /// Owns the café game: boots the scene, runs the clock, turns clicks into building, saves (series task C1).
    /// The clock, saves, input and building are the engine's PremisesRunner; this is just the café's parts.
    public sealed class CafeRunner : PremisesRunner
    {
        public CafeGame G;
        public CafeView World;
        public CafeHud Ui;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<CafeRunner>() != null) return;
            new GameObject("Cafe").AddComponent<CafeRunner>();
        }

        void Awake()
        {
            BootScene();
            G = CafeGame.NewCareer((ulong)DateTime.Now.Ticks);
            MakeRig(G.S, 0.8f);
            World = CafeView.Create(Rig, G);
            Ui = new CafeHud(this);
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
                var s = LoadState<CafeState>();
                if (s == null) return false;
                if (s.awareness == null || s.awareness.Length != CafeContent.Segments.Count) s.awareness = new float[CafeContent.Segments.Count];
                foreach (var p in CafeContent.Products) if (s.Menu(p.Id) == null) s.menu.Add(new MenuItem { id = p.Id, price = p.Price, on = false });
                Switch(new CafeGame(s));
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Couldn't load: " + e.Message); return false; }
        }

        public void NewCareer(int difficulty)
        {
            Switch(CafeGame.NewCareer((ulong)DateTime.Now.Ticks, difficulty));
            Save();
        }

        void Switch(CafeGame g)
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
        protected override PremisesGame MakeCareer(ulong seed, int difficulty) => CafeGame.NewCareer(seed, difficulty);
        protected override void Bind(PremisesGame g) => Switch((CafeGame)g);
        protected override void GameKeys()
        {
            if (Input.GetKeyDown(KeyCode.P)) Ui.DoPour();
            base.GameKeys();
        }
    }
}
