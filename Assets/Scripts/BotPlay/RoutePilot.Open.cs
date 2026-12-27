using System;
using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Over open floor whichever way goes on (R1152, 12-25). The quickest people cross the water garden's first sixty metres in 12 s and
    // throw themselves on every other second there, over the turning bars as well; bots took 20 and did it twice. They have a piece's
    // line, and a dive that does not come down on it, or past its end, or on one that has its time, was none. So where that line gives
    // none the bot looks round: wherever a jump-dive comes down on free floor, clear of what moves there while it lies and gets up, and
    // somebody went on from about there with that much less of the way left (RouteCourse.LeftFrom), it goes - and looks for its next
    // piece while it lies there. -botNoOpen: never.
    public sealed partial class RoutePilot
    {
        static readonly bool NoOpen = Array.IndexOf(BotPlayConfig.Args, "-botNoOpen") >= 0;
        const int OpenWays = 9, OpenTries = 3;        // ways it looks at, and how many of those closely
        const float OpenTurn = 48f;                   // degrees off its run on either side
        const float OpenWorth = .8f;                  // s of the way each second of it has to save (a run saves .65)
        const float OpenSecs = 1.25f;                 // s one takes about
        const float OpenNear = 1.5f;                  // m from where it comes down to a place it can go on from
        const double OpenLook = .15;
        bool hopOpen;                                 // under way in one: it has no piece till it is up
        double openLook, openUp;                      // when it looks next; when it will be up
        readonly Dictionary<int, RouteCourse.Spot> openSpots = new Dictionary<int, RouteCourse.Spot>();
        readonly float[] openGain = new float[OpenWays];
        readonly Vector3[] openWay = new Vector3[OpenWays];
        readonly float[] openAlong = new float[OpenWays];
        public int HopsOpen;

        bool HopOpen(ref PawnInput input, float v, double T, ref bool dived, ref bool jumped)
        {
            if (NoOpen || hopNeeds > 0f || T < openLook || ride != null || riding || Homing) return false;
            openLook = T + OpenLook;
            float here = course.LeftFrom(hips);
            if (here > 9000f || !course.Under(hips, out var floor) || Mathf.Abs(floor.y - hips.y) > .5f) return false;
            var own = Flat(vel);
            float speed = own.magnitude;
            var on = own / Mathf.Max(.01f, speed);
            for (int k = 0; k < OpenWays; k++)
            {
                float turn = (k - OpenWays / 2) * OpenTurn / (OpenWays / 2);
                openWay[k] = Quaternion.Euler(0f, turn, 0f) * on;
                openAlong[k] = Mathf.Min(3.7f, speed * Mathf.Cos(turn * Mathf.Deg2Rad));
                openGain[k] = here - course.LeftFrom(hips + openWay[k] * ((Mathf.Max(openAlong[k], HopSlow) + HopBoost) * JumpFar)) - Mathf.Abs(turn) * .003f;
            }
            for (int n = 0; n < OpenTries; n++)
            {
                int k = 0;
                for (int i = 1; i < OpenWays; i++) if (openGain[i] > openGain[k]) k = i;
                if (openGain[k] < OpenWorth * OpenSecs) return false;
                openGain[k] = float.MinValue;
                if (!HopFlies(openWay[k], openAlong[k], false, T, false, out var end, out float secs, out _)) continue;
                if (!OpenOn(end, here - OpenWorth * secs, T + secs) || !HopFree(openWay[k], Flat(end - hips).magnitude, true, T)) continue;
                Drop("open");
                HopGo(ref input, openWay[k], end, false, T, ref dived, ref jumped, "open");
                hopOpen = true;
                openUp = T + secs;
                HopsOpen++;
                return true;
            }
            return false;
        }

        // Did somebody go on from about there who had no more than that left, and can it do the same from a stand?
        bool OpenOn(Vector3 end, float most, double then)
        {
            course.Round(end, OpenNear, openSpots);
            foreach (var s in openSpots.Values)
            {
                var c = course.Book.Clips[s.Clip];
                var at = course.Place(c, s.Row, then);
                float d = Flat(at - end).magnitude;
                if ((c.R.Length - 1 - s.Row) * Step + course.ToGo(c) + d / 3f > most) continue;
                int a = 0;
                while (a < c.Acts.Length && (c.Acts[a].Row < s.Row || course.Needless(c, a))) a++;
                if (a < c.Acts.Length && !After(c, c.Acts[a], d + Flat(c.R[c.Acts[a].Row].P - c.R[s.Row].P).magnitude)) continue;
                if (d < .5f || course.Walk(end, at)) return true;
            }
            return false;
        }
    }
}
