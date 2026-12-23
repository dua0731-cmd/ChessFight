using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A belt's carry as it runs now, not as it ran when the map was made (WayMap.Flows reads each belt once): the clock
    // tower's winding drums run east 4 s and rest 2 s, jolting west on each tick of the rest, three of them 2 s apart - built
    // at one moment, a drum carried its bots the way it ran then, and the pilot's steering against it (FlowAt) pushed them off
    // its side into the weight shaft (12-19 s2: fall_loop under the drums). The field's seconds keep the built flow.
    public sealed partial class WayMap
    {
        IMovingSurface[] beltOf;
        Vector3[] beltBuilt;

        void NoteBelt(int n, IMovingSurface belt, Vector3 v)
        {
            if (beltOf == null) { beltOf = new IMovingSurface[N]; beltBuilt = new Vector3[N]; }
            if (n >= beltOf.Length) return;
            beltOf[n] = belt;
            beltBuilt[n] = v.sqrMagnitude < .01f ? Vector3.zero : new Vector3(v.x, 0f, v.z);
        }

        // A belt's round face (the clock tower's drums: 3 m across, run east across the way along them) is walked on its crown:
        // off it the floor leans, and a pawn carried sideways there goes down and off (12-19 s6: 70 downs on the drums, 30 of
        // them 0.5 m west of the crown, 19 at 0.25 m, 1 on it; 17 falls into the weight shaft). Every belt node leaning more
        // than 10 degrees costs more to walk on (Risk), the more it leans: the plans keep to the crown, no way is cut.
        IEnumerable<int> SteepBeltSteps()
        {
            if (beltOf == null || Risk == null) yield break;
            int steep = 0, asked = 0;
            for (int n = 0; n < N && n < beltOf.Length; n++)
            {
                if (beltOf[n] == null || Shut[n]) continue;
                if ((++asked & 255) == 0) yield return FloorSlot;
                if (!eyes.SolidFloor(P[n].x, P[n].z, P[n].y + .5f, P[n].y - .5f, out _, out float flat, out _)) continue;
                if (flat >= .985f) continue;
                Risk[n] += Mathf.Min(6f, (.985f - flat) * 40f);
                steep++;
            }
            if (steep > 0) BuildText += $" steep_belt={steep}";
        }

        Vector3 FlowNow(int n)
        {
            var f = Flow != null && n < Flow.Length ? Flow[n] : Vector3.zero;
            if (beltOf == null || n >= beltOf.Length || beltOf[n] == null) return f;
            if (beltOf[n] is Object o && o == null) return f;
            var v = beltOf[n].PointVelocity(P[n] + Vector3.up * .27f);
            return f - beltBuilt[n] + new Vector3(v.x, 0f, v.z);
        }
    }
}
