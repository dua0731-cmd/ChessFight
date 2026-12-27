using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalIcePondBuilder;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // R1120 (user 12-27: "작업 방법은 세공실 처럼 1번 2번 이런식으로 작업 한다 시작해"; the list:
    // Docs/PawnRush/PAWN_RUSH_ROYAL_ICE_POND_SFX.md): the royal ice pond's sounds, sign by sign, made as the royal jewel
    // workshop's are (RoyalJewelWorkshopSound, R1123). Every device is a pure function of the shared obstacle clock
    // (RoyalIcePondTimes) and every pawn is where this PC draws it, so each PC plays its own - nothing is sent but the shove
    // of a saw's cart, which only the PC that moves the pawns sees (CourseHitSound).
    //   floors  each steps and lands with its own takes (Gameplay.CourseSurfaceSound): the snowy slabs (A1: the yards, the
    //        ramp, the bridge, the east bank, the ice house's stairs), the boards (A2: the sled hill, the slide tower, the exit),
    //        the chute's snowy boards (A3), the thick ice (A4: the ice way, the jetty, the saws' strips). The user 12-20: "얼음
    //        빙판 미끌미끌 사운드랑 표시 넣지마" - no sound of slipping on the ice, here or anywhere on this map.
    //   sign 1, the sled hill's chute  RoyalIcePondSound.Chute.cs.
    //   sign 2, the ice saws and falling into the pond  RoyalIcePondSound.Saws.cs.
    //   sign 3, the carousel and its windmill  .Carousel.cs.   sign 4, the floes and the eave's snow  .Pavilion.cs.
    //   sign 5, the glazed bridge  .Bridge.cs.   sign 6, the avalanche, and sign 7, the tower  .Slide.cs.   the air  .Air.cs.
    //   Snow (A6, A7) on the pavilion's roof, the ice house's and the slopes; a floe's thin ice (A5); the bridge underfoot turns
    //        from ice to sand with the glaze (A8, A9); the lattices are climbed as the gallery's ladders are (A10, A11).
    // Clips: Resources/RoyalIcePondSfx (ArtSource/PawnRush/RoyalIcePondModels/Sound: ElevenLabs takes, bake.py).
    // Every source goes through SectionSoundGate (heard only on the pond, times the effects volume). Added by
    // RoyalIcePondBuilder in play; works on the grey box and on the dressed pond alike.
    public sealed partial class RoyalIcePondSound : MonoBehaviour
    {
        const string Folder = "RoyalIcePondSfx/";
        public static bool Enabled = true;

        // AudioSource volumes from bake.py (`vol`: heard close at the default effects volume as PAWN_RUSH_AUDIO.md
        // section 0 asks; 1 where the take is quieter). The takes were picked by the numbers - the user picks by ear.
        static readonly Dictionary<string, float> Volume = new Dictionary<string, float>
        {
            { "IpChuteSlide", .498f }, { "IpChuteSpray0", .624f }, { "IpChuteSpray1", .819f },
            { "IpChuteTrickle0", .147f }, { "IpChuteTrickle1", .167f },
            { "IpChipRain", .599f }, { "IpIceClink0", .792f }, { "IpIceClink1", .561f }, { "IpIceClink2", .791f },
            { "IpSawCut", .626f }, { "IpSawRoll", .477f }, { "IpSawShove", 1f }, { "IpSawSpin", .314f }, { "IpSawStop", .707f },
            { "IpSawWarn", 1f }, { "IpStripChurn", .352f }, { "IpStripCrack0", 1f }, { "IpStripCrack1", 1f },
            { "IpStripCrack2", 1f }, { "IpStripCrack3", 1f }, { "IpStripShut0", 1f }, { "IpStripShut1", .839f },
            { "IpStripShut2", .902f }, { "IpStripSplit0", 1f }, { "IpStripSplit1", 1f }, { "IpStripSplit2", 1f },
            { "IpStripSplit3", 1f }, { "IpStripTick0", 1f }, { "IpStripTick1", .573f }, { "IpStripTick2", .762f },
            { "IpWaterFloat0", .240f }, { "IpWaterFloat1", .374f },
            // signs 3 to 7 and the air
            { "IpArmSnow0", .298f }, { "IpArmSnow1", .424f }, { "IpBowlTone", .222f }, { "IpBrash0", .352f }, { "IpBrash1", .390f },
            { "IpBrash2", .393f }, { "IpBrash3", .494f }, { "IpBridgeSpill0", .992f }, { "IpBridgeSpill1", .745f }, { "IpCarouselTurn", .395f },
            { "IpCocoaSteam", .198f }, { "IpDiscDown", .235f }, { "IpEavePour", .626f }, { "IpEaveSplash", .352f }, { "IpEaveWarn", .997f },
            { "IpFirSnow0", .238f }, { "IpFirSnow1", .250f }, { "IpFirSnow2", .280f }, { "IpFlapOpen", 1f }, { "IpFlapShut", .952f },
            { "IpFloeBob0", .369f }, { "IpFloeBob1", .267f }, { "IpFloeDip0", .735f }, { "IpFloeDip1", .673f }, { "IpFloeDip2", .817f },
            { "IpFloeLap", 1f }, { "IpFloeTip", 1f }, { "IpGlazeHome", .544f }, { "IpGlazeRoll", .498f }, { "IpGlazeSet0", 1f },
            { "IpGlazeSet1", 1f }, { "IpGlazeStop", .733f }, { "IpGlazeWarn", 1f }, { "IpGlazeWinch", .444f }, { "IpGust0", .145f },
            { "IpGust1", .133f }, { "IpGust2", .176f }, { "IpHandleCome", .648f }, { "IpHandleGrab", 1f }, { "IpHandleLet", 1f },
            { "IpHandleRide", .498f }, { "IpHangerCreak0", .166f }, { "IpHangerCreak1", .173f }, { "IpHangerCreak2", .129f },
            { "IpIceGroan0", .101f }, { "IpIceGroan1", .103f }, { "IpIceGroan2", .088f }, { "IpIceGroan3", .103f }, { "IpIceHeave0", 1f },
            { "IpIceHeave1", 1f }, { "IpIceHeave2", 1f }, { "IpIceWave", .726f }, { "IpLantern0", .388f }, { "IpLantern1", .331f },
            { "IpMarket", .505f }, { "IpMillGear", .346f }, { "IpMillSail0", .254f }, { "IpMillSail1", .251f }, { "IpMillSnow0", .486f },
            { "IpMillSnow1", .290f }, { "IpPaddleAxle", .703f }, { "IpPaddleDrip", .293f }, { "IpPaddleSlap0", 1f }, { "IpPaddleSlap1", .699f },
            { "IpPaddleSlap2", .790f }, { "IpPaddleSlap3", .772f }, { "IpPlateFall0", .910f }, { "IpPlateFall1", .637f }, { "IpPlateFall2", 1f },
            { "IpSandPour", .484f }, { "IpSandWarn", .381f }, { "IpSantaBells", .356f }, { "IpShaftWater", .198f }, { "IpSlideCatch", 1f },
            { "IpSlideCrack", 1f }, { "IpSlidePour", .434f }, { "IpSlideRun", .615f }, { "IpSlideSettle0", .238f }, { "IpSlideSettle1", .313f },
            { "IpSlideSettle2", .299f }, { "IpSlideSettle3", .227f }, { "IpSlideSplash", .672f }, { "IpSlideWarn", .853f },
            { "IpSlideWedge0", .645f }, { "IpSlideWedge1", .571f }, { "IpSlushPour", .515f }, { "IpSnowKnock", 1f }, { "IpSweepRoll", .391f },
            { "IpSweepScrape", .481f }, { "IpTowerCreak0", .614f }, { "IpTowerCreak1", .451f }, { "IpTowerCreak2", .548f }, { "IpVaneCreak0", .370f },
            { "IpVaneCreak1", .156f }, { "IpWaveHit", 1f }, { "IpYardTone", .177f },
            { HighWind, .314f }, { Lapping, .329f }, { Flapping, .736f },
            // the jewel workshop's rail joints (its own levels)
            { "RoyalJewelWorkshopSfx/JwRailJoint0", .889f }, { "RoyalJewelWorkshopSfx/JwRailJoint1", .65f }, { "RoyalJewelWorkshopSfx/JwRailJoint2", .72f },
        };

        const string WoodLand = "PortraitGallerySfx/PgWoodLand";   // one take for one thing: the gallery's wood knocks
        const int FloorSteps = 6, FloorLands = 3;
        const float FloorStepGain = .5f, LandGain = 1f;   // the landings' levels are in their files (bake.py)

        // The floors by their colliders' whole names (walls and rails begin the same way).
        static readonly HashSet<string> Stone = new HashSet<string>
        {
            "IP entry yard", "IP entry yard (to the bank's edge)", "IP sled hill walk", BridgeDeck, "IP east bank strip",
            "IP ice house side stair", "IP ice house steps (north-west)", "IP north yard", "IP north yard (to the bank's edge)",
        };
        static readonly HashSet<string> Boards = new HashSet<string> { "IP sled hill", "IP slide tower (planks, not held)", "IP exit walkway" };
        static readonly HashSet<string> Ice = new HashSet<string> { "IP ice band", "IP ice band (beside a cut)", "IP jetty", "IP saw strip ice" };
        const string Chute = "IP chute", Floe = "IP floe ice", Tank = "IP ice house tank floor", BridgeDeck = "IP bridge deck";
        static readonly string[] Snow = { "IP pavilion roof", "IP ice house roof boards", "IP ice house rib", "IP snow slope", "IP ice house drift" };   // their names' starts
        static readonly HashSet<string> Lattices = new HashSet<string> { "IP pavilion wall (lattice, held)", "IP tower lattice (held)" };
        const string Ladder = "PortraitGallerySfx/PgClimbLadder";
        const float LadderGain = .892f;            // the gallery's own
        const float LongestStep = .5f;             // a clock's step longer than this is a jump: nothing it skipped is played

        const int Voices = 24;

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> missing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            clips.Clear();
            missing.Clear();
            Enabled = true;
        }

        // For the check (RoyalIcePondSoundCheck): each one-off as it starts, how loud (0 .. 1 of its own volume).
        public event System.Action<string, Vector3, float> Heard;
        public static IEnumerable<string> Names => Volume.Keys;
        public static float VolumeOf(string name) => Volume.TryGetValue(name, out var v) ? v : .5f;

        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly float[] busyUntil = new float[Voices];   // when each voice's last sound ends (game time)
        readonly Dictionary<string, int> lastTake = new Dictionary<string, int>();
        Transform frame;
        int nextVoice;
        bool ready;

        double before = double.NaN;                // the clock at the last look
        readonly List<(float at, string name, Vector3 spot, float near, float far, float gain, float pitch)> later = new List<(float, string, Vector3, float, float, float, float)>();
        readonly List<(int voice, float until, System.Func<Vector3> at)> carried = new List<(int, float, System.Func<Vector3>)>();

        void Start()
        {
            frame = transform.Find(B.FrameName);
            if (frame == null) frame = transform;
            MarkFloors();
            if (!Enabled) return;
            // the whole bowl is the pond's: its beats are its floors, and the devices stand in the water between them
            var section = GetComponentInParent<PawnRushSection>();
            if (section != null)
            {
                var bowl = new Bounds();
                bowl.SetMinMax(new Vector3(-T.RRim - 12f, T.WaterY - 4f, 0f), new Vector3(T.RRim + 12f, 40f, T.ExitZ));
                bowl.center += section.transform.InverseTransformPoint(frame.position);
                section.HeardIn = bowl;
            }
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Ice pond sound " + (i + 1));
                go.transform.SetParent(transform, false);
                voices[i] = Source(go, 2f, 18f);
                voices[i].volume = 1f;
            }
            FindChute();
            FindSaws();
            FindCarousel();
            FindPavilion();
            FindBridge();
            FindSlide();
            FindAir();
            ready = true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (!ready || dt <= 0f) return;
            double now = ObstacleClock.Now, step = now - before;
            bool ticks = !double.IsNaN(before) && step > 0.0 && step < LongestStep;
            Waiting();
            Sledders(dt);
            Saws(now, ticks, dt);
            Carousel(now, ticks, dt);
            Pavilion(now, ticks, dt);
            Bridge(now, ticks, dt);
            Avalanche(now, ticks);
            Tower();
            AirAndWater(dt);
            if (double.IsNaN(before) || step > 0.0 || step < -LongestStep) before = now;
        }

        // For the check: the one-offs that go along with something now, and where.
        public int Carried => carried.Count;
        public Vector3 CarriedAt(int i) => voices[carried[i].voice].transform.position;

        // Did the clock pass second `u` of a round of `cycle` since the last look?
        bool Beat(double now, double cycle, double u) => System.Math.Floor((before - u) / cycle) != System.Math.Floor((now - u) / cycle);

        // A one-off `s` seconds from now.
        void After(float s, string name, Vector3 at, float near, float far, float gain = 1f, float pitch = 1f) =>
            later.Add((Time.time + s, name, at, near, far, gain, pitch));

        // A one-off (Play's) that goes along with what makes it.
        void Carry(int voice, System.Func<Vector3> at)
        {
            if (voice >= 0) carried.Add((voice, busyUntil[voice], at));
        }

        void Waiting()
        {
            for (int i = later.Count - 1; i >= 0; i--)
            {
                var one = later[i];
                if (Time.time < one.at) continue;
                later.RemoveAt(i);
                Play(one.name, one.spot, one.near, one.far, one.gain, one.pitch);
            }
            for (int i = carried.Count - 1; i >= 0; i--)
            {
                var one = carried[i];
                if (Time.time >= one.until || busyUntil[one.voice] != one.until) carried.RemoveAt(i);     // over, or the voice taken for another
                else voices[one.voice].transform.position = one.at();
            }
        }

        // A loop where it is now and as loud as it is, standing still while nobody could hear it.
        static void Hold(AudioSource a, string name, Vector3 at, float gain)
        {
            if (a == null) return;
            a.transform.position = at;
            a.volume = VolumeOf(name) * gain;
            bool heard = gain > .001f && (SectionSoundGate.EarOr(at) - at).sqrMagnitude < a.maxDistance * a.maxDistance;
            if (!heard) { if (a.isPlaying) a.Pause(); return; }
            if (a.isPlaying) return;
            a.UnPause();
            if (!a.isPlaying) a.Play();
        }

        // A1 - A4: every PC marks its own copy; nothing is sent.
        void MarkFloors()
        {
            int stone = 0, boards = 0, ice = 0, chute = 0, snow = 0, thin = 0, held = 0;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                string n = c.name;
                if (Stone.Contains(n))
                {
                    Floor(c, "IpStone");
                    if (n == BridgeDeck) MarkBridge(c);
                    stone++;
                }
                else if (n == Tank) { Floor(c, "IpStone"); stone++; }
                else if (n == Floe) { Floor(c, "IpFloe"); thin++; }
                else if (Lattices.Contains(n))
                {
                    var s = Mark(c);
                    s.climb = Ladder;
                    s.climbGain = LadderGain;
                    held++;
                }
                else if (System.Array.Exists(Snow, one => n.StartsWith(one, System.StringComparison.Ordinal))) { Floor(c, "IpSnow"); snow++; }
                else if (Ice.Contains(n)) { Floor(c, "IpIce"); ice++; }
                else if (n == Chute) { Floor(c, "IpChute"); chute++; }
                else if (Boards.Contains(n))
                {
                    if (c.GetComponent<WoodFloor>() == null) c.gameObject.AddComponent<WoodFloor>();
                    var s = Mark(c);
                    s.land = WoodLand;
                    s.landTakes = FloorLands;
                    s.landGain = LandGain;
                    boards++;
                }
            }
            if (Application.isPlaying) Debug.Log($"[왕실 얼음 연못 소리] 바닥: 눈 낀 돌판 {stone} · 나무 판 {boards} · 활강로 {chute} · 얼음 {ice} · 눈 {snow} · 얼음 조각 {thin} · 격자 {held}");
        }

        // A body coming down flat (a dive, a knock-down) sounds the shared '털썩' alone, on the feet the floor's own (user 12-27:
        // "다이빙 할 때 바닥과 나는 사운드는 공용 사운드로 해줘").
        static CourseSurfaceSound Mark(Collider c)
        {
            var s = c.GetComponent<CourseSurfaceSound>();
            if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
            s.flopGain = 0f;
            return s;
        }

        static void Floor(Collider c, string sound)
        {
            var s = Mark(c);
            s.step = Folder + sound + "Step";
            s.stepTakes = FloorSteps;
            s.stepGain = FloorStepGain;
            s.land = Folder + sound + "Land";
            s.landTakes = FloorLands;
            s.landGain = LandGain;
        }

        static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(name.IndexOf('/') < 0 ? Folder + name : name);   // another map's own by its path
            clips[name] = clip;
            if (clip == null && missing.Add(name)) Debug.LogWarning("[왕실 얼음 연못 소리] 소리 파일이 없어 재생하지 않습니다: Resources/" + Folder + name);
            return clip;
        }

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

        // A one-off at a world spot, heard `near` .. `far` metres; out of the listener's earshot it takes no voice, and a
        // new sound takes a voice that has finished (else the one that finishes first) - the workshop's way. The voice, or -1. Played in
        // Update, so the gate (its LateUpdate) has each pooled voice's new spot the same frame.
        int Play(string name, Vector3 at, float near, float far, float gain = 1f, float pitch = 1f)
        {
            var clip = Clip(name);
            if (clip == null || (SectionSoundGate.EarOr(at) - at).sqrMagnitude > far * far) return -1;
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
            a.pitch = pitch * Random.Range(.97f, 1.03f);
            a.volume = 1f;
            a.PlayOneShot(clip, VolumeOf(name) * gain);
            busyUntil[pick] = now + clip.length / Mathf.Max(.1f, a.pitch);
            Heard?.Invoke(name, at, gain);
            SoundTap.Say(clip, at, VolumeOf(name) * gain);   // editor only: the map online check
            return pick;
        }

        // One of `name`0 .. `name`(takes - 1), never the same twice running.
        string Take(string name, int takes)
        {
            int take = Random.Range(0, takes);
            if (lastTake.TryGetValue(name, out int last) && take == last) take = (take + 1) % takes;
            lastTake[name] = take;
            return name + take;
        }
    }
}
