using ChessFight.PawnRush;
using UnityEngine;
using H = ChessFight.PawnRush.KingsCabinetHall;

namespace ChessFight.BotPlay
{
    // The king's cabinet's number board on the prepared ways (R1152): eight flaps swing out of a wall .7 s apart, once in nine
    // seconds, each half a metre over the one before - a stair for whoever runs up it as it opens. A person's piece over it fits
    // one moment of the nine seconds and one place in a crowd of twelve; what one does there hangs on which flap one stands on
    // and since when it has been out (RoutePilot.Flaps.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Stair
        {
            // Where one stands: on the floor before it, on flap 0..7, on its top, between them (on somebody's head).
            public const int Floor = -1, Top = H.Flaps, Between = -2;
            // s of a flap's turn from when to when it is level; how far south it reaches as it swings up; its place's sides.
            public const float LevelFrom = 2f * H.FlapSlide, LevelTill = LevelFrom + H.FlapStay;
            public const float Hinge = H.BoardZ - .2f, Lip = Hinge - H.FlapOut, HalfW = H.FlapW * .5f;
            public const float FloorX = 5.6f, FloorZ0 = 50.8f;   // the floor before it (m, in the course's own place)

            public readonly RouteLine Line = new RouteLine(2);   // who waits at its foot; the two places one goes up from
            public double NextUp;
            public readonly double[] Ready = { -1, -1 };         // when somebody last stood at that place ready to go

            // s since flap k's turn began.
            public static float Turn(int k, double T)
            {
                double u = (T - k * H.FlapEvery) % H.FlapCycle;
                return (float)(u < 0.0 ? u + H.FlapCycle : u);
            }

            // Which of them these feet stand on (feet: their height, p: the hips' place in the course's own).
            public static int At(Vector3 p, float feet)
            {
                if (feet < H.BeltTop + .3f) return Floor;
                if (feet > H.BoardTop - .15f && p.z > H.BoardZ + .15f) return Top;   // (its edge and the slit before it behind one)
                for (int k = 0; k < H.Flaps; k++)
                    if (Mathf.Abs(p.x - H.FlapX(k)) < HalfW + .1f && p.z > Lip - .15f && Mathf.Abs(feet - H.FlapTop(k)) < .2f) return k;
                return Between;
            }

            // Before it, on it or in the air over it?
            public static bool Near(Vector3 p, float feet) =>
                Mathf.Abs(p.x) < FloorX + .2f && p.z > FloorZ0 - .15f && p.z < H.BoardZ + .6f && feet > H.BeltTop - .3f && feet < H.BoardTop + 1.2f
                && (feet < H.BeltTop + .3f || p.x < H.FlapX(H.Flaps - 1) + HalfW + .3f);
        }

        public Stair Board { get; private set; }       // (null: this course has none, or it goes otherwise than it is known here)

        void FindFlaps(PawnRushSection section)
        {
            var flaps = section.GetComponentsInChildren<BoardFlap>(true);
            if (flaps.Length != H.Flaps) return;
            foreach (var f in flaps)
                for (int i = 0; i < 9; i++)
                {
                    double t = i + .3;
                    f.PoseAt(t, out _, out var turn);
                    float level = 1f - Quaternion.Angle(turn, Quaternion.identity) / 90f;
                    if (Mathf.Abs(level - H.FlapShown(f.Flap, t)) > .05f) return;
                }
            Board = new Stair();
        }
    }
}
