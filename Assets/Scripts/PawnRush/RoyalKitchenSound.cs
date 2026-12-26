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
    //   ②→③ pump handle (12-20) its 4.4 s (RoyalKitchenTimes.PumpRaise): hauled up with a long iron creak and the
    //                          rope drum (B16) while the spout pours into the sink and trails off (B17), its clang on the
    //                          top stop (B18), swung back down lighter (B20) and its clunk on the bottom stop with the
    //                          water sinking in the pipe (A5, the warning - the ring can be caught now). A pawn taking hold
    //                          of the ring: the ring clanking on its straps (B21); one thrown off at the top: a whoosh
    //                          (B19) - each judged on one PC and sent on as a course hit, every PC.
    //   ③ choppers (12-20)     each of the four knives' 3.6 s (RoyalKitchenTimes.Knife): its four strokes through the
    //                          leek onto the blocks (B22, four takes turned so they read as one 'thock-thock-thock-thock'),
    //                          the knife lifted (B23), the rings swept into the bowl (B24) and the blade's ring as it comes
    //                          back down to its start (A6, the warning). A pawn a stroke grazes, one it wedges, one shaken
    //                          off at the top (B25 - B27) - every PC. The worktable's chopping blocks step in wood and land
    //                          with a thick board's thock (C2).
    //   ③→④ carried boards     each board's 11.2 s (RoyalKitchenTimes.Board): the grip as the chopper's hands go red (A7),
    //   (12-20)                the lift, the creak and hot air over the ash pit (moved with the board), the rise to the rim,
    //                          the leeks slid into the stock pot with their splash, the board set down again (B28 - B34);
    //                          a pawn falling into a pot plops in (B33, every PC sees the fall). The boards step in wood
    //                          and land with the thick board's thock (C2).
    //   ④ pans (12-20)         each pan's 4.8 s (RoyalKitchenTimes.Pan): its oil swelling to a spitting sizzle with the
    //                          pan rattling as its fire grows (A8, the warning - 1.7 s, ending as it flicks), the flick with
    //                          its oil splash and steam (B35), set back down (B36), a low sizzle while it rests (B38, a loop
    //                          each); the saucier's small pan on the beat (B39). A pawn the flick tosses: oil hiss and
    //                          whoosh (B37, judged on one PC, sent on). The range's front strip and the pans step and land
    //                          on riveted iron plate (C-1 IronFloor, C1).
    //   ⑤ loose roasts (12-20) no warning, so the answer does not leak: until someone stands on a roast's middle, the two
    //                          roasts of a rack sound the same. As a roast turns (LooseRoasts.Turns grew - every PC has
    //                          it): its spit squeals round with a heavy whump (B40) and the hearth's fire flares under it
    //                          (B42, the effect's Flare); a pawn thrown off whooshes (B41, judged on one PC, sent on); a
    //                          good roast crossed the first time sizzles once as it is basted (B43). Both roasts' backs
    //                          step and land on crisp greasy skin alike (C-1 RoastFloor, C3).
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
            // ②→③ (12-20)
            { "RkPumpLow", 1f }, { "RkPumpUp", 1f }, { "RkPumpSpout", .642f }, { "RkPumpTop", 1f }, { "RkPumpThrow", 1f },
            { "RkPumpDown", .768f }, { "RkRingStrap", .645f },
            // ③ (12-20)
            { "RkKnifeRing", 1f }, { "RkChop0", 1f }, { "RkChop1", 1f }, { "RkChop2", 1f }, { "RkChop3", .903f },
            { "RkKnifeLift", .328f }, { "RkLeekSweep", .37f }, { "RkKnifeGraze", 1f }, { "RkKnifeWedge", 1f }, { "RkKnifeShake", .53f },
            // ③→④ (12-20)
            { "RkBoardGrip", 1f }, { "RkBoardLift", 1f }, { "RkBoardCarry", .149f }, { "RkBoardRise", 1f }, { "RkBoardTip", 1f },
            { "RkSoupSplash", 1f }, { "RkPotFall", 1f }, { "RkBoardSetDown", .934f },
            // B44 - B46 (12-20)
            { "RkAshPitFall", 1f }, { "RkBurnerFall", 1f }, { "RkSmokeFall", .822f },
            // ④ (12-20)
            { "RkPanBuild", 1f }, { "RkPanFlick", 1f }, { "RkPanLand", 1f }, { "RkPanToss", 1f }, { "RkPanSimmer", 1f },
            { "RkSaucierPan", .563f },
            // ⑤ (12-20)
            { "RkRoastSwing", 1f }, { "RkRoastThrow", .552f }, { "RkFireFlare", .613f }, { "RkRoastBaste", .584f },
        };

        // The kitchen's kinds of course hit (CourseHitSound's `kind`, sent as a byte; the yard uses 0 - 2, the vault 40 - 47,
        // the stables 60 - 65, the portrait gallery 70 - 72, the clock tower 80 - 84). 12-20: the kitchen's were 80 - 82 as
        // well, the clock tower's - moved to 90 on, so no two places' sounds share a kind.
        public const int HitPlateRoll = 90, HitPlatePush = 91, HitBrush = 92, HitPumpThrow = 93, HitRingStrap = 94,
                         HitKnifeGraze = 95, HitKnifeWedge = 96, HitKnifeShake = 97, HitPanToss = 98, HitRoastThrow = 99;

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
        PumpHandle pump;
        Transform spout;
        ChopperKnife[] knives = new ChopperKnife[0];
        CarryBoard[] boards = new CarryBoard[0];
        AudioSource[] carrying = new AudioSource[0];   // each board's creak over the ash pit, moved with it
        FlipPan[] pans = new FlipPan[0];
        AudioSource[] simmers = new AudioSource[0];    // each pan's low sizzle while it rests
        float[] simmerLevel = new float[0];
        Transform saucier;
        LooseRoasts roasts;
        int roastsPut;                      // LooseRoasts.PutAsTheyStand as last seen
        int[] roastTurns = new int[0];      // each roast's turns as last heard ([gap * 2 + lane])
        bool[] roastCrossed = new bool[0];
        Transform kitchen;   // the kitchen's frame (floor 0), where the leek bowls are
        readonly List<float> knifeEar = new List<float>();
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
            {
                if (t.name == "RK crank wheel" && crankWheel == null) crankWheel = t;
                if (t.name == "RK pump spout" && spout == null) spout = t;
            }
            kitchen = transform.Find(B.KitchenName) ?? transform;
            knives = GetComponentsInChildren<ChopperKnife>(true);
            foreach (var k in knives) k.Struck += Knifed;
            boards = GetComponentsInChildren<CarryBoard>(true);
            carrying = new AudioSource[boards.Length];
            for (int b = 0; b < boards.Length; b++)
            {
                var go = new GameObject("Kitchen board carry " + (b + 1));
                go.transform.SetParent(transform, false);
                carrying[b] = Source(go, 2f, 16f);
                carrying[b].volume = 1f;
            }
            KillVolume.Entered += Fell;
            pans = GetComponentsInChildren<FlipPan>(true);
            simmers = new AudioSource[pans.Length];
            simmerLevel = new float[pans.Length];
            for (int p = 0; p < pans.Length; p++)
            {
                pans[p].Flung += PanFlung;
                simmers[p] = Loop("RkPanSimmer", pans[p].transform.position + Vector3.up * .3f, 10 + p, 2f, 14f);
            }
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "RK saucier") { saucier = t; break; }
            pump = GetComponentInChildren<PumpHandle>(true);
            if (pump != null)
            {
                pump.Gripped += RingTaken;
                pump.Threw += PumpThrew;
            }
            roasts = GetComponentInChildren<LooseRoasts>(true);
            if (roasts != null)
            {
                roasts.Flung += RoastFlung;
                roastTurns = new int[roasts.Gaps * 2];
                roastCrossed = new bool[roasts.Gaps * 2];
                HearRoasts(false);   // as they are now: nothing to hear (the panel first seen says nothing)
            }
            drumLoops = new AudioSource[drums.Length];
            for (int i = 0; i < drums.Length; i++) drumLoops[i] = Loop("RkDrumRoll", drums[i].transform.position, i, 2f, 20f);
            if (crankWheel != null) gearLoop = Loop("RkCrankGear", crankWheel.position, drums.Length, 3f, 25f);
            ready = true;
            Debug.Log($"[왕궁 주방 소리] 접시 꽂이 {(racks != null ? racks.Count : 0)}칸 · 통 {drums.Length} · 솔 {brushes.Length} · 크랭크 {(crankWheel != null ? 1 : 0)} · 펌프 {(pump != null ? 1 : 0)} · 칼 {knives.Length} · 나르는 도마 {boards.Length} · 팬 {pans.Length} · 소스 담당 {(saucier != null ? 1 : 0)}");
        }

        void OnDestroy()
        {
            foreach (var k in knives) if (k != null) k.Struck -= Knifed;
            KillVolume.Entered -= Fell;
            foreach (var p in pans) if (p != null) p.Flung -= PanFlung;
            if (roasts != null) roasts.Flung -= RoastFlung;
            if (pump != null)
            {
                pump.Gripped -= RingTaken;
                pump.Threw -= PumpThrew;
            }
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
        const string Worktable = "RK worktable (its front not held)", BoardLand = Folder + "RkBoardLand";
        const float BoardLandGain = 1f;
        const int BoardLands = 3, ChopTakes = 4;
        const string RangeTop = "RK range (its front hot, not held)", IronStep = Folder + "RkIronStep", IronLand = Folder + "RkIronLand";
        const float IronStepGain = .5f, IronLandGain = 1f;
        const int IronSteps = 6, IronLands = 3;
        const string RoastStep = Folder + "RkRoastStep", RoastLand = Folder + "RkRoastLand";
        const float RoastStepGain = .5f, RoastLandGain = .66f;
        const int RoastSteps = 4, RoastLands = 3;   // 12-20 ("고기 밟았을 떄 풀 소리가 나"): the landing takes' heads
        const string CopperStep = Folder + "RkCopperStep", CopperLand = Folder + "RkCopperLand", PipeClimb = Folder + "RkClimbPipe";
        const float CopperStepGain = .5f, CopperLandGain = .63f, PipeClimbGain = 1f;
        const int CopperSteps = 6, CopperLands = 3;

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
            // ③ (12-20): the worktable's top is end-grain oak chopping blocks (rk_k2_worktable.py chopping_board) - wood
            // steps, and a landing on it (the pump throws its riders there) a thick board's thock (C2: RkBoardLand0 - 2).
            int board = 0;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c.name != Worktable && (c.name != "RK board" || c.GetComponentInParent<CarryBoard>() == null)) continue;   // ③→④ the carried boards too
                if (c.GetComponent<WoodFloor>() == null) c.gameObject.AddComponent<WoodFloor>();
                var s = c.GetComponent<CourseSurfaceSound>();
                if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
                s.land = BoardLand;
                s.landTakes = BoardLands;
                s.landGain = BoardLandGain;
                board++;
            }
            // ④ (12-20): the range's front strip is riveted iron plate (rk_k2_range.py) and the pans are iron - their own
            // steps and landings (C-1 IronFloor, C1: RkIronStep0 - 5, RkIronLand0 - 2), as the drums' insides.
            int iron = 0;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger || (!c.name.StartsWith(RangeTop, StringComparison.Ordinal) && c.GetComponentInParent<FlipPan>() == null)) continue;
                var s = c.GetComponent<CourseSurfaceSound>();
                if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
                s.step = IronStep;
                s.stepTakes = IronSteps;
                s.stepGain = IronStepGain;
                s.land = IronLand;
                s.landTakes = IronLands;
                s.landGain = IronLandGain;
                iron++;
            }
            // ⑤ (12-20): the roasts' backs are crisp greasy skin - both roasts of a rack alike, so a step tells nothing
            // (C-1 RoastFloor, C3: RkRoastStep0 - 3, RkRoastLand0 - 2).
            int roast = 0;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger || c.name != "RK roast" || c.GetComponentInParent<LooseRoasts>() == null) continue;
                var s = c.GetComponent<CourseSurfaceSound>();
                if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
                s.step = RoastStep;
                s.stepTakes = RoastSteps;
                s.stepGain = RoastStepGain;
                s.land = RoastLand;
                s.landTakes = RoastLands;
                s.landGain = RoastLandGain;
                roast++;
            }
            // C (12-20): the firewood stair is split logs (rk_k2_firewood.py) - wood steps and the dresser's board landing;
            // the pot stair is upturned copper pots (rk_k3_serving.py pot_stair) - their own hollow steps and landings (C-1
            // CopperFloor: RkCopperStep0 - 5, RkCopperLand0 - 2); the riser pipe is climbed on iron (C5: RkClimbPipe).
            int copper = 0, pipe = 0;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                if (c.name.StartsWith("RK firewood step ", StringComparison.Ordinal))
                {
                    if (c.GetComponent<WoodFloor>() == null) c.gameObject.AddComponent<WoodFloor>();
                    var w = c.GetComponent<CourseSurfaceSound>();
                    if (w == null) w = c.gameObject.AddComponent<CourseSurfaceSound>();
                    w.land = GallerySfx + "PgWoodLand";
                    w.landTakes = 3;
                    w.landGain = GalleryWoodLand;
                    wood++;
                    continue;
                }
                bool pot = c.name.StartsWith("RK pot stair step ", StringComparison.Ordinal), riser = c.name == "RK riser pipe (held)";
                if (!pot && !riser) continue;
                var s = c.GetComponent<CourseSurfaceSound>();
                if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
                if (riser)
                {
                    s.climb = PipeClimb;
                    s.climbGain = PipeClimbGain;
                    pipe++;
                    continue;
                }
                s.step = CopperStep;
                s.stepTakes = CopperSteps;
                s.stepGain = CopperStepGain;
                s.land = CopperLand;
                s.landTakes = CopperLands;
                s.landGain = CopperLandGain;
                copper++;
            }
            if (Application.isPlaying) Debug.Log($"[왕궁 주방 소리] 나무 바닥(그릇장 단 · 굴림대 · 땔감) {wood} · 통 속 {barrel} · 작업대 도마 · 나르는 도마 {board} · 쇠판(화구 띠 · 팬) {iron} · 통구이 등 {roast} · 구리 냄비 계단 {copper} · 물관 {pipe}");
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
            SoundTap.Say(clip, at, VolumeOf(name) * gain);   // editor only: the map online check (R1194), near or far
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
                Pump(before, now);
                Knives(before, now);
                Boards(before, now);
                Pans(before, now);
            }
            Rolling(now);
            Simmer(now);
            HearRoasts(true);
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

        // ④ Each pan's 4.8 s from its turn (TossOrder): its fire swells over the 1.2 s before the warning and on through it
        //   (RoyalKitchenFx's PanBuild), and the oil's sizzle swells with it (A8, 1.7 s, from 3.6 s - its peak as the pan
        //   flicks at 0.5 s); the flick (B35, 0.5 s) and the pan set back down (B36, 1.2 s). The saucier tosses his own pan
        //   on the same 1.6 s beat (B39, at 0.62 s of it, rk_k3_cook_roles.saucier).
        void Pans(double from, double to)
        {
            float c = T.PanCycle, build = c - 1.2f, flick = T.TossWarn, down = T.TossWarn + T.Toss;
            foreach (var p in pans)
            {
                if (p == null) continue;
                int i = p.Index;
                double start = Array.IndexOf(T.TossOrder, i) * T.TossEvery;
                float u0 = (float)T.Mod(from - start, c), u1 = (float)T.Mod(to - start, c);
                Vector3 pan = p.transform.position + Vector3.up * .3f;
                if (Crossed(u0, u1, build, c)) Play("RkPanBuild", pan, 3f, 24f);    // A8
                if (Crossed(u0, u1, flick, c)) Play("RkPanFlick", pan, 3f, 30f);    // B35
                if (Crossed(u0, u1, down, c)) Play("RkPanLand", pan, 3f, 20f);      // B36
            }
            if (saucier != null && Crossed((float)T.Mod(from, T.TossEvery), (float)T.Mod(to, T.TossEvery), .62f, T.TossEvery))
                Play("RkSaucierPan", saucier.position + Vector3.up * 1.2f, 3f, 14f);   // B39
        }

        // B38: each pan's low sizzle while it rests (1.2 s after its warning until its fire starts to swell), faded in and out.
        void Simmer(double now)
        {
            float c = T.PanCycle, from = T.TossWarn + T.Toss, until = c - 1.2f;
            for (int p = 0; p < pans.Length; p++)
            {
                var a = simmers[p];
                if (a == null || pans[p] == null) continue;
                float u = (float)T.Mod(now - Array.IndexOf(T.TossOrder, pans[p].Index) * T.TossEvery, c);
                simmerLevel[p] = Mathf.MoveTowards(simmerLevel[p], u >= from && u < until ? 1f : 0f, Time.deltaTime / .3f);
                a.volume = VolumeOf("RkPanSimmer") * simmerLevel[p];
            }
        }

        // ④ A pawn a pan's flick tossed - on the judging PC: sent on.
        void PanFlung(Component who, Vector3 at)
        {
            if (who == null) return;
            CourseHitSound.Hit(who.transform, HitPanToss, at, 1f);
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

        // ②→③ The pump's 4.4 s (RoyalKitchenTimes.PumpRaise): up 0 - 2.0, at the top 2.0 - 2.6, down 2.6 - 3.6, low
        //   3.6 - 4.4. The creaks at the axle (the handle's pivot), the clangs half way along the handle where it meets its
        //   stops, the water at the spout.
        void Pump(double from, double to)
        {
            if (pump == null) return;
            float c = T.PumpCycle;
            float u0 = (float)T.Mod(from, c), u1 = (float)T.Mod(to, c);
            Vector3 axle = pump.transform.position;
            Vector3 handle = pump.transform.TransformPoint(new Vector3(0f, 0f, T.HandleL * .5f));
            Vector3 water = spout != null ? spout.position : axle;
            float top = T.PumpLift, down = top + T.PumpTop, low = down + T.PumpDown;
            if (Crossed(u0, u1, 0f, c))
            {
                Play("RkPumpUp", axle, 3f, 25f);          // B16
                Play("RkPumpSpout", water, 2f, 18f);      // B17
            }
            if (Crossed(u0, u1, top, c)) Play("RkPumpTop", handle, 3f, 28f);    // B18
            if (Crossed(u0, u1, down, c)) Play("RkPumpDown", axle, 3f, 20f);    // B20
            if (Crossed(u0, u1, low, c)) Play("RkPumpLow", handle, 3f, 18f);    // A5
        }

        // ③ Each chopper's 3.6 s from its ChopAt: four strokes 0.45 s apart (each lands 0.06 s in, B22), the knife lifted
        //   (B23) as the pause begins and the rings swept into the bowl (B24), and the blade's ring as it comes down to its
        //   start in the pause's last part (A6, with the glint: from 0.6 of the pause). The four knives' strokes overlap
        //   (0.9 s apart): only the two nearest the ear chop at full level, the others 6 dB down.
        void Knives(double from, double to)
        {
            if (knives.Length == 0) return;
            Vector3 ear = SectionSoundGate.EarOr(transform.position);
            knifeEar.Clear();
            foreach (var k in knives) knifeEar.Add(k != null ? (k.transform.position - ear).sqrMagnitude : float.MaxValue);
            float c = T.ChopCycle, ring = T.ChopBusy + .6f * T.ChopPause;
            foreach (var k in knives)
            {
                if (k == null) continue;
                int i = k.Index;
                float u0 = (float)T.Mod(from - T.ChopAt[i], c), u1 = (float)T.Mod(to - T.ChopAt[i], c);
                Vector3 blade = k.transform.TransformPoint(new Vector3(0f, .2f, 0f));
                int nearer = 0;
                float mine = (k.transform.position - ear).sqrMagnitude;
                foreach (float d in knifeEar) if (d < mine) nearer++;
                float gain = nearer < 2 ? 1f : .5f;
                for (int s = 0; s < T.ChopN; s++)
                    if (Crossed(u0, u1, s * T.ChopEvery + T.ChopFall, c))
                        Play("RkChop" + ((s + i) % ChopTakes), blade, 3f, 30f, gain);                   // B22
                if (Crossed(u0, u1, T.ChopBusy, c)) Play("RkKnifeLift", blade, 3f, 14f);                // B23
                if (Crossed(u0, u1, T.ChopBusy + .1f, c))
                {
                    Vector3 b = kitchen.InverseTransformPoint(k.transform.position);
                    Vector3 bowl = kitchen.TransformPoint(new Vector3(b.x, B.TableY + B.BowlH, (B.BowlZ0 + B.TableZ1) * .5f));
                    Play("RkLeekSweep", bowl, 3f, 14f);                                                // B24
                }
                if (Crossed(u0, u1, ring, c)) Play("RkKnifeRing", blade, 3f, 22f);                     // A6
            }
        }

        // ③→④ Each carried board's 11.2 s from its BoardAt (RoyalKitchenTimes.Board): the chopper gripping its end as his
        //   hands go red (A7, 1.4 s - lifted 0.6 s later), the lift with the leeks (B28, 2.0 s), the creak and the embers'
        //   hot air while it crosses the ash pit (B29, 3.0 - 6.2 s, its voice moved with the board), raised to the pot's
        //   rim (B30, 7.2 s), the leeks slid off with the knife (B31) and splashing into the stock pot (B32) at 8.0 s, and
        //   the board set down on its rest (B34, 11.2 s = 0).
        void Boards(double from, double to)
        {
            float c = T.BoardCycle;
            float lift = T.BoardSpans[0], carry = lift + T.BoardSpans[1], over = carry + T.BoardSpans[2];
            float rise = over + T.BoardSpans[3], tip = rise + T.BoardSpans[4];
            for (int b = 0; b < boards.Length; b++)
            {
                var board = boards[b];
                if (board == null) continue;
                int i = board.Index;
                var frame = board.transform.parent;
                float u0 = (float)T.Mod(from - T.BoardAt[i], c), u1 = (float)T.Mod(to - T.BoardAt[i], c);
                Vector3 at = frame.TransformPoint(board.At(to) + new Vector3(0f, T.BoardThick, 0f));
                Vector2 pot = T.Pots[i];
                if (Crossed(u0, u1, lift - .6f, c)) Play("RkBoardGrip", at, 3f, 20f);                    // A7
                if (Crossed(u0, u1, lift, c)) Play("RkBoardLift", at, 3f, 20f);                          // B28
                var a = b < carrying.Length ? carrying[b] : null;                                       // B29
                if (a != null)
                {
                    a.transform.position = at;
                    if (Crossed(u0, u1, carry, c) && (SectionSoundGate.EarOr(at) - at).sqrMagnitude < 16f * 16f)
                    {
                        var clip = Clip("RkBoardCarry");
                        if (clip != null)
                        {
                            a.pitch = UnityEngine.Random.Range(.97f, 1.03f);
                            a.PlayOneShot(clip, VolumeOf("RkBoardCarry"));
                            SoundTap.Say(clip, at, VolumeOf("RkBoardCarry"));   // editor only: the map online check (R1194)
                        }
                    }
                }
                if (Crossed(u0, u1, rise, c)) Play("RkBoardRise", at, 3f, 22f);                          // B30
                if (Crossed(u0, u1, tip, c))
                {
                    Play("RkBoardTip", frame.TransformPoint(new Vector3(pot.x - T.PotR, T.PotRim, pot.y)), 3f, 22f);   // B31
                    Play("RkSoupSplash", frame.TransformPoint(new Vector3(pot.x, T.PotRim - .7f, pot.y)), 4f, 30f);   // B32
                }
                if (Crossed(u0, u1, 0f, c))
                    Play("RkBoardSetDown", frame.TransformPoint(new Vector3(T.BoardX, B.TableY, T.BoardZ[i])), 3f, 18f);   // B34
            }
        }

        // ③→④ A pawn falling into a stock pot (its 1.5 s box): a deep plop and the steam's hiss (B33). Every PC sees the
        //   fall itself (as the vault's falls), so nothing is sent.
        // B44 - B46 (12-20): the same for the ash pit (ash and embers), the burners behind the strip (a flame's whoosh and a
        //   sizzle) and the smoke over the hearth's fire with the boxes in front of the spit racks (a muffled whoomph).
        //   The cooks' floor and the deep box stay the shared fall's.
        void Fell(ICharacterDriver driver, KillVolume volume)
        {
            if (!ready || volume == null || driver == null || !volume.transform.IsChildOf(transform)) return;
            string n = volume.name, clip;
            float far;
            if (n.StartsWith("RK stock pot", StringComparison.Ordinal)) { clip = "RkPotFall"; far = 24f; }
            else if (n.StartsWith("RK ash pit", StringComparison.Ordinal)) { clip = "RkAshPitFall"; far = 24f; }
            else if (n.StartsWith("RK burners", StringComparison.Ordinal)) { clip = "RkBurnerFall"; far = 20f; }
            else if (n.StartsWith("RK smoke", StringComparison.Ordinal) || n.StartsWith("RK in front of spit rack", StringComparison.Ordinal))
            { clip = "RkSmokeFall"; far = 22f; }
            else return;
            var hips = driver.FollowTarget;
            Vector3 at = hips != null ? hips.position : volume.transform.position;
            Play(clip, at, 3f, far);
        }

        // ⑤ The roasts as every PC has them (LooseRoasts' 4 bytes): a roast whose turns grew swings round now (its first
        //   half turn or a later whole one - the same sound) with the hearth's fire flaring under it, as the effect's Flare;
        //   a good roast crossed the first time is basted. A new round clears them (fewer turns): nothing to hear. Nothing
        //   here differs between the two roasts of a rack before one turns.
        void HearRoasts(bool sound)
        {
            if (roasts == null) return;
            Transform frame = roasts.transform;
            if (roasts.PutAsTheyStand != roastsPut) { roastsPut = roasts.PutAsTheyStand; sound = false; }   // (a late PC's first word)
            for (int g = 0; g < roasts.Gaps; g++)
                for (int l = 0; l < 2; l++)
                {
                    int k = g * 2 + l, n = roasts.Turns(g, l);
                    bool crossed = roasts.Crossed(g, l);
                    if (sound && n > roastTurns[k])
                    {
                        float x = T.RoastX(g), z = T.RoastLaneZ[l];
                        Play("RkRoastSwing", frame.TransformPoint(new Vector3(x, T.SpitY, z)), 4f, 40f);        // B40
                        Play("RkFireFlare", frame.TransformPoint(new Vector3(x, 2f, z)), 4f, 40f);              // B42
                    }
                    if (sound && crossed && !roastCrossed[k])
                        Play("RkRoastBaste", frame.TransformPoint(new Vector3(T.RoastX(g) - T.RoastL * .5f + T.RoastEnd * .5f, T.RoastTop, T.RoastLaneZ[l])), 3f, 18f);   // B43
                    roastTurns[k] = n;
                    roastCrossed[k] = crossed;
                }
        }

        // ⑤ A pawn thrown off a turning roast (on the PC that judged it): sent on, so every PC hears it (B41).
        void RoastFlung(Component who, Vector3 at)
        {
            if (who == null) return;
            CourseHitSound.Hit(who.transform, HitRoastThrow, at, 1f);
        }

        // ③ A pawn a stroke grazed (0) or wedged (1), one shaken off the knife (2) - on the judging PC: sent on.
        void Knifed(Component who, Vector3 at, int what)
        {
            if (who == null) return;
            CourseHitSound.Hit(who.transform, what == 0 ? HitKnifeGraze : what == 1 ? HitKnifeWedge : HitKnifeShake, at, 1f);
        }

        // ②→③ A pawn taking hold of the ring, one thrown off it at the top (each on the PC that judged it): sent on.
        void RingTaken(Component who)
        {
            if (who == null || pump.Ring == null) return;
            CourseHitSound.Hit(who.transform, HitRingStrap, pump.Ring.position, 1f);
        }

        void PumpThrew(Component who)
        {
            if (who == null) return;
            CourseHitSound.Hit(who.transform, HitPumpThrow, who.transform.position, 1f);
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
            else if (kind == HitPumpThrow) Play("RkPumpThrow", at, 3f, 20f);   // B19
            else if (kind == HitRingStrap) Play("RkRingStrap", at, 2f, 12f);   // B21
            else if (kind == HitKnifeGraze) Play("RkKnifeGraze", at, 3f, 24f);   // B25
            else if (kind == HitKnifeWedge) Play("RkKnifeWedge", at, 3f, 24f);   // B26
            else if (kind == HitKnifeShake) Play("RkKnifeShake", at, 3f, 20f);   // B27
            else if (kind == HitPanToss) Play("RkPanToss", at, 3f, 24f);         // B37
            else if (kind == HitRoastThrow) Play("RkRoastThrow", at, 3f, 24f);   // B41
        }
    }
}
