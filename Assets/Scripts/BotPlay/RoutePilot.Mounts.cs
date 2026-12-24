using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using K = ChessFight.PawnRush.KnightStablesTimes;
using Knights = ChessFight.BotPlay.RouteCourse.Mounts;

namespace ChessFight.BotPlay
{
    // Over the stables' ditch on one of the three training knights (RouteCourse.Mounts.cs): to the one that takes it over soonest,
    // up its step and its top to a place of its own round the neck, still there while it leaps, off to the south. Is it the one that goes
    // astray, off it as soon as that shows and back to the pads.
    public sealed partial class RoutePilot
    {
        const float MountR = .84f, PlinthR = B.KnStepD * .5f, CrownR = B.KnTopD * .5f;
        const float PadsR = PlinthR + 1.15f;          // where one waits for one to come home: whoever stands on the pad is stomped
        const float AstrayFor = 11f;                  // s a ride elsewhere costs
        const double MountsFor = 90.0, MountsOff = 8.0;
        int mount = -1;
        double mountHop, mountFrom;
        bool rode;

        void LeaveMounts(double off = 0.0)
        {
            if (device != Device.Mounts) return;
            course.Chargers.Riders.Leave(this);
            mount = -1;
            rode = false;
            Release(Device.Mounts, off);
        }

        // True: nothing else steers now.
        bool Mounts(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var s = course.Chargers;
            if (s == null) return false;
            s.Look();
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int on = s.On(p, feet);
            bool north = p.z > B.DitchZ1 + .35f && feet > -.4f && feet < 1.9f && new Vector2(p.x - B.RingX, p.z - B.RingZ).magnitude < B.RingR - 1f;
            if (device != Device.Mounts && !north && on < 0) return false;
            if (!Engage(Device.Mounts, T, "훈련 나이트 타기")) return false;
            if (on >= 0)
            {
                if (mount != on) { mount = on; mountFrom = T; }
                Ride(ref input, s, on, p, feet, T, ref jumped);
                return true;
            }
            if (!ground)
            {
                // a hop up at one, or down from it
                if (mount >= 0 && T - mountHop < .7)
                {
                    s.Phase(mount, out var foot, out _);
                    var to = Flat(foot - p);
                    Move(ref input, to.magnitude > MountR ? to.normalized * WayMap.RunTop : Vector3.zero, false);
                }
                else if (rode) Move(ref input, Flat(vel).sqrMagnitude > 1f ? Flat(vel).normalized * WayMap.RunTop : Vector3.zero, false);
                if (T - lastGround > 2.5) LeaveMounts();
                return true;
            }
            if (!north || T - deviceFrom > MountsFor)
            {
                if (rode && !north) world.Line("route_mount")?.S("bot", name).S("what", p.z < B.DitchZ0 ? "over" : "astray").F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End();
                LeaveMounts(north ? MountsOff : 0.0);
                return false;
            }
            rode = false;
            Board(ref input, s, p, feet, T, ref jumped);
            return true;
        }

