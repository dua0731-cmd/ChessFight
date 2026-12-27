using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The observatory's handle of the Big Dipper on the prepared ways (R1152; RoyalObservatoryBuilder.BigDipper): from star 1 over
    // two stars whose petals fold away half a cycle apart to star 4, by three lines a meteor falls on every four seconds. A piece
    // of a person's fits the petals of the one moment it was run in and the meteors of that match, so the bots waited for it out on
    // the lines and on the petals themselves, were struck and folded away - 21 falls of twelve bots in a match, 20 s a bot where
    // people take 10 (12-25). People look at both stars, wait on star 1 and run it through in one go. So here: from the petals' own
    // clock and the meteors whose rings are showing, how long it still is to star 4 from every place on the way at every tenth of a
    // second to come, reckoned once for all of them (RoutePilot.Handle.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Handle
        {
            public const float Ds = .12f, Dt = .1f;       // m, s from one place and look to the next: 1.2 m/s a step
            public const float From = -3.6f, Lane = .8f;   // m along before star 1's middle that it begins; from lane to lane
            const int Looks = 136, Sprint = 3, Run = 2;
            const float Shoved = 2.2f + .15f, Flat1 = 1.4f + .15f;   // m from where a meteor lands that it still shoves one, knocks one flat
            const float Risk = .5f, Effort = .1f, Out = .12f;   // s a second out on a line may cost, one at a sprint, one on a star that folds
            const float ShoveCost = 2.5f, FlatCost = 6f, Close = 4f;   // s; and a second on a petal that goes in the next quarter of one
            public const float Fall = 30f;                 // s that it takes from the start again
            const float Seen = .12f;                       // s after a ring comes on that it is seen
            static readonly Vector3[] Star = { new Vector3(-2f, 0f, 18f), new Vector3(-10f, .8f, 26f), new Vector3(-19f, 1.8f, 33f), new Vector3(-27f, 2.4f, 43f) };
            static readonly float[] Rim = { 4f, 3.2f, 3.2f, 3.6f };
            static readonly float[] At = new float[4];     // m along at each star's middle
            static readonly Vector3[] Way = new Vector3[3];
            public static readonly float End;               // from here on it is on star 4
            public static readonly float Quick;             // s from the first row on star 1, as it is reckoned here, when nothing is in the way
            static readonly int Places;

            static Handle()
            {
                for (int i = 0; i < 3; i++)
                {
                    var d = Flat(Star[i + 1] - Star[i]);
                    At[i + 1] = At[i] + d.magnitude;
                    Way[i] = d.normalized;
                }
                End = At[3] - Rim[3] + .6f;
                float lines = At[3] - Rim[0] - 2f * (Rim[1] + Rim[2]) - Rim[3];
                Quick = ((End - 3.05f) * (1f + Effort) + lines * Risk + 2f * (Rim[1] + Rim[2]) * Out) / 3.6f;
                Places = Mathf.CeilToInt((At[3] - 1.2f - From) / Ds) + 1;
            }

            readonly StarPetal[] petals = new StarPetal[10];
            readonly float[] phase = new float[10];
            readonly MeteorDanger meteors;
            readonly Vector3 origin;
            readonly int[] on = new int[Places];            // the petals whoever is there is on, in any lane
            readonly bool[] line = new bool[Places];
            readonly Vector3[] place = new Vector3[Places];
            readonly float[] left = new float[(Looks + 1) * Places];
            readonly float[] struck = new float[Places];
            readonly List<MeteorDanger.Hit> hits = new List<MeteorDanger.Hit>();
            double from = double.NegativeInfinity;
            public readonly RouteLine Line = new RouteLine(0);

            Handle(StarPetal[] of, MeteorDanger meteors, Vector3 origin)
            {
                petals = of;
                this.meteors = meteors;
                this.origin = origin;
                for (int i = 0; i < petals.Length; i++) phase[i] = WayDangers.PhaseOf(petals[i]);
                for (int i = 0; i < Places; i++)
                {
                    float s = From + i * Ds;
                    place[i] = Point(s, 0f);
                    line[i] = s > Rim[0] - .2f && s < At[1] - Rim[1] || s > At[1] + Rim[1] && s < At[2] - Rim[2] || s > At[2] + Rim[2] && s < At[3] - Rim[3];
                    for (int k = 1; k < 3; k++)
                    {
                        if (Mathf.Abs(s - At[k]) > Rim[k] + .1f) continue;
                        for (int lane = -1; lane <= 1; lane++) on[i] |= Under(k, Point(s, lane * Lane));
                    }
                }
            }

            // The petals of a star under a body there: the one it is on, and its neighbour when it is on both.
            int Under(int star, Vector3 p)
            {
                var d = Flat(p - Star[star]);
                if (d.magnitude < .3f) return 0;
                int bits = 0;
                for (int j = 0; j < 5; j++)
                {
                    var out1 = Flat(petals[(star - 1) * 5 + j].transform.position - origin - Star[star]).normalized;
                    if (Vector3.Angle(out1, d) < 37f + Mathf.Min(20f, 6f / d.magnitude)) bits |= 1 << ((star - 1) * 5 + j);
                }
                return bits;
            }

            public static Handle Find(PawnRushSection section, List<WayDanger> dangers)
            {
                var of = new StarPetal[10];
                int n = 0;
                foreach (var p in section.GetComponentsInChildren<StarPetal>(true))
                {
                    int star = p.name.Contains("Dipper star 2 ") ? 0 : p.name.Contains("Dipper star 3 ") ? 1 : -1;
                    if (star < 0 || !int.TryParse(p.name.Substring(p.name.Length - 1), out int k) || k < 1 || k > 5 || of[star * 5 + k - 1] != null) continue;
                    // (its hinge is by the star's hub)
                    if (Flat(p.transform.position - section.transform.position - Star[star + 1]).magnitude > .6f) return null;
                    of[star * 5 + k - 1] = p;
                    n++;
                }
                if (n != 10) return null;
                MeteorDanger rain = null;
                foreach (var d in dangers) if (d is MeteorDanger m && m.Name.Contains("Dipper")) rain = m;
                return rain == null ? null : new Handle(of, rain, section.transform.position);
            }

            // A place on the way: so far along it, so far to its right.
            public static Vector3 Point(float s, float side)
            {
                int i = s < At[1] ? 0 : s < At[2] ? 1 : 2;
                var p = Star[i] + Way[i] * (s - At[i]);
                p.y = Mathf.Lerp(Star[i].y, Star[i + 1].y, Mathf.Clamp01((s - At[i]) / (At[i + 1] - At[i])));
                return p + Vector3.Cross(Vector3.up, Way[i]) * side;
            }

            public static Vector3 Along(float s) => Way[s < At[1] ? 0 : s < At[2] ? 1 : 2];

            // How far along the way somebody is, and how far to its right. False: not on it.
            public static bool Where(Vector3 p, float feet, out float s, out float side)
            {
                s = side = 0f;
                float least = 4.2f;
                bool yes = false;
                for (int i = 0; i < 3; i++)
                {
                    var d = Flat(p - Star[i]);
                    // (the nearest place of it: round the outside of a bend it is the bend itself)
                    float a = Mathf.Clamp(Vector3.Dot(d, Way[i]), i == 0 ? From : 0f, At[i + 1] - At[i]), off = (d - Way[i] * a).magnitude;
                    if (off >= least) continue;
                    float y = Mathf.Lerp(Star[i].y, Star[i + 1].y, Mathf.Clamp01(a / (At[i + 1] - At[i])));
                    if (feet < y - .6f || feet > y + 1.4f) continue;
                    bool star = Flat(p - Star[i]).magnitude < Rim[i] + .1f || Flat(p - Star[i + 1]).magnitude < Rim[i + 1] + .1f;
                    if (!star && off > 1.65f) continue;
                    least = off;
                    s = At[i] + a;
                    side = Vector3.Dot(d, Vector3.Cross(Vector3.up, Way[i])) < 0f ? -off : off;
                    yes = true;
                }
                return yes;
            }

            bool Level(int petal, double t)
            {
                var p = petals[petal];
                // (from just before it is up till just as it goes: half a step more of it than it needs)
                return p.Folded(t + phase[petal]) < .05f && p.Folded(t + .08 + phase[petal]) < .05f;
            }

            // Whoever is at that place at that time: is there floor under him, and does nothing strike him?
            public bool Holds(float s, double t)
            {
                int bits = on[Cell(s)];
                for (int j = 0; j < 10; j++) if ((bits & 1 << j) != 0 && !Level(j, t)) return false;
                return true;
            }

            static int Cell(float s) => Mathf.Clamp(Mathf.RoundToInt((s - From) / Ds), 0, Places - 1);

            // Struck by a meteor that lands there.
            static float Blow(float off) => off < Flat1 ? FlatCost : off < Shoved ? ShoveCost : 0f;

            void Reckon(double now)
            {
                from = now;
                meteors.ToCome(now, Seen, hits);
                int last = Looks * Places;
                for (int i = 0; i < Places; i++) left[last + i] = Mathf.Max(0f, End - From - i * Ds) / 3.6f;
                for (int k = Looks - 1; k >= 0; k--)
                {
                    double t = now + k * Dt;
                    int gone = 0, soon = 0;
                    for (int j = 0; j < 10; j++)
                    {
                        if (!Level(j, t)) gone |= 1 << j;
                        else if (!Level(j, t + .25)) soon |= 1 << j;
                    }
                    Array.Clear(struck, 0, Places);
                    foreach (var h in hits)
                    {
                        if (Math.Abs(h.Time - t) > Dt * .51) continue;
                        var at = h.At - origin;
                        for (int i = 0; i < Places; i++) struck[i] = Mathf.Max(struck[i], Blow(Flat(place[i] - at).magnitude));
                    }
                    int here = k * Places, next = here + Places;
                    for (int i = 0; i < Places; i++)
                    {
                        if (From + i * Ds >= End) { left[here + i] = 0f; continue; }
                        if ((on[i] & gone) != 0) { left[here + i] = Fall; continue; }
                        float best = left[next + i];
                        if (i + Run < Places) best = Mathf.Min(best, left[next + i + Run]);
                        if (i + Sprint < Places) best = Mathf.Min(best, left[next + i + Sprint] + Effort * Dt);
                        if (i >= Run) best = Mathf.Min(best, left[next + i - Run] + .01f);
                        if (i >= Sprint) best = Mathf.Min(best, left[next + i - Sprint] + Effort * Dt + .01f);
                        left[here + i] = Mathf.Min(Fall, best + struck[i] + Dt * (1f + (line[i] ? Risk : on[i] != 0 ? (on[i] & soon) != 0 ? Close : Out : 0f)));
                    }
                }
            }

            // s to star 4 from that place at t, by what is known at `now` (Fall: it falls).
            public float Left(float s, double t, double now)
            {
                if (now >= from + Dt || now < from) Reckon(now);
                int k = Mathf.Clamp((int)Math.Round((t - from) / Dt), 0, Looks);
                return left[k * Places + Cell(s)];
            }

            // s at a sprint that the quickest way over from there takes.
            public float Sprints(float s, double t, double now)
            {
                float sum = 0f;
                for (int k = 0; k < Looks && s < End; k++, t += Dt)
                {
                    float best = Left(s, t + Dt, now);
                    int go = 0;
                    if (Left(s + Run * Ds, t + Dt, now) < best - .001f) { best = Left(s + Run * Ds, t + Dt, now); go = Run; }
                    if (Left(s + Sprint * Ds, t + Dt, now) + Effort * Dt < best - .001f) { go = Sprint; sum += Dt; }
                    s += go * Ds;
                }
                return sum;
            }

            // Does a meteor whose ring is showing land there by then?
            public bool Strikes(Vector3 p, double t0, double t1)
            {
                foreach (var h in hits) if (h.Time > t0 && h.Time < t1 && Flat(h.At - origin - p).magnitude < Shoved) return true;
                return false;
            }
        }

        public Handle Dipper { get; private set; }     // (null: this course has none, or it goes otherwise than it is known here)
    }
}
