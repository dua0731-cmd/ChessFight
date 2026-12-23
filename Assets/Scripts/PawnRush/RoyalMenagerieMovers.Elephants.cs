using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // The royal menagerie (R1121): the hunting elephants.
    // Moved out of RoyalMenagerieMovers.cs unchanged (2026-12-23) so each animal can be worked on in its own file.
    // ② An elephant on the board that follows whoever is nearest and winds its trunk round them (the user 12-21: "코끼리는
    // 4마리로 줄이고 플레이어를 따라가는 추적을 넣은 뒤, 휘두르는게 아니라 코로 잡고 코로 감싸면서 돌릴거야"; 12-22 "장치 판정
    // 변경하고 남은 점 보완"). The beats and numbers are RoyalMenagerieTimes ②'s. A state machine in FixedUpdate on the
    // obstacle clock (who is near is not a function of time): Idle at home facing west; Track - walking after the nearest
    // one on the board, a dust ring just ahead of them (12-23: it cuts them off); Lock - stopped, the ring red, the trunk reaching; then Hold (someone was in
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
        ILaunchable reachFor, lockedOn;      // whom the coil is after now; whom this reach began on (spared a while if missed)
        bool seenSet;
        // the one it follows (12-23): their feet as last seen and their pace, smoothed (T.PaceEase) - the ring and its turn
        // go ahead of them by it
        ILaunchable paceOf;
        Vector3 paceAt, pace;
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
                        paceOf = null;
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
                    FollowPace(Flat(p), dt);
                    ringAt = Flat(p) + Vector3.ClampMagnitude(pace * T.RingLeadT, T.RingLeadMost);
                    Vector3 to = Flat(ringAt - at);
                    float dist = to.magnitude, toward = T.YawOf(to), off = Mathf.DeltaAngle(yaw, toward);
                    aim = T.YawOf(Flat(p - at));   // its head looks at them
                    if (u >= T.NoticeT && T.OnBoard(ringAt, 0f) && dist >= T.ReachMin && dist <= T.ReachMax && Mathf.Abs(off) <= T.ReachCone && dist * Mathf.Sin(Mathf.Abs(off) * Mathf.Deg2Rad) <= T.ReachSide)
                    {
                        does = Does.Lock;
                        since = actionAt = now;
                        Locks++;
                        StartReach();
                        Steer(toward, 0f, dt);
                        return;
                    }
                    // it turns to and walks for where they will be (AimLeadT on; less the nearer that is to its own middle, so
                    // someone running at it does not turn it round)
                    Vector3 lead = pace * T.AimLeadT, on = Flat(p - at) + lead;
                    on = Flat(p - at) + lead * Mathf.Clamp01((on.magnitude - 1f) / (T.ReachMin - 1f));
                    toward = T.YawOf(on);
                    Steer(toward, on.magnitude > T.StopGap ? Pace(Mathf.DeltaAngle(yaw, toward)) : 0f, dt);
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

        // The pace of the one it follows (flat, m/s in the frame), smoothed over T.PaceEase; none yet for a new one.
        void FollowPace(Vector3 feet, float dt)
        {
            if (paceOf != target) { paceOf = target; pace = Vector3.zero; }
            else if (dt > 0f) pace += ((feet - paceAt) / dt - pace) * Mathf.Min(1f, dt / T.PaceEase);
            paceAt = feet;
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

        // The reach begins: the coil's middle over the ring's, at the neck's height of the one it locked on (12-23: the ring is
        // ahead of them - it waits there and closes in on them, as the trunk's tip comes down anyway).
        void StartReach()
        {
            reachFor = lockedOn = target;
            Vector3 neck = !Gone(target) ? transform.parent.InverseTransformPoint(CrabGrip.Neck(target, out _)) : ringAt + Vector3.up * T.CoilAbove;
            reachAt = reachBefore = reachGoal = InReach(new Vector3(ringAt.x, neck.y, ringAt.z));
            reachV = Vector3.zero;
            seenV = pace;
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
                // whoever it was after got out: no elephant follows them for DodgeT (12-23)
                if (lockedOn is UnityEngine.Object free && free != null && (!spared.TryGetValue(free, out double until) || until < now + T.DodgeT)) spared[free] = now + T.DodgeT;
                lockedOn = null;
                does = Does.Empty;
                return;
            }
            missed = false;
            lockedOn = null;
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
}
