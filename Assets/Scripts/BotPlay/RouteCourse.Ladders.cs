using ChessFight.PawnRush;
using UnityEngine;
using H = ChessFight.PawnRush.KingsCabinetHall;

namespace ChessFight.BotPlay
{
    // The king's cabinet's three rolling ladders on the prepared ways (R1152): each stands 1.2 of every 7.2 seconds at either end
    // of its stage, a stage a metre and a half over the one before. A person's piece fits one of those moments and is alone
    // there; twelve bots take both ends by turns, by the ladders' own clock (RoutePilot.Ladders.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Rungs
        {
            public const int Stages = 3;
            // Where one stands: before ladder k (0..2), on the strip it leads up to (Over + k), nowhere of it.
            public const int Over = Stages, None = -1;
            public readonly RouteLine[] Lines = { new RouteLine(2), new RouteLine(2), new RouteLine(2) };   // (their spots: a ladder's two ends)

            public static float Cw(Vector3 p) => Mathf.Atan2(p.x - H.CX, p.z - H.CZ) * Mathf.Rad2Deg;
            public static float Out(Vector3 p) => new Vector2(p.x - H.CX, p.z - H.CZ).magnitude;
            public static Vector3 Outward(float cw) => new Vector3(Mathf.Sin(cw * Mathf.Deg2Rad), 0f, Mathf.Cos(cw * Mathf.Deg2Rad));
            public static float EndCw(int k, int end) => H.StageCw[k] + (end == 0 ? H.LadderFrom : H.LadderTo);

            // s since ladder k last came to stand at that end of its stage (it stands there LadderDwell).
            public static float Stood(int k, int end, double T)
            {
                double u = (T - k * H.LadderTravel - end * (H.LadderDwell + H.LadderTravel)) % H.LadderCycle;
                return (float)(u < 0.0 ? u + H.LadderCycle : u);
            }

            // feet: their height, p: the hips' place, both in the course's own.
            public static int At(Vector3 p, float feet)
            {
                float cw = Cw(p), r = Out(p);
                if (r < H.StageIn || r > H.R || cw > H.StageCw[Stages]) return None;
                for (int k = 0; k < Stages; k++)
                {
                    // (the number board's top is the first one's floor as well)
                    if (Mathf.Abs(feet - H.StageY(k)) < .35f && r < H.StageMid && cw < H.StageCw[k + 1] && (k == 0 ? p.z > H.BoardZ + .15f || cw > H.StageCw[0] : cw > H.StageCw[k])) return k;
                    if (Mathf.Abs(feet - H.StageY(k + 1)) < .35f && r >= H.StageMid - .1f && cw > H.StageCw[k] - .5f && cw <= H.StageCw[k + 1]) return Over + k;
                }
                return None;
            }

            // Before them, on them or in the air between?
            public static bool Near(Vector3 p, float feet)
            {
                float cw = Cw(p), r = Out(p);
                if (r < H.StageIn - .3f || r > H.R + .1f || cw < 5f || cw > H.StageCw[Stages] + .5f || cw < H.StageCw[0] && p.z < H.BoardZ + .15f) return false;
                int k = cw < H.StageCw[1] ? 0 : cw < H.StageCw[2] ? 1 : 2;
                return feet > H.StageY(k) - .5f && feet < H.StageY(k + 1) + 1.2f;
            }
        }

        public Rungs Ladders { get; private set; }     // (null: this course has none, or they go otherwise than it is known here)

        void FindLadders(PawnRushSection section)
        {
            var ladders = section.GetComponentsInChildren<RollingLadder>(true);
            if (ladders.Length != Rungs.Stages) return;
            foreach (var l in ladders)
                for (int i = 0; i < 7; i++)
                {
                    double t = i * 1.03 + .3;
                    l.PoseAt(t, out _, out var turn);
                    float cw = H.LadderCw(l.Stage, t) - H.StageCw[l.Stage] - H.LadderFrom;
                    if (Mathf.Abs(Mathf.DeltaAngle(turn.eulerAngles.y, cw)) > .5f) return;
                }
            Ladders = new Rungs();
        }
    }
}
