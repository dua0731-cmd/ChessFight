using System;
using ChessFight.RagdollLab;
using UnityEngine;
using Stacks = ChessFight.BotPlay.RouteCourse.Rows;

namespace ChessFight.BotPlay
{
    // Through the sorting yard's storage rows (RouteCourse.Rows.cs): along the row to the gap it can be through first, a run-up as
    // that comes open, and through with a jump-dive if there is the room behind it, at a sprint if not.
    public sealed partial class RoutePilot
    {
        const float RowWait = 2.7f, RowBehind = .8f;  // m before the row's middle: where one waits; the two behind
        const float RowAlign = .3f, RowLean = .5f;    // m off its line that it may be when it goes in; as much of a slant for a dive
        const double RowRun = .5, RowIdle = 2.0;      // s its run-up takes; till the gap comes, from which it has time for the others
        const double RowsFor = 60.0, RowsOff = 8.0;
        int rowGap = -1, rowOf;
        double rowHop;

        void LeaveRows(double off = 0.0)
        {
            if (device != Device.Rows) return;
            course.Stacks.Leave(this);
            rowGap = -1;
            Release(Device.Rows, off);
        }

        void TellRow(string what, int r, Vector3 p, double T) =>
            world.Line("route_row")?.S("bot", name).S("what", what).I("line", r).F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End();

        // True: nothing else steers now.
        bool OnRows(ref PawnInput input, double T, double gap, ref bool dived, ref bool jumped)
        {
            var s = course.Stacks;
            if (s == null) return false;
            bool at = device == Device.Rows;
            if (at && bounding && Hopping(ref input, T, gap, ref dived, ref jumped)) return true;
            var p = hips - course.Origin;
            int r = s.Before(p, p.y - course.Book.Stand, at ? 1.4f : .35f);
            if (r < 0)
            {
                if (at) { TellRow(p.z > s.Z(rowOf) ? "past" : "off", rowOf, p, T); LeaveRows(); }
                return false;
            }
            if (!at && bounding || !Engage(Device.Rows, T, "짐 더미 틈으로 달려가기")) return false;
            if (T - deviceFrom > RowsFor) { LeaveRows(RowsOff); return false; }
            rowOf = r;
            float left = s.Z(r) - p.z;
            // (the chest's wave: over it, wherever it is)
            float wave = s.Wave(p, T);
            if (ground && wave < .2f) { input.jump = jumped = true; Leaps++; }
            if (left < Stacks.Front - .35f)
            {
                // in it: on and out, by the gap's own middle
                float off = s.Middle(r, p.x, T) - p.x;
                Move(ref input, new Vector3(Mathf.Clamp(off * 3f, -1.8f, 1.8f), 0f, 3.4f), true);
                return true;
            }
            if (!s.Next(r, p, T, this, rowGap, out int one, out int place, out float x, out double from, out double till))
            {
                Waiting = true;
                StandBy(ref input, course.Origin + new Vector3(p.x, p.y, s.Z(r) - RowWait - RowBehind), Vector3.forward, 2f);
                return true;
            }
            if (one != rowGap) s.Leave(this);
            rowGap = one;
            s.Take(one, place, this, T);
            float run = left - Stacks.Front, side = x - p.x;
            if (T + Math.Max(RowRun * Mathf.Clamp01(run / 1.4f), run / WayMap.SprintTop) < from)
            {
                // not open yet: to its place before it
                var wait = new Vector3(x, p.y, s.Z(r) - RowWait - RowBehind * (place / 2));
                float d = Flat(wait - p).magnitude;
                Waiting = d < .5f;
                loose = from - T > RowIdle;
                StandBy(ref input, course.Origin + wait, Vector3.forward, WayMap.SprintTop, .35f);
                return true;
            }
            // open by the time it is there: at it, straight on from before the gap
            var way = Mathf.Abs(side) < RowAlign ? new Vector3(side * 1.5f, 0f, 1f) : new Vector3(side, 0f, Mathf.Max(.02f, run));
            if (run < .1f && Mathf.Abs(side) >= RowAlign) way = new Vector3(side, 0f, 0f);
            Move(ref input, way.normalized * WayMap.SprintTop, true);
            if (wave < .5f || T < rowHop || NoHops || !ground || exhausted || breath < HopBreath || !RouteCourse.Room()) return true;
            rowHop = T + .06;
            float v = Mathf.Min(3.7f, Flat(vel).magnitude);
            var to = Flat(new Vector3(x, 0f, s.Z(r) + .4f) - new Vector3(p.x, 0f, p.z));
            if (v < HopFrom || Mathf.Abs(to.x) > to.z * RowLean || till - T < .5) return true;
            var fly = to.normalized;
            float along = Mathf.Min(3.7f, Vector3.Dot(Flat(vel), fly));
            if (along < v * HopTurn || !HopFlies(fly, along, false, T, false, out var end, out _, out _)) return true;
            float len = Flat(end - hips).magnitude;
            if (!HopFree(fly, len, true, T)) return true;
            TellRow("dive", r, p, T);
            HopGo(ref input, fly, end, false, T, ref dived, ref jumped);
            return true;
        }
    }
}
