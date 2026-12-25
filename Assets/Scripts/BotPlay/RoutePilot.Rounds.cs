using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The way to a place on the part it stands on, round a hole in it (RouteCourse.RoundWay).
    public sealed partial class RoutePilot
    {
        const float RoundPace = 2.4f;                 // m/s along it: it has two metres of iron to turn on
        readonly List<Vector3> roundWay = new List<Vector3>(), roundTry = new List<Vector3>();
        BotEyes.Mover roundPart;
        double roundLook = -1;
        public int Rounds;

        // Seconds from where it stands to a place across a hole (below 0: there is no way round).
        float RoundTakes(Vector3 at, double T) => course.RoundWay(hips, at, T, roundTry, out _, out float len) ? len / RoundPace + .2f : -1f;

        // True: it goes round. `at`: the place, as the part stands now.
        bool GoRound(ref PawnInput input, Vector3 at, double T)
        {
            bool fresh = roundPart != null && T < roundLook && T > roundLook - 1.0 && roundWay.Count > 0
                         && Flat(course.OnPart(roundPart, roundWay[roundWay.Count - 1], T) - at).magnitude < .4f;
            if (!fresh)
            {
                if (roundPart == null || T > roundLook + .3 || roundLook > T + 2.0) Rounds++;
                if (!course.RoundWay(hips, at, T, roundWay, out roundPart, out _)) { roundPart = null; roundWay.Clear(); return false; }
                roundLook = T + 1.0;
            }
            // from the step nearest to it on to the one half a metre further
            var me = course.InPart(roundPart, hips, T);
            int near = 0;
            float best = float.MaxValue;
            for (int i = 0; i < roundWay.Count; i++)
            {
                float d = Flat(roundWay[i] - me).sqrMagnitude;
                if (d < best) { best = d; near = i; }
            }
            int to = near;
            while (to < roundWay.Count - 1 && Flat(roundWay[to] - me).magnitude < .5f) to++;
            GoTo(ref input, course.OnPart(roundPart, roundWay[to], T), RoundPace);
            return true;
        }
    }
}
