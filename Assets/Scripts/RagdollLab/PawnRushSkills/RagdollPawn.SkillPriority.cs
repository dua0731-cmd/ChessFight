using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1034: the Pawn Rush skill priority, from the plan the user took (Docs/Skills/PAWN_RUSH_SKILL_PRIORITY_v0.1.md; the
    /// user 12-08: "나머지는 제안과 권장대로 작업해주고" - every recommended choice, D1 to D10). Five tiers, the upper wins:
    ///
    ///   1 the guard     a respawn's 2 s, a queen's sacrifice, the water: no skill takes the piece (RagdollPawn.RespawnGuard.cs)
    ///   2 the wall      a straight skill does not reach through anything solid between the two chests (InSight4), the
    ///                   queen's blast and shout only not to a piece wholly behind it (InSightBody4, R1234); the
    ///                   knight's stomp, the holy water and the timber go over; the own team's walls let its skills through
    ///   3 the holds     frozen > lifted > flying > bound > a rope (one, the first) > the pig (RagdollPawn.Cc.cs, the holds)
    ///   4 the grades    frozen 4 > flat 3 > bound 2 > tiny, dizzy, tired (heavy, slippery) 1: the stronger takes, the
    ///                   weaker is turned away, the same one keeps the longer time; frozen holds the state under it and
    ///                   gives it back; a knockdown is no grade and keeps the state (RagdollPawn.Cc.cs, GiveCc)
    ///   5 the moment    two pieces that hit each other in one physics step both land (StruckThisStep4, below); two
    ///                   hindrances on one piece in one step: the higher grade, of one grade the longer (GiveCc)
    ///
    /// Host side, as every skill's judgement. Sword Fight's own rules are not touched: its pieces take no hindrance, and
    /// the shared code changes only where a hindrance is involved.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>A knight's 히힝! has to have got this close round the one it chose (m), or it is a miss.</summary>
        const float NeighReach4 = 1.5f;

        /// <summary>A hindrance that throws a piece farther (쪼꼬미 ×2, 헤롱헤롱 ×1.5) throws it no farther than this (m) -
        /// never shorter than the throw would be without the hindrance (D9).</summary>
        const float AmplifiedThrowMost4 = 12f;

        /// <summary>The last SkillHit this piece made put the one it hit on the floor (B3: a skill's own launch after its hit
        /// goes only with a real hit - not onto a guarded, frozen, covered or just-risen piece).</summary>
        bool skillHitFloored;

        /// <summary>The wall tier (§4-2, D1): nothing solid between this piece's chest and <paramref name="o"/>'s - a wall,
        /// a pillar, the ground. A rook wall of this piece's own team is no wall to it (SolidRay skips what this body
        /// passes through), nor is a body or a loose crate.</summary>
        bool InSight4(RagdollPawn o)
        {
            if (o == null || o.bodies == null) return false;
            Vector3 from = bodies[(int)BodyId.Chest].position, to = o.bodies[(int)BodyId.Chest].position - from;
            float d = to.magnitude;
            if (d < 0.05f) return true;
            return !SolidRay(from, to / d, Mathf.Max(0f, d - 0.2f), out _);
        }

        /// <summary>The same from a point (a rope's knot): nothing solid between it and <paramref name="o"/>'s chest.</summary>
        bool InSight4(Vector3 from, RagdollPawn o)
        {
            if (o == null || o.bodies == null) return false;
            Vector3 to = o.bodies[(int)BodyId.Chest].position - from;
            float d = to.magnitude;
            if (d < 0.05f) return true;
            return !SolidRay(from, to / d, Mathf.Max(0f, d - 0.2f), out _);
        }

        /// <summary>R1137: the same between two chests as a picture has them (RagdollPawn.SkillLag.cs).</summary>
        bool InSight4(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float d = way.magnitude;
            if (d < 0.05f) return true;
            return !SolidRay(from, way / d, Mathf.Max(0f, d - 0.2f), out _);
        }

        /// <summary>R1234: how far beside its chest a piece still shows (m), and how high over its hips one on the floor does: a
        /// kerb or a step lower than that hides nobody.</summary>
        const float SightSide4 = 0.2f, SightRise4 = 0.45f;

        /// <summary>R1234 (user 12-30, 팔방 밀치기: "구조물뒤에 있는게 아니라 판정 거리 안에 들어가 있는데 데미지가 안입혀져"): the wall
        /// tier for what goes out all round - the queen's blast, her shout. One line from chest to chest was cut by anything
        /// it grazed: a kerb, a rail, a step, a corner with half the piece out beside it. Behind a wall is now only a piece no
        /// part of which shows: from the queen's chest and head, none of its head, chest, hips, either side of its chest or
        /// (on the floor) a little over its hips. The skills that strike in a line keep InSight4.</summary>
        bool InSightBody4(RagdollPawn o)
        {
            if (o == null || o.bodies == null) return false;
            if (InSight4(o)) return true;
            Vector3 chest = o.bodies[(int)BodyId.Chest].position, hips = o.bodies[0].position;
            Vector3 mine = bodies[(int)BodyId.Chest].position;
            Vector3 side = Vector3.Cross(Vector3.up, Flat(chest - mine));
            side = side.sqrMagnitude > 1e-4f ? side.normalized * SightSide4 : Vector3.zero;
            for (int eye = 0; eye < 2; eye++)
            {
                Vector3 from = eye == 0 ? mine : bodies[(int)BodyId.Head].position;
                if (ShowsAt4(from, o.bodies[(int)BodyId.Head].position) || ShowsAt4(from, chest) || ShowsAt4(from, hips)) return true;
                // Beside and over the piece: only as far as nothing solid stands between it and there (a thin wall it leans on).
                if (side != Vector3.zero && (ShowsBeside4(from, chest, side) || ShowsBeside4(from, chest, -side))) return true;
                if (ShowsBeside4(from, hips, Vector3.up * SightRise4)) return true;
            }
            return false;
        }

        bool ShowsAt4(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float d = way.magnitude;
            return d < 0.05f || !SolidRay(from, way / d, d, out _);
        }

        bool ShowsBeside4(Vector3 from, Vector3 body, Vector3 off) =>
            !SolidRay(body, off.normalized, off.magnitude, out _) && ShowsAt4(from, body + off);

        /// <summary>How far before a rook wall's face a holy water's puddle or a knight's mark keeps (m).</summary>
        const float WallKeepOff4 = 0.35f;

        /// <summary>§4-7 ("편자 표시 · 웅덩이도 벽 위에 안 생긴다"): <paramref name="floor"/> is on a rook wall's top, in it
        /// (its own team's, which a ray goes through) or right at its face.</summary>
        static bool OnWall4(Vector3 floor)
        {
            foreach (var w in PawnRushKitWall.All)
                if (w != null && w.Covers(floor, WallKeepOff4)) return true;
            return false;
        }

        // ---------------------------------------------------------------- the holds (§4-3): who moves a piece

        /// <summary>Tier 1: frozen (핀!) - nothing moves it, no rope takes it, nothing is lifted.</summary>
        bool Frozen4 => ccLeft > 0f && cc == Cc4.Frozen;

        /// <summary>Tier 2: the strongman holding this piece over its head, or null.</summary>
        RagdollPawn LiftedBy4
        {
            get
            {
                foreach (var o in All)
                    if (o != null && o != this && o.jyHeld == this && o.JyStrongNow) return o;
                return KgCarrier;   // (on a knight's back: RagdollPawn.KnightRide.cs)
            }
        }

        /// <summary>Tier 3: in the air from a hit - thrown, kicked, blown up - until it comes down: no rope or pig pulls it
        /// meanwhile, and a pawn's rope lets go of it.</summary>
        bool HitFlying4 => launched || (State == PawnState.Ragdoll && !Floating && bodies[0].linearVelocity.sqrMagnitude > 9f);

        /// <summary>Tier 4: bound - legs tied, feet stuck, on a pin's band, an old rope's tie: no rope or pig drags it (a rope
        /// still catches it).</summary>
        public bool Bound4 => bindLeft > 0f || (ccLeft > 0f && (cc == Cc4.BoundHop || cc == Cc4.BoundRoot || cc == Cc4.Pinned));

        /// <summary>Tier 5: the pawn pulling this piece in on its en passant rope now, or null.</summary>
        RagdollPawn PassantRopeBy4
        {
            get
            {
                foreach (var o in All)
                    if (o != null && o != this && o.planTarget == this && o.PlanSkill == PawnRushSkillIds.RopePassant
                        && o.planPhase == PlanPhase.Active && o.planNote == JyRopePullNote) return o;
                return null;
            }
        }

        /// <summary>Tier 5: on a rope now - a bishop's cross rope round it or a pawn's rope pulling it. One rope a piece: the
        /// first keeps it, a second misses.</summary>
        bool Roped4 => lassoBy != null || PassantRopeBy4 != null || cordBy != null || SkillRope.TiedOn(this) != null;   // (R1250: a leash, two on one rope)

        /// <summary>A rope may catch this piece now: not frozen, not over a strongman's head, not on a rope already.</summary>
        bool RopeCatchable4 => !Frozen4 && LiftedBy4 == null && !Roped4;

        /// <summary>Tier 6, the pig: it draws in only a piece on its own feet - not one held by anything above it.</summary>
        bool PigDrawable4 => !Frozen4 && LiftedBy4 == null && !HitFlying4 && !Bound4 && !Roped4;

        /// <summary>Tier 2 over 4 and 5: lifted by a strongman - a bishop's rope round it lets go, an old rope's tie and a
        /// bind (묶임) come off ("들림(묶임 풀림)"); a pawn's rope lets go by itself (JyRopePullStep). Its other hindrances stay
        /// on ("상태는 걸린다").</summary>
        void LiftedFree4()
        {
            var by = lassoBy;
            if (by != null && by.lassoOn == this && by.lassoPhase == LassoPhase.Hold && by.PawnRushSkills != null)
                by.LetGoLasso(by.PawnRushSkills, false, "힘세지기에 들림");
            lassoBy = null;
            by = cordBy;
            if (by != null && by.cordOn == this && by.CordOut && by.PawnRushSkills != null) by.LetGoCord(by.PawnRushSkills, "힘세지기에 들림");
            cordBy = null;
            SkillRope.LetGoOf(this);   // R1250: a tied one too
            bindLeft = 0f;
            if (ccLeft > 0f && (cc == Cc4.BoundHop || cc == Cc4.BoundRoot || cc == Cc4.Pinned)) EndCc();
        }

        // ---------------------------------------------------------------- the user's side (§4-6): what a hindered piece starts and keeps

        /// <summary>§4-6 (D7): flat or frozen, no skill starts (the five jumps that undo 납작이 come first). Down, lifted, in
        /// the water or staggering it never could (CanStartSkill).</summary>
        bool CcBlocksStart4 => ccLeft > 0f && (cc == Cc4.Flat || cc == Cc4.Frozen);

        /// <summary>§4-6: flat or bound, a skill held standing ends - the wall's steering, the pig's 2 s, a strongman's hold, a
        /// cross rope's hold, a pawn's rope in the hand; a body already on its way (a dash, a dive, a run-in) goes on to its
        /// end. (From the step after it was struck: §4-5, a throw of the same moment still goes.)</summary>
        bool HoldBreaks4 => !StruckThisStep4 && ((ccLeft > 0f && cc == Cc4.Flat) || Bound4);

        /// <summary>§4-6: the skills that carry the body - bound, they do not start (the ones in place do): the two steps,
        /// the diagonal hit, the jump and stomp, 히힝!, the back kick (its hop), the knight's leap of R1253.</summary>
        static bool MovesBody4(int id) =>
            id == PawnRushSkillIds.StepsDiag || id == PawnRushSkillIds.DiagHit || id == PawnRushSkillIds.JumpStomp
            || id == PawnRushSkillIds.Neigh || id == PawnRushSkillIds.BackKick4 || id == PawnRushSkillIds.KnightLeap || id == PawnRushSkillIds.KnightHops
            || id == PawnRushSkillIds.KnightRide || id == PawnRushSkillIds.QueenBlade;

        /// <summary>§4-6, bound: a key for a skill that carries the body is turned away (no cooldown).</summary>
        void BoundRefuse4(int id)
        {
            SkillDetail = Loc.F("{0}: 묶여 있어 쓸 수 없습니다", Loc.T(PawnRushSkillBook.Name(id)));
            Fx(SkillFxKind.SkillFail, null, FeetPoint, AimFlat(), (int)piece);
        }

        /// <summary>§4-6: a key pressed while frozen is dropped, not kept to go off the moment the piece thaws (FrozenStep,
        /// every frozen step): the skill keys, a jump, a dive, the support key, and a press the hand feel kept from before.
        /// A skill under way when it froze goes on after the thaw.</summary>
        void DropFrozenKeys4()
        {
            skillPressed = skillConfirm = skillCancel = false;
            for (int k = 0; k < slotKeys.Length; k++) slotKeys[k] = false;
            for (int k = 0; k < feelKept.Length; k++) feelKept[k] = 0f;
            input.ability = input.ability2 = input.ability3 = false;
            input.jump = input.shove = false;
            supTap = false;
        }

        // ---------------------------------------------------------------- the same moment (§4-5, D10)

        /// <summary>The physics step a skill last struck this piece in (knocked it down, put a hindrance on it), and the one
        /// its hindrance was given in.</summary>
        int struckStep4 = -1, ccStep4 = -1;

        /// <summary>§4-5 (D10, "같은 순간에 서로 맞힌 것은 둘 다 맞는다"): struck by a skill in this very physics step. The
        /// pieces make a step one after another, so the one struck first would lose its own hit of the same moment; instead
        /// it still makes this step - its skill under way is not cut (RunSlots, UpdateSkills), a freeze does not hold yet
        /// (FrozenStep) - and what it was to hit now lands too. From the next step it is as struck. (Whichever of the two
        /// steps first, each makes exactly this one step: the order does not show.) Never so in Sword Fight: its skills
        /// strike through neither SkillHit nor GiveCc.</summary>
        bool StruckThisStep4 => struckStep4 == StepCount;

        // The speed the blow gave it, kept over the one step its skill still makes (a dash's drive or halt would take it).
        Vector3[] struckVel4;

        /// <summary>§4-5: before the struck piece's skill makes its last step - the bodies' speeds, as the blow left them.</summary>
        void KeepStruckSpeed4()
        {
            if (struckVel4 == null || struckVel4.Length != bodies.Length) struckVel4 = new Vector3[bodies.Length];
            for (int i = 0; i < bodies.Length; i++)
                if (bodies[i] != null) struckVel4[i] = bodies[i].linearVelocity;
        }

        /// <summary>§4-5: after it - the blow's speeds back, whatever the skill's step did with them.</summary>
        void GiveBackStruckSpeed4()
        {
            if (struckVel4 == null) return;
            for (int i = 0; i < bodies.Length && i < struckVel4.Length; i++)
                if (bodies[i] != null && !bodies[i].isKinematic) bodies[i].linearVelocity = struckVel4[i];   // R1052: a kinematic body takes no speed
        }

        // ---------------------------------------------------------------- throws (D9)

        /// <summary>How far a throw of speed <paramref name="v"/> goes over flat ground (m); 0 for one that does not go up.</summary>
        static float ThrowReach4(Vector3 v)
        {
            float g = Mathf.Max(0.01f, -Physics.gravity.y);
            return v.y > 0.3f ? new Vector2(v.x, v.z).magnitude * 2f * v.y / g : 0f;
        }

        /// <summary>D9: a throw <paramref name="scaled"/> by this piece's hindrance (its CcPushScale over 1) cut back to 12 m
        /// - or to what <paramref name="plain"/> (the throw without it) would go, if that is farther.</summary>
        Vector3 CapAmplified4(Vector3 scaled, Vector3 plain)
        {
            if (CcPushScale <= 1f) return scaled;
            float far = ThrowReach4(scaled);
            float most = Mathf.Max(AmplifiedThrowMost4, ThrowReach4(plain));
            return far > most ? scaled * Mathf.Sqrt(most / far) : scaled;
        }

        /// <summary>D9 for the skills that set a hit piece's speed outright (a launch: the diagonal headbutt, the
        /// strongman's throw, the carpet): its hindrance takes it as far as a push would (×2 쪼꼬미, ×1.5 헤롱헤롱, ×0.5
        /// 무거움) along the floor, the arc's height as it was, no farther than 12 m.</summary>
        public Vector3 CcThrow4(Vector3 v)
        {
            float k = CcPushScale;
            if (Mathf.Approximately(k, 1f)) return v;
            Vector3 scaled = new Vector3(v.x * k, v.y, v.z * k);
            return CapAmplified4(scaled, v);
        }
    }
}
