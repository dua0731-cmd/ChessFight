using System;
using ChessFight.PawnRush;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.BotPlay
{
    // The ice pond's moat on the prepared ways (R1120; PondFloe, EaveSnow): from the jetty by two rings of floes that go round
    // against each other to the pavilion's wall, up it and over the roof, whose sweeping cart comes by every six seconds. A piece is
    // tied to the very floes a person stood on, and the same two come together once in nine minutes: of twenty-four bots two got
    // over in forty-five seconds (12-26). Any floe is as good as any other, and all of them go by the clock: so the bots go by that
    // (RoutePilot.Floes.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Floes
        {
            public const float Air = .68f;                // s a hop on the level takes
            public const float Pull = 5f, Ease = 3f;      // m/s² the air has to give one for it at most (it has 6.5), and had better
            const float Top = .05f, Half = T.Floe * .5f, Foot = .16f;      // over the ice; half a floe; how far over its rim feet still stand
            const float Inside = .4f;                     // m from its middle one had better come down
            public const float Brink = T.RMoat + .28f;    // m from the pavilion's middle one stands on the jetty before a hop
            public static readonly int Count = T.RingN[0] + T.RingN[1];
            const int Lanes = 3, Ranks = 4;
            const float LaneApart = 1.25f, RankApart = 1.15f;
            const float Up = .35f, Climb = 2.3f;          // s from the hop at the wall till it hangs there; till it stands on the roof
            const float SnowBefore = T.RoofSnowAhead / 60f + .1f, SnowAfter = T.SnowFall + .08f;

            readonly double phase;
            readonly Vector3 mid;                         // the pavilion's middle on the ice, in the course's frame
            public readonly RouteSeats Ice = new RouteSeats(T.RingN[0] + T.RingN[1], 1), Places = new RouteSeats(1, Lanes * Ranks);

            Floes(PondFloe one, Vector3 origin)
            {
                phase = WayDangers.PhaseOf(one);
                mid = WayDangers.StartPositionOf(one) - origin;
            }

            public static Floes Find(PawnRushSection section, Vector3 origin)
            {
                var all = section.GetComponentsInChildren<PondFloe>(true);
                if (all.Length != Count) return null;
                foreach (var f in all) if (!f.isActiveAndEnabled) return null;
                return new Floes(all[0], origin);
            }

            static int Ring(int id) => id < T.RingN[0] ? 0 : 1;
            static float Degrees(Vector3 d) => Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;

            public float Radius(Vector3 p) => new Vector2(p.x - mid.x, p.z - mid.z).magnitude;
            public float Bearing(Vector3 p) => Mathf.Repeat(Degrees(p - mid), 360f);
            public Vector3 Out(Vector3 p) => Flat(p - mid).normalized;
            float Angle(int id, double t) => T.FloeAngle(t + phase, Ring(id), Ring(id) == 0 ? id : id - T.RingN[0]);
            public static bool Outer(int id) => id >= 0 && Ring(id) == 0;
            public static int First(int ring) => ring == 0 ? 0 : T.RingN[0];
            public static int End(int ring) => ring == 0 ? T.RingN[0] : Count;

            // The middle of its top.
            public Vector3 At(int id, double t) => mid + T.Dir(Angle(id, t)) * T.RingR[Ring(id)] + Vector3.up * Top;

            // m/s of whoever stands on it there.
            public Vector3 Carried(int id, Vector3 p)
            {
                float w = T.RingV[Ring(id)] / T.RingR[Ring(id)];
                var d = p - mid;
                return new Vector3(-d.z * w, 0f, d.x * w);
            }

            // Across it from its middle: out from the pavilion, and along the ring.
            Vector2 On(int id, Vector3 p, double t)
            {
                float a = Angle(id, t);
                var d = p - At(id, t);
                Vector3 o = T.Dir(a), l = new Vector3(-o.z, 0f, o.x);
                return new Vector2(Vector3.Dot(d, o), Vector3.Dot(d, l));
            }

            // Which floe those feet are on (-1: none).
            public int Under(Vector3 p, float feet, double t)
            {
                if (Mathf.Abs(feet - mid.y) > .45f) return -1;
                float r = Radius(p);
                if (r > T.RingR[0] + 1.3f || r < T.RingR[1] - 1.3f) return -1;
                for (int k = 0; k < Count; k++)
                {
                    var q = On(k, p, t);
                    if (Mathf.Abs(q.x) < Half + Foot && Mathf.Abs(q.y) < Half + Foot) return k;
                }
                return -1;
            }

            // The place on it, at that time, that is nearest to another one.
            public Vector3 Nearest(int id, Vector3 to, double t, float inside = Inside)
            {
                float a = Angle(id, t);
                var q = On(id, to, t);
                Vector3 o = T.Dir(a), l = new Vector3(-o.z, 0f, o.x);
                return At(id, t) + o * Mathf.Clamp(q.x, -inside, inside) + l * Mathf.Clamp(q.y, -inside, inside);
            }

            // m/s² the air has to give for a hop from there, at that speed, on to it.
            public float Needs(int id, Vector3 p, Vector3 v, double t, out Vector3 to)
            {
                to = Nearest(id, p + v * Air, t + Air);
                return 2f * Flat(to - p - v * Air).magnitude / (Air * Air);
            }

            // ---- the jetty

            Vector3 JettyOut => T.Dir(T.JettyA);
            Vector3 JettySide => new Vector3(-JettyOut.z, 0f, JettyOut.x);
            public float Beside(Vector3 p) => Vector3.Dot(p - mid, JettySide);
            public float Before(Vector3 p) => Vector3.Dot(p - mid, JettyOut);
            public bool OnJetty(Vector3 p, float feet, float far) => Mathf.Abs(feet - mid.y) < .45f && Mathf.Abs(Beside(p)) < T.JettyW * .5f + .25f && Before(p) > T.RMoat - .3f && Before(p) < far;

            // The places before the moat, those at its brink first; the floes come by from the west.
            public Vector3 Place(int k)
            {
                float back = Brink + RankApart * (k / Lanes), side = LaneApart * (1 - k % Lanes);
                return mid + JettyOut * back + JettySide * side;
            }

            public static bool Front(int place) => place >= 0 && place < Lanes;

            // Whose turn it is at the brink. The floes come by the first lane first, and whoever had just come into that took each of
            // them: the one in the second stood there for 37 s while eight went before it (12-28). So whoever has stood there a good
            // while less lets a floe go by for one further along - not for ever: that one may have no way on to it.
            const double Later = 4.0, LetsBy = 10.0;      // s longer it has stood there; s after which one lets nobody before it any more
            readonly object[] fronts = new object[Lanes];
            readonly double[] since = new double[Lanes], seen = new double[Lanes];

            public void AtBrink(int lane, object who, double t)
            {
                if (!ReferenceEquals(fronts[lane], who) || Math.Abs(t - seen[lane]) > 1.0) { fronts[lane] = who; since[lane] = t; }
                seen[lane] = t;
            }

            public bool Owes(int lane, double t)
            {
                double mine = t - since[lane];
                if (mine > LetsBy) return false;
                for (int k = lane + 1; k < Lanes; k++)
                    if (fronts[k] != null && Math.Abs(t - seen[k]) < .3 && t - since[k] > mine + Later) return true;
                return false;
            }
            public Vector3 Over => -JettyOut;

            // ---- the wall and the roof

            // Does neither the bridge hang over the wall there, nor the cart's snow come down on whoever goes up it from then on?
            public bool Clear(float deg, double t)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(deg, T.BridgeA)) < 34f) return false;
                double from = t + Up - SnowAfter, to = t + Up + Climb + SnowBefore;
                // (the cart is over a bearing once in a round: SnowAngle falls 360 degrees in SnowTurn)
                double by = T.SnowTurn * Mathf.Repeat(T.SnowAngle(from) - deg, 360f) / 360.0;
                return from + by > to;
            }

            public float Eave => mid.y + T.EaveY;
            public bool OnRoof(Vector3 p, float feet) => Radius(p) < T.RPav + .2f && feet > Eave - .3f && feet < mid.y + T.PavCrownTop + 1.2f;
        }

        public Floes Pans { get; private set; }       // (null: this course has none)
    }
}
