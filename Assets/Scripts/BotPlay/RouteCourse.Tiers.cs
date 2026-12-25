using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;

namespace ChessFight.BotPlay
{
    // The banquet hall's chocolate fountain on the prepared ways (R1152; ChocolateFlow): three round walls one on top of the other,
    // each as good to go up on one side as on another, and from the top a leap to the loft's ladder. The people's pieces go up it at
    // four or five places, all of them on its north side: twelve bots stood in line there and went down again and again with whoever
    // took hold beside them, and when five of them came together the middle one took 69 s to the top (12-25; people 15 to 67). So
    // each goes up where nobody is, near where it comes from (RoutePilot.Tiers.cs); only on the ladder is it one after another.
    public sealed partial class RouteCourse
    {
        public sealed class Tiers
        {
            public const int Count = 3;
            public const float Hang = .42f;               // m from the wall that the hips of whoever hangs on it are
            public const float Apart = 1.45f;             // m from one hold to the next: out of the reach of what the hands do (WallTurns)
            public const float Sinks = 1.2f - B.Flow;     // m/s up it against the chocolate
            public const float RunIn = B.BowlR + .75f;    // m from the middle that a jump from the buffet comes to the wall at its highest from
            public static readonly Vector3 LadderHold = new Vector3(B.Fountain.x, 0f, B.ScreenZ + B.LadderOut + Hang);

            readonly Transform content;
            double looked = -1e9;
            bool eased;

            Tiers(Transform content) => this.content = content;

            public static Tiers Find(PawnRushSection section)
            {
                var of = section.GetComponentsInChildren<ChocolateFlow>(false);
                if (of.Length != Count || Count != B.TierR.Length) return null;
                var content = section.transform.Find(GrandBanquetHallSection.ContentName);
                return new Tiers(content != null ? content : section.transform);
            }

            // The easy way's wafers wind up round it once the relief has come: no wall of it is free from foot to rim then.
            public bool Eased(double t)
            {
                if (eased || t > looked - 1.0 && t < looked + 1.0) return eased;
                looked = t;
                return eased = content.Find(B.EasyFountainName) != null;
            }

            static Vector3 Off(Vector3 p) => new Vector3(p.x - B.Fountain.x, 0f, p.z - B.Fountain.y);
            public static float Radius(Vector3 p) => Off(p).magnitude;
            // Which side of it (radians, 0 in the north, a quarter turn in the east).
            public static float Side(Vector3 p) => Mathf.Atan2(p.x - B.Fountain.x, p.z - B.Fountain.y);
            public static float Turn(float from, float to) => Mathf.DeltaAngle(from * Mathf.Rad2Deg, to * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            public static Vector3 At(float side, float radius, float y) => new Vector3(B.Fountain.x + Mathf.Sin(side) * radius, y, B.Fountain.y + Mathf.Cos(side) * radius);

            public static float Foot(int k) => k == 0 ? B.BowlTop : B.TierTop[k - 1];
            // Where the hips are of whoever hangs on a tier; and round what the floor before it goes (the top: the crown).
            public static float Hold(int k) => B.TierR[k] + Hang;
            public static float Rim(int k) => k == 0 ? B.BowlR : B.TierR[k - 1];

            // From the buffet there is a run at the bowl only from the north and from the south: in the west is the hall's wall, in the
            // east the buffet's edge.
            public static bool RunsIn(float side) => Mathf.Abs(Mathf.Sin(side)) * RunIn < B.BuffetX1 - B.Fountain.x - .45f;

            // The tier those feet are before (Count: on top of it; -1: not at it).
            public static int Before(Vector3 p, float feet)
            {
                if (p.x > B.BuffetX1 + .1f || p.x < B.HallX0 || p.z < B.BuffetZ0 || p.z > B.BuffetZ1 + .1f || feet < B.BuffetY - .3f) return -1;
                float r = Radius(p);
                for (int k = Count; k > 0; k--) if (Mathf.Abs(feet - Foot(k)) < .4f) return r < Rim(k) + .35f ? k : -1;
                return feet < B.BowlTop + .4f ? 0 : -1;
            }
        }

        public Tiers Choc { get; private set; }       // (null: this course has none)
    }
}
