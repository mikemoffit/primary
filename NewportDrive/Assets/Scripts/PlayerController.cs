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
        Animator anim;
        Transform model;
        string clip = "";
        bool crouched, strolling;
        float airTime;

        public static PlayerController Create(Material mat)
        {
            var go = new GameObject("Player") { layer = 2 };
            var p = go.AddComponent<PlayerController>();
            p.cc = go.AddComponent<CharacterController>();
            p.cc.height = 1.8f; p.cc.radius = 0.32f; p.cc.center = new Vector3(0, 0.9f, 0); p.cc.stepOffset = 0.4f; p.cc.slopeLimit = 50f;
            // a rigged character in Resources/Player replaces the block figure (see Newport > Build player prefab)
            var prefab = Resources.Load<GameObject>("Player/Character");
            if (prefab != null)
            {
                var model = Instantiate(prefab, go.transform, false);
                model.name = "Model";
                model.transform.localRotation = Quaternion.Euler(0, 180f, 0);     // the rig faces -Z
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
                p.model = model.transform;
                p.anim = model.GetComponentInChildren<Animator>();
                if (p.anim != null) { p.anim.applyRootMotion = false; p.anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
                return p;
            }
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

        System.Collections.IEnumerator Start()
        {
            if (model == null) yield break;
            // the rig's origin is not at the feet: once the first pose is in, stand the model on the ground
            yield return null; yield return null;
            bool any = false; Bounds b = new Bounds();
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; }
            if (any) model.localPosition += Vector3.up * (transform.position.y - b.min.y);
        }

        void Play(string state, float fade, float speed)
        {
            anim.speed = speed;
            if (clip == state) return;
            clip = state;
            anim.CrossFadeInFixedTime(state, fade);
        }

        public void Warp(Vector3 pos)
        {
            cc.enabled = false; transform.position = pos; cc.enabled = true; vy = 0;
        }

        void Update()
        {
            if (Game.I == null || !Game.I.Ready || Game.I.MapOpen || FollowCamera.InIntro) return;
            float dt = Time.deltaTime;
            Vector2 mv = In.Move;
            Vector3 dir = Quaternion.Euler(0, Game.I.Cam.yaw, 0) * new Vector3(mv.x, 0, mv.y);
            Swimming = transform.position.y < -1.2f;
            if (In.Crouch) crouched = !crouched;
            if (In.WalkToggle) strolling = !strolling;
            if (Swimming || In.Run) crouched = false;
            float speed = Swimming ? 2.4f : crouched ? 1.5f : In.Run ? 7.5f : strolling ? 1.7f : 4.2f;
            if (dir.sqrMagnitude > 0.01f) yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 720f * dt);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (Swimming) vy = Mathf.Clamp((-1.3f - transform.position.y) * 4f, -2f, 2f);
            else if (cc.isGrounded)
            {
                vy = In.Jump ? 5.6f : -2f;
                if (vy > 0) { crouched = false; Play(dir.sqrMagnitude > 0.01f ? "JumpRunning" : "Jump", 0.08f, 1f); airTime = 0.01f; }
            }
            else vy -= 20f * dt;
            cc.Move((dir * speed + Vector3.up * vy) * dt);

            if (anim != null)
            {
                bool moving = dir.sqrMagnitude > 0.01f;
                airTime = cc.isGrounded || Swimming ? (airTime > 0 && airTime < 0.25f && vy > 0 ? airTime + dt : 0) : airTime + dt;
                if (airTime <= 0)
                {
                    if (crouched) Play(moving ? "CrouchWalk" : "CrouchIdle", 0.2f, 1f);
                    else if (!moving) Play("Idle", 0.2f, 1f);
                    else if (Swimming || strolling && !In.Run) Play("Walk", 0.2f, 1f);
                    else Play("Run", 0.15f, In.Run ? 1.35f : 0.9f);
                }
                return;
            }
            stride = Mathf.Lerp(stride, dir.magnitude * (In.Run ? 1.25f : 1f), dt * 10f);
            phase += dt * speed * 2.1f;
            float a = Mathf.Sin(phase) * 38f * stride;
            legL.localRotation = Quaternion.Euler(a, 0, 0); legR.localRotation = Quaternion.Euler(-a, 0, 0);
            armL.localRotation = Quaternion.Euler(-a * 0.8f, 0, 0); armR.localRotation = Quaternion.Euler(a * 0.8f, 0, 0);
        }
    }
}
