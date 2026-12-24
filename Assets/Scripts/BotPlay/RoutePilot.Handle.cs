using ChessFight.RagdollLab;
using UnityEngine;
using Dip = ChessFight.BotPlay.RouteCourse.Handle;

namespace ChessFight.BotPlay
{
    // Along the handle of the observatory's Big Dipper (RouteCourse.Handle.cs): waits on star 1, three abreast, till both folding stars
    // can be run over one after the other, and goes; out there it stops short of a meteor's ring or runs on through before it lands,
    // whichever is the sooner over, and dives on to star 4.
    public sealed partial class RoutePilot
    {
        const double HandleFor = 60.0, HandleOff = 8.0;
        const float HandleReady = 3.05f;              // m along that the first row waits at
        const float HandleBreath = 8f;                // s at a sprint a full breath is good for
        const float HandleIdle = 2.6f;                // s to its start from which it has time for somebody else
        static readonly int[] Steps = { 0, 3, 2, -2, -3 };
        int handleGo;                                  // how it goes just now: 1.2 m/s a step
        float handleLane;
        double handleLook, handleHop;
        bool handleOff;

        void LeaveHandle(double off = 0.0)
        {
            if (device != Device.Handle) return;
            course.Dipper.Line.Leave(this);
            handleGo = 0;
            handleOff = false;
            Release(Device.Handle, off);
        }

        void TellHandle(string what, float s, float till, double T) =>
            world.Line("route_handle")?.S("bot", name).S("what", what).F("s", (float)(T - deviceFrom), "0.#").F("along", s, "0.#").F("left", till, "0.#").V("pos", hips - course.Origin).End();

