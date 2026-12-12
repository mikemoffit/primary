using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Newport
{
    /// <summary>Builds the town at start-up and runs the walk / drive loop.</summary>
    public class Game : MonoBehaviour
    {
        public static Game I;
        public bool Ready { get; private set; }
        public PlayerController Player { get; private set; }
        public Vehicle Car { get; private set; }
        public FollowCamera Cam { get; private set; }
        public bool MapOpen { get { return hud != null && Ready && hud.MapOpen; } }
        readonly List<Vehicle> cars = new List<Vehicle>();
        Hud hud;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (I == null) new GameObject("Game").AddComponent<Game>(); }

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
        }

        IEnumerator Start()
        {
            Application.targetFrameRate = 60;
            hud = Hud.Create();
            Camera cam = Camera.main;
            if (cam == null) { cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>(); cam.gameObject.AddComponent<AudioListener>(); }
            cam.nearClipPlane = 0.15f; cam.farClipPlane = 5000f; cam.fieldOfView = 62f;
            cam.transform.SetPositionAndRotation(new Vector3(0, 400, -600), Quaternion.Euler(30, 0, 0));
            // the web player ships without the post-processing shaders, and a camera that asks for them draws nothing
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            Cam = cam.gameObject.GetComponent<FollowCamera>(); if (Cam == null) Cam = cam.gameObject.AddComponent<FollowCamera>();
            Sky();
            yield return null;

            World.Load(); WorldBuilder.Materials(); WorldBuilder.Begin();
            hud.Status("Shaping the hills around Lake Memphremagog…"); yield return null;
            WorldBuilder.Terrain();
            hud.Status("Paving the streets…"); yield return null;
            WorldBuilder.Roads(); WorldBuilder.Rails(); Streets.Build();
            hud.Status("Raising " + World.Map.buildings.Length + " buildings…"); yield return null;
            WorldBuilder.Buildings();
            hud.Status("Planting trees…"); yield return null;
            WorldBuilder.Trees(); WorldBuilder.Props();
            Trees.Build(null);
            yield return null;
            Physics.SyncTransforms();

            Clouds.Build();
            Spawn();
            hud.Build();
            ShowHud(false);      // the opening shot is clean; FollowCamera turns the HUD on when it lands
            Ready = true;
        }

        public void ShowHud(bool on)
        {
            var canvas = hud != null ? hud.GetComponentInParent<Canvas>() : null;
            if (canvas != null) canvas.enabled = on;
        }

        void Sky()
        {
            GameObject sun = GameObject.Find("Directional Light");
            Light l = sun != null ? sun.GetComponent<Light>() : null;
            if (l == null) { l = new GameObject("Directional Light").AddComponent<Light>(); l.type = LightType.Directional; }
            l.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            l.intensity = 1.0f; l.color = new Color(1f, 0.96f, 0.88f); l.shadows = LightShadows.Soft;
            RenderSettings.sun = l;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00042f; RenderSettings.fogColor = new Color(0.72f, 0.8f, 0.88f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.56f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.3f, 0.24f);
        }

        void Spawn()
        {
            // start on Main Street, downtown
            RoadData main = null; int vi = 0; float best = float.MaxValue;
            RoadData[] roads = World.Map.roads;
            foreach (RoadData r in roads)
            {
                if (r.name != "Main Street" || r.bridge) continue;
                for (int i = 0; i < r.pts.Length / 2; i++)
                {
                    float d = r.pts[2 * i] * r.pts[2 * i] + r.pts[2 * i + 1] * r.pts[2 * i + 1];
                    if (d < best) { best = d; main = r; vi = i; }
                }
            }
            Vector3 p = Vector3.zero, dir = Vector3.forward; float hw = 4f;
            if (main != null)
            {
                int n = main.pts.Length / 2, i0 = Mathf.Max(vi - 1, 0), i1 = Mathf.Min(vi + 1, n - 1);
                p = new Vector3(main.pts[2 * vi], 0, main.pts[2 * vi + 1]);
                dir = new Vector3(main.pts[2 * i1] - main.pts[2 * i0], 0, main.pts[2 * i1 + 1] - main.pts[2 * i0 + 1]).normalized;
                hw = main.width * 0.5f;
            }
            Vector3 right = new Vector3(dir.z, 0, -dir.x);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            cars.Add(Vehicle.Create(World.OnGround(p.x + right.x * (hw - 1.2f), p.z + right.z * (hw - 1.2f)), yaw, 1, 0, WorldBuilder.AtlasMat));
            Player = PlayerController.Create(WorldBuilder.AtlasMat);
            Vector3 pp = p + right * (hw + 1.6f) - dir * 2f;
            Player.Warp(World.OnGround(pp.x, pp.z, 0.2f)); Player.yaw = yaw; Cam.yaw = yaw;

            // parked cars around town, always the same ones
            var rnd = new System.Random(11);
            for (int ri = 0; ri < roads.Length; ri++)
            {
                RoadData r = roads[ri];
                int n = r.pts.Length / 2;
                if (r.bridge || n < 8 || rnd.Next(100) >= (r.cls == "service" ? 9 : 14)) continue;
                if (r.cls != "residential" && r.cls != "service" && r.cls != "unclassified" && r.cls != "tertiary") continue;
                if (World.Map.nodes[r.a].y > World.NoY || World.Map.nodes[r.b].y > World.NoY) continue;
                int i = 3 + rnd.Next(n - 6);
                Vector3 c = new Vector3(r.pts[2 * i], 0, r.pts[2 * i + 1]);
                Vector3 d = new Vector3(r.pts[2 * i + 2] - r.pts[2 * i - 2], 0, r.pts[2 * i + 3] - r.pts[2 * i - 1]).normalized;
                Vector3 rt = new Vector3(d.z, 0, -d.x);
                bool flip = rnd.Next(2) == 0;
                Vector3 pos = c + (flip ? -rt : rt) * Mathf.Max(0.2f, r.width * 0.5f - 1.15f);
                if (World.Height(pos.x, pos.z) < 0.4f || (pos - p).sqrMagnitude < 100f) continue;
                cars.Add(Vehicle.Create(World.OnGround(pos.x, pos.z), Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + (flip ? 180f : 0f), rnd.Next(4), rnd.Next(8), WorldBuilder.AtlasMat));
            }
        }

        Vehicle NearestCar(float range)
        {
            Vehicle best = null; float bd = range * range; Vector3 p = Player.transform.position;
            foreach (Vehicle v in cars)
            {
                float d = (v.transform.position - p).sqrMagnitude;
                if (d < bd) { bd = d; best = v; }
            }
            return best;
        }

        void Update()
        {
            if (!Ready || FollowCamera.InIntro) return;
            if (In.Help) hud.ToggleHelp();
            if (In.Ground) WorldBuilder.ToggleGround();
            if (In.Photo) hud.PhotoMode = !hud.PhotoMode;
            if (In.Map)
            {
                hud.ToggleMap();
                if (hud.MapOpen) Cursor.lockState = CursorLockMode.None;
            }
            if (In.Escape) Cursor.lockState = CursorLockMode.None;
            if (In.Click)
            {
                float x, z;
                if (hud.MapOpen) { if (hud.MapPick(In.Pointer, out x, out z)) { Travel(x, z); hud.ToggleMap(); } }
                else { Cursor.lockState = CursorLockMode.Locked; hud.HideHelp(); }
            }
            Vehicle near = Car == null ? NearestCar(3.6f) : null;
            if (!hud.MapOpen)
            {
                if (Car != null)
                {
                    Car.throttle = In.Throttle; Car.steer = In.Move.x; Car.handbrake = In.Handbrake;
                    if (In.Use) ExitCar();
                    else if (In.Reset) PutOnRoad(Car);
                }
                else if (In.Use && near != null) EnterCar(near);
            }
            else if (Car != null) { Car.throttle = 0; Car.steer = 0; }

            Vector3 pos = Car != null ? Car.transform.position : Player.transform.position;
            float heading = Car != null ? Car.transform.eulerAngles.y : Player.yaw;
            hud.Refresh(pos, heading, Car, near != null, Car == null && Player.Swimming);
        }

        void EnterCar(Vehicle v)
        {
            Car = v; v.driven = true; v.rb.WakeUp();
            Player.gameObject.SetActive(false);
        }

        void ExitCar()
        {
            Vehicle v = Car; Car = null; v.driven = false;
            Vector3 p = v.transform.position - v.transform.right * 1.7f;
            p.y = Mathf.Max(v.transform.position.y + 0.3f, World.Height(p.x, p.z) + 0.1f);
            Player.gameObject.SetActive(true);
            Player.Warp(p); Player.yaw = v.transform.eulerAngles.y;
        }

        void PutOnRoad(Vehicle v)
        {
            RoadData r; Vector3 pt, dir;
            if (Streets.Nearest(v.transform.position, 59f, out r, out pt, out dir))
                v.Place(pt + Vector3.up * 0.3f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
            else v.Place(World.OnGround(v.transform.position.x, v.transform.position.z, 0.3f), v.transform.eulerAngles.y);
            v.rb.WakeUp();
        }

        void Travel(float x, float z)
        {
            if (!World.Inside(x, z, 10f)) return;
            Vector3 p = World.OnGround(x, z, 0.3f); p.y = Mathf.Max(p.y, -1.2f);
            RoadData r; Vector3 pt, dir;
            if (Car != null)
            {
                if (Streets.Nearest(p, 59f, out r, out pt, out dir)) Car.Place(pt + Vector3.up * 0.3f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
                else Car.Place(p, Car.transform.eulerAngles.y);
                Car.rb.WakeUp();
            }
            else Player.Warp(p);
        }
    }
}
