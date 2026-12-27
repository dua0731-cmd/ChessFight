using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalKitchenBuilder;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush
{
    // R1097 12-20 (the user: "확인 다음 사운드" after the floors; Docs/PawnRush/PAWN_RUSH_ROYAL_KITCHEN_SFX.md section D):
    // the kitchen's bed of sound, under every device. No voices, no music. ElevenLabs takes baked by
    // ArtSource/PawnRush/RoyalKitchen/Sound/bake.py into Resources/RoyalKitchenSfx.
    //   D1  RkKitchenTone   the vaulted kitchen's hush, 2D, everywhere in the kitchen.
    //   D2  RkHearthRoar    the big hearth (x WestX0 .. LandingX0 along the mantel's foot) - a line: the source sits at the
    //                       point of it nearest the listener, as the lighting draws the fire as a line.
    //   D3  RkHearthPop0-3  a log popping, at the moment and the spot the effect throws its handful of sparks
    //                       (RoyalKitchenFx.HearthPopped).
    //   D4  RkFatDrip       fat hissing on the coals under each of the five spit racks - every rack alike.
    //   D5  RkAshPitLoop    the ash pit's embers (a line along z).
    //   D6  RkStockPot      the two stock pots simmering.
    //   D7  RkSinkWater     the west stone sinks (a line along z).
    //   D8  RkWasherScrub / RkWasherRinse  the plate washer's 4 s cycle on the devices' clock, at his animation's moments
    //                       (rk_k3_cook_roles.washer): the brush back on the plate at 3.6 s scrubs on to 1.65 s of the next
    //                       cycle; he looks at it (quiet), then dips it in the tub 2.35 - 3.25 s. 12-20 (the user: "설거지 하는
    //                       행동이랑 사운드가 안맞아"): one 3.7 s take from the cycle's top sounded through his look and missed the dip.
    //   D9  RkKeeperRake    the hearth keeper's 4.8 s cycle (poker in, two rakes, the flip), likewise.
    //   D10 RkRangeHeat     the range's hot iron ticking behind the front strip (a line along z).
    //   D11 RkServingLift   the dumbwaiter by the serving gallery: its rope and a bell upstairs, every 20 - 40 s.
    //   D12 RkBanquetAbove  the banquet hall upstairs, muffled, 2D - only towards the hearth and the serving gallery.
    // Fades in over FadeIn s. The same on every PC (the cycles read ObstacleClock), nothing sent.
    public sealed class RoyalKitchenAmbience : MonoBehaviour
    {
        const string Folder = "RoyalKitchenSfx/";
        // the AudioSource volumes bake.py gives (heard at the list's levels)
        const float ToneGain = .249f, RoarGain = 1f, FatGain = .467f, AshGain = 1f, PotGain = .395f, SinkGain = .668f,
                    ScrubGain = .5f, RinseGain = .282f, KeeperGain = 1f, RangeGain = .249f, LiftGain = .249f, BanquetGain = .125f;
        static readonly float[] PopGain = { .68f, 1f, 1f, .553f };
        const float FadeIn = 2f, WasherLoop = 4f, ScrubAt = 3.6f, RinseAt = 2.35f, KeeperLoop = 4.8f, LiftRound = 30f, LiftSpread = 10f;
        // D12: up to nothing south of BanquetZ0, all of it north of BanquetZ1 (the hearth and the serving gallery)
        const float BanquetZ0 = 85f, BanquetZ1 = 98f;

        sealed class Line
        {
            public AudioSource a;
            public Vector3 from, to;
            public float gain;
        }

        readonly List<Line> lines = new List<Line>();
        readonly List<(AudioSource a, float gain)> fixedLoops = new List<(AudioSource, float)>();
        AudioSource tone, banquet, scrub, rinse, keeper, lift;
        readonly AudioClip[] pops = new AudioClip[4];
        AudioListener listener;
        float age, banquetMix;
        long liftRung = long.MinValue;
        long scrubCycle = -1, rinseCycle = -1, keeperCycle = -1;
        int missing;

        void Start()
        {
            var ear = new GameObject("RK room tones").transform;
            ear.SetParent(transform, false);
            tone = Loop(ear.gameObject, "RkKitchenTone", false, 0f, 0f);
            banquet = Loop(ear.gameObject, "RkBanquetAbove", false, 0f, 0f);

            float hearthZ = (B.MantleZ0 + B.MantleZ1) * .5f;
            AddLine("RkHearthRoar", RoarGain, 4f, 40f, new Vector3(B.WestX0, 2f, hearthZ), new Vector3(B.LandingX0, 2f, hearthZ));
            float pitX = (B.PitX0 + B.PitX1) * .5f;
            AddLine("RkAshPitLoop", AshGain, 3f, 25f, new Vector3(pitX, B.PitY + .5f, B.HobZ0), new Vector3(pitX, B.PitY + .5f, B.HobZ1));
            float sinkX = (B.RoomX0 + B.LaneX0) * .5f;
            AddLine("RkSinkWater", SinkGain, 2f, 12f, new Vector3(sinkX, B.TableY, B.LaneZ0), new Vector3(sinkX, B.TableY, B.LaneZ1));
            float rangeX = (B.StripX1 + B.HobX1) * .5f;
            AddLine("RkRangeHeat", RangeGain, 2f, 14f, new Vector3(rangeX, B.HobY + .3f, B.HobZ0), new Vector3(rangeX, B.HobY + .3f, B.WoodZ0));

            float laneZ = (T.RoastLaneZ[0] + T.RoastLaneZ[1]) * .5f;
            for (int g = 0; g < T.RoastGapX0.Length; g++)
                Spot("RkFatDrip", FatGain, 3f, 20f, new Vector3(T.RoastX(g), T.SpitY - 1.5f, laneZ));
            foreach (var pot in T.Pots)
                Spot("RkStockPot", PotGain, 3f, 25f, new Vector3(pot.x, T.PotRim, pot.y));

            scrub = OneShot("RK plate washer's scrub", "RkWasherScrub", new Vector3(-23f, 1.2f, 15f), 3f, 18f);
            rinse = OneShot("RK plate washer's rinse", "RkWasherRinse", new Vector3(-23f, .9f, 15.6f), 3f, 18f);
            keeper = OneShot("RK hearth keeper's sounds", "RkKeeperRake", new Vector3(20f, 1.2f, 97f), 3f, 20f);
            lift = OneShot("RK serving lift's sounds", "RkServingLift", new Vector3(-35.5f, B.ServeY + 1.5f, 109f), 3f, 18f);

            for (int i = 0; i < pops.Length; i++) pops[i] = Load("RkHearthPop" + i);
            RoyalKitchenFx.HearthPopped += Popped;
            Debug.Log($"[왕궁 주방 소리] 공간음: 선 {lines.Count} · 고정 {fixedLoops.Count} · 빠진 파일 {missing}");
        }

        void OnDestroy() => RoyalKitchenFx.HearthPopped -= Popped;

        AudioClip Load(string name)
        {
            var clip = Resources.Load<AudioClip>(Folder + name);
            if (clip == null)
            {
                missing++;
                Debug.LogWarning("[왕궁 주방 소리] 공간음 파일이 없습니다: Resources/" + Folder + name);
            }
            return clip;
        }

        AudioSource Loop(GameObject host, string name, bool spatial, float near, float far)
        {
            var clip = Load(name);
            if (clip == null) return null;
            var a = host.AddComponent<AudioSource>();
            a.clip = clip;
            a.loop = true;
            a.playOnAwake = false;
            a.dopplerLevel = 0f;
            a.volume = 0f;
            a.spatialBlend = spatial ? 1f : 0f;
            if (spatial)
            {
                a.rolloffMode = AudioRolloffMode.Linear;
                a.minDistance = near;
                a.maxDistance = far;
            }
            a.time = UnityEngine.Random.value * clip.length;
            SectionSoundGate.Gate(a);
            a.Play();
            return a;
        }

        void AddLine(string name, float gain, float near, float far, Vector3 from, Vector3 to)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = (from + to) * .5f;
            var a = Loop(go, name, true, near, far);
            if (a != null) lines.Add(new Line { a = a, from = from, to = to, gain = gain });
        }

        void Spot(string name, float gain, float near, float far, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            var a = Loop(go, name, true, near, far);
            if (a != null) fixedLoops.Add((a, gain));
        }

        AudioSource OneShot(string label, string name, Vector3 at, float near, float far)
        {
            var clip = Load(name);
            if (clip == null) return null;
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            var a = go.AddComponent<AudioSource>();
            a.clip = clip;
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = near;
            a.maxDistance = far;
            a.dopplerLevel = 0f;
            SectionSoundGate.Gate(a);
            return a;
        }

        // D3: the effect's pop, where it threw its sparks (world).
        void Popped(Vector3 at)
        {
            int k = UnityEngine.Random.Range(0, pops.Length);
            if (pops[k] == null) return;
            Vector3 ear = SectionSoundGate.EarOr(at);
            if ((ear - at).sqrMagnitude > 30f * 30f) return;
            var go = new GameObject("RK hearth pop");
            go.transform.SetParent(transform, true);
            go.transform.position = at;
            var a = go.AddComponent<AudioSource>();
            a.clip = pops[k];
            a.volume = PopGain[k] * Wake;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 3f;
            a.maxDistance = 30f;
            a.dopplerLevel = 0f;
            SectionSoundGate.Gate(a);
            a.Play();
            Destroy(go, pops[k].length + .1f);
        }

        float Wake => Mathf.Clamp01(age / FadeIn);

        void Update()
        {
            age += Time.deltaTime;
            float wake = Wake;
            if (listener == null || !listener.isActiveAndEnabled) listener = FindAnyObjectByType<AudioListener>();
            Vector3 l = listener != null ? transform.InverseTransformPoint(listener.transform.position) : Vector3.zero;

            if (tone != null) tone.volume = ToneGain * wake;
            banquetMix = Mathf.MoveTowards(banquetMix, listener != null ? Mathf.InverseLerp(BanquetZ0, BanquetZ1, l.z) : 0f, Time.deltaTime / 1.5f);
            if (banquet != null) banquet.volume = BanquetGain * banquetMix * wake;

            foreach (var line in lines)
            {
                Vector3 d = line.to - line.from;
                float u = Mathf.Clamp01(Vector3.Dot(l - line.from, d) / d.sqrMagnitude);
                line.a.transform.localPosition = line.from + d * u;
                line.a.volume = line.gain * wake;
            }
            foreach (var (a, gain) in fixedLoops) a.volume = gain * wake;

            double now = ObstacleClock.Now;
            Cycle(scrub, ScrubGain, now - ScrubAt, WasherLoop, ref scrubCycle);
            Cycle(rinse, RinseGain, now - RinseAt, WasherLoop, ref rinseCycle);
            Cycle(keeper, KeeperGain, now, KeeperLoop, ref keeperCycle);
            // R1194 (the map online check): once in every 30 s of the clock all PCs share, somewhere in its first 10 (so 20 - 40 s
            // apart as before) - each PC rang it by its own dice before, and the bell came at another moment on every one.
            long round = (long)Math.Floor(now / LiftRound);
            bool due = now - round * (double)LiftRound >= LiftSpread * Chance(round);
            if (liftRung == long.MinValue) liftRung = due ? round : round - 1;   // (joined after this round's: wait for the next)
            else if (lift != null && due && round != liftRung)
            {
                liftRung = round;
                lift.volume = LiftGain * wake;
                lift.Play();
                SoundTap.Say(lift.clip, lift.transform.position, lift.volume);   // editor only (R1194)
            }
        }

        static float Chance(long n)
        {
            unchecked
            {
                uint h = (uint)n * 2654435761u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                return (h & 0xFFFF) / 65535f;
            }
        }

        // A cook's cycle (or the moment `now` is shifted to) comes round again: his sound from its top (the clip is his cycle's length or a little less).
        static void Cycle(AudioSource a, float gain, double now, float loop, ref long last)
        {
            if (a == null) return;
            long n = (long)Math.Floor(now / loop);
            if (n == last) return;
            bool first = last < 0;
            last = n;
            if (first) return;   // joined mid-cycle: wait for the next top
            a.volume = gain;
            a.Play();
            SoundTap.Say(a.clip, a.transform.position, gain);   // editor only (R1194)
        }
    }
}
