using System.Collections.Generic;
using UnityEngine;

namespace Orion.LetsOpenA.View
{
    /// First-person surface detail (owner request, Monday): at eye height the flat-coloured floors and walls read
    /// as cardboard, so while walking they get textures generated in code (no image files to ship): wood boards
    /// with grain, parquet, tiles with grout, terrazzo, stone flags, carpet, brick and mortar, panelling, plaster
    /// and wallpaper. Each texture is greyscale detail, tinted by the finish's own colour, so every colour works.
    public static class SurfaceDetail
    {
        public enum Kind { Planks, Parquet, Tiles, Terrazzo, Stone, Carpet, Brick, Panelling, Plaster, Wallpaper, GlazedTiles, WoodGrain, BrushedMetal, Brass, Fabric }
        const int Size = 256;

        static readonly Dictionary<Kind, Texture2D> _tex = new Dictionary<Kind, Texture2D>();
        static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        static Shader _std;

        public static Kind FloorKind(string id) => id switch
        {
            "boards" or "oak" or "scaffold" => Kind.Planks,
            "parquet" => Kind.Parquet,
            "checker" or "victorian" or "marble" => Kind.Tiles,
            "terrazzo" => Kind.Terrazzo,
            "concrete" or "slate" => Kind.Stone,
            _ => Kind.Carpet, // carpet, sticky, cosmic
        };

        public static Kind WallKind(string id) => id switch
        {
            "brick" or "whitewash" => Kind.Brick,
            "panelling" or "darkoak" => Kind.Panelling,
            "damask" => Kind.Wallpaper,
            "tiles" => Kind.GlazedTiles,
            _ => Kind.Plaster,
        };

        static float Gloss(Kind k) => k switch
        {
            Kind.Tiles => 0.65f, Kind.GlazedTiles => 0.75f, Kind.Terrazzo => 0.55f, Kind.Planks => 0.35f, Kind.Parquet => 0.45f,
            Kind.Panelling => 0.4f, Kind.Stone => 0.3f, Kind.Brick => 0.08f, Kind.Carpet => 0.02f,
            Kind.WoodGrain => 0.45f, Kind.BrushedMetal => 0.72f, Kind.Brass => 0.82f, Kind.Fabric => 0.05f, _ => 0.15f,
        };

        /// A material for this finish colour and detail, with the texture repeated `repeat` times (per unit of surface).
        public static Material For(Kind kind, uint rgb, Vector2 repeat)
        {
            string key = $"{kind}|{rgb:x6}|{repeat.x:0.##}|{repeat.y:0.##}";
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            if (_std == null) _std = Shader.Find("Standard");
            m = new Material(_std)
            {
                name = "detail_" + key,
                color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255),
                mainTexture = Tex(kind),
                mainTextureScale = repeat,
            };
            m.SetFloat("_Glossiness", Gloss(kind));
            _mats[key] = m;
            return m;
        }

        static float Metal(Kind k) => k == Kind.BrushedMetal ? 0.75f : k == Kind.Brass ? 0.85f : 0f;

        // ---- Furniture and the bar (owner asked to expand the test, Monday) ----
        static readonly Dictionary<Material, Material> _parts = new Dictionary<Material, Material>();

        /// What a flat-coloured part is made of, judged by its colour: browns are wood, greys brushed metal, golds
        /// brass, rich colours fabric. Whites, very dark parts and anything that glows stay as they are (null).
        public static Kind? PartKind(Color c)
        {
            Color.RGBToHSV(c, out float h, out float sat, out float val);
            h *= 360f;
            if (val > 0.9f && sat < 0.15f) return null;                 // white: plates, cream, paper
            if (val < 0.12f) return null;                                // near-black: rubber, screens
            if (sat < 0.12f) return val > 0.35f ? Kind.BrushedMetal : null;   // greys: steel, chrome, taps
            if (h >= 38f && h <= 58f && sat > 0.45f && val > 0.6f) return Kind.Brass;
            if (h >= 10f && h <= 45f && val < 0.8f) return Kind.WoodGrain;     // browns, oranges-to-tan
            return Kind.Fabric;                                          // upholstery, cushions, felt, paint
        }

        /// The detailed version of a furniture part's material, or the same material if it should stay flat.
        public static Material ForPart(Material flat)
        {
            if (flat == null || flat.IsKeywordEnabled("_EMISSION")) return flat;
            if (_parts.TryGetValue(flat, out var m) && m != null) return m;
            var kind = PartKind(flat.color);
            if (kind == null) { _parts[flat] = flat; return flat; }
            if (_std == null) _std = Shader.Find("Standard");
            m = new Material(_std) { name = "detailpart_" + flat.name, color = flat.color, mainTexture = Tex(kind.Value) };
            m.SetFloat("_Glossiness", Gloss(kind.Value));
            m.SetFloat("_Metallic", Metal(kind.Value));
            _parts[flat] = m;
            return m;
        }

