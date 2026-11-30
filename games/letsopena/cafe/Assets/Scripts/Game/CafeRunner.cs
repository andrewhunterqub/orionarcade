using System;
using Cafe.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.UI;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Cafe.Game
{
    /// Owns the café game: boots the scene, runs the clock, turns clicks into building, saves (series task C1).
    public sealed class CafeRunner : PremisesRunner
    {
        public CafeGame G;
        public CafeView World;
        public CafeHud Ui;
        public float Speed = 1f;                      // game minutes per real second at 1x: 2


        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<CafeRunner>() != null) return;
            new GameObject("Cafe").AddComponent<CafeRunner>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.shadowDistance = 60;
            QualitySettings.shadows = ShadowQuality.All;
            ModelKit.Init(Resources.Load<Material>("Materials/Lit"), Resources.Load<Material>("Materials/Glow"));
            Audio = gameObject.AddComponent<Sfx>();
            G = CafeGame.NewCareer((ulong)DateTime.Now.Ticks);
            var s = G.S;
            var centre = new Vector3((s.gridW - 1) / 2f, 0, (s.gridH - 1) / 2f - 1.2f);
            Rig = CameraRig.Create(centre, new Vector3(-2, 0, -4), new Vector3(s.gridW + 1, 0, s.gridH + 1));
            Rig.Zoom = Mathf.Min(CameraRig.MaxDist, Rig.Zoom * 0.8f);
            World = CafeView.Create(Rig, G);
            Ui = new CafeHud(this);
            Ui.ShowTitle();
        }

        // =====================================================================================
        //  Saves
        // =====================================================================================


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

        public void Save()
        {
            if (G.Phase == Phase.Open) return;
            SaveState(G.S);
        }

        // =====================================================================================
        //  The clock
        // =====================================================================================

        public void OnOpened() { Speed = 1f; Deselect(); CancelPlace(); Audio.Play("bell", 0.5f); }

        public void SkipDay()
        {
            int guard = 0;
            while (G.Phase == Phase.Open && !G.Tick(0.5f) && ++guard < 20000) { }
            if (G.Phase == Phase.Report) DayOver();
        }

        void DayOver()
        {
            Save();
            Audio.Play("till", 0.5f);
            Ui.ShowReport(G.LastDay);
        }

        public void NextDay() { G.NextDay(); Save(); Ui.MarkDirty(); }

        void Update()
        {
            if (G.Phase == Phase.Open && !Ui.OverlayOpen)
            {
                float minutes = Time.deltaTime * 2f * Speed;
                if (G.Tick(minutes)) DayOver();
            }
            HandleInput();
            Ui.Update();
        }

        // =====================================================================================
        //  Building and input: the engine's PremisesRunner, with the café's rules
        // =====================================================================================

        protected override PremisesView View => World;
        protected override HudShell Hud => Ui;
        protected override PremisesState State => G.S;
        protected override Layout Grid => G.L;
        protected override string CanBuild => G.Phase == Phase.Open ? "Wait until you've closed" : null;
        protected override string Place(string id, int x, int y, int rot) => G.Place(id, x, y, rot);
        protected override string MoveItem(int uid, int x, int y, int rot) => G.Move(uid, x, y, rot);
        protected override void OnBuilt() => Save();
        protected override void GameKeys()
        {
            if (Input.GetKeyDown(KeyCode.P)) Ui.DoPour();
            if (Input.GetKeyDown(KeyCode.Space) && G.Phase == Phase.Prep) { var e = G.Open(); if (e != null) Ui.Flash(e); else OnOpened(); }
        }
    }
}
