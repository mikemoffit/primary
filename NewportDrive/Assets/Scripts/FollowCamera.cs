using UnityEngine;

namespace Newport
{
    /// <summary>Third-person orbit camera that trails the player or the car being driven.</summary>
    public class FollowCamera : MonoBehaviour
    {
        public float yaw, pitch = 14f;
        float zoom = 1f, idle;

        void LateUpdate()
        {
            Game g = Game.I;
            if (g == null || !g.Ready) return;
            Vehicle car = g.Car;
            Transform target = car != null ? car.transform : g.Player.transform;
            Vector2 look = g.MapOpen ? Vector2.zero : In.Look;
            yaw += look.x; pitch = Mathf.Clamp(pitch - look.y, -12f, 75f);
            idle = look.sqrMagnitude > 0.0001f ? 0 : idle + Time.deltaTime;
            zoom = Mathf.Clamp(zoom - In.Zoom * 0.001f, 0.5f, 3f);
            if (car != null && idle > 1.2f && car.Speed > 2f)
            {
                float fwd = Vector3.Dot(car.rb.linearVelocity, car.transform.forward);
                float want = car.transform.eulerAngles.y + (fwd < -1f ? 180f : 0f);
                yaw = Mathf.LerpAngle(yaw, want, Time.deltaTime * 2.5f);
                pitch = Mathf.Lerp(pitch, 14f, Time.deltaTime * 1.5f);
            }
            float dist = (car != null ? 8.5f : 4.6f) * zoom;
            Vector3 focus = target.position + Vector3.up * (car != null ? 1.7f : 1.55f);
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 back = rot * Vector3.back;
            RaycastHit hit;
            if (Physics.SphereCast(focus, 0.3f, back, out hit, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) dist = Mathf.Max(0.7f, hit.distance);
            Vector3 pos = focus + back * dist;
            pos.y = Mathf.Max(pos.y, 0.35f);
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(focus - pos));
        }
    }
}
