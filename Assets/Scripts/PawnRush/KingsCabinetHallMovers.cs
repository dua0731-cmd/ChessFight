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

    // ② The pinch rollers and the punch's cam turn on the clock (pictures; the rollers' colliders stand still).
    public sealed class BeltRollers : MonoBehaviour
    {
        [SerializeField] Transform[] rollers = new Transform[0];

        public void Configure(Transform[] rollerPictures) => rollers = rollerPictures;

        void LateUpdate()
        {
            float a = (float)T.Mod(ObstacleClock.Now * 240.0, 360.0);
            foreach (var r in rollers)
                if (r != null) r.localRotation = Quaternion.Euler(-a, 0f, 0f);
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
            offset = Vector3.zero;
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

    // ⑧ The pneumatic tubes' works: whoever walks into a mouth is blown along its glass tube into the sorting box in the
    //    air; the box blows them on by the mouth they came in at - the round's one right mouth to the King's room, the
    //    other two to the reject balcony on the tower's waist. Which mouth is right comes from the round's seed (the same
    //    on every PC, for the whole round); only the PC that simulates the characters throws them.
    public sealed class TubeWorks : MonoBehaviour, ISectionPart
    {
        [SerializeField] Vector3[] mouths = new Vector3[0];   // each mouth's middle on the floor (the cabinet's frame)
        [SerializeField] float[] mouthYaw = new float[0];

        int right = 1;
        readonly Dictionary<ILaunchable, int> pending = new Dictionary<ILaunchable, int>();
        readonly Dictionary<ILaunchable, float> sentAt = new Dictionary<ILaunchable, float>();
        readonly List<ILaunchable> stale = new List<ILaunchable>();

        public int Right => right;
        public int ToKing { get; private set; }
        public int ToReject { get; private set; }

        public void Configure(Vector3[] mouthMiddles, float[] yaws)
        {
            mouths = mouthMiddles;
            mouthYaw = yaws;
        }

        public void OnSection(PawnRushSection section)
        {
            if (mouths.Length == 0) return;
            var rng = new SeededRandom(SeededSchedule.Hash(section.Seed, H.TubeSalt));
            right = (int)(rng.NextUInt() % (uint)mouths.Length);
            pending.Clear();
            sentAt.Clear();
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority || mouths.Length == 0) return;
            float now = Time.time, gravity = -Physics.gravity.y;
            var frame = transform;
            Vector3 box = frame.TransformPoint(H.Manifold);
            // Into a mouth: to the sorting box.
            for (int m = 0; m < mouths.Length; m++)
            {
                var turn = frame.rotation * Quaternion.Euler(0f, m < mouthYaw.Length ? mouthYaw[m] : 0f, 0f);
                Vector3 centre = frame.TransformPoint(mouths[m] + Vector3.up * (H.MouthH * .5f));
                Vector3 half = new Vector3(H.MouthW * .5f, H.MouthH * .5f, H.MouthD * .5f);
                foreach (var who in CabinetReach.Launchables(centre, half, turn))
                {
                    if (sentAt.TryGetValue(who, out float at) && now - at < H.MouthRest) continue;
                    sentAt[who] = now;
                    pending[who] = m;
                    who.Launch(LaunchPad.ArcVelocity(who.LaunchFrom, box, H.ToManifoldClear, gravity));
                }
            }
            // At the sorting box: on, by the mouth they came in at.
            foreach (var who in CabinetReach.Launchables(box, Vector3.one * H.ManifoldHalf, frame.rotation))
            {
                if (!pending.TryGetValue(who, out int m)) continue;
                pending.Remove(who);
                bool king = m == right;
                Vector3 to = frame.TransformPoint(king ? H.KingLand : H.RejectLand);
                who.Launch(LaunchPad.ArcVelocity(who.LaunchFrom, to, king ? H.ToKingClear : H.ToRejectClear, gravity));
                if (king) ToKing++;
                else ToReject++;
            }
            // Forget whoever never reached the box (knocked off the way) and the old entries.
            stale.Clear();
            foreach (var kv in sentAt)
                if (now - kv.Value > H.MouthRest + 2f) stale.Add(kv.Key);
            foreach (var who in stale)
            {
                sentAt.Remove(who);
                pending.Remove(who);
            }
        }
    }
}
