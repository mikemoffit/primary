using UnityEngine;

namespace Newport
{
    /// <summary>
    /// Third-person camera on a boom behind the player or the car being driven.
    /// Three selectable positions (near, medium, far) plus an over-the-shoulder aiming view.
    /// </summary>
    public class FollowCamera : MonoBehaviour
    {
        /// <summary>Spring-arm length, socket offset right and up from the pivot (metres), and horizontal field of view.</summary>
        public struct Rig
        {
            public string name; public float back, right, up, fov;
            public Rig(string name, float back, float right, float up, float fov) { this.name = name; this.back = back; this.right = right; this.up = up; this.fov = fov; }
        }

        public static readonly Rig Aiming = new Rig("Aiming", 1.25f, 0.50f, 0.20f, 65f);
        public static readonly Rig[] Rigs =
        {
            new Rig("Near", 2.0f, 0.40f, 0.20f, 75f),
            new Rig("Medium", 2.8f, 0.30f, 0.25f, 80f),
            new Rig("Far", 3.8f, 0.20f, 0.30f, 85f),
        };
        const float PivotHeight = 1.55f;       // upper chest: 0.65 m above the middle of the 1.8 m capsule
        const float ProbeRadius = 0.15f;       // keeps the arm out of walls
        const float LagSpeed = 10f, ArmSpeed = 10f, OffsetSpeed = 12f, FovSpeed = 10f;
        const float CarBoom = 3.0f;            // a car needs proportionally more room than a person

        // opening shot: hang above the town looking straight down, then drop to the player
        const float IntroSpan = 1609f;         // ground shown top to bottom of the screen: one mile
        const float IntroHold = 4.5f, IntroDrop = 5.5f;
        public static bool InIntro { get; private set; }
        float introT = -1f;

        public float yaw, pitch = 14f;
        public int mode = 1;
        public string ModeName { get; private set; }
        float back = 2.8f, right = 0.3f, up = 0.25f, fov = 80f, idle, scroll, shoulder = 1f;
        Vector3 lagged; bool hasLag;
        Camera cam;

        void LateUpdate()
        {
            Game g = Game.I;
            if (g == null || !g.Ready) return;
            if (cam == null) cam = GetComponent<Camera>();
            Vehicle car = g.Car;
            Transform target = car != null ? car.transform : g.Player.transform;
            if (introT < 0) { introT = 0; InIntro = true; }
            if (InIntro)
            {
                introT += Time.deltaTime;
                if (introT > 0.5f && (In.Click || In.Jump || In.Use || In.Escape)) introT = Mathf.Max(introT, IntroHold + IntroDrop * 0.55f);
            }
            Vector2 look = g.MapOpen || InIntro ? Vector2.zero : In.Look;
            bool aiming = car == null && !g.MapOpen && In.Aim;
            if (aiming) look *= 0.6f;
            yaw += look.x; pitch = Mathf.Clamp(pitch - look.y, -25f, 75f);
            idle = look.sqrMagnitude > 0.0001f ? 0 : idle + Time.deltaTime;

            if (!g.MapOpen && !InIntro)
            {
                if (In.CameraNext) mode = (mode + 1) % Rigs.Length;
                if (aiming && In.SwapShoulder) shoulder = -shoulder;
                scroll += In.Zoom;
                if (Mathf.Abs(scroll) >= 100f) { mode = Mathf.Clamp(mode - (int)Mathf.Sign(scroll), 0, Rigs.Length - 1); scroll = 0; }
            }
            Rig r = aiming ? Aiming : Rigs[mode];
            ModeName = r.name;
            // ease every value towards its target each frame, as FInterpTo does
            float dt = Time.deltaTime;
            back += (r.back * (car != null ? CarBoom : 1f) - back) * Mathf.Clamp01(dt * ArmSpeed);
            right += ((car != null ? 0f : r.right * shoulder) - right) * Mathf.Clamp01(dt * OffsetSpeed);
            up += (r.up * (car != null ? CarBoom : 1f) - up) * Mathf.Clamp01(dt * OffsetSpeed);
            fov += (r.fov - fov) * Mathf.Clamp01(dt * FovSpeed);
            // the presets give horizontal field of view; Unity's camera takes vertical
            float vfov = 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(0.1f, cam != null ? cam.aspect : 16f / 9f)) * Mathf.Rad2Deg;
            if (cam != null) cam.fieldOfView = vfov;

