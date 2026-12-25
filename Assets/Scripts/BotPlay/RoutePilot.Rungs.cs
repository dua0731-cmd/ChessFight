using System;
using ChessFight.RagdollLab;
using UnityEngine;
using Face = ChessFight.BotPlay.RouteCourse.Face;

namespace ChessFight.BotPlay
{
    // Up a wall, a ladder or a rack in a crowd, as people go up one: in the lane where it is its turn the soonest, one close under
    // the other (RoutePilot.Faces.cs, and what a device of its own knows: the portrait gallery's ladder to the bridge, the climb in
    // its picture store).
    public sealed partial class RoutePilot
    {
        const float RungGap = .95f, RungLeap = 2.1f;  // m under the one before it that it keeps, from which it may jump up behind them
        int rungLane = -1;
        double rungAsk, rungLine = -1;                // (rungLine: -botRouteWhy)

        // To the lane it is up the soonest by, and hold of it when nobody is in the hands' reach there. `wait`: where one stands
        // meanwhile who is so many-th in a lane's line; `open`: it can be gone up now.
        void ToRungs(ref PawnInput input, RagdollPawn pawn, Face f, Func<int, int, Vector3> wait, bool open, double T, ref bool jumped)
        {
            if (rungLane < 0 || T >= rungAsk)
            {
                rungAsk = T + .35;
                float least = float.MaxValue;
                int best = 0;
                for (int k = 0; k < f.Lanes.Length; k++)
                {
                    float cost = Flat(f.At(k, 0f) - hips).magnitude / 2.6f + 1.3f * world.Walls.Line(f.At(k, 0f), this, T) + (WallTurns.Free(f.At(k, 0f), pawn) ? 0f : .6f) - (k == rungLane ? .7f : 0f);
                    if (cost < least) { least = cost; best = k; }
                }
                if (best != rungLane) faceFrom = -1;
                rungLane = best;
            }
            var hold = f.At(rungLane, 0f);
            var q = Flat(hold - hips);
            // (no place in line without the breath for it: whoever has it goes first)
            bool rested = pawn.Stamina >= f.Breath;
            int before = rested ? world.Walls.Ask(this, hold, f.Into, q.magnitude, T) : world.Walls.Line(hold, this, T);
            if (RouteCourse.Explain && T > rungLine && q.magnitude < 3f)
            {
                rungLine = T + 1.0;
                world.Line("route_rungs")?.S("bot", name).I("lane", rungLane).I("before", before).B("rested", rested).B("open", open).F("sta", pawn.Stamina, "0.##").F("need", f.Breath, "0.##").F("d", q.magnitude, "0.##").S("near", WallTurns.Who(hold, pawn, course.Origin)).End();
            }
            if (before > 0 || !rested)
            {
                Waiting = true;
                loose = before > 1;
                faceFrom = -1;
                var at = course.Origin + wait(rungLane, Mathf.Max(1, before));
                at.y = hips.y;
                StandBy(ref input, at, f.Into, 2.5f, .4f);
                return;
            }
            float along = Vector3.Dot(q, f.Into), aside = (q - f.Into * along).magnitude;
            if (!open || !world.Walls.Free(this, hold, pawn, T))
            {
                // (whoever is before it is not a body's length up yet: right behind them)
                Waiting |= !open;
                faceFrom = -1;
                GoTo(ref input, f.At(rungLane, .5f), 2.5f);
                input.aim = f.Into;
                return;
            }
            if (!OnToFace(ref input, pawn, f, hold, along, aside, T, ref jumped)) { rungLane = -1; faceFrom = -1; }
        }

        // Up it, no nearer to the one before it than a body's length.
        void Behind(ref PawnInput input, RagdollPawn pawn, Face f, double T)
        {
            float over = Above(pawn);
            if (!pawn.ToppingOut && over < RungGap) { HangOn(ref input, f, T); return; }
            if (over < RungLeap) faceLunge = Math.Max(faceLunge, T + .1);
            UpFace(ref input, pawn, f, T);
        }

        void HangOn(ref PawnInput input, Face f, double T)
        {
            if (!faceHeld) { faceHeld = true; faceLunge = T + .3; Walls++; }
            faceSeen = T;
            input.grab = true;
            input.aim = f.Into;
            input.move = Vector3.zero;
        }

        // m up to the next one right over it (99: nobody).
        float Above(RagdollPawn pawn)
        {
            float least = 99f;
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == pawn || o.Hips == null) continue;
                var q = o.Hips.position - hips;
                if (q.y > .2f && q.y < least && q.x * q.x + q.z * q.z < .75f * .75f) least = q.y;
            }
            return least;
        }
    }
}
