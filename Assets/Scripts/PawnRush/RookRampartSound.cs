using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using Random = UnityEngine.Random;
using B = ChessFight.PawnRush.RookRampartBuilder;
using T = ChessFight.PawnRush.RookRampartTimes;

namespace ChessFight.PawnRush
{
    // The rook rampart's sounds (R1153, 2026-12-25; the user: "그리고 그 사운드 같은 것도 같이 작업해야 되는데" -> the last takes come from a
    // team member's paid tool, "우리가 할 때는 임시로 무료로 구현해서 넣어도 되겠다"; the list: Docs/PawnRush/PAWN_RUSH_ROOK_RAMPART_SFX.md),
    // made as the royal clock tower's are (RoyalClockTowerSound, R1098): every device is a pure function of the shared obstacle clock, so
    // each PC plays its sounds by reading that clock and nothing is sent; a pawn knocked away is judged on one PC and goes out as a course
    // hit (Gameplay.CourseHitSound).
    //
    // TO CHANGE A SOUND, PUT A FILE IN Resources/RookRampartSfx WITH ITS NAME BELOW (several takes: a 1, 2, 3 behind the name). Nothing else
    // is to be done: how loud a file is and where its blow falls are measured when it is loaded. Until a name has a file, a take of another
    // map stands in for it.
    //
    //   ① the siege ladders   the pole coming down and catching the ladder (the warning), the ladder falling and hitting the bank, leaning on
    //                         the wall again; a climber thrown off (every PC)
    //   ② the murder holes    the lids rattling (the warning), dropping open, slamming shut: the lid of that colour nearest the listener
    //   ③ the siege towers    a horn a second before one leaves, its wheels as fast as it rolls, the bridge's chain, the bridge on the wall,
    //                         the ratchet a second before it rises (the warning)
    //   ④ the drill square    a small bell as a line lights up (the warning), the rook grinding along it, its halt; a pawn it hits (every PC)
    //   ⑤ the cranes          the rook: the crank gripped a second before it moves (the warning), its chain up and down, the arm across, the
    //                         stop; the knight: the ropes creaking as it turns, its leap through the air, its landing on the inner wall; the
    //                         treadwheels as fast as they turn
    //   ⑥ the king's banner   the wind a second before the gust (the warning), the cloth snapping full, flapping, falling back on the wall; a
    //                         climber thrown off (every PC)
    //   the floors and holds  the trapdoors and the towers' floors in wood, the ladders with the gallery's ladder loop, the banner in cloth
    //   the air               the yard below, the wind on the walls, the wind on the gatehouse's roof and the keep bridge
    //
    // Every source goes through SectionSoundGate (heard only in the rampart, times the effects volume). Added by RookRampartBuilder in play.
    public sealed class RookRampartSound : MonoBehaviour
    {
        const string Folder = "RookRampartSfx/";
        public static bool Enabled = true;
        // Every blow and call as a voice gets it, by its file: BotRunFilm lists what was heard on a run.
        public static event Action<string> Played;

        // ------------------------------------------------------------------ the sounds

        // One sound. Heard: how loud close by, at the settings' default effects volume (dBFS: the loudest .4 s of a take, the whole of a
        // loop; PAWN_RUSH_AUDIO.md section 0). Blow: its loudest moment falls on the device's moment, so it starts that much early; without
        // it the take starts at the moment.
        sealed class Sound
        {
            public float Heard;
            public bool Blow, Loop;
            public string[] StandIns;
            public Take[] Takes;
        }

        sealed class Take
        {
            public string Path;
            public AudioClip Clip;
            public float Volume, Lead;
        }

        static Sound Blow(float heard, params string[] standIns) => new Sound { Heard = heard, Blow = true, StandIns = standIns };
        static Sound Run(float heard, params string[] standIns) => new Sound { Heard = heard, StandIns = standIns };
        static Sound Loop(float heard, params string[] standIns) => new Sound { Heard = heard, Loop = true, StandIns = standIns };

