using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;
using H = ChessFight.PawnRush.KingsCabinetHall;
using T = ChessFight.PawnRush.KingsCabinetTimes;

namespace ChessFight.PawnRush
{
    // The round registry hall's machines (KingsCabinetHall: option A of the 12-20 redesign, grey box). Every pose is a pure
    // function of the shared obstacle clock (the numbers and clocks are KingsCabinetHall's); what a machine does to a pawn
    // (a throw, a knock) is done only on the PC that simulates the characters (ObstacleClock.Authority). The works that
    // are not bodies (FilingBank, TubeWorks, BeltRollers) sit at the cabinet frame's origin, unturned: their own frame is
    // the cabinet's.

    // ① One rolling shelf of a bank: this body (its collider and its handwheel are children), built where it stands while
    //    the aisle is east of it; it rolls ShelfGap east while the aisle passes to its west.
    public sealed class FilingShelf : RampartMover
    {
        [SerializeField] int bank, index;
        [SerializeField] Transform wheel;

        public int Bank => bank;
        public int Index => index;

        public void Configure(int bankIndex, int shelf, Transform handwheel)
        {
            bank = bankIndex;
            index = shelf;
            wheel = handwheel;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(H.ShelfOffset(bank, index, time), 0f, 0f);
            turn = Quaternion.identity;
        }

        void LateUpdate() => PoseWheel(ObstacleClock.Now + phase);

        // The handwheel turns through the cue and the roll on the shelves that are about to move: the only warning.
        public void PoseWheel(double time)
        {
            if (wheel == null) return;
            float u = H.ShelfU(bank, time);
            bool turning = u >= H.ShelfHold && H.ShelfMoves(bank, index, H.ShelfStep(bank, time));
            float spin = turning ? (u - H.ShelfHold) / (H.ShelfCue + H.ShelfMove) * 720f : 0f;
            wheel.localRotation = Quaternion.Euler(0f, 0f, spin);
        }
    }

    // ① A bank's works: while the shelves roll, whoever is in the aisle that is closing is thrown back south, over the
    //    shelves, once a roll.
    public sealed class FilingBank : MonoBehaviour
    {
        [SerializeField] int bank;

        readonly HashSet<ILaunchable> thrown = new HashSet<ILaunchable>();
        long thrownStep = long.MinValue;

        public int Thrown { get; private set; }

