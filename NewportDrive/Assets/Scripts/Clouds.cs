using UnityEngine;

namespace Newport
{
    /// <summary>A broken layer of low cloud drifting over the town.</summary>
    public class Clouds : MonoBehaviour
    {
        public const float Base = 420f, Top = 560f;
        Transform[] puffs;
        Vector3 wind = new Vector3(2.2f, 0, 0.9f);
        float xmin, xmax, zmin, zmax;

        public static void Build()
        {
            Material src = Resources.Load<Material>("Materials/Cloud");
            if (src == null) return;
            var mat = new Material(src) { name = "Cloud" };
            mat.SetTexture("_BaseMap", Puff());
            var quad = new MeshBuf();
            quad.Quad(new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f),
                      new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
            Mesh mesh = quad.ToMesh("Cloud");
            var c = new GameObject("Clouds").AddComponent<Clouds>();
            MapMeta M = World.M;
            c.xmin = M.xmin - 900; c.xmax = M.xmax + 900; c.zmin = M.zmin - 900; c.zmax = M.zmax + 900;
            var rnd = new System.Random(11);
            c.puffs = new Transform[90];
            for (int i = 0; i < c.puffs.Length; i++)
            {
                var go = new GameObject("Cloud") { layer = 2 };
                go.transform.SetParent(c.transform, false);
                float s = 260f + (float)rnd.NextDouble() * 520f;
                go.transform.position = new Vector3(Mathf.Lerp(c.xmin, c.xmax, (float)rnd.NextDouble()), Mathf.Lerp(Base, Top, (float)rnd.NextDouble()), Mathf.Lerp(c.zmin, c.zmax, (float)rnd.NextDouble()));
                go.transform.rotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0);
                go.transform.localScale = new Vector3(s, 1, s * (0.6f + (float)rnd.NextDouble() * 0.5f));
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                c.puffs[i] = go.transform;
            }
        }

        static Texture2D Puff()
        {
            const int N = 128;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1;
                    float n = Mathf.PerlinNoise(x * 0.045f + 3.1f, y * 0.045f + 7.7f) * 0.6f + Mathf.PerlinNoise(x * 0.11f + 20f, y * 0.11f + 5f) * 0.3f + Mathf.PerlinNoise(x * 0.27f, y * 0.27f + 40f) * 0.1f;
                    float edge = Mathf.Clamp01(1.15f - Mathf.Sqrt(u * u + v * v) - (1 - n) * 0.55f);
                    float a = Mathf.SmoothStep(0, 1, edge * 2.4f) * 0.8f;
                    byte w = (byte)(225 + n * 30);
                    px[y * N + x] = new Color32(w, w, (byte)Mathf.Min(255, w + 4), (byte)(a * 255));
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true, false) { name = "Cloud puff", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        void Update()
        {
            Vector3 d = wind * Time.deltaTime;
            foreach (Transform p in puffs)
            {
                Vector3 q = p.position + d;
                if (q.x > xmax) q.x = xmin; if (q.z > zmax) q.z = zmin;
                p.position = q;
            }
        }
    }
}
