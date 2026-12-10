using UnityEngine;

namespace ChessFight.Game
{
    // Third-person mouse camera for offline playtests of climbing scenes (Queen of
    // the Hill). The mouse swings it round the followed character, the wheel zooms,
    // and its view is also the aim (the grappling hook is thrown along AimForward).
    // Clicking the game view captures the mouse; Esc lets it go.
    //
    // V toggles a free-flying camera for looking round the map: WASD, Space / C up
    // and down, Shift fast. The character gets no input while it flies. Not while
    // voice chat runs: V is push to talk then (R131).
    //
    // It only knows a Transform to follow, never the character type, so it works
    // with the capsule stand-in and the ragdoll alike.
    [DefaultExecutionOrder(150)]
    public sealed class OrbitCamera : MonoBehaviour
    {
        [SerializeField] float distance = 5f;
        [SerializeField] float minDistance = 1.5f;
        [SerializeField] float maxDistance = 14f;
        [SerializeField] float minPitch = -40f;
        [SerializeField] float maxPitch = 75f;
        [SerializeField] float mouseSensitivity = 2.2f;
        [Tooltip("Aim point above the followed transform (the hips), about the top of the head.")]
        [SerializeField] float lookHeight = 0.6f;
        [Tooltip("Sideways offset over the right shoulder, so the view up a wall is not the back of the head.")]
        [SerializeField] float shoulder = 0.45f;
        [SerializeField] float followTime = 0.1f;
        [SerializeField] float heightTime = 0.25f;
        [SerializeField] float collisionRadius = 0.2f;
        [SerializeField] float flySpeed = 12f;
        [SerializeField] float flyFastSpeed = 45f;

        Transform target, targetRoot;
        float yaw, pitch = 15f, shown;
        Vector3 focus, focusVelocity;
        float heightVelocity;
        bool initialized;
        // R674, settings → 시야 범위 and 카메라 거리 (they reached only the ragdoll lab's camera, LabCamera, before):
        // the camera's own field of view is the 60° one, and the distance is taken once, on the first Follow, only
        // after the player has moved that slider (else the scene's own distance, 6 m in Pawn Rush, stays).
        Camera view;
        float baseFov = -1f;
        bool distanceTaken;
        readonly RaycastHit[] hits = new RaycastHit[16];

        public bool FreeFly { get; private set; }
        public float Yaw => yaw;
        // R442 (승규 11-05): the lowest the following camera may go at a point - over water: its surface is drawn from
        // above only, so from under it the sky showed through where a piece had fallen in. The gameplay side sets it
        // (WaterZone); null or -infinity, no floor. Not for the free camera.
        public static System.Func<Vector3, float> FloorAt;
        // R710 (승규 11-18): a place may widen the view where the followed body is - x = degrees more field of view,
        // y = metres further back - the Royal Library from its portal to the typewriter. Every PC's own camera asks for
        // its own body, so every player sees it; eased in and out. Null: nothing.
        public static System.Func<Vector3, Vector2> Widen;
        // R880: how fast the widening is eased (1/s; 2.5 as before). The practice yard's eagle sets it quicker while it
        // is ridden (a catch's close look is over in half a second) and back.
        public static float WidenEase = 2.5f;
        Vector2 widened;
        // R786 (settings → 질주할 때 시야 넓어짐, which reached only Sword Fight's LabCamera before): whether the followed
        // body sprints (with stamina to spend), 0..1. The ragdoll side sets it (LabCamera.ShareSprint) - this assembly
        // cannot see the pawn. The view widens by SprintFov, eased like LabCamera's. Null: never.
        public static System.Func<Transform, float> SprintShare;
        // 2026-11-27 (the Pawn Rush skill test's holy sword: "클릭을 누르고 있으면 3인칭 게임에서 투사체를 던질때처럼 시점이
        // 변하며"): how far the followed body is aiming, 0..1 - the camera comes in over the shoulder (AimReach m back,
        // AimShoulder m to the right, AimFov degrees narrower), eased. The ragdoll side sets it. Null: never.
        public static System.Func<Transform, float> AimShare;
        const float AimReach = 2.3f, AimShoulder = 0.85f, AimFov = 10f;
        float aimK;
        const float SprintFov = 8f;
        float sprintKick;
        float fixedBlend, setupDistance = -1f;
        // The key that toggles the free camera (승규 님's test scene flies with F2 itself: None). R529: F4 (the ragdoll lab's
        // free camera key too); F1 flies the pawn itself now (DevCheats, user 11-09 "f1키 자유카메라에서 캐릭터 비행으로").
        public const KeyCode DefaultFlyKey = KeyCode.F4;
        public static KeyCode FlyKey = DefaultFlyKey;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { FlyKey = DefaultFlyKey; Widen = null; WidenEase = 2.5f; AimShare = null; }

