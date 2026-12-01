using System;
using Rest.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Rest.Game
{
    /// Owns the restaurant game: boots the scene, runs the clock, turns clicks into building, saves (series task R1).
    /// The clock, saves, input and building are the engine's PremisesRunner; this is just the restaurant's parts.
    public sealed class RestRunner : PremisesRunner
    {
        public RestGame G;
        public RestView World;
        public RestHud Ui;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<RestRunner>() != null) return;
            new GameObject("Restaurant").AddComponent<RestRunner>();
        }

        void Awake()
        {
            BootScene();
            G = RestGame.NewCareer((ulong)DateTime.Now.Ticks);
            MakeRig(G.S, 0.8f);
            World = RestView.Create(Rig, G);
            Ui = new RestHud(this);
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
                var s = LoadState<RestState>();
                if (s == null) return false;
                if (s.awareness == null || s.awareness.Length != RestContent.Crowds.Count) s.awareness = new float[RestContent.Crowds.Count];
                foreach (var d in RestContent.Dishes) if (s.Menu(d.Id) == null) s.menu.Add(new MenuDish { id = d.Id, price = d.Price, on = false });
                Switch(new RestGame(s));
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Couldn't load: " + e.Message); return false; }
        }

        public void NewCareer(int difficulty)
        {
            Switch(RestGame.NewCareer((ulong)DateTime.Now.Ticks, difficulty));
            Save();
        }

        void Switch(RestGame g)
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
        protected override PremisesGame MakeCareer(ulong seed, int difficulty) => RestGame.NewCareer(seed, difficulty);
        protected override void Bind(PremisesGame g) => Switch((RestGame)g);
    }
}
