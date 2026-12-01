using System;
using Gym.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Gym.Game
{
    /// Owns the gym game: boots the scene, runs the clock, turns clicks into building, saves (series task Y1).
    /// The clock, saves, input and building are the engine's PremisesRunner; this is just the gym's parts.
    public sealed class GymRunner : PremisesRunner
    {
        public GymGame G;
        public GymView World;
        public GymHud Ui;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<GymRunner>() != null) return;
            new GameObject("Gym").AddComponent<GymRunner>();
        }

        void Awake()
        {
            BootScene();
            G = GymGame.NewCareer((ulong)DateTime.Now.Ticks);
            MakeRig(G.S, 0.8f);
            World = GymView.Create(Rig, G);
            Ui = new GymHud(this);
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
                var s = LoadState<GymState>();
                if (s == null) return false;
                if (s.awareness == null || s.awareness.Length != GymContent.Crowds.Count) s.awareness = new float[GymContent.Crowds.Count];
                if (s.members == null || s.members.Length != GymContent.Crowds.Count) s.members = new float[GymContent.Crowds.Count];
                if (s.mood == null || s.mood.Length != GymContent.Crowds.Count) s.mood = new float[GymContent.Crowds.Count];
                Switch(new GymGame(s));
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Couldn't load: " + e.Message); return false; }
        }

        public void NewCareer(int difficulty)
        {
            Switch(GymGame.NewCareer((ulong)DateTime.Now.Ticks, difficulty));
            Save();
        }

        void Switch(GymGame g)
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
        protected override PremisesGame MakeCareer(ulong seed, int difficulty) => GymGame.NewCareer(seed, difficulty);
        protected override void Bind(PremisesGame g) => Switch((GymGame)g);
    }
}
