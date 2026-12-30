using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;
using Id = ChessFight.Network.PawnRushSkillIds;

namespace ChessFight.BotPlay
{
    public sealed partial class PawnRushBotRunner
    {
        // F/E on the same input as a person's. The pawn still owns every cast, hit, charge and cooldown.
        // One state per seat, not per join (a host may replace a seat or respawn its body).
        struct SkillTurn
        {
            public Bot Owner;
            public int Life;
            public float CheckAt, ReadyAt, AgainAt, AimUntil, DashAt, ThrowAt, LiftUntil, VeerUntil, VeerAgain;
            public Vector3 Aim;
            public RagdollPawn Target;
            public bool Alternate;
            public int RopePlan;                      // R1250: what this throw of the bishop's real rope is for (FollowRope)
            public float RopeKeyUntil, RopeRightUntil;   // F, the right button held down till then
        }

        readonly SkillTurn[] skillTurns = new SkillTurn[12];
        readonly RaycastHit[] skillHits = new RaycastHit[24];
        readonly Collider[] skillHazards = new Collider[16];

        void SkillStep(Bot b, float clock, ref PawnInput input)
        {
            var p = b.Pawn;
            if (b.IsSeat || p == null || p.Hips == null || p.PawnRushSkills == null || clock < 0f ||
                b.RespawnTime >= 0f || (uint)b.Slot >= 6u || (uint)b.Team >= 2u) return;
            ref var turn = ref skillTurns[b.Team * 6 + b.Slot];
            if (turn.Owner != b || turn.Life != b.Respawns)
            {
                // Stagger opening moves and retries without advancing the route planner's RNG.
                uint roll = unchecked((uint)(seed + b.Index * 997 + b.Respawns * 313) * 2654435761u);
                turn = new SkillTurn { Owner = b, Life = b.Respawns,
                    ReadyAt = clock + .65f + (roll & 255) * .006f,
                    DashAt = clock + 2f + ((roll >> 16) & 255) * .031f };
            }

            if (p.State != PawnState.Active || p.Returning4 || p.Squashed || p.Staggered || p.Bound4 ||
                p.CurrentCc == Cc4.Frozen || p.BeingHeld || p.OnRope || p.Floating || p.Climbing) return;
            // A render frame can pass between a press and the physics step consuming it. Keep its aim, not its edge.
            if (clock < turn.AimUntil) input.aim = turn.Aim;
            if (p.SkillRunning)
            {
                FollowSkill(b, clock, ref turn, ref input);
                return;
            }
            if (clock < turn.ReadyAt || clock < turn.CheckAt || b.Waiting && !b.Brawls || !p.Grounded || p.Grabbing ||
                p.Diving || p.OuterFlying || p.Riding || p.Hook != HookPhase.None || input.jump || input.shove ||
                input.shoveHeld || input.grab || input.interact || input.skill || input.ability || input.ability2 ||
                input.ability3 || input.supportHeld || input.emote != 0 || b.ChoosingSince >= 0f ||
                padRuns.ContainsKey(b) || mgRuns.ContainsKey(b) && !b.Brawls) return;

            float eagerness = b.Smart != null ? Mathf.Clamp01(b.Smart.P.SkillPress) : .5f;
            // (in a team's room and on the throne nothing holds it to a line: the way before that room has no say there)
            var pilot = b.Brawls ? null : b.Smart?.WayPilotOf;
            // (on prepared ways, 12-24: at somebody whenever nothing holds it to its line - a queue at an edge is where a push is worth
            // most, and they kept both skills for open floor with a second and a half of it ahead: half the casts of the planner's)
            var ways = NoSkillWill ? null : pilot?.Prepared;
            turn.CheckAt = clock + (ways != null ? Mathf.Lerp(.16f, .08f, eagerness) : Mathf.Lerp(.31f, .14f, eagerness));
            if (pilot != null && (ways != null ? ways.Tied(ways.Now) != 0 : pilot.Prepared != null ? pilot.Prepared.Careful : pilot.Queued || pilot.HasLeap || pilot.InHands)) return;
            bool calmed = ways != null && b.Smart.Calmed;
            if (ways != null && !calmed && SkillPush(b, ways, clock, eagerness, ref turn, ref input)) return;
            minds.TryGetValue(b, out var mind);
            bool cautious = mind != null && (mind.Intent == "careful" || mind.Intent == "keep_lead");
            bool racing = mind != null && (mind.Intent == "catch_up" || mind.Type.SkillWish == "speed");
            // Prefer a combat opportunity over a travel dash. Alternate comparable options after each attempt.
            for (int k = 0; k < 2 && !calmed; k++)
            {
                int slot = turn.Alternate ? 1 - k : k;
                if (p.SlotLocked(slot) || p.SlotReadyIn(slot) > 0f) continue;
                int id = p.SlotSkill(slot);
                if (id == 0 || id == Id.StepsDiag || id == Id.TwoSteps || ways != null && id == Id.DiagHit) continue;
                // A careful leader protects the rear. A chaser saves risky movement for a clear lane.
                if (cautious && (id == Id.JumpStomp || id == Id.DiagHit || id == Id.Strongman)) continue;
                if (racing && id == Id.DiagHit && clock >= turn.DashAt && input.move.sqrMagnitude > .65f) continue;
                var foe = SkillFoe(b, id, false);
                if (foe == null) continue;
                Vector3 aim = SkillAim(p, foe, id);
                if (id == Id.JumpStomp && (!SkillGround(p, foe.FeetPoint) || !SkillClear(p, Vector3.up, p.PawnRushSkills.jyJumpHigh + .35f))) continue;
                if (id == Id.DiagHit && !SkillRunway(p, aim, Vector3.Distance(foe.FeetPoint, p.FeetPoint))) continue;
                if (id == Id.WallBuild)
                {
                    // A short cross-wall behind a fleeing rook, toward the chaser's side of the lane.
                    var side = Vector3.Cross(Vector3.up, p.Facing).normalized;
                    aim = Vector3.Dot(aim, side) >= 0f ? side : -side;
                }
                turn.Target = foe;
                turn.Alternate = slot == 0;
                turn.ReadyAt = clock + Mathf.Lerp(3.1f, 1.45f, eagerness) * (b.Smart != null ? b.Smart.P.G(Gene.Press) : 1f);
                turn.AgainAt = clock + .12f;
                turn.ThrowAt = turn.LiftUntil = 0f;
                SetSkillAim(ref turn, ref input, aim, clock);
                PressSlot(slot, ref input);
                return;
            }

            if (ways != null && ways.Careful) return;
            if (clock < turn.DashAt || p.Exhausted || input.move.sqrMagnitude < .65f ||
                Vector3.Dot(input.move.normalized, p.Facing) < .92f || b.FallsSinceBest > 0) return;
            for (int slot = 0; slot < 2; slot++)
            {
                int id = p.SlotSkill(slot);
                if ((id != Id.StepsDiag && id != Id.TwoSteps) || p.SlotLocked(slot) || p.SlotReadyIn(slot) > 0f) continue;
                turn.DashAt = clock + .7f;
                float length = id == Id.StepsDiag ? PawnStepFeel.DistanceOf(p.PawnRushSkills) : p.PawnRushSkills.pawnStepDistance;
                if (!SkillRunway(p, input.move, length)) return;
                turn.DashAt = clock + (racing ? 7f : cautious ? 18f : Mathf.Lerp(16f, 9f, eagerness)) * (ways != null ? .6f : 1f) + b.Index % 4;
                turn.ReadyAt = clock + .9f;
                turn.AgainAt = clock + .15f;
                turn.Target = null;
                SetSkillAim(ref turn, ref input, input.move.normalized, clock);
                PressSlot(slot, ref input);
                return;
            }
        }

