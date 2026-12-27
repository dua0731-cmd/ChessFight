using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using H = ChessFight.PawnRush.KingsCabinetHall;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // The king's cabinet's intake belt (BeltRollers) on the prepared ways (R1152): two rollers that throw back down the belt
    // whoever comes at them on their feet; only who throws himself down goes under. The floor runs on beneath them and a body
    // on its feet fits through, so nothing else here says that one cannot walk there (12-24: the bots left the people's dives
    // out, as they do wherever the floor goes on, and ran at the rollers till the match was over).
    public sealed partial class RouteCourse
    {
        struct Fence { public Vector3 At, Half; public Quaternion Back; }   // (Back: the turn from the world's directions to its own)
        readonly List<Fence> fences = new List<Fence>();
        const float Limbs = .3f;                       // m that arms and feet are before the hips
        const float High = .6f;                        // m over and under it that the hips may be

        void FindRollers(PawnRushSection section)
        {
            foreach (var rollers in section.GetComponentsInChildren<BeltRollers>(true))
            {
                var at = rollers.transform;
                var back = Quaternion.Inverse(at.rotation * Quaternion.LookRotation(H.BeltDir, H.BeltNormal));
                for (int k = 0; k < H.RollerAlong.Length; k++) fences.Add(new Fence { At = at.TransformPoint(BeltRollers.FrontMiddle(k)), Half = BeltRollers.FrontHalf, Back = back });
            }
        }

        // Would somebody on their feet be thrown back on the straight way between two places (hips)? Back out from before a
        // roller nobody is.
        bool Fenced(Vector3 from, Vector3 to)
        {
            foreach (var f in fences)
            {
                Vector3 a = f.Back * (from - f.At), b = f.Back * (to - f.At);
                float near = -f.Half.z - Limbs;
                if (b.z <= near && a.z <= f.Half.z || a.z >= f.Half.z && b.z >= f.Half.z) continue;
                var q = Vector3.Lerp(a, b, Mathf.Abs(b.z - a.z) < .01f ? 0f : Mathf.Clamp01(-a.z / (b.z - a.z)));
                if (Mathf.Abs(q.x) < f.Half.x + Limbs && Mathf.Abs(q.y) < f.Half.y + High) return true;
            }
            return false;
        }

        // A piece that passes one on its feet, as the record could for the half second after it had been thrown already.
        bool Thrown(Clip c)
        {
            if (fences.Count == 0) return false;
            for (int r = 0; r < c.R.Length; r++)
            {
                if (c.R[r].Kind == On.Dive) continue;
                var p = Origin + c.R[r].P;
                bool next = r + 1 < c.R.Length && c.R[r + 1].Kind != On.Dive;
                foreach (var f in fences)
                {
                    Vector3 a = f.Back * (p - f.At), b = next ? f.Back * (Origin + c.R[r + 1].P - f.At) : a;
                    if (Mathf.Abs(a.x) > f.Half.x + Limbs || Mathf.Abs(a.y) > f.Half.y + High) continue;
                    if (a.z > -f.Half.z - .1f && a.z < f.Half.z || a.z <= 0f && b.z >= 0f) return true;
                }
            }
            return false;
        }
    }
}
