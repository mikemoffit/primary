using UnityEngine;

namespace Newport
{
    /// <summary>On-foot character: walk, run, jump, swim.</summary>
    public class PlayerController : MonoBehaviour
    {
        public float yaw;
        public bool Swimming { get; private set; }
        CharacterController cc;
        Transform legL, legR, armL, armR;
        float vy, phase, stride;

        public static PlayerController Create(Material mat)
        {
            var go = new GameObject("Player") { layer = 2 };
            var p = go.AddComponent<PlayerController>();
            p.cc = go.AddComponent<CharacterController>();
            p.cc.height = 1.8f; p.cc.radius = 0.32f; p.cc.center = new Vector3(0, 0.9f, 0); p.cc.stepOffset = 0.4f; p.cc.slopeLimit = 50f;
            Vector2 shirt = Atlas.Solid(Atlas.Flat.Shirt1), pants = Atlas.Solid(Atlas.Flat.Pants), skin = Atlas.Solid(Atlas.Flat.Skin);
            var torso = new MeshBuf();
            torso.Box(new Vector3(0, 1.17f, 0), new Vector3(0.42f, 0.62f, 0.24f), Quaternion.identity, shirt);
            torso.Box(new Vector3(0, 1.64f, 0), new Vector3(0.24f, 0.26f, 0.24f), Quaternion.identity, skin);
            torso.Box(new Vector3(0, 1.76f, -0.02f), new Vector3(0.26f, 0.08f, 0.27f), Quaternion.identity, Atlas.Solid(Atlas.Flat.Hair));
            Part("Torso", go.transform, Vector3.zero, torso, mat);
            p.legL = Limb("Leg L", go.transform, new Vector3(-0.11f, 0.88f, 0), 0.88f, 0.17f, pants, mat);
            p.legR = Limb("Leg R", go.transform, new Vector3(0.11f, 0.88f, 0), 0.88f, 0.17f, pants, mat);
            p.armL = Limb("Arm L", go.transform, new Vector3(-0.28f, 1.44f, 0), 0.62f, 0.12f, shirt, mat);
            p.armR = Limb("Arm R", go.transform, new Vector3(0.28f, 1.44f, 0), 0.62f, 0.12f, shirt, mat);
            return p;
        }

        static Transform Limb(string name, Transform parent, Vector3 pivot, float len, float w, Vector2 uv, Material mat)
        {
            var b = new MeshBuf();
            b.Box(new Vector3(0, -len * 0.5f, 0), new Vector3(w, len, w), Quaternion.identity, uv);
            return Part(name, parent, pivot, b, mat);
        }

        static Transform Part(string name, Transform parent, Vector3 pos, MeshBuf b, Material mat)
        {
            var go = new GameObject(name) { layer = 2 };
            go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh(name);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        public void Warp(Vector3 pos)
        {
            cc.enabled = false; transform.position = pos; cc.enabled = true; vy = 0;
        }

        void Update()
        {
            if (Game.I == null || !Game.I.Ready || Game.I.MapOpen) return;
            float dt = Time.deltaTime;
            Vector2 mv = In.Move;
            Vector3 dir = Quaternion.Euler(0, Game.I.Cam.yaw, 0) * new Vector3(mv.x, 0, mv.y);
            Swimming = transform.position.y < -1.2f;
            float speed = Swimming ? 2.4f : In.Run ? 7.5f : 4.2f;
            if (dir.sqrMagnitude > 0.01f) yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 720f * dt);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (Swimming) vy = Mathf.Clamp((-1.3f - transform.position.y) * 4f, -2f, 2f);
            else if (cc.isGrounded) vy = In.Jump ? 5.6f : -2f;
            else vy -= 20f * dt;
            cc.Move((dir * speed + Vector3.up * vy) * dt);

            stride = Mathf.Lerp(stride, dir.magnitude * (In.Run ? 1.25f : 1f), dt * 10f);
            phase += dt * speed * 2.1f;
            float a = Mathf.Sin(phase) * 38f * stride;
            legL.localRotation = Quaternion.Euler(a, 0, 0); legR.localRotation = Quaternion.Euler(-a, 0, 0);
            armL.localRotation = Quaternion.Euler(-a * 0.8f, 0, 0); armR.localRotation = Quaternion.Euler(a * 0.8f, 0, 0);
        }
    }
}
