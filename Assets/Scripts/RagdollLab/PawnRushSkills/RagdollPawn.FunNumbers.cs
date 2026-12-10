using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Pawn Rush's first fun test (12-05, 종합안 4절 ①, the draft's work list B): what three skills do to a body, while the
    /// switch and the part's knob are on (PawnRushFunNumbers; off, the callers do what origin/main does) - host side, as
    /// every skill; every PC draws it from the moments.
    ///
    ///   175 핀!         a rubber pin (Cc4.Pinned 2.5 s) where the one caught stood: it runs free inside 2 m; past that the
    ///                   band snaps it back to the pin ("띠용") and it falls 0.8 s (콰당!), the pin gone. Never off an edge
    ///                   (the draft's fairness rule 1): a drop anywhere on the way back and it only teeters 0.4 s where it
    ///                   is, the pin popping out. At the pin's end it pops ("뽁") with no spring back. One catch costs 4 s at
    ///                   most (rule 2): late in the pin the fall is cut short.
    ///   147 성수병      an enemy stepping into the puddle slides 1 m on a diagonal (out the side it came in on), sits down
    ///                   0.8 s (엉덩방아) and gets up 미끌미끌 1.5 s; the thrower's team does not slip (UltFoe). The puddle
    ///                   is seen on the floor, so it may drop someone off an edge (allowed).
    ///   181 대각선 공격  the one headbutted goes up 1.5 m and 2 m out to its side, none ahead (its own run is stopped), spinning
    ///                   like a top.
    ///   the rook        climbs at 1.0 (0.7) in a Pawn Rush round (CourseSkills.SkillTree; not the tutorial, the yard or
    ///                   another mode).
    /// </summary>
    public partial class RagdollPawn
    {
        // The rubber pin on this piece: the spot it was given at (ccAt then: a later pin elsewhere is not this one) and its
        // bishop.
        bool funPin;
        Vector3 funPinAt;
        RagdollPawn funPinBy;
        // 대각선 공격: the way it faced as its lunge began.
        Vector3 funDiagFace;

        /// <summary>This piece's pin now is a rubber one (and its knob still on).</summary>
        bool FunPinNow => funPin && PawnRushFunNumbers.PinOn && cc == Cc4.Pinned && ccLeft > 0f && (funPinAt - ccAt).sqrMagnitude < 1e-6f;

        // ---------------------------------------------------------------- 175 핀!

        /// <summary>핀!'s beam caught <paramref name="o"/> (RagdollPawn.SetFourJYB.cs): with the rubber pin on, it is pinned
        /// where it stands and the pin is drawn on every screen - true; false: the caller freezes it as before.</summary>
        bool FunPinCatch(RagdollPawn o, Vector3 dir)
        {
            if (o == null || !PawnRushFunNumbers.PinOn) return false;
            Vector3 spot = o.bodies[0].position;
            o.GiveCc(Cc4.Pinned, PawnRushFunNumbers.PinSeconds, this, spot, PawnRushSkillIds.PinBeam);
            if (o.cc == Cc4.Pinned && o.ccLeft > 0f && (o.ccAt - spot).sqrMagnitude < 1e-6f)
            {
                o.funPin = true;
                o.funPinAt = spot;
                o.funPinBy = this;
                o.LastSkillHit = $"핀!: 고무줄 {o.ccTotal:0.#}초";
                Fx(SkillFxKind.JyBeam, o, spot, FlatDir(dir), PawnRushFunNumbers.PinStuck, o.ccTotal);
                FunNote($"핀! 고무줄: {DisplayName} → {o.DisplayName} {o.ccTotal:0.#}초, 반경 {PawnRushFunNumbers.PinLeash:0.#} m");
            }
            else FunNote($"핀! 고무줄: {DisplayName} → {o.DisplayName} 안 걸림 (지금 {o.CurrentCc}, 같은 사람 막기나 면역)");
            return true;
        }

        /// <summary>Every step while pinned and standing (HoldCcLeash): a rubber pin's band - true; false: the band as before.</summary>
        bool FunPinLeash()
        {
            if (!FunPinNow) return false;
            float r = Mathf.Max(0.3f, PawnRushFunNumbers.PinLeash);
            Vector3 off = Flat(bodies[0].position - ccAt);
            float d = off.magnitude;
            if (d <= r) return true;   // free inside the band
            // In the air (a jump, maybe over a gap): decided on landing - a stop now would drop it into the gap (rule 1).
            if (!Grounded) return true;
            Vector3 home = ccAt, back = -off / d;
            var by = funPinBy != null ? funPinBy : this;
            float spent = Mathf.Max(0f, ccTotal - ccLeft);
            funPin = false;
            funPinBy = null;
            // 12-05 review (level): a landing far out (a launch pad's throw, a jump and dive away) is not pulled back over any
            // distance - past PinSnapMaxExtra beyond the band, or when the metres back at a sprint would make this catch cost
            // more than PinMaxLoss (rule 2), the pin pops where it is, as at its end.
            float rerun = d / PawnRushQueenRookFun.SprintRef;
            if (d > r + Mathf.Max(0f, PawnRushFunNumbers.PinSnapMaxExtra)
                || spent + rerun + PawnRushFunNumbers.PinSnapOverhead + 0.3f > PawnRushFunNumbers.PinMaxLoss)
            {
                EndCc();
                by.Fx(SkillFxKind.JyBeam, this, home, -back, PawnRushFunNumbers.PinPop, 0f);
                FunNote($"핀! 고무줄: {DisplayName} (by {by.DisplayName}) {d:0.#} m - 너무 멀거나 늦어서 띠용 없이 뽁, 묶인 {spent:0.#}초");
                return true;
            }
            if (FunDropOnWay(back, d, home))
            {
                // The way back runs over a drop (the pin went in over a gap, or the floor ends between): no snap - it stops
                // where it is, teetering, and the pin pops out.
                Teeter4(-back);
                teeter4 = false;   // (that flag is a moving skill's own wait; this piece runs none - only the stop and the look)
                HoldStill(PawnRushSkills != null ? PawnRushSkills.teeterTime : 0.4f);
                EndCc();
                by.Fx(SkillFxKind.JyBeam, this, home, -back, PawnRushFunNumbers.PinPop, 0f);
                FunNote($"핀! 고무줄: {DisplayName} (by {by.DisplayName}) {d:0.#} m - 돌아가는 길이 낭떠러지라 휘청만, 묶인 {spent:0.#}초");
                return true;
            }
            // "띠용": back to the pin over a low arc, and down (콰당!; cut short late in the pin, 4 s a catch at most).
            Vector3 to = SolidRay(home + Vector3.up * 0.5f, Vector3.down, 3f, out var floor) ? floor.point : new Vector3(home.x, FeetPoint.y, home.z);
            float down = Mathf.Clamp(PawnRushFunNumbers.PinMaxLoss - spent - rerun - PawnRushFunNumbers.PinSnapOverhead, 0.3f, Mathf.Max(0.3f, PawnRushFunNumbers.PinSnapFlop));
            by.Fx(SkillFxKind.JyBeam, this, Chest, back, PawnRushFunNumbers.PinSnap, down);
            Launch(ArcTo4(FeetPoint, to, PawnRushFunNumbers.PinSnapHigh, out _));
            EndCc();   // (R1034: the pin ends here - 콰당! no longer ends a hindrance by itself, skill priority §4-4)
            GiveCc(Cc4.Flop, down, by, null, PawnRushSkillIds.PinBeam);   // (콰당! is never kept out by the repeat guard)
            LastSkillHit = $"핀!: 띠용 (묶인 {spent:0.#}초 뒤), 콰당 {down:0.#}초";
            FunNote($"핀! 띠용: {DisplayName} (by {by.DisplayName}) {d:0.#} m에서, 묶인 {spent:0.#}초 뒤 → 콰당 {down:0.#}초 (지금 {CurrentCc})");
            return true;
        }

        /// <summary>The pin ran out (UpdateCc, standing, before its spring back): a rubber one pops out where it is - true (no
        /// spring back); false: as before.</summary>
        bool FunPinEnd(Vector3 home)
        {
            if (!funPin || (funPinAt - home).sqrMagnitude > 1e-6f) return false;
            var by = funPinBy != null ? funPinBy : this;
            funPin = false;
            funPinBy = null;
            by.Fx(SkillFxKind.JyBeam, this, home, FlatDir(facing), PawnRushFunNumbers.PinPop, 0f);
            FunNote($"핀! 뽁: {DisplayName} (by {by.DisplayName}) 끝까지 묶임, 핀에서 {Flat(home - FeetPoint).magnitude:0.#} m");
            return true;
        }

        /// <summary>No floor within teeterDrop somewhere on the flat way back (<paramref name="back"/>, <paramref name="dist"/> m),
        /// or none under the pin itself.</summary>
        bool FunDropOnWay(Vector3 back, float dist, Vector3 home)
        {
            for (float t = 0.5f; t < dist + 0.25f; t += 0.5f)
                if (EdgeAhead4(back, Mathf.Min(t, dist))) return true;
            var s = PawnRushSkills;
            return !SolidRay(home + Vector3.up * 0.5f, Vector3.down, 1.5f + (s != null ? s.teeterDrop : 1f), out _);
        }

        // ---------------------------------------------------------------- 147 성수병

        /// <summary>An enemy stepped into a puddle (RagdollPawn.SetFour.cs, once each): with the slippery puddle on, it slides
        /// on a diagonal, sits down and gets up slippery - true; false: the caller gives 지침 as before.</summary>
        bool FunPuddleStep(RagdollPawn o, Vector3 puddle)
        {
            if (o == null || !PawnRushFunNumbers.SlipOn) return false;
            Vector3 run = Flat(o.bodies[0].linearVelocity);
            Vector3 ahead = run.sqrMagnitude > 0.25f ? run.normalized : FlatDir(o.facing);
            Vector3 right = Vector3.Cross(Vector3.up, ahead);
            float side = Vector3.Dot(Flat(o.FeetPoint - puddle), right) >= 0f ? 1f : -1f;   // (out the side it came in on)
            Vector3 diagonal = (ahead + right * side).normalized;
            string result = SkillHit(o, ThrowArc(diagonal, PawnRushFunNumbers.SlipSlide, PawnRushFunNumbers.SlipSlideHigh), true,
                                     "성수병: 엉덩방아", false, PawnRushFunNumbers.SlipFlop);
            o.GiveCc(Cc4.Slippery, PawnRushFunNumbers.SlipSeconds, this, null, PawnRushSkillIds.HolyWater4);   // (the skill named for the blame: PawnRushBlame)
            FunNote($"성수병 미끌: {DisplayName} → {o.DisplayName} {result}, 미끌미끌 {(o.CurrentCc == Cc4.Slippery ? o.ccLeft : 0f):0.#}초 (지금 {o.CurrentCc})");
            return true;
        }

        // ---------------------------------------------------------------- 181 대각선 공격

        /// <summary>대각선 공격's headbutt landed on <paramref name="t"/> (RagdollPawn.SetFourJY.cs): with the spin on, up and out
        /// to its side, spinning - true; false: the caller throws it as before.</summary>
        bool FunDiagHit(RagdollPawn t)
        {
            if (t == null || !PawnRushFunNumbers.DiagOn) return false;
            // Ahead is the way it faced as the lunge began (the lunge turns it onto the one it hits).
            Vector3 face = funDiagFace.sqrMagnitude > 0.5f ? funDiagFace : FlatDir(facing);
            Vector3 right = Vector3.Cross(Vector3.up, face);
            float side = Vector3.Dot(Flat(t.bodies[0].position - bodies[0].position), right) >= 0f ? 1f : -1f;
            float g = Mathf.Max(0.01f, -Physics.gravity.y);
            float vy = Mathf.Sqrt(2f * g * Mathf.Max(0.05f, PawnRushFunNumbers.DiagUp));
            float air = 2f * vy / g;
            Vector3 v = right * (side * PawnRushFunNumbers.DiagSide / air) + face * (PawnRushFunNumbers.DiagForward / air) + Vector3.up * vy;
            string result = SkillHit(t, v, true, "대각선 공격");
            // (Thrown only when it went down: not a giant, not one frozen, not one out of reach of skills.)
            bool thrown = t.State == PawnState.Ragdoll && !t.SkillUntargetable && !t.JyGiantNow && t.CurrentCc != Cc4.Frozen;
            if (thrown)
            {
                t.Launch(v);   // (its own run gone: none ahead)
                t.FunSpin(side * PawnRushFunNumbers.DiagTurns);
            }
            FunNote($"대각선 팽이: {DisplayName} → {t.DisplayName} {(side > 0f ? "오른쪽" : "왼쪽")} {result}{(thrown ? $", 위 {PawnRushFunNumbers.DiagUp:0.#} m 옆 {PawnRushFunNumbers.DiagSide:0.#} m" : ", 안 날아감")}");
            return true;
        }

        /// <summary>One line of the fun test's body hindrances: the skill test's list (SkillLog) and the PC's log as
        /// "[FunTest] ..." (the host's, offline this PC's: Player.log / Editor.log).</summary>
        void FunNote(string text)
        {
            Log(text);
            Debug.Log("[FunTest] " + text);
        }

        /// <summary>The whole limp body turned round the up axis through its hips, <paramref name="turns"/> a second (a top).</summary>
        void FunSpin(float turns)
        {
            if (NetworkPuppet || bodies == null || Mathf.Abs(turns) < 0.01f) return;
            Vector3 w = Vector3.up * (turns * 2f * Mathf.PI);
            Vector3 c = bodies[0].position;
            foreach (var rb in bodies)
            {
                if (rb == null || rb.isKinematic) continue;
                rb.angularVelocity += w;
                rb.linearVelocity += Vector3.Cross(w, Flat(rb.position - c));
            }
        }

        // ---------------------------------------------------------------- the rook's climbing

        /// <summary>The piece's climbing (RagdollPawn.Piece.cs ClimbScale): the rook's at PawnRushFunNumbers.RookClimbScale in
        /// a Pawn Rush round while its knob is on; everyone else's, and everywhere else, as it is.</summary>
        float FunClimb(float climb) =>
            piece == PieceKind.Rook && PawnRushFunNumbers.ClimbOn && CourseSkills.SkillTree ? PawnRushFunNumbers.RookClimbScale : climb;
    }
}
