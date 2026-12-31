using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 나이트댄스, on dy's words of 2026-12-31 13:46 ("이동속도, 점프력, 스테미나 양 등이 버프되고, 거기에 더해 f스킬을 쿨타임이나 발동조건을
    /// 대폭 완화시켜 실력이 좋은 유저는 적들 위를 막 폴짝폴짝 뛰어다니며 농락할수 있는데 … 급제동이나 급가속, 공중 방향전환 등도 더 좋게
    /// 하고. 그래서 적들한테 붙잡힐듯 말듯 피하면서 농락하는"): what the keys do while the knight's E is on (RagdollPawn.KnightRush.cs has
    /// the state itself, its numbers and its end). It runs on the floor as everyone does, only far nimbler; it does not fly. Host side.
    ///   its feet      it starts, stops dead and turns right round in an instant, and turns in the air by the keys (KdNimble).
    ///   F             a hop off a head: whoever's is near, from the floor (hands on it, over him) or in the air (hooves on it: he is
    ///                 pressed flat by the push, for a short time). Thrown up no higher than the vault, it is an ordinary jump from
    ///                 there: the next head has to be steered to and pressed for in time. No cooldown; a press for nobody costs a
    ///                 moment.
    ///   left click    a wall right by it, in the air or before it on the floor: both hind legs on it and off it, away from whoever
    ///                 is behind. The same wall once.
    ///   right click   the back kick (KrKick), in the air too.
    ///   a near miss   who dives or reaches for it and only just does not get it gives it a second more.
    /// The hop and the wall run as the leap's skill (PawnRushSkillIds.KnightLeap, whatever stands in the first slot) with
    /// <see cref="KdNote"/> set, for the tenth of a second they carry it; no packet of their own.
    /// </summary>
    public partial class RagdollPawn
    {
        // The moments (SkillFxKind.KnightRush's count): off to a head, its hands first or its hooves (its target; normal.y counts the
        // flurry), its hooves on it, off it again (normal.x 1 off its hooves), onto a wall and off it (the wall's side in normal), a press
        // for nobody, a lunge that only just missed it (its target).
        public const int KdVault = 40, KdOnto = 41, KdTrod = 42, KdOff = 43, KdWallOn = 44, KdWallOff = 45, KdMiss = 46, KdDodged = 47;

        Vector3 kdWay = Vector3.forward, kdFrom, kdFromVel, kdAt, kdWallN;
        float kdT, kdFor, kdKept, kdWait, kdPause, kdThrough, kdCarry, kdSlipped, kdChainAt = -9f, kdLastAt = -9f, kdWallKept, kdDodgeAt = -9f;
        int kdChain, kdWalls;
        bool kdHands, kdOverEdge, kdAsked, kdWallKey, kdOnWall;
        RagdollPawn kdOnto, kdLast;
        Collider kdWall;
        // Who has just lunged at it, and how long until that counts as missed (s); when each may count again (Time.time).
        readonly List<(RagdollPawn who, float left)> kdLunges = new List<(RagdollPawn, float)>();
        readonly Dictionary<RagdollPawn, float> kdLunged = new Dictionary<RagdollPawn, float>();

        /// <summary>How many heads this flurry has (any PC, by the moments), and how long since the last (s).</summary>
        public int KdFlurry => Time.time < kdSeenAt + KnightRushFeel.ChainKeep ? kdSeen : 0;
        public float KdFlurryAgo => Time.time - kdSeenAt;
        int kdSeen;
        float kdSeenAt = -9f;

        /// <summary>Free to hop or kick off a wall (as CanStartSkill, but in the air too and whatever cooldown its slot has).</summary>
        bool KdMay => State == PawnState.Active && planPhase == PlanPhase.None && !Climbing && rope == null && !Floating && !BeingHeld && !Squashed && !Staggered
                      && bindLeft <= 0f && !chainCarry && ghostLeft <= 0f && !Returning4 && !CcBlocksStart4 && !PrayerHeldHere && !Diving
                      && (hookPhase == HookPhase.None || hookPhase == HookPhase.Held);

        /// <summary>What it ran against does not move itself: a wall, a slope, a step.</summary>
        static bool KdStill(Collision c) =>
            (c.rigidbody == null || c.rigidbody.linearVelocity.sqrMagnitude < 1f) && c.collider.GetComponentInParent<RagdollHazard>() == null;

        void KdClear()
        {
            kdOnto = kdLast = null;
            kdWall = null;
            kdKept = kdWait = kdPause = kdCarry = kdThrough = kdSlipped = kdWallKept = 0f;
            kdChain = kdWalls = 0;
            kdAsked = kdWallKey = kdOnWall = false;
            kdLunges.Clear();
            kdLunged.Clear();
        }

        // ---------------------------------------------------------------- its feet

        /// <summary>The run, in the dance (Locomotion): the whole body's speed goes to what the keys want at once, on the floor and, less
        /// so, in the air. False: as everyone (held, just hit, on a pad's arc, a wall right before it on the floor).</summary>
        bool KdNimble(Vector3 want, Vector3 frame, bool planted, bool moving, float dt, ref Vector3 own)
        {
            if (!RageNow || State != PawnState.Active || flight || launched || Diving || BeingHeld || Grabbing || shoveTimer > 0f || hitTimer > 0f || Staggered
                || dashing || planPhase != PlanPhase.None || CcAccelScale < 0.99f) return false;
            if (!planted && kdCarry > 0f)
            {
                own = Flat(ComVelocity()) - frame;   // (just thrown off a head or a wall: the keys do not take that back)
                return true;
            }
            Vector3 v = Flat(ComVelocity()) - frame;
            float rate = planted ? !moving ? KnightRushFeel.NimbleStop : Vector3.Dot(v, want) < 0f ? KnightRushFeel.NimbleTurn : KnightRushFeel.NimbleGo
                                 : moving ? KnightRushFeel.NimbleAir : KnightRushFeel.NimbleAirStop;
            if (contactTimer > 0f) rate *= KnightRushFeel.NimbleTouch;
            Vector3 next = Vector3.MoveTowards(v, want, rate * dt * FloorSlipAccelScale);
            float run = next.magnitude;
            if (run > 0.3f && KrWallAhead(next / run, 0.34f + run * dt, out Vector3 wall))
            {
                if (planted) return false;
                Vector3 n = FlatDir(wall, -next);
                next -= n * Mathf.Min(0f, Vector3.Dot(next, n));   // (along it, not into it: it would hang there)
            }
            Vector3 change = next - v;
            foreach (var rb in bodies)
                if (!rb.isKinematic) rb.linearVelocity += change;
            own = next;
            return true;
        }

        // ---------------------------------------------------------------- F: from head to head

        /// <summary>It would come at him hands first: from the floor, or too low in the air for its hooves.</summary>
        static bool KdHandsFirst(RagdollPawn o, float feet, bool floor) => floor || KrTopOf(o) - feet > 0.4f;

        /// <summary>Where its hips are with its hooves, or its hands, on that head.</summary>
        Vector3 KdGoal(RagdollPawn e, bool hands, Vector3 way)
        {
            if (hands) return KvHands(e, way);
            Vector3 head = e.bodies[(int)BodyId.Head].position;
            return new Vector3(head.x, KrTopOf(e) + standHeight + 0.02f, head.z);
        }

        /// <summary>Whose head F would hop off now, the keys pointing along <paramref name="way"/> (any PC: its own player's screen marks
        /// him): the nearest, sooner the straighter ahead, at whatever height it can get to from here.</summary>
        public RagdollPawn KdHead(Vector3 way)
        {
            RagdollPawn best = null;
            Vector3 hips = bodies[0].position;
            float bestScore = float.MaxValue, feet = hips.y - standHeight;
            bool floor = Grounded || coyote > 0f;
            way = FlatDir(way, facing);
            foreach (var o in All)
            {
                if (!UltFoe(o) || o.CurrentCc == Cc4.Flat || (o == kdLast && Time.time < kdLastAt + KnightRushFeel.HopSame)) continue;
                Vector3 to = Flat(o.bodies[0].position - hips);
                float far = to.magnitude, up = KrTopOf(o) - feet;
                if (far > (floor ? KnightRushFeel.HopReach : KnightRushFeel.HopAirReach) || up > (floor ? KnightRushFeel.HopUpTo : KnightRushFeel.HopAirUpTo)
                    || up < -(floor ? KnightRushFeel.HopDownTo : KnightRushFeel.HopAirDownTo)) continue;
                float off = far > KnightRushFeel.HopBeside ? Vector3.Angle(to, way) : 0f, score = far + off / 35f;
                if (off > KnightRushFeel.HopCone || score >= bestScore || !KrWayTo(hips, KdGoal(o, KdHandsFirst(o, feet, floor), FlatDir(to, way)), out _)) continue;
                bestScore = score;
                best = o;
            }
            return best;
        }

        /// <summary>Which way it wants to go: the keys, or the way it looks.</summary>
        Vector3 KdKeys(out bool held)
        {
            Vector3 keys = Flat(skillMoveRaw);
            held = keys.sqrMagnitude > 0.04f;
            return held ? keys.normalized : AimFlat();
        }

        /// <summary>Nothing under way: the left click kicks off a wall; F's press waits a moment for a head to come near enough, then it was
        /// for nobody.</summary>
        void KdRest(bool press, float dt)
        {
            if (KdWallGo(dt)) return;
            kdWait -= dt;
            kdKept = press ? KnightRushFeel.HopKeep : kdKept - dt;
            kdAsked |= press;
            if (!kdAsked || krLeft <= 0f) return;
            if (kdKept <= 0f)
            {
                kdAsked = false;
                if (kdWait > 0f || !KdMay) return;
                kdWait = KnightRushFeel.HopMiss;
                Fx(SkillFxKind.KnightRush, null, FeetPoint, KdKeys(out _), KdMiss);
                return;
            }
            if (kdWait > 0f || !KdMay) return;
            Vector3 way = KdKeys(out _);
            var e = KdHead(way);
            if (e != null) KdGo(e, way);
        }

        /// <summary>The way to that head, begun.</summary>
        void KdGo(RagdollPawn e, Vector3 way)
        {
            Vector3 hips = bodies[0].position;
            bool floor = Grounded || coyote > 0f;
            KdBegin();
            kdHands = KdHandsFirst(e, hips.y - standHeight, floor);
            kdWay = planDir = FlatDir(e.bodies[0].position - hips, way);
            Vector3 goal = KdGoal(e, kdHands, kdWay);
            kdOnto = e;
            kdPause = 0f;
            kdFrom = hips;
            kdFromVel = Vector3.ClampMagnitude(bodies[0].linearVelocity, 6f);
            KrWayTo(hips, goal, out kdOverEdge);
            kdFor = Mathf.Clamp(((goal - hips).magnitude + (kdOverEdge ? 0.8f : 0f)) / KnightRushFeel.HopSpeed, KnightRushFeel.HopMin, KnightRushFeel.HopMax);
            kdChain = Time.time < kdChainAt + KnightRushFeel.ChainKeep ? kdChain + 1 : 1;
            kdChainAt = Time.time;
            Face(kdWay);
            SkillDetail = Loc.F("나이트댄스 ×{0}", kdChain);
            Fx(SkillFxKind.KnightRush, e, FeetPoint, kdWay, kdHands ? KdVault : KdOnto, kdFor, new Vector3(0f, kdChain, 0f));
        }

        /// <summary>It is carried from here, past everyone else's body.</summary>
        void KdBegin()
        {
            HaltDash();
            planPhase = PlanPhase.Active;
            planTarget = null;
            planPoint = FeetPoint;
            planNote = KdNote;
            planTime = kdT = kdKept = kdCarry = kdThrough = 0f;
            kdAsked = kdOnWall = false;
            KrPass(true);
            KeepSkillLandingSafe(2f);
        }

        /// <summary>Carried to a head, on it, or on a wall.</summary>
        void KdRun(bool press, float dt)
        {
            planTime += dt;
            kdT += dt;
            if (press)
            {
                kdAsked = true;   // (pressed on the way already: it goes for the next one as soon as it can)
                kdKept = KnightRushFeel.HopKeep;
            }
            else kdKept -= dt;
            Vector3 hips = bodies[0].position;
            float gain = 1f / Mathf.Max(0.001f, dt);
            if (kdOnWall)
            {
                KdWallRun(hips, gain);
                return;
            }
            var e = kdOnto;
            if (e == null || !UltFoe(e) || planTime > 1.5f || Climbing || rope != null)
            {
                KdLeave(kdWay * 1.5f);
                return;
            }
            Vector3 goal = KdGoal(e, kdHands, kdWay), left = Flat(goal - hips);
            if (kdPause > 0f)
            {
                // On him: down with his head like on a spring, its hands going on over him.
                kdPause -= dt;
                float u = 1f - Mathf.Clamp01(kdPause / (kdHands ? KnightRushFeel.HopPlant : KnightRushFeel.HopTread));
                if (kdHands) goal += kdWay * (KnightRushFeel.VaultBack * 0.8f * u);
                Fly(goal + Vector3.down * (KnightRushFeel.HopDip * KvDip(u)), Vector3.zero, 0f, default, gain);
                if (kdPause <= 0f) KdThrow(e);
                return;
            }
            if (kdT >= kdFor)
            {
                if ((hips - goal).sqrMagnitude > 1f)
                {
                    KdLeave(kdWay * 1.5f);   // (something solid held it up on the way)
                    return;
                }
                kdPause = kdHands ? KnightRushFeel.HopPlant : KnightRushFeel.HopTread;
                kdLast = e;
                kdLastAt = kdChainAt = Time.time;
                kdWalls = 0;
                kdWall = null;
                e.Stagger(KnightRushFeel.HopStagger);
                if (e.Grounded) e.AddVelocity(-Flat(e.bodies[0].linearVelocity) * 0.7f);
                Vector3 top = e.bodies[(int)BodyId.Head].position;
                top.y = KrTopOf(e);
                Fx(SkillFxKind.KnightRush, e, top, kdWay, kdHands ? KvPlant : KdTrod, kdPause);
                Fly(goal, Vector3.zero, 0f, default, gain);
                return;
            }
            if (!kdOverEdge && left.sqrMagnitude > 0.04f && KrWallAhead(FlatDir(left, kdWay), Mathf.Min(0.42f, left.magnitude + 0.05f)))
            {
                KdLeave(Vector3.up);
                return;
            }
            // From the floor low at him and up at the last; in the air a little bow that comes down onto him.
            float v = Mathf.Clamp01((kdT + dt) / kdFor), over = kdHands ? 0.12f : 0.32f + 0.08f * left.magnitude;
            Vector3 b = kdFrom + kdFromVel * (kdFor * 0.3f) + Flat(goal - kdFrom) * 0.3f, c = goal - Flat(goal - kdFrom) * 0.2f + Vector3.up * over;
            b.y = Mathf.Max(b.y, Mathf.Lerp(kdFrom.y, goal.y, kdHands ? 0.2f : 0.5f) + over * 0.6f);
            Fly(KrBow(kdFrom, b, c, goal, kdOverEdge, v), Vector3.zero, 0f, default, gain);
        }

        /// <summary>Up off that head, the way the keys say; none held, a little on over him. Its hooves press him flat as they push.</summary>
        void KdThrow(RagdollPawn e)
        {
            Vector3 way = KdKeys(out bool held);
            if (!held) way = kdWay;
            float up = kdHands ? KnightRushFeel.HopRise : KnightRushFeel.HopTreadRise;
            if (!kdHands && e.GiveCc(Cc4.Flat, KnightRushFeel.HopFlat, this))
            {
                FeelHit(e, e.bodies[(int)BodyId.Head].position, way, FeelHard);
                KrGain(KnightRushFeel.GainHop, e);
            }
            kdWait = KnightRushFeel.HopAgain;
            kdKept = kdAsked ? KnightRushFeel.HopKeep + KnightRushFeel.HopAgain : 0f;
            Vector3 from = FeetPoint;
            KdLeave(way * (held ? KnightRushFeel.HopOn : KnightRushFeel.HopStill) + Vector3.up * up);
            kdWay = way;
            Face(way);
            Fx(SkillFxKind.KnightRush, e, from, way, KdOff, 2f * up / Gravity4, new Vector3(kdHands ? 0f : 1f, kdChain, 0f));
        }

        /// <summary>Carried no more: from here with that speed, as in any jump; for a moment the keys do not take it back and it slips past
        /// the others.</summary>
        void KdLeave(Vector3 speed)
        {
            EndFlight(speed);
            launched = false;
            carryVel = Vector3.zero;
            anchorVel = Flat(speed);
            skillAirSteer = 0f;
            coyote = 0f;
            airTimer = Mathf.Max(airTimer, 0.12f);
            jumpTimer = Mathf.Max(jumpTimer, 0.3f);
            Grounded = false;
            KeepSkillLandingSafe(1.5f);
            kdCarry = KnightRushFeel.HopCarry;
            kdThrough = KnightRushFeel.HopThrough;
            kdSlipped = 0f;
            kdOnto = null;
            kdOnWall = false;
            EndPlanSkill();
        }

        // ---------------------------------------------------------------- the left click: off a wall

        /// <summary>The wall it could kick off now (any PC: its own player's screen shows the click): the nearest round it, rather the one
        /// the keys or its run point at; on the floor only one right before it.</summary>
        public bool KdWallBy(out RaycastHit wall)
        {
            wall = default;
            Vector3 hips = bodies[0].position + Vector3.up * 0.05f, run = Flat(bodies[0].linearVelocity), rather = Flat(skillMoveRaw);
            rather = rather.sqrMagnitude > 0.04f ? rather.normalized : run.sqrMagnitude > 1f ? run.normalized : FlatDir(facing);
            bool floor = Grounded;
            if (!floor && kdWalls >= KnightRushFeel.WallMost) return false;
            float best = float.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                Vector3 way = Quaternion.AngleAxis(i * 30f, Vector3.up) * rather;
                float with = Vector3.Dot(way, rather);
                if (floor && with < 0.6f) continue;
                if (!SolidRay(hips, way, KnightRushFeel.WallReach, out var hit) || Mathf.Abs(hit.normal.y) > 0.45f || Vector3.Dot(hit.normal, way) > -0.35f) continue;
                if (!floor && hit.collider == kdWall && Vector3.Dot(FlatDir(hit.normal, -way), kdWallN) > 0.7f) continue;   // (that one it has just kicked)
                float score = hit.distance - 0.2f * with;
                if (score >= best || hit.collider.GetComponentInParent<RagdollHazard>() != null) continue;
                // (A wall, not the edge of a step: there is something for its hooves higher up too, or it is in the air beside it.)
                if (floor && !SolidRay(hips + Vector3.up * 0.7f, way, KnightRushFeel.WallReach + 0.3f, out _)) continue;
                best = score;
                wall = hit;
            }
            return best < float.MaxValue;
        }

        bool KdWallGo(float dt)
        {
            if (Grounded)
            {
                kdWalls = 0;
                kdWall = null;
            }
            kdWallKept = kdWallKey ? KnightRushFeel.WallKeep : kdWallKept - dt;
            kdWallKey = false;
            if (kdWallKept <= 0f || krLeft <= 0f || !KdMay || !KdWallBy(out var wall)) return false;
            kdWallKept = 0f;
            bool floor = Grounded;
            Vector3 hips = bodies[0].position;
            KdBegin();
            kdOnWall = true;
            kdOnto = null;
            kdWalls = floor ? 1 : kdWalls + 1;
            kdWall = wall.collider;
            kdWallN = FlatDir(wall.normal, -facing);
            kdFrom = hips;
            kdAt = new Vector3(wall.point.x, hips.y + (floor ? 0.42f : 0.06f), wall.point.z) + kdWallN * 0.42f;
            kdWay = planDir = kdWallN;
            Face(kdWallN);   // (its tail to the wall: it kicks as it kicks behind it)
            SkillDetail = Loc.T("벽차기!");
            Fx(SkillFxKind.KnightRush, null, wall.point, kdWallN, KdWallOn, KnightRushFeel.WallPlant, new Vector3(kdWallN.x, floor ? 1f : 0f, kdWallN.z));
            return true;
        }

        void KdWallRun(Vector3 hips, float gain)
        {
            float u = Mathf.Clamp01(kdT / KnightRushFeel.WallPlant);
            if (u < 1f)
            {
                Fly(Vector3.Lerp(kdFrom, kdAt, Mathf.SmoothStep(0f, 1f, u / 0.7f)), Vector3.zero, 0f, default, gain);
                return;
            }
            // Out from it, aside with the keys as far as they say.
            Vector3 keys = Flat(skillMoveRaw), way = kdWallN;
            if (keys.sqrMagnitude > 0.04f)
            {
                float turn = Vector3.SignedAngle(kdWallN, keys, Vector3.up);
                if (Mathf.Abs(turn) < 160f) way = Quaternion.AngleAxis(Mathf.Clamp(turn, -KnightRushFeel.WallAside, KnightRushFeel.WallAside), Vector3.up) * kdWallN;
            }
            Vector3 side = kdWallN;
            KdLeave(way * KnightRushFeel.WallOut + Vector3.up * KnightRushFeel.WallUp);
            kdCarry = KnightRushFeel.WallCarry;
            kdWay = way;
            Face(way);
            Fx(SkillFxKind.KnightRush, null, hips - side * 0.4f, way, KdWallOff, 2f * KnightRushFeel.WallUp / Gravity4, side);
        }

        // ---------------------------------------------------------------- a lunge that only just misses it

        /// <summary>Who dives at it or reaches for it from right by it; still free a moment later, it has got away from him.</summary>
        void KdDodgeStep(float dt)
        {
            if (BeingHeld || State != PawnState.Active)
            {
                kdLunges.Clear();
                return;
            }
            Vector3 hips = bodies[0].position;
            for (int i = kdLunges.Count - 1; i >= 0; i--)
            {
                var (who, left) = kdLunges[i];
                left -= dt;
                if (left > 0f)
                {
                    kdLunges[i] = (who, left);
                    continue;
                }
                kdLunges.RemoveAt(i);
                if (who == null || who.CurrentCc == Cc4.Flat || Time.time < kdDodgeAt + 0.3f) continue;
                kdDodgeAt = Time.time;
                SkillDetail = Loc.T("아슬아슬!");
                Fx(SkillFxKind.KnightRush, who, FeetPoint, FlatDir(Flat(who.bodies[0].position - hips), facing), KdDodged);
                KrGain(KnightRushFeel.GainDodge, who);
            }
            foreach (var o in All)
            {
                // (Not UltFoe's: whoever dives lies in the air already.)
                if (o == null || o == this || o.NetworkPuppet || !IsEnemyOf(o) || !(o.Diving || o.input.grab && !o.Grabbing && o.State == PawnState.Active)) continue;
                Vector3 to = hips - o.bodies[0].position;
                if (Mathf.Abs(to.y) > 1.2f || Flat(to).magnitude > KnightRushFeel.DodgeNear || Vector3.Angle(Flat(to), o.facing) > KnightRushFeel.DodgeCone) continue;
                if (kdLunged.TryGetValue(o, out float again) && Time.time < again) continue;
                kdLunged[o] = Time.time + KnightRushFeel.DodgeAgain;
                kdLunges.Add((o, KnightRushFeel.DodgeWait));
            }
        }

        /// <summary>Every step of the dance, the host's (StepKnightRush).</summary>
        void KdStep(float dt)
        {
            kdCarry -= dt;
            KdDodgeStep(dt);
        }

        /// <summary>Past the others a moment more after a hop - and no sooner solid again than it is out of whoever it went over.</summary>
        void KdThroughStep(float dt)
        {
            if (kdThrough <= 0f) return;
            kdThrough -= dt;
            kdSlipped += dt;
            if (kdThrough > 0f || kdSlipped > KnightRushFeel.HopThrough + 0.35f) return;
            Vector3 hips = bodies[0].position;
            foreach (var o in All)
            {
                if (o == null || o == this || o.CurrentCc == Cc4.Flat) continue;
                Vector3 to = o.bodies[0].position - hips;
                if (Flat(to).sqrMagnitude > 0.3f || Mathf.Abs(to.y) > 1f) continue;
                kdThrough = dt;
                return;
            }
        }
    }
}
