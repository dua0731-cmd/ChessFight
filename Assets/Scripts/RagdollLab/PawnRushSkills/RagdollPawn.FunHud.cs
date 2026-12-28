using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Pawn Rush's first fun test, builder 4's parts on the piece (knobs and notes: PawnRushFunHud.cs). Nothing here runs
    /// unless the fun test plays in a Pawn Rush round with the skill system and the part's own knob is on.
    ///
    ///   the old step       FunHudKeys (from PreSkills, before the keys are rooted, every host step): after the old 첫 두 걸음
    ///                      (1), or between its two steps, a jump or a dive takes off no faster across than a sprint, and off
    ///                      the floor the speed comes down too (the step's 7.5 m/s carried into a jump reached 4.2 m;
    ///                      pawnstep.md section 6). FunStepMayGo (UpdatePawnSkill's link): the second press waits for the
    ///                      floor, so it never adds a dash to a jump.
    ///   배미끄럼 (bishop)  FunBellySlide: a dive that lands glides BellyMeters further at its own speed (2 .. 2.8 m/s), an enemy
    ///                      at its front wobbles with "혹!", and in the glide (and after it) it stops BellyEdgeGap short of an edge.
    ///   단단한 몸 (rook)   FunSolidBump (from RagdollPawn.cs Bump, after the plain bounce): a running rook's enemy bounces off
    ///                      SolidEnemyBounce times as far, wobbles, and everyone hears the flop thud and sees "쿵!"; the rook
    ///                      keeps SolidRookShare of its own bounce. No speed for the rook.
    ///   the arrow          FunAimedAt (each PC, from the synced plan state): whether a 핀! or 행차 prep is aimed at a player.
    ///
    /// Moments reused, no new SkillFxKind: S4Say SayBump (Words4's "혹!"), S4Say PawnRushFunHud.SayThud (200, past Words4's
    /// end: S4SayFx draws nothing for it, PawnRushFunHudView draws "쿵!"), CourseLand count 1 (the flop thud; a sound only).
    /// </summary>
    public partial class RagdollPawn
    {
        // ---------------------------------------------------------------- the hook

        // The old step: how long its speed is still watched (s), how long the pawn has been off the floor in it, and whether
        // this link's second press has been noted as held in the air.
        float funStepWatch, funStepAir;
        bool funStepHeldNoted;
        // The run speed this step began with (the rook's 단단한 몸 reads it in the collisions after the step).
        float funRunSpeed;
        // The last "쿵" this piece took (Time.time).
        float funSolidAt = -9f;

        /// <summary>PreSkills (RagdollPawn.PawnRushSkills.cs), before the keys are rooted: host side, every step.</summary>
        void FunHudKeys()
        {
            float dt = Time.fixedDeltaTime;
            funRunSpeed = State == PawnState.Active ? Flat(anchorVel - carryVel).magnitude : 0f;
            if (skillStage != SkillStage.Link) funStepHeldNoted = false;
            FunStepCut(dt);
            FunBellySlide(dt);
        }

        // ---------------------------------------------------------------- 1. the old step: the jump cut, the second press

        /// <summary>The old two steps (1) under way: a step or the link between them.</summary>
        bool FunOldStepNow => skillStage != SkillStage.None && !pawnSteer && oldHome == (int)PieceKind.Pawn;

        float FunJumpCap() =>
            PawnRushFunHud.JumpCutSpeed > 0f ? PawnRushFunHud.JumpCutSpeed : Mathf.Max(TopSpeed, SprintTop(P) * pieceStats.Move);

        void FunStepCut(float dt)
        {
            if (!PawnRushFunHud.JumpCutOn)
            {
                funStepWatch = 0f;
                return;
            }
            bool stepping = FunOldStepNow;
            if (stepping) funStepWatch = Mathf.Max(0.1f, PawnRushFunHud.JumpCutWatch);
            else if (funStepWatch > 0f) funStepWatch -= dt;
            if (funStepWatch <= 0f) return;
            // The dash itself roots the jump (PreSkills); another skill, a pad, a hand, a wall or the water has the body.
            if (!StepFeelFree)
            {
                funStepAir = 0f;
                if (!stepping && !dashing) funStepWatch = 0f;
                return;
            }
            float cap = FunJumpCap();
            float speed = Mathf.Max((Flat(bodies[0].linearVelocity) - carryVel).magnitude, Flat(anchorVel - carryVel).magnitude);
            if (speed <= cap + 0.05f)
            {
                if (!stepping) funStepWatch = 0f;   // back to a run's speed: nothing left to watch
                funStepAir = 0f;
                return;
            }
            funStepAir = Grounded ? 0f : funStepAir + dt;
            string why = input.jump || jumpBuffered > 0f ? "jump" : input.shove ? "dive" : funStepAir > PawnRushFunHud.JumpCutAirGrace ? "air" : null;
            if (why == null) return;
            StepFeelTrim(cap);   // the body's and the anchor's speed over the ground (RagdollPawn.PawnStepFeel.cs)
            Log($"폰: 걸음 뒤 {(why == "jump" ? "점프" : why == "dive" ? "다이빙" : "공중")} → 가로 {speed:0.0} → {cap:0.0} m/s");
            PawnRushFunHud.RaiseStepCut(this, speed, cap, why);
        }

        /// <summary>UpdatePawnSkill's link (not the steered pool step): the second step may go now. False only while the test
        /// plays and the pawn is off the floor; the press stays kept until it lands or the link runs out.</summary>
        bool FunStepMayGo()
        {
            if (!PawnRushFunHud.StepGroundOn || Grounded) return true;
            SkillDetail = Loc.T("땅에 닿으면 두 번째 걸음이 나갑니다");
            if (!funStepHeldNoted)
            {
                funStepHeldNoted = true;
                Log("폰: 두 번째 걸음 — 공중이라 땅에 닿을 때까지 기다림");
                PawnRushFunHud.RaiseStepHeldInAir(this);
            }
            return false;
        }

        // ---------------------------------------------------------------- 6. the bishop's 배미끄럼

        // 0 no dive; 1 in the air; 2 landed, faster than the glide; 3 gliding; 4 after the glide (the edge still watched).
        int funBelly;
        Vector3 funBellyWay, funBellyFrom;
        float funBellySpeed, funBellyTime, funBellyGone;
        bool funBellyEdge, funBellyGlided;
        readonly List<RagdollPawn> funBellyHit = new List<RagdollPawn>();

        void FunBellySlide(float dt)
        {
            bool diving = State == PawnState.Ragdoll && Diving && piece == PieceKind.Bishop && PawnRushFunHud.BellyOn;
            if (!diving)
            {
                if (funBelly >= 2) FunBellyOver();
                funBelly = 0;
                return;
            }
            if (funBelly == 0)
            {
                funBelly = 1;
                funBellyHit.Clear();
                funBellyEdge = false;
                funBellyGlided = false;
                funBellyGone = 0f;
                funBellyWay = FlatDir(diveDirection);
            }
            Vector3 travel = Flat(bodies[0].linearVelocity - surfaceVel);
            float along = Vector3.Dot(travel, funBellyWay);
            if (funBelly == 1)
            {
                // Down: no longer up in the air, the hips low over a floor (UpdateState's own "lying", or the Pawn Rush flat dive).
                if (stateTimer < 0.08f || PawnRushDiveAloft() || !groundFound) return;
                bool low = bodies[0].position.y - groundY < standHeight + 0.1f || PawnRushDiveDown;
                if (!low) return;
                float top = Mathf.Min(PawnRushFunHud.BellySpeedMax, P.diveTackleImpact - 0.2f);
                funBellySpeed = Mathf.Clamp(along, Mathf.Min(PawnRushFunHud.BellySpeedMin, top), top);
                funBelly = along > funBellySpeed + 0.05f ? 2 : 3;
                funBellyFrom = bodies[0].position;
                funBellyTime = 0f;
                // (A dive that met a wall or a body and has hardly any speed left along its way glides nowhere.)
                if (PawnRushFunHud.BellyMeters <= 0.01f || along < 0.5f) funBelly = 4;
                funBellyGlided = funBelly == 3;
            }
            // In the glide and after it: never over an edge (the front of the body, BellyEdgeGap and this step's way ahead).
            // (Check 12-05: not in the dive's own slide before the glide (state 2) nor after a landing that glided nowhere -
            // that is origin/main's dive, which may still go off a ledge or over a small gap as it always could.)
            bool edgeWatched = funBelly == 3 || (funBelly == 4 && funBellyGlided);
            if (edgeWatched && along > 0.05f && FunBellyEdgeAhead(PawnRushFunHud.BellyEdgeGap + along * dt * 2f))
            {
                AddVelocity(-funBellyWay * along);
                if (!funBellyEdge) Log($"비숍 배미끄럼: 가장자리 {PawnRushFunHud.BellyEdgeGap:0.0} m 앞에서 멈춤");
                funBellyEdge = true;
                if (funBelly == 3) funBelly = 4;
                return;
            }
            if (funBelly == 2)
            {
                // Faster than the glide: the dive slows by itself first; the glide starts at its speed.
                if (along > funBellySpeed + 0.05f) return;
                funBelly = 3;
                funBellyGlided = true;
                funBellyFrom = bodies[0].position;
            }
            // (Faster than the glide it is the dive as ever: a body met at 3 m/s or more is its tackle, RagdollPawn.cs.)
            if (funBelly == 3 || (funBelly == 4 && along > 0.6f)) FunBellyBumps(Mathf.Max(0f, along));
            if (funBelly != 3) return;
            funBellyTime += dt;
            funBellyGone = Mathf.Max(0f, Vector3.Dot(Flat(bodies[0].position - funBellyFrom), funBellyWay));
            // Over: its metres glided, its time, off a step into the air, or held up (a wall, a heap of pieces: under a third
            // of the way it should have gone).
            bool held = funBellyTime > 0.25f && funBellyGone < funBellySpeed * funBellyTime * 0.33f;
            if (funBellyGone >= PawnRushFunHud.BellyMeters || funBellyTime >= PawnRushFunHud.BellyMaxSeconds || PawnRushDiveAloft() || held)
            {
                funBelly = 4;
                return;
            }
            // The glide: the floor's grip taken off along the dive's way, at the speed it had (never more).
            if (along < funBellySpeed) AddVelocity(funBellyWay * (funBellySpeed - along));
        }

        void FunBellyOver()
        {
            Log($"비숍 배미끄럼: {funBellyGone:0.0} m 더{(funBellyEdge ? " · 가장자리에서 멈춤" : "")}{(funBellyHit.Count > 0 ? $" · 휘청 {funBellyHit.Count}" : "")}");
            PawnRushFunHud.RaiseBellySlid(this, funBellyGone, funBellyEdge, funBellyHit.Count);
        }

        /// <summary>The foremost part of the body along the slide, <paramref name="ahead"/> further on: no floor within the
        /// skills' teeter drop under it (EdgeAhead4's measure, from the body's front instead of the feet).</summary>
        bool FunBellyEdgeAhead(float ahead)
        {
            Vector3 front = bodies[0].position;
            float most = 0f;
            for (int i = 0; i < Count; i++)
            {
                float a = Vector3.Dot(Flat(bodies[i].position - bodies[0].position), funBellyWay);
                if (a <= most) continue;
                most = a;
                front = bodies[i].position;
            }
            var s = PawnRushSkills;
            float drop = s != null ? s.teeterDrop : 1f;
            Vector3 p = new Vector3(front.x, FeetPoint.y, front.z) + funBellyWay * Mathf.Max(0f, ahead) + Vector3.up * 0.6f;
            return !SolidRay(p, Vector3.down, 0.6f + drop, out _);
        }

        /// <summary>An enemy standing at the sliding bishop's front: it wobbles once a dive, "혹!" over it, the flop thud; the
        /// glide ends there (a body met).</summary>
        void FunBellyBumps(float speed)
        {
            Vector3 head = bodies[(int)BodyId.Head].position;
            foreach (var o in All)
            {
                if (o == null || o == this || !IsEnemyOf(o) || o.State != PawnState.Active || funBellyHit.Contains(o)) continue;
                Vector3 d = o.bodies[0].position - head;
                Vector3 flat = Flat(d);
                if (flat.magnitude > PawnRushFunHud.BellyReach || d.y < -0.6f || d.y > 1.6f) continue;
                if (Vector3.Dot(flat, funBellyWay) < -0.25f) continue;   // behind the head
                funBellyHit.Add(o);
                if (o.SkillUntargetable || !o.Stagger(PawnRushFunHud.BellyStagger)) continue;
                Say4(o, SayBump);
                Fx(SkillFxKind.CourseLand, null, Vector3.Lerp(head, o.bodies[0].position, 0.5f), funBellyWay, 1, Mathf.Max(1.5f, speed));
                Log($"비숍 배미끄럼: {o.DisplayName} 휘청 {PawnRushFunHud.BellyStagger:0.0#}초");
                PawnRushFunHud.RaiseBellyBumped(this, o, speed);
                if (funBelly == 3) funBelly = 4;
            }
        }

        // ---------------------------------------------------------------- 7. the rook's 단단한 몸

        /// <summary>A rook running now (its run's speed at the start of this step).</summary>
        bool FunSolidRunning => piece == PieceKind.Rook && State == PawnState.Active && funRunSpeed >= PawnRushFunHud.SolidRunSpeed;

        /// <summary>RagdollPawn.cs Bump, right after the plain bounce (each of the two pieces bumps itself): the running rook
        /// keeps SolidRookShare of its bounce; its enemy gets SolidEnemyBounce times its own, wobbles, "쿵!".</summary>
        void FunSolidBump(RagdollParams p, RagdollPawn other, Vector3 away, float closing)
        {
            if (other == null || !PawnRushFunHud.SolidOn || !IsEnemyOf(other)) return;
            float bounce = Mathf.Min(p.bumpBounceMax, closing * p.bumpBounce) * BumpShare(other);
            if (FunSolidRunning)
            {
                // The rook: pushed less (a share of the bounce just given taken back), never faster.
                float keep = Mathf.Clamp01(PawnRushFunHud.SolidRookShare);
                if (keep < 1f) AddVelocity(away * (bounce * (keep - 1f)));
                return;
            }
            if (!other.FunSolidRunning) return;
            float more = Mathf.Max(1f, PawnRushFunHud.SolidEnemyBounce);
            if (more > 1f) AddVelocity(away * (bounce * (more - 1f)));
            if (Time.time - funSolidAt < PawnRushFunHud.SolidRepeat) return;
            funSolidAt = Time.time;
            Stagger(PawnRushFunHud.SolidStagger);
            Vector3 at = Vector3.Lerp(Chest, other.Chest, 0.5f);
            other.Fx(SkillFxKind.CourseLand, null, at, -away, 1, Mathf.Max(2.5f, closing));
            other.Fx(SkillFxKind.S4Say, this, bodies[(int)BodyId.Head].position + Vector3.up * 0.55f, Vector3.up, PawnRushFunHud.SayThud);
            other.Log($"룩 단단한 몸: {DisplayName} 쿵 (부딪힌 속도 {closing:0.0}, 튕김 {bounce * more:0.0} m/s)");
            PawnRushFunHud.RaiseSolidBumped(other, this, closing, bounce * more);
        }

        // ---------------------------------------------------------------- 2. the arrow: is a prep aimed at this player

        /// <summary>Each PC, from the plan state the host sends (activeSkill, planPhase, planDir): the skill (175 핀!, 165 행차)
        /// whose prep this piece is aiming at <paramref name="viewer"/> now, 0 if none. The way as the prep shows it: 핀! along
        /// the flat aim from the chest (to the first wall, its width and IncomingMargin), 행차 along the carpet's way from the
        /// queen (its length and width). <paramref name="metres"/>: how far the viewer is along it.</summary>
        public int FunAimedAt(RagdollPawn viewer, PawnRushSkillParams s, out float metres)
        {
            metres = 0f;
            if (viewer == null || viewer == this || s == null || planPhase != PlanPhase.Windup || !IsEnemyOf(viewer)) return 0;
            int id = activeSkill;
            if (id != PawnRushSkillIds.PinBeam && id != PawnRushSkillIds.Procession) return 0;
            Vector3 dir = FlatDir(planDir);
            float margin = Mathf.Max(0f, PawnRushFunHud.IncomingMargin);
            if (id == PawnRushSkillIds.PinBeam)
            {
                Vector3 from = Chest + Vector3.up * 0.25f + dir * 0.35f;
                if (JyBeamWalled(Chest, from, out _) && !JyBeamSees(Chest, viewer.Chest)) return 0;   // R1138 (S24): as the shot (JyBeamOn)
                float len = JyBeamLength(from, dir, s.jyBeamRange);
                Vector3 rel = viewer.Chest - from;
                float along = Vector3.Dot(Flat(rel), dir);
                if (along < -0.3f || along > len + 0.5f) return 0;
                if ((Flat(rel) - dir * along).magnitude > s.jyBeamWide * 0.5f + 0.45f + margin) return 0;
                if (Mathf.Abs(rel.y) > 1.2f + Mathf.Max(0f, along) * 0.18f) return 0;   // (the beam is aimed up to 10 degrees)
                metres = Mathf.Max(0f, along);
                return id;
            }
            Vector3 start = bodies[0].position;
            Vector3 d = viewer.bodies[0].position - start;
            float on = Vector3.Dot(Flat(d), dir);
            if (on < -0.5f || on > s.carpetLength + 0.5f) return 0;
            if ((Flat(d) - dir * on).magnitude > s.carpetWide * 0.5f + 0.45f + margin) return 0;
            // (R1208: over the carpet's height there, up or down a stair with it, by as much as hers over her own floor.)
            var path = CarpetPath4.Middle(FeetPoint, dir, Mathf.Max(0.5f, on));
            if (Mathf.Abs(viewer.bodies[0].position.y - path.Height(on) - (start.y - FeetPoint.y)) > 1.6f) return 0;
            metres = Mathf.Max(0f, on);
            return id;
        }

        /// <summary>Whether <paramref name="other"/> is on the other side (for the screens).</summary>
        public bool FunEnemyOf(RagdollPawn other) => other != null && other != this && IsEnemyOf(other);
    }
}
