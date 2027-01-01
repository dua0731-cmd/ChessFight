using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    public enum BodyId { Hips, Chest, Head, ArmL, HandL, ArmR, HandR, ThighL, FootL, ThighR, FootR }

    public enum PawnState { Active, Ragdoll, GettingUp }

    public struct PawnInput
    {
        /// <summary>World-space horizontal move direction, length 0..1.</summary>
        public Vector3 move;
        public bool jump;
        /// <summary>Left click. A dive / slide tackle; a throw while holding someone; a thrash while held; with
        /// the grappling hook out, the start of its swing.
        /// (The name is from when it was a shove, and the wire format still calls it that.)</summary>
        public bool shove;
        /// <summary>Left click HELD (not an edge): the grappling hook swings while it is down and flies when it
        /// comes up.</summary>
        public bool shoveHeld;
        public bool grab;
        /// <summary>Held: sprint while stamina lasts.</summary>
        public bool sprint;
        /// <summary>Pressed: the piece's main ability (E) / its second one (Q, queen and king).</summary>
        public bool ability, ability2;
        /// <summary>Pressed: the third ability key (R, LabGame.Ability3Key: the Pawn Rush skill slots' third, the queen's;
        /// JY-skill-lab 2026-11-20). Offline only for now: it does not travel over a network.</summary>
        public bool ability3;
        /// <summary>Held, not an edge: a bell takes the press, en passant needs a 0.4 s hold.</summary>
        public bool interact;
        /// <summary>World-space unit vector the player aims along (the camera's forward); zero for none.</summary>
        public Vector3 aim;
        /// <summary>Pressed: the piece skill key (the skill test scenes' F, LabGame.SkillKey). R111: it travels with the
        /// rest of the input, so a network match carries it to the host like a jump.</summary>
        public bool skill;
        /// <summary>Pressed: the emote key's slot (Ctrl+1 .., EmoteSlots) to play, 0 for none (RagdollPawn.Emote). Online it travels as an ask
        /// with a changing number, like the piece ask.</summary>
        public byte emote;
        /// <summary>The mouse wheel's notches this frame (up positive): the Pawn Rush bishop's rope (10-26). The local
        /// player's only (not sent online yet: a client works the rope with W/S).</summary>
        public float reel;
        /// <summary>Held: the Pawn Rush support key (G, LabGame.SupportKey; JY-skill-lab 11-22): the team leader's call and its
        /// hold (the chain, the rope, the drawbridge); its press is the edge the pawn sees.</summary>
        public bool supportHeld;
        /// <summary>Held: the skill key (F) - a teammate carried by a support keeps its grip with it (the horse, the drone).</summary>
        public bool skillHeld;
        /// <summary>Held: the second and the third slot's keys (E, R) - R1251, the bishop prays as long as his key is down.</summary>
        public bool abilityHeld, ability3Held;
    }

    /// <summary>
    /// Active ragdoll pawn: a non-physical puppet produces target poses, ConfigurableJoint slerp
    /// drives make the physical body follow them, and a kinematic LocomotionAnchor pulls the hips.
    /// One dynamic multiplier scales every spring, so "stiff" and "floppy" blend continuously.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public partial class RagdollPawn : MonoBehaviour
    {
        public const int Count = 11;
        public static readonly int[] ParentOf = { -1, 0, 1, 1, 3, 1, 5, 0, 7, 0, 9 };

        /// <summary>
        /// Measured in this project (Unity 6000.3, PhysX): a Slerp drive only delivers ~1/4 of its
        /// positionSpring/positionDamper as N·m/rad, while linear and XY&amp;Z drives are 1:1. Scaling by 4
        /// makes every spring slider read as real N·m/rad.
        /// </summary>
        public const float SlerpDriveScale = 4f;
        public static readonly Dictionary<Collider, RagdollPawn> ColliderOwner = new Dictionary<Collider, RagdollPawn>();
        public static readonly List<RagdollPawn> All = new List<RagdollPawn>();

        [Header("Built by RagdollLabBuilder")]
        public RagdollTuning tuning;
        public Rigidbody[] bodies = new Rigidbody[Count];
        public ConfigurableJoint[] joints = new ConfigurableJoint[Count];
        public Transform[] puppet = new Transform[Count];
        public Rigidbody anchor;
        public ConfigurableJoint anchorJoint;
        public PawnHand handL;
        public PawnHand handR;
        public BoxCollider footL;
        public BoxCollider footR;
        public float standHeight = 0.256f;
        public SkinnedMeshRenderer skin;

        public string DisplayName { get; set; } = "Pawn";

        /// <summary>The pawn this PC plays. Its own nameplate stays hidden on its own screen.</summary>
        public bool IsSelf { get; set; }

        /// <summary>White 0, black 1, none -1 (Teams). Set by whoever spawns the pawn: the lab, the network
        /// roster, a mode. Only the machine that simulates the pawn uses it. Its colliders are listed under
        /// it in TeamBodies, for paths that hold up one team only (OpenPath).</summary>
        public int Team
        {
            get => team;
            set
            {
                bool changed = team != value;
                team = value;
                if (ownColliders != null) TeamBodies.Set(this, team, ownColliders);
                // R527: a promoted piece's look is the team's (the black team's dark set): a team change redresses it.
                if (changed && piece != ChessFight.Network.PieceKind.Pawn) ShowPiece();
            }
        }

        int team = Teams.None;
        Collider[] ownColliders;

        /// <summary>
        /// This pawn is set to go straight through that collider (an opened path that is another team's for
        /// its first seconds, OpenPath). Its probes skip it as well - the ground probe, the feet, the climb
        /// and grab searches, the hook - or the anchor held the pawn up on a floor its body fell through.
        /// </summary>
        public bool PassesThrough(Collider c) =>
            c != null && ownColliders != null && ownColliders.Length > 0 && ownColliders[0] != null
            && Physics.GetIgnoreCollision(c, ownColliders[0]);

        /// <summary>Times the interact key worked something (a bell).</summary>
        public int Interactions { get; private set; }
        public PawnState State { get; private set; } = PawnState.Active;
        public float Stiffness { get; private set; } = 1f;
        public float TargetStiffness { get; private set; } = 1f;
        public float StateFactor { get; private set; } = 1f;
        public bool Grounded { get; private set; }
        public float SlopeAngle { get; private set; }
        public bool Touching => contactTimer > 0f;
        public bool Stunned => hitTimer > 0f;
        public bool OnSlope => Grounded && SlopeAngle >= P.slopeAngleThreshold;
        public bool Grabbing => handL.IsHolding || handR.IsHolding;
        public bool Shoving => shoveTimer > 0f;

        /// <summary>In a slide tackle: limp like a knockdown, but not counted as one, and back up as
        /// soon as the slide runs out.</summary>
        public bool Diving { get; private set; }

        /// <summary>Holding sprint with stamina to spend.</summary>
        public bool Sprinting { get; private set; }

        /// <summary>Ran the stamina dry: no sprint and no new climb until it is back to sprintResume.</summary>
        public bool Exhausted { get; private set; }

        /// <summary>How far between the run (0) and the sprint (1) the gait currently is.</summary>
        public float SprintBlend => sprintBlend;

        /// <summary>The speed the pawn is running at right now, between moveSpeed and sprintSpeed.</summary>
        public float TopSpeed
        {
            get
            {
                float top = Mathf.Lerp(P.moveSpeed, SprintTop(P), sprintBlend)
                            * (hookPhase == HookPhase.Charging ? P.hookChargeMoveScale : 1f) * pieceStats.Move
                            * SkillMoveScale;   // heavy feet (a bishop's fianchetto, RagdollPawn.KitSkills.cs)
                // R461: over a speed lane (ISpeedSurface) at least its speed
                return groundSpeedSurface != null ? Mathf.Max(top, groundSpeedSurface.TopSpeed) : top;
            }
        }

        /// <summary>Steps in which the jump rise guard gave vertical speed back (GuardJumpRise).</summary>
        public int RiseTopUps { get; private set; }

        /// <summary>Pawns this one has floored with a dive.</summary>
        public int Tackles { get; private set; }

        /// <summary>Times the launch guard stopped the body hopping off the ground on its own.</summary>
        public int HopsCaught { get; private set; }
        public int Knockdowns { get; private set; }
        public string LastKnockdownCause { get; private set; } = "-";
        public float LastRagdollTime { get; private set; }
        public Rigidbody Hips => bodies[0];
        public Vector3 Facing => facing;
        public float HipsTilt => Vector3.Angle(bodies[0].transform.up, Vector3.up);
        public float HorizontalSpeed => Flat(bodies[0].linearVelocity).magnitude;

        /// <summary>Horizontal speed over whatever the pawn stands on: on a lift or a turntable this is
        /// how fast it runs, not how fast the platform carries it. The gait is timed from this.</summary>
        public float GroundSpeed => Flat(bodies[0].linearVelocity - carryVel).magnitude;

        /// <summary>Standing on (or climbing) something that moves and carries the pawn along.</summary>
        public bool Riding => (Grounded && groundSurface != null) || (Climbing && climbSurface != null);

        /// <summary>The ability keys as the pawn received them (a debug readout until the abilities exist).</summary>
        public int AbilityPresses { get; private set; }
        public int Ability2Presses { get; private set; }
        public int InteractPresses { get; private set; }
        public bool InteractHeld => input.interact;
        public bool SprintHeld => input.sprint;
        public bool GrabHeld => input.grab;

        // R529 (user 11-09: "f1키 자유카메라에서 캐릭터 비행으로 치트 변경"): the development builds' flight cheat (F1, DevCheats).
        // The pawn flies where the camera looks: W and S along the view (look up to climb, down to sink), A and D across it,
        // Shift faster; no gravity, and with no keys down it hangs where it is. Fly (OuterFlight) carries it, a step ahead
        // each step, so a wall still stops it, every limb keeps its own swing and the anchor rides along. Off again, it
        // falls from where it is. Set where the pawn is simulated (offline, the host); a puppet ignores it.
        public const float CheatFlySpeed = 7f, CheatFlySprint = 16f;
        bool cheatFlying;

        public bool CheatFlying
        {
            get => cheatFlying;
            set
            {
                if (cheatFlying == value) return;
                cheatFlying = value;
                if (!value) EndFlight();
            }
        }

        void UpdateCheatFlight(float dt)
        {
            if (!cheatFlying || NetworkPuppet) return;
            Vector3 aim = input.aim.sqrMagnitude > 1e-4f ? input.aim.normalized : Flat(facing).normalized;
            Vector3 flat = Flat(aim);
            flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : Flat(facing).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, flat);
            float ahead = Vector3.Dot(input.move, flat), side = Vector3.Dot(input.move, right);
            Vector3 velocity = Vector3.ClampMagnitude(aim * ahead + right * side, 1f) * (input.sprint ? CheatFlySprint : CheatFlySpeed);
            Fly(Hips.position + velocity * dt, velocity);
        }

        // R528: a mini-game carries something for this pawn (B's plank, MiniGameHooks.HandsFull): while it does, the hands
        // grip nothing and climb nothing, the grab button still down (the arms keep reaching forward under the plank).
        // Read once a physics step.
        bool handsFull;
        RagdollDriver ownDriver;

        bool HandsFullNow()
        {
            var hook = ChessFight.Gameplay.MiniGameHooks.HandsFull;
            if (hook == null || NetworkPuppet) return false;
            if (ownDriver == null) ownDriver = GetComponent<RagdollDriver>();
            return ownDriver != null && hook(ownDriver);
        }
        public Vector3 Aim => input.aim;

        /// <summary>Hits taken through TakeHit (IHitReceiver) and the last one, for the test bed.</summary>
        public int Hits { get; private set; }
        public string LastHit { get; private set; } = "-";

        /// <summary>Throws by a launch pad or a spring lift (M7), and whether the pawn is still on that arc
        /// (until it stands on something again).</summary>
        public int Launches { get; private set; }
        public bool Launched => launched;

        /// <summary>
        /// In the water (a Gameplay WaterZone), bobbing on the surface until the mode puts the pawn back:
        /// no walking, jumping, grabbing or climbing, and no knockdowns. Left click thrashes, for nothing.
        /// </summary>
        public bool Floating { get; private set; }

        /// <summary>Left clicks spent thrashing in the water (they do nothing else).</summary>
        public int Thrashes { get; private set; }

        /// <summary>The water surface under a floating pawn, before the swell.</summary>
        public float WaterSurface => waterSurface;
        public float EffectiveStiffness => Stiffness * StateFactor;
        public Vector3 AnchorPosition => anchorPos;

        /// <summary>Someone else's hand is holding this pawn right now.</summary>
        public bool BeingHeld => heldTimer > 0f;

        /// <summary>How near it is to being free of the hand that has it, 0..1: full is free. Its own struggle fills it - each left click while held,
        /// more while pulling away or jumping, and it drains when the clicks stop (Struggle) - and so does the captor's running out of breath
        /// (HoldTires, R1155 12-28).</summary>
        public float EscapeProgress => NetworkPuppet ? netEscape : ChessFight.Network.StruggleMeter.WayOut(escapeProgress, captorsLeft);

        /// <summary>Just broke free: no hand can take hold of this pawn for struggleFreeTime.</summary>
        public bool GrabImmune => grabImmune > 0f;

        /// <summary>Times this pawn has thrashed its way out of a grab.</summary>
        public int Escapes { get; private set; }

        /// <summary>Jumps on the wall (lunges up it, stamina spent).</summary>
        public int ClimbLunges { get; private set; }

        /// <summary>Mid-lunge up the wall.</summary>
        public bool Lunging => climbLunge > 0f;

        /// <summary>Hanging on a wall by the hands, spending stamina.</summary>
        public bool Climbing { get; private set; }

        /// <summary>On the scripted path from the lip onto the top (still Climbing).</summary>
        public bool ToppingOut => topOutTimer > 0f;

        /// <summary>The climb is placing the hands on their holds, further out than the arms reach;
        /// RagdollVisualSync draws the arms out to meet them while this is set.</summary>
        public bool ArmsStretched => climbKinematic;

        /// <summary>0..1. Empty means the hands let go. Remote pawns read it off the wire.</summary>
        public float Stamina => NetworkPuppet ? netStamina
            : stamina < 0f ? 1f : P.climbStaminaMax <= 0f ? 0f : Mathf.Clamp01(stamina / P.climbStaminaMax);

        /// <summary>
        /// A steady point for a follow camera: the body's own centre of mass (limbs swinging against
        /// each other average out), and, while standing on something, standing height over the floor
        /// so the step bob never reaches the camera. Read from the interpolated transforms, so it
        /// moves smoothly every rendered frame.
        ///
        /// Not the locomotion anchor. That was tried: the anchor leads the body by up to 0.6 m while
        /// it changes direction, so a camera centred on it saw the pawn swing from side to side on
        /// every turn, as if its root were loose.
        /// </summary>
        public Vector3 CameraPoint
        {
            get
            {
                Vector3 sum = Vector3.zero;
                float mass = 0f;
                for (int i = 0; i < Count; i++)
                {
                    float m = Mathf.Max(0.01f, baseMass[i]);
                    sum += bodies[i].transform.position * m;
                    mass += m;
                }
                Vector3 c = sum / mass;
                if (State == PawnState.Ragdoll) return c;
                c.y = cameraFooting ? footingY + standHeight : bodies[0].transform.position.y;
                return c;
            }
        }

        /// <summary>Remote pawn: physics off, poses written from the network each frame.</summary>
        public bool NetworkPuppet { get; private set; }

        /// <summary>Set by Teleport so the next snapshot tells remotes to jump instead of interpolate.</summary>
        public bool NetworkSnap { get; set; }

        /// <summary>Test hook: return a pose for a body index to override the procedural puppet.</summary>
        public Func<int, Quaternion?> PoseOverride;
        /// <summary>Degrees the drawn body is turned about up from its facing (a sword sweep's turn, SwordFightPawn); the way
        /// it walks is unchanged.</summary>
        public float BodyTurn;
        /// <summary>R670: a mode's hold on the way the pawn faces (Sword Fight: a click cut turns the body to where it cuts,
        /// SwordFightPawn). While <see cref="FaceHoldRate"/> is above zero the facing turns to <see cref="FaceHold"/> at that
        /// many degrees a second instead of to the way it walks; the walk itself is unchanged. Zero: none (every other mode).</summary>
        public Vector3 FaceHold;
        public float FaceHoldRate;
        /// <summary>A piece model's right arm is drawn wherever its arm body goes, not calmed (RagdollVisualSync.PoseAsPiece):
        /// it holds a sword (SwordFightPawn).</summary>
        public bool RightArmFree;
        /// <summary>0..1: how much of a piece model's left arm is drawn where its arm body goes rather than calmed (a Sword
        /// Fight skill poses it, SwordFightSkills.Motion; eased by the mode on every machine).</summary>
        public float LeftArmShare;
        /// <summary>A skill's hold on the whole body (Sword Fight, SwordFightSkills.Motion), written every step on the host:
        /// degrees it turns the body (+ toward the sword hand) and leans it (+ forward) on top of the walk's own, and metres
        /// it lowers the hips for legs split apart (a stance: a straight leg swung out reaches less far down). 0 = none.</summary>
        public float SkillTurn, SkillLean, SkillStance;
        float stanceNow;
        /// <summary>The one-piece leg's length, hip to sole.</summary>
        public float LegReach => legReach;

        public RagdollParams P => tuning != null ? tuning.values : fallback;
        readonly RagdollParams fallback = new RagdollParams();

        static PhysicsMaterial bodyMaterial, footMaterial, handMaterial, ragdollMaterial;

        PhysicsMaterial ownFootMaterial, ownDiveMaterial;
        PawnInput input;
        readonly Vector3[] jointOffset = new Vector3[Count];
        readonly Quaternion[] prevTarget = new Quaternion[Count];
        bool targetsPrimed;
        readonly Vector3[] poseScratch = new Vector3[Count];
        readonly Quaternion[] startRel = new Quaternion[Count];
        readonly Vector3[] bindPos = new Vector3[Count];
        readonly float[] baseMass = new float[Count];
        readonly Quaternion[] bindRot = new Quaternion[Count];
        readonly List<Collider> own = new List<Collider>();
        readonly List<PhysicsMaterial> ownMaterial = new List<PhysicsMaterial>();
        readonly HashSet<Collider> ownSet = new HashSet<Collider>();
        readonly Collider[] overlap = new Collider[16];
        readonly RaycastHit[] hits = new RaycastHit[16];
        Vector3 facing = Vector3.forward;
        Vector3 anchorPos, anchorVel;
        sealed class Leg
        {
            public Vector3 plant;
            public Vector3 swingFrom;
            public Vector3 target;
            public float swingT;
            public bool swinging;
            public bool ready;
        }

        readonly Leg[] legs = { new Leg(), new Leg() };
        int swingingLeg = -1;
        float landDip, strideDrop, hopArc;
        float heldTimer, struggleTimer, escapeProgress, climbUp, climbSide, climbLost, climbCooldown, topOutTimer;
        float handStep = 1f;
        int movingHand;
        Vector3 wallPoint, wallNormal = Vector3.forward;
        Vector3 climbUpAxis = Vector3.up, climbAcross = Vector3.right;
        Vector3 topOutFrom, topOutMid, topOutTo;
        float topOutT, cornerTimer, cornerSide;
        bool climbMet;       // this climb's own probes have found the face (a run at it starts one from farther off than they reach)
        float climbSettle;   // > 0 while a new climb is still closing in on the face (at most 0.3 s)
        float climbLunge, climbLungeWait, lungeSide;   // the jump on the wall: time left, cooldown, sideways share
        Vector3 cornerFrom, cornerCtrl, cornerTo, cornerN0, cornerN1, cornerPoint0, cornerPoint1;
        const float CornerTime = 0.4f;
        readonly Vector3[] handHold = new Vector3[2];
        readonly Vector3[] palmLocal = new Vector3[2];
        readonly Quaternion[] poseRot = new Quaternion[Count];
        bool holdsPlaced, climbKinematic;
        const float ClimbTakeUp = 0.25f;   // s from the body's own pose into the one on the wall (ApplyClimbPose)
        float climbTook = ClimbTakeUp;     // s of it gone by
        readonly Vector3[] climbShoulder = new Vector3[2];   // the shoulders of the pose on the wall, meanwhile
        readonly Vector3[] climbFromAt = new Vector3[Count];
        readonly Quaternion[] climbFromRot = new Quaternion[Count];
        // Set when a climb starts, cleared when grab is let go: while the same press lasts, the hands
        // must not grab the ledge the pawn has just climbed onto and haul it about.
        bool climbGrabLatch;
        Vector3 swingFrom;

        float struggleFlip = 1f, struggleRush, sinceStruggleTap = 10f, sinceJumpPress = 10f, grabImmune;
        float struggleBuilt;      // by repulsion (R1155, 12-24): what the clicks have thrown against the grip so far, N s
        float netEscape;          // a remote pawn's struggle meter, off the wire
        float upSettle;           // just stood up: the run still waits for the body to be upright
        float diveLying;          // how long the current dive has spent lying on the floor
        float bumpCooldown;       // one bounce per bump, not one per body part that touched
        float blockedTimer;       // pushing into a wall and getting nowhere, for this long
        float pressedWall;        // counts down after a push into a wall ends (the anchor may still be in it)
        float blockCap = 10f;     // how far the anchor may lead while blocked (eased down to anchorBlockedLeash)
        RagdollPawn holder;
        Collider heldCollider;
        float stamina = -1f;   // seconds; negative until the first tick reads the max
        float staminaIdle;     // seconds since stamina was last spent; recovery waits for it
        float sprintBlend, netStamina = 1f;
        float diveCooldown, jumpTimer, ledgePush;
        // While positive the launch guard stands down: set whenever the pawn is SUPPOSED to leave
        // the ground (a jump, a vault, the end of a climb, getting up).
        float freeFlight;
        Vector3 diveDirection = Vector3.forward;
        float slideSide = 1f;
        bool cameraFooting;
        float footingY, legReach;
        float headRise = 0.566f, headRadius = 0.195f;
        Vector3 headCenter;   // the head ball's centre in the head body's frame
        Vector3 leanAccel, leanLastVel;
        float leanAlign = 1f;
        bool launchCut;
        bool wantsMove, wasGrounded;

        float contactTimer, hitTimer, shoveTimer, shoveCooldown, airTimer, coyote, stateTimer, gait;
        bool throwOnShoveEnd, pullUpUsed;
        float vaultTimer, vaultTop;
        Vector3 vaultDirection;
        bool groundFound;
        float groundY;
        Vector3 groundNormal = Vector3.up;
        Rigidbody groundBody;

        // Riding (Queen of the Hill lifts, shuttles, turntables). The pawn's own motion is worked out
        // in the frame of whatever it stands on and then carried along with it.
        Collider groundCollider;             // what the ground probe hit; the surface below is cached per collider
        IMovingSurface groundSurface;
        ISpeedSurface groundSpeedSurface;    // R461: a speed lane under the pawn (looked up with groundSurface)
        Vector3 surfaceVel;                  // the ground's velocity under the hips this step, all three axes
        Vector3 carryVel;                    // horizontal velocity of the last thing stood on, kept through the air
        float carryRise;                     // and its vertical speed, so a jump off a rising lift is a real jump
        bool launched;                       // thrown by a launch pad: carryVel is the throw, steering is capped
        float airPose;                       // 0 on the ground, 1 in the air: the sprint's deep lean gives way to the run's
        float riseVel, riseBudget;           // the jump's climb so far, and what the rise guard may still give back
        Collider climbCollider;              // the face being climbed, and the surface that moves it
        IMovingSurface climbSurface;
        Vector3 climbSurfaceVel;
        float knockdownHold;                 // seconds a hit keeps the pawn down; 0 = the tuned getUpDelay
        float knockdownLying;                // how long of that it has spent lying on the floor so far
        bool interactPressed;                // interact went down since the last step
        float waterSurface;                  // Floating: the surface above the hips

        // Floating. The hips settle this far under the surface: the water comes up to the chest and the
        // head, shoulders and arms stay out. One lift for the whole body rather than per part: lift on
        // the submerged legs alone would roll the pawn over onto its back.
        const float FloatDepth = 0.2f, FloatSpring = 30f, FloatDamping = 6f, FloatDrag = 1.5f;
        const float SwellHeight = 0.05f, SwellPeriod = 2.2f;

        void Awake()
        {
            All.Add(this);
            // R157: on the pieces' light layer (the skills' glow lights light only that).
            PipelineSettings.MarkPiece(gameObject);
            if (GetComponent<PawnHookView>() == null) gameObject.AddComponent<PawnHookView>();
            EnsureMaterials();
            // Per-pawn foot material: grip while standing, slide while running (friction set each step).
            // Minimum combine so the pawn's value wins over the floor's default 0.6.
            ownFootMaterial = new PhysicsMaterial("PawnFoot " + name)
            {
                dynamicFriction = footMaterial.dynamicFriction, staticFriction = footMaterial.staticFriction,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = footMaterial.bounceCombine,
            };
            // Per-pawn too: a slide tackle changes its friction every step with the slope under it.
            ownDiveMaterial = new PhysicsMaterial("PawnSlide " + name)
            {
                dynamicFriction = 0.5f, staticFriction = 0.5f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum,
            };
            for (int i = 0; i < Count; i++)
            {
                foreach (var c in bodies[i].GetComponentsInChildren<Collider>(true))
                {
                    if (!ownSet.Add(c)) continue;
                    own.Add(c);
                    ColliderOwner[c] = this;
                    c.sharedMaterial = c == footL || c == footR ? ownFootMaterial
                        : (i == (int)BodyId.HandL || i == (int)BodyId.HandR) ? handMaterial
                        : bodyMaterial;
                    ownMaterial.Add(c.sharedMaterial);
                }
            }
            for (int a = 0; a < own.Count; a++)
                for (int b = a + 1; b < own.Count; b++)
                    Physics.IgnoreCollision(own[a], own[b], true);
            ownColliders = own.ToArray();
            TeamBodies.Set(this, team, ownColliders);

            for (int i = 0; i < Count; i++) baseMass[i] = bodies[i].mass;

            Transform hips = bodies[0].transform;
            Quaternion hipsInv = Quaternion.Inverse(hips.rotation);
            for (int i = 0; i < Count; i++)
            {
                Transform t = bodies[i].transform;
                bindPos[i] = hipsInv * (t.position - hips.position);
                bindRot[i] = hipsInv * t.rotation;
                if (i > 0) startRel[i] = Quaternion.Inverse(bodies[ParentOf[i]].transform.rotation) * t.rotation;
            }
            // Every joint locks linear motion at the child's own origin, so a child's world position is
            // its parent's position plus this fixed offset rotated by the parent. That is what lets a
            // remote pawn be rebuilt from rotations alone.
            for (int i = 1; i < Count; i++) jointOffset[i] = bindPos[i] - bindPos[ParentOf[i]];
            // Where each palm ball sits on its hand body. The climb places the ball, not the body.
            palmLocal[0] = bodies[(int)BodyId.HandL].transform.InverseTransformPoint(handL.Center);
            palmLocal[1] = bodies[(int)BodyId.HandR].transform.InverseTransformPoint(handR.Center);
            facing = FlatDir(hips.forward, Vector3.forward);
            anchorPos = hips.position;
            // Hip joint to ankle, straight down: how much shorter a leg gets as it swings out.
            legReach = bindPos[(int)BodyId.ThighL].y - bindPos[(int)BodyId.FootL].y;
            // The head ball: the widest part of the pawn, and the part that meets a wall first.
            var headBall = bodies[(int)BodyId.Head].GetComponent<SphereCollider>();
            if (headBall != null)
            {
                Transform ht = bodies[(int)BodyId.Head].transform;
                headRise = ht.TransformPoint(headBall.center).y - hips.position.y;
                headRadius = headBall.radius * Mathf.Abs(ht.lossyScale.x);
                headCenter = Quaternion.Inverse(ht.rotation) * (ht.TransformPoint(headBall.center) - ht.position);
            }
            anchor.transform.SetPositionAndRotation(anchorPos, Quaternion.LookRotation(facing));
        }

        void OnDestroy()
        {
            All.Remove(this);
            TeamBodies.Remove(this);
            if (landingMarker != null) Destroy(landingMarker.gameObject);
            DropSkillSolids();   // R1134
            LeaveTeamGuard();
            foreach (var c in own)
                if (c != null && ColliderOwner.TryGetValue(c, out var o) && o == this) ColliderOwner.Remove(c);
            if (ownFootMaterial != null) Destroy(ownFootMaterial);
            if (ownDiveMaterial != null) Destroy(ownDiveMaterial);
        }

        static void EnsureMaterials()
        {
            if (bodyMaterial != null) return;
            // Nearly frictionless body so a jump that bumps a wall slides up it instead of stalling.
            bodyMaterial = new PhysicsMaterial("PawnBody")
            {
                dynamicFriction = 0.05f, staticFriction = 0.05f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum,
            };
            footMaterial = new PhysicsMaterial("PawnFoot")
            {
                dynamicFriction = 0.6f, staticFriction = 0.7f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Minimum,
            };
            handMaterial = new PhysicsMaterial("PawnHand")
            {
                dynamicFriction = 0.9f, staticFriction = 1f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Maximum, bounceCombine = PhysicsMaterialCombine.Minimum,
            };
            ragdollMaterial = new PhysicsMaterial("PawnRagdoll")
            {
                dynamicFriction = 0.1f, staticFriction = 0.1f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum,
            };
        }

        /// <summary>Low friction while limp so a tumble keeps its momentum (spec: rolling downhill is faster).</summary>
        void SetRagdollFriction(bool limp, bool dive = false)
        {
            ragdollMaterial.dynamicFriction = P.ragdollFriction;
            ragdollMaterial.staticFriction = P.ragdollFriction;
            if (dive) SetSlideFriction(PawnRushPhysics != null ? PawnRushPhysics.diveSlideFriction : P.diveFriction);
            PhysicsMaterial limpMaterial = dive ? ownDiveMaterial : ragdollMaterial;
            for (int i = 0; i < own.Count; i++)
                own[i].sharedMaterial = limp ? limpMaterial : ownMaterial[i];
        }

        void SetSlideFriction(float friction)
        {
            ownDiveMaterial.dynamicFriction = friction;
            ownDiveMaterial.staticFriction = friction;
        }

        public bool Owns(Collider c) => ownSet.Contains(c);

        /// <summary>The move as last handed in, which the skills' rooting (it clears input.move each step) leaves alone: the
        /// Queen of the Hill bishop's hover slides on it (R105).</summary>
        Vector3 givenMove;

        /// <summary>The left button held as last given (SetInput), whatever a skill did to input's this step.</summary>
        bool rawShoveHeld;

        /// <summary>The grab and the run as last given (SetInput), beside givenMove and rawShoveHeld.</summary>
        bool givenGrab, givenSprint;

        /// <summary>R1257, 폰 러쉬 추가판 only: the held keys as given, for every physics step. This PC's own pawn gets its keys once a frame
        /// while a frame has two steps and more (120 a second), and a skill clears the keys it takes in the first: the steps after
        /// it saw none (the giant walked at half speed and dropped what it held, a held click counted as a new one).</summary>
        void GiveHeldKeys()
        {
            input.move = givenMove;
            input.grab = givenGrab;
            input.sprint = givenSprint;
            input.shoveHeld = rawShoveHeld;
        }

        public void SetInput(PawnInput next)
        {
            RaiseInputGiven(next);   // R1116: the play recorder hears the input as given (RagdollPawn.Record.cs)
            if (IsSelf) RookBuildLocal(next);   // R1260: the rook's builder looks and clicks (RagdollPawn.RookBuild.cs)
            // A mini-game holding this pawn still (J's pad winding up), or taking its jump press instead.
            if (Time.time < holdStillUntil)
            {
                next.move = Vector3.zero;
                next.jump = false;
                next.sprint = false;
            }
            if (next.jump && ChessFight.Gameplay.MiniGameHooks.JumpIntercept != null && !NetworkPuppet)
            {
                var driver = GetComponent<RagdollDriver>();
                if (driver != null && ChessFight.Gameplay.MiniGameHooks.JumpIntercept(driver)) next.jump = false;
            }
            input.move = next.move;
            givenMove = next.move;
            input.grab = givenGrab = next.grab;
            input.sprint = givenSprint = next.sprint;
            input.jump |= next.jump;
            input.shove |= next.shove;
            input.ability |= next.ability;
            input.ability2 |= next.ability2;
            input.ability3 |= next.ability3;
            if (next.interact && !input.interact) interactPressed = true;
            input.interact = next.interact;
            input.shoveHeld = next.shoveHeld;
            rawShoveHeld = next.shoveHeld;   // (as given: a skill that takes the button clears input's, every physics step)
            input.aim = next.aim;
            // 11-22: the support key (G) and the skill key (F) held (RagdollPawn.Support.cs); a G tap between two physics
            // steps is kept for the next one.
            input.supportHeld = next.supportHeld;
            input.skillHeld = next.skillHeld;
            input.abilityHeld = next.abilityHeld;
            input.ability3Held = next.ability3Held;
            if (next.supportHeld) supTap = true;
            if (next.skill) skillPressed = true;   // the skill key, kept until the next physics step reads it
            if (next.reel != 0f) AddSkillWheel(next.reel);   // the wheel's notches, kept until the next physics step
            if (next.emote != 0) PlayEmote(next.emote);
        }

        const float InteractReach = 1.3f;
        readonly Collider[] reachable = new Collider[48];

        /// <summary>The interact key went down: work the nearest thing in reach of the chest (a pioneer bell).</summary>
        void TryInteract()
        {
            if (State != PawnState.Active || Floating) return;
            Vector3 chest = bodies[(int)BodyId.Chest].position;
            int n = Physics.OverlapSphereNonAlloc(chest, InteractReach, reachable, ~0, QueryTriggerInteraction.Collide);
            IInteractable best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = reachable[i];
                if (ownSet.Contains(c)) continue;
                var target = c.GetComponentInParent<IInteractable>();
                if (target == null) continue;
                Vector3 near = c is MeshCollider mesh && !mesh.convex ? c.bounds.ClosestPoint(chest) : c.ClosestPoint(chest);
                float d = (near - chest).sqrMagnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = target;
            }
            if (best != null && best.Interact(GetComponent<ICharacterDriver>(), Team)) Interactions++;
        }

        public void NotifyHeld(RagdollPawn captor, Collider heldPart)
        {
            contactTimer = Mathf.Max(contactTimer, P.contactLinger);
            heldTimer = 0.2f;
            holder = captor;
            heldCollider = heldPart;
        }

        public void AddVelocity(Vector3 dv)
        {
            // R983 (the 12-01 build test: on the physics owner's PC "Setting linear velocity of a kinematic body" 341 lines at
            // a time, four times - 11 bodies x 31 steps): a climbing or hanging pawn's bodies are kinematic (ApplyClimbPose,
            // PlaceHanging) and take no velocity - Unity drops it and warns once a body. The rook's wall (PawnRushKitWall)
            // pushes every piece at its face each step, a piece climbing it too. Nothing changes but the warnings.
            foreach (var rb in bodies)
                if (!rb.isKinematic) rb.linearVelocity += dv;
        }

        // Pawn Rush mini-games (R126): the move last given, sprint held, stamina spent from outside, held still.
        float holdStillUntil = -1f;
        public Vector3 GivenMove => givenMove;
        public void HoldStill(float seconds) => holdStillUntil = Mathf.Max(holdStillUntil, Time.time + Mathf.Max(0f, seconds));
        public void SpendStamina(float amount)
        {
            if (stamina < 0f) stamina = P.climbStaminaMax;   // not ticked yet: full
            UseStamina(P, amount);
        }

        /// <summary>
        /// Thrown by a launch pad or a spring lift (Queen of the Hill M7; RagdollDriver forwards
        /// ILaunchable.Launch here). The whole body is SET to this velocity, so every throw flies the same
        /// arc whatever the pawn was doing when it stepped on. It lets go of the wall, its hook and whatever
        /// is in its hands, and anyone holding it lets go. Standing, it stays up and takes the throw's
        /// horizontal part as the frame it moves in through the air - the way a jump off a moving platform
        /// keeps the platform's speed - steering at most launchSteer m/s off it, so it lands on the pad's
        /// spot. Knocked down, it flies limp.
        /// </summary>
        public void Launch(Vector3 velocity)
        {
            if (NetworkPuppet) return;
            LetGo(0.3f);
            ReleaseHolders(0.5f);
            heldTimer = struggleTimer = escapeProgress = struggleBuilt = 0f;
            holder = null;
            heldCollider = null;
            foreach (var rb in bodies)
            {
                rb.linearVelocity = velocity;
                rb.angularVelocity = Vector3.zero;
            }
            Launches++;
            // Nothing may pull it back down on the way up: not the launch guard, not the standing spring.
            float gravity = Mathf.Max(0.01f, -Physics.gravity.y);
            freeFlight = Mathf.Max(freeFlight, Mathf.Max(0f, velocity.y) / gravity + 0.2f);
            airTimer = Mathf.Max(airTimer, 0.2f);
            jumpTimer = Mathf.Max(jumpTimer, 0.5f);
            coyote = 0f;
            Grounded = false;
            if (State == PawnState.Ragdoll) return;
            launched = true;
            carryVel = Flat(velocity);
            carryRise = 0f;
            anchorVel = carryVel;
            // The pad may run after this pawn's own step: the anchor was already sent to the standing height
            // for this step, and its spring took a sixth of the throw back before the body left the pad (a
            // sprint on it then hit the ledge's face). Put it on the hips (a jump, so the move carries no speed
            // of its own) and send it along with them a step ahead, at the throw's speed: no pull either way.
            anchor.position = bodies[0].position;
            anchorPos = bodies[0].position + velocity * Time.fixedDeltaTime;
            anchor.MovePosition(anchorPos);
        }

        /// <summary>Whoever has this pawn by a hand lets go: their joint would drag it along.</summary>
        void ReleaseHolders(float cooldown)
        {
            throwsOff = true;
            foreach (var other in All)
            {
                if (other == this || other == null) continue;
                foreach (var hand in new[] { other.handL, other.handR })
                    if (hand != null && hand.HeldCollider != null && ownSet.Contains(hand.HeldCollider)) hand.Release(cooldown);
            }
            throwsOff = false;
        }

        bool throwsOff;   // the hands on it are being thrown off, by a skill or a pad: R1155 (NotifyLetGo)

        void FixedUpdate()
        {
            if (NetworkPuppet) return;
            if (FrozenStep(Time.fixedDeltaTime)) return;   // 핀!'s 멈춤: held exactly as it was hit (RagdollPawn.Cc.cs)
            if (ChessFight.Network.PawnRushPlus.On) GiveHeldKeys();
            TeamGuardStep(Time.fixedDeltaTime);   // 팀원 방해 막기, 폰 러쉬 추가판 only (RagdollPawn.TeamGuard.cs)
            var p = P;
            float dt = Time.fixedDeltaTime;
            if (stamina < 0f) stamina = p.climbStaminaMax;
            contactTimer -= dt;
            hitTimer -= dt;
            shoveTimer -= dt;
            shoveCooldown -= dt;
            airTimer -= dt;
            diveCooldown -= dt;
            jumpTimer -= dt;
            freeFlight -= dt;
            bumpCooldown -= dt;
            UpdateStatus(dt);
            UpdateEmote(dt);
            UpdateSnow(dt);   // the practice yard's snowballs only (R1159, RagdollPawn.Snow.cs)

            SenseGround();
            SenseWater(p);
            coyote = Grounded ? 0.12f : coyote - dt;
            GuardJumpRise(dt);
            SenseLanding(dt);   // R652: Pawn Rush only, the landing sound's moment (RagdollPawn.CourseSounds.cs)

            UpdateState(p, dt);
            UpdateStiffness(p, dt);

            PreSkills();   // Pawn Rush skills only (off unless PawnRushSkills is set)
            bool heldOn = Grabbing || Climbing || OnRope;
            handsFull = HandsFullNow() || CarriedOff;
            Jump(p, dt);
            PawnRushStepOver(dt);   // Pawn Rush only (off unless PawnRushPhysics is set)
            Mantle(dt);
            UpdateRope(p, dt);
            UpdateClimb(p, dt);
            UpdateSprint(p, dt);
            Locomotion(p, dt);
            Struggle(p, dt);
            UpdateAbilities(p, dt);
            UpdateSkills(dt);   // Pawn Rush skills only
            UpdateCheatFlight(dt);   // the development builds' flight cheat (F1, R529): carried by Fly, so before the dash step
            UpdateOuterDash(dt);   // a dash another mode's skill drives (the Sword Fight queen, R99)
            UpdateSkillLanding(dt);   // a skill that carried it lands it standing (10-11)
            UltKeepStep(dt);   // Sword Fight: an ultimate's throw kept on the board stays on it (RagdollPawn.UltLimit.cs)
            UpdateHook(p, dt);
            Shove(p);
            UpdateStamina(p, dt);
            if (!input.grab) climbGrabLatch = false;
            bool wantGrab = input.grab && State != PawnState.Ragdoll && !Climbing && !climbGrabLatch && !Floating
                            && hookPhase != HookPhase.Pulling && rope == null && !handsFull;
            handL.Tick(wantGrab, p, dt, Climbing);
            handR.Tick(wantGrab, p, dt, Climbing);
            HoldTires(p, dt);        // R1155 (RagdollPawn.GrabHold.cs)
            HoldWhereDrawn(p, dt);
            HeldStands(p, dt);
            SoundGrab(heldOn);   // R652: once when a hand takes hold, both hands at once included
            if (Grounded) pullUpUsed = false; // one ledge vault per trip off the ground
            Pose(p, dt);
            if (Climbing) ApplyClimbPose(p);
            else if (hookPhase == HookPhase.Pulling) ApplyRopePose(p);
            else if (rope != null) ApplyHangPose(p);
            else EndClimbPose();
            // Read the stiffness now, not before the actions: a dive or a knockdown this step has
            // just dropped StateFactor, and the stale value held the whole body stiff for its first step.
            Drives(p, Stiffness * StateFactor);
            GuardLaunch(p);
            PawnRushGravity();   // Pawn Rush only
            // Standing on something, the camera takes its height from the floor, not the bobbing hips.
            cameraFooting = State != PawnState.Ragdoll && !Climbing && groundFound
                            && (Grounded || (coyote > 0f && jumpTimer <= 0f));
            if (cameraFooting) footingY = groundY;

            // Counted so the lab can show the keys arrive (E is the hook, F rings bells and cuts hooks).
            if (input.ability) AbilityPresses++;
            if (input.ability2) Ability2Presses++;
            if (interactPressed)
            {
                InteractPresses++;
                TryInteract();
            }
            input.jump = false;
            input.shove = false;
            input.ability = false;
            input.ability2 = false;
            input.ability3 = false;
            interactPressed = false;
        }

        // ---------------------------------------------------------------- sensing

        void SenseGround()
        {
            Vector3 origin = bodies[0].position + Vector3.up * 0.05f;
            int n = Physics.SphereCastNonAlloc(origin, 0.09f, Vector3.down, hits, standHeight + 0.6f, ~0, QueryTriggerInteraction.Ignore);
            groundFound = false;
            groundBody = null;
            Collider under = null;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (ownSet.Contains(h.collider) || h.distance <= 0f || PassesThrough(h.collider) || HeldUnderfoot(h.collider)) continue;
                if (h.distance >= best) continue;
                best = h.distance;
                groundY = h.point.y;
                groundNormal = h.normal;
                groundBody = h.rigidbody;
                under = h.collider;
                groundFound = true;
            }
            if (under != groundCollider)
            {
                groundCollider = under;
                groundSurface = under != null ? under.GetComponentInParent<IMovingSurface>() : null;
                groundSpeedSurface = under != null ? under.GetComponentInParent<ISpeedSurface>() : null;
            }
            surfaceVel = groundFound ? SurfaceVelocity(groundSurface, groundBody, bodies[0].position) : Vector3.zero;
            bool feet = FootTouches(footL) || FootTouches(footR);
            // The hips ride up to runLift + stepBob above standing height on purpose; counting that as
            // "off the ground" flickered Grounded on every stride, and each flicker let the body fly.
            float ride = standHeight + Mathf.Max(P.runLift + P.stepBob, P.sprintLift + P.sprintBob) + 0.1f + (PrayerFloats ? 0.45f : 0f);   // (R1251: over his mat)
            bool near = groundFound && bodies[0].position.y - groundY < ride;
            Grounded = State != PawnState.Ragdoll && airTimer <= 0f && (feet || near);
            SlopeAngle = groundFound ? Vector3.Angle(groundNormal, Vector3.up) : 0f;
        }

        /// <summary>
        /// How fast the thing under a point is moving. A moving platform says so itself (IMovingSurface):
        /// a kinematic body pushed with MovePosition can read zero from the physics engine. Anything else
        /// with a body - another pawn, a crate - is asked the physics engine's way.
        /// </summary>
        static Vector3 SurfaceVelocity(IMovingSurface surface, Rigidbody body, Vector3 at)
        {
            if (surface != null) return surface.PointVelocity(at);
            return body != null ? body.GetPointVelocity(at) : Vector3.zero;
        }

        bool FootTouches(BoxCollider box)
        {
            Transform t = box.transform;
            Vector3 half = Vector3.Scale(box.size, t.lossyScale) * 0.45f;
            Vector3 footCenter = t.TransformPoint(box.center);
            int n = Physics.OverlapBoxNonAlloc(footCenter + Vector3.down * 0.04f, half, overlap, t.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = overlap[i];
                if (ownSet.Contains(c) || PassesThrough(c) || HeldUnderfoot(c) || IsLowRail(c)) continue;   // R856: a rail is not footing
                if (c is MeshCollider mesh && !mesh.convex) return true;
                // Only support under the foot counts; a wall beside the foot is not ground.
                if (c.ClosestPoint(footCenter).y < footCenter.y - half.y * 0.5f) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- state

        void UpdateState(RagdollParams p, float dt)
        {
            stateTimer += dt;
            switch (State)
            {
                case PawnState.Active:
                    StateFactor = 1f;
                    break;
                case PawnState.Ragdoll:
                    StateFactor = 0f;
                    if (Diving)
                    {
                        // On the flat the slide grips (short), going downhill it gets slippery and is
                        // allowed to keep going for as long as it stays fast - the whole point of
                        // throwing yourself down a hill. Getting up keeps the speed it earned.
                        Vector3 travel = Flat(bodies[0].linearVelocity - surfaceVel);
                        bool downhill = groundFound && SlopeAngle >= 5f && Vector3.Dot(travel, Flat(groundNormal)) > 0f;
                        float steep = downhill ? Mathf.Clamp01((SlopeAngle - 5f) / 15f) : 0f;
                        SetSlideFriction(Mathf.Lerp(PawnRushPhysics != null ? PawnRushPhysics.diveSlideFriction : p.diveFriction, p.diveSlopeFriction, steep));
                        DampDiveRoll(p, dt);
                        PawnRushDiveFlat(dt);   // Pawn Rush only: flat on its front, however far it falls (R513)
                        // Pawn Rush: still up in the air the dive goes on - its clock waits at diveMinTime until it is
                        // down, and nothing gets it up before then (R513; from 15 m it got up in mid-fall at 2 x diveMaxTime).
                        bool aloft = PawnRushDiveAloft();
                        if (aloft) stateTimer = Mathf.Min(stateTimer, DiveMinTime(p));
                        // It gets up from lying on its front, never in mid-flop: a dive from standing
                        // stopped fast enough to stand straight back up out of the air.
                        bool lying = HipsTilt > 60f && groundFound && bodies[0].position.y - groundY < standHeight + 0.05f
                                     || PawnRushDiveDown;   // Pawn Rush: propped on its hands it is down all the same (R252)
                        if (lying) diveLying += dt;
                        bool settled = diveLying >= DiveLieTime(p);
                        bool fast = travel.magnitude >= DiveGetUpSpeed(p);
                        bool slowed = stateTimer >= DiveMinTime(p) && !fast;
                        bool timeUp = stateTimer >= DiveMaxTime(p) && !(steep > 0.5f && fast);
                        // R130 (승규 님 10-13: "벽이나 폰들이랑 부딪히거나 이럴 때 좌클릭 우클릭 무슨 키를 눌러도 낑긴 것 같은
                        // 거"): a dive that ended propped against a wall or a crowd of pieces never lay flat, so it waited
                        // out four times diveMaxTime (6 s) limp, whatever was pressed. Stopped is enough now: hardly
                        // moving for DiveStuckTime after diveMinTime it gets up, and a key (jump, a click, grab) pressed
                        // once it is slow gets it up at once.
                        bool still = travel.magnitude < DiveGetUpSpeed(p) * 0.6f && Mathf.Abs(bodies[0].linearVelocity.y) < 0.8f;
                        diveStill = still ? diveStill + dt : 0f;
                        bool stuck = stateTimer >= DiveMinTime(p) && diveStill >= DiveStuckTime;
                        bool asked = (input.jump || input.shove || input.grab) && stateTimer >= DiveMinTime(p) * 0.6f && !fast;
                        // R928: a dive come to rest across an edge - its chest on a floor, its hips over the drop (the royal
                        // vault's 3.3 m dive gaps onto the scales' pans and the mint landing) - found no floor under the hips, so
                        // it counted as aloft for ever and lay there frozen (a bot did for 60 s). Stuck that long it is resting
                        // on something, not flying: it gets up (standing on the edge, or falling off it into the pit).
                        if ((!aloft || stuck) && (((slowed || timeUp) && settled) || stuck || asked || stateTimer >= DiveMaxTime(p) * 2f)) BeginGetUp(p);
                    }
                    else if (knockdownHold > 0f)
                    {
                        // A hit's knockdown is time spent LYING DOWN, not time in the air: a 6 m/s hit
                        // flies for most of a second, and counting from the hit had the pawn back up the
                        // moment it landed (playtest, 09-26). Counts anyway if it never comes to rest.
                        bool down = groundFound && bodies[0].position.y - groundY < standHeight + 0.05f;
                        // R130: propped against a wall or a crowd it never lies low; at rest counts as lying all the same
                        // (it waited knockdownHold + 3 s limp before).
                        bool resting = HorizontalSpeed < 0.5f && Mathf.Abs(bodies[0].linearVelocity.y) < 0.5f;
                        if (down || resting || stateTimer > knockdownHold + 3f) knockdownLying += dt;
                        if (knockdownLying >= knockdownHold) BeginGetUp(p);
                    }
                    else if (stateTimer >= GetUpDelay(p)) BeginGetUp(p);
                    break;
                case PawnState.GettingUp:
                    float t = Mathf.Clamp01(stateTimer / Mathf.Max(0.01f, GetUpBlendTime(p)));
                    StateFactor = t * t * (3f - 2f * t);
                    if (t >= 1f)
                    {
                        State = PawnState.Active;
                        stateTimer = 0f;
                        StateFactor = 1f;
                        // The anchor has just hauled the body up to standing; let it settle.
                        freeFlight = Mathf.Max(freeFlight, 0.3f);
                        upSettle = UpSettle;
                    }
                    break;
            }
        }

        public void Knockdown(string cause) => Knockdown(cause, 0f);

        /// <summary>Knocked flat. <paramref name="hold"/> keeps it down that long (0 = getUpDelay); a new
        /// hit on a pawn that is already down starts its count again.</summary>
        public void Knockdown(string cause, float hold)
        {
            // R1116: who or what the contact that calls this was (KnockCause), taken whether it floors the pawn or not.
            var by = knockBy;
            string what = knockWhat;
            knockBy = null;
            knockWhat = null;
            if (Floating) return;   // the water catches it
            if (GiantSturdy || SeventhShrugs()) return;   // R1259: too big; a pawn on the 7th rank ploughs on
            if (KingCallShielded) return;   // on its way in to its king (R146)
            if (WardCatchesKnockdown(cause)) return;   // JY-skill-lab: under a close guard (근접 호위): a stagger instead
            DropHook();
            DropRope();
            EndClimbPose();
            if (State == PawnState.Ragdoll && !Diving)
            {
                if (hold > 0f)
                {
                    knockdownHold = hold;
                    knockdownLying = 0f;
                    stateTimer = 0f;
                }
                return;
            }
            Knockdowns++;
            LastKnockdownCause = cause;
            KwFallOff();   // Sword Fight: out of a king's procession at its walking pace, before the blow's push
            RaiseKnockedDown(cause, by, what, Diving);   // R1116 (RagdollPawn.Record.cs)
            knockdownHold = hold;
            knockdownLying = 0f;
            if (Diving)
            {
                // Already limp: the dive just turns into a real fall and waits out getUpDelay.
                Diving = false;
                stateTimer = 0f;
                SetRagdollFriction(true);
                return;
            }
            GoLimp(false);
        }

        void GoLimp(bool dive)
        {
            State = PawnState.Ragdoll;
            stateTimer = 0f;
            StateFactor = 0f;
            Diving = dive;
            diveLying = 0f;
            diveStill = 0f;
            handL.Release();
            handR.Release();
            shoveTimer = 0f;
            throwOnShoveEnd = false;
            SetRagdollFriction(true, dive);
        }

        /// <summary>
        /// Left click: a dive tackle. The pawn throws itself forward head first with both arms reaching
        /// out to shove, lands on its chest and slides. From the click until it is back up the body is
        /// limp - the flop is the joke - except the arms, which keep reaching forward (Drives,
        /// DiveReach). It floors whoever it hits (OnPartCollision), grips on the flat so it stays short,
        /// and turns slippery downhill so it beats running. It does not count as a knockdown, and the
        /// pawn gets up by itself once the slide runs out.
        /// </summary>
        void Dive(RagdollParams p)
        {
            Vector3 want = Flat(input.move);
            Vector3 dir = want.sqrMagnitude > 0.04f ? want.normalized : facing;
            Vector3 travel = Flat(ComVelocity());
            float along = Mathf.Max(0f, Vector3.Dot(travel, dir));
            // A dive adds speed but never takes any away: from a downhill tumble at 14 m/s it keeps 14.
            var q = PawnRushPhysics;   // Pawn Rush throws the dive further and higher (R246); null elsewhere
            float boost = q != null ? q.diveBoost : p.diveBoost, lift = q != null ? q.diveLift : p.diveLift;
            float speed = Mathf.Max(along, Mathf.Min(along + boost, q != null ? q.diveMaxSpeed : p.diveMaxSpeed));
            Vector3 drift = (travel - dir * Vector3.Dot(travel, dir)) * 0.3f;
            bool onGround = Grounded || coyote > 0f;
            // From a run the hop carries it out over the floor; from standing it is half that, so it
            // falls onto its front instead of gliding and landing on its feet.
            float hop = lift * Mathf.Lerp(0.5f, 1f, along / Mathf.Max(0.1f, p.moveSpeed));
            float hipsY = bodies[0].position.y;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            slideSide = -slideSide;   // alternate hips, so two tackles in a row do not look the same
            // Pawn Rush (R513): every part leaves with the same climb - the hop exactly from the floor, the body's own
            // fall plus the soften in the air - so the same dive goes the same way whatever the limbs were doing.
            bool even = q != null && q.diveHoldFlat;
            float bodyVy = ComVelocity().y;
            for (int i = 0; i < Count; i++)
            {
                Vector3 v = bodies[i].linearVelocity;
                Vector3 next = dir * speed + drift;
                // From the ground a small hop, just enough for the legs to swing out in front; in the
                // air it only softens the fall a little (no free double jump).
                if (even) next.y = onGround ? hop + carryRise : bodyVy + lift * 0.25f;
                else next.y = onGround ? Mathf.Max(v.y, hop) : v.y + lift * 0.25f;
                // Head first: everything above the hips is thrown forward faster than the legs, so the
                // body pitches onto its front and lands on its chest and arms, the skirt trailing
                // behind. (Feet first, the skirt's rim dug into the floor and the pawn flipped.)
                float up = bodies[i].position.y - hipsY;
                next += dir * (p.diveTip * up);
                next += side * (p.diveSideTip * slideSide * up);
                bodies[i].linearVelocity = next;
                // ...and every part turns with that pitch as well, so the whole body topples as one
                // onto its chest. With the speeds alone the parts only slid apart and it glided.
                bodies[i].angularVelocity = side * p.diveTip;
            }
            facing = dir;
            diveDirection = dir;
            UseStamina(p, p.diveStamina);
            GoLimp(true);
            if (q != null) Fx(SkillFxKind.CourseDive, null, bodies[0].position, dir);   // R652: the dive's sound
        }

        /// <summary>
        /// A limp body sliding on a ball of a head rolls over onto its back. Take the spin about the
        /// direction of travel out of the torso while it dives, and nothing else: it still pitches
        /// onto its front and flops however it likes.
        /// </summary>
        static readonly int[] Torso = { (int)BodyId.Hips, (int)BodyId.Chest, (int)BodyId.Head };

        void DampDiveRoll(RagdollParams p, float dt)
        {
            float keep = Mathf.Exp(-p.diveRollDamping * dt);
            Vector3 axis = diveDirection;
            foreach (int i in Torso)
            {
                var rb = bodies[i];
                float roll = Vector3.Dot(rb.angularVelocity, axis);
                rb.angularVelocity -= axis * (roll * (1f - keep));
            }
            // The roll it had already started leaves a sideways drift; bleed that off too, so the
            // slide runs where it was aimed.
            Vector3 across = Vector3.Cross(Vector3.up, axis);
            float bleed = 1f - Mathf.Exp(-DiveSideBleed * dt);
            for (int i = 0; i < Count; i++)
            {
                var rb = bodies[i];
                rb.linearVelocity -= across * (Vector3.Dot(rb.linearVelocity - surfaceVel, across) * bleed);
            }
        }

        const float DiveSideBleed = 3f;   // 1/s
        /// <summary>R130: a dive that has hardly moved this long (after diveMinTime) gets up, propped or not (s).</summary>
        const float DiveStuckTime = 0.3f;
        float diveStill;
        const float UpSettleTime = 0.4f;  // s after getting up that the run waits for an upright body

        /// <summary>
        /// 0..1: how much of the run the anchor may ask for while the pawn gets up. Towing a body
        /// that still lies on the floor at full running speed dragged it along the ground; now the
        /// legs get under it first. Only speeding up is held back: speed it already carries (a
        /// downhill dive) is kept, and stopping is as quick as ever.
        /// </summary>
        float RiseFactor()
        {
            if (State != PawnState.GettingUp && upSettle <= 0f) return 1f;
            float upright = Mathf.InverseLerp(70f, 25f, HipsTilt);
            if (State == PawnState.GettingUp) return upright * StateFactor * StateFactor;
            return Mathf.Lerp(1f, upright, upSettle / UpSettle);
        }

        void BeginGetUp(RagdollParams p)
        {
            LastRagdollTime = stateTimer;
            knockdownHold = knockdownLying = 0f;
            if (Diving)
            {
                Diving = false;
                diveCooldown = p.diveCooldown;
            }
            State = PawnState.GettingUp;
            stateTimer = 0f;
            freeFlight = Mathf.Max(freeFlight, 0.3f);
            SetRagdollFriction(false);
            Vector3 v = Flat(bodies[0].linearVelocity);
            anchorVel = v * p.momentumRetention;
            PawnRushSkid(v);   // Pawn Rush only: up from a dive, it skids on a little
            if (v.sqrMagnitude > 1f) facing = v.normalized;
            anchorPos = bodies[0].position;
        }

        void UpdateStiffness(RagdollParams p, float dt)
        {
            // Active conditions cap the stiffness; the lowest cap wins (a product would collapse to ~0.1).
            float m = 1f;
            if (contactTimer > 0f && shoveTimer <= 0f) m = Mathf.Min(m, p.contactStiffnessMultiplier);
            if (Grabbing) m = Mathf.Min(m, p.grabStiffnessMultiplier);
            if (OnSlope) m = Mathf.Min(m, SlopeStiffness(p));
            if (hitTimer > 0f) m = Mathf.Min(m, p.hitStiffnessMultiplier);
            if (Floating) m = Mathf.Min(m, 0.6f);   // loose in the water, but holding the float pose
            if (softTimer > 0f) { softTimer -= dt; m = Mathf.Min(m, softCap); }   // a soft landing (LandSoft)
            if (reelTimer > 0f) reelTimer -= dt;   // ... and its reel (Reel)
            TargetStiffness = m;
            Stiffness = Mathf.Lerp(Stiffness, m, 1f - Mathf.Exp(-p.stiffnessLerpSpeed * dt));
        }

        /// <summary>Hit by another pawn's shove: counts as "피격" for the dynamic stiffness.</summary>
        public void NotifyShoved() => hitTimer = Mathf.Max(hitTimer, P.hitRecoveryTime);

        // ---------------------------------------------------------------- locomotion

        /// <summary>
        /// The anchor is a position spring, so a hard direction change lets it stretch to the leash and
        /// pull with hipAnchorStrength * leash newtons - 1800 N, or 36 m/s^2 on this pawn, more than the
        /// acceleration setting allows. The body then overshoots and ends up travelling faster than it
        /// can run. Trim the excess off the whole body (measured at the centre of mass, so a whipping
        /// limb does not trigger it), but leave slopes, jumps and knockdowns alone: momentum earned by
        /// throwing yourself down a hill is the point of the game.
        /// </summary>
        void ClampOverspeed(RagdollParams p, float dt)
        {
            if (p.overspeedClamp <= 0.001f || State != PawnState.Active || !Grounded || OnSlope) return;
            // Measured against the anchor as well as the run speed: letting go of sprint, or getting
            // up from a dive with speed to spare, sheds it at overspeedDecay through the anchor. The
            // anchor itself never goes past the run speed otherwise, so the launch this clamp exists
            // for is still caught.
            // Over the ground: a pawn carried by a shuttle is not running any faster for it.
            float limit = Mathf.Max(TopSpeed, (anchorVel - carryVel).magnitude) * p.overspeedClamp;
            Vector3 travel = Flat(ComVelocity()) - carryVel;
            float speed = travel.magnitude;
            if (speed <= limit) return;
            Vector3 excess = travel * ((speed - limit) / speed) * Mathf.Clamp01(dt * 25f);
            foreach (var rb in bodies) if (!rb.isKinematic) rb.linearVelocity -= excess;   // R1052: a kinematic body takes no speed (12-09 build test: 22 - 55 warnings after a promotion)
        }

        void Locomotion(RagdollParams p, float dt)
        {
            Rigidbody hips = bodies[0];
            Vector3 hp = hips.position;
            UpdateWind(dt);
            if (State == PawnState.Ragdoll)
            {
                anchorPos = hp;
                anchorVel = Flat(hips.linearVelocity);
                anchor.MovePosition(anchorPos);
                leanLastVel = anchorVel;
                leanAccel = Vector3.zero;
                return;
            }

            if (Climbing || hookPhase == HookPhase.Pulling || rope != null || Floating) launched = false;
            if (launched)
            {
                // The pad worked the throw out as a clean arc; the bodies' own air damping took 0.3 m off a
                // 3 m throw. Give it back while the pawn is on the arc.
                foreach (var rb in bodies) if (!rb.isKinematic) rb.linearVelocity *= 1f + rb.linearDamping * dt;   // R1052
            }
            if (Climbing || hookPhase == HookPhase.Pulling || rope != null)
            {
                // UpdateClimb has already moved the anchor along the wall (UpdateHook moves it up the rope).
                leanLastVel = anchorVel;
                leanAccel = Vector3.zero;
                return;
            }
            if (Floating)
            {
                Float(dt);
                return;
            }

            Vector3 move = Flat(input.move);
            if (move.sqrMagnitude > 1f) move.Normalize();
            bool moving = move.sqrMagnitude > 0.0025f;
            wantsMove = moving;
            float top = TopSpeed;
            // A pawn off the ground for a moment without jumping - a bump, a hard stop, a sharp turn -
            // is still running. Keep the hips pulled down to standing height through the coyote
            // window instead of letting the anchor ride up with them: that is what turned every
            // small bump into a hop, and pressing jump on top of the hop into a huge one.
            bool planted = (Grounded || (coyote > 0f && jumpTimer <= 0f && freeFlight <= 0f && groundFound
                                        && hp.y - groundY < standHeight + 0.35f)) && holdHop <= 0f;
            // Everything below is worked out over the ground: relative to whatever the pawn stands on,
            // then carried along with it. Standing on a lift, a shuttle or a turntable the pawn stands
            // still ON it; in the air it keeps the speed of what it jumped off (a jump off a shuttle
            // lands back on the shuttle), until it lands on something else.
            airPose = Mathf.MoveTowards(airPose, planted ? 0f : 1f, AirPoseRate * dt);
            if (planted)
            {
                carryVel = groundFound ? Flat(surfaceVel) : Vector3.zero;
                carryRise = groundFound ? surfaceVel.y : 0f;
                launched = false;
                // A turntable turns the pawn with it. Only the part about the vertical: a tilting
                // platform does not tip the pawn over.
                if (groundSurface != null)
                {
                    Vector3 turned = Flat(groundSurface.DeltaRotation * facing);
                    if (turned.sqrMagnitude > 1e-6f) facing = turned.normalized;
                }
            }
            // A wind carries the frame along like a moving floor (RagdollPawn.Wind.cs).
            Vector3 frame = carryVel + windVel;
            Vector3 ownVel = Flat(hips.linearVelocity) - frame;
            float ownSpeed = ownVel.magnitude;
            // The gait is scaled to whichever speed the pawn is going for, so a run is a whole run
            // and not a sprint cut short.
            float speedN = Mathf.Clamp01(ownSpeed / Mathf.Max(0.1f, top));
            // Feet slide while travelling, lunging into a shove, or reeling from a hit; they grip when idle.
            bool sliding = moving || (anchorVel - frame).sqrMagnitude > 0.25f || shoveTimer > 0f || hitTimer > 0f || skidTimer > 0f
                           || ownSpeed > 0.6f;
            float footFriction = sliding ? HeldLoose && !moving ? p.heldFootFriction : p.footFrictionMoving : p.footFrictionIdle;
            ownFootMaterial.dynamicFriction = footFriction;
            ownFootMaterial.staticFriction = footFriction * 1.15f;
            if (FaceWithTurningHold(dt))
            {
                // R1210: a hand on the capstan's bar, the pawn faces round with it (RagdollPawn.TurningHold.cs).
            }
            else if (FaceHoldRate > 0f)
            {
                // R670: a mode holds the facing (a Sword Fight cut): turned about up only, the short way round.
                Vector3 want = Flat(FaceHold);
                if (want.sqrMagnitude > 1e-4f)
                {
                    float current = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
                    float yaw = Mathf.MoveTowardsAngle(current, Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg, FaceHoldRate * dt) * Mathf.Deg2Rad;
                    facing = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
                }
            }
            else if (moving && !Grabbing && hookPhase != HookPhase.Charging && !LassoFacesTarget && !CordFacesTarget)   // swinging the hook, it faces the aim; holding the bishop's rope, the piece on it
            {
                float current = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
                float target = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg;
                float wanted = Mathf.LerpAngle(current, target, 1f - Mathf.Exp(-p.turnResponsiveness * dt));
                // A body at speed cannot pivot on the spot; cap how fast the facing may swing. Measured
                // against the sprint, so the slower run turns more sharply than the sprint does.
                float fastN = Mathf.Clamp01(ownSpeed / Mathf.Max(0.1f, SprintTop(p)));
                float maxStep = Mathf.Lerp(1080f, p.turnRateTopSpeed, fastN) * dt * KrFaceScale;
                float delta = Mathf.Clamp(Mathf.DeltaAngle(current, wanted), -maxStep, maxStep);
                float yaw = (current + delta) * Mathf.Deg2Rad;
                facing = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            }

            // Thrown by a launch pad the pawn flies the pad's arc (carryVel is the throw): it may only nudge
            // itself launchSteer m/s off it, so it comes down on the spot the pad aims at.
            // (The set 3판's knight high jump steers a share of the run in the air: SkillAirSteer, RagdollPawn.SetThree.cs.)
            Vector3 targetVel = move * (launched ? Mathf.Min(top, Mathf.Max(p.launchSteer, top * SkillAirSteer)) : top);   // over the ground
            Vector3 ownAnchor = anchorVel - frame;
            upSettle = Mathf.Max(0f, upSettle - dt);
            float accel = (moving ? p.acceleration * RiseFactor() : StopDeceleration(p)) * (planted ? 1f : p.airControl)
                          * Mathf.Min(CcAccelScale, FloorSlipAccelScale) * SeventhAccelScale;   // the set 4판's slippery feet (PawnRushSkills/RagdollPawn.Cc.cs), a slippery floor (RagdollPawn.FloorSlip.cs)
            // Push off in steps instead of gliding: thrust peaks as each foot takes weight.
            if (p.stanceThrust > 0f && planted && moving)
            {
                // Walk: two pushes per cycle. Hop: one push while the feet are down, nothing at the
                // apex. Both waves average 1.0 so the top speed does not change either way.
                float walkPush = 1.5708f * Mathf.Abs(Mathf.Sin(gait));
                float hopPush = 3f * (1f - hopArc);
                float push = Mathf.Lerp(walkPush, hopPush, p.boundGait);
                accel *= Mathf.Lerp(1f, Mathf.Max(0.3f, push), p.stanceThrust);
            }
            float speedNow = ownAnchor.magnitude;
            if (speedNow > top + 0.1f && Vector3.Dot(ownAnchor, targetVel) > 0f)
            {
                // Momentum from a tumble or a slope: steer toward the input, shed the extra speed slowly.
                Vector3 dir = Vector3.RotateTowards(ownAnchor / speedNow, targetVel.normalized, p.turnResponsiveness * 0.5f * dt, 0f);
                ownAnchor = dir * Mathf.Max(targetVel.magnitude, speedNow - p.overspeedDecay * dt);
            }
            else ownAnchor = Vector3.MoveTowards(ownAnchor, targetVel, accel * dt);
            bool nimble = KdNimble(targetVel, frame, planted, moving, dt, ref ownAnchor);   // R1253: the knight in its dance starts, stops and turns at once
            anchorVel = ownAnchor + frame;

            Vector3 next = (nimble ? hp : anchorPos) + anchorVel * dt;
            if (HoldGlides(planted))   // R1155 (RagdollPawn.GrabHold.cs)
            {
                anchorVel = ownVel + frame;
                next = hp + anchorVel * dt;
            }
            if (!moving && shoveTimer <= 0f && !nimble)
            {
                // Idle pawns settle where they are; when shoved or tangled they stay where physics put
                // them instead of springing back to the old spot.
                bool tangled = hitTimer > 0f || contactTimer > 0f;
                float follow = tangled ? Mathf.Max(p.anchorIdleFollow, 15f) : p.anchorIdleFollow;
                // Let go right after pushing into a wall, the anchor is still inside it, ahead of a body
                // that stands still. Coming back faster than 1 / anchorDamperRatio per second the damper
                // outpulls the spring and throws the body backwards - off the ledge top it stood on
                // (autotest, 09-27). Slower than that, the body stays against the wall while it settles.
                if (pressedWall > 0f)
                    follow = Mathf.Min(follow, 0.8f / Mathf.Max(0.05f, p.anchorDamperRatio > 0.0001f ? p.anchorDamperRatio : p.damperRatio));
                next += Flat(hp - next) * (1f - Mathf.Exp(-HoldFollow(p, follow) * dt));
            }
            // In the air the anchor may only lead a little: the bell-shaped skirt meets walls at a slant,
            // so pressing into a wall would push the pawn down and kill the jump.
            float leash = planted ? p.anchorLeash * HoldPull(p, move, ownVel, top) : p.anchorLeash * p.airControl * 0.5f;
            // Pushing into something that does not give - a wall, the back of a ledge top - the anchor sat
            // a whole leash inside it and the hips spring pinned the body there at full strength. Blocked
            // for a moment, it may only lead a little (eased in, so the anchor never jumps back). A pawn
            // in the way is not "blocked": walking into someone to push them off the hill keeps the push.
            // Pawn Rush also counts a lip below the chest, which this ray passes over (R398; false everywhere else).
            bool blocked = moving && planted && ownSpeed < 0.3f && contactTimer <= 0f && !Grabbing
                           && (SolidRay(bodies[(int)BodyId.Chest].position, move.normalized, 0.5f, out _)
                               || PawnRushLowLip(hp, move.normalized));
            blockedTimer = blocked ? blockedTimer + dt : 0f;
            pressedWall = blocked ? 0.5f : pressedWall - dt;
            blockCap = blockedTimer > 0.1f
                ? Mathf.Lerp(Mathf.Min(blockCap, leash), p.anchorBlockedLeash, 1f - Mathf.Exp(-4f * dt))
                : 10f;
            leash = Mathf.Min(leash, blockCap);
            if (shoveTimer > 0f)
            {
                // The shove is a short step into the target: the anchor leads the hips forward.
                next += facing * (p.shoveLunge / Mathf.Max(0.05f, p.shoveDuration) * dt);
                leash += p.shoveLunge;
            }
            // Pawn Rush: leaving the ground, the anchor comes in to the air leash at a rate its damper takes (R398).
            leash = PawnRushAirLeash(leash, planted, hp, move, p, dt);

            Vector3 offset = Flat(next - hp);
            // Reversing direction leaves the anchor behind the still-moving body, and the anchor
            // spring then yanks the hips backwards at up to hipAnchorStrength * leash newtons - which
            // is how pressing the opposite key launched the pawn faster than it can run. Limit how far
            // the anchor may TRAIL, and the yank is limited with it. Leading is untouched.
            if (p.anchorBrakeLeash > 0.001f)
            {
                Vector3 travel = ownVel;
                // Only a body really running the other way. A pawn pushing into a wall has the anchor
                // up to a leash deep inside it, and rebounds off the wall at a few tenths of a m/s; the
                // old 0.2 m/s gate took that for a reversal, snapped the anchor 0.3 m back in one step,
                // and the joint damper turned that jump into a 3.8 m/s kick backwards - off the ledge
                // the pawn had just climbed onto (the playtest bounce).
                if (travel.sqrMagnitude > BrakeMinSpeed * BrakeMinSpeed && Vector3.Dot(offset, travel) < 0f)
                {
                    Vector3 back = travel.normalized;
                    float trailing = -Vector3.Dot(offset, back);
                    if (trailing > p.anchorBrakeLeash)
                    {
                        Vector3 fix = back * (trailing - p.anchorBrakeLeash);
                        next += fix;
                        offset += fix;
                    }
                }
            }
            float distance = offset.magnitude;
            if (distance > leash)
            {
                Vector3 dir = offset / distance;
                next.x = hp.x + dir.x * leash;
                next.z = hp.z + dir.z * leash;
                float bodyAlong = Vector3.Dot(ownVel, dir);
                float anchorAlong = Vector3.Dot(anchorVel - frame, dir);
                if (anchorAlong > bodyAlong) anchorVel -= dir * (anchorAlong - Mathf.Max(0f, bodyAlong));
            }
            next = HoldEases(p, next, hp, ownVel + frame, dt);   // R1155 (RagdollPawn.GrabHold.cs)
            // Running lifts the hips a little so the one-piece legs swing clear instead of scraping.
            // Airborne: ride along with the hips (one step ahead) so the vertical drive never brakes a jump.
            float lift = Gait(p.runLift, p.sprintLift) * Mathf.Clamp01((anchorVel - frame).magnitude / Mathf.Max(0.1f, top));
            landDip = Mathf.MoveTowards(landDip, 0f, dt * 0.8f);
            if (planted && !wasGrounded && p.landingDip > 0f)
                landDip = Mathf.Max(landDip, p.landingDip * Mathf.Clamp01(-(hips.linearVelocity.y - carryRise) / 6f));
            wasGrounded = planted;
            // The sprint bounds: the hips rise as the legs fling apart (twice a cycle, or once for a
            // hop). The run walks: the hips ride exactly on the legs. A straight leg swung out by some
            // angle is shorter by reach * (1 - cos angle), so the hips come down by that much as the
            // legs spread and are highest as they pass - the feet stay on the floor all the time
            // instead of the body riding up on them (which is what made the first run float).
            float spread = Mathf.Abs(Mathf.Sin(gait));
            float sprintWave = Mathf.Lerp(spread, hopArc, p.boundGait);
            float legAngle = Mathf.Abs(LegSwing(p) * Mathf.Clamp01(speedN * 1.5f) * Mathf.Sin(gait));
            float legDrop = legReach * (1f - Mathf.Cos(legAngle * Mathf.Deg2Rad));
            float runBob = p.stepBob * (1f - spread) - p.runLegDrop * legDrop;
            float bob = Gait(runBob, p.sprintBob * sprintWave) * speedN;
            // A skill's stance (Sword Fight): the hips come down by what its split legs lose, eased (down faster than back
            // up, so a stance let go never pops the hips); its legs are not the gait's, so the gait's bob is left out.
            float stanceWant = !planted || !groundFound ? 0f : PrayStance(out float pray) ? pray : Mathf.Clamp(SkillStance, 0f, 0.12f);   // (R1251: a bishop on his knees)
            stanceNow = Mathf.MoveTowards(stanceNow, stanceWant, (stanceWant > stanceNow ? 0.5f : 0.3f) * dt);
            float gaitShare = 1f - Mathf.Clamp01(stanceNow / 0.01f);
            // On a lift the floor will have moved by the end of this step; aim for where it will be.
            next.y = planted && groundFound
                ? PawnRushStandY(groundY) + surfaceVel.y * dt + standHeight + (lift + bob) * gaitShare - landDip - strideDrop - stanceNow
                : hp.y + hips.linearVelocity.y * dt
                  // Thrown by a pad, lead by where gravity will have the hips, not where they would coast to:
                  // the step-ahead anchor held a thrown body up a little (0.15 m higher, 0.1 s longer, 0.2 m long).
                  + (launched ? Physics.gravity.y * dt * dt : 0f);
            anchorPos = next;
            anchor.MovePosition(anchorPos);

            // The anchor's rotation is the hips' balance target (upright + facing + lean); the anchor
            // joint's angular drives pull the hips toward it (implicit, so stiff values stay stable).
            // The running lean belongs to the direction of travel. Turning round (W then S, A then
            // D) the body spins 180 degrees while still moving the old way, and a forward lean
            // carried round that spin swept sideways across the camera - the side-to-side sway on
            // every reversal. It fades out while the pawn is not going where it faces.
            float align = ownAnchor.sqrMagnitude > 0.25f ? Mathf.Clamp01(Vector3.Dot(ownAnchor.normalized, facing)) : 1f;
            leanAlign = Mathf.MoveTowards(leanAlign, align * align * HoldRunsUp(), 6f * dt);   // (R1155: RagdollPawn.GrabHold.cs)
            // Each footfall drives the body forward a little more (the push-off), then it rises.
            float drive = Posture(p.runDrive, p.sprintDrive) * (1f - spread) * speedN;
            float lean = (Posture(p.runLean, p.sprintLean) * speedN + drive) * leanAlign;
            if (shoveTimer > 0f) lean += p.shoveLean;
            else if (input.grab && !Grabbing) lean += p.grabLean;
            lean -= LassoLeanBack + CordLeanBack;   // 10-26: the Pawn Rush bishop hauling on its rope leans back (RagdollPawn.BishopLasso.cs)
            lean += PawnRushSlopeLean(planted);   // Pawn Rush only: into a climb, back from a descent
            // Rolling toward the stance leg reads as weight when the legs alternate. With both legs
            // together there is no stance side, so the same roll reads as a limp - fade it out.
            float roll = Posture(p.stepRoll, p.sprintRoll) * Mathf.Sin(gait) * speedN * (1f - p.boundGait) * leanAlign;
            anchor.MoveRotation(ReelLean() * StoleLean(dt) * HoldLean(p, dt) * LeanIntoAcceleration(p, dt) * Quaternion.AngleAxis(BodyTurn + SkillTurn + CordTurn, Vector3.up) * Quaternion.LookRotation(facing, Vector3.up)
                                * Quaternion.Euler(lean + Mathf.Clamp(SkillLean, -12f, 15f) + PrayLean, 0f, roll + CordRoll));   // (PrayLean: a bishop's deep bow, R1251)
            ClampOverspeed(p, dt);
        }

        void Jump(RagdollParams p, float dt)
        {
            // A jump on the wall is a kick-off (UpdateClimb); held by someone it powers the struggle.
            if (Climbing || Floating || heldTimer > 0.15f && !HeldMayJump || hookPhase == HookPhase.Pulling || rope != null)
            {
                jumpBuffered = 0f;
                return;
            }
            // Hanging off a ledge by the hands, holding forward is enough to climb onto it: after a
            // moment it does the same vault the jump button does. (Only the jump used to, so holding
            // W under a ledge just dangled there.)
            bool onLedge = handL.HoldingLedge || handR.HoldingLedge;
            ledgePush = onLedge && !Grounded && Vector3.Dot(Flat(input.move), facing) > 0.5f ? ledgePush + dt : 0f;
            bool autoVault = ledgePush >= 0.35f && !pullUpUsed;
            // Pawn Rush (R513): a press the pawn could not jump on yet is kept a moment (input.jump everywhere else).
            bool pressed = PawnRushJumpPressed(input.jump, dt);
            if ((!pressed && !autoVault) || State == PawnState.Ragdoll) return;
            bool fromGround = coyote > 0f && airTimer <= 0f && !autoVault && !HoldOffFeet;   // (R1155: RagdollPawn.GrabHold.cs)
            bool pullUp = !fromGround && !pullUpUsed && onLedge;
            if (!fromGround && !pullUp) return;
            ledgePush = 0f;
            jumpBuffered = 0f;
            float up = JumpSpeed(p) * (pullUp ? p.pullUpFactor : 1f);
            // Pawn Rush (R513): from the floor, the kick that tops the hips out where a jump from standing height would -
            // not while a skill is carrying the body (the pawn's F then Space keeps its own climb; ROYAL_CARRIAGE_YARD §13).
            bool exact = fromGround && PawnRushJumpExact && !BodyCarried;
            if (exact) up = PawnRushTakeoff(up);
            // R856: from on top of a low rail, no higher than from the floor beside it (the coyote time off it too).
            if (fromGround && LowRailTakeoff(p, ref up)) exact = false;
            riseExact = exact;
            // A pressed spring key (the Royal Library's typewriter, pr/2) adds a small boost only to an actual grounded jump.
            if (fromGround && Grounded && groundCollider != null &&
                groundCollider.GetComponentInParent<IJumpSpringSurface>() is IJumpSpringSurface spring)
                up += Mathf.Clamp(spring.TakeJumpBonus(Hips.position), 0f, 2f);
            up *= SkillJumpScale;   // JY-skill-lab: a rook's chain wound round it jumps lower (RagdollPawn.KitTwo.cs)
            Vector3 toward = Vector3.zero;
            if (pullUp)
            {
                // Vault: let go of the ledge and spring up; Mantle() carries the pawn over once its feet clear the top.
                PawnHand ledgeHand = handL.HoldingLedge ? handL : handR;
                vaultTop = ledgeHand.HeldCollider.bounds.max.y;
                toward = Flat(ledgeHand.Center - bodies[0].position);
                vaultDirection = toward.sqrMagnitude > 1e-4f ? toward.normalized : facing;
                toward = vaultDirection * 1.5f;
                vaultTimer = 0.8f;
                handL.Release(0.35f);
                handR.Release(0.35f);
            }
            for (int i = 0; i < Count; i++)
            {
                Vector3 v = bodies[i].linearVelocity + toward;
                // SET the rise, never add to it. Adding stacked the jump on top of whatever the body
                // was already doing, so jumping out of a bump went twice as high as a clean jump.
                // Measured from the floor it leaves: off a lift going up at 3 m/s the old rule gave a
                // 1.5 m/s hop, off one going down a jump 7.5 m/s strong.
                // Pawn Rush (R513): exactly that for every part, so no limb still on its way down kicks the floor
                // as the body leaves it.
                v.y = exact ? up + carryRise : Mathf.Max(v.y, up + (fromGround ? carryRise : 0f));
                if (!bodies[i].isKinematic) bodies[i].linearVelocity = v;   // R1052
            }
            if (exact)
            {
                // Pawn Rush (R513): the anchor starts the climb level with the hips. Standing it sits where the stride
                // wants them - the sprint's bound up to 0.12 m over the hips that lag under it - and sent from there to
                // "the hips, a step on" it went down that far in one step: its damper threw the body down with it and a
                // sprint jump left with 2 m/s less, 0.3 to 0.6 m short (measured, LabAutoTest.PawnRushMove; PITFALLS 20).
                Vector3 at = anchor.position;
                anchor.position = new Vector3(at.x, bodies[0].position.y, at.z);
            }
            airTimer = 0.2f;
            jumpTimer = 0.5f;
            freeFlight = Mathf.Max(freeFlight, 0.5f);
            coyote = 0f;
            Grounded = false;
            if (pullUp) pullUpUsed = true;
            // A jump off the ground climbs the same however fast the pawn was going (GuardJumpRise).
            riseVel = ComVelocity().y;
            riseBudget = fromGround ? (exact ? RiseBudget * 2f : RiseBudget) : 0f;
            if (fromGround) HoldLeap(p, up);   // R1155
            SoundJump(pullUp);   // R652: the jump's sound (RagdollPawn.CourseSounds.cs)
        }

        const float RiseTolerance = 0.05f;   // m/s a step: the guard ignores model error below this
        const float RiseStepLimit = 0.5f;    // m/s lost in one step is a knock (a beam, a ceiling): not the guard's
        const float RiseBudget = 1.5f;       // m/s the guard may give back over a whole jump
        const float RiseGainLimit = 1f;      // Pawn Rush: m/s gained in one step that is a shove, not the jump's (R513)

        /// <summary>
        /// Holds a jump to the climb it was given. On the way up nothing should take vertical speed off
        /// the body but gravity and air damping; whatever else does (the hips spring, a limb pushing
        /// the wrong way while the sprint pose straightens out) is handed back, so a sprint jump goes
        /// as high as a standing one (playtest, 10-08: it went lower). It never adds height a clean jump
        /// would not have: it only tops up to the ballistic climb. A real knock - more than
        /// RiseStepLimit gone in one step - ends it, as does anything that takes the body over (a hit,
        /// a grab, a wall, a rope, the hook, a dive, a launch, a skill dash), the apex, or the ground.
        /// </summary>
        void GuardJumpRise(float dt)
        {
            if (riseBudget <= 0f) return;
            if (State != PawnState.Active || Grounded || Climbing || rope != null || Floating || BeingHeld || Diving
                || hitTimer > 0f || launched || hookPhase == HookPhase.Pulling || HoldingEnvironment()
                || dashing)   // a Pawn Rush skill dash steers the body itself (the rook's charge out of the air)
            {
                riseBudget = 0f;
                return;
            }
            float mass = 0f, damping = 0f;
            foreach (var rb in bodies)
            {
                mass += rb.mass;
                damping += rb.mass * rb.linearDamping;
            }
            float want = (riseVel + Physics.gravity.y * RiseGravityScale * dt) * Mathf.Max(0f, 1f - damping / Mathf.Max(0.01f, mass) * dt);
            if (want <= 0f)
            {
                riseBudget = 0f;
                return;
            }
            float vy = ComVelocity().y;
            float lost = want - vy;
            if (lost > RiseStepLimit)
            {
                riseBudget = 0f;
                return;
            }
            if (lost > RiseTolerance)
            {
                float give = Mathf.Min(lost, riseBudget);
                foreach (var rb in bodies) if (!rb.isKinematic) rb.linearVelocity += Vector3.up * give;   // R1052
                riseBudget -= give;
                vy += give;
                RiseTopUps++;
            }
            else if (-lost > RiseTolerance && riseExact && !BodyCarried)
            {
                // Pawn Rush (R513): more climb than the arc comes off too - a foot kicking the floor as the jump pose
                // swings the legs, the stride's spring - so every jump tops out at the same height. More than
                // RiseGainLimit in one step is a real shove up (a pad, a hit, a skill), not the jump's: the hold ends.
                float extra = -lost;
                if (extra > RiseGainLimit)
                {
                    riseBudget = 0f;
                    return;
                }
                foreach (var rb in bodies) if (!rb.isKinematic) rb.linearVelocity -= Vector3.up * extra;   // R1052
                vy -= extra;
                RiseTopUps++;
            }
            riseVel = vy;
        }

        /// <summary>
        /// The left click. Holding something: a lunge, then let go (a throw). Otherwise: a dive.
        /// A pawn being held never gets here - Struggle() has already taken the click as a thrash.
        /// </summary>
        void Shove(RagdollParams p)
        {
            if (Floating)
            {
                if (input.shove) Thrash();
                return;
            }
            if (input.shove && State == PawnState.Active && shoveCooldown <= 0f && !Climbing && rope == null)
            {
                if (Grabbing)
                {
                    shoveTimer = p.shoveDuration;
                    shoveCooldown = p.shoveDuration + 0.25f;
                    throwOnShoveEnd = true;
                }
                else if (diveCooldown <= 0f) Dive(p);
            }
            if (throwOnShoveEnd && shoveTimer <= 0f)
            {
                handL.Release(0.4f);
                handR.Release(0.4f);
                throwOnShoveEnd = false;
            }
        }

        /// <summary>After a ledge vault, once the feet clear the top, nudge the pawn over the edge.</summary>
        void Mantle(float dt)
        {
            if (vaultTimer <= 0f) return;
            vaultTimer -= dt;
            if (State == PawnState.Ragdoll)
            {
                vaultTimer = 0f;
                return;
            }
            float feet = Mathf.Min(footL.bounds.min.y, footR.bounds.min.y);
            if (feet < vaultTop + 0.02f) return;
            float along = Vector3.Dot(Flat(bodies[0].linearVelocity), vaultDirection);
            if (along < 2.5f) AddVelocity(vaultDirection * (2.5f - along));
            anchorVel = vaultDirection * Mathf.Max(2.5f, anchorVel.magnitude);
            vaultTimer = 0f;
        }

        public bool HoldingEnvironment() => IsEnvironmentGrip(handL) || IsEnvironmentGrip(handR);

        static bool IsEnvironmentGrip(PawnHand h) =>
            h.IsHolding && (h.HeldBody == null || h.HeldBody.isKinematic);

        // ---------------------------------------------------------------- 전력질주 / 스테미나

        static float SprintTop(RagdollParams p) => Mathf.Max(p.moveSpeed, p.sprintSpeed);

        /// <summary>
        /// Leans the whole body into whatever the legs are doing to it: back while braking, forward
        /// while speeding up, inward round a curve - in the WORLD frame, so it does not care which
        /// way the body happens to face mid-spin. That is what stops a reversal rocking the pawn:
        /// the brake and the run-up afterwards push the same way, so the body leans once, steadily,
        /// and comes back upright. The old turn lean was worked out from how fast the FACING
        /// swung, which a 180 degree spin maxes out and a mouse turn (the direction jumps a little
        /// every frame) made flicker left and right. Smoothed over ~0.1 s; accelLean 1 is the lean
        /// that balances the push exactly, turnLean / sprintTurnLean cap it.
        /// </summary>
        Quaternion LeanIntoAcceleration(RagdollParams p, float dt)
        {
            Vector3 accel = (anchorVel - leanLastVel) / Mathf.Max(dt, 1e-4f);
            leanLastVel = anchorVel;
            // (R1155: in a hold the anchor is at the end of its leash and jerks as the two bodies do. Leaning into that the one that pulls trembled,
            // its hips 10 degrees to and fro 15 times a second; there HoldLean leans it.)
            leanAccel = Vector3.Lerp(leanAccel, InHold ? Vector3.zero : Flat(accel), 1f - Mathf.Exp(-10f * dt));
            float cap = Mathf.Tan(Mathf.Clamp(Posture(p.turnLean, p.sprintTurnLean), 0f, 45f) * Mathf.Deg2Rad);
            Vector3 tilt = Vector3.ClampMagnitude(leanAccel * (p.accelLean / 9.81f), cap);
            return Quaternion.FromToRotation(Vector3.up, (Vector3.up + tilt).normalized);
        }

        /// <summary>A gait number between its run value and its sprint value, by how far into the sprint.</summary>
        float Gait(float run, float sprint) => Mathf.Lerp(run, sprint, sprintBlend);

        /// <summary>
        /// Like Gait, for how far the body bends (lean, chest, roll, the lean into a turn): in the air it
        /// is the run's. The sprint's lean (hips 12 + 7, chest 16 degrees against the run's 8 + 4 and 10)
        /// carried into a jump kept the head lower than a run's jump all the way up, so a sprint jump
        /// read as a smaller jump (playtest, 10-08).
        /// </summary>
        float Posture(float run, float sprint) => Mathf.Lerp(run, sprint, sprintBlend * (1f - airPose));

        const float AirPoseRate = 8f;        // 1/s: the lean straightens over 0.125 s after take-off

        /// <summary>
        /// The hip joint stops a thigh at 60-75 degrees (RagdollLabBuilder). Commanding more does
        /// not swing the leg further: the drive shoves it into the stop, the excess spills into the
        /// sideways axis (up to 35 degrees) and the foot kicks out to the side, and past 90 degrees
        /// the target on the far side is more than 180 away so the drive pushes the WRONG way until
        /// the target comes back round. That is the sideways leg flicking seen from behind at
        /// the old 140 degree sprint. So the swing is capped at the joint's range.
        /// </summary>
        const float HipSwingLimit = 60f;

        /// <summary>The reversal brake (anchorBrakeLeash) acts only above this ground speed.</summary>
        const float BrakeMinSpeed = 1f;

        float LegSwing(RagdollParams p) => Mathf.Min(Gait(p.legSwing, p.sprintLegSwing), HipSwingLimit);

        /// <summary>
        /// Holding sprint blends the run into the approved big run (sprintSpeed and the sprint gait)
        /// and spends stamina while the pawn is actually going somewhere. Running dry leaves it
        /// Exhausted until the pool is back to sprintResume, so the sprint cannot stutter at zero.
        /// </summary>
        void UpdateSprint(RagdollParams p, float dt)
        {
            if (Exhausted && stamina >= p.sprintResume * p.climbStaminaMax) Exhausted = false;
            bool moving = Flat(input.move).sqrMagnitude > 0.04f;
            Sprinting = input.sprint && moving && State == PawnState.Active && !Climbing && !Floating && !Exhausted
                        && hookPhase != HookPhase.Charging && hookPhase != HookPhase.Pulling
                        && (!BeingHeld || HeldMaySprint(p)) && stamina > 0f && p.sprintSpeed > p.moveSpeed + 0.01f && pieceStats.Sprint;
            if (Sprinting)
            {
                UseStamina(p, p.sprintDrain * dt);
                // The step that empties the pool ends the sprint: Exhausted and Sprinting never
                // overlap (the HUD, the camera and the network bits all read both).
                if (Exhausted) Sprinting = false;
            }
            sprintBlend = Mathf.MoveTowards(sprintBlend, Sprinting ? 1f : 0f, p.sprintBlendSpeed * dt);
        }

        /// <summary>Every stamina cost goes through here: climbing, sprinting, thrashing, diving.</summary>
        void UseStamina(RagdollParams p, float amount)
        {
            amount *= SeventhStaminaScale;   // R1259
            if (amount <= 0f) return;
            amount *= KrStaminaCost;   // R1253: the knight's rage hardly tires (RagdollPawn.KnightRush.cs)
            stamina = Mathf.Max(0f, stamina - amount);
            staminaIdle = 0f;
            if (stamina <= 0f) Exhausted = true;
        }

        /// <summary>One pool, one recovery: back on its feet, doing nothing tiring, after a breather.</summary>
        void UpdateStamina(RagdollParams p, float dt)
        {
            staminaIdle += dt;
            bool resting = Grounded && State == PawnState.Active && !Climbing && rope == null && !Sprinting && !BeingHeld
                           && staminaIdle >= p.staminaRecoverDelay;
            if (resting) stamina += p.climbRecover * dt;
            stamina = Mathf.Min(stamina, p.climbStaminaMax);
        }

        /// <summary>
        /// The fix for pawns hopping on their own. Hard stops, sharp turns and big leg swings all end
        /// up pushing the body off the floor now and then (the one-piece legs pole-vault it), and a
        /// body already rising gets no help back down. While the pawn is standing on something and
        /// has no business leaving it - no jump, vault, climb, get-up, hit or grab - it may not come
        /// off the surface faster than launchClamp. Measured at the centre of mass and relative to
        /// whatever it stands on, so running up a slope or riding another pawn is untouched.
        /// </summary>
        void GuardLaunch(RagdollParams p)
        {
            bool cutting = false;
            if (p.launchClamp > 0.001f && State == PawnState.Active && !Climbing && rope == null && !Floating && hookPhase != HookPhase.Pulling
                && freeFlight <= 0f && jumpTimer <= 0f && vaultTimer <= 0f && topOutTimer <= 0f
                && hitTimer <= 0f && !BeingHeld && !HoldingEnvironment()
                && groundFound && (Grounded || coyote > 0f))
            {
                Vector3 n = groundNormal.y > 0.5f ? groundNormal : Vector3.up;
                Vector3 v = ComVelocity() - surfaceVel;
                float away = Vector3.Dot(v, n);
                if (away > p.launchClamp)
                {
                    Vector3 cut = n * (away - p.launchClamp);
                    foreach (var rb in bodies) if (!rb.isKinematic) rb.linearVelocity -= cut;   // R1052
                    cutting = true;
                    if (!launchCut && away > p.launchClamp + 0.5f) HopsCaught++;
                }
            }
            launchCut = cutting;
        }

        /// <summary>Velocity of the whole pawn (its centre of mass).</summary>
        Vector3 ComVelocity()
        {
            Vector3 momentum = Vector3.zero;
            float mass = 0f;
            foreach (var rb in bodies)
            {
                momentum += rb.linearVelocity * rb.mass;
                mass += rb.mass;
            }
            return momentum / Mathf.Max(0.001f, mass);
        }

        // ---------------------------------------------------------------- 물 (floating)

        /// <summary>
        /// Into the water once the hips are down at a WaterZone's surface; out once they are well clear of
        /// it (so the swell cannot flicker it), which in practice is the respawn taking the pawn away.
        /// </summary>
        void SenseWater(RagdollParams p)
        {
            bool wet = WaterZone.SurfaceAt(bodies[0].position, out float surface, Floating ? 0.4f : 0.05f);
            if (wet && !Floating) StartFloating(p);
            else if (!wet && Floating) Floating = false;
            if (!Floating) return;
            waterSurface = surface;
            Grounded = false;   // no footing, no stamina recovery, no coyote jump
        }

        void StartFloating(RagdollParams p)
        {
            Floating = true;
            LetGo(0.5f);           // off the wall, hands empty
            shoveTimer = 0f;
            throwOnShoveEnd = false;
            // Knocked down (or sliding) on the way in: the water catches it and it comes up to float.
            if (State == PawnState.Ragdoll) BeginGetUp(p);
            // A different phase of the swell for each pawn, so a pool of them does not bob in step.
            floatPhase = (GetInstanceID() & 1023) / 1023f * Mathf.PI * 2f;
        }

        float floatPhase;

        /// <summary>
        /// Bob on the surface. Every body gets the same lift - a spring toward hips-at-FloatDepth-under, on
        /// a gentle swell that is a pure function of the shared clock - plus water drag. The anchor lets
        /// go (its linear springs are off while floating, Drives) and only keeps the pawn upright.
        /// </summary>
        void Float(float dt)
        {
            Rigidbody hips = bodies[0];
            anchorPos = hips.position;
            anchorVel = Flat(hips.linearVelocity);
            anchor.MovePosition(anchorPos);
            anchor.MoveRotation(Quaternion.LookRotation(facing, Vector3.up));
            leanLastVel = anchorVel;
            leanAccel = Vector3.zero;
            carryVel = Vector3.zero;
            carryRise = 0f;
            double wave = ObstacleClock.Now * (2.0 * Math.PI / SwellPeriod) + floatPhase;
            float surface = waterSurface + SwellHeight * (float)Math.Sin(wave % (2.0 * Math.PI));
            float g = -Physics.gravity.y;
            float low = surface - FloatDepth - hips.position.y;   // positive: the hips are too deep
            float lift = Mathf.Clamp(g + FloatSpring * low, 0f, 2.5f * g);
            float drag = Mathf.Exp(-FloatDrag * dt);
            foreach (var rb in bodies)
            {
                Vector3 v = rb.linearVelocity;
                rb.AddForce(new Vector3(0f, lift - FloatDamping * v.y, 0f), ForceMode.Acceleration);
                rb.linearVelocity = new Vector3(v.x * drag, rb.linearVelocity.y, v.z * drag);
                rb.angularVelocity *= Mathf.Exp(-2f * dt);
            }
        }

        /// <summary>Left click in the water: a splash of arms and legs that achieves nothing. No stamina.</summary>
        void Thrash()
        {
            input.shove = false;
            Thrashes++;
            var p = P;
            struggleTimer = p.struggleBurst;
            struggleFlip = -struggleFlip;
            Vector3 side = Vector3.Cross(Vector3.up, facing) * (0.8f * struggleFlip);
            bodies[(int)BodyId.Chest].AddForce(Vector3.up * 1.2f + side, ForceMode.VelocityChange);
            bodies[(int)BodyId.ArmL].AddForce(-side + Vector3.up, ForceMode.VelocityChange);
            bodies[(int)BodyId.ArmR].AddForce(side + Vector3.up, ForceMode.VelocityChange);
        }

        // ---------------------------------------------------------------- 버둥대기

        /// <summary>
        /// Thrashing out of a grab: a meter, so it takes a readable time every go. Every left click fills it; pulling away
        /// from the captor (struggleAwayBonus) or jumping as you click (struggleJumpBonus) fills it faster, and each
        /// further piece holding on makes it harder (struggleCrowd). It leaks away when the clicks stop, so a slow tap
        /// never gets out. When it is full every hand on the pawn lets go, they are pushed apart, and nobody can grab it
        /// again for struggleFreeTime.
        ///
        /// What fills it (struggleByForce):
        ///   by repulsion (R1155, dy 12-24): a click throws the body against the grip, through the part being held, and the
        ///     impulses really put on it add up (struggleBuilt, N s) until they are more than the hands on it can bear. A
        ///     throw is harder in a fast mash, pulling, jumping and near the end, and weaker when the body has had no time
        ///     to coil up again, so one captor's grip holds about 2 to 3 s whatever the pace of the clicks (3 to 4 s until 12-28). A captor who
        ///     lets go takes their share of the grip along: what is built up can then be enough at once.
        ///   by count (R1155): 1 / struggleTaps a click - 24 clicks standing still, about 17 with both bonuses - and the
        ///     shake is only the look.
        /// Neither is the joint snapping: that made one click enough, or twenty-four not enough, depending on the shake.
        /// Beside it the captor runs out of breath, the sooner the more this one does against it (R1155 12-28: HoldTires).
        /// </summary>
        void Struggle(RagdollParams p, float dt)
        {
            heldTimer -= dt;
            struggleTimer -= dt;
            grabImmune -= dt;
            struggleRush = Mathf.Max(0f, struggleRush - dt);
            sinceStruggleTap += dt;
            sinceJumpPress = input.jump ? 0f : sinceJumpPress + dt;
            if (!BeingHeld)
            {
                holder = null;
                heldCollider = null;
                escapeProgress = struggleBuilt = 0f;
                captorsLeft = 1f;
                return;
            }
            bool byForce = p.struggleByForce >= 0.5f;
            int captors = Captors();
            if (captors > 0) captorsLeft = CaptorsLeft();
            float grip = ChessFight.Network.StruggleMeter.Grip(captors, p.struggleCrowd, p.struggleCrowdMax);
            float bears = Mathf.Max(1f, OneBears(p) * grip);
            if (byForce) escapeProgress = struggleBuilt / bears;
            if (sinceStruggleTap > p.struggleGrace) escapeProgress = Mathf.Max(0f, escapeProgress - p.struggleDecay * dt);
            struggleBuilt = escapeProgress * bears;
            if (State == PawnState.Ragdoll) return;
            Vector3 away = holder != null ? Flat(bodies[0].position - holder.Hips.position) : -facing;
            bool clicked = input.shove;
            if (clicked) StruggleClick(p, byForce, captors, grip, bears, away);
            // (nobody left holding: it is let go, not broken free)
            if (escapeProgress >= 1f - 1e-4f && (clicked || captors > 0)) BreakFree(p, away, byForce, grip);
        }

        void StruggleClick(RagdollParams p, bool byForce, int captors, float grip, float bears, Vector3 away)
        {
            input.shove = false;            // this tap is a struggle, not a dive
            float since = sinceStruggleTap;
            sinceStruggleTap = 0f;
            UseStamina(p, ClickCosts(p));
            struggleTimer = p.struggleBurst;
            struggleFlip = -struggleFlip;
            struggleRush = Mathf.Min(1f, struggleRush + ChessFight.Network.StruggleMeter.RushPerClick);

            bool pulling = PullsAway(away);
            bool jumping = sinceJumpPress < 0.25f;
            float boost = (pulling ? p.struggleAwayBonus : 1f) * (jumping ? p.struggleJumpBonus : 1f);
            // Out of stamina it still works, at half the rate: being stuck for good is no fun. (Not where it costs none: struggleStamina.)
            bool tired = ClickCosts(p) > 0f && stamina <= 0f;
            if (!byForce)
            {
                float gain = ChessFight.Network.StruggleMeter.Gain(p.struggleTaps, boost, grip, tired);
                escapeProgress += gain;
                TiresCaptors(p, ChessFight.Network.StruggleMeter.Tires(gain * bears, p.holdDrainThrow, captors));
            }

            // The shake, through the part being held, so the grip takes it rather than the skirt.
            // It gets wilder as the meter fills, so the escape is something both players see coming.
            float punch = ChessFight.Network.StruggleMeter.Shake(p.struggleShake, p.struggleRushBonus, struggleRush, boost, escapeProgress);
            float rise = jumping ? 0.4f : 0.15f;
            if (byForce)
            {
                // What the body is thrown with is what counts, no more and no less.
                float slant = Mathf.Sqrt(1f + rise * rise);
                float thrown = ChessFight.Network.StruggleMeter.Throw(punch * slant * (tired ? 0.5f : 1f), since, p.struggleWindUp,
                    p.struggleThrowMost, OneBears(p), Fastest(p));
                TiresCaptors(p, ChessFight.Network.StruggleMeter.Tires(thrown, p.holdDrainThrow, captors));
                struggleBuilt += thrown;
                escapeProgress = struggleBuilt / bears;
                if (escapeProgress >= 1f - 1e-4f) return;   // out: the burst takes this throw's place
                punch = thrown / slant;
            }
            Vector3 side = Vector3.Cross(Vector3.up, facing) * (punch * struggleFlip);
            Vector3 lift = Vector3.up * (punch * rise);
            Rigidbody held = heldCollider != null && ColliderOwner.ContainsKey(heldCollider)
                ? BodyOf(heldCollider) : bodies[(int)BodyId.Chest];
            held.AddForce(side + lift, ForceMode.Impulse);
            bodies[(int)BodyId.ArmL].AddForce(-side * 0.5f, ForceMode.Impulse);
            bodies[(int)BodyId.ArmR].AddForce(side * 0.5f, ForceMode.Impulse);
            if (!byForce || captors < 2)
            {
                if (holder != null) holder.bodies[(int)BodyId.Chest].AddForce(-side * 0.35f, ForceMode.Impulse);
                return;
            }
            // Between several the jerk is shared.
            foreach (var other in All)
                if (other != null && other != this && other.HasHandOn(this))
                    other.bodies[(int)BodyId.Chest].AddForce(-side * (0.35f / captors), ForceMode.Impulse);
        }

        /// <summary>Pulling: steering away from the captor, or against the way it is hauling this one.</summary>
        bool PullsAway(Vector3 away)
        {
            Vector3 want = Flat(input.move);
            Vector3 haul = holder != null ? Flat(holder.Hips.linearVelocity) : Vector3.zero;
            return want.sqrMagnitude > 0.04f
                   && ((away.sqrMagnitude > 1e-4f && Vector3.Dot(want.normalized, away.normalized) > 0.3f)
                       || (haul.sqrMagnitude > 0.25f && Vector3.Dot(want.normalized, haul.normalized) < -0.3f)
                       || HeldHauls(want));
        }

        /// <summary>What one captor bears of the clicks' repulsion (N s). The yard's eagle (no holder) has it in its talons, not in a hand: getting out of
        /// those takes as long as it always did.</summary>
        float OneBears(RagdollParams p) => holder == null ? TalonsBear : EndlessHold ? EndlessBears : p.struggleGripForce;

        const float TalonsBear = 1700f, TalonsFastest = 3f;   // N s; s (struggleGripForce and struggleFastest until 12-28)

        /// <summary>How many different pawns have a hand on this one (R1155). Simulating PC only, as the meter is.</summary>
        int Captors()
        {
            int n = 0;
            foreach (var other in All)
                if (other != null && other != this && other.HasHandOn(this)) n++;
            return n;
        }

        bool HasHandOn(RagdollPawn victim) => Holds(handL, victim) || Holds(handR, victim);

        static bool Holds(PawnHand hand, RagdollPawn victim) =>
            hand != null && hand.IsHolding && hand.HeldCollider != null && victim.Owns(hand.HeldCollider);

        /// <summary>Free: every hand on this pawn lets go, both are pushed apart, and it cannot be grabbed
        /// again for a moment. By repulsion (R1155, 12-24) everyone who had hold is thrown back, and it bursts out faster the more
        /// it had to build up; <paramref name="share"/> of that where the hands gave out before it was all built up (SlipsFrom).</summary>
        void BreakFree(RagdollParams p, Vector3 away, bool byForce, float grip, float share = 1f)
        {
            float push = (byForce ? ChessFight.Network.StruggleMeter.Burst(p.struggleEscapePush, grip, p.struggleEscapePushMax) : p.struggleEscapePush) * share;
            escapeProgress = struggleBuilt = 0f;
            grabImmune = p.struggleFreeTime;
            Escapes++;
            Vector3 apart = Vector3.zero;
            int captors = 0;
            foreach (var other in All)
            {
                if (other == this || other == null) continue;
                bool held = false;
                foreach (var hand in new[] { other.handL, other.handR })
                    if (hand != null && hand.HeldCollider != null && ownSet.Contains(hand.HeldCollider))
                    {
                        hand.Release(p.struggleFreeTime);
                        held = true;
                    }
                if (!held || !byForce) continue;
                captors++;
                Vector3 off = Flat(bodies[0].position - other.Hips.position);
                if (off.sqrMagnitude < 1e-4f) continue;
                apart += off.normalized;
                if (other == holder) continue;
                other.AddVelocity(-off.normalized * (push * 0.5f * other.PushScale));
                other.NotifyShoved();
            }
            Vector3 dir = away.sqrMagnitude > 1e-4f ? away.normalized : -facing;
            Vector3 way = dir;
            if (captors > 1)
            {
                // Out through the gap between them; held from both sides, where it steers, or else sideways.
                Vector3 want = Flat(input.move);
                way = apart.sqrMagnitude > 0.1f ? apart.normalized : want.sqrMagnitude > 0.04f ? want.normalized : Vector3.Cross(Vector3.up, dir);
            }
            // Hands pinned to a wall are placed, not simulated; pushing them would tear the pose.
            if (!climbKinematic)
            {
                AddVelocity((way * push + Vector3.up * (push * 0.4f)) * PushScale);
                if (HeldLoose) FreeLeap(p);   // R1155
                anchorVel += way * push;
                freeFlight = Mathf.Max(freeFlight, 0.3f);
            }
            if (holder != null)
            {
                holder.AddVelocity(-dir * (push * 0.5f * holder.PushScale));
                holder.NotifyShoved();   // the captor reels back, loose for a moment
            }
            heldTimer = 0f;
            holder = null;
            heldCollider = null;
        }

        // ---------------------------------------------------------------- 먼저 잡은 쪽만 (R1006)

        /// <summary>Times this pawn's grab met another's at the same moment and both bounced off (R1006).</summary>
        public int GrabClashes { get; private set; }

        /// <summary>
        /// R1006: how long this pawn has had a hand on <paramref name="victim"/>, in seconds; -1 when it has none.
        /// The first hand counts: a second one that closes later is part of the same grab. (The youngest did until 12-26: a captor whose other
        /// hand came in half a second behind the first lost its hold to the hand of the one it held, as if the two had grabbed at once.)
        /// </summary>
        public float GripAgeOn(RagdollPawn victim)
        {
            if (victim == null || victim == this) return -1f;
            float age = -1f;
            foreach (var hand in new[] { handL, handR })
            {
                if (hand == null || !hand.IsHolding || hand.HeldCollider == null || !victim.Owns(hand.HeldCollider)) continue;
                float a = Mathf.Max(0f, Time.fixedTime - hand.AttachedAt);
                if (age < 0f || (PoseOverride == null ? a > age : a < age)) age = a;   // (Sword Fight is locked: the youngest there, as ever)
            }
            return age;
        }

        /// <summary>
        /// R1006: this pawn's hand touched <paramref name="captor"/> within grabClashWindow of the captor taking hold of
        /// it - the two grabbed at once. Neither gets the grip: the captor's hands on this pawn let go, this pawn's free
        /// hands wait too (a hand on a ledge keeps it), and both reel apart a little, loose for a moment. No struggle meter,
        /// no grab immunity: either may reach again after grabClashCooldown, and whoever is first then wins.
        /// </summary>
        public void GrabClash(RagdollPawn captor)
        {
            if (captor == null || captor == this) return;
            var p = P;
            float cooldown = p.grabClashCooldown;
            foreach (var hand in new[] { captor.handL, captor.handR })
                if (hand != null && hand.HeldCollider != null && ownSet.Contains(hand.HeldCollider)) hand.Release(cooldown);
            foreach (var hand in new[] { handL, handR })
                if (hand != null && (!hand.IsHolding || captor.Owns(hand.HeldCollider))) hand.Release(cooldown);
            heldTimer = struggleTimer = escapeProgress = struggleBuilt = 0f;
            holder = null;
            heldCollider = null;

            Vector3 dir = Flat(bodies[0].position - captor.Hips.position);
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : -facing;
            ClashPush(dir, p.grabClashPush);
            captor.ClashPush(-dir, p.grabClashPush);
            GrabClashes++;
            captor.GrabClashes++;
        }

        void ClashPush(Vector3 dir, float push)
        {
            // Hands pinned to a wall are placed, not simulated (as in BreakFree).
            if (!climbKinematic)
            {
                AddVelocity((dir * push + Vector3.up * (push * 0.3f)) * PushScale);
                anchorVel += dir * push;
                freeFlight = Mathf.Max(freeFlight, 0.2f);
            }
            NotifyShoved();
        }

        Rigidbody BodyOf(Collider c)
        {
            for (int i = 0; i < Count; i++)
                foreach (var own in bodies[i].GetComponentsInChildren<Collider>(true))
                    if (own == c) return bodies[i];
            return bodies[(int)BodyId.Chest];
        }

        // ---------------------------------------------------------------- 등반

        /// <summary>How far the body's centre is held off the face. The skirt is 0.28 m across: any
        /// closer and the body would be inside the wall.</summary>
        float ClimbHug(RagdollParams p) => p.climbHug;

        bool ClimbableHit(RagdollParams p, RaycastHit h)
        {
            if (ownSet.Contains(h.collider) || ColliderOwner.ContainsKey(h.collider) || PassesThrough(h.collider)) return false;
            // A face marked unclimbable (Pawn Rush lane walls, railings, team dividers).
            if (NoClimbSurface.Blocks(h.collider)) return false;
            // Something to push and pull (mini-game statues, carts, knots): gripped, never climbed (R128).
            if (GrabOnlySurface.Marks(h.collider)) return false;
            var rb = h.collider.attachedRigidbody;
            if (rb != null && !rb.isKinematic) return false;
            return Mathf.Abs(h.normal.y) <= Mathf.Cos(p.climbGripAngle * Mathf.Deg2Rad);
        }

        /// <summary>Nearest climbable face along one ray. An unclimbable face in front hides anything
        /// climbable behind it (the ray would otherwise reach through a marble skin to the block behind).</summary>
        bool WallRay(RagdollParams p, Vector3 origin, Vector3 dir, float length, out RaycastHit hit)
        {
            hit = default;
            float best = float.MaxValue;
            bool found = false;
            int n = Physics.RaycastNonAlloc(new Ray(origin, dir), hits, length, ~0, QueryTriggerInteraction.Ignore);
            float shield = float.MaxValue;
            for (int i = 0; i < n; i++)
                if ((NoClimbSurface.Blocks(hits[i].collider) || GrabOnlySurface.Marks(hits[i].collider)) && !PassesThrough(hits[i].collider))
                    shield = Mathf.Min(shield, hits[i].distance);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance >= best || h.distance > shield || !ClimbableHit(p, h)) continue;
                best = h.distance;
                hit = h;
                found = true;
            }
            return found;
        }

        /// <summary>Anything solid that is not a pawn, at any angle, along one ray.</summary>
        bool SolidRay(Vector3 origin, Vector3 dir, float length, out RaycastHit hit)
        {
            hit = default;
            float best = float.MaxValue;
            bool found = false;
            int n = Physics.RaycastNonAlloc(new Ray(origin, dir), hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (ownSet.Contains(h.collider) || ColliderOwner.ContainsKey(h.collider) || PassesThrough(h.collider)) continue;
                var rb = h.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                if (h.distance >= best) continue;
                best = h.distance;
                hit = h;
                found = true;
            }
            return found;
        }

        /// <summary>A climbable face right in front of the chest, to start a climb on.</summary>
        bool FindWallAhead(RagdollParams p, out RaycastHit hit)
        {
            Vector3 chest = bodies[(int)BodyId.Chest].position;
            float reach = p.grabRadius + standHeight * 1.1f;
            hit = default;
            float best = float.MaxValue;
            bool found = false;
            Rigidbody head = bodies[(int)BodyId.Head];
            for (int i = 0; i < 5; i++)
            {
                // Level: ahead and 25 degrees either side. The fourth looks up from a little higher,
                // for a face whose foot juts out over the pawn: the level rays only ever meet the
                // underside of that lip (too flat to hold), and the overhang lane was unclimbable
                // from the ground - the pawn stood against it pushing (e33ac53 had fixed this with
                // an upward ray; the climb rebuild dropped it).
                // The fifth is the head, the part that meets a wall first: running at a wall with grab
                // held leans the pawn 30 degrees forward, and on the curved lane the bulge met the head
                // at 6.3 m/s - a knockdown - before the chest rays reached the face below it.
                Vector3 dir = i < 3 ? Quaternion.AngleAxis(i == 0 ? 0f : i == 1 ? 25f : -25f, Vector3.up) * facing
                    : i == 3 ? (facing + Vector3.up * 0.7f).normalized : facing;
                Vector3 from = i < 3 ? chest : i == 3 ? chest + Vector3.up * 0.12f : head.position + head.rotation * headCenter;
                float length = i < 4 ? reach : headRadius + 0.2f;
                if (!WallRay(p, from, dir, length, out var h) || h.distance >= best) continue;
                best = h.distance;
                hit = h;
                found = true;
            }
            return found;
        }

        /// <summary>
        /// The hands got to the wall first. Where a face juts out toward the pawn above the floor (the
        /// overhang lane as built), the reaching hands meet it before any probe has seen the face; the
        /// hands take hold, and the arms then keep the body at arm's length - it hung there for good
        /// (autotest, 09-27). The hold is on the wall: find the face through it. Ledge holds are left
        /// to the hang-and-vault.
        /// </summary>
        bool FindHeldWall(RagdollParams p, out RaycastHit hit)
        {
            hit = default;
            Vector3 chest = bodies[(int)BodyId.Chest].position;
            for (int i = 0; i < 2; i++)
            {
                var hand = i == 0 ? handL : handR;
                if (!IsEnvironmentGrip(hand) || hand.HoldingLedge) continue;
                Vector3 to = hand.Center - chest;
                if (to.sqrMagnitude < 1e-4f || Vector3.Dot(Flat(to).normalized, facing) < 0.3f) continue;
                if (WallRay(p, chest, to.normalized, to.magnitude + 0.3f, out hit)) return true;
            }
            return false;
        }

        /// <summary>A hand has hold of ropes (IHangOnGrip): that is enough to hang on them, off the floor and whichever way
        /// the pawn faces, unless it is walking away from them.</summary>
        bool FindHeldRopes(RagdollParams p, out RaycastHit hit)
        {
            hit = default;
            Vector3 chest = bodies[(int)BodyId.Chest].position;
            for (int i = 0; i < 2; i++)
            {
                var hand = i == 0 ? handL : handR;
                if (!IsEnvironmentGrip(hand) || hand.HeldCollider == null || !hand.HeldCollider.TryGetComponent<IHangOnGrip>(out _)) continue;
                Vector3 to = hand.HeldCollider.ClosestPoint(chest) - chest;
                if (to.sqrMagnitude < 1e-4f || !WallRay(p, chest, to.normalized, to.magnitude + 0.3f, out hit)) continue;
                if (hit.collider == hand.HeldCollider && Vector3.Dot(Flat(input.move), Flat(-hit.normal)) > -0.1f) return true;
            }
            return false;
        }

        /// <summary>
        /// Where the wall is under the body: three rays side by side at chest height, straight into
        /// the wall along its current normal, averaged. Always INTO the current face - the old probe
        /// took the nearest of a fan of rays, so at a corner it swapped faces from frame to frame
        /// and the pawn spun between them with its hands left on the other face.
        /// </summary>
        bool SenseWall(RagdollParams p, Vector3 at, out Vector3 point, out Vector3 normal, out Collider face)
        {
            point = normal = Vector3.zero;
            face = null;
            float length = ClimbHug(p) + 0.55f;
            int count = 0;
            for (int i = -1; i <= 1; i++)
            {
                // Start a little out from the body so a ray never begins inside the wall.
                Vector3 origin = at + climbAcross * (0.15f * i) + wallNormal * 0.1f;
                if (!WallRay(p, origin, -wallNormal, length, out var h)) continue;
                point += h.point;
                normal += h.normal;
                if (face == null || i == 0) face = h.collider;
                count++;
            }
            // One ray alone is the body hanging off the end of the wall, not a wall to hold.
            if (count < 2) return false;
            point /= count;
            normal.Normalize();
            return true;
        }

        void UpdateWallFrame()
        {
            Vector3 across = Vector3.Cross(wallNormal, Vector3.up);
            if (across.sqrMagnitude < 1e-4f) across = Vector3.Cross(wallNormal, facing);
            climbAcross = across.normalized;
            climbUpAxis = Vector3.Cross(climbAcross, wallNormal).normalized;
        }

        // While the body goes over into the pose on the wall (ClimbTakeUp) its shoulders trail behind the ones of that pose, and
        // holds taken from them lay behind the shoulders the arms were drawn from (0.09 m, a pawn that ran up to the wall).
        Vector3 Shoulder(int slot) => climbKinematic && climbTook < ClimbTakeUp ? climbShoulder[slot]
            : bodies[slot == 0 ? (int)BodyId.ArmL : (int)BodyId.ArmR].position;

        /// <summary>
        /// Stamina climbing in the style of PEAK, rebuilt to be solid rather than clever.
        /// While grab is held against a wall the whole pawn is placed kinematically (ApplyClimbPose),
        /// held exactly a hug's distance off the face at every step, and moved in the wall's own
        /// frame: W up, S down, A/D along. Edges stop the sideways move, the lip at the top becomes a
        /// scripted climb onto the top, the ground at the bottom ends it, jump kicks off, and letting
        /// go just drops the pawn. Stamina drains the whole time, faster while moving, and running
        /// dry opens the hands. The hands are pure presentation (UpdateClimbHands).
        /// </summary>
        void UpdateClimb(RagdollParams p, float dt)
        {
            Vector3 move = Flat(input.move);
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            climbUp = Vector3.Dot(move, facing);
            climbSide = Vector3.Dot(move, right);
            if (Climbing)
            {
                // On the wall the keys mean what they say: W and S up and down, A and D along the wall,
                // however the camera looks at it. The move is camera right * x + camera forward * y, so it
                // reads back through the camera's own axes. Against the pawn's facing, a camera looking up
                // the wall at a slant made W partly sideways, and the pawn crept round the wall's corner.
                Vector3 view = Flat(input.aim);
                if (view.sqrMagnitude > 1e-4f)
                {
                    view.Normalize();
                    climbUp = Vector3.Dot(move, view);
                    climbSide = Vector3.Dot(move, Vector3.Cross(Vector3.up, view));
                }
            }
            climbCooldown -= dt;
            climbLungeWait -= dt;
            if (Climbing) RideWall(dt);
            else climbSurfaceVel = Vector3.zero;

            if (topOutTimer > 0f)
            {
                TopOut(p, dt);
                return;
            }
            if (!Climbing)
            {
                holdsPlaced = false;
                bool wants = input.grab && State == PawnState.Active && stamina > 0f && climbCooldown <= 0f && !Floating
                             && (!Grounded || climbUp > 0.1f) && rope == null && !handsFull;
                if (wants && (FindWallAhead(p, out var ahead) || (climbUp > 0.1f && FindHeldWall(p, out ahead))))
                    StartClimb(p, ahead);
                else if (Grabbing && input.grab && State == PawnState.Active && stamina > 0f && climbCooldown <= 0f && !Floating
                         && rope == null && !handsFull && FindHeldRopes(p, out ahead))
                    StartClimb(p, ahead);
                return;
            }
            if (!input.grab || State != PawnState.Active)
            {
                StopClimb(0.25f);
                return;
            }
            float up = Mathf.Clamp(climbUp, -1f, 1f), side = Mathf.Clamp(climbSide, -1f, 1f);
            if (input.jump && climbLunge <= 0f && climbLungeWait <= 0f && cornerTimer <= 0f && stamina >= p.climbLungeStamina)
            {
                // Jump on the wall: spend a chunk of stamina and throw the hands up it, staying on - the
                // fast way up. (It used to kick off the wall backwards; letting go of the right button
                // is how to drop.) With A or D held it goes up at a slant.
                UseStamina(p, p.climbLungeStamina);
                climbLunge = p.climbLungeTime;
                lungeSide = side * 0.6f;
                ClimbLunges++;
            }
            UseStamina(p, (p.climbDrainHold + p.climbDrainMove * Mathf.Clamp01(Mathf.Abs(up) + Mathf.Abs(side))) * dt);
            if (stamina <= 0f)
            {
                stamina = 0f;
                StopClimb(1.2f);
                return;
            }

            if (cornerTimer > 0f)
            {
                TurnCorner(p, dt);
                return;
            }

            Vector3 chestAt = anchorPos + Vector3.up * 0.2f;
            if (SenseWall(p, chestAt, out var wp, out var wn, out var face))
            {
                climbLost = 0f;
                climbMet = true;
                SetClimbFace(face);
                wallPoint = wp;
                // Only A and D take the pawn round a bend in the wall. Going straight up or down it keeps
                // facing the way it faces - the rays can straddle a corner and average its two faces -
                // and only the lean of the face (a bulge, a slope) is followed.
                if (Mathf.Abs(side) < 0.05f && Mathf.Abs(lungeSide) < 0.05f)
                {
                    Vector3 now = Flat(wallNormal), seen = Flat(wn);
                    if (now.sqrMagnitude > 1e-4f && seen.sqrMagnitude > 1e-4f)
                        wn = (now.normalized * seen.magnitude + Vector3.up * wn.y).normalized;
                }
                // Eased, so a curved face turns the pawn smoothly instead of in steps.
                wallNormal = Vector3.Slerp(wallNormal, wn, 1f - Mathf.Exp(-12f * dt)).normalized;
                UpdateWallFrame();
            }
            else
            {
                // The face has ended at chest height, which only climbing takes the chest to: that is
                // the lip, so climb onto the top (even if W was let go on that very step).
                if (up >= 0f && TryStartTopOut(p)) return;
                // A seam or a gap for a moment is fine; the wall really gone is a fall.
                climbLost += dt;
                if (climbLost > 0.15f)
                {
                    StopClimb(0.4f);
                    return;
                }
            }

            // A reaching hand has nothing to pull with: the body is slow as a hand leaves its hold and
            // surges as it lands - that rhythm is what reads as climbing, not an elevator. The hands
            // swap back to back while climbing, so this averages exactly climbSpeed.
            float pull = handStep < 1f ? 0.35f + 1.3f * Smooth(handStep) : 1f;
            float vUp = (up > 0f ? p.climbSpeed * up * pull : p.climbDownSpeed * up) * ClimbScale;
            float vSide = p.climbSideSpeed * side * ClimbScale;
            if (climbLunge > 0f)
            {
                // Fast out, easing to a stop: the speed falls to zero across the lunge, so it covers
                // exactly climbLungeHeight in climbLungeTime.
                float time = Mathf.Max(0.01f, p.climbLungeTime);
                float speed = 2f * p.climbLungeHeight / time * Mathf.Clamp01(climbLunge / time);
                Vector2 d = new Vector2(1f, lungeSide).normalized;
                vUp = speed * d.x;
                vSide = speed * d.y;
                climbLunge -= dt;
                if (climbLunge <= 0f)
                {
                    // Both hands slap onto new holds where it ended up.
                    climbLunge = 0f;
                    lungeSide = 0f;
                    holdsPlaced = false;
                    climbLungeWait = p.climbLungeCooldown;
                }
            }
            if (Mathf.Abs(vSide) > 0.01f)
            {
                // Round a corner onto the next face, whichever way it turns; stop at anything else
                // (a wall that just ends, a face too flat to hold) instead of walking off the edge.
                float dir = Mathf.Sign(vSide);
                if (TryInsideCorner(p, chestAt, dir)) return;
                bool wallThere = WallRay(p, chestAt + climbAcross * (dir * 0.32f) + wallNormal * 0.1f,
                    -wallNormal, ClimbHug(p) + 0.55f, out _);
                bool blocked = SolidRay(chestAt, climbAcross * dir, 0.42f, out _)
                               || SolidRay(anchorPos, climbAcross * dir, 0.42f, out _);
                if (!wallThere && !blocked && TryOutsideCorner(p, chestAt, dir)) return;
                if (!wallThere || blocked) vSide = 0f;
            }
            Vector3 next = anchorPos + climbUpAxis * (vUp * dt) + climbAcross * (vSide * dt);
            // Climbing down onto the floor: stand on it.
            if (vUp < 0f && SolidRay(next + Vector3.up * 0.1f, Vector3.down, standHeight + 0.15f, out var floor)
                && floor.normal.y > 0.6f)
            {
                StopClimb(0.4f);
                return;
            }
            // A hug's distance off the face. Eased from wherever the body really is, never from the
            // running anchor - that could be 0.6 m ahead of the body, i.e. inside the wall, and the
            // climb used to start there with only the hands showing.
            float gap = Vector3.Dot(next - wallPoint, wallNormal);
            // A climb can start a stride away from the face (the head probe sees it first) and the
            // body eases in. Until it is in, the palms go on the nearest spots of the face in reach
            // (UpdateClimbHands): holds picked from out there were left in mid-air and passed, and an
            // arm pointed back past its shoulder for the first 0.3 s of the climb.
            climbSettle -= dt;
            if (gap <= ClimbHug(p) + 0.06f) climbSettle = 0f;
            next += wallNormal * ((ClimbHug(p) - gap) * (1f - Mathf.Exp(-20f * dt)));
            // The hug is measured at the chest, but the head is wider than the arms are long and sits
            // half a metre higher: where the face leans out over the pawn it would go into the wall.
            // Keep the head a couple of centimetres off whatever is in front of it.
            // A sphere cast, not a ray: on the curved lane the bulge is often above or below the
            // middle of the head.
            float clear = HeadClearance(next);
            if (clear < 0.02f) next += wallNormal * ((0.02f - clear) * (1f - Mathf.Exp(-30f * dt)));
            anchorVel = (next - anchorPos) / Mathf.Max(dt, 1e-4f) + climbSurfaceVel;
            anchorPos = next;
            Vector3 into = Flat(-wallNormal);
            if (into.sqrMagnitude > 1e-4f)
                facing = Vector3.RotateTowards(facing, into.normalized, 10f * dt, 0f);
            anchor.MovePosition(anchorPos);
            anchor.MoveRotation(Quaternion.LookRotation(facing, Vector3.up));
            UpdateClimbHands(p, dt, up, side);
        }

        /// <summary>
        /// A face across the way (the inside of a corner): turn onto it. The body steps into the
        /// corner, a hug's distance off both faces, and swings round to face the new one.
        /// </summary>
        bool TryInsideCorner(RagdollParams p, Vector3 chestAt, float dir)
        {
            Vector3 along = climbAcross * dir;
            float hug = ClimbHug(p);
            if (!WallRay(p, chestAt, along, hug + 0.25f, out var inner) || Vector3.Dot(inner.normal, -along) < 0.7f)
                return false;
            Vector3 to = anchorPos + along * Mathf.Max(0f, inner.distance - hug);
            SetClimbFace(inner.collider);
            StartCorner(to, Vector3.Lerp(anchorPos, to, 0.5f), inner.normal, inner.point, dir);
            return true;
        }

        /// <summary>
        /// The face ends to the side and the wall carries on round the edge (the outside of a corner):
        /// swing round the edge onto the side face. Found by looking back at the wall from just past
        /// its end and a little behind the face.
        /// </summary>
        bool TryOutsideCorner(RagdollParams p, Vector3 chestAt, float dir)
        {
            Vector3 along = climbAcross * dir;
            float hug = ClimbHug(p);
            Vector3 origin = chestAt + along * (0.42f + hug) - wallNormal * (hug + 0.2f);
            if (!WallRay(p, origin, -along, 0.8f, out var side) || Vector3.Dot(side.normal, along) < 0.7f)
                return false;
            Vector3 to = side.point + side.normal * hug - Vector3.up * 0.2f;
            if (InsideSolid(to, 0.12f)) return false;
            // The edge itself, at hip height: the side face's point brought back out to the old face.
            Vector3 edge = side.point + wallNormal * Vector3.Dot(wallPoint - side.point, wallNormal) - Vector3.up * 0.2f;
            SetClimbFace(side.collider);
            // Out round the edge: the curve passes about half its control distance off the edge, so
            // this keeps the head (0.195 m) clear of the corner all the way round.
            StartCorner(to, edge + (wallNormal + side.normal).normalized * (hug * 2.6f), side.normal, side.point, dir);
            return true;
        }

        void StartCorner(Vector3 to, Vector3 ctrl, Vector3 normal, Vector3 point, float dir)
        {
            cornerFrom = anchorPos;
            cornerCtrl = ctrl;
            cornerTo = to;
            cornerN0 = wallNormal;
            cornerN1 = normal;
            cornerPoint0 = wallPoint;
            cornerPoint1 = point;
            cornerSide = dir;
            cornerTimer = CornerTime;
        }

        /// <summary>Round the corner on a curve, turning to face the new wall. The hands move to it
        /// once the pawn is more than half way round.</summary>
        void TurnCorner(RagdollParams p, float dt)
        {
            cornerTimer -= dt;
            float s = Smooth(1f - Mathf.Clamp01(cornerTimer / CornerTime));
            Vector3 pos = Vector3.Lerp(Vector3.Lerp(cornerFrom, cornerCtrl, s), Vector3.Lerp(cornerCtrl, cornerTo, s), s);
            anchorVel = (pos - anchorPos) / Mathf.Max(dt, 1e-4f) + climbSurfaceVel;
            anchorPos = pos;
            Vector3 into = Flat(-Vector3.Slerp(cornerN0, cornerN1, s));
            if (into.sqrMagnitude > 1e-4f) facing = into.normalized;
            bool past = s >= 0.5f;
            wallNormal = past ? cornerN1 : cornerN0;
            wallPoint = past ? cornerPoint1 : cornerPoint0;
            UpdateWallFrame();
            climbLost = 0f;
            anchor.MovePosition(anchorPos);
            anchor.MoveRotation(Quaternion.LookRotation(facing, Vector3.up));
            // climbAcross keeps its handedness round a corner (UpdateWallFrame), so the way round is
            // the same side in the new face's frame as it was in the old one.
            if (past) UpdateClimbHands(p, dt, 0f, cornerSide);
        }

        /// <summary>How far the head ball would be from the face in front of it with the hips at
        /// <paramref name="hipsAt"/> (big if nothing is near).</summary>
        float HeadClearance(Vector3 hipsAt)
        {
            const float Back = 0.3f;
            Vector3 origin = hipsAt + Vector3.up * headRise + wallNormal * Back;
            int n = Physics.SphereCastNonAlloc(origin, headRadius, -wallNormal, hits, Back + 0.3f, ~0, QueryTriggerInteraction.Ignore);
            float best = 1f;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f || ownSet.Contains(h.collider) || ColliderOwner.ContainsKey(h.collider)) continue;
                var rb = h.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                best = Mathf.Min(best, h.distance - Back);
            }
            return best;
        }

        void StartClimb(RagdollParams p, RaycastHit hit)
        {
            Climbing = true;
            climbLost = 0f;
            climbMet = false;
            SetClimbFace(hit.collider);
            climbSurfaceVel = climbSurface != null ? climbSurface.PointVelocity(hit.point) : Vector3.zero;
            wallPoint = hit.point;
            wallNormal = hit.normal;
            UpdateWallFrame();
            // From the body's real position, not the anchor's.
            anchorPos = bodies[0].position;
            anchorVel = Vector3.zero;
            Vector3 into = Flat(-wallNormal);
            if (into.sqrMagnitude > 1e-4f) facing = into.normalized;
            holdsPlaced = false;
            handStep = 1f;
            cornerTimer = 0f;
            climbSettle = 0.3f;
            climbGrabLatch = true;
            handL.Release();
            handR.Release();
            UpdateClimbHands(p, 0f, 0f, 0f);   // hands on the wall from the first frame
        }

        /// <summary>The face the hands are on, and whether it moves (a wall on a MovingPlatform).</summary>
        void SetClimbFace(Collider face)
        {
            if (face == climbCollider) return;
            climbCollider = face;
            climbSurface = face != null ? face.GetComponentInParent<IMovingSurface>() : null;
        }

        /// <summary>
        /// The wall moved this step: move everything pinned to it the same way - the body, both holds,
        /// the reaching hand's arc, the corner and top-out paths - so a sliding or turning wall carries its
        /// climber instead of peeling it off. A rigid move about the anchor: its own displacement, plus the
        /// wall's turn applied to every offset from it.
        /// </summary>
        void RideWall(float dt)
        {
            if (climbSurface == null || climbCollider == null)
            {
                climbSurfaceVel = Vector3.zero;
                return;
            }
            Vector3 pivot = anchorPos;
            climbSurfaceVel = climbSurface.PointVelocity(pivot);
            Vector3 shift = climbSurfaceVel * dt;
            Quaternion turn = climbSurface.DeltaRotation;
            Vector3 Carry(Vector3 at) => pivot + shift + turn * (at - pivot);
            anchorPos = pivot + shift;
            wallPoint = Carry(wallPoint);
            wallNormal = (turn * wallNormal).normalized;
            for (int slot = 0; slot < 2; slot++) handHold[slot] = Carry(handHold[slot]);
            swingFrom = Carry(swingFrom);
            topOutFrom = Carry(topOutFrom);
            topOutMid = Carry(topOutMid);
            topOutTo = Carry(topOutTo);
            cornerFrom = Carry(cornerFrom);
            cornerCtrl = Carry(cornerCtrl);
            cornerTo = Carry(cornerTo);
            cornerPoint0 = Carry(cornerPoint0);
            cornerPoint1 = Carry(cornerPoint1);
            cornerN0 = (turn * cornerN0).normalized;
            cornerN1 = (turn * cornerN1).normalized;
            for (int i = 0; i < Count && climbTook < ClimbTakeUp; i++) climbFromAt[i] = Carry(climbFromAt[i]);
            Vector3 turned = Flat(turn * facing);
            if (turned.sqrMagnitude > 1e-6f) facing = turned.normalized;
            UpdateWallFrame();
            // Let go, the pawn keeps the wall's speed through the air (see carryVel in Locomotion).
            carryVel = Flat(climbSurfaceVel);
            carryRise = climbSurfaceVel.y;
        }

        void StopClimb(float cooldown)
        {
            Climbing = false;
            climbLunge = lungeSide = 0f;
            topOutTimer = 0f;
            cornerTimer = 0f;
            climbCooldown = Mathf.Max(climbCooldown, cooldown);
            handL.Release(cooldown);
            handR.Release(cooldown);
        }

        /// <summary>
        /// The face ended below the chest while climbing up. If there is a floor on top of it, climb
        /// onto it along a fixed path - up past the lip, then in over it - rather than flinging the
        /// body and hoping (the old scramble could land short and fall back down the wall).
        /// </summary>
        bool TryStartTopOut(RagdollParams p)
        {
            // Land 0.4 m in from the edge: with less, the heels hung over it and the pawn tipped back off.
            Vector3 over = anchorPos + Vector3.up * 0.9f - wallNormal * (ClimbHug(p) + 0.4f);
            // Looking down from inside the wall means it goes on up past the chest, and the rays only
            // slipped through a seam (the curved lane is a stack of slabs); a ray started inside a
            // collider does not see it, so this would find the top of the slab BELOW and climb into
            // the one above.
            if (InsideSolid(over, 0.05f)) return false;
            if (!SolidRay(over, Vector3.down, 1.5f, out var top) || top.normal.y < 0.6f) return false;
            // The face ended at the chest, so its top is below the chest; anything higher is a seam.
            if (top.point.y > anchorPos.y + 0.25f) return false;
            // A run at a wall starts the climb farther off than SenseWall reaches, and the floor before the wall was taken for
            // its top: the pawn "stepped onto" it for climbTopOut, let go, and began again (R1121, 12-28: every sprint with the
            // grab button down, 0.6 s lost). A top is no lower than the spot of the face that was seen. (🔒 Sword Fight: as ever)
            if (!climbMet && PoseOverride == null && top.point.y < wallPoint.y - 0.05f) return false;
            float standY = top.point.y + standHeight + 0.03f;
            // Room to stand up there.
            if (SolidRay(top.point + Vector3.up * 0.05f, Vector3.up, 0.9f, out _)
                || InsideSolid(new Vector3(top.point.x, standY, top.point.z), 0.14f)) return false;
            topOutFrom = anchorPos;
            topOutMid = new Vector3(anchorPos.x, Mathf.Max(anchorPos.y, standY + 0.12f), anchorPos.z);
            topOutTo = new Vector3(top.point.x, standY, top.point.z);
            topOutTimer = Mathf.Max(0.1f, p.climbTopOut);
            topOutT = 0f;
            climbLunge = lungeSide = 0f;   // a lunge that reaches the lip turns into climbing onto it
            // Palms flat on the top, just in from the edge, pushing the body up past them.
            Vector3 edge = new Vector3(anchorPos.x, top.point.y, anchorPos.z) - wallNormal * (ClimbHug(p) + 0.08f);
            for (int slot = 0; slot < 2; slot++)
            {
                float width = Mathf.Abs(Vector3.Dot(Shoulder(slot) - anchorPos, climbAcross)) + p.climbHandSpread;
                handHold[slot] = edge + climbAcross * ((slot == 0 ? -1f : 1f) * width) + Vector3.up * handL.Radius;
            }
            handStep = 1f;
            return true;
        }

        /// <summary>0 while going up past the lip, rising to 1 as the pawn comes down onto the top:
        /// the pose straightens up, the legs come under it and the arms go back to rest, so physics
        /// takes over from a standing pawn.</summary>
        float TopOutSettle => topOutTimer > 0f ? Smooth(Mathf.Clamp01((topOutT - 0.55f) / 0.45f)) : 0f;

        void TopOut(RagdollParams p, float dt)
        {
            topOutTimer -= dt;
            float t = topOutT = 1f - Mathf.Clamp01(topOutTimer / Mathf.Max(0.1f, p.climbTopOut));
            Vector3 pos = t < 0.55f
                ? Vector3.Lerp(topOutFrom, topOutMid, Smooth(t / 0.55f))
                : Vector3.Lerp(topOutMid, topOutTo, Smooth((t - 0.55f) / 0.45f));
            anchorPos = pos;
            anchor.MovePosition(pos);
            if (topOutTimer > 0f) return;
            // Standing on top, upright and on both feet (TopOutSettle): physics back on with a small
            // step forward. No free flight - the pawn is on the ground and the anchor has to hold it
            // there; in free flight it rode along with the body instead, and a body still pitched
            // over with its legs tucked tipped back upright, over its heels and off the edge.
            Climbing = false;
            topOutTimer = 0f;
            climbCooldown = Mathf.Max(climbCooldown, 0.4f);
            anchorVel = Flat(-wallNormal) * 1f + climbSurfaceVel;
        }

        /// <summary>
        /// Hand over hand, as presentation. Each palm sits on a fixed point on the wall until it is
        /// too far from where it belongs for the way the pawn is moving - just above the shoulder going up,
        /// beside the shoulder going down, a step to the side going sideways - and then the hand that
        /// is furthest behind swings to a new hold (alternating when they are level). Every hold is
        /// on the face, and every palm is kept within climbArmReach of its shoulder at every step
        /// (PalmTarget), so an arm can never be drawn out across the wall.
        /// </summary>
        void UpdateClimbHands(RagdollParams p, float dt, float up, float side)
        {
            handStep = Mathf.Min(1f, handStep + p.climbCadence * dt);
            if (climbLunge > 0f) return;   // both hands are up in the air (PalmTarget)
            float lift = up < -0.05f ? -0.1f : 1f;
            if (!holdsPlaced || climbSettle > 0f)
            {
                handHold[0] = Grip(HandHome(0, p, lift, 0f), 0, p);
                handHold[1] = Grip(HandHome(1, p, lift * 0.5f, 0f), 1, p);
                holdsPlaced = true;
                movingHand = 0;
                handStep = 1f;
                return;
            }
            if (handStep < 1f) return;
            int pick = -1;
            float worst = 0f;
            for (int slot = 0; slot < 2; slot++)
            {
                // Measured against the hold the hand could really take, so at the top of a wall a
                // hand already on the lip stays there instead of slapping the same spot over and over.
                float error = (handHold[slot] - Grip(HandHome(slot, p, lift, side), slot, p)).magnitude;
                if (slot == movingHand) error *= 0.7f;   // prefer the other hand: hand over hand
                if (error <= worst) continue;
                worst = error;
                pick = slot;
            }
            bool moving = Mathf.Abs(up) > 0.05f || Mathf.Abs(side) > 0.05f;
            if (pick < 0 || worst < (moving ? 0.1f : 0.3f)) return;
            swingFrom = PalmTarget(pick, p);
            movingHand = pick;
            // Reach ahead by as far as the body climbs while this hand is in the air - one swap at
            // the climb speed (the pull in UpdateClimb averages 1 over a swap) - so the new hold is
            // not overtaken before the hand has even landed. A fixed 0.06 m was: at 1.2 m/s and 8
            // swaps a second the body rises 0.15 m per swap, and the palms landed level with the
            // shoulders (+0.02 m) instead of above them. Reach is measured from where the shoulder
            // will be by then; PalmTarget keeps the palm within reach of where it is now.
            Vector3 ahead = climbUpAxis * (Mathf.Max(0f, up) * p.climbSpeed * ClimbScale / Mathf.Max(1f, p.climbCadence));
            Vector3 lead = ahead + climbAcross * (0.06f * side);
            handHold[pick] = Grip(HandHome(pick, p, lift, side) + lead, pick, p, ahead);
            handStep = 0f;
        }

        /// <summary>
        /// A hold near this point that is really there. Above the top of the wall the palm goes on
        /// the lip, curled over it; past the end of the wall it comes back in along the face. Holds
        /// used to go on the face's plane wherever that was, so near the top and at the ends of a
        /// wall the hands gripped thin air.
        /// </summary>
        Vector3 Grip(Vector3 at, int slot, RagdollParams p, Vector3 ahead = default)
        {
            Vector3 shoulder = Shoulder(slot) + ahead;
            at = OnFace(at, slot, p, ahead);
            float inward = Vector3.Dot(shoulder - at, climbAcross) > 0f ? 1f : -1f;
            for (int tries = 0; tries < 4; tries++)
            {
                if (WallRay(p, at + wallNormal * 0.2f, -wallNormal, 0.45f, out _)) return at;
                // Over the top: look down just inside the face for the lip, no lower than the shoulder
                // (a long ray would take the floor beside a wall's end for a lip).
                Vector3 over = at - wallNormal * (handL.Radius + 0.06f) + Vector3.up * 0.3f;
                if (SolidRay(over, Vector3.down, 0.3f + Mathf.Max(0f, at.y - shoulder.y), out var top)
                    && top.normal.y > 0.6f)
                {
                    Vector3 lip = top.point + Vector3.up * handL.Radius;
                    return shoulder + Vector3.ClampMagnitude(lip - shoulder, p.climbArmReach);
                }
                // Off the end of the wall: back toward the body.
                at = OnFace(at + climbAcross * (inward * 0.12f), slot, p, ahead);
            }
            return at;
        }

        /// <summary>Where a palm belongs right now: above the shoulder (or beside it going down), out to
        /// its own side, a step toward the way the pawn is moving.</summary>
        Vector3 HandHome(int slot, RagdollParams p, float lift, float side)
        {
            Vector3 at = Shoulder(slot) + climbUpAxis * (p.climbHandStep * lift)
                         + climbAcross * ((slot == 0 ? -1f : 1f) * p.climbHandSpread + side * 0.1f);
            // On ropes (IHangOnGrip) the rope, not the air on either side of it; each palm a little to its own side.
            if (climbSurface is IHangOnGrip ropes)
                at += climbAcross * (Vector3.Dot(ropes.OntoRope(at) - at, climbAcross) + (slot == 0 ? -0.03f : 0.03f));
            return OnFace(at, slot, p);
        }

        /// <summary>Onto the face, one palm radius off it, within reach of the shoulder (moved on by
        /// <paramref name="ahead"/>: where it will be when the hand lands).</summary>
        Vector3 OnFace(Vector3 at, int slot, RagdollParams p, Vector3 ahead = default)
        {
            at += wallNormal * (handL.Radius - Vector3.Dot(at - wallPoint, wallNormal));
            Vector3 shoulder = Shoulder(slot) + ahead;
            return shoulder + Vector3.ClampMagnitude(at - shoulder, p.climbArmReach);
        }

        /// <summary>
        /// While on the wall the pawn stops being a ragdoll and is placed, bone by bone, from the
        /// puppet pose. A spring-driven arm cannot hold a palm on a fixed point, and pinning just the
        /// palms with a kinematic body turns the joint chain into a catapult. Taking the whole body
        /// out of physics for the duration is the version that both holds the hands still and stays
        /// put. Physics resumes the instant the climb ends, carrying the body's velocity.
        /// </summary>
        void ApplyClimbPose(RagdollParams p)
        {
            if (!climbKinematic)
            {
                foreach (var rb in bodies) rb.isKinematic = true;
                climbKinematic = true;
                climbTook = PoseOverride == null ? 0f : ClimbTakeUp;   // (Sword Fight is locked: at once there, as ever)
                for (int i = 0; i < Count; i++)
                {
                    climbFromAt[i] = bodies[i].position;
                    climbFromRot[i] = bodies[i].rotation;
                }
            }
            // Upright on the wall (the big head is what touches it first), leaning in over the top on
            // the way over the lip and straightening up again before standing on it.
            float pitch = topOutTimer > 0f ? 30f * Smooth(Mathf.Clamp01(topOutT / 0.3f)) * (1f - TopOutSettle) : 0f;
            Quaternion hipsRot = Quaternion.LookRotation(facing, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f);
            poseRot[0] = hipsRot;
            // One hand in the air means less to hang from: a small sag, then a snap back up.
            float sag = handStep < 1f && topOutTimer <= 0f ? p.climbSag * Mathf.Sin(handStep * Mathf.PI) : 0f;
            poseScratch[0] = anchorPos - Vector3.up * sag;
            for (int i = 1; i < Count; i++)
            {
                int parent = ParentOf[i];
                poseRot[i] = poseRot[parent] * puppet[i].localRotation;
                poseScratch[i] = poseScratch[parent] + poseRot[parent] * jointOffset[i];
            }
            climbShoulder[0] = poseScratch[(int)BodyId.ArmL];
            climbShoulder[1] = poseScratch[(int)BodyId.ArmR];
            // Point each arm from its shoulder straight at its palm and put the palm ball exactly
            // there. The arm is a 0.12 m stub and a hold is up to climbArmReach away, so the arm is
            // drawn out to meet the hand (RagdollVisualSync stretches it while ArmsStretched).
            for (int slot = 0; slot < 2; slot++)
            {
                int arm = slot == 0 ? (int)BodyId.ArmL : (int)BodyId.ArmR;
                int hand = arm + 1;
                Vector3 palm = PalmTarget(slot, p);
                // PalmTarget keeps the palm within reach of where the shoulder WAS; this step moves it.
                // On the first step of a climb that move is big - a running lean straightens up, the
                // shoulders swing back ~0.2 m - and the arm was drawn out to 0.46 m for that frame.
                palm = poseScratch[arm] + Vector3.ClampMagnitude(palm - poseScratch[arm], p.climbArmReach);
                Vector3 along = palm - poseScratch[arm];
                if (along.sqrMagnitude < 1e-6f) along = -wallNormal;
                Quaternion aim = Quaternion.FromToRotation(slot == 0 ? Vector3.left : Vector3.right, along.normalized);
                poseRot[arm] = aim;
                poseRot[hand] = aim;
                poseScratch[hand] = palm - aim * palmLocal[slot];
            }
            // Out of the run and into this pose in ClimbTakeUp seconds. In one step the head of one that ran up to the wall, leaning forward, came
            // back by half a metre: whoever was right behind was hit at 60 m/s, and both went down (84 of 108 climbs begun like that, 12-27).
            if (climbTook < ClimbTakeUp)
            {
                climbTook += Time.fixedDeltaTime;
                float in01 = Smooth(Mathf.Clamp01(climbTook / ClimbTakeUp));
                for (int i = 0; i < Count; i++)
                {
                    poseScratch[i] = Vector3.Lerp(climbFromAt[i], poseScratch[i], in01);
                    poseRot[i] = Quaternion.Slerp(climbFromRot[i], poseRot[i], in01);
                }
            }
            for (int i = 0; i < Count; i++)
            {
                bodies[i].MovePosition(poseScratch[i]);
                bodies[i].MoveRotation(poseRot[i]);
            }
        }

        /// <summary>Back to being a ragdoll, carrying the climb's own speed.</summary>
        public void EndClimbPose()
        {
            if (!climbKinematic) return;
            climbKinematic = false;
            freeFlight = Mathf.Max(freeFlight, 0.5f);
            // Only if the body really ended up inside something, step it out along the face. The old
            // version pushed it out whenever it was near the face plane, which on a ledge meant
            // shoving the pawn backwards off the edge it had just climbed onto.
            float clear = P.grabRadius + 0.2f;
            if (InsideSolid(bodies[0].position, 0.2f) || InsideSolid(bodies[(int)BodyId.Chest].position, 0.16f))
            {
                float gap = Vector3.Dot(bodies[0].position - wallPoint, wallNormal);
                Vector3 push = wallNormal * Mathf.Max(0.05f, clear - gap);
                foreach (var rb in bodies) rb.position += push;
                anchorPos += push;
                anchor.position = anchorPos;
            }
            // The hands were out on their holds, past the ends of the arms. Put them back where the
            // arm joints hold them before physics resumes, or the locked joints yank them in and the
            // recoil throws the pawn.
            for (int arm = (int)BodyId.ArmL; arm <= (int)BodyId.ArmR; arm += 2)
            {
                Rigidbody armBody = bodies[arm], handBody = bodies[arm + 1];
                handBody.position = armBody.position + armBody.rotation * jointOffset[arm + 1];
                handBody.rotation = armBody.rotation;
            }
            Vector3 carry = Vector3.ClampMagnitude(anchorVel, 7f);
            foreach (var rb in bodies)
            {
                rb.isKinematic = false;
                rb.linearVelocity = carry;
                rb.angularVelocity = Vector3.zero;
            }
        }

        bool InsideSolid(Vector3 at, float radius)
        {
            int n = Physics.OverlapSphereNonAlloc(at, radius, overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = overlap[i];
                if (ownSet.Contains(c) || ColliderOwner.ContainsKey(c) || PassesThrough(c)) continue;
                var rb = c.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- puppet

        void Pose(RagdollParams p, float dt)
        {
            // Step at the speed the pawn is trying to go, so a blocked pawn runs in place instead of skidding.
            float speed = State == PawnState.Ragdoll ? 0f : Mathf.Max(GroundSpeed, (anchorVel - carryVel).magnitude);
            if (HeldLoose && !heldOver && Steps) speed = Mathf.Max(speed, HeldRuns * TopSpeed);   // R1155: pulled the other way it runs on the spot
            float speedN = Mathf.Clamp01(speed / Mathf.Max(0.1f, TopSpeed));
            // The tucked jump pose needs a reason: the jump button, or longer than coyote time off the
            // ground. Snapping the legs up on every one-frame loss of contact kicked the floor away,
            // and that kick was half of what made a pawn hop by itself.
            bool air = State == PawnState.Active && !Grounded && (coyote <= 0f || jumpTimer > 0f);
            // Keep a minimum cadence while the player is holding a direction, so the first push-off
            // of a standing start happens on a step instead of waiting for speed to build.
            float cadence = Mathf.Max(speed, wantsMove && State == PawnState.Active && Grounded ? 1.2f : 0f);
            // Distance-based tempo makes the legs spin faster and faster as top speed rises. Locking the
            // hop rate instead means a faster pawn covers more ground per hop at the SAME rhythm, which
            // is the only way the gait survives a big moveSpeed.
            float cycles = cadence / Mathf.Max(0.2f, p.strideLength);
            if (p.hopCadence > 0.01f)
            {
                float sprintHop = p.sprintCadence > 0.01f ? p.sprintCadence : p.hopCadence;
                cycles = Mathf.Lerp(p.hopCadence, sprintHop, sprintBlend) * Mathf.Clamp01(speedN * 2.5f);
            }
            cycles = PawnRushCadence(cycles, speedN);   // Pawn Rush only
            gait += cycles * dt * Mathf.PI * 2f;
            if (gait > Mathf.PI * 2f) gait -= Mathf.PI * 2f;
            float s = Mathf.Sin(gait);
            // A real hop is a thrown body: height follows a parabola, flat at the ends, peak in the
            // middle. phase 0 = feet down, 0.5 = apex.
            float phase = gait / (Mathf.PI * 2f);
            hopArc = 4f * phase * (1f - phase);
            float legAmp = air ? 0f : PawnRushLegSwing(LegSwing(p), speedN) * Mathf.Clamp01(speedN * 1.5f);

            // Running (not sprinting) the shoulders turn against the stepping legs and the head holds
            // still against them. The right shoulder comes forward with the left leg.
            float twist = p.runTwist * (1f - sprintBlend) * speedN * s;
            // Like the hips' lean, the chest only bends forward while going the way it faces.
            float chestLean = Posture(p.chestLean, p.sprintChestLean) * speedN * leanAlign;
            Quaternion chest = Quaternion.Euler(chestLean, -twist, 0f);
            Quaternion head = Quaternion.Euler(-0.5f * chestLean, 0.8f * twist, 0f);
            // boundGait 0 = legs alternate (a walk), 1 = legs move together (a hop). A hop has a
            // flight phase, so "the foot cannot keep up with the ground" simply stops applying - which
            // is the only way a body with 0.18 m legs can honestly move at several metres per second.
            float ampR = Mathf.Lerp(legAmp, -legAmp, p.boundGait);
            // The leg on its back swing kicks its foot out sideways (negative Z is outward on the
            // left, positive on the right), so the stepping shows beside the skirt from behind.
            float splay = Gait(p.runSplay, p.sprintSplay) * Mathf.Clamp01(speedN * 1.5f);
            float backL = Mathf.Clamp01(-s), backR = Mathf.Clamp01(ampR >= 0f ? s : -s);
            Quaternion thighL = Quaternion.Euler(-legAmp * s, 0f, -splay * backL);
            Quaternion thighR = Quaternion.Euler(ampR * s, 0f, splay * backR);
            Quaternion footL = Quaternion.Euler(0.8f * legAmp * s, 0f, 0f);
            Quaternion footR = Quaternion.Euler(-0.8f * ampR * s, 0f, 0f);
            PawnRushFootRoll(s, speedN, ref footL, ref footR);   // Pawn Rush only: heel down in front, toes push off behind
            FloorSlipFeet(air, dt, ref thighL, ref thighR, ref footL, ref footR);   // only on a slippery floor: the feet scrabble (RagdollPawn.FloorSlip.cs)
            PawnRushSlopeLegs(air, ref thighL, ref thighR, ref footL, ref footR);   // Pawn Rush only: legs and soles follow a slope
            // Two different arm actions. The run lets the arms hang beside the body and swings them
            // forward and back like pendulums (lower first, then turn about the body's side-to-side
            // axis), each against its leg. The sprint keeps the approved cartoon flail: arms out wide,
            // swept forward and back around the vertical. Turning hanging arms around the vertical,
            // as the first run did, only wiggles the hands in and out from behind.
            float armGo = air ? 0f : speedN;
            float runDown = Mathf.Lerp(p.armRestDown, p.runArmDown, Mathf.Clamp01(speedN * 2f));
            float runArm = p.armSwing * armGo * s, sprintArm = p.sprintArmSwing * armGo * s;
            Quaternion armL = Quaternion.Slerp(Quaternion.Euler(runArm, 0f, runDown),
                Quaternion.Euler(0f, -sprintArm, p.armRestDown), sprintBlend);
            Quaternion armR = Quaternion.Slerp(Quaternion.Euler(-runArm, 0f, -runDown),
                Quaternion.Euler(0f, -sprintArm, -p.armRestDown), sprintBlend);

            if (air)
            {
                thighL = Quaternion.Euler(-25f, 0f, 0f);
                thighR = Quaternion.Euler(-15f, 0f, 0f);
                footL = footR = Quaternion.Euler(20f, 0f, 0f);
                armL = Quaternion.Euler(0f, 0f, -35f);
                armR = Quaternion.Euler(0f, 0f, 35f);
            }
            PawnRushRunPose(air, speedN, s, ref armL, ref armR, ref thighL, ref thighR, ref footL, ref footR, ref head);   // Pawn Rush only

            // Measured: with legs this short a foot can only stay planted below about 1 m/s
            // (41% of the time at 0.65 m/s, 1% at 1.35 m/s). Past that it only fights the leg
            // swing, so the lock fades out and the procedural stride takes over.
            float lockAmount = p.stepLock * (1f - Mathf.Clamp01(speed / 1.2f));
            if (lockAmount > 0.001f && !air && State == PawnState.Active && Grounded)
            {
                Vector3 footTargetL = StepTarget(p, dt, 0, speed, speedN);
                Vector3 footTargetR = StepTarget(p, dt, 1, speed, speedN);
                LegIk(footTargetL, 0, out Quaternion ikThighL, out Quaternion ikFootL);
                LegIk(footTargetR, 1, out Quaternion ikThighR, out Quaternion ikFootR);
                thighL = Quaternion.Slerp(thighL, ikThighL, lockAmount);
                footL = Quaternion.Slerp(footL, ikFootL, lockAmount);
                thighR = Quaternion.Slerp(thighR, ikThighR, lockAmount);
                footR = Quaternion.Slerp(footR, ikFootR, lockAmount);
                strideDrop = Mathf.Lerp(strideDrop, PelvisDrop(footTargetL, footTargetR) * lockAmount, 0.25f);
            }
            else
            {
                legs[0].ready = legs[1].ready = false;
                swingingLeg = -1;
                strideDrop = Mathf.Lerp(strideDrop, 0f, 0.25f);
            }

            if (Climbing)
            {
                // Both arms overhead on the wall, legs tucked and dangling.
                // Each arm points at its own palm spot on the wall, so a planted hand stays planted
                // while the body creeps past it. Only the hand that is moving swings, and it arcs out
                // and slaps down rather than sliding - that reads as "stuck on" instead of "waving".
                float panic = 1f + 1.6f * (1f - Mathf.Clamp01(Stamina / 0.35f));
                armL = ClimbReach(true, 0, p, panic);
                armR = ClimbReach(false, 1, p, panic);
                if (climbLunge > 0f)
                {
                    // The lunge: both legs drive the body up the wall, head up after the hands.
                    thighL = thighR = Quaternion.Euler(8f, 0f, 0f);
                    footL = footR = Quaternion.identity;
                    chest = Quaternion.Euler(-10f, 0f, 0f);
                    head = Quaternion.Euler(-22f, 0f, 0f);
                }
                // The legs push off the wall in time with the hands instead of paddling at nothing:
                // the leg under the reaching arm straightens, the other tucks.
                // Reaching lifts that shoulder and tips the head the other way, eased across the swap
                // rather than snapped - this is what makes it read as a person climbing.
                float toRight = movingHand == 1 ? 1f : -1f;
                float ease = Mathf.Lerp(-toRight, toRight, Smooth(handStep));
                // The leg opposite the reaching arm pushes, the way a person does it.
                float step = 0.5f + 0.5f * ease;
                thighL = Quaternion.Euler(-10f - 20f * step, 0f, 0f);
                thighR = Quaternion.Euler(-10f - 20f * (1f - step), 0f, 0f);
                footL = footR = Quaternion.Euler(20f, 0f, 0f);
                chest = Quaternion.Euler(-6f, 4f * ease, p.climbShoulderLift * ease);
                head = Quaternion.Euler(-12f, -6f * ease, -p.climbHeadTilt * ease);
                // Coming down onto the top: stand up straight on both legs, arms back at the sides.
                float settle = TopOutSettle;
                if (settle > 0f)
                {
                    thighL = Quaternion.Slerp(thighL, Quaternion.identity, settle);
                    thighR = Quaternion.Slerp(thighR, Quaternion.identity, settle);
                    footL = Quaternion.Slerp(footL, Quaternion.identity, settle);
                    footR = Quaternion.Slerp(footR, Quaternion.identity, settle);
                    chest = Quaternion.Slerp(chest, Quaternion.identity, settle);
                    head = Quaternion.Slerp(head, Quaternion.identity, settle);
                    armL = Quaternion.Slerp(armL, Quaternion.Euler(0f, 0f, p.armRestDown), settle);
                    armR = Quaternion.Slerp(armR, Quaternion.Euler(0f, 0f, -p.armRestDown), settle);
                }
            }
            else if (Floating && struggleTimer <= 0f)
            {
                // Treading water: arms out to the sides sculling back and forth, legs kicking slowly in
                // turn, chest leaning back a little and the head up out of the water.
                float tread = Mathf.Sin((float)(Time.timeAsDouble * 2.0 * Math.PI * 1.1 % (2.0 * Math.PI)));
                armL = Quaternion.Euler(0f, 18f * tread, -62f);
                armR = Quaternion.Euler(0f, 18f * tread, 62f);
                thighL = Quaternion.Euler(-20f * tread - 8f, 0f, 0f);
                thighR = Quaternion.Euler(20f * tread - 8f, 0f, 0f);
                footL = footR = Quaternion.Euler(15f, 0f, 0f);
                chest = Quaternion.Euler(-8f, 0f, 0f);
                head = Quaternion.Euler(-10f, 0f, 0f);
            }
            else if (struggleTimer > 0f)
            {
                // Thrashing: arms out in a T and flapped up toward the head and down toward the feet,
                // fast and out of step with each other. Deliberately silly - a tantrum, not a swim.
                // Local Z swings an arm in the body's frontal plane: +Z lowers the left arm and raises
                // the right one (the rest pose uses the same signs). Swinging around Y instead, as
                // this used to, sweeps the arm between the front and the side, which read wrong.
                float fade = Mathf.Clamp01(struggleTimer / Mathf.Max(0.01f, p.struggleBurst));
                float a = Mathf.Sin(Time.time * 38f) * p.struggleSwing * fade;
                float b = Mathf.Sin(Time.time * 31f + 1.7f) * p.struggleSwing * fade;
                float rest = p.armRestDown * (1f - fade);
                armL = Quaternion.Euler(0f, 0f, rest + a);
                armR = Quaternion.Euler(0f, 0f, -rest + b);
                // The body rocks side to side with each tap and the head wobbles against it.
                chest = Quaternion.Euler(-6f * fade, 8f * fade * struggleFlip, (10f + 20f * escapeProgress) * fade * struggleFlip);
                head = Quaternion.Euler(0f, -8f * fade * struggleFlip, -14f * fade * struggleFlip);
                legAmp = Mathf.Max(legAmp, 30f * fade);
                thighL = Quaternion.Euler(-legAmp * Mathf.Sin(Time.time * 26f), 0f, 0f);
                thighR = Quaternion.Euler(legAmp * Mathf.Sin(Time.time * 26f), 0f, 0f);
            }

            bool reached = false;
            Quaternion reachL = armL, reachR = armR;
            if (State != PawnState.Ragdoll && !Climbing && !Floating && struggleTimer <= 0f)
            {
                if (input.grab)
                {
                    armL = reachL = ReachPose(handL, true, air);
                    armR = reachR = ReachPose(handR, false, air);
                    reached = true;
                    chest *= Quaternion.Euler(p.grabLean * 0.6f, 0f, 0f);
                }
                if (shoveTimer > 0f)
                {
                    armL = Quaternion.Euler(0f, 90f, 0f);
                    armR = Quaternion.Euler(0f, -90f, 0f);
                    chest = Quaternion.Euler(p.chestLean + p.shoveLean * 0.6f, 0f, 0f);
                }
            }

            if (Diving)
            {
                // Out in front, reaching to shove, whatever the limp body underneath is doing.
                armL = DiveReach(true);
                armR = DiveReach(false);
                PawnRushDivePose(ref armL, ref armR, ref chest, ref head, ref thighL, ref thighR, ref footL, ref footR);   // Pawn Rush only
            }
            if (Prone) { armL = ProneReach(true); armR = ProneReach(false); }   // 2026-12-31: held down flat (RagdollPawn.SwordRework.cs)

            SkillPose(ref armL, ref armR, ref chest, ref head, ref thighL, ref thighR, ref footL, ref footR);   // Pawn Rush skills only
            HookPose(p, ref armL, ref armR, ref chest, ref head, ref thighL, ref thighR, ref footL, ref footR);
            RopeHangPose(ref armL, ref armR, ref chest, ref head, ref thighL, ref thighR, ref footL, ref footR);
            SnowPose(ref armL, ref armR, ref chest, ref head);   // the practice yard only (R1159)
            EmotePose(ref armL, ref armR, ref chest, ref head);
            StatusPose(ref armL, ref armR, ref chest, ref head);
            ReelPose(ref armL, ref armR, ref chest, ref head, ref thighL, ref thighR);   // a machine's landing
            HangPose(ref armL, ref armR, ref chest, ref thighL, ref thighR, ref footL, ref footR);   // R1131: on the course eagle's legs
            GiantPose(ref armL, ref armR, ref chest, ref head, ref thighL, ref thighR, ref footL, ref footR);   // R1259 (RagdollPawn.Giant.cs)
            reachPosed = reached && armL == reachL && armR == reachR;   // R1155: the arms reach (and nothing above has taken them over)

            SetPuppet(BodyId.Chest, chest);
            SetPuppet(BodyId.Head, head);
            SetPuppet(BodyId.ThighL, thighL);
            SetPuppet(BodyId.ThighR, thighR);
            SetPuppet(BodyId.FootL, footL);
            SetPuppet(BodyId.FootR, footR);
            SetPuppet(BodyId.ArmL, armL);
            SetPuppet(BodyId.ArmR, armR);
            SetPuppet(BodyId.HandL, Quaternion.identity);
            SetPuppet(BodyId.HandR, Quaternion.identity);
        }

        /// <summary>
        /// Where one foot should be this step. A planted foot keeps its world spot while the body
        /// passes over it; once it has fallen too far behind, that foot swings to a new spot in front.
        /// Only one foot swings at a time, so the other one is always carrying the pawn.
        /// </summary>
        Vector3 StepTarget(RagdollParams p, float dt, int side, float speed, float speedN)
        {
            Leg leg = legs[side];
            Vector3 hp = bodies[0].position;
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            int footId = side == 0 ? (int)BodyId.FootL : (int)BodyId.FootR;
            int thighId = side == 0 ? (int)BodyId.ThighL : (int)BodyId.ThighR;
            float lateral = bindPos[footId].x;
            float ankle = standHeight + bindPos[(int)BodyId.FootL].y;
            float ground = groundFound ? groundY : hp.y - standHeight;
            Vector3 under = new Vector3(hp.x, ground + ankle, hp.z) + right * lateral;
            // These legs are one stiff piece, so a step can never be longer than the foot can reach
            // (leg length x sin 55 degrees, front and back). Asking for more just drags the foot.
            float reach = (bindPos[footId] - bindPos[thighId]).magnitude * 1.6f;
            float stride = Mathf.Min(p.stepLength, reach);
            float swingTime = Mathf.Clamp(stride / Mathf.Max(0.6f, speed) * 0.5f, 0.04f, 0.3f);

            if (!leg.ready)
            {
                leg.plant = under;
                leg.ready = true;
                leg.swinging = false;
            }

            if (leg.swinging)
            {
                leg.swingT += dt / swingTime;
                if (leg.swingT >= 1f)
                {
                    leg.swingT = 1f;
                    leg.swinging = false;
                    leg.plant = leg.target;
                    if (swingingLeg == side) swingingLeg = -1;
                    return leg.plant;
                }
                float t = leg.swingT * leg.swingT * (3f - 2f * leg.swingT);
                Vector3 swing = Vector3.Lerp(leg.swingFrom, leg.target, t);
                swing.y += Mathf.Sin(leg.swingT * Mathf.PI) * stride * (0.25f + 0.25f * speedN);
                return swing;
            }

            leg.plant.y = ground + ankle;
            if (Flat(leg.plant - under).magnitude > stride * 0.5f && swingingLeg < 0)
            {
                swingingLeg = side;
                leg.swinging = true;
                leg.swingT = 0f;
                leg.swingFrom = leg.plant;
                Vector3 own = Flat(anchorVel - carryVel);
                Vector3 ahead = own.sqrMagnitude > 0.04f ? own.normalized : facing;
                // Aim at where the hips will be when the foot lands, half a stride in front of them.
                leg.target = under + Flat(anchorVel) * swingTime + ahead * (stride * 0.5f);
                leg.target.y = ground + ankle;
            }
            return leg.plant;
        }

        /// <summary>
        /// A stiff leg is a fixed length: the further a planted foot is from straight below the hip,
        /// the lower the hips must sit for that leg to still reach it. Without this the pelvis is
        /// pinned at ride height, the legs are wedged between it and the floor, and they cannot
        /// swing at all - which is exactly what makes a pawn look like it is gliding.
        /// </summary>
        float PelvisDrop(Vector3 footL, Vector3 footR)
        {
            float drop = 0f;
            for (int side = 0; side < 2; side++)
            {
                if (legs[side].swinging) continue;
                int thighId = side == 0 ? (int)BodyId.ThighL : (int)BodyId.ThighR;
                int footId = side == 0 ? (int)BodyId.FootL : (int)BodyId.FootR;
                float legLength = (bindPos[footId] - bindPos[thighId]).magnitude;
                Vector3 hip = bodies[0].position + bodies[0].rotation * bindPos[thighId];
                Vector3 foot = side == 0 ? footL : footR;
                float reach = Flat(foot - hip).magnitude;
                float vertical = Mathf.Sqrt(Mathf.Max(0.0001f, legLength * legLength - reach * reach));
                drop = Mathf.Max(drop, legLength - vertical);
            }
            return Mathf.Min(drop, 0.08f);
        }

        /// <summary>
        /// Aims a one-piece leg at a world point. There is no knee, so only the direction can be
        /// matched; the ankle counter-rotates to keep the sole flat.
        /// </summary>
        void LegIk(Vector3 foot, int side, out Quaternion thigh, out Quaternion ankle)
        {
            int thighId = side == 0 ? (int)BodyId.ThighL : (int)BodyId.ThighR;
            int footId = side == 0 ? (int)BodyId.FootL : (int)BodyId.FootR;
            Quaternion hipsRot = bodies[0].rotation;
            Vector3 bindDir = bindPos[footId] - bindPos[thighId];
            Vector3 hip = bodies[0].position + hipsRot * bindPos[thighId];
            Vector3 want = Quaternion.Inverse(hipsRot) * (foot - hip);
            if (want.sqrMagnitude < 1e-6f || bindDir.sqrMagnitude < 1e-6f)
            {
                thigh = ankle = Quaternion.identity;
                return;
            }
            thigh = Quaternion.FromToRotation(bindDir.normalized, want.normalized);
            float angle = Quaternion.Angle(Quaternion.identity, thigh);
            if (angle > 55f) thigh = Quaternion.Slerp(Quaternion.identity, thigh, 55f / angle);
            ankle = Quaternion.Inverse(thigh);
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>
        /// Where a palm ball is this step: on its hold, or for the hand that is changing holds, on an
        /// arc that peels off the wall, flings past the new hold and drops back onto it. Always within
        /// climbArmReach of its shoulder.
        /// </summary>
        Vector3 PalmTarget(int slot, RagdollParams p)
        {
            if (climbLunge > 0f)
            {
                // Lunging: both arms flung up the wall ahead of the body, off their holds.
                Vector3 reach = climbUpAxis + climbAcross * (lungeSide * 0.8f) - wallNormal * 0.35f;
                return Shoulder(slot) + reach.normalized * p.climbArmReach;
            }
            Vector3 target = handHold[slot];
            if (movingHand == slot && handStep < 1f)
            {
                float t = Smooth(handStep);
                float arc = Mathf.Sin(handStep * Mathf.PI);
                target = Vector3.Lerp(swingFrom, handHold[slot], t);
                target += wallNormal * (arc * 0.1f);
                // Fling it past the hold and let it drop back on - little arms flailing for the hold
                // is the joke. Only reaching up: a hand moving down has no reason to shoot upward.
                if (Vector3.Dot(handHold[slot] - swingFrom, climbUpAxis) > 0f)
                    target += climbUpAxis * (arc * p.climbOvershoot * 0.25f);
            }
            Vector3 shoulder = Shoulder(slot);
            float settle = TopOutSettle;
            if (settle > 0f)
            {
                // Standing up on the top: the hands let go of the lip and hang at the sides.
                int arm = slot == 0 ? (int)BodyId.ArmL : (int)BodyId.ArmR;
                Quaternion rest = Quaternion.Euler(0f, 0f, slot == 0 ? p.armRestDown : -p.armRestDown);
                Vector3 hang = bodies[(int)BodyId.Chest].rotation * (rest * (slot == 0 ? Vector3.left : Vector3.right));
                target = Vector3.Lerp(target, shoulder + hang * (jointOffset[arm + 1].magnitude + palmLocal[slot].magnitude), settle);
            }
            return shoulder + Vector3.ClampMagnitude(target - shoulder, p.climbArmReach);
        }

        /// <summary>
        /// Aims one arm at its palm. While climbing, ApplyClimbPose places the arms exactly; this is
        /// the puppet's version of the same aim, so the drives already agree when physics resumes.
        /// </summary>
        Quaternion ClimbReach(bool left, int slot, RagdollParams p, float panic)
        {
            Transform chestT = bodies[(int)BodyId.Chest].transform;
            Vector3 shoulder = bodies[left ? (int)BodyId.ArmL : (int)BodyId.ArmR].position;
            // Point the arm at the palm's hold and nothing else. A held hand is fixed in the world,
            // so as the body climbs past it the arm sweeps from overhead down past the shoulder on
            // its own - that sweep is the animation, and it cannot fall out of step with the climb
            // because the climb is what produces it.
            Vector3 aim = PalmTarget(slot, p) - shoulder;
            if (aim.sqrMagnitude < 1e-6f) aim = -wallNormal;
            Vector3 local = chestT.InverseTransformDirection(aim.normalized);
            return Quaternion.FromToRotation(left ? Vector3.left : Vector3.right, local);
        }

        /// <summary>One arm pointed along the dive, a little up and a little out to its own side.</summary>
        Quaternion DiveReach(bool left)
        {
            Transform chest = bodies[(int)BodyId.Chest].transform;
            Vector3 side = Vector3.Cross(Vector3.up, diveDirection);
            Vector3 aim = diveDirection + Vector3.up * 0.4f + side * (left ? -0.55f : 0.55f);
            Vector3 local = chest.InverseTransformDirection(aim.normalized);
            return Quaternion.FromToRotation(left ? Vector3.left : Vector3.right, local);
        }

        Quaternion ReachPose(PawnHand hand, bool left, bool air)
        {
            Transform chest = bodies[(int)BodyId.Chest].transform;
            Vector3 shoulder = bodies[left ? (int)BodyId.ArmL : (int)BodyId.ArmR].position;
            Vector3 aim = hand.Pivots ? hand.Pivot - shoulder   // R1155: to where it holds
                : hand.HasReach && !hand.IsHolding ? hand.ReachPoint - shoulder
                : Quaternion.AngleAxis(air ? -45f : -15f, chest.right) * chest.forward;
            Vector3 local = chest.InverseTransformDirection(aim.normalized);
            return Quaternion.FromToRotation(left ? Vector3.left : Vector3.right, local);
        }

        void SetPuppet(BodyId id, Quaternion localRotation) => puppet[(int)id].localRotation = localRotation;

        // ---------------------------------------------------------------- drives

        /// <summary>
        /// Swinging a leg costs inertia, and the foot dominates it: 2.5 kg at 0.19 m from the hip is
        /// three times the thigh's 3 kg at 0.10 m. Lighter feet therefore buy cadence far more cheaply
        /// than any drive setting. Whatever the legs give up goes into the hips, so the pawn still
        /// weighs the same and every impulse-based threshold keeps its meaning.
        /// </summary>
        void ApplyMasses(RagdollParams p)
        {
            float thigh = p.thighMass > 0.01f ? p.thighMass : baseMass[(int)BodyId.ThighL];
            float foot = p.footMass > 0.01f ? p.footMass : baseMass[(int)BodyId.FootL];
            if (Mathf.Approximately(bodies[(int)BodyId.ThighL].mass, thigh)
                && Mathf.Approximately(bodies[(int)BodyId.FootL].mass, foot)) return;
            bodies[(int)BodyId.ThighL].mass = bodies[(int)BodyId.ThighR].mass = thigh;
            bodies[(int)BodyId.FootL].mass = bodies[(int)BodyId.FootR].mass = foot;
            float moved = 2f * (baseMass[(int)BodyId.ThighL] - thigh) + 2f * (baseMass[(int)BodyId.FootL] - foot);
            bodies[0].mass = Mathf.Max(1f, baseMass[0] + moved);
        }

        void Drives(RagdollParams p, float k)
        {
            ApplyMasses(p);
            float r = p.damperRatio;
            // Dynamic softening hits the upper body and arms fully, legs/anchor only by lowerBodyDynamicShare.
            float kLower = StateFactor * Mathf.Lerp(1f, Stiffness, p.lowerBodyDynamicShare) * heldUp;   // (heldUp 1 unless it is held: R1155)
            float anchorSpring = Floating ? 0f : p.hipAnchorStrength * kLower;   // the water holds it up
            // Near critical damping for the body on its anchor spring. At the shared 0.1 ratio it was
            // at 39% of critical, so after every change of direction the body swung past the path
            // and back around the anchor - the "root" wobbling from side to side.
            float anchorRatio = p.anchorDamperRatio > 0.0001f ? p.anchorDamperRatio : r;
            var linear = new JointDrive { positionSpring = anchorSpring, positionDamper = anchorSpring * anchorRatio, maximumForce = float.MaxValue };
            anchorJoint.xDrive = linear;
            anchorJoint.yDrive = linear;
            anchorJoint.zDrive = linear;
            // Anchor joint axis is world-up: X drive = yaw toward facing, YZ drive = keep the hips upright.
            anchorJoint.angularXDrive = new JointDrive { positionSpring = p.yawStrength * kLower, positionDamper = p.balanceDamper * 0.5f * kLower, maximumForce = float.MaxValue };
            float firm = HoldFirm(p);   // R1155: pulling at somebody it braces itself; held, it has only so much to do that with (1 and no limit else)
            anchorJoint.angularYZDrive = new JointDrive { positionSpring = p.balanceStrength * kLower * firm, positionDamper = p.balanceDamper * kLower * Mathf.Sqrt(firm), maximumForce = HeldBalance(p) };

            float limp = struggleTimer > 0f ? 1f : Mathf.Lerp(0.3f, 1f, heldUp);   // R1155: one that hangs on a hand hangs, unless it thrashes
            float lower = p.lowerBodySpring * (heldUp < 1f ? kLower / Mathf.Max(0.01f, heldUp) * limp : kLower);
            float upper = p.upperBodySpring * k * limp;
            float arm = p.armSpring * k * (shoveTimer > 0f ? p.shoveArmMultiplier : 1f)
                        * (struggleTimer > 0f ? p.struggleArmMultiplier : 1f);
            float armL = arm * ArmBoost(handL, p);
            float armR = arm * ArmBoost(handR, p);
            // Diving the body is limp (k = 0) but the arms hold their reach.
            if (Diving || Prone) armL = armR = p.armSpring * p.diveArmStiffness;
            if (Diving && PawnRushPhysics != null)
            {
                // Pawn Rush (R246): the diving body holds its plank pose instead of going limp.
                upper = p.upperBodySpring * PawnRushPhysics.diveBodyStiffness;
                lower = p.lowerBodySpring * PawnRushPhysics.diveBodyStiffness;
            }
            Slerp(BodyId.Chest, upper, r);
            Slerp(BodyId.Head, upper, r);
            // A drive tracks up to 1/damperRatio rad/s and no further, because Slerp() ties the damper
            // to the spring. At damperRatio 0.1 that is 1.59 Hz, so a fast stepping gait is filtered
            // away. The legs get their own, lower ratio; the anchor and torso keep the stable one.
            //
            // But one drive is doing two jobs: swinging the leg AND holding the body up on it. Loose
            // enough to swing fast is too loose to stand on, which is why a low ratio alone just makes
            // the pawn collapse. So the ratio follows the gait: loose on the leg that is in the air,
            // firm on the leg that is carrying weight. The lower foot is the one taking the load.
            float legR = p.legDamperRatio > 0.0001f ? p.legDamperRatio : r;
            float rL = legR, rR = legR;
            if (legR < r)
            {
                float lift = (bodies[(int)BodyId.FootR].position.y - bodies[(int)BodyId.FootL].position.y) / 0.04f;
                float stanceL = Mathf.Clamp01(0.5f + 0.5f * Mathf.Clamp(lift, -1f, 1f));
                rL = Mathf.Lerp(legR, r, stanceL);
                rR = Mathf.Lerp(legR, r, 1f - stanceL);
            }
            Slerp(BodyId.ThighL, lower, rL);
            Slerp(BodyId.FootL, lower, rL);
            Slerp(BodyId.ThighR, lower, rR);
            Slerp(BodyId.FootR, lower, rR);
            Slerp(BodyId.ArmL, armL, r);
            Slerp(BodyId.HandL, armL, r);
            Slerp(BodyId.ArmR, armR, r);
            Slerp(BodyId.HandR, armR, r);

            // A drive's damper pulls the joint toward targetAngularVelocity, which is zero everywhere
            // in Unity unless it is set. So while the pose is swinging, the damper is braking the very
            // motion the spring is asking for. Handing it the pose's own angular velocity removes that
            // brake without touching the spring, the damping ratio or the stability of anything else.
            float step = Time.fixedDeltaTime;
            bool feed = p.driveFeedForward > 0.001f && step > 0f && targetsPrimed;
            for (int i = 1; i < Count; i++)
            {
                Quaternion local = puppet[i].localRotation;
                if (PoseOverride != null)
                {
                    var o = PoseOverride(i);
                    if (o.HasValue) local = o.Value;
                }
                // ConfigurableJoint.targetRotation is relative to the joint's starting orientation.
                Quaternion target = Quaternion.Inverse(startRel[i] * local) * startRel[i];
                joints[i].targetRotation = target;
                joints[i].targetAngularVelocity = feed
                    ? AngularVelocity(prevTarget[i], target, step) * p.driveFeedForward
                    : Vector3.zero;
                prevTarget[i] = target;
            }
            targetsPrimed = true;
        }

        float ArmBoost(PawnHand hand, RagdollParams p)
        {
            if (hand.IsHolding) return p.grabArmMultiplier;
            return input.grab && State != PawnState.Ragdoll ? p.reachArmMultiplier : 1f;
        }

        /// <summary>Angular velocity that carries <paramref name="from"/> to <paramref name="to"/> in dt.</summary>
        static Vector3 AngularVelocity(Quaternion from, Quaternion to, float dt)
        {
            Quaternion delta = to * Quaternion.Inverse(from);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (float.IsNaN(axis.x) || axis.sqrMagnitude < 1e-8f) return Vector3.zero;
            if (angle > 180f) angle -= 360f;
            Vector3 w = axis.normalized * (angle * Mathf.Deg2Rad / dt);
            // A teleporting pose (respawn, get-up blend) must not become a huge velocity command.
            return w.sqrMagnitude > 900f ? Vector3.zero : w;
        }

        void Slerp(BodyId id, float spring, float ratio)
        {
            joints[(int)id].slerpDrive = new JointDrive
            {
                positionSpring = spring * SlerpDriveScale,
                positionDamper = spring * ratio * SlerpDriveScale,
                maximumForce = float.MaxValue,
            };
        }

        // ---------------------------------------------------------------- collisions

        public void OnPartCollision(RagdollBodyPart part, Collision c, bool enter)
        {
            if (NetworkPuppet) return;
            ColliderOwner.TryGetValue(c.collider, out RagdollPawn other);
            if (other == this) return;
            if (other != null && TeamGuardTouch(other, enter)) return;   // 팀원 방해 막기 (RagdollPawn.TeamGuard.cs; nothing outside 폰 러쉬 추가판)
            var p = P;
            if (other != null)
            {
                contactTimer = p.contactLinger;
                // Being touched by a pawn mid-shove counts as a hit (stiffness only, no damage).
                if (shoveTimer > 0f) other.NotifyShoved();
            }
            if (!enter) return;

            float impact = 0f;
            Vector3 normal = Vector3.up;
            int n = c.contactCount;
            for (int i = 0; i < n; i++)
            {
                var contact = c.GetContact(i);
                float s = Mathf.Abs(Vector3.Dot(c.relativeVelocity, contact.normal));
                if (s <= impact) continue;
                impact = s;
                normal = contact.normal;
            }
            if (other == null) NoteFlop(part, impact, normal);   // R656: the flop sound (RagdollPawn.CourseSounds.cs)
            impact = PawnRushLandingImpact(impact, normal, other);   // unchanged outside Pawn Rush

            // A Pawn Rush skill moving a pawn into others decides what that contact does (a push or a
            // knockdown by its own rules); a wall ends a dash without flooring the dasher.
            if (other != null && (SkillShielded || other.SkillShielded)) return;
            if (other != null && (KrFlying || other.KrFlying) && !Diving && !other.Diving) return;   // R1253: the knight's leap goes over heads, a bump on the way floors neither (a dive still does)
            if (other != null && (NmStomped(other) || other.NmStomped(this))) return;   // R1038: the knight and a piece its 나이트메어 stomped
            if (other == null && dashing && Mathf.Abs(normal.y) < 0.6f) return;
            if (other == null && SkillLandingSafe && normal.y > 0.6f) return;   // landing from a skill (10-11)
            if (other == null && KrFlying && KdStill(c)) return;   // R1253: a step's edge or a wall does not trip the knight in its vault or its dance (what swings at it still floors it)
            if (other == null && qdFlying) return;   // R1030 ② 다듬기 5: the queen's 여왕 강림 flight is placed, not thrown (a wall, a ledge)
            if (other == null && CmPlaced) return;   // R1030: and her 체크메이트 일섬's cuts
            if (other == null && NmCarried) return;   // R1038: so are the knight's 나이트메어 leap and its stand on a head
            // And a teammate carried along in a king's procession (Sword Fight, RagdollPawn.KingWalk.cs): neither side is floored.
            if (KwRiding || other != null && other.KwRiding) return;
            if (Diving && other != null)
            {
                // Slide tackle. A diver is already on the floor, so it is never knocked down by the
                // pawn it hits; the pawn it hits goes over from far less than an ordinary bump.
                // (R1049, ultNoBump - Sword Fight only: not a piece driving its ultimate, UltBumpProof.)
                // R1235 (user 12-30: "팀원은 다이빙으로 안 넘어지게 하는게 나을듯(트롤방지)"): nor a Pawn Rush teammate - no tackle, no push.
                if (DiveSpares(other)) return;
                if (impact >= p.diveTackleImpact && other.State != PawnState.Ragdoll && !other.NetworkPuppet && !other.UltBumpProof)
                {
                    other.KnockCause(this, null);   // R1116: the record's "by" (RagdollPawn.Record.cs)
                    other.Knockdown("다이빙 태클", p.diveTackleHold);
                    other.AddVelocity((diveDirection * p.diveTacklePush + Vector3.up * (p.diveTacklePush * 0.4f)) * other.PushScale);
                    Tackles++;
                }
                return;
            }
            // The belly flop at the end of a dive IS the dive; only something in the way (a wall, a
            // hazard) can turn it into a real knockdown.
            if (Diving && Mathf.Abs(normal.y) > 0.6f) return;

            var hazard = c.collider.GetComponentInParent<RagdollHazard>();
            if (hazard != null && hazard.alwaysKnockdown && impact >= hazard.minImpact)
            {
                KnockCause(null, c.collider);   // R1116: which hazard
                Knockdown("회전 봉");
                return;
            }
            // Climbing, the body is placed, not thrown: its speed against the wall it is on, or the lip
            // it is stepping over, is the script's and not an impact. Counted as a hit, every climb onto
            // a ledge left the pawn loose for half a second as it stood up there. Only a pawn can hit a
            // climber (and a hazard, above).
            if (Climbing && other == null) return;
            // R1038 ② (Sword Fight): a piece under the knight's 나이트메어 - the knight coming down on it, standing on its flat
            // head - is pressed into the floor, not floored by it; it is thrown off when its squash ends (RagdollPawn.Nightmare.cs).
            if (NmPressed && (other == null || other.NmPressed)) return;
            // R1049 (ultNoBump, Sword Fight only: its RushParams alone set it; skill priority U4): a piece driving its ultimate
            // is not floored by a hard bump with another piece's body (UltBumpProof, RagdollPawn.PawnRushSkills.cs) - it is
            // jostled as by a lighter one (below), and the other piece's side of the bump is its own, as it was. A floor or a
            // wall it hits (other == null) floors it as ever: a fall is a fall.
            // R1252: nor is the queen at her greatsword, by a body she has thrown about or a piece in her way (QueenBladeBumpProof); a
            // dive tackle floors her (above), and so does a fall.
            // R1235: nor by a teammate's dive, however hard it comes in (Pawn Rush): this side of the contact is judged here.
            if (impact >= p.knockdownImpulseThreshold &&
                !(other != null ? UltBumpProof || QueenBladeBumpProof || other.Diving && DiveSpares(other) : QueenChainSteady))
            {
                KnockCause(other, c.collider);   // R1116: the pawn bumped into, or what the body hit
                Knockdown(other != null ? "캐릭터 충돌" : "충격·낙하");
                return;
            }
            bool support = Mathf.Abs(normal.y) > 0.6f &&
                           (part.id == BodyId.FootL || part.id == BodyId.FootR || part.id == BodyId.Hips);
            if (!support && impact >= p.hitImpactThreshold && State == PawnState.Active && !SeventhPloughs /* R1259 */)
            {
                hitTimer = p.hitRecoveryTime;
                if (other != null && shoveTimer <= 0f && bumpCooldown <= 0f && !Grabbing && !BeingHeld && !Climbing)
                    Bump(p, other, c.relativeVelocity);
            }
        }

        /// <summary>
        /// Ran into another pawn hard enough to feel it: the two bounce apart a little and this one's
        /// run is broken off, instead of the anchor carrying on and grinding the bodies together.
        /// Both pawns get the collision, so each bounces itself. Walking into someone to push them
        /// is untouched: the anchor builds up again straight away and the push goes on.
        /// </summary>
        void Bump(RagdollParams p, RagdollPawn other, Vector3 relative)
        {
            Vector3 away = Flat(bodies[0].position - other.bodies[0].position);
            if (away.sqrMagnitude < 1e-4f) return;
            away.Normalize();
            bumpCooldown = 0.3f;
            // Only the speed the two met at along the line between them counts: a grazing arm swing
            // is not a bump.
            float closing = Mathf.Abs(Vector3.Dot(Flat(relative), away));
            float into = -Vector3.Dot(anchorVel - carryVel, away);
            if (into > 0f) anchorVel += away * into;
            // The lighter piece bounces further: a pawn off the king 1.5 times as far, the king half as far.
            AddVelocity(away * (Mathf.Min(p.bumpBounceMax, closing * p.bumpBounce) * BumpShare(other)));
            FunSolidBump(p, other, away, closing);   // 12-05 fun test: the rook's 단단한 몸 (RagdollPawn.FunHud.cs; nothing with the switch off)
        }

        // ---------------------------------------------------------------- hits (IHitReceiver)

        /// <summary>
        /// What every attack does to a pawn (RagdollDriver forwards IHitReceiver.ApplyHit here).
        /// <paramref name="push"/> is a velocity change in m/s for the whole body. With a knockdown the pawn
        /// goes limp and stays down <paramref name="knockdownSeconds"/>; without one it only staggers (the
        /// hit stiffness, low foot grip, and the anchor carried along with the push, so it slides and
        /// recovers instead of being yanked back). Stamina comes off in the bar's own seconds, and on a wall
        /// that can be what opens the hands. <paramref name="drop"/> lets go of the wall and any ledge first.
        /// Only the machine that simulates the pawn applies hits; a network puppet ignores them.
        /// </summary>
        public void TakeHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool drop)
        {
            if (NetworkPuppet) return;
            if (GiantSturdy) return;   // R1259: too big
            if (KingCallShielded) return;   // on its way in to its king (R146)
            var p = P;
            if (stamina < 0f) stamina = p.climbStaminaMax;
            Hits++;
            LastHit = $"{push.magnitude:0.#} m/s" + (knockdownSeconds > 0f ? $", 넘어짐 {knockdownSeconds:0.#}초" : "")
                      + (staminaDamage > 0f ? $", 스테미나 -{staminaDamage:0.#}" : "") + (drop ? ", 떨어뜨림" : "");
            if (staminaDamage > 0f) UseStamina(p, staminaDamage);
            if (drop) LetGo(0.6f);
            if (knockdownSeconds > 0f && !Floating) Knockdown("피격", knockdownSeconds);
            else if (push.sqrMagnitude > 1e-4f) hitTimer = Mathf.Max(hitTimer, p.hitRecoveryTime);
            // Heavier pieces go less far (M11): the king a third, the rook two thirds.
            // (JY-skill-lab: and a piece under a close guard much less, 근접 호위.)
            push *= PushScale * WardPushScale;
            // Still on the wall (no drop, no knockdown): the wall takes the push, only the stamina counts.
            if (push.sqrMagnitude <= 1e-6f || climbKinematic) return;
            AddVelocity(push);
            if (State == PawnState.Ragdoll) return;
            anchorVel += Flat(push);
            if (push.y > 0.5f)
            {
                // A push that lifts: let it, instead of the launch guard cutting it off.
                freeFlight = Mathf.Max(freeFlight, 0.4f);
                airTimer = Mathf.Max(airTimer, 0.1f);
                holdAir = 0f;   // nor is it a leap in a hold any more (R1155: LeapsNoHigher)
            }
        }

        /// <summary>Let go of whatever the pawn hangs from and fall: the wall it climbs, any ledge or thing in
        /// its hands, the hook's rope and an environment rope (M5, M6).</summary>
        void LetGo(float cooldown)
        {
            DropHook();
            DropRope();
            if (Climbing || topOutTimer > 0f) StopClimb(cooldown);
            EndClimbPose();
            handL.Release(cooldown);
            handR.Release(cooldown);
            vaultTimer = 0f;
            ledgePush = 0f;
        }

        /// <summary>
        /// Back to a clean standing pawn with nothing in progress, before a respawn: off the wall (and out of
        /// the kinematic climb pose), hands empty, out of anyone's hands, no dive, vault, throw, thrash or
        /// knockdown under way, and no platform speed carried over. Hooks and ropes join this list.
        /// </summary>
        void ClearActions()
        {
            Climbing = false;
            topOutTimer = cornerTimer = 0f;
            if (climbKinematic)
            {
                // Straight back to physics; the teleport places every body next.
                climbKinematic = false;
                foreach (var rb in bodies) rb.isKinematic = false;
            }
            holdsPlaced = false;
            handL.Release();
            handR.Release();
            // Whoever had this pawn by a hand lets go, or their joint would drag it back across the map.
            ReleaseHolders(0.5f);
            heldTimer = struggleTimer = escapeProgress = struggleBuilt = grabImmune = 0f;
            holder = null;
            heldCollider = null;
            vaultTimer = ledgePush = 0f;
            pullUpUsed = throwOnShoveEnd = false;
            knockdownHold = knockdownLying = 0f;
            Floating = false;
            carryVel = Vector3.zero;
            carryRise = 0f;
            launched = false;
            ClearHook();
            rope = null;
            ropeTopping = false;
            squashTimer = squashImmune = staggerTimer = 0f;
            ClearAbilities();
            ClearSkills();
            ClearTeamGuard();
            surfaceVel = climbSurfaceVel = Vector3.zero;
            groundCollider = climbCollider = null;
            groundSurface = climbSurface = null;
            groundSpeedSurface = null;
            // Holding grab through the respawn must not grab or climb the first thing it sees.
            climbGrabLatch = true;
            climbCooldown = Mathf.Max(climbCooldown, 0.5f);
            legs[0].ready = legs[1].ready = false;
            swingingLeg = -1;
            strideDrop = landDip = 0f;
            input.jump = input.shove = input.ability = input.ability2 = input.ability3 = false;
            interactPressed = false;
        }

        // ---------------------------------------------------------------- utilities

        public void Teleport(Vector3 hipsPosition, Vector3 faceDirection)
        {
            DropCordTies("순간이동 (되살아남 등)");
            DropLassoTies("순간이동 (되살아남 등)");   // R965: no bishop's rope goes with a respawn
            SpendCutSkill();   // R1234: a skill a respawn cuts short has been used (RagdollPawn.RespawnGuard.cs)
            ClearActions();
            Vector3 face = FlatDir(faceDirection, Vector3.forward);
            Quaternion rot = Quaternion.LookRotation(face, Vector3.up);
            for (int i = 0; i < Count; i++)
            {
                var rb = bodies[i];
                Vector3 pos = hipsPosition + rot * bindPos[i];
                Quaternion r = rot * bindRot[i];
                rb.transform.SetPositionAndRotation(pos, r);
                rb.position = pos;
                rb.rotation = r;
                // R983 (the 12-01 build test): a kinematic body takes no velocity, and Unity warns about each one it is
                // given. A puppet is kinematic, and the practice yard seats a rider on its eagle with this every Update,
                // LateUpdate and FixedUpdate (EagleRig.Ride) - on a PC that does not simulate the yard, 22 lines a rider
                // each time: 4.3 million lines (263 MB of Player.log) in 4 min 35 s. As R683 did in SetNetworkPuppet.
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
            anchorPos = hipsPosition;
            anchorVel = Vector3.zero;
            leanAccel = leanLastVel = Vector3.zero;
            leanAlign = 1f;
            anchor.transform.SetPositionAndRotation(hipsPosition, rot);
            anchor.position = hipsPosition;
            anchor.rotation = rot;
            facing = face;
            State = PawnState.Active;
            stateTimer = 0f;
            StateFactor = 1f;
            Stiffness = 1f;
            contactTimer = hitTimer = shoveTimer = airTimer = 0f;
            Diving = false;
            diveCooldown = jumpTimer = 0f;
            freeFlight = 0.3f;
            sprintBlend = 0f;
            airPose = riseBudget = 0f;
            stamina = -1f;          // refilled on the next step
            Exhausted = false;
            SetRagdollFriction(false);
            stanceNow = 0f;
            NetworkSnap = true;
        }

        /// <summary>The hips straight down to the skill's stance (after a Teleport into it), not eased there.</summary>
        public void SnapStance() => stanceNow = Mathf.Clamp(SkillStance, 0f, 0.12f);

        /// <summary>
        /// Right after a <see cref="Teleport"/> (every body at its bind pose): the bodies placed at once in a pose, each part
        /// turned to <paramref name="local"/>'s rotation in its parent (null = the bind's), about its own joint, parent first.
        /// The next drive targets start from it, so the piece arrives in that pose instead of a T-pose it then moves out of.
        /// </summary>
        public void SnapPose(Func<int, Quaternion?> local)
        {
            if (NetworkPuppet || local == null) return;
            for (int i = 1; i < Count; i++)
            {
                var parent = bodies[ParentOf[i]];
                var j = joints[i];
                Quaternion r = parent.rotation * (local(i) ?? Quaternion.identity);
                // The joint's pivot stays where the parent holds it; the part turns about it.
                Vector3 pivot = j != null ? parent.transform.TransformPoint(j.connectedAnchor) : parent.position + parent.rotation * jointOffset[i];
                Vector3 pos = j != null ? pivot - r * j.anchor : pivot;
                var rb = bodies[i];
                rb.transform.SetPositionAndRotation(pos, r);
                rb.position = pos;
                rb.rotation = r;
                if (!rb.isKinematic)   // R983: as Teleport (a climbing or hanging pawn's bodies are kinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
            targetsPrimed = false;
            NetworkSnap = true;
        }

        // ---------------------------------------------------------------- networking

        /// <summary>Puppet mode: all bodies go kinematic and the controller stops; poses come from the wire.</summary>
        public void SetNetworkPuppet(bool on)
        {
            if (NetworkPuppet == on) return;
            NetworkPuppet = on;
            if (on)
            {
                // R1134: the new host's piece has no tower round it, and nothing it laid.
                DropTrapTower();
                DropLaid();
            }
            handL.Release();
            handR.Release();
            for (int i = 0; i < Count; i++)
            {
                var rb = bodies[i];
                // R683 (the 11-15 build test): out of puppet mode first, then the velocities. A kinematic body takes
                // no velocity: set before this line, Unity dropped both and warned about each ("Setting linear
                // velocity of a kinematic body is not supported") - twenty-two lines a pawn every time a PC took a
                // match over, 770 in one player's log. SwordFightPawn.Respawn already worked round it this way.
                rb.isKinematic = on;
                if (!on)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.interpolation = on ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            }
            cameraFooting = false;   // a remote pawn's floor is not sensed here; follow its hips
            if (!on)
            {
                anchorPos = bodies[0].position;
                anchorVel = Vector3.zero;
                // R1149 (the 12-22 build test): and the anchor's body, as Teleport puts it. A puppet's stood where the pawn was
                // built; the new host's first step then swept it all the way to the pawn at once, and its spring and damper threw
                // the pawn faster than PawnRushRunaway lets one fly - back to its checkpoint.
                Quaternion upright = Quaternion.LookRotation(facing, Vector3.up);
                anchor.transform.SetPositionAndRotation(anchorPos, upright);
                anchor.position = anchorPos;
                anchor.rotation = upright;
                Diving = false;
                State = PawnState.Active;
                StateFactor = 1f;
                Stiffness = 1f;
                stateTimer = 0f;
            }
        }

        public void CaptureNetworkPose(RagdollPose pose)
        {
            pose.hips = bodies[0].transform.position;
            for (int i = 0; i < Count; i++) pose.rotations[i] = bodies[i].transform.rotation;
            pose.state = State == PawnState.Ragdoll ? (byte)1 : State == PawnState.GettingUp ? (byte)2 : (byte)0;
            pose.grounded = Grounded;
            pose.grabbing = Grabbing;
            pose.snap = NetworkSnap;
            pose.sprinting = Sprinting;
            pose.exhausted = Exhausted;
            pose.held = BeingHeld;
            pose.stamina = Stamina;
            pose.escape = EscapeProgress;
            CaptureHook(pose);
            pose.piece = (byte)piece;
        }

        /// <summary>Rebuild the whole pawn from hips + rotations (see jointOffset in Awake).</summary>
        public void ApplyNetworkPose(RagdollPose pose)
        {
            poseScratch[0] = pose.hips;
            for (int i = 1; i < Count; i++)
                poseScratch[i] = poseScratch[ParentOf[i]] + pose.rotations[ParentOf[i]] * jointOffset[i];
            for (int i = 0; i < Count; i++)
            {
                var rb = bodies[i];
                rb.transform.SetPositionAndRotation(poseScratch[i], pose.rotations[i]);
                rb.position = poseScratch[i];
                rb.rotation = pose.rotations[i];
            }
            State = pose.state == 1 ? PawnState.Ragdoll : pose.state == 2 ? PawnState.GettingUp : PawnState.Active;
            StateFactor = pose.state == 1 ? 0f : 1f;
            Grounded = pose.grounded;
            anchorPos = pose.hips;
            // What the stamina gauge on a client needs to draw its own pawn.
            Sprinting = pose.sprinting;
            Exhausted = pose.exhausted;
            heldTimer = pose.held ? 0.2f : 0f;
            netGrabbing = pose.grabbing;   // R642: the grab HUD pairs a puppet's hand with the pawn it holds
            netStamina = pose.stamina;
            netEscape = pose.escape;
            ApplyHook(pose);
            if (pose.piece != (byte)piece) SetPiece((ChessFight.Network.PieceKind)pose.piece);
            FaceFromPose(pose);   // R111: the skills' effects read a puppet's facing
        }

        public bool IsFinite()
        {
            foreach (var rb in bodies)
            {
                Vector3 v = rb.position;
                if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
                    float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z)) return false;
            }
            return true;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        static Vector3 FlatDir(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : fallback;
        }
    }
}
