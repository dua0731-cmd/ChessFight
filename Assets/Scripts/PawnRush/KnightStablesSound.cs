using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // R1072 (user 12-19: "겹치는 테이크는 맵끼리 하나를 같이 써 맞는 소리는 모든 pc 에 내고 나이트 마구간 1~6번 까지 있는데 1번 부터
    // 일레븐랩스에 연결해서 소리 넣어줘"; the list: Docs/PawnRush/PAWN_RUSH_KNIGHT_STABLES_SFX.md): the knight stables' sounds,
    // beat by beat. Every device but the training and bucking knights is a pure function of the shared obstacle clock
    // (KnightStablesTimes), so each sound is played on every PC at the same moment by reading that clock here - nothing
    // is sent for them. A pawn knocked down is given on one PC only (offline, or a match's host): that sound goes out
    // as a course hit (Gameplay.CourseHitSound, the pawn's timed effect) so every PC hears it - the protocol is as it was.
    // As the banquet hall's GrandBanquetHallSound (R844):
    //   ① lunging knights (6)  a snort as each winds up (the warning, design A1; one of three by its temper), its half-door
    //                          banged open and its two bounding strides as it bolts, a blown-out breath as it stands in
    //                          the aisle, its hooves backing in on the straw; a pawn it knocks down: a thump (every PC)
    //   ①→② hay bale stair    each bale taken off its pile, heaved up and held over its spot (the warning, A2), tossed,
    //                          landing; a pawn it knocks down: a muffled thump (every PC)
    //   ② loft hatches (4)    the lid knocking on its latch (the warning, A3), dropping open, the broom drawn back (A4)
    //                          and its stroke, the swept hay falling through, the lid shutting; a pawn the broom pushes:
    //                          a bristle swat (every PC); a piece falling into a stall's hay heap: a whump (each PC as it
    //                          sees it, as its straw burst)
    //   the water down the loft ramp (KnightStablesFlume, a picture each PC solves for itself; 12-19, the user: "물 사운드
    //                          넣어줘 ... 어떤 시스템인지 정확히 알고 그 사운드가 자연스럽게 나게"): it runs all the time, so four
    //                          loops - welling out of the slot at the top, the thin sheet racing down (heard from the point
    //                          of the chute nearest the listener: a line of water, not a spot), falling through the grate
    //                          at the foot, and churning round the feet standing in it (up as they step in, down as they
    //                          leave; the same feet the water parts round). The deck is a WetFloor, so steps on it splash.
    //                          A pawn that dives (or is knocked) flat into it: a wet slap where its hips come down, then
    //                          the swish of its belly sliding down through the water while it slides (12-19, the user:
    //                          "이거 다이빙 할 때도 사운드 나게 해"). Read from the bodies themselves, as each PC sees them
    //                          (the garden pool's way, GardenSplashPool): nothing sent.
    //   ③ training knights (3) not on the shared clock - each leaves when someone stands on it, its ride's start sent
    //                          for the pictures (TrainingKnight.RideAt): so timed from that start on each PC. Stamping
    //                          as it is mounted and its flag run up and cracking open (the warning, A5), the push off,
    //                          the wind of the leap (following it), the flag lowered, the rush of its fall (A6, the
    //                          last 0.8 s), the landing; on a stray spot it rocks and bucks three times; a pawn stomped
    //                          as it lands: a thump (every PC)
    //   ⑥ bucking knights     the saddle's creak as anyone comes onto either knight's back (sent from the host: the same
    //                          for both, nothing gives the answer away), the furious buck - its whinny trailing off into
    //                          its breaths - and the pawn flung off, once a throw; a crossed calm knight's soft nicker; idle
    //                          sounds on every knight, one set for all ten (12-19, the user: "확인 6번 사운드"; then "말은
    //                          플레이어가 올라가면 1번만 차면 돼 ... 말 소리가 자연스럽지 않아 기존 말 소리에서 자연스럽게 끝에
    //                          이어지게 해": no more a kick and a fret every 3 s; the buck ends in the horse's own breathing
    //                          and then the idle sounds take on, as from any other knight)
    // Clips: Resources/KnightStablesSfx (ArtSource/PawnRush/KnightStables/Sound: ElevenLabs takes, bake.py). Every
    // source goes through SectionSoundGate (heard only in the stables, times the effects volume). Added by
    // KnightStablesBuilder in play; works on the grey box and on the dressed stables alike.
    public sealed class KnightStablesSound : MonoBehaviour
    {
        const string Folder = "KnightStablesSfx/";
        public static bool Enabled = true;

        // AudioSource volumes from bake.py (`vol`: heard close at the default effects volume as PAWN_RUSH_AUDIO.md
        // section 0 asks; 1 where the take is quieter). The takes were picked by the numbers - the user picks by ear.
        static readonly Dictionary<string, float> Volume = new Dictionary<string, float>
        {
            { "KsSnort", .282f }, { "KsSnortBig", .263f }, { "KsSnortAngry", .592f }, { "KsHalfDoorBang", 1f }, { "KsLungeHooves", 1f }, { "KsHorseBump", 1f },
            { "KsHorseHold", .326f }, { "KsBackSteps", 1f },
            // ② (12-19)
            { "KsBaleTake", .757f }, { "KsBaleRaise", .607f }, { "KsBaleFall", .947f }, { "KsBaleLand", 1f }, { "KsBaleHit", .962f },
            { "KsLidRattle", 1f }, { "KsLidOpen", .896f }, { "KsBroomWindup", .361f }, { "KsBroomSweep", .679f }, { "KsHayDrop", .578f },
            { "KsLidShut", .69f }, { "KsBroomPush", 1f }, { "KsHayHeapFall", 1f },
            // ③ (12-19; the leap and the landing: the user's picks of the dust drafts, "도약 A, 착지 A"). Then "L자로 뛰는
            // 나이트 광장 구간은 말 소리 빼": the training knights are wooden chess pieces - the ready, the falling warning, the
            // stray's buck and rocking were taken again with no horse in them (wooden knocks, a rushing fall), and the yard's
            // room tone with no whinny; no stall horse's idle there (StallHorses).
            { "KsKnightReady", .966f }, { "KsFlagSnap", .89f }, { "KsLeapPush", 1f }, { "KsLeapAir", .762f }, { "KsFlagLower", 1f },
            // the loft ramp's water (12-19, loops)
            { "KsFlumeDive", 1f }, { "KsFlumeSlide", .626f },
            // ④
            { "KsBellowsWheeze", .844f }, { "KsSparkGust", .657f }, { "KsChimneyPuff", .279f }, { "KsSparkHit", .85f }, { "KsEmberSizzle", 1f },
            { "KsRoofSlide", .789f }, { "KsGutterThud", 1f },
            // ⑤
            // ⑥
            { "KsSaddleStep", 1f }, { "KsBuck", .825f }, { "KsThrown", .78f }, { "KsCalmBow", .233f },
            { "KsBuckIdleBlow", .213f }, { "KsBuckIdleShuffle", .601f }, { "KsBuckIdleShake", .487f },
            { "KsTackJingle", 1f }, { "KsTackLift", .472f }, { "KsTackLetGo", 1f }, { "KsTackHeap", .492f }, { "KsTackHang", .774f }, { "KsPoleSwing", .202f },
            { "KsFlumeWell", .59f }, { "KsFlumeRush", .629f }, { "KsFlumeGrate", .46f }, { "KsFlumeWade", .558f },
            // the rest (12-19, the user: "남은 사운드"): the tack wall's climbing loop, the places' room tones and loops
            { "KsClimbTack", 1f }, { "KsAisleTone", .418f }, { "KsLoftTone", .249f }, { "KsYardTone", .68f }, { "KsRoofWind", .314f },
            { "KsHighWind", .488f }, { "KsDitchWater", .529f }, { "KsTrough", .924f }, { "KsForgeLoop", .927f }, { "KsBannerFlap", .584f },
            { "KsLantern", .833f }, { "KsClimbHay", .895f }, { "KsHornDistant", .116f },
            { "KsStompIncoming", .688f }, { "KsStomp", .547f }, { "KsStomped", 1f }, { "KsStrayBuck", 1f }, { "KsStrayRock", .518f },
        };

        // The stables' kinds of course hit (CourseHitSound's `kind`, sent as a byte; the yard uses 0 - 2, the vault 40 - 47).
        public const int HitHorse = 60, HitBale = 61, HitBroom = 62, HitStomp = 63, HitTack = 64, HitSaddle = 65;

        // A clock step longer than this (the first frame, a hitch, joining late) plays nothing.
        const float LongestStep = .5f;
        const int Voices = 20;
        // ① Seconds into a stall's cycle: the snort's take begins (its first breath where the picture's is, .18 s), the
        //    bolt (the door and the strides), standing out, backing in.
        const float SnortAt = .12f, BoltAt = T.Snort, HoldAt = T.Snort + T.NeckOut, BackAt = HoldAt + T.NeckHold;
        // 12-19 (the user: "콧김은 지금 A B 3개가 다 들어가게 말의 성격마다 다르게 해 그리고 콧김 소리는 좀 작게 해줘"): each stall
        // horse its own temper, by its stall (T.NeckX order, west of the door outwards) - the impatient one that paws as
        // it snorts, the big deep one, the angry stallion - and every snort 5 dB under the design's -21 (-26: bake.py).
        static readonly string[] Snorts = { "KsSnort", "KsSnortBig", "KsSnortAngry" };
        // ② Seconds into a hatch's cycle (KnightStablesTimes.Hatch): the lid's knocking (0 - Creak), open, each stroke's
        //    wind-up just before it (the take 0.3 s), the stroke, the swept hay falling through near its end, shut.
        const float LidOpenAt = T.Creak, LidShutAt = T.Creak + T.LidOpen, WindupLead = .3f, HayDropLag = .2f;
        // ③ Seconds into a ride (KnightStablesTimes.Ride): set off (the flag up north), leap south, its fall's last 0.8 s,
        //    landed (and on a stray spot its stand), the flag up south, leap north, its fall, home.
        const float RideOff = 0f, LeapS = T.KnFlag, FallS = LeapS + T.KnLeap - T.StompShadow, LandS = LeapS + T.KnLeap,
            FlagS = LandS + T.KnStandS, LeapN = FlagS + T.KnFlag, FallN = LeapN + T.KnLeap - T.StompShadow, LandN = T.KnRide;

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> missing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            clips.Clear();
            missing.Clear();
            Enabled = true;
        }

        readonly List<StallNeck> necks = new List<StallNeck>();
        readonly List<HayPiles> piles = new List<HayPiles>();
        readonly List<HayHatches> hatches = new List<HayHatches>();
        readonly List<TrainingKnight> knights = new List<TrainingKnight>();
        double[] heardU = new double[0];   // [knight]: how far into its ride its sounds have been played
        // Voices following a moving thing (the leap's wind, a stray's rocking) until a time.
        readonly List<(AudioSource voice, Transform with, float until)> following = new List<(AudioSource, Transform, float)>();
        double lastTime = double.NaN;
        KnightStablesFlume flume;
        float flumeLookAt, wadeGain;
        AudioSource well, rush, grate, wade;
        // the pawns on the deck, by their hips (ICharacterDriver.FollowTarget) in the chute's frame
        sealed class Diver
        {
            public Transform hips;
            public Vector3 last;
            public float vy, fall, speed, tall = .9f, splashedAt = -9f, seenAt;
            public bool lying;
        }
        readonly Dictionary<ICharacterDriver, Diver> divers = new Dictionary<ICharacterDriver, Diver>();
        readonly Dictionary<Collider, ICharacterDriver> driverOf = new Dictionary<Collider, ICharacterDriver>();
        readonly List<ICharacterDriver> diversGone = new List<ICharacterDriver>();
        readonly List<Diver> sliders = new List<Diver>();
        readonly Collider[] deckHits = new Collider[64];
        const int Slides = 3;
        readonly AudioSource[] slides = new AudioSource[Slides];
        readonly float[] slideGain = new float[Slides];
        // Lying: the hips under half their standing height (and under LieY); a dive comes down at least DiveFall m/s.
        const float LieY = .5f, StandY = .6f, DiveFall = 1f, SlideFrom = .8f, SlideFull = 4f, DiversNear = 45f;
        // ④ the forge chimneys (KnightStablesTimes.Chimney, the shared clock): the bellows wheeze as the vent starts to glow
        //    (the warning), the gust of sparks out of the vent and a puff of smoke out of the top 0.6 s on. A body the gust
        //    strikes (KnightStablesFx.Scorched, on every PC) sizzles, its scorched part smoulders on; swept down the 60° west
        //    roof it scrapes the tiles (KsRoofSlide, two loops for the nearest), and the gutter at its foot takes it with a
        //    thud - both read from the bodies on this PC, as the water chute's divers.
        sealed class Roofer { public Transform hips; public Vector3 last; public float speed, thudAt = -9f, seenAt; public bool inGutter; }
        ForgeChimneys chimneys;
        readonly Dictionary<ICharacterDriver, Roofer> roofers = new Dictionary<ICharacterDriver, Roofer>();
        readonly List<ICharacterDriver> roofersGone = new List<ICharacterDriver>();
        readonly List<Roofer> roofSliders = new List<Roofer>();
        const int RoofSlides = 2;
        readonly AudioSource[] roofSlides = new AudioSource[RoofSlides];
        readonly float[] roofSlideGain = new float[RoofSlides];
        const float RoofSlideFrom = 1f, RoofSlideFull = 6f, GutterThudFrom = 1.5f, RoofNear = 50f;
        // ⑤ the tack wall (KnightStablesTimes.Tack, the shared clock; the groom's pole as KnightStablesTackGroom draws it):
        //    each harness in its turn - the pole's hook shakes its bells and buckles (the warning, 0.7 s), it comes off its
        //    wall hook, the pole swings away with it, it lands on the heap on the groom's table; 4 s after the lift it is
        //    hung again. Whoever held it and is let go (TackWall.LetGo, on the PC that judges) is sent on: every PC hears it.
        TackWall tack;
        // ⑥ the bucking knights (BuckingKnights; design B36 - B41, D11): posed on each PC's own game time from the host's
        //    rows (who threw when, which calm one was crossed) - so read from them here, as the pictures are. Nothing tells
        //    the calm knight of a row from the bucking one until it bucks: the saddle's creak (sent from the host: kind 65)
        //    and the idle sounds are the same for both.
        BuckingKnights bucking;
        double[] heardThrew;
        float[] idleAt;      // [knight]: its own breathing after a buck lasts till then
        long[] idleBeat;     // [knight]: the last beat it was heard or passed over at
        bool[] heardProven;
        static readonly string[] Idles = { "KsBuckIdleBlow", "KsBuckIdleShuffle", "KsBuckIdleShake" };
        const float IdleNear = 22f, IdleMin = 4f, IdleMax = 10f, IdleAfterBuck = 4f;
        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly float[] busyUntil = new float[Voices];   // when each voice's last sound ends (game time)
        int nextVoice;
        double before = double.NaN;
        bool ready;

        void Start()
        {
            MarkSand();
            MarkStraw();
            MarkSurfaces();
            if (!Enabled) return;
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Stables sound " + (i + 1));
                go.transform.SetParent(transform, false);
                voices[i] = Source(go, 3f, 30f);
                voices[i].volume = 1f;
            }
            GetComponentsInChildren(true, necks);
            foreach (var n in necks) n.Struck += HorseStruck;
            GetComponentsInChildren(true, piles);
            foreach (var p in piles) p.Struck += BaleStruck;
            GetComponentsInChildren(true, hatches);
            foreach (var h in hatches) h.Pushed += BroomPushed;
            KnightStablesHayHeap.Fell += HeapFell;
            GetComponentsInChildren(true, knights);
            foreach (var k in knights) k.Stomped += KnightStomped;
            heardU = new double[knights.Count];
            for (int i = 0; i < heardU.Length; i++) heardU[i] = double.PositiveInfinity;
            CourseHitSound.Heard += OnHeard;
            chimneys = GetComponentInChildren<ForgeChimneys>(true);
            KnightStablesFx.Scorched += OnScorched;
            tack = GetComponentInChildren<TackWall>(true);
            if (tack != null) tack.LetGo += TackLetGo;
            bucking = GetComponentInChildren<BuckingKnights>(true);
            if (bucking != null) bucking.Mounted += Mounted;
            Places();
            ready = true;
            Debug.Log($"[나이트 마구간 소리] 목 빼는 나이트 {necks.Count} · 건초 더미 {piles.Count} · 다락 구멍 {hatches.Count} · 훈련 나이트 {knights.Count}");
        }

        // R1072 12-19 (the user, a picture of the training ring's sand: "광장 쪽 이 재질을 걸을 때 나는 사운드추가 해"): the
        // ring's sand (Z2_R14_ring_floor, a picture with no collider) lies over the yard's paved grounds, so those grounds are
        // sand only within the ring's circle - a pawn's steps there scuff in sand (PawnRushStepSfx), on the paving round it
        // they stay dry. The training knights' 5 m stone pads on the sand stay dry too (the user, a picture of one: "여기
        // 바닥에서는 원래 바닥 소리가 나야지"). Every PC marks its own copy; nothing is sent.
        void MarkSand()
        {
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c.name != "KS yard south" && c.name != "KS yard north") continue;
                var sand = c.GetComponent<SandFloor>();
                if (sand == null) sand = c.gameObject.AddComponent<SandFloor>();
                sand.circleFrame = c.transform.parent;
                sand.circleCentre = new Vector3(KnightStablesBuilder.RingX, 0f, KnightStablesBuilder.RingZ);
                sand.circleRadius = KnightStablesBuilder.RingR;
                var pads = new List<Vector2>(T.PadNorth);
                pads.AddRange(T.PadSouth);
                sand.holes = pads.ToArray();
                sand.holeSize = KnightStablesBuilder.Pad;
            }
        }

        // R1072 12-19 (the user: "건초 바닥 소리가 없어 내가 이런 디테일 한 부분들 찾아서 넣으라고 했잖아"): every straw and hay
        // floor of the stables steps and lands in straw (PawnRushStepSfx): the stall aisle's straw, the bucking stalls' deep
        // straw on the bridge (where the thrown land), the hay bale stair's bales and its landing; the stall hay heaps step in
        // straw too but keep their own whump for a fall (KnightStablesHayHeap). Every PC marks its own copy; nothing is sent.
        void MarkStraw()
        {
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                string n = c.name;
                bool heap = n.StartsWith("KS stall hay heap", StringComparison.Ordinal);
                if (!heap && n != "KS stall aisle floor" && n != "KS bucking stalls straw" && n != "KS hay landing"
                    && !n.StartsWith("KS hay pile ", StringComparison.Ordinal)) continue;
                var straw = c.GetComponent<StrawFloor>();
                if (straw == null) straw = c.gameObject.AddComponent<StrawFloor>();
                straw.landing = !heap;
                straw.hay = n != "KS stall aisle floor" && n != "KS bucking stalls straw";   // bales and heaps: packed hay
            }
        }

        void OnDestroy()
        {
            foreach (var n in necks) if (n != null) n.Struck -= HorseStruck;
            foreach (var p in piles) if (p != null) p.Struck -= BaleStruck;
            foreach (var h in hatches) if (h != null) h.Pushed -= BroomPushed;
            KnightStablesHayHeap.Fell -= HeapFell;
            foreach (var k in knights) if (k != null) k.Stomped -= KnightStomped;
            CourseHitSound.Heard -= OnHeard;
            KnightStablesFx.Scorched -= OnScorched;
            if (tack != null) tack.LetGo -= TackLetGo;
            if (bucking != null) bucking.Mounted -= Mounted;
        }

        static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(Folder + name);
            clips[name] = clip;
            if (clip == null && missing.Add(name)) Debug.LogWarning("[나이트 마구간 소리] 소리 파일이 없어 재생하지 않습니다: Resources/" + Folder + name);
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

        // A one-off at a world spot, heard `near` .. `far` metres.
        // R1072 12-19 (the user: "출정 나이트 사운드가 중간에 끝겨"): the voices were taken round in turn, and the stables play
        // several sounds a second wherever the listener is (the tack wall alone about three, from its 15 harnesses): a voice
        // came round again in 3 s or less and moved its sound to the new spot - a 2.3 s buck heard from the bridge went off
        // to the far side of the stables mid-whinny. Now a sound out of the listener's earshot (beyond `far`) takes no voice
        // at all, and a new sound takes a voice that has finished (else the one that finishes first).
        AudioSource Play(string name, Vector3 at, float near, float far, float gain = 1f, float pitch = 1f, bool always = false)
        {
            var clip = Clip(name);
            if (clip == null) return null;
            if (!always && (SectionSoundGate.EarOr(at) - at).sqrMagnitude > far * far) return null;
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
            a.pitch = pitch * UnityEngine.Random.Range(.97f, 1.03f);
            a.volume = 1f;
            a.PlayOneShot(clip, VolumeOf(name) * gain);
            SoundTap.Say(clip, at, VolumeOf(name) * gain);
            busyUntil[pick] = now + clip.length / Mathf.Max(.1f, a.pitch);
            // a voice taken for a new sound no longer follows what it followed
            for (int i = following.Count - 1; i >= 0; i--) if (following[i].voice == a) following.RemoveAt(i);
            return a;
        }

        // A one-off that moves with `with` for its length.
        void PlayWith(string name, Transform with, float near, float far)
        {
            if (with == null) return;
            var a = Play(name, with.position, near, far, 1f, 1f, true);   // it moves: it may come into earshot
            var clip = Clip(name);
            if (a != null && clip != null) following.Add((a, with, Time.time + clip.length));
        }

        // Whether `mark` (seconds into a cycle) was passed going from cycle time `from` to `to` (a wrap counts).
        static bool Crossed(float from, float to, float mark)
        {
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
                Necks(before, now);
                Bales(before, now);
                Hatches(before, now);
                Chimneys(before, now);
                Tack(before, now);
            }
            if (double.IsNaN(before) || step > 0) before = now;   // a clock that stands still keeps its last time
            Knights(Time.timeAsDouble);
            Bucking(Time.time);
            Flume();
            Roof();
            Rooms();
            StallHorses();
            if (!markedLate && Time.timeSinceLevelLoad > 0f && Time.time - startedAt > 1f)
            {
                markedLate = true;
                MarkSurfaces();   // the horses' backs, solid once their devices have them
            }
            for (int i = following.Count - 1; i >= 0; i--)
            {
                var f = following[i];
                if (f.voice == null || f.with == null || Time.time > f.until) { following.RemoveAt(i); continue; }
                f.voice.transform.position = f.with.position;
            }
        }

        // ③ Each training knight from its own ride's start (the game's time, as TrainingKnight judges it; on a client the
        //    course's clock, as it draws it). heardU keeps how far each ride has been played, so a start nudged by the network neither
        //    plays a moment twice nor, nudged back, skips one; a new ride (the time back near 0) starts it again. What a leap of
        //    that clock went over is not heard (after a pause its hooves, rock and snort came all in one frame).
        void Knights(double now)
        {
            double step = double.IsNaN(lastTime) ? 0.0 : now - lastTime;
            lastTime = now;
            for (int i = 0; i < knights.Count; i++)
            {
                var k = knights[i];
                if (k == null || !k.isActiveAndEnabled) continue;
                double u = now - k.RideAt;
                if (double.IsNaN(u) || double.IsInfinity(u) || u > T.KnRide + 2.0) { heardU[i] = double.PositiveInfinity; continue; }
                double from = heardU[i];
                if (u < from - 1.0) from = u < LongestStep ? -.001 : u;   // a new ride: from its start, or joined late
                heardU[i] = Math.Max(from, u);
                if (u <= from || step <= 0.0 || step > LongestStep || u - from > LongestStep) continue;
                bool stray = k.Spot >= 0;
                Transform horse = k.transform;
                if (Passed(from, u, RideOff))
                {
                    Play("KsKnightReady", horse.position + Vector3.up * .5f, 3f, 18f);
                    if (k.FlagPole(true) != null) Play("KsFlagSnap", k.FlagPole(true).position, 5f, 40f);
                }
                if (Passed(from, u, LeapS)) Leap(k, true);
                if (Passed(from, u, FallS)) Play("KsStompIncoming", k.PadWorld(false) + Vector3.up * 1.5f, 3f, 25f);
                if (Passed(from, u, LandS))
                {
                    Play("KsStomp", k.PadWorld(false), 4f, 35f);
                    if (stray) PlayWith("KsStrayRock", horse, 3f, 20f);
                }
                if (stray)
                    foreach (float kick in T.ShakeKicks)
                        if (Passed(from, u, LandS + kick)) Play("KsStrayBuck", horse.position + Vector3.up * 1f, 4f, 30f);
                if (!stray && Passed(from, u, FlagS) && k.FlagPole(false) != null) Play("KsFlagSnap", k.FlagPole(false).position, 5f, 40f);
                if (Passed(from, u, LeapN)) Leap(k, false);
                if (Passed(from, u, FallN)) Play("KsStompIncoming", k.PadWorld(true) + Vector3.up * 1.5f, 3f, 25f);
                if (Passed(from, u, LandN)) Play("KsStomp", k.PadWorld(true), 4f, 35f);
            }
        }

        // The loft ramp's water, made by KnightStablesDressing (none on a machine without compute shaders: then silent).
        void Flume()
        {
            if (flume == null)
            {
                if (Time.time < flumeLookAt) return;
                flumeLookAt = Time.time + 1f;
                flume = GetComponentInChildren<KnightStablesFlume>(true);
                if (flume == null || !flume.Ready) { flume = null; return; }
                float foot = flume.Length;
                well = LoopAt("KsFlumeWell", flume.OnDeck((KnightStablesFlume.SlotS0 + KnightStablesFlume.SlotS1) * .5f, KnightStablesFlume.Width * .5f), 2f, 22f, 0);
                grate = LoopAt("KsFlumeGrate", flume.OnDeck(foot - (KnightStablesFlume.GrateFromFoot0 + KnightStablesFlume.GrateFromFoot1) * .5f,
                    KnightStablesFlume.Width * .5f) + Vector3.down * .4f, 2f, 22f, 1);
                rush = LoopAt("KsFlumeRush", flume.OnDeck(foot * .5f, KnightStablesFlume.Width * .5f), 3f, 28f, 2);
                wade = LoopAt("KsFlumeWade", flume.OnDeck(foot * .5f, KnightStablesFlume.Width * .5f), 1.5f, 12f, 3);
                if (wade != null) wade.volume = 0f;
                for (int i = 0; i < Slides; i++)
                {
                    slides[i] = LoopAt("KsFlumeSlide", flume.OnDeck(foot * .5f, KnightStablesFlume.Width * .5f), 2f, 18f, 4 + i);
                    if (slides[i] != null) slides[i].volume = 0f;
                }
                Debug.Log("[나이트 마구간 소리] 내리막 물길: 솟는 물 · 흐르는 물 · 격자 · 발 둘레 물");
            }
            if (flume == null) return;
            var ear = flume.ToDeck(SectionSoundGate.EarOr(flume.OnDeck(flume.Length * .5f, 0f)));
            if (rush != null)
            {
                // the sheet runs from the slot to the grate: heard from its point nearest the listener
                float s = Mathf.Clamp(ear.x, KnightStablesFlume.SlotS1, flume.Length - KnightStablesFlume.GrateFromFoot1);
                rush.transform.position = flume.OnDeck(s, Mathf.Clamp(ear.z, .3f, KnightStablesFlume.Width - .3f));
            }
            Divers(ear);
            if (wade == null) return;
            int n = Time.time - flume.FeetFoundAt < .25f ? flume.FeetCount : 0;
            float target = 0f;
            if (n > 0)
            {
                int near = 0;
                for (int i = 1; i < n; i++)
                    if ((flume.ToDeck(flume.Foot(i)) - ear).sqrMagnitude < (flume.ToDeck(flume.Foot(near)) - ear).sqrMagnitude) near = i;
                wade.transform.position = flume.Foot(near);
                target = VolumeOf("KsFlumeWade") * Mathf.Min(1f, .55f + .15f * n);
            }
            wadeGain = Mathf.MoveTowards(wadeGain, target, Time.deltaTime * (target > wadeGain ? 3f : 1.2f));
            wade.volume = wadeGain;
        }

        // Pawns diving or knocked flat onto the deck: the slap as the hips come down fast, the swish while they slide.
        void Divers(Vector3 ear)
        {
            float dt = Time.deltaTime, now = Time.time, foot = flume.Length, w = KnightStablesFlume.Width;
            sliders.Clear();
            if (dt > 0f && (ear - new Vector3(foot * .5f, 0f, w * .5f)).magnitude < DiversNear + foot * .5f)
            {
                var t = flume.transform;
                int n = Physics.OverlapBoxNonAlloc(t.TransformPoint(new Vector3(foot * .5f, .9f, w * .5f)), new Vector3(foot * .5f, .9f, w * .5f + .1f),
                    deckHits, t.rotation, ~0, QueryTriggerInteraction.Ignore);
                if (driverOf.Count > 512) driverOf.Clear();
                for (int i = 0; i < n; i++)
                {
                    var c = deckHits[i];
                    if (c == null) continue;
                    if (!driverOf.TryGetValue(c, out var drv)) driverOf[c] = drv = c.GetComponentInParent<ICharacterDriver>();
                    if (drv == null) continue;
                    if (!divers.TryGetValue(drv, out var d))
                    {
                        var hips = drv.FollowTarget;
                        if (hips == null) continue;
                        divers[drv] = d = new Diver { hips = hips, last = flume.ToDeck(hips.position) };
                    }
                    d.seenAt = now;
                }
                foreach (var d in divers.Values)
                {
                    if (d.hips == null || d.seenAt != now) continue;
                    var p = flume.ToDeck(d.hips.position);
                    var v = (p - d.last) / dt;
                    d.last = p;
                    // a puppet's hips step with the network's snapshots: smoothed
                    d.vy = Mathf.Lerp(d.vy, v.y, 1f - Mathf.Exp(-dt * 20f));
                    d.speed = Mathf.Lerp(d.speed, new Vector2(v.x, v.z).magnitude, 1f - Mathf.Exp(-dt * 10f));
                    d.fall = Mathf.Min(d.vy, Mathf.MoveTowards(d.fall, 0f, dt * 6f));   // the fastest fall of the last moments
                    if (!d.lying) d.tall = Mathf.Clamp(Mathf.Max(p.y, d.tall - dt * .05f), .5f, 2.5f);
                    bool lying = d.lying ? p.y < Mathf.Min(StandY, d.tall * .6f) : p.y < Mathf.Min(LieY, d.tall * .5f);
                    if (lying && !d.lying && -d.fall >= DiveFall && now - d.splashedAt > .6f)
                    {
                        d.splashedAt = now;
                        Play("KsFlumeDive", flume.OnDeck(Mathf.Clamp(p.x, 0f, foot), Mathf.Clamp(p.z, 0f, w)), 2f, 20f,
                            Mathf.Lerp(.65f, 1f, Mathf.InverseLerp(DiveFall, 4f, -d.fall)));
                    }
                    d.lying = lying;
                    if (lying && d.speed > SlideFrom) sliders.Add(d);
                }
            }
            foreach (var kv in divers) if (kv.Value.hips == null || now - kv.Value.seenAt > 1f) diversGone.Add(kv.Key);
            foreach (var k in diversGone) divers.Remove(k);
            diversGone.Clear();
            // the nearest sliders to the listener get the slide voices
            sliders.Sort((a, b) => (a.last - ear).sqrMagnitude.CompareTo((b.last - ear).sqrMagnitude));
            for (int i = 0; i < Slides; i++)
            {
                var a = slides[i];
                if (a == null) continue;
                float target = 0f;
                if (i < sliders.Count)
                {
                    var d = sliders[i];
                    a.transform.position = flume.OnDeck(Mathf.Clamp(d.last.x, 0f, foot), Mathf.Clamp(d.last.z, 0f, w));
                    target = VolumeOf("KsFlumeSlide") * Mathf.InverseLerp(SlideFrom, SlideFull, d.speed);
                    a.pitch = Mathf.Lerp(.92f, 1.08f, Mathf.InverseLerp(SlideFrom, SlideFull, d.speed));
                }
                slideGain[i] = Mathf.MoveTowards(slideGain[i], target, dt * (target > slideGain[i] ? 4f : 1.5f));
                a.volume = slideGain[i];
            }
        }

        // ④ Each chimney on the shared clock: the bellows as its vent starts to glow, the sparks and the smoke 0.6 s on.
        void Chimneys(double from, double to)
        {
            if (chimneys == null || !chimneys.isActiveAndEnabled) return;
            var at = chimneys.transform;
            for (int i = 0; i < T.ChimneyZ.Length; i++)
            {
                float a = (float)T.Mod(from - T.ChimAt[i], T.ChimCycle[i]), b = (float)T.Mod(to - T.ChimAt[i], T.ChimCycle[i]);
                float z = T.ChimneyZ[i];
                Vector3 vent = at.TransformPoint(new Vector3(KnightStablesBuilder.ChimX - KnightStablesBuilder.ChimW * .5f - .08f, KnightStablesBuilder.RoofY + 1.7f, z));
                if (Crossed(a, b, 0f)) Play("KsBellowsWheeze", vent, 3f, 25f);
                if (Crossed(a, b, T.Glow))
                {
                    // the gust leaves the vent west over the 3 m of catwalk: heard from its middle
                    Play("KsSparkGust", vent + at.TransformDirection(Vector3.left) * 1.5f, 4f, 30f);
                    Play("KsChimneyPuff", at.TransformPoint(new Vector3(KnightStablesBuilder.ChimX, KnightStablesBuilder.ChimTop + .25f, z)), 4f, 30f);
                }
            }
        }

        // ⑤ The tack wall's harnesses, each from its own turn in the groom's order.
        void Tack(double from, double to)
        {
            if (tack == null || !tack.isActiveAndEnabled) return;
            var at = tack.transform;
            Vector3 up = at.up, outward = at.TransformDirection(Vector3.back);
            float heapAt = KnightStablesTackGroom.Hooked + KnightStablesTackGroom.Lift + KnightStablesTackGroom.Toss;
            for (int k = 0; k < tack.Count; k++)
            {
                double start = T.TackTurn(k / T.TackRows, k % T.TackRows) * T.TackStep;
                float a = (float)T.Mod(from - start, T.TackCycle), b = (float)T.Mod(to - start, T.TackCycle);
                Vector3 hook = tack.HookWorld(k), strap = hook - up * (KnightStablesBuilder.RowH * .5f);
                if (Crossed(a, b, 0f)) Play("KsTackJingle", strap, 2f, 16f);
                if (Crossed(a, b, T.TackHook)) Play("KsTackLift", strap, 2f, 16f);
                if (Crossed(a, b, T.TackHook + KnightStablesTackGroom.Lift))
                    Play("KsPoleSwing", hook + up * .45f + outward * .6f, 3f, 14f);
                if (KnightStablesTackGroom.Enabled && Crossed(a, b, heapAt))
                    Play("KsTackHeap", at.TransformPoint(new Vector3(KnightStablesTackGroom.BoardX + .55f, KnightStablesTackGroom.BoardY, KnightStablesTackGroom.BoardZ - .45f)), 3f, 18f);
                if (Crossed(a, b, T.TackHook + T.TackGone)) Play("KsTackHang", hook, 2f, 12f);
            }
        }

        // ⑤ Let go by the tack wall (on the PC that judges): sent on, so every PC hears the strap slip from the hands.
        void TackLetGo(GameObject who)
        {
            if (who == null) return;
            CourseHitSound.Hit(who.transform, HitTack, who.transform.position, 1f);
        }

        // ④ A gust struck this body (KnightStablesFx, every PC): the sizzle where it took it, then the part smoulders on.
        void OnScorched(GameObject who, Transform part)
        {
            if (!ready || part == null) return;
            Play("KsSparkHit", part.position, 3f, 22f);
            PlayWith("KsEmberSizzle", part, 2f, 10f);
        }

        // ④ The bodies on the west roof (the chimneys' frame): sliding down it scrapes, the gutter at its foot thuds.
        void Roof()
        {
            if (chimneys == null) return;
            var at = chimneys.transform;
            float dt = Time.deltaTime, now = Time.time;
            float x0 = KnightStablesBuilder.GutterX1, x1 = KnightStablesBuilder.CatX0, y0 = KnightStablesBuilder.EaveY, y1 = KnightStablesBuilder.RoofY;
            float z0 = KnightStablesBuilder.WingZ0, z1 = KnightStablesBuilder.WingZ1;
            if (roofSlides[0] == null)
            {
                Vector3 mid = at.TransformPoint(new Vector3((x0 + x1) * .5f, (y0 + y1) * .5f, (z0 + z1) * .5f));
                for (int i = 0; i < RoofSlides; i++)
                {
                    roofSlides[i] = LoopAt("KsRoofSlide", mid, 3f, 22f, 7 + i);
                    if (roofSlides[i] != null) roofSlides[i].volume = 0f;
                }
            }
            Vector3 ear = at.InverseTransformPoint(SectionSoundGate.EarOr(at.TransformPoint(new Vector3(x1, y1, (z0 + z1) * .5f))));
            roofSliders.Clear();
            bool near = ear.x > x0 - RoofNear && ear.x < x1 + RoofNear && ear.z > z0 - RoofNear && ear.z < z1 + RoofNear;
            if (dt > 0f && near)
            {
                // the slope and the gutter under it, from a little past the gutter's lip to the catwalk's edge
                Vector3 centre = new Vector3((x0 - .8f + x1) * .5f, (y0 - .5f + y1 + 1.5f) * .5f, (z0 + z1) * .5f);
                Vector3 half = new Vector3((x1 - x0 + .8f) * .5f, (y1 + 1.5f - y0 + .5f) * .5f, (z1 - z0) * .5f);
                int n = Physics.OverlapBoxNonAlloc(at.TransformPoint(centre), half, deckHits, at.rotation, ~0, QueryTriggerInteraction.Ignore);
                if (driverOf.Count > 512) driverOf.Clear();
                for (int i = 0; i < n; i++)
                {
                    var c = deckHits[i];
                    if (c == null) continue;
                    if (!driverOf.TryGetValue(c, out var drv)) driverOf[c] = drv = c.GetComponentInParent<ICharacterDriver>();
                    if (drv == null) continue;
                    if (!roofers.TryGetValue(drv, out var r))
                    {
                        var hips = drv.FollowTarget;
                        if (hips == null) continue;
                        roofers[drv] = r = new Roofer { hips = hips, last = at.InverseTransformPoint(hips.position) };
                    }
                    r.seenAt = now;
                }
                foreach (var r in roofers.Values)
                {
                    if (r.hips == null || r.seenAt != now) continue;
                    var p = at.InverseTransformPoint(r.hips.position);
                    // a puppet's hips step with the network's snapshots: smoothed
                    r.speed = Mathf.Lerp(r.speed, ((p - r.last) / dt).magnitude, 1f - Mathf.Exp(-dt * 10f));
                    r.last = p;
                    // nobody stands on a 60° roof: whoever is over it is going down it
                    if (p.x > x0 + .3f && p.x < x1 - .1f && r.speed > RoofSlideFrom) roofSliders.Add(r);
                    bool gutter = p.x <= x0 + .3f && p.y < y0 + 1.6f;
                    if (gutter && !r.inGutter && r.speed > GutterThudFrom && now - r.thudAt > .8f)
                    {
                        r.thudAt = now;
                        Play("KsGutterThud", r.hips.position, 3f, 20f, Mathf.Lerp(.6f, 1f, Mathf.InverseLerp(GutterThudFrom, 7f, r.speed)));
                    }
                    r.inGutter = gutter;
                }
            }
            foreach (var kv in roofers) if (kv.Value.hips == null || now - kv.Value.seenAt > 1f) roofersGone.Add(kv.Key);
            foreach (var k in roofersGone) roofers.Remove(k);
            roofersGone.Clear();
            roofSliders.Sort((a, b) => (a.last - ear).sqrMagnitude.CompareTo((b.last - ear).sqrMagnitude));
            for (int i = 0; i < RoofSlides; i++)
            {
                var a = roofSlides[i];
                if (a == null) continue;
                float target = 0f;
                if (i < roofSliders.Count)
                {
                    var r = roofSliders[i];
                    a.transform.position = r.hips.position;
                    float k = Mathf.InverseLerp(RoofSlideFrom, RoofSlideFull, r.speed);
                    target = VolumeOf("KsRoofSlide") * Mathf.Lerp(.4f, 1f, k);
                    a.pitch = Mathf.Lerp(.92f, 1.08f, k);
                }
                roofSlideGain[i] = Mathf.MoveTowards(roofSlideGain[i], target, dt * (target > roofSlideGain[i] ? 5f : 2f));
                a.volume = roofSlideGain[i];
            }
        }

        AudioSource LoopAt(string name, Vector3 at, float near, float far, int index)
        {
            var clip = Clip(name);
            if (clip == null) return null;
            var go = new GameObject("Sound: " + name);
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var a = Source(go, near, far);
            a.clip = clip;
            a.loop = true;
            a.volume = VolumeOf(name);
            a.time = clip.length * ((index * .37f) % 1f);   // never two loops in step
            a.Play();
            return a;
        }

        static bool Passed(double from, double to, float mark) => from < mark && mark <= to;

        // ------------------------------------------------------------------ the rest (12-19, the user: "남은 사운드")
        // The stables' sound list C (floors, landings, climbing) and D (the places' sounds), each PC on its own; nothing sent.
        const string GallerySfx = "PortraitGallerySfx/";   // one take for one thing: the gallery's wood knocks and ladder loop
        const float GalleryWoodLand = 1f, GalleryLadder = .892f;
        static readonly string[] WoodDecks =
        {
            "KS loft landing", "KS loft walkway", "KS loft walkway by a ladder hole", "KS loft passage to the hay door",
            "KS ridge catwalk", "KS training knight top",
        };
        bool markedLate;
        float startedAt;

        // C-1 to C-3: the loft's planks, the hatch lids, the ridge catwalk, the mounting blocks and the training knights' wooden
        // tops step in wood (WoodFloor) and land with a board's knock (the gallery's PgWoodLand); the horses' backs and the
        // bucking knights' saddles step on leather (SaddleFloor); the stall ladders and the sweeps' ladders climb with the
        // gallery's ladder loop, the tack wall's straps (and the unseen holds between them) with their own leather-and-buckle
        // loop (KsClimbTack). The training ring's sand landings are SandFloor's (MarkSand), the straw's StrawFloor's.
        void MarkSurfaces()
        {
            if (startedAt == 0f) startedAt = Time.time;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                string n = c.name;
                if (Array.IndexOf(WoodDecks, n) >= 0 || n.StartsWith("KS hatch lid floor", StringComparison.Ordinal)
                    || n.StartsWith("KS bucking knight mounting block", StringComparison.Ordinal))
                {
                    if (c.GetComponent<WoodFloor>() == null) c.gameObject.AddComponent<WoodFloor>();
                    var s = Surface(c);
                    s.land = GallerySfx + "PgWoodLand";
                    s.landTakes = 3;
                    s.landGain = GalleryWoodLand;
                }
                else if (n.StartsWith("KS stall ladder ", StringComparison.Ordinal) || n.StartsWith("KS sweep's ladder ", StringComparison.Ordinal))
                {
                    var s = Surface(c);
                    s.climb = GallerySfx + "PgClimbLadder";
                    s.climbGain = GalleryLadder;
                }
                else if (n == "KS hay landing" || (n.StartsWith("KS hay pile ", StringComparison.Ordinal) && n.Contains(" column ")))
                {
                    // 12-19 (the user: "남은 마구간 사운드 작업"): the bale stair's columns and the landing are climbed - in hay,
                    // not the stone wall's taps
                    var s = Surface(c);
                    s.climb = Folder + "KsClimbHay";
                    s.climbGain = VolumeOf("KsClimbHay");
                }
                else if (n.StartsWith("KS harness strap ", StringComparison.Ordinal) || n.StartsWith("KS harness gap hold", StringComparison.Ordinal))
                {
                    var s = Surface(c);
                    s.climb = Folder + "KsClimbTack";
                    s.climbGain = VolumeOf("KsClimbTack");
                }
                else if (n == "KS bucking knight body" || c.GetComponentInParent<KnightStablesHorse>() != null)
                {
                    if (c.GetComponent<SaddleFloor>() == null) c.gameObject.AddComponent<SaddleFloor>();
                }
            }
        }

        static CourseSurfaceSound Surface(Collider c)
        {
            var s = c.GetComponent<CourseSurfaceSound>();
            return s != null ? s : c.gameObject.AddComponent<CourseSurfaceSound>();
        }

        // D: a room tone for each part of the stables, flat and followed by the listener (crossing as it walks from one to the
        // next), and loops at their spots: the ditch's water, the troughs, the forge's door, the banners, the gate lanterns.
        AudioSource aisleTone, loftTone, yardTone, roofWind, highWind;

        void Places()
        {
            int i = 20;
            aisleTone = Tone("KsAisleTone", i++);
            loftTone = Tone("KsLoftTone", i++);
            yardTone = Tone("KsYardTone", i++);
            roofWind = Tone("KsRoofWind", i++);
            highWind = Tone("KsHighWind", i++);
            float ditchZ = (KnightStablesBuilder.DitchZ0 + KnightStablesBuilder.DitchZ1) * .5f;
            foreach (float x in new[] { -20f, 0f, 20f })
                LoopAt("KsDitchWater", transform.TransformPoint(new Vector3(x, KnightStablesBuilder.DitchWaterY + .2f, ditchZ)), 3f, 15f, i++);
            LoopAt("KsTrough", transform.TransformPoint(new Vector3(-9f, .9f, 1f)), 2f, 8f, i++);
            LoopAt("KsTrough", transform.TransformPoint(new Vector3(-24f, .9f, 30f)), 2f, 8f, i++);
            LoopAt("KsForgeLoop", transform.TransformPoint(KnightStablesLighting.HearthDoor + Vector3.up), 4f, 30f, i++);
            // the stall aisle's two banners (KnightStablesCloth) and the gatehouse's (Z3_B20_banner_*), the gate's lanterns
            float aisleZ = (KnightStablesBuilder.AisleZ0 + KnightStablesBuilder.AisleZ1) * .5f;
            LoopAt("KsBannerFlap", transform.TransformPoint(new Vector3(KnightStablesBuilder.AisleEndX, 4.4f, aisleZ)), 2f, 10f, i++);
            LoopAt("KsBannerFlap", transform.TransformPoint(new Vector3(KnightStablesBuilder.BarX0 + KnightStablesBuilder.Wall, 4.4f, aisleZ)), 2f, 10f, i++);
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                bool banner = t.name.StartsWith("Z3_B20_banner", StringComparison.Ordinal), lamp = t.name.StartsWith("Z3_A10_wall_lantern", StringComparison.Ordinal);
                if ((!banner && !lamp) || !t.name.EndsWith("(model)", StringComparison.Ordinal)) continue;
                var rs = t.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                var box = rs[0].bounds;
                foreach (var r in rs) box.Encapsulate(r.bounds);
                if (banner) LoopAt("KsBannerFlap", box.center, 2f, 10f, i++);
                else LoopAt("KsLantern", box.center, 1f, 6f, i++);
            }
            stallHorses.Clear();
            GetComponentsInChildren(true, stallHorses);
            stallBeat = new long[stallHorses.Count];
            for (int k = 0; k < stallBeat.Length; k++) stallBeat[k] = long.MinValue;
        }

        AudioSource Tone(string name, int index)
        {
            var a = LoopAt(name, transform.position, 1f, 2f, index);
            if (a == null) return null;
            a.spatialBlend = 0f;
            a.volume = 0f;
            return a;
        }

        // Each room tone by how far the listener is inside its part of the stables (the section frame; Fade metres to come
        // in): the stall aisle (①), the west wing's bale stair and loft (②), the yard with the forecourt (③; less under a
        // roof), the east wing's roof (④), up on the tower, the bridge and the gatehouse (⑤ ⑥). The tones ride at the
        // listener, so the section gate keeps them to the stables.
        const float ToneFade = 4f;
        void Rooms()
        {
            if (aisleTone == null && yardTone == null) return;
            Vector3 ear = SectionSoundGate.EarOr(transform.position);
            Vector3 p = transform.InverseTransformPoint(ear);
            float aisle = Inside(p, new Vector3(-40f, -1f, 4f), new Vector3(40f, 7.5f, 18f));
            float loft = Inside(p, new Vector3(-40f, 1.5f, 18f), new Vector3(-30f, 14f, 82f));
            float high = Inside(p, new Vector3(0f, 10.5f, 82f), new Vector3(40f, 20f, 112f));
            float roof = Mathf.Min(Inside(p, new Vector3(26f, 6.5f, 18f), new Vector3(40f, 15f, 82f)), 1f - high);
            float yard = Mathf.Max(Inside(p, new Vector3(-30f, -4f, 18f), new Vector3(30f, 8f, 112f)),
                                   Inside(p, new Vector3(-40f, -4f, -14f), new Vector3(40f, 8f, 4f)));
            yard *= 1f - Mathf.Max(aisle, loft, roof, high);
            Set(aisleTone, "KsAisleTone", aisle, ear);
            Set(loftTone, "KsLoftTone", loft, ear);
            Set(yardTone, "KsYardTone", yard, ear);
            Set(roofWind, "KsRoofWind", roof, ear);
            Set(highWind, "KsHighWind", high, ear);
            Horn(Inside(p, new Vector3(-42f, -5f, -16f), new Vector3(42f, 22f, 114f)) >= 1f, ear);
        }

        // B1 (12-19, the user: "남은 마구간 사운드 작업"; the design's gate scene, "출정 날 아침의 마방, 나팔 소리"): a far horn,
        // flat, for whoever is in the stables then - HornFirst s after the race's go (clear of it), then every HornMin ..
        // HornMax s; never behind the loading screen. R1194: off the round's own start on the course's clock, so everyone in
        // the stables hears the same horn at the same moment (each PC threw its own dice).
        const float HornFirst = 4f, HornMin = 40f, HornMax = 60f;
        AudioSource horn;
        PawnRushSection section;
        int hornBlown = -1;                  // the last one heard here, and the start it was counted from: once each, also while
        double hornFrom = double.NaN;        // the course's clock stands still (no word from the host)
        // The horn blown within the last 0.25 s: its number (0, 1, ..), or -1.
        int HornNow()
        {
            if (section == null && (section = GetComponentInParent<PawnRushSection>()) == null) return -1;
            double every = (HornMin + HornMax) * .5, swing = (HornMax - HornMin) * .25, t = ObstacleClock.Now - section.StartClock - HornFirst;
            if (double.IsNaN(t) || t < 0.0 || t > 1e6) return -1;
            int n = (int)Math.Floor((t + swing) / every);
            double at = n * every;
            if (n > 0) at += ((SeededSchedule.Hash(n, 0x4842) & 1023u) / 1023.0 * 2.0 - 1.0) * swing;
            return t >= at && t < at + .25 ? n : -1;
        }

        void Horn(bool inside, Vector3 ear)
        {
            int n = HornNow();
            if (n < 0 || !inside || LoadingScreenView.Showing) return;
            if (horn == null)
            {
                var go = new GameObject("Sound: KsHornDistant");
                go.transform.SetParent(transform, false);
                horn = Source(go, 1f, 2f);
                horn.spatialBlend = 0f;
                horn.volume = 1f;
            }
            if (n == hornBlown && Math.Abs(section.StartClock - hornFrom) < 1.0) return;
            hornBlown = n;
            hornFrom = section.StartClock;
            var clip = Clip("KsHornDistant");
            if (clip == null) return;
            horn.transform.position = ear;
            horn.PlayOneShot(clip, VolumeOf("KsHornDistant"));
            SoundTap.Say(clip, ear, VolumeOf("KsHornDistant"));
        }

        void Set(AudioSource a, string name, float weight, Vector3 ear)
        {
            if (a == null) return;
            a.transform.position = ear;
            a.volume = VolumeOf(name) * weight;
        }

        static float Inside(Vector3 p, Vector3 min, Vector3 max)
        {
            var d = new Vector3(Mathf.Max(min.x - p.x, 0f, p.x - max.x), Mathf.Max(min.y - p.y, 0f, p.y - max.y), Mathf.Max(min.z - p.z, 0f, p.z - max.z));
            return 1f - Mathf.SmoothStep(0f, 1f, d.magnitude / ToneFade);
        }

        // D2: the horses no device drives (standing in the stalls) now and then blow, shift their feet or shake their heads,
        // each on its own beat, near the listener only - the bucking knights' idle takes, one take for one thing.
        readonly List<KnightStablesHorse> stallHorses = new List<KnightStablesHorse>();
        long[] stallBeat = new long[0];      // [horse]: the last beat it was heard or passed over at
        const float StallIdleMin = 6f, StallIdleMax = 14f;
        void StallHorses()
        {
            Vector3 ear = SectionSoundGate.EarOr(transform.position);
            for (int k = 0; k < stallHorses.Count && k < stallBeat.Length; k++)
            {
                if (!IdleBeat(100 + k, StallIdleMin, StallIdleMax, out long beat, out int take, out float gain) || beat == stallBeat[k]) continue;
                stallBeat[k] = beat;
                var h = stallHorses[k];
                if (h == null || !h.isActiveAndEnabled || h.Driven) continue;
                Vector3 at = h.transform.position + Vector3.up * 1.4f;
                if (Inside(transform.InverseTransformPoint(at), new Vector3(-30f, -4f, 18f), new Vector3(30f, 8f, 112f)) > 0f) continue;   // ③: no horses' sounds
                if ((at - ear).sqrMagnitude > IdleNear * IdleNear) continue;
                Play(Idles[take], at, 3f, 14f, Mathf.Lerp(.7f, .9f, gain));
            }
        }

        // R1194 (the user, 12-26: every sound the same on the host's PC and a participant's): an idle horse's beats come from the
        // course's clock, not from each PC's own dice - `least` .. `most` s apart as before, which take and how loud with them.
        // True through the first 0.1 s of a beat: the caller plays each `beat` once. (It rested the horse 0.2 s: with no word
        // from the host the course's clock stands still, and one that stood in a beat had the horse blow five times a second.)
        static bool IdleBeat(int horse, float least, float most, out long beat, out int take, out float gain)
        {
            double every = (least + most) * .5, t = ObstacleClock.Now + horse * 1.37, n = Math.Floor(t / every);
            beat = (long)n;
            uint h = SeededSchedule.Hash(unchecked((uint)beat), unchecked((uint)horse));
            take = (int)((h >> 10) % (uint)Idles.Length);
            gain = ((h >> 20) & 255u) / 255f;
            double into = t - n * every - (h & 1023u) / 1023.0 * (most - least) * .5;
            return into >= 0.0 && into < .1;
        }

        // A leap from the north pad (south: from its south pad or stray spot): the push off, the wind that goes with it, the
        // flag it leaves lowered.
        void Leap(TrainingKnight k, bool fromNorth)
        {
            Play("KsLeapPush", k.PadWorld(fromNorth), 4f, 30f);
            PlayWith("KsLeapAir", k.transform, 3f, 20f);
            var flag = k.FlagPole(fromNorth);
            if (flag != null && (fromNorth || k.Spot < 0)) Play("KsFlagLower", flag.position, 4f, 20f);
        }

        // ① Each stall horse on its own clock (StallNeck.Clock: the shared one plus its mover's phase).
        void Necks(double from, double to)
        {
            foreach (var n in necks)
            {
                if (n == null || !n.isActiveAndEnabled) continue;
                int i = n.Index;
                float a = (float)T.Mod(n.Clock(from) - T.NeckAt[i], T.NeckCycle), b = (float)T.Mod(n.Clock(to) - T.NeckAt[i], T.NeckCycle);
                // the mover's root is at the half-door (in) and NeckReach out across the aisle; the horse's head about 1.4 m up
                var root = n.transform.position;
                var aisle = n.transform.rotation * new Vector3(0f, 0f, -T.NeckSide[i]);
                if (Crossed(a, b, SnortAt)) Play(Snorts[i % Snorts.Length], root + Vector3.up * 1.4f, 3f, 22f);
                if (Crossed(a, b, BoltAt))
                {
                    Play("KsHalfDoorBang", root + Vector3.up * .9f, 3f, 22f);
                    Play("KsLungeHooves", root + aisle * 1.5f + Vector3.up * .3f, 3f, 22f);
                }
                if (Crossed(a, b, HoldAt)) Play("KsHorseHold", root + Vector3.up * 1.4f, 3f, 16f);
                if (Crossed(a, b, BackAt)) Play("KsBackSteps", root + Vector3.up * .3f, 3f, 16f);
            }
        }

        // ①→② Each pile's three loose columns on the pile's clock (KnightStablesTimes.HayColumn): taken away, the bale
        //    heaved up over its spot (the warning), tossed, landed.
        void Bales(double from, double to)
        {
            foreach (var pile in piles)
            {
                if (pile == null || !pile.isActiveAndEnabled) continue;
                for (int p = 0; p < pile.Piles && p < T.HayAt.Length; p++)
                {
                    float a = (float)T.Mod(from - T.HayAt[p], T.HayCycle), b = (float)T.Mod(to - T.HayAt[p], T.HayCycle);
                    for (int c = 0; c < T.HayLoose; c++)
                    {
                        int k = p * T.HayLoose + c;
                        float back = T.HayThrow[T.HayLoose - 1 - c];
                        var spot = pile.Spot(k);
                        if (Crossed(a, b, T.HayTake[c])) Play("KsBaleTake", spot + Vector3.up * .4f, 3f, 18f);
                        if (Crossed(a, b, back)) Play("KsBaleRaise", spot + Vector3.up * 1.6f, 3f, 18f);
                        if (Crossed(a, b, back + T.HayLift)) Play("KsBaleFall", spot + Vector3.up * 1f, 3f, 20f);
                        if (Crossed(a, b, back + T.HayLift + T.HayFall)) Play("KsBaleLand", spot, 3f, 22f);
                    }
                }
            }
        }

        // ② Each hatch on its own clock (KnightStablesTimes.Hatch): the lid knocking on its latch, open, the broom drawn
        //    back and each stroke, the hay falling through, shut.
        void Hatches(double from, double to)
        {
            foreach (var h in hatches)
            {
                if (h == null || !h.isActiveAndEnabled) continue;
                for (int i = 0; i < h.Count && i < T.HatchAt.Length; i++)
                {
                    float a = (float)T.Mod(from - T.HatchAt[i], T.HatchCycle), b = (float)T.Mod(to - T.HatchAt[i], T.HatchCycle);
                    var lid = h.Lid(i) != null ? h.Lid(i).position : h.transform.position;
                    var broom = h.Broom(i) != null ? h.Broom(i).position : lid;
                    if (Crossed(a, b, 0f)) Play("KsLidRattle", lid, 3f, 18f);
                    if (Crossed(a, b, LidOpenAt)) Play("KsLidOpen", lid, 3f, 20f);
                    foreach (float s in T.Sweeps)
                    {
                        if (Crossed(a, b, T.Creak + s - WindupLead)) Play("KsBroomWindup", broom, 2f, 12f);
                        if (Crossed(a, b, T.Creak + s)) Play("KsBroomSweep", broom, 3f, 16f);
                        if (Crossed(a, b, T.Creak + s + T.Stroke - HayDropLag)) Play("KsHayDrop", lid + Vector3.down * 1.5f, 3f, 16f);
                    }
                    if (Crossed(a, b, LidShutAt)) Play("KsLidShut", lid, 3f, 20f);
                }
            }
        }

        // ② A piece falling into a stall's hay heap (KnightStablesHayHeap, as this PC sees it): louder the faster.
        void HeapFell(Vector3 at, float speed)
        {
            if (!ready) return;
            Play("KsHayHeapFall", at, 3f, 20f, Mathf.Lerp(.65f, 1f, Mathf.InverseLerp(2.5f, 9f, speed)));
        }

        // ① A pawn a stall horse knocked down (on the PC that gave it): sent on, so every PC hears it.
        void HorseStruck(ImportedObstacleActor actor)
        {
            if (actor == null || actor.gameObject == null) return;
            CourseHitSound.Hit(actor.gameObject.transform, HitHorse, actor.Position, 1f);
        }

        // ①→② A pawn a thrown bale knocked down; ② a pawn a broom pushed (each on the PC that gave it): sent on too.
        void BaleStruck(ImportedObstacleActor actor)
        {
            if (actor == null || actor.gameObject == null) return;
            CourseHitSound.Hit(actor.gameObject.transform, HitBale, actor.Position, 1f);
        }

        void KnightStomped(ImportedObstacleActor actor)
        {
            if (actor == null || actor.gameObject == null) return;
            CourseHitSound.Hit(actor.gameObject.transform, HitStomp, actor.Position, 1f);
        }

        void BroomPushed(ImportedObstacleActor actor)
        {
            if (actor == null || actor.gameObject == null) return;
            CourseHitSound.Hit(actor.gameObject.transform, HitBroom, actor.Position, 1f);
        }

        // ⑥ Each row of bucking knights on this PC's game time, as BuckingKnights poses them: a new throw (on the host as it
        //    throws, on a client as the host's word comes) - the knight's furious buck, its whinny trailing off into its own
        //    breathing, and the pawn flung off its back - once a throw; a calm knight crossed for the first time: its soft
        //    nicker as it lowers its head. Every knight: an idle sound now and then, each on its own beat (IdleBeat; one set
        //    for all ten), only near the listener - a knight that has just bucked takes them up again once its buck is over.
        void Bucking(float now)
        {
            if (bucking == null || !bucking.isActiveAndEnabled) return;
            int rows = bucking.Rows;
            if (heardThrew == null || heardThrew.Length != rows)
            {
                heardThrew = new double[rows];
                heardProven = new bool[rows];
                idleAt = new float[rows * 2];
                idleBeat = new long[rows * 2];
                for (int r = 0; r < rows; r++)
                {
                    heardThrew[r] = bucking.ThrewAt(r);
                    heardProven[r] = bucking.Proven(r);
                }
                for (int k = 0; k < idleAt.Length; k++) { idleAt[k] = float.NegativeInfinity; idleBeat[k] = long.MinValue; }
            }
            Vector3 ear = SectionSoundGate.EarOr(bucking.transform.position);
            for (int r = 0; r < rows; r++)
            {
                int calm = bucking.CalmLane(r);
                var wild = bucking.Figure(r * 2 + 1 - calm);
                double threw = bucking.ThrewAt(r);
                if (threw != heardThrew[r])
                {
                    bool fresh = !double.IsInfinity(threw) && now - threw < .6
                                 && (double.IsInfinity(heardThrew[r]) || threw - heardThrew[r] > .3);
                    heardThrew[r] = threw;
                    if (fresh && wild != null)
                    {
                        Play("KsBuck", Rump(wild), 4f, 35f);
                        Play("KsThrown", Back(wild) + Vector3.up * .8f, 3f, 22f);
                        // its own breathing ends the buck: no idle sound over it
                        int k = r * 2 + 1 - calm;
                        idleAt[k] = Mathf.Max(idleAt[k], now + IdleAfterBuck);
                    }
                }
                bool proven = bucking.Proven(r);
                var calmOne = bucking.Figure(r * 2 + calm);
                if (proven && !heardProven[r] && calmOne != null) Play("KsCalmBow", Head(calmOne), 2f, 12f);
                heardProven[r] = proven;
                for (int lane = 0; lane < 2; lane++)
                {
                    int k = r * 2 + lane;
                    var fig = bucking.Figure(k);
                    if (fig == null || !IdleBeat(k, IdleMin, IdleMax, out long beat, out int take, out float gain) || beat == idleBeat[k] || now < idleAt[k]) continue;
                    idleBeat[k] = beat;
                    if ((fig.position - ear).sqrMagnitude > IdleNear * IdleNear) continue;
                    Play(Idles[take], Head(fig), 3f, 14f, Mathf.Lerp(.8f, 1f, gain));
                }
            }
        }

        // A bucking knight's figure: its pivot at its front feet, its own x from rump to head.
        static Vector3 Head(Transform fig) => fig.position + fig.right * .4f + Vector3.up * 1.6f;
        static Vector3 Back(Transform fig) => fig.position - fig.right * .8f + Vector3.up * 1.3f;
        static Vector3 Rump(Transform fig) => fig.position - fig.right * 1.6f + Vector3.up * .5f;

        // ⑥ Someone came onto a knight's back (on the host): sent on, so every PC hears the saddle.
        void Mounted(Component who, Vector3 at)
        {
            if (who == null) return;
            CourseHitSound.Hit(who, HitSaddle, at, 1f);
        }

        // A course hit raised here (at once on the PC that gave it, on each client as it draws it).
        void OnHeard(int kind, Vector3 at, float strength)
        {
            if (!ready) return;
            if (kind == HitHorse) Play("KsHorseBump", at, 3f, 24f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitBale) Play("KsBaleHit", at, 3f, 22f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitBroom) Play("KsBroomPush", at, 3f, 18f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitStomp) Play("KsStomped", at, 3f, 24f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitTack) Play("KsTackLetGo", at, 2f, 16f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitSaddle) Play("KsSaddleStep", at + Vector3.up * .2f, 2f, 12f, Mathf.Lerp(.7f, 1f, strength));
        }
    }
}
