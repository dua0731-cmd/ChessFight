using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The observatory's Cassiopeia on the prepared ways (R1152; RoyalObservatoryBuilder.CassiopeiaPath): a star that stands and four
    // gears that turn, each ridden round its rim from the one before it to the next, while every nine tenths of a second a meteor
    // comes down on one of five places of the way, its ring eight tenths before it. A person's piece fits the meteors of its own
    // match only: of forty-four falls of the bots here in six matches thirty-three were a meteor's, twelve bots fell eight to
    // sixteen times a match, and who fell took 35 to 92 s (12-25; people 9 to 40 s, with none to five falls). So the rings that
    // show now, and how long it still is to the stage from every place on the way at every tenth of a second to come, once for
    // all (RoutePilot.Gears.cs): through a ring that it can leave in time, short of one it cannot, and no longer than it must
    // where they come down at all. Ten seconds a crossing, and one to four falls a match. (Reckoned with how long ago one last
    // came down on each place as well, it waited more, and fell and lost more by that than it was spared: 4 to 7 falls, 15 s.)
    public sealed partial class RouteCourse
    {
        // R1233: the cover over the telescope behind the gears and the star pads that open it (null: this course has none).
        public TelescopeCover Lid { get; private set; }

        public sealed class Gears
        {
            public const float Ds = .15f, Dt = .1f;                   // m, s from one place and look to the next
            const int Looks = 12;                                     // (no ring shows longer before)
            const float Shoved = 2.2f + .2f, Flat1 = 1.4f + .2f;      // m from where a meteor lands that it still shoves one, knocks one flat, and a little to spare
            const float ShoveCost = 6f, FlatCost = 12f;               // s: three in four who are struck go over the rim
            const float Risk = .35f, Effort = .04f;                   // s that a second near a place they come down on costs besides, and one at a sprint
            const float Seen = .2f;                                   // s after a ring comes on that it is seen
            const float Back = 2.6f, Beyond = 1.4f;                   // m before the first star's middle that it begins, on to the stage that it ends
            static readonly Vector3 First = new Vector3(19.5f, 12f, 66.5f), Stage = new Vector3(9f, 12f, 90f);
            const float FirstR = 3f, StageR = 8f;
            public static readonly float[] Paces = { 3.4f, 2.4f, 1.2f, 0f, -1.2f, -2.4f, -3.3f };   // m/s of its own over the floor

            struct Gear { public Vector3 At; public float Omega, Inner, Outer, In, Out, Arc; }   // rad/s; m; degrees: where one comes on and goes off, and the turn between

            readonly Gear[] gears;
            readonly MeteorDanger rain;
            readonly Vector3 origin;
            readonly Vector3[] place, along;                          // on the way; which way it goes there
            readonly int[] on;                                        // the gear there (-1: the first star, 4: the stage)
            readonly float[] carry, risk, rest;                       // m/s it is carried along; Risk or none; s to the stage at a sprint with no ring in the way
            readonly float[] left;
            readonly float[] struck;
            readonly List<MeteorDanger.Hit> hits = new List<MeteorDanger.Hit>();
            double from = double.NegativeInfinity;

            public float Length => (place.Length - 1) * Ds;

            Gears(Gear[] of, MeteorDanger rain, Vector3 origin)
            {
                gears = of;
                this.rain = rain;
                this.origin = origin;
                // its way, finely: over the star, round each rim from mesh to mesh, on to the stage
                var fine = new List<Vector3>();
                var at = new List<int>();
                var go = Toward(Yaw(of[0].At - First));
                for (float s = -Back; s < FirstR; s += .05f) { fine.Add(First + go * s); at.Add(-1); }
                for (int i = 0; i < of.Length; i++)
                {
                    var g = of[i];
                    float mid = (g.Inner + g.Outer) * .5f, sign = Mathf.Sign(g.Omega), whole = g.Arc * Mathf.Deg2Rad * mid;
                    for (float a = 0f; a <= g.Arc; a += .5f)
                    {
                        float m = a * Mathf.Deg2Rad * mid, near = Mathf.Clamp01(1f - Mathf.Min(m, whole - m) / 1.5f);
                        fine.Add(g.At + Toward(g.In + sign * a) * Mathf.Lerp(mid, g.Outer, near * near));
                        at.Add(i);
                    }
                }
                var end = Flat(Stage - fine[fine.Count - 1]).normalized;
                var last = fine[fine.Count - 1];
                for (float s = .05f; s < Beyond + .3f; s += .05f) { fine.Add(last + end * s); at.Add(of.Length); }
                var p = new List<Vector3> { fine[0] };
                var o = new List<int> { at[0] };
                float run = 0f;
                for (int i = 1; i < fine.Count; i++)
                {
                    float d = Flat(fine[i] - fine[i - 1]).magnitude;
                    while (run + d >= Ds)
                    {
                        float k = (Ds - run) / d;
                        fine[i - 1] = Vector3.Lerp(fine[i - 1], fine[i], k);
                        p.Add(fine[i - 1]);
                        o.Add(at[i]);
                        d = Flat(fine[i] - fine[i - 1]).magnitude;
                        run = 0f;
                    }
                    run += d;
                }
                place = p.ToArray();
                on = o.ToArray();
                int n = place.Length;
                along = new Vector3[n];
                carry = new float[n];
                risk = new float[n];
                rest = new float[n];
                struck = new float[n];
                left = new float[(Looks + 1) * n];
                var zones = rain.Places(origin);
                for (int i = 0; i < n; i++)
                {
                    along[i] = Flat(place[Mathf.Min(n - 1, i + 2)] - place[Mathf.Max(0, i - 2)]).normalized;
                    carry[i] = Vector3.Dot(Carried(on[i], place[i]), along[i]);
                    foreach (var z in zones) if (Flat(place[i] - z).magnitude < 1f + Flat1) risk[i] = Risk;
                }
                for (int i = n - 2; i >= 0; i--) rest[i] = rest[i + 1] + Ds / (carry[i] + Paces[0]) * (1f + risk[i] + Effort);
            }

            public static Gears Find(PawnRushSection section, List<WayDanger> dangers)
            {
                MeteorDanger rain = null;
                foreach (var d in dangers) if (d is MeteorDanger m && m.Name.Contains("Cassiopeia")) rain = m;
                if (rain == null) return null;
                var of = new Gear[4];
                int n = 0;
                foreach (var m in section.GetComponentsInChildren<ObstacleMotion>(true))
                {
                    int k = m.name.IndexOf("Cassiopeia gear ", StringComparison.Ordinal);
                    if (k < 0 || m.kind != MotionKind.Rotate || !int.TryParse(m.name.Substring(k + 16), out int which) || which < 2 || which > 5 || of[which - 2].Outer > 0f) continue;
                    float turn = m.degreesPerSecond, radius = 360f / (Mathf.Abs(turn) / 1.25f) * .25f, outer = radius - .08f;
                    of[which - 2] = new Gear { At = m.transform.position - section.transform.position, Omega = turn * Mathf.Deg2Rad, Outer = outer, Inner = outer - Mathf.Min(1.8f, radius * .45f) };
                    n++;
                }
                if (n != 4) return null;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 before = i == 0 ? First : of[i - 1].At, after = i < 3 ? of[i + 1].At : Stage;
                    // (each touches the one before it)
                    if (Mathf.Abs(Flat(before - of[i].At).magnitude - of[i].Outer - (i == 0 ? FirstR : of[i - 1].Outer)) > .4f) return null;
                    of[i].In = Yaw(before - of[i].At);
                    of[i].Out = Yaw(after - of[i].At);
                    of[i].Arc = Mathf.Repeat(Mathf.Sign(of[i].Omega) * (of[i].Out - of[i].In), 360f);
                }
                return new Gears(of, rain, section.transform.position);
            }

            static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            static Vector3 Toward(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

            // m/s that a gear carries whoever stands there.
            Vector3 Carried(int gear, Vector3 p)
            {
                if (gear < 0 || gear >= gears.Length) return Vector3.zero;
                var d = p - gears[gear].At;
                return new Vector3(d.z, 0f, -d.x) * gears[gear].Omega;
            }

            // Which of them somebody is on: -1 the star, 4 the stage; -2: none.
            public int On(Vector3 p, float feet)
            {
                if (feet < First.y - .7f || feet > First.y + 1.8f) return -2;
                for (int i = 0; i < gears.Length; i++)
                {
                    float r = Flat(p - gears[i].At).magnitude;
                    if (r < gears[i].Outer + .1f) return i;
                }
                return Flat(p - First).magnitude < FirstR + .15f ? -1 : Flat(p - Stage).magnitude < StageR + .15f ? 4 : -2;
            }

            // How far along the way it is, and how far to its right. False: on a part of a rim where the way does not go.
            public bool Where(Vector3 p, int gear, out float s, out float side)
            {
                int best = 0;
                float least = float.MaxValue;
                for (int i = 0; i < place.Length; i++)
                {
                    if (on[i] != gear && Mathf.Abs(on[i] - gear) > 1) continue;
                    float d = Flat(p - place[i]).sqrMagnitude + (on[i] == gear ? 0f : .3f);
                    if (d < least) { least = d; best = i; }
                }
                s = best * Ds;
                var off = Flat(p - place[best]);
                side = Vector3.Dot(off, Vector3.Cross(Vector3.up, along[best]));
                return gear < 0 || gear > 3 || off.magnitude < 1.5f;
            }

            int Cell(float s) => Mathf.Clamp(Mathf.RoundToInt(s / Ds), 0, place.Length - 1);
            public Vector3 Place(float s) => place[Cell(s)];
            public Vector3 Along(float s) => along[Cell(s)];
            public float Carry(float s) => carry[Cell(s)];
            public float Wide(float s) { int g = on[Cell(s)]; return g < 0 || g > 3 ? 2f : gears[g].Outer - gears[g].Inner; }

            // On a rim where the way does not go: round with it to where one comes on, or back against it to where one goes off?
            // The way to go, over the floor.
            public Vector3 Round(Vector3 p, int gear)
            {
                var g = gears[gear];
                var d = Flat(p - g.At);
                float r = Mathf.Max(.1f, d.magnitude), mid = (g.Inner + g.Outer) * .5f, sign = Mathf.Sign(g.Omega), yaw = Yaw(d);
                float on1 = Mathf.Repeat(sign * (g.In - yaw), 360f), back = Mathf.Repeat(sign * (yaw - g.Out), 360f), rim = Mathf.Abs(g.Omega) * mid;
                bool with = (on1 + g.Arc) / (rim + 2.4f) < back / Mathf.Max(.5f, 3.3f - rim);
                var way = new Vector3(d.z, 0f, -d.x) / r * (with ? sign * 2.4f : -sign * 3.3f);
                return way + d / r * Mathf.Clamp((mid - r) * 3f, -2f, 2f);
            }

            void Reckon(double now)
            {
                from = now;
                rain.ToCome(now, Seen, hits);
                int n = place.Length;
                Array.Copy(rest, 0, left, Looks * n, n);
                for (int k = Looks - 1; k >= 0; k--)
                {
                    double t = now + k * Dt;
                    Array.Clear(struck, 0, n);
                    foreach (var h in hits)
                    {
                        if (Math.Abs(h.Time - t) > Dt * .5f + .001f) continue;
                        var at = h.At - origin;
                        for (int i = 0; i < n; i++)
                        {
                            float d = Flat(place[i] - at).magnitude;
                            if (d < Shoved) struck[i] = Mathf.Max(struck[i], d < Flat1 ? FlatCost : ShoveCost);
                        }
                    }
                    int here = k * n, next = here + n;
                    for (int i = 0; i < n; i++)
                    {
                        float best = float.MaxValue;
                        foreach (float own in Paces)
                        {
                            float to = Mathf.Clamp(i + (carry[i] + own) * (Dt / Ds), 0f, n - 1);
                            int a = Mathf.Min(n - 2, (int)to);
                            float s = Mathf.Lerp(left[next + a], left[next + a + 1], to - a) + (Mathf.Abs(own) > 2.5f ? Effort * Dt : 0f);
                            if (s < best) best = s;
                        }
                        left[here + i] = i == n - 1 ? 0f : best + struck[i] + Dt * (1f + risk[i]);
                    }
                }
            }

            // s to the stage from that place at t, by the rings that show at `now`.
            public float Left(float s, double t, double now)
            {
                if (now >= from + Dt || now < from) Reckon(now);
                int k = Mathf.Clamp((int)Math.Round((t - from) / Dt), 0, Looks), n = place.Length;
                float at = Mathf.Clamp(s / Ds, 0f, n - 1);
                int a = Mathf.Min(n - 2, (int)at);
                return Mathf.Lerp(left[k * n + a], left[k * n + a + 1], at - a);
            }
        }

        public Gears Train { get; private set; }      // (null: this course has none)
    }
}