        // True: nothing else steers now.
        bool OnHandle(ref PawnInput input, double T, double gap, ref bool dived, ref bool jumped)
        {
            var h = course.Dipper;
            if (h == null) return false;
            bool at = device == Device.Handle;
            if (at && bounding && Hopping(ref input, T, gap, ref dived, ref jumped)) return true;
            var p = hips - course.Origin;
            if (!Dip.Where(p, p.y - course.Book.Stand, out float s, out float side) || s > Dip.End)
            {
                if (!at) return false;
                if (!ground && T - lastGround < 1.0 && s <= Dip.End) { Move(ref input, Flat(vel), true); return true; }
                TellHandle(s > Dip.End ? "over" : "off", s, 0f, T);
                LeaveHandle();
                return false;
            }
            if (!at && bounding || !Engage(Device.Handle, T, "국자 손잡이 별 건너기")) return false;
            if (T - deviceFrom > HandleFor) { TellHandle("long", s, 0f, T); LeaveHandle(HandleOff); return false; }
            var way = Dip.Along(s);
            var right = Vector3.Cross(Vector3.up, way);
            if (!at) { handleLane = Mathf.Clamp(Mathf.Round(side / Dip.Lane), -1f, 1f) * Dip.Lane; handleGo = 0; handleOff = false; handleLook = 0; }

            // which way it is over the soonest, a fifth of a second on
            float fast = Mathf.Max(0f, Vector3.Dot(OwnVel, way)), best = 99f;
            int go = 0;
            foreach (int step in Steps)
            {
                if (exhausted && step == 3) continue;
                // (from a stand it takes a moment)
                float on = step * Dip.Ds * 2f - (step > 0 ? Mathf.Max(0f, step * 1.2f - fast) * .07f : 0f);
                float till = h.Left(s + on, T + .2, T) + Mathf.Abs(step) * .004f + (step < 0 ? .02f : 0f) - (step == handleGo ? .06f : 0f);
                if (till < best - .001f) { best = till; go = step; }
            }
            bool wait = s < HandleReady + .5f && !handleOff;
            // (and it would still be so if it were a little later everywhere, and it has the breath for it)
            float quick = Dip.Quick + (HandleReady - s) * .31f;
            if (wait && (go <= 0 || best > quick + 1.2f || h.Left(s, T + .55, T) > best + 1.2f || breath < .97f && breath * HandleBreath < h.Sprints(s, T, T) - .3f))
            {
                // on star 1: in its row and lane
                int n = h.Line.At(this, T);
                handleGo = 0;
                handleLane = (n % 3 - 1) * Dip.Lane;
                Waiting = true;
                loose = best > quick + HandleIdle;
                StandBy(ref input, course.Origin + Dip.Point(HandleReady - .95f * (n / 3), handleLane), way);
                return true;
            }
            if (wait && s > HandleReady - 3f && !handleOff) { handleOff = true; TellHandle("go", s, best, T); }
            if (s > HandleReady + .5f) h.Line.Leave(this);
            if (best >= Dip.Fall)
            {
                // nothing holds: to the nearest floor that does, with a jump off what is folding
                go = 0;
                for (int k = 1; k < 40 && go == 0; k++)
                {
                    float off = k * Dip.Ds;
                    double when = T + off / 3.4;
                    if (h.Holds(s + off, when) && h.Holds(s + off + .4f, when)) go = 3;
                    else if (h.Holds(s - off, when) && h.Holds(s - off - .4f, when)) go = -3;
                }
                if (go == 0) go = 3;
                if (handleGo != go) TellHandle("away", s, go, T);
                if (ground && !h.Holds(s, T + .12)) { input.jump = jumped = true; Leaps++; }
            }
            handleGo = go;
            Waiting = go == 0;
            loose = false;
            // (a lane with nobody slower before it)
            if (T >= handleLook) { handleLook = T + .3; handleLane = FreeLane(s, handleLane); }
            float own = go * 1.2f, before = Before(s, handleLane, out float his);
            if (go > 0 && before < 1.2f) own = Mathf.Min(own, Mathf.Max(0f, his + (before - .65f) * 3f));
            var want = way * own + right * Mathf.Clamp((handleLane - side) * 3f, -1.2f, 1.2f);
            if (go == 0 && Mathf.Abs(handleLane - side) < .3f) { input.move = Vector3.zero; input.aim = way; return true; }
            Move(ref input, want, own > 2.5f);
            if (go < 3 || NoHops || T < handleHop || !ground || exhausted || breath < HopBreath || before < 3f || !RouteCourse.Room()) return true;
            // on to star 4 in one go
            handleHop = T + .06;
            float to4 = Dip.End - s;
            if (to4 > 5.2f || to4 < 1.5f) return true;
            float v = Mathf.Min(3.7f, Flat(vel).magnitude);
            if (v < HopFrom) return true;
            var fly = Flat(Dip.Point(Dip.End + 1f, handleLane) - p).normalized;
            float along = Mathf.Min(3.7f, Vector3.Dot(Flat(vel), fly));
            if (along < v * HopTurn || !HopFlies(fly, along, false, T, false, out var end, out float secs, out _)) return true;
            if (h.Strikes(end - course.Origin, T, T + secs + .6) || h.Strikes(p + fly * 2f, T, T + .8) || !HopFree(fly, Flat(end - hips).magnitude, T)) return true;
            TellHandle("dive", s, best, T);
            HopGo(ref input, fly, Flat(end - hips).magnitude, false, T, ref dived, ref jumped);
            return true;
        }

        // Who is before it in that lane: how far, and how fast he goes on.
        float Before(float s, float lane, out float his)
        {
            float least = 99f;
            his = 9f;
            foreach (var b in world.Bots)
            {
                if (b == Me || b.Pawn == null || b.Pawn.Hips == null) continue;
                var q = b.Pawn.Hips.position - course.Origin;
                if (!Dip.Where(q, q.y - course.Book.Stand, out float o, out float off) || o <= s + .1f || o - s >= least || Mathf.Abs(off - lane) > .5f) continue;
                least = o - s;
                his = Mathf.Max(0f, Vector3.Dot(b.Pawn.Hips.linearVelocity, Dip.Along(o)));
            }
            return least;
        }

        float FreeLane(float s, float lane)
        {
            float best = Before(s, lane, out float his) + his * .4f + .6f, at = lane;
            for (int k = -1; k <= 1; k++)
            {
                float room = Before(s, k * Dip.Lane, out his) + his * .4f - Mathf.Abs(k * Dip.Lane - lane) * .5f;
                if (room > best) { best = room; at = k * Dip.Lane; }
            }
            return at;
        }
    }
}