        static void PressSlot(int slot, ref PawnInput input)
        {
            if (slot == 0) input.skill = true;
            else if (slot == 1) input.ability = true;
        }

        static void SetSkillAim(ref SkillTurn turn, ref PawnInput input, Vector3 aim, float clock)
        {
            turn.Aim = input.aim = aim;
            turn.AimUntil = clock + .08f;
        }

        static bool SkillLive(RagdollPawn o) => o != null && o.Hips != null && o.State == PawnState.Active &&
            !o.SkillUntargetable && !o.Floating && !o.OuterFlying && !o.Returning4 && !o.BeingHeld;

        // Reuse the game's chest-to-chest test (solids, own walls, frozen / giant targets). Only test a better
        // candidate after its distance, height and directional checks pass. No physics query to find players.
        RagdollPawn SkillFoe(Bot b, int id, bool lifting)
        {
            var p = b.Pawn;
            var s = p.PawnRushSkills;
            RagdollPawn best = null;
            float bestCost = float.MaxValue;
            minds.TryGetValue(b, out var mind);
            foreach (var other in bots)
            {
                var o = other.Pawn;
                if (other.Team == b.Team || other.RespawnTime >= 0f || !SkillLive(o)) continue;
                Vector3 d = o.Hips.position - p.Hips.position;
                float height = Mathf.Abs(d.y);
                if (height > (id == Id.Insolent ? s.shoutHigh : 1.2f)) continue;
                d.y = 0f;
                float distance = d.magnitude;
                if (distance < .2f) continue;
                // Let a provoked bot pursue its rival, and a follower peel for a teammate.
                // These biases only break close calls. Every choice still needs range and line of sight.
                float cost = distance;
                if (!lifting && mind != null)
                {
                    if (mind.Intent == "payback" && mind.Victim == other) cost -= 1.8f;
                    else if (mind.Gang == other) cost -= 1.1f;
                    else if (mind.Intent == "follow" && mind.Leader != null && mind.Leader.Team == b.Team &&
                             SkillLive(mind.Leader.Pawn) && (o.Hips.position - mind.Leader.Pawn.Hips.position).sqrMagnitude < 6.25f)
                        cost -= 1.4f;
                }
                if (cost >= bestCost) continue;
                float dot = Vector3.Dot(p.Facing, d / distance);
                switch (id)
                {
                    case Id.DiagHit:
                        if (distance > s.jyDiagReach || dot > Mathf.Cos(s.jyDiagInner * Mathf.Deg2Rad) ||
                            dot < Mathf.Cos(s.jyDiagOuter * Mathf.Deg2Rad)) continue;
                        break;
                    case Id.Strongman:
                        if (distance > s.jyStrongReach + (lifting ? .25f : 2.8f) || dot < (lifting ? .51f : .12f)) continue;
                        break;
                    case Id.WallBuild:
                        if (dot > -.5f || distance > 5f || distance < 1.8f) continue;
                        break;
                    case Id.JumpStomp:
                        if (!o.Grounded || o.Riding || dot < .58f || distance < 1.5f || distance > s.jyMarkRange - .4f) continue;
                        break;
                    case Id.BackKick4:
                        if (distance > s.kickReach || dot > -Mathf.Cos(s.kickCone * .5f * Mathf.Deg2Rad)) continue;
                        break;
                    case Id.CrossRope:
                        if (!s.bishopRope || o.LassoedBy != null || distance < 2f || distance > s.bishopRopeRange - .5f || dot < .25f) continue;
                        // (R1250: he swings it once round first, so it is where the other will be by then that counts)
                        if (RagdollPawn.CordOn && (o.CordedBy != null || SkillDrift(p, o, d, s.ropeSwing) > s.bishopRopeRange)) continue;
                        break;
                    case Id.PinBeam:
                        if (distance > s.jyBeamRange || dot < .55f) continue;
                        break;
                    case Id.HolyWater4:
                        if (!o.Grounded || distance < 2.5f || distance > s.water4Range - .5f || dot < .35f) continue;
                        break;
                    case Id.Insolent:
                        if (distance > s.shoutRange || dot < Mathf.Cos(s.shoutCone * .5f * Mathf.Deg2Rad)) continue;
                        break;
                    case Id.Procession:
                        if (distance > s.carpetLength * .7f || dot < .75f) continue;
                        break;
                    case Id.RingShove:
                        // R1195: all round her, whichever way she looks. She stands through the warning, so it is where he
                        // will be at the blast that counts: well inside the ring, not at its rim.
                        if (distance > s.queenRadius || SkillDrift(p, o, d, s.queenWindup) > s.queenRadius * .85f) continue;
                        break;
                    default: return null;
                }
                if (p.JyLiftBarred4(o)) continue;
                bestCost = cost;
                best = o;
            }
            return best;
        }

