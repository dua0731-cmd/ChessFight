using ChessFight.RagdollLab;
using UnityEngine;
using Wheels = ChessFight.BotPlay.RouteCourse.Gears;

namespace ChessFight.BotPlay
{
    // Over the observatory's four turning stars (RouteCourse.Gears.cs): with the gear round its rim and on to the next, on through a
    // ring that it can leave in time, short of one that it cannot; and round with the gear, or back against it, from a part of a
    // rim where the way does not go.
    public sealed partial class RoutePilot
    {
        const double GearsFor = 45.0, GearsOff = 10.0;
        const float GearsAhead = .45f;                // m on along the way that it looks where to go
        int gearsPace = -1;                           // which of its paces it goes at just now
        double gearsHeld;

        void LeaveGears(double off = 0.0)
        {
            if (device != Device.Gears) return;
            gearsPace = -1;
            Release(Device.Gears, off);
        }

        void TellGears(string what, float s, float till, double T) =>
            world.Line("route_gears")?.S("bot", name).S("what", what).F("s", (float)(T - deviceFrom), "0.#").F("along", s, "0.#").F("left", till, "0.#").V("pos", hips - course.Origin).End();

        // True: nothing else steers now.
        bool OnGears(ref PawnInput input, double T)
        {
            var g = course.Train;
            if (g == null) return false;
            bool at = device == Device.Gears;
            var p = hips - course.Origin;
            int on = g.On(p, p.y - course.Book.Stand);
            if (on == -2 || !at && on == 4)
            {
                if (!at) return false;
                if (T - lastGround < 1.2 && p.y - course.Book.Stand > 11f)
                {
                    // (thrown up: it comes down where it comes down)
                    Move(ref input, Flat(vel) * .5f, false);
                    return true;
                }
                TellGears("off", 0f, 0f, T);
                LeaveGears();
                return false;
            }
            if (!at && bounding || !Engage(Device.Gears, T, "도는 별을 갈아타며 건너기")) return false;
            if (T - deviceFrom > GearsFor) { TellGears("long", 0f, 0f, T); LeaveGears(GearsOff); return false; }
            Waiting = loose = false;
            if (!g.Where(p, on, out float s, out float side))
            {
                gearsPace = -1;
                Move(ref input, Apart(g.Round(p, on)), true);
                return true;
            }
            if (s > g.Length - .4f) { TellGears("over", s, 0f, T); LeaveGears(); return false; }

            // the pace that has it over the soonest, a fifth of a second on
            var way = g.Along(s + GearsAhead);
            float carry = g.Carry(s), fast = Vector3.Dot(OwnVel, way), best = float.MaxValue;
            int pace = 0;
            for (int i = 0; i < Wheels.Paces.Length; i++)
            {
                float own = Wheels.Paces[i];
                if (exhausted && Mathf.Abs(own) > 2.5f) continue;
                // (it takes a moment to get to it, and more of one to turn round)
                float to = s + (carry + own) * .2f - (own - fast) * Mathf.Abs(own - fast) * .02f, till = g.Left(to, T + .2, T) - (i == gearsPace ? .05f : 0f);
                if (till >= best - .001f) continue;
                best = till;
                pace = i;
            }
            if (pace > 1 && gearsPace <= 1 && T > gearsHeld) { gearsHeld = T + 1.0; TellGears("holds", s, best, T); }
            gearsPace = pace;
            float speed = Wheels.Paces[pace], room = Mathf.Max(0f, g.Wide(s) * .5f - .5f);
            // (across the way it goes against what the gear does to it: that turns, the way does not)
            var want = way * speed + Vector3.Cross(Vector3.up, way) * Mathf.Clamp((LaneOver(g, s, on, room) - side) * 3f, -1.4f, 1.4f) - (carried - way * Vector3.Dot(carried, way));
            Move(ref input, want, Mathf.Abs(speed) > 2.5f);
            return true;
        }

        // The side of the rim to keep to: its own, but past somebody slower right before it.
        float LaneOver(Wheels g, float s, int on, float room)
        {
            float lane = ((seed & 1) == 0 ? -1f : 1f) * room * .7f, least = 1.5f;
            foreach (var b in world.Bots)
            {
                if (b == Me || b.Pawn == null || b.Pawn.Hips == null) continue;
                var q = b.Pawn.Hips.position - course.Origin;
                var d = Flat(q - (hips - course.Origin));
                if (d.magnitude > least || Mathf.Abs(q.y - (hips - course.Origin).y) > .9f || Vector3.Dot(d, g.Along(s)) < .1f || !g.Where(q, on, out _, out float his)) continue;
                least = d.magnitude;
                lane = his > 0f ? -room : room;
            }
            return lane;
        }
    }
}
