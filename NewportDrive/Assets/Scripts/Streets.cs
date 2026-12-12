using System.Collections.Generic;
using UnityEngine;

namespace Newport
{
    /// <summary>Spatial lookup of street centre-lines, for "what street am I on" and for placing cars.</summary>
    public static class Streets
    {
        const float Cell = 60f;
        static readonly Dictionary<Vector2Int, List<int>> grid = new Dictionary<Vector2Int, List<int>>();   // value = road << 12 | vertex

        public static void Build()
        {
            grid.Clear();
            RoadData[] roads = World.Map.roads;
            for (int r = 0; r < roads.Length; r++)
                for (int i = 0; i < roads[r].pts.Length / 2; i++)
                {
                    var k = Key(roads[r].pts[2 * i], roads[r].pts[2 * i + 1]);
                    List<int> l;
                    if (!grid.TryGetValue(k, out l)) { l = new List<int>(); grid[k] = l; }
                    l.Add(r << 12 | i);
                }
        }

        static Vector2Int Key(float x, float z) { return new Vector2Int(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)); }

        /// <summary>Nearest street vertex within range (range must be below one grid cell).</summary>
        public static bool Nearest(Vector3 p, float range, out RoadData road, out Vector3 point, out Vector3 dir, bool namedOnly = false)
        {
            road = null; point = dir = Vector3.zero;
            float best = range * range;
            Vector2Int c = Key(p.x, p.z);
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    List<int> l;
                    if (!grid.TryGetValue(new Vector2Int(c.x + dx, c.y + dz), out l)) continue;
                    foreach (int code in l)
                    {
                        RoadData r = World.Map.roads[code >> 12];
                        if (namedOnly && string.IsNullOrEmpty(r.name)) continue;
                        int i = code & 4095, n = r.pts.Length / 2;
                        float x = r.pts[2 * i], z = r.pts[2 * i + 1], d = (x - p.x) * (x - p.x) + (z - p.z) * (z - p.z);
                        if (d >= best) continue;
                        best = d; road = r;
                        int i0 = Mathf.Max(i - 1, 0), i1 = Mathf.Min(i + 1, n - 1);
                        float y = r.bridge ? r.ys[i] : World.Height(x, z);
                        point = new Vector3(x, y, z);
                        dir = new Vector3(r.pts[2 * i1] - r.pts[2 * i0], 0, r.pts[2 * i1 + 1] - r.pts[2 * i0 + 1]).normalized;
                    }
                }
            return road != null;
        }

        public static PlaceData NearestPlace(Vector3 p, float range)
        {
            PlaceData best = null; float bd = range * range;
            foreach (PlaceData pl in World.Map.places)
            {
                float d = (pl.x - p.x) * (pl.x - p.x) + (pl.z - p.z) * (pl.z - p.z);
                if (d < bd) { bd = d; best = pl; }
            }
            return best;
        }
    }
}
