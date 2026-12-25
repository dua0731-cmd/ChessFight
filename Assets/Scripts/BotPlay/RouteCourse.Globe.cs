using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The observatory's great globe on the prepared ways (R1152): a tilted floor 27 m across under a lamp, seven planets that go
    // round between the two, and every five seconds a flare that throws whoever is in none of their shadows 6 m back down it. The
    // planets stand the same again after half an hour, so a person's piece over it fits none but its own moment: the bots were
    // burnt 23, 44 and 66 times in a match and took 22 to 42 s over it, where the quickest people take 11 (12-25). Who knows the
    // place goes from shade to shade, and into the one from which the next is near. That is reckoned here once a flare, back
    // from the far gate: 12 s over it on the average (RoutePilot.Globe.cs goes by it).
    public sealed partial class RouteCourse
    {
        public sealed class Globe
        {
            public const int Out = -1, Never = -2;    // (besides the planets, 0 on, and the near gate after them: where to be in the next flare)
            const int Ahead = 6;                      // flares it looks ahead
            const float Pace = 3.2f, Slack = .9f;     // m/s; m from a shadow's middle one is in it wherever it goes
            const float Burnt = 17f;                  // s that it costs to be thrown: down, up again, and all of the way
            const float Side = .9f;                   // m aside of the middle one leaves by the far gate: further out the floor, round as it is, ends 7 cm under the threshold, and who comes to it slowly stays there
            const float Rim = .5f, Before = 2.8f;     // m past the flare's reach that is out of it; before it from which on it goes by the shadows
            const float Elbow = .95f, Inside = .55f;  // m from one body to the next, and that one stays from a shadow's edge

            readonly SolarFlare flare;
            readonly Transform floor;                 // (its middle, +y off it, +x from the near gate to the far one)
            readonly ObstacleMotion[] turns;
            readonly Vector3[] offsets;               // each planet in its orbit's frame
            readonly float[] sizes;
            readonly Vector3 sun;
            readonly Matrix4x4 into;
            readonly double[] burns = new double[Ahead + 1];
            readonly Vector2[,] from, till;           // [flare, planet]: its shadow's middle as the flare begins, and as it is over
            readonly float[,] left;                   // [flare, planet or gate]: the seconds to the far gate from the end of that flare on
            readonly int[,] next;                     // ...and where to be in the one after it
            double plan = double.NaN;

            public int Planets => turns.Length;
            public int Gate => turns.Length;
            public float Radius => flare.Radius;

            Globe(SolarFlare f, ObstacleMotion[] turns, Vector3[] offsets, float[] sizes)
            {
                flare = f;
                floor = f.transform;
                this.turns = turns;
                this.offsets = offsets;
                this.sizes = sizes;
                sun = f.Sun;
                into = floor.worldToLocalMatrix;
                from = new Vector2[Ahead + 1, turns.Length];
                till = new Vector2[Ahead + 1, turns.Length];
                left = new float[Ahead + 1, turns.Length + 1];
                next = new int[Ahead + 1, turns.Length + 1];
            }

            public static Globe Find(PawnRushSection section)
            {
                var f = section.GetComponentInChildren<SolarFlare>(true);
                if (f == null || !f.isActiveAndEnabled || f.PlanetCount == 0) return null;
                var planets = WayDangers.Read<Transform[]>(f, "planets");
                var sizes = WayDangers.Read<float[]>(f, "sizes");
                if (sizes.Length < planets.Length) return null;
                var turns = new ObstacleMotion[planets.Length];
                var offsets = new Vector3[planets.Length];
                for (int i = 0; i < planets.Length; i++)
                {
                    var m = planets[i] != null ? planets[i].GetComponentInParent<ObstacleMotion>(true) : null;
                    if (m == null) return null;
                    turns[i] = m;
                    offsets[i] = Quaternion.Inverse(m.transform.rotation) * (planets[i].position - m.transform.position);
                }
                return new Globe(f, turns, offsets, (float[])sizes.Clone());
            }

            public Vector3 In(Vector3 world) => into.MultiplyPoint3x4(world);
            public Vector3 At(Vector2 p) => floor.TransformPoint(new Vector3(p.x, 0f, p.y));
            public Vector3 Way(Vector2 v) => floor.TransformDirection(new Vector3(v.x, 0f, v.y));

            // On it, or on the threshold right before it?
            public bool On(Vector3 feet)
            {
                float r = feet.x * feet.x + feet.z * feet.z, R = Radius + Rim;
                if (feet.x < -Radius) return feet.x > -Radius - Before && Mathf.Abs(feet.z) < 3.6f && feet.y > -.5f && feet.y < 2.4f;
                return r < R * R && feet.y > -.6f && feet.y < 1.8f;
            }

            public bool Over(Vector3 feet) => feet.x > Radius + .2f && Mathf.Abs(feet.z) < 4f;

            // The next flare's first moment, or that of the one that is on.
            public double Burns(double t) => t - flare.CycleTime(t) + flare.Calm + flare.Warn;
            public float Burn => flare.Burn;

            // A planet's shadow: its middle, which way it is long, and half how long and how wide it is.
            public bool Shade(int planet, double t, out Vector2 at, out Vector2 along, out float half, out float wide)
            {
                var pose = WayDangers.MotionAt(turns[planet], t);
                var p = into.MultiplyPoint3x4(pose.position + pose.rotation * offsets[planet]);
                at = along = Vector2.zero;
                half = wide = 0f;
                if (p.y <= .05f || p.y >= sun.y - .05f) return false;
                var off = new Vector2(p.x - sun.x, p.z - sun.z);
                float drop = sun.y - p.y, reach = off.magnitude, cone = Mathf.Asin(Mathf.Clamp(sizes[planet] / Mathf.Sqrt(reach * reach + drop * drop), 0f, .999f)), tilt = Mathf.Atan2(reach, drop);
                along = reach > 1e-4f ? off / reach : Vector2.up;
                float far = sun.y * Mathf.Tan(Mathf.Min(tilt + cone, 1.5f)), near = sun.y * Mathf.Tan(tilt - cone), mid = (far + near) * .5f;
                half = (far - near) * .5f;
                float on = mid * Mathf.Sin(tilt) + sun.y * Mathf.Cos(tilt), cos = Mathf.Cos(cone);
                wide = Mathf.Sqrt(Mathf.Max(on * on / (cos * cos) - mid * mid - sun.y * sun.y, 0f));
                at = new Vector2(sun.x, sun.z) + along * mid;
                return true;
            }

            // A place in it (of its own two axes) then.
            public Vector2 Place(int planet, Vector2 own, double t)
            {
                Shade(planet, t, out var at, out var along, out _, out _);
                return at + along * own.x + new Vector2(-along.y, along.x) * own.y;
            }

            // ------------------------------------------------------------------ the reckoning

            void Reckon(double t)
            {
                double b = Burns(t);
                if (Math.Abs(b - plan) < .5) return;
                plan = b;
                int n = turns.Length;
                for (int k = 0; k <= Ahead; k++, b = Burns(b + flare.Burn + .5))
                {
                    burns[k] = b;
                    for (int i = 0; i < n; i++)
                    {
                        if (Shade(i, b, out from[k, i], out _, out _, out _) && Shade(i, b + flare.Burn, out till[k, i], out _, out _, out _)) continue;
                        from[k, i] = till[k, i] = new Vector2(999f, 999f);
                    }
                }
                for (int i = 0; i <= n; i++) { left[Ahead, i] = i < n ? 6f : 14f; next[Ahead, i] = Out; }
                for (int k = Ahead - 1; k >= 0; k--)
                    for (int i = 0; i <= n; i++)
                        left[k, i] = Least(i < n ? till[k, i] : new Vector2(-Radius - Rim, 0f), burns[k] + flare.Burn, k + 1, Pace, null, Never, out next[k, i], out _);
            }

            // How likely it is not to be there in time with so much to spare.
            static float Risk(float spare) => 1f / (1f + Mathf.Exp(Mathf.Clamp((spare - .2f) / .12f, -40f, 40f)));

            // From a place at a moment, flare k the next one: the seconds yet, and where to be in that flare.
            float Least(Vector2 p, double t, int k, float pace, object who, int was, out int to, out float spare)
            {
                float time = (float)(burns[k] - t), best;
                float run = Flat(p, Door(p)) / pace;
                spare = time - run;
                float risk = Risk(spare);
                best = (1f - risk) * run + risk * (time + Burnt) - (was == Out ? .4f : 0f);
                to = Out;
                for (int i = 0; i < turns.Length; i++)
                {
                    run = Mathf.Max(0f, Flat(p, from[k, i]) - Slack) / pace;
                    risk = Risk(time - run);
                    float s = (1f - risk) * (time + flare.Burn + left[k, i]) + risk * (time + Burnt) - (was == i ? .4f : 0f);
                    if (who != null) s += Crowd(burns[k], i, who);
                    if (s >= best) continue;
                    best = s;
                    to = i;
                    spare = time - run;
                }
                if (p.x < -Radius + 3f)
                {
                    run = Mathf.Max(0f, p.x + Radius + Rim * .5f) / pace;
                    risk = Risk(time - run);
                    float s = (1f - risk) * (time + flare.Burn + left[k, Gate]) + risk * (time + Burnt) - (was == Gate ? .4f : 0f);
                    if (s < best) { best = s; to = Gate; spare = time - run; }
                }
                return best;
            }

            static float Flat(Vector2 a, Vector2 b) => (a - b).magnitude;

            // Where it leaves it.
            public Vector2 Door(Vector2 p) => new Vector2(Radius + Rim, Mathf.Clamp(p.y, -Side, Side));

            // Where to be in the next flare, the seconds that leaves to the far gate, and those it has to spare till then.
            public float Next(Vector2 p, double t, float pace, object who, int was, out int to, out float spare)
            {
                Reckon(t);
                return Least(p, t, 0, pace, who, was, out to, out spare);
            }

            // Where in that shadow: near, on the side the way goes on from it, and clear of the others who have a place there.
            public Vector2 Spot(Vector2 p, double t, int planet, float pace, object who)
            {
                double b = burns[0];
                Shade(planet, b, out _, out _, out float half, out float wide);
                half = Mathf.Max(0f, half - Inside);
                wide = Mathf.Max(0f, wide - Inside);
                int then = next[0, planet];
                float time = (float)(b - t), least = float.MaxValue;
                var best = Vector2.zero;
                for (int u = -2; u <= 2; u++)
                    for (int w = -1; w <= 1; w++)
                    {
                        if (Mathf.Abs(u) == 2 && w != 0) continue;
                        var own = new Vector2(half * u * .5f, wide * w * .6f);
                        Vector2 q = Place(planet, own, b), end = Place(planet, own, b + flare.Burn), on = then >= 0 && then < turns.Length ? from[1, then] : Door(end);
                        float run = Flat(p, q) / pace, s = run * .15f + Mathf.Max(0f, run + .25f - time) * 10f + Flat(end, on) / pace;
                        foreach (var c in claims)
                        {
                            if (c.Who == who || c.Planet != planet || c.Burns != b) continue;
                            float d = Flat(c.Own, own);
                            if (d < Elbow) s += 1f + (Elbow - d) * 2f;
                        }
                        if (s < least) { least = s; best = own; }
                    }
                return best;
            }

            // ------------------------------------------------------------------ who goes where

            struct Claim { public object Who; public int Planet; public double Burns; public Vector2 Own; }
            readonly List<Claim> claims = new List<Claim>();

            public void Take(object who, int planet, Vector2 own)
            {
                Leave(who);
                claims.Add(new Claim { Who = who, Planet = planet, Burns = burns[0], Own = own });
            }

            public void Leave(object who)
            {
                for (int i = claims.Count - 1; i >= 0; i--) if (claims[i].Who == who) claims.RemoveAt(i);
            }

            // s that the others in a shadow are worth: two have room beside each other, from the fourth on it is a brawl.
            float Crowd(double b, int planet, object who)
            {
                int n = 0;
                foreach (var c in claims) if (c.Who != who && c.Planet == planet && c.Burns == b) n++;
                return n == 0 ? 0f : n < 3 ? .3f * n : 2f * (n - 2);
            }
        }

        public Globe Orrery { get; private set; }     // (null: this course has none)
    }
}
