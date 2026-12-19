using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;
using RB = ChessFight.PawnRush.RookRampartBuilder;
using RT = ChessFight.PawnRush.RookRampartTimes;

namespace ChessFight.BotPlay
{
    // 룩 성벽길 ② the murder holes: the walk over the outer gate is 5 x 3 trapdoors of 3 m (x 0 - 15, z 18 - 27, at W1); a lid
    // rattles 0.5 s (the warning, orange rim), lies open 1.5 s and is shut 3.6 s of every 5.6 s, the light squares (i + j
    // even) in the first half of the cycle, the dark ones in the second (RookRampartTimes.Trapdoor). s5 (12-19): 75 falls in
    // 12 bots, 6 rescues - the way map had no danger there and its walks went straight over the lids. Two squares side by
    // side in a column are of the two colours, so one of them is always shut: a person walks east along the line between
    // rows 0 and 1, stepping onto the next column's square (of either row) when it will stay shut till they are across it,
    // and else stands on whichever square of its column stays shut the longest (the far row 2 lies along the wall's drop:
    // never). "rampart_holes_*" lines. Off with -botNoRampartTower.
    public sealed partial class PawnRushBotRunner
    {
        const float HoleV = 2.9f, HoleIn = .75f;   // the walk's speed over them; how far into a row's square it walks

        sealed class HolesRun
        {
            public int Col = -2, Steps, Waits, Backs;
            public bool Waiting;
            public float Since, WaitAt;
        }

        readonly Dictionary<Bot, HolesRun> holesRuns = new Dictionary<Bot, HolesRun>();

        // Square (i, j) shut all of [t0, t1] (off the grid: the walk's stone).
        static bool HoleShut(int i, int j, double t0, double t1)
        {
            if (i < 0 || i >= RB.HolesX || j < 0 || j >= RB.HolesZ) return true;
            for (double t = t0; t <= t1 + 1e-4; t += .04)
                if (RT.Trapdoor(i, j, t) != 0) return false;
            return true;
        }

        // Seconds from `now` square (i, j) stays shut (up to `cap`).
        static float HoleShutFor(int i, int j, double now, float cap)
        {
            if (i < 0 || i >= RB.HolesX) return cap;
            for (float t = 0f; t < cap; t += .04f)
                if (RT.Trapdoor(i, j, now + t) != 0) return t;
            return cap;
        }

        static float HoleRowZ(int j) => RB.HolesZ0 + RB.Hole + (j == 0 ? -HoleIn : HoleIn);

        void HolesEnd(Bot b, float clock, string why)
        {
            if (!holesRuns.TryGetValue(b, out var run)) return;
            holesRuns.Remove(b);
            log.Line("rampart_holes_end", clock).S("bot", b.Name).S("why", why).I("steps", run.Steps).I("waits", run.Waits).I("backs", run.Backs)
               .F("secs", clock - run.Since, "0.#").End();
        }

