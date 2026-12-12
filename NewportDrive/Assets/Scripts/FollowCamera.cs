using UnityEngine;

namespace Newport
{
    /// <summary>
    /// Third-person camera on a boom behind the player or the car being driven.
    /// Three selectable positions (near, medium, far) plus an over-the-shoulder aiming view.
    /// </summary>
    public class FollowCamera : MonoBehaviour
    {
        /// <summary>Boom length back, offset right and up from the shoulder pivot (metres), and vertical field of view.</summary>
        public struct Rig
        {
            public string name; public float back, right, up, fov;
            public Rig(string name, float back, float right, float up, float fov) { this.name = name; this.back = back; this.right = right; this.up = up; this.fov = fov; }
        }

        public static readonly Rig Aiming = new Rig("Aiming", 1.25f, 0.50f, 0.20f, 47.5f);
        public static readonly Rig[] Rigs =
        {
            new Rig("Near", 2.0f, 0.40f, 0.20f, 57.5f),
            new Rig("Medium", 2.8f, 0.30f, 0.25f, 62.5f),
            new Rig("Far", 3.85f, 0.20f, 0.30f, 67.5f),
        };
        const float PivotHeight = 1.5f;        // shoulder height above the player's feet
        const float CarBoom = 3.0f;            // a car needs proportionally more room than a person

        public float yaw, pitch = 14f;
        public int mode = 1;
        public string ModeName { get; private set; }
        float back = 2.8f, right = 0.3f, up = 0.25f, fov = 62.5f, idle, scroll;
        Camera cam;

        void LateUpdate()
        {
            Game g = Game.I;
            if (g == null || !g.Ready) return;
            if (cam == null) cam = GetComponent<Camera>();
            Vehicle car = g.Car;
            Transform target = car != null ? car.transform : g.Player.transform;
            Vector2 look = g.MapOpen ? Vector2.zero : In.Look;
            bool aiming = car == null && !g.MapOpen && In.Aim;
            if (aiming) look *= 0.6f;
            yaw += look.x; pitch = Mathf.Clamp(pitch - look.y, -25f, 75f);
            idle = look.sqrMagnitude > 0.0001f ? 0 : idle + Time.deltaTime;

            if (!g.MapOpen)
            {
                if (In.CameraNext) mode = (mode + 1) % Rigs.Length;
                scroll += In.Zoom;
                if (Mathf.Abs(scroll) >= 100f) { mode = Mathf.Clamp(mode - (int)Mathf.Sign(scroll), 0, Rigs.Length - 1); scroll = 0; }
            }
            Rig r = aiming ? Aiming : Rigs[mode];
            ModeName = r.name;
            float k = 1f - Mathf.Exp(-Time.deltaTime * 9f);
            back = Mathf.Lerp(back, r.back * (car != null ? CarBoom : 1f), k);
            right = Mathf.Lerp(right, car != null ? 0f : r.right, k);
            up = Mathf.Lerp(up, r.up * (car != null ? CarBoom : 1f), k);
            fov = Mathf.Lerp(fov, r.fov, k);
            if (cam != null) cam.fieldOfView = fov;

            if (car != null && idle > 1.2f && car.Speed > 2f)
            {
                float fwd = Vector3.Dot(car.rb.linearVelocity, car.transform.forward);
                float want = car.transform.eulerAngles.y + (fwd < -1f ? 180f : 0f);
                yaw = Mathf.LerpAngle(yaw, want, Time.deltaTime * 2.5f);
                pitch = Mathf.Lerp(pitch, 14f, Time.deltaTime * 1.5f);
            }

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 pivot = target.position + Vector3.up * (car != null ? 1.7f : PivotHeight);
            Vector3 want3 = pivot + rot * new Vector3(right, up, -back);
            // keep the boom out of walls and the ground: shorten it from the pivot towards the wanted position
            Vector3 arm = want3 - pivot; float len = arm.magnitude;
            RaycastHit hit;
            if (len > 0.01f && Physics.SphereCast(pivot, 0.2f, arm / len, out hit, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                want3 = pivot + arm / len * Mathf.Max(0.35f, hit.distance);
            want3.y = Mathf.Max(want3.y, 0.35f);
            transform.SetPositionAndRotation(want3, rot);
        }
    }
}
