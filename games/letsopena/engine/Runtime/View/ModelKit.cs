using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Orion.LetsOpenA.View
{
    /// The shared model-building kit (series task E12a): flat-coloured and glowing materials, primitive parts,
    /// bevelled boxes, rods, groups and mesh merging. Every game builds its props from these.
    /// Conventions: 1 cell = 1 unit, model centred on the root origin, y = 0 is the floor, front faces local -z.
    public static class ModelKit
    {
        static Material _lit, _glow;
        static readonly Dictionary<uint, Material> _mats = new Dictionary<uint, Material>();
        static readonly Dictionary<long, Material> _glows = new Dictionary<long, Material>();

        public const uint Metal = 0x888888, Chrome = 0xc8c8c8, Black = 0x1a1a1a, White = 0xf2f2f2, Brass = 0xd4a64a,
            DarkWood = 0x4a2e18, MidWood = 0x8a5a33, Cream = 0xe8dcc8;

        // =====================================================================================
        //  Materials
        // =====================================================================================

        public static void Init(Material lit, Material glow)
        {
            _lit = lit;
            _glow = glow;
            _mats.Clear();
            _glows.Clear();
        }

        public static Material BaseLit()
        {
            if (_lit == null) _lit = new Material(Shader.Find("Standard"));
            return _lit;
        }

        public static Color ToColor(uint rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        public static Material Mat(uint rgb)
        {
            rgb &= 0xffffff;
            if (_mats.TryGetValue(rgb, out var m) && m != null) return m;
            m = new Material(BaseLit()) { color = ToColor(rgb), name = "lit_" + rgb.ToString("x6") };
            _mats[rgb] = m;
            return m;
        }

        public static Material Glow(uint rgb, float intensity = 1.6f)
        {
            rgb &= 0xffffff;
            long key = ((long)rgb << 20) ^ Mathf.RoundToInt(intensity * 1000f);
            if (_glows.TryGetValue(key, out var m) && m != null) return m;
            var c = ToColor(rgb);
            m = new Material(_glow != null ? _glow : BaseLit()) { color = c, name = "glow_" + rgb.ToString("x6") };
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            _glows[key] = m;
            return m;
        }

        // Convenience overloads so callers can pass non-constant int colours (e.g. `ok ? 0x3ddc84 : 0xff4d4d`).
        public static Material Mat(int rgb) => Mat((uint)rgb);
        public static Material Glow(int rgb, float intensity = 1.6f) => Glow((uint)rgb, intensity);

        public static Material M(uint rgb) => Mat(rgb);
        public static Material G(uint rgb, float i = 1.6f) => Glow(rgb, i);

        public static uint Shade(uint rgb, float f)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(((rgb >> 16) & 255) * f), 0, 255);
            int g = Mathf.Clamp(Mathf.RoundToInt(((rgb >> 8) & 255) * f), 0, 255);
            int b = Mathf.Clamp(Mathf.RoundToInt((rgb & 255) * f), 0, 255);
            return (uint)((r << 16) | (g << 8) | b);
        }

        // =====================================================================================
        //  Primitive helpers
        // =====================================================================================

        public static GameObject Part(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Material m, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            var tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = localPos;
            tr.localRotation = Quaternion.Euler(euler);
            tr.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            if (Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)) < 0.09f) r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        public static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public static GameObject Box(Transform p, float x, float y, float z, float sx, float sy, float sz, Material m) =>
            Part(p, PrimitiveType.Cube, V(x, y, z), V(sx, sy, sz), m);

        // ---- Bevelled boxes (visual brief, task V3): hero props (bar counters, table tops, booth cushions)
        // get chamfered edges that catch the light. Built at the exact size so the bevel isn't stretched;
        // meshes are cached by size. Flat-shaded: 6 faces, 12 edge strips and 8 corner triangles.
        public static bool Bevels = true;
        static readonly Dictionary<long, Mesh> _bevelMeshes = new Dictionary<long, Mesh>();

        public static GameObject BevelBox(Transform p, float x, float y, float z, float sx, float sy, float sz, Material m, float bevel = 0.025f)
        {
            float b = Mathf.Min(bevel, Mathf.Min(sx, Mathf.Min(sy, sz)) * 0.3f);
            if (!Bevels || b < 0.004f) return Box(p, x, y, z, sx, sy, sz, m);
            long key = ((long)Mathf.RoundToInt(sx * 500) << 40) ^ ((long)Mathf.RoundToInt(sy * 500) << 20) ^ Mathf.RoundToInt(sz * 500) ^ ((long)Mathf.RoundToInt(b * 1000) << 58);
            if (!_bevelMeshes.TryGetValue(key, out var mesh) || mesh == null)
            {
                mesh = BevelMesh(sx * 0.5f, sy * 0.5f, sz * 0.5f, b);
                _bevelMeshes[key] = mesh;
            }
            var go = new GameObject("Bevel");
            go.transform.SetParent(p, false);
            go.transform.localPosition = V(x, y, z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        public static Mesh BevelMesh(float hx, float hy, float hz, float b)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Poly(params Vector3[] pts)
            {
                // Fan-triangulate, wound to face outward (the box is convex and centred on the origin).
                var c = Vector3.zero; foreach (var q in pts) c += q; c /= pts.Length;
                var n = Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]);
                bool flip = Vector3.Dot(n, c) < 0;
                int i0 = verts.Count;
                verts.AddRange(pts);
                for (int i = 1; i < pts.Length - 1; i++)
                {
                    if (flip) { tris.Add(i0); tris.Add(i0 + i + 1); tris.Add(i0 + i); }
                    else { tris.Add(i0); tris.Add(i0 + i); tris.Add(i0 + i + 1); }
                }
            }
            var h = new Vector3(hx, hy, hz);
            var hi = h - Vector3.one * b;
            // Faces: axis a at ±h, other two axes spanning ±(h - b).
            for (int a = 0; a < 3; a++)
                for (int sa = -1; sa <= 1; sa += 2)
                {
                    int u = (a + 1) % 3, v = (a + 2) % 3;
                    var pts = new Vector3[4];
                    int k = 0;
                    foreach (var (su, sv) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                    {
                        var q = Vector3.zero; q[a] = sa * h[a]; q[u] = su * hi[u]; q[v] = sv * hi[v];
                        pts[k++] = q;
                    }
                    Poly(pts);
                }
            // Edge strips between faces on axes a and c, running along axis e.
            for (int e = 0; e < 3; e++)
            {
                int a = (e + 1) % 3, c = (e + 2) % 3;
                for (int sa = -1; sa <= 1; sa += 2)
                    for (int sc = -1; sc <= 1; sc += 2)
                    {
                        Vector3 P(float ea, float ca, float ee) { var q = Vector3.zero; q[a] = ea; q[c] = ca; q[e] = ee; return q; }
                        Poly(P(sa * h[a], sc * hi[c], -hi[e]), P(sa * h[a], sc * hi[c], hi[e]), P(sa * hi[a], sc * h[c], hi[e]), P(sa * hi[a], sc * h[c], -hi[e]));
                    }
            }
            // Corner triangles.
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        Poly(new Vector3(sx * h.x, sy * hi.y, sz * hi.z), new Vector3(sx * hi.x, sy * h.y, sz * hi.z), new Vector3(sx * hi.x, sy * hi.y, sz * h.z));
            var mesh = new Mesh { name = "bevel" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- Mesh merging (performance pass, task X6): an item is dozens of primitives, each its own draw.
        // Merge them into one renderer with one submesh per material. Nothing animates item parts, wear
        // tinting works per submesh, and halos and lights are added later by WorldView, so they stay separate.
        public static bool MergeMeshes = true;

        /// Destroys an item model and the merged mesh it owns.
        public static void DestroyModel(GameObject go)
        {
            if (go == null) return;
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
                if (f.name == "Merged" && f.sharedMesh != null) Object.Destroy(f.sharedMesh);
            Object.Destroy(go);
        }

        public static void Merge(GameObject root)
        {
            var filters = root.GetComponentsInChildren<MeshFilter>();
            if (filters.Length < 2) return;
            var toRoot = root.transform.worldToLocalMatrix;
            var byMat = new Dictionary<Material, List<CombineInstance>>();
            var order = new List<Material>();
            int verts = 0;
            foreach (var f in filters)
            {
                var r = f.GetComponent<MeshRenderer>();
                if (r == null || f.sharedMesh == null || r.sharedMaterial == null) return; // unexpected: leave it alone
                var m = r.sharedMaterial;
                if (!byMat.TryGetValue(m, out var list)) { list = new List<CombineInstance>(); byMat[m] = list; order.Add(m); }
                list.Add(new CombineInstance { mesh = f.sharedMesh, transform = toRoot * f.transform.localToWorldMatrix });
                verts += f.sharedMesh.vertexCount;
            }
            // One mesh per material, then those as submeshes of the item mesh.
            var parts = new CombineInstance[order.Count];
            for (int i = 0; i < order.Count; i++)
            {
                var sub = new Mesh();
                if (verts > 65000) sub.indexFormat = IndexFormat.UInt32;
                sub.CombineMeshes(byMat[order[i]].ToArray(), true, true);
                parts[i] = new CombineInstance { mesh = sub, transform = Matrix4x4.identity };
            }
            var merged = new Mesh { name = root.name + "_merged" };
            if (verts > 65000) merged.indexFormat = IndexFormat.UInt32;
            merged.CombineMeshes(parts, false, true);
            foreach (var p in parts) Object.Destroy(p.mesh);
            foreach (var f in filters) { f.gameObject.SetActive(false); Object.Destroy(f.gameObject); }
            var go = new GameObject("Merged");
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = merged;
            go.AddComponent<MeshRenderer>().sharedMaterials = order.ToArray();
        }

        public static GameObject BoxR(Transform p, Vector3 pos, Vector3 size, Material m, Vector3 euler) =>
            Part(p, PrimitiveType.Cube, pos, size, m, euler);

        // Cylinder by centre, diameter and height (Unity's cylinder is 2 units tall at scale 1).
        public static GameObject Cyl(Transform p, float x, float y, float z, float d, float h, Material m) =>
            Part(p, PrimitiveType.Cylinder, V(x, y, z), V(d, h * 0.5f, d), m);

        public static GameObject CylR(Transform p, Vector3 pos, float d, float h, Material m, Vector3 euler) =>
            Part(p, PrimitiveType.Cylinder, pos, V(d, h * 0.5f, d), m, euler);

        public static GameObject Sph(Transform p, float x, float y, float z, float sx, float sy, float sz, Material m) =>
            Part(p, PrimitiveType.Sphere, V(x, y, z), V(sx, sy, sz), m);

        // Cylinder running from a to b.
        public static GameObject Rod(Transform p, Vector3 a, Vector3 b, float d, Material m)
        {
            var dir = b - a;
            float len = dir.magnitude;
            var go = Part(p, PrimitiveType.Cylinder, (a + b) * 0.5f, V(d, len * 0.5f, d), m);
            if (len > 1e-5f) go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir / len);
            return go;
        }

        public static Transform Group(Transform p, Vector3 pos, Vector3 euler)
        {
            var go = new GameObject("grp");
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            return go.transform;
        }

        public static void Stool(Transform t, float x, float z, float seatTop, float d, Material seat, Material leg, float y0 = 0f, bool footrest = false)
        {
            float legH = seatTop - 0.06f;
            Cyl(t, x, y0 + seatTop - 0.03f, z, d, 0.06f, seat);
            Cyl(t, x, y0 + legH * 0.5f, z, 0.05f, legH, leg);
            Cyl(t, x, y0 + 0.015f, z, d * 0.85f, 0.03f, leg);
            if (footrest) Cyl(t, x, y0 + seatTop * 0.38f, z, d * 0.8f, 0.02f, leg);
        }

    }
}
