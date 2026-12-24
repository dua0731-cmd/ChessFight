using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.FlagDrillYardBuilder;
using F = ChessFight.PawnRush.FlagDrillYardTimes;

namespace ChessFight.BotPlay
{
    // Through the drill yard's sabre arches (RouteCourse.Arches.cs): the first at a row nobody has tried stands in the nearer of its
    // two arches till it shows what it is, the others wait a step behind; then all go by the one that lets through. Whoever is
    // held waits till the sabres before him go up.
    public sealed partial class RoutePilot
    {
        const float ArchesFrom = 106.9f;              // z on the stand's forecourt from which it goes by the rows
        const float ArchHalf = F.RowD * .5f, ArchPast = ArchHalf + .12f, ArchesTo = 1.9f;   // m behind the last row (pieces that begin in it lead back)
        const double ArchesFor = 80.0, ArchesOff = 8.0;

        void LeaveArches(double off = 0.0)
        {
            if (device != Device.Arches) return;
            course.Arches.Tries.Leave(this);
            Release(Device.Arches, off);
        }

        // True: nothing else steers now.
        bool Arches(ref PawnInput input, double T)
        {
            var s = course.Arches;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            var rows = F.ArchRowsZ;
            int row = 0;
            while (row < rows.Length && p.z > rows[row] + (row == rows.Length - 1 ? ArchesTo : ArchPast)) row++;
            if (row == rows.Length || p.z < ArchesFrom || Mathf.Abs(p.x) > B.AisleX + .4f || feet < B.StandY - .6f || feet > B.StandY + 1.6f) { LeaveArches(); return false; }
            if (!Engage(Device.Arches, T, "사브르 문 지나기")) return false;
            if (T - deviceFrom > ArchesFor) { LeaveArches(ArchesOff); return false; }
            float front = rows[row] - ArchHalf, strip = row > 0 ? rows[row - 1] + ArchHalf : ArchesFrom;
            int open = s.Open(row), here = -1;
            for (int lane = 0; lane < F.ArchX.Length; lane++)
                if (Mathf.Abs(p.x - F.ArchX[lane]) < F.ArchW * .5f && p.z > front - .1f && p.z < front + F.RowD + .1f) here = lane;
            int to = open;
            if (open < 0)
            {
                // nobody knows yet: the first one goes and sees
                if (s.Tries.Open(row, 0, this, T))
                {
                    s.Tries.Take(row, 0, this, T);
                    int lane = here >= 0 ? here : Mathf.Abs(p.x) > .8f ? (p.x < F.ArchX[0] * .5f + F.ArchX[1] * .5f ? 0 : 1) : seed & 1;
                    var middle = new Vector3(F.ArchX[lane], p.y, rows[row]);
                    if (here != lane && Mathf.Abs(p.x - middle.x) > .5f) middle.z = front - .5f;
                    Waiting = Flat(middle - p).magnitude < .15f;
                    if (Waiting) input.aim = Vector3.forward;
                    else GoTo(ref input, course.Origin + middle, WayMap.SprintTop);
                    return true;
                }
                // (a step behind it, between the two, so that either way is short)
                var wait = new Vector3(Mathf.Clamp(p.x, -1.6f, 1.6f), p.y, Mathf.Max(front - 1.1f, strip + .35f));
                Waiting = true;
                if (Flat(wait - p).magnitude > .3f) GoTo(ref input, course.Origin + Spaced(wait), WayMap.RunTop);
                else input.aim = Vector3.forward;
                return true;
            }
            if (here >= 0 && here != open)
            {
                // in the one that holds: out the way it came, as soon as that is open
                Waiting = true;
                input.aim = Vector3.back;
                input.move = Vector3.back * .7f;
                return true;
            }
            float x = p.z > rows[row] + ArchHalf ? p.x : F.ArchX[open], dx = x - p.x;
            var next = Mathf.Abs(dx) < .5f ? new Vector3(x, p.y, rows[row] + 2.5f)
                     : row > 0 && p.z < strip + .3f && Mathf.Abs(p.x) > 1.6f ? new Vector3(p.x + Mathf.Sign(dx) * .2f, p.y, strip + 1.2f)
                     : new Vector3(x, p.y, front - .45f);
            Move(ref input, Flat(next - p).normalized * WayMap.SprintTop, breath > .3f);
            return true;
        }
    }
}
