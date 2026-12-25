using System;
using ChessFight.RagdollLab;
using UnityEngine;
using Id = ChessFight.Network.PawnRushSkillIds;

namespace ChessFight.BotPlay
{
    // The pawn's own two skills at somebody, by a bot on prepared ways (12-24). The diagonal hit throws whoever it meets two
    // metres on, and the one who made it stops there: worth most where he has a drop behind him, and the bots, who only took it
    // when somebody happened to stand on their diagonal over open floor, never lined it up. So one that has it ready and somebody
    // near turns half aside for a moment, as a person does, to have him there. And the first two steps, straight at him, push him on:
    // off an edge he stands by, or out of its way. -botNoSkillWill: as they were.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoSkillWill = Array.IndexOf(BotPlayConfig.Args, "-botNoSkillWill") >= 0;
        const float Fling = 2f;                       // m the hit throws somebody on
        const float VeerMost = .4f;                   // s it turns aside for one

        public static int Pushes, PushEdges, Veers, StepPushes;

        bool SkillPush(Bot b, RoutePilot ways, float clock, float eagerness, ref SkillTurn turn, ref PawnInput input)
        {
            var p = b.Pawn;
            var s = p.PawnRushSkills;
            int hit = -1, step = -1;
            for (int k = 0; k < 2; k++)
            {
                if (p.SlotLocked(k) || p.SlotReadyIn(k) > 0f) continue;
                int id = p.SlotSkill(k);
                if (id == Id.DiagHit) hit = k;
                else if (id == Id.StepsDiag || id == Id.TwoSteps) step = k;
            }
            if (hit < 0 && step < 0) return false;
            minds.TryGetValue(b, out var mind);
            var me = p.Hips.position;
            var face = p.Facing;
            face.y = 0f;
            RagdollPawn best = null;
            float bestWorth = 0f, bestOff = 0f;
            bool edge = false, steps = false;
            foreach (var other in bots)
            {
                var o = other.Pawn;
                if (other.Team == b.Team || other.RespawnTime >= 0f || !SkillLive(o) || p.JyLiftBarred4(o)) continue;
                var d = o.Hips.position - me;
                if (Mathf.Abs(d.y) > 1f) continue;
                d.y = 0f;
                float far = d.magnitude;
                if (far < .35f || far > 3.1f) continue;
                d /= far;
                var brink = ways.Course.BrinkAt(o.Hips.position);
                bool falls = brink.At < Fling && Vector3.Angle(brink.Way, d) < 50f;
                if (b.Smart == null || other.Smart == null || b.Smart.Enough(other.Smart)) continue;
                bool wanted = b.Smart.Wants(other.Smart);
                // (off an edge: worth it to anyone; else for who it has it in for, or who is right in its way)
                float worth = (falls ? 1.6f : 0f) + (wanted ? 1f : 0f) + (mind != null && (mind.Victim == other || mind.Gang == other) ? .6f : 0f) + .5f * eagerness - .25f * far;
                if (worth < .75f * b.Smart.P.G(Gene.Worth) || worth <= bestWorth) continue;
                float off = Vector3.SignedAngle(face, d, Vector3.up);
                bool straight = step >= 0 && Mathf.Abs(off) < 24f && far < 2.8f && (falls || far < 1.8f) && SkillFloor(p, d, far - .35f);
                bool diagonal = hit >= 0 && far <= s.jyDiagReach - .1f && Mathf.Abs(off) < 110f && SkillFloor(p, d, far);
                if (!straight && !diagonal) continue;
                bestWorth = worth;
                best = o;
                bestOff = off;
                edge = falls;
                steps = straight && !(diagonal && InDiagonal(s, off));
            }
            if (best == null) { return false; }
            var to = best.Hips.position - me;
            to.y = 0f;
            to.Normalize();
            if (steps)
            {
                StepPushes++;
                Push(b, best, step, "steps", edge, clock, eagerness, to, ref turn, ref input);
                return true;
            }
            if (InDiagonal(s, bestOff))
            {
                turn.VeerUntil = 0f;
                Push(b, best, hit, "diagonal", edge, clock, eagerness, to, ref turn, ref input);
                return true;
            }
            // turned aside till he is on its diagonal, a moment at the most
            if (turn.VeerUntil <= 0f)
            {
                if (clock < turn.VeerAgain) return false;
                turn.VeerUntil = clock + VeerMost;
                turn.VeerAgain = clock + VeerMost + 1.2f;
                Veers++;
            }
            else if (clock > turn.VeerUntil) { turn.VeerUntil = 0f; return false; }
            float mid = (s.jyDiagInner + s.jyDiagOuter) * .5f;
            var aside = Quaternion.AngleAxis(bestOff >= 0f ? -mid : mid, Vector3.up) * to;
            turn.CheckAt = 0f;
            input.move = aside * .7f;
            input.aim = aside;
            input.sprint = false;
            return true;
        }

        static bool InDiagonal(PawnRushSkillParams s, float off) => Mathf.Abs(off) > s.jyDiagInner + 3f && Mathf.Abs(off) < s.jyDiagOuter - 3f;

        void Push(Bot b, RagdollPawn foe, int slot, string how, bool edge, float clock, float eagerness, Vector3 to, ref SkillTurn turn, ref PawnInput input)
        {
            Pushes++;
            if (edge) PushEdges++;
            turn.Target = foe;
            turn.ReadyAt = clock + Mathf.Lerp(8f, 3.5f, eagerness) * b.Smart.P.G(Gene.Press);
            turn.AgainAt = clock + .12f;
            turn.ThrowAt = turn.LiftUntil = 0f;
            SetSkillAim(ref turn, ref input, how == "steps" ? to : b.Pawn.Facing, clock);
            if (how == "steps") input.move = to;
            PressSlot(slot, ref input);
            log?.Line("bot_push", clock).S("bot", b.Name).S("how", how).B("edge", edge).F("d", (foe.Hips.position - b.Pawn.Hips.position).magnitude, "0.##").End();
        }

        // Floor and nothing solid as far as he is: beyond him it does not go.
        bool SkillFloor(RagdollPawn p, Vector3 way, float far)
        {
            if (far <= .2f) return true;
            int count = Mathf.CeilToInt(far / .6f);
            for (int i = 1; i <= count; i++) if (!SkillGround(p, p.FeetPoint + way * (far * i / count))) return false;
            return SkillClear(p, way, far);
        }
    }
}
