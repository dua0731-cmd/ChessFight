using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using Unity.Profiling;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The snowball fight in the practice yard (R1159; user 12-24: "눈싸움. 지금 겨울 시즌이잖아 ... 이 게임의 물리적인 그걸 잘
    /// 이용해가지고 막 눈을 뭉쳐가지고 눈싸움도 하고 ... 눈 사이에 몰래 돌을 넣어가지고 아프게 하는 그런 장난도"). In the drifts
    /// (YardSnowField) a right click packs a ball; the left button held aims it as a third-person game's throw is aimed, let go
    /// of throws it (YardSnow.Aim.cs; R1159 ②, user 12-25); and the right button held with the ball in the hand works a stone
    /// into it. Whoever is hit is shoved and sways a moment, whatever side it is on; a stone knocks it down, and only then does
    /// anybody see that there was one. It rests on the matches' own hits (RagdollPawn.TakeHit, Stagger): a heavy piece goes less
    /// far, the king does not sway.
    ///   The hands are the pawn's (RagdollPawn.Snow.cs, SnowHands). The PC that simulates the yard steps them, throws, flies the
    ///   balls against its solid world and says what they hit; every other PC is told a ball's start and its end (YardNet.SendSnow)
    ///   and flies it by the same arc in between, so a ball costs two small packets.
    ///   Every screen by itself draws the snow on the ground and in the air, the balls in the hands and in flight (YardSnow.Look.cs),
    ///   the snow they leave where they land and on whom, shaped after what it lies on (YardSnow.Marks.cs), and tells its own
    ///   player what to press.
    ///   The right button held on makes a big ball of it, to be rolled, stacked into a snowman and pushed off (YardSnow.Big.cs).
    ///   Whoever is hit again and again in a short time is a snowman itself for a moment (YardSnow.Coat.cs), and one of those big
    ///   balls, once it is large enough, takes in whoever it comes upon and rolls them along (YardSnow.Bury.cs; R1159 ③).
    ///   The snow under the feet creaks, keeps their prints and flies up (YardSnow.Steps.cs).
    ///   The practice bots throw back at whoever hit them (PracticeYardBots.Snow.cs).
    /// </summary>
    [DefaultExecutionOrder(110)]   // after the skeletons are drawn (RagdollVisualSync, 100), before the camera (150)
    public sealed partial class YardSnow : MonoBehaviour
    {
        /// <summary>A ball does not hit whoever threw it in its first moments (s), nor sways the same pawn again so soon.</summary>
        const float SelfAfter = 0.5f, SwayAgain = 0.8f;
        /// <summary>How far in front of its feet a pawn takes up snow (m).</summary>
        const float SnowReach = 0.75f;
        const float BallMass = 0.35f;
        const int MostBalls = 48;

        // A pawn's hands as this PC knows them.
        sealed class Thrower
        {
            public RagdollPawn pawn;
            public YardSeat seat;                  // null: a practice bot
            public SnowPlay play;
            // The PC that simulates the yard: until when another stone only counts as snow, and when a ball sways it again.
            public float spareUntil, swayAt;
            // The big ball it rolls, one it let go of a moment ago and until when its arms are not solid to that, its arms and legs
            // and its trunk; and until when another big ball does not floor it again (YardSnow.Big.cs).
            public Big roll, freed;
            public float freeAt, bowledUntil;
            public List<Collider> limbs, trunk;
            // The snow on it (YardSnow.Coat.cs).
            public SnowCoat coat;
            public Coat dressed;
            // In a big ball that goes over the snow with it (YardSnow.Bury.cs): for how long still, where in it (only on the PC that
            // simulates the yard), and whether that is to be taken over from the PC that did so until now. Drawn: whether it was in
            // one at the last look, whether it is under it, since when, and when it last wriggled.
            public SnowHold trap;
            public Lodged lodged;
            public bool adopt, rolledWas, under;
            public float underAt = -10f, wriggledAt = -10f;
            // What is drawn (YardSnow.Look.cs).
            public SnowPhase was;
            public bool stoneWas, scooped;         // (scooped: the handful it is packing has left its hole)
            public Transform ball;
            public float grown, armShare;
            public Vector3 ballAt, hold;           // hold: the ball in the pawn's own frame
            // Its feet in the snow (YardSnow.Steps.cs): where it was at the last look (walked: there was one), how fast it goes, which
            // way it went last; m/s it rises now, and it fell and went a moment ago; how long it has stood still, and whether both
            // its feet are printed there; the last foot that came down; how much snow its soles carry, how out of breath it is, and
            // when it breathes, leapt and stopped last. The soles of the model it wears, and the bones they hang on.
            public Vector3 stood, pace, went = Vector3.forward;
            public bool walked, inSnow, planted;
            public float rises, falls, quick, still, carries, winded, breathAt, leaptAt = -10f, stoppedAt = -10f;
            public int foot;
            public Mesh shod;
            public Soles soles;
            public readonly Transform[] feet = new Transform[2];
            // The cap that snows on it (YardSnow.Weather.cs): for how long it has stood still, how high the cap is, the mark that is
            // one and when that came, and the model it lies on.
            public float idle, capBorn;
            public int capped;
            public Mark cap;
            public Mesh capWorn;
            public bool lay;                       // it was down at the last look (YardSnow.BigLook.cs, Strikes)
            // Down in the snow (Flops): whether it lay there at the last look, where its chest was then and when that was; when it
            // went down, and how far it has slid since powder last flew.
            public bool flat;
            public Vector3 chestWas, lainAt;
            public float chestAt, flopAt = -10f, slid;
            public RagdollVisualSync sync;
            // The model it wears, and the bones its two mittens hang on.
            public Mesh worn;
            public Mittens mittens;
            public Transform leftBone, rightBone;
        }

        sealed class Ball
        {
            public ushort id;
            public RagdollPawn by;
            public Vector3 from, speed, at;
            public Vector3 slip;                   // from there to where it was drawn in the hand, as it left it
            public float age;
            public bool stone;
            public Transform model;
            public Vector3 spin;
            public float trail;
        }

        PracticeYardCourse course;
        readonly List<Thrower> throwers = new List<Thrower>();
        readonly Dictionary<RagdollPawn, Thrower> byPawn = new Dictionary<RagdollPawn, Thrower>();
        readonly List<Ball> balls = new List<Ball>();
        readonly RaycastHit[] hits = new RaycastHit[48];
        ushort nextBall;

        /// <summary>The check and the film hold this PC's right button for the snow (they press none).</summary>
        public static bool KeyForTest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { KeyForTest = false; PawnRushStepSfx.Soft = null; }

        /// <summary>For the check: balls thrown, and what they came to, as this screen has seen them.</summary>
        public int Thrown { get; private set; }
        public int Landed { get; private set; }
        public int HitsShown { get; private set; }
        public int StonesShown { get; private set; }
        public int InFlight => balls.Count;
        public RagdollPawn LastHit { get; private set; }
        /// <summary>And where the last ball that ended did so.</summary>
        public Vector3 LastEnd { get; private set; }

        public void Setup(PracticeYardCourse owner)
        {
            course = owner;
            BuildLook();
        }

        /// <summary>What this pawn's hands are doing (null: it has no part in it).</summary>
        public SnowPlay PlayOf(RagdollPawn pawn) => pawn != null ? pawn.Snow : null;

        /// <summary>Another PC simulates the yard from now on, or this one does: every ball in the air and in the hands goes.</summary>
        public void Clear()
        {
            for (int i = balls.Count - 1; i >= 0; i--) Remove(i);
            foreach (var t in throwers)
            {
                t.play.Hands.Drop();
                t.was = SnowPhase.Empty;   // gone without a word: nobody dropped anything
                t.stoneWas = false;
                t.coat.Free();
                t.play.Buried = false;
                HandOver(t);
            }
        }

        // ------------------------------------------------------------------ who takes part

        void SyncThrowers()
        {
            for (int i = throwers.Count - 1; i >= 0; i--)
            {
                var t = throwers[i];
                if (t.pawn != null && (t.seat != null ? course.SeatOf(t.pawn) == t.seat : IsBot(t.pawn))) continue;
                LetGo(t);
                Unlodge(t);
                if (t.pawn != null) t.pawn.Snow = null;
                byPawn.Remove(t.pawn);
                if (t.ball != null) Destroy(t.ball.gameObject);
                Undress(t);
                throwers.RemoveAt(i);
            }
            foreach (var s in course.Seats) if (s.Pawn != null && s.Pawn.Hips != null && !byPawn.ContainsKey(s.Pawn)) Add(s.Pawn, s);
            var bots = course.Bots;
            if (bots == null) return;
            for (int i = 0; i < bots.Count; i++) if (bots[i] != null && !byPawn.ContainsKey(bots[i])) Add(bots[i], null);
        }

        bool IsBot(RagdollPawn pawn)
        {
            var bots = course.Bots;
            if (bots == null) return false;
            for (int i = 0; i < bots.Count; i++) if (bots[i] == pawn) return true;
            return false;
        }

        void Add(RagdollPawn pawn, YardSeat seat)
        {
            var t = new Thrower { pawn = pawn, seat = seat, play = new SnowPlay { OnSnow = OnSnow, Happened = OnHands }, sync = pawn.GetComponent<RagdollVisualSync>() };
            // The big balls are the players', and a bot's that builds a snowman (the others only want a ball to throw, wherever they
            // stand).
            bool Rolls(RagdollPawn p) => seat != null || (course.Bots != null && course.Bots.Builds(p));
            t.play.Near = p => Rolls(p) && NearBig(p);
            t.play.Room = p => Rolls(p) && RoomForBig(p);
            pawn.Snow = t.play;
            throwers.Add(t);
            byPawn[pawn] = t;
        }

        /// <summary>How much snow lies at a point of the map, 0 .. 1.</summary>
        public static float Cover(Vector3 at) => YardSnowField.Cover(at.x, at.z);

        /// <summary>Whether this pawn can take up snow: it lies under its feet, or a step in front of them.</summary>
        public static bool OnSnow(RagdollPawn pawn)
        {
            Vector3 feet = Feet(pawn);
            return YardSnowField.Enough(feet) || YardSnowField.Enough(feet + Front(pawn) * SnowReach);
        }

        static Vector3 Feet(RagdollPawn pawn) => pawn.Hips.position - Vector3.up * pawn.standHeight;

        /// <summary>Which way a pawn faces, level: on a PC that only draws it nobody turns its Facing, its body does.</summary>
        static Vector3 Front(RagdollPawn pawn)
        {
            if (!pawn.NetworkPuppet) return pawn.Facing;
            Vector3 way = Flat(pawn.Hips.rotation * Vector3.forward);
            return way.sqrMagnitude > 0.04f ? way.normalized : pawn.Facing;
        }

        // ------------------------------------------------------------------ every frame

        // What all of it costs, for the profiler and the check (a release build measures nothing).
        static readonly ProfilerMarker StepCost = new ProfilerMarker(ProfilerCategory.Scripts, StepCosts), LookCost = new ProfilerMarker(ProfilerCategory.Scripts, LookCosts);
        public const string StepCosts = "Yard snow, its steps", LookCosts = "Yard snow, its look";

        void Update()
        {
            if (course == null) return;
            using var cost = StepCost.Auto();
            SyncThrowers();
            var me = course.Local;
            ReadAim();
            // Where this PC's player aims, for whoever simulates its pawn: only asked while there is a ball to throw.
            if (me.Pawn != null && me.Pawn.Snow != null && me.Pawn.Snow.Hands.TakesClick) me.AimPoint = AimAt(me.Pawn, out _);
            if (!course.Remote)
                foreach (var t in throwers)
                {
                    if (t.seat == null) continue;   // a bot's hands are its own (PracticeYardBots.Snow.cs)
                    t.play.Key = t.seat.Snow && !t.seat.Mounted && !t.seat.Safe;
                    t.play.Aim = t.seat.AimPoint;
                }
            else
            {
                foreach (var t in throwers) t.play.Hands.Run(Time.deltaTime);
                // Told of a throw but never of its end (the one who simulated it is gone): it does not fly on for ever.
                for (int i = balls.Count - 1; i >= 0; i--) if (balls[i].age > L.SnowFlies + 0.5f) Remove(i);
            }
            if (!course.Remote) PoseRolled(Time.deltaTime);
            Tell();
        }

        void FixedUpdate()
        {
            if (course == null || course.Remote) return;
            using var cost = StepCost.Auto();
            float dt = Time.fixedDeltaTime;
            // On a vehicle or an eagle a pawn is only shown: its own step does not run, so its hands are emptied here.
            foreach (var t in throwers)
                if (t.pawn != null && (t.pawn.NetworkPuppet || (t.seat != null && t.seat.Mounted))) t.play.Hands.Drop();
            for (int i = balls.Count - 1; i >= 0; i--) Fly(i, dt);
            StepRolled(dt);
            StepBigs(dt);
            StepCoats(dt);
        }

        // ------------------------------------------------------------------ throwing (the PC that simulates the yard)

        void OnHands(RagdollPawn pawn, SnowStep step)
        {
            if (course.Remote || !byPawn.TryGetValue(pawn, out var t)) return;
            if (step == SnowStep.Heaped) Heap(t);
            else if (step == SnowStep.Kicked) PushOff(t);
            if (step != SnowStep.Thrown) return;
            Vector3 chest = pawn.bodies[(int)BodyId.Chest].position;
            Throw(pawn, pawn.Hips.position, t.play.Aim, out Vector3 from, out Vector3 speed);
            var ball = Launch(++nextBall, pawn, from, speed, 0f);
            ball.stone = t.play.Hands.Stone;
            course.Net?.SendSnow(new SnowNote { kind = SnowNote.Throw, ball = ball.id, who = course.Net.NumberOf(pawn), at = from, way = speed });
            // Something between the chest and the hand (thrown with the nose to a wall): it ends there.
            if (Meets(ball, chest, from, out var note)) End(balls.IndexOf(ball), note);
        }

        // Where a ball leaves this pawn's hand when it throws at a point in the world, and how fast it goes: the throw itself and
        // the way drawn while its player aims (YardSnow.Aim.cs) are both reckoned here.
        static void Throw(RagdollPawn pawn, Vector3 hips, Vector3 aim, out Vector3 from, out Vector3 speed)
        {
            Vector3 way = Flat(aim - hips);
            way = way.sqrMagnitude > 0.04f ? way.normalized : Front(pawn);
            from = pawn.SnowHand(hips, way);
            speed = Towards(from, aim, way);
        }

        // How a ball has to leave this point to pass that one: straight at it, unless it is as good as at the thrower's feet
        // (`way`: level, where the thrower faces).
        static Vector3 Towards(Vector3 from, Vector3 aim, Vector3 way)
        {
            Vector3 to = aim - from, dir = Flat(to);
            dir = dir.sqrMagnitude > 0.09f && Vector3.Dot(dir, way) > 0f ? dir.normalized : way;
            float angle = (float)SnowRules.Angle(Mathf.Max(0.3f, Vector3.Dot(to, dir)), to.y, L.SnowSpeed, L.SnowFall);
            return dir * (Mathf.Cos(angle) * L.SnowSpeed) + Vector3.up * (Mathf.Sin(angle) * L.SnowSpeed);
        }

        static Vector3 At(Vector3 from, Vector3 speed, float age) => from + speed * age + Vector3.down * (0.5f * L.SnowFall * age * age);

        static Vector3 At(Ball b, float age) => At(b.from, b.speed, age);

        void Fly(int i, float dt)
        {
            var b = balls[i];
            b.age += dt;
            Vector3 next = At(b, b.age);
            if (Meets(b, b.at, next, out var note)) { End(i, note); return; }
            b.at = next;
            // The moat, or it has flown long enough.
            if (next.y < L.WaterTopY || b.age > L.SnowFlies)
                End(i, new SnowNote { kind = SnowNote.End, ball = b.id, body = 1, at = next, way = Vector3.up });
        }

        // What a ball touches on its way.
        struct Touched
        {
            public RagdollPawn who;       // null: the map, a vehicle, an eagle
            public Rigidbody moved;       // what a pawn is not, but can be pushed
            public Vector3 at, normal;
            public int body;              // of a pawn the part of its body; else 1: something that moves, on which nothing stays
        }

        // The first thing a ball of `by`'s, `age` old, meets from one point to the next (its thrower not, in the first moments).
        // Changes nothing: the way drawn for an aim is looked along with it too.
        bool Touches(RagdollPawn by, float age, Vector3 from, Vector3 to, out Touched touch)
        {
            touch = default;
            Vector3 way = to - from;
            float far = way.magnitude;
            if (far < 1e-4f) return false;
            way /= far;
            float best = far + 0.001f;
            bool met = false;
            touch.at = to;
            touch.normal = -way;
            int n = Physics.SphereCastNonAlloc(from, L.SnowballRadius * 0.8f, way, hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.distance >= best) continue;
                RagdollPawn.ColliderOwner.TryGetValue(h.collider, out var owner);
                if (owner == by && owner != null && age < SelfAfter) continue;
                bool within = h.distance <= 0f && h.point == Vector3.zero;   // it began inside it
                if (within && owner == null) continue;
                best = h.distance;
                met = true;
                touch.who = owner;
                touch.at = within ? from : h.point;
                touch.normal = within ? -way : h.normal;
                touch.moved = owner == null ? h.rigidbody : null;
                touch.body = owner != null ? PartOf(owner, h.collider) : h.rigidbody != null || h.collider.GetComponentInParent<YardEagle>() != null ? 1 : 0;
            }
            // The pieces are drawn larger than the bodies that stand for them (RagdollPawn.PieceScale.cs): a ball that goes through
            // what is seen of one hits it.
            foreach (var t in throwers)
            {
                if (t.pawn == null || t.pawn.Hips == null || !t.pawn.isActiveAndEnabled || t.pawn.Piece == PieceKind.Pawn) continue;
                if (t.pawn == by && age < SelfAfter) continue;
                if (!Through(t.pawn, from, way, Mathf.Min(best, far), out float along, out Vector3 point, out Vector3 side, out int part)) continue;
                best = along;
                met = true;
                touch = new Touched { who = t.pawn, at = point, normal = side, body = part };
            }
            return met;
        }

        // A ball in flight here, from one point to the next: what it ends on, shoved a little if it can be.
        bool Meets(Ball b, Vector3 from, Vector3 to, out SnowNote note)
        {
            note = default;
            if (!Touches(b.by, b.age, from, to, out var touch)) return false;
            if (touch.moved != null && !touch.moved.isKinematic) touch.moved.AddForceAtPosition(b.speed * BallMass, touch.at, ForceMode.Impulse);
            struck = touch.who;
            struckBig = OfBody(touch.moved);
            note = new SnowNote
            {
                kind = SnowNote.End, ball = b.id, body = (byte)touch.body, at = touch.at, way = touch.normal, stone = b.stone,
                who = struck != null && course.Net != null ? course.Net.NumberOf(struck) : 0,
            };
            return true;
        }

        RagdollPawn struck;   // whom the last Meets met (offline nobody has a number)
        Big struckBig;        // or which big ball or snowman

        static int PartOf(RagdollPawn pawn, Collider c)
        {
            var body = c.attachedRigidbody;
            for (int i = 0; i < pawn.bodies.Length; i++) if (pawn.bodies[i] == body && body != null) return i;
            return (int)BodyId.Chest;
        }

        // A piece's drawn body, as an upright post round its hips: how far along the way a ball meets it.
        static bool Through(RagdollPawn pawn, Vector3 from, Vector3 way, float far, out float along, out Vector3 at, out Vector3 normal, out int part)
        {
            const float round = 0.2f;
            along = 0f;
            at = normal = Vector3.zero;
            part = 0;
            Vector3 up = pawn.Hips.transform.up, foot = pawn.Hips.position - up * pawn.standHeight;
            float tall = RagdollPawn.PieceHeightOverPawn(pawn.Piece), reach = round + L.SnowballRadius * 0.8f;
            // Steps of a few centimetres are enough for a ball this size (13 cm a physics step).
            int steps = Mathf.Max(1, Mathf.CeilToInt(far / 0.04f));
            for (int i = 0; i <= steps; i++)
            {
                float gone = far * i / steps;
                Vector3 p = from + way * gone;
                float high = Mathf.Clamp(Vector3.Dot(p - foot, up), round, tall - round * 0.7f);
                Vector3 axis = foot + up * high, off = p - axis;
                if (off.sqrMagnitude > reach * reach) continue;
                along = gone;
                normal = off.sqrMagnitude > 1e-4f ? off.normalized : -way;
                at = axis + normal * round;
                part = high > tall * 0.62f ? (int)BodyId.Head : high > tall * 0.34f ? (int)BodyId.Chest : (int)BodyId.Hips;
                return true;
            }
            return false;
        }

        // A ball has met something here: what it does to whom, and everybody is told.
        void End(int i, in SnowNote note)
        {
            if (i < 0) return;
            var b = balls[i];
            var who = struck;
            var big = struckBig;
            struck = null;
            struckBig = null;
            if (who != null) Strike(b, who);
            else if (big != null && !big.gone) HitBig(big, b);
            // A clone is on this PC only: on the others the ball goes to pieces in the air, and leaves nothing hanging there.
            var told = note;
            if (who != null && told.who == 0) told.body = 1;
            course.Net?.SendSnow(told);
            ShowEnd(note, who, b.by, b.speed + Vector3.down * (L.SnowFall * b.age));
            Remove(i);
        }

        void Strike(Ball b, RagdollPawn who)
        {
            if (!byPawn.TryGetValue(who, out var t)) return;                    // a clone: only looks
            if (who.NetworkPuppet || (t.seat != null && (t.seat.Mounted || t.seat.Safe))) return;   // riding, or at the chess board
            Vector3 push = Flat(b.speed).normalized;
            float now = Time.time;
            if (b.stone && now >= t.spareUntil)
            {
                t.spareUntil = now + L.StoneSpare;
                who.TakeHit(push * L.StonePush + Vector3.up * 0.6f, L.StoneDown, 0f, true);
            }
            else
            {
                who.TakeHit(push * L.SnowPush, 0f, 0f, false);
                if (now >= t.swayAt)
                {
                    t.swayAt = now + SwayAgain;
                    who.Stagger(L.SnowSway);
                }
            }
            Cake(t);
            if (t.seat == null) course.Bots?.HitBySnow(who, b.by);
        }

        /// <summary>For the check and the film: a ball of `by`'s flies from one point at another.</summary>
        public void ThrowForTest(RagdollPawn by, Vector3 from, Vector3 at) => Launch(++nextBall, by, from, Towards(from, at, Flat(at - from).normalized), 0f);

        /// <summary>For the check: one more ball of `by`'s has hit this pawn, from in front.</summary>
        public void HitForTest(RagdollPawn who, RagdollPawn by) => Strike(new Ball { by = by, speed = who.Facing * -8f }, who);

        // ------------------------------------------------------------------ the balls on every screen

        Ball Launch(ushort id, RagdollPawn by, Vector3 from, Vector3 speed, float age)
        {
            if (balls.Count >= MostBalls) Remove(0);
            var b = new Ball { id = id, by = by, from = from, speed = speed, at = from, age = age, model = BallModel(), spin = UnityEngine.Random.onUnitSphere * 540f };
            b.model.position = At(b, age);
            balls.Add(b);
            Thrown++;
            ShowThrow(b);
            return b;
        }

        void Remove(int i)
        {
            var b = balls[i];
            balls.RemoveAt(i);
            if (b.model != null) Shelve(b.model);
        }

        /// <summary>A moment of the fight as the PC that simulates the yard tells it (YardNet), its time now on this screen.</summary>
        public void Play(in SnowNote note, RagdollPawn who, float late)
        {
            if (note.kind == SnowNote.Throw) { Launch(note.ball, who, note.at, note.way, Mathf.Max(0f, late)); return; }
            RagdollPawn by = null;
            Vector3 speed = -note.way * L.SnowSpeed;
            for (int i = balls.Count - 1; i >= 0; i--)
            {
                if (balls[i].id != note.ball) continue;
                by = balls[i].by;
                speed = balls[i].speed + Vector3.down * (L.SnowFall * balls[i].age);
                Remove(i);
            }
            ShowEnd(note, who, by, speed);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