            if (car != null && idle > 1.2f && car.Speed > 2f)
            {
                float fwd = Vector3.Dot(car.rb.linearVelocity, car.transform.forward);
                float want = car.transform.eulerAngles.y + (fwd < -1f ? 180f : 0f);
                yaw = Mathf.LerpAngle(yaw, want, Time.deltaTime * 2.5f);
                pitch = Mathf.Lerp(pitch, 14f, Time.deltaTime * 1.5f);
            }

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 pivot = target.position + Vector3.up * (car != null ? 1.7f : PivotHeight);
            // camera lag: the arm's anchor trails the character a little
            if (!hasLag || (lagged - pivot).sqrMagnitude > 400f) { lagged = pivot; hasLag = true; }
            lagged += (pivot - lagged) * Mathf.Clamp01(dt * LagSpeed);
            pivot = lagged;
            Vector3 want3 = pivot + rot * new Vector3(right, up, -back);
            // keep the boom out of walls and the ground: shorten it from the pivot towards the wanted position
            Vector3 arm = want3 - pivot; float len = arm.magnitude;
            RaycastHit hit;
            if (len > 0.01f && Physics.SphereCast(pivot, ProbeRadius, arm / len, out hit, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                want3 = pivot + arm / len * Mathf.Max(0.35f, hit.distance);
            want3.y = Mathf.Max(want3.y, 0.35f);
            if (InIntro)
            {
                float e = Mathf.Clamp01((introT - IntroHold) / IntroDrop);
                e = e * e * e * (e * (e * 6f - 15f) + 10f);                                  // ease in and out
                float topFov = 50f;
                float height = IntroSpan * 0.5f / Mathf.Tan(topFov * 0.5f * Mathf.Deg2Rad);
                // the camera dangles on a rope under a balloon: it swings a little and twists slowly
                float t = Time.time, sway = 1f - e;
                Vector3 swing = new Vector3(Mathf.Sin(t * 0.47f) * 14f + Mathf.Sin(t * 0.83f + 1.3f) * 5f, 0, Mathf.Sin(t * 0.39f + 0.6f) * 11f + Mathf.Sin(t * 0.71f) * 4f) * sway;
                Quaternion down = Quaternion.LookRotation(Vector3.down, Quaternion.Euler(0, yaw + Mathf.Sin(t * 0.21f) * 5f * sway, 0) * Vector3.forward)
                                  * Quaternion.Euler(Mathf.Sin(t * 0.47f + 0.4f) * 1.6f * sway, Mathf.Sin(t * 0.39f + 1.1f) * 1.3f * sway, 0);
                Vector3 above = pivot + Vector3.up * height + swing;
                float h = Mathf.Max(0.5f, want3.y - pivot.y + 2f);
                Vector3 pos = Vector3.Lerp(above, want3, e);
                pos.y = pivot.y - 2f + Mathf.Exp(Mathf.Lerp(Mathf.Log(height + 2f), Mathf.Log(h), e));   // fall fast, settle gently
                want3 = pos;
                rot = Quaternion.Slerp(down, rot, e * e);
                if (cam != null) cam.fieldOfView = Mathf.Lerp(topFov, vfov, e);
                if (introT >= IntroHold + IntroDrop) { InIntro = false; g.ShowHud(true); }
            }
            transform.SetPositionAndRotation(want3, rot);
        }
    }
}
