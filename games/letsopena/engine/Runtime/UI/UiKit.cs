using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Orion.LetsOpenA.UI
{
    /// Shared UI Toolkit helpers (series task E13): elements, labels, buttons, rows, progress bars, stats,
    /// money formatting, the phone/large-text scale and the paper-grain overlay. Class names match the
    /// series stylesheet (the bar's Loab.uss for now).
    public static class UiKit
    {
        public static VisualElement El(params string[] cls)
        {
            var e = new VisualElement();
            foreach (var c in cls) e.AddToClassList(c);
            return e;
        }

        public static Label Lbl(string text, params string[] cls)
        {
            var l = new Label(text);
            foreach (var c in cls) if (!string.IsNullOrEmpty(c)) l.AddToClassList(c);
            return l;
        }

        public static Button Btn(string text, Action onClick, params string[] cls)
        {
            var b = new Button(onClick) { text = text };
            b.AddToClassList("btn");
            foreach (var c in cls) b.AddToClassList(c);
            return b;
        }

        public static VisualElement Row(params VisualElement[] kids)
        {
            var r = El("row");
            foreach (var k in kids) if (k != null) r.Add(k);
            return r;
        }

        public static VisualElement Bar(float frac, Color? colour = null, float width = -1)
        {
            var bg = El("bar-bg");
            if (width > 0) { bg.style.width = width; bg.style.flexGrow = 0; }
            var fill = El("bar-fill");
            fill.style.width = Length.Percent(Mathf.Clamp01(frac) * 100f);
            if (colour.HasValue) fill.style.backgroundColor = colour.Value;
            bg.Add(fill);
            return bg;
        }

        public static string Money(float v) => (v < 0 ? "-£" : "£") + Mathf.Abs(v).ToString("#,0");

        public static VisualElement Spacer() { var e = new VisualElement(); e.style.flexGrow = 1; return e; }

        public static VisualElement Stat(Label value, Label label)
        {
            var s = El("stat");
            s.Add(value); s.Add(label);
            return s;
        }

        // The phone boost is for landscape, where a 1366x800 layout shrinks a lot on a phone. A tablet held
        // upright uses the 800-wide portrait layout, which is already big enough (task Z6).
        public static float UiScale(bool largeText, bool tall)
        {
            float s = Application.isMobilePlatform && !tall ? 1.6f : 1f; // phones fit to height (task Z6), so a bit more to keep the same size
            return largeText ? s * 1.18f : s;
        }

        /// Paper-grain overlay (bar visual brief V3): a faint, fixed speckle over the world, under the panels,
        /// so the flat-shaded scene reads like a printed illustration.
        public static VisualElement Grain()
        {
            const int W = 1024, H = 640;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "loab-grain" };
            var px = new Color32[W * H];
            var rng = new System.Random(1977);
            for (int i = 0; i < px.Length; i++)
            {
                double v = rng.NextDouble() - 0.5;
                byte a = (byte)(System.Math.Abs(v) * 2 * 16); // at most about 6% opacity
                // Mostly dark flecks: light ones read as TV static on the night scene.
                px[i] = v > 0 ? new Color32(255, 248, 235, (byte)(a * 0.35f)) : new Color32(40, 28, 20, a);
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            var grain = new VisualElement { name = "grain", pickingMode = PickingMode.Ignore };
            grain.style.position = Position.Absolute;
            grain.style.left = 0; grain.style.right = 0; grain.style.top = 0; grain.style.bottom = 0;
            grain.style.backgroundImage = new StyleBackground(tex);
            return grain;
        }
    }
}
