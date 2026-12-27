using System;
using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalWaterGardenBuilder;
using R = ChessFight.Network.RoyalWaterGardenRules;

namespace ChessFight.BotPlay
{
    // The water garden's boat crossing on the prepared ways (R1152; BoatLanes): four lanes of two boats each, whose ways and speeds
    // are drawn anew for every match. So a person's piece from boat to boat fits next to no other match: the middle bot was 60 s from
    // the quay to the yard where people who do not fall in are over in ten (12-24). The lanes' rule is known and everybody can
    // see where the boats go: a bot works out from it which boats it is over by soonest, like somebody who watches them for a
    // moment (RoutePilot.Boats.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Boats
        {
            public const int Lanes = R.Lanes, Each = R.BoatsPerLane, Places = 4;
            public const float Flight = .66f;             // s from one deck to the next (a level jump)
            public const float DeckX = (float)R.BoatLength * .5f - .45f, DeckZ = 1.2f;   // m from its middle that one stands on a boat, along and across
            public const float QuayZ = 33f, YardZ = 48.6f;
            const float QuayX = 9.6f, YardX = 13.2f;      // m either side of the middle
            const float Dry = 17f;                        // m from the middle where a rider's head meets the tunnel's falls
            const float Walks = 2.9f;                     // m/s along a deck or the quay
            const float RunUp = .42f, Lands = .85f;       // s before a jump; from a landing till the next one can be made
            const double Step = .1, Look = 14.0;          // s ahead
            // Where one comes down on a boat, in the way it slides on from there: it still has the other boat's speed (5 m/s and more
            // between them) and is 1.1 m on till it stands.
            const float SlideBack = -2.1f, SlideOn = .9f, Wide = .5f;
            static readonly float[] Seat = { -1.1f, -.2f, -2f, .6f };   // (the places of a crowd in the same way)

            readonly BoatLanes lanes;
            readonly GardenBoat[,] of;
            readonly double[] phase = new double[Lanes * Each];
            readonly Vector3 origin;
            readonly RouteSeats seats = new RouteSeats(Lanes * Each, Places);

            Boats(BoatLanes lanes, GardenBoat[,] of, Vector3 origin)
            {
                this.lanes = lanes;
                this.of = of;
                this.origin = origin;
                for (int i = 0; i < Lanes * Each; i++) phase[i] = WayDangers.PhaseOf(of[i / Each, i % Each]);
            }

            public static Boats Find(PawnRushSection section)
            {
                var all = section.GetComponentInChildren<BoatLanes>(true);
                if (all == null || !all.isActiveAndEnabled) return null;
                var origin = section.transform.position;
                var of = new GardenBoat[Lanes, Each];
                foreach (var b in all.GetComponentsInChildren<GardenBoat>(true))
                {
                    int lane = 0;
                    for (int i = 1; i < Lanes; i++) if (Mathf.Abs(B.LaneZ[i] + origin.z - b.transform.position.z) < Mathf.Abs(B.LaneZ[lane] + origin.z - b.transform.position.z)) lane = i;
                    // (which of its lane's two it is: it says so only by where it goes)
                    int n = WayDangers.Read<int>(b, "boat");
                    if (n < 0 || n >= Each || of[lane, n] != null) return null;
                    of[lane, n] = b;
                }
                foreach (var b in of) if (b == null) return null;
                return new Boats(all, of, origin);
            }

            public bool Going => lanes.Lanes != null && lanes.Lanes.Length >= Lanes;

            // The middle of a boat along its lane, and how fast it goes there (section frame, east).
            public float X(int lane, int n, double t) =>
                of[lane, n].Moored ? of[lane, n].Afloat.x - origin.x : (float)R.BoatX(lanes.Lanes[lane], n, t + phase[lane * Each + n]);

            public float Speed(int lane, int n) => of[lane, n].Moored ? 0f : lanes.Lanes[lane].Dir * (float)lanes.Lanes[lane].Speed;

            public static float LaneZ(int lane) => B.LaneZ[lane];

            // Which boat those feet are on, or over (lane -1: none), and where from its middle.
            public int On(Vector3 p, float feet, double t, out int n, out float l)
            {
                n = 0;
                l = 0f;
                if (feet < B.Upper - .6f || feet > B.Upper + 1.3f) return -1;
                for (int lane = 0; lane < Lanes; lane++)
                {
                    if (Mathf.Abs(p.z - B.LaneZ[lane]) > DeckZ + .2f) continue;
                    for (n = 0; n < Each; n++)
                    {
                        l = p.x - X(lane, n, t);
                        if (Mathf.Abs(l) < (float)R.BoatLength * .5f + .15f) return lane;
                    }
                }
                n = 0;
                return -1;
            }

            public static bool AtQuay(Vector3 p, float feet) =>
                Mathf.Abs(feet - B.Upper) < .4f && p.x > -10.1f && p.x < 10.3f && p.z > 26.8f && p.z < QuayZ + .2f;

            public static bool AtYard(Vector3 p, float feet) => Mathf.Abs(feet - B.Upper) < .5f && p.z > YardZ - .15f && Mathf.Abs(p.x) < 14.4f;

            // One jump of a crossing: when, from where (the quay: along it; a boat: from its middle), on to which boat (lane Lanes: the
            // yard) and which place on it.
            public struct Jump { public double At; public float From, To; public int Lane, Boat, Place; }

            struct Node { public double T; public float X; public int Lane, Boat, First; public bool Done; }
            readonly Node[] nodes = new Node[48];
            readonly Jump[] firsts = new Jump[16];

            // The first jump of the soonest way over from there (lane -1: the quay). `ready`: s till it can jump at all.
            public bool Next(Vector3 p, int lane, int n, double t, float ready, RoutePilot who, out Jump first, out double over)
            {
                first = default;
                over = double.PositiveInfinity;
                int count = 1, starts = 0;
                nodes[0] = new Node { T = t, X = lane < 0 ? p.x : p.x - X(lane, n, t), Lane = lane, Boat = n, First = -1 };
                while (true)
                {
                    int at = -1;
                    for (int i = 0; i < count; i++) if (!nodes[i].Done && (at < 0 || nodes[i].T < nodes[at].T)) at = i;
                    if (at < 0) return false;
                    var from = nodes[at];
                    nodes[at].Done = true;
                    if (from.Lane == Lanes) { first = firsts[from.First]; over = from.T; return true; }
                    bool shore = from.Lane == Lanes - 1;
                    for (int b = 0; b < (shore ? 1 : Each); b++)
                        for (int seat = 0; seat < (at == 0 && !shore ? Places : 1); seat++)
                        {
                            int thing = (from.Lane + 1) * Each + b;
                            if (at == 0 && !shore && !seats.Open(thing, seat, who, t)) continue;
                            int found = 0;
                            bool was = false;
                            for (double s = at == 0 ? ready : Lands; s < Look && found < 2; s += Step)
                            {
                                bool ok = Reach(from, b, at == 0 && !shore ? Seat[seat] : float.NaN, from.T + s, (float)s, out float leave, out float land);
                                if (ok && !was && count < nodes.Length && (at > 0 || starts < firsts.Length) && (at == 0 || !Had(count, from.Lane + 1, b, from.T + s + Flight, land)))
                                {
                                    found++;
                                    int f = from.First;
                                    if (at == 0) { f = starts++; firsts[f] = new Jump { At = from.T + s, From = leave, To = land, Lane = from.Lane + 1, Boat = b, Place = seat }; }
                                    nodes[count++] = new Node { T = from.T + s + Flight, X = land, Lane = from.Lane + 1, Boat = b, First = f };
                                }
                                was = ok;
                            }
                        }
                }
            }

            // On that boat about then and about there by another way already: what goes on from it is the same. (Without this the
            // sixteen first jumps - two boats, four places, two times - filled the search with sixteen times the same boats, and at
            // two of five moments it found no way over where there was one: a match's bots all stood at the quay for a minute, 12-25.)
            bool Had(int count, int lane, int b, double t, float x)
            {
                for (int i = 1; i < count; i++)
                    if (nodes[i].Lane == lane && nodes[i].Boat == b && Math.Abs(nodes[i].T - t) < .5 && Mathf.Abs(nodes[i].X - x) < 1.2f) return true;
                return false;
            }

            // Can it jump at `t`, having had `s` seconds to walk to where from? `seat`: the place it is to come down on (NaN: any).
            bool Reach(in Node from, int b, float seat, double t, float s, out float leave, out float land)
            {
                leave = land = 0f;
                bool quay = from.Lane < 0, shore = from.Lane == Lanes - 1;
                float own = quay ? 0f : X(from.Lane, from.Boat, t), v = quay ? 0f : Speed(from.Lane, from.Boat);
                float can = Walks * s, lo = from.X - can, hi = from.X + can;
                if (quay) { lo = Mathf.Max(lo, -QuayX); hi = Mathf.Min(hi, QuayX); }
                else { lo = Mathf.Max(lo, Mathf.Max(-DeckX, -Dry - own)); hi = Mathf.Min(hi, Mathf.Min(DeckX, Dry - own)); }
                float to = 0f, a, z;
                if (shore) { a = -YardX; z = YardX; }
                else
                {
                    to = X(from.Lane + 1, b, t + Flight);
                    float on = v - Speed(from.Lane + 1, b) >= 0f ? 1f : -1f, back = SlideBack, over = SlideOn;
                    if (!float.IsNaN(seat)) { back = seat - .35f; over = seat + .35f; }
                    a = Mathf.Max(to + Mathf.Min(back * on, over * on), -Dry + 1f);
                    z = Mathf.Min(to + Mathf.Max(back * on, over * on), Dry - 1f);
                }
                float drift = own + v * Flight;
                lo = Mathf.Max(lo, a - drift);
                hi = Mathf.Min(hi, z - drift);
                if (hi - lo < (float.IsNaN(seat) ? Wide : .3f)) return false;
                leave = Mathf.Clamp(from.X, lo + .15f, hi - .15f);
                land = leave + drift - to;
                return true;
            }

            public void Take(in Jump j, RoutePilot who, double t) { if (j.Lane < Lanes) seats.Take(j.Lane * Each + j.Boat, j.Place, who, t); }

            public void Leave(RoutePilot who) => seats.Leave(who);

            // s it takes to be in its run over an edge that is `dz` m off.
            public static float Ready(float dz) => Mathf.Max(0f, dz - 1.2f) / Walks + RunUp;
        }

        public Boats Crossing { get; private set; }    // (null: this course has none)
    }
}