        static readonly Dictionary<string, Sound> Sounds = new Dictionary<string, Sound>
        {
            // ①
            { "RrPole", Run(-25f, "KnightStablesSfx/KsPoleSwing") },
            { "RrPoleCatch", Blow(-22f, "PortraitGallerySfx/PgHookCatch") },
            { "RrLadderFall", Run(-21f, "RoyalClockTowerSfx/CtLeverSwing") },
            { "RrLadderLand", Blow(-19f, "PawnRushCarriageYardSfx/StackSet0", "PawnRushCarriageYardSfx/StackSet1") },
            { "RrLadderLean", Blow(-23f, "PortraitGallerySfx/PgBoardLay") },
            { "RrShakenOff", Run(-19f, "RoyalClockTowerSfx/CtShakenOff") },
            // ②
            { "RrLidRattle", Run(-24f, "KnightStablesSfx/KsLidRattle") },
            { "RrLidOpen", Blow(-21f, "KnightStablesSfx/KsLidOpen") },
            { "RrLidShut", Blow(-20f, "KnightStablesSfx/KsLidShut") },
            // ③
            { "RrTowerHorn", Run(-23f, "KnightStablesSfx/KsHornDistant") },
            { "RrTowerRoll", Loop(-29f, "PawnRushMiniGameSfx/sfx_cart_roll") },
            { "RrBridgeChain", Run(-24f, "PawnRushCarriageYardSfx/ChainLower1") },
            { "RrBridgeSlam", Blow(-18f, "PawnRushMiniGameSfx/sfx_bridge_slam") },
            { "RrBridgeRatchet", Run(-23f, "PortraitGallerySfx/PgLouverWind") },
            // ④
            { "RrLineBell", Run(-23f, "PawnRushMiniGameSfx/sfx_attack_squares") },
            { "RrRookSlide", Loop(-28f, "PawnRushMiniGameSfx/sfx_stone_drag") },
            { "RrRookStop", Blow(-22f, "PawnRushMiniGameSfx/sfx_castle_land") },
            { "RrRookHit", Run(-18f, "PawnRushCarriageYardSfx/CarriageHit0", "PawnRushCarriageYardSfx/CarriageHit1") },
            // ⑤
            { "RrCraneGrip", Blow(-23f, "RoyalClockTowerSfx/CtCrankGrip") },
            { "RrCraneUp", Run(-22f, "PawnRushCarriageYardSfx/ChainHoist0", "PawnRushCarriageYardSfx/ChainHoist1") },
            { "RrCraneDown", Run(-23f, "PawnRushCarriageYardSfx/ChainLower0", "PawnRushCarriageYardSfx/ChainLower1") },
            { "RrCraneTurn", Run(-24f, "PawnRushCarriageYardSfx/StackMove0", "PawnRushCarriageYardSfx/StackMove1") },
            { "RrCraneStop", Blow(-23f, "PortraitGallerySfx/PgRackStop") },
            { "RrTreadwheel", Loop(-31f, "PawnRushCarriageYardSfx/CraneSlew") },
            { "RrKnightTurn", Run(-24f, "RoyalClockTowerSfx/CtLeverCreak") },
            { "RrKnightLeap", Run(-22f, "KnightStablesSfx/KsLeapAir") },
            { "RrKnightLand", Blow(-19f, "KnightStablesSfx/KsStomp") },
            // ⑥
            { "RrBannerWarn", Run(-23f, "RoyalVaultSfx/RvWindWarn") },
            { "RrBannerSnap", Blow(-18f, "KnightStablesSfx/KsFlagSnap") },
            { "RrBannerGust", Loop(-28f, "RoyalVaultSfx/RvWindBlow") },
            { "RrBannerFall", Blow(-23f, "BanquetHallSfx/BhClothLay") },
            { "RrThrown", Run(-19f, "KnightStablesSfx/KsThrown") },
            // the holds and the air
            { "RrClimbCloth", Loop(-29f, "KnightStablesSfx/KsClimbTack") },
            { "RrYardTone", Loop(-34f, "PawnRushGardenSfx/GardenAmbience") },   // not KsYardTone: its blacksmith's hammer is louder than the warnings
            { "RrWallWind", Loop(-32f, "KnightStablesSfx/KsRoofWind") },
            { "RrHighWind", Loop(-32f, "KnightStablesSfx/KsHighWind") },
        };

