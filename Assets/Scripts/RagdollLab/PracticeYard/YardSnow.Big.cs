using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The big snowballs and the snowmen (R1159 ②; user 12-24: "눈사람도 만들고", 12-25: "눈싸움이랑 눈사람 만들기는 계속 진행해도 될 것
    /// 같아 ... 너 알아서 더 재밌게 해줘"). The right button held on as a ball is packed heaps up a big one in front of the pawn; held
    /// on, it is rolled, and grows by the snow it goes over, the slower the larger it is, but without an end (SnowRules.Grown;
    /// R1159 ③, user 12-25: "커지는 속도가 느려지긴 하지만 계속 커질 수 있게"). Pushed against another one it goes up on it, as large as it
    /// was rolled, up to three on each other; from two up it is a snowman, with a face and its maker's hat (YardSnow.BigLook.cs).
    ///   There is more to do with them than look at them. A click sends the ball that is being rolled off along the floor: whoever
    ///   it runs into goes over, and a snowman bursts. A snowman hit by a snowball throws one back at whoever threw it, and after a
    ///   few its head comes off, a loose ball again to put back. Diving into one, riding or flying into one goes right through it.
    ///   One that has grown large enough takes in whoever it meets, and rolls them along (YardSnow.Bury.cs).
    ///   On the PC that simulates the yard a loose ball is a body of the physics', a snowman stands where it is; every other PC is
    ///   told where they all are (YardNet, YardWire.Big) and works out from what changed what to show of it.
    /// </summary>
    public sealed partial class YardSnow
    {
        /// <summary>So many of them at once (a head that came off may be one more).</summary>
        const int MostBig = 9;
        /// <summary>From the pawn's middle to the skin of the ball it rolls (m); to one it can take hold of, and until it has lost
        /// it; and how far to the side that one may lie (the cosine).</summary>
        const float Apart = 0.34f, TakeReach = 0.62f, KeepReach = 1.1f, TakeSide = 0.35f;
        /// <summary>A large one is higher than its roller: that one stands in under it, its mittens on the skin so high over the
        /// floor, unless its brow, so high, is within so much of it first (m).</summary>
        const float HandsHigh = 0.5f, BrowHigh = 0.82f, BrowApart = 0.28f;
        /// <summary>The ball before the pawn: how fast it goes at most to be where it should (m/s), how hard it is pushed (m/s2), and
        /// how much of what is missing it makes good in a second.</summary>
        const float RollFast = 4.5f, RollPush = 45f, RollPull = 9f;
        /// <summary>And held down on what it lies on: from so far over that (m), so much of it made good in a second, so fast at
        /// most (m/s).</summary>
        const float LiftedFrom = 0.015f, HeldDown = 12f, HeldDownFast = 3f;
        /// <summary>Pushed off: the smallest, and one however large (m/s), how much of it upwards, and how long it does nothing to
        /// whoever pushed it (s).</summary>
        const float KickLight = 8f, KickHeavy = 4.8f, KickUp = 1.1f, KickerSpared = 0.6f;
        /// <summary>From how fast it floors whom it runs into, how soon again the same one, and for how long (m/s, s, s). It goes on
        /// through them, as through skittles, with so much of its speed: they are flung on and out of its way (shares of that), and
        /// it is solid to them again once it is so far past them, or has come to lie so far beside them (m).</summary>
        const float BowlFrom = 3.2f, BowlAgain = 1.4f, BowlDown = 1.1f, BowlKeeps = .87f, BowlOn = .42f, BowlAside = .3f, BowlPast = .85f, BesideIt = .36f;
        /// <summary>How fast somebody has to come diving or flying to go through a snowman, a loose ball has to be to break one, and
        /// has to meet a wall, or come down on a floor, to break itself (m/s): a head that is knocked off lands whole.</summary>
        const float CrashFrom = 4f, BallBreaks = 3.4f, WallBreaks = 5.4f, FloorBreaks = 9f;
        /// <summary>One smaller than this share of a snowman's lowest ball goes to pieces on that, not the other way round.</summary>
        const float TooSmall = 0.45f;
        /// <summary>It is snow: rolling by itself it runs on while it is fast (m/s), and soon comes to lie once it is not (damping of
        /// its way and its turning, 1/s); and what it keeps of its speed when its roller only lets go of it. The weight of a great
        /// one, from one radius to the other (m), carries it on further.</summary>
        const float RunsOnFrom = 2.4f, Runs = .3f, Turns = .9f, Settles = 3f, KeepsOn = .2f;
        const float GreatFrom = .4f, GreatAt = 1.1f, GreatRunsOnFrom = 1.2f, GreatRuns = .22f, GreatTurns = .6f;
        /// <summary>A loose ball nobody touches lies for so long (s), then melts (m of radius a second) until it is so small (m).</summary>
        const float LiesFor = 80f, MeltRate = 0.05f, MeltedAt = 0.1f;
        /// <summary>Pushed against another for so long it goes up on it (s); a snowman throws back so long after it was hit, so far
        /// at most (m), and forgets the hits it took after so long (s).</summary>
        const float StackAfter = 0.12f, BackAfter = 0.55f, BackRange = 17f, HitsForgotten = 25f;
        /// <summary>The one that is pushed goes up on the other, unless it is so many times as large as that: then the other goes up on
        /// it. (So a head that has been rolled back, and has grown on the way, comes to be the head again.)</summary>
        const float GoesUnder = 1.25f;

        sealed partial class Big
        {
            public ushort id, last;           // last: the ball that was put on it last, or the snowman it fell off
            public int count = 1, hits;       // hits: snowballs the head has taken
            public readonly float[] round = new float[SnowRules.MostStacked];
            public bool held, black;          // black, piece: its maker's, for the scarf and the hat
            public PieceKind piece;
            public Vector3 at;                // the middle of the lowest ball
            public Quaternion turn = Quaternion.identity;   // how a loose one has rolled; which way a snowman faces
            public bool gone;
            public Transform root;
            public Rigidbody body;
            public readonly SphereCollider[] shells = new SphereCollider[SnowRules.MostStacked];
            // The PC that simulates the yard: who rolls it, its speed before the last physics step, since when nobody touched it.
            public Thrower by;
            public Vector3 was;
            public float touched, against, kickedAt = -10f, throwAt;
            public int key = -1;              // of the big keyboard, that it rolls over (every screen by itself)
            public RagdollPawn kicker, foe;   // foe: whom a snowman throws at next
        }

        // Something a loose ball ran into in the last physics step.
        struct Bump
        {
            public Big big;
            public Collider with;
            public Rigidbody body;
            public Vector3 normal;
        }

        // A ball on its way through somebody it has bowled over, or who has just come out of it.
        struct Passing
        {
            public Big big;
            public Thrower who;
            public float since;
        }

        readonly List<Big> bigs = new List<Big>(), stepping = new List<Big>();
        readonly List<Bump> bumps = new List<Bump>();
        readonly List<Passing> passing = new List<Passing>();
        PhysicsMaterial bigGrip, bigSlips;
        ushort nextBig;
        float bigsChanged = -10f;

        /// <summary>For the check and the packets: the big balls and snowmen here, how many of them are snowmen, and whether any of
        /// them moves or has changed a moment ago.</summary>
        public int Bigs => bigs.Count;
        public int Snowmen { get { int n = 0; foreach (var b in bigs) if (b.count >= SnowRules.SnowmanFrom) n++; return n; } }
        public bool BigsBusy => Time.time - bigsChanged < 1f;
        /// <summary>For the check: snowmen gone to pieces, heads that came off, and balls snowmen threw back, as this PC saw them.</summary>
        public int BigsBurst { get; private set; }
        public int HeadsOff { get; private set; }
        public int SnowmenThrew { get; private set; }

        /// <summary>The big ball this pawn rolls just now (0: none), on the PC that simulates the yard.</summary>
        public ushort RolledBy(RagdollPawn pawn) => pawn != null && byPawn.TryGetValue(pawn, out var t) && t.roll != null ? t.roll.id : (ushort)0;

        Big ById(ushort id)
        {
            foreach (var b in bigs) if (b.id == id) return b;
            return null;
        }

        Big OfBody(Rigidbody body)
        {
            if (body == null) return null;
            foreach (var b in bigs) if (b.body == body) return b;
            return null;
        }

        // The next one's number: never 0, which means none.
        ushort NextBig()
        {
            do nextBig++; while (nextBig == 0 || ById(nextBig) != null);
            return nextBig;
        }

        // How far over the middle of the lowest ball the middle of this one is.
        static float Up(Big b, int ball)
        {
            float up = 0f;
            for (int i = 1; i <= ball; i++) up += SnowRules.Rise(b.round[i - 1], b.round[i]);
            return up;
        }

        static Vector3 Middle(Big b, int ball) => b.at + Vector3.up * Up(b, ball);

        // How far out from its middle line the skin of one that lies on the floor is, so high over that.
        static float Girth(float r, float high) => Mathf.Sqrt(Mathf.Max(0f, r * r - (high - r) * (high - r)));

        // From the middle of one to the middle of whoever rolls it.
        static float Behind(float r) => Mathf.Max((r > HandsHigh ? Girth(r, HandsHigh) : r) + Apart, Girth(r, BrowHigh) + BrowApart);

        // How far a pawn is from where its hands would lie on it.
        static float Off(Big b, RagdollPawn pawn) => Flat(b.at - pawn.Hips.position).magnitude - Behind(b.round[0]) + Apart;

        // Whether a point is within so much of the skin of one of its balls.
        static bool Reaches(Big b, Vector3 at, float within)
        {
            for (int i = 0; i < b.count; i++) if ((at - Middle(b, i)).magnitude < b.round[i] + within) return true;
            return false;
        }

        // ------------------------------------------------------------------ one more, one less

        Big AddBig(ushort id, float radius, Vector3 at, Quaternion turn)
        {
            var go = new GameObject("Big snowball " + id);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(at, turn);
            go.AddComponent<CameraSeeThrough>();   // the camera looks past it, it does not pull in for it
            var b = new Big { id = id, root = go.transform, at = at, turn = turn, touched = Time.time };
            b.round[0] = radius;
            if (bigGrip == null)
            {
                bigGrip = Own(new PhysicsMaterial("Yard big snowball") { dynamicFriction = .7f, staticFriction = .8f, bounciness = .05f, bounceCombine = PhysicsMaterialCombine.Minimum });
                bigSlips = Own(new PhysicsMaterial("Yard big snowball in hands") { dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum });
            }
            for (int i = 0; i < b.shells.Length; i++)
            {
                b.shells[i] = go.AddComponent<SphereCollider>();
                b.shells[i].sharedMaterial = bigGrip;
            }
            b.body = go.AddComponent<Rigidbody>();
            b.body.linearDamping = Runs;
            b.body.angularDamping = Turns;
            b.body.maxAngularVelocity = 40f;
            go.AddComponent<YardSnowTouch>().Met = c => { if (bumps.Count < 64 && c.contactCount > 0) bumps.Add(new Bump { big = b, with = c.collider, body = c.rigidbody, normal = c.GetContact(0).normal }); };
            bigs.Add(b);
            nextBig = id;   // whoever simulates the yard next goes on from here
            Shape(b);
            bigsChanged = Time.time;
            return b;
        }

        // Its body as many and as large as the balls it is made of. A loose one is the physics' own on the PC that simulates the
        // yard; a snowman, and every one on the other PCs, stays where it is put.
        void Shape(Big b)
        {
            bool loose = b.count == 1 && !course.Remote;
            if (b.body.isKinematic == loose) b.body.isKinematic = !loose;
            b.body.interpolation = loose ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            b.body.mass = 60f * b.round[0] * Mathf.Max(1f, b.round[0] * 2f);
            for (int i = 0; i < b.shells.Length; i++)
            {
                bool there = i < b.count;
                if (b.shells[i].enabled != there) b.shells[i].enabled = there;
                if (!there) continue;
                b.shells[i].radius = b.round[i];
                b.shells[i].center = Vector3.up * Up(b, i);
            }
        }

        void Put(Big b, Vector3 at, Quaternion turn)
        {
            b.at = at;
            b.turn = turn;
            b.root.SetPositionAndRotation(at, turn);
        }

        void RemoveBig(Big b)
        {
            if (b.gone) return;
            b.gone = true;
            LetOut(b, Vector3.zero);
            if (b.by != null) LetGo(b.by);
            foreach (var t in throwers) if (t.freed == b) t.freed = null;
            bigs.Remove(b);
            if (b.root != null) Destroy(b.root.gameObject);
            bigsChanged = Time.time;
        }

        /// <summary>For the check and the film: one of these radii, from the lowest up, stands on the floor there at once. Its body.</summary>
        public Rigidbody MakeForTest(Vector3 floor, float yaw, PieceKind piece, bool black, params float[] radii)
        {
            var b = AddBig(NextBig(), radii[0], floor + Vector3.up * radii[0], Quaternion.Euler(0f, yaw, 0f));
            b.count = Mathf.Min(radii.Length, SnowRules.MostStacked);
            for (int i = 0; i < b.count; i++) b.round[i] = radii[i];
            b.piece = piece;
            b.black = black;
            Shape(b);
            Put(b, b.at, b.turn);
            return b.body;
        }

        /// <summary>For the check: this one goes to pieces.</summary>
        public void BurstForTest(ushort id)
        {
            var b = ById(id);
            if (b != null) Burst(b, Vector3.up);
        }

        /// <summary>For the check and the film: all of them are gone, without a word.</summary>
        public void ClearBigs()
        {
            for (int i = bigs.Count - 1; i >= 0; i--) RemoveBig(bigs[i]);
        }

        // ------------------------------------------------------------------ whose hands are on which

        // The nearest loose one right in front of a pawn that nobody else rolls.
        Big InReach(RagdollPawn pawn)
        {
            Vector3 hips = pawn.Hips.position, front = Front(pawn);
            float feet = hips.y - pawn.standHeight, nearest = TakeReach;
            Big best = null;
            foreach (var b in bigs)
            {
                if (b.count > 1 || b.held || Mathf.Abs(b.at.y - b.round[0] - feet) > 0.6f) continue;
                Vector3 to = Flat(b.at - hips);
                float far = to.magnitude, skin = Off(b, pawn);
                if (skin >= nearest || Vector3.Dot(to, front) < far * TakeSide) continue;
                nearest = skin;
                best = b;
            }
            return best;
        }

        // SnowPlay.Near: the ball it rolls is still before it; or, its hands empty, there is one to take hold of.
        bool NearBig(RagdollPawn pawn)
        {
            if (!byPawn.TryGetValue(pawn, out var t)) return false;
            if (t.play.Hands.Phase != SnowPhase.Rolling) return InReach(pawn) != null;
            return t.roll != null && Mathf.Abs(t.roll.at.y - t.roll.round[0] - pawn.Hips.position.y + pawn.standHeight) < 0.9f && Off(t.roll, pawn) < KeepReach;
        }

        // SnowPlay.Room: one more may be made; a full yard gives up one that has stood for a while.
        bool RoomForBig(RagdollPawn pawn) => bigs.Count < MostBig || Oldest() != null;

        Big Oldest()
        {
            Big old = null;
            foreach (var b in bigs)
            {
                if (b.held || Time.time - b.touched < 25f) continue;
                if (old == null || (b.count == 1 && old.count > 1) || (b.count == 1 == (old.count == 1) && b.touched < old.touched)) old = b;
            }
            return old;
        }

        void HoldBig(Thrower t, float now)
        {
            if (t.freed != null && now >= t.freeAt) { Limbs(t, t.freed, true); t.freed = null; }
            bool rolls = t.pawn != null && t.pawn.Hips != null && !t.pawn.NetworkPuppet && t.play.Hands.Phase == SnowPhase.Rolling;
            if (!rolls) LetGo(t);
            else if (t.roll == null)
            {
                var b = InReach(t.pawn);
                if (b != null)
                {
                    if (t.freed != null && t.freed != b) { Limbs(t, t.freed, true); t.freed = null; }
                    t.roll = b;
                    b.by = t;
                    b.held = true;
                    b.against = 0f;
                    b.shells[0].sharedMaterial = bigSlips;   // it turns as it is told to (Steer): with a grip it would climb a wall it is pushed against
                    Limbs(t, b, false);
                    bigsChanged = now;
                }
            }
            t.play.Load = t.roll != null ? t.roll.round[0] : 0f;
            if (t.roll == null) t.play.Stuck = 0f;
        }

        void LetGo(Thrower t)
        {
            var b = t.roll;
            if (b == null) return;
            t.roll = null;
            t.play.Load = t.play.Stuck = 0f;
            b.by = null;
            b.held = false;
            bigsChanged = b.touched = Time.time;
            if (b.gone) return;
            b.shells[0].sharedMaterial = bigGrip;
            if (b.count == 1 && !b.body.isKinematic)
            {
                // (A kick sets both anew.)
                b.body.linearVelocity = Flat(b.body.linearVelocity) * KeepsOn + Vector3.up * b.body.linearVelocity.y;
                b.body.angularVelocity *= KeepsOn;
            }
            // Its arms are still over it: solid to them again once they are back.
            t.freed = b;
            t.freeAt = Time.time + 0.35f;
        }

        // The arms and legs of whoever rolls it do not push the ball away before the hands lie on it; the body does stop at it.
        void Limbs(Thrower t, Big b, bool solid)
        {
            if (t.pawn == null || b.gone || b.root == null) return;
            Parts(t);
            foreach (var c in t.limbs) if (c != null) Physics.IgnoreCollision(b.shells[0], c, !solid);
        }

        void Trunk(Thrower t, Big b, bool solid)
        {
            if (t.pawn == null || b.gone || b.root == null) return;
            Parts(t);
            foreach (var c in t.trunk) if (c != null) Physics.IgnoreCollision(b.shells[0], c, !solid);
        }

        static void Parts(Thrower t)
        {
            if (t.limbs != null) return;
            var hips = t.pawn.bodies[(int)BodyId.Hips];
            var chest = t.pawn.bodies[(int)BodyId.Chest];
            t.limbs = new List<Collider>();
            t.trunk = new List<Collider>();
            foreach (var c in t.pawn.GetComponentsInChildren<Collider>(true))
                if (!c.isTrigger && c.attachedRigidbody != null) (c.attachedRigidbody == hips || c.attachedRigidbody == chest ? t.trunk : t.limbs).Add(c);
        }

        // ------------------------------------------------------------------ what the hands did (the PC that simulates the yard)

        // The snow gathered round the ball in its hands lies before it, and is rolled from now on.
        void Heap(Thrower t)
        {
            var pawn = t.pawn;
            if (bigs.Count >= MostBig)
            {
                var old = Oldest();
                if (old == null) return;
                Burst(old, Vector3.up);
            }
            const float r = SnowRules.HeapRadius;
            Vector3 hips = pawn.Hips.position, front = pawn.Facing;
            float floor = hips.y - pawn.standHeight;
            for (int i = 0; i < 7; i++)
            {
                // Before it, or as near to that as there is room.
                Vector3 way = Quaternion.Euler(0f, (i + 1) / 2 * (i % 2 == 0 ? 35f : -35f), 0f) * front;
                Vector3 at = new Vector3(hips.x, floor + r + 0.005f, hips.z) + way * (r + Apart);
                int n = Physics.OverlapSphereNonAlloc(at + Vector3.up * 0.04f, r * 0.9f, around, ~0, QueryTriggerInteraction.Ignore);
                bool free = true;
                for (int k = 0; k < n && free; k++) free = around[k] == null || pawn.Owns(around[k]);
                if (!free) continue;
                ShowBorn(AddBig(NextBig(), r, at, Quaternion.LookRotation(way)));
                HoldBig(t, Time.time);
                return;
            }
        }

        // A click: off it goes, the way its player looks.
        void PushOff(Thrower t)
        {
            var b = t.roll;
            if (b == null) return;
            Vector3 front = t.pawn.Facing, look = t.seat != null ? Flat(t.seat.Aim) : front;
            Vector3 way = look.sqrMagnitude > 0.01f && Vector3.Dot(look.normalized, front) > 0.3f ? look.normalized : front;
            LetGo(t);
            float fast = Mathf.Max(KickHeavy, KickLight * Mathf.Pow(SnowRules.HeapRadius / b.round[0], 0.3f));
            b.body.linearVelocity = way * fast + Vector3.up * KickUp;
            b.body.angularVelocity = Vector3.Cross(Vector3.up, way) * (fast / b.round[0]);
            b.was = b.body.linearVelocity;
            b.kicker = t.pawn;
            b.kickedAt = Time.time;
        }

        // ------------------------------------------------------------------ every physics step (the PC that simulates the yard)

        void StepBigs(float dt)
        {
            float now = Time.time;
            Bumps(now);
            Passed();
            foreach (var t in throwers) HoldBig(t, now);
            stepping.Clear();
            stepping.AddRange(bigs);
            foreach (var b in stepping)
            {
                if (b.gone) continue;
                if (b.count == 1) Loose(b, now, dt); else Stand(b, now);
            }
        }

        void Loose(Big b, float now, float dt)
        {
            Vector3 before = b.at;
            b.at = b.body.position;
            b.turn = b.body.rotation;
            if (b.at.y < L.WaterTopY) { Burst(b, Vector3.up); return; }
            if (b.by != null) Steer(b, b.by, dt);
            b.was = b.body.linearVelocity;
            Swallow(b, now);
            Dives(b, now);
            float gone = Mathf.Min(Flat(b.at - before).magnitude, 0.2f), r = b.round[0], great = Mathf.InverseLerp(GreatFrom, GreatAt, r);
            bool runs = b.held || Flat(b.was).magnitude > Mathf.Lerp(RunsOnFrom, GreatRunsOnFrom, great) || Mathf.Abs(b.was.y) > .6f;
            b.body.linearDamping = runs ? Mathf.Lerp(Runs, GreatRuns, great) : Settles;
            b.body.angularDamping = runs ? Mathf.Lerp(Turns, GreatTurns, great) : Settles;
            if (b.held || b.was.sqrMagnitude > 0.0025f) bigsChanged = now;
            if (b.held) b.touched = now;
            if (gone > 1e-4f && YardSnowField.Enough(b.at - Vector3.up * r)) b.round[0] = SnowRules.Grown(r, gone);
            else if (now - b.touched > LiesFor)
            {
                b.round[0] = r - MeltRate * dt;
                bigsChanged = now;
                if (b.round[0] < MeltedAt) { RemoveBig(b); return; }
            }
            if (Mathf.Abs(b.round[0] - b.shells[0].radius) > 0.001f) Shape(b);
            if (b.by != null) Stack(b, b.by, now, dt);
        }

        // Before whoever rolls it, turning as a ball that size does going so fast.
        void Steer(Big b, Thrower t, float dt)
        {
            var pawn = t.pawn;
            float behind = Behind(b.round[0]);
            Vector3 front = pawn.Facing, miss = Flat(pawn.Hips.position + front * behind - b.at), v = b.body.linearVelocity;
            Vector3 want = Vector3.ClampMagnitude(Flat(pawn.Hips.linearVelocity) + miss * RollPull, RollFast);
            v += Vector3.ClampMagnitude(want - Flat(v), RollPush * dt);
            // Squeezed between a wall and its roller's belly it would come up the wall.
            float lifted = b.at.y - Rests(b, pawn);
            if (lifted > LiftedFrom && lifted < b.round[0]) v.y = Mathf.Min(v.y, -Mathf.Min(lifted * HeldDown, HeldDownFast));
            b.body.linearVelocity = v;
            b.body.angularVelocity = Vector3.Cross(Vector3.up, Flat(v)) / b.round[0];
            // It hangs back, against a wall or somebody: its roller does not walk into it, nor on past it.
            float near = behind - Flat(b.at - pawn.Hips.position).magnitude;
            t.play.Stuck = Mathf.Clamp01(Mathf.Max((near - 0.04f) / 0.08f, (Vector3.Dot(miss, front) - 0.07f) / 0.13f));
        }

        // How high its middle is when it lies on what is under it now - the floor, a slope, the edge of a step no higher than half
        // its radius, somebody who lies there - whatever squeezes it from the side (float.MinValue: nothing near).
        float Rests(Big b, RagdollPawn roller)
        {
            const float above = 0.25f, beside = 0.96f;   // felt for from so far over it with a ball a little smaller, which no wall it touches is in the way of
            float r = b.round[0], rest = float.MinValue, from = b.body.position.y + above;
            int n = Physics.SphereCastNonAlloc(b.body.position + Vector3.up * above, r * beside, Vector3.down, hits, above + r, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.distance <= 0f || h.normal.y < 0.5f || roller.Owns(h.collider) || OfBody(h.rigidbody) != null) continue;
                rest = Mathf.Max(rest, from - h.distance + r * (1f - beside) / h.normal.y);
            }
            return rest;
        }

        // Pushed against another one for a moment: up it goes on that, each as large as it was rolled (R1159 ③, user 12-25: "눈사람
        // 쌀 때도 내가 굴린 그 눈덩이 크기가 반영되면 좋고"). One that is much larger than what it is pushed against goes under it: the other
        // hops up on it, a snowman as it stands.
        void Stack(Big b, Thrower t, float now, float dt)
        {
            Big on = null;
            foreach (var o in bigs)
            {
                if (o == b || o.held || o.count >= SnowRules.MostStacked || Mathf.Abs(o.at.y - o.round[0] - b.at.y + b.round[0]) > 0.5f) continue;
                Vector3 to = Flat(o.at - b.at);
                if (to.magnitude - o.round[0] - b.round[0] > 0.05f || Vector3.Dot(to.normalized, t.pawn.Facing) < 0.3f) continue;
                on = o;
                break;
            }
            if (on == null) { b.against = 0f; return; }
            if ((b.against += dt) < StackAfter) return;
            bool under = b.round[0] > on.round[0] * GoesUnder;
            PutOn(under ? b : on, under ? on : b, t.pawn);
            t.play.Hands.Done();
        }

        void PutOn(Big low, Big top, RagdollPawn maker)
        {
            if (low.by != null) LetGo(low.by);
            if (top.by != null) LetGo(top.by);
            Vector3 from = top.at;
            Quaternion rolled = top.turn;
            if (low.count == 1)
            {
                low.at = Seated(low);
                // It looks at whoever made it.
                Vector3 way = Flat(maker.Hips.position - low.at);
                low.rolled = low.turn;
                low.turn = Quaternion.LookRotation(way.sqrMagnitude > 0.01f ? way.normalized : -maker.Facing);
            }
            int first = low.count;
            for (int i = 0; i < top.count && low.count < SnowRules.MostStacked; i++) low.round[low.count++] = top.round[i];
            low.last = top.id;
            low.hits = 0;
            low.black = maker.Team == Teams.Black;
            low.piece = maker.Piece;
            low.touched = Time.time;
            // Whoever knocked its head off is not forgiven for putting it back: a ball at them, once it has a face again.
            if (low.foe != null && Time.time - low.throwAt > HitsForgotten) low.foe = null;
            low.throwAt = Time.time + HopSeconds + DressSeconds + BackAfter;
            HatGoes(top, low);
            GoUp(top, low, first);
            RemoveBig(top);
            Shape(low);
            Put(low, low.at, low.turn);
            ShowHop(low, first, from, rolled);
        }

        // Where a loose ball lies once it is down on the map under it: one pushed against another goes up on that a little, and what
        // is made of it would stand in the air.
        Vector3 Seated(Big b)
        {
            Vector3 at = b.body.position;
            float r = b.round[0], down = float.MinValue;
            int n = Physics.RaycastNonAlloc(at, Vector3.down, hits, r + 0.5f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].rigidbody == null && hits[i].normal.y > 0.3f) down = Mathf.Max(down, hits[i].point.y + r / hits[i].normal.y);
            if (down > float.MinValue) at.y = Mathf.Min(at.y, down);
            return at;
        }

        // A snowman stands there; somebody comes flying into it, or it owes somebody a ball.
        void Stand(Big b, float now)
        {
            if (Crashed(b, now, out Vector3 way, out var who)) { course.Bots?.Broke(b.id, who); Burst(b, way); return; }
            if (b.hits > 0 && now - b.touched > HitsForgotten) { b.hits = 0; bigsChanged = now; }
            if (b.foe != null && now >= b.throwAt) ThrowBack(b);
        }

        bool Crashed(Big b, float now, out Vector3 way, out RagdollPawn who)
        {
            way = Vector3.zero;
            who = null;
            foreach (var t in throwers)
            {
                var p = who = t.pawn;
                if (p == null || p.Hips == null || !p.isActiveAndEnabled) continue;
                if (t.seat != null && t.seat.Vehicle.Active)
                {
                    var cart = t.seat.Vehicle.Model;
                    if (cart == null || Mathf.Abs(t.seat.Vehicle.Speed) < 3.2f) continue;
                    way = cart.forward * t.seat.Vehicle.Speed;
                    if (Reaches(b, new Vector3(cart.position.x, Mathf.Min(cart.position.y, b.at.y + 0.3f), cart.position.z) + way * 0.1f, 0.75f)) return true;
                    continue;
                }
                if ((t.seat != null && t.seat.Mounted) || t.lodged != null || (!p.Diving && !p.SkillDashing && p.State != PawnState.Ragdoll)) continue;
                way = p.Hips.linearVelocity;
                if (Flat(way).sqrMagnitude < CrashFrom * CrashFrom) continue;
                int ball = ReachedBall(b, p, way);
                if (ball < 0) continue;
                // (A large one does not break: there one sticks in it, YardSnow.Bury.cs.)
                if (b.round[ball] < SnowRules.SwallowFrom || !MayTake(b, t, now) || !TakeIn(b, ball, t, p.Diving, now)) return true;
                ShowShake(b, way);
            }
            foreach (var e in course.Eagles)
            {
                who = e != null ? e.Rider : null;
                if (e == null || e.Velocity.sqrMagnitude < 25f || !Reaches(b, e.transform.position + Vector3.up * 0.4f, 0.9f)) continue;
                way = e.Velocity * 0.5f;
                return true;
            }
            return false;
        }

        // What the loose balls ran into in the last physics step, by how fast they were before it.
        void Bumps(float now)
        {
            foreach (var m in bumps)
            {
                var b = m.big;
                if (b.gone || b.count > 1 || m.with == null) continue;
                if (RagdollPawn.ColliderOwner.TryGetValue(m.with, out var who) && who != null)
                {
                    b.touched = now;
                    Bowl(b, who, now);
                    continue;
                }
                if (b.by != null || b.was.sqrMagnitude < BallBreaks * BallBreaks) continue;
                var other = OfBody(m.body);
                if (other != null)
                {
                    if (other.count < SnowRules.SnowmanFrom) continue;   // two loose ones knock together
                    if (b.round[0] < other.round[0] * TooSmall) { ShowShake(other, b.was); Burst(b, m.normal * 1.5f); continue; }
                    course.Bots?.Broke(other.id, b.kicker);
                    Burst(other, b.was);
                    b.body.linearVelocity = b.was * 0.8f;                // and it rolls on
                    continue;
                }
                if ((m.body == null || m.body.isKinematic) && Mathf.Abs(Vector3.Dot(b.was, m.normal)) > (m.normal.y > .6f ? FloorBreaks : WallBreaks)) Burst(b, m.normal * 2f);
            }
            bumps.Clear();
        }

        // A ball sent off, or rolling down a slope, runs into somebody.
        void Bowl(Big b, RagdollPawn who, float now)
        {
            if (b.by != null || (who == b.kicker && now - b.kickedAt < KickerSpared) || !byPawn.TryGetValue(who, out var t)) return;
            if (who.NetworkPuppet || now < t.bowledUntil || (t.seat != null && (t.seat.Mounted || t.seat.Safe))) return;
            Vector3 way = Flat(b.was);
            float fast = way.magnitude;
            if (fast < BowlFrom || Vector3.Dot(way, Flat(who.Hips.position - b.at)) < 0f) return;
            t.bowledUntil = now + BowlAgain;
            way /= fast;
            Vector3 across = Vector3.Cross(Vector3.up, way);
            float off = Vector3.Dot(who.Hips.position - b.at, across);
            if (Mathf.Abs(off) < 0.03f) off = Random.value - 0.5f;   // full on: to one side or the other
            who.TakeHit(way * Mathf.Min(fast * BowlOn, 3.4f) + across * (Mathf.Sign(off) * Mathf.Min(fast * BowlAside, 2.4f)) + Vector3.up * 1.5f, BowlDown, 0f, true);
            float keeps = fast * BowlKeeps;
            b.body.linearVelocity = way * keeps + Vector3.up * Mathf.Min(b.body.linearVelocity.y, 0.5f);
            b.body.angularVelocity = Vector3.Cross(Vector3.up, way) * (keeps / b.round[0]);
            b.was = b.body.linearVelocity;
            Pass(b, t);
            if (t.seat == null) course.Bots?.HitBySnow(who, b.kicker);
        }

        // A ball and somebody go through each other until they are apart.
        void Pass(Big b, Thrower t)
        {
            if (passing.Exists(p => p.big == b && p.who == t)) return;
            passing.Add(new Passing { big = b, who = t, since = Time.time });
            Limbs(t, b, false);
            Trunk(t, b, false);
        }

        // Whoever a ball has gone through finds it solid again once it is past them, or after a moment lies beside them. (The arms of
        // one that rolls it by then, or has just let go of it, are HoldBig's.)
        void Passed()
        {
            for (int i = passing.Count - 1; i >= 0; i--)
            {
                Big b = passing[i].big;
                var t = passing[i].who;
                bool over = b.gone || t.pawn == null || t.pawn.Hips == null;
                float apart = over ? 0f : (b.at - t.pawn.Hips.position).magnitude - b.round[0];
                if (!over && apart < BowlPast && (apart < BesideIt || Time.time - passing[i].since < 1.2f)) continue;
                passing.RemoveAt(i);
                if (over) continue;
                Trunk(t, b, true);
                if (t.roll != b && t.freed != b) Limbs(t, b, true);
            }
        }

        // ------------------------------------------------------------------ a snowman under fire (the PC that simulates the yard)

        void HitBig(Big b, Ball ball)
        {
            b.touched = bigsChanged = Time.time;
            if (b.count < SnowRules.SnowmanFrom || ball.by == null) return;   // (another snowman's ball does it no harm)
            b.hits += ball.stone ? SnowRules.StoneCounts : 1;
            b.foe = ball.by;
            b.throwAt = Time.time + BackAfter;
            Vector3 way = ball.speed.normalized;
            if (b.hits < SnowRules.HeadOff) { ShowShake(b, way); return; }
            // Off comes its head: a loose ball again.
            int top = b.count - 1;
            float r = b.round[top];
            Vector3 at = Middle(b, top);
            Frame(b, top, out _, out Quaternion was);
            b.count--;
            b.hits = 0;
            if (b.count == 1) Put(b, b.at, b.rolled);   // as it had rolled: nothing of it turns
            Shape(b);
            // (Clear of the one it sat pressed on: nothing pushes it off that but the hit.)
            var head = AddBig(NextBig(), r, at + Vector3.up * ((b.round[top - 1] + r) * (1f - SnowRules.Pressed) + 0.01f), b.turn);
            head.last = b.id;
            ComeOff(b, top, was, head);
            Vector3 off = Flat(way).normalized;
            head.body.linearVelocity = off * 2.4f + Vector3.up * 1.7f;
            head.body.angularVelocity = Vector3.Cross(Vector3.up, off) * 6f;
            b.throwAt += BareSeconds;   // (not before it has a face again)
            ShowHeadOff(b, at, r, way);
            course.Bots?.Broke(b.id, ball.by);
        }

        // Its arm comes over: a ball at whoever hit it, a little ahead of somebody running and not very exact.
        void ThrowBack(Big b)
        {
            var foe = b.foe;
            b.foe = null;
            if (foe == null || foe.Hips == null || !foe.isActiveAndEnabled) return;
            int top = b.count - 1;
            Vector3 head = Middle(b, top), way = Flat(foe.Hips.position - head);
            float far = way.magnitude;
            if (far > BackRange || far < b.round[0] + 0.3f) return;
            way /= far;
            Vector3 from = head + way * (b.round[top] + L.SnowballRadius * 1.7f) + Vector3.up * (b.round[top] * 0.35f);
            Vector3 aim = foe.Hips.position + Vector3.up * 0.25f + Flat(foe.Hips.linearVelocity) * (far / L.SnowSpeed * 0.75f) + Random.insideUnitSphere * (0.05f + far * 0.022f);
            var ball = Launch(++nextBall, null, from, Towards(from, aim, way), 0f);
            course.Net?.SendSnow(new SnowNote { kind = SnowNote.Throw, ball = ball.id, who = 0, at = from, way = ball.speed });
        }

        void Burst(Big b, Vector3 way)
        {
            if (b.gone) return;
            LetOut(b, Vector3.ClampMagnitude(way, 5f) * 0.35f + Vector3.up * 0.8f);
            ShowBurst(b, way);
            RemoveBig(b);
        }

        // ------------------------------------------------------------------ on the other PCs

        /// <summary>Everything big that lies or stands here, for the other PCs (YardNet).</summary>
        public void CaptureBigs(List<BigNet> into)
        {
            into.Clear();
            foreach (var b in bigs)
                into.Add(new BigNet
                {
                    id = b.id, last = b.last, count = (byte)b.count, hits = (byte)Mathf.Clamp(b.hits, 0, 15), held = b.held, black = b.black, piece = b.piece,
                    r0 = b.round[0], r1 = b.count > 1 ? b.round[1] : 0f, r2 = b.count > 2 ? b.round[2] : 0f, at = b.at, turn = b.turn,
                });
        }

        /// <summary>What the PC that simulates the yard said of them at the moment drawn, and at the next one it told of, and how far
        /// it is between the two. Quiet: as it is, without a sight or a sound of how it came about.</summary>
        public void ShowBigs(List<BigNet> now, List<BigNet> next, float share, bool quiet)
        {
            for (int i = bigs.Count - 1; i >= 0; i--)
            {
                var b = bigs[i];
                if (Find(now, b.id) >= 0) continue;
                // Not there any more: up on another one, melted, or in pieces.
                bool up = false;
                foreach (var n in now)
                {
                    var low = n.last == b.id ? ById(n.id) : null;
                    if (low == null || n.count <= low.count) continue;
                    up = true;
                    low.from = b.at;
                    low.fromTurn = b.turn;
                    HatGoes(b, low, n.piece, n.black);
                }
                if (!up && !quiet && b.round[0] > MeltedAt * 1.3f) ShowBurst(b, Vector3.up);
                RemoveBig(b);
            }
            foreach (var n in now)
            {
                var b = ById(n.id);
                bool fresh = b == null;
                if (fresh) b = AddBig(n.id, n.r0, n.at, n.turn);
                int was = b.count, hits = b.hits;
                float topSize = b.round[was - 1];
                Vector3 topAt = Middle(b, was - 1);
                if (!fresh && was == 1 && n.count > 1) b.rolled = b.turn;
                b.count = Mathf.Clamp(n.count, 1, SnowRules.MostStacked);
                b.hits = n.hits;
                b.last = n.last;
                b.held = n.held;
                b.black = n.black;
                b.piece = n.piece;
                bool changed = fresh || b.count != was || Mathf.Abs(b.round[0] - n.r0) > 0.001f || b.round[1] != n.r1 || b.round[2] != n.r2;
                b.round[0] = n.r0;
                b.round[1] = n.r1;
                b.round[2] = n.r2;
                int k = Find(next, n.id);
                bool on = k >= 0 && next[k].count == n.count;
                Put(b, on ? Vector3.Lerp(n.at, next[k].at, share) : n.at, on ? Quaternion.Slerp(n.turn, next[k].turn, share) : n.turn);
                if (changed) Shape(b);
                if (quiet) continue;
                if (fresh && ById(n.last) == null) ShowBorn(b);
                if (fresh) continue;
                if (b.count > was) ShowHop(b, was, b.from, b.fromTurn);
                else if (b.count < was) ShowHeadOff(b, topAt, topSize, Vector3.zero);
                else if (b.hits > hits) ShowShake(b, Vector3.zero);
            }
        }

        static int Find(List<BigNet> list, ushort id)
        {
            for (int i = 0; i < list.Count; i++) if (list[i].id == id) return i;
            return -1;
        }

        /// <summary>This PC simulates the yard from now on, or another one does: they stay where they are, and nobody holds one.</summary>
        public void BigsChangeHands()
        {
            foreach (var t in throwers) LetGo(t);
            bumps.Clear();
            foreach (var p in passing) { Trunk(p.who, p.big, true); Limbs(p.who, p.big, true); }
            passing.Clear();
            foreach (var b in bigs)
            {
                b.held = false;
                b.by = null;
                b.foe = null;
                b.was = Vector3.zero;
                b.touched = Time.time;
                Shape(b);
            }
            bigsChanged = Time.time;
        }
    }

    /// <summary>What a big snowball's body meets, told to YardSnow (which works on it in its own physics step, not in here).</summary>
    public sealed class YardSnowTouch : MonoBehaviour
    {
        public System.Action<Collision> Met;

        void OnCollisionEnter(Collision c) => Met?.Invoke(c);
    }
}