        // How far from this piece, standing still by then, the other is in `seconds` if both go on as they do (m). `d` is the
        // flat way to it now. The floor that carries them both is no way between them.
        static float SkillDrift(RagdollPawn p, RagdollPawn o, Vector3 d, float seconds)
        {
            Vector3 gone = (o.Hips.linearVelocity - p.Hips.linearVelocity) * seconds;
            gone.y = 0f;
            return (d + gone).magnitude;
        }

        static Vector3 SkillAim(RagdollPawn p, RagdollPawn foe, int id)
        {
            var s = p.PawnRushSkills;
            Vector3 drift = foe.Hips.linearVelocity;
            drift.y = 0f;
            if (id == Id.HolyWater4 || id == Id.JumpStomp)
            {
                float delay = id == Id.HolyWater4 ? s.water4Flight : s.jyDiveTime;
                Vector3 at = foe.FeetPoint + Vector3.ClampMagnitude(drift * delay, id == Id.HolyWater4 ? 2.2f : .85f);
                return (at - p.bodies[(int)BodyId.Head].position).normalized;
            }
            Vector3 aim = foe.Hips.position - p.Hips.position;
            if (id == Id.PinBeam) aim += drift * .08f;
            else aim.y = 0f;
            return aim.normalized;
        }

        void FollowSkill(Bot b, float clock, ref SkillTurn turn, ref PawnInput input)
        {
            var p = b.Pawn;
            int id = p.ActiveSkill;
            if (id == Id.Strongman && p.JyStrongNow)
            {
                // A left click without someone overhead would be a dive. Only throw after the real lift.
                if (p.JyHolding != null)
                {
                    input.shove = false;
                    input.grab = true;
                    if (turn.ThrowAt <= 0f) turn.ThrowAt = clock + .24f;
                    if (clock >= turn.ThrowAt)
                    {
                        SetSkillAim(ref turn, ref input, -p.Facing, clock);
                        input.shove = true;
                        turn.ThrowAt = clock + .3f;
                    }
                }
                else
                {
                    turn.ThrowAt = 0f;
                    if (input.interact || input.jump || !p.Grounded || p.Climbing) return;
                    if (clock >= turn.CheckAt)
                    {
                        turn.CheckAt = clock + .09f;
                        var prey = SkillFoe(b, id, true);
                        if (prey != null)
                        {
                            turn.LiftUntil = clock + .08f;
                            SetSkillAim(ref turn, ref input, SkillAim(p, prey, id), clock);
                        }
                    }
                    // Unlike a press, grab is overwritten by the next render frame before the physics step.
                    if (clock < turn.LiftUntil)
                    {
                        input.shove = false;
                        input.grab = true;
                    }
                }
                return;
            }
            var foe = turn.Target;
            if (id == Id.CrossRope && RagdollPawn.CordOn)
            {
                FollowRope(b, clock, ref turn, ref input);
                return;
            }
            if (id == Id.CrossRope && p.SkillStage == SkillStage.Windup)
            {
                input.shove = false;
                if (SkillLive(foe)) input.aim = SkillAim(p, foe, id);
                if (clock < turn.AgainAt) return;
                if (p.BishopLassoAim != null && SkillLive(p.BishopLassoAim)) input.shove = true;
                else if (p.SkillStageTime > .44f || !SkillLive(foe)) PressSlot(p.ActiveSlot, ref input);
                else return;
                turn.AgainAt = clock + .22f;
                return;
            }
            if (id == Id.PinBeam && SkillLive(foe)) input.aim = SkillAim(p, foe, id);
            if (clock < turn.AgainAt) return;
            const byte knightRising = 1; // JyUpNote in RagdollPawn.SetFourJY
            if (id == Id.JumpStomp && p.PlanPhaseNow == PlanPhase.Active && p.PlanNote == knightRising && p.PlanTime >= .18f)
            {
                // No second tap on a vanished target: the leap comes down where it started.
                turn.AgainAt = clock + .1f;
                if (!SkillLive(foe) || !foe.Grounded || foe.Riding || !SkillGround(p, foe.FeetPoint)) return;
                SetSkillAim(ref turn, ref input, SkillAim(p, foe, id), clock);
            }
            else if (id == Id.TwoSteps && p.SkillStage == SkillStage.Link && p.Grounded && SkillLive(p.PawnTarget))
            {
                Vector3 to = p.PawnTarget.FeetPoint - p.FeetPoint;
                if (!SkillRunway(p, to, to.magnitude)) return;
                SetSkillAim(ref turn, ref input, to.normalized, clock);
            }
            else if (!(id == Id.WallBuild && p.JyBuilding && p.PlanTime > .34f) &&
                     !(id == Id.CrossRope && p.BishopLassoPhase == LassoPhase.Hold && p.BishopLassoTime > .75f)) return;
            PressSlot(p.ActiveSlot, ref input);
            turn.AgainAt = clock + .32f;
        }