        // Shared with the other maps, one take for one thing: a landing on boards, a wooden ladder and an oak post climbed (the volumes from
        // their own bakes: PortraitGallerySound, RoyalClockTowerSound).
        const string WoodLand = "PortraitGallerySfx/PgWoodLand", LadderClimb = "PortraitGallerySfx/PgClimbLadder", BeamClimb = "RoyalClockTowerSfx/CtClimbBeam";
        const int WoodLandTakes = 3;
        const float WoodLandGain = 1f, LadderClimbGain = .892f, BeamClimbGain = .558f;

        // The rampart's kinds of course hit (CourseHitSound's `kind`, sent as a byte; the kitchen uses 90 - 99).
        public const int HitLadder = 110, HitRook = 111, HitBanner = 112;

        const float Effects = .8f;        // the settings' default effects volume, at which Heard is meant
        const float LongestLead = .7f;    // no take starts earlier than this before its blow
        const float LongestStep = .5f;    // a clock step longer than this (the first frame, a hitch, joining late) plays nothing
        const int Voices = 20, MostTakes = 3;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var s in Sounds.Values) s.Takes = null;
            Enabled = true;
        }

        // Its own files, else the stand-ins.
        static Take[] Takes(string name)
        {
            var s = Sounds[name];
            if (s.Takes != null) return s.Takes;
            var found = new List<Take>();
            void Add(string path)
            {
                var clip = Resources.Load<AudioClip>(path);
                if (clip == null) return;
                var take = new Take { Path = path, Clip = clip };
                Measure(take, s);
                found.Add(take);
            }
            Add(Folder + name);
            for (int i = 1; i <= MostTakes; i++) Add(Folder + name + i);
            if (found.Count == 0) foreach (string path in s.StandIns) Add(path);
            if (found.Count == 0) Debug.LogWarning("[룩 성벽길 소리] 소리 파일이 없어 재생하지 않습니다: " + name);
            return s.Takes = found.ToArray();
        }

        // The volume that makes a take heard as loud as its sound should be, and how long after its start its loudest moment comes, read
        // from the file in hundredths of a second.
        static void Measure(Take take, Sound sound)
        {
            const int Loudest = 40;
            var clip = take.Clip;
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            int step = Mathf.Max(1, clip.frequency / 100), count = Mathf.Max(1, clip.samples / step), window = sound.Loop ? count : Mathf.Min(count, Loudest), top = 0;
            var part = new float[step * clip.channels];
            var power = new float[count];
            float sum = 0f, most = 0f;
            for (int i = 0; i < count; i++)
            {
                if (!clip.GetData(part, i * step)) break;
                foreach (float v in part) power[i] += v * v;
                power[i] /= part.Length;
                sum += power[i] - (i >= window ? power[i - window] : 0f);
                most = Mathf.Max(most, sum);
                if (power[i] > power[top]) top = i;
            }
            float loud = Mathf.Sqrt(most / window);
            take.Volume = loud > 0f ? Mathf.Min(1f, Mathf.Pow(10f, sound.Heard / 20f) / Effects / loud) : .5f;   // .5: the file's sound cannot be read
            take.Lead = sound.Blow ? Mathf.Min(LongestLead, top * .01f) : 0f;
        }

        // ------------------------------------------------------------------ the start

        // A loop that is there all the time and heard while it is wanted.
        sealed class Hum
        {
            public AudioSource Source;
            public float Full, Fade;
            public Transform On;
            public Vector3 Off;

            // want: 0 .. 1 of its volume
            public void Go(float want, float pitch = 1f)
            {
                if (On != null) Source.transform.position = On.position + Off;
                Source.pitch = pitch;
                float v = Source.volume = Mathf.MoveTowards(Source.volume, want * Full, Full * Time.deltaTime / Fade);
                if (v > 0f && !Source.isPlaying) Source.Play();
                else if (v <= 0f && Source.isPlaying) Source.Stop();
            }
        }

        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly float[] busyUntil = new float[Voices];          // when each voice's last sound ends (game time)
        readonly Transform[] carried = new Transform[Voices];    // what each voice moves with, and how far from it
        readonly Vector3[] apart = new Vector3[Voices];
        int nextVoice;
        SiegeLadder[] ladders;
        SiegeTower[] towers;
        DrillRook[] rooks;
        KingsBanner[] banners;
        RookCrane rookCrane;
        KnightCrane knightCrane;
        Hum[] rolls, slides, tones;
        Hum rookWheel, knightWheel, gust;
        double before = double.NaN, from, to;   // the clock at the last frame; the step being played
        bool ready;

        void Start()
        {
            MarkSurfaces();
            if (!Enabled) return;
            for (int i = 0; i < Voices; i++)
            {
                voices[i] = Source("RR sound " + (i + 1), 3f, 30f);
                voices[i].volume = 1f;
            }
            ladders = GetComponentsInChildren<SiegeLadder>(true);
            towers = GetComponentsInChildren<SiegeTower>(true);   // in the order they were built: A, B
            rooks = GetComponentsInChildren<DrillRook>(true);     // likewise 1 - 4
            banners = GetComponentsInChildren<KingsBanner>(true);
            rookCrane = GetComponentInChildren<RookCrane>(true);
            knightCrane = GetComponentInChildren<KnightCrane>(true);
            foreach (var l in ladders) l.ShookOff += LadderShookOff;
            foreach (var r in rooks) r.Struck += RookStruck;
            foreach (var b in banners) b.ThrewOff += BannerThrewOff;
            CourseHitSound.Heard += OnHeard;

            rolls = Array.ConvertAll(towers, t => Humming("RrTowerRoll", 4f, 36f, .4f, t.transform, new Vector3(0f, 1f, 0f)));
            slides = Array.ConvertAll(rooks, r => Humming("RrRookSlide", 3f, 26f, .12f, r.transform, new Vector3(0f, .4f, 0f)));
            rookWheel = Humming("RrTreadwheel", 3f, 20f, .4f, null, W(B.RookCraneX - 5f, B.W3 + 2f, B.Wall3Face(B.RookCraneX) + 6.5f));
            knightWheel = Humming("RrTreadwheel", 3f, 20f, .4f, null, W(B.KnightCraneX + 5f, B.W3 + 2f, B.Wall3Face(B.KnightCraneX) + 6.5f));
            gust = Humming("RrBannerGust", 4f, 32f, .5f, null, Cloth);
            tones = Array.ConvertAll(new[] { "RrYardTone", "RrWallWind", "RrHighWind" }, n => Humming(n, 1f, 500f, ToneFade, null, transform.position, true));
            ready = true;

            int own = 0;
            foreach (var pair in Sounds) if (Array.Exists(Takes(pair.Key), t => t.Path.StartsWith(Folder, StringComparison.Ordinal))) own++;
            Debug.Log($"[룩 성벽길 소리] 소리 {Sounds.Count}가지 가운데 제 파일 {own} · 빌린 소리 {Sounds.Count - own}");
        }

        void OnDestroy()
        {
            CourseHitSound.Heard -= OnHeard;
            if (ladders == null) return;
            foreach (var l in ladders) if (l != null) l.ShookOff -= LadderShookOff;
            foreach (var r in rooks) if (r != null) r.Struck -= RookStruck;
            foreach (var b in banners) if (b != null) b.ThrewOff -= BannerThrewOff;
        }

        AudioSource Source(string name, float near, float far)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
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

        // A loop heard `near` .. `far` metres, `off` from what it moves with (or there, in the world), faded over `fade` seconds; flat: a
        // room tone, the same everywhere. Null without a clip.
        Hum Humming(string name, float near, float far, float fade, Transform on, Vector3 off, bool flat = false)
        {
            var takes = Takes(name);
            if (takes.Length == 0) return null;
            var a = Source("RR sound: " + name, near, far);
            a.clip = takes[0].Clip;
            a.loop = true;
            a.time = Random.value * a.clip.length;   // two of a kind do not run in step
            if (flat) a.spatialBlend = 0f;
            a.transform.position = on != null ? on.position + off : off;
            return new Hum { Source = a, Full = takes[0].Volume, Fade = fade, On = on, Off = off };
        }

        // The boards' steps and landings, the climbs. Every PC marks its own copy.
        void MarkSurfaces()
        {
            int wood = 0, climbs = 0;
            var cloth = Takes("RrClimbCloth");
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                string n = c.name;
                bool tower = n.StartsWith("RR siege tower ", StringComparison.Ordinal);
                if (n == "RR trapdoor floor" || tower && (n.Contains(" floor ") || n.EndsWith(" bridge plank", StringComparison.Ordinal) || n.EndsWith(" roof", StringComparison.Ordinal)))
                {
                    if (c.GetComponent<WoodFloor>() == null) c.gameObject.AddComponent<WoodFloor>();
                    var s = Surface(c);
                    s.land = WoodLand;
                    s.landTakes = WoodLandTakes;
                    s.landGain = WoodLandGain;
                    wood++;
                }
                else if (n == "RR siege ladder face" || tower && n.Contains(" ladder ")) Climbed(c, LadderClimb, LadderClimbGain);
                else if (n == "RR knight mane") Climbed(c, BeamClimb, BeamClimbGain);
                else if (n.StartsWith("RR king's banner ", StringComparison.Ordinal) && cloth.Length > 0) Climbed(c, cloth[0].Path, cloth[0].Volume);
            }
            Debug.Log($"[룩 성벽길 소리] 나무 바닥 {wood} · 오르는 면 {climbs}");

            void Climbed(Collider c, string clip, float gain)
            {
                var s = Surface(c);
                s.climb = clip;
                s.climbGain = gain;
                climbs++;
            }
        }

        static CourseSurfaceSound Surface(Collider c)
        {
            var s = c.GetComponent<CourseSurfaceSound>();
            return s != null ? s : c.gameObject.AddComponent<CourseSurfaceSound>();
        }

        // ------------------------------------------------------------------ playing

        // A spot in the section's frame (the builder's coordinates), in the world; and the listener's in the section's.
        Vector3 W(float x, float y, float z) => transform.TransformPoint(new Vector3(x, y, z));
        Vector3 Ear => transform.InverseTransformPoint(SectionSoundGate.EarOr(transform.position));

        // The middle of the banner's two lengths.
        Vector3 Cloth => W(B.GateHX0 - 1f, B.LedgeY, (B.BannerZ0 + B.BannerZ1) * .5f);

        // Plays a sound if its moment came in this step: `mark` seconds into a cycle of `cycle` seconds that starts at clock time `start` (all
        // of it as the device's own times count it: online the clock is Unix seconds, and a cycle a hair off would drift by minutes). Takes
        // take turns, each starting as much before the moment as its blow comes into it.
        void Once(string name, double start, double cycle, double mark, Vector3 at, float near, float far, float gain = 1f, float pitch = 1f, Transform with = null)
        {
            var takes = Takes(name);
            for (int i = 0; i < takes.Length; i++)
            {
                double first = start + mark - takes[i].Lead, turn = Math.Floor((to - first) / cycle);
                if (first + turn * cycle > from && RookRampartTimes.Mod(turn, takes.Length) == i) Play(takes[i], at, near, far, gain, pitch, with);
            }
        }

        // A take at a world spot, heard `near` .. `far` metres, moving with `with`; out of the listener's earshot it takes no voice, and a new
        // sound takes a voice that has finished, else the one that finishes first (the clock tower's way).
        void Play(Take take, Vector3 at, float near, float far, float gain, float pitch, Transform with)
        {
            if ((SectionSoundGate.EarOr(at) - at).sqrMagnitude > far * far) return;
            float now = Time.time;
            int pick = nextVoice;
            for (int i = 0; i < Voices; i++)
            {
                int v = (nextVoice + i) % Voices;
                if (busyUntil[v] < busyUntil[pick]) pick = v;
                if (busyUntil[v] <= now) { pick = v; break; }
            }
            nextVoice = (pick + 1) % Voices;
            carried[pick] = with;
            apart[pick] = with != null ? at - with.position : Vector3.zero;
            var a = voices[pick];
            a.Stop();
            a.transform.position = at;
            a.minDistance = near;
            a.maxDistance = far;
            a.pitch = pitch * Random.Range(.97f, 1.03f);
            a.volume = 1f;
            a.PlayOneShot(take.Clip, take.Volume * gain);
            SoundTap.Say(take.Clip, at, take.Volume * gain);
            Played?.Invoke(take.Path);
            busyUntil[pick] = now + take.Clip.length / a.pitch;
        }

        // In Update, so that the gate (its LateUpdate) has each voice's new spot the same frame.
        void Update()
        {
            if (!ready) return;
            for (int i = 0; i < Voices; i++) if (carried[i] != null && busyUntil[i] > Time.time) voices[i].transform.position = carried[i].position + apart[i];
            double now = ObstacleClock.Now, step = now - before;
            if (step > 0 && step < LongestStep)
            {
                from = before;
                to = now;
                Ladders();
                Trapdoors();
                Towers();
                Rooks();
                Cranes();
                Banner();
            }
            Hums(now);
            Air();
            // A clock that stands still keeps its last time; one set back (the prefab tests' online clock turned off again, a film's next
            // scene) goes on from there, or nothing would sound until it has caught up.
            if (double.IsNaN(before) || step > 0 || step < -LongestStep) before = now;
        }

        // ------------------------------------------------------------------ the devices

        void Ladders()
        {
            const float lands = T.Wind + T.Tip, leans = lands + T.Lie + T.Raise;
            for (int i = 0; i < T.Ladders.Length; i++)
            {
                float x = T.Ladders[i], start = T.PushAt[i];
                Vector3 top = W(x, B.W1 + B.SillH + .5f, B.Face1);
                Once("RrPole", start, T.PushCycle, 0f, W(x, B.W1 + 2f, B.DefenderZ), 2f, 18f);
                Once("RrPoleCatch", start, T.PushCycle, T.Wind, top, 2f, 22f);
                Once("RrLadderFall", start, T.PushCycle, T.Wind, W(x, B.W1 - 1f, B.LadderFootZ), 3f, 28f);
                Once("RrLadderLand", start, T.PushCycle, lands, W(x, B.Mound + .3f, B.LadderFootZ - B.LadderL * .6f), 4f, 40f);
                Once("RrLadderLean", start, T.PushCycle, leans, top, 2f, 20f);
            }
        }

        // The lids of a colour move at once: the one nearest the listener is heard for them all.
        void Trapdoors()
        {
            Vector3 ear = Ear;
            for (int dark = 0; dark < 2; dark++)
            {
                Vector3 lid = Vector3.zero;
                float best = float.MaxValue;
                for (int i = 0; i < B.HolesX; i++)
                    for (int j = (i + dark) % 2; j < B.HolesZ; j += 2)
                    {
                        var at = new Vector3(B.GateX0 + (i + .5f) * B.Hole, B.W1, B.HolesZ0 + (j + .5f) * B.Hole);
                        float d = (at - ear).sqrMagnitude;
                        if (d < best) { best = d; lid = at; }
                    }
                lid = transform.TransformPoint(lid);
                float start = dark * T.HoleCycle * .5f;
                Once("RrLidRattle", start, T.HoleCycle, 0f, lid, 2f, 18f);
                Once("RrLidOpen", start, T.HoleCycle, T.HoleRattle, lid, 3f, 26f);
                Once("RrLidShut", start, T.HoleCycle, T.HoleRattle + T.HoleOpen, lid, 3f, 28f);
            }
        }

        void Towers()
        {
            const float docked = T.Boarding + T.Roll, down = docked + T.BridgeMove, lifts = down + T.BridgeOpen;
            for (int k = 0; k < towers.Length; k++)
            {
                float x = B.SiegeX[k], start = B.SiegeDelay[k];
                Vector3 hinge = W(x, B.Floors[3], B.SiegeZ1(k) + B.SiegeW * .5f), sill = W(x, B.W2 + B.SillH, B.Wall2Face(x) + .5f);
                Once("RrTowerHorn", start, T.SiegeCycle, T.Boarding - 1f, towers[k].transform.position + Vector3.up * B.Floors[3], 6f, 60f);
                Once("RrBridgeChain", start, T.SiegeCycle, docked, hinge, 3f, 28f);
                Once("RrBridgeSlam", start, T.SiegeCycle, down, sill, 5f, 45f);
                Once("RrBridgeRatchet", start, T.SiegeCycle, lifts - 1f, hinge, 3f, 26f);
                Once("RrBridgeChain", start, T.SiegeCycle, lifts, hinge, 3f, 28f, 1f, 1.12f);
            }
        }

        // Each rook slides twice in its cycle, there and back.
        void Rooks()
        {
            Vector3 ear = Ear;
            float half = B.RookCycle * .5f, end = B.BoardN * B.Square;
            for (int n = 0; n < rooks.Length; n++)
            {
                // the spot of its line nearest the listener
                Vector2 lane = B.SquareMid(B.DrillIndex[n], B.DrillIndex[n]);
                Vector3 line = B.DrillFile[n] ? W(lane.x, B.BoardY + .3f, Mathf.Clamp(ear.z, B.BoardZ0, B.BoardZ0 + end))
                                              : W(Mathf.Clamp(ear.x, B.BoardX0, B.BoardX0 + end), B.BoardY + .3f, lane.y);
                Once("RrLineBell", B.DrillDelay[n], half, T.RookRest, line, 3f, 24f);
                Once("RrRookStop", B.DrillDelay[n], half, 0f, rooks[n].transform.position, 3f, 28f);
            }
        }

        void Cranes()
        {
            if (rookCrane != null)
            {
                const float up = T.RcBoard, over = up + T.RcUp, there = over + T.RcAcross, back = there + T.RcOff, down = back + T.RcAcross;
                Transform rook = rookCrane.transform;
                Vector3 at = rook.position + Vector3.up * 2.5f;
                Once("RrCraneGrip", T.RcDelay, T.RcCycle, up - 1f, at, 3f, 24f, 1f, 1f, rook);
                Once("RrCraneUp", T.RcDelay, T.RcCycle, up, at, 4f, 32f, 1f, 1f, rook);
                Once("RrCraneTurn", T.RcDelay, T.RcCycle, over, at, 4f, 28f, 1f, 1f, rook);
                Once("RrCraneStop", T.RcDelay, T.RcCycle, there, at, 3f, 26f, 1f, 1f, rook);
                Once("RrCraneGrip", T.RcDelay, T.RcCycle, back - 1f, at, 3f, 24f, 1f, 1f, rook);
                Once("RrCraneTurn", T.RcDelay, T.RcCycle, back, at, 4f, 28f, 1f, .96f, rook);
                Once("RrCraneDown", T.RcDelay, T.RcCycle, down, at, 4f, 32f, 1f, 1f, rook);
                Once("RrCraneStop", T.RcDelay, T.RcCycle, 0f, at, 3f, 26f, 1f, 1f, rook);
            }
            if (knightCrane != null)
            {
                const float half = T.KnightCycle * .5f;
                Transform knight = knightCrane.transform;
                Vector3 at = knight.position + Vector3.up * 3f;
                Once("RrKnightTurn", T.KnightDelay, half, 0f, at, 3f, 24f, 1f, 1f, knight);
                Once("RrKnightLeap", T.KnightDelay, half, T.KnightTurn, at, 4f, 36f, 1f, 1f, knight);
                Once("RrKnightLand", T.KnightDelay, T.KnightCycle, half, W(B.KnightCraneX, B.W3, B.KnHighZ), 4f, 40f);   // at its low end nothing is under it
            }
        }

        void Banner()
        {
            const float back = T.GustWarn + T.GustOut + T.GustHold + T.GustBack;
            Once("RrBannerWarn", 0f, T.GustCycle, 0f, Cloth, 4f, 36f);
            Once("RrBannerSnap", 0f, T.GustCycle, T.GustWarn + T.GustOut * .5f, Cloth, 5f, 42f);
            Once("RrBannerFall", 0f, T.GustCycle, back, Cloth, 4f, 30f);
        }

        // The loops, by how fast their device goes now.
        void Hums(double now)
        {
            for (int k = 0; k < towers.Length; k++)
            {
                float speed = Mathf.Abs(towers[k].Z(now + .05) - towers[k].Z(now - .05)) / .1f;
                rolls[k]?.Go(Mathf.Clamp01(speed / 1.5f), Mathf.Lerp(.8f, 1.08f, speed / 3f));
            }
            for (int n = 0; n < rooks.Length; n++) slides[n]?.Go(rooks[n].State(now) == 2 ? 1f : 0f);
            if (rookCrane != null)
            {
                rookCrane.Crown(now - .05, out float y0, out float z0);
                rookCrane.Crown(now + .05, out float y1, out float z1);
                Turning(rookWheel, (Mathf.Abs(y1 - y0) + Mathf.Abs(z1 - z0)) / .1f);
            }
            if (knightCrane != null)
            {
                knightCrane.Pose(now - .05, out _, out float z0, out _);
                knightCrane.Pose(now + .05, out _, out float z1, out _);
                Turning(knightWheel, Mathf.Abs(z1 - z0) / .1f);
            }
            gust?.Go(T.BannerAngle(now) / T.Billow);

            void Turning(Hum wheel, float speed) => wheel?.Go(Mathf.Clamp01(speed / 2f), Mathf.Lerp(.85f, 1.1f, speed / 7f));
        }

        // ------------------------------------------------------------------ the air

        // The room tone of where the listener is, by its height: the yard below the walls, the wind over them, the stronger wind on the
        // gatehouse's roof and the keep bridge. They stay at the spot of the section's beats nearest the listener: SectionSoundGate counts a
        // source there as the rampart's and fades it out past it (one outside every beat would be heard in the next section too).
        const float OverTheYard = 6.5f, OverTheWalls = 30.5f, ToneFade = 1.5f;
        static readonly SectionBeat[] Beats = B.Beats();

        void Air()
        {
            Vector3 ear = Ear, at = ear;
            float best = float.MaxValue;
            foreach (var beat in Beats)
            {
                Vector3 p = Vector3.Max(beat.min, Vector3.Min(beat.max, ear));
                float d = (p - ear).sqrMagnitude;
                if (d < best) { best = d; at = p; }
            }
            at = transform.TransformPoint(at);
            int zone = ear.y < OverTheYard ? 0 : ear.y < OverTheWalls ? 1 : 2;
            for (int i = 0; i < tones.Length; i++)
            {
                if (tones[i] == null) continue;
                tones[i].Source.transform.position = at;
                tones[i].Go(i == zone ? 1f : 0f);
            }
        }

        // ------------------------------------------------------------------ the hits

        void LadderShookOff(ICharacterDriver who) => Sent(who, HitLadder);
        void BannerThrewOff(ICharacterDriver who) => Sent(who, HitBanner);

        static void Sent(ICharacterDriver who, int kind)
        {
            if (who is Component c && c != null) CourseHitSound.Hit(c, kind, who.FollowTarget != null ? who.FollowTarget.position : c.transform.position, 1f);
        }

        static void RookStruck(ImportedObstacleActor actor)
        {
            if (actor != null && actor.gameObject != null) CourseHitSound.Hit(actor.gameObject.transform, HitRook, actor.Position, 1f);
        }

        // At once on the PC that gave it, on every other as it draws it.
        void OnHeard(int kind, Vector3 at, float strength)
        {
            string name = kind == HitLadder ? "RrShakenOff" : kind == HitRook ? "RrRookHit" : kind == HitBanner ? "RrThrown" : null;
            if (!ready || name == null) return;
            var takes = Takes(name);
            if (takes.Length > 0) Play(takes[Random.Range(0, takes.Length)], at, 3f, 28f, Mathf.Lerp(.7f, 1f, strength), 1f, null);
        }
    }
}
