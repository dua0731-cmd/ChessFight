using System;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush
{
    // The scent the royal wardrobe's maids spray, as single drops of water (2026-12-26; the map's maker: now it looks like long
    // spider's threads, it should scatter like water droplets). A picture only: when a puff comes, how long it lasts and whom
    // it finds stay the Rules' (RoyalWardrobeRules.Perfume.cs, WardrobeSpray); the drops fly through that same stretch.
    //
    // A drop leaves the nozzle some time within the puff, slows down in the air, spreads, sinks a little and dries up. Where
    // each one is, is worked out from the clock (ObstacleClock, taken once round the bottle's period as a double), not simulated:
    // the same on every PC, and nothing is sent. One particle system a bottle, its particles set each frame (SetParticles), only
    // while drops are in the air. Hangs on the bottle's own object, whose frame has the nozzle's tip at its origin, +z toward the
    // rail. The two bottles on the dressing table's tray (R1202, WardrobeScent) puff the same drops when their bulb is dived onto,
    // from the mouth of their model's nozzle over the stretch ScentReach. Between the drops a thin haze flies the same way, too fine to see single drops in it, as in the concept art.
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class RoyalWardrobeDrops : MonoBehaviour
    {
        const int Count = 2200, Haze = 130;
        // Degrees to either side and up and down that the drops spread, and how far they fly (metres).
        const float Side = 23f, Rise = 32f, Near = 3.4f, Far = 6.4f, Sink = .55f;
        const float LifeMin = .55f, LifeMax = 1f;
        // The haze: how wide a puff of it is when it leaves and when it is gone (metres), how thick at most.
        const float HazeFrom = .22f, HazeTo = 1.7f, HazeThick = .17f;
        static readonly Color HazeColour = new Color(.95f, .42f, .66f), Water = new Color(1f, .84f, .92f);

        struct Drop
        {
            public float born, life, far, wide;     // born: a share of the puff
            public Vector3 way;
        }

        static Drop[] drops;

        // A tray bottle's nozzle in its model (meets.py NOZZLE), in the bottle's frame; its puff flies this much farther than a maid's.
        static readonly Vector3 TrayNozzle = new Vector3(0f, 1.06f, .62f);
        const float TrayFar = 1.05f;

        int rail, side;
        WardrobeScent scent;    // a tray bottle's: the `rail`-th of it; null: a maid's
        ParticleSystem system;
        ParticleSystem.Particle[] set;
        bool shown;

        /// <summary>Hangs the drops on a bottle and stops drawing the grey box's lines.</summary>
        public static RoyalWardrobeDrops Hang(WardrobeSpray bottle, Material water)
        {
            var lines = bottle.transform.Find(RoyalWardrobeBuilder.Names.PerfumeMist);
            if (lines != null && lines.TryGetComponent<Renderer>(out var threads)) threads.enabled = false;
            var d = Make(bottle.transform, Vector3.zero, 1f, water);
            d.rail = bottle.Rail;
            d.side = bottle.Side;
            return d;
        }

        /// <summary>Hangs the drops on a bottle of the tray and stops drawing the grey box's balls.</summary>
        public static RoyalWardrobeDrops Hang(WardrobeScent scent, int bottle, Material water)
        {
            var stand = scent.transform.Find(RoyalWardrobeBuilder.Names.Bottle(bottle));
            if (stand == null) return null;
            var mist = stand.Find(RoyalWardrobeBuilder.Names.ScentMist);
            if (mist != null)
                foreach (var ball in mist.GetComponentsInChildren<Renderer>(true)) ball.enabled = false;
            var d = Make(stand, TrayNozzle, TrayFar, water);
            d.scent = scent;
            d.rail = bottle;
            return d;
        }

        static RoyalWardrobeDrops Make(Transform bottle, Vector3 at, float size, Material water)
        {
            var o = new GameObject("RW drops (model)");
            o.transform.SetParent(bottle, false);
            o.transform.localPosition = at;
            o.transform.localScale = Vector3.one * size;
            var system = o.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = Count + Haze;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startSpeed = 0f;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var view = o.GetComponent<ParticleSystemRenderer>();
            view.renderMode = ParticleSystemRenderMode.Billboard;
            view.sharedMaterial = water;
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
            view.maxParticleSize = .6f;
            var d = o.AddComponent<RoyalWardrobeDrops>();
            d.system = system;
            d.set = new ParticleSystem.Particle[Count + Haze];
            system.Pause();
            return d;
        }

        static void Cast()
        {
            var r = new System.Random(3);
            float Of(float a, float b) => a + (b - a) * (float)r.NextDouble();
            drops = new Drop[Haze + Count];     // the haze first: it is drawn behind the drops
            for (int i = 0; i < drops.Length; i++)
            {
                float yaw = Side * (Of(-1f, 1f) + Of(-1f, 1f)) / 1.6f, pitch = Rise * (Of(-1f, 1f) + Of(-1f, 1f)) / 1.6f;
                var way = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
                // most are fine, a few big
                double bell = Math.Sqrt(-2.0 * Math.Log(1.0 - r.NextDouble())) * Math.Cos(2.0 * Math.PI * r.NextDouble());
                drops[i] = new Drop
                {
                    born = Of(0f, 1f), life = Of(LifeMin, LifeMax), way = way, far = Of(Near, Far) / Mathf.Max(.6f, way.z),
                    wide = i < Haze ? Of(.8f, 1.2f) : 2f * Mathf.Clamp(.015f * (float)Math.Exp(.55 * bell), .008f, .05f),
                };
            }
        }

        void LateUpdate()
        {
            if (system == null) return;
            float tau = Since(out float lasts);
            if (tau < 0f || tau > lasts + LifeMax)
            {
                if (shown) system.Clear(false);
                shown = false;
                return;
            }
            if (drops == null) Cast();
            int n = 0;
            for (int i = 0; i < drops.Length; i++)
            {
                var d = drops[i];
                float u = (tau - d.born * lasts) / d.life;
                if (u <= 0f || u >= 1f) continue;
                float left = 1f - u, flown = .12f + d.far * (1f - left * left * Mathf.Sqrt(left));
                var at = d.way * flown;
                at.y -= Sink * u * u;
                set[n].position = at;
                if (i < Haze)
                {
                    set[n].startSize = d.wide * Mathf.Lerp(HazeFrom, HazeTo, Mathf.Sqrt(u));
                    var c = HazeColour;
                    c.a = HazeThick * Mathf.Min(1f, u / .12f) * left;      // below a half: the shader draws haze, not a drop
                    set[n].startColor = c;
                }
                else
                {
                    set[n].startSize = d.wide * Mathf.Min(1f, .45f + u / .35f) * Mathf.Sqrt(Mathf.Min(1f, left / .3f));
                    set[n].startColor = Water;
                }
                set[n].remainingLifetime = 1f;
                set[n].startLifetime = 1f;
                n++;
            }
            system.SetParticles(set, n);
            shown = n > 0;
        }

        // Seconds since this puff began (negative: none), and how long one lasts.
        float Since(out float lasts)
        {
            if (scent != null)
            {
                lasts = (float)R.ScentPuff;
                double pressed = scent.Since(rail);
                return pressed < 0 ? -1f : (float)(pressed - R.ScentSwell);
            }
            lasts = (float)R.SprayLong[rail];
            double period = R.SprayPeriod[rail], lag = R.SprayLag[rail] + (side > 0 ? period / 2 : 0);
            double wrapped = (ObstacleClock.Now - lag) % period;
            return (float)(wrapped < 0 ? wrapped + period : wrapped);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => drops = null;
    }
}
