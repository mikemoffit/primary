using System.Collections.Generic;
using UnityEngine;

namespace Newport
{
    /// <summary>Turns the map file into scene geometry: terrain, lake, streets, buildings, trees and props.</summary>
    public static class WorldBuilder
    {
        public static Material Lit, GroundMat, AtlasMat, RoadMat, WaterMat;
        /// <summary>Per-tile ground materials: [0] aerial photo, [1] drawn map style.</summary>
        static Material[][] tileMats;
        static readonly List<KeyValuePair<MeshRenderer, int>> ground = new List<KeyValuePair<MeshRenderer, int>>();
        static int groundStyle;
        public static bool HasAerial { get { return World.Aerial != null; } }
        public static Texture2D RoadTex;
        static Transform root;

        public static void Materials()
        {
            Lit = Resources.Load<Material>("Materials/Lit");
            if (Lit == null) Lit = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            Material water = Resources.Load<Material>("Materials/Water");
            Atlas.Build();
            RoadTex = MakeRoadTexture();
            GroundMat = Make("Ground", World.Ground, 0f);
            AtlasMat = Make("Atlas", Atlas.Tex, 0.12f);
            RoadMat = Make("Road", RoadTex, 0.18f);
            WaterMat = water != null ? water : Make("Water", null, 0.93f);
            if (water == null) WaterMat.SetColor("_BaseColor", new Color(0.12f, 0.27f, 0.36f));
            int T = World.Tiles;
            tileMats = new[] { new Material[T * T], new Material[T * T] };
            for (int i = 0; i < T * T; i++)
            {
                Material drawn = Make("Ground map " + i, World.Ground, 0f);
                drawn.SetTextureScale("_BaseMap", new Vector2(1f / T, 1f / T));
                drawn.SetTextureOffset("_BaseMap", new Vector2((float)(i % T) / T, (float)(i / T) / T));
                tileMats[1][i] = drawn;
                tileMats[0][i] = HasAerial ? Make("Ground aerial " + i, World.Aerial[i], 0f) : drawn;
            }
        }

        /// <summary>Switches the ground between the aerial photo and the drawn map.</summary>
        public static void ToggleGround()
        {
            if (!HasAerial) return;
            groundStyle = 1 - groundStyle;
            foreach (var kv in ground) kv.Key.sharedMaterial = tileMats[groundStyle][kv.Value];
        }

        static Material Make(string name, Texture tex, float smooth)
        {
            var m = new Material(Lit) { name = name };
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        // Four vertical strips: marked asphalt, plain asphalt, gravel, railway ties.
        static Texture2D MakeRoadTexture()
        {
            const int K = 2, W = 512 * K, H = 256 * K, SW = 128 * K;
            // surface grain cut from real pavement-survey scans of Newport's roads (tools/map/make_asphalt.py)
            TextAsset grainAsset = Resources.Load<TextAsset>("Map/asphalt");
            byte[] grain = grainAsset != null && grainAsset.bytes.Length == 65536 ? grainAsset.bytes : null;
            var p = new Color32[W * H];
            var rnd = new System.Random(5);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int s = x / SW, lx = (x % SW) / K;
                    float n = (float)rnd.NextDouble();
                    Color c;
                    if (s <= 1)
                    {
                        float g = grain != null ? 0.26f * (0.62f + 0.76f * grain[(y & 255) * 256 + (x & 255)] / 255f) : 0.25f + n * 0.05f;
                        c = new Color(g, g, g + 0.01f);
                        if (s == 0)
                        {
                            if ((lx >= 60 && lx < 62) || (lx >= 66 && lx < 68)) c = new Color(0.85f, 0.68f, 0.14f);
                            if ((lx >= 5 && lx < 8) || (lx >= 120 && lx < 123)) c = new Color(0.86f, 0.86f, 0.84f);
                        }
                    }
                    else if (s == 2) { float g = 0.46f + n * 0.12f; c = new Color(g, g * 0.9f, g * 0.74f); }
                    else
                    {
                        float g = 0.4f + n * 0.08f; c = new Color(g, g * 0.95f, g * 0.88f);
                        if (y / K % 32 < 12 && lx > 18 && lx < 110) c = new Color(0.3f, 0.22f, 0.16f);
                        if ((lx >= 36 && lx < 41) || (lx >= 87 && lx < 92)) c = new Color(0.52f, 0.5f, 0.5f);
                    }
                    p[y * W + x] = c;
                }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = "Road", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8, filterMode = FilterMode.Trilinear };
            t.SetPixels32(p); t.Apply(true, true);
            return t;
        }

