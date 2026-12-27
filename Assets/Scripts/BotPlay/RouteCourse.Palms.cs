using ChessFight.PawnRush;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.BotPlay
{
    // The menagerie's four orangutans on the prepared ways (R1121; OrangutanBody, OrangutanHand): up the chess table's steps nobody
    // gets but in their hands. Whoever stands in one of the two squares on a step is lifted, from the right one a step up, from the
    // wrong one a step down, and which is right the round decides: that nobody knows till one of them has shown it. The hands go
    // when somebody is there, not by a clock, so a person's piece over them is worth nothing at another time (RoutePilot.Palms.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Palms
        {
            public const int Spots = 4, Waits = 8;        // on a palm at once; places beyond the squares for those who come after
            const float Spot = .34f;                      // m from the palm's middle, sideways and ahead
            const float Tells = 1.45f;                    // s into its trip that everybody sees which way a hand swings
            public const float Aloft = 1.15f;             // ... that it is over the heads of whoever steps into the square

            readonly OrangutanHands hands;
            readonly Vector3 shift;                       // from the section's frame to the course's
            public readonly RouteSeats Seats = new RouteSeats(2 * T.Orangs, Spots), Line = new RouteSeats(T.Orangs, Waits);

            Palms(OrangutanHands all, Vector3 origin)
            {
                hands = all;
                shift = WayDangers.StartPositionOf(all[0]) - origin - T.PalmHome(0, 0);
            }

            public static Palms Find(PawnRushSection section, Vector3 origin)
            {
                var all = section.GetComponentInChildren<OrangutanHands>(true);
                if (all == null || !all.isActiveAndEnabled || all.Count != 2 * T.Orangs) return null;
                for (int k = 0; k < all.Count; k++) if (all[k] == null) return null;
                return new Palms(all, origin);
            }

            public static int Steps => T.Orangs;
            OrangutanHand Hand(int step, int square) => hands[2 * step + square];

            // The step of the table those feet are on (-1: none; Steps: over it, by the observatory).
            public int Step(Vector3 p, float feet, float slack = .5f)
            {
                var q = p - shift;
                float up = feet - shift.y, bearing = T.Bearing(q), r = T.Radius(q);
                if (r < T.TierR0 - .5f || r > T.TierR1 + .5f || bearing > T.StepB0[0] || bearing < T.StepB1[T.Orangs - 1] - 12f) return -1;
                if (up > T.L3 - slack) return T.Orangs;
                for (int o = 0; o < T.Orangs; o++) if (Mathf.Abs(up - T.StepY[o]) < slack && bearing < T.StepB0[o] + 1.5f && bearing > T.StepB1[o] - 1.5f) return o;
                return -1;
            }

            public Vector3 Square(int step, int square) => T.PalmHome(step, square) + shift;
            Vector3 By(int step, float right, float ahead) => T.OrangTurn(step) * new Vector3(right, 0f, ahead);
            public Vector3 Toward(int step) => By(step, 0f, -1f);       // to the orangutan
            public Vector3 Place(int step, int square, int spot) => Square(step, square) + By(step, spot % 2 == 0 ? -Spot : Spot, spot < 2 ? -Spot : Spot);
            // Beyond the squares, toward the cage's middle, two abreast.
            public Vector3 Wait(int step, int k) => Square(step, 0) + By(step, k % 2 == 0 ? -.55f : .55f, 1.7f + k / 2 * 1.05f);

            public bool Gone(int step, int square) => Hand(step, square).Withdrawn;

            // The right square of a step as far as everybody can see (-1: not yet).
            public int Right(int step, double t)
            {
                for (int h = 0; h < 2; h++) if (Gone(step, h)) return 1 - h;
                for (int h = 0; h < 2; h++) if (Hand(step, h).Into(t) > Tells) return Hand(step, h).Way == T.OrangWay.Up ? h : 1 - h;
                return -1;
            }

            // s into its trip (-1: its hand lies still).
            public float Into(int step, int square, double t) => Hand(step, square).Into(t);

            // The hand somebody at p is being carried in (-1: none), as step * 2 + square.
            public int Aboard(Vector3 p, float feet, Vector3 origin, double t)
            {
                for (int k = 0; k < hands.Count; k++)
                {
                    var h = hands[k];
                    float u = h.Into(t);
                    if (u < 0f || u >= T.HandOpen(h.Way)) continue;
                    var q = Quaternion.Inverse(h.transform.rotation) * (new Vector3(p.x, feet, p.z) + origin - h.transform.position);
                    if (Mathf.Abs(q.x) < T.Palm * .5f + .3f && Mathf.Abs(q.z) < T.Palm * .5f + .3f && q.y > -.35f && q.y < T.HandRim + .4f) return k;
                }
                return -1;
            }
        }

        public Palms Table { get; private set; }      // (null: this course has none)
    }
}
