using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 패대기 with the bishop's stole (R1250, the user 2027-01-01: "좌우 휘두르는 건 저렇게 그냥 고정된 상태로 적을 하는 게 아니라 좀 더 휘리릭 하면서
    /// 왼쪽으로 패대기 치고 오른쪽으로 패대기 치고 그대로 벽에 박기도 하고 뭐 그런 느낌이었으면 좋겠는데"). A click whirls the one on the stole round the
    /// bishop - first away to the other side, behind it and over - and down on the side asked for; the next click takes him out of the
    /// bounce and on round to the next side without a stop, the button held down does it side after side by itself. The bishop goes
    /// round with him: it faces him all the way, leans back against his weight, hops as he goes over and folds up over him as he comes
    /// down, dizzy after many. A wall on that side within reach: he goes flat against it and slides down. The way is chosen
    /// before he leaves the floor (<see cref="WhirlRoom"/>): wide and low where there is room, closer in and over the head in a narrow
    /// place, lower under a ceiling. PROTOTYPE, only while <see cref="PawnRushSkillParams.ropeStole"/>; the rope keeps its own slam
    /// (RagdollPawn.BishopCord.cs).
    /// </summary>
    public partial class RagdollPawn
    {
        // The swing under way: which way round (1: to the bishop's right, clockwise from above; kept from slam to slam), where round it begins
        // (radians from the view's ahead, + to its right), how far round it goes, how long that takes and how long before it starts, and at
        // which part of it he has been taken up and has got to the top.
        int whirlWay;
        float whirlFrom, whirlBy, whirlTime, whirlPre, whirlUp, whirlOver, whirlSpun;
        Vector3 whirlAhead = Vector3.forward, whirlPivot;
        // (how far out, how high over the pivot): where he is taken from, going round, at the top, where he ends.
        Vector2 whirlA, whirlB, whirlC, whirlD;
        bool slamWall, slamHopped, slamFalls;
        int slamHeld;            // the button down now (-1 left, 1 right)
        float slamDizzyAt = -9f, slamSeen;
        Vector3 slamNormal, slamStuck;
        /// <summary>Whom the one swung round passes through meanwhile: the bishop and its own team (kept on him, who outlives the swing).</summary>
        readonly List<RagdollPawn> swungPast = new List<RagdollPawn>();

        /// <summary>Let go in the middle of it he flies on as he was going, but not right across the course (the rope's: as he was).</summary>
        Vector3? SlamLoose => cordOn != null && PawnRushSkills != null && PawnRushSkills.ropeStole ? Vector3.ClampMagnitude(cordOn.bodies[0].linearVelocity, 8f) : (Vector3?)null;

        /// <summary>The slam under way has ended: he is down, or on the wall.</summary>
        public bool StoleSlamDone => cordPhase == CordPhase.Slam && slamDown;

        // How wide and how high it goes round, and where the top is, from a wide place to a narrow one (m from the pivot: out, up, out, up).
        static readonly Vector4[] WhirlPaths =
        {
            new Vector4(1.85f, 0.75f, 1.0f, 1.75f), new Vector4(1.4f, 1.1f, 0.9f, 1.8f), new Vector4(0.95f, 1.5f, 0.75f, 1.85f), new Vector4(0.5f, 1.75f, 0.5f, 1.9f)
        };
        static readonly float[] SlamSides = { 72f, 90f, 50f, 112f };

        void StartStoleSlam(PawnRushSkillParams s, int side)
        {
            var on = cordOn;
            if (on.JyGiantNow || on.Frozen4 || on.LiftedBy4 != null)
            {
                Fx(SkillFxKind.SkillFail, null, FeetPoint, AimFlat(), (int)piece);
                return;
            }
            bool flows = cordPhase == CordPhase.Slam && whirlWay != 0;   // straight out of the one before
            cordPhase = CordPhase.Slam;
            cordT = 0f;
            slamSide = side;
            slams++;
            slamDown = slamKey = slamWall = slamHopped = false;
            slamHit.Clear();
            if (!flows)
            {
                whirlWay = -side;   // (away to the other side first)
                whirlSpun = 0f;
            }
            on.SwungPast(this);
            whirlPre = flows ? 0f : 0.09f;
            Vector3 pivot = SlamPivot, ahead = AimFlat(), right = Vector3.Cross(Vector3.up, ahead), off = on.bodies[0].position - pivot;
            whirlAhead = ahead;
            whirlPivot = pivot;
            float end = SlamEnd(s, pivot, ahead, right, side) * Mathf.Deg2Rad;
            whirlFrom = Mathf.Atan2(Vector3.Dot(off, right), Vector3.Dot(off, ahead));
            Vector3 to = slamTo - pivot;
            whirlA = new Vector2(Flat(off).magnitude, off.y);
            whirlD = new Vector2(Flat(to).magnitude, to.y);
            slamLen1 = to.magnitude;
            // Something in the way of the big round (a wall close behind the bishop): the other way round, however short, if that is freer.
            float free = WhirlRound(on, pivot, end, whirlWay, 100f);
            if (free < 1f)
            {
                var (up, down, by) = (whirlB, whirlC, whirlBy);
                if (WhirlRound(on, pivot, end, -whirlWay, 0f) > free) whirlWay = -whirlWay;
                else
                {
                    WhirlParts(by);
                    whirlB = up;
                    whirlC = down;
                }
            }
            whirlTime = Mathf.Max(0.4f, s.stoleSlamTime + s.stoleSlamTurn * Mathf.Abs(whirlBy) / (Mathf.PI * 2f))
                        + 0.05f * (Mathf.Max(0f, whirlA.x - 2.4f) + Mathf.Max(0f, Mathf.Abs(whirlA.y) - 1f));
            slamWas = on.bodies[0].position;
            slamSpeed = Vector3.zero;
            PawnRushBlame.NoteSkillHit(this, on, "교차 밧줄: 패대기");
            Fx(SkillFxKind.RopeSlam, on, on.LassoBelly, Flat(to).normalized, side < 0 ? 0 : 1, whirlPre + whirlTime);
        }

        /// <summary>The swing that way round to <paramref name="end"/>, at least so many degrees. Returns how much of it nothing is in the way of (1: all).</summary>
        float WhirlRound(RagdollPawn on, Vector3 pivot, float end, int way, float least)
        {
            float by = Mathf.Repeat((end - whirlFrom) * way, Mathf.PI * 2f);
            WhirlParts((by < least * Mathf.Deg2Rad ? by + Mathf.PI * 2f : by) * way);
            return WhirlRoom(on, pivot);
        }

        void WhirlParts(float by)
        {
            whirlBy = by;
            bool whole = Mathf.Abs(by) > 230f * Mathf.Deg2Rad;   // (a short one goes straight up to the top and down)
            whirlUp = whole ? 0.28f : 0.5f;
            whirlOver = whole ? 0.72f : 0.5f;
        }

        /// <summary>Where he comes down on that side (<see cref="slamTo"/>): against a wall within reach, else on the floor a little ahead of
        /// straight across, else out over the drop. Returns how far round that is from the view's ahead (degrees, + to its right).</summary>
        float SlamEnd(PawnRushSkillParams s, Vector3 pivot, Vector3 ahead, Vector3 right, int side)
        {
            foreach (float deg in SlamSides)
            {
                if (!SlamWallAt(pivot, Way(deg), s.stoleSlamWall, out var on, out var normal)) continue;
                slamWall = true;
                slamOver = false;
                slamNormal = normal;
                slamTo = on;
                Vector3 to = Flat(on - pivot);
                return Mathf.Atan2(Vector3.Dot(to, right), Vector3.Dot(to, ahead)) * Mathf.Rad2Deg;
            }
            float best = SlamSides[0];
            Vector3 spot = default;
            RaycastHit floor = default;
            foreach (float deg in SlamSides)
            {
                best = deg;
                spot = pivot + Way(deg) * Mathf.Clamp(whirlA.x > 0f ? Flat(cordOn.bodies[0].position - pivot).magnitude : s.ropeSlamFar, 1.9f, s.ropeSlamFar);
                slamOver = !SolidRay(spot + Vector3.up * 0.5f, Vector3.down, 5.5f, out floor);
                if (!slamOver && Mathf.Abs(floor.point.y - FeetPoint.y) < 0.7f) break;
            }
            slamTo = slamOver ? spot + Vector3.down * 0.4f : floor.point + Vector3.up * 0.14f;
            return best * side;

            Vector3 Way(float deg) => ahead * Mathf.Cos(deg * Mathf.Deg2Rad) + right * (Mathf.Sin(deg * Mathf.Deg2Rad) * side);
        }

        /// <summary>A wall (or a pillar) that way as high as a piece, and the place for his hips against it.</summary>
        bool SlamWallAt(Vector3 pivot, Vector3 way, float reach, out Vector3 at, out Vector3 normal)
        {
            at = normal = default;
            Vector3 foot = new Vector3(pivot.x, FeetPoint.y, pivot.z);
            if (!SolidRay(foot + Vector3.up * 0.95f, way, reach, out var high) || Mathf.Abs(high.normal.y) > 0.45f || Vector3.Dot(high.normal, way) > -0.45f) return false;
            if (!SolidRay(foot + Vector3.up * 0.4f, way, reach + 0.6f, out var low) || Mathf.Abs(low.distance - high.distance) > 0.6f) return false;
            normal = Flat(high.normal).normalized;
            at = high.point + normal * 0.26f + Vector3.down * 0.12f;
            return true;
        }

        /// <summary>Chooses how he goes round: the widest way that nothing is in, the ceiling too; none free all the way: the one that is free the longest.</summary>
        float WhirlRoom(RagdollPawn on, Vector3 pivot)
        {
            float best = -1f;
            Vector2 round = default, top = default;
            for (int low = 0; low < 3 && best < 1f; low++)
            {
                float k = low == 0 ? 1f : low == 1 ? 0.7f : 0.45f;
                foreach (var w in WhirlPaths)
                {
                    whirlB = new Vector2(w.x, w.y * k);
                    // (against a wall he goes flat out, not over and down)
                    whirlC = slamWall ? new Vector2(w.x * 0.8f, Mathf.Lerp(w.y, w.w, 0.35f) * k) : new Vector2(w.z, w.w * k);
                    float free = WhirlFree(on, pivot);
                    if (free > best)
                    {
                        best = free;
                        round = whirlB;
                        top = whirlC;
                    }
                    if (best >= 1f) break;
                }
            }
            whirlB = round;
            whirlC = top;
            return best;
        }

        float WhirlFree(RagdollPawn on, Vector3 pivot)
        {
            const int Steps = 24;
            float all = slamWall ? 0.8f : 0.92f;
            Vector3 was = pivot + WhirlAt(0f);
            for (int i = 1; i <= Steps; i++)
            {
                float u = i / (float)Steps * all;
                Vector3 at = pivot + WhirlAt(u) + WhirlDir(WhirlTurn(u)) * 0.12f, step = at - was;   // (a little to spare: the bishop does not stand still)
                if (u > 0.08f && step.sqrMagnitude > 1e-6f && on.ChainBlocked(was, step)) return u;
                was = at;
            }
            return 1f;
        }

        /// <summary>How far round it is at this part of the swing (radians from the view's ahead): it gathers way and runs out as he comes down.</summary>
        float WhirlTurn(float u) => whirlFrom + whirlBy * (0.85f * u * u * (3f - 2f * u) + 0.15f * u);

        /// <summary>Where he is at this part of the swing, from the pivot.</summary>
        Vector3 WhirlAt(float u)
        {
            u = Mathf.Clamp01(u);
            Vector2 p;
            if (u < whirlUp)
            {
                // Taken up. One below the bishop goes up first and then in, one above in first and then down: past the edge of the ledge between them.
                float k = u / whirlUp, slow = k * k, quick = 1f - (1f - k) * (1f - k);
                Vector2 to = whirlUp < whirlOver ? whirlB : whirlC;
                p = new Vector2(Mathf.Lerp(whirlA.x, to.x, whirlA.y < -0.7f ? slow : quick), Mathf.Lerp(whirlA.y, to.y, whirlA.y > 1.2f ? slow : quick));
            }
            else if (u < whirlOver) p = Vector2.Lerp(whirlB, whirlC, Mathf.SmoothStep(0f, 1f, (u - whirlUp) / (whirlOver - whirlUp)));
            else
            {
                float k = (u - whirlOver) / (1f - whirlOver);
                p = new Vector2(Mathf.Lerp(whirlC.x, whirlD.x, Mathf.Pow(k, 1.15f)), Mathf.Lerp(whirlC.y, whirlD.y, k * k));
            }
            return WhirlDir(WhirlTurn(u)) * p.x + Vector3.up * p.y;
        }

        Vector3 WhirlDir(float turn) => whirlAhead * Mathf.Cos(turn) + Vector3.Cross(Vector3.up, whirlAhead) * Mathf.Sin(turn);

        void StepStoleSlam(PawnRushSkillParams s, bool press, float dt)
        {
            var on = cordOn;
            var r = cordRope;
            cordHeld += dt;
            slamKey |= press;   // (F meanwhile is kept for the end of it, as with the rope)
            if (r == null || on == null || on.cordBy != this || !on.RopeStaysOn || HoldBreaks4 || on.Frozen4)
            {
                LetGoCord(s, "상대를 놓침");
                return;
            }
            cordTip = on.LassoBelly;
            cordRest = r.Rest = r.Length;
            cordRestWant = Mathf.Clamp(slamLen1, s.bishopRopeMin, s.bishopRopeMax);
            cordStretch = 0f;
            if (slamDown)
            {
                RestStoleSlam(s, on, dt);
                return;
            }
            if (cordT < whirlPre) return;
            if (on.State != PawnState.Ragdoll) on.Knockdown("교차 밧줄: 패대기", s.ropeSlamHold);   // limp, arms and legs flying
            float u = Mathf.Clamp01((cordT - whirlPre) / Mathf.Max(0.05f, whirlTime)), last = Mathf.Clamp01((u - whirlOver) / (1f - whirlOver));
            // Round the bishop wherever it steps meanwhile, down on the place chosen when it began.
            Vector3 at = Vector3.Lerp(SlamPivot, whirlPivot, last) + WhirlAt(u), step = at - slamWas;
            slamSpeed = step / Mathf.Max(1e-4f, dt);
            Vector3 body = on.bodies[0].position, dir = WhirlDir(WhirlTurn(u));
            facing = dir;   // it goes round with him
            if (!slamHopped && u >= 0.5f)
            {
                // Off the floor with him as he goes over, and down again as he comes down.
                slamHopped = true;
                if (Grounded) StoleHop(Mathf.Min(2f, -Physics.gravity.y * whirlTime * (1f - u) * 0.5f));
            }
            // Something in the way after all: that is where he ends.
            Vector3 face = default;
            bool met = u > 0.12f && u < 0.94f && step.sqrMagnitude > 1e-6f && on.SwingMeets(body, step.normalized * Mathf.Max(step.magnitude, 0.05f), out face);
            on.Fly(at, slamSpeed, 0f, default, 22f);
            // Held by the waist, head and legs trail behind; flat on the floor as he lands, head away from the bishop, upright against a wall.
            Vector3 trail = (dir * 0.9f - Vector3.Cross(Vector3.up, dir) * (0.6f * whirlWay) + Vector3.up * 0.2f).normalized;
            if (slamWall && last > 0.35f) on.TurnTo(Quaternion.LookRotation(slamNormal, Vector3.up), dt);
            else on.TumbleTo(u < whirlUp ? Vector3.Slerp(Vector3.up, trail, u / whirlUp) : Vector3.Slerp(trail, (dir + Vector3.up * 0.12f).normalized, last), dt);
            slamWas = at;
            foreach (var o in All)
            {
                // Whoever he is swung into goes down too.
                if (o == null || o == on || o == this || !IsEnemyOf(o) || o.SkillUntargetable || slamHit.Contains(o) || o.LiftedBy4 != null) continue;
                if (SegmentToBody(body, body + step, o, out _) > s.ropeSlamBody) continue;
                slamHit.Add(o);
                SkillHit(o, Vector3.ClampMagnitude(slamSpeed, 14f) * 0.4f + Vector3.up * 2f, true, "교차 밧줄: 패대기에 휘말림", false, 0.9f);
            }
            if (met)
            {
                slamWall = Mathf.Abs(face.y) < 0.5f;   // (a wall, or a pillar's edge; else the underside of something)
                if (slamWall) slamNormal = Flat(face).normalized;
            }
            if (u >= 1f || met) LandStoleSlam(s, on, met);
        }

        /// <summary>쾅: on the floor, flat against the wall, or out over the drop.</summary>
        void LandStoleSlam(PawnRushSkillParams s, RagdollPawn on, bool met)
        {
            slamDown = true;
            slamOver &= !met && !slamWall;
            cordT = 0f;
            whirlSpun += Mathf.Abs(whirlBy) * Mathf.Rad2Deg;
            Vector3 way = Flat(on.bodies[0].position - bodies[0].position).normalized;
            on.Knockdown("교차 밧줄: 패대기", slamWall ? s.ropeSlamHold + s.stoleStick : s.ropeSlamHold);
            on.LastSkillHit = "교차 밧줄: 패대기";
            if (slamOver)
            {
                on.EndFlight(Vector3.ClampMagnitude(slamSpeed * 0.5f, 6f));
                return;
            }
            Vector3 crash = on.bodies[0].position;
            if (slamWall) slamStuck = crash;
            else on.EndFlight(met ? -slamSpeed.normalized * 1.5f : way * 0.8f + Vector3.up * 1.7f);
            foreach (var o in All)
            {
                if (o == null || o == on || o == this || !IsEnemyOf(o) || o.SkillUntargetable || slamHit.Contains(o)) continue;
                Vector3 off = o.bodies[0].position - crash;
                if (Flat(off).magnitude > s.ropeSlamRound || Mathf.Abs(off.y) > 1f) continue;
                slamHit.Add(o);
                SkillHit(o, FlatDir(off, way) * 2.5f + Vector3.up * 2.2f, true, "교차 밧줄: 패대기에 휘말림", false, 0.9f);
            }
            Fx(SkillFxKind.RopeSlam, on, crash, slamWall ? -slamNormal : way, slamWall ? 3 : 2, slams);
            FeelHit(on, on.Chest, way, FeelHard);
            Log($"비숍 밧줄: {on.DisplayName} {(slamSide < 0 ? "왼쪽" : "오른쪽")}으로 패대기{(slamWall ? " (벽에 박힘)" : met ? " (부딪힘)" : "")}{(slamHit.Count > 0 ? $", {slamHit.Count}명 휘말림" : "")}");
        }

        /// <summary>After it: straight on to the next side when that is asked for (or the button is still down), else he lies there, or comes off the wall.</summary>
        void RestStoleSlam(PawnRushSkillParams s, RagdollPawn on, float dt)
        {
            bool more = slams < s.stoleSlams;
            if (slamWall && cordT < s.stoleStick)
            {
                // On the wall: stuck a moment, then sliding down it.
                float slid = Mathf.Max(0f, cordT - s.stoleStick * 0.45f);
                on.Fly(slamStuck + Vector3.down * (slid * slid * 2.4f), Vector3.down * (slid * 4.8f), 0f, default, 26f);
                on.TurnTo(Quaternion.LookRotation(slamNormal, Vector3.up), dt);
                on.StarOn(slamNormal, Mathf.Clamp01(slid * 4f));
            }
            if (slamOver && slamKey)
            {
                LetGoCord(s, "F, 낭떠러지로 던짐");
                return;
            }
            if (cordSlamAsk == 0 && slamHeld != 0 && !slamOver) cordSlamAsk = -slamSide;
            if (more && cordSlamAsk != 0 && !slamKey && cordT >= (slamWall ? s.stoleBeat * 2f : s.stoleBeat))
            {
                int side = cordSlamAsk;
                cordSlamAsk = 0;
                StartStoleSlam(s, side);
                return;
            }
            if (cordT < (slamWall ? s.stoleStick : s.ropeSlamRest)) return;
            if (slamWall) on.EndFlight(slamNormal * 0.8f);
            whirlWay = 0;
            if (whirlSpun > 500f) slamDizzyAt = Time.time;
            cordPhase = CordPhase.Hold;
            cordT = 0f;
            cordSlamAsk = 0;
            cordCatch = Mathf.Max(slamLen1, cordRope.Length);
            if (!more) LetGoCord(s, $"패대기 {slams}번, 영대가 풀림");
            else if (slamKey) StartYank(s);
        }

        // ---------------------------------------------------------------- the one swung round

        /// <summary>He goes through the bishop and its own team while he is swung round (null: solid again).</summary>
        void SwungPast(RagdollPawn by)
        {
            foreach (var o in swungPast) if (o != null) IgnorePiece(o, false);
            swungPast.Clear();
            if (by == null) return;
            foreach (var o in All)
            {
                if (o == null || o == this || o != by && by.IsEnemyOf(o)) continue;
                IgnorePiece(o, true);
                swungPast.Add(o);
            }
        }

        /// <summary><see cref="ChainBlocked"/>, with the face of what is in the way.</summary>
        bool SwingMeets(Vector3 from, Vector3 step, out Vector3 normal)
        {
            normal = default;
            float d = step.magnitude, near = float.MaxValue;
            int n = Physics.SphereCastNonAlloc(from, 0.22f, step / d, hits, d + 0.1f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.distance <= 0f || h.distance >= near || h.normal.y > 0.6f || ownSet.Contains(h.collider)
                    || ColliderOwner.ContainsKey(h.collider) || PassesThrough(h.collider)) continue;
                var rb = h.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                near = h.distance;
                normal = h.normal;
            }
            return near < float.MaxValue;
        }

        /// <summary>A limp body turned as one piece until its hips stand as asked (its own loose swing on top).</summary>
        void TurnTo(Quaternion want, float dt)
        {
            if (NetworkPuppet) return;
            Rigidbody hips = bodies[0];
            (want * Quaternion.Inverse(hips.rotation)).ToAngleAxis(out float deg, out Vector3 axis);
            if (deg > 180f) deg -= 360f;
            Vector3 spin = Mathf.Abs(deg) > 0.1f && axis.sqrMagnitude > 0.5f ? axis * Mathf.Clamp(deg * Mathf.Deg2Rad / Mathf.Max(1e-3f, dt * 6f), -24f, 24f) : Vector3.zero;
            foreach (var rb in bodies)
            {
                if (rb.isKinematic) continue;
                Vector3 rel = rb.linearVelocity - hips.linearVelocity, turn = Vector3.Cross(spin, rb.position - hips.position);
                if (rb != hips) rb.linearVelocity += (turn - rel) * 0.4f;
                rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, spin, 0.5f);
            }
        }

        /// <summary>On a wall like a star: arms and legs held out along it, the arms trailing up as he slides (<paramref name="slid"/> 0 to 1).</summary>
        void StarOn(Vector3 normal, float slid)
        {
            if (NetworkPuppet) return;
            Vector3 right = Vector3.Cross(Vector3.up, normal), hips = bodies[0].position, chest = bodies[(int)BodyId.Chest].position, v = bodies[0].linearVelocity;
            Out(BodyId.HandL, chest - right * 0.44f + Vector3.up * Mathf.Lerp(0.2f, 0.42f, slid));
            Out(BodyId.HandR, chest + right * 0.44f + Vector3.up * Mathf.Lerp(0.2f, 0.42f, slid));
            Out(BodyId.FootL, hips - right * 0.32f - Vector3.up * 0.26f);
            Out(BodyId.FootR, hips + right * 0.32f - Vector3.up * 0.26f);

            void Out(BodyId part, Vector3 to)
            {
                Rigidbody rb = bodies[(int)part];
                if (!rb.isKinematic) rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, v + Vector3.ClampMagnitude((to - rb.position) * 16f, 7f), 0.7f);
            }
        }

        // ---------------------------------------------------------------- the bishop's body

        /// <summary>Its feet while it swings him (CordKeys): a step back against his weight, wherever he is, and a little of its player's own way.</summary>
        Vector3 StoleSlamSteps()
        {
            if (slamDown || cordOn == null || cordT < whirlPre) return Vector3.zero;
            float u = Mathf.Clamp01((cordT - whirlPre) / Mathf.Max(0.05f, whirlTime));
            Vector3 away = Flat(bodies[0].position - cordOn.bodies[0].position);
            Vector3 own = Vector3.ClampMagnitude(Flat(skillMoveRaw), 1f) * (0.4f * (1f - u));
            return own + (away.sqrMagnitude > 1e-4f ? away.normalized * (0.2f * Mathf.Sin(u * Mathf.PI)) : Vector3.zero);
        }

        /// <summary>How far back it leans (degrees): away from him as he goes round, thrown forward over him as he comes down.</summary>
        float StoleSlamLean
        {
            get
            {
                if (slamDown) return Mathf.Lerp(-36f, 0f, Mathf.Clamp01((cordT - 0.09f) / 0.22f));
                if (cordT < whirlPre) return -14f;
                float u = Mathf.Clamp01((cordT - whirlPre) / Mathf.Max(0.05f, whirlTime)), k = Mathf.Clamp01((u - whirlOver) / Mathf.Max(0.05f, 1f - whirlOver));
                return k > 0f ? Mathf.Lerp(24f, -36f, k * k) : Mathf.Lerp(-14f, 24f, Mathf.Clamp01(u / 0.22f));
            }
        }

        /// <summary>Round and round too often: it sways a moment (degrees).</summary>
        float StoleDizzy(float beat)
        {
            float t = Time.time - slamDizzyAt;
            return t < 0f || t > 1.1f ? 0f : 17f * (1f - t / 1.1f) * Mathf.Sin(t * beat);
        }

        /// <summary>Both arms go with him; round on one leg, the other kicked out; the back arched as he goes over, folded as he comes down.</summary>
        void StoleSlamPose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head,
                           ref Quaternion thighL, ref Quaternion thighR, ref Quaternion footL, ref Quaternion footR)
        {
            Transform chestT = bodies[(int)BodyId.Chest].transform;
            Vector3 belly = cordOn.LassoBelly, to = chestT.InverseTransformDirection((belly - chestT.position).normalized);
            armL = Quaternion.FromToRotation(Vector3.left, (to + Vector3.left * 0.15f).normalized);
            armR = Quaternion.FromToRotation(Vector3.right, (to + Vector3.right * 0.15f).normalized);
            float high = Mathf.Clamp01((belly.y - LassoHands.y) / 1.4f);
            if (NetworkPuppet)
            {
                if (Mathf.Abs(belly.y - slamSeen) > 0.004f) slamFalls = belly.y < slamSeen;
                slamSeen = belly.y;
            }
            else slamFalls = slamSpeed.y < -1f;
            if (slamDown || slamFalls)
            {
                chest = Quaternion.Euler(Mathf.Lerp(38f, -8f, high), 0f, 0f);
                head = Quaternion.Euler(6f, 0f, 0f);
                thighL = Quaternion.Slerp(thighL, Quaternion.Euler(-34f, 0f, -12f), 0.8f);
                thighR = Quaternion.Slerp(thighR, Quaternion.Euler(-34f, 0f, 12f), 0.8f);
                footL = footR = Quaternion.Euler(30f, 0f, 0f);
                return;
            }
            chest = Quaternion.Euler(Mathf.Lerp(-6f, -28f, high), 0f, 0f);
            head = Quaternion.Euler(-12f * high, 0f, 0f);
            thighL = Quaternion.Slerp(thighL, Quaternion.Euler(-46f, 0f, -20f), 0.85f);
            thighR = Quaternion.Slerp(thighR, Quaternion.Euler(6f, 0f, 6f), 0.8f);
            footL = Quaternion.Euler(-18f, 0f, 0f);
            footR = Quaternion.Euler(-10f, 0f, 0f);
        }
    }
}
