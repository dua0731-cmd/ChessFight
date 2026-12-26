using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush
{
    // R1098 (user 12-19: "나이트 마구간이랑 왕실 초상화 사운드 작업이랑 같이 1번 부터 시작"; the list:
    // Docs/PawnRush/PAWN_RUSH_ROYAL_CLOCK_TOWER_SFX.md): the royal clock tower's sounds, beat by beat from ① on, made as the
    // knight stables' (KnightStablesSound, R1072) and the portrait gallery's (R1083) are. Every device but the noon hammers
    // is a pure function of the shared obstacle clock (RoyalClockTowerTimes), so each sound is played on every PC at the
    // same moment by reading that clock here - nothing is sent for them. A pawn knocked away is judged on one PC only
    // (offline, or a match's host): that sound goes out as a course hit (Gameplay.CourseHitSound) so every PC hears it.
    //   ① the pendulum pit   the tower's tick (even ticks: the lens goes east) and tock (odd: west) from the escapement -
    //                        the beat the whole tower is counted by (design A1); the lens's heavy whoosh through the
    //                        bottom of its swing, started early so its loudest moment is the tick; the draught it sweeps
    //                        over the sand; the pivot's small creak at each end of the swing; a pawn the lens knocks
    //                        away: a brass bonk (every PC). The pit's sand steps and lands in sand (PawnRushStepSfx).
    //   ② the winding drums  each drum's crank gripped and its pawl lifted 0.6 s before it winds (the warning, A2); the
    //                        4 s wind (the crank's ratchet, the drum rolling, the rope coiling on) and the weight hauled up
    //                        its shaft; the pawl dropping as the crank is let go; in the rest a tooth's jolt back on each
    //                        tick and the clock barrel letting the weight down. The machine room's oak (its stairs,
    //                        landings, platforms and the clockmakers' floor) steps in wood and lands with the portrait
    //                        gallery's board knock; the drums' backs step and land with a hollow drum boom; the brass caps
    //                        of the bearing blocks step with a bright tap and land with a clank (Gameplay.CourseSurfaceSound).
    //   ②→③ the oiler       his foot set on a ladder (A3), his rungs and his can while he is on one, a pawn he knocks
    //                        off (every PC), his can's drops reaching the floor (each PC its own drops). His ladders climb
    //                        with the portrait gallery's ladder loop.
    //   ③ the great bell     the striking wheel's two notches (the second tighter: the warning, A4), the stroke and its
    //                        ring through the whole tower, the frame's shudder at the beam nearest the ear, grit falling
    //                        into the well, a pawn shaken off a beam (every PC). The loft's oak (the oil store's roof, the
    //                        loft stair, the walked beams) steps in wood and lands with the board knock; the beams' sides
    //                        climb with thumps on oak; a landing on the bell roof is the scrape of sliding off its slates.
    //   ③→④ the louvres     the slats lifting open, the bell-ringer's cord pulled as they go red (the warning, A5), the
    //                        slats slamming shut, a pawn they let go (every PC). Open, they climb with slat clicks.
    //   ④ the noon hammers   a lever taking weight creaks (and again past its trip point) - all ten alike, so no sound
    //                        gives the answer away; a struck lever's catch slipping, its swing, its bell's note (one take,
    //                        five pitches: row 1 to 5); a crossed good lever's catch clicking gold. The top's walks, row
    //                        beams and levers step in oak; the net under the hammers takes a fall with a springy bounce.
    // Clips: Resources/RoyalClockTowerSfx (ArtSource/PawnRush/RoyalClockTower/Sound: ElevenLabs takes, bake.py). Every
    // source goes through SectionSoundGate (heard only in the tower, times the effects volume). Added by
    // RoyalClockTowerBuilder in play; works on the grey box and on the dressed tower alike.
    public sealed class RoyalClockTowerSound : MonoBehaviour
    {
        const string Folder = "RoyalClockTowerSfx/";
        public static bool Enabled = true;

        // AudioSource volumes from bake.py (`vol`: heard close at the default effects volume as PAWN_RUSH_AUDIO.md
        // section 0 asks; 1 where the take is quieter). The takes were picked by the numbers - the user picks by ear.
        static readonly Dictionary<string, float> Volume = new Dictionary<string, float>
        {
            // ① (12-19)
            { "CtTick", 1f }, { "CtTock", 1f }, { "CtLensSwoosh", .239f }, { "CtSandDraught", .24f }, { "CtLensHit", 1f },
            { "CtSuspensionCreak", .43f },
            // ② (12-19, the user: "확인 2번")
            { "CtCrankGrip", .786f }, { "CtDrumWind", .608f }, { "CtDrumStop", .867f }, { "CtDrumJolt", 1f }, { "CtWeightRise", .387f },
            { "CtWeightLower", .342f },
            // ③ (12-19, the user: "확인 3번")
            { "CtOilerLadder", .898f }, { "CtOilerClimb", .867f }, { "CtOilerKnock", 1f }, { "CtOilDrip", .33f },
            { "CtHammerNotch1", .904f }, { "CtHammerNotch2", 1f }, { "CtBellStrike", .749f }, { "CtFrameShake", .678f },
            { "CtShakenOff", 1f }, { "CtGritFall", .574f },
            // ④ (12-19, the user: "확인 다음 사운드")
            { "CtLouvreCord", .762f }, { "CtLouvreOpen", .844f }, { "CtLouvreShut", 1f }, { "CtLouvreDrop", 1f },
            { "CtLeverCreak", .791f }, { "CtCatchSlip", 1f }, { "CtLeverSwing", .486f }, { "CtChime", 1f }, { "CtCatchGold", .636f },
            { "CtNetLand0", .794f }, { "CtNetLand1", 1f }, { "CtNetLand2", 1f },
            // ⑤ (12-19, the user: "확인 다음 사운드")
            { "CtHandWarn", 1f }, { "CtHandStep", 1f }, { "CtSpadeScrape", 1f }, { "CtHandSwept", 1f },
        };
        // ④ The top's floors and holds: the walks, the row beams, the louvres' bracket and the ten hammer levers (all ten
        //    alike - a lever that sounded different would give the answer away) in oak; the open louvres climbed slat by
        //    slat; the net under the hammers takes a fall with a springy bounce - since the net is worked out (RopeNet, 12-19)
        //    it has no floor to land on: its own landings play it, louder the faster the fall.
        const string LouvreClimb = Folder + "CtClimbLouvre";
        const float LouvreClimbGain = 1f, NetLandNear = 2f, NetLandFar = 25f, NetLandSoft = 7f;
        static readonly string[] TopOak =
        {
            "CT top north walk", "CT top south walk (by the louvres)", "CT top south walk (east)", "CT top south walk (west)",
            "CT louvres' bracket", "CT chime lever",
        };
        // ④ The noon chimes' five notes, one take at five pitches (row 1 to 5 - the noon song; the design's question 4):
        //    semitones over the take.
        static readonly int[] ChimeSteps = { 0, 2, 4, 7, 9 };
        const float ChimeBumpGain = .3f;
        // ③ The loft's floors and holds: the oil store's roof, the loft stair and the walked frame beams in oak (the
        //    gallery's board knock), the beams' sides climbed with dull thumps on oak, the oiler's ladders with the
        //    gallery's ladder loop (one take for one thing; the stables use it too), the bell roof's slates sliding.
        const string LadderClimb = "PortraitGallerySfx/PgClimbLadder", BeamClimb = Folder + "CtClimbBeam", RoofSlide = Folder + "CtRoofSlide";
        const float LadderClimbGain = .892f, BeamClimbGain = .558f, RoofSlideGain = 1f;
        static readonly string[] LoftOak = { "CT oil store", "CT loft stair", "CT loft stair's head" };
        // ② The floors' landings (CourseSurfaceSound plays them: Resources paths and AudioSource volumes from bake.py).
        const string WoodLand = "PortraitGallerySfx/PgWoodLand", DrumLand = Folder + "CtDrumLand", BrassLand = Folder + "CtBrassLand";
        const float WoodLandGain = 1f, DrumLandGain = .58f, BrassLandGain = 1f;   // the drum: its three takes .69 · .53 · .52
        // C-1 (12-20, the list's "새 MetalFloor" and its question 2, the user: "같이 만들기"): the bearing blocks' brass caps
        //    and the drums' hollow backs step with their own takes (Gameplay.CourseSurfaceSound.step - the royal kitchen's
        //    barrel steps' way, no shared code changed): six steps each, cut from the walking takes at one -20 dB (50 ms) by
        //    bake.py `steps`; x0.5 sets them about the dry steps' -26 dB, walking or running.
        const string BrassStep = Folder + "CtBrassStep", DrumStep = Folder + "CtDrumStep";
        const int FloorSteps = 6;
        const float FloorStepGain = .5f;
        static readonly string[] OakFloors =
        {
            "CT stair flight 1", "CT stair flight 2", "CT stair flight 3", "CT stair landing A", "CT machine room landing",
            "CT drums' south platform", "CT drums' north platform", "CT drums' north platform top",
            "CT clockmakers' floor (south)", "CT clockmakers' floor (north)", "CT clockmakers' floor (west of the slot)",
            "CT clockmakers' floor (east of the slot)",
        };

        // The clock tower's kinds of course hit (CourseHitSound's `kind`, sent as a byte; the stables use 60 - 65, the
        // portrait gallery 70 - 72).
        public const int HitLens = 80, HitOiler = 81, HitShaken = 82, HitLouvre = 83, HitHand = 84;

        // A clock step longer than this (the first frame, a hitch, joining late) plays nothing.
        const float LongestStep = .5f;
        const int Voices = 16;
        // ① Seconds into the pendulum's 5 s cycle (two ticks): the tick (the lens through the bottom going east), the tock
        //    (going west), the pivot's creak at each end of the swing. The whoosh and the draught swell: their clips' loudest
        //    moment comes this long after they start (bake.py's `lead`), so they start that much before the tick.
        const float TickAt = 0f, TockAt = T.Tick, SwooshLead = .662f, DraughtLead = .45f, DraughtLag = .08f;
        static readonly float[] EndsAt = { T.Tick * .5f, T.Tick * 1.5f };
        // ② Seconds into a drum's 6 s cycle (from its WindAt): the crank gripped (the warning), the wind and the weight's
        //    rise, the crank let go and the weight let down.
        //    The grip's clack and the let-go's pawl come this long into their clips (bake.py's `lead`): started that much early.
        const float GripLead = .666f, StopLead = .698f;
        const float GripAt = T.Wind + T.Rest - T.CrankWarn - GripLead, WindStart = 0f, WindEnd = T.Wind, StopAt = T.Wind - StopLead;
        // ③ Seconds into the great bell's 7.5 s cycle (three ticks; a strike at 5.4): the striking wheel draws the hammer
        //    back a notch 2.1 and 4.6 s after a strike (at 0 and 2.5), its pawl clacking in as the notch settles
        //    (HammerRise later). The clacks come this long into their clips (bake.py's `lead`), the bell's stroke this long
        //    into its own: each started that much early.
        const float Notch1Lead = .612f, Notch2Lead = .9f, BellLead = .029f;
        // ②→③ The oiler's ladder loop fades in and out over this long.
        const float OilerFade = .25f;
        // ③→④ Seconds into the louvres' 8 s cycle: open at 0, the bell-ringer's cord pulled as they go red (the warning,
        //    A5), shut at LouvreOpen.
        const float LouvreCordAt = T.LouvreOpen - T.LouvreWarn;
        const float CordLead = .25f;   // the cord take's squeal, this far in
        // ④ How often the levers are looked at for someone stepping on (each PC its own pawns), and from how far.
        const float LeverLook = .1f, LeverEar = 40f;
        // ⑤ The hand's three moments in a tick: its warning (HandWarn before the next tick), its landing on the numeral
        //    (the end of the Step), its spade sweeping the ledge (HandSweepAt). Each take's sound comes this long into its
        //    clip (bake.py's `lead`): started that much early.
        const float HandWarnLead = .15f, HandStepLead = .05f, ScrapeLead = .07f;   // (12-19) step and scrape re-taken: "맷돌 소리 같아"

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> missing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            clips.Clear();
            missing.Clear();
            Enabled = true;
        }

        TowerPendulum pendulum;
        TowerOiler oiler;
        BellRing bell;
        AudioSource oilerClimb;
        LouvreWindow louvres;
        ChimeHammers hammers;
        MinuteHand hand;
        readonly Transform[] leverPivots = new Transform[T.Rows * 2];
        readonly bool[] wasStruck = new bool[T.Rows * 2], wasCrossed = new bool[T.Rows * 2], wasOn = new bool[T.Rows * 2], wasPast = new bool[T.Rows * 2];
        bool hammersSeen;
        float leverLookIn;
        readonly Collider[] leverNear = new Collider[32];
        readonly HashSet<ILaunchable> seenOnLever = new HashSet<ILaunchable>();
        readonly Transform[] cranks = new Transform[T.Drums];
        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly float[] busyUntil = new float[Voices];   // when each voice's last sound ends (game time)
        int nextVoice;
        double before = double.NaN;
        bool ready;

        void Start()
        {
            MarkSand();
            MarkMachineRoom();
            MarkLoft();
            MarkTop();
            if (!Enabled) return;
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Clock tower sound " + (i + 1));
                go.transform.SetParent(transform, false);
                voices[i] = Source(go, 3f, 30f);
                voices[i].volume = 1f;
            }
            pendulum = GetComponentInChildren<TowerPendulum>(true);
            if (pendulum != null) pendulum.Struck += LensStruck;
            int found = 0;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                for (int i = 0; i < T.Drums; i++)
                    if (t.name == "CT crank " + (i + 1)) { cranks[i] = t; found++; }
            oiler = GetComponentInChildren<TowerOiler>(true);
            if (oiler != null) oiler.Struck += OilerStruck;
            bell = GetComponentInChildren<BellRing>(true);
            if (bell != null) bell.ShakenOff += BellShookOff;
            RoyalClockTowerFx.OilDripped += OilDripped;
            louvres = GetComponentInChildren<LouvreWindow>(true);
            if (louvres != null) louvres.LetGo += LouvresLetGo;
            ChimeBells.Bumped += ChimeBumped;
            RopeNet.Landed += NetLanded;
            hand = GetComponentInChildren<MinuteHand>(true);
            if (hand != null) hand.SweptOff += HandSwept;
            hammers = GetComponentInChildren<ChimeHammers>(true);
            int pivots = 0;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                for (int row = 0; row < T.Rows; row++)
                    for (int side = 0; side < 2; side++)
                        if (t.name == "CT chime lever " + (row + 1) + (side == 0 ? " west" : " east")) { leverPivots[row * 2 + side] = t; pivots++; }
            var climbClip = Clip("CtOilerClimb");
            if (climbClip != null && oiler != null)
            {
                var go = new GameObject("Clock tower sound: the oiler on his ladder");
                go.transform.SetParent(transform, false);
                oilerClimb = Source(go, 2f, 14f);
                oilerClimb.clip = climbClip;
                oilerClimb.loop = true;
            }
            CourseHitSound.Heard += OnHeard;
            ready = true;
            Debug.Log("[왕실 시계탑 소리] ① 진자" + (pendulum == null ? " (진자 없음)" : "") + " · ② 드럼 크랭크 " + found
                      + " · ③ 기름칠 견습생" + (oiler == null ? " 없음" : "") + " · 큰 종" + (bell == null ? " 없음" : "")
                      + " · ④ 덧살" + (louvres == null ? " 없음" : "") + " · 정오 망치" + (hammers == null ? " 없음" : "") + " 자루 " + pivots
                      + " · ⑤ 분침" + (hand == null ? " 없음" : ""));
        }

        // ③ The loft (C-1, C5, C6, C8): the oil store's roof, the loft stair and its head step in oak and land with the
        //    gallery's board knock; the walked frame beams too, and their sides (the faces hung from through the strike)
        //    climb with dull thumps on oak; the oiler's ladders climb with the gallery's ladder loop; a landing on the bell
        //    roof's slates is the scrape of sliding off them. Every PC marks its own copy.
        void MarkLoft()
        {
            int oak = 0, beams = 0, ladders = 0, roofs = 0;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                string n = c.name;
                if (System.Array.IndexOf(LoftOak, n) >= 0)
                {
                    Wood(c);
                    Land(c, WoodLand, WoodLandGain);
                    oak++;
                }
                else if (n.StartsWith("CT bell frame ", System.StringComparison.Ordinal) && n != "CT bell frame north beam" && n != "CT bell frame east beam")
                {
                    Wood(c);
                    Land(c, WoodLand, WoodLandGain);
                    Climb(c, BeamClimb, BeamClimbGain);
                    beams++;
                }
                else if (n.StartsWith("CT oiler's ladder ", System.StringComparison.Ordinal))
                {
                    Climb(c, LadderClimb, LadderClimbGain);
                    ladders++;
                }
                // (12-20, the list's C5 checked against the code, the user: "붙이기") the bridge porch's eaves are steep
                // slates too
                else if (n.StartsWith("CT bell roof (", System.StringComparison.Ordinal) || n.StartsWith("CT porch eave (", System.StringComparison.Ordinal))
                {
                    Land(c, RoofSlide, RoofSlideGain, 1);
                    roofs++;
                }
            }
            if (Application.isPlaying) Debug.Log($"[왕실 시계탑 소리] 종루 바닥: 참나무 {oak} · 종틀 들보 {beams} · 사다리 {ladders} · 종 지붕 · 다리 머리 처마 {roofs}");
        }

        // ④ The top (C-1, C2, C7): its walks, row beams, the louvres' bracket and the ten levers step in oak and land with
        //    the board knock (the levers all alike); the open louvres climb with slat clicks (shut, nothing holds them); the
        //    net takes a fall with its own bounce. Every PC marks its own copy.
        void MarkTop()
        {
            int oak = 0, louvre = 0, net = 0;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                string n = c.name;
                if (System.Array.IndexOf(TopOak, n) >= 0 || n.StartsWith("CT row beam ", System.StringComparison.Ordinal))
                {
                    Wood(c);
                    Land(c, WoodLand, WoodLandGain);
                    oak++;
                }
                else if (n == "CT louvres (held while open)")
                {
                    Climb(c, LouvreClimb, LouvreClimbGain);
                    louvre++;
                }
                else if (n == "CT net under the hammers") net++;
            }
            if (Application.isPlaying) Debug.Log($"[왕실 시계탑 소리] 꼭대기 바닥: 참나무 {oak} · 덧살 {louvre} · 그물 {net}");
        }

        static void Climb(Collider c, string clip, float gain)
        {
            var s = c.GetComponent<CourseSurfaceSound>();
            if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
            s.climb = clip;
            s.climbGain = gain;
        }

        // ① The pendulum pit's sand (C1): a pawn's steps there scuff in sand and its landings thump in it (PawnRushStepSfx,
        //    the knight stables' sand takes - one take for one thing). Every PC marks its own copy; nothing is sent.
        void MarkSand()
        {
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (c.name == "CT sand pit" && c.GetComponent<SandFloor>() == null) c.gameObject.AddComponent<SandFloor>();
        }

        // ② The machine room's floors (C-1, C3, C4): the oak stairs, landings, platforms and the clockmakers' floor step
        //    in wood (WoodFloor) and land with a board knock - the portrait gallery's takes, one take for one thing; the
        //    drums' backs step and land with a hollow drum boom; the bearing blocks' brass caps step with a bright tap and
        //    land with a clank (12-20: steps from the floors' own takes, CourseSurfaceSound.step). Every PC marks its own copy.
        void MarkMachineRoom()
        {
            int oak = 0, drums = 0, caps = 0;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                string n = c.name;
                if (System.Array.IndexOf(OakFloors, n) >= 0)
                {
                    Wood(c);
                    Land(c, WoodLand, WoodLandGain);
                    oak++;
                }
                else if (n.StartsWith("CT winding drum ", System.StringComparison.Ordinal) && n.EndsWith(" body", System.StringComparison.Ordinal))
                {
                    Wood(c);
                    Land(c, DrumLand, DrumLandGain);
                    Steps(c, DrumStep);
                    drums++;
                }
                else if (n.StartsWith("CT bearing block ", System.StringComparison.Ordinal))
                {
                    Land(c, BrassLand, BrassLandGain);
                    Steps(c, BrassStep);
                    caps++;
                }
            }
            if (Application.isPlaying) Debug.Log($"[왕실 시계탑 소리] 기계실 바닥: 참나무 {oak} · 드럼 {drums} · 놋쇠 받침 {caps}");
        }

        static void Wood(Collider c)
        {
            if (c.GetComponent<WoodFloor>() == null) c.gameObject.AddComponent<WoodFloor>();
        }

        static void Steps(Collider c, string clip)
        {
            var s = c.GetComponent<CourseSurfaceSound>();
            if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
            s.step = clip;
            s.stepTakes = FloorSteps;
            s.stepGain = FloorStepGain;
        }

        static void Land(Collider c, string clip, float gain, int takes = 3)
        {
            var s = c.GetComponent<CourseSurfaceSound>();
            if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
            s.land = clip;
            s.landTakes = takes;
            s.landGain = gain;
        }

        void OnDestroy()
        {
            if (pendulum != null) pendulum.Struck -= LensStruck;
            if (oiler != null) oiler.Struck -= OilerStruck;
            if (bell != null) bell.ShakenOff -= BellShookOff;
            RoyalClockTowerFx.OilDripped -= OilDripped;
            if (louvres != null) louvres.LetGo -= LouvresLetGo;
            ChimeBells.Bumped -= ChimeBumped;
            RopeNet.Landed -= NetLanded;
            if (hand != null) hand.SweptOff -= HandSwept;
            CourseHitSound.Heard -= OnHeard;
        }

        static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(Folder + name);
            clips[name] = clip;
            if (clip == null && missing.Add(name)) Debug.LogWarning("[왕실 시계탑 소리] 소리 파일이 없어 재생하지 않습니다: Resources/" + Folder + name);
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

        // A one-off at a world spot, heard `near` .. `far` metres; out of the listener's earshot it takes no voice, and a
        // new sound takes a voice that has finished (else the one that finishes first) - the stables' way.
        AudioSource Play(string name, Vector3 at, float near, float far, float gain = 1f, float pitch = 1f, bool exact = false)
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
            a.pitch = exact ? pitch : pitch * Random.Range(.97f, 1.03f);   // a note keeps its pitch
            a.volume = 1f;
            a.PlayOneShot(clip, VolumeOf(name) * gain);
            SoundTap.Say(clip, at, VolumeOf(name) * gain);   // editor only: the map online check (R1194)
            busyUntil[pick] = now + clip.length / Mathf.Max(.1f, a.pitch);
            return a;
        }

        // A spot in the tower's own frame (the builder's coordinates), in the world.
        Vector3 W(float x, float y, float z) => transform.TransformPoint(new Vector3(x, y, z));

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
                Pendulum(before, now);
                Drums(before, now);
                Oiler(before, now);
                Bell(before, now);
                Louvres(before, now);
                Hand(before, now);
            }
            OilerOnLadder(now);
            Hammers();
            if (double.IsNaN(before) || step > 0) before = now;   // a clock that stands still keeps its last time
        }

        // ②→③ The oiler's round (10.1 s): his foot set on ladder 1's head as he starts down it (0) and on ladder 2's
        //    foot as he starts up it (3.7) - a rung's creak, the can's slosh, its handle's rattle (A3).
        void Oiler(double from, double to)
        {
            if (oiler == null) return;   // (12-20, the user: "기물 연출은 안할거야 있는 거 다 빼" -> "장애물째 빼기")
            float a = (float)T.Mod(from, T.OilerLoop), b = (float)T.Mod(to, T.OilerLoop);
            if (Crossed(a, b, 0f)) Play("CtOilerLadder", W(T.LadderFaceX, B.LoftY - .3f, T.LadderZ[0]), 2f, 16f);
            if (Crossed(a, b, T.OilerAcross)) Play("CtOilerLadder", W(T.LadderFaceX, B.DeckY + .3f, T.LadderZ[1]), 2f, 16f);
        }

        // ②→③ While he is on a ladder (down ladder 1, up ladder 2) his rungs creak and his can sloshes, at him (B10).
        void OilerOnLadder(double now)
        {
            if (oilerClimb == null) return;
            int s = T.Oiler(now, out Vector3 feet);
            oilerClimb.transform.position = W(feet.x, feet.y + .9f, feet.z);
            float want = s == 0 || s == 2 ? VolumeOf("CtOilerClimb") : 0f;
            float v = Mathf.MoveTowards(oilerClimb.volume, want, VolumeOf("CtOilerClimb") * Time.deltaTime / OilerFade);
            oilerClimb.volume = v;
            if (v > 0f && !oilerClimb.isPlaying) oilerClimb.Play();
            else if (v <= 0f && oilerClimb.isPlaying) oilerClimb.Stop();
        }

        // ③ The great bell (7.5 s): the striking wheel's two notches (the second tighter - the warning: the stroke comes
        //    on the next tick) at the wheel on the east beam; the stroke and its ring at the bell, heard through the whole
        //    tower; the frame's shudder at the walked beam nearest the ear; grit from under the beams into the bell well.
        void Bell(double from, double to)
        {
            const float cycle = T.Tick * T.StrikeEvery;
            float a = (float)T.Mod(from, cycle), b = (float)T.Mod(to, cycle);
            float strike = (float)T.Mod(T.StrikeTime(0), cycle);
            float draw1 = (float)T.Mod(T.StrikeTime(0) + T.Tick - T.Step, cycle), draw2 = (float)T.Mod(draw1 + T.Tick, cycle);
            Vector3 wheel = W(-3f, 20.9f, 31f), bellAt = W(-8.5f, 18f, 31f);
            if (Crossed(a, b, (float)T.Mod(draw1 + T.HammerRise - Notch1Lead, cycle))) Play("CtHammerNotch1", wheel, 3f, 40f);
            if (Crossed(a, b, (float)T.Mod(draw2 + T.HammerRise - Notch2Lead, cycle))) Play("CtHammerNotch2", wheel, 3f, 40f);
            if (Crossed(a, b, (float)T.Mod(strike - BellLead, cycle))) Play("CtBellStrike", bellAt, 5f, 90f);
            if (Crossed(a, b, strike))
            {
                Play("CtFrameShake", NearestBeam(), 3f, 25f);
                Play("CtGritFall", W(-8.5f, 15f, 31f), 3f, 14f);
            }
        }

        // The walked frame beam's top nearest the listener (the tower's frame), in the world.
        Vector3 NearestBeam()
        {
            Vector3 ear = transform.InverseTransformPoint(SectionSoundGate.EarOr(W(-8.5f, B.BeamY, 31f)));
            Vector3 best = Vector3.zero;
            float bestD = float.MaxValue;
            foreach (var r in B.Beams)
            {
                var p = new Vector3(Mathf.Clamp(ear.x, r.x, r.y), B.BeamY, Mathf.Clamp(ear.z, r.z, r.w));
                float d = (p - ear).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return transform.TransformPoint(best);
        }

        // ③→④ The louvre window (8 s): the slats lifting open, the bell-ringer's cord pulled through its pulley as they
        //    go red (the warning: they shut 0.8 s later and let go whoever is on them), the slats slamming shut.
        void Louvres(double from, double to)
        {
            const float cycle = T.LouvreOpen + T.LouvreShut;
            float a = (float)T.Mod(from, cycle), b = (float)T.Mod(to, cycle);
            Vector3 window = W(6f, 20.2f, 18.2f);
            if (Crossed(a, b, 0f)) Play("CtLouvreOpen", window, 2f, 18f);
            if (Crossed(a, b, LouvreCordAt - CordLead)) Play("CtLouvreCord", window, 2f, 18f);
            if (Crossed(a, b, T.LouvreOpen)) Play("CtLouvreShut", window, 2f, 20f);
        }

        // ④ The noon chime hammers, from the levers' state (the same on every PC: the host's judgement, sent in the
        //    section's bytes): a lever struck - its catch slipping, its swing down, its bell's note LeverSwing later; a good
        //    lever crossed - its brass catch clicking gold. A lever taking weight creaks, and again past the trip point -
        //    each PC hears its own picture of the pawns, and all ten levers sound the same.
        void Hammers()
        {
            if (hammers == null) return;
            for (int row = 0; row < T.Rows; row++)
                for (int side = 0; side < 2; side++)
                {
                    int k = row * 2 + side;
                    bool s = hammers.Struck(row, side), c = hammers.Crossed(row, side);
                    if (hammersSeen && s && !wasStruck[k])
                    {
                        Vector3 pivot = Pivot(row, side);
                        Play("CtCatchSlip", pivot, 3f, 25f);
                        Play("CtLeverSwing", pivot, 3f, 20f);
                        StartCoroutine(Chime(row, side));
                    }
                    if (hammersSeen && c && !wasCrossed[k]) Play("CtCatchGold", Pivot(row, side), 2f, 14f);
                    wasStruck[k] = s;
                    wasCrossed[k] = c;
                }
            hammersSeen = true;
            leverLookIn -= Time.deltaTime;
            if (leverLookIn > 0f) return;
            leverLookIn = LeverLook;
            Vector3 middle = W(0f, B.TopY, T.RowStart(2));
            if ((SectionSoundGate.EarOr(middle) - middle).sqrMagnitude > LeverEar * LeverEar) return;
            for (int row = 0; row < T.Rows; row++)
                for (int side = 0; side < 2; side++)
                {
                    int k = row * 2 + side;
                    float z0 = T.RowStart(row);
                    bool on = OnLever(side, z0, z0 + T.LeverL), past = on && OnLever(side, z0 + T.LeverTrip, z0 + T.LeverL);
                    if ((on && !wasOn[k]) || (past && !wasPast[k])) Play("CtLeverCreak", W(T.LeverX[side], B.TopY, z0 + T.LeverL * .5f), 2f, 12f);
                    wasOn[k] = on;
                    wasPast[k] = past;
                }
        }

        System.Collections.IEnumerator Chime(int row, int side)
        {
            yield return new WaitForSeconds(T.LeverSwing);
            Play("CtChime", W(T.LeverX[side], 19.75f, 27.1f + 6f * row), 5f, 70f, 1f, ChimePitch(row), true);
        }

        static float ChimePitch(int row) => Mathf.Pow(2f, ChimeSteps[Mathf.Clamp(row, 0, ChimeSteps.Length - 1)] / 12f);

        // ④ A bell someone came against (ChimeBells, this PC's own picture): its own note, soft - a brush, not a blow.
        void ChimeBumped(int row, int side, Vector3 at, float strength) =>
            Play("CtChime", at, 2f, 30f, ChimeBumpGain * strength, ChimePitch(row), true);

        // a fall into the net (RopeNet): one of the three takes, softer for a slow one
        void NetLanded(Vector3 at, float speed) =>
            Play("CtNetLand" + Random.Range(0, 3), at, NetLandNear, NetLandFar, Mathf.Clamp(speed / NetLandSoft, .45f, 1f));

        Vector3 Pivot(int row, int side)
        {
            var p = leverPivots[row * 2 + side];
            return p != null ? p.position : W(T.LeverX[side], B.TopY, T.RowStart(row));
        }

        // Whether someone (a pawn or a bot, as this PC draws it) has its feet on a lever between z0 and z1 - the levers'
        // own test (ChimeHammers), looked at on this PC for the sound alone.
        bool OnLever(int side, float z0, float z1)
        {
            float x = T.LeverX[side], top = B.TopY;
            Vector3 centre = new Vector3(x, top + .9f, (z0 + z1) * .5f), half = new Vector3(T.LeverW * .5f + .1f, 1.1f, (z1 - z0) * .5f + .2f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, leverNear, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            seenOnLever.Clear();
            for (int i = 0; i < n; i++)
            {
                var one = leverNear[i].GetComponentInParent<ILaunchable>();
                if (one == null || !seenOnLever.Add(one)) continue;
                Vector3 local = transform.InverseTransformPoint(one.LaunchFrom);
                if (local.z < z0 || local.z > z1 || Mathf.Abs(local.x - x) > T.LeverW * .5f + .1f) continue;
                if (local.y < top - .3f || local.y > top + .6f) continue;
                return true;
            }
            return false;
        }

        // ⑤ The minute hand (one numeral a tick, down the dial's west half): the gear train behind the dial catches its
        //    warning HandWarn before a tick that brings the hand down onto a numeral ledge (XII .. V; the spade goes red
        //    then), at the hand's arbor; every tick its heavy landing at the spade's new numeral as the Step ends; on a
        //    ledge, the spade's scrape across it from HandSweepAt (when it sweeps whoever stands there).
        void Hand(double from, double to)
        {
            if (hand == null) return;
            float a = T.InTick(from), b = T.InTick(to);
            if (Crossed(a, b, Wrap(T.Tick - T.HandWarn - HandWarnLead)))
            {
                int next = (T.HandAt(to + HandWarnLead + T.HandWarn + .01) % 12 + 12) % 12;
                if (next < T.Ledges) Play("CtHandWarn", W(0f, T.DialY, B.DialZ0 + .3f), 4f, 40f);
            }
            if (Crossed(a, b, Wrap(T.Step - HandStepLead)))
                Play("CtHandStep", Spade(T.HandAt(to + HandStepLead - T.Step + .01)), 5f, 50f);
            if (Crossed(a, b, Wrap(T.HandSweepAt - ScrapeLead)))
            {
                int k = T.HandAt(to + ScrapeLead - T.HandSweepAt + .01);
                if (k < T.Ledges) Play("CtSpadeScrape", Spade(k), 3f, 30f);
            }
        }

        static float Wrap(float t) => (float)T.Mod(t, T.Tick);

        // The spade's spot on numeral k: over its ledge (or where a ledge would be), in the world.
        Vector3 Spade(int k)
        {
            Vector2 n = T.Numeral(k);
            return W(n.x, n.y + .5f, (B.DialZ0 + B.LedgeZ1) * .5f);
        }

        // ⑤ A pawn the minute hand swept off its ledge (on the PC that judged it).
        void HandSwept(ImportedObstacleActor actor)
        {
            if (actor != null && actor.gameObject != null) CourseHitSound.Hit(actor.gameObject.transform, HitHand, actor.Position, 1f);
        }

        // ③→④ A pawn the shutting louvres let go (on the PC that judged it).
        void LouvresLetGo(ImportedObstacleActor actor)
        {
            if (actor != null && actor.gameObject != null) CourseHitSound.Hit(actor.gameObject.transform, HitLouvre, actor.Position, 1f);
        }

        // ②→③ An oil drop reaching the floor (this PC's own drops, where it drew them).
        void OilDripped(Vector3 at)
        {
            if (ready) Play("CtOilDrip", at, 1f, 5f, 1f, Random.Range(.9f, 1.1f));
        }

        // ① The tick and the tock (the escapement's wheel, over the pit), the lens's whoosh and its draught over the sand
        //    (early, so they swell into the tick), the pivot's creak at each end.
        void Pendulum(double from, double to)
        {
            const float cycle = 2f * T.Tick;
            float a = (float)T.Mod(from, cycle), b = (float)T.Mod(to, cycle);
            Vector3 escapement = W(4f, 9.7f, T.PivotZ), bottom = W(T.PivotX, T.PivotY - T.Rod, T.PivotZ);
            if (Crossed(a, b, TickAt)) Play("CtTick", escapement, 3f, 60f);
            if (Crossed(a, b, TockAt)) Play("CtTock", escapement, 3f, 60f);
            foreach (float at in new[] { TickAt, TockAt })
            {
                if (Crossed(a, b, (float)T.Mod(at - SwooshLead, cycle))) Play("CtLensSwoosh", bottom, 3f, 22f);
                if (Crossed(a, b, (float)T.Mod(at + DraughtLag - DraughtLead, cycle)))
                    Play("CtSandDraught", W(T.PivotX, B.SandY + .2f, T.PivotZ), 2f, 12f, 1f, Random.Range(.94f, 1.06f));
            }
            foreach (float at in EndsAt)
                if (Crossed(a, b, at)) Play("CtSuspensionCreak", W(T.PivotX, T.PivotY + .3f, T.PivotZ), 2f, 10f);
        }

        // ② Each drum on its own 6 s cycle (the three 2 s apart): the crank gripped at its handle, the wind at the drum's
        //    middle and the weight's rise in the shaft under its rope, the let-go at the crank, the weight let down at the
        //    clock barrel; a tick in the rest jolts the drum back a tooth (DrumSide's Jolt).
        void Drums(double from, double to)
        {
            const float cycle = T.Wind + T.Rest;
            bool ticked = T.TickOf(from) != T.TickOf(to);
            double tickTime = T.TickOf(to) * (double)T.Tick;
            for (int i = 0; i < T.Drums; i++)
            {
                float a = (float)T.Mod(from - T.WindAt[i], cycle), b = (float)T.Mod(to - T.WindAt[i], cycle);
                Vector3 crank = cranks[i] != null ? cranks[i].position : W(T.DrumX + 5f, T.DrumY, T.CrankZ(i));
                Vector3 drum = W(T.DrumX, T.DrumY, T.DrumMid(i));
                if (Crossed(a, b, GripAt)) Play("CtCrankGrip", crank, 3f, 20f);
                if (Crossed(a, b, WindStart))
                {
                    Play("CtDrumWind", drum, 3f, 20f);
                    Play("CtWeightRise", W(T.SheaveX, T.WeightY + T.WeightRise * .5f, T.RopeZ(i)), 3f, 16f);
                }
                if (Crossed(a, b, StopAt)) Play("CtDrumStop", crank, 3f, 18f);
                if (Crossed(a, b, WindEnd)) Play("CtWeightLower", W(T.ClockX, T.ClockY, T.ClockBeamZ(i)), 3f, 14f);
                if (ticked && !T.DrumWinding(i, tickTime + .01)) Play("CtDrumJolt", drum, 3f, 18f, 1f, Random.Range(.95f, 1.05f));
            }
        }

        // ① A pawn the lens knocked away (on the PC that gave it): sent on, so every PC hears it.
        void LensStruck(ImportedObstacleActor actor)
        {
            if (actor == null || actor.gameObject == null) return;
            CourseHitSound.Hit(actor.gameObject.transform, HitLens, actor.Position, 1f);
        }

        // ②→③ A pawn the oiler knocked off his ladder; ③ one the ringing frame shook off a beam (on the PC that judged it).
        void OilerStruck(ImportedObstacleActor actor)
        {
            if (actor != null && actor.gameObject != null) CourseHitSound.Hit(actor.gameObject.transform, HitOiler, actor.Position, 1f);
        }

        void BellShookOff(ImportedObstacleActor actor)
        {
            if (actor != null && actor.gameObject != null) CourseHitSound.Hit(actor.gameObject.transform, HitShaken, actor.Position, 1f);
        }

        // A course hit raised here (at once on the PC that gave it, on each client as it draws it).
        void OnHeard(int kind, Vector3 at, float strength)
        {
            if (!ready) return;
            if (kind == HitLens) Play("CtLensHit", at, 3f, 24f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitOiler) Play("CtOilerKnock", at, 2f, 18f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitShaken) Play("CtShakenOff", at, 3f, 24f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitLouvre) Play("CtLouvreDrop", at, 2f, 16f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitHand) Play("CtHandSwept", at, 3f, 30f, Mathf.Lerp(.7f, 1f, strength));
        }
    }
}