        // Which one, and up on to it from the ground - or its place beside the pad till it is home.
        void Board(ref PawnInput input, Knights s, Vector3 p, float feet, double T, ref bool jumped)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int k = 0; k < Knights.Count; k++)
            {
                if (s.Riders.Free(k, this, T) == 0) continue;
                float ask = Asks(s, k, p) - (k == mount ? 1.5f : 0f);
                if (ask < least) { least = ask; best = k; }
            }
            if (best < 0) { Waiting = true; return; }
            if (best != mount) { s.Riders.Leave(this); mount = best; mountFrom = T; }
            var home = K.PadNorth[mount];
            var foot = new Vector3(home.x, 0f, home.y);
            var from = Flat(p - foot);
            int seat = s.Seat(mount, this, from, T);
            if (seat < 0) { mount = -1; Waiting = true; return; }
            int phase = s.Phase(mount, out _, out float left);
            float r = from.magnitude, bearing = Vector3.SignedAngle(from, Knights.Way(seat), Vector3.up);
            // (up in two hops: not from the ground any more when it is about to leap)
            double leaves = s.Leaves(mount);
            bool up = (phase == 0 || phase == 1) && leaves > (r - PlinthR) / 2.6f + .35f;
            if (up && Mathf.Abs(bearing) < 70f)
            {
                float into = -Vector3.Dot(Flat(vel), from.normalized);
                if (T > mountHop + .35 && r < PlinthR + .24f + .16f * Mathf.Max(0f, into)) { Vault(ref input, -from.normalized, T, ref jumped); return; }
                Move(ref input, -from.normalized * WayMap.RunTop, false);
                return;
            }
            // round the plinth to its place's side, clear of it
            float turn = Mathf.Clamp(bearing, -45f, 45f);
            var at = foot + Quaternion.AngleAxis(turn, Vector3.up) * from.normalized * (up ? PlinthR + .8f : PadsR);
            Waiting = !up;
            var there = course.Origin + new Vector3(at.x, p.y, at.z);
            if (up || turn != bearing) GoTo(ref input, there, WayMap.RunTop);
            else StandBy(ref input, there, -from.normalized, keeps: .4f);
        }

        // s till that one would have it over the ditch, by what everybody sees of them.
        static float Asks(Knights s, int k, Vector3 p)
        {
            var home = K.PadNorth[k];
            float walk = Mathf.Max(0f, new Vector2(p.x - home.x, p.z - home.y).magnitude - PlinthR) / 2.7f + .7f;
            double u = s.Under(k), leaves = s.Leaves(k), ready;
            if (u >= K.KnFlag && u < K.KnRide) ready = K.KnRide - u + .8;
            else if (leaves < walk - .1f) ready = leaves + K.KnRide - K.KnFlag + .8;      // (it goes without this one)
            else ready = u >= 0.0 && u < K.KnRide + K.KnRest ? K.KnRide + K.KnRest - u : 0.0;
            return Mathf.Max(walk, (float)ready) + s.Wild(k) * AstrayFor;
        }

        void Vault(ref PawnInput input, Vector3 way, double T, ref bool jumped)
        {
            input.jump = true;
            jumped = true;
            mountHop = T;
            Leaps++;
            Move(ref input, way * WayMap.RunTop, false);
        }

        // On its step or its top.
        void Ride(ref PawnInput input, Knights s, int k, Vector3 p, float feet, double T, ref bool jumped)
        {
            int phase = s.Phase(k, out var foot, out float left);
            var l = Flat(p - foot);
            float h = feet - foot.y, r = l.magnitude;
            bool strays = s.Strays(k);
            if (strays || phase == 3)
            {
                // off: over there southwards, past the neck; from the stray one whichever way is out
                if (!rode) { rode = true; world.Line("route_mount")?.S("bot", name).S("what", strays ? "stray" : "there").I("knight", k).F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End(); }
                Vector3 way;
                if (strays) way = r > .1f ? l / r : Vector3.back;
                else if (l.z > -.25f && Mathf.Abs(l.x) < .7f) way = new Vector3(l.x < 0f ? -1f : 1f, 0f, -.35f).normalized;
                else way = new Vector3(Mathf.Abs(l.x) < .7f ? 0f : -Mathf.Sign(l.x) * .15f, 0f, -1f).normalized;
                Move(ref input, way * WayMap.RunTop, false);
                return;
            }
            Waiting = true;
            int seat = s.Seat(k, this, l, T);
            var at = seat < 0 ? l.normalized * MountR : Knights.Way(seat) * MountR;
            if (h < B.KnTop - .25f)
            {
                // on the step: up while it still stands
                if (phase <= 1 && ground && T > mountHop + .3) { Vault(ref input, (at - l).magnitude > .1f ? (at - l).normalized : -l.normalized, T, ref jumped); return; }
                if (r > PlinthR - .1f) Move(ref input, -l.normalized * 1.5f, false);
                return;
            }
            // round the neck to its place while it stands, still while it leaps
            bool still = phase == 2 || phase == 5;
            var d = at - l;
            if (still ? r < CrownR - .1f : d.magnitude < .12f) return;
            if (!still && Vector3.Dot(at, l) < .35f * MountR * r)
            {
                float side = Vector3.Cross(l, at).y >= 0f ? 1f : -1f;
                d = Quaternion.AngleAxis(side * 50f, Vector3.up) * l.normalized * MountR - l;
            }
            Move(ref input, still ? -l.normalized : d * 3f, false);
        }
    }
}
