using System;
using ChessFight.RagdollLab;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.BotPlay
{
    // Up the Royal Chapel's water stairs (R1186): the wave comes down every WavePeriod higher than anybody jumps, and in the hollow
    // before each of the five shells it is dry for two. Whoever knows the clock leaves as the last of it has gone by, runs past as many
    // shells as there is time for, and is in the next hollow - or up on the terrace - before the next one is there.
    public sealed partial class RoutePilot
    {
        const double WavesFor = 60.0, WavesOff = 6.0;
        const float WavePace = 3.4f, WaveTired = 2.35f;    // m/s up the stair that it counts on, with breath and without
        const float WaveWets = .66f, WaveNears = .1f;      // s that a wave takes whoever is in the open: so long after its front, and before it
        const float WaveOut = .35f;                        // s from its seat in a hollow till it is out from under the shell
        static readonly Vector2[] hollowSeat = { new Vector2(.3f, .1f), new Vector2(-.5f, .28f), new Vector2(-.1f, .2f) };   // across it to its open side, down the stair from its shell
        int waveTo = -1, waveSeat = -1;
        double waveLook;

        void LeaveWaves(double off = 0.0)
        {
            if (device != Device.Waves) return;
            course.Hollows.Leave(this);
            waveTo = waveSeat = -1;
            Release(Device.Waves, off);
        }

        void TellWave(string what, double s, double r, double T) =>
            world.Line("route_wave")?.S("bot", name).S("what", what).I("to", waveTo).I("seat", waveSeat)
                .F("up", (float)s, "0.#").F("out", (float)r, "0.#").F("s", (float)(T - deviceFrom), "0.#").V("pos", hips - course.Origin).End();

        // Is a wave on whoever stands there in the open then?
        static bool WaveWet(double t, int seed, double s, int side) =>
            s > RC.WaveS1 && s < RC.WaveTop && (RC.WavePast(t, seed, s, side) < WaveWets || RC.WaveUntil(t, seed, s, side) < WaveNears);

        // True: nothing else steers now.
        bool OnWaves(ref PawnInput input, double T)
        {
            var round = course.Chapel;
            if (round == null) return false;
            var p = hips - course.Origin;
            if (Math.Abs(p.x) < 6.4f || p.z < 15f || p.z > 42.5f) { if (device == Device.Waves) { TellWave("over", 0, 0, T); LeaveWaves(); } return false; }
            float feet = p.y - course.Book.Stand;
            RC.StairPlace(p.x, p.z, out int side, out double s, out double r);
            float over = feet - (float)RC.StairY(RC.StairAngle(s));
            bool there = r > RC.StairIn - .4 && s > -1.6 && s < RC.StairLong + .2 && over > -.6f && over < 1.6f;
            if (!there)
            {
                if (device != Device.Waves) return false;
                if (ground || T - lastGround > 1.5) { TellWave(s > RC.StairLong - .5 ? "over" : "off", s, r, T); LeaveWaves(); return false; }
                StandBy(ref input, hips, StairUp(side, s));
                return true;
            }
            if (!Engage(Device.Waves, T, "물 층계의 조개 뒤로 숨어 오르기")) return false;
            if (T - deviceFrom > WavesFor) { TellWave("long", s, r, T); LeaveWaves(WavesOff); return false; }
            loose = false;
            Waiting = false;
            int seed = round.Seed, hole = HollowAt(s, r);
            if (T >= waveLook || waveTo < 0)
            {
                waveLook = T + .08;
                int to = WaveGo(seed, side, s, r, hole, T);
                if (to != waveTo)
                {
                    waveTo = to;
                    TellWave(to == hole ? "stay" : to < 0 ? "wait" : "go", s, r, T);
                }
                if (to >= 0 && to < RC.ScallopCount) TakeHollow(side, to, T);
                else course.Hollows.Leave(this);
            }
            if (waveTo < 0)
            {
                // at the foot of it, where no wave comes
                Waiting = true;
                StandBy(ref input, Spaced(WaterStep(side, -.9, Math.Max(RC.StairIn + .5, Math.Min(RC.StairIn + 2.8, r)))), StairUp(side, s));
                return true;
            }
            if (waveTo == hole)
            {
                Waiting = true;
                SitIn(ref input, Hollow(side, hole, waveSeat), StairUp(side, s));
                return true;
            }
            GoTo(ref input, StairNext(side, s, r, hole, waveTo), WayMap.SprintTop);
            return true;
        }

        // Right on its place, and held there: the stair slopes, and a hand's breadth further down is wet.
        void SitIn(ref PawnInput input, Vector3 at, Vector3 face)
        {
            var off = Flat(at - hips);
            Move(ref input, Vector3.ClampMagnitude(off * 5f, off.magnitude > .6f ? WayMap.SprintTop : 2.4f), off.magnitude > .6f);
            input.aim = face;
        }

        // The shell in whose hollow it is dry there (-1: none).
        static int HollowAt(double s, double r)
        {
            int k = (int)Math.Floor(s / RC.ScallopGap);
            if (k < 0 || k >= RC.ScallopCount) return -1;
            RC.ByScallop(k, s, r, out double c, out double d);
            return c < RC.ScallopHalf && d > RC.ScallopCup(c) && d < 1.1 ? k : -1;
        }

        // The farthest hollow it gets into before the next wave is there (ScallopCount: up on the terrace); its own; -1: it waits at the foot.
        int WaveGo(int seed, int side, double s, double r, int hole, double T)
        {
            if (hole >= 0 && WaveWet(T + WaveOut, seed, s, side)) return hole;
            float pace = exhausted ? WaveTired : WavePace;
            int first = Math.Max(0, (int)Math.Floor(s / RC.ScallopGap));
            for (int k = RC.ScallopCount; k >= first; k--)
            {
                if (k == hole) return hole;
                double far = WaveFar(s, r, hole, k), at = k == RC.ScallopCount ? RC.WaveS0 : RC.ScallopS(k) - .3, lasts = .12 + far / pace;
                if (k < RC.ScallopCount && course.Hollows.Of(side * RC.ScallopCount + k, this, T) < 0 && course.Hollows.Free(side * RC.ScallopCount + k, this, T) == 0) continue;
                // (neither a wave that is on its way down now nor the next one gets it on the way or as it comes there)
                if (!WaveMeets(seed, side, s, at, hole >= 0 ? WaveOut : .05, lasts + .05, T)) return k;
            }
            if (hole >= 0) return hole;
            // nothing in time: from the foot not at all; in the open to the nearest hollow, up or down
            if (s < 1.0) return -1;
            int best = first;
            double least = double.MaxValue;
            for (int k = Math.Max(0, first - 1); k <= Math.Min(RC.ScallopCount - 1, first + 1); k++)
            {
                double d = WaveFar(s, r, -1, k);
                if (d < least) { least = d; best = k; }
            }
            return best;
        }

        // Does it run into a wave on the way from s up (or down) to there, which lasts so long, out in the open so many seconds from now?
        static bool WaveMeets(int seed, int side, double s, double to, double from, double lasts, double T)
        {
            for (double t = from; t < lasts; t += .1) if (WaveWet(T + t, seed, s + (to - s) * t / lasts, side)) return true;
            return WaveWet(T + lasts, seed, to, side);
        }

        // Metres from there into that hollow (or up on the terrace), round the shells.
        static double WaveFar(double s, double r, int hole, int to)
        {
            double far = 0;
            if (hole >= 0 && to != hole)
            {
                RC.ByScallop(hole, s, r, out double c, out _);
                far += Math.Max(0, RC.ScallopHalf + .4 - c);
                s = RC.ScallopS(hole);
                r = RC.LaneR(s);
            }
            double end = to >= RC.ScallopCount ? RC.StairLong : RC.ScallopS(to) - .5, side = 0;
            for (int k = Math.Max(0, (int)Math.Floor(s / RC.ScallopGap)); k < Math.Min(to, RC.ScallopCount); k++)
            {
                double at = RC.LaneR(RC.ScallopS(k));
                if (RC.ScallopS(k) < s - .2) continue;
                side += Math.Abs(at - r) * .45;
                r = at;
            }
            if (to < RC.ScallopCount) side += Math.Abs(RC.ScallopR(to) - r) * .45;
            return far + Math.Abs(end - s) + side;
        }

        void TakeHollow(int side, int k, double T)
        {
            int thing = side * RC.ScallopCount + k, seat = course.Hollows.Of(thing, this, T);
            for (int i = 0; seat < 0 && i < course.Hollows.Each; i++) if (course.Hollows.Open(thing, i, this, T)) seat = i;
            if (seat < 0) { waveSeat = 2; return; }   // (nobody is sent out into the water for it: squeezed in)
            course.Hollows.Take(thing, seat, this, T);
            waveSeat = seat;
        }

        Vector3 WaterStep(int side, double s, double r)
        {
            RC.StairPoint(side, s, r, out double x, out double z);
            return new Vector3((float)x + course.Origin.x, hips.y, (float)z + course.Origin.z);
        }

        Vector3 Hollow(int side, int k, int seat)
        {
            var q = hollowSeat[Mathf.Clamp(seat, 0, 2)];
            RC.FromScallop(k, q.x, q.y, out double s, out double r);
            return WaterStep(side, s, r);
        }

        Vector3 StairUp(int side, double s) => Flat(WaterStep(side, s + .5, RC.StairMid) - WaterStep(side, s - .5, RC.StairMid)).normalized;

        // Where it runs to now on its way into that hollow: out of its own by the open side, past the shells between, and in from below.
        Vector3 StairNext(int side, double s, double r, int hole, int to)
        {
            int k = Math.Max(0, (int)Math.Floor(s / RC.ScallopGap));
            if (k < RC.ScallopCount && k < to)
            {
                RC.ByScallop(k, s, r, out double c, out double d);
                double clear = RC.ScallopHalf + .38;
                if (hole >= 0 && c < clear - .08)
                {
                    // (straight to the side first, and a little down: its rim comes down there)
                    RC.FromScallop(k, clear + .1, Math.Max(d, .3), out double os, out double or);
                    return WaterStep(side, os, or);
                }
                if (d > -.75)
                {
                    RC.FromScallop(k, Math.Max(c, clear), -.95, out double us, out double ur);
                    return WaterStep(side, us, ur);
                }
                k++;
            }
            if (to >= RC.ScallopCount && k >= RC.ScallopCount) return WaterStep(side, RC.StairLong + 1.2, RC.StairMid);
            if (k == to || k >= RC.ScallopCount) return to < RC.ScallopCount ? Hollow(side, to, waveSeat) : WaterStep(side, RC.StairLong + 1.2, RC.StairMid);
            return WaterStep(side, RC.ScallopS(k) - .2, RC.LaneR(RC.ScallopS(k)));
        }
    }
}