        static Texture2D Tex(Kind k)
        {
            if (_tex.TryGetValue(k, out var t) && t != null) return t;
            var px = new Color32[Size * Size];
            var rng = new System.Random(1000 + (int)k);
            float N(int x, int y, float scale) => Mathf.PerlinNoise(x * scale + (int)k * 17.3f, y * scale + (int)k * 9.1f);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float v = 1f;
                    switch (k)
                    {
                        case Kind.Planks:
                        {
                            // Four boards across, staggered end joints, grain along the board.
                            int board = x / (Size / 4); int bx = x % (Size / 4);
                            int offset = (board * 97) % Size;
                            int by = (y + offset) % Size;
                            float grain = 0.88f + 0.12f * Mathf.Sin((bx * 0.35f + N(bx, by, 0.02f) * 9f)) * N(x, y, 0.05f);
                            v = grain * (0.9f + 0.1f * ((board * 37) % 5) / 4f);
                            if (bx < 2 || by < 2) v *= 0.55f; // seams
                            break;
                        }
                        case Kind.Parquet:
                        {
                            int cell = Size / 8; int cx = x / cell, cy = y / cell;
                            bool along = ((cx + cy) & 1) == 0;
                            int lx = x % cell, ly = y % cell;
                            v = 0.85f + 0.15f * Mathf.Sin((along ? ly : lx) * 0.9f + N(x, y, 0.04f) * 6f);
                            if (lx < 1 || ly < 1) v *= 0.6f;
                            break;
                        }
                        case Kind.Tiles:
                        case Kind.GlazedTiles:
                        {
                            int tile = k == Kind.Tiles ? Size : Size / 4; /* floor tiles: one per square, as the checker is per square */ int lx = x % tile, ly = y % tile;
                            bool grout = lx < 3 || ly < 3;
                            v = grout ? 0.62f : 0.95f + 0.05f * N(x, y, 0.03f);
                            if (!grout && k == Kind.GlazedTiles) v += 0.06f * Mathf.Sin(ly * 0.08f); // a little glaze ripple
                            break;
                        }
                        case Kind.Terrazzo:
                            v = 0.92f + 0.06f * N(x, y, 0.02f);
                            if (rng.NextDouble() < 0.02) v = 0.6f + (float)rng.NextDouble() * 0.5f;
                            break;
                        case Kind.Stone:
                        {
                            int flag = Size / 2; int lx = x % flag, ly = y % flag;
                            v = 0.8f + 0.2f * N(x, y, 0.03f) * N(x + 50, y + 50, 0.1f);
                            if (lx < 2 || ly < 2) v *= 0.55f;
                            break;
                        }
                        case Kind.Carpet:
                            v = 0.85f + 0.15f * (float)rng.NextDouble() * 0.6f + 0.08f * N(x, y, 0.08f);
                            break;
                        case Kind.Brick:
                        {
                            // Brick courses: 8 rows of 4 bricks, staggered, with mortar and a little colour variation.
                            int rowH = Size / 8, brickW = Size / 4; int row = y / rowH;
                            int lx = (x + (row % 2) * brickW / 2) % brickW, ly = y % rowH;
                            bool mortar = lx < 4 || ly < 4;
                            int brick = row * 7 + (x + (row % 2) * brickW / 2) / brickW;
                            v = mortar ? 1.25f : 0.82f + 0.12f * ((brick * 53) % 7) / 6f + 0.06f * N(x, y, 0.15f);
                            break;
                        }
                        case Kind.Panelling:
                        {
                            int panel = Size / 2; int lx = x % panel, ly = y % (Size);
                            bool rail = ly < 10 || (ly > Size / 2 - 5 && ly < Size / 2 + 5) || lx < 6;
                            v = (rail ? 1.08f : 0.9f) * (0.92f + 0.08f * Mathf.Sin(lx * 0.5f + N(x, y, 0.02f) * 5f));
                            if (lx == 6 || lx == 7) v *= 0.6f;
                            break;
                        }
                        case Kind.Wallpaper:
                        {
                            // A repeating damask-ish diamond, slightly sheened.
                            float u = (x % 64) / 64f - 0.5f, w = (y % 64) / 64f - 0.5f;
                            float d = Mathf.Abs(u) + Mathf.Abs(w);
                            v = d < 0.3f && d > 0.18f ? 1.18f : 0.95f;
                            break;
                        }
                        case Kind.WoodGrain:
                        {
                            // Long grain with the odd knot: bands bent by noise.
                            float bend = Mathf.PerlinNoise(x * 0.012f, y * 0.004f) * 14f;
                            v = 0.86f + 0.1f * Mathf.Sin(y * 0.11f + bend) + 0.04f * N(x, y, 0.2f);
                            break;
                        }
                        case Kind.BrushedMetal:
                        case Kind.Brass:
                        {
                            // Fine streaks in one direction.
                            float streak = Mathf.PerlinNoise(y * 0.9f, (int)k * 3.1f);
                            v = (k == Kind.Brass ? 0.96f : 0.9f) + (k == Kind.Brass ? 0.05f : 0.1f) * streak + 0.02f * (float)rng.NextDouble();
                            break;
                        }
                        case Kind.Fabric:
                        {
                            bool warp = ((x >> 1) + (y >> 1)) % 2 == 0;
                            v = (warp ? 0.93f : 1.0f) * (0.94f + 0.06f * N(x, y, 0.06f));
                            break;
                        }
                        default: // plaster
                            v = 0.94f + 0.06f * N(x, y, 0.025f) + 0.03f * N(x, y, 0.12f);
                            break;
                    }
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 222f), 0, 255);
                    px[y * Size + x] = new Color32(b, b, b, 255);
                }
            t = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, name = "detail_" + k };
            t.SetPixels32(px);
            t.Apply(true, true);
            _tex[k] = t;
            return t;
        }
    }
}
