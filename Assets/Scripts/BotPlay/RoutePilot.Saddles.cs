using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using K = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.BotPlay
{
    // Over the stables' bridge (BuckingKnights) by its own measures: five rows, in each the only way is over a knight's back - up
    // a block of two steps a third of a metre deep and down behind it. The records there are mostly tries: of 1800 jumps in four
    // matches half ended beside the block or against the knight's side, while one from right before a step takes in six of seven
    // (12-24). So: before the block's middle, a jump for each step, over the back and on to the next. Which knight throws nobody
    // knows till one has been sat on: the first two bots try one each, the others see it from behind.
    public sealed partial class RoutePilot
    {
        const float Straw = B.TowerY + B.KnFloorH;
        const float StepFrom = 1.9f;                   // m east of a row's middle where nothing stands: from there to the block
        const double TryFor = 7.0;                     // s one has to try a knight
        const double RowFor = 45.0, OffFor = 8.0;      // s without getting on, and how long somebody else has it then
        int rowAt = -1;
        double rowFrom, hopNext;

        void LeaveStalls(double off = 0.0)
        {
            if (device != Device.Bridge) return;
            var s = course.Bridge;
            for (int i = 0; i < s.Tries.Length; i++) if (s.Tries[i] == this) s.Tries[i] = null;
            rowAt = -1;
            Release(Device.Bridge, off);
        }

        // True: nothing else steers now.
        bool Stalls(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var s = course.Bridge;
            if (s == null) return false;
            var p = hips - course.Origin;
            float h = p.y - course.Book.Stand - Straw;     // over the straw the knights stand on
            int last = K.RowsX.Length - 1;
            if (p.x > B.KnStrawX1 + B.KnStoneD + .7f || p.x < K.RowsX[last] - .75f || p.z < B.BridgeZ0 + .1f || p.z > B.BridgeZ1 - .1f || h < -1.1f || h > 7f)
            {
                LeaveStalls();
                return false;
            }
            if (!Engage(Device.Bridge, T, "출정 나이트 넘기")) return false;
            int row = 0;
            while (row < last && p.x < K.RowsX[row] - (h > 1.1f ? .62f : .5f)) row++;
            if (rowAt != row)
            {
                world.Line("route_saddle")?.S("bot", name).I("row", row).I("from", rowAt).F("s", rowAt < 0 ? 0f : (float)(T - rowFrom), "0.#").I("calm", s.Calm(row)).V("pos", p).End();
                rowAt = row;
                rowFrom = T;
            }
            if (T - rowFrom > RowFor) { LeaveStalls(OffFor); return false; }
            float x = p.x - K.RowsX[row];
            var west = Vector3.left;
            // up on to the stalls first: the deck, a stone step, the straw
            if (h < -.2f)
            {
                float edge = h < -.6f ? B.KnStrawX1 + B.KnStoneD : B.KnStrawX1;
                if (!ground) { Move(ref input, west * WayMap.RunTop, false); return true; }
                if (p.x - edge < .34f && T > hopNext) Spring(ref input, west, T, ref jumped);
                else GoTo(ref input, course.Origin + new Vector3(edge + .2f, p.y, Mathf.Clamp(p.z, 95.8f, 102.2f)), WayMap.RunTop);
                return true;
            }
            int lane = Pick(s, row, p, h, T);
            float mid = K.LanesZ[lane < 0 ? p.z < 99f ? 0 : 1 : lane], dz = mid - p.z;
            if (!ground)
            {
                // (thrown back, it flies as the knight has it; else on over the step)
                Move(ref input, new Vector3(-WayMap.RunTop, 0f, Mathf.Abs(dz) > .4f && Mathf.Abs(dz) < 1.2f ? dz * 1.5f : 0f), h > 1f);
                return true;
            }
            if (h > 1.1f)
            {
                // on a back: over it and down
                Move(ref input, new Vector3(-WayMap.SprintTop, 0f, Mathf.Clamp(dz, -.5f, .5f)), true);
                return true;
            }
            if (h > .3f)
            {
                // on the block: right before its next step, and up
                float face = h > .75f ? B.KnBackX1 : B.KnWoodMidX;
                if (x < face + .33f && T > hopNext) Spring(ref input, west + new Vector3(0f, 0f, Mathf.Clamp(dz, -.3f, .3f)), T, ref jumped);
                else GoTo(ref input, course.Origin + new Vector3(K.RowsX[row] + face + .2f, p.y, p.z + Mathf.Clamp(dz, -.2f, .2f)), 1.6f);
                return true;
            }
            if (lane < 0 || Taken(row, lane, p))
            {
                // (behind it, beside the middle where a thrown one comes down)
                int before = 0;
                foreach (var o in RagdollPawn.All)
                {
                    if (o == null || o == me || o.Hips == null) continue;
                    var q = o.Hips.position - course.Origin;
                    if (Mathf.Abs(q.z - mid) < 1.8f && q.x - K.RowsX[row] > 1.3f && q.x < p.x - .02f && q.y - course.Book.Stand - Straw < .3f) before++;
                }
                var at = course.Origin + new Vector3(K.RowsX[row] + Mathf.Min(3.4f, 2f + .5f * (before / 2)), p.y, mid + ((before & 1) == 0 ? -.75f : .75f));
                Waiting = true;
                if (Flat(at - hips).magnitude < .15f) input.aim = west;
                else GoTo(ref input, at, 2.2f);
                return true;
            }
            if (Mathf.Abs(dz) > .45f)
            {
                // to the lane where nothing stands: out from beside the knight first, then across
                var to = x < 1.65f || x > 2.2f && Mathf.Abs(dz) > 1.5f ? new Vector3(K.RowsX[row] + StepFrom, p.y, x < 1.3f ? p.z : p.z + Mathf.Clamp(dz, -.1f, .1f)) : new Vector3(K.RowsX[row] + StepFrom, p.y, mid);
                GoTo(ref input, course.Origin + to, WayMap.RunTop);
                return true;
            }
            // on to the block
            float into = -vel.x;
            if (T > hopNext && (x < 1.52f || x < 1.8f && into > 1.7f)) { Spring(ref input, west, T, ref jumped); return true; }
            Move(ref input, new Vector3(-WayMap.RunTop, 0f, Mathf.Clamp(dz * 3f, -1f, 1f)), false);
            return true;
        }

        void Spring(ref PawnInput input, Vector3 way, double T, ref bool jumped)
        {
            input.jump = true;
            jumped = true;
            hopNext = T + .3;
            Leaps++;
            Move(ref input, way * WayMap.RunTop, false);
        }

        // The lane it crosses that row in; -1: others are finding out.
        int Pick(RouteCourse.Stalls s, int row, Vector3 p, float h, double T)
        {
            int calm = s.Calm(row), near = p.z < (K.LanesZ[0] + K.LanesZ[1]) * .5f ? 0 : 1;
            if (h > .3f) return near;                  // (up there already)
            if (calm >= 0) return calm;
            for (int i = 0; i < 2; i++)
            {
                int k = row * 2 + (i == 0 ? near : 1 - near);
                var who = s.Tries[k];
                if (who == this) { if (T - s.TriedAt[k] > TryFor) { s.TriedAt[k] = T; } return k & 1; }
            }
            for (int i = 0; i < 2; i++)
            {
                int k = row * 2 + (i == 0 ? near : 1 - near);
                var who = s.Tries[k];
                if (who != null && who.device == Device.Bridge && who.rowAt == row && T - s.TriedAt[k] < TryFor && T >= s.TriedAt[k]) continue;
                s.Tries[k] = this;
                s.TriedAt[k] = T;
                return k & 1;
            }
            return -1;
        }

        // Is somebody on that knight or its block?
        bool Taken(int row, int lane, Vector3 p)
        {
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var q = o.Hips.position - course.Origin;
                float x = q.x - K.RowsX[row];
                if (x < -.4f || x > 1.4f || Mathf.Abs(q.z - K.LanesZ[lane]) > 1.1f) continue;
                float h = q.y - course.Book.Stand - Straw;
                if (h > .25f && h < 2.6f || x < p.x - K.RowsX[row] - .1f && x < 1.3f) return true;
            }
            return false;
        }
    }
}
