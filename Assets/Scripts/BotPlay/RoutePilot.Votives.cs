using System;
using ChessFight.RagdollLab;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.BotPlay
{
    // Down the Royal Chapel's candle chute (R1186 ③): over the edge where the way stays clear the longest, and on its feet between the
    // glasses, the wax carrying it, past the two sockets that stand empty in this round - whose places a piece from another round knows
    // nothing of.
    public sealed partial class RoutePilot
    {
        const double VotivesFrom = 2.6, VotivesFor = 20.0, VotivesOff = 4.0;
        const double VotiveSight = 7.0;               // m down the chute that it looks at
        const double VotiveSocket = 6.0, VotiveGlass = 1.2;     // m that a socket and a glass at the end of a way are worth
        double votiveMouth = double.NaN;

        void LeaveVotives(double off = 0.0)
        {
            if (device != Device.Votives) return;
            votiveMouth = double.NaN;
            Release(Device.Votives, off);
        }

        // True: nothing else steers now.
        bool OnVotives(ref PawnInput input, double T)
        {
            var round = course.Chapel;
            if (round == null) return false;
            var p = hips - course.Origin;
            RC.ChuteFrame.From(p.x, p.z, out double u, out double on);
            if (on < -VotivesFrom || on > RC.ChuteRun + .2 || Math.Abs(u) > RC.ChuteHalf + .1 || Math.Abs(p.y - course.Book.Stand - RC.ChuteY(on)) > 1.6)
            {
                if (device == Device.Votives) { world.Line("route_votive")?.S("bot", name).F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End(); LeaveVotives(); }
                return false;
            }
            if (!Engage(Device.Votives, T, "봉헌초 사이로 미끄러져 내려가기")) return false;
            if (T - deviceFrom > VotivesFor) { LeaveVotives(VotivesOff); return false; }
            loose = false;
            Waiting = false;
            int seed = round.Seed;
            if (on < .2)
            {
                if (double.IsNaN(votiveMouth)) votiveMouth = VotiveMouth(seed, u);
                RC.ChuteFrame.To(votiveMouth, 1.0, out double x, out double z);
                Move(ref input, Flat(new Vector3((float)x, 0f, (float)z) - p).normalized * WayMap.SprintTop, true);
                return true;
            }
            // on its feet, the wax under it running on: the way of its own that comes past them all
            double w = on * RC.ChuteLong / RC.ChuteRun, best = double.NegativeInfinity, turn = 0, top = exhausted ? WayMap.RunTop : WayMap.SprintTop;
            for (int a = -120; a <= 120; a += 10)
            {
                double across = top * RC.Sin(a), down = RC.WaxFlow + top * RC.Cos(a), way = Math.Atan2(across, down) * RC.Rad;
                double worth = VotiveWorth(seed, u, w, way) + .15 * down;
                if (worth <= best) continue;
                best = worth;
                turn = a;
            }
            RC.ChuteFrame.To(RC.Sin(turn), RC.Cos(turn), out double tx, out double tz);
            Move(ref input, new Vector3((float)(tx - RC.ChuteX), 0f, (float)(tz - RC.ChuteZ)) * WayMap.SprintTop, true);
            return true;
        }

        // What going that way (degrees off straight down) is worth from there: the metres down till it meets something, less for what that is.
        static double VotiveWorth(int seed, double u, double w, double way)
        {
            double clear = RC.VotiveClear(seed, u, w, way, VotiveSight, out int meets);
            return clear * RC.Cos(way) - (meets == RC.MeetsSocket ? VotiveSocket * (1 - .5 * clear / VotiveSight) : meets == RC.MeetsGlass ? VotiveGlass : 0);
        }

        // Where to go over the edge, from u: the longest clear way from there, a few steps to the side counting too; not all of them at one place.
        double VotiveMouth(int seed, double u)
        {
            double best = double.NegativeInfinity, at = u, taste = (this.seed % 1000 / 1000.0 - .5) * .8;
            for (double m = -4; m <= 4.01; m += .5)
            {
                double worth = double.NegativeInfinity;
                for (int a = -50; a <= 50; a += 5) worth = Math.Max(worth, VotiveWorth(seed, m, 0, a));
                worth -= .55 * Math.Abs(m - u) + taste * m * .1;
                if (worth <= best) continue;
                best = worth;
                at = m;
            }
            return at;
        }
    }
}
