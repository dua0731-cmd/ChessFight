using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.ProtectKing;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;

namespace ChessFight.BotPlay
{
    // The observatory's bowl of the Big Dipper on the prepared ways (R1152; RoyalObservatoryBuilder.OrbitCrossing, RollingPlanetWay):
    // from star 4 to star 7 by three rings of three platforms each that hand over to one another, or on top of one ball that rolls
    // to and fro. People's pieces over it all go by the ball, at the one step and the one balance that person had: three bots of
    // four fell off it, 15 times in a match, and those who waited walked about on the star as that person had while he waited -
    // the middle bot was 77 s there, the middle person 36 (12-25). Both are known by their own clock: when which platform runs beside
    // which, and where the top of the ball is (RoutePilot.Planets.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Planets
        {
            public const int Rings = 3, Each = 3, Seats = 3, Riders = 2;
            public const float DeckR = 1.45f;             // m: a platform's radius
            public const float Place = .72f;              // m from its middle that one stands on it
            public const float Turn = 48f;                // degrees from place to place, round the way to the next one
            public const float R4 = 3.6f, R7 = 4f;
            public static readonly Vector3 Star4 = new Vector3(-27f, 2.4f, 43f), Star7 = new Vector3(-25f, 3.2f, 60f);
            public static readonly Vector3 Onward = new Vector3(-24f, 3.2f, 60f);   // where the ways go on from star 7
            const float Orbit = 3.6f, Lap = 12f, Step = .02f;
            const float GapOver = .3f, GapShore = .42f;   // m between the edges that are a step
            const float Settles = .5f;                    // s from a step over till the next one can be made
            const float Runs = 2.9f, Starts = .15f;       // m/s, and the s before it does: a step or two on a platform
            public const float LeapOver = .35f;           // s after the edges have parted that a leap still makes it
            const float Air = .69f, Leap = 1.75f, On1 = .35f;   // s in the air, m it goes, m over the rim it had better come down

            readonly ObstacleMotion[] ring;
            readonly RollingPlanet ball;
            readonly Vector3 origin, ballFrom;
            readonly double ballPhase;
            readonly List<(float From, float To)>[] over = new List<(float, float)>[(Rings - 1) * Each * Each], shore = new List<(float, float)>[2 * Each];
            public readonly RouteSeats Decks = new RouteSeats(Rings * Each, Seats), Ball = new RouteSeats(1, Riders);

            Planets(ObstacleMotion[] ring, RollingPlanet ball, Vector3 origin)
            {
                this.ring = ring;
                this.ball = ball;
                this.origin = origin;
                ballFrom = WayDangers.StartPositionOf(ball) - origin;
                ballPhase = WayDangers.PhaseOf(ball);
                for (int i = 0; i < Rings - 1; i++)
                    for (int n = 0; n < Each; n++)
                        for (int m = 0; m < Each; m++)
                        {
                            int a = i * Each + n, b = (i + 1) * Each + m;
                            over[(i * Each + n) * Each + m] = Windows(t => Flat(Deck(a, t) - Deck(b, t)).magnitude - 2f * DeckR, GapOver);
                        }
                for (int n = 0; n < Each; n++)
                {
                    int a = n, b = (Rings - 1) * Each + n;
                    shore[n] = Windows(t => Flat(Deck(a, t) - Star4).magnitude - DeckR - R4, GapShore);
                    shore[Each + n] = Windows(t => Flat(Deck(b, t) - Star7).magnitude - DeckR - R7, GapShore);
                }
            }

            public static Planets Find(PawnRushSection section)
            {
                var ball = section.GetComponentInChildren<RollingPlanet>(true);
                if (ball == null || !ball.isActiveAndEnabled) return null;
                var ring = new ObstacleMotion[Rings];
                foreach (var m in section.GetComponentsInChildren<ObstacleMotion>(true))
                {
                    if (!m.name.StartsWith("Device_OrbitRing ") || !m.isActiveAndEnabled || m.kind != MotionKind.Rotate) continue;
                    if (!int.TryParse(m.name.Substring("Device_OrbitRing ".Length), out int k) || k < 1 || k > Rings) continue;
                    ring[k - 1] = m;
                }
                foreach (var m in ring)
                {
                    if (m == null || Mathf.Abs(Mathf.Abs(m.degreesPerSecond) * Lap - 360f) > .1f) return null;
                    int n = 0;
                    foreach (Transform c in m.transform) if (c.name.StartsWith("Planet deck ")) n++;
                    if (n != Each) return null;
                }
                var s = new Planets(ring, ball, section.transform.position);
                // (it is where this says it is: a platform comes by both stars, and each ring's by the next one's)
                foreach (var w in s.shore) if (w.Count == 0) return null;
                for (int a = 0; a < (Rings - 1) * Each; a++)
                {
                    int n = 0;
                    for (int m = 0; m < Each; m++) n += s.over[a * Each + m].Count;
                    if (n == 0) return null;
                }
                return s;
            }

            // When in a lap two edges are a step from each other.
            static List<(float, float)> Windows(System.Func<double, float> gap, float most)
            {
                var list = new List<(float, float)>();
                int n = Mathf.RoundToInt(Lap / Step);
                var on = new bool[n];
                for (int k = 0; k < n; k++) on[k] = gap(k * Step) < most;
                for (int k = 0; k < n; k++)
                {
                    if (!on[k] || on[(k + n - 1) % n]) continue;
                    int e = k;
                    while (on[(e + 1) % n] && e < k + n) e++;
                    list.Add((k * Step, e * Step));
                }
                return list;
            }

            // The middle of a platform's top (section frame), deck = ring * Each + which.
            public Vector3 Deck(int deck, double t)
            {
                var pose = WayDangers.MotionAt(ring[deck / Each], t);
                return pose.position - origin + pose.rotation * (Quaternion.Euler(0f, deck % Each * 120f, 0f) * Vector3.forward * Orbit);
            }

            // m/s of a place on it.
            public Vector3 Carried(int deck, Vector3 p, double t)
            {
                Pose a = WayDangers.MotionAt(ring[deck / Each], t), b = WayDangers.MotionAt(ring[deck / Each], t + .05);
                var l = Quaternion.Inverse(a.rotation) * (p + origin - a.position);
                return Flat(b.position + b.rotation * l - (p + origin)) / .05f;
            }

            // Which platform those feet are on (-1: none).
            public int On(Vector3 p, float feet, double t)
            {
                if (p.x > -29f || feet < Star4.y - .8f || feet > Star7.y + 1.6f) return -1;
                for (int k = 0; k < Rings * Each; k++)
                {
                    var d = p - Deck(k, t);
                    if (d.x * d.x + d.z * d.z < (DeckR + .12f) * (DeckR + .12f) && Mathf.Abs(d.y + feet - p.y) < .4f) return k;
                }
                return -1;
            }

            public static bool AtStart(Vector3 p, float feet) => Flat(p - Star4).sqrMagnitude < (R4 + .1f) * (R4 + .1f) && Mathf.Abs(feet - Star4.y) < .45f;
            // A piece from star 7 back on to the ball: somebody's who had turned round.
            public static bool Back(Clip c, float stand)
            {
                Vector3 a = c.R[0].P, b = c.R[c.R.Length - 1].P;
                return AtEnd(a, a.y - stand) && b.z < Star7.z - R7 && b.z > Star4.z;
            }

            public static bool AtEnd(Vector3 p, float feet) => Flat(p - Star7).sqrMagnitude < (R7 + .05f) * (R7 + .05f) && Mathf.Abs(feet - Star7.y) < .45f;

            // The next time from t on that one can step from there to there: `from` may be past already.
            static bool Soonest(List<(float From, float To)> of, double t, double least, out double from, out double to)
            {
                from = to = double.PositiveInfinity;
                double lap = System.Math.Floor(t / Lap) * Lap;
                foreach (var w in of)
                    for (int k = -1; k < 3; k++)
                    {
                        double a = lap + k * Lap + w.From, b = lap + k * Lap + w.To;
                        if (b < t + least || a >= from) continue;
                        from = a;
                        to = b;
                    }
                return from < double.PositiveInfinity;
            }

            public bool FromShore(int n, double t, double least, out double from, out double to) => Soonest(shore[n], t, least, out from, out to);

            // Seconds from a place on a platform to the rim of the next one (-1: the star), as they are at `by`: it is carried along
            // till then. (Whoever gets on to the second ring has one second for the third, or six to wait. Who was a little late ran
            // after a platform that had gone on, over the rim: two to eight falls a match, 12-25.)
            public float Needs(int deck, int next, Vector3 p, double t, double by)
            {
                Pose a = WayDangers.MotionAt(ring[deck / Each], t), b = WayDangers.MotionAt(ring[deck / Each], by);
                var at = b.position - origin + b.rotation * (Quaternion.Inverse(a.rotation) * (p + origin - a.position));
                float gap = next >= 0 ? Flat(Deck(next, by) - at).magnitude - DeckR : Flat(Star7 - at).magnitude - R7;
                return Mathf.Max(0f, gap) / Runs;
            }

            // Over to the next one with a leap from there: which way and how fast, on top of what the platform gives it. False: it is
            // too far.
            public bool Leaps(int next, Vector3 p, Vector3 carried, double t, out Vector3 own)
            {
                var at = next >= 0 ? Deck(next, t + Air) : Star7;
                var q = Flat(at - p) - carried * Air;
                float d = q.magnitude, far = d - (next >= 0 ? DeckR : R7) + On1;
                own = d > .01f ? q / d * (Mathf.Clamp(far, .8f, Leap) / Air) : Vector3.zero;
                return far < Leap;
            }

            // The soonest way from a platform to star 7: which one next (-1: the star itself), between when and when one steps over.
            // `who`: with a place free on it; `p`: from where on the platform.
            public double Way(int deck, double t, RoutePilot who, double now, out int next, out double from, out double to, Vector3? p = null)
            {
                next = -1;
                if (deck / Each == Rings - 1)
                {
                    Soonest(shore[Each + deck % Each], t, .2, out from, out to);
                    if (p.HasValue && to + LeapOver < t + Needs(deck, -1, p.Value, t, to) + Starts) Soonest(shore[Each + deck % Each], to + .1, .2, out from, out to);
                    return System.Math.Max(from, t) + .5;
                }
                from = to = double.PositiveInfinity;
                double best = double.PositiveInfinity, lap = System.Math.Floor(t / Lap) * Lap;
                for (int m = 0; m < Each; m++)
                {
                    int to1 = (deck / Each + 1) * Each + m;
                    if (who != null && Decks.Free(to1, who, now) == 0) continue;
                    foreach (var w in over[deck * Each + m])
                        for (int k = -1; k < 2; k++)
                        {
                            double a = lap + k * Lap + w.From, b = lap + k * Lap + w.To;
                            if (b < t + .3 || a > t + Lap || p.HasValue && b + LeapOver < t + Needs(deck, to1, p.Value, t, b) + Starts) continue;
                            double end = Way(to1, System.Math.Max(a, t) + Settles, null, now, out _, out _, out _);
                            if (end > best + .01 || end > best - .01 && a >= from) continue;
                            best = end;
                            next = to1;
                            from = a;
                            to = b;
                        }
                }
                return best;
            }

            // Where one stands on a platform for the step to another one, which runs beside it at `when`: a place that turns with it.
            public Vector3 Stand(int deck, int seat, int next, double when, double t)
            {
                var pose = WayDangers.MotionAt(ring[deck / Each], when);
                var there = next >= 0 ? Deck(next, when) : Star7;
                var way = Flat(there - Deck(deck, when)).normalized;
                var l = Quaternion.Inverse(pose.rotation) * (Quaternion.Euler(0f, Side(seat) * Turn, 0f) * way);
                return Deck(deck, t) + Flat(WayDangers.MotionAt(ring[deck / Each], t).rotation * l).normalized * Place;
            }

            static int Side(int seat) => seat == 0 ? 0 : seat == 1 ? 1 : -1;

            // Where one waits on star 4 for a platform: three abreast at its rim, those for the next ones behind.
            static readonly Vector3 Out4 = new Vector3(-.92f, 0f, .39f).normalized;

            public static Vector3 Wait(int seat, int row)
            {
                var side = Vector3.Cross(Vector3.up, Out4);
                return Star4 + Out4 * (R4 - .42f - 1f * row) + side * (Side(seat) * (row == 0 ? .8f : .95f) + (row == 1 ? .4f : 0f));
            }

            // ---- the ball

            // Over the ball's middle, its highest point; 0 .. 1: how far across.
            public Vector3 Crest(double t) => ballFrom + ball.Travel * ball.Across(t + ballPhase) + Vector3.up * ball.Radius;
            public Vector3 Rolls(double t) => (Crest(t + .03) - Crest(t - .03)) / .06f;
            public static Vector3 Along => Flat(Star7 - Star4).normalized;

            // s till it stands at star 4 the next time (below 0: it stands there since then), and s till it leaves.
            public float Docks(double t, out float leaves)
            {
                double cycle = ball.Cycle, u = (t + ballPhase) % cycle;
                if (u < 0.0) u += cycle;
                // (the last of its way it creeps: as good as there)
                float at = u < ball.Dwell ? (float)-u : (float)(cycle - u);
                leaves = at + ball.Dwell;
                return at;
            }

            public float Crossing => ball.Dwell + ball.CrossSeconds;

            public bool OnBall(Vector3 p, float feet, double t)
            {
                var c = Crest(t);
                var d = Flat(p - c);
                float r = d.magnitude;
                return r < 1.75f && feet < c.y + .3f && feet > c.y - ball.Radius + Mathf.Sqrt(Mathf.Max(0f, ball.Radius * ball.Radius - r * r)) - .45f;
            }

            // Has it come over to star 7?
            public bool Over(double t) => ball.Across(t + ballPhase) > .985f;
            public bool Goes(double t) { float a = ball.Across(t + ballPhase); return a > .002f && a < .998f; }

            public static Vector3 WaitBall(int rider) => Star4 + Along * (R4 - .34f) + Vector3.Cross(Vector3.up, Along) * (rider == 0 ? -.44f : .44f);
        }

        public Planets Bowl { get; private set; }
    }
}
