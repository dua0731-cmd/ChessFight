using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalKitchenBuilder;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush
{
    // R1097 (user 12-19: "나이트 마구간이랑 왕실 초상화 사운드 작업이랑 같이 1번 부터 시작"; the list:
    // Docs/PawnRush/PAWN_RUSH_ROYAL_KITCHEN_SFX.md): the royal kitchen's sounds, beat by beat, the knight stables' way
    // (KnightStablesSound, itself the banquet hall's GrandBanquetHallSound, R844). Every device is a pure function of the
    // shared obstacle clock (RoyalKitchenTimes), so each sound is played on every PC at the same moment by reading that
    // clock here - nothing is sent for them. A pawn knocked down or pushed is judged on one PC only (offline, or a match's
    // host): that sound goes out as a course hit (Gameplay.CourseHitSound, the pawn's timed effect) so every PC hears it -
    // the protocol is as it was.
    //   ① plate racks (3 rows) each row's 6 s, both its gaps (west, then east 3 s on): the handful taken out as the gap
    //                          opens (row 1: the washer pulls ten dry plates, B1; rows 2 and 3: the row above's leaning
    //                          plates knock it out, B2), its fall onto the tier below (B3 - the 3rd row's onto the
    //                          scullery's flagstones), its roll on its rims (B4) and, rows 1 and 2, its clunk against the
    //                          rack below (A2, the warning that the gap below opens next); the wet plates held dripping
    //                          over the gap (A1, the warning) and slid down into it (B6). A pawn the rolling plates knock
    //                          down: a porcelain thump (B5); a pawn the wet plates push back: a wet slap (B7) - every PC.
    //                          The dresser's three oak tiers step in wood and land with a board's knock (C-1; the
    //                          portrait gallery's PgWoodLand - one take for one thing).
    //   ② pot drums (12-20)      the five wet oak drums rumbling on their rollers while they turn (B8, a loop each, at the
    //                          point of its axis nearest the ear) and the crank's gears beyond the screen (B11); the crank
    //                          changing hands (A3, the warning), the drums jolting to a stop (B9) and lurching off the
    //                          other way (B10). Each gap's brush: swung in over the screen (A4, the warning), each of its
    //                          scrubbing swings (B12 - since 12-20 the brush scrubs to and fro across its gap, so B13's
    //                          drawing back is one of them), drawn out and up (B14); a pawn it knocks down or pushes: a wet
    //                          bristle slap (B15) - every PC. The drums' insides step and land as a hollow wet barrel (C-1
    //                          BarrelFloor, C4: CourseSurfaceSound's own steps), the cradle's oak rollers as wood.
    // Clips: Resources/RoyalKitchenSfx (ArtSource/PawnRush/RoyalKitchen/Sound: ElevenLabs takes, bake.py). Every source
    // goes through SectionSoundGate (heard only in the kitchen, times the effects volume). Added by RoyalKitchenBuilder in
    // play; works on the grey box and on the dressed kitchen alike.
    public sealed class RoyalKitchenSound : MonoBehaviour
    {
        const string Folder = "RoyalKitchenSfx/";
        public static bool Enabled = true;

        // AudioSource volumes from bake.py (`vol`: heard close at the default effects volume as PAWN_RUSH_AUDIO.md section 0
        // asks; 1 where the take is quieter). The takes were picked by the numbers - the user picks by ear.
        static readonly Dictionary<string, float> Volume = new Dictionary<string, float>
        {
            // ① (12-19)
            { "RkWetPlateDrip", .895f }, { "RkPlateLean", 1f }, { "RkHandfulPull", .798f }, { "RkHandfulKnock", 1f },
            { "RkPlateCrash", .605f }, { "RkPlateCrashStone", 1f }, { "RkPlateShatterStone", 1f }, { "RkPlateRoll", .796f }, { "RkPlateRollStone", .612f },
            { "RkPlateHit", 1f }, { "RkWetPlateIn", 1f }, { "RkWetPlatePush", 1f },
            // ② (12-20)
            { "RkCrankSwap", .664f }, { "RkBrushSwing", .501f }, { "RkDrumRoll", .395f }, { "RkDrumStop", 1f }, { "RkDrumStart", .767f },
            { "RkCrankGear", .314f }, { "RkBrushScrub", .487f }, { "RkBrushOut", .308f }, { "RkBrushHit", .898f },
        };

        // The kitchen's kinds of course hit (CourseHitSound's `kind`, sent as a byte; the yard uses 0 - 2, the vault 40 - 47,
        // the stables 60 - 65, the portrait gallery 70 - 72).
        public const int HitPlateRoll = 80, HitPlatePush = 81, HitBrush = 82;

        // A clock step longer than this (the first frame, a hitch, joining late) plays nothing.
        const float LongestStep = .5f;
        const int Voices = 14;
        // ① Seconds into a gap's half of its row's cycle (RoyalKitchenTimes.RackGap): it opens (the handful out, the other
        //    gap's wet plates down), the handful lands on the tier below, it leans on the next rack, the wet plates held.
        const float FallEnd = T.ChainFall, LeanAt = T.ChainFall + T.ChainRoll, WetAt = T.RackOpen;

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> missing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            clips.Clear();
            missing.Clear();
            Enabled = true;
        }

        PlateRacks racks;
        KitchenDrum[] drums = new KitchenDrum[0];
        DrumBrush[] brushes = new DrumBrush[0];
        Transform crankWheel;
        AudioSource[] drumLoops = new AudioSource[0];
        AudioSource gearLoop;
        float rolling;   // 0 .. 1: the drums' loops faded in while they turn
        const float RollFade = .15f;
        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly float[] busyUntil = new float[Voices];   // when each voice's last sound ends (game time)
        int nextVoice;
        double before = double.NaN;
        bool ready;

        void Start()
        {
            MarkSurfaces();
            if (!Enabled) return;
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Kitchen sound " + (i + 1));
                go.transform.SetParent(transform, false);
                voices[i] = Source(go, 3f, 30f);
                voices[i].volume = 1f;
            }
            racks = GetComponentInChildren<PlateRacks>(true);
            if (racks != null)
            {
                racks.Rolled += PlatesRolled;
                racks.Pushed += PlatesPushed;
            }
            CourseHitSound.Heard += OnHeard;
            drums = GetComponentsInChildren<KitchenDrum>(true);
            brushes = GetComponentsInChildren<DrumBrush>(true);
            foreach (var b in brushes) b.Struck += Brushed;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "RK crank wheel") { crankWheel = t; break; }
            drumLoops = new AudioSource[drums.Length];
            for (int i = 0; i < drums.Length; i++) drumLoops[i] = Loop("RkDrumRoll", drums[i].transform.position, i, 2f, 20f);
            if (crankWheel != null) gearLoop = Loop("RkCrankGear", crankWheel.position, drums.Length, 3f, 25f);
            ready = true;
            Debug.Log($"[왕궁 주방 소리] 접시 꽂이 {(racks != null ? racks.Count : 0)}칸 · 통 {drums.Length} · 솔 {brushes.Length} · 크랭크 {(crankWheel != null ? 1 : 0)}");
        }

        void OnDestroy()
        {
            if (racks != null)
            {
                racks.Rolled -= PlatesRolled;
                racks.Pushed -= PlatesPushed;
            }
            foreach (var b in brushes) if (b != null) b.Struck -= Brushed;
            CourseHitSound.Heard -= OnHeard;
        }

        // C-1 (12-19, with ①): the dresser's three tiers are oak planks (rk_k1_dresser.py) - their steps are wood (WoodFloor)
        // and a landing on them knocks on a board (the portrait gallery's PgWoodLand0 - 2, as the stables' lofts). Every PC
        // marks its own copy; nothing is sent.
        const string GallerySfx = "PortraitGallerySfx/";
        const float GalleryWoodLand = 1f;
        const string DresserTier = "RK dresser tier ";

        // ② (12-20): the drums' insides are wet oak staves (rk_k1_scullery.py drum()) - a hollow barrel's steps and landings
        // (bake.py: RkBarrelStep0 - 5 at about the dry steps' level, RkBarrelLand0 - 2 the AudioSource volume it prints);
        // the cradle's rollers are oak.
        const string BarrelStep = Folder + "RkBarrelStep", BarrelLand = Folder + "RkBarrelLand";
        const float BarrelStepGain = .5f, BarrelLandGain = 1f;
        const int BarrelSteps = 6, BarrelLands = 3;

        void MarkSurfaces()
        {
            int wood = 0, barrel = 0;
            foreach (var d in GetComponentsInChildren<KitchenDrum>(true))
                foreach (var c in d.GetComponentsInChildren<Collider>(true))
                {
                    var s = c.GetComponent<CourseSurfaceSound>();
                    if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
                    s.step = BarrelStep;
                    s.stepTakes = BarrelSteps;
                    s.stepGain = BarrelStepGain;
                    s.land = BarrelLand;
                    s.landTakes = BarrelLands;
                    s.landGain = BarrelLandGain;
                    barrel++;
                }
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (c.name.StartsWith("RK cradle roller", StringComparison.Ordinal) && c.GetComponent<WoodFloor>() == null)
                {
                    c.gameObject.AddComponent<WoodFloor>();
                    wood++;
                }
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (!c.name.StartsWith(DresserTier, StringComparison.Ordinal)) continue;
                if (c.GetComponent<WoodFloor>() == null) c.gameObject.AddComponent<WoodFloor>();
                var s = c.GetComponent<CourseSurfaceSound>();
                if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
                s.land = GallerySfx + "PgWoodLand";
                s.landTakes = 3;
                s.landGain = GalleryWoodLand;
                wood++;
            }
            if (Application.isPlaying) Debug.Log($"[왕궁 주방 소리] 나무 바닥(그릇장 단 · 굴림대) {wood} · 통 속 {barrel}");
        }

        static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(Folder + name);
            clips[name] = clip;
            if (clip == null && missing.Add(name)) Debug.LogWarning("[왕궁 주방 소리] 소리 파일이 없어 재생하지 않습니다: Resources/" + Folder + name);
            return clip;
        }

        static float VolumeOf(string name) => Volume.TryGetValue(name, out var v) ? v : .5f;

        static AudioSource Source(GameObject on, float near, float far)
        {
            var a = on.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = near;
            a.maxDistance = far;
            a.dopplerLevel = 0f;
            a.volume = 0f;
            SectionSoundGate.Gate(a);
            return a;
        }

        // A one-off at a world spot, heard `near` .. `far` metres. Out of the listener's earshot it takes no voice; a new
        // sound takes a voice that has finished (else the one that finishes first) - the stables' way (12-19).
        AudioSource Play(string name, Vector3 at, float near, float far, float gain = 1f)
        {
            var clip = Clip(name);
            if (clip == null) return null;
            if ((SectionSoundGate.EarOr(at) - at).sqrMagnitude > far * far) return null;
            float now = Time.time;
            int pick = -1;
            for (int i = 0; i < Voices && pick < 0; i++)
            {
                int v = (nextVoice + i) % Voices;
                if (busyUntil[v] <= now) pick = v;
            }
            if (pick < 0)
            {
                pick = 0;
                for (int v = 1; v < Voices; v++) if (busyUntil[v] < busyUntil[pick]) pick = v;
            }
            var a = voices[pick];
            nextVoice = (pick + 1) % Voices;
            a.transform.position = at;
            a.minDistance = near;
            a.maxDistance = far;
            a.pitch = UnityEngine.Random.Range(.97f, 1.03f);
            a.volume = 1f;
            a.PlayOneShot(clip, VolumeOf(name) * gain);
            busyUntil[pick] = now + clip.length / Mathf.Max(.1f, a.pitch);
            return a;
        }

        // A loop at a spot, silent until Update gives it its level.
        AudioSource Loop(string name, Vector3 at, int index, float near, float far)
        {
            var clip = Clip(name);
            if (clip == null) return null;
            var go = new GameObject("Kitchen loop " + name + " " + (index + 1));
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var a = Source(go, near, far);
            a.clip = clip;
            a.loop = true;
            a.volume = 0f;
            a.time = clip.length * ((index * .37f) % 1f);   // never two loops in step
            a.Play();
            return a;
        }

        // Whether `mark` (seconds into a cycle of `length`) was passed going from cycle time `from` to `to` (a wrap
        // counts; a mark at 0 is the wrap itself).
        static bool Crossed(float from, float to, float mark, float length)
        {
            if (mark <= 0f) mark = length;
            if (to >= from) return from < mark && mark <= to;
            return from < mark || mark <= to;
        }

        // Played in Update, so the gate (its LateUpdate) has each pooled voice's new spot the same frame.
        void Update()
        {
            if (!ready) return;
            double now = ObstacleClock.Now;   // double: online it is Unix seconds (PITFALLS 158)
            double step = now - before;
            if (!double.IsNaN(before) && step > 0 && step < LongestStep)
            {
                Racks(before, now);
                Drums(before, now);
                Brushes(before, now);
            }
            Rolling(now);
            if (double.IsNaN(before) || step > 0) before = now;   // a clock that stands still keeps its last time
        }

        // ① Each row's 6 s from its own start (RackAt), its two halves: gap `o` opens at o * 3 s.
        void Racks(double from, double to)
        {
            if (racks == null) return;
            var frame = racks.transform;
            float half = T.RackCycle * .5f;
            for (int row = 0; row < T.RackZ.Length; row++)
            {
                float u0 = (float)T.Mod(from - T.RackAt[row], T.RackCycle), u1 = (float)T.Mod(to - T.RackAt[row], T.RackCycle);
                bool last = row == T.RackZ.Length - 1;
                float top = B.TierY[row], zm = T.RackZ[row] - T.Plate * .5f;
                for (int o = 0; o < 2; o++)
                {
                    float at0 = o * half, gx = T.GapX[o];
                    Vector3 place = frame.TransformPoint(new Vector3(gx, top + T.RackH * .5f, zm));
                    if (Crossed(u0, u1, at0, T.RackCycle))
                    {
                        // B1 / B2: the handful out of this gap; B6: the other gap's wet plates slide down into it.
                        if (row == 0) Play("RkHandfulPull", place, 3f, 20f);
                        else Play("RkHandfulKnock", place, 3f, 20f);
                        Vector3 other = frame.TransformPoint(new Vector3(T.GapX[1 - o], top + T.RackH * .5f, zm));
                        Play("RkWetPlateIn", other, 2f, 16f);
                    }
                    if (Crossed(u0, u1, at0 + FallEnd, T.RackCycle))
                    {
                        // B3: the handful down on the tier below, then B4 its roll; the 3rd row's breaks on the scullery's
                        // flagstones and its pieces skid on (12-19, "최종 밑은 깨지게 해줘": one take, the smash and the shards)
                        Vector3 down = Trip(frame, row, gx, top, zm, FallEnd - .001f);
                        Play(last ? "RkPlateShatterStone" : "RkPlateCrash", down, 3f, 22f);
                        if (!last) Play("RkPlateRoll", Trip(frame, row, gx, top, zm, FallEnd + T.ChainRoll * .5f), 2f, 16f);
                    }
                    if (!last && Crossed(u0, u1, at0 + LeanAt, T.RackCycle))
                        Play("RkPlateLean", Trip(frame, row, gx, top, zm, LeanAt - .001f), 2f, 14f);   // A2
                    if (Crossed(u0, u1, at0 + WetAt, T.RackCycle))
                    {
                        // A1: the wet plates dripping in their basket over the drop just north of this gap
                        // (12-19, PlateRacks)
                        Vector3 held = new Vector3(gx, top + T.HoverY + T.RackH * .5f, zm + T.HoverZ);
                        Play("RkWetPlateDrip", frame.TransformPoint(held), 2f, 14f);
                    }
                }
            }
        }

        // ② The drums' 14 s (RoyalKitchenTimes.DrumSpin): each half turns, the crank changes hands (the warning), they stop.
        void Drums(double from, double to)
        {
            if (drums.Length == 0) return;
            float c = 2f * T.RollHalf;
            float u0 = (float)T.Mod(from, c), u1 = (float)T.Mod(to, c);
            Vector3 middle = drums[drums.Length / 2].transform.TransformPoint(new Vector3(0f, -T.DrumD * .5f + .5f, 0f));
            Vector3 crank = crankWheel != null ? crankWheel.position : middle;
            for (int h = 0; h < 2; h++)
            {
                float h0 = h * T.RollHalf, stop = h0 + T.RollHalf - T.RollStop;
                if (Crossed(u0, u1, stop - T.RollWarn, c)) Play("RkCrankSwap", crank, 3f, 30f);   // A3
                if (Crossed(u0, u1, stop, c)) Play("RkDrumStop", middle, 3f, 22f);                 // B9
                if (Crossed(u0, u1, h0, c)) Play("RkDrumStart", middle, 3f, 22f);                  // B10
            }
        }

        // B8 / B11: the drums' rumble and the crank's gears while they turn, each drum's loop at the point of its axis
        // nearest the ear (low, where its staves run over the rollers).
        void Rolling(double now)
        {
            rolling = Mathf.MoveTowards(rolling, T.DrumSpin(now) != 0f ? 1f : 0f, Time.deltaTime / RollFade);
            Vector3 ear = SectionSoundGate.EarOr(transform.position);
            for (int i = 0; i < drums.Length; i++)
            {
                var a = drumLoops[i];
                if (a == null) continue;
                var d = drums[i].transform;
                float z = Mathf.Clamp(d.InverseTransformPoint(ear).z, -T.DrumL * .5f, T.DrumL * .5f);
                a.transform.position = d.TransformPoint(new Vector3(0f, -T.DrumD * .5f + .3f, z));
                a.volume = VolumeOf("RkDrumRoll") * rolling;
            }
            if (gearLoop != null) gearLoop.volume = VolumeOf("RkCrankGear") * rolling;
        }

        // ② Each gap's brush in its 2.4 s (RoyalKitchenTimes.Brush): swung in over the screen half a second before, its
        //   scrubbing swings across the gap, drawn out and up.
        void Brushes(double from, double to)
        {
            int swings = Mathf.RoundToInt(T.BrushSwings);
            foreach (var b in brushes)
            {
                if (b == null) continue;
                int k = b.Gap;
                double off = Array.IndexOf(T.BrushOrder, k) * T.BrushSlot;
                float u0 = (float)T.Mod(from - off, T.BrushCycle), u1 = (float)T.Mod(to - off, T.BrushCycle);
                Vector3 gap = drums.Length > k ? drums[k].transform.TransformPoint(new Vector3(0f, -T.DrumD * .5f + .5f, (T.DrumL + T.DrumGap) * .5f))
                                               : b.transform.position;
                if (Crossed(u0, u1, T.BrushCycle - T.BrushSide, T.BrushCycle)) Play("RkBrushSwing", gap, 2f, 16f);   // A4
                for (int j = 0; j < swings; j++)
                    if (Crossed(u0, u1, j * T.BrushSlot / swings, T.BrushCycle)) Play("RkBrushScrub", b.transform.position, 2f, 16f);   // B12
                if (Crossed(u0, u1, T.BrushSlot, T.BrushCycle)) Play("RkBrushOut", gap, 3f, 14f);   // B14
            }
        }

        // Where a row's handful is `u` s after its gap opened (RoyalKitchenTimes.HandfulTrip), in the world.
        static Vector3 Trip(Transform frame, int row, float gx, float top, float zm, float u)
        {
            T.HandfulTrip(row, u, out var offset, out _);
            return frame.TransformPoint(new Vector3(gx, top + T.Plate * .5f, zm) + offset);
        }

        // ① A pawn the rolling plates knocked down, a pawn the wet plates pushed back (each on the PC that judged it):
        //   sent on, so every PC hears it.
        void PlatesRolled(ImportedObstacleActor actor)
        {
            if (actor == null || actor.gameObject == null) return;
            CourseHitSound.Hit(actor.gameObject.transform, HitPlateRoll, actor.Position, 1f);
        }

        void PlatesPushed(ImportedObstacleActor actor)
        {
            if (actor == null || actor.gameObject == null) return;
            CourseHitSound.Hit(actor.gameObject.transform, HitPlatePush, actor.Position, 1f);
        }

        // ② A pawn a brush knocked down (or pushed west as it came in, quieter): sent on, so every PC hears it.
        void Brushed(ImportedObstacleActor actor, bool knocked)
        {
            if (actor == null || actor.gameObject == null) return;
            CourseHitSound.Hit(actor.gameObject.transform, HitBrush, actor.Position, knocked ? 1f : 0f);
        }

        // A course hit raised here (at once on the PC that gave it, on each client as it draws it).
        void OnHeard(int kind, Vector3 at, float strength)
        {
            if (!ready) return;
            if (kind == HitPlateRoll) Play("RkPlateHit", at, 3f, 22f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitPlatePush) Play("RkWetPlatePush", at, 2f, 16f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitBrush) Play("RkBrushHit", at, 3f, 22f, Mathf.Lerp(.45f, 1f, strength));   // B15 (a push: -7 dB)
        }
    }
}
