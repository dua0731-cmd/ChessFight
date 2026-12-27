using ChessFight.RagdollLab;
using UnityEngine;
using Go = ChessFight.BotPlay.MovingFloor.Go;

namespace ChessFight.BotPlay
{
    // Over a floor that moves by a clock (RouteCourse.Floors.cs): several times a second it asks the reckoned floor what is best
    // from the very place it is at, at the speed it goes with and with the others where they are (MovingFloor.Next) - to wait where
    // there is room, to run along a blade that is just closing, to leap over to the next one. So a shove costs it a second or a
    // fall, and not the moment its piece was made for. While there is nothing to go for yet it has time for the others.
    public sealed partial class RoutePilot
    {
        const double FloorLook = .1, FloorFor = 90.0, FloorOff = 6.0;
        const float FloorIdle = 1.6f, FloorWary = .35f, FloorNear = 1.9f, FloorOwn = 8f;
        readonly MovingFloor.Other[] floorOthers = new MovingFloor.Other[11];
        Go floorGo;
        int floorWay = -1;
        float floorFar, floorSpare, floorHigh;
        double floorNext, floorLeapt = double.NegativeInfinity, floorLands;
        Vector3 floorDir, floorTo;
        bool floorDoomed;
        System.Func<int, float> floorLane;
        MovingFloor floorIs;

        void LeaveFloor(double off = 0.0)
        {
            if (device != Device.Floor) return;
            floorWay = -1;
            floorNext = 0;
            floorLeapt = double.NegativeInfinity;
            Release(Device.Floor, off);
        }

        // The seconds that those in the lane of a dive that way are worth: one of its own side goes down with it, somebody lying there
        // stops it, and one of the others whom it dares to dive at is all the better. No more than that: with its own side waiting
        // before it on a board about to be lifted, a bot that would not dive for them was thrown off with them (12-25).
        float FloorLane(int way)
        {
            MovingFloor.Way(way, out float dx, out float dz);
            floorIs.Turn(ref dx, ref dz, true);
            var self = Me;
            float sum = 0f;
            foreach (var b in world.Bots)
            {
                if (b == self || b.Pawn == null || b.Pawn.Hips == null || !RunsOver(hips, new Vector3(dx, 0f, dz), MovingFloor.ThrowEnds, true, b.Pawn)) continue;
                bool own = self == null || b.Team == self.Team;
                sum += own ? FloorOwn : b.Pawn.State == PawnState.Active && self.Dares(b) ? 0f : FloorOwn * .5f;
            }
            return sum;
        }

        void TellFloor(string what, Vector3 p, double T) =>
            world.Line("route_floor")?.S("bot", name).S("what", what).S("go", floorGo.ToString()).I("way", floorWay).F("s", (float)(T - deviceFrom), "0.#").B("tired", exhausted).V("pos", p).End();

