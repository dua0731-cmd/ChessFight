using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Rolled along (R1159 ③; user 12-25: "굴리던 눈덩이가 어느 정도 커지면은 이제 저걸 거기에 파묻혀가지고 같이 굴릴 수도 있게 하면
    /// 어떨까?"). A ball that has grown to SnowRules.SwallowFrom takes in whoever it meets on its way, pushed along or sent off. They
    /// are buried in it, only head, hands, hem and shoes out, and go round with it - under it, up behind it and over the top - until they
    /// have worked themselves loose (every press of jump or of the left button; SnowHold has the times), or it goes to pieces. The
    /// larger it is the more of them it holds. Whoever dives into one of that size, a snowman's too, sticks in it head first.
    ///   On the PC that simulates the yard whoever is in one is no body of the physics' meanwhile: it is posed from here every
    ///   frame (RagdollPawn.GoIntoSnow, ApplyNetworkPose) - the trunk in the ball's skin, pressed into it where the floor, a wall
    ///   or its roller leaves no room, and four limbs that swing and kick. The other PCs are sent that pose like any other, and one
    ///   bit that says who is in one (YardWire.People). The view, the words and the snow that flies are every screen's own.
    /// </summary>
    public sealed partial class YardSnow
    {
        /// <summary>It takes in whom its skin comes so near to (m, from the middle of the body), and who is that much ahead of it (the
        /// cosine).</summary>
        const float TakesAt = 0.3f, TakesAhead = 0.25f;
        /// <summary>The middle of a body in it lies so far under its skin: the trunk is buried, and the head, the mittens, the hem and
        /// the shoes are out of it. Two of them are so far apart (m), and it is in after so long (s).</summary>
        const float LodgedIn = 0.18f, LodgedApart = 0.62f, InSeconds = 0.16f;
        /// <summary>How far its head leans out of the ball (degrees), and how much less of that a taller piece does, for every pawn's
        /// height it is taller.</summary>
        const float LeansOut = 12f, TallLeansLess = 40f;
        /// <summary>One that went in head first: how far out of it its hips stay (m).</summary>
        const float LegsOut = 0.14f;
        /// <summary>How thick the trunk, the head, its top and a limb are where they are pressed against something, and how long a limb
        /// is (m); how softly the body gives way to what it only grazes; and how far limbs point out of the ball at least.</summary>
        const float TrunkThick = 0.22f, HeadThick = 0.2f, TopThick = 0.13f, LimbThick = 0.07f, LimbLong = 0.27f, Grazes = 0.08f, LimbsOut = 0.5f;
        /// <summary>Out of it again: how fast away from it and up (m/s), how much of its speed they keep, and how long they lie there
        /// (s).</summary>
        const float OutFast = 2.4f, OutUp = 3.2f, OutKeeps = 0.45f, OutDown = 0.4f;

        // The limbs: which part of the body, how it lies at rest there, and where it points in the body's frame when it is in a ball
        // (out of the snow), or in one head first.
        static readonly BodyId[] LimbPart = { BodyId.ArmL, BodyId.ArmR, BodyId.ThighL, BodyId.ThighR };
        static readonly Vector3[] LimbBind = { Vector3.left, Vector3.right, Vector3.down, Vector3.down };
        static readonly Vector3[] LimbOut = { new Vector3(-.8f, .5f, 1.05f), new Vector3(.8f, .5f, 1.05f), new Vector3(-.36f, -.45f, 1.05f), new Vector3(.36f, -.45f, 1.05f) };
        static readonly Vector3[] LimbFirst = { new Vector3(-.5f, .85f, .1f), new Vector3(.5f, .85f, .1f), new Vector3(-.3f, -1f, .1f), new Vector3(.3f, -1f, .1f) };

        // Somebody in a ball, on the PC that simulates the yard.
        sealed class Lodged
        {
            public Big big;
            public int ball;                       // which of its balls
            public RagdollPawn by;                 // whoever rolled it then, or had sent it off
            public Vector3 way, up;                // in that ball's own frame: from its middle out through the body's, and where the head points
            public bool headFirst, posed;
            public float since, pressed, kicks, beat, nextKick;   // how far it is pressed into it (m), how hard it kicks just now
            public readonly Vector3[] limbs = new Vector3[4], swing = new Vector3[4];   // where each points in the world, and how fast that turns
            public readonly RagdollPose pose = new RagdollPose();
            public Vector3 fromHips;               // as it was when it was taken in
            public readonly Quaternion[] from = new Quaternion[RagdollPawn.Count];
        }

        // What leaves no room beside a ball: a point of it, and the way back to the open.
        struct Side { public Vector3 at, normal; }

        readonly List<Side> sides = new List<Side>();
        System.Func<Transform, Vector3?> steady, steadyBefore;
        int largeSeen;
        bool largeWas;

        /// <summary>For the check: how many are in a ball now, how many went into one, as this screen has seen them, and which ball
        /// this pawn is in (0: none), on the PC that simulates the yard.</summary>
        public int InBalls { get { int n = 0; foreach (var t in throwers) if (t.play.Rolled) n++; return n; } }
        public int WentIn { get; private set; }
        public ushort BallRound(RagdollPawn pawn) => pawn != null && byPawn.TryGetValue(pawn, out var t) && t.lodged != null ? t.lodged.big.id : (ushort)0;

        // ------------------------------------------------------------------ into it (the PC that simulates the yard)

        // Whether a ball may have this one now: on the ground and its own.
        bool MayTake(Big b, Thrower t, float now)
        {
            var p = t.pawn;
            if (t == b.by || t.lodged != null || !t.trap.Free || p == null || p.Hips == null || !p.isActiveAndEnabled || p.NetworkPuppet) return false;
            if ((p == b.kicker && now - b.kickedAt < KickerSpared) || (t.seat != null && (t.seat.Mounted || t.seat.Safe))) return false;
            if (p.Climbing || p.Floating || p.OnRope || p.OuterFlying || p.SkillRunning || p.SkillBound) return false;
            foreach (var e in course.Eagles) if (e != null && e.Carried == p) return false;
            return true;
        }

        // A large one on its way: whoever it comes upon goes into it.
        void Swallow(Big b, float now)
        {
            float r = b.round[0], fast = b.was.magnitude;
            if (r < SnowRules.SwallowFrom || fast < SnowRules.SwallowSpeed) return;
            foreach (var t in throwers)
            {
                if (!MayTake(b, t, now)) continue;
                Vector3 low = t.pawn.Hips.position, along = Of(t.pawn, BodyId.Head, .18f) - low;
                Vector3 to = low + along * Mathf.Clamp01(Vector3.Dot(b.at - low, along) / Mathf.Max(1e-4f, along.sqrMagnitude)) - b.at;
                float far = to.magnitude;
                if (far > r + TakesAt + fast * Time.fixedDeltaTime || far < 1e-3f || Vector3.Dot(to, b.was) < far * fast * TakesAhead) continue;
                TakeIn(b, 0, t, false, now);   // (no room for one more: it runs into them, as a smaller one does)
            }
        }

        // Somebody diving, or flying limp, into a loose one of that size.
        void Dives(Big b, float now)
        {
            if (b.round[0] < SnowRules.SwallowFrom) return;
            foreach (var t in throwers)
            {
                var p = t.pawn;
                if (p == null || (!p.Diving && p.State != PawnState.Ragdoll) || !MayTake(b, t, now)) continue;
                Vector3 way = p.Hips.linearVelocity;
                if (Flat(way).sqrMagnitude < CrashFrom * CrashFrom || Vector3.Dot(way, b.at - p.Hips.position) < 0f || ReachedBall(b, p, way) < 0) continue;
                TakeIn(b, 0, t, p.Diving, now);
            }
        }

        // Which of its balls a body on its way like that comes against now (-1: none).
        static int ReachedBall(Big b, RagdollPawn pawn, Vector3 way)
        {
            Vector3 hips = pawn.Hips.position + way * 0.04f, head = pawn.bodies[(int)BodyId.Head].position + way * 0.04f;
            for (int i = b.count - 1; i >= 0; i--)
                if ((head - Middle(b, i)).magnitude < b.round[i] + 0.3f || (hips - Middle(b, i)).magnitude < b.round[i] + 0.36f) return i;
            return -1;
        }

        bool TakeIn(Big b, int ball, Thrower t, bool headFirst, float now)
        {
            float r = b.round[ball];
            int there = 0;
            foreach (var other in throwers) if (other.lodged != null && other.lodged.big == b && other.lodged.ball == ball) there++;
            if (there >= Mathf.Max(1, SnowRules.Holds(r))) return false;
            var pawn = t.pawn;
            Frame(b, ball, out Vector3 middle, out Quaternion turn);
            Quaternion back = Quaternion.Inverse(turn);
            Vector3 way = (headFirst ? pawn.bodies[(int)BodyId.Head].position : pawn.bodies[(int)BodyId.Chest].position) - middle;
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.up;
            Vector3 up = Of(pawn, BodyId.Head, .18f) - pawn.Hips.position;
            up -= way * Vector3.Dot(up, way);
            if (up.sqrMagnitude < 0.01f) up = Vector3.Cross(way, Mathf.Abs(way.x) < 0.8f ? Vector3.right : Vector3.forward);
            up.Normalize();
            // Beside those that are in it already.
            float apart = LodgedApart / r;
            bool room = false;
            for (int i = 0; i < 11 && !room; i++)
            {
                Vector3 one = Quaternion.AngleAxis((i + 1) / 2 * (i % 2 == 0 ? 0.6f : -0.6f) * apart * Mathf.Rad2Deg, up) * way;
                room = true;
                foreach (var other in throwers)
                    if (other.lodged != null && other.lodged.big == b && other.lodged.ball == ball && Vector3.Angle(other.lodged.way, back * one) * Mathf.Deg2Rad < apart) room = false;
                if (room) way = one;
            }
            if (!room) return false;

            if (t.roll != null) LetGo(t);
            t.coat.Free();
            t.play.Buried = false;
            var l = new Lodged
            {
                big = b, ball = ball, by = b.by != null ? b.by.pawn : b.kicker, way = back * way, up = back * up, headFirst = headFirst, since = now,
                beat = Random.value * 9f, nextKick = now + Random.Range(0.8f, 1.5f), fromHips = pawn.Hips.transform.position,
            };
            for (int i = 0; i < RagdollPawn.Count; i++) l.from[i] = pawn.bodies[i].transform.rotation;
            for (int i = 0; i < 4; i++) l.limbs[i] = pawn.bodies[(int)LimbPart[i]].transform.rotation * LimbBind[i];
            l.pose.state = 1;
            l.pose.stamina = pawn.Stamina;
            pawn.GoIntoSnow();
            t.lodged = l;
            t.trap.Take();
            t.play.Rolled = true;
            b.touched = bigsChanged = now;
            PoseIn(t, 0f);
            return true;
        }

        // The middle of one of a big one's balls as it is drawn now, and how that is turned.
        void Frame(Big b, int ball, out Vector3 middle, out Quaternion turn)
        {
            if (b.count == 1)
            {
                middle = b.root.position;
                turn = b.root.rotation;
                return;
            }
            if (ball <= 0)
            {
                middle = b.balls[0] != null ? b.balls[0].position : b.root.position;   // (pressed flat for a moment as one lands on it)
                turn = b.rolled;
                return;
            }
            Transform on = b.tilt != null ? b.tilt : b.root;
            bool hops = HopPlace(b, ball, Time.time, out Vector3 at, out Quaternion turned);
            middle = on.TransformPoint(at);
            turn = hops || b.balls[ball] == null ? on.rotation * turned : b.balls[ball].rotation;
        }

        // ------------------------------------------------------------------ in it (the PC that simulates the yard)

        // Every physics step: who has come loose.
        void StepRolled(float dt)
        {
            float now = Time.time;
            foreach (var t in throwers)
            {
                if (t.adopt) Adopt(t, now);
                var l = t.lodged;
                if (l == null) { t.trap.Step(dt); continue; }
                if (!StillIn(t)) continue;
                int presses = t.pawn.TakeSnowPresses();
                if (t.seat == null && now >= l.nextKick)
                {
                    presses++;   // a practice bot does not like it either
                    l.nextKick = now + Random.Range(0.3f, 0.75f);
                }
                if (presses > 0)
                {
                    l.kicks = 1f;
                    Wriggle(t, now);
                }
                if (t.trap.Step(dt, presses)) PopOut(t, Vector3.zero);
            }
        }

        // Its pawn is where it was put: not back at the start (R, off the map), stood down or on a vehicle meanwhile.
        bool StillIn(Thrower t)
        {
            var p = t.pawn;
            if (p != null && p.isActiveAndEnabled && p.NetworkPuppet && (!t.lodged.posed || p.State == PawnState.Ragdoll)) return true;
            Unlodge(t);
            return false;
        }

        // Every frame, from where the ball is drawn now: before the skeletons are (RagdollVisualSync).
        void PoseRolled(float dt)
        {
            foreach (var t in throwers) if (t.lodged != null && StillIn(t)) PoseIn(t, dt);
        }

        void PoseIn(Thrower t, float dt)
        {
            var l = t.lodged;
            var b = l.big;
            var pawn = t.pawn;
            float r = b.round[l.ball], now = Time.time;
            dt = Mathf.Min(dt, 0.05f);
            Frame(b, l.ball, out Vector3 middle, out Quaternion turn);
            Vector3 way = turn * l.way, up = turn * l.up;
            l.kicks = Mathf.MoveTowards(l.kicks, 0f, dt * 2.6f);
            l.beat += dt * (11f + 7f * l.kicks);

            // The trunk lies in it along its skin, face out, the head leaning out of it; or it is straight down in it.
            SidesOf(b, l.ball, middle, way, r + LegsOut + TrunkThick + 0.1f);
            float stands = l.headFirst ? r + LegsOut : r - LodgedIn, bent = l.headFirst ? 0f : Mathf.Min(0.12f / stands, 0.5f);
            Vector3 hipsWay = way * Mathf.Cos(bent) - up * Mathf.Sin(bent), hipsUp = l.headFirst ? -way : up * Mathf.Cos(bent) + way * Mathf.Sin(bent);
            float sway = Mathf.Sin(l.beat * 0.55f), tall = RagdollPawn.PieceHeightOverPawn(pawn.Piece), lean = l.headFirst ? 0f : LeansOut - TallLeansLess * (tall - 1f);
            Quaternion body = Quaternion.LookRotation(l.headFirst ? up : hipsWay, hipsUp);
            Quaternion chest = body * Quaternion.Euler(lean, 5f * sway, (4f + 8f * l.kicks) * sway);
            Quaternion head = chest * Quaternion.Euler(9f * Mathf.Sin(l.beat * 0.8f), 24f * Mathf.Sin(l.beat * 0.37f), 10f * sway);

            // Where the floor, a wall or its roller leaves no room for the thick of it, it is pressed so much further in; and comes
            // out again softly.
            Vector3 hips = middle + hipsWay * stands, neck = hips + hipsUp * 0.07f + chest * Vector3.up * 0.28f;
            float pressed = 0f;
            foreach (var side in sides)
            {
                float lacks = Lacks(side, hips, TrunkThick), toward = -Vector3.Dot(hipsWay, side.normal);   // (toward: how far a step inwards takes it from there)
                if (!l.headFirst)
                    lacks = Mathf.Max(lacks, Mathf.Max(Lacks(side, hips - hipsUp * 0.1f, TrunkThick),
                                                       Mathf.Max(Lacks(side, neck + head * Vector3.up * 0.2f, HeadThick), Lacks(side, neck + head * Vector3.up * (tall - 0.74f), TopThick))));
                if (lacks > 0f && toward > 0f) pressed = Mathf.Max(pressed, lacks * toward / (toward * toward + Grazes));
            }
            pressed = Mathf.Min(pressed, stands - 0.12f);
            l.pressed = pressed > l.pressed ? pressed : Mathf.Lerp(pressed, l.pressed, Mathf.Exp(-9f * dt));
            hips -= hipsWay * l.pressed;

            // Arms and legs: they swing after the body, hang, and kick.
            for (int i = 0; i < 4; i++)
            {
                float beat = l.beat + i * 1.9f, wild = 0.5f + 0.7f * l.kicks;
                Vector3 kick = l.headFirst ? new Vector3(0f, 0f, Mathf.Sin(beat) * (i < 2 ? 0.1f : 0.75f))
                             : i < 2 ? new Vector3(0f, 0.8f * Mathf.Sin(beat), 0.3f * Mathf.Cos(beat * 0.7f)) : new Vector3(0f, 0.3f * Mathf.Cos(beat), 0.7f * Mathf.Sin(beat));
                Vector3 want = (body * ((l.headFirst ? LimbFirst : LimbOut)[i] + kick * wild) + Vector3.down * 0.3f).normalized;
                l.swing[i] += ((want - l.limbs[i]) * 170f - l.swing[i] * 15f) * dt;
                Vector3 limb = l.limbs[i] + l.swing[i] * dt;
                if (!l.headFirst) limb += way * Mathf.Max(0f, LimbsOut - Vector3.Dot(limb, way));   // out of the snow
                Vector3 joint = pawn.bodies[(int)LimbPart[i]].transform.position;
                foreach (var side in sides)
                    limb += side.normal * Mathf.Max(0f, LimbThick - Vector3.Dot(joint + limb * LimbLong - side.at, side.normal)) / LimbLong;
                l.limbs[i] = limb.sqrMagnitude > 1e-4f ? limb.normalized : way;
            }

            var turns = l.pose.rotations;
            turns[(int)BodyId.Hips] = body;
            turns[(int)BodyId.Chest] = chest;
            turns[(int)BodyId.Head] = head;
            for (int i = 0; i < 4; i++)
            {
                Quaternion on = i < 2 ? chest : body, limb = on * Quaternion.FromToRotation(LimbBind[i], Quaternion.Inverse(on) * l.limbs[i]);
                turns[(int)LimbPart[i]] = limb;
                turns[(int)LimbPart[i] + 1] = i < 2 ? limb : limb * Quaternion.Euler(18f + 22f * Mathf.Sin(l.beat + i * 1.9f), 0f, 0f);
            }
            // From how it stood to there.
            float share = Mathf.Clamp01((now - l.since) / InSeconds);
            if (share < 1f)
            {
                share = Smoothed(share);
                hips = Vector3.Lerp(l.fromHips, hips, share);
                for (int i = 0; i < turns.Length; i++) turns[i] = Quaternion.Slerp(l.from[i], turns[i], share);
            }
            l.pose.hips = hips;
            l.pose.piece = (byte)pawn.Piece;
            pawn.ApplyNetworkPose(l.pose);
            l.posed = true;
        }

        // The floor under a ball, whoever rolls it, and a wall it goes along on this one's side.
        void SidesOf(Big b, int ball, Vector3 middle, Vector3 way, float far)
        {
            sides.Clear();
            float r = b.round[ball];
            if (ball == 0 && Solid(middle, Vector3.down, r + 0.6f, out var floor)) sides.Add(floor);
            if (Mathf.Abs(way.y) < 0.8f && Solid(middle, way, far, out var wall) && wall.normal.y < 0.5f) sides.Add(wall);
            var by = b.by != null ? b.by.pawn : null;
            if (by == null || by.Hips == null) return;
            Vector3 to = Flat(middle - by.Hips.position);
            if (to.sqrMagnitude > 1e-4f) sides.Add(new Side { at = by.Hips.position + to.normalized * 0.16f, normal = to.normalized });
        }

        // The first of what stands fast on that way.
        bool Solid(Vector3 from, Vector3 way, float far, out Side side)
        {
            side = default;
            float nearest = float.MaxValue;
            int n = Physics.RaycastNonAlloc(from, way, hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider == null || hits[i].rigidbody != null || hits[i].distance >= nearest || hits[i].distance <= 0f) continue;
                nearest = hits[i].distance;
                side = new Side { at = hits[i].point, normal = hits[i].normal };
            }
            return nearest < float.MaxValue;
        }

        // How much room something so thick lacks there (m).
        static float Lacks(in Side side, Vector3 at, float thick) => thick - Vector3.Dot(at - side.at, side.normal);

        // ------------------------------------------------------------------ out of it (the PC that simulates the yard)

        // Everybody in one that is gone, or going to pieces.
        void LetOut(Big b, Vector3 push)
        {
            foreach (var t in throwers) if (t.lodged != null && t.lodged.big == b) PopOut(t, push);
        }

        // Loose: out it flies, limp for a moment, and no ball takes it in again so soon.
        void PopOut(Thrower t, Vector3 push)
        {
            var l = t.lodged;
            var pawn = t.pawn;
            if (l == null) return;
            t.trap.Out();
            if (pawn == null || pawn.Hips == null || !pawn.isActiveAndEnabled || !pawn.NetworkPuppet) { Unlodge(t); return; }
            var b = l.big;
            Frame(b, l.ball, out Vector3 middle, out Quaternion turn);
            Vector3 way = turn * l.way, hips = l.pose.hips, speed = b.body != null && !b.body.isKinematic ? b.body.linearVelocity : Vector3.zero;
            bool floored = Solid(middle, Vector3.down, b.round[l.ball] + 1.2f + (l.ball > 0 ? middle.y - b.at.y : 0f), out var floor);
            Vector3 at = middle + way * (b.round[l.ball] + 0.36f), off = way;
            if (floored)
            {
                // Under it or against something: beside it, on the side it is on already if there is room.
                Vector3 level = Flat(way);
                level = level.sqrMagnitude > 0.02f ? level.normalized : Vector3.Cross(Vector3.up, Flat(speed).sqrMagnitude > 0.04f ? Flat(speed).normalized : Vector3.forward);
                for (int i = way.y > 0f ? -1 : 0; i < 8; i++)
                {
                    if (i >= 0)
                    {
                        off = Quaternion.Euler(0f, (i + 1) / 2 * (i % 2 == 0 ? 45f : -45f), 0f) * level;
                        float high = floor.at.y + 0.5f - (middle.y - b.round[l.ball]);
                        at = new Vector3(middle.x, floor.at.y + 0.5f, middle.z) + off * ((high < b.round[l.ball] ? Girth(b.round[l.ball], high) : b.round[l.ball]) + 0.42f);
                    }
                    if (Open(pawn, middle, at)) break;
                    if (i == 7) { off = Vector3.up; at = middle + Vector3.up * (b.round[l.ball] + 0.5f); }   // nowhere: on top of it
                }
            }
            // As it lies in the ball, moved there, and no part of it under the floor.
            float lift = 0f;
            if (floored)
                foreach (var part in pawn.bodies) lift = Mathf.Max(lift, floor.at.y + 0.16f - (part.transform.position.y + at.y - hips.y));
            l.pose.hips = at + Vector3.up * lift;
            pawn.ApplyNetworkPose(l.pose);
            Unlodge(t);
            pawn.Knockdown("눈덩이에서 빠져나옴", OutDown);
            pawn.AddVelocity(off * OutFast + Vector3.up * OutUp + speed * OutKeeps + push);
            if (t.seat == null) course.Bots?.HitBySnow(pawn, l.by);   // that one minds
            if (!b.gone && l.ball == 0) Pass(b, t);
        }

        // Whether a body has room there, and nothing stands between.
        bool Open(RagdollPawn pawn, Vector3 from, Vector3 at)
        {
            Vector3 way = at - from;
            if (Solid(from, way.normalized, way.magnitude + 0.2f, out _)) return false;
            int n = Physics.OverlapSphereNonAlloc(at, 0.27f, around, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (around[i] == null || pawn.Owns(around[i])) continue;
                if (around[i].attachedRigidbody == null || OfBody(around[i].attachedRigidbody) is Big other && other.count > 1) return false;
            }
            return true;
        }

        // Its own body again, where it is.
        void Unlodge(Thrower t)
        {
            if (t.lodged == null) return;
            t.lodged = null;
            t.trap.Out();
            t.play.Rolled = false;
            if (t.pawn != null && t.pawn.Hips != null) t.pawn.ComeOutOfSnow();
        }

        // One with people in it goes up on another, whose balls it is from now on, from the one numbered `first` up.
        void GoUp(Big top, Big low, int first)
        {
            foreach (var t in throwers)
            {
                var l = t.lodged;
                if (l == null || l.big != top) continue;
                Frame(top, l.ball, out _, out Quaternion was);
                Reseat(l, was, top.turn);   // (on its way up it is all one, turned as it stood or had rolled: ShowHop)
                l.big = low;
                l.ball += first;
            }
        }

        // The topmost ball of one, turned so, comes off it and is one by itself.
        void ComeOff(Big b, int ball, Quaternion was, Big head)
        {
            foreach (var t in throwers)
            {
                var l = t.lodged;
                if (l == null || l.big != b || l.ball != ball) continue;
                Reseat(l, was, head.turn);
                l.big = head;
                l.ball = 0;
            }
        }

        // One of its balls gets a face, and is turned that way from one moment to the next (Dress).
        void FaceOn(Big b, int ball, Quaternion was, Quaternion turn)
        {
            foreach (var t in throwers) if (t.lodged != null && t.lodged.big == b && t.lodged.ball == ball) Reseat(t.lodged, was, turn);
        }

        // The ball one is in is another way round than it was: that one stays where it is.
        static void Reseat(Lodged l, Quaternion was, Quaternion turn)
        {
            Quaternion back = Quaternion.Inverse(turn) * was;
            l.way = back * l.way;
            l.up = back * l.up;
        }

        // The yard changes hands (Clear). Whoever this PC held in a ball is let go of where it is - it goes on being drawn in it, as
        // the next one says; and that one, which drew them in it until now, takes them in again as soon as it steps them (Adopt).
        void HandOver(Thrower t)
        {
            t.adopt = course.Remote && t.play.Rolled;
            if (t.lodged == null) return;
            Unlodge(t);
            t.play.Rolled = true;
        }

        // This PC simulates the yard from now on: whoever was drawn in a ball goes on being in it.
        void Adopt(Thrower t, float now)
        {
            t.adopt = false;
            t.play.Rolled = false;
            if (t.pawn == null || t.pawn.Hips == null || t.pawn.NetworkPuppet) return;
            var b = RoundIt(t.pawn, out int ball);
            if (b != null) TakeIn(b, ball, t, false, now);
        }

        // ------------------------------------------------------------------ on every screen

        // The ball this pawn is in, as near as one can see: the one whose skin its hips are nearest to.
        Big RoundIt(RagdollPawn pawn, out int ball)
        {
            ball = 0;
            Big best = null;
            float nearest = 0.8f;
            foreach (var b in bigs)
                for (int i = 0; i < b.count; i++)
                {
                    if (b.round[i] < SnowRules.SwallowFrom * 0.9f) continue;
                    float off = Mathf.Abs((pawn.Hips.transform.position - Middle(b, i)).magnitude - b.round[i]);
                    if (off >= nearest) continue;
                    nearest = off;
                    best = b;
                    ball = i;
                }
            return best;
        }

        // The big one a pawn has its hands on, as every screen sees it.
        Big InHands(RagdollPawn pawn)
        {
            if (pawn == null || pawn.Hips == null || pawn.Snow == null || pawn.Snow.Hands.Phase != SnowPhase.Rolling) return null;
            Big best = null;
            float nearest = KeepReach + 0.3f;
            foreach (var b in bigs)
            {
                float off = b.held ? Off(b, pawn) : nearest;
                if (off >= nearest) continue;
                nearest = off;
                best = b;
            }
            return best;
        }

        // Whether this PC's player rolls it, or has just sent it off.
        bool Mine(Big b) => InHands(course.Pawn) == b || (b.kicker != null && b.kicker == course.Pawn && Time.time - b.kickedAt < 6f);

        void DrawRolled(float now)
        {
            // This PC's player has rolled one until it is large enough: told the first few times.
            var own = largeSeen < 2 ? InHands(course.Pawn) : null;
            bool large = own != null && own.round[0] >= SnowRules.SwallowFrom;
            if (large && !largeWas)
            {
                largeSeen++;
                Sound(chime, own.root.position, 0.45f, 0.84f);
                PracticeYardHud.Current?.Notice(Loc.T("눈덩이가 커졌습니다! 이제 부딪치는 상대를 파묻어 함께 굴립니다."), 4f);
            }
            largeWas = large;
            foreach (var t in throwers)
            {
                var pawn = t.pawn;
                bool rolled = t.play.Rolled && pawn != null && pawn.Hips != null && pawn.isActiveAndEnabled;
                if (rolled != t.rolledWas)
                {
                    t.rolledWas = rolled;
                    if (rolled) ShowIn(t, now); else if (pawn != null && pawn.Hips != null && pawn.isActiveAndEnabled) ShowOut(t, now);
                }
                if (!rolled) continue;
                var b = RoundIt(pawn, out int ball);
                if (b == null) continue;
                Vector3 middle = Middle(b, ball), way = (pawn.Hips.transform.position - middle).normalized;
                bool mine = t.seat != null && t.seat == course.Local;
                // This PC's own player sees its presses at once, whoever simulates them.
                if (mine && course.Remote)
                {
                    int presses = (t.seat.Jump ? 1 : 0) + (t.seat.Dive ? 1 : 0);
                    t.trap.Step(Time.deltaTime, presses);
                    if (presses > 0) Wriggle(t, now);
                }
                // Once every turn it goes under it.
                bool under = way.y < (t.under ? -0.55f : -0.75f);
                if (under && !t.under && now - t.underAt > 0.4f && b.fast > 0.4f)
                {
                    t.underAt = now;
                    Vector3 foot = middle + Vector3.down * (b.round[ball] - 0.08f);
                    Sound(crunch, foot, 0.7f, 0.62f);
                    Sound(thud, foot, 0.4f, 0.5f);
                    Powder(foot, Vector3.up * 0.8f, 7, 1.4f, 0.32f);
                    Crumbs(foot, Vector3.up * 0.7f, 6, 1.5f, 0.7f);
                    if (mine) PawnRushCourseSkills.Current?.ShakeView(0.07f, 0.16f);
                }
                t.under = under;
            }
        }

        // It wriggles in there, and the snow round it gives a little.
        void Wriggle(Thrower t, float now)
        {
            if (now - t.wriggledAt < 0.09f) return;
            t.wriggledAt = now;
            // Over its chest, on the skin of the ball.
            Vector3 at = Of(t.pawn, BodyId.Chest, 0.1f), way = Vector3.up;
            var b = RoundIt(t.pawn, out int ball);
            if (b != null)
            {
                Vector3 middle = Middle(b, ball);
                way = (at - middle).normalized;
                at = middle + way * (b.round[ball] + 0.03f);
            }
            Crumbs(at, way * 0.9f + Vector3.up * 0.5f, 6, 1.6f, 0.7f);
            Powder(at, way * 0.5f + Vector3.up * 0.3f, 3, 0.9f, 0.26f);
            Sound(pat, at, 0.4f, Random.Range(0.8f, 0.95f));
        }

        void ShowIn(Thrower t, float now)
        {
            WentIn++;
            ShakeOff(t, now);
            t.under = false;
            t.underAt = now;
            t.lay = true;   // (it is down: nobody has bowled it over, Strikes)
            var b = RoundIt(t.pawn, out int ball);
            Vector3 at = Of(t.pawn, BodyId.Chest, 0.05f), way = b != null ? (at - Middle(b, ball)).normalized : Vector3.up;
            for (int i = 0; i < 5; i++) Powder(at + Random.insideUnitSphere * 0.3f, way * 1.2f + Vector3.up * 0.4f, 4, 1.4f, 0.42f);
            Crumbs(at, way * 1.2f + Vector3.up * 0.8f, 18, 2f, 1.1f);
            Sound(pat, at, 1f, 0.58f);
            Sound(crunch, at, 0.9f, 0.66f);
            Sound(thud, at, 0.5f, 0.6f);
            bool mine = t.seat != null && t.seat == course.Local;
            if (mine)
            {
                if (course.Remote) t.trap.Take();
                PawnRushCourseSkills.Current?.ShakeView(0.16f, 0.35f);
                PracticeYardHud.Current?.Notice(Loc.T("눈덩이에 파묻혔습니다!"), 2.5f);
            }
            else if (b != null && Mine(b))
            {
                int many = 0;
                foreach (var other in throwers) if (other.play.Rolled && other.pawn != null && other.pawn.Hips != null && RoundIt(other.pawn, out _) == b) many++;
                Sound(chime, at, 0.6f, Mathf.Min(1.5f, 0.98f + many * 0.07f));
                PracticeYardHud.Current?.Notice(many > 1 ? Loc.F("{0}명을 파묻어 함께 굴리는 중!", many) : Loc.T("파묻었습니다! 함께 굴러갑니다."), 2.5f);
            }
        }

        // Out it comes, white all over.
        void ShowOut(Thrower t, float now)
        {
            t.lay = true;
            Vector3 at = Of(t.pawn, BodyId.Chest, 0.05f);
            for (int i = 0; i < 6; i++) Powder(at + Random.insideUnitSphere * 0.35f, Vector3.up * 0.9f, 4, 1.8f, 0.42f);
            Crumbs(at, Vector3.up * 1.1f, 20, 2.4f, 1.2f);
            Lumps(at, 0.34f, Vector3.up * 1.4f, 4);
            Sound(crumble, at, 0.9f, 0.85f);
            Sound(pat, at, 0.8f, 0.75f);
            Vector3 head = Of(t.pawn, BodyId.Head, 0.18f), front = t.pawn.Hips.rotation * Vector3.forward;
            Stick(t.pawn.skin, head + front * 0.17f, -front, 1.2f);
            Stick(t.pawn.skin, head + Vector3.up * 0.18f, Vector3.down, 1.25f);
            Stick(t.pawn.skin, at - front * 0.16f, front, 1.25f);
        }

        // ------------------------------------------------------------------ the view

        // Whoever is in one looks at the ball from outside: its own body goes round and round.
        Vector3? SteadyIn(Transform followed)
        {
            var before = steadyBefore?.Invoke(followed);
            if (this == null || course == null) return before;
            var pawn = course.Pawn;
            if (pawn == null || pawn.Hips == null || pawn.Snow == null || !pawn.Snow.Rolled || followed == null || !followed.IsChildOf(pawn.transform)) return before;
            var b = RoundIt(pawn, out int ball);
            return b != null ? b.root.position + Vector3.up * Up(b, ball) : before;
        }

        /// <summary>How much wider the view is (degrees) and how much further back it stands (m) for this PC's player on foot: behind
        /// a large ball, and in one, it takes that in (PracticeYardCourse, OrbitCamera.Widen).</summary>
        public Vector2 WidenView()
        {
            var pawn = course != null ? course.Pawn : null;
            if (pawn == null || pawn.Hips == null || pawn.Snow == null) return Vector2.zero;
            int ball = 0;
            var b = pawn.Snow.Rolled ? RoundIt(pawn, out ball) : InHands(pawn);
            float more = b != null ? b.round[ball] - 0.55f : 0f;
            return more <= 0f ? Vector2.zero : new Vector2(Mathf.Min(8f, more * 6f), Mathf.Min(9f, more * 2.2f + (pawn.Snow.Rolled ? 0.8f : 0f)));
        }
    }
}
