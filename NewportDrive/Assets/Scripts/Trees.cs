using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Newport
{
    /// <summary>
    /// Every tree the lidar found, drawn at its measured height and crown width.
    /// Far away a tree is three flat pictures (two crossed side views and a top view); within
    /// walking distance its cell is rebuilt as real geometry: a bark trunk and foliage cards.
    /// The pictures, cards and bark all come from one atlas painted by tools/map/make_trees.py.
    /// </summary>
    public class Trees : MonoBehaviour
    {
        enum Kind { Maple, Broadleaf, Birch, Pine, Spruce }
        struct Tree { public Vector3 pos; public float h, r; public Kind kind; public int seed; }

        // atlas layout, shared with make_trees.py
        const float A = 2048f, T = 384f, Card = 256f, BarkW = 128f;
        const float Cell = 128f, NearIn = 120f, NearOut = 150f;

        class Block { public List<int> ids = new List<int>(); public Vector3 centre; public GameObject far, near; }

        Tree[] trees;
        readonly Dictionary<Vector2Int, Block> blocks = new Dictionary<Vector2Int, Block>();
        Material mat;
        Transform cam;

        public static void Build(Transform parent)
        {
            Material m = Resources.Load<Material>("Materials/Tree");
            float[] a = World.Map.trees, b = World.Map.pines;
            if (m == null || a == null) return;
            var t = new GameObject("Trees").AddComponent<Trees>();
            t.transform.SetParent(parent, false);
            t.mat = m;
            var list = new List<Tree>((a.Length + b.Length) / 4);
            for (int pass = 0; pass < 2; pass++)
            {
                float[] src = pass == 0 ? a : b;
                for (int i = 0; i + 3 < src.Length; i += 4)
                {
                    int seed = (i * 7349 + pass * 977 + (int)(src[i] * 13f) * 31 + (int)(src[i + 1] * 17f)) & 0x7fffffff;
                    float h = Mathf.Clamp(src[i + 2], 3f, 42f), r = src[i + 3];
                    int roll = seed % 100;
                    Kind k = pass == 1 ? (h > 17f ? (roll < 70 ? Kind.Pine : Kind.Spruce) : (roll < 35 ? Kind.Pine : Kind.Spruce))
                                       : (roll < 45 ? Kind.Maple : roll < 80 ? Kind.Broadleaf : Kind.Birch);
                    // crowns measured in closed canopy run wide; keep each species to believable proportions
                    float lo, hi;
                    switch (k) { case Kind.Birch: lo = 0.16f; hi = 0.30f; break; case Kind.Pine: lo = 0.16f; hi = 0.30f; break; case Kind.Spruce: lo = 0.13f; hi = 0.24f; break; default: lo = 0.26f; hi = 0.52f; break; }
                    r = Mathf.Clamp(r, h * lo, h * hi);
                    list.Add(new Tree { pos = World.OnGround(src[i], src[i + 1], -0.15f), h = h, r = r, kind = k, seed = seed });
                }
            }
            t.trees = list.ToArray();
            for (int i = 0; i < t.trees.Length; i++)
            {
                Vector3 p = t.trees[i].pos;
                var key = new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
                Block bl;
                if (!t.blocks.TryGetValue(key, out bl)) { bl = new Block { centre = new Vector3((key.x + 0.5f) * Cell, 0, (key.y + 0.5f) * Cell) }; t.blocks[key] = bl; }
                bl.ids.Add(i);
            }
            foreach (var kv in t.blocks) { kv.Value.centre.y = World.Height(kv.Value.centre.x, kv.Value.centre.z); kv.Value.far = t.Emit(kv.Value, false); }
        }

        void Update()
        {
            if (cam == null) { Camera c = Camera.main; if (c == null) return; cam = c.transform; }
            Vector3 cp = cam.position;
            Block toBuild = null; float best = NearIn * NearIn;
            foreach (var kv in blocks)
            {
                Block b = kv.Value;
                float d = (b.centre - cp).sqrMagnitude;
                if (b.near != null)
                {
                    if (d > NearOut * NearOut) { Destroy(b.near.GetComponent<MeshFilter>().sharedMesh); Destroy(b.near); b.near = null; b.far.SetActive(true); }
                }
                else if (d < best) { best = d; toBuild = b; }
            }
            // at most one cell per frame, nearest first, so walking into a wood never stalls
            if (toBuild != null) { toBuild.near = Emit(toBuild, true); toBuild.far.SetActive(false); }
        }

        // ------------------------------------------------------------------ mesh building
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> tri = new List<int>();

        GameObject Emit(Block b, bool detailed)
        {
            v.Clear(); n.Clear(); uv.Clear(); tri.Clear();
            foreach (int id in b.ids) { if (detailed) Detailed(trees[id]); else Flat(trees[id]); }
            var mesh = new Mesh { name = detailed ? "Trees near" : "Trees far" };
            if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
            var go = new GameObject(mesh.name) { layer = 2 };
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = detailed ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        static Rect Tile(Kind k, float x, float w, float h) { return new Rect(x / A, 1f - ((int)k * T + h) / A, w / A, h / A); }

        /// <summary>A quad seen from both sides with one shading normal, so the back is not lit as if upside down.</summary>
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect r, Vector3 normal, bool flip = false, bool twoSided = true)
        {
            float u0 = flip ? r.xMax : r.xMin, u1 = flip ? r.xMin : r.xMax;
            for (int side = 0; side < (twoSided ? 2 : 1); side++)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
                uv.Add(new Vector2(u0, r.yMin)); uv.Add(new Vector2(u1, r.yMin)); uv.Add(new Vector2(u1, r.yMax)); uv.Add(new Vector2(u0, r.yMax));
                if (side == 0) { tri.Add(i); tri.Add(i + 2); tri.Add(i + 1); tri.Add(i); tri.Add(i + 3); tri.Add(i + 2); }
                else { tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i); tri.Add(i + 2); tri.Add(i + 3); }
            }
        }

        void Flat(Tree t)
        {
            float w = t.r * 1.1f;
            float yaw = (t.seed % 360) * Mathf.Deg2Rad;
            Vector3 up = Vector3.up * t.h, lit = new Vector3(0.15f, 1f, 0.1f).normalized;
            for (int k = 0; k < 2; k++)
            {
                float a = yaw + k * Mathf.PI * 0.5f;
                Vector3 side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * w;
                Quad(t.pos - side, t.pos + side, t.pos + side + up, t.pos - side + up, Tile(t.kind, k * T, T, T), lit, (t.seed >> 3 + k) % 2 == 0);
            }
            // seen from above: a top view at the height where the crown is widest
            bool conifer = t.kind == Kind.Pine || t.kind == Kind.Spruce;
            Vector3 c = t.pos + Vector3.up * t.h * (conifer ? 0.45f : 0.72f);
            Vector3 x = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw)) * w, z = new Vector3(-Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * w;
            Quad(c - x - z, c - x + z, c + x + z, c + x - z, Tile(t.kind, 2 * T, T, T), Vector3.up, false, false);
        }

        void Detailed(Tree t)
        {
            var rnd = new System.Random(t.seed);
            System.Func<float, float, float> R = (lo, hi) => lo + (float)rnd.NextDouble() * (hi - lo);
            Rect card = Tile(t.kind, 3 * T, Card, Card), bark = Tile(t.kind, 3 * T + Card, BarkW, T);
            bool conifer = t.kind == Kind.Pine || t.kind == Kind.Spruce;
            float trunkR = (t.kind == Kind.Birch ? 0.012f : 0.017f) * t.h + 0.05f;
            float crownY, crownRy;
            switch (t.kind) { case Kind.Maple: crownY = 0.62f; crownRy = 0.38f; break; case Kind.Broadleaf: crownY = 0.60f; crownRy = 0.36f; break; default: crownY = 0.62f; crownRy = 0.36f; break; }
            Trunk(t.pos, conifer ? t.h * 0.97f : t.h * (crownY + 0.12f), trunkR, bark);
            if (!conifer)
            {
                Vector3 centre = t.pos + Vector3.up * t.h * crownY;
                float ry = t.h * crownRy;
                int cards = Mathf.Clamp(Mathf.RoundToInt(18 + t.r * 7f), 22, 64);
                float size = Mathf.Max(1.3f, t.r * 0.95f);
                for (int i = 0; i < cards; i++)
                {
                    float u = R(0, Mathf.PI * 2f), cv = R(-1f, 1f), sv = Mathf.Sqrt(1 - cv * cv), rad = R(0.45f, 0.92f);
                    Vector3 dir = new Vector3(sv * Mathf.Cos(u), cv, sv * Mathf.Sin(u));
                    Vector3 p = centre + new Vector3(dir.x * t.r, dir.y * ry, dir.z * t.r) * rad;
                    // each card faces roughly outwards, turned and tipped at random so no two line up
                    Quaternion q = Quaternion.LookRotation((dir + new Vector3(R(-0.6f, 0.6f), R(-0.4f, 0.4f), R(-0.6f, 0.6f))).normalized) * Quaternion.Euler(0, 0, R(-50f, 50f));
                    Vector3 rx = q * Vector3.right * size * 0.5f, uy = q * Vector3.up * size * 0.5f;
                    Vector3 shade = (dir * 0.75f + Vector3.up * 0.45f).normalized;           // light the crown as one rounded mass
                    Quad(p - rx - uy, p + rx - uy, p + rx + uy, p - rx + uy, card, shade, rnd.Next(2) == 0);
                }
            }
            else
            {
                bool pine = t.kind == Kind.Pine;
                float y0 = pine ? 0.36f : 0.10f, y1 = pine ? 0.96f : 0.97f;
                int tiers = Mathf.Clamp(Mathf.RoundToInt(t.h / (pine ? 2.0f : 1.4f)), pine ? 5 : 7, pine ? 11 : 16);
                for (int ti = 0; ti < tiers; ti++)
                {
                    float f = ti / (float)(tiers - 1), y = t.h * Mathf.Lerp(y0, y1, f);
                    float reach = t.r * (pine ? (1f - 0.72f * f) * R(0.75f, 1f) : Mathf.Pow(1f - f, 0.85f) + 0.04f);
                    int n2 = pine ? 5 : 6;
                    float a0 = R(0, Mathf.PI * 2f);
                    for (int k = 0; k < n2; k++)
                    {
                        float a = a0 + (k + R(-0.25f, 0.25f)) * Mathf.PI * 2f / n2;
                        Vector3 outw = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), sidew = new Vector3(-outw.z, 0, outw.x);
                        // a branch: from the trunk outwards, drooping on spruce and lifting slightly on pine
                        Vector3 tip = outw * reach + Vector3.up * reach * (pine ? R(0.02f, 0.2f) : -R(0.25f, 0.45f));
                        Vector3 root = t.pos + Vector3.up * y, half = sidew * reach * (pine ? 0.42f : 0.36f);
                        Vector3 shade = (outw * 0.6f + Vector3.up * 0.7f).normalized;
                        Quad(root - half, root + tip - half, root + tip + half, root + half, card, shade, false);
                    }
                }
            }
        }

        void Trunk(Vector3 basePos, float height, float radius, Rect bark)
        {
            const int Sides = 6;
            int i0 = v.Count;
            for (int ring = 0; ring < 2; ring++)
                for (int s = 0; s <= Sides; s++)
                {
                    float a = s / (float)Sides * Mathf.PI * 2f, rr = ring == 0 ? radius * 1.25f : radius * 0.35f;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    v.Add(basePos + d * rr + Vector3.up * (ring * height)); n.Add(d);
                    uv.Add(new Vector2(bark.xMin + bark.width * (0.08f + 0.84f * Mathf.Abs(1f - 2f * s / Sides)), ring == 0 ? bark.yMin + 0.004f : bark.yMax - 0.004f));
                }
            for (int s = 0; s < Sides; s++)
            {
                int a = i0 + s, b = i0 + s + 1, c = i0 + Sides + 1 + s, d = c + 1;
                tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(b); tri.Add(c); tri.Add(d);
            }
        }
    }
}
