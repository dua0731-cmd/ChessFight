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
    // lies along the rail eating, runs back up after the next lump. Running, it bowls over whoever it meets, once a run.
    // The meat lump and the winch's wheel are pictures in the frame.
    public sealed class MeatLineTiger : RampartMover, IMenageriePicture
    {
        [SerializeField] int index;
        [SerializeField] Transform meat, wheel, rump;
        [SerializeField] Vector3 reference;

        readonly Dictionary<ImportedObstacleActor, long> knocked = new Dictionary<ImportedObstacleActor, long>();

        public int Index => index;
        public double Clock => ObstacleClock.Now + phase;   // its own clock (TigerMotion samples its run clips on it)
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
            does = T.Tiger(k, t, out float r, out float yaw, out float pitch, out float lie, out _);
            turn = Quaternion.Euler(pitch, yaw, 0f);
            return T.LineGround(k, r, T.TigH * .5f - lie * .45f);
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
            var does = T.Tiger(index, now, out _, out float yaw, out _, out _, out _);
            if (!T.Running(does)) return;
            long run = T.TigerRun(index, now, does);
            Vector3 half = new Vector3(T.TigW * .5f + .15f, T.TigH * .5f + .25f, T.TigL * .5f + .15f);
            Vector3 push = T.Ahead(yaw) * T.TigPush + Vector3.up * T.TigLift;
            foreach (var actor in MenagerieReach.Actors(transform.position, half, transform.rotation))
            {
                if (!actor.CanReceiveObstacle) continue;
                if (knocked.TryGetValue(actor, out long last) && last == run) continue;
                knocked[actor] = run;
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
            // The winch turns while a lump is on its way (down in the wiggle and the run, up in the rise and the run).
            if (wheel != null)
            {
                float spin = (float)T.Mod(time * 240.0, 360.0);
                bool turning = does == T.TigerDoes.Wiggle || does == T.TigerDoes.Down || does == T.TigerDoes.Rise || does == T.TigerDoes.Up;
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

    // ② An elephant on the board that hunts with its trunk (the user 12-20: "코끼리가 코로 플레이어들을 사냥"). It stands on its
    // spot and sways; when someone is on the board within HuntR of it, it turns to them and raises its trunk while a ring of
    // dust follows them on the floor (TrackT); the ring stops and turns red (LockT) and the trunk slams down on it: whoever
    // is in the ring is caught and flung back west (TossTo); it swings its trunk back (RecoverT) and hunts again. Every PC
    // hunts from the pawns it sees (the orangutans' hands do the same); the catch is judged only by the PC that simulates
    // the characters (ObstacleClock.Authority). This object is the elephant's foot point, turned to where it faces; the
    // trunk and the ring are pictures (the ring in the frame).
    public sealed class HuntingElephant : RampartMover, IMenageriePicture
    {
        public enum Does { Idle, Track, Lock, Recover }

        [SerializeField] int index;
        [SerializeField] Transform trunk, stretch, ring;
        [SerializeField] Renderer dust, danger;

        readonly List<ILaunchable> near = new List<ILaunchable>();
        readonly List<ILaunchable> held = new List<ILaunchable>();
        readonly List<Vector3> heldAt = new List<Vector3>();
        Does does;
        double since;
        ILaunchable target;
        Vector3 ringAt;
        float yawNow;
        bool live;

        static readonly Vector3 Hang = new Vector3(0f, -1f, .22f), Raised = new Vector3(0f, .85f, .5f);
        const float HangLength = 3.1f, RaisedLength = 2.7f;

        public int Index => index;
        public Does Doing => does;
        public Vector3 RingAt => ringAt;
        public int Hunts { get; private set; }
        public int Catches { get; private set; }
        public int Tosses { get; private set; }
        public double Since => since;                        // when what it does now began, on its clock (ElephantMotion)
        public double Clock => ObstacleClock.Now + phase;    // its own clock (ElephantMotion samples its clips on it)

        public void Configure(int e, Transform trunkPivot, Transform trunkStretch, Transform ringPicture, Renderer dustDisc, Renderer dangerDisc)
        {
            index = e;
            trunk = trunkPivot;
            stretch = trunkStretch;
            ring = ringPicture;
            dust = dustDisc;
            danger = dangerDisc;
        }

        Vector3 Spot => T.ElephantSpot(index);

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static bool Gone(ILaunchable one) => one == null || one is UnityEngine.Object o && o == null;

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = Vector3.zero;
            turn = Quaternion.Euler(0f, live ? yawNow : T.RestYaw(index) + T.Sway(index, time), 0f);
        }

        // Where the ring can be: within the trunk's reach of the spot, on the board.
        Vector3 Clamp(Vector3 p)
        {
            p.y = 0f;
            Vector3 d = p - Spot;
            if (d.magnitude > T.HuntR) p = Spot + d.normalized * T.HuntR;
            p.x = Mathf.Clamp(p.x, T.BoardX0 + .3f, T.BoardX1 - .3f);
            p.z = Mathf.Clamp(p.z, T.BoardZ0 + .3f, T.BoardZ1 - .3f);
            return p;
        }

        ILaunchable Nearest()
        {
            var parent = transform.parent;
            Vector3 centre = parent.TransformPoint(Spot + Vector3.up * (T.HuntHigh * .5f)), half = new Vector3(T.HuntR, T.HuntHigh * .5f + .5f, T.HuntR);
            ILaunchable best = null;
            float bestD = float.MaxValue;
            foreach (var one in MenagerieReach.Launchables(centre, half, parent.rotation))
            {
                Vector3 p = parent.InverseTransformPoint(one.LaunchFrom);
                if (!T.OnBoard(p, 0f) || p.y < -.5f || p.y > T.HuntHigh) continue;
                float d = Flat(p - Spot).magnitude;
                if (d > T.HuntR || d >= bestD) continue;
                best = one;
                bestD = d;
            }
            return best;
        }

        void Turn(float aim, float degreesPerSecond) =>
            yawNow = Mathf.MoveTowardsAngle(yawNow, aim, degreesPerSecond * Time.fixedDeltaTime);

        protected override void FixedUpdate()
        {
            double now = ObstacleClock.Now + phase;
            if (!live)
            {
                live = true;
                yawNow = T.RestYaw(index) + T.Sway(index, now);
                since = now;
            }
            Hunt(now);
            base.FixedUpdate();
        }

        void Hunt(double now)
        {
            var parent = transform.parent;
            float u = (float)(now - since);
            switch (does)
            {
                case Does.Idle:
                {
                    Turn(T.RestYaw(index) + T.Sway(index, now), 60f);
                    var one = Nearest();
                    if (one == null) return;
                    target = one;
                    ringAt = Clamp(parent.InverseTransformPoint(one.LaunchFrom));
                    does = Does.Track;
                    since = now;
                    Hunts++;
                    return;
                }
                case Does.Track:
                    if (!Gone(target)) ringAt = Clamp(parent.InverseTransformPoint(target.LaunchFrom));
                    Turn(T.YawOf(ringAt - Spot), 220f);
                    if (u < T.TrackT) return;
                    does = Does.Lock;
                    since = now;
                    return;
                case Does.Lock:
                    Turn(T.YawOf(ringAt - Spot), 220f);
                    if (u < T.LockT) return;
                    if (ObstacleClock.Authority) Grab();
                    does = Does.Recover;
                    since = now;
                    target = null;
                    return;
                default:
                    if (u < T.LiftT) return;
                    if (held.Count > 0) Toss();
                    Turn(T.RestYaw(index) + T.Sway(index, now), 90f);
                    if (u < T.RecoverT) return;
                    does = Does.Idle;
                    since = now;
                    return;
            }
        }

        // The trunk takes whoever is in the ring (on the board, feet under GrabHigh) and lifts them LiftH, a little toward
        // itself (grey box: a throw straight up - a ragdoll held in a trunk was not trusted, as with the kangaroos' pouches).
        void Grab()
        {
            var parent = transform.parent;
            Vector3 centre = parent.TransformPoint(ringAt + Vector3.up * (T.GrabHigh * .5f)), half = new Vector3(T.GrabR, T.GrabHigh * .5f + .2f, T.GrabR);
            near.Clear();
            near.AddRange(MenagerieReach.Launchables(centre, half, parent.rotation));
            held.Clear();
            heldAt.Clear();
            float up = Mathf.Sqrt(2f * -Physics.gravity.y * T.LiftH);
            foreach (var one in near)
            {
                Vector3 p = parent.InverseTransformPoint(one.LaunchFrom);
                if (Flat(p - ringAt).magnitude > T.GrabR || p.y > T.GrabHigh || p.y < -.5f || !T.OnBoard(p)) continue;
                Vector3 toward = Flat(Spot - p).normalized * .6f;
                one.Launch(parent.TransformDirection(Vector3.up * up + toward));
                held.Add(one);
                heldAt.Add(p);
                Catches++;
            }
        }

        // At the top of the lift: a light toss back west (TossTo), from wherever the lifted one is now.
        void Toss()
        {
            var parent = transform.parent;
            for (int i = 0; i < held.Count; i++)
            {
                var one = held[i];
                if (Gone(one)) continue;
                Vector3 to = parent.TransformPoint(T.TossTo(heldAt[i]));
                one.Launch(LaunchPad.ArcVelocity(one.LaunchFrom, to, T.TossClear, -Physics.gravity.y));
                Tosses++;
            }
            held.Clear();
            heldAt.Clear();
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            float u = (float)(time - since);
            bool tracking = does == Does.Track, locked = does == Does.Lock;
            if (ring != null)
            {
                bool shown = tracking || locked || does == Does.Recover && u < T.LiftT;
                if (ring.gameObject.activeSelf != shown) ring.gameObject.SetActive(shown);
                if (shown) ring.localPosition = ringAt + Vector3.up * .03f;
                if (dust != null) dust.enabled = tracking;
                if (danger != null) danger.enabled = !tracking;
            }
            if (trunk == null || stretch == null) return;
            // The trunk's root to a point in the frame, in the elephant's own frame.
            Vector3 Toward(Vector3 framePoint, out float reachTo)
            {
                Vector3 d = transform.InverseTransformPoint(transform.parent.TransformPoint(framePoint)) - trunk.localPosition;
                reachTo = Mathf.Max(1f, d.magnitude);
                return d / reachTo;
            }
            Vector3 down = Toward(ringAt + Vector3.up * .3f, out float reach), dir;
            float length;
            switch (does)
            {
                case Does.Track:
                {
                    float k = T.Ease(u / (T.TrackT * .6f));
                    dir = Vector3.Slerp(Hang.normalized, Raised.normalized, k);
                    length = Mathf.Lerp(HangLength, RaisedLength, k);
                    break;
                }
                case Does.Lock:
                {
                    // Reaching out and down to the ring the whole lock, its tip there as it closes (the grab).
                    float k = T.Ease(u / T.LockT);
                    dir = Vector3.Slerp(Raised.normalized, down, k);
                    length = Mathf.Lerp(RaisedLength, reach, k);
                    break;
                }
                case Does.Recover:
                {
                    if (u < T.LiftT)
                    {
                        // Lifting: the tip goes up with whoever it holds.
                        float h = .3f + T.LiftH * Mathf.Sin(Mathf.PI * .5f * u / T.LiftT);
                        dir = Toward(ringAt + Vector3.up * h, out length);
                        break;
                    }
                    // The toss: a flick back west, then the trunk hangs again.
                    Vector3 top = Toward(ringAt + Vector3.up * (.3f + T.LiftH), out float topLength);
                    Vector3 flick = Toward(ringAt + Vector3.left * 1.5f + Vector3.up * (1.2f + T.LiftH), out float flickLength);
                    float f = T.Ease((u - T.LiftT) / .25f), k = T.Ease((u - T.LiftT - .25f) / (T.RecoverT - T.LiftT - .25f));
                    dir = Vector3.Slerp(Vector3.Slerp(top, flick, f), Hang.normalized, k);
                    length = Mathf.Lerp(Mathf.Lerp(topLength, flickLength, f), HangLength, k);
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

        // Edit mode only (the validation's pictures): as if hunting `ago` seconds into `what`, its ring at `ringPoint`.
        public void PretendForPicture(Does what, Vector3 ringPoint, float ago, double time)
        {
            if (Application.isPlaying) return;
            does = what;
            ringAt = Clamp(ringPoint);
            since = time - ago;
            live = true;
            yawNow = what == Does.Idle ? T.RestYaw(index) + T.Sway(index, time) : T.YawOf(ringAt - Spot);
            if (what == Does.Recover && ago > T.LiftT)
                yawNow = Mathf.LerpAngle(yawNow, T.RestYaw(index), T.Ease((ago - T.LiftT) / (T.RecoverT - T.LiftT)));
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
                float apex = parent.TransformPoint(T.RooLand(index) + Vector3.up * (T.RooOver + (T.L2 - T.L1) * .5f + .6f)).y;
                float clear = Mathf.Max(.5f, apex - Mathf.Max(from.y, to.y));
                rider.Launch(LaunchPad.ArcVelocity(from, to, clear, -Physics.gravity.y));
                Carried++;
                Thrown?.Invoke(from);
            }
            seat.Clear();
        }
    }

    // ④ A giraffe's neck: a beam from its withers (its back, a floor, runs from the north-east tier's edge to them) across
    // the rest of the pen to the beach's trough, eating, raised NeckUpDeg while it chews. This object is the withers' pivot,
    // turned to face along the neck (+z, a little down to the trough); the neck's top runs from the withers to the trough
    // when down. The ears and the head are pictures under it.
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
    // others, facing whoever comes from the giraffes (+x) with its claws. Whoever its body or claws meet is pinched and
    // thrown into the pond, inward of the bridge's beach end, once in PinchAgain.
    public sealed class BeachCrab : RampartMover
    {
        [SerializeField] int index;

        readonly Dictionary<ILaunchable, double> pinched = new Dictionary<ILaunchable, double>();

        public int Index => index;
        public int Pinched { get; private set; }
        // its time on the shared clock (what its file moves by; its clips are sampled at it)
        public double Clock => ObstacleClock.Now + phase;
        // where whoever it pinches is thrown: the pond's water past the file
        public Vector3 ThrowTo => transform.parent.TransformPoint(T.P(T.PinchB, T.PinchR, T.PoolWater + .2f));

        public void Configure(int k) => index = k;

        // the box it pinches in (its frame's turn): from its back to its claws' tips (+x), its width along the file
        public void PinchBox(out Vector3 centre, out Vector3 half)
        {
            centre = transform.TransformPoint(new Vector3((T.CrabReach - T.CrabDepth * .5f) * .5f, T.CrabH * .5f, 0f));
            half = new Vector3((T.CrabReach + T.CrabDepth * .5f) * .5f + .2f, T.CrabH * .5f + .25f, T.CrabW * .5f + .15f);
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(0f, 0f, T.CrabShift(time));
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = Clock;
            PinchBox(out var centre, out var half);
            foreach (var one in MenagerieReach.Launchables(centre, half, transform.rotation))
            {
                if (pinched.TryGetValue(one, out double at) && now - at < T.PinchAgain) continue;
                pinched[one] = now;
                Vector3 from = one.LaunchFrom, to = ThrowTo;
                one.Launch(LaunchPad.ArcVelocity(from, to, T.PinchClear, -Physics.gravity.y));
                Pinched++;
            }
        }
    }

    // ⑤ A crocodile in the pond beside the bridge (never on it): on the shared clock it swims its loop (T.Croc). When
    // someone is on the deck within SnapR it leaves the loop: it glides to the deck's edge level with them and turns to
    // them (Track, its ring rippling under them), rears with the ring red (Lock), lunges its front half onto the planks
    // and bites the ring (Bite: whoever is in it is thrown a little out into the water on its side - the pond ends their
    // run), slides back under with them (Recover, DragT) and swims back to where its loop is by now. Its pose while it
    // hunts is its own (as the elephants' turns): every PC hunts from the pawns it sees; the PC that simulates the
    // characters judges the bite. No collider: nothing of it is ever in the way on the deck.
    public sealed class BridgeCrocodile : RampartMover, IMenageriePicture
    {
        public enum Does { Idle, Track, Lock, Bite, Recover }

        [SerializeField] int index;
        [SerializeField] Vector3 reference;
        [SerializeField] Transform head, jaw, ring;
        [SerializeField] Renderer ripple, danger;

        readonly List<ILaunchable> near = new List<ILaunchable>();
        Does does;
        double since;
        ILaunchable target;
        Vector3 ringAt, at;
        float yawNow, pitchNow;
        bool live;

        public int Index => index;
        public Does Doing => does;
        public Vector3 RingAt => ringAt;
        public bool OnItsLoop => !live || does == Does.Idle;
        // read by CrocodileMotion: its clock, when its present stage began (on that clock), its pitch now (degrees)
        public double Clock => ObstacleClock.Now + phase;
        public double Since => since;
        public float Pitch => pitchNow;
        public int Snaps { get; private set; }
        public int Thrown { get; private set; }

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

        float Side => T.CrocSide(index);

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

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
            turn = Quaternion.Euler(pitchNow, yawNow, 0f);
        }

        // At the deck's edge level with the ring, its root in the water (Track and Lock), and up on the planks (the bite).
        Vector3 EdgeBy(Vector3 ringPoint, float off)
        {
            var b = T.BridgeLocal(ringPoint);
            var p = T.BridgeAt(b.x, Side * off);
            return p;
        }

        ILaunchable Nearest()
        {
            var parent = transform.parent;
            Vector3 centre = parent.TransformPoint(Flat(at) + Vector3.up * (T.L2 + 1f)), half = new Vector3(T.SnapR, 1.6f, T.SnapR);
            ILaunchable best = null;
            float bestD = float.MaxValue;
            foreach (var one in MenagerieReach.Launchables(centre, half, parent.rotation))
            {
                Vector3 p = parent.InverseTransformPoint(one.LaunchFrom);
                float d = Flat(p - at).magnitude;
                if (!T.OnBridge(p) || d > T.SnapR || d >= bestD) continue;
                best = one;
                bestD = d;
            }
            return best;
        }

        // The pose it moves toward at `now` (its loop when idle), and how fast it may get there.
        void Aim(double now, float u, out Vector3 to, out float yaw, out float pitch, out float speed)
        {
            switch (does)
            {
                case Does.Track:
                    to = EdgeBy(ringAt, T.CrocLane0 - .2f); to.y = T.CrocFloat + .1f;
                    yaw = T.YawOf(ringAt - to); pitch = 0f; speed = 4f;
                    return;
                case Does.Lock:
                    to = EdgeBy(ringAt, T.BridgeW * .5f + 2.1f); to.y = T.PoolWater - .1f;
                    yaw = T.YawOf(ringAt - to); pitch = -14f; speed = 3f;
                    return;
                case Does.Bite:
                {
                    // Its snout on the ring: its root just off the edge, its front half on the planks.
                    Vector3 from = EdgeBy(ringAt, T.BridgeW * .5f + 2.1f), dir = Flat(ringAt - from).normalized;
                    to = ringAt - dir * (T.CrocSnout + .2f); to.y = T.L2 - .45f;
                    yaw = T.YawOf(dir); pitch = -12f; speed = 12f;
                    return;
                }
                case Does.Recover:
                    if (u < T.DragT)
                    {
                        to = EdgeBy(ringAt, T.BridgeW * .5f + T.DragOut); to.y = T.CrocFloat - .5f;
                        yaw = yawNow; pitch = 10f; speed = 7f;
                        return;
                    }
                    break;
            }
            to = T.Croc(index, now, out yaw);
            pitch = 0f;
            speed = does == Does.Recover ? 2.5f : 6f;
        }

        protected override void FixedUpdate()
        {
            double now = ObstacleClock.Now + phase;
            if (!live)
            {
                live = true;
                at = T.Croc(index, now, out yawNow);
                pitchNow = 0f;
                since = now;
            }
            Hunt(now);
            Aim(now, (float)(now - since), out var to, out float yaw, out float pitch, out float speed);
            float dt = Time.fixedDeltaTime;
            at = Vector3.MoveTowards(at, to, speed * dt);
            yawNow = Mathf.MoveTowardsAngle(yawNow, yaw, 400f * dt);
            pitchNow = Mathf.MoveTowards(pitchNow, pitch, 120f * dt);
            base.FixedUpdate();
        }

        void Hunt(double now)
        {
            var parent = transform.parent;
            float u = (float)(now - since);
            switch (does)
            {
                case Does.Idle:
                {
                    var one = Nearest();
                    if (one == null) return;
                    target = one;
                    ringAt = T.CrocRing(parent.InverseTransformPoint(one.LaunchFrom), Side);
                    does = Does.Track;
                    since = now;
                    Snaps++;
                    return;
                }
                case Does.Track:
                    if (!Gone(target)) ringAt = T.CrocRing(parent.InverseTransformPoint(target.LaunchFrom), Side);
                    if (u < T.SnapTrack) return;
                    does = Does.Lock;
                    since = now;
                    return;
                case Does.Lock:
                    if (u < T.SnapLock) return;
                    does = Does.Bite;
                    since = now;
                    return;
                case Does.Bite:
                    if (u < T.LungeT) return;
                    if (ObstacleClock.Authority) Bite();
                    does = Does.Recover;
                    since = now;
                    target = null;
                    return;
                default:
                    if (u < T.SnapRecover) return;
                    // Back on its loop once it has caught up with it.
                    var loop = T.Croc(index, now, out _);
                    if ((loop - at).magnitude > .15f && u < T.SnapRecover + 4f) return;
                    does = Does.Idle;
                    since = now;
                    return;
            }
        }

        void Bite()
        {
            var parent = transform.parent;
            Vector3 centre = parent.TransformPoint(ringAt + Vector3.up * .5f), half = new Vector3(T.SnapHitR, 1.2f, T.SnapHitR);
            near.Clear();
            near.AddRange(MenagerieReach.Launchables(centre, half, parent.rotation));
            Vector3 drop = parent.TransformPoint(T.CrocDrop(ringAt, Side));
            foreach (var one in near)
            {
                Vector3 from = one.LaunchFrom, p = parent.InverseTransformPoint(from);
                if (Flat(p - ringAt).magnitude > T.SnapHitR || p.y > T.L2 + T.SnapHigh || p.y < T.L2 - .5f) continue;
                one.Launch(LaunchPad.ArcVelocity(from, drop, T.SnapClear, -Physics.gravity.y));
                Thrown++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            float u = (float)(time - since);
            bool tracking = does == Does.Track, locked = does == Does.Lock || does == Does.Bite;
            if (ring != null)
            {
                bool shown = tracking || locked || does == Does.Recover && u < .25f;
                if (ring.gameObject.activeSelf != shown) ring.gameObject.SetActive(shown);
                if (shown) ring.localPosition = ringAt + Vector3.up * .03f;
                if (ripple != null) ripple.enabled = tracking;
                if (danger != null) danger.enabled = !tracking;
            }
            // The jaws open as it rears and shut on the bite; shut while it drags and swims.
            float open = tracking ? .3f * T.Ease(u / T.SnapTrack) : does == Does.Lock ? Mathf.Lerp(.3f, 1f, T.Ease(u / T.SnapLock)) : does == Does.Bite ? 1f - T.Ease(u / T.LungeT) : 0f;
            if (head != null) head.localRotation = Quaternion.identity;
            if (jaw != null) jaw.localRotation = Quaternion.Euler(-38f * open, 0f, 0f);
        }

        // Edit mode only (the validation's pictures): as if `what` at its end, its ring at `ringPoint` (a deck point).
        public void PretendForPicture(Does what, Vector3 ringPoint, float ago, double time)
        {
            if (Application.isPlaying) return;
            does = what;
            since = time - ago;
            if (what == Does.Idle) { live = false; return; }
            live = true;
            ringAt = T.CrocRing(ringPoint, Side);
            Aim(time, ago, out at, out yawNow, out pitchNow, out _);
            Preview(time);
        }
    }
}
