using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Loab.Game
{
    /// Daily challenge leaderboards (E8) through the Orion Arcade page. Off the arcade (the editor, a
    /// local build) every request comes back with an error, and the game carries on without it.
    public static class LoabBoard
    {
        [Serializable] public sealed class Entry { public string name; public int score; public string detail; public bool me; }
        [Serializable] public sealed class Result { public string error; public int best = -1; public List<Entry> top = new List<Entry>(); }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int LoabBoard_Request(string kind, string board, int score, string detail);
        [DllImport("__Internal")] static extern string LoabBoard_Poll(int id);
        [DllImport("__Internal")] static extern int LoabBoard_SignedIn();
        [DllImport("__Internal")] static extern void LoabBoard_SignIn();
#else
        static int LoabBoard_Request(string kind, string board, int score, string detail) => -1;
        static string LoabBoard_Poll(int id) => "{\"error\":\"Leaderboards are only available in the arcade.\"}";
        static int LoabBoard_SignedIn() => 0;
        static void LoabBoard_SignIn() { }
#endif

        static readonly Dictionary<int, Action<Result>> _pending = new Dictionary<int, Action<Result>>();

        public static bool SignedIn { get { try { return LoabBoard_SignedIn() == 1; } catch { return false; } } }
        public static void SignIn() { try { LoabBoard_SignIn(); } catch { } }

        public static void Fetch(string board, Action<Result> done) => Send("top", board, 0, "", done);
        public static void Submit(string board, int score, string detail, Action<Result> done) => Send("submit", board, score, detail, done);

        static void Send(string kind, string board, int score, string detail, Action<Result> done)
        {
            int id;
            try { id = LoabBoard_Request(kind, board, score, detail ?? ""); }
            catch (Exception e) { done(new Result { error = e.Message }); return; }
            if (id < 0) { done(Parse(LoabBoard_Poll(id))); return; }
            _pending[id] = done;
        }

        /// Called every frame by the HUD.
        public static void Update()
        {
            if (_pending.Count == 0) return;
            foreach (var id in new List<int>(_pending.Keys))
            {
                string json;
                try { json = LoabBoard_Poll(id); } catch { json = "{\"error\":\"Lost touch with the leaderboard.\"}"; }
                if (string.IsNullOrEmpty(json)) continue;
                var done = _pending[id];
                _pending.Remove(id);
                done(Parse(json));
            }
        }

        static Result Parse(string json)
        {
            try { var r = JsonUtility.FromJson<Result>(json); if (r != null) { if (r.top == null) r.top = new List<Entry>(); if (string.IsNullOrEmpty(r.error)) r.error = null; return r; } }
            catch { }
            return new Result { error = "Couldn't read the leaderboard." };
        }
    }
}