        // Fly from a given place and view (the test scene's look over the whole map).
        public void FlyAt(Vector3 position, float yawDegrees, float pitchDegrees)
        {
            FreeFly = true;
            yaw = yawDegrees;
            pitch = Mathf.Clamp(pitchDegrees, -85f, 85f);
            transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
        }

        public void StopFly()
        {
            FreeFly = false;
            initialized = false;
        }

        // Where the player aims: along the view, pitch included.
        public Vector3 AimForward => FreeFly ? transform.forward : Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
        public Vector3 FlatForward => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        public Vector3 FlatRight => Quaternion.Euler(0f, yaw, 0f) * Vector3.right;

        // What to follow, and the root whose colliders never block the view (the
        // character's own body parts). Facing sets the starting yaw.
        public void Follow(Transform what, Transform ownRoot, Vector3 facing)
        {
            target = what;
            targetRoot = ownRoot;
            facing.y = 0f;
            if (facing.sqrMagnitude > 1e-4f) yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            initialized = false;
            if (!distanceTaken && GameSettings.Has("camdist"))
                distance = Mathf.Clamp(GameSettings.CameraDistance, minDistance, maxDistance);
            distanceTaken = true;
            if (setupDistance < 0f) setupDistance = distance;
        }

        // Settings → 화면 → 시야 범위, relative to the default 60° so a camera set up otherwise keeps its offset.
        void ApplyFov()
        {
            if (view == null && !TryGetComponent(out view)) return;
            if (baseFov < 0f) baseFov = view.fieldOfView;
            view.fieldOfView = Mathf.Clamp(baseFov + GameSettings.Fov - 60f + widened.x + sprintKick - AimFov * aimK, 20f, 120f);
        }

        // R997: the numbers the Pawn Rush round (PawnRush_Round.unity) saves on its camera - 6 m back, out to 16 m; every
        // other number there is this class's default. The Pawn Rush skill test bed's camera takes them before its first
        // Follow, so the test plays with the match's camera. Change them together with that scene's.
        public void UseRoundNumbers()
        {
            distance = 6f;
            maxDistance = 16f;
        }

        // A teleport: cut to the new place instead of swooping there.
        public void Cut() => initialized = false;

        void Update()
        {
            try
            {
                // Esc frees the mouse, unless the scene has the in-game menu (R148): then the menu takes it.
                if (Input.GetKeyDown(KeyCode.Escape) && !GameMenu.Installed) Cursor.lockState = CursorLockMode.None;
                // Not while the match sheet holds the mouse (R131): its clicks are its own.
                else if (Cursor.lockState != CursorLockMode.Locked && Application.isFocused && !GameSettings.PointerTaken
                         && (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)))
                    Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
                // The free camera (승규 10-22 on F1; was V, which push-to-talk took over in R131; F4 since R529).
                if (FlyKey != KeyCode.None && Input.GetKeyDown(FlyKey))
                {
                    FreeFly = !FreeFly;
                    if (!FreeFly) initialized = false;
                }
            }
            catch (System.InvalidOperationException) { }
        }