        bool RampartHolesStep(Bot b, Transform frame, float clock, ref PawnInput input)
        {
            var pawn = b.Pawn;
            var feet = frame.InverseTransformPoint(pawn.Hips.position - Vector3.up * pawn.standHeight);
            float x0 = RB.GateX0, x1 = RB.GateX0 + RB.HolesX * RB.Hole, z0 = RB.HolesZ0, z1 = z0 + RB.HolesZ * RB.Hole;
            bool on = feet.x > x0 - 3.5f && feet.x < x1 + .35f && feet.z > z0 - .5f && feet.z < z1 + .4f && feet.y > RB.W1 - .8f && feet.y < RB.W1 + 1.8f;
            if (!on)
            {
                HolesEnd(b, clock, feet.x >= x1 + .35f ? "across" : "away");
                return false;
            }
            if (pawn.State != PawnState.Active || !pawn.Grounded) return false;
            if (!holesRuns.TryGetValue(b, out var run))
            {
                holesRuns[b] = run = new HolesRun { Since = clock };
                log.Line("rampart_holes_in", clock).S("bot", b.Name).V("at", feet).End();
            }
            double now = ObstacleClock.Now;
            int i = feet.x < x0 ? -1 : Mathf.Min(RB.HolesX - 1, (int)((feet.x - x0) / RB.Hole));
            int jc = Mathf.Clamp((int)((feet.z - z0) / RB.Hole), 0, RB.HolesZ - 1);
            float margin = .1f + .04f * (b.Index % 3);
            // on: the next column's square of the row it is in, else of the other row, if it stays shut till it is across it
            // (and the square it goes along to its edge stays shut till then)
            float edge = x0 + (i + 1) * RB.Hole;
            for (int pass = 0; pass < 2; pass++)
            {
                int row = pass == 0 ? (jc == 0 ? 0 : 1) : (jc == 0 ? 1 : 0);
                float zr = HoleRowZ(row);
                float tA = (Mathf.Max(0f, edge - feet.x) + Mathf.Abs(zr - feet.z) * .7f) / HoleV;
                if (i >= 0 && !HoleShut(i, row, now, now + tA + margin)) continue;
                if (i + 1 < RB.HolesX && !HoleShut(i + 1, row, now + tA - margin - .1f, now + tA + RB.Hole / HoleV + margin)) continue;
                if (run.Col != i)
                {
                    run.Col = i;
                    run.Steps++;
                    log.Line("rampart_holes_step", clock).S("bot", b.Name).I("col", i + 1).I("row", row).F("waited", run.Waiting ? clock - run.WaitAt : 0f, "0.#").End();
                }
                run.Waiting = false;
                var to = new Vector3(Mathf.Min(x1 + 1.2f, edge + RB.Hole + .4f), feet.y, zr);
                MoveLocal(frame, feet, to, .2f, true, ref input);
                return true;
            }
            // not yet: on the square of its column that stays shut the longest (before the gate: on the stone, at the line)
            if (!run.Waiting) { run.Waiting = true; run.Waits++; run.WaitAt = clock; }
            if (i < 0)
            {
                MoveLocal(frame, feet, new Vector3(x0 - .9f, feet.y, HoleRowZ(0) + HoleIn), .5f, false, ref input);
                return true;
            }
            float s0 = HoleShutFor(i, 0, now, 3f), s1 = HoleShutFor(i, 1, now, 3f);
            int stay = s0 >= s1 ? 0 : 1;
            if (Mathf.Max(s0, s1) < .45f)
            {
                // (neither: back onto the column behind it)
                run.Backs++;
                float sb0 = HoleShutFor(i - 1, 0, now, 3f), sb1 = HoleShutFor(i - 1, 1, now, 3f);
                MoveLocal(frame, feet, new Vector3(x0 + (i - .5f) * RB.Hole, feet.y, HoleRowZ(sb0 >= sb1 ? 0 : 1)), .2f, true, ref input);
                return true;
            }
            float lo = x0 + i * RB.Hole + .55f, hi = edge - .55f;
            MoveLocal(frame, feet, new Vector3(Mathf.Clamp(feet.x, lo, hi), feet.y, HoleRowZ(stay)), .4f, false, ref input);
            return true;
        }

        // A walk (in `frame`) toward `to`: slow within `slowIn` m, no jump.
        static void MoveLocal(Transform frame, Vector3 feet, Vector3 to, float slowIn, bool sprint, ref PawnInput input)
        {
            var d = to - feet;
            d.y = 0f;
            float dist = d.magnitude;
            input = default;
            if (dist > .1f)
            {
                var dir = d / dist;
                input.move = frame.TransformDirection(dir) * Mathf.Clamp(dist / Mathf.Max(.1f, slowIn), .35f, 1f);
                input.aim = frame.TransformDirection(dir);
                input.sprint = sprint && dist > slowIn;
            }
            else input.aim = frame.TransformDirection(Vector3.right);
        }
    }
}
