using System;
using Make.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Make.Game
{
    /// Owns the studio game: boots the scene, runs the clock, building and saves. All of that is the engine's
    /// PremisesRunner; this is just Let's Make A Product!'s types (build step P3).
    public sealed class MakeRunner : PremisesRunner
    {
        public MakeGame G;
        public MakeView World;
        public MakeHud Ui;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<MakeRunner>() != null) return;
            new GameObject("Studio").AddComponent<MakeRunner>();
        }

        void Awake()
        {
            BootScene();
            G = MakeGame.NewCareer((ulong)DateTime.Now.Ticks);
            MakeRig(G.S, 0.75f);
            World = MakeView.Create(Rig, G);
            Ui = new MakeHud(this);
            Ui.ShowTitle();
        }

        void Update()
        {
            TickClock();
            HandleInput();
            Ui.Update();
        }

        public bool Continue()
        {
            try
            {
                var s = LoadState<MakeState>();
                if (s == null) return false;
                Switch(new MakeGame(s));
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Couldn't load: " + e.Message); return false; }
        }

        public void NewCareer(int difficulty)
        {
            var g = MakeGame.NewCareer((ulong)DateTime.Now.Ticks, difficulty);
            // QA (play.html?...&qa=studio): a new studio jumps ten weeks on, with kit, products on sale and an upgrade brief.
            if (Application.absoluteURL != null && Application.absoluteURL.Contains("qa=studio")) g.QaStudio();
            // QA (...&qa=mini3): two projects at stage 3, to try that stage's hands-on games.
            int qi = Application.absoluteURL?.IndexOf("qa=mini") ?? -1;
            if (qi >= 0 && qi + 7 < Application.absoluteURL.Length) g.QaMini(Application.absoluteURL[qi + 7] - '0');
            Switch(g);
            Save();
        }

        void Switch(MakeGame g)
        {
            G = g;
            CancelPlace(); Deselect();
            World.Bind(g);
            Speed = 1f;
        }

        protected override PremisesView View => World;
        protected override HudShell Hud => Ui;
        protected override PremisesGame Game => G;
        protected override void ShowReport() => Ui.ShowReport(G.LastDay);
        protected override PremisesGame MakeCareer(ulong seed, int difficulty) => MakeGame.NewCareer(seed, difficulty);
        protected override void Bind(PremisesGame g) => Switch((MakeGame)g);
    }
}
