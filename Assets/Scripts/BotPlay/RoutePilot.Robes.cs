using ChessFight.RagdollLab;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Racks = ChessFight.BotPlay.RouteCourse.Racks;

namespace ChessFight.BotPlay
{
    // Up the wardrobe's robe rails (RouteCourse.Robes.cs): one bot at a time before the rail, hands on the robe that comes by, round
    // its trailing edge to the back - there before the maid is reached - and still till it hangs over the next floor. Down there, and
    // out between that robe and the next.
    public sealed partial class RoutePilot
    {
        const float RobeFace = (float)(R.RailRadius + R.RobeThick * .5);   // m from the rail's middle to a robe's outer face
        const float RobeStand = RobeFace + 1.05f, RobeTake = RobeFace + .4f;   // where one waits for it, and takes hold from
        const float RobeAhead = -1.2f;                 // m past the rail's south point, the way they turn: the place before it
        const float RobeStep = .38f;                   // s it steps up to it before the robe's middle is there
        const float HangLow = .42f, HangHigh = .66f;   // the hips over a robe's hem, over a floor's edge with the feet
        const float RobeHalf = 10.3f;                  // degrees to either side of a robe's middle one is not in its way
        const double RobesFor = 70.0, RobesOff = 10.0;
        double outTill;                                // it is on its way out between two robes till then
        int robeOn = -1;                               // the robe it hangs on

        void LeaveRobes(double off = 0.0)
        {
            if (device != Device.Robes) return;
            foreach (var line in course.Robes.Lines) line.Leave(this);
            robeOn = -1;
            outTill = 0.0;
            Release(Device.Robes, off);
        }

        // True: nothing else steers now.
        bool Robes(ref PawnInput input, RagdollPawn pawn, double T)
        {
            var s = course.Robes;
            if (s == null) return false;
            var p = hips - course.Origin;
            int rail = p.z < (Racks.Middle(0) + Racks.Middle(1)) * .5f ? 0 : 1;
            float z = p.z - Racks.Middle(rail), low = (float)R.RestY(rail), high = low + (float)R.RailClimb, feet = p.y - course.Book.Stand;
            var q = new Vector3(p.x, 0f, z);
            bool climbs = pawn.Climbing || pawn.ToppingOut, over = z > 0f && feet > high - .5f;
            if (z < -10.2f || z > 7.6f || Mathf.Abs(p.x) > (z < -7f ? (float)R.RestWide(rail) - .4f : 7.6f) || feet < low - .7f || feet > high + 5f || z < -7.6f && feet > low + 1.5f)
            {
                LeaveRobes();
                return false;
            }
            if (!Engage(Device.Robes, T, "예복 타기")) return false;
            float deg = (float)R.RailDegrees(rail, p.x, p.z);
            if (climbs) { Ride(ref input, pawn, s, rail, q, p, deg, T); return true; }
            if (robeOn >= 0)
            {
                world.Line("route_robe")?.S("bot", name).S("what", over ? "off" : "lost").I("rail", rail).I("robe", robeOn).F("deg", deg, "0").V("pos", p).End();
                robeOn = -1;
                deviceFrom = T;
            }
            if (!ground)
            {
                // on its way down: over the floor, not on with the robe's way
                Move(ref input, over ? new Vector3(Mathf.Clamp(p.x, -2.2f, 2.2f) - p.x, 0f, Mathf.Max(0f, 4.6f - z)) * 3f - Flat(vel) * .6f : Vector3.zero, false);
                return true;
            }
            int near = s.Nearest(rail, deg, T);
            if (near >= 0 && feet > (float)R.Hem(rail, R.RobeAngle(rail, near, T)) + (float)R.RobeTall - .4f && Mathf.Abs(q.magnitude - (float)R.RailRadius) < .9f)
            {
                // on top of one after all: down off it over the next floor
                Waiting = true;
                if (over && Mathf.Abs(p.x) < 2.4f) Move(ref input, Vector3.forward * WayMap.RunTop, false);
                return true;
            }
            if (over) { Out(ref input, s, rail, q, p, deg, T); return true; }
            if (T - deviceFrom > RobesFor) { LeaveRobes(RobesOff); return false; }
            AwaitRobe(ref input, pawn, s, rail, q, p, T);
            return true;
        }

