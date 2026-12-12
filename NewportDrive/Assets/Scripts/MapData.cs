using System;
using UnityEngine;

namespace Newport
{
    [Serializable] public class MapMeta
    {
        public string place, attribution;
        public double originLat, originLon;
        public float xmin, zmin, xmax, zmax, cell, heightScale, heightOffset, lakeLevel;
        public int gw, gh;
    }
    [Serializable] public class RoadData { public string name, cls; public float width; public int a, b; public bool paved, bridge; public float[] pts, ys; }
    [Serializable] public class NodeData { public float x, z, r, y; }
    [Serializable] public class RailData { public float[] pts, ys; }
    [Serializable] public class BuildingData { public string name, kind; public float h; public int roof; public float[] pts; }
    [Serializable] public class PathData { public string name, cls; public float width; public float[] pts; }
    [Serializable] public class PierData { public bool closed; public float[] pts; }
    [Serializable] public class PlaceData { public string name, cat; public float x, z; }
    [Serializable] public class MapFile
    {
        public MapMeta meta;
        public RoadData[] roads; public NodeData[] nodes; public RailData[] rails; public BuildingData[] buildings;
        public PathData[] paths; public PierData[] piers; public PlaceData[] places, labels;
        public float[] trees, pines, poles, signals;
    }

    /// <summary>The loaded map plus terrain queries. Metres; +x east, +z north, lake surface at y=0.</summary>
    public static class World
    {
        public const float NoY = -9000f;
        public static MapFile Map;
        public static MapMeta M;
        public static Texture2D Ground;
        static float[] h;
        static double mLat, mLon;

        public static void Load()
        {
            Map = JsonUtility.FromJson<MapFile>(Resources.Load<TextAsset>("Map/map").text);
            M = Map.meta;
            byte[] hb = Resources.Load<TextAsset>("Map/heights").bytes;
            h = new float[M.gw * M.gh];
            for (int i = 0; i < h.Length; i++) h[i] = (hb[2 * i] | (hb[2 * i + 1] << 8)) / M.heightScale - M.heightOffset;
            Ground = Resources.Load<Texture2D>("Map/ground");
            double p = M.originLat * Math.PI / 180.0;
            mLat = 111132.92 - 559.82 * Math.Cos(2 * p) + 1.175 * Math.Cos(4 * p);
            mLon = 111412.84 * Math.Cos(p) - 93.5 * Math.Cos(3 * p);
        }

        public static float Cell(int ix, int iz)
        {
            return h[Mathf.Clamp(iz, 0, M.gh - 1) * M.gw + Mathf.Clamp(ix, 0, M.gw - 1)];
        }

        public static float Height(float x, float z)
        {
            float fx = (x - M.xmin) / M.cell, fz = (z - M.zmin) / M.cell;
            int ix = Mathf.FloorToInt(fx), iz = Mathf.FloorToInt(fz);
            float tx = fx - ix, tz = fz - iz;
            float a = Mathf.Lerp(Cell(ix, iz), Cell(ix + 1, iz), tx), b = Mathf.Lerp(Cell(ix, iz + 1), Cell(ix + 1, iz + 1), tx);
            return Mathf.Lerp(a, b, tz);
        }

        public static Vector3 Normal(float x, float z)
        {
            float d = M.cell;
            return new Vector3(Height(x - d, z) - Height(x + d, z), 2 * d, Height(x, z - d) - Height(x, z + d)).normalized;
        }

        public static Vector3 OnGround(float x, float z, float lift = 0f) { return new Vector3(x, Height(x, z) + lift, z); }
        public static bool Inside(float x, float z, float margin = 0f)
        {
            return x > M.xmin + margin && x < M.xmax - margin && z > M.zmin + margin && z < M.zmax - margin;
        }
        public static Vector2 UV(float x, float z) { return new Vector2((x - M.xmin) / (M.xmax - M.xmin), (z - M.zmin) / (M.zmax - M.zmin)); }
        public static void LatLon(Vector3 p, out double lat, out double lon) { lat = M.originLat + p.z / mLat; lon = M.originLon + p.x / mLon; }
    }
}
