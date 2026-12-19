using System;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // Stage 2b-8 (flag sync; STAGE2B_SPEC.md 2b-8 with skeptic corrections M12, S7 and M16): timing like a person. The
    // reaction delay is ex-Gaussian with today's mean; at gates and robots a go may come a little late, or right behind the
    // one in front, and both only ever pass the planner's own window check again; a tackle's toy and the revenge roll come
    // a moment after the event; geyser waits and boat commits end on each bot's own frame; and on open ground each bot keeps
    // its own sprint habit. Flag off nothing here runs or draws (Delay keeps its rng draw).
    public sealed partial class SmartBot
    {
        // lateness and following (gates and robots)
        string lateKey;
        double lateSeen = -9, lateFrom, lateEnd = -1;
        SmartBot followOf;
        // the last committed run and the last back-off (read by followers)
        string lastRunKey, lastBackKey;
        double lastRunAt = -99, lastBackAt = -99;
        Vector3 lastRunPos;
        // a tackle's toy and the revenge roll, a moment later
        SmartBot toyPending, toyTarget;
        double toyAt;
        Act toyAct;
        double revengeWaitFor = -1, revengeWaitUntil;
        // geyser waits and boat commits on its own frame
        double geyserGoAt = -1, geyserSeen = -9;
        object boatLeadFor;
        double boatLead;
        // the burster's sprints
        double burstUntil = -1, burstNext = -1;

        double MExp(double mean) => -mean * Math.Log(1.0 - mrng.NextDouble());

        // 2b-8 2: .8R + N(0, .035) + Exp(mean .2R), floor .12 s: the same mean as today's R + N(0, .04), with a right tail.
        double SyncDelay() => Math.Max(.12, .8 * P.Reaction + BotPersona.Gauss(mrng, .035f) + MExp(.2 * P.Reaction));

        // 2b-8 3 and 4: called once the window check has passed for a go at k. ok(s) re-runs the same check with the start
        // shifted by s. A new window draws L = Exp(.3) x LateLean (then L / 2, then 0, whichever passes) and, when a bot
        // that waited within 2.5 m of here started its run at k in the last .6 s and is 1.2 m or more ahead (S7), a follow
        // time of its run start + U(.2, .5) s, kept only if that also passes. The go then waits until that time: the
        // decision itself comes late, so the window is checked again on the frame it is taken (a person waits and looks
        // again; the go's frame and the wait's end move with it). True while it waits.
        bool SyncHold(string k, Func<double, bool> ok, double delay)
        {
            if (!H.Sync || Locked()) return false;
            if (lateKey != k || T - lateSeen > .1)
            {
                lateKey = k;
                lateFrom = T;
                followOf = null;
                double L = MExp(.2) * P.LateLean;   // (mean .2 s, the spec's first knob: .3 s cost the garden time, s2b_sync)
                double by = ok(L) ? L : ok(L * .5) ? L * .5 : 0.0;
                var lead = Leader(k);
                if (lead != null)
                {
                    double need = lead.lastRunAt + .2 + .3 * mrng.NextDouble() - delay - T;
                    if (need <= by) followOf = lead;
                    else if (ok(need)) { by = need; followOf = lead; }
                }
                lateEnd = T + by;
            }
            lateSeen = T;
            return T < lateEnd;
        }

        SmartBot Leader(string k)
        {
            SmartBot best = null;
            double at = -99;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Pawn == null || o.lastRunKey != k || T - o.lastRunAt >= .6 || o.lastRunAt <= at) continue;
                if (Flat(o.lastRunPos - pL).magnitude > 2.5f || Flat(o.Local - pL).magnitude < 1.2f) continue;
                best = o;
                at = o.lastRunAt;
            }
            return best;
        }

        // The overlay's label while a go waits on lateness or on the one in front.
        Cmd SyncWait(Cmd c, string k)
        {
            if (H.Sync && lateKey == k && lateSeen == T && T < lateEnd) c.Intent = followOf != null ? "앞사람 뒤따라 출발" : "한 박자 늦게 출발";
            return c;
        }

        // bot_go's late and follow fields; the counters; the next window draws again.
        BotPlayLog SyncGo(BotPlayLog l)
        {
            if (!H.Sync) return l;
            if (lateSeen != T) followOf = null;   // (no hold this frame: a Locked() go)
            float late = lateKey != null && lateSeen == T ? (float)(T - lateFrom) : 0f;
            LateSeconds += late;
            if (followOf != null) Follows++;
            l = l?.F("late", late, "0.##").B("follow", followOf != null);
            lateKey = null;
            return l;
        }

        // S7: the one it followed backs off at this gate within 2.5 m of it: it backs off too.
        bool FollowBackOff(string k) =>
            H.Sync && followOf != null && followOf.lastBackKey == k && T - followOf.lastBackAt < .5
            && Flat(followOf.Local - pL).magnitude < 2.5f;

        // 2b-8 5: its dive knocked x over and it rolled a toy: the toy starts U(.2, .6) s later, dropped if x is up and
        // more than 3 m away or its own act changed.
        void DeferToy(SmartBot x)
        {
            toyPending = x;
            toyAt = T + .2 + .4 * mrng.NextDouble();
            toyAct = act;
            toyTarget = target;
        }

        void ToyTick()
        {
            if (toyPending == null || T < toyAt) return;
            var x = toyPending;
            toyPending = null;
            if (act != toyAct || target != toyTarget) return;
            bool gone = x.Pawn == null || (x.Pawn.State == PawnState.Active && x.Pawn.Grounded && Flat(x.Local - pL).magnitude > 3f);
            if (gone || !Allowed(false))
            {
                if (act == Act.Hunt && target == x) EndAct("hit");
                return;
            }
            StartToy(x);
        }

        // The revenge roll comes U(.25, .7) s after the think tick that would have rolled it. True while it waits.
        bool RevengeWait()
        {
            if (revengeWaitFor != lastHurtAt) { revengeWaitFor = lastHurtAt; revengeWaitUntil = T + .25 + .45 * mrng.NextDouble(); }
            return T < revengeWaitUntil;
        }

        // A geyser's way clears: the plain walk starts .05-.4 s later, on its own frame (the step-out is never held).
        bool GeyserLag(ref Cmd c)
        {
            if (!H.Sync || c.Intent != "분수 길 걷기") return false;
            if (geyserGoAt < 0 || T - geyserSeen > .1) geyserGoAt = T + Math.Min(.4, .05 + MExp(.12));
            geyserSeen = T;
            if (T >= geyserGoAt) { geyserGoAt = -1; return false; }
            c.Speed = 0f;
            c.Goal = pL;
            c.Intent = "분수 기다리기";
            return true;
        }

        // How long before the take a boat hop is committed: today P.Reaction + .25 s; under sync up to .25 s more, drawn once
        // a hop (only earlier, never later: the run-up itself starts at GoAt as before).
        double BoatLead(object h)
        {
            if (!H.Sync) return P.Reaction + .25;
            if (boatLeadFor != h) { boatLeadFor = h; boatLead = Math.Min(.25, MExp(.08)); }
            return P.Reaction + .25 + boatLead;
        }

        // 2b-8 6: the sprint habit on open ground (the Plaza's run, the Ramp below z -5, the GateYard; the Canal keeps its
        // walk, the landings are left as they are). Holder: sprints while stamina > max(.3, reserve + .15). Burster: 1.5-3 s
        // sprints every 4-8 s. Saver: sprints off the line (the Plaza's first 3 s after its start) and then jogs on open
        // ground, saving its stamina for the obstacles (today's rule left every habit at the same stamina-limited share,
        // s2b_sync: savers .20, holders .23). Save rule: no habit sprint with stamina under reserve + .15 within 15 m of an
        // obstacle; off while Locked().
        void HabitSprint(ref Cmd c, GardenStage stage, float clock)
        {
            if (!H.Sync || Locked() || c.Dir.sqrMagnitude > .001f || c.Jump || c.NoGuard) return;
            bool open = stage == GardenStage.Plaza ? c.Intent == "광장 달리기"
                : stage == GardenStage.Ramp ? c.Intent == "분수 길 걷기" && pL.z < -5f && !GeyserNear(8f)
                : stage == GardenStage.GateYard && c.Intent == "출구로 달리기";
            if (!open) return;
            float s = Pawn.Stamina;
            bool obstacleNear = stage == GardenStage.Ramp || (stage == GardenStage.Plaza && pL.z > -33.5f);
            if (obstacleNear && s < P.SprintReserve + .15f) return;
            bool want;
            if (P.SprintHabit == 0) want = s > Mathf.Max(.3f, P.SprintReserve + .15f);
            else if (P.SprintHabit == 2) want = stage == GardenStage.Plaza && clock < StartAt + 3f && s > .3f;
            else
            {
                if (T >= burstNext)
                {
                    burstUntil = T + 1.5 + 1.5 * mrng.NextDouble();
                    burstNext = T + 4.0 + 4.0 * mrng.NextDouble();
                }
                want = T < burstUntil && s > .15f;
            }
            c.Sprint = want;
            c.Speed = want ? SprintSpeed : RunSpeed;
        }

        bool GeyserNear(float r)
        {
            foreach (var gy in g.Geysers) if (Flat(pL - gy.Pos).magnitude < r) return true;
            return false;
        }
    }
}
