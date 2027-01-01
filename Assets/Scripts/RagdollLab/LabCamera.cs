using ChessFight.Game;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Third-person orbit camera for one player. It sits behind that player's own pawn, and the mouse
    /// (or the right stick) swings it around; the wheel zooms. Local two-player play gives each player
    /// one of these on half the screen (LabGame), and online play follows the pawn this PC controls
    /// (soloTarget). F toggles a free-fly camera for inspecting poses.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class LabCamera : MonoBehaviour
    {
        public LabGame game;
        [Tooltip("The LabGame player slot this camera follows.")]
        public int playerIndex;
        public float yaw;
        public float pitch = 14f;
        const float AimShoulder = 0.6f, AimDistance = 2.4f;
        float aimBlend;
        public float distance = 3.6f;
        public float minDistance = 1.4f;
        public float maxDistance = 9f;
        public float minPitch = -35f;
        public float maxPitch = 70f;
        [Tooltip("Aim point above the hips, about the top of the pawn's head.")]
        public float lookHeight = 0.6f;
        public float mouseSensitivity = 2.2f;
        public float baseFov = 60f;
        [Tooltip("Extra field of view at full sprint, for a sense of speed.")]
        public float sprintFov = 8f;
        public float collisionRadius = 0.2f;
        [Tooltip("How softly the camera follows across the ground (s). Higher is steadier and floatier.")]
        public float followTime = 0.12f;
        [Tooltip("How softly it follows up and down (s): long, so steps and small hops do not bounce the view.")]
        public float heightTime = 0.3f;
        public bool freeMode;

        /// <summary>Online play: follow this pawn (the one this PC controls) instead of a local slot's.</summary>
        public RagdollPawn soloTarget;

        Camera cam;
        Vector3 focus, focusVelocity, lastWant, travel;
        float heightVelocity, shown, fovKick, lastFacingYaw, climbTurn, wallView, aloftView;
        bool wasClimbing;
        bool wasBelow;
        bool initialized;
        RagdollPawn followed;
        float freeYaw, freePitch;
        float reachScale = 1f;
        readonly RaycastHit[] hits = new RaycastHit[16];

        public Camera Cam => cam != null ? cam : cam = GetComponent<Camera>();

        // R786: the Pawn Rush camera (OrbitCamera, Game assembly, which cannot see the pawn) widens on a sprint as this
        // one does: it asks here whether the pawn its body belongs to sprints. Sprinting is the pawn's own flag (holding
        // sprint, moving, stamina to spend), which a client's puppet also gets from the host's pose.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ShareSprint()
        {
            OrbitCamera.SprintShare = SprintOf;
            // R1118: and it looks through the pieces, as this camera does ("Pawns never block the view" below).
            OrbitCamera.LooksThrough = PieceBody;
            // R1127: and follows the pawn's steady point (centre of mass, standing height - what this camera follows), not
            // its hips, more softly in height while it climbs.
            OrbitCamera.SteadyPoint = SteadyOf;
            OrbitCamera.Climbs = ClimbsOf;
            OrbitCamera.BuildingWall = body => PawnOf(body)?.JyBuilding == true;
            OrbitCamera.WheelTaken = body => PawnOf(body)?.WheelOnSkill == true;
            OrbitCamera.StandBack = body => PawnOf(body)?.CameraStandBack ?? Vector3.zero;   // R1252
            CameraBody.SizeOf = body => PawnOf(body)?.CameraSize ?? 1f;   // R1258
            OrbitCamera.SidesTaken = body => PawnOf(body)?.SidesOnSkill == true;
        }

        static Vector3? SteadyOf(Transform body)
        {
            var pawn = PawnOf(body);
            // The target transform stays the rook. Both host and guest have the live build tip in PlanPoint.
            return pawn != null ? (pawn.CameraFollowOverride ?? pawn.CameraPoint) : (Vector3?)null;
        }

        static bool ClimbsOf(Transform body)
        {
            var pawn = PawnOf(body);
            return pawn != null && pawn.Climbing;
        }

        static bool PieceBody(Collider c) => c != null && (RagdollPawn.ColliderOwner.ContainsKey(c) || (sprintPawn != null && sprintPawn.GiantNow));   // (R1259: a giant's view goes through all)

        static Transform sprintBody;
        static RagdollPawn sprintPawn;

        static float SprintOf(Transform body)
        {
            var pawn = PawnOf(body);
            return pawn != null && pawn.Sprinting ? 1f : 0f;
        }

        // The pawn a followed body belongs to, cached for the last body asked about.
        static RagdollPawn PawnOf(Transform body)
        {
            if (body != sprintBody || (sprintPawn == null && body != null))
            {
                sprintBody = body;
                sprintPawn = body != null ? body.GetComponentInParent<RagdollPawn>() : null;
            }
            return sprintPawn;
        }

        /// <summary>R997 (the user 12-03: "그 폰 러쉬 스킬 테스트를 조작감을 실제 인게임에 맞쳐"): the Pawn Rush match's own camera
        /// (OrbitCamera, with PawnRush_Round's numbers) on this one's object. While it is set and on, it moves the view
        /// and this camera stands down: the keys and the aim are read against the match camera's view, and its F4 flies
        /// it. The Pawn Rush skill test bed sets it; null everywhere else (the lab's own follow below).</summary>
        public OrbitCamera Match { get; set; }

        bool Matched => Match != null && Match.isActiveAndEnabled;

        public Vector3 FlatForward => Matched ? Match.FlatForward : Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        public Vector3 FlatRight => Matched ? Match.FlatRight : Quaternion.Euler(0f, yaw, 0f) * Vector3.right;

        /// <summary>Where the player aims: straight along the view, pitch included (the hook, the charges).</summary>
        public Vector3 AimForward => Matched ? Match.AimForward
            : freeMode ? transform.forward : Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;

        /// <summary>The pawn this camera is following, or null.</summary>
        public RagdollPawn Target
        {
            get
            {
                if (soloTarget != null) return soloTarget;
                if (game != null && playerIndex >= 0 && playerIndex < game.players.Length) return game.players[playerIndex].pawn;
                return null;
            }
        }

        public void AddYaw(float degrees) => yaw += degrees;

        /// <summary>
        /// Recordings step game time a fixed 1/30 s per frame (Time.captureFramerate) while real time races
        /// ahead or crawls, so the camera must smooth on game time there or it trails the pawn by metres.
        /// In play it smooths on real time, so slow motion (T) does not slow the camera down.
        /// </summary>
        public static bool GameTimeClock { get; set; }

        public void AddPitch(float degrees) => pitch = Mathf.Clamp(pitch + degrees, minPitch, maxPitch);

        public void Zoom(float steps) => distance = Mathf.Clamp(distance * Mathf.Pow(0.88f, steps), minDistance, maxDistance);

        public void SetFreeMode(bool on)
        {
            if (Matched) return;   // the match camera flies itself on the same key (OrbitCamera.FlyKey, F4)
            if (on && !freeMode)
            {
                Vector3 e = transform.eulerAngles;
                freeYaw = e.y;
                freePitch = e.x > 180f ? e.x - 360f : e.x;
            }
            freeMode = on;
        }

        /// <summary>The mouse belongs to whichever slot plays on keyboard and mouse.</summary>
        bool MouseDriven =>
            game == null || playerIndex < 0 || playerIndex >= game.players.Length
            || game.players[playerIndex].device == LabDevice.KeyboardMouse;

        void LateUpdate()
        {
            if (Matched)
            {
                // R997: the match camera moves the view. Its free flight stands for this one's (the lab reads no keys
                // while it flies), and when it is taken off again this one cuts back in behind the pawn.
                freeMode = Match.FreeFly;
                yaw = Match.Yaw;
                initialized = false;
                return;
            }
            float dt = GameTimeClock ? Time.deltaTime : Time.unscaledDeltaTime;
            bool mouseLook = MouseDriven && Cursor.lockState == CursorLockMode.Locked && (game == null || !game.PanelOpen);
            if (freeMode)
            {
                FreeFly(dt, mouseLook);
                return;
            }
            if (mouseLook)
            {
                yaw += GameSettings.LookX * mouseSensitivity;
                AddPitch(-GameSettings.LookY * mouseSensitivity);
                float wheel = Input.mouseScrollDelta.y;
                // 10-26: not while the followed bishop holds its rope (the wheel pulls it in and lets it out then).
                bool skill = Target != null && Target.WheelOnSkill;
                if (skill) GamePad.TakeReel();
                if (Mathf.Abs(wheel) > 0.01f && !skill) Zoom(wheel);
            }

            var pawn = Target;
            if (pawn == null && RagdollPawn.All.Count > 0) pawn = RagdollPawn.All[0];
            if (pawn == null) return;

            // Not the hips: they sway sideways on every stride, bob on every step and flail when the
            // pawn tumbles, and a camera glued to them shook with all of it. Not the locomotion
            // anchor either: on a turn or a reversal it runs up to 0.6 m ahead of the body, and a
            // camera on it slid the pawn off the middle of the screen and back - that was the
            // "swinging around its root". CameraPoint is the body's centre of mass, at standing
            // height over the floor.
            // 11-26: a piece may hand its camera to something else for a while (the rook's wall-building clone).
            // 2026-12-31 (Sword Fight's 개편판): and the bishop under the board looks up at it from below: a cut there and a cut back.
            bool below = pawn.SkillCameraBelow;
            // (PictureBehind: the knight's 달빛 행마 draws a piece late for a moment, SwordSlowLook; the camera goes with what is seen.)
            Vector3 want = (pawn.CameraFollowOverride ?? pawn.CameraPoint + pawn.PictureBehind) + Vector3.up * (below ? 0f : lookHeight);
            if (below != wasBelow && initialized && pawn == followed)
            {
                focus = lastWant = want;
                focusVelocity = travel = Vector3.zero;
                heightVelocity = 0f;
                shown = distance;
            }
            wasBelow = below;
            if (!initialized || pawn != followed || (want - focus).sqrMagnitude > 36f)
            {
                // First frame, a new pawn, or a respawn: cut rather than swoop across the arena.
                if (!initialized || pawn != followed) yaw = Mathf.Atan2(pawn.Facing.x, pawn.Facing.z) * Mathf.Rad2Deg;
                focus = lastWant = want;
                focusVelocity = travel = Vector3.zero;
                heightVelocity = 0f;
                climbTurn = 0f;
                wallView = pawn.JyBuilding ? 1f : 0f;
                aloftView = 0f;
                wasClimbing = false;
                // Settings → 게임플레이 → 카메라 거리 (R77): where the player's own camera starts.
                if (!initialized && MouseDriven) distance = Mathf.Clamp(GameSettings.CameraDistance, minDistance, maxDistance);
                shown = distance;
                initialized = true;
                followed = pawn;
            }
            // On a wall the camera turns with the pawn. Its keys are read against the camera, so when
            // the pawn went round a corner and the camera stayed put, "right" became "into the new
            // wall" and holding it climbed up instead of carrying on round.
            float facingYaw = Mathf.Atan2(pawn.Facing.x, pawn.Facing.z) * Mathf.Rad2Deg;
            if (pawn.Climbing && wasClimbing) climbTurn += Mathf.DeltaAngle(lastFacingYaw, facingYaw);
            wasClimbing = pawn.Climbing;
            lastFacingYaw = facingYaw;
            float turnNow = climbTurn * (1f - Mathf.Exp(-12f * dt));
            yaw += turnNow;
            climbTurn -= turnNow;

            // Aim a little ahead along the (smoothed) travel: that takes back half the lag a soft
            // follow builds up at speed without making it any stiffer. Measured on a model of this
            // filter: 0.3 m behind at a run, 0.5 m at a sprint, under 10 cm of overshoot on a stop.
            if (dt > 1e-4f)
            {
                Vector3 moved = (want - lastWant) / dt;
                moved.y = 0f;
                travel = Vector3.Lerp(travel, moved, 1f - Mathf.Exp(-8f * dt));
            }
            lastWant = want;
            // Softer on a tumble and on a remote pawn, whose point still carries some body sway.
            // A dive is on purpose and goes where it was aimed: follow it as tightly as a run.
            bool limp = pawn.State == PawnState.Ragdoll && !pawn.Diving;
            float across = followTime * (limp ? 1.5f : pawn.NetworkPuppet ? 1.25f : 1f);
            Vector3 lead = want + travel * (across * 0.5f);
            Vector3 flat = Vector3.SmoothDamp(new Vector3(focus.x, 0f, focus.z), new Vector3(lead.x, 0f, lead.z),
                ref focusVelocity, across, Mathf.Infinity, dt);
            float y = Mathf.SmoothDamp(focus.y, want.y, ref heightVelocity, limp ? heightTime * 1.3f : heightTime, Mathf.Infinity, dt);
            focus = new Vector3(flat.x, y, flat.z);

            wallView = Mathf.MoveTowards(wallView, pawn.JyBuilding ? 1f : 0f, dt / 0.18f);
            float viewPitch = Mathf.Lerp(pitch, Mathf.Max(54f, pitch), Mathf.SmoothStep(0f, 1f, wallView));
            if (below) viewPitch = Mathf.Lerp(-64f, -30f, Mathf.InverseLerp(maxPitch, minPitch, pitch));   // the mouse still tilts it: up looks further up
            // R1253: high up in the knight's vault it looks down on the one it will stomp (the aim stays the player's own).
            aloftView = Mathf.MoveTowards(aloftView, pawn.KrAloft ? 1f : 0f, dt / 0.32f);
            viewPitch = Mathf.Lerp(viewPitch, Mathf.Max(viewPitch, Mathf.Min(74f, viewPitch + KnightRushFeel.ViewTilt)), Mathf.SmoothStep(0f, 1f, aloftView));
            Quaternion rot = Quaternion.Euler(viewPitch, yaw, 0f);
            Vector3 back = rot * Vector3.back;
            // Swinging the hook, the view slides over the right shoulder and closer in: aiming up past
            // the pawn, a camera straight behind it looked at the back of its head and hid the target.
            // The view direction does not change, so the aim (AimForward) is the same either way.
            bool aiming = pawn.HookCharging || pawn.Hook == HookPhase.Flying;   // and while it flies, to see it land
            aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, dt * 4f);
            float aim = aimBlend * aimBlend * (3f - 2f * aimBlend);
            // (The knight up in its vault stands aside too: its own body would hide the mark under it.)
            Vector3 pivot = focus + rot * Vector3.right * (AimShoulder * Mathf.Max(aim, Mathf.SmoothStep(0f, 1f, aloftView))) + Vector3.up * (0.2f * aim);
            // 11-26: and stand further back for a while (a giant's 2.5 times), eased.
            reachScale = Mathf.Lerp(reachScale, pawn.CameraReachScale, 1f - Mathf.Exp(-3f * dt));
            float reach = Mathf.Lerp(distance, Mathf.Min(distance, AimDistance), aim) * reachScale;
            // Pull in in front of walls and ease back out. Pawns never block the view:
            // with a crowd around, the camera would otherwise dive into someone's head.
            // Nor does a moving part that only sweeps past (CameraSeeThrough, R287).
            float allowed = reach;
            int n = Physics.SphereCastNonAlloc(pivot, collisionRadius, back, hits, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f || RagdollPawn.ColliderOwner.ContainsKey(h.collider) || CameraSeeThrough.Skips(h.collider)) continue;
                allowed = Mathf.Min(allowed, h.distance);
            }
            // In quickly (a wall must not end up between camera and pawn), out slowly. A hard snap in
            // made the view pump whenever the probe grazed something on and off.
            shown = Mathf.Lerp(shown, allowed, 1f - Mathf.Exp((allowed < shown ? -25f : -4f) * dt));
            transform.SetPositionAndRotation(pivot + back * Mathf.Max(0.3f, shown), rot);

            if (Cam != null)
            {
                var p = pawn.P;
                float span = Mathf.Max(0.1f, p.sprintSpeed - p.moveSpeed);
                // From the smoothed travel, not the hips' own speed, which pulses with every stride.
                float kick = sprintFov * GameSettings.SprintFovScale * Mathf.Clamp01((travel.magnitude - p.moveSpeed) / span);
                fovKick = Mathf.Lerp(fovKick, kick, 1f - Mathf.Exp(-3f * dt));
                // Settings → 화면 → 시야 범위 (R77), relative to the default 60 so a camera tuned otherwise keeps its offset.
                Cam.fieldOfView = baseFov + (MouseDriven ? GameSettings.Fov - 60f : 0f) + fovKick + (reachScale - 1f) * 8f;   // (wider, standing back)
            }
        }

        void FreeFly(float dt, bool mouseLook)
        {
            if (mouseLook)
            {
                freeYaw += GameSettings.LookX * mouseSensitivity;
                freePitch = Mathf.Clamp(freePitch - GameSettings.LookY * mouseSensitivity, -85f, 85f);
            }
            Quaternion rot = Quaternion.Euler(freePitch, freeYaw, 0f);
            Vector3 move = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) move += Vector3.forward;
            if (Input.GetKey(KeyCode.S)) move += Vector3.back;
            if (Input.GetKey(KeyCode.D)) move += Vector3.right;
            if (Input.GetKey(KeyCode.A)) move += Vector3.left;
            if (Input.GetKey(KeyCode.E)) move += Vector3.up;
            if (Input.GetKey(KeyCode.Q)) move += Vector3.down;
            float speed = Input.GetKey(KeyCode.LeftShift) ? 18f : 6f;
            transform.SetPositionAndRotation(transform.position + rot * move * speed * dt, rot);
        }
    }
}
