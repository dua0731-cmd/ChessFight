using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // R1120 12-27, sign 4: the floes and the pavilion's eave snow (the list's B4, B7, C24 - C35).
    //   The floes run on every PC from the pawns it sees (PondFloe), so what they do is read off them:
    //   B7   it tips under two or more.   C24  it is pushed down by a landing, louder the harder.   C25  it bobs up as the last one leaves.
    //   C26  the water under the two floes nearest the ear.
    //   The sweep cart goes round on the clock (T.SnowAngle):
    //   B4   the snow over a climber's head stirs, EaveLead before it comes down there.   C27, C28  the cart's wheels and its blade.
    //   C29, C30  the snow pouring over the eave behind it, and its splash in the water just after.
    //   C31  the snow knocks a pawn off the wall or along the roof: judged where the pawns are simulated, heard on every PC.
    //   C32 - C34  the two paddle wheels: a slap a paddle, their dripping, an axle's creak now and then.   C35  the wind vane, at no beat.
    public sealed partial class RoyalIcePondSound
    {
        public const int HitSnow = 131;            // CourseHitSound's kinds (EaveSnow gives it)
        const float EaveLead = .5f, EaveAgain = 2f, TipAgain = 1.2f, BobAgain = .6f;
        const float SlapEvery = 360f / EaveSnow.PaddleCount / EaveSnow.PaddleTurn, AxleEvery = 360f / EaveSnow.PaddleTurn;
        const float PaddleIn = 26.4f / EaveSnow.PaddleTurn;       // s into a beat: a paddle's tip meets the water .2 m under the axle

        sealed class Slab { public PondFloe floe; public int landings, on; public bool tips; public float tipAt = -9f, bobAt = -9f; }

        // Loops shared by the nearest of many: each keeps what it sounds for while that is among the nearest, else fades and moves on.
        sealed class Shared { public AudioSource source; public int on = -1; public float gain; }

        Slab[] floes = System.Array.Empty<Slab>();
        readonly Shared[] laps = new Shared[2];
        AudioSource sweepRoll, sweepBlade, eavePour, eaveFall;
        AudioSource[] drips = System.Array.Empty<AudioSource>();
        Vector3[] wheels = System.Array.Empty<Vector3>();
        readonly List<ICharacterDriver> climbers = new List<ICharacterDriver>();
        readonly Dictionary<ICharacterDriver, float> warnedAt = new Dictionary<ICharacterDriver, float>();
        readonly float[] nearestFar = new float[4];
        readonly int[] nearestOnes = new int[4];
        float wallAt, eaveWarnedAt = -9f, vaneIn = 4f;

        // For the check.
        public float LapLoud(int i) => laps[i] == null ? 0f : laps[i].gain;
        public Vector3 LapAt(int i) => laps[i].source.transform.position;
        public Vector3 PourAt => eavePour.transform.position;
        public Vector3 SweepAt => sweepRoll.transform.position;

        void FindPavilion()
        {
            var ones = GetComponentsInChildren<PondFloe>(true);
            floes = new Slab[ones.Length];
            for (int i = 0; i < ones.Length; i++) floes[i] = new Slab { floe = ones[i], landings = ones[i].Landings };
            for (int i = 0; i < laps.Length; i++) laps[i] = new Shared { source = Loop("IpFloeLap", frame.TransformPoint(T.P(T.RingR[0], 90f)), 4f, 14f) };
            var lane = frame.TransformPoint(T.P(T.SnowR, 0f, 3.6f));
            sweepRoll = Loop("IpSweepRoll", lane, 4f, 18f);
            sweepBlade = Loop("IpSweepScrape", lane, 4f, 16f);
            eavePour = Loop("IpEavePour", lane, 4f, 18f);
            eaveFall = Loop("IpEaveSplash", lane, 3f, 14f);
            var eave = GetComponentInChildren<EaveSnow>(true);
            if (eave != null)
            {
                wheels = new Vector3[eave.Paddles.Count];
                for (int i = 0; i < wheels.Length; i++) wheels[i] = eave.Paddles[i].position;
            }
            drips = new AudioSource[wheels.Length];
            for (int i = 0; i < drips.Length; i++) drips[i] = Loop("IpPaddleDrip", wheels[i], 3f, 12f);
        }

        void Pavilion(double now, bool ticks, float dt)
        {
            foreach (var one in floes)
            {
                var f = one.floe;
                if (f == null) continue;
                var top = f.transform.position;
                if (f.Landings != one.landings)
                {
                    one.landings = f.Landings;
                    Play(Take("IpFloeDip", 3), top, 5f, 18f, Mathf.Lerp(.5f, 1f, Mathf.InverseLerp(.1f, .45f, f.DipSpeed)), Random.Range(.92f, 1.06f));
                }
                bool tips = f.Standing >= 2;
                if (tips && !one.tips && Time.time - one.tipAt > TipAgain) { one.tipAt = Time.time; Play("IpFloeTip", top, 5f, 14f, 1f, Random.Range(.96f, 1.04f)); }
                one.tips = tips;
                if (one.on > 0 && f.OnIt == 0 && Time.time - one.bobAt > BobAgain) { one.bobAt = Time.time; Play(Take("IpFloeBob", 2), top, 4f, 14f, 1f, Random.Range(.92f, 1.08f)); }
                one.on = f.OnIt;
            }
            Share(laps, "IpFloeLap", floes.Length, i => floes[i].floe.transform.position, dt);

            float a = T.SnowAngle(now), behind = a + T.SnowSpan * .5f;
            Hold(sweepRoll, "IpSweepRoll", frame.TransformPoint(T.P(T.SnowR, a, 3.6f)), 1f);
            Hold(sweepBlade, "IpSweepScrape", frame.TransformPoint(T.P(T.SnowR + .6f, a - 9f, 3.4f)), 1f);
            Hold(eavePour, "IpEavePour", frame.TransformPoint(T.P(T.RPav + .4f, behind, 1.5f)), 1f);
            Hold(eaveFall, "IpEaveSplash", frame.TransformPoint(T.P(T.RPav + 1f, a + T.SnowSpan, T.WaterY)), 1f);
            for (int i = 0; i < drips.Length; i++) Hold(drips[i], "IpPaddleDrip", wheels[i], 1f);
            Climbers(a);
            if (ticks)
            {
                if (Beat(now, SlapEvery, PaddleIn)) foreach (var w in wheels) Play(Take("IpPaddleSlap", 4), w + Vector3.down * .2f, 3f, 16f, Random.Range(.75f, 1f), Random.Range(.92f, 1.06f));
                for (int i = 0; i < wheels.Length; i++) if (Beat(now, AxleEvery, 2f + 4.1f * i)) Play("IpPaddleAxle", wheels[i], 3f, 12f, 1f, Random.Range(.92f, 1.04f));
            }
            vaneIn -= dt;
            if (vaneIn <= 0f) { vaneIn = Random.Range(5f, 9f); Play(Take("IpVaneCreak", 2), frame.TransformPoint(T.P(0f, 0f, 6.7f)), 4f, 16f, Random.Range(.7f, 1f), Random.Range(.92f, 1.06f)); }
        }

        // B4: whoever is on the wall. The cart goes clockwise, so the snow comes down at `deg` as its angle falls to it.
        void Climbers(float cart)
        {
            if (Time.time >= wallAt)
            {
                wallAt = Time.time + LookEvery;
                climbers.Clear();
                climbers.AddRange(IcePondReach.Drivers(frame.TransformPoint(new Vector3(T.C.x, 1.6f, T.C.y)), new Vector3(T.RPav + 1.2f, 1.6f, T.RPav + 1.2f), frame.rotation));
                if (warnedAt.Count > 32) warnedAt.Clear();      // (pawns that are gone)
            }
            foreach (var who in climbers)
            {
                if (who as Component == null) continue;
                var p = frame.InverseTransformPoint(IcePondReach.Feet(who));
                float r = T.Radius(p), deg = T.Angle(p);
                if (r < T.RPav - .3f || r > T.RPav + 1.1f || p.y < .4f || p.y > T.EaveY) continue;
                float till = (float)T.Mod(cart - deg, 360.0) * T.SnowTurn / 360f;
                if (till > EaveLead || till < .1f || warnedAt.TryGetValue(who, out float at) && Time.time - at < EaveAgain) continue;
                warnedAt[who] = Time.time;
                if (Time.time - eaveWarnedAt < .2f) continue;
                eaveWarnedAt = Time.time;
                Play("IpEaveWarn", frame.TransformPoint(T.P(T.RPav, deg, T.EaveY)), 6f, 14f);
            }
        }

        void Share(Shared[] shared, string name, int count, System.Func<int, Vector3> at, float dt)
        {
            var ear = SectionSoundGate.EarOr(frame.position);
            int n = Mathf.Min(shared.Length, nearestOnes.Length);
            for (int k = 0; k < n; k++) { nearestFar[k] = float.MaxValue; nearestOnes[k] = -1; }
            for (int i = 0; i < count; i++)
            {
                float d = (at(i) - ear).sqrMagnitude;
                int one = i;
                for (int k = 0; k < n; k++)
                    if (d < nearestFar[k]) { (d, nearestFar[k]) = (nearestFar[k], d); (one, nearestOnes[k]) = (nearestOnes[k], one); }
            }
            foreach (var s in shared)
            {
                if (s.source == null) continue;
                bool stays = false;
                for (int k = 0; k < n; k++) stays |= s.on >= 0 && nearestOnes[k] == s.on;
                s.gain = Mathf.MoveTowards(s.gain, stays ? 1f : 0f, dt * 2.5f);
                if (!stays && s.gain <= 0f)
                    for (int k = 0; k < n && !stays; k++)
                    {
                        int want = nearestOnes[k];
                        if (want < 0) continue;
                        bool taken = false;
                        foreach (var o in shared) taken |= o != s && o.on == want;
                        if (!taken) { s.on = want; stays = true; }
                    }
                Hold(s.source, name, s.on >= 0 && s.on < count ? at(s.on) : s.source.transform.position, s.gain);
            }
        }
    }
}
