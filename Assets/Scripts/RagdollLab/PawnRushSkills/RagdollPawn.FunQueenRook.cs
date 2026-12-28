using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Pawn Rush's first fun test, the queen's and the rook's part (2026-12-05; knobs and notes: PawnRushQueenRookFun). Host
    /// side; every PC draws it from the moments below (PawnRushSkillFx.FunQueenRook.cs) and from the bodies the host moves.
    /// Every entry checks the switch and its knob first, and with them off leaves the old code to run as it did.
    ///
    ///   행차 되감기 (165)   RagdollPawn.SetFourC.cs calls UpdateProcessionFun (the prep), FunRollUp4 (a catch) and
    ///                      StepFunQueenRook4 (the rolls back, every step)
    ///   성벽 짓기 (180)     RagdollPawn.SetFourJYC.cs's keys call FunBuildWalk4; StepFunQueenRook4 slides pieces off the top
    ///   무엄하다! (164)     RagdollPawn.SetFour.cs's shout calls FunInsolentPop4 for each one it reaches
    ///   퀸 패시브          RagdollPawn.SetFourC.cs's keys call FunQueenKeys4
    ///
    /// The moments (no new SkillFxKind: new counts of the skills' own kinds, which nothing else took):
    ///   S4Carpet 5  the prep (at: her feet, dir: the carpet's way; size: seconds; normal: length, width)
    ///   S4Carpet 6  one rolled back (target; at: its hips, dir: the way back; size: seconds; normal.x: metres)
    ///   S4Carpet 7  its roll back over (target; size: seconds it still lies; normal: metres, 1 if an edge stopped it)
    ///   S4Shout 2   one popped "뿅" (target; at: its head, dir: the way; size: metres)
    ///   S4Teeter    raised by the piece stopped at an edge (its own look, as a skill's own teeter)
    /// </summary>
    public partial class RagdollPawn
    {
        public const int FunCarpetPrep = 5, FunCarpetRollBack = 6, FunCarpetUnrolled = 7, FunShoutPop = 2;

        sealed class FunRoll4
        {
            public RagdollPawn who;
            public Vector3 way, from;
            public CarpetPath4 path;   // R1208: the carpet it is rolled back along (it follows its slope)
            public float t, hold, most, speed, down, lost, moved;
            public bool started;
            public Cc4 cc;   // (R1034: its hindrance once caught - 콰당!, or the one 콰당! left on it)
        }

        readonly List<FunRoll4> funRolls4 = new List<FunRoll4>();
        readonly HashSet<PawnRushKitWall> funWalls4 = new HashSet<PawnRushKitWall>();
        readonly List<PawnRushKitWall> funWallsGone4 = new List<PawnRushKitWall>();
        // The side of each 성벽 짓기 wall each piece was last on below its top (a climber goes over to the other). Kept per
        // wall: the sides of two legs at a turn are in different frames (check 12-05: one per piece let a corner's other leg
        // overwrite it, so a climber could be slid back the way it came).
        readonly Dictionary<(PawnRushKitWall, RagdollPawn), float> funWallSide4 = new Dictionary<(PawnRushKitWall, RagdollPawn), float>();
        // Pieces being slid off a top now (a slide is told once).
        readonly HashSet<RagdollPawn> funSliding4 = new HashSet<RagdollPawn>();
        readonly HashSet<RagdollPawn> funSlidNow4 = new HashSet<RagdollPawn>();
        // The rook's walk while its clone builds: where it was last step, how far it went, how long it built.
        Vector3 funBuildLast4;
        float funBuildWalked4, funBuildFor4;
        bool funBuildSeen4;

        // ---------------------------------------------------------------- 165 행차: the prep

        /// <summary>RagdollPawn.SetFourC.cs UpdateProcession: whether this runs it (the prep is on, or a prep is under way -
        /// origin/main's 행차 never has a phase, so one under way is this one's even if the switch went off meanwhile).</summary>
        bool FunProcessionTakes => planPhase != PlanPhase.None || PawnRushQueenRookFun.PrepOn;

        /// <summary>행차 with its prep: the key shows a red roll in front of her for CarpetPrep s (she keeps running, the
        /// carpet's way kept from the key), then the carpet goes from where she is then, as origin/main's does at once.</summary>
        void UpdateProcessionFun(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                {
                    if (!press || !CanStartSkill()) return;
                    SkillUses++;
                    float prep = Mathf.Max(0.05f, PawnRushQueenRookFun.CarpetPrep);
                    planDir = FlatDir(AimRay());
                    planPoint = FeetPoint;
                    planTime = 0f;
                    planPhase = PlanPhase.Windup;
                    SkillDetail = Loc.T("행차");
                    Fx(SkillFxKind.S4Carpet, null, FeetPoint, planDir, FunCarpetPrep, prep, new Vector3(s.carpetLength, s.carpetWide, 0f));
                    return;
                }
                case PlanPhase.Windup:
                {
                    planTime += dt;
                    if (planTime < Mathf.Max(0.05f, PawnRushQueenRookFun.CarpetPrep)) return;
                    Vector3 from = FeetPoint, dir = FlatDir(planDir);
                    RollCarpet4(s, from, dir);   // (R1034: up to the first wall, RagdollPawn.SetFourC.cs)
                    EndPlanSkill();
                    SkillDetail = Loc.T("행차");
                    StartCooldown(SetFourCooldown(PawnRushSkillIds.Procession, s));
                    return;
                }
                default:
                    EndPlanSkill();
                    return;
            }
        }

        // ---------------------------------------------------------------- 165 행차: rolled up, rolled back

        /// <summary>RagdollPawn.SetFourC.cs StepCarpet4, the carpet's front reaching <paramref name="o"/>: true when this took
        /// it (rolled up where it is, to be rolled back toward the queen); false leaves origin/main's push on.</summary>
        bool FunRollUp4(PawnRushSkillParams s, RagdollPawn o)
        {
            if (!PawnRushQueenRookFun.RewindOn || carpet4 == null || o == null) return false;
            Vector3 way = -carpet4.dir;
            // Back along the carpet, toward where she rolled it: at most RewindMost, never past its start (0.6 m short).
            float along = Vector3.Dot(Flat(o.bodies[0].position - carpet4.from), carpet4.dir);
            float most = Mathf.Clamp(Mathf.Min(PawnRushQueenRookFun.RewindMost, along - 0.6f), 0f, Mathf.Max(0f, PawnRushQueenRookFun.RewindMost));
            float speed = Mathf.Max(1f, PawnRushQueenRookFun.RewindSpeed);
            float hold = Mathf.Max(0f, PawnRushQueenRookFun.RewindHold);
            float roll = most / speed;
            // The lie at the end: carpetRoll, cut so the whole costs at most the cap (worked out: down + up + the metres back).
            float lie = s.carpetRoll;
            float cap = PawnRushQueenRookFun.RewindLostCap;
            if (cap > 0f) lie = Mathf.Min(lie, cap - Mathf.Max(0f, PawnRushQueenRookFun.GetUpGuess) - hold - roll - most / PawnRushQueenRookFun.SprintRef);
            lie = Mathf.Max(0.5f, lie);
            float down = hold + roll + lie;
            // 12-05 review: a catch the piece turned away (out of reach of skills, in the water, 멈춤) is not one - origin's
            // path then (its speed and the look are not touched here). R1034: GiveCc says so itself now (a piece down
            // already, flat or just up is turned away too), and 콰당! leaves a hindrance it had on (skill priority §4-4).
            if (!o.GiveCc(Cc4.Flop, down, this, null, PawnRushSkillIds.Procession)) return false;
            // Caught where it is: its run's speed goes (origin/main threw it on along the carpet), a little hop as it is wrapped.
            o.AddVelocity(-Flat(o.bodies[0].linearVelocity) + Vector3.up * 1.2f);
            Fx(SkillFxKind.S4Carpet, o, o.bodies[0].position, carpet4.dir, 1, hold + roll + 0.1f);
            funRolls4.Add(new FunRoll4
            {
                who = o, way = way, path = carpet4.path, hold = hold, most = most, speed = speed, down = down, cc = o.CurrentCc,
                lost = down + Mathf.Max(0f, PawnRushQueenRookFun.GetUpGuess) + most / PawnRushQueenRookFun.SprintRef,
            });
            SkillDetail = Loc.F("행차 → {0} 돌돌 말기!", o.DisplayName);
            return true;
        }

        /// <summary>12-05 review (fairness rule 1): a floor under the piece now - on its feet on it, or lying on it (the hips
        /// within a step of it) - not in the air over a gap or on a wall. RagdollPawn.SetFourC.cs StepCarpet4 lets the carpet
        /// take only such a piece while the rewind plays: one in the air is not stopped dead over a gap (it may be taken once
        /// it lands, if the front still covers it).</summary>
        bool FunFloorUnder4 => State == PawnState.Ragdoll ? groundFound : Grounded && !Climbing;

        /// <summary>Every step (UpdateSetFourCStates, the host's): the rolls back and the walls' tops.</summary>
        void StepFunQueenRook4(PawnRushSkillParams s, float dt)
        {
            // (With the switch off nothing is started here, and nothing below runs once what was started is over.)
            if (funRolls4.Count > 0) StepFunRolls4(s, dt);
            bool building = PlanSkill == PawnRushSkillIds.WallBuild;
            if (funWalls4.Count > 0 || (building && PawnRushQueenRookFun.WallNoStandOn)) StepFunWalls4();
            if (funBuildSeen4 || (building && PawnRushFunTest.On)) StepFunBuildWalk4(dt);
        }

        void StepFunRolls4(PawnRushSkillParams s, float dt)
        {
            for (int i = funRolls4.Count - 1; i >= 0; i--)
            {
                var r = funRolls4[i];
                var o = r.who;
                // Up already, in the water, gone, or no longer this carpet's 콰당!: nothing more to roll.
                if (o == null || o.bodies == null || o.bodies[0] == null || o.Floating || o.State != PawnState.Ragdoll || o.CurrentCc != r.cc)
                {
                    funRolls4.RemoveAt(i);
                    continue;
                }
                r.t += dt;
                Vector3 own = Flat(o.bodies[0].linearVelocity);
                if (r.t < r.hold)
                {
                    // Wrapped where it was caught: no sliding on.
                    if (own.sqrMagnitude > 0.01f) o.AddVelocity(-own * Mathf.Clamp01(dt * 15f));
                    continue;
                }
                if (!r.started)
                {
                    r.started = true;
                    r.from = o.bodies[0].position;
                    if (r.most > 0.05f) Fx(SkillFxKind.S4Carpet, o, o.bodies[0].position, r.way, FunCarpetRollBack, r.most / r.speed, new Vector3(r.most, 0f, 0f));
                }
                r.moved = Mathf.Max(0f, Vector3.Dot(Flat(o.bodies[0].position - r.from), r.way));
                float left = r.most - r.moved;
                bool edge = false, stop = left <= 0.05f || r.t > r.hold + r.most / r.speed + 0.8f;
                // Fairness rule 1 (종합_초안 4-2): what a far skill does stops short of a drop - a teeter, never a fall.
                if (!stop && o.EdgeAhead4(r.way, 0.55f)) stop = edge = true;
                // A wall or a step up in the way: it stops against it.
                // R1208: along the carpet's own slope - on a stair or a ramp the next step's face is not such a wall (one
                // rolled back up a stair stopped against it at once), and it is looked for from over the cloth.
                float slope = RollSlope4(r, o, out float lift);
                Vector3 look = (r.way + Vector3.up * slope).normalized;
                if (!stop && o.SolidRay(o.bodies[0].position + Vector3.up * (0.1f + Mathf.Max(0f, lift)), look, 0.45f, out _)) stop = true;
                if (stop)
                {
                    float on = Vector3.Dot(own, r.way);
                    if (on > 0f) o.AddVelocity(-r.way * on);
                    if (edge) o.Fx(SkillFxKind.S4Teeter, null, o.FeetPoint + r.way * 0.3f, r.way, 0, s.teeterTime);
                    float still = Mathf.Max(0f, o.CcLeft);
                    Fx(SkillFxKind.S4Carpet, o, o.bodies[0].position, r.way, FunCarpetUnrolled, still, new Vector3(r.moved, edge ? 1f : 0f, 0f));
                    float lost = r.lost - (r.most - r.moved) / PawnRushQueenRookFun.SprintRef;
                    PawnRushQueenRookFun.TellRewound(this, o, r.moved, edge, r.down, lost);
                    Log($"행차 되감기: {o.DisplayName} {r.moved:0.0} m{(edge ? " (낭떠러지 앞 멈춤)" : "")}, 잃은 시간 약 {lost:0.0}초 (계산)");
                    funRolls4.RemoveAt(i);
                    continue;
                }
                // Rolled back at its speed, slowing for the last half metre so it does not slide on past it.
                Vector3 want = r.way * Mathf.Min(r.speed, Mathf.Max(1.5f, left * 10f));
                Vector3 add = want - own;
                // R1208: on a slope it is carried along the cloth, its hips over the steps' edges, not dragged into them.
                if (Mathf.Abs(slope) > 0.05f)
                    add.y = Mathf.Clamp(want.magnitude * slope + lift * 10f, -8f, 8f) - o.bodies[0].linearVelocity.y;
                o.AddVelocity(add);
            }
        }

        /// <summary>R1208: how steep the carpet is under one rolled back, the way it goes (0 on a level floor), and how far its
        /// hips are under where they ride (RollRide4 over the cloth; below 0: over it).</summary>
        static float RollSlope4(FunRoll4 r, RagdollPawn o, out float lift)
        {
            lift = 0f;
            if (r.path == null || r.path.Level) return 0f;
            Vector3 hips = o.bodies[0].position;
            float cloth = r.path.HeightUnder(hips, out float along, out _);
            // (The way back is against the carpet's own.)
            float slope = -r.path.Slope(along - 0.2f, 0.35f);
            if (Mathf.Abs(slope) > 0.05f) lift = cloth + RollRide4 - hips.y;
            return slope;
        }

        const float RollRide4 = 0.38f;

        // ---------------------------------------------------------------- 180 성벽 짓기: walking, and nobody on top

        /// <summary>RagdollPawn.SetFourJYC.cs SetFourJYCKeys, building (<paramref name="m"/> the move keys, which turn the
        /// clone): the rook's own walk - zero (a statue, as origin/main) unless the knob is on. Along the clone's way, by
        /// itself (WallWalkAuto: no key held, so every turn's fresh press stays free; the key against the way held stands
        /// it) or by the keys' part along the way; a side key only turns the clone, as ever. Beside the wall, not inside it
        /// (the rook's own walls let it through, and the first one starts at its feet). Never toward a drop: the camera is
        /// on the clone and the player cannot see its feet.</summary>
        Vector3 FunBuildWalk4(Vector3 m)
        {
            if (!PawnRushQueenRookFun.WallWalkOn) return Vector3.zero;
            Vector3 flat = Flat(m);
            if (flat.sqrMagnitude > 1f) flat.Normalize();
            Vector3 way = FlatDir(jyCloneDir);
            float ahead = Vector3.Dot(flat, way);
            if (PawnRushQueenRookFun.WallWalkAuto)
            {
                if (ahead < -0.5f) return Vector3.zero;
                ahead = 1f;
            }
            else if (Mathf.Abs(ahead) < 0.05f) return Vector3.zero;
            Vector3 walk = FlatDir(way * Mathf.Sign(ahead) + FunBesideWall4(way));
            walk *= Mathf.Abs(ahead) * Mathf.Clamp01(PawnRushQueenRookFun.WallWalkScale);
            if (walk.sqrMagnitude < 0.0025f) return Vector3.zero;
            if (EdgeAhead4(walk, 0.6f)) return Vector3.zero;
            return walk;
        }

        /// <summary>RagdollPawn.PawnRushSkills.cs PreSkills, after CcKeys (12-05 review, level): the walk as it really goes -
        /// a hindrance (헤롱헤롱) may have turned the keys after FunBuildWalk4 looked for a drop - looked at again, and stopped
        /// short of one. Nothing unless the rook builds with the walk on.</summary>
        void FunBuildWalkAfterCc4()
        {
            if (PlanSkill != PawnRushSkillIds.WallBuild || planPhase != PlanPhase.Active || !PawnRushQueenRookFun.WallWalkOn) return;
            Vector3 m = Flat(input.move);
            if (m.sqrMagnitude > 0.0025f && EdgeAhead4(m, 0.6f)) input.move = Vector3.zero;
        }

        /// <summary>The walk's step out of this rook's own wall while its feet are in or by one that runs its
        /// <paramref name="way"/> (a part across the wall to the side they are on; on the line itself the side with floor,
        /// the right first), else zero. (Across a wall it just goes through.)</summary>
        Vector3 FunBesideWall4(Vector3 way)
        {
            Vector3 feet = FeetPoint;
            foreach (var leg in jyLegs)
            {
                if (leg == null || leg.wall == null || !leg.wall.Standing) continue;
                Vector3 d = FlatDir(leg.dir), side = Vector3.Cross(Vector3.up, d), f = Flat(feet - leg.a);
                if (Mathf.Abs(Vector3.Dot(d, way)) < 0.7f) continue;
                float along = Vector3.Dot(f, d), c = Vector3.Dot(f, side);
                if (along < -0.6f || along > leg.len + 0.6f || Mathf.Abs(c) >= leg.thick * 0.5f + 0.55f) continue;
                float sign = Mathf.Abs(c) > 0.05f ? Mathf.Sign(c) : EdgeAhead4(side, 0.9f) ? -1f : 1f;
                return side * (sign * 0.8f);
            }
            return Vector3.zero;
        }

        /// <summary>How far the rook walked while building (for the log; the host's).</summary>
        void StepFunBuildWalk4(float dt)
        {
            bool building = PlanSkill == PawnRushSkillIds.WallBuild && planPhase == PlanPhase.Active;
            if (building)
            {
                Vector3 hp = bodies[0].position;
                if (!funBuildSeen4)
                {
                    funBuildSeen4 = true;
                    funBuildWalked4 = funBuildFor4 = 0f;
                }
                else funBuildWalked4 += Flat(hp - funBuildLast4).magnitude;
                funBuildLast4 = hp;
                funBuildFor4 += dt;
                return;
            }
            if (!funBuildSeen4) return;
            funBuildSeen4 = false;
            if (PawnRushFunTest.On) PawnRushQueenRookFun.TellWalked(this, funBuildWalked4, funBuildFor4);
        }

        /// <summary>The walls of this rook's 성벽 짓기 while they stand: whoever stands on a top is slid off it.</summary>
        void StepFunWalls4()
        {
            bool on = PawnRushQueenRookFun.WallNoStandOn;
            if (on && PlanSkill == PawnRushSkillIds.WallBuild)
                foreach (var leg in jyLegs)
                    if (leg.wall != null) funWalls4.Add(leg.wall);
            if (funWalls4.Count == 0) return;
            funWallsGone4.Clear();
            funSlidNow4.Clear();
            foreach (var w in funWalls4)
            {
                if (w == null || !w.Standing)
                {
                    funWallsGone4.Add(w);
                    continue;
                }
                if (on) SlideOffFunWall4(w);
            }
            foreach (var w in funWallsGone4) funWalls4.Remove(w);
            funSliding4.IntersectWith(funSlidNow4);
            if (funWalls4.Count == 0)
            {
                funWallSide4.Clear();
                funSliding4.Clear();
            }
        }

        void SlideOffFunWall4(PawnRushKitWall w)
        {
            var box = w.Collider as BoxCollider;
            if (box == null || !box.enabled) return;
            Transform t = box.transform;
            float halfX = box.size.x * 0.5f, halfZ = box.size.z * 0.5f, top = box.center.y + box.size.y * 0.5f;
            float speed = Mathf.Max(0.5f, PawnRushQueenRookFun.WallSlideSpeed);
            foreach (var p in All)
            {
                if (p == null || p == this || p.NetworkPuppet || p.bodies == null || p.bodies[0] == null || IsAllyOf(p)) continue;
                Vector3 l = t.InverseTransformPoint(p.FeetPoint);
                if (Mathf.Abs(l.z - box.center.z) > halfZ + 0.25f) continue;
                float x = l.x - box.center.x, ax = Mathf.Abs(x);
                if (l.y < top - 0.35f)
                {
                    // Below the top, at a face: the side it is on (where a climb starts).
                    if (ax < halfX + 1.2f && ax > halfX - 0.05f) funWallSide4[(w, p)] = x >= 0f ? 1f : -1f;
                    continue;
                }
                if (ax > halfX + 0.3f || l.y > top + 1.2f || p.Climbing || p.Floating) continue;
                // Off the side it did not climb from (a climb takes it over), else the nearer side.
                float sign = funWallSide4.TryGetValue((w, p), out float from) ? -from : x >= 0f ? 1f : -1f;
                Vector3 off = FlatDir(t.right * sign);
                p.SlideOffTop4(off, speed);
                funSlidNow4.Add(p);
                if (funSliding4.Add(p)) PawnRushQueenRookFun.TellSlid(this, p);
            }
        }

        /// <summary>Slid sideways off a wall's top at <paramref name="speed"/>: the body and, standing, the run's anchor too
        /// (origin/main's slide pushed only the body, and a standing piece's legs held it on the top). Sideways only, no
        /// throw: it drops off the edge of the top.</summary>
        void SlideOffTop4(Vector3 off, float speed)
        {
            if (NetworkPuppet || bodies == null) return;
            Vector3 own = Flat(bodies[0].linearVelocity) - carryVel;
            float a = Vector3.Dot(own, off);
            if (a < speed) AddVelocity(off * (speed - a));
            if (State != PawnState.Active) return;
            float b = Vector3.Dot(Flat(anchorVel - carryVel), off);
            if (b < speed) anchorVel += off * (speed - b);
        }

        // ---------------------------------------------------------------- 164 무엄하다!: 뿅, and the edge

        /// <summary>RagdollPawn.SetFour.cs UpdateInsolent, the shout reaching <paramref name="o"/> (<paramref name="off"/>: from
        /// the queen to it, flat): a little hop InsolentPush m away from her; with a drop on that way, no hop but a teeter
        /// where it stands (fairness rule 1). Nothing unless the knob is on.</summary>
        void FunInsolentPop4(PawnRushSkillParams s, RagdollPawn o, Vector3 off)
        {
            if (!PawnRushQueenRookFun.PopOn || o == null || o.NetworkPuppet || o.State != PawnState.Active || o.Floating) return;
            // 12-05 review (level): only one standing on a still floor pops. In the air (a jump over a gap), climbing, held,
            // on a rope or riding a moving floor it keeps origin's 쪼꼬미 alone - no hold, no hop, its speed untouched (a stop
            // in mid-air would drop it into the gap; a world-space hop off a moving floor may land past its rim).
            if (!o.Grounded || o.Climbing || o.BeingHeld || o.rope != null || o.groundSurface != null) return;
            Vector3 way = off.sqrMagnitude > 0.01f ? FlatDir(off) : FlatDir(facing);
            if (PawnRushQueenRookFun.InsolentPushTowardQueen) way = -way;
            float push = PawnRushQueenRookFun.InsolentPush;
            // The floor along the way, to the push and a margin: a drop on it stops the pop.
            bool edge = false;
            for (float d = 0.3f; d < push + 0.45f; d += 0.3f)
                if (o.EdgeAhead4(way, d)) { edge = true; break; }
            if (!edge && o.EdgeAhead4(way, push + 0.45f)) edge = true;
            if (edge)
            {
                o.HoldAtEdge4(way, s.teeterTime);
                o.Fx(SkillFxKind.S4Teeter, null, o.FeetPoint + way * 0.3f, way, 0, s.teeterTime);
                PawnRushQueenRookFun.TellPopped(this, o, 0f, true);
                return;
            }
            Vector3 from = o.FeetPoint;
            o.Launch(ArcTo4(from, from + way * push, 0.25f, out _));
            Fx(SkillFxKind.S4Shout, o, o.bodies[(int)BodyId.Head].position, way, FunShoutPop, push);
            PawnRushQueenRookFun.TellPopped(this, o, push, false);
        }

        /// <summary>Stopped at an edge it was about to be sent over (<paramref name="way"/>): its keys held
        /// <paramref name="seconds"/> and its speed that way gone (the body's and the run's), so it teeters there.</summary>
        void HoldAtEdge4(Vector3 way, float seconds)
        {
            if (NetworkPuppet || bodies == null || !Grounded) return;   // (12-05 review: never a stop in the air)
            way = FlatDir(way);
            HoldStill(Mathf.Max(0.05f, seconds));
            float a = Vector3.Dot(Flat(bodies[0].linearVelocity) - carryVel, way);
            if (a > 0f) AddVelocity(-way * a);
            if (State != PawnState.Active) return;
            float b = Vector3.Dot(Flat(anchorVel - carryVel), way);
            if (b > 0f) anchorVel -= way * b;
        }

        // ---------------------------------------------------------------- the queen's passive

        /// <summary>RagdollPawn.SetFourC.cs SetFourCKeys: with the passive turned off (and the switch on) the queen stands
        /// through 164's breath and 165's prep, to compare; on (the default), nothing - she runs, as origin/main lets her.</summary>
        void FunQueenKeys4()
        {
            if (planPhase != PlanPhase.Windup || !PawnRushQueenRookFun.QueenRooted) return;
            if (activeSkill != PawnRushSkillIds.Insolent && activeSkill != PawnRushSkillIds.Procession) return;
            input.move = Vector3.zero;
            input.jump = false;
            input.sprint = false;
            input.shove = false;
            input.shoveHeld = false;
        }

        /// <summary>RagdollPawn.SetFourC.cs ClearSetFourCStates: a reset leaves nothing rolling and no wall watched.</summary>
        void ClearFunQueenRook4()
        {
            funRolls4.Clear();
            funWalls4.Clear();
            funWallSide4.Clear();
            funSliding4.Clear();
            funBuildSeen4 = false;
        }
    }
}