        public static void Begin() { root = new GameObject("Newport").transform; }

        // ------------------------------------------------------------------ terrain + water
        public static void Terrain()
        {
            MapMeta M = World.M;
            const int CH = 48;
            var parent = new GameObject("Terrain").transform; parent.SetParent(root, false);
            int T = World.Tiles;
            for (int tile = 0; tile < T * T; tile++)
            {
                int tx = tile % T, tzi = tile / T;
                int x0 = (M.gw - 1) * tx / T, x1 = (M.gw - 1) * (tx + 1) / T, z0 = (M.gh - 1) * tzi / T, z1 = (M.gh - 1) * (tzi + 1) / T;
                for (int cz = z0; cz < z1; cz += CH)
                    for (int cx = x0; cx < x1; cx += CH)
                    {
                        int nx = Mathf.Min(CH, x1 - cx), nz = Mathf.Min(CH, z1 - cz);
                        var v = new Vector3[(nx + 1) * (nz + 1)]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length];
                        var t = new int[nx * nz * 6];
                        for (int j = 0; j <= nz; j++)
                            for (int i = 0; i <= nx; i++)
                            {
                                int k = j * (nx + 1) + i;
                                float x = M.xmin + (cx + i) * M.cell, z = M.zmin + (cz + j) * M.cell;
                                v[k] = new Vector3(x, World.Cell(cx + i, cz + j), z);
                                n[k] = World.Normal(x, z);
                                uv[k] = World.TileUV(x, z, tile);
                            }
                        int q = 0;
                        for (int j = 0; j < nz; j++)
                            for (int i = 0; i < nx; i++)
                            {
                                int a = j * (nx + 1) + i, b = a + nx + 1;
                                t[q++] = a; t[q++] = b; t[q++] = a + 1; t[q++] = a + 1; t[q++] = b; t[q++] = b + 1;
                            }
                        var mesh = new Mesh { name = "Terrain" };
                        mesh.vertices = v; mesh.normals = n; mesh.uv = uv; mesh.triangles = t; mesh.RecalculateBounds();
                        var go = new GameObject("Terrain " + cx + "," + cz); go.transform.SetParent(parent, false); go.isStatic = true;
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = tileMats[groundStyle][tile];
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        go.AddComponent<MeshCollider>().sharedMesh = mesh;
                        ground.Add(new KeyValuePair<MeshRenderer, int>(r, tile));
                    }
            }

