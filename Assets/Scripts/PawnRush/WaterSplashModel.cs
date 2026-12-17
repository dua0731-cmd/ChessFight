using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1072 12-17 (the user: "모든 맵에서 물에 떨어 졌을 때 물이 튀기는 방법을 지금 구현된 방식 말고 입자로 하여 최적의 수치값을
    // 찾아서 적용 시켜"): a piece plunging into water as particles. This is the model - which particles, where, when, how
    // fast - with no Unity object in it (System.Random, plain structs), so the same code is measured outside Unity
    // (Tools/WaterSplash, the calibration) and run by the game (WaterSplashParticles uploads, WS_Splash.compute moves
    // them with the same Step as here).
    //
    // A piece of radius R (0.28 m, a pawn's body) going in at V down (1.5 .. 14 m/s), U across along heading psi. The
    // numbers below are the calibrated ones (Tools/WaterSplash/README.md: the targets, the search, the results). The
    // physics they come from:
    //  - Froude similarity: a splash's heights scale with V^2 / g and its widths with R + V t; the body's Froude number
    //    Fr = V^2 / (g R) is 0.8 .. 71 here, so every height below is a fraction of V^2 / 2g;
    //  - the curtain (crown): water pushed aside rises round the body as a thin sheet, launched at about half V
    //    (CurtainSpeed), steep (CurtainAngle), slower and flatter as the cavity opens (CurtainLate); its rim is a liquid
    //    cylinder that breaks up (Rayleigh-Plateau) into N = 8 + 1.1 V fingers shedding millimetre drops;
    //  - the ejecta: the first touch throws a fast thin sheet out low (1 .. 2.5 V, 6 .. 28 degrees) that breaks
    //    into sub-millimetre spray at once, and a mist of droplets small enough for the air to hold;
    //  - the cavity behind the body closes at the deep seal, t = 2.285 sqrt(R / g) (Duclaux et al. 2007: independent of
    //    V), and a Worthington jet shoots up at about half V (capped), its column breaking into drops at the top;
    //  - air entrained comes up as foam round the entry;
    //  - every airborne particle is a sphere under gravity and drag, Cd(Re) = 24 / Re (1 + 0.15 Re^0.687) (Schiller-
    //    Naumann; 0.44 past Re 1000): a 0.2 mm mist droplet falls at about 1.5 m/s and hangs, a 3 mm drop flies.
    // What is drawn is bigger than a real drop where it must be (Shown): a 1 mm drop is under a pixel past a few
    // metres; the shader grows it to a pixel and fades it by as much, so the spray reads as a haze, not as noise.
    public static class WaterSplashModel
    {
        public const int Drop = 0, Sheet = 1, Mist = 2, Foam = 3, Jet = 4;
        public const float Gravity = 9.81f, PieceRadius = .28f;
        const float AirDensity = 1.2f, WaterDensity = 1000f, AirViscosity = 1.8e-5f;

        // ---------------------------------------------------------------- the calibrated numbers (Tools/WaterSplash)
        public static float CurtainSpeed = .505f;      // the curtain's launch speed / V
        public static float CurtainAngle = 68f;       // degrees over the water at its first rise
        public static float CurtainLate = .35f;       // how much slower (and 10 degrees flatter) its last sheet leaves
        public static float CurtainTime = .12f;       // seconds the curtain is fed
        public static int CurtainSlices = 10;         // sheets fed over that time
        public static float FlakeBase = .045f, FlakePerV = .004f;   // a sheet flake's size (m): base + per m/s of V
        public static float FlakeSpacing = .693f;      // flake spacing round the rim at its peak / flake size (overlap 1 / this)
        public static float FingerDropsBase = 3f, FingerDropsPerV = .6f;   // drops a finger sheds (times its strength)
        public static float FingerDropRadius = .0022f;
        public static float SprayBase = 40f, SprayPerV = 12f, SprayRadius = .0009f;
        public static float MistBase = 52.6f, MistPerV = 21.9f;
        public static float JetRatio = .557f, JetCap = 5.56f, JetCountBase = 40f, JetCountPerV = 4f;
        public static float FoamBase = 50f, FoamPerV = 12f;
        public static float MinV = 1.5f, MaxV = 14f;

        [StructLayout(LayoutKind.Sequential)]
        public struct Particle
        {
            public Vector3 P;      // where (world)
            public float R;        // its radius for the air's drag (m)
            public Vector3 V;      // velocity
            public float Age;      // seconds; negative: not born yet
            public float Life;     // dies at Life (airborne ones die where they fall back in)
            public float Kind;     // Drop, Sheet, Mist, Foam, Jet
            public float Floor;    // the water's surface under it
            public float Shown;    // the radius it is drawn at (m)
        }

        public const int Stride = 48;

        public struct Plip
        {
            public float T;        // seconds after the splash
            public Vector3 At;
            public float R;
        }

        // ---------------------------------------------------------------- one splash

        // The particles of a splash at `at` (on the surface) by a piece going in at `velocity`, appended to `into`; the
        // biggest drops' landings (rings on the water) to `plips`.
        public static void Build(Vector3 at, Vector3 velocity, System.Random rnd, List<Particle> into, List<Plip> plips)
        {
            var r = new Rng(rnd);
            float v = Mathf.Clamp(-velocity.y, MinV, MaxV);
            var flat = new Vector2(velocity.x, velocity.z);
            float u = flat.magnitude;
            float e = Mathf.Min(.7f, 1.2f * u / (u + v));
            float psi = u > .05f ? Mathf.Atan2(flat.y, flat.x) : r.Value * Mathf.PI * 2f;
            float floor = at.y;
            int first = into.Count;

            // the rim's undulation (modes 2 .. 6, spread 1): no splash is round
            var amp = new float[5];
            var phase = new float[5];
            float sum = 0f;
            for (int m = 0; m < 5; m++)
            {
                amp[m] = r.Gauss() / (m + 2);
                phase[m] = r.Value * Mathf.PI * 2f;
                sum += amp[m] * amp[m] * .5f;
            }
            for (int m = 0; m < 5; m++) amp[m] /= Mathf.Sqrt(Mathf.Max(sum, 1e-4f));
            float Noise(float a)
            {
                float n = 0f;
                for (int m = 0; m < 5; m++) n += amp[m] * Mathf.Sin((m + 2) * a + phase[m]);
                return n;
            }
            float Up(float a) => Mathf.Max(.25f, 1f + .8f * e * Mathf.Cos(a - psi) + .15f * Noise(a));

            // ---- the curtain, as overlapping sheet flakes
            float speed0 = CurtainSpeed * v, th0 = CurtainAngle * Mathf.Deg2Rad;
            float vh0 = speed0 * Mathf.Cos(th0), vy0 = speed0 * Mathf.Sin(th0);
            float peakR = PieceRadius + vh0 * vy0 / Gravity;
            float flake = FlakeBase + FlakePerV * v;
            int around = Mathf.Clamp(Mathf.CeilToInt(2f * Mathf.PI * peakR / (FlakeSpacing * flake)), 24, 220);
            for (int s = 0; s < CurtainSlices; s++)
            {
                float f = (s + .5f) / CurtainSlices;
                float delay = f * CurtainTime;
                float slow = 1f - CurtainLate * f;
                float th = th0 - 10f * Mathf.Deg2Rad * f;
                float root = PieceRadius + .3f * vh0 * delay;
                for (int k = 0; k < around; k++)
                {
                    float a = (k + r.Range(-.35f, .35f)) * Mathf.PI * 2f / around;
                    float up = Up(a);
                    float sp = speed0 * slow * Mathf.Sqrt(up) * r.LogNormal(0f, .06f);
                    float t = th + r.Range(-3f, 3f) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    into.Add(new Particle
                    {
                        P = at + dir * root + Vector3.up * .01f,
                        V = dir * (sp * Mathf.Cos(t)) + Vector3.up * (sp * Mathf.Sin(t)),
                        R = .003f, Age = -delay, Life = 99f, Kind = Sheet, Floor = floor,
                        Shown = flake * .5f * r.Range(.85f, 1.15f),
                    });
                }
            }

            // ---- the fingers on the rim: drops shed near the curtain's top, carried on with its speed
            int fingers = Mathf.Clamp(Mathf.RoundToInt(8f + 1.1f * v + 1.5f * r.Gauss()), 8, 24);
            float turn = r.Value * Mathf.PI * 2f;
            for (int k = 0; k < fingers; k++)
            {
                float a = turn + Mathf.PI * 2f * (k + r.Range(-.3f, .3f)) / fingers;
                float strength = r.LogNormal(0f, .3f);
                float sp = speed0 * Mathf.Sqrt(Up(a));
                float vh = sp * Mathf.Cos(th0), vy = sp * Mathf.Sin(th0);
                float tPeak = vy / Gravity;
                int n = r.Poisson((FingerDropsBase + FingerDropsPerV * v) * strength);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-dir.z, 0f, dir.x);
                for (int i = 0; i < n; i++)
                {
                    float t = tPeak * r.Range(.45f, 1.1f);
                    var p = at + dir * (PieceRadius + vh * t) + Vector3.up * Mathf.Max(.02f, vy * t - .5f * Gravity * t * t);
                    float rad = Mathf.Clamp(r.LogNormal(Mathf.Log(FingerDropRadius * Mathf.Pow(strength, .4f)), .35f), .0008f, .006f);
                    float quick = Mathf.Pow(FingerDropRadius / rad, .1f);
                    var vel = (dir * (vh * (1f + .1f * r.Gauss())) + side * (.2f * r.Gauss())
                               + Vector3.up * ((vy - Gravity * t) * (1f + .1f * r.Gauss()) + r.Range(0f, .4f))) * quick;
                    into.Add(new Particle { P = p, V = vel, R = rad, Age = -t, Life = 99f, Kind = Drop, Floor = floor, Shown = rad });
                }
            }

            // ---- the ejecta: fast and low at the first touch, sub-millimetre
            int spray = r.Poisson(SprayBase + SprayPerV * v);
            for (int i = 0; i < spray; i++)
            {
                float a = r.VonMises(psi, 3f * e);
                float el = r.Range(6f, 28f) * Mathf.Deg2Rad;
                float sp = v * Mathf.Clamp(r.LogNormal(Mathf.Log(1.3f), .25f), .6f, 2.5f) * (1f + .5f * e * Mathf.Cos(a - psi));
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float rad = Mathf.Clamp(r.LogNormal(Mathf.Log(SprayRadius), .4f), .0003f, .0025f);
                into.Add(new Particle
                {
                    P = at + dir * (PieceRadius * r.Range(.9f, 1.05f)) + Vector3.up * .01f,
                    V = dir * (sp * Mathf.Cos(el)) + Vector3.up * (sp * Mathf.Sin(el)),
                    R = rad, Age = -r.Range(0f, .02f), Life = 99f, Kind = Drop, Floor = floor, Shown = rad,
                });
            }

            // ---- the mist: droplets the air holds, drawn as soft puffs
            int mist = r.Poisson(MistBase + MistPerV * v);
            for (int i = 0; i < mist; i++)
            {
                float a = r.VonMises(psi, 2f * e);
                float el = r.Range(15f, 60f) * Mathf.Deg2Rad;
                float sp = v * r.LogNormal(Mathf.Log(.6f), .4f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float rad = Mathf.Exp(r.Range(Mathf.Log(.00008f), Mathf.Log(.0004f)));
                into.Add(new Particle
                {
                    P = at + dir * (PieceRadius * r.Range(.6f, 1.1f)) + Vector3.up * .03f,
                    V = dir * (sp * Mathf.Cos(el)) + Vector3.up * (sp * Mathf.Sin(el)),
                    R = rad, Age = -r.Range(0f, .06f), Life = r.Range(1.4f, 2.6f), Kind = Mist, Floor = floor,
                    Shown = r.Range(.02f, .05f),
                });
            }

            // ---- the cavity's deep seal and the jet (only with a cavity: Fr over about 2.3)
            if (v * v / (Gravity * PieceRadius) > 2.3f)
            {
                float td = 2.285f * Mathf.Sqrt(PieceRadius / Gravity) * r.LogNormal(0f, .08f);
                float w = Mathf.Min(JetRatio * v, JetCap) * r.LogNormal(0f, .12f);
                float lean = (6f * e / .7f + 4f * r.Gauss()) * Mathf.Deg2Rad;
                var back = new Vector3(-Mathf.Cos(psi), 0f, -Mathf.Sin(psi));
                var axis = (Vector3.up * Mathf.Cos(lean) + back * Mathf.Sin(lean)).normalized;
                float thick = .05f + .005f * v;
                int n = Mathf.RoundToInt(JetCountBase + JetCountPerV * v);
                for (int i = 0; i < n; i++)
                {
                    float f = i / (float)n;                       // 0: the tip, first out and fastest
                    var off = new Vector3(r.Gauss(), 0f, r.Gauss()) * (thick * .25f);
                    float rad = thick * (1f - .5f * f) * r.Range(.8f, 1.2f) * (i < 4 ? 1.35f : 1f);
                    into.Add(new Particle
                    {
                        P = at + off + Vector3.up * .01f,
                        V = axis * (w * (1f - .65f * f)) + off * 2f,
                        R = Mathf.Min(rad, .006f), Age = -(td + .06f * f), Life = 99f, Kind = Jet, Floor = floor, Shown = rad * .5f,
                    });
                }
            }

            // ---- the foam: air entrained comes up round the entry
            int foam = Mathf.RoundToInt(FoamBase + FoamPerV * v);
            for (int i = 0; i < foam; i++)
            {
                float a = r.Value * Mathf.PI * 2f;
                float d = PieceRadius * r.Range(.3f, 1.8f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                into.Add(new Particle
                {
                    P = new Vector3(at.x, floor, at.z) + dir * d,
                    V = dir * r.Range(.3f, 1f),
                    R = .01f, Age = -r.Range(0f, .3f), Life = r.Range(1.5f, 3.5f), Kind = Foam, Floor = floor,
                    Shown = r.Range(.03f, .08f),
                });
            }

            if (plips != null) Landings(into, first, plips);
        }

        // Where the biggest drops fall back in (at most 12), for the rings on the water.
        static void Landings(List<Particle> all, int first, List<Plip> plips)
        {
            var big = new List<int>();
            for (int i = first; i < all.Count; i++)
                if ((all[i].Kind == Drop || all[i].Kind == Jet) && all[i].R >= .0015f) big.Add(i);
            big.Sort((a, b) => all[b].R.CompareTo(all[a].R));
            for (int k = 0; k < big.Count && k < 12; k++)
            {
                var p = all[big[k]];
                float delay = -p.Age;
                p.Age = 0f;
                float t = 0f;
                const float dt = 1f / 120f;
                while (t < 4f && Step(ref p, dt)) t += dt;
                plips.Add(new Plip { T = delay + t, At = new Vector3(p.P.x, p.Floor, p.P.z), R = p.R });
            }
        }

        // ---------------------------------------------------------------- one step (WS_Splash.compute does the same)

        // Moves one particle on by dt; false once it is gone.
        public static bool Step(ref Particle p, float dt)
        {
            if (p.Age >= p.Life) return false;
            if (p.Age < 0f) { p.Age += dt; return true; }
            p.Age += dt;
            if (p.Age >= p.Life) return false;
            if (p.Kind == Foam)
            {
                p.P += p.V * dt;
                p.V *= Mathf.Exp(-2f * dt);
                p.P.y = p.Floor;
                return true;
            }
            p.V.y -= Gravity * dt;
            float speed = p.V.magnitude;
            p.V /= 1f + DragRate(p.R, speed) * dt;
            p.P += p.V * dt;
            if (p.P.y < p.Floor && p.V.y < 0f)
            {
                p.Age = p.Life;
                return false;
            }
            return true;
        }

        // The air's drag as a rate (1 / s) on the velocity: 3 Cd rho_air |v| / (8 rho_water r), Cd by Schiller-Naumann.
        public static float DragRate(float radius, float speed)
        {
            float re = Mathf.Max(2f * radius * speed * AirDensity / AirViscosity, 1e-3f);
            float cd = re < 1000f ? 24f / re * (1f + .15f * Mathf.Pow(re, .687f)) : .44f;
            return 3f * cd * AirDensity * speed / (8f * WaterDensity * radius);
        }

        // ---------------------------------------------------------------- random numbers with the right shapes

        struct Rng
        {
            readonly System.Random rnd;
            public Rng(System.Random r) => rnd = r;
            public float Value => (float)rnd.NextDouble();
            public float Range(float lo, float hi) => lo + (hi - lo) * Value;

            public float Gauss()
            {
                float u1 = Mathf.Max(1e-6f, 1f - Value), u2 = Value;
                return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.PI * u2);
            }

            public float LogNormal(float mu, float sigma) => Mathf.Exp(mu + sigma * Gauss());

            public int Poisson(float lambda)
            {
                if (lambda > 30f) return Mathf.Max(0, Mathf.RoundToInt(lambda + Mathf.Sqrt(lambda) * Gauss()));
                float limit = Mathf.Exp(-lambda), p = 1f;
                int k = 0;
                do { k++; p *= Value; } while (p > limit);
                return k - 1;
            }

            public float VonMises(float mean, float kappa)
            {
                if (kappa < .01f) return Value * Mathf.PI * 2f;
                for (int i = 0; i < 64; i++)
                {
                    float a = (Value * 2f - 1f) * Mathf.PI;
                    if (Value < Mathf.Exp(kappa * (Mathf.Cos(a) - 1f))) return mean + a;
                }
                return mean;
            }
        }
    }
}
