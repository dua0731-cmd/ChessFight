using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Random = UnityEngine.Random;
using B = ChessFight.PawnRush.RoyalMenagerieBuilder;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // R1121 12-28: the water, falling into it (the list's D2; its splash is the shared one) and the bed of sound under every
    // animal (E1 - E12). No voices, no music, none of this map's own seven animals far off (a warning would be mistaken).
    //   flat, where the ear is: the open air (E9), the cage's bars humming in the wind (E7).
    //   on the spot, at the nearest of it: the falls from afar, near by and at their lip (E1 - E3), the pond under the bridge (E4),
    //        its reeds (E5), the hill's grass in the wind (E6), the wind up at the observatory (E11).
    //   now and then: a bar ticking in the sun (E8), birds beyond the cage (E10), the brass telescope (E12).
    public sealed partial class RoyalMenagerieSound
    {
        const float AirCross = 1.2f, AirWake = 2f, FloatAfter = .9f, FloatEvery = 1.7f, FloatFor = 5f;
        static readonly string[] Airs = { "RmZooTone", "RmCageHum" };

        sealed class Place { public AudioSource source; public string name; public Func<Vector3, Vector3> at; public Func<float> gain; }

        readonly AudioSource[] airs = new AudioSource[Airs.Length];
        readonly List<Place> places = new List<Place>();
        GardenSplashPool[] pools = Array.Empty<GardenSplashPool>();
        readonly List<(float at, float until, ICharacterDriver who, Vector3 spot)> afloat = new List<(float, float, ICharacterDriver, Vector3)>();
        float airAge, tickIn = 6f, farIn = 5f, brassIn = 6f;

        void FindAir()
        {
            for (int i = 0; i < Airs.Length; i++)
            {
                airs[i] = Loop(Airs[i], i, 1f, 500f);
                if (airs[i] != null) airs[i].spatialBlend = 0f;
            }
            float Arc(Vector3 e) => Mathf.Clamp(T.Bearing(e), T.PoolB0, T.PoolB1);
            Spot("RmFallsFar", 12f, 60f, e => T.P(Arc(e), T.TierR0, T.PoolWater));
            Spot("RmFallsNear", 4f, 20f, e => T.P(Arc(e), T.TierR0 - 1f, B.WaterfallY));
            Spot("RmFallsLip", 3f, 12f, e => T.P(Arc(e), T.TierR0, T.PoolWater));
            Spot("RmPondLap", 3f, 14f, e => { var p = T.BridgeAt(Mathf.Clamp(T.BridgeLocal(e).x, 0f, T.BridgeLen)); p.y = T.PoolWater; return p; });
            Spot("RmReeds", 3f, 12f, e => { float b = T.Bearing(e); return T.P(b < (T.PoolB0 + T.PoolB1) * .5f ? T.PoolB0 + .9f : T.PoolB1 - .9f, Mathf.Clamp(T.Radius(e), 39.5f, 50.5f), T.PoolWater + .6f); }, () => Gust(.21f, 3f));
            Spot("RmHillWind", 5f, 26f, Hill, () => Gust(.17f, 9f));
            Spot("RmHighWind", 4f, 18f, e => { var o = T.Observatory; var off = Vector2.ClampMagnitude(new Vector2(e.x - o.x, e.z - o.z), T.ObsBaseR); return new Vector3(o.x + off.x, o.y + 1.6f, o.z + off.y); });
            pools = GetComponentsInChildren<GardenSplashPool>(true);
            foreach (var p in pools) p.Splashed += OnSplash;
        }

        // The grass's nearest: the bank and the hill top, bearings 214 .. 310.
        static Vector3 Hill(Vector3 e)
        {
            float b = Mathf.Repeat(T.Bearing(e), 360f);
            b = b > 82f && b < 214f ? 214f : b > 310f || b <= 82f ? 310f : b;
            float r = Mathf.Clamp(T.Radius(e), T.BankFoot + 2f, T.TierR1 - 2f);
            return T.P(b, r, T.Ground(r, b) + .4f);
        }

        // How hard it blows (.55 .. 1), wandering.
        static float Gust(float rate, float turn) => Mathf.Lerp(.55f, 1f, Mathf.PerlinNoise(Time.time * rate, turn));

        void Spot(string name, float near, float far, Func<Vector3, Vector3> at, Func<float> gain = null)
        {
            var a = Loop(name, 0, near, far);
            if (a != null) places.Add(new Place { source = a, name = name, at = at, gain = gain });
        }

        void AirAndWater(float dt)
        {
            airAge += dt;
            float wake = Mathf.Clamp01(airAge / AirWake);
            var e = Local(ear);
            // (kept inside the menagerie, wherever the ear is: the gate asks a sound's own place whose it is)
            var here = World(new Vector3(Mathf.Clamp(e.x, -T.CageR, T.CageR), Mathf.Clamp(e.y, 0f, 38f), Mathf.Clamp(e.z, 1f, T.Exit.z - 1f)));
            for (int i = 0; i < airs.Length; i++) Hold(airs[i], Airs[i], here, wake);
            foreach (var p in places) Hold(p.source, p.name, World(p.at(e)), wake * (p.gain != null ? p.gain() : 1f));

            tickIn -= dt; farIn -= dt; brassIn -= dt;
            if (tickIn <= 0f)
            {
                tickIn = Random.Range(10f, 25f);
                Play(Take("RmCageTick", 3), World(T.P(T.Bearing(e) + Random.Range(-14f, 14f), T.CageR - .3f, Mathf.Clamp(e.y + Random.Range(1f, 7f), 1f, T.CageTop))), 5f, 20f, Random.Range(.7f, 1f), Random.Range(.9f, 1.1f));   // E8
            }
            if (farIn <= 0f)
            {
                farIn = Random.Range(12f, 30f);
                float b = Random.Range(0f, 360f);
                var at = T.P(b, T.CageR, 16f);
                at.z = Mathf.Clamp(at.z, 1f, T.Exit.z - 1f);
                Play(Take("RmZooFar", 4), World(at), 50f, 130f, Random.Range(.6f, 1f), Random.Range(.95f, 1.05f));                                          // E10
            }
            if (brassIn <= 0f)
            {
                brassIn = Random.Range(8f, 15f);
                Play(Take("RmTelescope", 2), World(T.Observatory + new Vector3(.5f, 3.2f, -.3f)), 3f, 14f, Random.Range(.7f, 1f));                         // E12
            }
            Afloat();
        }

        // D2: after the splash (the pool's own) they flounder as long as they lie in the water.
        void OnSplash(ICharacterDriver who, Vector3 at, Vector3 velocity)
        {
            if (!ready) return;
            afloat.RemoveAll(one => ReferenceEquals(one.who, who));      // (one body may break the water more than once)
            afloat.Add((Time.time + FloatAfter, Time.time + FloatFor, who, at));
        }

        bool InJaws(ICharacterDriver who)
        {
            foreach (var c in crocs) if (ReferenceEquals(c.device.Held, who)) return true;
            return false;
        }

        void Afloat()
        {
            for (int i = afloat.Count - 1; i >= 0; i--)
            {
                var one = afloat[i];
                if (Time.time < one.at) continue;
                afloat.RemoveAt(i);
                if (one.who as Component == null || Time.time > one.until) continue;
                // still in the water there (not thrown out of it, not taken back yet)
                var feet = IcePondReach.Feet(one.who);
                if (feet.y > one.spot.y || new Vector2(feet.x - one.spot.x, feet.z - one.spot.z).sqrMagnitude > 25f) continue;
                if (!InJaws(one.who)) Play(Take(WaterFloat, 2), new Vector3(feet.x, one.spot.y, feet.z), 5f, 14f, 1f, Random.Range(.96f, 1.08f));
                afloat.Add((Time.time + FloatEvery, one.until, one.who, one.spot));
            }
        }
    }
}