        public void Configure(int bankIndex) => bank = bankIndex;

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            if (!H.Rolling(bank, now)) return;
            long n = H.ShelfStep(bank, now);
            int from = H.GapOf(bank, n), to = H.GapOf(bank, n + 1);
            if (from == to) return;
            if (n != thrownStep) { thrown.Clear(); thrownStep = n; }
            var frame = transform;
            float z0 = H.BankZ0[bank], gravity = -Physics.gravity.y;
            Vector3 centre = frame.TransformPoint(new Vector3(H.GapX(from) + H.ShelfGap * .5f, H.ShelfH * .5f, z0 + H.BankD * .5f));
            Vector3 half = new Vector3(H.ShelfGap * .5f + .1f, H.ShelfH * .5f, H.BankD * .5f + .2f);
            foreach (var who in CabinetReach.Launchables(centre, half, frame.rotation))
            {
                if (!thrown.Add(who)) continue;
                Vector3 at = who.LaunchFrom, local = frame.InverseTransformPoint(at);
                Vector3 land = frame.TransformPoint(new Vector3(Mathf.Clamp(local.x, H.BankX0 + 1f, H.BankX1 - 1f), 0f, H.BounceZ[bank]));
                float apex = frame.TransformPoint(new Vector3(0f, H.BounceClear, 0f)).y;
                who.Launch(LaunchPad.ArcVelocity(at, land, Mathf.Max(.2f, apex - Mathf.Max(at.y, land.y)), gravity));
                Thrown++;
            }
        }
    }

    // ② The date punch over the intake belt: this body (its head a child) drops on the clock and throws whoever is under
    //    it back down the belt (once a stroke). Built at its top, unturned in the cabinet's frame: it moves straight down.
    public sealed class BeltPress : RampartMover
    {
        [SerializeField] Vector3 under, underHalf;   // the space under the head at its top (the parent's frame)

        readonly HashSet<ImportedObstacleActor> knocked = new HashSet<ImportedObstacleActor>();
        long knockedRound = long.MinValue;

        public int Knocked { get; private set; }

        public void Configure(Vector3 underMiddle, Vector3 underHalfSize)
        {
            under = underMiddle;
            underHalf = underHalfSize;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(0f, H.PressGap(time) - H.PressHigh, 0f);
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            if (!H.PressDown(now)) return;
            long round = H.PressRound(now);
            if (round != knockedRound) { knocked.Clear(); knockedRound = round; }
            var parent = transform.parent;
            foreach (var actor in CabinetReach.Actors(parent.TransformPoint(under), underHalf, parent.rotation))
            {
                if (!actor.CanReceiveObstacle || !knocked.Add(actor)) continue;
                actor.AddObstacleHit(parent.TransformDirection(new Vector3(0f, 1.5f, -H.PressPush)), H.PressKnock);
                Knocked++;
            }
        }
    }

    // ② The pinch rollers turn on the clock (pictures; the rollers' colliders stand still), their south faces rolling up
    //    and back. Whoever comes at a roller standing (not diving, not down) is thrown back down the belt; a dive goes
    //    under. (12-21: a walking ragdoll squeezed under 0.61 m like a dive, so height alone could not part them.)
    public sealed class BeltRollers : MonoBehaviour
    {
        [SerializeField] Transform[] rollers = new Transform[0];

        readonly Dictionary<ILaunchable, float> thrownAt = new Dictionary<ILaunchable, float>();

        public int Thrown { get; private set; }

        public void Configure(Transform[] rollerPictures) => rollers = rollerPictures;

        void LateUpdate()
        {
            float a = (float)T.Mod(ObstacleClock.Now * 240.0, 360.0);
            foreach (var r in rollers)
                if (r != null) r.localRotation = Quaternion.Euler(a, 0f, 0f);
        }

        // The space RollerReach deep in front of roller k's south face, from the belt up to the roller's top (the cabinet's
        // frame). Under the roller itself nobody is thrown: who got under it lying is carried through by the belt.
        public static Vector3 FrontMiddle(int k)
        {
            float along = H.RollerAlong[k] - H.RollerD * .5f - H.RollerReach * .5f;
            return H.BeltAt(along) + H.BeltNormal * ((H.RollerGap + H.RollerD) * .5f);
        }
        public static Vector3 FrontHalf => new Vector3(H.BeltHalf, (H.RollerGap + H.RollerD) * .5f, H.RollerReach * .5f);

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            float now = Time.time;
            Quaternion turn = transform.rotation * Quaternion.LookRotation(H.BeltDir, H.BeltNormal);
            Vector3 back = transform.TransformDirection(-H.BeltDir * H.RollerKick + H.BeltNormal * H.RollerLift);
            for (int k = 0; k < H.RollerAlong.Length; k++)
                foreach (var who in CabinetReach.Launchables(transform.TransformPoint(FrontMiddle(k)), FrontHalf, turn))
                {
                    var pawn = who as IMiniGamePawn ?? (who as Component)?.GetComponentInParent<IMiniGamePawn>();
                    if (pawn != null && (pawn.Diving || pawn.Down)) continue;
                    if (thrownAt.TryGetValue(who, out float at) && now - at < H.RollerRest) continue;
                    thrownAt[who] = now;
                    who.Launch(back);
                    Thrown++;
                }
        }
    }

    // ③ One abacus rod's three beads: this body (the beads are its children) slides along the rod on the clock.
    public sealed class AbacusRod : RampartMover
    {
        [SerializeField] int rod;

        public int Rod => rod;

        public void Configure(int k) => rod = k;

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(H.BeadShift(rod, time), 0f, 0f);
            turn = Quaternion.identity;
        }
    }

    // ④ One flap of the number board: this body is its hinge on the board's face (the flap reaches south of it); it
    //    hangs down against the face and swings up level when its turn of the number comes, then drops again.
    public sealed class BoardFlap : RampartMover
    {
        [SerializeField] int flap;

        public int Flap => flap;

        public void Configure(int k) => flap = k;

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(0f, 0f, H.FlapIn * (1f - H.FlapDrawn(flap, time)));   // into its slot (+z: into the board)
            turn = Quaternion.Euler(-90f * (1f - H.FlapShown(flap, time)), 0f, 0f);
        }
    }

    // ⑤ A rolling library ladder: this body is the hall's middle (its pivot) and the ladder a child against its stage's
    //    riser; it turns about the middle, so the ladder rolls along the wall. Built at the stage's start.
    public sealed class RollingLadder : RampartMover
    {
        [SerializeField] int stage;

        public int Stage => stage;

        public void Configure(int k) => stage = k;

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = Vector3.zero;
            turn = Quaternion.Euler(0f, H.LadderCw(stage, time) - (H.StageCw[stage] + H.LadderFrom), 0f);
        }
    }

    // ⑥ A cash carrier on its wire: this body (the handle, grab only, is a child) waits at the gallery, fires along the
    //    wire, stops over the tower's landing and throws whoever hangs on it onto the waist (once a run), and runs back.
    //    Built at the gallery end, unturned in the cabinet's frame. The spring lever at the gallery is a picture it poses.
    public sealed class CashCarrier : RampartMover
    {
        [SerializeField] int wire;
        [SerializeField] Transform handle, lever;

        Rigidbody body;
        long thrownRound = long.MinValue;

        public int Wire => wire;
        public int Riders { get; private set; }
        public int Thrown { get; private set; }
        public Rigidbody Body => body != null ? body : GetComponent<Rigidbody>();

        public void Configure(int i, Transform handleCollider, Transform leverPicture)
        {
            wire = i;
            handle = handleCollider;
            lever = leverPicture;
        }

        protected override void Awake()
        {
            base.Awake();
            body = GetComponent<Rigidbody>();
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(H.CarrierX(wire, time) - H.CarrierFrom, 0f, 0f);
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority || body == null || handle == null) return;
            double now = ObstacleClock.Now + phase;
            bool throws = H.CarrierThrows(wire, now);
            long round = H.CarrierRound(wire, now);
            Riders = 0;
            var parent = transform.parent;
            float gravity = -Physics.gravity.y;
            foreach (var driver in YardKit.CharactersNear(handle.position, H.HandleReach))
            {
                if (YardKit.GripOn(driver, body) == null) continue;
                Riders++;
                if (!throws || round == thrownRound) continue;
                var who = (driver as Component)?.GetComponentInParent<ILaunchable>();
                if (who == null) continue;
                Vector3 to = parent.TransformPoint(new Vector3(H.CarrierLandX, H.WaistY, H.WireZ[wire]));
                who.Launch(LaunchPad.ArcVelocity(who.LaunchFrom, to, H.CarrierClear, gravity));
                Thrown++;
            }
            if (throws) thrownRound = round;
        }

        void LateUpdate() => PoseLever(ObstacleClock.Now + phase);

        public void PoseLever(double time)
        {
            if (lever != null) lever.localRotation = Quaternion.Euler(0f, 0f, -50f * H.CarrierLever(wire, time));
        }
    }

    // ⑦ One paternoster cabin: this body (floor, back, sides and roof are its children) goes round the chain's slots on
    //    the clock. Built at its own slot.
    public sealed class PaternosterCabin : RampartMover
    {
        [SerializeField] int cabin;

        public int Index => cabin;

        public void Configure(int i) => cabin = i;

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            Vector2 now = H.Cabin(cabin, time), home = H.PaterSlot(cabin);
            offset = new Vector3(0f, now.x - home.x, now.y - home.y);
            turn = Quaternion.identity;
        }
    }

    // ⑧ The pneumatic tubes' works: whoever walks into a mouth is carried inside its glass tube into the sorting box in the
    //    air, waits there SortPause, and is carried on by the mouth they came in at - the round's one right mouth along the
    //    tube into the King's room, the other two along the tube down to the reject balcony on the tower's waist - and let
    //    go at the outlet. The rider's hips follow the tube's middle (ICarriable: the pawn's outer flight), so the pawn is
    //    seen inside the glass all the way (12-21, the user: "캐릭터가 진짜 기송관을 타고 이동하는 것처럼"). Which mouth is
    //    right comes from the round's seed (the same on every PC, for the whole round); only the PC that simulates the
    //    characters carries them. A character that cannot be carried (not ICarriable) is steered along by launches.
    public sealed class TubeWorks : MonoBehaviour, ISectionPart
    {
        [SerializeField] Vector3[] mouths = new Vector3[0];   // each mouth's middle on the floor (the cabinet's frame)
        [SerializeField] float[] mouthYaw = new float[0];

        sealed class Ride
        {
            public ILaunchable who;
            public ICarriable carry;
            public int mouth, leg;              // leg 0 in to the box, 1 waiting in it, 2 out of it
            public Vector3[] way;               // the cabinet's frame
            public float[] along;
            public float s, wait, off;
            public bool king;
        }

        int right = 1;
        Vector3[][] tubeIn;
        Vector3[] toKing, toReject;
        readonly List<Ride> rides = new List<Ride>();
        readonly Dictionary<ILaunchable, float> doneAt = new Dictionary<ILaunchable, float>();
        readonly List<ILaunchable> stale = new List<ILaunchable>();

        public int Right => right;
        public int Riding => rides.Count;
        public int ToKing { get; private set; }
        public int ToReject { get; private set; }

        public void Configure(Vector3[] mouthMiddles, float[] yaws)
        {
            mouths = mouthMiddles;
            mouthYaw = yaws;
        }

        void Awake()
        {
            tubeIn = new Vector3[H.MouthCw.Length][];
            for (int m = 0; m < tubeIn.Length; m++) tubeIn[m] = H.TubeIn(m);
            toKing = H.TubeToKing();
            toReject = H.TubeToReject();
        }

        public void OnSection(PawnRushSection section)
        {
            if (mouths.Length == 0) return;
            var rng = new SeededRandom(SeededSchedule.Hash(section.Seed, H.TubeSalt));
            right = (int)(rng.NextUInt() % (uint)mouths.Length);
            doneAt.Clear();
        }

        static float[] Along(Vector3[] way)
        {
            var along = new float[way.Length];
            for (int i = 1; i < way.Length; i++) along[i] = along[i - 1] + (way[i] - way[i - 1]).magnitude;
            return along;
        }

        // The point s metres along the way and its direction there.
        static Vector3 At(Ride r, float s, out Vector3 dir)
        {
            var way = r.way;
            int i = 1;
            while (i < way.Length - 1 && r.along[i] < s) i++;
            Vector3 a = way[i - 1], b = way[i];
            float len = Mathf.Max(1e-4f, r.along[i] - r.along[i - 1]);
            dir = (b - a) / len;
            return Vector3.Lerp(a, b, Mathf.Clamp01((s - r.along[i - 1]) / len));
        }

        static Vector3[] From(Vector3 start, Vector3[] way)
        {
            var all = new Vector3[way.Length + 1];
            all[0] = start;
            way.CopyTo(all, 1);
            return all;
        }

        bool IsRiding(ILaunchable who)
        {
            foreach (var r in rides)
                if (r.who == who) return true;
            return false;
        }

        Vector3 Hips(Ride r) => r.carry != null ? r.carry.HipsPosition : r.who.LaunchFrom + Vector3.up * H.HipsUp;

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority || mouths.Length == 0 || tubeIn == null) return;
            float now = Time.time, dt = Time.fixedDeltaTime;
            var frame = transform;
            // Into a mouth: in to the box.
            for (int m = 0; m < mouths.Length && m < tubeIn.Length; m++)
            {
                var turn = frame.rotation * Quaternion.Euler(0f, m < mouthYaw.Length ? mouthYaw[m] : 0f, 0f);
                Vector3 centre = frame.TransformPoint(mouths[m] + Vector3.up * (H.MouthH * .5f));
                Vector3 half = new Vector3(H.MouthW * .5f, H.MouthH * .5f, H.MouthD * .5f);
                foreach (var who in CabinetReach.Launchables(centre, half, turn))
                {
                    if (IsRiding(who) || doneAt.TryGetValue(who, out float at) && now - at < H.MouthRest) continue;
                    var ride = new Ride { who = who, carry = who as ICarriable, mouth = m };
                    if (ride.carry == null) ride.carry = (who as Component)?.GetComponentInParent<ICarriable>();
                    ride.way = From(frame.InverseTransformPoint(Hips(ride)), tubeIn[m]);
                    ride.along = Along(ride.way);
                    rides.Add(ride);
                }
            }
            // Along the tubes.
            for (int i = rides.Count - 1; i >= 0; i--)
            {
                var r = rides[i];
                if (r.who == null || r.who is Object o && o == null)
                {
                    rides.RemoveAt(i);
                    continue;
                }
                Vector3 target, velocity = Vector3.zero;
                if (r.leg == 1)
                {
                    r.wait -= dt;
                    target = H.SorterHips;
                    if (r.wait <= 0f)
                    {
                        r.leg = 2;
                        r.king = r.mouth == right;
                        r.way = r.king ? toKing : toReject;
                        r.along = Along(r.way);
                        r.s = 0f;
                    }
                }
                else
                {
                    r.s += H.TubeSpeed * dt;
                    float end = r.along[r.along.Length - 1];
                    if (r.s >= end)
                    {
                        if (r.leg == 0)
                        {
                            r.leg = 1;
                            r.wait = H.SortPause;
                            target = H.SorterHips;
                        }
                        else
                        {
                            Release(r, frame.TransformDirection(r.king ? H.KingOut : H.RejectOut), now);
                            if (r.king) ToKing++;
                            else ToReject++;
                            rides.RemoveAt(i);
                            continue;
                        }
                    }
                    else
                    {
                        target = At(r, r.s, out Vector3 dir);
                        velocity = dir * H.TubeSpeed;
                    }
                }
                Vector3 want = frame.TransformPoint(target), wantVel = frame.TransformDirection(velocity);
                Vector3 hips = Hips(r);
                // Caught on something far off the tube's middle for a while: let go (it falls where it is).
                r.off = (want - hips).sqrMagnitude > 2.5f * 2.5f ? r.off + dt : 0f;
                if (r.off > .6f)
                {
                    Release(r, wantVel * .3f, now);
                    rides.RemoveAt(i);
                    continue;
                }
                if (r.carry != null) r.carry.CarryTo(want, wantVel, H.TubeGain);
                else r.who.Launch(Vector3.ClampMagnitude(wantVel + (want - hips) * 8f, 20f) - Physics.gravity * dt);
            }
            // Forget the old let-go times.
            stale.Clear();
            foreach (var kv in doneAt)
                if (now - kv.Value > H.MouthRest + 2f) stale.Add(kv.Key);
            foreach (var who in stale) doneAt.Remove(who);
        }

        void Release(Ride r, Vector3 velocity, float now)
        {
            if (r.carry != null) r.carry.EndCarry(velocity);
            else r.who.Launch(velocity);
            doneAt[r.who] = now;
        }
    }
}
