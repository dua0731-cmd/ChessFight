using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.BotPlay
{
    // The ice pond's skating carousel on the prepared ways (R1120; SkateCarousel): the lane that is cut into the ice is crossed
    // hanging from one of the six bars of a turning frame, four seconds from its south edge to its north one. In the first match on
    // it (12-26) four of four bots stood at that edge for sixteen minutes. Every person's ride was a jump with the hands out as a
    // bar came by, and which one or when their pieces do not say: so the bots go by the bars' own clock (RoutePilot.Carousel.cs),
    // each from a place of its own along the edge.
    public sealed partial class RouteCourse
    {
        public sealed class Carousel
        {
            public const int Spots = 6;
            // How far from the hub it stands: in a jump with the grab held the palms come up .3 m before the body (measured in the
            // game, 12-26: from .45 m they stayed .02 to .1 m short of the bar), and there the bars go round.
            public const float Stand = T.RArm + .3f;
            // The places, degrees round the hub (0 east, 90 north), first the one the bars reach first; a body and a half apart.
            const float First = 291f, Apart = 8f;
            // Let go of at this bearing, a metre over the far ice (people: at 105 to 120, all of them down on it .3 s later).
            public const float Off = 114f;
            const float Around = 38f, Near = 5.5f, Far = 11.5f;      // where it goes for it from: degrees round the middle place, m from the hub
            public readonly SkateCarousel Frame;
            readonly Dictionary<Collider, int> bars = new Dictionary<Collider, int>();
            readonly double phase;
            readonly Vector3 hub;                                     // on the ice, in the course's frame
            public readonly RouteSeats Places = new RouteSeats(1, Spots), Riders = new RouteSeats(T.Arms, 1);

            Carousel(SkateCarousel frame, Vector3 origin)
            {
                Frame = frame;
                phase = WayDangers.PhaseOf(frame);
                hub = frame.transform.position - origin;
                foreach (var c in frame.GetComponentsInChildren<Collider>(true))
                {
                    if (c.isTrigger || !GrabOnlySurface.Marks(c)) continue;
                    var at = Quaternion.Inverse(frame.transform.rotation) * (c.transform.position - frame.transform.position);
                    // (an arm built at 60 j degrees is at 60 j less the frame's yaw: T.ArmAngle)
                    bars[c] = (Mathf.RoundToInt(Mathf.Atan2(at.z, at.x) * Mathf.Rad2Deg / (360f / T.Arms)) + T.Arms) % T.Arms;
                }
            }

            public static Carousel Find(PawnRushSection section, Vector3 origin)
            {
                foreach (var frame in section.GetComponentsInChildren<SkateCarousel>(true))
                {
                    if (!frame.isActiveAndEnabled) continue;
                    var c = new Carousel(frame, origin);
                    if (c.bars.Count == T.Arms) return c;
                }
                return null;
            }

            static float Degrees(Vector3 d) => Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;
            static Vector3 Way(float deg) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), 0f, Mathf.Sin(deg * Mathf.Deg2Rad));
            static float Bearing(int i) => First - Apart * i;

            // Round the hub, degrees from -90 (south) on the way the bars go: 0 there, 90 west, 180 north.
            public float Gone(Vector3 p) => Mathf.Repeat(270f - Degrees(p - hub) + 60f, 360f) - 60f;
            public float Radius(Vector3 p) => new Vector2(p.x - hub.x, p.z - hub.z).magnitude;
            public Vector3 Spot(int i) => hub + Way(Bearing(i)) * Stand;
            public Vector3 Into(int i) => -Way(Bearing(i));
            public static float OffGone => 270f - Off;

            // On the ice before the lane, near enough to go for a bar.
            public bool Before(Vector3 p, float feet) => p.z < hub.z + T.LaneZ0 - T.K.y - .1f && Mathf.Abs(feet - hub.y) < .5f && Radius(p) > Near && Radius(p) < Far
                && Mathf.Abs(Mathf.DeltaAngle(Degrees(p - hub), Bearing(0) - Apart * (Spots - 1) * .5f)) < Around;

            // Seconds till a bar's middle comes by that place, and which bar.
            public float Next(int i, double t, out int bar)
            {
                bar = -1;
                float best = float.MaxValue;
                for (int j = 0; j < T.Arms; j++)
                {
                    float s = Mathf.Repeat(T.ArmAngle(t + phase, j) - Bearing(i), 360f) / 360f * T.Turn;
                    if (s >= best) continue;
                    best = s;
                    bar = j;
                }
                return best;
            }

            // The bar that pawn hangs on (-1: none).
            public int Held(RagdollPawn pawn)
            {
                for (int i = 0; i < 2; i++)
                {
                    var hand = i == 0 ? pawn.handL : pawn.handR;
                    if (hand != null && hand.IsHolding && hand.HeldCollider != null && bars.TryGetValue(hand.HeldCollider, out int j)) return j;
                }
                return -1;
            }

            public bool Free(int bar, RagdollPawn but)
            {
                foreach (var p in RagdollPawn.All) if (p != null && p != but && Held(p) == bar) return false;
                return true;
            }

            // Was that stretch of a piece in the air a ride on it? (from the lane's one side to the other with a hand on something)
            public bool Carried(Clip c, in RouteBook.Hop h)
            {
                int n = 0;
                for (int j = h.A + 1; j < h.B; j++)
                {
                    if ((c.R[j].Keys & RouteBook.Hold) == 0) continue;
                    n++;
                    float r = Radius(c.R[j].P);
                    if (r < T.RArm - 1.5f || r > T.RArm + 1.5f) return false;
                }
                return n > 16;
            }
        }

        public Carousel Skate { get; private set; }   // (null: this course has none)
    }
}