        void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            var widenTo = Widen != null && target != null && !FreeFly ? Widen(target.position) : Vector2.zero;
            widened = Vector2.Lerp(widened, widenTo, 1f - Mathf.Exp(-WidenEase * dt));
            // R710 (승규 "마우스 스크롤로 조절 못하게"): in a widened place the wheel does nothing and the camera stands at
            // the distance it was set up with (the scene's, or the settings' 카메라 거리) plus the place's - the same for
            // every player, whatever they had scrolled to before; it eases back to their own after.
            bool fixedDistance = widenTo != Vector2.zero;
            fixedBlend = Mathf.MoveTowards(fixedBlend, fixedDistance ? 1f : 0f, dt / .4f);
            float sprint = SprintShare != null && target != null && !FreeFly ? Mathf.Clamp01(SprintShare(target)) : 0f;
            sprintKick = Mathf.Lerp(sprintKick, SprintFov * GameSettings.SprintFovScale * sprint, 1f - Mathf.Exp(-3f * dt));
            float aimWant = AimShare != null && target != null && !FreeFly ? Mathf.Clamp01(AimShare(target)) : 0f;
            aimK = Mathf.Lerp(aimK, aimWant, 1f - Mathf.Exp(-10f * dt));
            ApplyFov();
            bool look = Cursor.lockState == CursorLockMode.Locked;
            if (look)
            {
                yaw += GameSettings.LookX * mouseSensitivity;
                pitch = Mathf.Clamp(pitch - GameSettings.LookY * mouseSensitivity, FreeFly ? -85f : minPitch, FreeFly ? 85f : maxPitch);
                float wheel = Input.mouseScrollDelta.y;
                if (!FreeFly && !fixedDistance && Mathf.Abs(wheel) > 0.01f)
                    distance = Mathf.Clamp(distance * Mathf.Pow(0.88f, wheel), minDistance, maxDistance);
            }
            if (FreeFly)
            {
                Fly(dt);
                return;
            }
            if (target == null) return;

            Vector3 want = target.position + Vector3.up * (lookHeight + 0.2f * aimK);
            if (!initialized || (want - focus).sqrMagnitude > 64f)
            {
                focus = want;
                focusVelocity = Vector3.zero;
                heightVelocity = 0f;
                shown = distance;
                initialized = true;
            }
            Vector3 flat = Vector3.SmoothDamp(new Vector3(focus.x, 0f, focus.z), new Vector3(want.x, 0f, want.z),
                ref focusVelocity, followTime, Mathf.Infinity, dt);
            float y = Mathf.SmoothDamp(focus.y, want.y, ref heightVelocity, heightTime, Mathf.Infinity, dt);
            focus = new Vector3(flat.x, y, flat.z);

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = focus + rot * Vector3.right * Mathf.Lerp(shoulder, AimShoulder, aimK);
            Vector3 back = rot * Vector3.back;
            // Pull in in front of walls (quickly), ease back out (slowly). The character's
            // own colliders never count, nor a moving part that only sweeps past (CameraSeeThrough).
            float reach = Mathf.Lerp(distance, setupDistance > 0f ? setupDistance : distance, fixedBlend) + Mathf.Max(0f, widened.y);
            reach = Mathf.Lerp(reach, Mathf.Min(reach, AimReach), aimK);
            float allowed = reach;
            int n = Physics.SphereCastNonAlloc(pivot, collisionRadius, back, hits, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f || (targetRoot != null && h.collider.transform.IsChildOf(targetRoot)) || CameraSeeThrough.Skips(h.collider)) continue;
                allowed = Mathf.Min(allowed, h.distance);
            }
            shown = Mathf.Lerp(shown, allowed, 1f - Mathf.Exp((allowed < shown ? -25f : -4f) * dt));
            Vector3 at = pivot + back * Mathf.Max(0.3f, shown);
            if (FloorAt != null)
            {
                float floor = FloorAt(at);
                if (at.y < floor) at.y = floor;
            }
            transform.SetPositionAndRotation(at, rot);
        }

        void Fly(float dt)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 move = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) move += Vector3.forward;
            if (Input.GetKey(KeyCode.S)) move += Vector3.back;
            if (Input.GetKey(KeyCode.D)) move += Vector3.right;
            if (Input.GetKey(KeyCode.A)) move += Vector3.left;
            Vector3 world = rot * move;
            if (Input.GetKey(KeyCode.Space)) world += Vector3.up;
            if (Input.GetKey(KeyCode.C)) world += Vector3.down;
            float speed = Input.GetKey(KeyCode.LeftShift) ? flyFastSpeed : flySpeed;
            transform.SetPositionAndRotation(transform.position + world * (speed * dt), rot);
        }
    }
}
