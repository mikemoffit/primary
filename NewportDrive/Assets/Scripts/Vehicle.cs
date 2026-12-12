using UnityEngine;

namespace Newport
{
    /// <summary>Arcade car on four raycast suspension struts.</summary>
    public class Vehicle : MonoBehaviour
    {
        public Rigidbody rb;
        public bool driven;
        public float throttle, steer;
        public bool handbrake;

        const float Radius = 0.34f, Rest = 0.32f, Spring = 20000f, Damper = 2600f, Engine = 9500f, Brake = 16000f, TopSpeed = 42f;
        const int Mask = ~(1 << 2);
        readonly Transform[] wheels = new Transform[4];
        readonly Vector3[] mount = new Vector3[4];
        readonly float[] comp = new float[4];
        float steerAngle, spin, idle;

        public float Speed { get { return rb.linearVelocity.magnitude; } }

        public static Vehicle Create(Vector3 pos, float yaw, int type, int paint, Material mat)
        {
            var go = new GameObject("Car") { layer = 2 };
            float L = type == 1 ? 5.1f : type == 2 ? 4.7f : type == 3 ? 4.0f : 4.5f, W = type == 1 || type == 2 ? 1.9f : 1.78f;
            float bodyH = type == 0 || type == 3 ? 0.55f : 0.68f;
            var b = new MeshBuf();
            Vector2 col = Atlas.Solid(Atlas.Flat.Car1 + paint % 8), glass = Atlas.Solid(Atlas.Flat.Glass), chrome = Atlas.Solid(Atlas.Flat.Chrome);
            float top = 0.36f + bodyH;
            b.Box(new Vector3(0, 0.36f + bodyH * 0.5f, 0), new Vector3(W, bodyH, L), Quaternion.identity, col);
            float cabL = type == 1 ? 1.7f : type == 2 ? L * 0.62f : type == 3 ? L * 0.55f : L * 0.46f;
            float cabZ = type == 1 ? 0.45f : type == 2 ? -0.35f : type == 3 ? -0.3f : -0.2f, cabH = type == 2 ? 0.6f : 0.5f;
            b.Box(new Vector3(0, top + cabH * 0.5f, cabZ), new Vector3(W * 0.88f, cabH, cabL), Quaternion.identity, glass);
            b.Box(new Vector3(0, top + cabH + 0.03f, cabZ), new Vector3(W * 0.9f, 0.07f, cabL - 0.3f), Quaternion.identity, col);
            if (type == 1)
            {
                float bedZ = -L * 0.5f + 1.05f;
                b.Box(new Vector3(W * 0.5f - 0.06f, top + 0.16f, bedZ), new Vector3(0.1f, 0.32f, 2.0f), Quaternion.identity, col);
                b.Box(new Vector3(-W * 0.5f + 0.06f, top + 0.16f, bedZ), new Vector3(0.1f, 0.32f, 2.0f), Quaternion.identity, col);
                b.Box(new Vector3(0, top + 0.16f, -L * 0.5f + 0.06f), new Vector3(W, 0.32f, 0.1f), Quaternion.identity, col);
            }
            b.Box(new Vector3(0, 0.46f, L * 0.5f + 0.04f), new Vector3(W * 0.96f, 0.16f, 0.12f), Quaternion.identity, chrome);
            b.Box(new Vector3(0, 0.46f, -L * 0.5f - 0.04f), new Vector3(W * 0.96f, 0.16f, 0.12f), Quaternion.identity, chrome);
            for (int s = -1; s <= 1; s += 2)
            {
                b.Box(new Vector3(s * (W * 0.5f - 0.28f), top - 0.16f, L * 0.5f + 0.01f), new Vector3(0.34f, 0.14f, 0.06f), Quaternion.identity, Atlas.Solid(Atlas.Flat.Head));
                b.Box(new Vector3(s * (W * 0.5f - 0.26f), top - 0.16f, -L * 0.5f - 0.01f), new Vector3(0.3f, 0.14f, 0.06f), Quaternion.identity, Atlas.Solid(Atlas.Flat.Tail));
            }
            go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh("Car body");
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;

            var pm = new PhysicsMaterial("Car") { dynamicFriction = 0.25f, staticFriction = 0.25f };
            var c1 = go.AddComponent<BoxCollider>(); c1.center = new Vector3(0, 0.38f + bodyH * 0.5f, 0); c1.size = new Vector3(W, bodyH - 0.04f, L); c1.sharedMaterial = pm;
            var c2 = go.AddComponent<BoxCollider>(); c2.center = new Vector3(0, top + cabH * 0.5f, cabZ); c2.size = new Vector3(W * 0.88f, cabH, cabL); c2.sharedMaterial = pm;

            var v = go.AddComponent<Vehicle>();
            v.rb = go.AddComponent<Rigidbody>();
            v.rb.mass = 1300f; v.rb.linearDamping = 0.02f; v.rb.angularDamping = 0.5f;
            v.rb.interpolation = RigidbodyInterpolation.Interpolate;
            v.rb.centerOfMass = new Vector3(0, 0.42f, 0.1f);

            var wb = new MeshBuf();
            wb.Cone(new Vector3(0, -0.12f, 0), 0.24f, Radius, Radius, 10, Atlas.Solid(Atlas.Flat.Tire));
            wb.Cone(new Vector3(0, -0.12f, 0), 0.24f, Radius, 0f, 10, Atlas.Solid(Atlas.Flat.Tire));
            wb.Box(Vector3.zero, new Vector3(0.36f, 0.26f, 0.1f), Quaternion.identity, chrome);
            Mesh wheelMesh = wb.ToMesh("Wheel");
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1 : 1) * (W * 0.5f - 0.13f), z = (i < 2 ? 1 : -1) * (L * 0.5f - 0.85f);
                v.mount[i] = new Vector3(x, 0.5f, z);
                var w = new GameObject("Wheel") { layer = 2 }.transform; w.SetParent(go.transform, false);
                w.localPosition = new Vector3(x, Radius, z);
                var m = new GameObject("Mesh") { layer = 2 }; m.transform.SetParent(w, false); m.transform.localRotation = Quaternion.Euler(0, 0, 90);
                m.AddComponent<MeshFilter>().sharedMesh = wheelMesh; m.AddComponent<MeshRenderer>().sharedMaterial = mat;
                v.wheels[i] = w; v.comp[i] = 0.5f;
            }
            v.Place(pos, yaw);
            return v;
        }

        /// <summary>Sets the car down on its wheels at a spot, at rest.</summary>
        public void Place(Vector3 pos, float yaw)
        {
            Vector3 n = Vector3.up; RaycastHit hit;
            if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out hit, 30f, Mask, QueryTriggerInteraction.Ignore)) { pos = hit.point; n = hit.normal; }
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, yaw, 0);
            transform.SetPositionAndRotation(pos + n * 0.03f, rot);
            rb.position = transform.position; rb.rotation = rot;
            if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            for (int i = 0; i < 4; i++) comp[i] = 0.5f;
            idle = 0;
            if (!driven) rb.Sleep();
        }

        void FixedUpdate()
        {
            if (!driven)
            {
                throttle = steer = 0; handbrake = true;
                idle = rb.linearVelocity.sqrMagnitude < 0.02f && rb.angularVelocity.sqrMagnitude < 0.02f ? idle + Time.fixedDeltaTime : 0;
                if (idle > 1.5f && !rb.IsSleeping()) rb.Sleep();
            }
            if (rb.IsSleeping()) return;

            float dt = Time.fixedDeltaTime;
            Vector3 up = transform.up, vel = rb.linearVelocity;
            float fwd = Vector3.Dot(vel, transform.forward);
            float maxSteer = Mathf.Lerp(34f, 8f, Mathf.InverseLerp(0f, 34f, Mathf.Abs(fwd)));
            steerAngle = Mathf.MoveTowards(steerAngle, steer * maxSteer, 150f * dt);
            float quarter = rb.mass * 0.25f;
            int grounded = 0;
            for (int i = 0; i < 4; i++)
            {
                Vector3 top = transform.TransformPoint(mount[i]);
                float reach = Rest + Radius;
                RaycastHit hit;
                if (!Physics.Raycast(top, -up, out hit, reach, Mask, QueryTriggerInteraction.Ignore))
                {
                    comp[i] = 0; wheels[i].localPosition = mount[i] + Vector3.down * Rest;
                    continue;
                }
                grounded++;
                float c = (reach - hit.distance) / Rest, cv = (c - comp[i]) * Rest / dt;
                comp[i] = c;
                float load = Mathf.Clamp(Spring * c * Rest + Damper * cv, 0f, rb.mass * 30f);
                rb.AddForceAtPosition(hit.normal * load, hit.point);

                Quaternion wr = transform.rotation * Quaternion.Euler(0, i < 2 ? steerAngle : 0, 0);
                Vector3 f = Vector3.ProjectOnPlane(wr * Vector3.forward, hit.normal).normalized, r = Vector3.Cross(hit.normal, f);
                Vector3 pv = rb.GetPointVelocity(hit.point);
                float vf = Vector3.Dot(pv, f), vr = Vector3.Dot(pv, r);
                bool locked = handbrake && i >= 2;
                float mu = locked ? 0.55f : 1.45f, grip = mu * load;
                float lat = Mathf.Clamp(-vr * quarter / dt * 0.5f, -grip, grip);
                float lon;
                if (locked || (!driven)) lon = Mathf.Clamp(-vf * quarter / dt * 0.5f, -Brake * 0.25f, Brake * 0.25f);
                else if (Mathf.Abs(throttle) < 0.02f) lon = -vf * 18f;
                else if (throttle > 0 ? vf < -1f : vf > 1f) lon = -Mathf.Sign(vf) * Brake * 0.25f * Mathf.Abs(throttle);
                else
                {
                    float limit = throttle > 0 ? TopSpeed : 11f;
                    lon = throttle * Engine * 0.25f * Mathf.Clamp01(1.15f - Mathf.Abs(vf) / limit);
                }
                lon = Mathf.Clamp(lon, -grip, grip);
                rb.AddForceAtPosition(f * lon + r * lat, hit.point + up * 0.22f);
                wheels[i].localPosition = mount[i] + Vector3.down * (hit.distance - Radius);
            }
            rb.AddForce(-vel * vel.magnitude * 0.5f);
            if (grounded > 0) rb.AddForce(-up * vel.sqrMagnitude * 0.6f);
            // gentle buoyancy keeps a ditched car from vanishing under the lake
            float sub = Mathf.Clamp01((0.4f - transform.position.y) / 1.2f);
            if (sub > 0) { rb.AddForce(Vector3.up * rb.mass * 9.2f * sub); rb.AddForce(-vel * rb.mass * 1.2f * sub); }
        }

        void Update()
        {
            if (rb.IsSleeping()) return;
            spin += Vector3.Dot(rb.linearVelocity, transform.forward) / Radius * Mathf.Rad2Deg * Time.deltaTime;
            for (int i = 0; i < 4; i++) wheels[i].localRotation = Quaternion.Euler(spin, i < 2 ? steerAngle : 0, 0);
        }
    }
}
