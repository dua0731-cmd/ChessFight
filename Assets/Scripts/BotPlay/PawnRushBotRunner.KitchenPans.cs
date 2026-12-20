using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;
using KB = ChessFight.PawnRush.RoyalKitchenBuilder;
using KP = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.BotPlay
{
    // 왕궁 주방 (Mid_2-5_RoyalKitchen) ④ the pans: three pans 3.4 m wide (rim 0.6 m) fill the range's front strip (x 34.3 - 38,
    // z 77, 82.5, 88 at HobY); the saucier tosses them in turn, one every 1.6 s (pan 1, 3, 2): 0.5 s lifting and sizzling
    // (the warning), 0.7 s flicking - whoever is in it in its first quarter goes up 3.5 m (RoyalKitchenTimes.Pan). The way
    // map judged all three decks dead (no way out of a pan it could pose), so s9 (12-19) had bots stand inside pan 1 and 2
    // till the rescue (4 no_progress, 2 fall_loop), or walk the rail's top. What a person does: waits before a pan (in the
    // 1.7 m gaps between them, out of its reach) while it will lift before they are out of it, then hops over its rim, runs
    // across its bottom and hops out over the far rim; caught in one about to lift, out the nearer side at once
    // ("kitchen_pan_wait", "kitchen_pan_go", "kitchen_pan_out"). Acts on the strip whoever drives (the pans are no deck
    // of the map's). Off with -botNoKitchenPans.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoKitchenPans = Array.IndexOf(BotPlayConfig.Args, "-botNoKitchenPans") >= 0;
        const float PanReach = KP.PanD * .5f + .2f, PanV = 2.1f, PanRimOut = KP.PanD * .5f + .06f, PanHopTop = 1.8f, PanRimTop = .85f;

        sealed class PanRun
        {
            public int Pan = -1, Go = -1, Dir;   // Dir: the way out of the pan it is in (+1 on, -1 back)
            public float WaitAt = -1f, NextJump;
            public bool Waiting;
        }

        readonly Dictionary<Bot, PanRun> panRuns = new Dictionary<Bot, PanRun>();
        int panStarts;
        readonly Dictionary<int, Transform> kitchenBy = new Dictionary<int, Transform>();
        readonly Dictionary<int, object> kitchenSections = new Dictionary<int, object>();

        Transform KitchenIn(int si)
        {
            var s = round.Sections[si];
            if (kitchenBy.TryGetValue(si, out var t) && kitchenSections.TryGetValue(si, out var was) && ReferenceEquals(was, s)) return t;
            var k = s != null ? s.GetComponent<RoyalKitchenSection>() : null;
            // (the builder's frame: the "Kitchen" child 10 m under the section's root - RoyalKitchenBuilder.Build; s12/s13 had
            // this rule never act, judged in the root's frame)
            t = k != null ? (k.transform.Find(RoyalKitchenSection.ContentName + "/" + KB.KitchenName) ?? k.transform) : null;
            kitchenBy[si] = t;
            kitchenSections[si] = s;
            return t;
        }

        // Pan i still (not lifting, not flicking) all of [t0, t1].
        static bool PanStill(int i, double t0, double t1)
        {
            for (double t = t0; t <= t1 + 1e-4; t += .04)
                if (KP.Pan(i, t, out _) != 0) return false;
            return true;
        }

        bool KitchenPansStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoKitchenPans) return false;
            var frame = KitchenIn(b.Section);
            if (frame == null) { panRuns.Remove(b); return false; }
            var pawn = b.Pawn;
            var f = frame.InverseTransformPoint(pawn.Hips.position - Vector3.up * pawn.standHeight);
            int last = KP.PanZ.Length - 1;
            panRuns.TryGetValue(b, out var run);
            // (r12-s22 / s23: 12-14 rescues at the pans, each bot logging kitchen_pan_wait then _go again and again: a hop over
            // a rim lifts the feet past HobY + 0.45, the strip test dropped the bot's run in the air, the planner - which
            // judges the pans dead - took it back, and it landed short to wait and go once more. A bot already on the strip
            // stays on it in the air up to PanHopTop.)
            // (r13-s26: kitchen_pan_drop why=high on the ground too - a bot standing on a rim, 0.6 m up, lost its run there)
            float top = run == null ? .45f : pawn.Grounded ? PanRimTop : PanHopTop;
            bool strip = f.x > KB.RailX1 - .1f && f.x < KB.StripX1 + .1f && f.z > KP.PanZ[0] - 4f && f.z < KP.PanZ[last] + PanReach
                         && f.y > KB.HobY - .5f && f.y < KB.HobY + top;
            if (!strip)
            {
                // (r13-s25: still wait / go / wait at the pans - which bound a bot under way left by, logged)
                if (run != null && (run.Go >= 0 || run.Pan >= 0))
                    log.Line("kitchen_pan_drop", clock).S("bot", b.Name).I("pan", run.Pan >= 0 ? run.Pan : run.Go)
                       .S("why", f.x <= KB.RailX1 - .1f || f.x >= KB.StripX1 + .1f ? "x" : f.y <= KB.HobY - .5f ? "low" : f.y >= KB.HobY + top ? "high" : "z")
                       .F("dy", f.y - KB.HobY, "0.##").B("air", !pawn.Grounded).S("state", pawn.State.ToString()).End();
                panRuns.Remove(b);
                return false;
            }
            if (pawn.State != PawnState.Active) return false;
            if (run == null)
            {
                panRuns[b] = run = new PanRun();
                // (a new run: count them - a bot that keeps starting runs is losing them)
                panStarts++;
                log.Line("kitchen_pan_run", clock).S("bot", b.Name).F("z", f.z, "0.#").F("dy", f.y - KB.HobY, "0.##").End();
            }
            var north = frame.TransformDirection(Vector3.forward);
            if (!pawn.Grounded)
            {
                // (over a rim: on north)
                input = default;
                input.move = north * .6f;
                input.aim = north;
                return true;
            }
            double now = ObstacleClock.Now;
            // the pan it is in, or the next one ahead
            int i = -1;
            for (int k = 0; k <= last; k++)
                if (f.z < KP.PanZ[k] + PanReach) { i = k; break; }
            if (i < 0) return false;
            float z = KP.PanZ[i], dz = f.z - z;
            // (inside its rim's outer edge; s14: judged at 0.05 m inside the rim, a bot at the rim flipped between "in" and
            // "before" every frame - 1846 go / 1674 out lines - and never hopped out: 9 of 12 rescues in pan 1)
            bool inside = Mathf.Abs(dz) < PanRimOut + .05f;
            float margin = .1f + .05f * (b.Index % 3);
            if (inside)
            {
                // in it: one way out chosen as it comes in (on through if it stays still till the far rim, else back the
                // nearer way), turned back only while short of its middle once it starts to lift
                if (run.Pan != i) { run.Pan = i; run.Dir = 0; }
                if (run.Dir == 0)
                {
                    float tFar = (z + PanReach - f.z) / PanV + .5f;
                    run.Dir = (run.Go == i && dz < -1f) || PanStill(i, now, now + tFar + margin) ? 1 : dz > 0f ? 1 : -1;
                    if (run.Dir < 0) log.Line("kitchen_pan_out", clock).S("bot", b.Name).I("pan", i).F("dz", dz, "0.##").I("state", KP.Pan(i, now, out _)).End();
                }
                else if (run.Dir > 0 && dz < -.4f && KP.Pan(i, now, out _) == 1)
                {
                    run.Dir = -1;
                    log.Line("kitchen_pan_out", clock).S("bot", b.Name).I("pan", i).F("dz", dz, "0.##").I("state", 1).End();
                }
                run.Go = -1;
                PanWalk(frame, f, run, run.Dir > 0 ? z + PanRimOut + 1.1f : z - PanRimOut - 1.1f, z, clock, ref input);
                return true;
            }
            run.Pan = -1;
            run.Dir = 0;
            if (dz > 0f)
            {
                // (out over its far rim, not yet out of its reach: on)
                PanWalk(frame, f, run, z + PanRimOut + 1.1f, z, clock, ref input);
                return true;
            }
            if (run.Go == i)
            {
                // (set off for it: on to its rim and over)
                PanWalk(frame, f, run, z + PanRimOut + 1.1f, z, clock, ref input);
                return true;
            }
            // before it: go if it stays still from the rim in to the far rim out
            float tIn = Mathf.Max(0f, z - PanReach - f.z) / PanV, tOut = (z + PanReach - f.z) / PanV + .6f;
            if (dz < 0f && PanStill(i, now + tIn - margin, now + tOut + margin))
            {
                run.Go = i;
                log.Line("kitchen_pan_go", clock).S("bot", b.Name).I("pan", i).F("waited", run.Waiting ? clock - run.WaitAt : 0f, "0.#").End();
                run.Waiting = false;
                PanWalk(frame, f, run, z + PanRimOut + 1.1f, z, clock, ref input);
                return true;
            }
            if (!run.Waiting)
            {
                run.Waiting = true;
                run.WaitAt = clock;
                log.Line("kitchen_pan_wait", clock).S("bot", b.Name).I("pan", i).I("state", KP.Pan(i, now, out _)).F("z", f.z, "0.#").End();
            }
            // (in the gap before it, out of its reach - and of the last one's)
            float waitZ = i == 0 ? z - PanReach - 1f : (KP.PanZ[i - 1] + z) * .5f;
            var d = new Vector3(KP.PanX + (b.Index % 3 - 1) * .5f, f.y, waitZ) - f;
            d.y = 0f;
            input = default;
            input.aim = north;
            if (d.magnitude > .2f) input.move = frame.TransformDirection(d.normalized) * Mathf.Clamp(d.magnitude / .6f, .35f, 1f);
            return true;
        }

        // Along the strip's middle to z `to`, a hop over a rim met on the way (pan `i` at z `pz`).
        void PanWalk(Transform frame, Vector3 f, PanRun run, float to, float pz, float clock, ref PawnInput input)
        {
            float dir = Mathf.Sign(to - f.z);
            var want = new Vector3(KP.PanX - f.x, 0f, dir * 1f);
            input = default;
            input.move = frame.TransformDirection(want.normalized) * .75f;
            input.aim = frame.TransformDirection(new Vector3(0f, 0f, dir));
            // the rim ahead: from outside its outer edge (PanRimOut from the middle), from inside its inner one (0.12 m less)
            bool outside = Mathf.Abs(f.z - pz) > PanRimOut;
            float rim = outside ? pz - dir * PanRimOut : pz + dir * (PanRimOut - .12f);
            float ahead = (rim - f.z) * dir;
            if (ahead > (outside ? .15f : -.05f) && ahead < .7f && clock >= run.NextJump)
            {
                input.jump = true;
                run.NextJump = clock + .6f;
            }
        }
    }
}
