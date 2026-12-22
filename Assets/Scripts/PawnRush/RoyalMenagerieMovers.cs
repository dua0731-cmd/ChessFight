using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // The royal menagerie's animals (왕실 동물원, R1121, grey box): stand-in shapes on the shared obstacle clock
    // (RoyalMenagerieTimes), no models. Each is a RampartMover built at its reference pose (identity turn in the section's
    // frame unless said) whose Local gives the pose at a time; the hunting elephants and the crocodiles' snaps also follow
    // the pawns each PC sees. Hits and throws are judged only by the PC that simulates the characters
    // (ObstacleClock.Authority). Nobody has run any of it.

    // Pictures a validation can pose in Edit mode at a clock time (the meat lumps, the dust, the bubbles).
    public interface IMenageriePicture
    {
        void PosePicture(double time);
    }

    // Who is in a box: the characters' hit and throw handles.
    static class MenagerieReach
    {
        static readonly Collider[] near = new Collider[256];
        static readonly List<ImportedObstacleActor> actors = new List<ImportedObstacleActor>();
        static readonly List<ILaunchable> launchables = new List<ILaunchable>();

        public static List<ImportedObstacleActor> Actors(Vector3 centre, Vector3 half, Quaternion turn)
        {
            actors.Clear();
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, turn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor != null && !actors.Contains(actor)) actors.Add(actor);
            }
            return actors;
        }

        public static List<ILaunchable> Launchables(Vector3 centre, Vector3 half, Quaternion turn)
        {
            launchables.Clear();
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, turn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var one = near[i].GetComponentInParent<ILaunchable>();
                if (one != null && !launchables.Contains(one)) launchables.Add(one);
            }
            return launchables;
        }

        public static IHitReceiver HitsOf(ILaunchable one) => (one as Component) != null ? ((Component)one).GetComponentInParent<IHitReceiver>() : null;
    }

    // ① A tiger on its meat line: the body (this object's box) runs down the bank and across the lane after the meat lump,
    // slows onto it at the rail and eats lying there, gets up, turns round and runs back up after it. Running, it bowls over
    // whoever it meets, once a run; turning round (part of its run up, as getting up was before 12-22), it shoves them away.
    // The meat lump and the winch's wheel are pictures in the frame.
    public sealed class MeatLineTiger : RampartMover, IMenageriePicture
    {
        [SerializeField] int index;
        [SerializeField] Transform meat, wheel, rump;
        [SerializeField] Vector3 reference;

        readonly Dictionary<ImportedObstacleActor, long> knocked = new Dictionary<ImportedObstacleActor, long>();

        public int Index => index;
        public double Clock => ObstacleClock.Now + phase;   // its own clock (TigerMotion samples its run clips on it)
        public Transform Meat => meat;                      // its lump (TigerMotion lays a copy under the eating tiger)
        public int Knocked { get; private set; }

        public void Configure(int k, Transform meatLump, Transform winchWheel, Transform rumpPicture, Vector3 referencePoint)
        {
            index = k;
            meat = meatLump;
            wheel = winchWheel;
            rump = rumpPicture;
            reference = referencePoint;
        }

        // The body's middle in the frame at time t.
        public static Vector3 Middle(int k, double t, out Quaternion turn, out T.TigerDoes does)
        {
            does = T.Tiger(k, t, out float r, out float yaw, out float pitch, out float lie, out _, out float side);
            turn = Quaternion.Euler(pitch, yaw, 0f);
            return T.TigerAt(k, r, side, T.TigH * .5f - lie * .45f);   // 12-22: on this turn's strayed track (RoyalMenagerieTimes.TigerSway)
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = Middle(index, time, out turn, out _) - reference;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            var does = T.Tiger(index, now, out _, out float yaw, out _, out _, out _, out _, out float age, out _);
            bool round = does == T.TigerDoes.TurnRail && age >= T.TigTurnFrom && age <= T.TigTurnFrom + T.TigTurnFor;
            if (!T.Running(does) && !round) return;
            long run = T.TigerRun(index, now, does);
            Vector3 half = new Vector3(T.TigW * .5f + .15f, T.TigH * .5f + .25f, T.TigL * .5f + .15f);
            Vector3 push = T.Ahead(yaw) * T.TigPush + Vector3.up * T.TigLift;
            foreach (var actor in MenagerieReach.Actors(transform.position, half, transform.rotation))
            {
                if (!actor.CanReceiveObstacle) continue;
                if (knocked.TryGetValue(actor, out long last) && last == run) continue;
                knocked[actor] = run;
                if (round)
                {
                    Vector3 away = transform.parent.InverseTransformVector(actor.Position - transform.position);
                    away.y = 0f;
                    push = (away.sqrMagnitude > 1e-4f ? away.normalized : T.Ahead(yaw)) * T.TigShove + Vector3.up * T.TigLift;
                }
                actor.AddObstacleHit(transform.parent.TransformDirection(push), T.TigKnock);
                Knocked++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            var does = T.Tiger(index, time, out _, out _, out _, out _, out float lump);
            float b = T.LineB[index];
            if (meat != null)
            {
                bool shown = !float.IsNaN(lump);
                if (meat.gameObject.activeSelf != shown) meat.gameObject.SetActive(shown);
                if (shown) meat.localPosition = T.LineGround(index, lump, .3f);
            }
            // The winch turns while a lump is on its way (down in the wiggle and the run, up in the run and onto the top).
            if (wheel != null)
            {
                float spin = (float)T.Mod(time * 240.0, 360.0);
                bool turning = does == T.TigerDoes.Wiggle || does == T.TigerDoes.Down || does == T.TigerDoes.Up || does == T.TigerDoes.CatchTop;
                if (turning) wheel.localRotation = Quaternion.Euler(0f, T.YawUp(b) + T.LineTurn(index, T.WinchR), 0f) * Quaternion.Euler(0f, 0f, spin);   // about its axle (local z; R1121 12-21: it tumbled about x)
            }
            if (rump != null)
                rump.localRotation = Quaternion.Euler(0f, does == T.TigerDoes.Wiggle ? 14f * Mathf.Sin((float)T.Mod(time * 6.0 * Math.PI * 2.0, Math.PI * 2.0)) : 0f, 0f);
        }
    }

    // A picture bar from a to c in its parent's frame (an orangutan's arm, a crab's leg): its box is a unit cube scaled.
    public static class MenagerieLimb
    {
        public static void Pose(Transform bar, Vector3 a, Vector3 c, float thick)
        {
            if (bar == null) return;
            Vector3 d = c - a;
            float length = d.magnitude;
            if (length < .01f) { bar.localScale = Vector3.zero; return; }
            bar.localPosition = (a + c) * .5f;
            bar.localRotation = Quaternion.LookRotation(d / length, Mathf.Abs(d.y) > .99f * length ? Vector3.forward : Vector3.up);
            bar.localScale = new Vector3(thick, thick, length);
        }
    }

    // ② An elephant on the board that follows whoever is nearest and winds its trunk round them (the user 12-21: "코끼리는
    // 4마리로 줄이고 플레이어를 따라가는 추적을 넣은 뒤, 휘두르는게 아니라 코로 잡고 코로 감싸면서 돌릴거야"; 12-22 "장치 판정
    // 변경하고 남은 점 보완"). The beats and numbers are RoyalMenagerieTimes ②'s. A state machine in FixedUpdate on the
    // obstacle clock (who is near is not a function of time): Idle at home facing west; Track - walking after the nearest
    // one on the board, a dust ring under them; Lock - stopped, the ring red, the trunk reaching; then Hold (someone was in
    // the ring: wound, lifted, stared at, unwound down spinning, the trumpet) or Empty (the trunk winds round the air);
    // Back - walking home. Every PC follows and grabs from the pawns it sees (the orangutans' hands do the same), so the
    // walk and the trunk are drawn everywhere; the caught one is carried (IMachineCarry, the jewel workshop's flight) and
    // staggered only where the characters are simulated (ObstacleClock.Authority). This object is the elephant's foot point
    // (its middle), turned to where it faces; the grey trunk and the ring are pictures (the ring in the frame).
    public sealed class HuntingElephant : RampartMover, IMenageriePicture
    {
        public enum Does { Idle, Track, Lock, Hold, Empty, Back }

        [SerializeField] int index;
        [SerializeField] Transform trunk, stretch, ring;
        [SerializeField] Renderer dust, danger;

        // the herd (to keep apart) and whom every elephant spares (a pawn caught or just set down: clock time it is spared to)
        static readonly List<HuntingElephant> herd = new List<HuntingElephant>();
        static readonly Dictionary<UnityEngine.Object, double> spared = new Dictionary<UnityEngine.Object, double>();
        static readonly List<Vector3> others = new List<Vector3>(8);

        Does does;
        double since, actionAt = double.NaN;
        ILaunchable target, caught;
        IMachineCarry carry;
        IStatusReceiver status;
        Vector3 ringAt, at, grabFeet, holdFeet, downFeet, face;
        // the reach (12-22): the coil's middle in the frame (at the neck's height), the step before's (the pictures draw it
        // between them as the body), its pace and where it is going; whom it follows, their neck as last seen and their
        // pace; where it closed; the caught one's body off the coil's hold as it closed (eased out over T.HeldAlignT)
        Vector3 reachAt, reachBefore, reachV, reachGoal, seenNeck, seenV, closedAt, heldOff;
        ILaunchable reachFor;
        bool seenSet;
        float yaw, speed, turnRate, hipsAbove = .25f, aim;
        double walked, turned, walkedBefore, turnedBefore;
        bool live, carrying, missed, grazing;
        T.ElephantRest resting;

        static readonly Vector3 Hang = new Vector3(0f, -1f, .22f), Raised = new Vector3(0f, .85f, .5f);
        const float HangLength = 3.1f, RaisedLength = 2.7f;

        public int Index => index;
        public Does Doing => does;
        public Vector3 RingAt => ringAt;
        public Vector3 At => at;                              // its middle in the frame (where the clock-time pose puts it)
        public float Yaw => yaw;
        public float Speed => speed;                          // m/s now
        public float TurnRate => turnRate;                    // deg/s now (+ to the right, seen from above)
        public float Aim => aim;                              // the heading to the one it follows (Track, Lock)
        public bool Alert => does == Does.Track || does == Does.Lock;   // after someone: head and trunk up (ElephantMotion)
        public bool Grazing => grazing;                       // at rest, grazing where it stands (ElephantMotion's graze clip)
        public T.ElephantRest Resting => resting;             // what it does at rest this beat (T.RestPlan)
        // the check's only (never set in a game): beats added to every elephant's rest plan, so a check sees a graze
        public static long CheckRestBeats;
        public double Since => since;                         // when what it does now began, on its clock
        public double ActionAt => actionAt;                   // when its last reach (Lock) began, on its clock
        public bool Missed => missed;                         // its last grab held nobody
        public Vector3 GrabFeet => grabFeet;
        public Vector3 ClosedAt => closedAt;                  // where the coil closed (frame): round the caught one's neck, or air
        // the coil's middle in the reach where the body is drawn (between the last two physics steps, `k` 0 .. 1)
        public Vector3 ReachPoint(float k) => Vector3.Lerp(reachBefore, reachAt, k);
        // the last catch: the caught one's neck from the coil's middle across (flat) and along (up) as it closed (m)
        public float CloseGap { get; private set; } = -1f;
        public float CloseGapUp { get; private set; }
        public float ReachMost { get; private set; }         // the fastest the coil's middle has moved in a reach (m/s)
        public ILaunchable Caught => caught;                  // whom it holds (Hold), null once let go
        public double Clock => ObstacleClock.Now + phase;     // its own clock (ElephantMotion samples its clips on it)
        public int Hunts { get; private set; }
        public int Locks { get; private set; }
        public int Catches { get; private set; }
        public int Misses { get; private set; }
        public int Carried { get; private set; }              // catches carried (the authority, a body that can be carried)
        public int SetDownCount { get; private set; }
        public int Staggered { get; private set; }
        public float Farthest { get; private set; }           // the farthest from its home it has stood (m)
        public float Nearest { get; private set; } = float.MaxValue;   // the nearest another elephant's middle has been (m)
        public float TurnMost { get; private set; }           // the fastest it has turned (deg/s)
        public float WalkMost { get; private set; }

        public void Configure(int e, Transform trunkPivot, Transform trunkStretch, Transform ringPicture, Renderer dustDisc, Renderer dangerDisc)
        {
            index = e;
            trunk = trunkPivot;
            stretch = trunkStretch;
            ring = ringPicture;
            dust = dustDisc;
            danger = dangerDisc;
        }

        Vector3 Home => T.ElephantSpot(index);

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static bool Gone(object one) => one == null || one is UnityEngine.Object o && o == null;

        // The walked metres and the turned degrees (+ right) where the drawn pose is: between the last two physics steps as the
        // body is interpolated (`k` 0 .. 1 from the last step to this one).
        public float WalkedAt(float k) => (float)T.Mod(walkedBefore + (walked - walkedBefore) * k, 1e4);
        public float TurnedAt(float k) => (float)T.Mod(turnedBefore + (turned - turnedBefore) * k, 36000.0);

        void OnEnable() { if (!herd.Contains(this)) herd.Add(this); }
        void OnDisable() => herd.Remove(this);

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            if (!live) { at = Home; yaw = T.RestYaw(index); }
            offset = at - Home;
            turn = Quaternion.Euler(0f, yaw, 0f);
        }

        protected override void FixedUpdate()
        {
            double now = ObstacleClock.Now + phase;
            if (!live)
            {
                live = true;
                at = Home;
                yaw = T.RestYaw(index);
                since = now;
            }
            walkedBefore = walked;
            turnedBefore = turned;
            Hunt(now, Time.fixedDeltaTime);
            if (carrying) CarryOn(now, Time.fixedDeltaTime);
            Farthest = Mathf.Max(Farthest, Flat(at - Home).magnitude);
            foreach (var o in herd)
                if (o != this && o.transform.parent == transform.parent && o.live) Nearest = Mathf.Min(Nearest, Flat(o.at - at).magnitude);
            base.FixedUpdate();
        }

        bool Huntable(ILaunchable one, double now, out Vector3 feet)
        {
            feet = default;
            if (Gone(one)) return false;
            if (one is UnityEngine.Object o && spared.TryGetValue(o, out double until) && now < until) return false;
            feet = transform.parent.InverseTransformPoint(one.LaunchFrom);
            return T.OnBoard(feet, 0f) && feet.y > -.5f && feet.y < T.HuntHigh;
        }

        // The nearest one on the board within SightR of it, not spared.
        ILaunchable NearestOne(double now, out float distance)
        {
            var parent = transform.parent;
            Vector3 centre = parent.TransformPoint(at + Vector3.up * (T.HuntHigh * .5f)), half = new Vector3(T.SightR, T.HuntHigh * .5f + .5f, T.SightR);
            ILaunchable best = null;
            distance = T.SightR;
            foreach (var one in MenagerieReach.Launchables(centre, half, parent.rotation))
            {
                if (!Huntable(one, now, out Vector3 p)) continue;
                float d = Flat(p - at).magnitude;
                if (d > distance) continue;
                best = one;
                distance = d;
            }
            return best;
        }

        // Whether its middle may stand at p: its leash, the fences, the gates (T), and ApartR from the other elephants.
        bool MayStand(Vector3 p)
        {
            if (!T.ElephantMayStand(index, p)) return false;
            foreach (var o in herd)
                if (o != this && o.live && o.transform.parent == transform.parent && Flat(o.at - p).magnitude < T.ApartR) return false;
            return true;
        }

        // How far it can walk straight on (0.1 m probes up to 3 m).
        float Room()
        {
            Vector3 f = T.Ahead(yaw);
            float d = 0f;
            while (d < 3f)
            {
                if (!MayStand(at + f * (d + .1f))) return d;
                d += .1f;
            }
            return d;
        }

        // Turn toward `toward` by its steps and walk on at up to `want` m/s, stopping before it would step where it may not
        // stand. Its turn speeds up and slows down by at most T.TurnAcc (it slows in time to stop on the heading), up to
        // T.TurnCap at its pace and `most` (12-22, "자연스럽게": no snap round as it sees someone or lets go).
        void Steer(float toward, float want, float dt, float most = float.MaxValue)
        {
            // setting off it first slows its turn to what its feet hold at the next pace (TurnCap falls from TurnStand
            // standing to a slow walk's few deg/s), and goes no faster while it turns more than that: setting off from a
            // turn on the spot it walked 0.3 m/s still turning 34 deg/s (its turn slowing by TurnAcc), its feet dragged
            // (12-22 Play)
            float next = want > speed ? Mathf.Min(want, speed + T.WalkAcc * dt) : speed;
            float cap = Mathf.Min(Mathf.Min(T.TurnCap(speed), T.TurnCap(next)), most), off = Mathf.DeltaAngle(yaw, toward);
            float wantRate = Mathf.Sign(off) * Mathf.Min(cap, 2f * Mathf.Abs(off), Mathf.Sqrt(2f * T.TurnAcc * Mathf.Abs(off)));
            turnRate = Mathf.MoveTowards(turnRate, wantRate, T.TurnAcc * dt);
            float step = turnRate * dt;
            yaw = Mathf.Repeat(yaw + step + 180f, 360f) - 180f;
            turned += step;
            TurnMost = Mathf.Max(TurnMost, Mathf.Abs(turnRate));
            if (Room() < speed * speed / (2f * T.WalkAcc) + .15f) want = 0f;
            if (want > speed && Mathf.Abs(turnRate) > T.TurnCap(next) + .5f) want = speed;
            speed = want > speed ? Mathf.Min(want, speed + T.WalkAcc * dt) : Mathf.Max(want, speed - T.WalkAcc * dt);
            at += T.Ahead(yaw) * (speed * dt);
            walked += speed * dt;
            WalkMost = Mathf.Max(WalkMost, speed);
        }

        // Walking pace toward a bearing `off` degrees off its face: full under PaceFull, none over PaceNone (it turns where it
        // stands).
        static float Pace(float off) => T.WalkV * Mathf.Clamp01((T.PaceNone - Mathf.Abs(off)) / (T.PaceNone - T.PaceFull));

        // At rest (12-22, the user: "계속 자연스럽게 움직이다가"): what this beat's plan has it do (T.RestPlan, a hash of its
        // number and the beat): walk to its spot at StrollV (its home, or a stroll's end), then turn to the plan's heading and
        // stand there or graze; slowly (IdleTurn).
        long strollBeat = long.MinValue;
        Vector3 strollSpot;

        void Rest(double now, float dt)
        {
            long beat = (long)Math.Floor(now / T.IdleBeat) + CheckRestBeats;
            resting = T.RestPlan(index, beat, out Vector3 spot, out float heading);
            if (resting == T.ElephantRest.Stroll)
            {
                // as the beat begins: off ahead (within StrollAhead of its face) as far as the plan's spot is from home,
                // its end within StrollR of home; the plan's own spot if that one may not be stood on
                if (strollBeat != beat)
                {
                    strollBeat = beat;
                    float turn = (float)(MenagerieHash.Hash01(index, beat, 15) * 2.0 - 1.0) * T.StrollAhead;
                    Vector3 to = at + T.Ahead(yaw + turn) * Flat(spot - Home).magnitude, fromHome = Flat(to - Home);
                    if (fromHome.magnitude > T.StrollR) to = Home + fromHome.normalized * T.StrollR;
                    strollSpot = T.ElephantMayStand(index, to) ? to : spot;
                }
                spot = strollSpot;
                heading = T.YawOf(Flat(spot - Home));
            }
            // where it is, facing as it faces (within IdleLook of its rest heading), unless strolling, looking round or too
            // far from home (T.RestNear)
            if (resting != T.ElephantRest.Stroll && Flat(Home - at).magnitude < T.RestNear) spot = at;
            if (resting == T.ElephantRest.Stand || resting == T.ElephantRest.Graze)
                heading = T.RestYaw(index) + Mathf.Clamp(Mathf.DeltaAngle(T.RestYaw(index), yaw), -T.IdleLook, T.IdleLook);
            else if (resting == T.ElephantRest.Stroll && Flat(spot - at).magnitude < .3f) heading = yaw;
            Vector3 d = Flat(spot - at);
            float toward = T.YawOf(d), off = Mathf.DeltaAngle(yaw, toward);
            bool there = d.magnitude < .3f || Mathf.Abs(off) < 10f && Room() < .4f;
            if (!there)
            {
                grazing = false;
                Steer(toward, Mathf.Min(T.StrollV, Pace(off)) * Mathf.Clamp01(d.magnitude / .8f), dt, T.IdleTurn);
                return;
            }
            Steer(heading, 0f, dt, T.IdleTurn);
            grazing = resting == T.ElephantRest.Graze && Mathf.Abs(speed) < .02f && Mathf.Abs(turnRate) < 3f;
        }

        void Hunt(double now, float dt)
        {
            float u = (float)(now - since);
            if (does != Does.Idle) grazing = false;
            switch (does)
            {
                case Does.Idle:
                case Does.Back:
                {
                    var one = NearestOne(now, out _);
                    if (one != null)
                    {
                        target = one;
                        does = Does.Track;
                        since = now;
                        Hunts++;
                        Hunt(now, dt);
                        return;
                    }
                    if (does == Does.Back)
                    {
                        // back home at an amble (BackV), turned slowly (IdleTurn x 1.4), at rest again near it (BackNear)
                        Vector3 d = Flat(Home - at);
                        if (d.magnitude < T.BackNear) { does = Does.Idle; since = now; }
                        else
                        {
                            float toward = T.YawOf(d);
                            Steer(toward, Mathf.Min(T.BackV, Pace(Mathf.DeltaAngle(yaw, toward))), dt, T.IdleTurn * 1.4f);
                            return;
                        }
                    }
                    Rest(now, dt);
                    return;
                }
                case Does.Track:
                {
                    bool ok = Huntable(target, now, out Vector3 p) && Flat(p - at).magnitude <= T.LoseR;
                    var nearest = NearestOne(now, out float nd);
                    if (!ok)
                    {
                        if (nearest == null) { target = null; does = Does.Back; since = now; Steer(yaw, 0f, dt); return; }
                        target = nearest;
                        Huntable(target, now, out p);
                    }
                    else if (nearest != null && nearest != target && nd < Flat(p - at).magnitude - T.Retarget)
                    {
                        target = nearest;
                        Huntable(target, now, out p);
                    }
                    ringAt = Flat(p);
                    Vector3 to = Flat(p - at);
                    float dist = to.magnitude, toward = T.YawOf(to), off = Mathf.DeltaAngle(yaw, toward);
                    aim = toward;
                    if (dist >= T.ReachMin && dist <= T.ReachMax && Mathf.Abs(off) <= T.ReachCone && dist * Mathf.Sin(Mathf.Abs(off) * Mathf.Deg2Rad) <= T.ReachSide)
                    {
                        does = Does.Lock;
                        since = actionAt = now;
                        Locks++;
                        StartReach();
                        Steer(toward, 0f, dt);
                        return;
                    }
                    Steer(toward, dist > T.StopGap ? Pace(off) : 0f, dt);
                    return;
                }
                case Does.Lock:
                    FollowReach(now, u, dt);
                    Steer(T.YawOf(Flat(reachAt - at)), 0f, dt);
                    if (u < T.LockT) return;
                    Grab(now);
                    return;
                case Does.Hold:
                    Steer(yaw, 0f, dt);
                    if (u < T.HoldT) return;
                    does = Does.Back;
                    since = now;
                    return;
                default:   // Empty
                    Steer(yaw, 0f, dt);
                    if (u < T.EmptyT) return;
                    does = Does.Back;
                    since = now;
                    return;
            }
        }

        // The neck of one (in the frame) as this PC draws them (CrabGrip.Neck: a ragdoll's chest and head bodies, a puppet
        // posed from the host's snapshots; else up from the feet) - in the ring when within GrabR of its middle, flat.
        bool NeckInRing(ILaunchable one, double now, out Vector3 neck)
        {
            neck = default;
            if (!Huntable(one, now, out Vector3 feet) || feet.y > T.GrabHigh) return false;
            neck = transform.parent.InverseTransformPoint(CrabGrip.Neck(one, out _));
            return Flat(neck - ringAt).magnitude <= T.GrabR;
        }

        // The reach begins: the coil's middle at the neck of the one it locked on (the ring's middle at their neck's height).
        void StartReach()
        {
            reachFor = target;
            Vector3 neck = !Gone(target) ? transform.parent.InverseTransformPoint(CrabGrip.Neck(target, out _)) : ringAt + Vector3.up * T.CoilAbove;
            reachAt = reachBefore = reachGoal = InReach(neck);
            reachV = seenV = Vector3.zero;
            seenNeck = neck;
            seenSet = !Gone(target);
        }

        // A point brought into its reach: in the ring (GrabR from its middle - the ring says "the trunk reaches in here"),
        // ReachMin - ReachMax from its middle, at most ReachSide off its face, ReachLow - ReachHigh over the floor.
        Vector3 InReach(Vector3 p)
        {
            Vector3 f = T.Ahead(yaw), s = Vector3.Cross(Vector3.up, f), d = Flat(p);
            for (int pass = 0; pass < 2; pass++)
            {
                d = ringAt + Vector3.ClampMagnitude(Flat(d - ringAt), T.GrabR);
                Vector3 from = Flat(d - at);
                float r = from.magnitude;
                from = r > 1e-3f ? from * (Mathf.Clamp(r, T.ReachMin, T.ReachMax) / r) : f * T.ReachMin;
                float side = Vector3.Dot(from, s), ahead = Mathf.Max(Vector3.Dot(from, f), T.ReachMin * .5f);
                d = at + f * ahead + s * Mathf.Clamp(side, -T.ReachSide, T.ReachSide);
            }
            d = ringAt + Vector3.ClampMagnitude(Flat(d - ringAt), T.GrabR);
            return new Vector3(d.x, Mathf.Clamp(p.y, T.ReachLow, T.ReachHigh), d.z);
        }

        // The reach each step: the coil's middle after the one it locked on while their neck is in the ring (else the nearest
        // other in it; nobody: on to where it was going), aimed where they will be as it closes (their pace, smoothed, times
        // the time left; at most ReachLead), at up to ReachV, speeding up and slowing by at most ReachAcc (stopping on it).
        void FollowReach(double now, float u, float dt)
        {
            reachBefore = reachAt;
            if (dt <= 0f) return;
            Vector3 neck = default;
            bool seen = reachFor != null && NeckInRing(reachFor, now, out neck);
            if (!seen)
            {
                if (reachFor != null) seenSet = false;
                reachFor = null;
                var parent = transform.parent;
                Vector3 centre = parent.TransformPoint(ringAt + Vector3.up * (T.GrabHigh * .5f)), half = new Vector3(T.GrabR + .5f, T.GrabHigh * .5f + .5f, T.GrabR + .5f);
                float best = float.MaxValue;
                foreach (var one in MenagerieReach.Launchables(centre, half, parent.rotation))
                {
                    if (!NeckInRing(one, now, out Vector3 n)) continue;
                    float d = (n - reachAt).magnitude;
                    if (d >= best) continue;
                    best = d;
                    reachFor = one;
                    neck = n;
                }
                seen = reachFor != null;
            }
            if (seen)
            {
                seenV = seenSet ? Vector3.Lerp(seenV, (neck - seenNeck) / dt, .5f) : Vector3.zero;
                seenNeck = neck;
                seenSet = true;
                Vector3 lead = Vector3.ClampMagnitude(Flat(seenV) * Mathf.Max(0f, T.LockT - u), T.ReachLead);
                reachGoal = InReach(neck + lead);
            }
            Vector3 to = reachGoal - reachAt;
            float gap = to.magnitude;
            Vector3 want = gap > 1e-5f ? to * (Mathf.Min(T.ReachV, Mathf.Sqrt(2f * T.ReachAcc * gap)) / gap) : Vector3.zero;
            reachV = Vector3.MoveTowards(reachV, want, T.ReachAcc * dt);
            Vector3 next = reachAt + reachV * dt;
            if (gap <= 1e-5f || Vector3.Dot(reachGoal - next, to) <= 0f)
            {
                next = reachGoal;
                reachV = (next - reachAt) / dt;
            }
            reachAt = next;
            ReachMost = Mathf.Max(ReachMost, (reachAt - reachBefore).magnitude / dt);
        }

        // The coil closes round its middle (12-22, the user on the crab: "실제 기물에 안집혔는데 판정이 돼 ... 프레임별로 ...
        // 사실적으로"): caught is the one whose neck (as this PC draws them) is within GrabNeck of it across and GrabNeckUp
        // along (on the board, feet low, not spared) - the nearest; nobody: it closes on the air.
        void Grab(double now)
        {
            var parent = transform.parent;
            Vector3 centre = parent.TransformPoint(reachAt), half = new Vector3(T.GrabNeck + .6f, T.GrabNeckUp + 1f, T.GrabNeck + .6f);
            ILaunchable best = null;
            float bestD = float.MaxValue, bestUp = 0f;
            Vector3 bestFeet = default;
            foreach (var one in MenagerieReach.Launchables(centre, half, parent.rotation))
            {
                if (!Huntable(one, now, out Vector3 p) || p.y > T.GrabHigh) continue;
                Vector3 gap = parent.InverseTransformPoint(CrabGrip.Neck(one, out _)) - reachAt;
                float across = Flat(gap).magnitude;
                if (across > T.GrabNeck || Mathf.Abs(gap.y) > T.GrabNeckUp || across >= bestD) continue;
                best = one;
                bestD = across;
                bestUp = gap.y;
                bestFeet = p;
            }
            since = now;
            target = null;
            reachFor = null;
            reachBefore = closedAt = reachAt;
            reachV = Vector3.zero;
            heldOff = Vector3.zero;
            // the coil's middle (CoilAbove over these) stays where it closed
            grabFeet = reachAt - Vector3.up * T.CoilAbove;
            if (best == null)
            {
                missed = true;
                Misses++;
                does = Does.Empty;
                return;
            }
            missed = false;
            Catches++;
            CloseGap = bestD;
            CloseGapUp = bestUp;
            does = Does.Hold;
            caught = best;
            holdFeet = T.HoldFeet(at, grabFeet);
            others.Clear();
            foreach (var o in herd)
                if (o != this && o.transform.parent == parent) others.Add(o.at);
            downFeet = T.SetDown(holdFeet, others) + Vector3.up * bestFeet.y;
            face = Flat(at - grabFeet).sqrMagnitude > 1e-4f ? Flat(at - grabFeet).normalized : Vector3.forward;
            if (best is UnityEngine.Object key) spared[key] = now + T.CarryT + T.DizzyT + T.SpareT;
            if (!ObstacleClock.Authority) return;
            var c = best as Component;
            carry = c != null ? c.GetComponentInParent<IMachineCarry>() : null;
            status = c != null ? c.GetComponentInParent<IStatusReceiver>() : null;
            var driver = c != null ? c.GetComponentInParent<ICharacterDriver>() : null;
            hipsAbove = driver != null && driver.FollowTarget != null ? Mathf.Max(.05f, driver.FollowTarget.position.y - best.LaunchFrom.y) : .25f;
            // where its body is against where the coil holds it: eased onto the hold over HeldAlignT (no jump in a step)
            if (driver != null && driver.FollowTarget != null) heldOff = parent.InverseTransformPoint(driver.FollowTarget.position) - (grabFeet + Vector3.up * hipsAbove);
            carrying = true;
            if (carry == null)
            {
                // nothing to carry it with (no IMachineCarry): lifted by a throw, set down by another (the grey box's way)
                best.Launch(parent.TransformDirection(Vector3.up * Mathf.Sqrt(2f * -Physics.gravity.y * T.LiftH)));
            }
            else Carried++;
        }

        // The authority's catch each step: the hips held where the coil has them, turned with it; then let go and staggered.
        void CarryOn(double now, float dt)
        {
            float u = (float)(now - since);
            var parent = transform.parent;
            if (Gone(caught) || does != Does.Hold) { carrying = false; caught = null; return; }
            if (carry == null || carry is UnityEngine.Object co && co == null)
            {
                if (u >= T.LiftT + T.StareT)
                {
                    caught.Launch(LaunchPad.ArcVelocity(caught.LaunchFrom, parent.TransformPoint(downFeet), .4f, -Physics.gravity.y));
                    SetDownCount++;
                    carrying = false;
                    caught = null;
                }
                return;
            }
            if (u >= T.CarryT)
            {
                carry.Drop(Vector3.zero);
                SetDownCount++;
                if (status != null && !(status is UnityEngine.Object so && so == null) && status.Stagger(T.DizzyT)) Staggered++;
                carrying = false;
                caught = null;
                return;
            }
            Vector3 feet = T.HeldFeet(grabFeet, holdFeet, downFeet, u) + heldOff * (1f - T.Ease(u / T.HeldAlignT));
            Vector3 next = T.HeldFeet(grabFeet, holdFeet, downFeet, u + dt) + heldOff * (1f - T.Ease((u + dt) / T.HeldAlignT));
            Vector3 facing = Quaternion.Euler(0f, T.PawnSpin(u + dt), 0f) * face;
            if (!carry.Carry(parent.TransformPoint(next + Vector3.up * hipsAbove), parent.TransformDirection((next - feet) / dt), parent.TransformDirection(facing), 0f))
            {
                carrying = false;
                caught = null;
            }
        }

        // Where the coil's middle is at clock time t in the frame (the pictures): after the one in the ring in the reach (its
        // last step), round the caught one's neck while it holds them, where it closed when it holds nobody.
        public Vector3 CoilCentre(double t)
        {
            if (does == Does.Lock) return reachAt;
            float u = (float)(t - actionAt) - T.LockT;
            if (missed || u < 0f) return closedAt;
            return T.HeldFeet(grabFeet, holdFeet, downFeet, u) + Vector3.up * T.CoilAbove;
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            float u = (float)(time - since);
            bool tracking = does == Does.Track, locked = does == Does.Lock;
            if (ring != null)
            {
                bool shown = tracking || locked || (does == Does.Hold || does == Does.Empty) && u < .25f;
                if (ring.gameObject.activeSelf != shown) ring.gameObject.SetActive(shown);
                if (shown) ring.localPosition = ringAt + Vector3.up * .03f;
                if (dust != null) dust.enabled = tracking;
                if (danger != null) danger.enabled = !tracking;
            }
            if (trunk == null || stretch == null) return;
            // The grey trunk (seen only without the model): the trunk's root to a point in the frame, in the elephant's frame.
            Vector3 Toward(Vector3 framePoint, out float reachTo)
            {
                Vector3 d = transform.InverseTransformPoint(transform.parent.TransformPoint(framePoint)) - trunk.localPosition;
                reachTo = Mathf.Max(1f, d.magnitude);
                return d / reachTo;
            }
            Vector3 dir;
            float length;
            switch (does)
            {
                case Does.Track:
                {
                    float k = T.Ease(u / .6f);
                    dir = Vector3.Slerp(Hang.normalized, Raised.normalized, k);
                    length = Mathf.Lerp(HangLength, RaisedLength, k);
                    break;
                }
                case Does.Lock:
                {
                    float step = Time.fixedDeltaTime > 0f ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime) : 1f;
                    Vector3 down = Toward(ReachPoint(step), out float reach);
                    float k = T.Ease(u / T.LockT);
                    dir = Vector3.Slerp(Raised.normalized, down, k);
                    length = Mathf.Lerp(RaisedLength, reach, k);
                    break;
                }
                case Does.Hold:
                case Does.Empty:
                {
                    Vector3 to = Toward(CoilCentre(time), out float reach);
                    float k = T.Ease((u - (does == Does.Hold ? T.CarryT - T.SpinT : T.EmptyT - .5f)) / .4f);
                    dir = Vector3.Slerp(to, Hang.normalized, k);
                    length = Mathf.Lerp(reach, HangLength, k);
                    break;
                }
                default:
                    dir = (Hang + new Vector3(.18f * Mathf.Sin((float)T.Mod(time * 1.7 + index, Math.PI * 2.0)), 0f, 0f)).normalized;
                    length = HangLength;
                    break;
            }
            trunk.localRotation = Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > .99f ? Vector3.forward : Vector3.up);
            stretch.localScale = new Vector3(1f, 1f, length);
        }

        // Edit mode only (the validation's pictures): standing at `middle` facing `facing`, as if `ago` seconds into `what`,
        // its ring (or the one caught) at `ringPoint`.
        public void PretendForPicture(Does what, Vector3 middle, float facing, Vector3 ringPoint, float ago, double time)
        {
            if (Application.isPlaying) return;
            live = true;
            does = what;
            at = Flat(middle);
            yaw = facing;
            ringAt = Flat(ringPoint);
            reachAt = reachBefore = reachGoal = closedAt = ringAt + Vector3.up * T.CoilAbove;
            grabFeet = ringAt;
            heldOff = Vector3.zero;
            since = time - ago;
            actionAt = what == Does.Lock ? since : since - T.LockT;
            missed = what == Does.Empty;
            holdFeet = T.HoldFeet(at, grabFeet);
            downFeet = Flat(holdFeet);
        }
    }
    // ③ A kangaroo at the ha-ha: its pouch (child colliders, in front at its home) holds one rider. At the hop the rider is
    // thrown on the hop's own arc to the north-east tier, a step ahead of where the kangaroo lands and tips (grey box: a
    // throw, not a carried body - a ragdoll in a pouch flying 1.3 s was not trusted); a second diver bounces off a full
    // pouch. The pouch is gone (colliders off) from the hop until it is home again: a late diver flies into the ha-ha.
    public sealed class PouchKangaroo : RampartMover
    {
        [SerializeField] int index;
        [SerializeField] Collider[] pouch = new Collider[0];
        [SerializeField] Transform tail;

        readonly List<ILaunchable> seat = new List<ILaunchable>();
        readonly List<ILaunchable> inside = new List<ILaunchable>();
        readonly Dictionary<ILaunchable, double> bouncedAt = new Dictionary<ILaunchable, double>();
        float lastU = -1f;
        const double BounceAgain = 1.0;   // a bounced one still in the pouch is bounced again only after this

        public int Index => index;
        public double Clock => ObstacleClock.Now + phase;   // its own clock (KangarooMotion samples its clip on it)
        public int Carried { get; private set; }
        public int Bounced { get; private set; }
        public event Action<Vector3> Thrown;

        public void Configure(int i, Collider[] pouchParts, Transform tailPicture)
        {
            index = i;
            pouch = pouchParts;
            tail = tailPicture;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = T.Roo(index, time, out float yaw, out float lean) - T.RooHome(index);
            turn = Quaternion.Euler(lean, yaw, 0f);
        }

        // The pouch's inside: in front of the kangaroo at its home (its frame: +z the way it faces).
        Vector3 PouchCentre => transform.TransformPoint(new Vector3(0f, .55f, .95f));
        Vector3 PouchHalf => new Vector3(T.PouchW * .5f, .55f, T.PouchD * .5f);

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            double now = ObstacleClock.Now + phase;
            float u = T.RooPhase(index, now);
            bool there = u < T.RooCrouch + T.RooThump;
            foreach (var c in pouch) if (c != null && c.enabled != there) c.enabled = there;
            // Two thumps of the tail in RooThump: the tell.
            if (tail != null)
                tail.localRotation = Quaternion.Euler(u >= T.RooCrouch && there ? 25f * Mathf.Abs(Mathf.Sin(Mathf.PI * (u - T.RooCrouch) / (T.RooThump * .5f))) : 0f, 0f, 0f);
            if (!ObstacleClock.Authority) { lastU = u; return; }
            bool hop = lastU >= 0f && lastU < T.RooCrouch + T.RooThump && !there;
            lastU = u;
            if (there)
            {
                inside.Clear();
                foreach (var one in MenagerieReach.Launchables(PouchCentre, PouchHalf + Vector3.one * .1f, transform.rotation))
                {
                    Vector3 local = transform.InverseTransformPoint(one.LaunchFrom);
                    if (Mathf.Abs(local.x) > T.PouchW * .5f + .1f || local.z < .95f - T.PouchD * .5f - .1f || local.z > .95f + T.PouchD * .5f + .1f) continue;
                    if (local.y < -.2f || local.y > 1.3f) continue;
                    inside.Add(one);
                }
                seat.RemoveAll(s => !inside.Contains(s));
                if (bouncedAt.Count > 32) bouncedAt.Clear();
                foreach (var one in inside)
                    if (!seat.Contains(one) && !(bouncedAt.TryGetValue(one, out double at) && now - at < BounceAgain)) seat.Add(one);
                // One seat: whoever came in after the first is bounced back toward the east tier (once a second while
                // they stay in it).
                while (seat.Count > 1)
                {
                    var extra = seat[seat.Count - 1];
                    seat.RemoveAt(seat.Count - 1);
                    bouncedAt[extra] = now;
                    var hits = MenagerieReach.HitsOf(extra);
                    if (hits == null) continue;
                    hits.ApplyHit(transform.TransformDirection(new Vector3(0f, 1.5f, T.RooBouncePush)), T.RooBounceKnock, 0f, true);
                    Bounced++;
                }
                return;
            }
            if (!hop) return;
            if (seat.Count > 0)
            {
                var rider = seat[0];
                var parent = transform.parent;
                Vector3 from = rider.LaunchFrom, to = parent.TransformPoint(T.RooDrop(index));
                // over the top of the kangaroo's own hop, as high as its pouch rides (12-22: the hop is thrown, RooG)
                Vector3 top = T.RooLand(index);
                top.y = T.RooApex(index) + T.PouchLip;
                float apex = parent.TransformPoint(top).y;
                float clear = Mathf.Max(.5f, apex - Mathf.Max(from.y, to.y));
                rider.Launch(LaunchPad.ArcVelocity(from, to, clear, -Physics.gravity.y));
                Carried++;
                Thrown?.Invoke(from);
            }
            seat.Clear();
        }
    }

    // ④ A giraffe's neck: a beam from its withers (its back, a floor, runs from the north-east tier's edge to them) across
    // the rest of the pen to the beach, its head in the trough beside its end, eating, raised NeckUpDeg[i] while it chews.
    // This object is the withers' pivot, level, turned to face along the neck (GirNeckFrame: GirNeckYaw right of the back);
    // the neck's top (GirNeckLine: straight pieces on the lowered model's own neck, 12-22) runs from the withers to where
    // the head begins when down. The ears and the head are pictures under it.
    public sealed class GiraffeNeck : RampartMover, IMenageriePicture
    {
        [SerializeField] int index;
        [SerializeField] Transform ears;

        public int Index => index;
        public double Clock => ObstacleClock.Now + phase;    // its own clock (GiraffeMotion samples its clip on it)

        public void Configure(int i, Transform earPictures)
        {
            index = i;
            ears = earPictures;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = Vector3.zero;
            turn = Quaternion.Euler(-T.NeckAngle(index, time), 0f, 0f);
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            if (ears == null) return;
            float flick = T.EarsFlick(index, time) ? 35f * Mathf.Sin((float)T.Mod(time * 9.0 * Math.PI * 2.0, Math.PI * 2.0)) : 0f;
            ears.localRotation = Quaternion.Euler(0f, 0f, flick);
        }
    }

    // ⑤ A crab in the beach's file: walks sideways along the file (this object's +z, out from the cage's middle) with the
    // others, facing whoever comes from the giraffes (+x) with its claws. It grips only with a claw (12-22, the user: "게
    // 판정이 실제 기물에 안집혔는데 판정이 돼 실제로 집게 손으로 꼬집고 던져야지 판정이 너무 좋아"): whoever this PC sees who
    // will be where one of its claws can close (CrabGrip: 1.3 m out 25 deg to that claw's side, or 1.65 m out 50 deg, the
    // body turning up to 25 deg more) it strikes at, aimed where they will be as the jaws close 0.43 s on (the aim follows
    // until 0.13 s before). As they close, the one whose neck is within GripR of the grip point is caught. Thrown into the
    // pond until 12-22 night, then the user: "게가 집게로 던지는 게 아니라 집게로 플레이어를 잡고 위 아래로 흔드는 애니메이션을
    // 넣어". So: lifted before the shell (0.47 s), shaken up and down by the neck three to five times, their body and legs
    // swinging after, and set down on the sand before it (CrabGrip.Hold: about 2.5 s, the whole of it fixed as the jaws
    // close), hung from the claw all the while (IMachineCarry, on the PC that simulates them); it walks on with its file
    // as it shakes, stands still to set them down, backs away and catches up. Nobody there: the jaws snap on air (1.1 s).
    // One set down is left alone PinchAgain by every crab. CrabMotion draws the same acts on the same clock.
    public sealed class BeachCrab : RampartMover
    {
        public enum Act { Walk, Strike, Lift, Shake, Miss }

        // The caught one hangs a run's swing off: their body's turn about the claw, a damped swing (rad/s, damping), from at most
        // these (degrees, degrees a second). Out of the claw's reach (LostR from where they hang, m), they are not in it any more:
        // set back to a checkpoint, gone by a skill.
        const float SwingW = 11f, SwingZ = .38f, LeanMost = 35f, LeanRateMost = 500f, LostR = 1f;
        // A PC that only draws the characters: how long (s) the body it is shown may be this far (m) from the claw, or go up
        // with a claw it saw miss, before it believes the body.
        const float DoubtR = .45f, DoubtT = .3f, LateR = .12f, LateT = .06f;

        [SerializeField] int index;

        // whoever any crab holds (one claw each), and whoever one has set down: left alone by all of them until then
        static readonly HashSet<ILaunchable> heldByAny = new HashSet<ILaunchable>();
        static readonly Dictionary<ILaunchable, double> spared = new Dictionary<ILaunchable, double>();

        // the pawns in sight: their neck over their feet (12-22 3rd: a runner leans on), when (clock), their speed (smoothed)
        readonly Dictionary<ILaunchable, (Vector3 at, double when, Vector3 velocity)> seen = new Dictionary<ILaunchable, (Vector3, double, Vector3)>();
        readonly List<ILaunchable> stale = new List<ILaunchable>();
        readonly List<(Collider[] parts, double until)> freed = new List<(Collider[], double)>();
        Collider[] own, rocks;

        float aimYaw, aimAt, aimReach, reachAt, aimRaise, raiseAt;
        Vector3 lungeG;      // the strike's grip point as it closes before the body's turn (its frame, level): the step's way
        Vector3 lungeEnd;    // how far it had stepped as the strike ended (its frame): held, then taken back
        double readyAt;
        CrabGrip.Hold hold;  // the catch it lifts, shakes and sets down; kept until its own step is walked off
        CrabGrip.Hold maybe; // the catch a miss would have been, on a PC that only draws the characters (Late)
        bool rose;           // and there: whoever it holds has been seen to go up with its claw
        float doubt;

        // the caught one, on the PC that simulates them: what carries them, their hips' body, how far under the neck it is, and
        // as the jaws closed how far (degrees) they faced from the crab, leant (+ the head the way they face) and were
        // tipping, and where they were against where the claw has them (world)
        IMachineCarry carry;
        Transform heldBody;
        Rigidbody hips;
        Collider[] heldParts;
        float hang, faceOff, leanFrom, leanRate;
        Vector3 caughtOff;

        public int Index => index;
        // its time on the shared clock (what its file moves by; its clips are sampled at it)
        public double Clock => ObstacleClock.Now + phase;

        // What it does and since when (its clock), with which claw (0 left, 1 right) and how far (0 near, 1 far); the catch's
        // whole course; whom it struck at and whom it holds.
        public Act Does { get; private set; }
        public double DoesAt { get; private set; }
        public int Side { get; private set; }
        public int Reach { get; private set; }
        public CrabGrip.Hold Catch => hold;
        public ILaunchable Aimed { get; private set; }
        public ILaunchable Held { get; private set; }
        public int Strikes { get; private set; }
        public int Catches { get; private set; }
        public int Misses { get; private set; }
        public int Carried { get; private set; }   // physics steps someone hung from its claw
        public int SetDowns { get; private set; }  // let go on the sand
        public int Lost { get; private set; }      // gone from the claw before that
        // how far the caught one's neck was from the grip point as the jaws closed (square across its body; along it, + the
        // grip point above the neck's middle), and how high over their feet it held them (m)
        public float LastGripOff { get; private set; }
        public float LastGripAlong { get; private set; }
        public float LastGripAbove { get; private set; }

        public void Configure(int k) => index = k;

        // The clip its acts play now (null while it walks).
        public string Clip
        {
            get
            {
                switch (Does)
                {
                    case Act.Strike: return CrabGrip.StrikeClip(Side, Reach);
                    case Act.Lift: return CrabGrip.LiftClip(Side, Reach);
                    case Act.Shake: return hold.Clip;
                    case Act.Miss: return CrabGrip.MissClip(Side, Reach);
                    default: return null;
                }
            }
        }

        // Its clip's seconds for each of the clock's (a shake is quicker or slower than its clip).
        public float ClipRate => Does == Act.Shake ? hold.Rate : 1f;

        // The body's turn at clock t (degrees, + toward its left): toward the aim as it strikes, held as it lifts, round to
        // where it sets them down as it shakes, and back.
        public float YawAt(double t)
        {
            float u = (float)(t - DoesAt);
            switch (Does)
            {
                case Act.Strike: return aimYaw * T.Ease(u / CrabGrip.TurnIn);
                case Act.Lift:
                case Act.Shake: return hold.YawAt(t);
                case Act.Miss: return aimYaw * (1f - T.Ease((u - CrabGrip.MissBackFrom) / (CrabGrip.MissT - CrabGrip.MissBackFrom)));
                default: return 0f;
            }
        }

        // The body's step at clock t (its frame, m; 12-22 2nd, '뻗기'): out or back along the way its grip point closes, by as
        // much as puts the grip point right over whoever it aimed at (at most AimR) - in as it turns, held as it lifts, back
        // as it shakes (or after the miss).
        public Vector3 LungeAt(double t)
        {
            float u = (float)(t - DoesAt);
            switch (Does)
            {
                case Act.Strike:
                    Vector3 way = CrabGrip.Turned(lungeG, aimYaw);
                    way.y = 0f;
                    return way.sqrMagnitude > 1e-6f ? way.normalized * (aimReach * T.Ease(u / CrabGrip.TurnIn)) : Vector3.zero;
                case Act.Lift:
                case Act.Shake: return hold.LungeAt(t);
                case Act.Miss: return lungeEnd * (1f - T.Ease((u - CrabGrip.MissBackFrom) / (CrabGrip.MissT - CrabGrip.MissBackFrom)));
                default: return Vector3.zero;
            }
        }

        // Its own steps off its file at clock t (its frame, m: ahead, and along the file) to set someone down and back: its box
        // goes with them.
        public Vector3 StepAt(double t) => hold != null ? hold.StepAt(t) : Vector3.zero;

        // The striking arm's raise at clock t (degrees at its shoulder, + up; 12-22 3rd): toward the neck's height as it
        // strikes, held as it lifts, the shake's own then (or down again after the miss).
        public float RaiseAt(double t)
        {
            float u = (float)(t - DoesAt);
            switch (Does)
            {
                case Act.Strike: return aimRaise * T.Ease(u / CrabGrip.TurnIn);
                case Act.Lift:
                case Act.Shake: return hold.RaiseAt(t);
                case Act.Miss: return aimRaise * (1f - T.Ease((u - CrabGrip.MissBackFrom) / (CrabGrip.MissT - CrabGrip.MissBackFrom)));
                default: return 0f;
            }
        }

        // A claw point of its act at clock t, in its frame (metres from its middle on the beach; +x its claws' way, +z its left).
        public Vector3 ClawLocal(double t, CrabGrip.Part part)
        {
            if (Does == Act.Lift || Does == Act.Shake) return hold.Local(t, part);
            string clip = Clip;
            if (clip == null) return Vector3.zero;
            Vector3 p = CrabGrip.Raised(CrabGrip.Table(clip, t - DoesAt, part), Side, Reach, RaiseAt(t));
            return CrabGrip.Turned(CrabGrip.Swayed(index, t, p), YawAt(t)) + LungeAt(t);
        }

        // The striking arm's own turn at its shoulder at clock t, on top of its clip, and (returned) the body's that it is in
        // (both its frame, before YawAt).
        public Quaternion ArmAt(double t, out Quaternion arm)
        {
            arm = Quaternion.AngleAxis(RaiseAt(t), CrabGrip.RaiseAxis(Side, Reach));
            if (Does != Act.Lift && Does != Act.Shake) return CrabGrip.Swaying(index, t);
            arm = hold.ArmAt(t) * arm;
            return hold.BodyAt(t);
        }

        // The grip point in the world at clock t (its act's clip then).
        public Vector3 GripAt(double t) => World(t, ClawLocal(t, CrabGrip.Part.G));

        // Its place in its file at clock t, where it stands (its own steps counted), and a point of its frame there in the world.
        public Vector3 FileAt(double t) => StartPosition + StartRotation * new Vector3(0f, 0f, T.CrabShift(t));
        public Vector3 At(double t) => FileAt(t) + StartRotation * StepAt(t);
        Vector3 World(double t, Vector3 local) => At(t) + StartRotation * local;

        static bool Gone(ILaunchable one) => one == null || one is UnityEngine.Object o && o == null;

        void OnDisable()
        {
            Let(Clock);
            foreach (var f in freed) Pass(f.parts, own, false);
            freed.Clear();
            spared.Clear();
            hold = maybe = null;
            if (Does == Act.Lift || Does == Act.Shake) End(Clock);
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(0f, 0f, T.CrabShift(time)) + StepAt(time);
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            double now = Clock;
            float dt = Time.fixedDeltaTime;
            Look(now);
            for (int i = freed.Count - 1; i >= 0; i--)
                if (now >= freed[i].until) { Pass(freed[i].parts, own, false); freed.RemoveAt(i); }
            switch (Does)
            {
                case Act.Walk:
                    if (now >= readyAt) Choose(now);
                    return;
                case Act.Strike:
                    Aim(now, dt);
                    if (now - DoesAt >= CrabGrip.StrikeT) Judge(DoesAt + CrabGrip.StrikeT);
                    return;
                case Act.Lift:
                    if (now >= hold.ShakeAt) Begin(Act.Shake, hold.ShakeAt);
                    CarryOn(now, dt);
                    return;
                case Act.Shake:
                    if (Held != null)
                    {
                        if (now >= hold.LetAt) SetDown(now, dt);
                        else CarryOn(now, dt);
                    }
                    if (Does == Act.Shake && now >= hold.EndAt) End(hold.EndAt);
                    return;
                case Act.Miss:
                    if (maybe != null && Late(now, dt)) return;
                    if (now - DoesAt >= CrabGrip.MissT) End(DoesAt + CrabGrip.MissT);
                    return;
            }
        }

        void Begin(Act act, double at)
        {
            Does = act;
            DoesAt = at;
        }

        void End(double at)
        {
            Begin(Act.Walk, at);
            readyAt = at + CrabGrip.RestT;
            Aimed = null;
            maybe = null;
        }

        // The pawns in sight (before it, out past its reach by a run's lead): their neck (where the claw is to close, a
        // runner's leaning on ahead of its feet) and its speed.
        void Look(double now)
        {
            Vector3 centre = World(now, new Vector3(.8f, .7f, 0f)), half = new Vector3(2.6f, 1.5f, 3.2f);
            foreach (var one in MenagerieReach.Launchables(centre, half, StartRotation))
            {
                Vector3 neck = CrabGrip.Neck(one, out _), velocity = Vector3.zero;
                if (seen.TryGetValue(one, out var was) && now - was.when > 1e-4 && now - was.when < .5)
                    velocity = Vector3.Lerp(was.velocity, (neck - was.at) / (float)(now - was.when), .5f);
                seen[one] = (neck, now, velocity);
            }
            if (seen.Count < 24) return;
            stale.Clear();
            foreach (var kv in seen)
                if (now - kv.Value.when > 1.0 || Gone(kv.Key)) stale.Add(kv.Key);
            foreach (var one in stale) seen.Remove(one);
        }

        bool Free(ILaunchable one, double now) =>
            !Gone(one) && !heldByAny.Contains(one) && !(spared.TryGetValue(one, out double until) && now - phase < until);

        // Left alone by every crab until clock t.
        void Spare(ILaunchable one, double t)
        {
            if (spared.Count > 24)
            {
                stale.Clear();
                foreach (var kv in spared)
                    if (Gone(kv.Key) || kv.Value < Clock - phase) stale.Add(kv.Key);
                foreach (var gone in stale) spared.Remove(gone);
            }
            spared[one] = t - phase;
        }

        // Its neck as the jaws would close at clock `snap` (led by its speed over the ground, its height as it is now), in
        // its frame there.
        bool Ahead(ILaunchable one, double now, double snap, out Vector3 q)
        {
            q = default;
            if (!seen.TryGetValue(one, out var s) || now - s.when > .05) return false;
            Vector3 lead = s.velocity * (float)(snap - now);
            lead.y = 0f;
            lead = Vector3.ClampMagnitude(lead, CrabGrip.LeadMost);
            q = Quaternion.Inverse(StartRotation) * (s.at + lead - At(snap));
            return true;
        }

        // Where a strike's grip point closes at clock `snap` against `q` (their neck then, its frame): the arm's raise that
        // brings it to their neck's height (`under`: how far it still falls short, m, + under it) and with it how much
        // further out they are than the grip point (m, from its middle) and how far round (degrees, + toward its left) - the
        // body's sway at that moment counted, so the body's turn by `yaw` and its step out by `dr` put the grip point right
        // on their neck.
        void Fit(int side, int reach, double snap, Vector3 q, out float dr, out float yaw, out float raise, out float under, out Vector3 g)
        {
            Vector3 g0 = CrabGrip.Table(CrabGrip.StrikeClip(side, reach), CrabGrip.StrikeT, CrabGrip.Part.G);
            float sway = CrabGrip.Swayed(index, snap, g0).y - g0.y;
            raise = CrabGrip.RaiseTo(side, g0, q.y - sway);
            g = CrabGrip.Swayed(index, snap, CrabGrip.Raised(g0, side, reach, raise));
            under = q.y - g.y;
            g.y = 0f;
            dr = new Vector2(q.x, q.z).magnitude - g.magnitude;
            yaw = Mathf.DeltaAngle(Mathf.Atan2(g.z, g.x) * Mathf.Rad2Deg, Mathf.Atan2(q.z, q.x) * Mathf.Rad2Deg);
        }

        // Walking: the one a claw can best close on 0.43 s on - within AimR of where its grip point will be (the body steps
        // the rest), at the moment it needs the least step (a step later no less; or the last before they leave its reach),
        // the body turning at most TurnMost. 12-22 2nd: it struck as they came within 0.15 m and the grip point closed that
        // short of them, the fingers on their edge.
        void Choose(double now)
        {
            double snap = now + CrabGrip.StrikeT, next = snap + Time.fixedDeltaTime;
            ILaunchable best = null;
            float bestScore = float.MaxValue, bestYaw = 0f, bestDr = 0f, bestRaise = 0f;
            Vector3 bestG = Vector3.zero;
            int bestSide = 0, bestReach = 0;
            foreach (var one in seen.Keys)
            {
                if (!Free(one, now) || !Ahead(one, now, snap, out Vector3 q) || q.y < .2f || q.y > 1.2f) continue;
                Ahead(one, now, next, out Vector3 qNext);
                for (int side = 0; side < 2; side++)
                    for (int reach = 0; reach < 2; reach++)
                    {
                        Fit(side, reach, snap, q, out float dr, out float yaw, out float raise, out float under, out Vector3 g);
                        if (Mathf.Abs(dr) > CrabGrip.AimR || Mathf.Abs(yaw) > CrabGrip.TurnMost || Mathf.Abs(under) > CrabGrip.NeckHalf * .5f) continue;
                        Fit(side, reach, next, qNext, out float drNext, out float yawNext, out _, out _, out _);
                        bool last = Mathf.Abs(drNext) > CrabGrip.AimR || Mathf.Abs(yawNext) > CrabGrip.TurnMost;
                        if (Mathf.Abs(drNext) < Mathf.Abs(dr) && !last) continue;   // less step a moment on: wait for it
                        float score = Mathf.Abs(yaw) / CrabGrip.TurnMost + Mathf.Abs(dr) / CrabGrip.AimR;
                        if (score >= bestScore) continue;
                        best = one;
                        bestScore = score;
                        bestYaw = yaw;
                        bestDr = dr;
                        bestRaise = raise;
                        bestG = g;
                        bestSide = side;
                        bestReach = reach;
                    }
            }
            if (best == null) return;
            Side = bestSide;
            Reach = bestReach;
            aimYaw = aimAt = bestYaw;
            aimReach = reachAt = bestDr;
            aimRaise = raiseAt = bestRaise;
            lungeG = bestG;
            Aimed = best;
            Strikes++;
            Begin(Act.Strike, now);
        }

        // Striking: the body follows its aim until LockT, turning at most AimRate and stepping at most LungeRate.
        void Aim(double now, float dt)
        {
            if (now - DoesAt >= CrabGrip.LockT || Gone(Aimed)) return;
            double snap = DoesAt + CrabGrip.StrikeT;
            if (Ahead(Aimed, now, snap, out Vector3 q))
            {
                Fit(Side, Reach, snap, q, out float dr, out float yaw, out float raise, out _, out lungeG);
                aimAt = Mathf.Clamp(yaw, -CrabGrip.TurnMost, CrabGrip.TurnMost);
                reachAt = Mathf.Clamp(dr, -CrabGrip.AimR, CrabGrip.AimR);
                raiseAt = raise;
            }
            aimYaw = Mathf.MoveTowards(aimYaw, aimAt, CrabGrip.AimRate * dt);
            aimReach = Mathf.MoveTowards(aimReach, reachAt, CrabGrip.LungeRate * dt);
            aimRaise = Mathf.MoveTowards(aimRaise, raiseAt, CrabGrip.RaiseRate * dt);
        }

        // The jaws close (clock `at`): the nearest neck within GripR of the grip point (square across its body), the grip
        // point within NeckHalf of it along the body, is caught; else a miss.
        void Judge(double at)
        {
            double now = Clock;
            Vector3 g = World(at, ClawLocal(at, CrabGrip.Part.G));
            ILaunchable best = null;
            float bestOff = CrabGrip.GripR, bestAbove = 0f, bestAlong = 0f;
            Vector3 half = new Vector3(CrabGrip.GripR + .5f, 1f, CrabGrip.GripR + .5f);
            foreach (var one in MenagerieReach.Launchables(g, half, StartRotation))
            {
                if (!Free(one, now)) continue;
                Vector3 neck = CrabGrip.Neck(one, out Vector3 up), d = g - neck, feet = one.LaunchFrom;
                float along = Vector3.Dot(d, up), off = (d - up * along).magnitude;
                if (off > bestOff || Mathf.Abs(along) > CrabGrip.NeckHalf) continue;
                best = one;
                bestOff = off;
                bestAlong = along;
                bestAbove = g.y - feet.y;
            }
            lungeEnd = LungeAt(at);
            if (best == null)
            {
                Misses++;
                if (!ObstacleClock.Authority && !Gone(Aimed)) maybe = new CrabGrip.Hold(index, Side, Reach, at, aimYaw, lungeEnd, aimRaise, hold);
                Begin(Act.Miss, at);
                return;
            }
            LastGripOff = bestOff;
            LastGripAlong = bestAlong;
            LastGripAbove = bestAbove;
            Take(best, new CrabGrip.Hold(index, Side, Reach, at, aimYaw, lungeEnd, aimRaise, hold));
            if (ObstacleClock.Authority) Hang(now, Time.fixedDeltaTime);
        }

        // Someone in the claw: the whole course of it from here.
        void Take(ILaunchable one, CrabGrip.Hold course)
        {
            Catches++;
            Held = one;
            heldByAny.Add(one);
            hold = course;
            maybe = null;
            rose = false;
            doubt = 0f;
            Spare(one, course.LetAt + T.PinchAgain);
            Begin(Act.Lift, course.CaughtAt);
        }

        // The authority's: how they came into the claw, and hung from it from the next step on. Nothing it holds is stopped by
        // the crab itself or by the rock piles its file runs into.
        void Hang(double now, float dt)
        {
            var c = Held as Component;
            carry = c != null ? c.GetComponentInParent<IMachineCarry>() : null;
            if (carry == null)
            {
                Lose(now);   // nothing to hang them by
                return;
            }
            var driver = c.GetComponentInParent<ICharacterDriver>();
            heldBody = driver != null && !(driver is UnityEngine.Object d && d == null) ? driver.FollowTarget : null;
            hips = heldBody != null ? heldBody.GetComponent<Rigidbody>() : null;
            heldParts = (driver is Component whole && whole != null ? whole : c).GetComponentsInChildren<Collider>();
            Pass(heldParts, Own(), true);
            Pass(heldParts, Rocks(), true);
            Vector3 neck = CrabGrip.Neck(Held, out _), at = HipsAt(), up = neck - at;
            Vector3 speed = hips != null ? hips.linearVelocity : Vector3.zero, face = heldBody != null ? heldBody.forward : c.transform.forward;
            hang = Mathf.Clamp(up.magnitude, .05f, .6f);
            up /= Mathf.Max(1e-3f, up.magnitude);
            face.y = 0f;
            Vector3 toward = StartRotation * hold.Toward(now);
            face = face.sqrMagnitude > 1e-4f ? face.normalized : toward;
            faceOff = Vector3.SignedAngle(toward, face, Vector3.up);
            leanFrom = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(up, face), up.y) * Mathf.Rad2Deg, -LeanMost, LeanMost);
            // the neck stops in the claw and the rest runs on: the feet swing the way they were going
            Vector3 claw = (GripAt(now + dt) - GripAt(now)) / dt;
            leanRate = Mathf.Clamp(-Vector3.Dot(speed - claw, face) / hang * Mathf.Rad2Deg, -LeanRateMost, LeanRateMost);
            // from where this step leaves them onto the claw's course
            caughtOff = Vector3.zero;
            float k = 1f - T.Ease((float)((now + dt - hold.CaughtAt) / CrabGrip.AlignT));
            caughtOff = Vector3.ClampMagnitude((at + speed * dt - HangAt(now + dt)) / Mathf.Max(.2f, k), .4f);
            CarryOn(now, dt);
        }

        Vector3 HipsAt() => hips != null ? hips.position : heldBody != null ? heldBody.position : Held.LaunchFrom + Vector3.up * .25f;

        // How the caught one hangs at clock t: which way they face (level; toward the crab once lifted) and how far they lean
        // (degrees, + the head the way they face): the run's swing dying out, then the shake's own.
        void Hanging(double t, out Vector3 facing, out float lean)
        {
            float u = Mathf.Max(0f, (float)(t - hold.CaughtAt)), w = SwingW * Mathf.Sqrt(1f - SwingZ * SwingZ);
            facing = Quaternion.AngleAxis(faceOff * (1f - T.Ease(u / CrabGrip.LiftT)) + hold.TwistAt(t), Vector3.up) * (StartRotation * hold.Toward(t));
            lean = Mathf.Exp(-SwingZ * SwingW * u) * (leanFrom * Mathf.Cos(w * u) + (leanRate + SwingZ * SwingW * leanFrom) / w * Mathf.Sin(w * u))
                   + hold.LeanAt(t);
        }

        // Where their hips are at clock t (the authority's): under the neck, the neck in the grip point, brought onto it over
        // AlignT from where the jaws closed on it.
        public Vector3 HangAt(double t)
        {
            Hanging(t, out Vector3 facing, out float lean);
            float a = lean * Mathf.Deg2Rad;
            return GripAt(t) - (facing * Mathf.Sin(a) + Vector3.up * Mathf.Cos(a)) * hang
                   + caughtOff * (1f - T.Ease((float)((t - hold.CaughtAt) / CrabGrip.AlignT)));
        }

        // Each step the caught one hangs. What is asked for here moves them in the next physics step: from where this one
        // leaves them (HangAt a step on) to where they belong at its end. Their body is turned onto what it is asked over
        // about three steps, so the turn is asked for that much sooner.
        void CarryOn(double now, float dt)
        {
            if (Held == null) return;
            if (Gone(Held)) { Lose(now); return; }
            if (!ObstacleClock.Authority)
            {
                rose |= Rises(Held, hold, now);
                doubt = (CrabGrip.Neck(Held, out _) - GripAt(now)).sqrMagnitude > DoubtR * DoubtR ? doubt + dt : 0f;
                if (!rose && now - hold.CaughtAt >= CrabGrip.MissBackFrom) Never(now);
                else if (doubt > DoubtT) Lose(now);
                return;
            }
            if (carry == null || carry is UnityEngine.Object co && co == null) { Lose(now); return; }
            Vector3 a = HangAt(now + dt), b = HangAt(now + 2.0 * dt);
            if (now > hold.CaughtAt + CrabGrip.AlignT && (HipsAt() - HangAt(now)).sqrMagnitude > LostR * LostR) { Lose(now); return; }
            Hanging(now + 4.0 * dt, out Vector3 facing, out float lean);
            if (carry.Carry(a, (b - a) / Mathf.Max(1e-4f, dt), facing, lean)) Carried++;
            else Lose(now);
        }

        // The jaws open: they stand on the sand before it.
        void SetDown(double now, float dt)
        {
            if (ObstacleClock.Authority && !Gone(Held) && carry != null && !(carry is UnityEngine.Object co && co == null))
                carry.Drop((HangAt(now + dt) - HangAt(now)) / Mathf.Max(1e-4f, dt));
            SetDowns++;
            Let(now);
        }

        // Gone from the claw before that: it goes back on guard as after a miss, from how it stands.
        void Lose(double now)
        {
            Lost++;
            if (!Gone(Held)) Spare(Held, now - doubt + T.PinchAgain);   // (since when, on a PC that only draws them)
            Let(now);
            hold.Cut(now);
            float yaw = YawAt(now), raise = RaiseAt(now);
            lungeEnd = LungeAt(now);
            aimYaw = yaw;
            aimRaise = raise;
            Begin(Act.Miss, now);
        }

        // On a PC that only draws the characters: whether `one` is shown to go up in the claw as `course` has it (too high up
        // by then to be near the neck of anyone still standing).
        bool Rises(ILaunchable one, CrabGrip.Hold course, double now)
        {
            Vector3 g = course.Local(now, CrabGrip.Part.G);
            return now - course.CaughtAt > .2 && g.y > course.Local(course.CaughtAt, CrabGrip.Part.G).y + LateR + CrabGrip.NeckHalf
                   && (CrabGrip.Neck(one, out _) - FileAt(now) - StartRotation * (course.StepAt(now) + g)).sqrMagnitude < LateR * LateR;
        }

        // There too: whoever it had stays down as its claw goes up, so the PC that simulates them saw a miss. It goes on as
        // that one, on guard again when the others see it and as free as there to strike at them once more (or takes them up
        // again, had this PC only been slow to show it).
        void Never(double now)
        {
            Catches--;
            Misses++;
            Aimed = Held;
            if (!Gone(Held)) spared.Remove(Held);
            Let(now);
            maybe = hold;
            hold = hold.Before;
            Begin(Act.Miss, maybe.CaughtAt);
        }

        // On a PC that only draws the characters: it saw a miss, but the body it is shown goes up as this claw's lift would
        // take it - the PC that simulates them had it caught.
        bool Late(double now, float dt)
        {
            float u = (float)(now - maybe.CaughtAt);
            if (ObstacleClock.Authority || Gone(Aimed) || u > CrabGrip.LiftT + CrabGrip.AlignT)
            {
                maybe = null;
                return false;
            }
            doubt = Rises(Aimed, maybe, now) ? doubt + dt : 0f;
            if (doubt < LateT) return false;
            Misses--;
            Take(Aimed, maybe);
            rose = true;
            return true;
        }

        void Let(double now)
        {
            if (heldParts != null)
            {
                Pass(heldParts, rocks, false);
                freed.Add((heldParts, now + CrabGrip.FreeT));
            }
            if (Held != null) heldByAny.Remove(Held);
            Held = null;
            carry = null;
            heldBody = null;
            hips = null;
            heldParts = null;
            doubt = 0f;
        }

        Collider[] Own() => own ??= GetComponentsInChildren<Collider>(true);

        // the rock piles at the ends of its file: what stands over the sand there, not climbable and not moving
        Collider[] Rocks()
        {
            if (rocks != null) return rocks;
            var found = new List<Collider>();
            foreach (var c in Physics.OverlapBox(FileAt(Clock) + Vector3.up, new Vector3(3f, 2f, 9f), StartRotation, ~0, QueryTriggerInteraction.Ignore))
                if (c.attachedRigidbody == null && c.bounds.max.y > StartPosition.y + 1f && c.GetComponentInParent<NoClimbSurface>() != null) found.Add(c);
            return rocks = found.ToArray();
        }

        static void Pass(Collider[] parts, Collider[] others, bool through)
        {
            if (parts == null || others == null) return;
            foreach (var a in parts)
                if (a != null)
                    foreach (var b in others)
                        if (b != null && a != b) Physics.IgnoreCollision(a, b, through);
        }
    }

    // ⑤ A crocodile in the pond beside the bridge (never on it): on the shared clock it swims its loop (T.Croc). When
    // someone is on the deck within SnapR it leaves the loop: it swims to the deck's edge level with them and turns to
    // them (Track, its ring rippling under them on the deck), rears with the ring red (Lock), lunges its front half onto
    // the planks and bites the ring (Bite: whoever is in it is thrown a little out into the water on its side - the pond
    // ends their run), falls back into the water with them and rolls - or, the ring empty, shuts its jaws on nothing and
    // pushes back into the water (Recover) - and swims back onto its loop (Return). Every PC hunts from the pawns it sees;
    // the PC that simulates the characters throws them. No collider: nothing of it is ever in the way on the deck.
    // 12-22, the user's video review ("타겟을 표작한 뒤 그에따른 움직임 떄문에 부자연스러워 ... 끝난 후도 자연스럽게"): one
    // body all the way (RoyalMenagerieTimes CrocShoulder .. CrocPathPose). Off its loop it swims: its shoulders go only the
    // way it faces, its speed and its turn change gradually - no sideways slide, no jump. Track ends where the hunt test's
    // Lock begins, stopped and turned to the deck; Lock, Bite and Recover are the test's own root path, the model's clip
    // played on it (CrocodileMotion); Return ends on its loop where the clock is by then.
    public sealed class BridgeCrocodile : RampartMover, IMenageriePicture
    {
        public enum Does { Idle, Track, Lock, Bite, Recover, Return }

        [SerializeField] int index;
        [SerializeField] Vector3 reference;
        [SerializeField] Transform head, jaw, ring;
        [SerializeField] Renderer ripple, danger;

        static readonly List<BridgeCrocodile> hunters = new List<BridgeCrocodile>();
        readonly List<ILaunchable> near = new List<ILaunchable>();
        Does does;
        double since, lockAt, joinAt, lastNow = double.NaN, mergedAt = double.NegativeInfinity;
        ILaunchable target;
        // its root (the section's frame, y its height), its yaw, how fast its shoulders swim ahead and it turns
        Vector3 ringAt, ringFrom, at, vel, lockGap, lockGapV, mergeGap, mergeGapV;
        float yawNow, speed, turnRate, lockYaw, lockYawV, mergeYaw, mergeYawV, mergeFor = T.CrocMergeT, frameAlong, pathDir = 1f, left;
        bool live, right, caught, judged;
        // 12-22, third pass (the jaws shut on the body): how deep its bite is (T.CrocDeep: 0 the shallow clip, 1 the deep
        // one; set while it tracks, fixed as it rears); the one it caught, hung from its jaws' grip point into the water
        // (IMachineCarry, the PC that simulates them) - their hips `hang` under it and caughtOff off it as the jaws shut
        // (brought under it over T.CrocAlignT), at caughtAt
        float deep, hang;
        ILaunchable held;
        IMachineCarry carry;
        Transform heldHips;
        Vector3 caughtOff;
        double caughtAt;
        // Its planned swim, Track's or Return's (12-22, second pass): its shoulders' line, PlanStep apart, which points
        // are on a turn, its length, the time it should take, the ring (metres along) and the yaw at its end; how far
        // along it is
        const int PlanMax = 320;
        const float PlanStep = .05f;
        readonly Vector3[] plan = new Vector3[PlanMax];
        readonly bool[] planArc = new bool[PlanMax];
        static readonly int[] turnTry = new int[4], turnBest = new int[4];
        static readonly float[] lenTry = new float[4], lenBest = new float[4];
        int planN, planAt;
        float planLen, planEst, planAlong, planYaw;
        double triedAt = double.NegativeInfinity;
        // Track's meeting (12-22, third pass): when they get to its spot (on its clock), the way they come along the
        // bridge (+1 / -1, 0 standing), when it got to its Lock waiting for them; its ring shown (they are on the deck)
        double due, arrivedAt = double.NaN;
        float aimDir;
        // 12-22, 5th pass: letting go of its loop for a hunt (still Idle; T.CrocHandSlip): its shoulders' sideways speed left
        bool leaving;
        float slip;
        bool ringOn;
        // Who the crocodiles watch (T.CrocWatched), worked out once a physics step for the section: where they are, how
        // far along the bridge and how fast along it (eased over T.CrocPaceT); the last along, pace and time of each
        struct Watched
        {
            public ILaunchable one;
            public Vector3 p;
            public float along, pace;
        }
        static readonly List<Watched> watched = new List<Watched>();
        static readonly Dictionary<ILaunchable, Vector3> paces = new Dictionary<ILaunchable, Vector3>();
        static readonly HashSet<ILaunchable> seenNow = new HashSet<ILaunchable>();
        static readonly List<ILaunchable> stale = new List<ILaunchable>();
        static readonly Collider[] watchHits = new Collider[512];
        static bool[] looked = new bool[16];
        static Transform watchedFor;
        static float watchedAt = -1f;

        public int Index => index;
        public Does Doing => does;
        public Vector3 RingAt => ringAt;
        public bool OnItsLoop => !live || does == Does.Idle && !leaving;
        // read by CrocodileMotion: its clock, when its present stage began (on that clock)
        public double Clock => ObstacleClock.Now + phase;
        public double Since => since;
        public int Snaps { get; private set; }       // hunts begun
        public int Thrown { get; private set; }      // pawns thrown (the PC that simulates them)
        public int Misses { get; private set; }      // bites on an empty ring
        public int GaveUp { get; private set; }      // tracks given up
        public float Speed => speed;                 // how fast its shoulders swim ahead (m/s)
        public float TurnRate => turnRate;           // how fast it turns (degrees a second, + to its right)
        public bool Judged => judged;                // this hunt's bite has been; Caught: it found someone in the ring
        public bool Caught => caught;
        public bool HuntRight => right;              // the deck on its right while it hunts (AN_Crocodile_Hunt_R)
        public float Deep => deep;                   // how deep its bite is (0 the shallow clip, 1 the deep one: never between)
        public ILaunchable Held => held;             // the one in its jaws (the authority's carry), null none
        public ILaunchable Target => target;         // the one it hunts (Track to its bite), null none
        public int Carried { get; private set; }     // physics steps it carried someone
        public int LetGo { get; private set; }       // caught ones let go in the water
        // the last catch, for a check: how far the caught one's body was off the grip point across (m) and their feet
        // under it as the jaws shut; where they were let go (the section's frame)
        public float LastGripOff { get; private set; } = -1f;
        public float LastGripUnder { get; private set; }
        public Vector3 LastLetGo { get; private set; }
        // its last rearing, for a check: how far past its spot they would be as its jaws shut, at the pace it saw, and how
        // long it had waited there
        float rearCome, rearShift, rearPace, rearWaited, choseLate, chosePace;
        public string RearNote => rearCome.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " m past its spot expected (the spot moved on " + rearShift.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " m) at " + rearPace.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                                  + " m/s, having waited " + rearWaited.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s (chosen at " + chosePace.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                                  + " m/s, " + choseLate.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s late)";
        // its jaws' grip point at clock t on the path (the section's frame)
        public Vector3 GripAt(double t) => T.CrocGripAt(deep, PathTime(t), frameAlong, pathDir, Side);
        // a point q of the hunt test's frame where the model has it at clock t on the path (the section's frame; a check's)
        public Vector3 TestPoint(double t, Vector3 q) => T.CrocTestPoint(deep, PathTime(t), q, frameAlong, pathDir, Side);
        public double MergedAt => mergedAt;          // when it last joined its loop; the gap fades over MergeFor
        public float MergeFor => mergeFor;
        public float Planned => planEst;             // how long its last planned Track swim should take (s)
        public float Left => left;                   // how much of its planned swim (Track or Return) is left (m)
        bool OnPath => does == Does.Lock || does == Does.Bite || does == Does.Recover;
        // the hunt test's time at clock t while it is on the test's path (T.CrocLockH as Lock begins), -1 off it
        public float PathTime(double t) => live && OnPath ? Mathf.Max(T.CrocLockH, (float)(T.CrocLockH + (t - lockAt))) : -1f;

        public void Configure(int k, Vector3 referencePoint, Transform headPivot, Transform upperJaw, Transform ringPicture, Renderer rippleDisc, Renderer dangerDisc)
        {
            index = k;
            reference = referencePoint;
            head = headPivot;
            jaw = upperJaw;
            ring = ringPicture;
            ripple = rippleDisc;
            danger = dangerDisc;
        }

        void OnEnable()
        {
            if (!hunters.Contains(this)) hunters.Add(this);
        }

        void OnDisable()
        {
            hunters.Remove(this);
            Let();
        }

        float Side => T.CrocSide(index);

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static Vector3 Forward(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        static bool Gone(ILaunchable one) => one == null || one is UnityEngine.Object o && o == null;

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            if (!live)
            {
                offset = T.Croc(index, time, out float yaw) - reference;
                turn = Quaternion.Euler(0f, yaw, 0f);
                return;
            }
            offset = at - reference;
            turn = Quaternion.Euler(0f, yawNow, 0f);
        }

        // The ring for someone at p (the section's frame) within its reach (`slack` m past it still counts: the ring
        // stops at the reach's end).
        bool RingFor(Vector3 p, float slack, out Vector3 r)
        {
            T.CrocReach(index, out float lo, out float hi);
            r = T.CrocRing(p, Side);
            var b = T.BridgeLocal(r);
            if (b.x < lo - slack || b.x > hi + slack) return false;
            r = T.BridgeAt(Mathf.Clamp(b.x, lo, hi), b.y);
            return true;
        }

        // (12-22, third pass: the ring shows where its jaws will shut) from the Track on, the ring on its spot along the
        // deck, as far in as its bite goes (4th pass: the shallow bite's line or the deep one's, whichever the one it
        // hunts is nearer - `fresh` as a hunt begins, else kept within T.CrocDeepHold past halfway): the Lock's ring the
        // same (Rear puts it on the test's grip point, under 3 cm off).
        void RingOnSpot(Vector3 p, bool fresh)
        {
            RingFor(p, 99f, out ringAt);
            deep = fresh ? T.CrocDeep(ringAt, Side) : T.CrocDeep(ringAt, Side, deep);
            ringAt = T.BridgeAt(planAlong, T.CrocRingY(deep, Side));
        }

        // Someone another crocodile hunts (Track to its bite).
        bool Hunted(ILaunchable one)
        {
            foreach (var c in hunters)
                if (c != this && c.transform.parent == transform.parent && c.live && (c.does == Does.Track || c.does == Does.Lock || c.does == Does.Bite) && ReferenceEquals(c.target, one)) return true;
            return false;
        }

        // A spot `along` the bridge within CrocApart of another's (hunting or on its way back) on this side.
        bool Crowded(float along)
        {
            foreach (var c in hunters)
                if (c != this && c.transform.parent == transform.parent && c.live && c.does != Does.Idle && c.does != Does.Return && T.CrocSide(c.index) == Side && Mathf.Abs(c.frameAlong - along) < T.CrocApart) return true;
            return false;
        }

        // Everyone watched by the section's crocodiles this physics step (one box over the bridge and CrocWatch past its
        // ends; their pace from their last step there).
        static void Watch(Transform parent)
        {
            float now = Time.fixedTime;
            if (watchedFor == parent && watchedAt == now) return;
            watchedFor = parent;
            watchedAt = now;
            watched.Clear();
            seenNow.Clear();
            Vector3 mid = (T.BridgeA + T.BridgeB) * .5f + T.BridgeN * (T.BridgeSag * .5f) + Vector3.up;
            var half = new Vector3(T.BridgeW * .5f + T.BridgeSag * .5f + .7f, 1.6f, (T.BridgeA - T.BridgeB).magnitude * .5f + T.CrocWatch);
            int n = Physics.OverlapBoxNonAlloc(parent.TransformPoint(mid), half, watchHits, parent.rotation * Quaternion.LookRotation(T.BridgeU), ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var one = watchHits[i].GetComponentInParent<ILaunchable>();
                if (one == null || !seenNow.Add(one)) continue;
                Vector3 p = parent.InverseTransformPoint(one.LaunchFrom);
                float along = T.BridgeLocal(p).x, pace = 0f;
                if (paces.TryGetValue(one, out var was) && now - was.z > 1e-4f && now - was.z < .5f)
                {
                    float dt = now - was.z;
                    pace = was.y + ((along - was.x) / dt - was.y) * (1f - Mathf.Exp(-dt / T.CrocPaceT));
                }
                paces[one] = new Vector3(along, pace, now);
                if (T.CrocWatched(p, pace)) watched.Add(new Watched { one = one, p = p, along = along, pace = pace });
            }
            // whoever left (or is gone) starts again from standing
            stale.Clear();
            foreach (var kv in paces)
                if (now - kv.Value.z > 1f) stale.Add(kv.Key);
            foreach (var one in stale) paces.Remove(one);
        }

        bool Sighted(ILaunchable one, out Watched w)
        {
            Watch(transform.parent);
            foreach (var x in watched)
                if (ReferenceEquals(x.one, one))
                {
                    w = x;
                    return true;
                }
            w = default;
            return false;
        }

        // Someone watched it can hunt, nearest first (in its reach, or coming to it; nobody else's): it starts Track.
        bool Look(double now)
        {
            Watch(transform.parent);
            T.CrocReach(index, out float lo, out float hi);
            if (looked.Length < watched.Count) looked = new bool[watched.Count * 2];
            for (int i = 0; i < watched.Count; i++) looked[i] = false;
            for (int pass = 0; pass < watched.Count; pass++)
            {
                int pick = -1;
                float best = float.MaxValue;
                for (int i = 0; i < watched.Count; i++)
                {
                    if (looked[i]) continue;
                    float d = Flat(watched[i].p - at).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    pick = i;
                }
                looked[pick] = true;
                var w = watched[pick];
                bool inside = w.along >= lo - .3f && w.along <= hi + .3f;
                bool coming = Mathf.Abs(w.pace) >= T.CrocStill && ((hi - w.along) * w.pace > 0f || (lo - w.along) * w.pace > 0f);
                if (!inside && !coming || !T.CrocCanReach(w.p, Side, 0f) || Gone(w.one) || Hunted(w.one) || !ChooseLock(w, now, T.CrocTrackGo)) continue;
                if (!leaving && Mathf.Abs(ShoulderSlip) > T.CrocHandSlip)
                {
                    // (its loop swings its shoulders out now: it lets go of the loop first)
                    leaving = true;
                    slip = ShoulderSlip;
                    return true;
                }
                target = w.one;
                frameAlong = planAlong;
                RingOnSpot(w.p, true);
                ringOn = T.OnBridge(w.p);
                arrivedAt = double.NaN;
                Enter(Does.Track, now);
                Snaps++;
                return true;
            }
            return false;
        }

        // Track's spot for someone watched (12-22, third pass): standing, by them (as before: at its Lock within `most`
        // s); going, the first spot of its reach ahead of them it can be at its Lock by when they get there (T.CrocAimNear
        // on, T.CrocAimStep apart, at most T.CrocAimMax ahead). Planned (PlanTrack); false when there is none.
        bool ChooseLock(in Watched w, double now, float most)
        {
            T.CrocReach(index, out float lo, out float hi);
            float a = w.along, v = w.pace;
            if (Mathf.Abs(v) < T.CrocStill)
            {
                float by = Mathf.Clamp(a, lo, hi);
                if (Mathf.Abs(a - by) > T.CrocStillNear || Crowded(by) || !PlanTrack(by, most)) return false;
                due = now + planEst;
                aimDir = 0f;
                return true;
            }
            float dir = Mathf.Sign(v), l = a >= lo && a <= hi ? Mathf.Clamp(a + dir * T.CrocAimNear, lo, hi) : dir > 0f ? lo : hi;
            if ((l - a) * dir < 0f) return false;
            for (int k = 0; k < T.CrocAimTries && l >= lo - 1e-3f && l <= hi + 1e-3f; k++, l += dir * T.CrocAimStep)
            {
                float tp = (l - a) / v;
                if (tp > T.CrocAimMax) return false;
                if (tp <= T.CrocLead || Crowded(l) || !PlanTrack(l, tp - T.CrocLead + T.CrocAimLate)) continue;
                due = now + tp - T.CrocLead;
                choseLate = planEst - (tp - T.CrocLead);
                chosePace = v;
                aimDir = dir;
                return true;
            }
            return false;
        }

        // Its spot `by` m on along the bridge as it rears: in its reach, clear of its neighbour's, and on the same side of its
        // stretch's middle (which way it swims off, so the clip the model has chosen, stays).
        float SpotOn(float by)
        {
            T.CrocReach(index, out float lo, out float hi);
            T.CrocStretch(index, out float a0, out float a1);
            float middle = (a0 + a1) * .5f, to = Mathf.Clamp(planAlong + by, lo, hi);
            to = middle >= planAlong ? Mathf.Min(to, middle) : Mathf.Max(to, middle + .001f);
            return Crowded(to) ? planAlong : to;
        }

        // How fast its shoulders go sideways (m/s, + to its right) as of its last step: its root's and its turn's at them.
        float ShoulderSlip => Vector3.Dot(Flat(vel), Forward(yawNow + 90f)) + turnRate * Mathf.Deg2Rad * T.CrocShoulder;

        // Stopped where the test's Lock begins (for its spot), turned to the deck (or nearly, near its line's end after
        // CrocTrackMax).
        bool AtLock(float u, out Vector3 gap, out float gapYaw)
        {
            Vector3 lockPose = T.CrocPathPose(false, T.CrocLockH, planAlong, 1f, Side, out float lockYawAt);
            gap = at - lockPose;
            gapYaw = Mathf.DeltaAngle(lockYawAt, yawNow);
            float off = Flat(gap).magnitude;
            return off < .15f && Mathf.Abs(gapYaw) < 10f && speed < .6f || u >= T.CrocTrackMax && left < .3f && off < .5f && Mathf.Abs(gapYaw) < 30f;
        }

        protected override void FixedUpdate()
        {
            double now = Clock;
            float dt = Time.fixedDeltaTime;
            // first, and after the clock jumped (a cut, as Obstacle takes it): on its loop where the clock is
            if (!live || double.IsNaN(lastNow) || Mathf.Abs((float)(now - lastNow) - dt) > .25f) Wake(now);
            lastNow = now;
            Hunt(now);
            Move(now, dt);
            CarryOn(now, dt);
            base.FixedUpdate();
        }

        void Wake(double now)
        {
            live = true;
            at = T.Croc(index, now, out yawNow);
            speed = T.CrocV;
            vel = Forward(yawNow) * T.CrocV;
            turnRate = 0f;
            target = null;
            aimDir = 0f;
            arrivedAt = double.NaN;
            ringOn = false;
            does = Does.Idle;
            since = now;
            mergedAt = double.NegativeInfinity;
            Let();
        }

        void Enter(Does what, double now)
        {
            does = what;
            since = now;
            leaving = false;
        }

        void Hunt(double now)
        {
            var parent = transform.parent;
            float u = (float)(now - since);
            switch (does)
            {
                case Does.Idle:
                    // someone watched it can be at its Lock by in time (else it swims on round its loop and looks again a
                    // moment later)
                    if (leaving)
                    {
                        // off its loop: the hunt from where it is now, or (they are gone, or out of its time) home again.
                        // By how its last step really went (not `slip`, what is left for the next one: at 50 Hz a step
                        // takes 0.1 m/s off it, so a hunt could begin on a step 0.3 m/s sideways)
                        if (Mathf.Abs(ShoulderSlip) > T.CrocHandSlip || Look(now)) return;
                        triedAt = now + 1.0;       // (not off and on its loop again and again for someone it just cannot reach)
                        Home(now, false);
                        return;
                    }
                    if (now - triedAt < .1) return;
                    triedAt = now;
                    Look(now);
                    return;
                case Does.Track:
                {
                    // gone, no longer watched (off the deck, not coming onto it) or another's: it gives up and swims home
                    if (Gone(target) || !Sighted(target, out var w) || Hunted(target))
                    {
                        Home(now, true);
                        return;
                    }
                    // out of its jaws' reach across: theirs across the deck (or nobody's) - it gives up
                    if (!T.CrocCanReach(w.p, Side, T.CrocReachSlack))
                    {
                        Home(now, true);
                        return;
                    }
                    ringOn = T.OnBridge(w.p);
                    float a = w.along, v = w.pace;
                    bool still = Mathf.Abs(v) < T.CrocStill;
                    // they stopped short of its spot or turned back, or (standing) set off away from it or stand off it: it
                    // chooses again
                    if (aimDir != 0f ? (still || v * aimDir < 0f) && Mathf.Abs(a - planAlong) > 1f
                                     : !still ? Mathf.Abs(a + v * (Mathf.Max((float)(due - now), 0f) + T.CrocLead) - planAlong) > 1f : Mathf.Abs(a - planAlong) > T.CrocStillNear)
                    {
                        if (!ChooseLock(w, now, Mathf.Max(T.CrocAimTrack - u, .6f)))
                        {
                            Home(now, true);
                            return;
                        }
                    }
                    else if (aimDir != 0f) due = now + Mathf.Max((planAlong - a) / v - T.CrocLead, 0f);
                    RingOnSpot(w.p, false);
                    // off its line: planned again from where it is (given up if it cannot be there in time)
                    if (Follow() > .35f && !PlanTrack(planAlong, Mathf.Max(T.CrocAimTrack - u, .6f)))
                    {
                        Home(now, true);
                        return;
                    }
                    frameAlong = planAlong;
                    if (u >= T.SnapTrack && AtLock(u, out Vector3 gap, out float gapYaw))
                    {
                        // there; it rears CrocLead before they come to its spot (or as they stand on it), or once it has
                        // waited CrocHold
                        if (double.IsNaN(arrivedAt)) arrivedAt = now;
                        float come = aimDir != 0f ? (a + v * T.CrocLead - planAlong) * aimDir : -Mathf.Abs(a - planAlong);
                        if (come >= -T.CrocAimEarly || still && Mathf.Abs(a - planAlong) < T.CrocStillNear || now - arrivedAt >= T.CrocHold)
                        {
                            if (Mathf.Abs(a - planAlong) > T.CrocAimMiss)
                            {
                                Home(now, true);
                                return;
                            }
                            // (12-22, 5th pass) well past it by then: not a bite at the empty deck behind them - after them again
                            if (aimDir != 0f && come > T.CrocAimPast)
                            {
                                if (!ChooseLock(w, now, Mathf.Max(T.CrocAimTrack - u, .6f))) Home(now, true);
                                return;
                            }
                            // (12-22, 5th pass) late, they would be past its spot as its jaws shut (they sped up on its way
                            // there): the spot goes on with them, its body with it over CrocLockFit. On time it stays.
                            ringFrom = ringAt;
                            rearShift = 0f;
                            if (aimDir != 0f && come > T.CrocAimShiftFrom)
                            {
                                float on = SpotOn(aimDir * Mathf.Min(come, T.CrocAimShift));
                                rearShift = (on - planAlong) * aimDir;
                                planAlong = frameAlong = on;
                                AtLock(u, out gap, out gapYaw);
                            }
                            ringAt = T.BridgeAt(planAlong, T.BridgeLocal(ringAt).y);
                            ringOn = true;
                            rearCome = come;
                            rearPace = v;
                            rearWaited = (float)(now - arrivedAt);
                            Rear(now, gap, gapYaw);
                            return;
                        }
                    }
                    else arrivedAt = double.NaN;
                    if (u >= T.CrocAimTrack) Home(now, true);
                    return;
                }
                case Does.Lock:
                    if (PathTime(now) >= T.CrocLockH + T.SnapLock) Enter(Does.Bite, now);
                    return;
                case Does.Bite:
                    // the jaws shut at the test's bite, on its path's time (as the model shows them shut)
                    if (PathTime(now) < T.CrocBiteH) return;
                    caught = Bite(now);
                    judged = true;
                    if (!caught) Misses++;
                    target = null;
                    Enter(Does.Recover, now);
                    return;
                case Does.Recover:
                    if (PathTime(now) >= T.CrocPathEnd(!caught)) Home(now, false);
                    return;
                default:
                    // going home, it may hunt again (12-22, third pass)
                    if (u > T.CrocHomeSettle && now - triedAt >= .1)
                    {
                        triedAt = now;
                        if (Look(now)) return;
                    }
                    Join(now);
                    return;
            }
        }

        // The hunt's frame on the path by the ring `along` the bridge: ahead toward its stretch's middle (where it swims
        // off to), the deck on its right or left. Set again for each Track plan, so the model knows its hunt clip before
        // the Lock.
        void Frame() => Frame(frameAlong);

        void Frame(float along)
        {
            T.CrocStretch(index, out float a0, out float a1);
            pathDir = (a0 + a1) * .5f >= along ? 1f : -1f;
            Vector3 ahead = T.BridgeHeading(along) * pathDir, outward = T.BridgeSide(along) * Side;
            right = Vector3.Dot(Vector3.Cross(Vector3.up, ahead), outward) < 0f;
        }

        void Rear(double now, Vector3 gap, float gapYaw)
        {
            Frame();
            // its bite as deep as the ring is in from its edge, the ring where its jaws will shut (12-22, third pass)
            deep = T.CrocDeep(ringAt, Side);
            Vector3 g = T.CrocGripAt(deep, T.CrocBiteH, frameAlong, pathDir, Side);
            ringAt = new Vector3(g.x, ringAt.y, g.z);
            lockGap = gap;
            lockYaw = gapYaw;
            // how fast it still moves against the path's start: carried on, the gap closing over CrocLockFit
            const float step = 1f / 60f;
            Vector3 p0 = T.CrocPathPose(false, T.CrocLockH, frameAlong, pathDir, Side, out float y0), p1 = T.CrocPathPose(false, T.CrocLockH + step, frameAlong, pathDir, Side, out float y1);
            lockGapV = vel - (p1 - p0) / step;
            lockYawV = turnRate - Mathf.DeltaAngle(y0, y1) / step;
            lockAt = now;
            judged = caught = false;
            Enter(Does.Lock, now);
        }

        // Who is between its jaws as they shut (12-22, third pass: only a body there - the grip point within CrocGripR of
        // it across, the jaws' height on it; the ring shows the same round): the nearest, judged alike on every PC. The PC
        // that simulates the characters hangs them from the jaws (CarryOn) - or, nothing to carry them by, throws them out
        // into the water on its side as before.
        bool Bite(double now)
        {
            var parent = transform.parent;
            Vector3 g = T.CrocGripAt(deep, T.CrocBiteH, frameAlong, pathDir, Side);
            Vector3 centre = parent.TransformPoint(g), half = new Vector3(T.CrocGripR + .4f, 1.3f, T.CrocGripR + .4f);
            near.Clear();
            near.AddRange(MenagerieReach.Launchables(centre, half, parent.rotation));
            ILaunchable best = null;
            float bestOff = float.MaxValue, bestUnder = 0f;
            foreach (var one in near)
            {
                if (Gone(one)) continue;
                Vector3 feet = parent.InverseTransformPoint(one.LaunchFrom), body = parent.InverseTransformPoint(BodyAt(one));
                float off = Flat(body - g).magnitude, under = g.y - feet.y;
                if (off > T.CrocGripR || under < -T.CrocJawHalf || under > T.CrocPawnTall + T.CrocJawHalf || off >= bestOff) continue;
                best = one;
                bestOff = off;
                bestUnder = under;
            }
            if (best == null) return false;
            LastGripOff = bestOff;
            LastGripUnder = bestUnder;
            if (!ObstacleClock.Authority) return true;
            var c = best as Component;
            carry = c != null ? c.GetComponentInParent<IMachineCarry>() : null;
            if (carry == null)
            {
                best.Launch(LaunchPad.ArcVelocity(best.LaunchFrom, parent.TransformPoint(T.CrocDrop(ringAt, Side)), T.SnapClear, -Physics.gravity.y));
                Thrown++;
                return true;
            }
            var driver = c.GetComponentInParent<ICharacterDriver>();
            heldHips = driver != null && !(driver is UnityEngine.Object d && d == null) ? driver.FollowTarget : null;
            Vector3 hips = heldHips != null ? parent.InverseTransformPoint(heldHips.position) : parent.InverseTransformPoint(best.LaunchFrom) + Vector3.up * .2f;
            held = best;
            caughtAt = now;
            hang = hips.y - g.y;
            caughtOff = Flat(hips - g);
            return true;
        }

        // Where someone's body is at the jaws' height (world): a ragdoll pawn's chest body (standing, it is there), anything
        // else's CrocChestOver over its feet.
        static Vector3 BodyAt(ILaunchable one)
        {
            var c = one as Component;
            var driver = c != null ? c.GetComponentInParent<ICharacterDriver>() : null;
            Transform hips = driver != null && !(driver is UnityEngine.Object d && d == null) ? driver.FollowTarget : null;
            var chest = hips != null && hips.parent != null ? hips.parent.Find("Chest") : null;
            if (chest == null) return one.LaunchFrom + Vector3.up * T.CrocChestOver;
            var body = chest.GetComponent<Rigidbody>();
            return body != null && !body.isKinematic ? body.position : chest.position;
        }

        // The authority's catch each step: their hips where HangAt has them a step on, facing its snout; let go in the
        // water at T.CrocLetGoH with the jaws' speed (dropped and launched, the pond ends their run).
        void CarryOn(double now, float dt)
        {
            if (held == null) return;
            if (Gone(held) || carry == null || carry is UnityEngine.Object co && co == null || !OnPath)
            {
                Let();
                return;
            }
            var parent = transform.parent;
            Vector3 a = parent.TransformPoint(HangAt(now)), b = parent.TransformPoint(HangAt(now + dt));
            // somewhere else all at once (put back at a checkpoint): no longer in its jaws
            if (heldHips != null && (heldHips.position - a).sqrMagnitude > 4f)
            {
                Let();
                return;
            }
            Vector3 v = (b - a) / Mathf.Max(1e-4f, dt);
            if (PathTime(now + dt) >= T.CrocLetGoH)
            {
                carry.Drop(v);
                held.Launch(v);
                LastLetGo = parent.InverseTransformPoint(held.LaunchFrom);
                LetGo++;
                Thrown++;
                Let();
                return;
            }
            if (carry.Carry(b, v, parent.rotation * -Forward(yawNow), 0f)) Carried++;
            else Let();
        }

        // Where the caught one's hips hang at clock t (the section's frame): under the grip point, brought onto it from
        // where they were as the jaws shut over T.CrocAlignT.
        public Vector3 HangAt(double t) => GripAt(t) + Vector3.up * hang + caughtOff * (1f - T.Ease((float)((t - caughtAt) / T.CrocAlignT)));

        void Let()
        {
            held = null;
            carry = null;
            heldHips = null;
        }

        void Home(double now, bool gaveUp)
        {
            if (gaveUp) GaveUp++;
            target = null;
            Enter(Does.Return, now);
            PlanJoin(now);
        }

        // The point of its loop to swim to - the soonest the clock gets there no sooner than it can (on a line planned
        // as Track's, CrocReturnV on its straights) - and the line there (12-22, second pass).
        void PlanJoin(double now)
        {
            for (float tau = T.CrocJoinMin; tau <= T.CrocJoinMax + 1e-3f; tau += .25f)
            {
                Vector3 g = T.Croc(index, now + tau, out float gy);
                if (!Plan(g, gy, 0f, tau, T.CrocReturnV, T.CrocJoinR, true)) continue;
                joinAt = now + tau;
                return;
            }
            // none in time, or none off the deck's edge (it should not happen): the far one, however it gets there
            joinAt = now + T.CrocJoinMax;
            Vector3 far = T.Croc(index, joinAt, out float fy);
            if (!Plan(far, fy, 0f, 99f, T.CrocReturnV, T.CrocJoinR, true)) Plan(far, fy, 0f, 99f, T.CrocReturnV, T.CrocJoinR, false);
        }

        // Back on its loop once it is where the loop is now, facing its way; the gap left fades over mergeFor.
        void Join(double now)
        {
            Vector3 loop = T.Croc(index, now, out float loopYaw);
            float off = Flat(at - loop).magnitude, turn = Mathf.Abs(Mathf.DeltaAngle(loopYaw, yawNow));
            if (off < .35f && turn < 15f || left < .1f && off < 1.5f && turn < 30f || now - since > 12.0)
            {
                float dt = Time.fixedDeltaTime;
                Vector3 loopWas = T.Croc(index, now - dt, out float loopYawWas);
                // it stands where its last step left it: the gap is to its loop then, a step ago (12-22, fifth pass: to its
                // loop now it stood still for this step - 1 m/s to 0 and back, 120 m/s2 drawn 120 times a second)
                mergeGap = at - loopWas;
                mergeYaw = Mathf.DeltaAngle(loopYawWas, yawNow);
                mergeGapV = vel - (loop - loopWas) / dt;
                mergeYawV = turnRate - Mathf.DeltaAngle(loopYawWas, loopYaw) / dt;
                mergeFor = Mathf.Max(T.CrocMergeT, off / .5f, turn / 30f);
                mergedAt = now - dt;
                Enter(Does.Idle, now);
                return;
            }
            if (now > joinAt + .4 || joinAt - now < .3 && left > 1.2f || Follow() > .35f) PlanJoin(now);
        }

        void Move(double now, float dt)
        {
            Vector3 was = at;
            float wasYaw = yawNow;
            switch (does)
            {
                case Does.Idle when leaving:
                {
                    // its shoulders on ahead, their swing and its turn dying down
                    Vector3 s = at + Forward(yawNow) * T.CrocShoulder + (Forward(yawNow) * speed + Forward(yawNow + 90f) * slip) * dt;
                    slip = Mathf.MoveTowards(slip, 0f, T.CrocSlipBrake * dt);
                    turnRate = Mathf.MoveTowards(turnRate, 0f, T.CrocTurnAccel * dt);
                    yawNow = Mathf.DeltaAngle(0f, yawNow + turnRate * dt);
                    at = s - Forward(yawNow) * T.CrocShoulder;
                    break;
                }
                case Does.Idle:
                {
                    // on its loop; the gap it joined with (and how fast that gap was closing) fades over mergeFor
                    Vector3 loop = T.Croc(index, now, out float yaw);
                    float k = double.IsNegativeInfinity(mergedAt) ? 1f : Mathf.Clamp01((float)(now - mergedAt) / mergeFor);
                    float k0 = k < 1f ? 2f * k * k * k - 3f * k * k + 1f : 0f, k1 = k < 1f ? (k * k * k - 2f * k * k + k) * mergeFor : 0f;
                    at = loop + mergeGap * k0 + mergeGapV * k1;
                    yawNow = Mathf.DeltaAngle(0f, yaw + mergeYaw * k0 + mergeYawV * k1);
                    speed = T.CrocV;
                    turnRate = Mathf.DeltaAngle(wasYaw, yawNow) / dt;
                    break;
                }
                case Does.Track:
                case Does.Return:
                    SwimPlan(now, dt);
                    break;
                default:
                    PathPose(now, out at, out yawNow);
                    speed = Vector3.Dot(Flat(at - was), Forward(yawNow)) / dt;
                    turnRate = Mathf.DeltaAngle(wasYaw, yawNow) / dt;
                    break;
            }
            vel = (at - was) / dt;
        }

        // Track (12-22, second pass): plans the swim to the Lock by the ring `along` the bridge - of the four shortest
        // turn-straight-turn lines (CrocPlanR) from its shoulders to CrocApproach before the Lock's, then straight in, the
        // quickest that keeps CrocPlanKeep off the deck's edge (but for its last metre) and stays in its water. False when
        // none gets there within `most` s.
        bool PlanTrack(float along, float most)
        {
            Vector3 goal = T.CrocPathPose(false, T.CrocLockH, along, 1f, Side, out float gy);
            if (!Plan(goal, gy, T.CrocApproach, most, 2f, T.CrocPlanR, true)) return false;
            planAlong = along;
            Frame(along);
            return true;
        }

        // The quickest of the four lines (turns of radius r) from its shoulders to `approach` before the goal's (the
        // goal's root and yaw), then straight in: no slower than `most` s (its turns at CrocArcV, its straights at
        // `straight` m/s), `keep`: off the deck's edge and in its water. Sampled into plan; false when there is none.
        bool Plan(Vector3 goal, float gy, float approach, float most, float straight, float r, bool keep)
        {
            Vector3 gf = Forward(gy);
            Vector3 s = Flat(at) + Forward(yawNow) * T.CrocShoulder, pre = Flat(goal) + gf * (T.CrocShoulder - approach);
            float best = float.MaxValue;
            for (int kind = 0; kind < 4; kind++)
            {
                if (!Csc(kind, s, yawNow, pre, gy, r, turnTry, lenTry)) continue;
                turnTry[3] = 0;
                lenTry[3] = approach;
                float total = lenTry[0] + lenTry[1] + lenTry[2] + lenTry[3], arcs = lenTry[0] + lenTry[2];
                float est = arcs / T.CrocArcV + (total - arcs) / straight + .45f;
                if (est >= best || est > most || total > (PlanMax - 1) * PlanStep || keep && !KeepsOff(s, yawNow, total, r)) continue;
                best = est;
                for (int i = 0; i < 4; i++) { turnBest[i] = turnTry[i]; lenBest[i] = lenTry[i]; }
            }
            if (best > most) return false;
            planLen = lenBest[0] + lenBest[1] + lenBest[2] + lenBest[3];
            planN = Mathf.Min(PlanMax, Mathf.CeilToInt(planLen / PlanStep) + 1);
            for (int i = 0; i < planN; i++)
            {
                float d = Mathf.Min(i * PlanStep, planLen);
                plan[i] = Walk(s, yawNow, turnBest, lenBest, d, r, out _);
                planArc[i] = turnBest[d < lenBest[0] ? 0 : d < lenBest[0] + lenBest[1] ? 1 : d < lenBest[0] + lenBest[1] + lenBest[2] ? 2 : 3] != 0;
            }
            planAt = 0;
            planEst = best;
            planYaw = gy;
            return true;
        }

        // A candidate line (turnTry / lenTry) from shoulders s: off the deck's edge but for its first half metre and last
        // metre, in its water
        // (within 4.3 m of the edge, and its reach's ends and a little over).
        bool KeepsOff(Vector3 s, float yaw, float total, float r)
        {
            T.CrocReach(index, out float lo, out float hi);
            float edge = T.BridgeW * .5f;
            for (float d = .5f; d < total - 1f; d += .1f)
            {
                var b = T.BridgeLocal(Walk(s, yaw, turnTry, lenTry, d, r, out _));
                float off = b.y * Side;
                if (off < edge + T.CrocPlanKeep || off > edge + 4.3f || b.x < lo - .6f || b.x > hi + .6f) return false;
            }
            return true;
        }

        // How far along its line its shoulders are (planAt: the nearest of the next metre's points); how far off it.
        float Follow()
        {
            Vector3 s = Flat(at) + Forward(yawNow) * T.CrocShoulder;
            int best = planAt;
            float bestD = float.MaxValue;
            for (int i = planAt, end = Mathf.Min(planN, planAt + 20); i < end; i++)
            {
                float d = (plan[i] - s).sqrMagnitude;
                if (d >= bestD) continue;
                bestD = d;
                best = i;
            }
            planAt = best;
            return Mathf.Sqrt(bestD);
        }

        // The point d m along its line (past its end: on, the way the Lock faces).
        Vector3 PlanPoint(float d)
        {
            if (d >= planLen || planN < 2) return plan[Mathf.Max(planN - 1, 0)] + Forward(planYaw) * Mathf.Max(d - planLen, 0f);
            float f = d / PlanStep;
            int i = Mathf.Min((int)f, planN - 2);
            return Vector3.Lerp(plan[i], plan[i + 1], Mathf.Clamp01(f - i));
        }

        // Its swim along its line (Track and Return): it steers at a point a little ahead on it (pure pursuit), its
        // turn changing at most CrocTurnAccel; on a turn no faster than CrocArcV, braking to the turns ahead - Track to a
        // stop at its end, Return there at joinAt at the loop's speed (CrocV).
        void SwimPlan(double now, float dt)
        {
            bool tracking = does == Does.Track;
            Vector3 s = Flat(at) + Forward(yawNow) * T.CrocShoulder;
            float here = Mathf.Min(planAt * PlanStep, planLen), la = Mathf.Clamp(.3f + .2f * speed, .3f, .7f);
            left = planLen - here;
            Vector3 to = Flat(PlanPoint(here + la) - s);
            float err = to.sqrMagnitude > 1e-6f ? Mathf.DeltaAngle(yawNow, T.YawOf(to)) : Mathf.DeltaAngle(yawNow, planYaw);
            float most = Mathf.Lerp(T.CrocTurnStill, T.CrocTurnMax, Mathf.Clamp01(speed / 1.5f));
            float wish = 2f * Mathf.Max(speed, .25f) * Mathf.Sin(err * Mathf.Deg2Rad) / la * Mathf.Rad2Deg;
            turnRate = Mathf.MoveTowards(turnRate, Mathf.Clamp(wish, -most, most), T.CrocTurnAccel * dt);
            float want;
            if (tracking)
            {
                want = Mathf.Min(T.CrocSwimMax, Mathf.Sqrt(2f * T.CrocBrake * Mathf.Max(0f, left - .02f)));
                // meeting someone going: there as they get there, not long before (12-22, third pass)
                float rest = (float)(due - now);
                if (aimDir != 0f && rest > .2f) want = Mathf.Min(want, Mathf.Max(T.CrocAimSlow, T.CrocAimPace * left / rest));
            }
            else
            {
                float due = (float)(joinAt - now), onTime = due > .15f ? Mathf.Clamp(2f * left / due - T.CrocV, .35f, T.CrocReturnMax) : T.CrocV;
                want = Mathf.Min(onTime, Mathf.Sqrt(T.CrocV * T.CrocV + 2f * T.CrocBrake * left));
            }
            for (int i = planAt; i < planN; i += 4)
                if (planArc[i])
                {
                    want = Mathf.Min(want, Mathf.Sqrt(T.CrocArcV * T.CrocArcV + 2f * T.CrocBrake * (i - planAt) * PlanStep));
                    break;
                }
            want *= Mathf.Lerp(.3f, 1f, Mathf.Clamp01(Mathf.Cos(err * Mathf.Deg2Rad)));   // slower while it turns round
            // but turning, never slower than a CrocPlanR circle takes (no turning on the spot; 12-22, third pass)
            if (left > .3f) want = Mathf.Max(want, Mathf.Abs(turnRate) * Mathf.Deg2Rad * T.CrocPlanR);
            speed = Mathf.MoveTowards(speed, want, (want > speed ? T.CrocAccel : T.CrocBrake) * dt);
            s += Forward(yawNow + turnRate * dt * .5f) * (speed * dt);
            yawNow = Mathf.DeltaAngle(0f, yawNow + turnRate * dt);
            Vector3 root = s - Forward(yawNow) * T.CrocShoulder;
            // its height: down to the Lock's as it comes in, up to its float going home
            float y = tracking ? Mathf.Lerp(T.CrocFloat, T.CrocPathPose(false, T.CrocLockH, planAlong, 1f, Side, out _).y, Mathf.Clamp01(1f - left / 1.5f)) : T.CrocFloat;
            at = new Vector3(root.x, Mathf.MoveTowards(at.y, y, .3f * dt), root.z);
        }

        // One of the four turn-straight-turn lines (kind 0 LSL, 1 RSR, 2 LSR, 3 RSL; radius r) from p facing yaw y to g
        // facing gy, on the flat: its parts' turns (+1 left, -1 right, 0 straight) and lengths. False if it has none.
        static bool Csc(int kind, Vector3 p, float y, Vector3 g, float gy, float r, int[] turn, float[] len)
        {
            float f0 = (90f - y) * Mathf.Deg2Rad, f1 = (90f - gy) * Mathf.Deg2Rad;
            int t0 = kind == 0 || kind == 2 ? 1 : -1, t1 = kind == 0 || kind == 3 ? 1 : -1;
            float c0x = p.x - t0 * r * Mathf.Sin(f0), c0z = p.z + t0 * r * Mathf.Cos(f0);
            float c1x = g.x - t1 * r * Mathf.Sin(f1), c1z = g.z + t1 * r * Mathf.Cos(f1);
            float dx = c1x - c0x, dz = c1z - c0z, d = Mathf.Sqrt(dx * dx + dz * dz), a = Mathf.Atan2(dz, dx), th, l;
            if (t0 == t1)
            {
                th = a;
                l = d;
            }
            else
            {
                if (d < 2f * r) return false;
                l = Mathf.Sqrt(d * d - 4f * r * r);
                th = a + t0 * Mathf.Atan2(2f * r, l);
            }
            turn[0] = t0;
            len[0] = Wrap(t0 * (th - f0)) * r;
            turn[1] = 0;
            len[1] = l;
            turn[2] = t1;
            len[2] = Wrap(t1 * (f1 - th)) * r;
            return true;
        }

        static float Wrap(float a)
        {
            a %= 2f * Mathf.PI;
            return a < 0f ? a + 2f * Mathf.PI : a;
        }

        // The point `dist` m along such a line from p (facing yaw y), and its yaw there.
        static Vector3 Walk(Vector3 p, float y, int[] turn, float[] len, float dist, float r, out float yaw)
        {
            float f = (90f - y) * Mathf.Deg2Rad;
            for (int i = 0; i < turn.Length && dist > 1e-6f; i++)
            {
                float d = Mathf.Min(dist, len[i]);
                if (turn[i] == 0) p += new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * d;
                else
                {
                    float t = turn[i], cx = p.x - t * r * Mathf.Sin(f), cz = p.z + t * r * Mathf.Cos(f);
                    f += t * d / r;
                    p = new Vector3(cx + t * r * Mathf.Sin(f), p.y, cz - t * r * Mathf.Cos(f));
                }
                dist -= d;
            }
            yaw = 90f - f * Mathf.Rad2Deg;
            return p;
        }

        // Where it is on the hunt test's path at clock t (the section's frame): its root and its yaw - the swim's arrival
        // off the path's start fading over CrocLockFit; false off the path.
        public bool PathPose(double t, out Vector3 p, out float yaw)
        {
            p = at;
            yaw = yawNow;
            float h = PathTime(t);
            if (h < 0f) return false;
            p = T.CrocPathPose(judged && !caught, deep, h, frameAlong, pathDir, Side, out yaw);
            float k = (h - T.CrocLockH) / T.CrocLockFit;
            if (k < 1f)
            {
                // the gap it reared with, and how fast it was closing, fade (a cubic: no jump in its speed)
                float k0 = 2f * k * k * k - 3f * k * k + 1f, k1 = (k * k * k - 2f * k * k + k) * T.CrocLockFit;
                p += lockGap * k0 + lockGapV * k1;
                yaw = Mathf.DeltaAngle(0f, yaw + lockYaw * k0 + lockYawV * k1);
            }
            return true;
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            float u = (float)(time - since);
            bool tracking = does == Does.Track, locked = does == Does.Lock || does == Does.Bite;
            if (ring != null)
            {
                bool shown = tracking && ringOn || locked || does == Does.Recover && u < .25f;
                if (ring.gameObject.activeSelf != shown) ring.gameObject.SetActive(shown);
                // (moved on as it reared: slid there, not jumped)
                if (shown) ring.localPosition = (does == Does.Lock ? Vector3.Lerp(ringFrom, ringAt, T.Ease(u / T.CrocRingSlide)) : ringAt) + Vector3.up * .03f;
                if (ripple != null) ripple.enabled = tracking;
                if (danger != null) danger.enabled = !tracking;
            }
            // The jaws open as it rears and shut on the bite; shut while it drags and swims.
            float open = tracking ? .3f * T.Ease(u / T.SnapTrack) : does == Does.Lock ? Mathf.Lerp(.3f, 1f, T.Ease(u / T.SnapLock)) : does == Does.Bite ? 1f - T.Ease(u / T.LungeT) : 0f;
            if (head != null) head.localRotation = Quaternion.identity;
            if (jaw != null) jaw.localRotation = Quaternion.Euler(-38f * open, 0f, 0f);
        }

        // Edit mode only (the validation's pictures): as if `what` `ago` seconds in, its ring at `ringPoint` (a deck point).
        public void PretendForPicture(Does what, Vector3 ringPoint, float ago, double time)
        {
            if (Application.isPlaying) return;
            does = what;
            since = time - ago;
            if (what == Does.Idle)
            {
                live = false;
                return;
            }
            live = true;
            ringOn = true;
            if (!RingFor(ringPoint, 99f, out ringAt)) ringAt = T.CrocRing(ringPoint, Side);
            deep = T.CrocDeep(ringAt, Side);
            ringAt = T.BridgeAt(T.BridgeLocal(ringAt).x, T.CrocRingY(deep, Side));
            frameAlong = T.BridgeLocal(ringAt).x;
            Frame();
            ringFrom = ringAt;
            lockGap = lockGapV = Vector3.zero;
            lockYaw = lockYawV = 0f;
            judged = caught = what == Does.Recover;
            float h = what == Does.Bite ? T.SnapLock + ago : what == Does.Recover ? T.SnapLock + T.LungeT + ago : what == Does.Lock ? ago : 0f;
            lockAt = time - h;
            if (OnPath) PathPose(time, out at, out yawNow);
            else at = T.CrocPathPose(false, T.CrocLockH, frameAlong, 1f, Side, out yawNow);
            Preview(time);
        }
    }
}
