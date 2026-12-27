using System.Collections.Generic;
using System.Globalization;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalIcePondBuilder;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // R1120 12-27: the pond's bed of sound under every device (the list's E1 - E14). No voices, no music, no regular beat: the
    // saws, the handles and the carts are the beats the players read.
    //   flat, where the ear is: the open bowl's air (E1), the two yards' (E14, the bowl's half down there), the wind that comes up
    //        with height (E2: the hill's top, the pavilion's and the bridge's, the ice house's roof, the tower).
    //   on the spot: the water at the nearest edge of ice or bank (E4), the shaft turning in the water (E7), the market behind
    //        the banks (E8), the nearest cocoa cart (E9), the sleigh going round the sky (E10), the nearest pennant (E11).
    //   now and then: a gust over the ice (E3) and the mast's lanterns swinging in it (E12), broken ice knocking about (E5), the
    //        pond's ice groaning far off and deep down (E6), snow sliding off a fir (E13).
    // E2, E4 and E11 are other maps' own files (one take for one thing).
    public sealed partial class RoyalIcePondSound
    {
        const string HighWind = "RookRampartSfx/RrHighWind", Lapping = "PawnRushGardenSfx/MoatLap", Flapping = "KnightStablesSfx/KsBannerFlap";
        const float AirCross = 1.2f, AirWake = 2f, SleighFar = 60f;
        const int BowlAir = 0, YardAir = 1, WindAir = 2;
        static readonly string[] Airs = { "IpBowlTone", "IpYardTone", HighWind };

        sealed class Place { public AudioSource source; public string name; public System.Func<Vector3, Vector3> at; }

        readonly AudioSource[] airs = new AudioSource[Airs.Length];
        readonly float[] airMix = new float[Airs.Length];
        readonly List<Place> places = new List<Place>();
        readonly List<Vector3> cocoa = new List<Vector3>(), pennants = new List<Vector3>();
        AudioSource bells;
        RoyalIcePondSanta santa;
        float airAge, santaAt, gustIn = 6f, brashIn = 3f, groanIn = 10f, firIn = 8f;

        // For the check: how loud each flat tone is (0 .. 1 of its own), the places heard.
        public float Air(int i) => airMix[i];
        public bool PlaceHeard(string name) { foreach (var p in places) if (p.name == name && p.source.isPlaying && p.source.volume > 0f) return true; return false; }
        public bool BellsHeard => bells != null && bells.isPlaying && bells.volume > 0f;

        void FindAir()
        {
            for (int i = 0; i < Airs.Length; i++)
            {
                airs[i] = Loop(Airs[i], frame.position, 1f, 500f);
                if (airs[i] != null) airs[i].spatialBlend = 0f;
            }
            Spot(Lapping, 4f, 16f, Shore);
            Vector3 mill = new Vector3(T.Windmill.x + 2.5f, T.WaterY, T.K.y), hub = new Vector3(T.K.x - T.HubR, T.WaterY, T.K.y);
            Spot("IpShaftWater", 3f, 12f, e => new Vector3(Mathf.Clamp(e.x, mill.x, hub.x), mill.y, mill.z));
            foreach (float deg in new[] { 0f, 180f }) { var stalls = T.P(56f, deg, 12f); Spot("IpMarket", 12f, 50f, e => stalls); }
            var table = Resources.Load<TextAsset>("RoyalIcePond/Models/Z4/ip_z4_layout");      // (as RoyalIcePondDressing.LayMarket reads it)
            if (table != null)
                foreach (var line in table.text.Split('\n'))
                {
                    var f = line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                    if (f.Length >= 4 && f[0] == "cocoa_cart") cocoa.Add(new Vector3(Number(f[1]), Number(f[2]) + 1.2f, Number(f[3])));
                }
            if (cocoa.Count > 0) Spot("IpCocoaSteam", 6f, 24f, e => Nearest(cocoa, e));
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.name == "IP jetty gate's pennant" || r.name == "IP skating yard mast's pennant" || r.name == "IP tower flag") pennants.Add(frame.InverseTransformPoint(r.bounds.center));
            if (pennants.Count > 0) Spot(Flapping, 4f, 18f, e => Nearest(pennants, e));
            bells = Loop("IpSantaBells", frame.position, 14f, 70f);
        }

        static float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        void Spot(string name, float near, float far, System.Func<Vector3, Vector3> at)
        {
            var a = Loop(name, frame.TransformPoint(at(new Vector3(0f, 0f, 20f))), near, far);
            if (a != null) places.Add(new Place { source = a, name = name, at = at });
        }

        static Vector3 Nearest(List<Vector3> of, Vector3 to)
        {
            var best = of[0];
            foreach (var p in of) if ((p - to).sqrMagnitude < (best - to).sqrMagnitude) best = p;
            return best;
        }

        // The water's edge nearest `e`: the bank all round, the two sides of the ice where it lies.
        static Vector3 Shore(Vector3 e)
        {
            float r = T.Radius(e), a = T.Angle(e), best = T.RBank;
            if (a >= T.BandA0 && a <= T.BandA1)
                foreach (float edge in new[] { T.RIceIn, T.RIceOut }) if (Mathf.Abs(r - edge) < Mathf.Abs(r - best)) best = edge;
            return T.P(best, a, T.WaterY);
        }

        void AirAndWater(float dt)
        {
            airAge += dt;
            var world = SectionSoundGate.EarOr(frame.position);
            var e = frame.InverseTransformPoint(world);
            float wake = Mathf.Clamp01(airAge / AirWake), r = T.Radius(e), deg = T.Angle(e);
            float yard = Mathf.Max(Mathf.InverseLerp(20f, 11f, e.z), Mathf.InverseLerp(108f, 116f, e.z));
            // (kept inside the pond, wherever the ear is: the gate asks a sound's own place whose it is)
            var here = frame.TransformPoint(new Vector3(Mathf.Clamp(e.x, -T.RRim, T.RRim), Mathf.Clamp(e.y, 0f, 38f), Mathf.Clamp(e.z, 1f, T.ExitZ - 1f)));
            for (int i = 0; i < airs.Length; i++)
            {
                float to = i == BowlAir ? 1f - .5f * yard : i == YardAir ? yard : Mathf.InverseLerp(5.5f, 12f, e.y) * (1f - .4f * yard);
                airMix[i] = Mathf.MoveTowards(airMix[i], to, dt / AirCross);
                Hold(airs[i], Airs[i], here, airMix[i] * wake);
            }
            foreach (var p in places) Hold(p.source, p.name, frame.TransformPoint(p.at(e)), wake);
            Bells(wake);

            gustIn -= dt; brashIn -= dt; groanIn -= dt; firIn -= dt;
            if (gustIn <= 0f)
            {
                gustIn = Random.Range(9f, 18f);
                float at = Mathf.Clamp(deg, T.BandA0, T.BandA1);
                Play(Take("IpGust", 3), frame.TransformPoint(T.P(T.RRun, at + Random.Range(-15f, 15f), 1.5f)), 10f, 34f, Random.Range(.7f, 1f), Random.Range(.92f, 1.08f));
                Vector3 ring = T.P(B.MastR, B.MastA, B.MastH * .6f);
                After(Random.Range(.7f, 1.2f), Take("IpLantern", 2), frame.TransformPoint(ring), 4f, 18f, 1f, Random.Range(.94f, 1.06f));
            }
            if (brashIn <= 0f)
            {
                brashIn = Random.Range(3f, 7f);
                Play(Take("IpBrash", 4), frame.TransformPoint(Shore(T.P(r, deg + Random.Range(-14f, 14f)))), 5f, 18f, Random.Range(.6f, 1f), Random.Range(.88f, 1.1f));
            }
            if (groanIn <= 0f)
            {
                groanIn = Random.Range(14f, 30f);
                Play(Take("IpIceGroan", 4), frame.TransformPoint(T.P(Random.Range(8f, 34f), deg + Random.Range(90f, 270f), -8f)), 45f, 110f, Random.Range(.7f, 1f), Random.Range(.86f, 1.04f));
            }
            if (firIn <= 0f)
            {
                firIn = Random.Range(10f, 25f);
                Play(Take("IpFirSnow", 3), frame.TransformPoint(T.P(Random.Range(51f, 57f), deg + Random.Range(-22f, 22f), 9f)), 8f, 36f, Random.Range(.7f, 1f), Random.Range(.9f, 1.08f));
            }
        }

        // E10: the sleigh is hung up by the dressing some frames after the start; its round goes wider than the pond is heard, so
        // its bells stay within that (the same way off).
        void Bells(float wake)
        {
            if (bells == null) return;
            if (santa == null && Time.time >= santaAt) { santaAt = Time.time + 1f; santa = GetComponentInChildren<RoyalIcePondSanta>(true); }
            if (santa == null || !santa.isActiveAndEnabled) { Hold(bells, "IpSantaBells", bells.transform.position, 0f); return; }
            var p = frame.InverseTransformPoint(santa.Sleigh.position) - new Vector3(T.C.x, 0f, T.C.y);
            var flat = Vector2.ClampMagnitude(new Vector2(p.x, p.z), SleighFar);
            Hold(bells, "IpSantaBells", frame.TransformPoint(new Vector3(T.C.x + flat.x, Mathf.Min(p.y, 38f), T.C.y + flat.y)), wake);
        }
    }
}
