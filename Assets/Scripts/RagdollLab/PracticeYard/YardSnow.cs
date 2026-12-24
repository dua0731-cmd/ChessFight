using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The snowball fight in the practice yard (R1159; user 12-24: "눈싸움. 지금 겨울 시즌이잖아 ... 이 게임의 물리적인 그걸 잘
    /// 이용해가지고 막 눈을 뭉쳐가지고 눈싸움도 하고 ... 눈 사이에 몰래 돌을 넣어가지고 아프게 하는 그런 장난도"). In the drifts
    /// (YardSnowField) the snow key held packs a ball, the left click throws it where the player looks, and the key held once
    /// more works a stone into it. Whoever is hit is shoved and sways a moment, whatever side it is on; a stone knocks it down,
    /// and only then does anybody see that there was one. It rests on the matches' own hits (RagdollPawn.TakeHit, Stagger):
    /// a heavy piece goes less far, the king does not sway.
    ///   The hands are the pawn's (RagdollPawn.Snow.cs, SnowHands). The PC that simulates the yard steps them, throws, flies the
    ///   balls against its solid world and says what they hit; every other PC is told a ball's start and its end (YardNet.SendSnow)
    ///   and flies it by the same arc in between, so a ball costs two small packets.
    ///   Every screen by itself draws the snow on the ground and in the air, the balls in the hands and in flight, what they
    ///   leave where they land and on whom (YardSnow.Look.cs), and tells its own player what to press.
    ///   The practice bots throw back at whoever hit them (PracticeYardBots.Snow.cs).
    /// </summary>
    [DefaultExecutionOrder(110)]   // after the skeletons are drawn (RagdollVisualSync, 100), before the camera (150)
    public sealed partial class YardSnow : MonoBehaviour
    {
        /// <summary>A ball does not hit whoever threw it in its first moments (s), nor sways the same pawn again so soon.</summary>
        const float SelfAfter = 0.5f, SwayAgain = 0.8f;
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
            // What is drawn (YardSnow.Look.cs).
            public SnowPhase was;
            public bool stoneWas;
            public Transform ball;
            public float grown, armShare;
            public Vector3 ballAt, hold;           // hold: the ball in the pawn's own frame
            public Vector3 stood;                  // where it was at the last look at its steps, and when that was
            public float stepAt;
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

        /// <summary>The check and the film hold this PC's snow key (they press none).</summary>
        public static bool KeyForTest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => KeyForTest = false;

        /// <summary>For the check: balls thrown, and what they came to, as this screen has seen them.</summary>
        public int Thrown { get; private set; }
        public int Landed { get; private set; }
        public int HitsShown { get; private set; }
        public int StonesShown { get; private set; }
        public int InFlight => balls.Count;
        public RagdollPawn LastHit { get; private set; }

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
            }
        }

        // ------------------------------------------------------------------ who takes part

        void SyncThrowers()
        {
            for (int i = throwers.Count - 1; i >= 0; i--)
            {
                var t = throwers[i];
                if (t.pawn != null && (t.seat != null ? course.SeatOf(t.pawn) == t.seat : IsBot(t.pawn))) continue;
                if (t.pawn != null) t.pawn.Snow = null;
                byPawn.Remove(t.pawn);
                if (t.ball != null) Destroy(t.ball.gameObject);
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
            pawn.Snow = t.play;
            throwers.Add(t);
            byPawn[pawn] = t;
        }

        /// <summary>How much snow lies at a point of the map, 0 .. 1.</summary>
        public static float Cover(Vector3 at) => YardSnowField.Cover(at.x, at.z);

        /// <summary>Whether this pawn stands in snow deep enough to pack a ball of.</summary>
        public static bool OnSnow(RagdollPawn pawn) => YardSnowField.Enough(pawn.Hips.position - Vector3.up * pawn.standHeight);

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            if (course == null) return;
            SyncThrowers();
            var me = course.Local;
            // Where this PC's player aims, for whoever simulates its pawn: only asked while there is a ball to throw.
            if (me.Pawn != null && me.Pawn.Snow != null && me.Pawn.Snow.Hands.TakesClick) me.AimPoint = AimAt(me.Pawn);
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
            Tell();
        }

        void FixedUpdate()
        {
            if (course == null || course.Remote) return;
            float dt = Time.fixedDeltaTime;
            // On a vehicle or an eagle a pawn is only shown: its own step does not run, so its hands are emptied here.
            foreach (var t in throwers)
                if (t.pawn != null && (t.pawn.NetworkPuppet || (t.seat != null && t.seat.Mounted))) t.play.Hands.Drop();
            for (int i = balls.Count - 1; i >= 0; i--) Fly(i, dt);
        }

        // ------------------------------------------------------------------ the aim

        // The point in the world under the middle of this PC's screen: the first thing the view meets past its own pawn - a pawn a
        // little beside it counts too - or, looking at the sky, some way along it.
        Vector3 AimAt(RagdollPawn mine)
        {
            var orbit = course.Orbit;
            Vector3 body = mine.Hips.position + Vector3.up * 0.3f;
            if (orbit == null) return body + mine.Facing * L.SnowAimSky;
            Vector3 eye = orbit.transform.position, look = orbit.transform.forward;
            float past = Mathf.Max(0f, Vector3.Dot(body - eye, look)) + 0.3f;
            float best = L.SnowAimFar + past;
            bool met = false;
            int n = Physics.RaycastNonAlloc(eye + look * past, look, hits, L.SnowAimFar, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider == null || mine.Owns(hits[i].collider) || hits[i].distance + past >= best) continue;
                best = hits[i].distance + past;
                met = true;
            }
            Vector3 at = eye + look * (met ? best : past + L.SnowAimSky);
            RagdollPawn near = null;
            float nearest = met ? best : L.SnowAimFar;
            foreach (var t in throwers)
            {
                if (t.pawn == null || t.pawn == mine || t.pawn.Hips == null || !t.pawn.isActiveAndEnabled) continue;
                Vector3 middle = t.pawn.Hips.position + Vector3.up * 0.25f;
                float along = Vector3.Dot(middle - eye, look);
                if (along < past || along > nearest + 0.5f) continue;
                // A third of a metre to the side near by, a little more far off (some 2 degrees).
                if ((eye + look * along - middle).magnitude > 0.3f + along * 0.035f) continue;
                nearest = along;
                near = t.pawn;
            }
            return near != null ? near.Hips.position + Vector3.up * 0.25f : at;
        }

        // ------------------------------------------------------------------ throwing (the PC that simulates the yard)

        void OnHands(RagdollPawn pawn, SnowStep step)
        {
            if (step != SnowStep.Thrown || course.Remote || !byPawn.TryGetValue(pawn, out var t)) return;
            Vector3 chest = pawn.bodies[(int)BodyId.Chest].position, hand = pawn.bodies[(int)BodyId.HandR].position;
            Vector3 way = Flat(t.play.Aim - chest);
            way = way.sqrMagnitude > 0.04f ? way.normalized : pawn.Facing;
            // From the hand as it comes over; still behind the body (it was turning): from in front of the shoulder.
            Vector3 from = hand + way * 0.12f;
            if (Vector3.Dot(Flat(from - chest), way) < 0.1f) from = chest + way * 0.24f + Vector3.up * 0.16f + Vector3.Cross(Vector3.up, way) * 0.12f;
            Vector3 to = t.play.Aim - from;
            float flat = Mathf.Max(0.5f, Vector3.Dot(to, way));
            float angle = (float)SnowRules.Angle(flat, to.y, L.SnowSpeed, L.SnowFall);
            Vector3 dir = Flat(t.play.Aim - from);
            dir = dir.sqrMagnitude > 0.04f && Vector3.Dot(dir, way) > 0f ? dir.normalized : way;
            Vector3 speed = dir * (Mathf.Cos(angle) * L.SnowSpeed) + Vector3.up * (Mathf.Sin(angle) * L.SnowSpeed);
            var ball = Launch(++nextBall, pawn, from, speed, 0f);
            ball.stone = t.play.Hands.Stone;
            course.Net?.SendSnow(new SnowNote { kind = SnowNote.Throw, ball = ball.id, who = course.Net.NumberOf(pawn), at = from, way = speed });
            // Something between the chest and the hand (thrown with the nose to a wall): it ends there.
            if (Meets(ball, chest, from, out var note)) End(balls.IndexOf(ball), note);
        }

        static Vector3 At(Ball b, float age) => b.from + b.speed * age + Vector3.down * (0.5f * L.SnowFall * age * age);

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

        // The first thing a ball meets from one point to the next (its thrower not, in the first moments).
        bool Meets(Ball b, Vector3 from, Vector3 to, out SnowNote note)
        {
            note = default;
            Vector3 way = to - from;
            float far = way.magnitude;
            if (far < 1e-4f) return false;
            way /= far;
            float best = far + 0.001f;
            bool met = false;
            RagdollPawn who = null;
            Rigidbody moved = null;
            Vector3 at = to, normal = -way;
            int body = 0;
            int n = Physics.SphereCastNonAlloc(from, L.SnowballRadius * 0.8f, way, hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.distance >= best) continue;
                RagdollPawn.ColliderOwner.TryGetValue(h.collider, out var owner);
                if (owner == b.by && owner != null && b.age < SelfAfter) continue;
                bool within = h.distance <= 0f && h.point == Vector3.zero;   // it began inside it
                if (within && owner == null) continue;
                best = h.distance;
                met = true;
                who = owner;
                at = within ? from : h.point;
                normal = within ? -way : h.normal;
                moved = h.rigidbody;
                body = who != null ? PartOf(who, h.collider) : h.rigidbody != null || h.collider.GetComponentInParent<YardEagle>() != null ? 1 : 0;
            }
            // The pieces are drawn larger than the bodies that stand for them (RagdollPawn.PieceScale.cs): a ball that goes through
            // what is seen of one hits it.
            foreach (var t in throwers)
            {
                if (t.pawn == null || t.pawn.Hips == null || !t.pawn.isActiveAndEnabled || t.pawn.Piece == PieceKind.Pawn) continue;
                if (t.pawn == b.by && b.age < SelfAfter) continue;
                if (!Through(t.pawn, from, way, Mathf.Min(best, far), out float along, out Vector3 point, out Vector3 side, out int part)) continue;
                best = along;
                met = true;
                who = t.pawn;
                at = point;
                normal = side;
                moved = null;
                body = part;
            }
            if (!met) return false;
            if (who == null && moved != null && !moved.isKinematic) moved.AddForceAtPosition(b.speed * BallMass, at, ForceMode.Impulse);
            note = new SnowNote
            {
                kind = SnowNote.End, ball = b.id, body = (byte)body, at = at, way = normal, stone = b.stone, who = who != null && course.Net != null ? course.Net.NumberOf(who) : 0,
            };
            struck = who;
            return true;
        }

        RagdollPawn struck;   // whom the last Meets met (offline nobody has a number)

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
            struck = null;
            if (who != null) Strike(b, who);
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
            if (t.seat == null) course.Bots?.HitBySnow(who, b.by);
        }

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
