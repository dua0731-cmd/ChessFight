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
        /// <summary>The body it follows now (null while it flies free): a map may ask what stands between the two (R1121).</summary>
        public Transform Followed => FreeFly ? null : target;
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
        // R1123 (2-8 royal jewel workshop, a light that is ridden): a place may turn the view where the followed body is -
        // a flat direction the camera's yaw is eased towards (SteerEase per second), so a body carried along a light looks
        // where it goes (the light's polishing arms are seen coming); the mouse still turns it on top. Every PC's own camera
        // asks for its own body. Null, or a zero direction: nothing.
        public static System.Func<Vector3, Vector3> Steer;
        public static float SteerEase = 3f;
        // R786 (settings → 질주할 때 시야 넓어짐, which reached only Sword Fight's LabCamera before): whether the followed
        // body sprints (with stamina to spend), 0..1. The ragdoll side sets it (LabCamera.ShareSprint) - this assembly
        // cannot see the pawn. The view widens by SprintFov, eased like LabCamera's. Null: never.
        public static System.Func<Transform, float> SprintShare;
        // 2026-11-27 (the Pawn Rush skill test's holy sword: "클릭을 누르고 있으면 3인칭 게임에서 투사체를 던질때처럼 시점이
        // 변하며"): how far the followed body is aiming, 0..1 - the camera comes in over the shoulder (AimReach m back,
        // AimShoulder m to the right, AimFov degrees narrower), eased. The ragdoll side sets it. Null: never.
        public static System.Func<Transform, float> AimShare;
        // R1118 (the 12-18 build test: "카메라가 너무 울렁거려 ... 움직일 때마다 걸리고"): a collider the camera looks through
        // as through its own body - the other pieces' (the ragdoll side sets it: RagdollPawn.ColliderOwner, as LabCamera
        // has done since Sword Fight's crowds). In a match the pieces running behind this one stood on the camera's line
        // all race: it snapped in to each and eased back out. Null: none.
        public static System.Func<Collider, bool> LooksThrough;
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
        static void ResetStatics() { FlyKey = DefaultFlyKey; Widen = null; WidenEase = 2.5f; AimShare = null; Steer = null; SteerEase = 3f; }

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
                if (view != null && baseNear > 0f) view.nearClipPlane = baseNear;
                Fly(dt);
                return;
            }
            if (target == null) return;
            if (Steer != null)
            {
                Vector3 along = Steer(target.position);
                along.y = 0f;
                if (along.sqrMagnitude > 1e-4f)
                    yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-SteerEase * dt));
            }
            CameraSolids.Sync();   // the models' camera-only shells after the models (12-16)

            Vector3 want = target.position + Vector3.up * (lookHeight + 0.2f * aimK);
            bool cut = !initialized || (want - focus).sqrMagnitude > 64f;
            if (cut)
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
            // R1083 (12-16, the portrait gallery's hanging places: a 2.3 m niche in a 5 m wall): the aim point - head
            // high, over the shoulder - is reached from the body itself, so it stops at a wall or a low lintel instead
            // of standing inside it. Cast from inside a wall, the pull-in below found nothing and the camera went back
            // through the wall, showing the inside of the grey box.
            // R1118: each leg comes in at once and goes back out eased (as the pull-in below): cut at once by a beam or a
            // wall beside the shoulder, it no longer jumps back the frame the sphere is clear of it.
            Vector3 pivot = EasedPivot(target.position, focus, rot * Vector3.right * Mathf.Lerp(shoulder, AimShoulder, aimK), cut, dt);
            Vector3 back = rot * Vector3.back;
            // Pull in in front of walls (quickly), ease back out (slowly). The character's
            // own colliders never count, nor a moving part that only sweeps past (CameraSeeThrough), nor the other pieces.
            float reach = Mathf.Lerp(distance, setupDistance > 0f ? setupDistance : distance, fixedBlend) + Mathf.Max(0f, widened.y);
            reach = Mathf.Lerp(reach, Mathf.Min(reach, AimReach), aimK);
            float allowed = Free(pivot, back, reach, collisionRadius, targetRoot, hits);
            if (cut) shown = Mathf.Min(shown, allowed);   // a cut (a respawn, a teleport) starts in front of the wall
            shown = Mathf.Lerp(shown, allowed, 1f - Mathf.Exp((allowed < shown ? -25f : -4f) * dt));
            // Never further back than a wall close behind the aim point allows this frame (R1083): the 0.3 m least distance
            // and the eased pull-in used to put the camera inside a wall just behind it (the back of a niche). R1118: only a
            // wall that close - one further back is eased in to as before R1083 (and as LabCamera does): the hard snap to
            // every model, step edge or post the sweep grazed for a frame made the view pump ("울렁거려 ... 걸리고").
            float standBack = Mathf.Max(Mathf.Min(0.3f, allowed), shown);
            if (allowed < HardWithin) standBack = Mathf.Min(standBack, allowed);
            Vector3 at = pivot + back * standBack;
            if (FloorAt != null)
            {
                float floor = FloorAt(at);
                if (at.y < floor) at.y = floor;
            }
            transform.SetPositionAndRotation(at, rot);
            if (view != null)
            {
                if (baseNear < 0f) baseNear = view.nearClipPlane;
                view.nearClipPlane = NearFor(at, baseNear, view.fieldOfView, view.aspect, targetRoot, nearFound);
            }
        }

        float baseNear = -1f;
        readonly Collider[] nearFound = new Collider[8];

        // R1118: within this of the aim point a wall holds the camera in front of it at once (R1083's niche); further back
        // the camera eases in to it.
        const float HardWithin = 2f;
        // R1118: how fast a cut pivot leg goes back out (1/s, as the pull-out), and how far along each leg it stands now.
        const float LegEase = 4f;
        float headShare = 1f, shoulderShare = 1f;

        // Pivot (R1083) with each leg's share eased out: never further along a leg than is free this frame (so never in a
        // wall), back out at LegEase when the wall is gone.
        Vector3 EasedPivot(Vector3 body, Vector3 focus, Vector3 shoulderOffset, bool cut, float dt)
        {
            float ease = cut ? 1f : 1f - Mathf.Exp(-LegEase * dt);
            float a = LegShare(body, focus, collisionRadius, targetRoot, hits);
            headShare = a < headShare ? a : Mathf.Lerp(headShare, a, ease);
            Vector3 head = body + (focus - body) * headShare;
            float b = LegShare(head, head + shoulderOffset, collisionRadius, targetRoot, hits);
            shoulderShare = b < shoulderShare ? b : Mathf.Lerp(shoulderShare, b, ease);
            return head + shoulderOffset * shoulderShare;
        }

        // How far along from -> to (0..1) a sphere goes before a wall, stopped 5 cm short of it (as Leg).
        static float LegShare(Vector3 from, Vector3 to, float radius, Transform own, RaycastHit[] hits)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-4f) return 1f;
            float free = Free(from, d / length, length, radius, own, hits);
            return free < length ? Mathf.Clamp01((free - .05f) / length) : 1f;
        }

        // How far a sphere of `radius` goes from `from` along `dir` (unit) before a wall, up to `reach`. A collider the
        // sphere already touches at `from` is not counted, nor the followed body's own (under `own`), nor a part the
        // camera looks through (CameraSeeThrough).
        public static float Free(Vector3 from, Vector3 dir, float reach, float radius, Transform own, RaycastHit[] hits)
        {
            float allowed = reach;
            int n = Physics.SphereCastNonAlloc(from, radius, dir, hits, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f || (own != null && h.collider.transform.IsChildOf(own)) || CameraSeeThrough.Skips(h.collider)
                    || (LooksThrough != null && LooksThrough(h.collider))) continue;
                allowed = Mathf.Min(allowed, h.distance);
            }
            // 12-16 (R1072 · R1080 · R1097 · R1098 · R1083): and the camera-only shells of a map's models, which carry no
            // collider of the game's (CameraSolids, CameraShells)
            return CameraSolids.Free(from, radius, dir, allowed);
        }

        // The point the camera is pulled back from: the body -> head high (focus) -> over the shoulder, each leg stopped
        // at a wall, so it is never inside one (R1083).
        public static Vector3 Pivot(Vector3 body, Vector3 focus, Vector3 shoulderOffset, float radius, Transform own, RaycastHit[] hits)
        {
            Vector3 head = Leg(body, focus, radius, own, hits);
            return Leg(head, head + shoulderOffset, radius, own, hits);
        }

        // R1083: the near plane for an eye at `eye`. At the scene's (0.3 m, 60 degrees, 16:9) its corners are 0.46 m from
        // the eye, past the 0.2 m the pull-in keeps clear: with a wall that close, the screen's edges cut into it and the
        // inside of the grey box showed. Then the plane comes in to `close` (0.1 m: its corners 0.15 m off, inside the
        // sphere); elsewhere it stays the scene's, for the depth's precision.
        public static float NearFor(Vector3 eye, float baseNear, float fov, float aspect, Transform own, Collider[] found, float close = .1f)
        {
            float h = baseNear * Mathf.Tan(fov * .5f * Mathf.Deg2Rad), corner = Mathf.Sqrt(baseNear * baseNear + h * h * (1f + aspect * aspect));
            int n = Physics.OverlapSphereNonAlloc(eye, corner, found, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if ((own == null || !found[i].transform.IsChildOf(own)) && !CameraSeeThrough.Skips(found[i])
                    && (LooksThrough == null || !LooksThrough(found[i]))) return Mathf.Min(baseNear, close);
            return CameraSolids.Touches(eye, corner) ? Mathf.Min(baseNear, close) : baseNear;
        }

        static Vector3 Leg(Vector3 from, Vector3 to, float radius, Transform own, RaycastHit[] hits)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-4f) return to;
            d /= length;
            // 5 cm short of the wall: a sphere left touching it would start the next cast inside it, which skips it
            float free = Free(from, d, length, radius, own, hits);
            return from + d * (free < length ? Mathf.Max(0f, free - .05f) : length);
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
