using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Newport
{
    /// <summary>Accumulates flat-shaded geometry and turns it into meshes.</summary>
    public class MeshBuf
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); uv.Add(ua); uv.Add(ub); uv.Add(uc);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 u) { Tri(a, b, c, u, u, u); }

        /// <summary>Quad a,b,c,d; front face is the side from which the corners run clockwise.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d); uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 u) { Quad(a, b, c, d, u, u, u, u); }

        /// <summary>Quad wound so that it faces the given direction.</summary>
        public void QuadFacing(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) >= 0) Quad(a, b, c, d, ua, ub, uc, ud);
            else Quad(d, c, b, a, ud, uc, ub, ua);
        }
        public void QuadFacing(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Vector2 u) { QuadFacing(a, b, c, d, facing, u, u, u, u); }
        public void TriFacing(Vector3 a, Vector3 b, Vector3 c, Vector3 facing, Vector2 u)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) >= 0) Tri(a, b, c, u); else Tri(c, b, a, u);
        }

        public void Box(Vector3 center, Vector3 size, Quaternion rot, Vector2 u)
        {
            Vector3 e = size * 0.5f;
            Vector3[] axes = { rot * Vector3.right, rot * Vector3.up, rot * Vector3.forward };
            float[] ext = { e.x, e.y, e.z };
            for (int k = 0; k < 3; k++)
            {
                Vector3 n = axes[k] * ext[k], p = axes[(k + 1) % 3] * ext[(k + 1) % 3], q = axes[(k + 2) % 3] * ext[(k + 2) % 3];
                QuadFacing(center + n - p - q, center + n + p - q, center + n + p + q, center + n - p + q, n, u);
                QuadFacing(center - n - p - q, center - n + p - q, center - n + p + q, center - n - p + q, -n, u);
            }
        }

        /// <summary>Upright prism with a regular n-gon cross-section, tapering from r0 to r1.</summary>
        public void Cone(Vector3 bottom, float height, float r0, float r1, int sides, Vector2 u, bool cap = true)
        {
            Vector3 top = bottom + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 outw = d0 + d1;
                if (r1 <= 0.001f) TriFacing(bottom + d0 * r0, bottom + d1 * r0, top, outw + Vector3.up * 0.3f, u);
                else QuadFacing(bottom + d0 * r0, bottom + d1 * r0, top + d1 * r1, top + d0 * r1, outw, u);
                if (cap && r1 > 0.001f) TriFacing(top, top + d0 * r1, top + d1 * r1, Vector3.up, u);
            }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        public GameObject Emit(string name, Material mat, Transform parent, bool collider, bool castShadows = true)
        {
            if (t.Count == 0) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            Mesh mesh = ToMesh(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }
    }

    /// <summary>Geometry buckets keyed by map tile so distant parts of town can be culled.</summary>
    public class Chunks
    {
        readonly Dictionary<Vector2Int, MeshBuf> map = new Dictionary<Vector2Int, MeshBuf>();
        readonly float size;
        public Chunks(float size) { this.size = size; }
        public MeshBuf At(float x, float z)
        {
            var k = new Vector2Int(Mathf.FloorToInt(x / size), Mathf.FloorToInt(z / size));
            MeshBuf b;
            if (!map.TryGetValue(k, out b)) { b = new MeshBuf(); map[k] = b; }
            return b;
        }
        public void Emit(string name, Material mat, Transform parent, bool collider, bool castShadows = true)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            foreach (var kv in map) kv.Value.Emit(name + " " + kv.Key.x + "," + kv.Key.y, mat, root, collider, castShadows);
        }
    }

    public static class Geo
    {
        public static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        /// <summary>Ear-clips a simple polygon; triangles come out clockwise seen from +y (x,z plane).</summary>
        public static List<int> Triangulate(List<Vector2> p)
        {
            int n = p.Count;
            float area = 0;
            for (int i = 0; i < n; i++) area += Cross(p[i], p[(i + 1) % n]);
            bool ccw = area > 0;
            var idx = new List<int>(n);
            for (int i = 0; i < n; i++) idx.Add(i);
            var tris = new List<int>();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 4000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    float cr = Cross(p[b] - p[a], p[c] - p[b]);
                    if (ccw ? cr <= 1e-7f : cr >= -1e-7f) continue;
                    bool blocked = false;
                    for (int k = 0; k < idx.Count && !blocked; k++)
                    {
                        int q = idx[k];
                        if (q != a && q != b && q != c && InTri(p[q], p[a], p[b], p[c])) blocked = true;
                    }
                    if (blocked) continue;
                    Add(tris, a, b, c, ccw);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) idx.RemoveAt(0);      // degenerate corner: drop it and carry on
            }
            if (idx.Count == 3) Add(tris, idx[0], idx[1], idx[2], ccw);
            return tris;
        }
        static void Add(List<int> t, int a, int b, int c, bool ccw) { t.Add(a); if (ccw) { t.Add(c); t.Add(b); } else { t.Add(b); t.Add(c); } }

        /// <summary>Smallest enclosing rectangle aligned to one of the polygon's edges.</summary>
        public static void Obb(List<Vector2> p, out Vector2 center, out Vector2 longAxis, out float halfLong, out float halfShort)
        {
            float best = float.MaxValue; center = Vector2.zero; longAxis = Vector2.right; halfLong = halfShort = 1;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 e = p[(i + 1) % p.Count] - p[i];
                if (e.sqrMagnitude < 0.01f) continue;
                Vector2 u = e.normalized, w = new Vector2(-u.y, u.x);
                float u0 = float.MaxValue, u1 = float.MinValue, w0 = float.MaxValue, w1 = float.MinValue;
                foreach (var q in p)
                {
                    float pu = Vector2.Dot(q, u), pw = Vector2.Dot(q, w);
                    u0 = Mathf.Min(u0, pu); u1 = Mathf.Max(u1, pu); w0 = Mathf.Min(w0, pw); w1 = Mathf.Max(w1, pw);
                }
                float area = (u1 - u0) * (w1 - w0);
                if (area >= best) continue;
                best = area;
                center = u * ((u0 + u1) * 0.5f) + w * ((w0 + w1) * 0.5f);
                if (u1 - u0 >= w1 - w0) { longAxis = u; halfLong = (u1 - u0) * 0.5f; halfShort = (w1 - w0) * 0.5f; }
                else { longAxis = w; halfLong = (w1 - w0) * 0.5f; halfShort = (u1 - u0) * 0.5f; }
            }
        }

        public static float Area(List<Vector2> p)
        {
            float a = 0;
            for (int i = 0; i < p.Count; i++) a += Cross(p[i], p[(i + 1) % p.Count]);
            return Mathf.Abs(a) * 0.5f;
        }
    }
}