            // land carries on past the map edge so the horizon is not a cliff
            var apron = new MeshBuf[T * T];
            for (int i = 0; i < apron.Length; i++) apron[i] = new MeshBuf();
            const float far = 2500f, step = 24f;
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float len = alongX ? M.xmax - M.xmin : M.zmax - M.zmin;
                Vector3 outw = side == 0 ? Vector3.back : side == 1 ? Vector3.forward : side == 2 ? Vector3.left : Vector3.right;
                for (float d = 0; d < len; d += step)
                {
                    float d1 = Mathf.Min(d + step, len);
                    Vector3 a = Edge(side, d), b = Edge(side, d1);
                    Vector3 ao = a + outw * far, bo = b + outw * far;
                    ao.y = Mathf.Max(a.y, 0.4f) * 0.6f + (a.y < 0 ? a.y : 0); bo.y = Mathf.Max(b.y, 0.4f) * 0.6f + (b.y < 0 ? b.y : 0);
                    if (a.y < 0) ao.y = a.y; if (b.y < 0) bo.y = b.y;
                    Vector3 mid = (a + b) * 0.5f - outw * 1f;
                    int tile = World.TileOf(mid.x, mid.z);
                    Vector2 ua = World.TileUV(a.x, a.z, tile), ub = World.TileUV(b.x, b.z, tile);
                    apron[tile].QuadFacing(a, b, bo, ao, Vector3.up, ua, ub, ub, ua);
                }
            }
            for (int i = 0; i < apron.Length; i++)
            {
                GameObject h = apron[i].Emit("Horizon " + i, tileMats[groundStyle][i], parent, false, false);
                if (h != null) ground.Add(new KeyValuePair<MeshRenderer, int>(h.GetComponent<MeshRenderer>(), i));
            }

            var w = new MeshBuf();
            const float R = 9000f;
            w.Quad(new Vector3(-R, 0, -R), new Vector3(-R, 0, R), new Vector3(R, 0, R), new Vector3(R, 0, -R), Vector2.zero);
            w.Emit("Lake Memphremagog", WaterMat, root, false, false);

            // invisible walls at the edge of the mapped area
            for (int side = 0; side < 4; side++)
            {
                var wall = new GameObject("Edge").AddComponent<BoxCollider>(); wall.transform.SetParent(parent, false);
                float cxm = (M.xmin + M.xmax) / 2, czm = (M.zmin + M.zmax) / 2;
                if (side < 2) { wall.center = new Vector3(cxm, 100, side == 0 ? M.zmin - 1 : M.zmax + 1); wall.size = new Vector3(M.xmax - M.xmin + 20, 600, 6); }
                else { wall.center = new Vector3(side == 2 ? M.xmin - 1 : M.xmax + 1, 100, czm); wall.size = new Vector3(6, 600, M.zmax - M.zmin + 20); }
            }
        }

        static Vector3 Edge(int side, float d)
        {
            MapMeta M = World.M;
            float x = side == 2 ? M.xmin : side == 3 ? M.xmax : M.xmin + d;
            float z = side == 0 ? M.zmin : side == 1 ? M.zmax : M.zmin + d;
            return World.OnGround(x, z);
        }

        // ------------------------------------------------------------------ streets
        static float Lift(string cls)
        {
            switch (cls) { case "primary": case "secondary": case "tertiary": return 0.10f; case "residential": case "unclassified": return 0.08f; default: return 0.06f; }
        }

        public static void Roads()
        {
            MapFile map = World.Map;
            var flat = new Chunks(600); var decks = new MeshBuf();
            Vector2 conc = Atlas.Solid(Atlas.Flat.Concrete);
            var deckProps = new MeshBuf();
            foreach (RoadData r in map.roads)
            {
                int n = r.pts.Length / 2;
                if (n < 2) continue;
                NodeData na = map.nodes[r.a], nb = map.nodes[r.b];
                bool raised = r.bridge || na.y > World.NoY || nb.y > World.NoY;
                bool marked = r.cls == "primary" || r.cls == "secondary" || r.cls == "tertiary";
                float u0 = !r.paved ? 0.5f : marked ? 0f : 0.25f, u1 = u0 + 0.25f, um = (u0 + u1) * 0.5f;
                float hw = r.width * 0.5f, lift = Lift(r.cls);
                var c = new Vector3[n]; var dist = new float[n];
                for (int i = 0; i < n; i++)
                {
                    c[i] = new Vector3(r.pts[2 * i], 0, r.pts[2 * i + 1]);
                    if (i > 0) dist[i] = dist[i - 1] + Vector3.Distance(c[i], c[i - 1]);
                }
                float total = dist[n - 1];
                MeshBuf buf = raised ? decks : flat.At(c[n / 2].x, c[n / 2].z);
                Vector3 pl = Vector3.zero, pm = Vector3.zero, pr = Vector3.zero;
                for (int i = 0; i < n; i++)
                {
                    Vector3 dir = (c[Mathf.Min(i + 1, n - 1)] - c[Mathf.Max(i - 1, 0)]).normalized;
                    Vector3 side = new Vector3(-dir.z, 0, dir.x);
                    Vector3 l = c[i] + side * hw, m = c[i], rr = c[i] - side * hw;
                    float gl = World.Height(l.x, l.z), gm = World.Height(m.x, m.z), gr = World.Height(rr.x, rr.z);
                    bool elevated = false;
                    if (raised)
                    {
                        float y;
                        if (r.bridge) y = r.ys[i];
                        else
                        {
                            // ordinary street meeting a bridge end: ramp from the deck height back down to the ground
                            float ya = na.y > World.NoY ? na.y - dist[i] * 0.06f : World.NoY, yb = nb.y > World.NoY ? nb.y - (total - dist[i]) * 0.06f : World.NoY;
                            y = Mathf.Max(Mathf.Max(ya, yb), Mathf.Max(gm, Mathf.Max(gl, gr)) + lift);
                        }
                        elevated = y - Mathf.Min(gl, gr) > 0.9f;
                        l.y = m.y = rr.y = y;
                    }
                    else { l.y = gl + lift; m.y = gm + lift; rr.y = gr + lift; }
                    if (i > 0)
                    {
                        float v0 = dist[i - 1] / 8f, v1 = dist[i] / 8f;
                        buf.QuadFacing(pm, m, l, pl, Vector3.up, new Vector2(um, v0), new Vector2(um, v1), new Vector2(u0, v1), new Vector2(u0, v0));
                        buf.QuadFacing(pr, rr, m, pm, Vector3.up, new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(um, v1), new Vector2(um, v0));
                        if (raised)
                        {
                            Vector3 down = Vector3.down * 0.7f, up = Vector3.up * 0.85f;
                            Vector2 g = new Vector2(0.375f, 0.5f);
                            buf.QuadFacing(pl, l, l + down, pl + down, side, g); buf.QuadFacing(pr, rr, rr + down, pr + down, -side, g);
                            buf.QuadFacing(pl + down, l + down, rr + down, pr + down, Vector3.down, g);
                            if (elevated)
                            {
                                Vector3 inw = side * 0.25f;
                                Wall(deckProps, pl, l, up, -inw, conc); Wall(deckProps, pr, rr, up, inw, conc);
                                if (i % 6 == 0 && gm < m.y - 2f)
                                {
                                    float hgt = m.y - 0.7f - gm + 1.5f;
                                    deckProps.Box(new Vector3(m.x, gm - 1.5f + hgt * 0.5f, m.z), new Vector3(r.width * 0.7f, hgt, 1.2f), Quaternion.LookRotation(dir), conc);
                                }
                            }
                        }
                    }
                    pl = l; pm = m; pr = rr;
                }
            }
            // junction pads close the wedges where street ends meet
            foreach (NodeData nd in map.nodes)
            {
                bool raised = nd.y > World.NoY;
                MeshBuf buf = raised ? decks : flat.At(nd.x, nd.z);
                Vector2 uvc = new Vector2(0.375f, 0.5f);
                Vector3 ctr = new Vector3(nd.x, raised ? nd.y - 0.01f : World.Height(nd.x, nd.z) + 0.05f, nd.z);
                const int K = 10;
                for (int i = 0; i < K; i++)
                {
                    Vector3 a = Rim(nd, i, K, raised, ctr.y), b = Rim(nd, i + 1, K, raised, ctr.y);
                    buf.TriFacing(ctr, a, b, Vector3.up, uvc);
                }
            }
            flat.Emit("Streets", RoadMat, root, false, false);
            decks.Emit("Bridges", RoadMat, root, true);
            deckProps.Emit("Bridge structure", AtlasMat, root, true);
        }

        static Vector3 Rim(NodeData nd, int i, int k, bool raised, float y)
        {
            float a = i * Mathf.PI * 2 / k, x = nd.x + Mathf.Cos(a) * nd.r, z = nd.z + Mathf.Sin(a) * nd.r;
            return new Vector3(x, raised ? y : World.Height(x, z) + 0.05f, z);
        }

        static void Wall(MeshBuf b, Vector3 p0, Vector3 p1, Vector3 up, Vector3 thick, Vector2 uv)
        {
            Vector3 outw = -thick.normalized;
            b.QuadFacing(p0, p1, p1 + up, p0 + up, outw, uv);
            b.QuadFacing(p0 + thick, p1 + thick, p1 + thick + up, p0 + thick + up, -outw, uv);
            b.QuadFacing(p0 + up, p1 + up, p1 + thick + up, p0 + thick + up, Vector3.up, uv);
        }

        public static void Rails()
        {
            var buf = new MeshBuf();
            foreach (RailData r in World.Map.rails)
            {
                int n = r.pts.Length / 2; float d = 0;
                Vector3 pl = Vector3.zero, pr = Vector3.zero;
                for (int i = 0; i < n; i++)
                {
                    Vector3 c = new Vector3(r.pts[2 * i], r.ys[i] + 0.12f, r.pts[2 * i + 1]);
                    int i0 = Mathf.Max(i - 1, 0), i1 = Mathf.Min(i + 1, n - 1);
                    Vector3 dir = new Vector3(r.pts[2 * i1] - r.pts[2 * i0], 0, r.pts[2 * i1 + 1] - r.pts[2 * i0 + 1]).normalized;
                    Vector3 side = new Vector3(-dir.z, 0, dir.x) * 1.7f;
                    Vector3 l = c + side, rr = c - side;
                    if (i > 0)
                    {
                        float step = Vector3.Distance(l, pl), v0 = d / 4f, v1 = (d + step) / 4f; d += step;
                        buf.QuadFacing(pr, rr, l, pl, Vector3.up, new Vector2(1f, v0), new Vector2(1f, v1), new Vector2(0.75f, v1), new Vector2(0.75f, v0));
                        Vector3 dn = Vector3.down * 1.2f; Vector2 g = new Vector2(0.625f, 0.5f);
                        buf.QuadFacing(pl, l, l + dn + side * 0.4f, pl + dn + side * 0.4f, side, g);
                        buf.QuadFacing(pr, rr, rr + dn - side * 0.4f, pr + dn - side * 0.4f, -side, g);
                    }
                    pl = l; pr = rr;
                }
            }
            buf.Emit("Railway", RoadMat, root, true, false);
        }

        // ------------------------------------------------------------------ buildings
        public static void Buildings()
        {
            var chunks = new Chunks(300);
            int TT = World.Tiles * World.Tiles;
            var roofs = new Chunks[TT];
            for (int i = 0; i < TT; i++) roofs[i] = new Chunks(300);
            var photos = new Dictionary<string, Texture2D>();
            foreach (Texture2D tx in Resources.LoadAll<Texture2D>("Facades")) photos[tx.name] = tx;
            var photoRoot = new GameObject("Facade photos").transform; photoRoot.SetParent(root, false);
            BuildingData[] list = World.Map.buildings;
            var ring = new List<Vector2>();
            for (int bi = 0; bi < list.Length; bi++)
            {
                BuildingData b = list[bi];
                ring.Clear();
                for (int i = 0; i < b.pts.Length; i += 2) ring.Add(new Vector2(b.pts[i], b.pts[i + 1]));
                if (ring.Count < 3) continue;
                float gmin = float.MaxValue, gmax = float.MinValue;
                foreach (var p in ring) { float g = World.Height(p.x, p.y); gmin = Mathf.Min(gmin, g); gmax = Mathf.Max(gmax, g); }
                float floor = Mathf.Lerp(gmin, gmax, 0.6f) + 0.15f, top = floor + b.h;
                int hash = (bi * 7919 + ring.Count * 31) & 0x7fffffff;
                bool house = b.kind == "" || b.kind == "residential" || b.kind == "religious";
                bool plain = b.kind == "industrial" || b.kind == "outbuilding" || b.kind == "service" || b.kind == "agricultural";
                bool shop = b.kind == "commercial";
                int style = house ? hash % Atlas.HouseStyles : hash % Atlas.BrickStyles;
                if (b.kind == "religious") style = 0;
                int wallRow = house ? 0 : 2, plainRow = house ? 1 : 3, plainCol = plain ? 4 + hash % 4 : style;
                MeshBuf buf = chunks.At(ring[0].x, ring[0].y);
                Vector2 bl, br, tr, tl, pbl, pbr, ptr, ptl;
                Atlas.Tile(plainCol, plainRow, out pbl, out pbr, out ptr, out ptl);
                int floors = Mathf.Max(1, Mathf.RoundToInt(b.h / 3.1f));
                float fh = b.h / floors;
                for (int i = 0; i < ring.Count; i++)
                {
                    Vector2 p0 = ring[i], p1 = ring[(i + 1) % ring.Count];
                    float len = Vector2.Distance(p0, p1);
                    if (len < 0.05f) continue;
                    Vector3 a = new Vector3(p0.x, 0, p0.y), d = new Vector3(p1.x - p0.x, 0, p1.y - p0.y);
                    Texture2D photo;
                    if (photos.TryGetValue(b.id + "_" + i, out photo))
                    {
                        // a supplied photo covers this wall, just proud of the generated one
                        Vector3 o = new Vector3(-d.z, 0, d.x).normalized * 0.04f;
                        var pb = new MeshBuf();
                        pb.Quad(a + o + Vector3.up * floor, a + d + o + Vector3.up * floor, a + d + o + Vector3.up * top, a + o + Vector3.up * top,
                                new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1));
                        pb.Emit("Photo " + photo.name, Make("Photo " + photo.name, photo, 0.05f), photoRoot, false, false);
                    }
                    // foundation down into the slope
                    buf.Quad(a + Vector3.up * (gmin - 1.5f), a + d + Vector3.up * (gmin - 1.5f), a + d + Vector3.up * floor, a + Vector3.up * floor, pbl, pbr, ptr, ptl);
                    int bays = plain || len < 2.2f ? 1 : Mathf.Clamp(Mathf.RoundToInt(len / 3.4f), 1, 36);
                    int rows = plain ? 1 : floors;
                    for (int f = 0; f < rows; f++)
                    {
                        float y0 = floor + (plain ? 0 : f * fh), y1 = plain ? top : y0 + fh;
                        if (plain || len < 2.2f) { bl = pbl; br = pbr; tr = ptr; tl = ptl; }
                        else if (shop && f == 0) Atlas.Tile(4 + hash % 4, 2, out bl, out br, out tr, out tl);
                        else Atlas.Tile(style, wallRow, out bl, out br, out tr, out tl);
                        for (int k = 0; k < bays; k++)
                        {
                            Vector3 q0 = a + d * ((float)k / bays), q1 = a + d * ((k + 1f) / bays);
                            buf.Quad(q0 + Vector3.up * y0, q1 + Vector3.up * y0, q1 + Vector3.up * y1, q0 + Vector3.up * y1, bl, br, tr, tl);
                        }
                    }
                }
                Vector2 c, ax; float hl, hs;
                Geo.Obb(ring, out c, out ax, out hl, out hs);
                bool gable = b.roof == 1 && Geo.Area(ring) > 0.6f * 4 * hl * hs && hs > 1.2f;
                Vector2 roofUV = Atlas.RoofUV(gable ? hash / 7 % 4 + (hash % 3 == 0 ? 4 : 0) : 4 + hash % 2);
                if (b.kind == "religious") roofUV = Atlas.RoofUV(6);
                if (gable)
                {
                    const float o = 0.35f;
                    float rise = b.rise > 0.3f ? b.rise : hs * 0.72f;
                    Vector3 u = new Vector3(ax.x, 0, ax.y), w = new Vector3(-ax.y, 0, ax.x), ctr = new Vector3(c.x, top, c.y);
                    Vector3 e0 = ctr - u * (hl + o), e1 = ctr + u * (hl + o);
                    Vector3 r0 = e0 + Vector3.up * rise, r1 = e1 + Vector3.up * rise;
                    Vector3 wo = w * (hs + o), drop = Vector3.down * (o * 0.72f);
                    if (HasAerial)
                    {
                        int tile = World.TileOf(c.x, c.y);
                        MeshBuf rb = roofs[tile].At(c.x, c.y);
                        Vector3 la = e0 + wo + drop, lb = e1 + wo + drop, ra = e0 - wo + drop, rbb = e1 - wo + drop;
                        rb.QuadFacing(la, lb, r1, r0, w + Vector3.up, World.TileUV(la.x, la.z, tile), World.TileUV(lb.x, lb.z, tile), World.TileUV(r1.x, r1.z, tile), World.TileUV(r0.x, r0.z, tile));
                        rb.QuadFacing(ra, rbb, r1, r0, -w + Vector3.up, World.TileUV(ra.x, ra.z, tile), World.TileUV(rbb.x, rbb.z, tile), World.TileUV(r1.x, r1.z, tile), World.TileUV(r0.x, r0.z, tile));
                    }
                    else
                    {
                        buf.QuadFacing(e0 + wo + drop, e1 + wo + drop, r1, r0, w + Vector3.up, roofUV);
                        buf.QuadFacing(e0 - wo + drop, e1 - wo + drop, r1, r0, -w + Vector3.up, roofUV);
                    }
                    Vector2 wallUV = (pbl + ptr) * 0.5f;
                    Vector3 g0 = ctr - u * hl, g1 = ctr + u * hl;
                    buf.TriFacing(g0 + w * hs, g0 - w * hs, g0 + Vector3.up * rise, -u, wallUV);
                    buf.TriFacing(g1 + w * hs, g1 - w * hs, g1 + Vector3.up * rise, u, wallUV);
                    if (b.kind == "religious")
                    {
                        Vector3 sp = new Vector3(c.x, top, c.y) - u * (hl - 2.2f);
                        buf.Box(sp + Vector3.up * (rise + 2f), new Vector3(3f, 6f + rise, 3f), Quaternion.LookRotation(u), wallUV);
                        buf.Cone(sp + Vector3.up * (rise * 1.5f + 5f), 7f, 2.1f, 0f, 4, roofUV);
                    }
                }
                else
                {
                    List<int> tris = Geo.Triangulate(ring);
                    for (int i = 0; i < tris.Count; i += 3)
                    {
                        Vector2 p0 = ring[tris[i]], p1 = ring[tris[i + 1]], p2 = ring[tris[i + 2]];
                        if (HasAerial)
                        {
                            int tile = World.TileOf(c.x, c.y);
                            roofs[tile].At(c.x, c.y).Tri(new Vector3(p0.x, top, p0.y), new Vector3(p1.x, top, p1.y), new Vector3(p2.x, top, p2.y),
                                World.TileUV(p0.x, p0.y, tile), World.TileUV(p1.x, p1.y, tile), World.TileUV(p2.x, p2.y, tile));
                        }
                        else buf.Tri(new Vector3(p0.x, top, p0.y), new Vector3(p1.x, top, p1.y), new Vector3(p2.x, top, p2.y), roofUV);
                    }
                }
            }
            chunks.Emit("Buildings", AtlasMat, root, true);
            if (HasAerial) for (int i = 0; i < TT; i++) roofs[i].Emit("Roofs " + i, tileMats[0][i], root, true);
        }

        // ------------------------------------------------------------------ trees + props
        public static void Trees()
        {
            if (Resources.Load<Material>("Materials/Tree") != null) return;      // Trees.cs draws them from the tree atlas
            // fallback when the atlas material has not been built: plain cones
            var chunks = new Chunks(260);
            Vector2 trunk = Atlas.Solid(Atlas.Flat.Trunk);
            float[] t = World.Map.trees, p = World.Map.pines;
            for (int i = 0; i + 3 < t.Length; i += 4)
            {
                float x = t[i], z = t[i + 1], s = t[i + 2] / 8.4f;
                Vector3 b = World.OnGround(x, z, -0.2f);
                MeshBuf buf = chunks.At(x, z);
                Vector2 leaf = Atlas.Solid(Atlas.Flat.Leaf1 + (i / 4) % 4);
                buf.Cone(b, 3.2f * s, 0.28f * s, 0.2f * s, 4, trunk, false);
                Vector3 cb = b + Vector3.up * 2.4f * s;
                buf.Cone(cb, 2.6f * s, 1.5f * s, 3.0f * s, 6, leaf, false);
                buf.Cone(cb + Vector3.up * 2.6f * s, 3.4f * s, 3.0f * s, 0f, 6, leaf);
            }
            for (int i = 0; i + 3 < p.Length; i += 4)
            {
                float x = p[i], z = p[i + 1], s = p[i + 2] / 9.8f;
                Vector3 b = World.OnGround(x, z, -0.2f);
                MeshBuf buf = chunks.At(x, z);
                Vector2 leaf = Atlas.Solid((i / 4) % 2 == 0 ? Atlas.Flat.Pine1 : Atlas.Flat.Pine2);
                buf.Cone(b, 2.4f * s, 0.24f * s, 0.2f * s, 4, trunk, false);
                buf.Cone(b + Vector3.up * 1.8f * s, 5.0f * s, 2.3f * s, 0f, 6, leaf);
                buf.Cone(b + Vector3.up * 4.6f * s, 5.2f * s, 1.6f * s, 0f, 6, leaf);
            }
            chunks.Emit("Trees", AtlasMat, root, false);
        }

        public static void Props()
        {
            MapFile map = World.Map;
            var buf = new MeshBuf();
            Vector2 wood = Atlas.Solid(Atlas.Flat.Wood), steel = Atlas.Solid(Atlas.Flat.Steel), yellow = Atlas.Solid(Atlas.Flat.Yellow);
            for (int i = 0; i + 1 < map.poles.Length; i += 2)
            {
                Vector3 b = World.OnGround(map.poles[i], map.poles[i + 1], -0.3f);
                buf.Cone(b, 9.5f, 0.16f, 0.11f, 5, wood);
                buf.Box(b + Vector3.up * 8.9f, new Vector3(2.2f, 0.12f, 0.12f), Quaternion.Euler(0, (i * 37) % 180, 0), wood);
            }
            for (int i = 0; i + 1 < map.signals.Length; i += 2)
            {
                Vector3 b = World.OnGround(map.signals[i] + 3.5f, map.signals[i + 1] + 3.5f, -0.2f);
                buf.Cone(b, 6f, 0.12f, 0.1f, 5, steel);
                buf.Box(b + new Vector3(-1.6f, 5.8f, 0), new Vector3(3.4f, 0.12f, 0.12f), Quaternion.identity, steel);
                buf.Box(b + new Vector3(-3.1f, 5.3f, 0), new Vector3(0.4f, 1.1f, 0.4f), Quaternion.identity, yellow);
            }
            buf.Emit("Poles", AtlasMat, root, false);

            var docks = new MeshBuf();
            foreach (PierData p in map.piers)
            {
                int n = p.pts.Length / 2;
                if (p.closed && n >= 3)
                {
                    var ring = new List<Vector2>();
                    for (int i = 0; i < n - 1; i++) ring.Add(new Vector2(p.pts[2 * i], p.pts[2 * i + 1]));
                    List<int> tris = Geo.Triangulate(ring);
                    for (int i = 0; i < tris.Count; i += 3)
                        docks.Tri(Deck(ring[tris[i]]), Deck(ring[tris[i + 1]]), Deck(ring[tris[i + 2]]), wood);
                    for (int i = 0; i < ring.Count; i++)
                    {
                        Vector3 a = Deck(ring[i]), b = Deck(ring[(i + 1) % ring.Count]);
                        docks.Quad(a + Vector3.down * 2.5f, b + Vector3.down * 2.5f, b, a, wood);
                        docks.Quad(b + Vector3.down * 2.5f, a + Vector3.down * 2.5f, a, b, wood);
                    }
                }
                else
                {
                    for (int i = 0; i + 1 < n; i++)
                    {
                        Vector3 a = Deck(new Vector2(p.pts[2 * i], p.pts[2 * i + 1])), b = Deck(new Vector2(p.pts[2 * i + 2], p.pts[2 * i + 3]));
                        float len = Vector3.Distance(a, b);
                        if (len < 0.2f) continue;
                        Quaternion rot = Quaternion.LookRotation(b - a);
                        docks.Box((a + b) * 0.5f + Vector3.down * 0.15f, new Vector3(2.6f, 0.3f, len + 0.3f), rot, wood);
                        docks.Box(a + Vector3.down * 2f, new Vector3(0.3f, 4f, 0.3f), rot, wood);
                    }
                }
            }
            docks.Emit("Docks", AtlasMat, root, true);
        }

        static Vector3 Deck(Vector2 p) { return new Vector3(p.x, Mathf.Max(World.Height(p.x, p.y) + 0.2f, 0.9f), p.y); }
    }
}
