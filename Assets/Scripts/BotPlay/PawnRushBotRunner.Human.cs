using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // The look of a person (JY played with the bots, 12-20 ~02:30, top priority: "애들 움직임이 너무 기계적이고, 멈칫하고,
    // 사람처럼 악의적으로 상대를 괴롭히려 하거나 도망치려 하는 그런 모습이 안 보여"). A last hand on each bot's input, after
    // its brain and the section rules, only where nothing precise is under way (WayPilot.Busy false: no deck, leap, rope,
    // hold or run-up; on the map, on the ground, standing, not grabbing or diving) and never near an edge:
    // - Still (-botNoStill turns it off): a person who stops does not stand dead still. After 0.4 - 1 s with no move key it
    //   shifts its feet a step and back, looks round (the aim, so the body turns), or hops on the spot - more often the
    //   restless. Waiting at a rope or a robe (WayPilot.RopeQueued / HandQueued) it only looks round and hops.
    // - Line (-botNoWobble): no ruler lines. On open floor the move key drifts a few degrees either way, slowly (two slow
    //   waves a bot), more for a novice, and its pace eases off and back now and then; the aim leads the body into turns.
    // - Flight (-botNoFlee): an opponent closing in fast within 3.5 m, facing it, is seen and side-stepped at a sprint for
    //   half a second - often by a careful bot, seldom by a troublemaker.
    // Logged in bot_summary-like lines "human" at the match's end: the counts of each.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoStill = System.Array.IndexOf(BotPlayConfig.Args, "-botNoStill") >= 0;
        static readonly bool NoWobble = System.Array.IndexOf(BotPlayConfig.Args, "-botNoWobble") >= 0;
        // (backed out by default after r19-s50 / s51: no fewer still seconds, 15 rescues against 6; -botWaitTouch turns it on)
        static readonly bool NoWaitTouch = System.Array.IndexOf(BotPlayConfig.Args, "-botWaitTouch") < 0;
        static readonly bool NoFlee = System.Array.IndexOf(BotPlayConfig.Args, "-botNoFlee") >= 0;
        const float EdgeSafe = 1.3f, FleeFrom = 3.5f, FleeClose = 1.4f;

        sealed class Touch
        {
            public float StillFor, StillAfter, StillS, LiveS, ActLeft, NextAct, FleeLeft, FleeCool, Phase1, Phase2, Amp, PaceLeft, Restless;
            public Vector3 ActMove, ActAim, FleeMove;
            public bool ActJump;
            public int Steps, Looks, Hops, Flees;
            // JY's measures of a mechanical walk (open floor, moving): metres walked, degrees turned, pace spread, seconds near a foe
            public float PathM, TurnDeg, SpdN, SpdSum, SpdSq, NearS, StillWait, StillEdge, StillLeap, StillLost;
            public Vector3 LastHead, Mark;
            public bool HaveMark;
            public System.Random R;
        }

        readonly Dictionary<Bot, Touch> touches = new Dictionary<Bot, Touch>();

        Touch TouchOf(Bot b)
        {
            if (touches.TryGetValue(b, out var t)) return t;
            var r = new System.Random(seed * 131 + b.Index * 7919);
            string skill = b.Smart != null ? b.Smart.P.Skill : null;
            float novice = skill == "novice" ? 1f : skill == "good" ? 0f : .5f;
            t = new Touch
            {
                R = r,
                StillAfter = .4f + .6f * (float)r.NextDouble(),
                Phase1 = (float)r.NextDouble() * 10f, Phase2 = (float)r.NextDouble() * 10f,
                Amp = 5f + 7f * novice + 3f * (float)r.NextDouble(),
                Restless = .6f + .8f * (float)r.NextDouble(),
            };
            touches[b] = t;
            return t;
        }

        void HumanTouch(Bot b, float clock, float dt, ref PawnInput input)
        {
            if (b.IsSeat || b.Smart == null || b.Pawn == null || b.Pawn.Hips == null || padRuns.ContainsKey(b)) return;
            var wp = b.Smart.WayPilotOf;
            if (wp == null) return;
            var pawn = b.Pawn;
            var t = TouchOf(b);
            t.FleeCool -= dt;
            bool safe = pawn.State == PawnState.Active && pawn.Grounded && !pawn.Grabbing && !pawn.Diving && !input.grab && !input.shove;
            // (JY's measure: seconds standing dead still a minute, out of a queue - counted on the bot's final input below)
            if (pawn.State == PawnState.Active && !MiniGameAt(b.Section)) t.LiveS += dt;
            float edge = wp.EdgeHere;
            bool waitHands = wp.RopeQueued || wp.HandQueued;
            bool open = safe && !wp.Busy && edge >= EdgeSafe && edge < 50f;
            // (round 19: r16-s44 / s45 - the still seconds were where the plan waits - a deck, a timed leap, a rest - and the
            // touch never reached them; there it looks round, and hops where the edge is not near. -botNoWaitTouch: off)
            bool waitLook = !NoWaitTouch && safe && wp.WaitsOnPlan && edge < 50f;
            Vector3 move = new Vector3(input.move.x, 0f, input.move.z);

            // an act under way (a step, a look round, a hop, a side-step) holds for its moment
            if (t.FleeLeft > 0f)
            {
                t.FleeLeft -= dt;
                if (open) { input.move = t.FleeMove; input.sprint = true; input.aim = t.FleeMove; }
                return;
            }

            // flight: someone closing in fast, facing it
            if (!NoFlee && open && t.FleeCool <= 0f && move.magnitude < 1.01f && world != null)
            {
                var me = pawn.Hips.position;
                foreach (var o in bots)
                {
                    if (o == b || o.Team == b.Team || o.Pawn == null || o.Pawn.Hips == null || o.Pawn.State != PawnState.Active) continue;
                    Vector3 rel = o.Pawn.Hips.position - me;
                    rel.y = 0f;
                    float d = rel.magnitude;
                    if (d > FleeFrom || d < FleeClose * .5f) continue;
                    Vector3 v = o.Pawn.Hips.linearVelocity;
                    v.y = 0f;
                    float closing = -Vector3.Dot(v, rel / d);
                    Vector3 face = o.Pawn.Facing;
                    face.y = 0f;
                    if (closing < 1.5f || Vector3.Dot(face.normalized, -rel / d) < .6f) continue;
                    string style = b.Smart.P.Style;
                    float chance = style == "careful" ? .55f : style == "troublemaker" ? .12f : .3f;
                    t.FleeCool = 3f + 2f * (float)t.R.NextDouble();
                    if (t.R.NextDouble() >= chance) break;
                    Vector3 side = Vector3.Cross(Vector3.up, rel / d) * (t.R.NextDouble() < .5 ? 1f : -1f);
                    Vector3 go = (move.sqrMagnitude > .01f ? move.normalized * .6f : Vector3.zero) + side;
                    t.FleeMove = go.normalized;
                    if (wp.Prepared != null && !wp.ShortClear(me, t.FleeMove, 1.8f, b.Smart.Now, .5)) break;   // (no floor that way)
                    t.FleeLeft = .45f + .2f * (float)t.R.NextDouble();
                    t.Flees++;
                    input.move = t.FleeMove;
                    input.sprint = true;
                    input.aim = t.FleeMove;
                    world.Line("human_flee")?.S("bot", b.Name).I("sec", b.Section).F("d", d, "0.#").F("closing", closing, "0.#").End();
                    return;
                }
            }

            // standing still
            if (move.magnitude < .05f && !input.jump && (open || (safe && waitHands) || waitLook))
            {
                t.StillFor += dt;
                if (t.ActLeft > 0f)
                {
                    t.ActLeft -= dt;
                    if (t.ActMove.sqrMagnitude > 0f && open) input.move = t.ActMove;
                    if (t.ActAim.sqrMagnitude > 0f) input.aim = t.ActAim;
                    if (t.ActJump) { input.jump = true; t.ActJump = false; }
                    return;
                }
                if (NoStill || t.StillFor < t.StillAfter || clock < t.NextAct) return;
                t.NextAct = clock + (.5f + 1.3f * (float)t.R.NextDouble()) / t.Restless;
                double roll = t.R.NextDouble();
                Vector3 look = pawn.Facing;
                look.y = 0f;
                if (look.sqrMagnitude < .01f) look = Vector3.forward;
                if (roll < .45 && open)
                {
                    // a step and back
                    float a = (float)t.R.NextDouble() * 360f;
                    t.ActMove = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward * .35f;
                    t.ActAim = Vector3.zero;
                    t.ActLeft = .18f + .12f * (float)t.R.NextDouble();
                    t.Steps++;
                }
                else if (roll < .85)
                {
                    // a look round
                    t.ActMove = Vector3.zero;
                    t.ActAim = Quaternion.AngleAxis((t.R.NextDouble() < .5 ? -1f : 1f) * (30f + 60f * (float)t.R.NextDouble()), Vector3.up) * look.normalized;
                    t.ActLeft = .5f + .7f * (float)t.R.NextDouble();
                    t.Looks++;
                }
                else if (!open && waitLook && edge < .8f)
                {
                    // (no hop this near an edge: a look instead)
                    t.ActMove = Vector3.zero;
                    t.ActAim = Quaternion.AngleAxis((t.R.NextDouble() < .5 ? -1f : 1f) * (20f + 40f * (float)t.R.NextDouble()), Vector3.up) * look.normalized;
                    t.ActLeft = .4f + .4f * (float)t.R.NextDouble();
                    t.Looks++;
                }
                else
                {
                    // a hop on the spot
                    t.ActMove = Vector3.zero;
                    t.ActAim = Vector3.zero;
                    t.ActJump = true;
                    t.ActLeft = .3f;
                    t.Hops++;
                }
                return;
            }
            t.StillFor = 0f;
            t.ActLeft = 0f;

            // walking: no ruler lines
            // (on prepared ways the line is a person's own already)
            if (!NoWobble && open && move.magnitude > .5f && wp.Prepared == null)
            {
                float w = t.Amp * (Mathf.Sin(clock * .7f + t.Phase1) * .65f + Mathf.Sin(clock * 1.9f + t.Phase2) * .35f);
                var turned = Quaternion.AngleAxis(w, Vector3.up) * move;
                // the pace eases off now and then (a breath, a glance), only ever slower than the plan's
                if (t.PaceLeft > 0f) { t.PaceLeft -= dt; turned *= .8f; }
                else if (t.R.NextDouble() < dt * .15) t.PaceLeft = .4f + .6f * (float)t.R.NextDouble();
                input.move = new Vector3(turned.x, input.move.y, turned.z);
                // the eyes lead into the turn
                var aim = new Vector3(input.aim.x, 0f, input.aim.z);
                if (aim.sqrMagnitude > .01f) input.aim = Quaternion.AngleAxis(w * 1.6f, Vector3.up) * input.aim;
            }
        }

        // After the touch: still this frame (no move, no jump, standing, out of a rope or robe queue and a deck)?
        void HumanStill(Bot b, float dt, PawnInput input)
        {
            if (b.IsSeat || b.Smart == null || b.Pawn == null || !touches.TryGetValue(b, out var t)) return;
            var wp = b.Smart.WayPilotOf;
            if (wp == null || wp.RopeQueued || wp.HandQueued || wp.OnDeck != null || MiniGameAt(b.Section)
                || b.Pawn.State != PawnState.Active || !b.Pawn.Grounded) { t.HaveMark = false; return; }
            if (new Vector3(input.move.x, 0f, input.move.z).magnitude < .05f && !input.jump && b.Pawn.Hips.linearVelocity.magnitude < .3f)
            {
                t.StillS += dt;
                // where: waiting on the plan's time, or by an edge, else on open floor
                if (wp.WaitsOnPlan) t.StillWait += dt;
                else if (wp.EdgeHere < EdgeSafe) t.StillEdge += dt;
                else if (wp.HasLeap) t.StillLeap += dt;
                else if (wp.Lost) t.StillLost += dt;
                MindStill(b, dt, wp.WaitsOnPlan || wp.EdgeHere < EdgeSafe || wp.HasLeap);
            }
            // the walk's shape, on open floor only (no deck, leap, rope or run-up: those are meant to be exact)
            Vector3 v = b.Pawn.Hips.linearVelocity;
            v.y = 0f;
            float sp = v.magnitude;
            if (!wp.Busy && sp > .8f)
            {
                // the turn is read off half-metre chords of the feet's track, not the hips' velocity (it shakes with each step:
                // r16-s44 read 900 degrees for every 10 m)
                var at = b.Pawn.Hips.position;
                at.y = 0f;
                if (!t.HaveMark) { t.Mark = at; t.HaveMark = true; t.LastHead = Vector3.zero; }
                Vector3 chord = at - t.Mark;
                float cl = chord.magnitude;
                if (cl >= .5f)
                {
                    Vector3 head = chord / cl;
                    if (t.LastHead.sqrMagnitude > .5f) t.TurnDeg += Vector3.Angle(t.LastHead, head);
                    t.LastHead = head;
                    t.PathM += cl;
                    t.Mark = at;
                }
                t.SpdN += dt;
                t.SpdSum += sp * dt;
                t.SpdSq += sp * sp * dt;
            }
            else t.HaveMark = false;
            // time near a foe (within 2.5 m, both up): where malice and flight happen
            var me = b.Pawn.Hips.position;
            foreach (var o in bots)
            {
                if (o == b || o.Team == b.Team || o.Pawn == null || o.Pawn.Hips == null || o.Pawn.State != PawnState.Active) continue;
                Vector3 rel = o.Pawn.Hips.position - me;
                rel.y = 0f;
                if (rel.sqrMagnitude < 6.25f) { t.NearS += dt; break; }
            }
        }

        void HumanSummary(float clock)
        {
            foreach (var kv in touches)
                log?.Line("human", clock).S("bot", kv.Key.Name).S("skill", kv.Key.Smart != null ? kv.Key.Smart.P.Skill ?? "?" : "?")
                    .S("style", kv.Key.Smart != null ? kv.Key.Smart.P.Style ?? "?" : "?")
                    .F("path_m", kv.Value.PathM, "0").F("turn_deg", kv.Value.TurnDeg, "0").F("spd_n", kv.Value.SpdN, "0.0")
                    .F("spd_sum", kv.Value.SpdSum, "0.0").F("spd_sq", kv.Value.SpdSq, "0.0").F("near_s", kv.Value.NearS, "0").F("still_wait", kv.Value.StillWait, "0").F("still_edge", kv.Value.StillEdge, "0").F("still_leap", kv.Value.StillLeap, "0").F("still_lost", kv.Value.StillLost, "0")
                    .I("steps", kv.Value.Steps).I("looks", kv.Value.Looks).I("hops", kv.Value.Hops).I("flees", kv.Value.Flees)
                    .F("still_s", kv.Value.StillS, "0").F("live_s", kv.Value.LiveS, "0").End();
            touches.Clear();
        }
    }
}