        // True: nothing else steers now.
        bool OnFloor(ref PawnInput input, RagdollPawn pawn, double T, double gap, ref bool dived, ref bool jumped)
        {
            bool at = device == Device.Floor;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            var f = course.FloorAt(p, feet);
            float fx = p.x, fz = p.z;                 // (in its own frame)
            f?.From(p.x, p.z, out fx, out fz);
            bool over = f != null && f.Over(fx, fz);
            if (f == null || over || pawn.Climbing || pawn.ToppingOut)
            {
                if (at) { TellFloor(over ? "over" : f == null ? feet < floorHigh - .7f ? "fell" : "off" : "climbs", p, T); LeaveFloor(); }
                return false;
            }
            floorHigh = f.HeightAt(fx, fz);
            floorIs = f;
            if (at && bounding && Hopping(ref input, T, gap, ref dived, ref jumped)) return true;
            if (!at && bounding || !Engage(Device.Floor, T, f.Name)) return false;
            if (T - deviceFrom > FloorFor) { LeaveFloor(FloorOff); return false; }
            f.Carry(T, fx, fz, out float cx, out float cz);
            f.Turn(ref cx, ref cz, true);
            if (!ground)
            {
                // to where the leap was meant to come down; over a gap it runs across as it went
                Waiting = false;
                if (T < floorLands + .3) Move(ref input, Flat(floorTo - p) / Mathf.Max(.12f, (float)(floorLands - T)), true);
                else Move(ref input, floorDir * 3.6f, true);
                if (floorDir.sqrMagnitude > .1f) input.aim = floorDir;
                return true;
            }
            if (T - floorLeapt < .2 && T - floorLeapt > .08) { input.jump = jumped = true; Move(ref input, floorDir * 3.6f, true); return true; }   // (it did not take: again)
            if (T >= floorNext || T < floorNext - 1.0)
            {
                floorNext = T + FloorLook * (.8 + .4 * rng.NextDouble());
                int n = 0;
                foreach (var b in world.Bots)
                {
                    if (b.Pawn == null || b.Pawn == me || b.Pawn.Hips == null || n == floorOthers.Length) continue;
                    var q = b.Pawn.Hips.position + Flat(b.Pawn.Hips.linearVelocity) * .3f - hips;
                    if (Mathf.Abs(q.y) > 1.2f || Flat(q).sqrMagnitude > FloorNear * FloorNear) continue;
                    f.From(q.x + p.x, q.z + p.z, out q.x, out q.z);
                    floorOthers[n++] = new MovingFloor.Other { X = q.x, Z = q.z };
                }
                float ux = vel.x - cx, uz = vel.z - cz;
                f.Turn(ref ux, ref uz, false);
                float left = f.Next(T, fx, fz, ux, uz, exhausted ? WayMap.RunTop : WayMap.SprintTop, floorOthers, n, floorGo == Go.Run ? floorWay : -1, FloorWary, floorLane ??= FloorLane, out floorGo, out floorWay, out floorFar);
                floorDoomed = left > 1e8f;
                if (floorDoomed) f.Save(T, fx, fz, ux, uz, out floorGo, out floorWay, out floorFar);
                MovingFloor.Way(floorWay, out float dx, out float dz);
                f.Turn(ref dx, ref dz, true);
                floorDir = new Vector3(dx, 0f, dz);
                floorSpare = floorGo == Go.Stay && !floorDoomed ? f.Spare(T, fx, fz, FloorIdle + .4f) : 0f;
            }
            if (floorGo == Go.Stay)
            {
                Waiting = true;
                loose = floorSpare > FloorIdle;
                input.move = Vector3.zero;
                float ax = 0f, az = 1f;
                f.Turn(ref ax, ref az, true);
                input.aim = new Vector3(ax, 0f, az);
                return true;
            }
            float along = (vel.x - cx) * floorDir.x + (vel.z - cz) * floorDir.z;
            MovingFloor.Way(floorWay, out float wx, out float wz);
            // (not fast enough yet and at the edge: better a short leap than none)
            bool brink = floorGo == Go.Hop && along >= MovingFloor.HopRun && f.Bare(T + .05, fx + wx * .3f, fz + wz * .3f, .1f);
            if (brink || along >= (floorGo == Go.Throw ? MovingFloor.ThrowRun : floorGo == Go.Run ? float.MaxValue : floorFar < MovingFloor.HopFar || floorDoomed ? MovingFloor.HopRun : MovingFloor.HopSprint))
            {
                var end = hips + floorDir * floorFar + new Vector3(cx, 0f, cz) * .69f;
                floorNext = 0;
                if (floorGo == Go.Throw)
                {
                    TellFloor("throw", p, T);
                    HopGo(ref input, floorDir, end, false, T, ref dived, ref jumped);
                    hopLag = .1f;
                    hopMust = true;
                    return true;
                }
                TellFloor(floorDoomed ? "saves" : "leap", p, T);
                floorLeapt = T;
                floorLands = T + .69;
                floorTo = end - course.Origin;
                Leaps++;
                input.jump = jumped = true;
            }
            Move(ref input, floorDir * WayMap.SprintTop, true);
            return true;
        }
    }
}
