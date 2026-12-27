using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;
using Clock = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.BotPlay
{
    // The portrait gallery's servants' stair on the prepared ways (R1152; EyeHoles): four keepers' eyes over the stair and one at the
    // ladder on top, each lit two seconds in six. Whoever moves in a lit one for a quarter of a second is carried back to the stair's
    // foot, whoever stands or hangs still is not seen. A piece of a person's is through at one moment of all five; twelve bots
    // waited for it on the landing, up to 48 s, and went up the ladder one at a time, though it is wide enough for two (12-25). So
    // they go by the eyes' own clock: on, and still while it is lit on them (RoutePilot.Keepers.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Keepers
        {
            public const int Stairs = 4;                  // the eyes over the stair; the one after them watches the ladder
            const float Reach = Clock.EyeZone * .5f + .36f;   // m along the stair from an eye that its light falls on some part of a body
            public const float Seen = 2.55f;              // m under the ladder's top from which a climber is in the last one's light
            const float Side = .72f, Off = .27f;          // m of its two lanes from its middle; from its face to the hips that take hold

            public readonly Face Rungs;                   // the ladder: two abreast, out of the reach of each other's hands

            Keepers(Vector3 origin, float stand)
            {
                var foot = B.OnLadder(new Vector3((B.LadderX0 + B.LadderX1) * .5f, B.StairTop + .5f, B.LadderFace));
                Rungs = new Face
                {
                    Hold = origin + new Vector3(foot.x, B.StairTop + stand, foot.z - Off), Into = Vector3.forward, Along = Vector3.right,
                    Foot = origin.y + B.StairTop + stand, Top = origin.y + B.BridgeY + stand, Breath = .55f, Lanes = new[] { -Side, Side }
                };
            }

            public static Keepers Find(PawnRushSection section, Vector3 origin, float stand) =>
                section.GetComponentInChildren<EyeHoles>(false) != null ? new Keepers(origin, stand) : null;

            // On the stair, its landing, the ladder or the first step of the floor on top.
            public static bool On(Vector3 p, float feet) =>
                p.x > B.PassX0 - .1f && p.x < B.PassX1 + .1f && p.z > B.PassZ0 + .5f && p.z < B.LadderZ + 1.7f && feet > B.StairY(p.z) - .7f
                && (p.z > B.LadderFootZ - 1f || feet < B.StairY(p.z) + 1.4f);

            // s till an eye is lit (0: it is); s it still is.
            public static float Dark(int eye, double t)
            {
                float u = (float)Clock.Mod(t - Clock.EyeAt[eye] - Clock.EyeWarn, Clock.EyeCycle);
                return u < Clock.EyeLit ? 0f : Clock.EyeCycle - u;
            }
            public static float Lit(int eye, double t)
            {
                float u = (float)Clock.Mod(t - Clock.EyeAt[eye] - Clock.EyeWarn, Clock.EyeCycle);
                return u < Clock.EyeLit ? Clock.EyeLit - u : 0f;
            }

            // The eye over the stair there (-1: none), and the next one up from there with the way to its light.
            public static int Under(float z)
            {
                for (int i = 0; i < Stairs; i++) if (Mathf.Abs(z - Clock.EyeZ[i]) < Reach) return i;
                return -1;
            }
            public static int Next(float z, out float way)
            {
                for (int i = 0; i < Stairs; i++)
                {
                    way = Clock.EyeZ[i] - Reach - z;
                    if (way >= 0f) return i;
                }
                way = 99f;
                return -1;
            }

            // Where one waits on the landing who is not next at the ladder: clear of both its lanes and of the last eye on the stair.
            public static Vector3 Wait(int lane, int before) =>
                new Vector3((B.PassX0 + B.PassX1) * .5f + (lane == 0 ? -1f : 1f) * (before % 2 == 1 ? 1.55f : .6f), 0f, B.StairZ1 + .05f - .8f * (Mathf.Min(before, 3) - 1));
        }

        public Keepers Watched { get; private set; }      // (null: this course has none)
    }
}
