using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// One of the practice yard's three eagles (R870, Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md §5; user 11-27: "독수리에
    /// 비행 능력 … 독수리를 탄 사람은 비행 조작감"): the tutorial opening's royal eagle (TU_Eagle.fbx, posed by EagleRig) on
    /// its perch. The local pawn that stands in the perch's gold ring and presses the use key (R882) gets on (a hop up, then sat astride the back,
    /// teleported there every frame, its own keys off), and the eagle flies by the player's keys, the same keys as the
    /// pawn's and meaning the same:
    ///   the mouse (the camera) is where it flies - its heading follows the view, and looking up or down climbs or dives;
    ///   forward flaps (faster), back slows to a hover, left / right slide sideways with a bank;
    ///   jump is one hard beat up, sprint folds the wings into a fast dive; the left button held is the talons, the
    ///   right button cries (R880);
    ///   the skill key held gets off - right there when low, else it flies home and lets the rider off at the ring;
    ///   R (back to the start) sends it home empty.
    /// It flies inside the castle's outer wall below 18 m, at least 1.1 m above whatever is under it, and slides along
    /// walls (casts against what does not move). R872 (user 11-27): it has a body of its own (a kinematic capsule and a
    /// head ball beside it in the scene, moved with it each physics step) - pawns bump into it, stand on it, and are
    /// knocked by it in flight, its rider passes through it; and it flies with weight (PracticeYardLayout's flight
    /// numbers: a turn that builds and fades, a path that carries on through it, speed paid for a climb).
    /// Offline and local: each PC has its own yard and its own eagles (the online yard is the design's step 5).
    /// How its body moves (the wings, legs, tail and head in each of these): YardEagle.Anim.cs (R874).
    /// Its talons (the grab key takes a pawn below and carries it) and its shadow on the ground: YardEagle.Talons.cs (R877).
    /// </summary>
    [DefaultExecutionOrder(-300)]
    public sealed partial class YardEagle : MonoBehaviour
    {
        public enum Mode { Perched, TakeOff, Flying, Returning, Landing, Boarding }

        public Mode Now { get; private set; } = Mode.Perched;
        public RagdollPawn Rider { get; private set; }
        public int Index { get; private set; }
        public L.Perch Perch { get; private set; }
        /// <summary>Where it stands on its perch (the body's middle).</summary>
        public Vector3 Home { get; private set; }
        public Vector3 RingCentre { get; private set; }
        public Vector3 Velocity => velocity;
        public float Speed => speed;
        public float HeightAboveFloor { get; private set; }
        /// <summary>The sprint key is held (flown by the keys): the dive, or the fast climb.</summary>
        public bool DiveHeld { get; private set; }
        public bool Bound => rig != null && rig.Whole;

        PracticeYardCourse course;
        EagleRig rig;
        // Who rides it (R895: a seat - this PC's player or one somewhere else; its keys are read from it).
        YardSeat seat;
        Vector3 pos, velocity, face, flat;
        float yaw, speed, climb, vy, boost, lateral, turnRate;
        // Its body for everything else (BuildShell), and the pawn that passes through it (the rider, and the rider who
        // just got off until clear of it).
        Rigidbody shell;
        CapsuleCollider shellBody;
        SphereCollider shellHead;
        RagdollPawn passing;
        // Skimming the moat (R873): how far the legs are let down (0..1), how hard the feet drag in the water (0..1), the
        // feet's depth under the body's middle as posed last frame, and the water thrown up.
        bool overWater;
        float skim, drag, feetBelow = 0.9f, sprayOwed, wakeOwed;
        ParticleSystem spray, wake;
        Material sprayLook, wakeLook;
        Texture2D sprayDot, wakeRing;
        float beatPhase, beatWeight, fold, reach, hover, rise;
        float mountFor, dismountFor, boostCool, cryCool, modeAt, idleSeed;
        bool holdShown, jumpWas, shoveWas, useFresh = true;
        Vector3 boardFrom, riderOffset;
        readonly RaycastHit[] hits = new RaycastHit[24];
        // The rider's pose this frame (kept for the re-seat after physics and before drawing).
        float riderLean = 14f, riderArms = -72f, riderLook, riderDrop;

        // ------------------------------------------------------------------ setup

        public void Setup(PracticeYardCourse owner, L.Perch perch, int index)
        {
            course = owner;
            Perch = perch;
            Index = index;
            idleSeed = index * 1.7f;
            face = Quaternion.Euler(0f, perch.yaw, 0f) * Vector3.forward;
            Home = perch.top - face * L.EagleBack + Vector3.up * EagleRig.StandHeight;
            RingCentre = perch.top + face * L.RingAhead;
            foreach (var c in GetComponentsInChildren<Collider>(true)) Destroy(c);
            rig = new EagleRig(transform);
            if (!rig.Whole) Debug.LogWarning("[PracticeYard] 독수리 뼈대를 찾지 못해 움직이지 않습니다: " + name);
            pos = Home;
            standsAt = Home - Vector3.up * EagleRig.StandHeight;
            yaw = perch.yaw;
            LoadSounds();
            Pose(0f);
            BuildShell();
            BuildTalons();
            GameEmotes.Shown += AnswerEmote;
        }

        void OnDestroy()
        {
            GameEmotes.Shown -= AnswerEmote;
            if (shell != null) Destroy(shell.gameObject);
            DropWater();
            DropWind();
            DropTalons();
        }

        // ------------------------------------------------------------------ its body (R872: "독수리에 충돌 판정")

        // Beside the eagle in the scene, not under it: a kinematic body moved with MovePosition each physics step, so
        // what it touches is pushed by how fast it flies (a child of the posed model would be teleported every frame).
        // The camera looks through it (CameraSeeThrough: it follows the eagle from behind).
        void BuildShell()
        {
            if (rig == null || !rig.Whole) return;
            var go = new GameObject(name + " body");
            go.transform.SetParent(transform.parent, false);
            go.transform.SetPositionAndRotation(transform.position, rig.Body);
            shell = go.AddComponent<Rigidbody>();
            shell.isKinematic = true;
            shell.useGravity = false;
            shell.interpolation = RigidbodyInterpolation.None;
            shellBody = go.AddComponent<CapsuleCollider>();
            shellBody.direction = 2;   // along the body, nose to tail
            shellBody.radius = L.ShellRadius;
            shellBody.height = L.ShellLength;
            go.AddComponent<CameraSeeThrough>();
            var head = new GameObject("Head");
            head.transform.SetParent(go.transform, false);
            shellHead = head.AddComponent<SphereCollider>();
            shellHead.radius = L.ShellHeadRadius;
            head.AddComponent<CameraSeeThrough>();
            MoveShell(true);
        }

        void MoveShell(bool atOnce)
        {
            if (shell == null) return;
            Quaternion body = rig.Body;
            if (atOnce) shell.transform.SetPositionAndRotation(transform.position, body);
            else { shell.MovePosition(transform.position); shell.MoveRotation(body); }
            shellHead.transform.localPosition = Quaternion.Inverse(body) * (rig.Head - transform.position);
            // The rider who got off touches it again once clear of it.
            if (passing != null && Rider != passing &&
                (passing.Hips == null || (passing.Hips.position - pos).sqrMagnitude > L.RiderClear * L.RiderClear))
            {
                Pass(passing, false);
                passing = null;
            }
            // So does the pawn the talons let go.
            if (loosed != null && Carried != loosed &&
                (loosed.Hips == null || (loosed.Hips.position - pos).sqrMagnitude > L.RiderClear * L.RiderClear))
            {
                if (loosed != Rider) Pass(loosed, false);
                loosed = null;
            }
        }

        void Pass(RagdollPawn pawn, bool through)
        {
            if (shell == null || pawn == null) return;
            // The pawn's own bodies' colliders (not everything under its root: a bot's or a clone's root is the yard).
            foreach (var body in pawn.bodies)
            {
                if (body == null) continue;
                foreach (var c in body.GetComponentsInChildren<Collider>(true))
                {
                    Physics.IgnoreCollision(shellBody, c, through);
                    Physics.IgnoreCollision(shellHead, c, through);
                }
            }
        }

        // The rider is off its back (the body lets the pawn through until it is clear).
        YardSeat DropRider()
        {
            var was = seat;
            Rider = null;
            seat = null;
            return was;
        }

        /// <summary>Its body for the others: the capsule along its back (null without the model's bones).</summary>
        public Collider Body => shellBody;

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            if (rig == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            boostCool = Mathf.Max(0f, boostCool - dt);
            cryCool = Mathf.Max(0f, cryCool - dt);
            // R895: on a PC that does not simulate the yard it is only drawn, from what the simulating PC sends
            // (YardEagle.Net.cs: YardNet has set this frame's numbers already).
            if (course != null && course.Remote) { NetStep(dt); Pose(dt); Seat(); return; }
            if (Now != Mode.Flying) { TalonsOff(); DiveHeld = false; }   // only a flown eagle takes and carries
            switch (Now)
            {
                case Mode.Perched: Perched(dt); break;
                case Mode.TakeOff: TakeOff(dt); break;
                case Mode.Flying: Fly(dt); break;
                case Mode.Returning: Return(dt); break;
                case Mode.Landing: Land(dt); break;
                case Mode.Boarding: Board(dt); break;
            }
            Pose(dt);
            Seat();
        }

        // After the physics step and after the pawn's own late work, so the rider never drifts off the seat.
        void FixedUpdate() { Seat(); MoveShell(false); TalonsFixed(); }
        void LateUpdate() { Seat(); Listen(Time.deltaTime); }

        void Seat()
        {
            if (Rider != null && rig != null) rig.Ride(Rider, riderLean, riderArms, 0f, riderLook, riderDrop, riderOffset);
        }

        // ------------------------------------------------------------------ on the perch

        void Perched(float dt)
        {
            pos = Home;
            velocity = Vector3.zero;
            speed = vy = lateral = boost = turnRate = 0f;
            yaw = Mathf.MoveTowardsAngle(yaw, Perch.yaw, 120f * dt);
            // R882 (user 11-28: "금박 원형에 가만히 있으면 타는 게 아니라 f 로 타게"): standing in the ring only offers
            // the ride; the use key (the pawn's skill key, F) takes it. A moment after getting off it is not offered.
            // R895: anyone in the yard (a seat each) - the first whose key goes down in the ring.
            mountFor = Mathf.Min(0f, mountFor + dt);
            if (course == null || mountFor < 0f) return;
            foreach (var s in course.Seats)
            {
                if (s.Mounted || !s.Ready || !InRing(s)) continue;
                if (s.Local)
                    PracticeYardHud.Current?.Notice(ChessFight.Network.Loc.F("{0} 키를 눌러 독수리에 올라타세요", "[" + GameSettings.KeyCap(GameKey.Use) + "]"), 0.25f);
                if (s.UsePressed || (AutoBoardForTest && s.Local)) { Mount(s); return; }
            }
        }

        /// <summary>The automatic check: the ring takes the pawn without the key (no key is pressed in batch mode).</summary>
        public static bool AutoBoardForTest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => AutoBoardForTest = false;

        void Mount(YardSeat s)
        {
            var pawn = s.Pawn;
            mountFor = 0f;
            holdShown = false;
            var hud = s.Local ? PracticeYardHud.Current : null;
            hud?.Hold(-1f, "");
            if (!course.TakeRider(this, s)) return;
            Rider = pawn;
            seat = s;
            if (passing != null && passing != pawn) Pass(passing, false);
            passing = pawn;
            Pass(pawn, true);
            // Up onto its back first (Board), then the take-off.
            Now = Mode.Boarding;
            modeAt = Time.time;
            boardFrom = pawn.Hips.position;
            riderOffset = boardFrom - rig.Seat(0f);
            yaw = Perch.yaw;
            useFresh = AutoBoardForTest;   // the key that got on does not start getting off (the check presses none)
            hud?.Notice("", 0f);
        }

        // ------------------------------------------------------------------ getting on (R882: "올라갈 때도 자연스럽게 올라탈 수 있도록")

        // The pawn goes up onto the back in a hop over BoardTime - from where it stood to the seat, lifted on the way -
        // while the eagle sinks on its legs to take it (YardEagle.Anim's perched pose reads Boarding); then the take-off.
        void Board(float dt)
        {
            pos = Home;
            velocity = Vector3.zero;
            float t = Mathf.Clamp01((Time.time - modeAt) / L.BoardTime);
            float s = Mathf.SmoothStep(0f, 1f, t);
            Vector3 seat = rig.Seat(0f);
            riderOffset = (boardFrom - seat) * (1f - s) + Vector3.up * (L.BoardHop * Mathf.Sin(t * Mathf.PI));
            riderLean = Mathf.Lerp(30f, 14f, s);
            riderArms = Mathf.Lerp(-20f, -72f, s);
            if (t < 1f) return;
            riderOffset = Vector3.zero;
            Now = Mode.TakeOff;
            modeAt = Time.time;
            speed = 2.5f;
            vy = 4.5f;
            jumpWas = shoveWas = grabWas = true;   // a key already down does not boost, cry or open the talons at once
            Play(cryClip, CryVolume);
        }

        /// <summary>How far the pawn is up onto the back (0 on the ground .. 1 seated), getting on; else 0.</summary>
        public float BoardShare => Now == Mode.Boarding ? Mathf.Clamp01((Time.time - modeAt) / L.BoardTime) : 0f;

        // ------------------------------------------------------------------ the take-off: a crouch and a leap into the first beats

        void TakeOff(float dt)
        {
            float t = Time.time - modeAt;
            // The crouch first (YardEagle.Anim): it does not leave the perch yet.
            if (t < L.CrouchTime) { beatWeight = 0f; beatPhase = 0f; velocity = flat = Vector3.zero; return; }
            beatWeight = 1f;
            beatPhase += dt * 2.7f;
            vy = Mathf.MoveTowards(vy, 2f, 4f * dt);
            flat = new Vector3(face.x, 0f, face.z) * speed;
            Move(new Vector3(flat.x, vy, flat.z) * dt, true);
            if (t >= L.CrouchTime + TakeOffLeap) { Now = Mode.Flying; modeAt = Time.time; }
        }

        // ------------------------------------------------------------------ flying by the keys

        void Fly(float dt)
        {
            // R895: the rider's keys and camera come from its seat (this PC's player, or one somewhere else whose keys
            // YardNet put there); a seat whose player has a menu open reads as no keys.
            var s = seat ?? course.Local;
            var intent = driven ?? new MoveIntent { Move = s.Move, Jump = s.Jump, ShoveHeld = s.Talons, Grab = s.Cry, Sprint = s.Sprint, Interact = s.Use };
            // R880 (user 11-28: "좌클릭으로 잡기 우클릭 울기"): the left button (the pawn's dive key) held is the talons,
            // the right button (the pawn's grab key) pressed is the cry.
            bool talonKey = (intent.ShoveHeld || intent.Shove);
            bool jump = intent.Jump && !jumpWas, cry = intent.Grab && !shoveWas;
            jumpWas = intent.Jump; shoveWas = intent.Grab;
            DiveHeld = intent.Sprint;

            // Where the camera looks: the heading follows its level direction, its pitch climbs or dives.
            bool view = !s.Local || course.Orbit != null;
            float camYaw = view ? s.CamYaw : yaw;
            Vector3 aim = view ? s.Aim : Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float camPitch = Mathf.Asin(Mathf.Clamp(-aim.y, -1f, 1f)) * Mathf.Rad2Deg;   // > 0: looking down
            // The turn has weight: its rate builds and fades (TurnAccel) toward what the angle off the view asks for, never
            // faster than the bird can turn at this speed (slower in a dive, quicker hovering).
            float wantTurn = Mathf.DeltaAngle(yaw, camYaw);
            float fastest = speed > L.FlapSpeed ? Mathf.Lerp(L.TurnRate, L.DiveTurnRate, Mathf.InverseLerp(L.FlapSpeed, L.DiveSpeed, speed))
                                                : Mathf.Lerp(L.HoverTurnRate, L.TurnRate, Mathf.InverseLerp(1f, L.GlideSpeed, speed));
            turnRate = Mathf.MoveTowards(turnRate, Mathf.Clamp(wantTurn * L.TurnGain, -fastest, fastest), L.TurnAccel * dt);
            float step = turnRate * dt;
            if (Mathf.Abs(step) > Mathf.Abs(wantTurn) && step * wantTurn > 0f) step = wantTurn;   // not past the view
            yaw += step;

            float lean = L.LevelPitch - camPitch;
            if (Mathf.Abs(lean) < L.ClimbDeadZone) lean = 0f;
            else lean -= Mathf.Sign(lean) * L.ClimbDeadZone;
            float wantClimb = Mathf.Clamp(lean * L.ClimbGain, -L.MaxClimb, L.MaxClimb);

            float want = intent.Sprint ? L.DiveSpeed : intent.Move.y > 0.1f ? L.FlapSpeed : intent.Move.y < -0.1f ? 0f : L.GlideSpeed;
            // The talons (the grab key), and the weight in them.
            TalonsStep(talonKey, dt);
            if (Carried != null) want *= L.CarrySlow;
            // A climb costs speed and a dive gives it (not while it holds back to a hover).
            if (want > 0f) want = Mathf.Max(0f, want - Mathf.Sin(climb * Mathf.Deg2Rad) * L.ClimbCost);
            speed = Mathf.MoveTowards(speed, want, (want > speed ? L.Accel : L.Brake) * dt);
            effort = Mathf.MoveTowards(effort, Mathf.Clamp01((want - speed) / 3f), 3f * dt);
            climb = Mathf.MoveTowards(climb, wantClimb, L.ClimbRate * dt);
            float slow = Mathf.InverseLerp(3.5f, 1f, speed);                    // 1: hovering
            float vyWant = Mathf.Lerp(speed * Mathf.Sin(climb * Mathf.Deg2Rad), wantClimb / L.MaxClimb * L.HoverClimb, slow);
            if (jump && boostCool <= 0f)
            {
                boost = L.BoostSpeed;
                boostCool = L.BoostCooldown;
                beatPhase = Mathf.Floor(beatPhase) + 1f;   // a fresh power stroke now
                StartSurge();
            }
            boost = Mathf.MoveTowards(boost, 0f, L.BoostDecay * dt);
            vy = Mathf.MoveTowards(vy, vyWant, L.VerticalAccel * dt);
            lateral = Mathf.MoveTowards(lateral, intent.Move.x * L.StrafeSpeed, L.StrafeAccel * dt);
            if (cry && cryCool <= 0f) { cryCool = L.CryCooldown; Play(cryClip, CryVolume); StartCry(); }

            Vector3 heading = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, heading);
            float level = speed * Mathf.Cos(climb * Mathf.Deg2Rad) * (1f - slow) + speed * slow;
            // The path follows the nose a moment late (Carry): through a turn it slides on the old way first.
            flat = Vector3.Lerp(flat, heading * level + right * lateral, 1f - Mathf.Exp(-dt / L.Carry));
            velocity = flat + Vector3.up * (vy + boost);
            velocity += Inward() * 4f;
            Move(velocity * dt, false);

            // The wings: beating while flapping forward, hovering, climbing hard or boosting; half folded in a dive.
            hover = Mathf.MoveTowards(hover, slow, 3f * dt);
            bool flapping = intent.Move.y > 0.1f || slow > 0.4f || vy > 1.5f || boost > 0.5f;
            // Lighter strokes cruising, full ones working (speeding up, climbing, hovering, a surge).
            float full = Mathf.Lerp(0.72f, 1f, Mathf.Max(effort, Mathf.Max(slow, boost > 0.5f || vy > 1.5f ? 1f : 0f)));
            beatWeight = Mathf.MoveTowards(beatWeight, flapping && !intent.Sprint ? full : 0f, 4f * dt);
            fold = Mathf.MoveTowards(fold, intent.Sprint ? 0.55f : 0f, 3f * dt);
            reach = Mathf.MoveTowards(reach, 0f, 3f * dt);
            // (R1151, dy 12-23: a bird this big beats slowly; each stroke is deeper instead)
            beatPhase += dt * (Mathf.Lerp(1.45f, 2.3f, hover) + 0.55f * effort * (1f - hover));

            // Getting off: the skill key held. Low: off here; high: home first.
            if (!intent.Interact) useFresh = true;
            bool hold = intent.Interact && useFresh;
            dismountFor = hold ? dismountFor + dt : 0f;
            var hud = s.Local ? PracticeYardHud.Current : null;
            if (hold) hud?.Hold(dismountFor / L.DismountHold, ChessFight.Network.Loc.T("내리는 중"));
            else if (dismountFor == 0f && holdShown) hud?.Hold(-1f, "");
            holdShown = hold;
            if (dismountFor >= L.DismountHold)
            {
                dismountFor = 0f;
                holdShown = false;
                hud?.Hold(-1f, "");
                if (HeightAboveFloor <= L.HopOffHeight) HopOff();
                else
                {
                    Now = Mode.Returning;
                    modeAt = Time.time;
                    Say(s, 1);
                }
            }
            else if (s.Home && !driven.HasValue)
            {
                // Back to the start: the rider goes there, the eagle home on its own.
                course.ReleaseRider(this, DropRider(), s.Start, s.StartRotation * Vector3.forward, null);
                Now = Mode.Returning;
                modeAt = Time.time;
            }

            riderLean = 14f + Mathf.Clamp(speed, 0f, L.DiveSpeed) * 1.1f - 12f * hover;
            riderArms = -72f;
            riderLook = Mathf.Clamp(turnRate * 0.25f, -35f, 35f);
        }

        // Low over the floor: the rider jumps down with the eagle's speed; the eagle goes home empty.
        void HopOff()
        {
            var was = DropRider();
            course.ReleaseRider(this, was, null, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, velocity * 0.6f + Vector3.up * 2.5f);
            Now = Mode.Returning;
            modeAt = Time.time;
            if (was != null) Say(was, 2);
        }

        // ------------------------------------------------------------------ home on its own

        void Return(float dt)
        {
            Vector3 flat = new Vector3(Home.x - pos.x, 0f, Home.z - pos.z);
            float far = flat.magnitude;
            // Up first to a safe height (over the walls and the platform), then across, then down onto the perch.
            float cruise = Mathf.Max(Home.y + 4f, L.ReturnCruiseY);
            float wantY = far > 2.5f ? cruise : Home.y + 2f;
            bool high = pos.y > cruise - 1.5f || far < 2.5f;
            Vector3 across = far > 0.01f ? flat / far : face;
            float go = high ? Mathf.Min(L.ReturnSpeed, far * 1.5f) : 1.5f;
            speed = Mathf.MoveTowards(speed, go, L.Accel * dt);
            vy = Mathf.MoveTowards(vy, Mathf.Clamp((wantY - pos.y) * 1.5f, -4f, 5f), L.VerticalAccel * dt);
            float wantYaw = Mathf.Atan2(across.x, across.z) * Mathf.Rad2Deg;
            float step = Mathf.Clamp(Mathf.DeltaAngle(yaw, far > 1f ? wantYaw : Perch.yaw), -120f * dt, 120f * dt);
            yaw += step;
            turnRate = Mathf.Lerp(turnRate, step / dt, 1f - Mathf.Exp(-8f * dt));
            flat = Vector3.zero;
            // Always toward home (near it the body already turns to the perch's facing; it must not fly that way).
            velocity = (far > 0.01f ? across : Vector3.zero) * speed + Vector3.up * vy;
            Move(velocity * dt, false);
            beatWeight = Mathf.MoveTowards(beatWeight, 1f, 4f * dt);
            fold = Mathf.MoveTowards(fold, 0f, 3f * dt);
            hover = Mathf.MoveTowards(hover, far < 3f ? 1f : 0f, 2f * dt);
            beatPhase += dt * (far < 3f ? 2.4f : 1.7f);
            boost = lateral = 0f;
            if (far < 0.6f && pos.y - Home.y < 2.6f) { Now = Mode.Landing; modeAt = Time.time; }
            // A way home that is blocked for long: put it back (it is a practice yard, not a puzzle).
            if (Time.time - modeAt > 25f) Arrive();
            riderLean = 10f; riderArms = -72f; riderLook = 0f;
        }

        // Down onto the perch: braking beats, the legs thrown forward, the body reared back.
        void Land(float dt)
        {
            pos = Vector3.MoveTowards(pos, new Vector3(Home.x, pos.y, Home.z), 3f * dt);
            pos.y = Mathf.MoveTowards(pos.y, Home.y, 2.4f * dt);
            velocity = Vector3.down * 2.4f;
            yaw = Mathf.MoveTowardsAngle(yaw, Perch.yaw, 150f * dt);
            turnRate = 0f;
            speed = 0f;
            beatWeight = 1f;
            hover = 1f;
            reach = Mathf.MoveTowards(reach, 1f, 4f * dt);
            beatPhase += dt * 2.9f;
            if ((pos - Home).sqrMagnitude < 0.0025f || Time.time - modeAt > 3f) Arrive();
        }

        void Arrive()
        {
            pos = Home;
            yaw = Perch.yaw;
            Now = Mode.Perched;
            beatWeight = 0f;
            StartSettle();
            if (Rider != null)
            {
                // Let off at the ring, facing the yard.
                var was = DropRider();
                course.ReleaseRider(this, was, RingCentre + face * 0.6f, face, null);
                Say(was, 2);
            }
            mountFor = -1.5f;   // a moment before the ring takes the pawn again
        }

        // ------------------------------------------------------------------ moving: walls, floor, ceiling, the rim

        // Back in from the castle's outer wall (0 further than FlyPushBand inside it).
        Vector3 Inward() => new Vector3(Push(pos.x, L.FlyMin.x, L.FlyMax.x), 0f, Push(pos.z, L.FlyMin.y, L.FlyMax.y)) * 3f;

        static float Push(float v, float min, float max)
        {
            float low = Mathf.InverseLerp(min + L.FlyPushBand, min, v), high = Mathf.InverseLerp(max - L.FlyPushBand, max, v);
            return low * low - high * high;
        }

        void Move(Vector3 delta, bool takingOff)
        {
            bool free = !takingOff && Now != Mode.Landing;
            // Down in the moat, below the floors' tops: the floors' sides (the moat's inner walls, drawn only - the
            // floors' own boxes are 1 m thick) are walls.
            if (free && pos.y < L.RimTopY + L.BodyRadius) delta = MoatWalls(delta);
            // The floor here and ahead (0.2 s on at this speed: a hurdle, a wall's top): it levels off at its clearance
            // above them instead of touching and bouncing up, and rises to it in time.
            if (free)
            {
                Vector3 step = new Vector3(delta.x, 0f, delta.z);
                float dt = Mathf.Max(Time.deltaTime, 1e-4f);
                float minY = Mathf.Max(LineOver(pos), Mathf.Max(LineOver(pos + step), LineOver(pos + step * (1f + 0.2f / dt))));
                if (pos.y + delta.y < minY)
                {
                    delta.y = Mathf.Max(delta.y, Mathf.Min(minY - pos.y, 10f * dt));
                    if (vy < 0f) vy = 0f;
                }
            }
            Vector3 left = delta;
            for (int pass = 0; pass < 2 && left.sqrMagnitude > 1e-8f; pass++)
            {
                float dist = left.magnitude;
                Vector3 dir = left / dist;
                if (Blocked(pos, dir, dist + 0.05f, out var hit))
                {
                    float travel = Mathf.Max(0f, hit.distance - 0.05f);
                    pos += dir * travel;
                    Vector3 n = hit.normal;
                    left = Vector3.ProjectOnPlane(left - dir * travel, n);
                    float into = Vector3.Dot(velocity, n);
                    if (into < 0f) velocity -= n * into;
                    Vector3 level = new Vector3(n.x, 0f, n.z);
                    float carried = Vector3.Dot(flat, level);
                    if (carried < 0f && level.sqrMagnitude > 1e-4f) flat -= level * (carried / level.sqrMagnitude);
                    if (Vector3.Dot(dir, n) < -0.6f) { if (speed > 4f) StartBump(); speed *= 0.6f; }   // nose first into a wall
                    if (n.y > 0.5f && vy < 0f) vy = 0f;
                    if (n.y < -0.5f && vy > 0f) vy = 0f;
                }
                else { pos += left; left = Vector3.zero; }
            }
            // The floor under it: never lower than MinClearance above it (or the moat's water).
            float floorY = FloorUnder(pos, out overWater);
            HeightAboveFloor = pos.y - floorY;
            float line = floorY + Clearance(overWater);
            if (free && pos.y < line)
            {
                pos.y = Mathf.MoveTowards(pos.y, line, 10f * Time.deltaTime);
                if (vy < 0f) vy = 0f;
            }
            float ceiling = Carried != null ? L.CarryCeilingY : L.CeilingY;   // carrying, it flies low for the others to see
            if (pos.y > ceiling) { pos.y = Mathf.Max(ceiling, pos.y - 6f * Time.deltaTime); if (vy > 0f) vy = 0f; boost = Mathf.Min(boost, 0f); }
            if (Now == Mode.Landing) return;
            // The castle's outer wall, its towers and the moat's sides: drawn only (the map's look has no colliders), so
            // kept clear of by the layout's numbers.
            pos.x = Mathf.Clamp(pos.x, L.FlyMin.x, L.FlyMax.x);
            pos.z = Mathf.Clamp(pos.z, L.FlyMin.y, L.FlyMax.y);
            if (pos.y < L.RimTopY + L.BodyRadius)
            {
                // Down in the moat: inside its walls.
                pos.x = Mathf.Clamp(pos.x, L.MoatMin.x + L.BodyRadius, L.MoatMax.x - L.BodyRadius);
                pos.z = Mathf.Clamp(pos.z, L.MoatMin.y + L.BodyRadius, L.MoatMax.y - L.BodyRadius);
            }
            if (pos.y < L.TowerTopY + L.BodyRadius)
            {
                float keep = L.TowerRadius + L.BodyRadius;
                foreach (var tower in L.Towers)
                {
                    var d = new Vector2(pos.x, pos.z) - tower;
                    float r = d.magnitude;
                    if (r >= keep || r < 1e-3f) continue;
                    d = tower + d / r * keep;
                    pos.x = Mathf.Clamp(d.x, L.FlyMin.x, L.FlyMax.x);
                    pos.z = Mathf.Clamp(d.y, L.FlyMin.y, L.FlyMax.y);
                }
            }
        }

        // What it may not fly through: anything that does not move (the map, its walls, the perches). Pawns, crates and
        // the rider are passed through (it pushes nothing; the talons are step 3).
        bool Blocked(Vector3 from, Vector3 dir, float dist, out RaycastHit best)
        {
            best = default;
            float nearest = float.MaxValue;
            int n = Physics.SphereCastNonAlloc(from, L.BodyRadius, dir, hits, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f || Moves(h.collider) || Mine(h.collider)) continue;
                if (h.distance < nearest) { nearest = h.distance; best = h; }
            }
            return nearest < float.MaxValue;
        }

        // How low it may fly: over the water low enough for the stretched feet to skim it (R873), else MinClearance.
        float Clearance(bool water) => (water ? Mathf.Lerp(L.MinClearance, Mathf.Clamp(feetBelow - L.SkimDip, 0.5f, 1.6f), skim) : L.MinClearance)
                                       + (Carried != null ? L.CarryLift : 0f);   // the pawn hangs under it

        float LineOver(Vector3 at)
        {
            float y = FloorUnder(at, out bool water);
            return y + Clearance(water);
        }

        // The moat's inner walls (R873, user 11-27: "안쪽 벽을 통과 됨"): below the floors' tops it may not go in under a
        // floor - the spot ahead is shut when something that does not move has its top above the body's underside there.
        Vector3 MoatWalls(Vector3 delta)
        {
            Vector3 x = new Vector3(delta.x, 0f, 0f), z = new Vector3(0f, 0f, delta.z);
            if ((x + z).sqrMagnitude < 1e-10f || !Shut(x + z)) return delta;
            bool shutX = Mathf.Abs(delta.x) > 1e-6f && Shut(x), shutZ = Mathf.Abs(delta.z) > 1e-6f && Shut(z);
            if (!shutX && !shutZ) { if (Mathf.Abs(delta.x) < Mathf.Abs(delta.z)) shutX = true; else shutZ = true; }   // a corner
            if (shutX) { delta.x = 0f; flat.x = 0f; velocity.x = 0f; }
            if (shutZ) { delta.z = 0f; flat.z = 0f; velocity.z = 0f; }
            if (shutX && shutZ) speed *= 0.6f;
            return delta;
        }

        bool Shut(Vector3 step)
        {
            Vector3 at = pos + step + step.normalized * L.MoatWallReach;
            int n = Physics.RaycastNonAlloc(new Vector3(at.x, L.CeilingY + 2f, at.z), Vector3.down, hits, 80f, ~0, QueryTriggerInteraction.Ignore);
            float under = pos.y - L.BodyRadius, over = pos.y + L.BodyRadius;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (Moves(c) || Mine(c) || hits[i].point.y <= under) continue;
                // R969 (user 12-01, a picture from the moat: "여기 투명벽"): something wholly over the body - the balance
                // beam across the south moat, 0.6 m with nothing under it - is flown under, not a wall. (The floors'
                // own boxes reach down to the moat's floor through PracticeYardCourse.BuildUnseenWalls, so they still shut.)
                if (c.bounds.min.y > over) continue;
                return true;
            }
            return false;
        }

        float FloorUnder(Vector3 at) => FloorUnder(at, out _);

        /// <summary>The top of what is under `at` (nothing that moves); `water`: it is the moat's water.</summary>
        float FloorUnder(Vector3 at, out bool water)
        {
            // The moat's water; outside the moat the rim's paving (drawn only, so by its number).
            bool overMoat = at.x > L.MoatMin.x && at.x < L.MoatMax.x && at.z > L.MoatMin.y && at.z < L.MoatMax.y;
            float floor = overMoat ? L.WaterTopY : L.RimTopY;
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 0.2f, Vector3.down, hits, 80f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (Moves(h.collider) || Mine(h.collider)) continue;
                if (h.distance < nearest) { nearest = h.distance; floor = Mathf.Max(floor, h.point.y); }
            }
            water = overMoat && floor <= L.WaterTopY + 0.01f;
            return floor;
        }

        // Its own body (the other eagles' bodies do stop it).
        bool Mine(Collider c) => c == shellBody || c == shellHead;

        static bool Moves(Collider c)
        {
            var body = c.attachedRigidbody;
            return body != null && !body.isKinematic;
        }

        // ------------------------------------------------------------------ skimming the moat (R873)

        // User 11-27: "물과 발이 상호작용 하여 물이 스치는 연출 … 물에 들어가게 하지는 말고 … 발도 같이 꺾이는 애니메이션".
        // The feet as posed: their depth under the body sets how low it may fly over the water (the toes just in it,
        // SkimDip), and while they touch, spray is thrown back and up from them and rings are left on the water.
        void SkimWater(float dt)
        {
            Vector3 feet = rig.Feet;
            feetBelow = Mathf.Lerp(feetBelow, pos.y + rise - feet.y, 1f - Mathf.Exp(-12f * dt));
            float above = feet.y - L.WaterTopY;
            bool touching = skim > 0.6f && overWater && above < L.SkimTouch;
            drag = Mathf.MoveTowards(drag, touching ? 1f : 0f, (touching ? 6f : 3f) * dt);
            if (!touching || dt <= 0f) { sprayOwed = wakeOwed = 0f; return; }
            if (spray == null) BuildWater();
            float went = flat.magnitude * dt;
            Vector3 back = flat.sqrMagnitude > 0.01f ? -flat.normalized : Vector3.zero;
            Vector3 side = Vector3.Cross(Vector3.up, back);
            Vector3 at = new Vector3(feet.x, L.WaterTopY + 0.03f, feet.z);
            sprayOwed += went * L.SprayPerMetre + dt * 4f;
            wakeOwed += went * L.WakePerMetre + dt * 0.8f;
            var p = new ParticleSystem.EmitParams();
            while (sprayOwed >= 1f)
            {
                sprayOwed -= 1f;
                float s = Random.Range(-1f, 1f);
                p.position = at + side * (s * 0.28f) + back * Random.Range(0f, 0.25f);
                p.velocity = back * (flat.magnitude * Random.Range(0.1f, 0.35f)) + side * (s * Random.Range(0.6f, 1.8f))
                             + Vector3.up * Random.Range(1.2f, 3.2f) * Mathf.Lerp(0.6f, 1.2f, Mathf.Clamp01(flat.magnitude / L.DiveSpeed));
                p.startSize = Random.Range(0.12f, 0.34f);
                p.startLifetime = Random.Range(0.45f, 0.85f);
                p.startColor = new Color(1f, 1f, 1f, Random.Range(0.5f, 0.9f));
                spray.Emit(p, 1);
            }
            while (wakeOwed >= 1f)
            {
                wakeOwed -= 1f;
                p.position = at + side * Random.Range(-0.2f, 0.2f);
                p.velocity = Vector3.zero;
                p.startSize = Random.Range(0.7f, 1.1f);
                p.startLifetime = Random.Range(1.1f, 1.6f);
                p.startColor = new Color(1f, 1f, 1f, 0.55f);
                wake.Emit(p, 1);
            }
        }

        void BuildWater()
        {
            sprayDot = Dot(32, false);
            wakeRing = Dot(64, true);
            sprayLook = LitMaterials.NewAdditiveParticles(sprayDot, new Color(.85f, .93f, 1f, 1f));
            wakeLook = LitMaterials.NewAdditiveParticles(wakeRing, new Color(.8f, .9f, 1f, 1f));
            if (sprayLook != null && sprayLook.HasProperty("_BaseMap")) sprayLook.SetTexture("_BaseMap", sprayDot);
            if (wakeLook != null && wakeLook.HasProperty("_BaseMap")) wakeLook.SetTexture("_BaseMap", wakeRing);
            spray = Thrown("Water spray", sprayLook, 300, 5f, false);
            wake = Thrown("Water rings", wakeLook, 120, 0f, true);
        }

        // A particle system that only draws what is thrown into it (Emit), in the world.
        ParticleSystem Thrown(string title, Material look, int most, float gravity, bool lyingFlat)
        {
            var go = new GameObject(name + " " + title);
            go.transform.SetParent(transform.parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.gravityModifier = gravity / Mathf.Max(0.01f, -Physics.gravity.y);
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(lyingFlat ? 0.9f : 1f, 0f), new GradientAlphaKey(lyingFlat ? 0.5f : 0.8f, .5f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, lyingFlat ? AnimationCurve.EaseInOut(0f, 0.35f, 1f, 2.6f) : AnimationCurve.Linear(0f, 1f, 1f, 0.4f));
            var draw = go.GetComponent<ParticleSystemRenderer>();
            draw.sharedMaterial = look;
            draw.renderMode = lyingFlat ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard;
            draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            draw.receiveShadows = false;
            system.Play();
            return system;
        }

        // A soft white dot, or a soft ring (the rings left on the water).
        static Texture2D Dot(int size, bool ring)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f).magnitude;
                    float a = ring ? Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) / 0.16f) : Mathf.Clamp01(1f - r);
                    a *= a;
                    byte v = (byte)(a * 255f);
                    px[y * size + x] = new Color32(v, v, v, v);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        void DropWater()
        {
            if (spray != null) Destroy(spray.gameObject);
            if (wake != null) Destroy(wake.gameObject);
            if (sprayLook != null) Destroy(sprayLook);
            if (wakeLook != null) Destroy(wakeLook);
            if (sprayDot != null) Destroy(sprayDot);
            if (wakeRing != null) Destroy(wakeRing);
        }

        /// <summary>For the check: how far the legs are down to the water (0..1), how hard the feet drag in it (0..1),
        /// and the feet's height above the water.</summary>
        public float Skim => skim;
        public float FeetDrag => drag;
        public float FeetAboveWater => rig != null && rig.Whole ? rig.Feet.y - L.WaterTopY : float.MaxValue;

        // ------------------------------------------------------------------ for the automatic check (PracticeYardValidation)

        MoveIntent? driven;

        /// <summary>The check's keys in place of the player's (no key is pressed in batch mode); null again with Stop.</summary>
        public void DriveForTest(Vector2 move, bool sprint = false, bool jump = false, bool use = false, bool grab = false) =>
            driven = new MoveIntent { Move = move, Sprint = sprint, Jump = jump, Interact = use, ShoveHeld = grab };   // grab: the talons' key (the left button)

        public void StopDrivingForTest() => driven = null;

        /// <summary>Puts the flying eagle somewhere at once (the check's way to the walls and the rim).</summary>
        public void PlaceForTest(Vector3 at, float yawDegrees)
        {
            pos = at;
            yaw = yawDegrees;
            velocity = flat = Vector3.zero;
            speed = vy = boost = lateral = turnRate = 0f;
        }

        /// <summary>Its body's middle this frame.</summary>
        public Vector3 Position => pos;

        // ------------------------------------------------------------------ sounds (the opening's takes, Resources/TutorialSfx)

        // R899 (the design's step 6, "소리 더"): besides the wing beats and the cries, what happens once is heard too -
        // a surge (one deep, heavy beat), a nose into a wall (the opening's crash, small), getting on and landing on the
        // perch (the feathers' ruffle), a catch (the cry and the held pawn's cork '뿍', the game's own CourseGrabbed), talons
        // shut on nothing (a sharp beat of air); and while it drops fast, the air past it (R900: DiveAir, made in code).
        // All of it is read from the eagle's own counts and mode (Listen), so a PC that only draws the eagle hears the same.
        const float WingVolume = .55f, CryVolume = .7f;
        const float SurgeVolume = .8f, BumpVolume = .45f, RuffleVolume = .6f, GrabbedVolume = .8f, MissVolume = .4f, RushVolume = .45f;   // R905 (user 11-28: "급강하 소리가 좀 센 거 같고"): the air .9 -> .45
        AudioSource voice, rush;
        AudioClip wingClip, cryClip, crashClip, ruffleClip, grabbedClip;
        int lastBeat = int.MinValue;
        Mode heardMode = Mode.Perched;
        int heardCatches, heardMisses, heardSurges, heardBumps, heardSettles;
        /// <summary>For the check: the one-off sounds Listen has played (counted in batch mode too, where nothing sounds).</summary>
        public int SoundsHeard { get; private set; }
        /// <summary>For the check: how loud the falling wind is now (0 .. 1).</summary>
        public float RushLevel { get; private set; }

        void LoadSounds()
        {
            if (Application.isBatchMode) return;
            wingClip = Resources.Load<AudioClip>("TutorialSfx/EagleWing");
            cryClip = Resources.Load<AudioClip>("TutorialSfx/EagleCry");
            crashClip = Resources.Load<AudioClip>("TutorialSfx/EagleCrash");
            ruffleClip = Resources.Load<AudioClip>("TutorialSfx/EagleRuffle");
            grabbedClip = Resources.Load<AudioClip>("PawnRushSkillSfx/CourseGrabbed");
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = .6f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 6f;
            voice.maxDistance = 60f;
            // R900: the dive's air on a child of its own, so its low-pass filter does not dull the wings and the cries.
            var air = new GameObject("Dive air");
            air.transform.SetParent(transform, false);
            rush = air.AddComponent<AudioSource>();
            rush.clip = DiveAir.Loop;
            rush.loop = true;
            rush.playOnAwake = false;
            rush.volume = 0f;
            rush.spatialBlend = .7f;
            rush.rolloffMode = AudioRolloffMode.Linear;
            rush.minDistance = 5f;
            rush.maxDistance = 50f;
            rushTone = air.AddComponent<AudioLowPassFilter>();
            rushTone.cutoffFrequency = 700f;
            rushTone.lowpassResonanceQ = 1.4f;
        }

        AudioLowPassFilter rushTone;
        float swoopCool;
        /// <summary>For the check: the dive's swoops heard (counted in batch mode too).</summary>
        public int Swoops { get; private set; }

        // Every frame, after it has moved (here or from the packets): what happened once since the last frame.
        void Listen(float dt)
        {
            if (Now != heardMode)
            {
                if (Now == Mode.Boarding) Heard(ruffleClip, RuffleVolume, 1.1f);
                heardMode = Now;
            }
            if (Catches != heardCatches)
            {
                if (Catches > heardCatches) { Heard(cryClip, CryVolume * 0.7f, 1.12f); Heard(grabbedClip, GrabbedVolume, 1f); }
                heardCatches = Catches;
            }
            if (Misses != heardMisses)
            {
                if (Misses > heardMisses) Heard(wingClip, MissVolume, 1.45f);
                heardMisses = Misses;
            }
            if (surgeCount != heardSurges) { heardSurges = surgeCount; Heard(wingClip, SurgeVolume, 0.78f); }
            if (bumpCount != heardBumps) { heardBumps = bumpCount; Heard(crashClip, BumpVolume, 1.15f); }
            if (settleCount != heardSettles) { heardSettles = settleCount; Heard(ruffleClip, RuffleVolume, 1f); }

            // The air past it while it drops fast (a steep dive falls about 11 m/s) or races (faster than flapping goes),
            // louder with the dive key held. R900 (user 11-28: "비행 급강하 할 때 사운드 넣어주고"): the yard's soft breeze
            // pitched up was hardly heard over it - now its own rushing air (DiveAir, made in code like the keyboard's
            // notes): a dull rumble at first that opens up bright and hissing as the dive gets steep and fast, and one
            // rising swoop as a dive with the key held begins.
            bool aloft = Now == Mode.Flying || Now == Mode.Returning;
            float falling = Mathf.Clamp01((-vy - 2.5f) / 7f), racing = 0.6f * Mathf.Clamp01((speed - L.FlapSpeed) / (L.DiveSpeed - L.FlapSpeed));
            float want = aloft ? Mathf.Max(falling, racing) * (DiveHeld ? 1f : 0.55f) : 0f;
            float was = RushLevel;
            RushLevel = Mathf.MoveTowards(RushLevel, want, (want > RushLevel ? 3f : 1.6f) * dt);
            swoopCool = Mathf.Max(0f, swoopCool - dt);
            if (DiveHeld && was < SwoopAt && RushLevel >= SwoopAt && swoopCool <= 0f)
            {
                swoopCool = 1.4f;
                Swoops++;
                Heard(voice != null ? DiveAir.Swoop : null, SwoopVolume, Random.Range(.94f, 1.06f));
            }
            if (rush == null) return;
            rush.volume = Mathf.Pow(RushLevel, 1.3f) * RushVolume * GameSettings.Effects;
            rush.pitch = 0.9f + 0.35f * RushLevel;
            if (rushTone != null) rushTone.cutoffFrequency = Mathf.Lerp(600f, 4200f, RushLevel * RushLevel);   // R905: less hiss at its top (6500 Hz)
            if (RushLevel > 0.01f) { if (!rush.isPlaying) rush.Play(); }
            else if (rush.isPlaying) rush.Stop();
        }

        const float SwoopAt = 0.3f, SwoopVolume = .45f;   // R905: .85 -> .45

        void HeardAll()
        {
            heardMode = Now;
            heardCatches = Catches; heardMisses = Misses;
            heardSurges = surgeCount; heardBumps = bumpCount; heardSettles = settleCount;
        }

        void Heard(AudioClip clip, float volume, float pitch)
        {
            SoundsHeard++;
            Play(clip, volume, pitch);
        }

        void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (voice == null || clip == null) return;
            voice.pitch = pitch * Random.Range(.96f, 1.04f);
            voice.PlayOneShot(clip, volume * GameSettings.Effects);
        }

        /// <summary>R900: the dive's sounds, made in code once (no file has them): rushing air as a seamless loop, and a
        /// swoop - air that swells and brightens, then falls away. Noise shaped by moving one-pole filters; the loop's
        /// gusts go round a whole number of times in it, and its end is faded into its start, so it never clicks.</summary>
        static class DiveAir
        {
            const int Rate = 44100;
            static AudioClip loop, swoop;
            public static AudioClip Loop => loop != null ? loop : loop = MakeLoop();
            public static AudioClip Swoop => swoop != null ? swoop : swoop = MakeSwoop();

            static float Coefficient(float hz) => 1f - Mathf.Exp(-2f * Mathf.PI * hz / Rate);

            static AudioClip MakeLoop()
            {
                const float seconds = 4f, fade = 0.5f;
                int n = (int)(seconds * Rate), f = (int)(fade * Rate);
                var raw = new float[n + f];
                var rng = new System.Random(900);
                float low = 0f, mid = 0f, band = 0f;
                float cLow = Coefficient(180f), cMid = Coefficient(1400f), cBand = Coefficient(3200f);
                for (int i = 0; i < raw.Length; i++)
                {
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    low += cLow * (white - low);
                    mid += cMid * (white - mid);
                    band += cBand * (white - band);
                    float t = (float)i / n;
                    // Gusts: 3 and 7 swells in the 4 s (whole numbers, so the loop's end meets its start).
                    float gust = 0.75f + 0.17f * Mathf.Sin(2f * Mathf.PI * 3f * t) + 0.08f * Mathf.Sin(2f * Mathf.PI * 7f * t + 1.3f);
                    raw[i] = gust * (low * 2.6f + mid * 0.9f + (band - mid) * 0.5f + (white - band) * 0.12f);   // rumble, body, edge, hiss
                }
                var samples = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float s = raw[i];
                    if (i < f) { float u = (float)i / f; s = s * Mathf.Sqrt(u) + raw[n + i] * Mathf.Sqrt(1f - u); }
                    samples[i] = s;
                }
                Normalize(samples, 0.8f);
                var clip = AudioClip.Create("Eagle dive air", n, 1, Rate, false);
                clip.SetData(samples, 0);
                return clip;
            }

            static AudioClip MakeSwoop()
            {
                const float seconds = 1.3f;
                int n = (int)(seconds * Rate);
                var samples = new float[n];
                var rng = new System.Random(901);
                float a = 0f, b = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / Rate;
                    // Swells for a third of a second, brightest at its top, then thins out and falls away.
                    float rise = Mathf.Clamp01(t / 0.32f), fall = Mathf.Exp(-Mathf.Max(0f, t - 0.32f) * 3.2f);
                    float env = rise * rise * (3f - 2f * rise) * fall;
                    float hz = 350f + 3600f * env;
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    a += Coefficient(hz) * (white - a);
                    b += Coefficient(hz * 0.5f) * (a - b);
                    samples[i] = env * (b * 1.8f + (a - b) * 0.7f);
                }
                Normalize(samples, 0.9f);
                var clip = AudioClip.Create("Eagle dive swoop", n, 1, Rate, false);
                clip.SetData(samples, 0);
                return clip;
            }

            static void Normalize(float[] s, float peak)
            {
                float top = 1e-6f;
                foreach (float v in s) top = Mathf.Max(top, Mathf.Abs(v));
                float k = peak / top;
                for (int i = 0; i < s.Length; i++) s[i] *= k;
            }
        }

        // A wing beat at the start of each power stroke while it beats.
        void SoundStep()
        {
            int beat = Mathf.FloorToInt(beatPhase);
            if (beat == lastBeat) return;
            lastBeat = beat;
            if (beatWeight > .35f) Play(wingClip, WingVolume * beatWeight, hover > .5f ? 1.08f : 1f);
        }
    }
}