        // R1250: the bishop's rope with a person's keys. One swing at an enemy the game itself has found; who hangs on it is slammed
        // (to the side with a drop or a wall when there is one) and then hauled in, or hauled in at once, or left tied to the floor;
        // a miss that caught on the course becomes a rope across the way. Dragged along by one who falls, it lets go.
        void FollowRope(Bot b, float clock, ref SkillTurn turn, ref PawnInput input)
        {
            var p = b.Pawn;
            var foe = turn.Target;
            input.shove = input.shoveHeld = input.grab = false;   // (the planner's dive or grab would be the rope's here)
            switch (p.BishopCordPhase)
            {
                case CordPhase.None:
                    if (p.SkillStage != SkillStage.Windup) return;
                    if (SkillLive(foe)) input.aim = SkillAim(p, foe, Id.CrossRope);
                    if (clock < turn.AgainAt) return;
                    if (p.BishopCordAim != null && SkillLive(p.BishopCordAim))
                    {
                        input.shove = true;
                        turn.ThrowAt = turn.RopeKeyUntil = turn.RopeRightUntil = 0f;
                        uint roll = unchecked((uint)(seed + b.Index * 71 + p.SkillUses * 193) * 2654435761u) >> 24;
                        turn.RopePlan = roll < 144 ? 0 : roll < 208 ? RopeHaul : RopeTie;
                    }
                    else if (p.SkillStageTime > .44f || !SkillLive(foe)) PressSlot(p.ActiveSlot, ref input);
                    else return;
                    turn.AgainAt = clock + .22f;
                    return;
                case CordPhase.Swing:
                    if (SkillLive(foe)) input.aim = SkillAim(p, foe, Id.CrossRope);
                    return;
                case CordPhase.Anchor:
                    if (p.BishopCordTime > .5f) input.shove = true;
                    return;
                case CordPhase.Slam:
                    // Off the edge with him, and the rope let go in time - one in four does not think of it and goes along.
                    if (!p.RopeOverDrop || clock < turn.AgainAt || ((p.SkillUses * 7 + b.Index) & 3) == 0) return;
                    PressSlot(p.ActiveSlot, ref input);
                    turn.AgainAt = clock + .3f;
                    return;
                case CordPhase.Hold:
                    break;
                default:
                    return;
            }
            if (p.BishopCordTowed)
            {
                if (turn.ThrowAt <= 0f) turn.ThrowAt = clock + .25f;   // (as long as it takes to see it)
                else if (clock >= turn.ThrowAt)
                {
                    PressSlot(p.ActiveSlot, ref input);
                    turn.ThrowAt = clock + .3f;
                }
                return;
            }
            turn.ThrowAt = 0f;
            // Unlike a press, what is held is overwritten by the next render frame before the physics step (as the strongman's grab).
            if (clock < turn.RopeKeyUntil) input.skillHeld = true;
            if (clock < turn.RopeRightUntil) input.grab = true;
            var on = p.BishopCordOn;
            if (on == null || on.Hips == null || clock < turn.AgainAt || p.BishopCordTime < .4f) return;
            Vector3 to = on.Hips.position - p.Hips.position;
            to.y = 0f;
            SetSkillAim(ref turn, ref input, to.sqrMagnitude > .01f ? to.normalized : p.Facing, clock);
            turn.AgainAt = clock + .3f;
            if (turn.RopePlan < 2 && !on.JyGiantNow)
            {
                Vector3 right = Vector3.Cross(Vector3.up, input.aim), feet = p.FeetPoint, ahead = input.aim * .8f;
                bool leftFloor = SkillGround(p, feet + ahead - right * 2.2f), rightFloor = SkillGround(p, feet + ahead + right * 2.2f);
                if (leftFloor == rightFloor ? ((p.SkillUses + turn.RopePlan) & 1) == 0 : !leftFloor) input.shove = true;
                else
                {
                    input.grab = true;
                    turn.RopeRightUntil = clock + .08f;
                }
                turn.RopePlan++;
                return;
            }
            PressSlot(p.ActiveSlot, ref input);
            if (turn.RopePlan < RopeTie) return;
            input.skillHeld = true;
            turn.RopeKeyUntil = clock + p.PawnRushSkills.ropeKeyHold + .2f;
        }

