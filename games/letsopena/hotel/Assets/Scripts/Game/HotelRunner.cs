using System;
using Hotel.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Hotel.Game
{
    /// Owns the hotel game: boots the scene, runs the clock, turns clicks into building, saves (series task H1).
    /// The clock, saves, input and building are the engine's PremisesRunner; this is just the hotel's parts.
    public sealed class HotelRunner : PremisesRunner
    {
        public HotelGame G;
        public HotelView World;
        public HotelHud Ui;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<HotelRunner>() != null) return;
            new GameObject("Hotel").AddComponent<HotelRunner>();
        }

        void Awake()
        {
            BootScene();
            G = HotelGame.NewCareer((ulong)DateTime.Now.Ticks);
            MakeRig(G.S, 0.95f);
            World = HotelView.Create(Rig, G);
            Ui = new HotelHud(this);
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
                var s = LoadState<HotelState>();
                if (s == null) return false;
                if (s.awareness == null || s.awareness.Length != HotelContent.Crowds.Count) s.awareness = new float[HotelContent.Crowds.Count];
                if (s.rates == null || s.rates.Length != 4) s.rates = (float[])HotelContent.RackRate.Clone();
                Switch(new HotelGame(s));
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Couldn't load: " + e.Message); return false; }
        }

        public void NewCareer(int difficulty)
        {
            Switch(HotelGame.NewCareer((ulong)DateTime.Now.Ticks, difficulty));
            Save();
        }

        void Switch(HotelGame g)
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
        protected override PremisesGame MakeCareer(ulong seed, int difficulty) => HotelGame.NewCareer(seed, difficulty);
        protected override void Bind(PremisesGame g) => Switch((HotelGame)g);
    }
}