        // Before the rail: its turn at the place there, or its place behind.
        void AwaitRobe(ref PawnInput input, RagdollPawn pawn, Racks s, int rail, Vector3 q, Vector3 p, double T)
        {
            float sense = R.RailSense[rail], x = RobeAhead * sense, middle = Racks.Middle(rail);
            int n = s.Lines[rail].At(this, T);
            Waiting = true;
            if (n > 0)
            {
                // (clear of whoever takes hold: anybody near goes down)
                int row = n <= 1 ? 0 : (n - 2) / 5 + 1, i = n <= 1 ? 0 : (n - 2) % 5;
                var at = new Vector3(x + (i + 1) / 2 * (i % 2 == 0 ? -.55f : .55f), p.y, middle - 8.45f - .55f * row);
                if (Flat(at - p).magnitude < .15f) { input.aim = Vector3.forward; return; }
                GoTo(ref input, course.Origin + at, WayMap.RunTop);
                return;
            }
            var pad = new Vector3(x, 0f, -Mathf.Sqrt(RobeStand * RobeStand - x * x));
            var into = -pad.normalized;
            float there = (float)R.RailDegrees(rail, x, middle + pad.z), rate = 360f / (float)R.RailTurn[rail], best = 99f;
            for (int k = 0; k < R.RobeCount; k++)
            {
                if (!s.Hangs(rail, k)) continue;
                float till = -Racks.Past(rail, k, there, T) / rate;
                if (till > -.19f && till < best && !Ridden(rail, k, T)) best = till;
            }
            float out0 = q.magnitude, aside = Vector3.Dot(pad - q, Vector3.Cross(Vector3.up, into));
            bool up = best < RobeStep && pawn.Stamina > .35f && (out0 < RobeStand + .25f || best < 0f) && Mathf.Abs(aside) < .4f;
            if (!up)
            {
                var back = pad - q;
                if (back.magnitude < .12f) { input.aim = into; return; }
                GoTo(ref input, course.Origin + new Vector3(pad.x, p.y, middle + pad.z), WayMap.RunTop);
                return;
            }
            float left = out0 - RobeTake;
            input.aim = into;
            input.move = into * (left > .05f ? 1f : .15f);
            // (its front is before the hands from here on, and so is the way round behind it)
            if (best < .06f && left < .4f) { input.grab = true; input.move = into; }
        }

        // On a robe: round behind it, and still there; hands off over the next floor.
        void Ride(ref PawnInput input, RagdollPawn pawn, Racks s, int rail, Vector3 q, Vector3 p, float deg, double T)
        {
            int k = s.Nearest(rail, deg, T);
            if (k < 0) return;
            if (robeOn != k)
            {
                robeOn = k;
                s.Lines[rail].Leave(this);
                world.Line("route_robe")?.S("bot", name).S("what", "on").I("rail", rail).I("robe", k).F("deg", deg, "0").F("s", (float)(T - deviceFrom), "0.#").F("sta", pawn.Stamina, "0.##").V("pos", p).End();
            }
            Waiting = true;
            input.grab = true;
            var view = Flat(pawn.Facing).normalized;
            var right = Vector3.Cross(Vector3.up, view);
            float inward = Vector3.Dot(view, -q.normalized), hang = p.y - (float)R.Hem(rail, R.RobeAngle(rail, k, T));
            input.aim = view;
            if (inward > -.6f)
            {
                // (the trailing edge: once it lets go the robe is out of its way at once)
                input.move = right * -R.RailSense[rail] * .93f + view * (hang < HangHigh ? .35f : 0f);
                if (q.z > 4f && Mathf.Abs(p.x) < 2.4f && inward > .6f) input.grab = false;
                return;
            }
            input.move = hang < HangLow ? view * .7f : hang > HangHigh + .1f ? view * -.7f : Vector3.zero;
            if (q.z > 4.35f && Mathf.Abs(p.x) < 2.3f) input.grab = false;
        }

        // On the next floor's tongue, inside the robes' ring: out through it where none comes meanwhile.
        void Out(ref PawnInput input, Racks s, int rail, Vector3 q, Vector3 p, float deg, double T)
        {
            if (q.magnitude > RobeFace + .3f || T < outTill)
            {
                Move(ref input, new Vector3(0f, 0f, WayMap.SprintTop), true);
                return;
            }
            bool free = true;
            for (float u = 0f; u < .8f && free; u += .1f)
            {
                var at = q + new Vector3(0f, 0f, WayMap.RunTop * Mathf.Max(0f, u - .06f));
                float r = at.magnitude;
                if (r < RobeFace - 1.25f) continue;
                if (r > RobeFace + .25f) break;
                float a = (float)R.RailDegrees(rail, at.x, at.z + Racks.Middle(rail));
                for (int k = 0; k < R.RobeCount && free; k++) free = !s.Hangs(rail, k) || Mathf.Abs(Racks.Past(rail, k, a, T + u)) > RobeHalf;
            }
            if (free) { outTill = T + .9; Move(ref input, new Vector3(0f, 0f, WayMap.SprintTop), true); return; }
            Waiting = true;
            var to = new Vector3(Mathf.Clamp(p.x, -2f, 2f), p.y, Racks.Middle(rail) + 4.5f);
            if (Flat(to - p).magnitude < .12f) { input.aim = Vector3.forward; return; }
            GoTo(ref input, course.Origin + to, WayMap.RunTop);
        }

        // Is somebody else on that robe?
        bool Ridden(int rail, int k, double T)
        {
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var p = o.Hips.position - course.Origin;
                double r = R.RailOut(rail, p.x, p.z);
                if (r < R.RailRadius - 1.4 || r > RobeFace + .5f || Mathf.Abs(Racks.Past(rail, k, (float)R.RailDegrees(rail, p.x, p.z), T)) > 12f) continue;
                double hang = p.y - R.Hem(rail, R.RobeAngle(rail, k, T));
                if (hang > -.3 && hang < R.RobeTall + 1.0 && (o.Climbing || hang > R.RobeTall - .3)) return true;
            }
            return false;
        }
    }
}