        // SkillTurn.RopePlan: 0 and 1 the slams asked for so far, then he is hauled in; tied where they stand.
        const int RopeHaul = 2, RopeTie = 3;

        // Only a short, continuous, level floor is a travel lane. Reject moving surfaces, a kill trigger, a
        // wall or an ambiguous ray (e.g. inside a scrum) instead of committing the bot past an obstacle.
        bool SkillRunway(RagdollPawn p, Vector3 dir, float length)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < .01f || length > 6f) return false;
            dir.Normalize();
            if (!SkillClear(p, dir, length + .5f)) return false;
            Vector3 feet = p.FeetPoint;
            int count = Mathf.CeilToInt((length + .7f) / .75f);
            for (int i = 1; i <= count; i++)
                if (!SkillGround(p, feet + dir * ((length + .7f) * i / count))) return false;
            return true;
        }

        bool SkillClear(RagdollPawn p, Vector3 dir, float length)
        {
            int count = Physics.RaycastNonAlloc(p.Hips.position, dir, skillHits, length, ~0, QueryTriggerInteraction.Ignore);
            if (count == skillHits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                var c = skillHits[i].collider;
                if (!RagdollPawn.ColliderOwner.ContainsKey(c) && !p.PassesThrough(c)) return false;
            }
            return true;
        }

        bool SkillGround(RagdollPawn p, Vector3 at)
        {
            int count = Physics.RaycastNonAlloc(at + Vector3.up * .45f, Vector3.down, skillHits, .9f, ~0, QueryTriggerInteraction.Ignore);
            if (count == skillHits.Length) return false;
            bool floor = false;
            for (int i = 0; i < count; i++)
            {
                var hit = skillHits[i];
                if (RagdollPawn.ColliderOwner.ContainsKey(hit.collider) || p.PassesThrough(hit.collider)) continue;
                if (hit.normal.y < .85f || hit.rigidbody != null) return false;
                floor = true;
            }
            if (!floor) return false;
            count = Physics.OverlapSphereNonAlloc(at, .37f, skillHazards, ~0, QueryTriggerInteraction.Collide);
            if (count == skillHazards.Length) return false;
            for (int i = 0; i < count; i++)
                if (skillHazards[i].isTrigger && skillHazards[i].TryGetComponent<KillVolume>(out _)) return false;
            return true;
        }
    }
}
