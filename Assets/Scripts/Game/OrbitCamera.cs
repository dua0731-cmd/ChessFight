using UnityEngine;
using UnityEngine.Rendering;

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
        /// <summary>Where it was pulled back from this frame: the aim point, as far as the way to it is free (for the editor's checks and films).</summary>
        public Vector3 PulledFrom { get; private set; }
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
        // R1259 (폰 러쉬 추가판, the giant pawn): the same asked of the body itself - one many times its size is followed from farther off
        // (GiantPawnBody) - and how far back its camera may stand: aim point, the way back, the reach. Null: nothing.
        public static System.Func<Transform, Vector2> BodyWiden;
        public static System.Func<Transform, Vector3, Vector3, float, float> Within;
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
        // R1127 (12-20, the user's recording of the portrait gallery's stairs and its climbing net: "벽에 따른 줌 인, 줌 아웃과
        // 벽타기 시 카메라 틸 업, 틸 다운이 매끄럽지 못해"): a steady point to follow for a body, and whether it climbs. The
        // followed transform is a ragdoll's hips, which bob on every stride and jerk on every pull up a wall; the camera
        // carried all of it into the view. The ragdoll side sets both (LabCamera: RagdollPawn.CameraPoint - the body's
        // centre of mass, standing height over the floor - and RagdollPawn.Climbing). Null, or a null answer: the
        // transform itself, as before.
        public static System.Func<Transform, Vector3?> SteadyPoint;
        public static System.Func<Transform, bool> Climbs;
        // Only the camera following a rook that is building needs a view over its parapet.
        public static System.Func<Transform, bool> BuildingWall;
        // R1252: the followed body's own skill stands the camera back - x degrees wider, y metres further back, z metres higher -
        // to see the whole of what it holds (the queen's sword as tall as a tower). Eased. Null, or zero: nothing. (R1259: metres below
        // zero: that much nearer, never nearer than half the way - a wide lens at a rush, with the body as big in it as before.)
        public static System.Func<Transform, Vector3> StandBack;
        Vector3 stood;
        // The mouse wheel is a skill's now, not the camera's (R1227, the user 12-29: "휠 밧줄은 하면 카메라가 움직이는 데"): the
        // followed bishop's rope. LabCamera had this rule for itself only, so in a match the wheel zoomed. Null: never.
        public static System.Func<Transform, bool> WheelTaken;
        // R1251: a view of its own for the followed body (the bishop's prayer looks down on the enemies from the sky): the eye goes there
        // and back in one glide, the player's own aim (yaw, pitch) runs on untouched. Null, or a null answer: behind the body as ever.
        public static System.Func<Transform, float, (Vector3 at, Quaternion look)?> Overlook;
        const float OverlookTime = 0.4f;
        float overK;
        Vector3 overAt;
        Quaternion overLook;
        /// <summary>R1250: the two mouse buttons slam an enemy on the rope left and right now: a controller's triggers go by their sides.</summary>
        public static System.Func<Transform, bool> SidesTaken;
        /// <summary>Someone else's piece is only watched (a spectator): the wheel stays the camera's.</summary>
        public bool Watching { get; set; }
        const float WheelRest = 0.3f;   // a turn still going as the skill ends does not run on into the zoom
        float wheelFreeAt;
        float wallView;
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
        static void ResetStatics() { FlyKey = DefaultFlyKey; Overlook = null; Widen = null; WidenEase = 2.5f; AimShare = null; Steer = null; SteerEase = 3f; puttingBack = null; }

        // R1127 ⑦: `body` will be put back somewhere else in so many seconds (a kill volume has it): a camera that follows it stays
        // up where it is until then (CameraFall).
        static event System.Action<Transform, float> puttingBack;
        public static void PutBackSoon(Transform body, float seconds) => puttingBack?.Invoke(body, seconds);

        void OnPutBack(Transform body, float seconds)
        {
            if (body != null && body == target) fall.PutBack(seconds);
        }

        void OnEnable()
        {
            puttingBack += OnPutBack;
            RenderPipelineManager.beginCameraRendering += HideOwnBody;
            RenderPipelineManager.endCameraRendering += ShowOwnBody;
        }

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
            view.fieldOfView = Mathf.Clamp(baseFov + GameSettings.Fov - 60f + widened.x + stood.x + sprintKick - AimFov * aimK, 20f, 120f);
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
                if (LegacyKeys.Down(KeyCode.Escape) && !GameMenu.Installed) Cursor.lockState = CursorLockMode.None;
                // Not while the match sheet holds the mouse (R131): its clicks are its own.
                else if (Cursor.lockState != CursorLockMode.Locked && Application.isFocused && !GameSettings.PointerTaken)
                {
                    GamePad.GameWaits();   // R1233: whatever the controller does takes the mouse too; it does not point here
                    if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || GamePad.Stirred) Cursor.lockState = CursorLockMode.Locked;
                }
                Cursor.visible = Cursor.lockState != CursorLockMode.Locked && !PadFocus.Active;
                // The free camera (승규 10-22 on F1; was V, which push-to-talk took over in R131; F4 since R529).
                // R1183: test builds only (a released online match seen from anywhere is a wall hack).
                if (FlyKey != KeyCode.None && ChessFight.Network.TestSwitch.Allowed(Debug.isDebugBuild) && Input.GetKeyDown(FlyKey))
                {
                    FreeFly = !FreeFly;
                    if (!FreeFly) initialized = false;
                }
            }
            catch (System.InvalidOperationException) { }
        }

        void OnDisable()
        {
            puttingBack -= OnPutBack;
            RenderPipelineManager.beginCameraRendering -= HideOwnBody;
            RenderPipelineManager.endCameraRendering -= ShowOwnBody;
            ShowOwnBody(default, null);
            fade?.Clear();
            bodyClose = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void OnDestroy()
        {
            silhouette?.Dispose();
            silhouette = null;
            fade?.Dispose();
            fade = null;
        }

        void LateUpdate()
        {
            // (a film steps the game by a fixed time a picture, however long that picture takes: BotRunFilm. In the game captureDeltaTime is 0.)
            float dt = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;
            var widenTo = Widen != null && target != null && !FreeFly ? Widen(target.position) : Vector2.zero;
            var bodyWide = BodyWiden != null && target != null && !FreeFly ? BodyWiden(target) : Vector2.zero;
            widenTo += bodyWide;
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
            stood = Vector3.Lerp(stood, StandBack != null && target != null && !FreeFly ? StandBack(target) : Vector3.zero, 1f - Mathf.Exp(-3.5f * dt));
            ApplyFov();
            bool look = Cursor.lockState == CursorLockMode.Locked;
            if (look)
            {
                yaw += GameSettings.LookX * mouseSensitivity;
                pitch = Mathf.Clamp(pitch - GameSettings.LookY * mouseSensitivity, FreeFly ? -85f : minPitch, FreeFly ? 85f : maxPitch);
                float wheel = Input.mouseScrollDelta.y;
                bool turned = Mathf.Abs(wheel) > 0.01f;
                if (!Watching && WheelTaken != null && target != null && WheelTaken(target))
                {
                    wheelFreeAt = Time.unscaledTime + WheelRest;
                    GamePad.TakeReel();
                }
                if (!Watching && SidesTaken != null && target != null && SidesTaken(target)) GamePad.TakeSides();
                bool skills = Time.unscaledTime < wheelFreeAt;
                if (skills && turned) wheelFreeAt = Time.unscaledTime + WheelRest;
                if (!FreeFly && !fixedDistance && !skills && turned)
                    distance = Mathf.Clamp(distance * Mathf.Pow(0.88f, wheel), minDistance, maxDistance);
            }
            if (FreeFly)
            {
                bodyClose = false;
                if (view != null && baseNear > 0f) view.nearClipPlane = baseNear;
                Fly(dt);
                fade?.Clear();
                return;
            }
            if (target == null) { fade?.Clear(); return; }
            if (Steer != null)
            {
                Vector3 along = Steer(target.position);
                along.y = 0f;
                if (along.sqrMagnitude > 1e-4f)
                    yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-SteerEase * dt));
            }
            CameraSolids.Sync();   // the models' camera-only shells after the models (12-16)

            // R1127: the body's steady point (centre of mass, standing height), not the hips' own bob and sway.
            Vector3? steady = SteadyPoint != null ? SteadyPoint(target) : null;
            bool building = BuildingWall != null && BuildingWall(target);
            Vector3 body = steady ?? target.position;
            // R1258: the camera goes with the size its piece is drawn at (CameraBody; 1 outside 폰 러쉬 추가판).
            float turnUp = size.Frame(target, !initialized, dt), big = size.Size;
            if (turnUp != 0f) pitch = Mathf.Clamp(pitch + turnUp, minPitch, maxPitch);
            CameraSight.Size = big;
            Vector3 want = body + Vector3.up * (size.Up(lookHeight + 0.2f * aimK) + stood.z);
            // (R1127 ⑦: a piece that falls further than that is looked after from where the camera is, and come down to)
            bool under = initialized && !fall.Moved(body) && fall.LandedUnder;
            bool cut = !initialized || under || fall.Moved(body) || (!fall.Active && (want - focus).sqrMagnitude > 64f);
            wallView = cut ? (building ? 1f : 0f) : Mathf.MoveTowards(wallView, building ? 1f : 0f, dt / 0.18f);
            if (cut)
            {
                focus = want;
                focusVelocity = Vector3.zero;
                heightVelocity = 0f;
                shown = held = distance * big;
                heldVelocity = shownVelocity = 0f;
                holdLeft = 0f;
                lensTime = 0f;
                lensIn = false;
                hideTime = 0f;
                initialized = true;
            }
            // R1127: on a wall the body goes up in pulls (a hand, a lift, a hand): the height follows more softly then, so
            // the view rises steadily instead of in steps; eased in and out so letting go is not a jolt either.
            bool climbs = Climbs != null && Climbs(target);
            climbK = Mathf.MoveTowards(climbK, climbs ? 1f : 0f, dt / .35f);
            float riseTime = Mathf.Lerp(heightTime, ClimbHeightTime, climbK);
            // R1127 ⑦: while the piece falls off the floor the camera is over, the aim point does not go down after it (CameraFall).
            fall.Frame(body, aimPoint, focus.y, heightVelocity, riseTime, want.y, transform.position, climbs, cut, targetRoot, hits, dt);
            Vector3 flat = Vector3.SmoothDamp(new Vector3(focus.x, 0f, focus.z), new Vector3(want.x, 0f, want.z),
                ref focusVelocity, building ? .04f : followTime * (1f + .6f * climbK), Mathf.Infinity, dt);
            float y = Mathf.SmoothDamp(focus.y, Mathf.Max(want.y, fall.Lowest), ref heightVelocity, riseTime, Mathf.Infinity, dt);
            focus = new Vector3(flat.x, y, flat.z);

            // Tilt the view only. Keep the player's aim, heading and preferred pitch for the return.
            float viewPitch = Mathf.Lerp(pitch, Mathf.Max(54f, pitch), Mathf.SmoothStep(0f, 1f, wallView));
            Quaternion rot = Quaternion.Euler(viewPitch, yaw, 0f);
            // R1083 (12-16, the portrait gallery's hanging places: a 2.3 m niche in a 5 m wall): the aim point - head
            // high, over the shoulder - is reached from the body itself, so it stops at a wall or a low lintel instead
            // of standing inside it. Cast from inside a wall, the pull-in below found nothing and the camera went back
            // through the wall, showing the inside of the grey box.
            // R1118: each leg comes in at once and goes back out eased (as the pull-in below): cut at once by a beam or a
            // wall beside the shoulder, it no longer jumps back the frame the sphere is clear of it.
            Vector3 back = rot * Vector3.back, aimWas = aimPoint, pivotWas = PulledFrom;
            float shoulderWas = shoulderShare;
            Vector3 pivot = EasedPivot(body, focus, rot * Vector3.right * (Mathf.Lerp(shoulder, AimShoulder, aimK) * big), cut, dt);
            // R1127 ⑦: the camera does not go along with a falling piece where its eye would be in something: it stops where it was and
            // lets the piece fall on (not one that flies on). Nor down to one that has landed under something (CameraFall.Apart).
            if ((fall.Falling || fall.Apart) && !fall.Behind && !Stands(pivot, pivot + back * shown) && Stands(pivotWas, pivotWas + back * shown))
            {
                pivot = pivotWas;
                shoulderShare = shoulderWas;
                focus = aimPoint = aimedAt = aimWas;
                focusVelocity = Vector3.zero;
                heightVelocity = 0f;
                fall.Stop(aimWas.y);
            }
            PulledFrom = pivot;
            // Pull in in front of walls (quickly), ease back out (slowly). The character's
            // own colliders never count, nor a moving part that only sweeps past (CameraSeeThrough), nor the other pieces.
            float reach = (Mathf.Lerp(distance, setupDistance > 0f ? setupDistance : distance, fixedBlend) + Mathf.Max(0f, widened.y)) * big;
            reach += Mathf.Max(-0.5f * reach, stood.y);
            reach = Mathf.Lerp(reach, Mathf.Min(reach, AimReach * big), aimK);
            if (Within != null) reach = Within(target, pivot, back, reach);
            // R1127 ②: thin things standing free (a post, a rail, a rung, a frame's bar) are looked past by the sweep
            // (CameraThin); it stops at walls only.
            CameraThin.Begin();
            float safe = Free(pivot, back, reach, collisionRadius, targetRoot, hits);
            float thin = CameraThin.End(safe);
            // The wheel and the aim's close look come in at once.
            if (held > reach) held = reach;
            // R1127 ③ ("플레이어 캐릭터가 어느정도 보인다면 굳이 줌인으로 장애물과 캐릭터 안쪽으로 카메라를 이동시키지 않아도
            // 괜찮아"): past that wall, as far out as the eye stands in the clear and sees enough of the piece (CameraSight).
            // Else in front of the wall, as before. R1127 ⑤ ("컷오프가 되는 기준을 명확히 해야 해"): seen counts what is seen
            // in plain view or behind obstacles only (⑥: as the piece's silhouette, CameraSilhouette) - a point hidden only
            // by obstacles (a column, a crate row, a shelf, a railing, a device) is seen, one hidden by a wall, a slab or the
            // floor is not. So obstacles never bring the camera in, and a wall over the piece's middle does, from the
            // start; and a wall off the boom (or seen through a part the sweep passes) brings it in too.
            Vector3 right = rot * Vector3.right;
            // R1127 ⑦: not while it falls - what the piece has just left hides it then, and the camera would go after it - nor while
            // something is between the aim point and a piece that has landed.
            float allowed = !fall.Falling && !fall.Apart ? CameraSight.Farthest(pivot, back, safe, reach, collisionRadius, body, right, cut ? -1f : held, targetRoot, nearFound)
                : held <= safe ? safe : Waiting(pivot, back, safe, reach);
            allowed = fall.Out(body, pivot, back, allowed, eyeWas, targetRoot, hits);
            float swept = allowed;
            // The lens does not come to rest in a thin thing it looked past: resting in one for LensRest, the camera
            // stands just in front of it (that thing is its wall then), until the place it would rest at has been clear
            // of it for a while. Passing one on the move changes nothing. (Only in front of the sweep's wall: a spot past
            // it is in the clear already.)
            bool resting = allowed <= safe && LensIn(pivot, back, allowed, thin, targetRoot, nearFound);
            lensTime = resting ? Mathf.Min(lensTime + dt, LensRest + LensKeep) : Mathf.Max(0f, lensTime - dt);
            if (resting) lensCap = LensCap(allowed, thin);
            if (lensTime >= LensRest) lensIn = true;
            else if (lensTime <= 0f) lensIn = false;
            if (lensIn && allowed <= safe) allowed = Mathf.Min(allowed, lensCap);
            // A way that is shorter for one frame only (a part flying across the boom, a shell a frame behind its model)
            // is not come in for: the frame before must agree. Not for a wall at the aim point, nor after a cut.
            float calm = cut || allowed < HardWithin ? allowed : Mathf.Max(allowed, Mathf.Min(lastAllowed, held));
            lastAllowed = allowed;
            // R1127 ("벽에 따른 줌 인, 줌 아웃 ... 매끄럽지 못해"). The distance the camera may stand at is held (`held`): it
            // comes in with the wall at once, and goes back out only after the way has been clear for HoldOut, then
            // smoothly (OutTime). Before, every post, step edge, banister or stair tread the sweep met for a frame pulled
            // the view in and let it straight back out at 4/s - in the gallery's stairwells and narrow passages that was
            // a zoom in and out every few steps.
            if (cut) { shown = Mathf.Min(shown, allowed); held = allowed; holdLeft = HoldOut; }
            if (calm < held)
            {
                // R1127 ③: in for the view alone - the eye where it stands is still in the clear, only the piece went out
                // of sight - after HideGrace of it (R1127 ⑤: what goes by now is seen as the silhouette (⑥); only a wall's
                // edge is waited out). In for the eye's sake (it would be in something) at once.
                bool forView = !cut && CameraSight.Clear(pivot, pivot + back * held, collisionRadius, targetRoot, nearFound);
                hideTime = forView ? hideTime + dt : HideGrace;
                if (hideTime >= HideGrace) { held = calm; heldVelocity = 0f; holdLeft = HoldOut; hideTime = 0f; }
            }
            else
            {
                hideTime = 0f;
                // R1127 ⑦: still on its way in to a piece that has landed, and the way is clear again (it has run on from under the
                // ledge): the camera stops there.
                if (fall.Settling && held < shown) held = Mathf.Min(shown, calm);
                if (size.Grew > 1f && holdLeft <= 0f) held = Mathf.Min(held * size.Grew, calm);   // R1258: out with its size
                if (holdLeft > 0f) holdLeft -= dt;
                else held = Mathf.SmoothDamp(held, calm, ref heldVelocity, OutTime, OutSpeed, dt);
            }
            // R1259: a body that grows many times bigger is made room for at once.
            if (bodyWide.y > 0f && !cut) { held = Mathf.MoveTowards(Mathf.Min(Mathf.Max(held, 0f), reach), reach, 24f * dt); heldVelocity = 0f; }
            // R1127 ⑦: a wall that is about to come between is come in for beforehand (CameraForesight), at the pace the time
            // left asks for. `held` goes in with the camera then, so if the wall does not come after all (the player turned
            // back), it goes out again from where it is.
            bool coming = foresight.Coming(pivot, body, focusVelocity, yaw, viewPitch, held, reach, collisionRadius, targetRoot, hits, nearFound,
                                           cut, fall.Falling || fall.Apart, dt, out float soon, out float within) && soon < held;
            float to = coming ? soon : held, before = shown;
            // The camera comes in to it quickly but eased, no longer cut to it whenever the wall was within 2 m of the aim
            // point (R1118): a cut from 6 m to 1.5 m in one frame was the jolt. R1127 ⑦: softly from the start too (InTime;
            // it was a share of the way each frame, most of it in the first). And to a piece that has landed at its own pace, whatever
            // the look ahead asks for: the ledge it has just come down from hides it at once, no time is left, and the look ahead's
            // quickest pace took the view from 6 m to 1.2 m in a quarter of a second - and back out when the piece ran on.
            if (to < shown) shown = Mathf.SmoothDamp(shown, to, ref shownVelocity,
                                                     fall.Settling ? InSettling : coming ? Mathf.Clamp(within * .5f, InLeast, InMost) : InTime, Mathf.Infinity, dt);
            else if (!coming) { shown = held; shownVelocity = 0f; }
            if (coming) { held = Mathf.Min(held, Mathf.Max(shown, soon)); heldVelocity = 0f; holdLeft = Mathf.Max(holdLeft, HoldSoon); }
            float standBack = Mathf.Max(Mathf.Min(0.3f, allowed), shown);
            // R1127 ②③: it stands at the wall at once only where easing would show: the eye where it stands is lost - within
            // EyeClear of something (its near plane in the wall shows the inside of the model) or inside something
            // (Lost). Else it eases in. So does the step in front of a thin thing the lens would rest in (`swept`: the
            // answer before that step).
            // R1127 ⑦: and not for the view's sake any more - a wall right at the aim point (HardWithin) or a piece of which
            // nothing is shown, the eye still in the clear. The piece is seen as its silhouette meanwhile (⑥), and those cuts were
            // what was left of the zoom: a fall past a floor's edge took the view from 6 m to 1.2 m in a frame or two.
            // (`over`: on its way forward to a piece that has landed the eye goes on level over the floor that piece has left.)
            Vector3 over = Vector3.up * fall.Lift(body, pivot + back * standBack, eyeWas, targetRoot, hits, dt);
            if ((allowed < HardWithin || (held < standBack && swept < standBack))
                && Lost(pivot, pivot + back * standBack + over, body, right))
            {
                over = Vector3.zero;
                fall.Lower();
                // R1127 ⑦: only as far in as the eye is clear again, not all the way to `allowed`: past a rail or a post it goes on easing
                // in from there (it met a stair's rail on its way to a piece that had landed: 1.9 m in a frame). In front of a wall
                // the two are the same.
                float clear = Mathf.Min(standBack, allowed);
                for (float d = standBack - ClearStep; d > clear; d -= ClearStep)
                    if (!Lost(pivot, pivot + back * d, body, right)) clear = d;
                shown = standBack = clear;
                shownVelocity = Mathf.Clamp((shown - before) / Mathf.Max(dt, 1e-4f), -10f, 0f);
                if (allowed < held) { held = allowed; heldVelocity = 0f; holdLeft = HoldOut; }
            }
            Vector3 at = pivot + back * standBack + over;
            if (FloorAt != null)
            {
                float floor = FloorAt(at);
                if (at.y < floor) at.y = floor;
            }
            // R1127 ⑦: to a piece that has landed under something the eye goes over in one flight, as long as the straight way from where
            // it stood is open. Every other cut is one.
            if (cut)
            {
                flight = under && CameraSight.Open(eyeWas, at, targetRoot) ? eyeWas - at : Vector3.zero;
                flightVelocity = Vector3.zero;
                if (flight == Vector3.zero) tilt = tiltVelocity = 0f;
            }
            else if (flight != Vector3.zero)
            {
                flight = Vector3.SmoothDamp(flight, Vector3.zero, ref flightVelocity, FlightTime, Mathf.Infinity, dt);
                if (flight.sqrMagnitude < 1e-4f || !CameraSight.Open(eyeWas, at + flight, targetRoot)) flight = Vector3.zero;
            }
            at += flight;
            // R1127 ⑦: the view alone turns down after a piece that falls away under the picture (the aim stays the player's; while it is
            // aiming, the view does too).
            float tilted = fall.Active ? Mathf.Max(0f, Under(at, body) - viewPitch - KeepShare * Fov) * Mathf.Clamp01((pivot.y - size.Up(lookHeight) - body.y) / TiltFull) : 0f;
            tilted = Mathf.Min(tilted, Mathf.Max(0f, TiltMost - viewPitch)) * (1f - aimK);
            float ahead = cut ? 0f : Mathf.Clamp((tilted - tiltedWas) / Mathf.Max(dt, 1e-4f) * TiltTime - TiltLag, 0f, TiltAhead);
            tiltedWas = tilted;
            tilt = Mathf.SmoothDamp(tilt, tilted + ahead, ref tiltVelocity, TiltTime, Mathf.Infinity, dt);
            sound = !cut && !Touching(at, EyeClear, targetRoot, nearFound) && !In(pivot, at);
            eyeWas = at;
            transform.SetPositionAndRotation(at, Quaternion.Euler(viewPitch + tilt, yaw, 0f));
            // R1251: up into the sky and back (Overlook).
            var over2 = Overlook != null && target != null ? Overlook(target, yaw) : null;
            if (over2.HasValue) (overAt, overLook) = over2.Value;
            overK = Mathf.MoveTowards(overK, over2.HasValue ? 1f : 0f, Time.unscaledDeltaTime / OverlookTime);
            if (overK > 0f)
            {
                float glide = overK * overK * (3f - 2f * overK);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, overAt, glide), Quaternion.Slerp(transform.rotation, overLook, glide));
            }
            // R1127: with the camera in at the aim point (a stairwell's ceiling or a wall right behind), the followed
            // body's own model filled the screen - a hand or the head at the lens. It is not drawn for this camera then
            // (its shadow stays), and drawn again once the camera is back a little (hysteresis, no flicker).
            float eyeGap = Vector3.Distance(at, fall.Active ? body + Vector3.up * size.Up(lookHeight) : pivot);
            bodyClose = eyeGap < (bodyClose ? BodyShowAt : BodyHideAt) * big;
            if (view != null)
            {
                if (baseNear < 0f) baseNear = view.nearClipPlane;
                view.nearClipPlane = NearFor(at, baseNear, view.fieldOfView, view.aspect, targetRoot, nearFound);
                // R1127 ⑥: the piece drawn again over what hides it from here, as its silhouette (CameraSilhouette; it
                // replaced ④ ⑤'s round window).
                if (silhouette == null) silhouette = new CameraSilhouette(view);
                silhouette.Frame(at, body, targetRoot);
                // R1238: the big props that hide it, see-through under the silhouette.
                if (fade == null) fade = new CameraFade(view);
                fade.Frame(at, body, targetRoot, dt);
                silhouette.Through = fade.Count > 0;
                silhouette.Left = fade.Left;
            }
        }

        float baseNear = -1f;
        readonly Collider[] nearFound = new Collider[8];
        // R1127 ⑦: what the camera sees coming.
        readonly CameraForesight foresight = new CameraForesight();
        // R1127 ⑦: what it does while the piece falls. The view's extra tilt then: the piece is kept within KeepShare of the
        // picture's height under its middle, the view no steeper than TiltMost (degrees), eased in TiltTime (s). That easing lags behind a
        // piece falling close by: what it would lag over TiltLag (degrees) it aims ahead, up to TiltAhead. The tilt is there in full once
        // the piece is TiltFull (m) further under the aim point than standing: from close by it was under the picture before it fell. And
        // how softly the camera comes in when the piece has landed (s; else InTime or the look ahead's pace): it shows as its silhouette
        // meanwhile. Softer still (.22, .3), and the eye was more often in a wall before it was in.
        readonly CameraFall fall = new CameraFall();
        readonly CameraBody size = new CameraBody();
        const float KeepShare = .33f, TiltMost = 75f, TiltTime = .18f, TiltLag = 7f, TiltAhead = 15f, TiltFull = 1f, InSettling = .2f;
        float tilt, tiltVelocity, tiltedWas;
        // What is left of the eye's flight to a piece that has landed under something (from where it belongs, m), and how fast (s).
        const float FlightTime = .15f;
        Vector3 flight, flightVelocity;
        float Fov => view != null ? view.fieldOfView : 60f;

        // R1127 ⑦: where the eye was in the last frame, and whether it was sound - in nothing, nothing close to it.
        Vector3 eyeWas;
        bool sound;

        // Whether an eye at `eye` (on the boom from `pivot`) is in something: not if it comes there from a sound place by an open way.
        // The faces between it and the aim point are counted only else (CameraSight.Within): where the aim point passes through a
        // model's thin part - a baluster the piece jumps over - that count is off for a frame or two.
        bool In(Vector3 pivot, Vector3 eye) =>
            !(sound && CameraSight.Open(eyeWas, eye, targetRoot)) && CameraSight.Within(pivot, eye, targetRoot);

        // Whether an eye there is lost, so that it must not be eased away from: something within EyeClear of it or round it - or,
        // where the silhouette cannot be drawn (⑥), none of the piece shown from there.
        bool Lost(Vector3 pivot, Vector3 eye, Vector3 body, Vector3 right) =>
            Touching(eye, EyeClear, targetRoot, nearFound) || In(pivot, eye)
            || (!CameraSilhouette.Works && !CameraSight.Shown(eye, body, right, 1, targetRoot));

        // Whether the camera may stand there as far as its eye goes: the ball's radius clear, in nothing.
        bool Stands(Vector3 pivot, Vector3 eye) => !Touching(eye, collisionRadius, targetRoot, nearFound) && !In(pivot, eye);

        // How far out the camera may stand while the piece falls: where it stands; if the eye would be in something there, a little further
        // out as long as that way is free (a post it goes past), else nearer in.
        float Waiting(Vector3 pivot, Vector3 back, float safe, float reach)
        {
            Vector3 eye = pivot + back * held;
            if (Stands(pivot, eye)) return held;
            float room = reach - held, most = room > .05f ? held + Free(eye, back, room, collisionRadius, targetRoot, hits) : held;
            return CameraSight.Stay(pivot, back, safe, held, most, collisionRadius, targetRoot, nearFound);
        }

        // How far under an eye a point lies, in degrees from the level.
        static float Under(Vector3 eye, Vector3 at) =>
            Mathf.Atan2(eye.y - at.y, new Vector2(at.x - eye.x, at.z - eye.z).magnitude) * Mathf.Rad2Deg;

        // R1127 ⑥: the piece's silhouette (made with the first frame that has a camera to draw it in).
        CameraSilhouette silhouette;
        CameraFade fade;

        // R1118: within this of the aim point a wall holds the camera in front of it at once (R1083's niche); further back
        // the camera eases in to it. R1127: 2 m -> 0.8 m (the eye check below covers the rest).
        const float HardWithin = .8f;
        // R1127: the held distance - how long the way must be clear before the camera goes back out (s), and how softly it
        // then goes (SmoothDamp time, s; at most OutSpeed m/s).
        const float HoldOut = .45f, OutTime = .45f, OutSpeed = 7f;
        // R1127 ⑦: how softly it comes in (SmoothDamp time, s): to a wall that is there (InTime, about as long as the 10/s of
        // ② took, without its first jump), and to one that is coming (half the time left, no less than InLeast and no more
        // than InMost); how long it stays in for one that no longer comes (HoldSoon).
        const float InTime = .13f, InLeast = .09f, InMost = .28f, HoldSoon = .2f;
        float shownVelocity;
        // R1127: the eye stands at the wall at once when a wall is within this of it (the near plane comes in to 0.1 m:
        // its corners are 0.15 m off).
        const float EyeClear = .15f;
        const float ClearStep = .1f;
        // R1127: the height follow while climbing (s; heightTime elsewhere).
        const float ClimbHeightTime = .5f;
        // R1127: the own body is not drawn under BodyHideAt m from the aim point, and drawn again past BodyShowAt.
        const float BodyHideAt = .7f, BodyShowAt = .95f;
        float held, heldVelocity, holdLeft, climbK;
        bool bodyClose;
        // R1127 ②: the lens and a thin thing the sweep looked past (CameraThin). The lens counts as in it when something
        // is within LensClear of the place it would rest at and the last thin thing passed was touched within LensZone
        // before that place; after LensRest s of that the camera stands LensStep short of where the sweep touched that
        // thing, and stays so until the resting place has been clear for as long again (at most LensKeep s more).
        const float LensClear = .15f, LensZone = .9f, LensRest = .2f, LensKeep = .3f, LensStep = .05f;
        float lensTime, lensCap, lastAllowed;
        bool lensIn;
        // R1127 ③: how long the piece must be out of sight from where the camera stands before it comes in for the view
        // alone (s), and how long it has been. R1127 ⑤: .3 -> .15 - only walls count now ("처음부터 가까워져야").
        const float HideGrace = .15f;
        float hideTime;
        // R1118: how fast a cut pivot leg goes back out (1/s, as the pull-out), and how far along each leg it stands now.
        // R1127: and only after the leg has been clear for LegHold s (a beam or a wall beside the shoulder passing a frame
        // at a time dropped and raised the view, which read as a tilt on a climb), more softly (4 -> 3/s).
        // R1127 ⑦: LegLine, the line that goes along with a leg's ball (LegShare): its own radius, m.
        const float LegEase = 3f, LegHold = .35f, LegLine = .04f;
        float headShare = 1f, trailShare = 1f, shoulderShare = 1f, headHold, trailHold, shoulderHold;

        // Pivot (R1083) with each leg's share eased out: never further along a leg than is free this frame (so never in a
        // wall), back out at LegEase when the wall is gone.
        // R1127 ⑦: the leg up to the aim point in two where something is in its way - up beside the body, then back to where the
        // aim point trails behind it. In one it leans back over what the body has just come down from or come round: its ball
        // grazed the edge of a stair's tread or a ledge 0.2 m behind, or a crate's corner, the aim point fell to the body in one
        // frame and stayed there for LegHold, and the ledge, now higher than that, hid the piece - from 6 m to 0.4 m in the next
        // step (seen in Unity on the steps at the end of 1-1, 1-2 and 2-1, on two runs in three). Now only what is over the body
        // lowers the aim point (a lintel, a low ceiling), and what is behind it only takes off some of its trailing.
        Vector3 EasedPivot(Vector3 body, Vector3 focus, Vector3 shoulderOffset, bool cut, float dt)
        {
            float ease = cut ? 1f : 1f - Mathf.Exp(-LegEase * dt);
            aimPoint = fall.Active ? Onward(focus, dt) : FromBody(body, focus, ease, cut, dt);
            aimedAt = focus;
            float b = LegShare(aimPoint, aimPoint + shoulderOffset, collisionRadius, targetRoot, hits);
            shoulderShare = EaseLeg(shoulderShare, b, ref shoulderHold, ease, cut, dt);
            return aimPoint + shoulderOffset * shoulderShare;
        }

        // R1127 ⑦: while the piece falls, and until the aim point has come down to it again, that point goes on from where it was,
        // as far as its own way is free (on the level first where the straight way is not, then straight down - what stands beside
        // that line is not in the way): what the piece falls past or under - the floor's edge, a platform over the hole - lies between
        // the two and would pull it down.
        Vector3 aimPoint, aimedAt;
        Vector3 Onward(Vector3 focus, float dt)
        {
            headShare = trailShare = 1f;
            headHold = trailHold = 0f;
            Vector3 to = focus + (aimPoint - aimedAt) * Mathf.Exp(-LegEase * dt);
            if (LegShare(aimPoint, to, collisionRadius, targetRoot, hits) >= 1f) return to;
            Vector3 level = new Vector3(to.x, aimPoint.y, to.z);
            Vector3 at = Vector3.Lerp(aimPoint, level, LegShare(aimPoint, level, collisionRadius, targetRoot, hits)), under = new Vector3(at.x, to.y, at.z);
            return Vector3.Lerp(at, under, LegShare(at, under, collisionRadius, targetRoot, hits, true));
        }

        // The aim point over the piece, before the shoulder.
        Vector3 FromBody(Vector3 body, Vector3 focus, float ease, bool cut, float dt)
        {
            bool straight = LegShare(body, focus, collisionRadius, targetRoot, hits) >= 1f;
            Vector3 up = new Vector3(0f, focus.y - body.y, 0f), trail = new Vector3(focus.x - body.x, 0f, focus.z - body.z);
            float a = straight ? 1f : LegShare(body, body + up, collisionRadius, targetRoot, hits, true, OwnHeight);
            headShare = EaseLeg(headShare, a, ref headHold, ease, cut, dt);
            Vector3 head = body + up * headShare;
            float back = straight && headShare > .999f ? 1f : LegShare(head, head + trail, collisionRadius, targetRoot, hits);
            trailShare = EaseLeg(trailShare, back, ref trailHold, ease, cut, dt);
            return head + trail * trailShare;
        }

        // A leg's share: in to `free` at once (never in a wall), back out after LegHold s clear.
        static float EaseLeg(float share, float free, ref float hold, float ease, bool cut, float dt)
        {
            if (free < share) { hold = LegHold; return free; }
            if (cut) { hold = 0f; return free; }
            if (hold > 0f) { hold -= dt; return share; }
            return Mathf.Lerp(share, free, ease);
        }

        // Whether the camera stops at a collider: not the followed body's own (under `own`), a part the camera looks
        // through (CameraSeeThrough) or another piece (LooksThrough).
        public static bool Stops(Collider collider, Transform own) =>
            collider != null && (own == null || !collider.transform.IsChildOf(own)) && !CameraSeeThrough.Skips(collider)
            && (LooksThrough == null || !LooksThrough(collider));

        // Whether a collider the camera stops at or a model's camera shell is within `radius` of `at`.
        internal static bool Touching(Vector3 at, float radius, Transform own, Collider[] found)
        {
            int n = Physics.OverlapSphereNonAlloc(at, radius, found, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Stops(found[i], own)) return true;
            return CameraSolids.Touches(at, radius);
        }

        // R1127 ⑦: how far under `from` the floor is (up to `reach`), if there is one.
        internal static bool Below(Vector3 from, float reach, Transform own, RaycastHit[] hits, out float drop)
        {
            drop = float.PositiveInfinity;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].distance < drop && Stops(hits[i].collider, own)) drop = hits[i].distance;
            return drop < reach;
        }

        // R1127 ②: whether the lens, resting `allowed` along the boom, would be in a thin thing the sweep looked past
        // (`thin`: how far along that thing was touched, CameraThin.End; under zero: none), and where it stands instead.
        static bool LensIn(Vector3 from, Vector3 dir, float allowed, float thin, Transform own, Collider[] found) =>
            thin >= 0f && allowed - thin < LensZone && Touching(from + dir * allowed, LensClear, own, found);

        static float LensCap(float allowed, float thin) => Mathf.Max(Mathf.Min(.3f, allowed), thin - LensStep);

        // Where the camera comes to rest on its boom (the steady state of LateUpdate's distance: Free, past its wall as
        // far as the piece at `body` is seen from - CameraSight, `right` the view's right - and not in a thin thing it
        // looked past) - for the editor's camera scans, which place a camera without playing.
        public static float Rest(Vector3 from, Vector3 dir, float reach, float radius, Transform own, RaycastHit[] hits, Collider[] found,
                                 Vector3 body, Vector3 right)
        {
            CameraThin.Begin();
            float safe = Free(from, dir, reach, radius, own, hits);
            float thin = CameraThin.End(safe);
            float allowed = CameraSight.Farthest(from, dir, safe, reach, radius, body, right, -1f, own, found);
            if (allowed > safe) return allowed;
            return LensIn(from, dir, allowed, thin, own, found) ? Mathf.Min(allowed, LensCap(allowed, thin)) : allowed;
        }

        // R1127: the followed body's own model, not drawn for this camera while the camera is in at the aim point.
        readonly System.Collections.Generic.List<Renderer> ownViews = new System.Collections.Generic.List<Renderer>();
        readonly System.Collections.Generic.List<Renderer> ownFound = new System.Collections.Generic.List<Renderer>();
        readonly System.Collections.Generic.List<UnityEngine.Rendering.ShadowCastingMode> ownModes =
            new System.Collections.Generic.List<UnityEngine.Rendering.ShadowCastingMode>();

        void HideOwnBody(ScriptableRenderContext context, Camera camera)
        {
            if (!bodyClose || FreeFly || camera == null || camera != view || targetRoot == null || ownViews.Count > 0) return;
            targetRoot.GetComponentsInChildren(ownFound);
            foreach (var r in ownFound)
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || !r.enabled) continue;
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                ownViews.Add(r);
                ownModes.Add(r.shadowCastingMode);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
        }

        void ShowOwnBody(ScriptableRenderContext context, Camera camera)
        {
            for (int i = 0; i < ownViews.Count; i++)
                if (ownViews[i] != null) ownViews[i].shadowCastingMode = ownModes[i];
            ownViews.Clear();
            ownModes.Clear();
        }

        // How far along from -> to (0..1) a sphere goes before a wall, stopped 5 cm short of it (a sphere left touching the wall
        // would start the next cast inside it, which skips it). R1127 ⑦: a wall the sphere touches where it starts does not stop it
        // (Free), so a line goes the same way and keeps the sphere's distance: a piece right at a wall had its aim point behind that
        // wall's face - over the shoulder beside it, or in the crates it had just come down from - and the camera, reckoned from
        // there, counted as inside something wherever it stood. `line`: that line alone, for the way up over the body - what
        // stands beside it there (a railing, a wall's moulding, the ledge it is falling past) is not in the way. `bare`: a model that
        // has no collider there (its camera shell alone) and begins within so much of `from` is not either: the piece stands in it or
        // falls past it - a roof's slates over their box, a hay stack leaning over the loft's edge.
        const float OwnHeight = .35f;
        static float LegShare(Vector3 from, Vector3 to, float radius, Transform own, RaycastHit[] hits, bool line = false, float bare = 0f)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-4f) return 1f;
            d /= length;
            float free = line ? length : Free(from, d, length, radius, own, hits);
            if (free > 0f)
            {
                float rest = radius - LegLine, far = length + rest, met = Free(from, d, far, LegLine, own, hits, bare);
                if (met < far) free = Mathf.Min(free, Mathf.Max(0f, met - rest));
            }
            return free < length ? Mathf.Clamp01((free - .05f) / length) : 1f;
        }

        // How far a sphere of `radius` goes from `from` along `dir` (unit) before a wall, up to `reach`. A collider the
        // sphere already touches at `from` is not counted, nor the followed body's own (under `own`), nor a part the
        // camera looks through (CameraSeeThrough), nor another piece. R1127 ②: nor a thin thing standing free - a post, a
        // rail, a rung (CameraThin: the touches nearest first, up to the first that is a wall).
        public static float Free(Vector3 from, Vector3 dir, float reach, float radius, Transform own, RaycastHit[] hits) =>
            Free(from, dir, reach, radius, own, hits, 0f);

        // (`bare`: the shells count from this far on only.)
        static float Free(Vector3 from, Vector3 dir, float reach, float radius, Transform own, RaycastHit[] hits, float bare)
        {
            int n = Physics.SphereCastNonAlloc(from, radius, dir, hits, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!Stops(hits[i].collider, own)) hits[i].distance = -1f;
            float allowed = CameraThin.Sweep(hits, n, from, dir, reach, radius, own);
            // 12-16 (R1072 · R1080 · R1097 · R1098 · R1083): and the camera-only shells of a map's models, which carry no
            // collider of the game's (CameraSolids, CameraShells)
            return allowed <= bare ? allowed : bare + CameraSolids.Free(from + dir * bare, radius, dir, allowed - bare, own);
        }

        // The point the camera is pulled back from: the body -> head high (`focus`, straight over it) -> over the shoulder, each
        // leg stopped at a wall, so it is never inside one (R1083). For the editor's scans, which place a camera without playing;
        // in play the aim point trails the body and the legs are eased (EasedPivot).
        public static Vector3 Pivot(Vector3 body, Vector3 focus, Vector3 shoulderOffset, float radius, Transform own, RaycastHit[] hits)
        {
            Vector3 head = body + (focus - body) * LegShare(body, focus, radius, own, hits, true);
            return head + shoulderOffset * LegShare(head, head + shoulderOffset, radius, own, hits);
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
                if (Stops(found[i], own)) return Mathf.Min(baseNear, close);
            return CameraSolids.Touches(eye, corner) ? Mathf.Min(baseNear, close) : baseNear;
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
