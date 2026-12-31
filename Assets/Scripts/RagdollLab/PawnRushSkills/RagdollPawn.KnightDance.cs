using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 나이트댄스 (dy 2026-12-31: "더 f를 난사하면서 화려하게 무빙치고 압도적인 기동성이 있는 재미"): what F does while the knight's E is on
    /// (RagdollPawn.KnightRush.cs has the state itself, its numbers and its end). Host side.
    ///   every press   a step at once, on the floor or in the air: along the move keys, a burst that is gone in a moment and leaves a
    ///                 run; no key held, straight up; into a wall, up the wall. Three in the air; the press after them drives it
    ///                 down onto the floor with a stamp (no waiting for the fall), and the flurry goes on from there.
    ///   a head        an enemy on that way, higher or lower: it goes onto his head by itself, he is pressed flat (납작이, with the
    ///                 shock), and it is thrown up off him, all its steps back. One flat already is a springboard, no more.
    /// Runs as the leap's skill (PawnRushSkillIds.KnightLeap, whatever stands in the first slot) with <see cref="KdNote"/> set, and
    /// ends whenever the floor is under it: no cooldown. The looks are chosen here, so every PC shows the same.
    /// </summary>
    public partial class RagdollPawn
    {
        // The moments (SkillFxKind.KnightRush's count): a step, off to a head (its target), off a flat one (its target), the floor again.
        // (KdFloor's normal.x is 1 after a stamp.)
        public const int KdStep = 40, KdOnto = 41, KdOff = 42, KdFloor = 43, KdStamp = 44;
        // What a step looks like (the moment's normal.x; normal.y counts the flurry, normal.z is 1 off the floor).
        public const int KdRoll = 0, KdLong = 1, KdScrew = 2, KdWheel = 3, KdBack = 4, KdSpin = 5, KdWall = 6;

        Vector3 kdWay = Vector3.forward, kdVel, kdDrift, kdFrom, kdFromVel;
        float kdT, kdVy, kdDash, kdKept, kdGlideFor, kdPause, kdThrow, kdLastY, kdLastAt = -9f, kdChainAt = -9f;
        int kdAir, kdChain, kdLook, kdStuck;
        bool kdStamp, kdStood, kdOverEdge;   // on its way down to the floor; stamped, and standing there a moment; an edge between it and the head
        RagdollPawn kdOnto, kdLast;

        /// <summary>In a step of the dance (any PC).</summary>
        public bool KdSteps => PlanSkill == PawnRushSkillIds.KnightLeap && planPhase == PlanPhase.Active && (planNote & KdNote) != 0;
        /// <summary>How many steps and heads this flurry has (any PC, by the moments), and how long since the last (s).</summary>
        public int KdFlurry => Time.time < kdSeenAt + KnightRushFeel.ChainKeep ? kdSeen : 0;
        public float KdFlurryAgo => Time.time - kdSeenAt;
        int kdSeen;
        float kdSeenAt = -9f;

        /// <summary>Free to step (as CanStartSkill, but in the air too and whatever cooldown its slot has).</summary>
        bool KdMay => State == PawnState.Active && !Climbing && rope == null && !Floating && !BeingHeld && !Squashed && !Staggered && bindLeft <= 0f
                      && !chainCarry && ghostLeft <= 0f && !Returning4 && !CcBlocksStart4 && !PrayerHeldHere
                      && (hookPhase == HookPhase.None || hookPhase == HookPhase.Held);

        /// <summary>What it ran against does not move itself: a wall, a slope, a step.</summary>
        static bool KdStill(Collision c) =>
            (c.rigidbody == null || c.rigidbody.linearVelocity.sqrMagnitude < 1f) && c.collider.GetComponentInParent<RagdollHazard>() == null;

        void KdClear()
        {
            kdOnto = kdLast = null;
            kdKept = kdPause = 0f;
            kdAir = kdChain = 0;
            kdStamp = kdStood = false;
        }

        /// <summary>No step under way: the next press begins one.</summary>
        void KdRest(PawnRushSkillParams s, bool press, float dt)
        {
            kdKept = press ? KnightRushFeel.StepKeep : kdKept - dt;
            if (kdKept <= 0f || krLeft <= 0f || !KdMay) return;
            bool floor = Grounded || coyote > 0f;
            kdDrift = Grounded ? carryVel : Vector3.zero;
            kdVel = Vector3.ClampMagnitude(Flat(bodies[0].linearVelocity) - Flat(kdDrift), KnightRushFeel.StepRun);
            kdVy = floor ? 0f : bodies[0].linearVelocity.y;
            kdPause = 0f;
            kdOnto = null;
            KdGo(floor);
        }

        /// <summary>A step. False: none left in the air, and nobody's head there either.</summary>
        bool KdGo(bool floor)
        {
            Vector3 hips = bodies[0].position, keys = Flat(skillMoveRaw), look = AimFlat();
            bool held = keys.sqrMagnitude > 0.04f;
            Vector3 way = held ? keys.normalized : look;
            if (floor) kdAir = 0;
            var e = KdHead(hips, way, held);
            if (e == null && !floor && kdAir >= KnightRushFeel.StepAir) return !kdStamp && KdDown(hips, way, held);
            if (planPhase == PlanPhase.None)
            {
                planPhase = PlanPhase.Active;
                planTarget = null;
                planPoint = FeetPoint;
                HaltDash();
            }
            planTime = 0f;
            planNote = KdNote;
            kdChain = Time.time < kdChainAt + KnightRushFeel.ChainKeep ? kdChain + 1 : 1;
            kdChainAt = Time.time;
            kdT = kdKept = kdPause = 0f;
            kdStuck = 0;
            kdStamp = kdStood = false;
            kdLastY = hips.y;
            kdOnto = e;
            KrPass(true);
            KeepSkillLandingSafe(2f);
            if (e != null)
            {
                Vector3 goal = KdOnTop(e), to = goal - hips;
                kdFrom = hips;
                kdFromVel = Vector3.ClampMagnitude(kdVel + Vector3.up * kdVy, 8f);
                KrWayTo(hips, goal, out kdOverEdge);
                kdGlideFor = Mathf.Clamp((to.magnitude + (kdOverEdge ? 1f : 0f)) / KnightRushFeel.HeadSpeed, KnightRushFeel.HeadMin, KnightRushFeel.HeadMax);
                kdWay = planDir = FlatDir(to, way);
                Face(planDir);
                SkillDetail = Loc.F("나이트댄스 ×{0}", kdChain);
                Fx(SkillFxKind.KnightRush, e, FeetPoint, planDir, KdOnto, kdGlideFor, new Vector3(KdRoll, kdChain, floor ? 1f : 0f));
                return true;
            }
            if (!floor) kdAir++;
            bool wall = held && KrWallAhead(way, KnightRushFeel.StepWallNear);
            kdWay = planDir = way;
            kdDash = held && !wall ? KnightRushFeel.StepDash : 0f;
            kdVel = held && !wall ? way * KnightRushFeel.StepRun : Vector3.zero;
            kdVy = wall ? KnightRushFeel.StepWall : !held ? KnightRushFeel.StepSpot : floor ? KnightRushFeel.StepUp : Mathf.Max(kdVy * 0.5f, KnightRushFeel.StepAirUp);
            // By the way it goes, as its own player sees it: ahead one of three in turn, to the side a wheel, back a backflip.
            float turn = Vector3.Angle(look, way);
            int pose = wall ? KdWall : !held ? KdSpin : turn < 50f ? kdLook++ % 3 : turn > 130f ? KdBack : KdWheel;
            Face(pose == KdWheel || pose == KdBack ? look : way);
            SkillDetail = Loc.F("나이트댄스 ×{0}", kdChain);
            Fx(SkillFxKind.KnightRush, null, FeetPoint, way, KdStep, Mathf.Max(0.3f, 2f * kdVy / KnightRushFeel.StepFall), new Vector3(pose, kdChain, floor ? 1f : 0f));
            return true;
        }

        /// <summary>Its steps in the air are used up: straight down onto the floor, if there is one near enough - not while it still
        /// goes up a wall, nor with an edge right before it that it is about to come over.</summary>
        bool KdDown(Vector3 hips, Vector3 way, bool held)
        {
            if (!SolidRay(hips, Vector3.down, KnightRushFeel.StampFar, out var under)) return false;
            if (held && kdVy > -2f && KrWallAhead(way, KnightRushFeel.StepWallNear)) return false;
            if (held && SolidRay(hips + way * 0.6f, Vector3.down, 2f, out var edge) && edge.point.y > under.point.y + 0.6f) return false;
            kdStamp = true;
            kdChain++;
            kdChainAt = Time.time;
            kdT = kdKept = kdDash = 0f;
            kdVy = -KnightRushFeel.StampSpeed;
            kdVel = held ? way * KnightRushFeel.StepRun : kdVel * 0.6f;
            if (held) kdWay = planDir = way;
            float there = Mathf.Max(0.05f, (hips.y - standHeight - under.point.y) / KnightRushFeel.StampSpeed);
            Fx(SkillFxKind.KnightRush, null, FeetPoint, kdWay, KdStamp, there, new Vector3(0f, kdChain, 0f));
            return true;
        }

        /// <summary>Where its hips are with its hooves on that head.</summary>
        Vector3 KdOnTop(RagdollPawn e)
        {
            Vector3 head = e.bodies[(int)BodyId.Head].position;
            return new Vector3(head.x, KrTopOf(e) + standHeight + 0.02f, head.z);
        }

        /// <summary>The enemy whose head lies on that way: the nearest, a little sooner the straighter ahead, at whatever height it can
        /// get to from here.</summary>
        RagdollPawn KdHead(Vector3 hips, Vector3 way, bool held)
        {
            RagdollPawn best = null;
            float bestScore = float.MaxValue, feet = hips.y - standHeight;
            foreach (var o in All)
            {
                if (!UltFoe(o) || (o == kdLast && Time.time < kdLastAt + 0.45f)) continue;
                Vector3 to = Flat(o.bodies[0].position - hips);
                float far = to.magnitude, up = KrTopOf(o) - feet, off = far > 0.6f ? Vector3.Angle(to, way) : 0f;
                bool flat = o.CurrentCc == Cc4.Flat;
                if (far > (flat ? KnightRushFeel.HeadFlatReach : KnightRushFeel.HeadReach) || up > KnightRushFeel.HeadUp || up < -KnightRushFeel.HeadDown) continue;
                if (off > (held ? KnightRushFeel.HeadCone : KnightRushFeel.HeadConeLook)) continue;
                float score = far + off / 25f + (flat ? 3f : 0f);
                if (score >= bestScore || !KrWayTo(hips, KdOnTop(o), out _)) continue;
                bestScore = score;
                best = o;
            }
            return best;
        }

        void KdRun(PawnRushSkillParams s, bool press, float dt)
        {
            planTime += dt;
            kdT += dt;
            kdKept = press ? KnightRushFeel.StepKeep : kdKept - dt;
            Vector3 hips = bodies[0].position;
            float gain = 1f / Mathf.Max(0.001f, dt);
            if (planTime > 6f || Climbing || rope != null)
            {
                KdOver(Vector3.zero);
                return;
            }
            if (kdPause > 0f)
            {
                // On the head it came down on, or on the floor after a stamp, a moment; then up off it, or on.
                kdPause -= dt;
                Fly(kdStood ? hips + (kdVel * 0.5f + kdDrift) * dt : hips, Vector3.zero, 0f, default, gain);
                if (kdPause > 0f) return;
                if (!kdStood) KdThrow();
                else if (kdKept <= 0f || krLeft <= 0f || !KdGo(true)) KdOver(kdVel);
                return;
            }
            if (kdOnto == null && kdKept > 0f && kdT >= KnightRushFeel.StepGap && krLeft > 0f) KdGo(false);
            if (kdOnto != null)
            {
                KdGlide(s, hips, dt);
                return;
            }
            kdVy = kdStamp ? -KnightRushFeel.StampSpeed : Mathf.Max(-KnightRushFeel.StepFallMost, kdVy - KnightRushFeel.StepFall * dt);
            // (Something over it holds it down: from here it falls.)
            kdStuck = kdVy > 1.5f && hips.y - kdLastY < kdVy * dt * 0.2f && kdT > 0.05f ? kdStuck + 1 : 0;
            if (kdStuck >= 4) kdVy = 0f;
            kdLastY = hips.y;
            if (kdVy < 0f)
            {
                var under = KdUnder(hips);
                if (under != null)
                {
                    KdTread(s, under);
                    return;
                }
                if (KdFloorUnder(hips, standHeight - kdVy * dt + 0.03f, out float y))
                {
                    KdLand(y);
                    return;
                }
            }
            Vector3 keys = Flat(skillMoveRaw);
            bool held = keys.sqrMagnitude > 0.04f;
            if (kdT > 0.1f) kdVel = Vector3.MoveTowards(kdVel, held ? Vector3.ClampMagnitude(keys, 1f) * KnightRushFeel.StepRun : kdVel * 0.6f, KnightRushFeel.StepTurn * dt);
            Vector3 dash = kdWay * (kdDash * Mathf.Exp(-kdT / KnightRushFeel.StepFade)), v = KrSlide(kdVel + dash, dt);
            Fly(hips + (v + kdDrift + Vector3.up * kdVy) * dt, Vector3.zero, 0f, default, gain);
        }

        /// <summary>Onto a head: a bow through the air that ends on it from above, however he moves meanwhile.</summary>
        void KdGlide(PawnRushSkillParams s, Vector3 hips, float dt)
        {
            var e = kdOnto;
            float u = Mathf.Clamp01((kdT + dt) / kdGlideFor);
            Vector3 goal = e != null ? KdOnTop(e) : hips, left = Flat(goal - hips);
            if (e == null || !UltFoe(e) || (!kdOverEdge && left.sqrMagnitude > 0.04f && KrWallAhead(FlatDir(left, kdWay), Mathf.Min(0.42f, left.magnitude + 0.05f))))
            {
                // (Gone, or a wall between: from here it falls on.)
                kdOnto = null;
                kdVel = kdWay * 2f;
                kdDash = 0f;
                kdVy = 2f;
                return;
            }
            if (kdT >= kdGlideFor)
            {
                if ((hips - goal).sqrMagnitude < 1.2f) KdTread(s, e);
                else
                {
                    kdOnto = null;
                    kdVel = kdWay * 2f;
                    kdDash = kdVy = 0f;
                }
                return;
            }
            float rise = 0.55f + 0.09f * left.magnitude;
            Vector3 b = kdFrom + kdFromVel * (kdGlideFor * 0.25f) + Flat(goal - kdFrom) * 0.3f, c = goal + Vector3.up * (0.5f + rise) - Flat(goal - kdFrom) * 0.12f;
            b.y = Mathf.Max(b.y, Mathf.Max(kdFrom.y + 0.35f, Mathf.Lerp(kdFrom.y, goal.y, 0.5f) + rise));
            Fly(KrBow(kdFrom, b, c, goal, kdOverEdge, u), Vector3.zero, 0f, default, 1f / Mathf.Max(0.001f, dt));
        }

        /// <summary>The enemy whose head its hooves have come down to by themselves.</summary>
        RagdollPawn KdUnder(Vector3 hips)
        {
            RagdollPawn e = null;
            float best = KnightRushFeel.HeadRadius, feet = hips.y - standHeight;
            foreach (var o in All)
            {
                if (!UltFoe(o) || (o == kdLast && Time.time < kdLastAt + 0.3f)) continue;
                float dist = Flat(o.bodies[0].position - hips).magnitude, top = KrTopOf(o);
                if (dist > best || feet > top + 0.1f || feet < top - 0.8f || !InSight4(o)) continue;
                best = dist;
                e = o;
            }
            return e;
        }

        bool KdFloorUnder(Vector3 hips, float down, out float y)
        {
            y = 0f;
            for (int i = 0; i < 5; i++)
            {
                Vector3 off = i == 0 ? Vector3.zero : Quaternion.AngleAxis(i * 90f, Vector3.up) * Vector3.forward * 0.16f;
                if (!SolidRay(hips + off, Vector3.down, down, out var hit) || hit.normal.y < 0.4f) continue;
                y = hit.point.y;
                return true;
            }
            return false;
        }

        /// <summary>Its hooves on a head: flat with him, and all its steps are back.</summary>
        void KdTread(PawnRushSkillParams s, RagdollPawn e)
        {
            bool flat = e.CurrentCc == Cc4.Flat;
            kdOnto = null;
            kdStamp = false;
            kdLast = e;
            kdLastAt = kdChainAt = Time.time;
            kdAir = 0;
            kdT = 0f;
            kdPause = KnightRushFeel.HeadPause;
            if (!flat) KrFlatten(s, e, kdWay);
            kdThrow = flat ? KnightRushFeel.HeadFlatBounce : KnightRushFeel.HeadBounce;
            Fly(bodies[0].position, Vector3.zero, 0f, default, 60f);
        }

        /// <summary>Up off that head, the way the keys say; none held, a little on over him.</summary>
        void KdThrow()
        {
            Vector3 keys = Flat(skillMoveRaw);
            bool held = keys.sqrMagnitude > 0.04f;
            Vector3 way = held ? keys.normalized : kdWay;
            kdT = 0f;
            kdDash = 0f;
            kdWay = planDir = way;
            kdVel = way * (held ? KnightRushFeel.HeadOn : 1.5f);
            kdVy = kdThrow;
            kdLastY = bodies[0].position.y;
            Face(way);
            Fx(SkillFxKind.KnightRush, kdLast, FeetPoint, way, KdOff, 2f * kdVy / KnightRushFeel.StepFall, new Vector3(kdChain % 2 == 0 ? KdRoll : KdScrew, kdChain, 0f));
        }

        void KdLand(float floor)
        {
            Vector3 at = new Vector3(bodies[0].position.x, floor, bodies[0].position.z);
            Vector3 v = Vector3.ClampMagnitude(kdVel + kdWay * (kdDash * Mathf.Exp(-kdT / KnightRushFeel.StepFade)), KnightRushFeel.StepRun);
            kdAir = 0;
            if (kdStamp)
            {
                // (The stamp is felt a moment; a press meanwhile goes on from it.)
                kdStamp = false;
                kdStood = true;
                kdPause = KnightRushFeel.StampStand;
                kdVel = v;
                Fly(at + Vector3.up * standHeight, Vector3.zero, 0f, default, 60f);
                Fx(SkillFxKind.KnightRush, null, at, kdWay, KdFloor, v.magnitude, new Vector3(1f, kdChain, 0f));
                return;
            }
            // (Pressed a moment before the floor: on at once, without a stop.)
            if (kdKept > 0f && krLeft > 0f && KdGo(true)) return;
            Fx(SkillFxKind.KnightRush, null, at, kdWay, KdFloor, v.magnitude);
            KdOver(v);
        }

        /// <summary>The steps over for now: it runs on as fast as it was.</summary>
        void KdOver(Vector3 speed)
        {
            EndFlight(speed + kdDrift);
            launched = false;
            carryVel = kdDrift;
            anchorVel = speed + kdDrift;
            skillAirSteer = 0f;
            KeepSkillLandingSafe();
            KrPass(false);
            kdOnto = null;
            kdStamp = kdStood = false;
            EndPlanSkill();
        }
    }
}
