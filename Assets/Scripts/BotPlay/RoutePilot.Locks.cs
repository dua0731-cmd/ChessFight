using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Through the water garden's lock (RouteCourse.Locks.cs): up to the next gate, there till it lifts, and under it at a sprint. While
    // a gate is down there is time for the others.
    public sealed partial class RoutePilot
    {
        const double LocksFor = 60.0, LocksOff = 6.0;
        const float LockFrom = 3.9f, LockPast = .7f;  // m before the first gate from which it goes by them, and behind one till it is out from under it
        const float LockFace = .66f, LockWait = .16f; // m before a gate's middle that a body touches it; what it keeps off that
        const float LockTall = 1.15f;                 // m a gate has to be up for one who runs
        const float LockIdle = 1.1f;                  // s till it lifts, from which it has time for the others
        const float LockElbow = .9f, LockWest = .12f; // m from one to the next before a gate; its liking for the side the way goes on to
        float lockLate, lockX;                        // s after a gate is up that it takes note of it; where it stands before one
        int lockGate = -1;
        double lockLook, lockUp;

        void LeaveLocks(double off = 0.0)
        {
            if (device != Device.Locks) return;
            lockGate = -1;
            Release(Device.Locks, off);
        }

        void TellLock(string what, int i, Vector3 p, double T) =>
            world.Line("route_lock")?.S("bot", name).S("what", what).I("gate", i).F("s", (float)(T - deviceFrom), "0.#").F("sta", breath, "0.##").V("pos", p).End();

        // True: nothing else steers now.
        bool OnLocks(ref PawnInput input, double T)
        {
            var s = course.Sluices;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int i = s.Next(p.z, LockPast);
            if (i == s.Count || p.z < s.Z(0) - LockFrom || p.x < s.X0 - .1f || p.x > s.X1 + .1f || feet < s.Y - .5f || feet > s.Y + 1.6f)
            {
                if (device == Device.Locks) TellLock(i == s.Count ? "through" : "off", i, p, T);
                LeaveLocks();
                return false;
            }
            if (device != Device.Locks && bounding || !Engage(Device.Locks, T, "물막이 문 지나기")) return false;
            if (T - deviceFrom > LocksFor) { LeaveLocks(LocksOff); return false; }
            loose = false;
            if (i != lockGate)
            {
                lockGate = i;
                lockUp = -1;
                lockLook = 0;
                // (nobody sees it at the very moment: a good one goes a tenth of a second after it, a novice three)
                lockLate = skill == "good" ? .04f + .1f * (float)rng.NextDouble() : skill == "novice" ? .2f + .25f * (float)rng.NextDouble() : .1f + .18f * (float)rng.NextDouble();
            }
            float left = s.Z(i) - LockFace - p.z, pace = Mathf.Max(1.2f, (exhausted ? WayMap.RunTop : WayMap.SprintTop) - s.Water);
            if (left < 0f)
            {
                // under it, or up against it: on and out - back if it comes down before it is half through
                bool back = p.z < s.Z(i) - .12f && !s.Up(i, T, T + (s.Z(i) + LockFace - p.z) / pace, LockTall - .1f);
                Move(ref input, new Vector3(0f, 0f, back ? -2.5f : WayMap.SprintTop), !back);
                return true;
            }
            float there = left / pace, through = 2f * LockFace / pace;
            if (s.Up(i, T + there, T + there + through, LockTall))
            {
                if (lockUp < 0) lockUp = T + (left < 1f ? lockLate : 0f);
                if (T >= lockUp)
                {
                    // (straight at it, past whoever stands in the way)
                    Move(ref input, Apart(new Vector3(0f, 0f, WayMap.SprintTop)), true);
                    return true;
                }
            }
            else lockUp = -1;
            float till = s.Till(i, T, through, LockTall);
            Waiting = left < 1.2f;
            if (Waiting) loose = till > LockIdle;
            if (T >= lockLook) { lockLook = T + .25; lockX = LockPlace(s, i, p); }
            float to = s.Z(i) - LockFace - LockWait - p.z, side = lockX - p.x;
            // (the water: as much forward as it takes to stay where it is)
            var own = new Vector3(Mathf.Abs(side) < .15f ? 0f : Mathf.Clamp(side * 3f, -2.4f, 2.4f), 0f, Mathf.Clamp(to * 3f, -1.5f, 2.6f) + s.Water);
            bool hurry = left > .8f && till < there + .5f;
            Move(ref input, hurry ? own.normalized * WayMap.SprintTop : Vector3.ClampMagnitude(own, WayMap.RunTop + (breath > .6f && to > .5f ? .6f : 0f)), hurry || breath > .6f);
            if (Waiting) input.aim = Vector3.forward;
            return true;
        }

        // The nearest place in the line before a gate that nobody else is at, or nearer to.
        float LockPlace(RouteCourse.Locks s, int i, Vector3 p)
        {
            float best = p.x, least = float.MaxValue, line = s.Z(i) - LockFace - LockWait;
            for (float x = s.X0 + .55f; x < s.X1 - .5f; x += .3f)
            {
                float cost = Mathf.Abs(x - p.x) + LockWest * (x - s.X0);
                foreach (var b in world.Bots)
                {
                    if (b.Pawn == null || b.Pawn == me || b.Pawn.Hips == null) continue;
                    var q = b.Pawn.Hips.position - course.Origin;
                    if (Mathf.Abs(q.x - x) > LockElbow || Mathf.Abs(q.z - line) > 1f || Mathf.Abs(q.y - p.y) > 1.2f) continue;
                    if (Mathf.Abs(q.x - x) + Mathf.Abs(q.z - line) < Mathf.Abs(p.x - x) + Mathf.Abs(p.z - line)) cost += 4f;
                }
                if (cost < least) { least = cost; best = x; }
            }
            return best;
        }
    }
}
