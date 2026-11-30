using System.Collections.Generic;
using UnityEngine;

namespace Orion.LetsOpenA.View
{
    /// Wear decals for first-person mode (owner idea, Monday): lightweight multiply quads that darken what's under
    /// them. Sticky stains on the floor, grime along the skirting, cracks and scuffs on the walls, glass rings and
    /// scratches on worn table and bar tops. Textures are generated in code: white means "no change".
    public static class Decals
    {
        public enum Kind { Stain, Grime, Crack, Scuff, Rings }
        const int Size = 128;
        static readonly Dictionary<Kind, Material> _mats = new Dictionary<Kind, Material>();
        static Material _base;

        public static Material Mat(Kind k)
        {
            if (_mats.TryGetValue(k, out var m) && m != null) return m;
            if (_base == null) _base = Resources.Load<Material>("Materials/Decal");
            if (_base == null) return null; // shader missing: no decals, nothing breaks
            m = new Material(_base) { name = "decal_" + k, mainTexture = Tex(k) };
            _mats[k] = m;
            return m;
        }

        static Texture2D Tex(Kind k)
        {
            var px = new float[Size * Size];
            for (int i = 0; i < px.Length; i++) px[i] = 1f;
            var r = new System.Random(500 + (int)k);
            float N(float x, float y, float s) => Mathf.PerlinNoise(x * s + (int)k * 13.7f, y * s + (int)k * 7.3f);
            void Dark(int x, int y, float v) { if (x >= 0 && y >= 0 && x < Size && y < Size) px[y * Size + x] = Mathf.Min(px[y * Size + x], v); }
            void Line(float x0, float y0, float x1, float y1, float v, int w)
            {
                int n = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
                for (int i = 0; i <= n; i++) { float t = n == 0 ? 0 : i / (float)n; int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)); for (int a = 0; a < w; a++) { Dark(x + a, y, v); Dark(x, y + a, v); } }
            }
            switch (k)
            {
                case Kind.Stain: // an irregular sticky patch with a darker rim, faded at the edge
                    for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
                    {
                        float dx = (x - Size / 2f) / (Size / 2f), dy = (y - Size / 2f) / (Size / 2f);
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / (0.55f + 0.35f * N(x, y, 0.05f));
                        if (d < 1f) px[y * Size + x] = Mathf.Lerp(0.55f, 0.9f, Mathf.SmoothStep(0, 1, d)) - (d > 0.85f && d < 1f ? 0.08f : 0f);
                    }
                    break;
                case Kind.Grime: // darker at the bottom (the skirting), fading up, a little blotchy
                    for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
                        px[y * Size + x] = Mathf.Lerp(0.55f, 1f, Mathf.Pow(y / (float)Size, 0.6f)) + 0.08f * (N(x, y, 0.08f) - 0.5f);
                    break;
                case Kind.Crack: // a wandering crack with a few branches
                {
                    void Crack(float x, float y, float ang, int steps, int depth)
                    {
                        for (int i = 0; i < steps; i++)
                        {
                            float nx = x + Mathf.Cos(ang) * 3f, ny = y + Mathf.Sin(ang) * 3f;
                            Line(x, y, nx, ny, 0.35f, depth == 0 ? 2 : 1);
                            x = nx; y = ny; ang += ((float)r.NextDouble() - 0.5f) * 0.9f;
                            if (depth < 2 && r.NextDouble() < 0.08) Crack(x, y, ang + (r.NextDouble() < 0.5 ? 0.8f : -0.8f), steps / 2, depth + 1);
                        }
                    }
                    Crack(Size / 2f, 4, Mathf.PI / 2f, 40, 0);
                    break;
                }
                case Kind.Scuff: // short, soft strokes
                    for (int i = 0; i < 10; i++)
                    {
                        float x = r.Next(10, Size - 30), y = r.Next(10, Size - 10), len = r.Next(8, 26), ang = ((float)r.NextDouble() - 0.5f) * 0.6f;
                        Line(x, y, x + Mathf.Cos(ang) * len, y + Mathf.Sin(ang) * len, 0.6f + 0.2f * (float)r.NextDouble(), 2);
                    }
                    break;
                case Kind.Rings: // glass rings and fine scratches on a table top
                    for (int i = 0; i < 4; i++)
                    {
                        float cx = r.Next(20, Size - 20), cy = r.Next(20, Size - 20), rad = r.Next(7, 11);
                        for (int a = 0; a < 90; a++) { float t = a / 90f * Mathf.PI * 2; if (r.NextDouble() < 0.85) Dark(Mathf.RoundToInt(cx + Mathf.Cos(t) * rad), Mathf.RoundToInt(cy + Mathf.Sin(t) * rad), 0.62f); }
                    }
                    for (int i = 0; i < 14; i++) { float x = r.Next(0, Size), y = r.Next(0, Size), ang = (float)r.NextDouble() * 6.28f, len = r.Next(10, 40); Line(x, y, x + Mathf.Cos(ang) * len, y + Mathf.Sin(ang) * len, 0.8f, 1); }
                    break;
            }
            var c = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++) { byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(px[i] * 255f), 0, 255); c[i] = new Color32(b, b, b, 255); }
            var t2 = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { wrapMode = k == Kind.Grime ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "decal_" + k };
            t2.SetPixels32(c); t2.Apply(true, true);
            return t2;
        }
    }
}
