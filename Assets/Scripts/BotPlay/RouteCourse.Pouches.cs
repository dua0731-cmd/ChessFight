using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using Shape = ChessFight.PawnRush.KangarooPouchShape;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.BotPlay
{
    // The menagerie's three kangaroos on the prepared ways (R1121; PouchKangaroo): whoever is in a pouch as it shuts comes over the
    // ha-ha in it, one at a time, and one of the three is always open. A person's piece fits the one cycle it was made in, and one
    // seat: six of six bots stood before them for a whole match (12-26). So the bots go by the kangaroos' own clock
    // (RoutePilot.Pouches.cs), in a line before each.
    public sealed partial class RouteCourse
    {
        public sealed class Pouches
        {
            public const int Ranks = 4;                   // places in the line before each
            public const float Air = .58f;                // s from the leap till the feet are down in it
            public const float Near = 1.05f, Far = 2.7f;  // m from its middle a leap can begin: over its lip by then, and still as far as it
            const float Stand = 1.95f, RankApart = 1.05f; // m before its middle that the next one waits; the others behind
            const float First = T.RooOpen + .32f, Last = T.RooShut - .22f;   // s into its cycle feet may come down in it (sooner they are shoved out from under it as it lands)
            const float Sits = 1.2f;                      // s into its cycle that it sits with its pouch held open
            const float Before = 60f;                     // degrees from straight ahead of it that a leap may come from: there the rim is low

            readonly PouchKangaroo[] roos = new PouchKangaroo[T.RooR.Length];
            readonly double phase;
            readonly Vector3 shift;                       // from the section's frame to the course's
            readonly Vector3[] seat, ahead;
            public readonly RouteSeats Rides = new RouteSeats(T.RooR.Length, 1), Places = new RouteSeats(T.RooR.Length, Ranks);

            Pouches(PouchKangaroo[] all, Vector3 origin)
            {
                foreach (var r in all) roos[r.Index] = r;
                phase = WayDangers.PhaseOf(roos[0]);
                shift = WayDangers.StartPositionOf(roos[0]) - origin - T.RooHome(0);
                seat = new Vector3[Count];
                ahead = new Vector3[Count];
                for (int i = 0; i < Count; i++)
                {
                    var at = KangarooTable.Root(i, Sits, out float yaw);
                    seat[i] = at + Quaternion.Euler(0f, yaw, 0f) * KangarooTable.At(i, Sits).Seat + shift;
                    ahead[i] = T.Ahead(yaw);
                }
            }

            public static Pouches Find(PawnRushSection section, Vector3 origin)
            {
                var all = section.GetComponentsInChildren<PouchKangaroo>(true);
                if (all.Length != T.RooR.Length) return null;
                foreach (var r in all) if (!r.isActiveAndEnabled) return null;
                return new Pouches(all, origin);
            }

            public int Count => roos.Length;
            public float Cycle => T.RooCycle;
            public Vector3 Seat(int i) => seat[i];
            public Vector3 Ahead(int i) => ahead[i];
            // A place before pouch i: rank 0 goes next.
            public Vector3 Place(int i, int rank) => new Vector3(seat[i].x, T.L1 + shift.y, seat[i].z) + ahead[i] * (Stand + RankApart * rank);

            // On the floor before them?
            public bool There(Vector3 p, float feet)
            {
                if (Mathf.Abs(feet - T.L1 - shift.y) > .5f) return false;
                for (int i = 0; i < Count; i++)
                    if (Flat(p - Place(i, 1)).sqrMagnitude < 5.5f * 5.5f) return true;
                return false;
            }

            public bool Over(float feet) => feet > T.L2 + shift.y - .5f;

            float Into(int i, double t) => T.RooPhase(i, t + phase);
            // Do feet that come down in it then stay in it?
            public bool Takes(int i, double t) { float u = Into(i, t); return u >= First && u <= Last; }
            // s till it does next.
            public float Next(int i, double t) { float u = Into(i, t); return u <= Last ? Mathf.Max(0f, First - u) : T.RooCycle - u + First; }

            // s till it is shut again after its present opening, or the one that is about to begin (0: it is away).
            public float Shuts(int i, double t) { float u = Into(i, t); return u < T.RooShut ? T.RooShut - u : u > T.RooCycle - 1.2f ? T.RooCycle - u + T.RooShut : 0f; }

            // Somebody else sits in it.
            public bool Full(int i, RagdollPawn me)
            {
                var r = roos[i].Rider;
                return r != null && !(r is Object o && o == null) && !Mine(i, me);
            }

            public bool Mine(int i, RagdollPawn me) => roos[i].Rider is RagdollDriver d && d != null && d.Pawn == me;

            public bool From(int i, Vector3 p) => Vector3.Angle(Flat(p - seat[i]), ahead[i]) < Before;

            public bool Rim(Vector3 p, float feet, int i) => feet - T.L1 - shift.y > .3f && Flat(p - seat[i]).sqrMagnitude < 1.3f * 1.3f;

            // The pouch those feet are in (-1: none).
            public int In(Vector3 p, float feet, double t)
            {
                for (int i = 0; i < Count; i++)
                {
                    if (Flat(p - seat[i]).sqrMagnitude > 4f) continue;
                    float u = Into(i, t);
                    if (u >= T.RooShut) continue;
                    roos[i].PouchAt(t + phase, out var at, out var turn);
                    var q = Quaternion.Inverse(turn) * (new Vector3(p.x, feet, p.z) - shift - at);
                    if (Shape.Out(q) < 1f && q.y > -.3f && q.y < .5f) return i;
                }
                return -1;
            }
        }

        public Pouches Roos { get; private set; }     // (null: this course has none)
    }
}
