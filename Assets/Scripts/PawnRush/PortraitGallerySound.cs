using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush
{
    // R1083 (user 12-19: "나이트 마구간이 하는 사운드 방식으로 진행해"; the list: Docs/PawnRush/PAWN_RUSH_PORTRAIT_GALLERY_SFX.md):
    // the portrait gallery's sounds, beat by beat, made as the knight stables' are (KnightStablesSound, R1072). The carried
    // frames and the door's servant are pure functions of the shared obstacle clock (PortraitGalleryTimes), so their
    // sounds are played on every PC at the same moment by reading that clock here - nothing is sent for them. The door's
    // turn is shared state every PC already has (RevolvingDoor.Shown), and a frame's flinch is seen by every PC from its
    // own characters (as PortraitGalleryG12Fx's jolt), so those need nothing sent either - the protocol is as it was.
    //   ①  carried frames (9)  each frame's bearers' heavy steps and the gilt frame's creak while it crosses (design A1: the
    //                          workers' shouted warning, without a voice), a hollow knock when a character runs into it (B1),
    //                          a light tap as it is set against the east wall's bracket (B3)
    //   ①→② the revolving door the bell a second before the servant pushes back (A2), the pivot's creak while the door turns
    //                          (B4, as loud as it turns fast), its thud on a quarter's detent (B5), the servant's shove (B6),
    //                          the wing's muffled bump when the servant has turned it back into the dark (B7)
    //   ②  the eye holes (5)    each eye's cover slid open as its keeper leans in (A3), its latch as the beams light (A3:
    //                          freeze), its snap shut as they go out (A4), the keeper's lantern handle as he straightens
    //                          (B10); a caught character: the keeper's wooden rattle (B8) and the thump of being set down
    //                          at the stair's foot (B9) - every PC sees it carried there from its own characters (as
    //                          PortraitGalleryG12Fx.Caught), so nothing is sent for it either
    //   ③  the seesaw          the plank's ends meeting the fixed planks' (A5: a low knock as they come within 0.6 m, a
    //                          higher tick as they leave), the trestle's creak while it tilts (B11, as loud as it tilts
    //                          fast), its clunk and the buckets' slosh when it stops or turns (B12, B13: the jolt of
    //                          PortraitGalleryDressing.FxAir), the restorer's steps while she walks it (B14), her brush
    //                          dipped as she reaches an end (B15) and its strokes while she paints there (B16), a
    //                          character bumping into her (B17) - the synced angle and the clock, every PC the same
    //   ④  the hanging racks   the store keeper's hook catching a gate's carriage before it rolls out (A6) and slipping
    //                          free as he pushes it back (B20), the climbing rack's latch before it goes in (A7), the
    //                          wheels' roll while a rack moves (B18) and its clang at the end (B19), the climbing rack's
    //                          foot scraping the step (B22) - all on the clock; a character pushed out of a closing gap
    //                          (B21) or scraped off the climbing rack (B23) is judged on one PC (HangingRack.Struck)
    //                          and sent on as a course hit (CourseHitSound, the knight stables' way), so every PC hears
    //                          it - a kind unknown to an older build is ignored, the protocol is as it was
    //   ⑤  the beam boards     each crew's board on its clock: the hook biting its edge (A8, the warning), wrenched out
    //                          of its bracket (B24), swung over the gap (B26), laid (B27); the cradle gliding on to the
    //                          next board (B28) and swaying once it is laid (B29); the east end's board set on the spare
    //                          stack (B30); a character tipped off a lifted board (B25) is judged on one PC
    //                          (BeamBoards.Struck) and sent on as a course hit, as ④'s are
    //   ⑥  the louvers         the east end's crank winding and latching as a new band starts (A9), each slat's
    //                          knock as it lies flat (B31) and tick as it stands again (B32), the crank's gears turning
    //                          on and on (B33, while LouversFx.Turning) - all on the clock
    //   ⑦  the portrait rooms  a partition's canvas torn (B34: belly and rip, the box floor dropping .24 s later B35,
    //                          its shreds settling on the servants' boards below B36) and its hidden door opened (B39),
    //                          each the moment PortraitRooms' synced state first shows it (PortraitRoomsFx's moment);
    //                          a character going down a torn chute (B37) and landing at its foot (B38), each PC from
    //                          the characters it sees - nothing before a picture is judged
    // Clips: Resources/PortraitGallerySfx (ArtSource/PawnRush/PortraitGallery/Sound: ElevenLabs takes, bake.py). Every
    // source goes through SectionSoundGate (heard only in the gallery, times the effects volume). Added by
    // PortraitGalleryBuilder in play; works on the grey box and on the dressed gallery alike.
    public sealed class PortraitGallerySound : MonoBehaviour
    {
        const string Folder = "PortraitGallerySfx/";
        public static bool Enabled = true;

        // AudioSource volumes from bake.py (`vol`: heard close at the default effects volume as PAWN_RUSH_AUDIO.md
        // section 0 asks; 1 where the take is quieter). The takes were picked by the numbers - the user picks by ear.
        static readonly Dictionary<string, float> Volume = new Dictionary<string, float>
        {
            { "PgFrameCarry", 1f }, { "PgFrameBump", 1f }, { "PgFrameHang", .708f }, { "PgDoorBell", .887f },
            { "PgDoorTurn", .558f }, { "PgDoorSettle", .651f }, { "PgDoorShove", .793f }, { "PgDoorDark", .603f },
            { "PgEyeSlide", .32f }, { "PgEyeLatch", 1f }, { "PgEyeShut", 1f }, { "PgKeeperLantern", .68f },
            { "PgCaughtRattle", 1f }, { "PgSetDown", .847f },
            { "PgPlankEven", .832f }, { "PgPlankCreak", .444f }, { "PgPlankJolt", .776f }, { "PgPaintSlosh", .773f },
            { "PgRestorerSteps", 1f }, { "PgBrushDip", .771f }, { "PgBrushStroke", .395f }, { "PgRestorerBump", .719f },
            { "PgHookCatch", .893f }, { "PgRackLatch", 1f }, { "PgRackRoll", .806f }, { "PgRackStop", 1f }, { "PgHookPush", .864f },
            { "PgRackSqueeze", 1f }, { "PgRackFootScrape", .45f }, { "PgRackScrapeOff", .534f },
            { "PgBoardGrip", .973f }, { "PgBoardKnock", 1f }, { "PgBoardLift", 1f }, { "PgBoardTip", 1f }, { "PgBoardSwing", .422f }, { "PgBoardLay", 1f },
            { "PgCradleGlide", .708f }, { "PgCradleSway", .322f }, { "PgSpareStack", .761f },
            { "PgLouverWind", 1f }, { "PgSlatFlat", 1f }, { "PgSlatStand", .508f }, { "PgCrankGears", .923f },
            { "PgCanvasTear", .812f }, { "PgBoxFloorDrop", 1f }, { "PgShredsFall", .339f }, { "PgChuteSlide", .415f }, { "PgChuteLand", 1f }, { "PgHiddenDoor", 1f },
        };

        // A clock step longer than this (the first frame, a hitch, joining late) plays nothing.
        const float LongestStep = .5f;
        const int Voices = 12;
        // ① A frame's loop fades in and out over this at each end of a trip; the box a character must be in to bump it (the
        //    frame's foot, as PortraitGalleryG12Fx's flinch), and how often one frame may knock.
        const float CarryFade = .4f, BumpEvery = .4f;
        static readonly Vector3 BumpCentre = new Vector3(0f, .95f, 0f), BumpHalf = new Vector3(.4f, .95f, 1.95f);
        // ①→② Seconds into the servant's 10 s: the bell's first stroke, his shove. The door's creak is full at a quarter a
        //    second (three pushers); it counts as turning above TurnFrom and as stopped below StopBelow degrees a second,
        //    on a quarter (within OnQuarter degrees). Turned back this far while he pushed, it is in the dark.
        const float BellAt = T.ServantEvery - T.ServantTurn - T.ServantWarn, ShoveAt = T.ServantEvery - T.ServantTurn;
        const float TurnFull = 90f, TurnFrom = 12f, StopBelow = 3f, OnQuarter = 4f, DarkTurn = 45f;
        // after the dark bump, the door's settling on its quarter makes no second thud for this long
        const float DarkQuiet = 2f;
        // ② Seconds into an eye's 6 s: its cover starts to slide (as its eyes start to glow), latches open (the beams light),
        //    snaps shut (they go out); the keeper's lantern a moment after. A character seen moved this far at once and
        //    landing this near an eye's set-down place was caught there (PortraitGalleryG12Fx.Caught's numbers).
        const float SlideAt = 0f, LatchAt = T.EyeWarn, ShutAt = T.EyeWarn + T.EyeLit, LanternAt = ShutAt + .15f;
        const float CarriedFar = 2.5f, SetDownNear = 2f;
        // ③ The plank's ends are within EvenGap of the fixed planks' below EvenDeg of tilt; its creak is full at SeeRate
        //    (the restorer alone tilts it at about 2.3 deg/s) and silent below CreakFrom; the jolt is the plank's own
        //    (SeesawPlank.Jolts: the same ones on every PC, R1194). Her loops fade over LoopEdge;
        //    her brush strokes start StrokeAfter into her painting; the box a character must touch to bump her (her body,
        //    a little wider).
        const float EvenGap = .6f, CreakFrom = .3f, LoopEdge = .25f, StrokeAfter = .5f;
        static readonly float EvenDeg = Mathf.Asin(EvenGap / T.SeeHalf) * Mathf.Rad2Deg;
        static readonly Vector3 RestorerCentre = new Vector3(0f, .85f, 0f), RestorerHalf = new Vector3(.45f, .9f, .4f);
        // ④ Seconds into a gate's 12 s (from its GateAt) its keeper's hook catches (.3 s before it rolls out) and slips
        //    free (.3 s before it rolls back in); into the climbing rack's 14 s, its latch (.6 s before it goes in). The
        //    course-hit kinds sent for B21 and B23 (the knight stables use 60 - 63).
        const float GateIn = T.GateCycle - T.GateShut - 2f * T.GateMove, HookCatchAt = GateIn - .3f, HookPushAt = GateIn + T.GateMove + T.GateShut - .3f;
        const float RackLatchAt = T.ClimbOut - .6f;
        public const int HitRackSqueeze = 70, HitRackScrape = 71;
        // ⑤ Seconds into a crew's board (T.BoardStep 2.5 s): gripped at 0, lifted, swung, gliding on, laid (as FxAir's
        //    dust). The course-hit kind sent for B25.
        const float BoardLiftAt = T.BoardWarn, BoardSwingAt = T.BoardWarn + T.BoardLift, CradleGlideAt = BoardSwingAt + T.BoardSwing,
                    BoardLaidAt = T.BoardStep - .02f;
        public const int HitBoardTip = 72;
        // ⑥ Seconds into a band's 6 s the crank's wind is played: its loudest click (.18 s into the take) on the band's start.
        const float LouverWindAt = T.BandEvery - .18f;
        // ⑦ After a tear: the box floor's drop (PortraitRoomsFx.Belly), the shreds' settling below; a chute's slide
        //    is heard once a character is this far under the box's floor, its landing this close over the passage's.
        const float FloorDropAfter = .24f, ShredsAfter = .6f, SlideUnder = .25f, LandOver = 1.2f, SlideAgain = 2.5f;

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> missing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            clips.Clear();
            missing.Clear();
            Enabled = true;
        }

        sealed class Frame
        {
            public CarriedFrame mover;
            public AudioSource carry;
            public bool touched;
            public float bumpAt = -9f;
        }

        readonly List<Frame> frames = new List<Frame>();
        readonly AudioSource[] voices = new AudioSource[Voices];
        int nextVoice;
        RevolvingDoor door;
        Transform bell;
        AudioSource doorTurn;
        float lastShown, doorRate, pushTurn, darkAt = -9f;
        bool doorTurning, servantPushing;
        EyeHoles eyes;
        SeesawPlank seesaw;
        sealed class Rack
        {
            public HangingRack device;
            public AudioSource roll, scrape;
            public float lastOut;
            public bool moving;
        }
        readonly List<Rack> racks = new List<Rack>();
        BeamBoards beam;
        Louvers louvers;
        PortraitRooms rooms;
        bool[] roomTorn, roomOpen;
        bool roomsKnown;
        sealed class Later { public float at; public string name; public Vector3 where; public float near, far; }
        readonly List<Later> later = new List<Later>();
        readonly Dictionary<ICharacterDriver, float> slid = new Dictionary<ICharacterDriver, float>();
        readonly HashSet<ICharacterDriver> landed = new HashSet<ICharacterDriver>();
        Transform louverCrank;
        AudioSource crankGears;
        Transform plankFrame, restorer;
        AudioSource plankCreak, restorerSteps, brushStroke;
        float lastAngle, seeRate, restorerBumpAt = -9f;
        int jolts;
        bool restorerTouched;
        Vector3 watchCentre, watchHalf;
        Dictionary<ICharacterDriver, Vector3> lastSeen = new Dictionary<ICharacterDriver, Vector3>(), nowSeen = new Dictionary<ICharacterDriver, Vector3>();
        double before = double.NaN;
        bool ready;

        void Start()
        {
            if (!Enabled) return;
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Gallery sound " + (i + 1));
                go.transform.SetParent(transform, false);
                voices[i] = Source(go, 3f, 30f);
                voices[i].volume = 1f;
            }
            foreach (var mover in GetComponentsInChildren<CarriedFrame>(true))
            {
                var f = new Frame { mover = mover };
                f.carry = Loop(mover.gameObject, "PgFrameCarry", 2f, 16f);
                frames.Add(f);
            }
            door = GetComponentInChildren<RevolvingDoor>(true);
            if (door != null)
            {
                foreach (var t in door.GetComponentsInChildren<Transform>(true))
                    if (t.name == "PG door bell") { bell = t; break; }
                doorTurn = Loop(door.gameObject, "PgDoorTurn", 3f, 22f);
                lastShown = door.Shown;
            }
            eyes = GetComponentInChildren<EyeHoles>(true);
            if (eyes != null && eyes.Count > 0)
            {
                // where caught characters are taken from and set down: every beam's zone and set-down place
                var box = new Bounds(eyes.ZoneCentre(0), eyes.ZoneSize(0));
                for (int i = 0; i < eyes.Count; i++)
                {
                    box.Encapsulate(new Bounds(eyes.ZoneCentre(i), eyes.ZoneSize(i)));
                    box.Encapsulate(eyes.BackTo(i));
                }
                box.Expand(3f);
                watchCentre = box.center;
                watchHalf = box.extents;
            }
            seesaw = GetComponentInChildren<SeesawPlank>(true);
            if (seesaw != null)
            {
                foreach (var t in seesaw.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "PG seesaw plank" && plankFrame == null) plankFrame = t;
                    if (t.name == "PG restorer" && restorer == null) restorer = t;
                }
                plankCreak = Loop(seesaw.gameObject, "PgPlankCreak", 3f, 20f);
                if (restorer != null)
                {
                    restorerSteps = Loop(restorer.gameObject, "PgRestorerSteps", 2f, 12f);
                    brushStroke = Loop(restorer.gameObject, "PgBrushStroke", 2f, 10f);
                }
                lastAngle = seesaw.Angle;
                jolts = seesaw.Jolts;
            }
            foreach (var device in GetComponentsInChildren<HangingRack>(true))
            {
                var r = new Rack { device = device, lastOut = device.Out(ObstacleClock.Now) };
                r.roll = Loop(device.gameObject, "PgRackRoll", 3f, 20f);
                if (device.Gate < 0) r.scrape = Loop(device.gameObject, "PgRackFootScrape", 2f, 14f);
                device.Struck += RackStruck;
                racks.Add(r);
            }
            rooms = GetComponentInChildren<PortraitRooms>(true);
            louvers = GetComponentInChildren<Louvers>(true);
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "PG louver crank") { louverCrank = t; break; }
            if (louvers != null && louverCrank != null) crankGears = Loop(louverCrank.gameObject, "PgCrankGears", 2f, 14f);
            beam = GetComponentInChildren<BeamBoards>(true);
            if (beam != null) beam.Struck += BoardStruck;
            CourseHitSound.Heard += OnHeard;
            ready = true;
            Debug.Log($"[초상화 회랑 소리] 나르는 액자 {frames.Count} · 도는 문 {(door != null ? 1 : 0)} · 눈구멍 {(eyes != null ? eyes.Count : 0)} · 시소 {(seesaw != null ? 1 : 0)}(복원가 {(restorer != null ? 1 : 0)}) · 철망 {racks.Count} · 들보 {(beam != null ? 1 : 0)} · 덧살 {(louvers != null ? louvers.Count : 0)} · 그림방 {(rooms != null ? rooms.Count : 0)}");
        }

        void OnDestroy()
        {
            CourseHitSound.Heard -= OnHeard;
            foreach (var r in racks)
                if (r.device != null) r.device.Struck -= RackStruck;
            if (beam != null) beam.Struck -= BoardStruck;
        }

        static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(Folder + name);
            clips[name] = clip;
            if (clip == null && missing.Add(name)) Debug.LogWarning("[초상화 회랑 소리] 소리 파일이 없어 재생하지 않습니다: Resources/" + Folder + name);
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

        // A loop on `on` (silent until Update sets its volume), started somewhere in its clip so the frames' loops are not
        // heard in step.
        static AudioSource Loop(GameObject on, string name, float near, float far)
        {
            var clip = Clip(name);
            var a = Source(on, near, far);
            if (clip == null) return a;
            a.clip = clip;
            a.loop = true;
            a.time = Random.Range(0f, clip.length);
            a.Play();
            return a;
        }

        // A one-off at a world spot, heard `near` .. `far` metres.
        void Play(string name, Vector3 at, float near, float far, float gain = 1f, float pitch = 1f)
        {
            var clip = Clip(name);
            if (clip == null) return;
            var a = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            a.transform.position = at;
            a.minDistance = near;
            a.maxDistance = far;
            a.pitch = pitch * Random.Range(.97f, 1.03f);
            a.volume = 1f;
            a.PlayOneShot(clip, VolumeOf(name) * gain);
            SoundTap.Say(clip, at, VolumeOf(name) * gain);   // editor only: the map online check (R1194)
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
            bool timed = !double.IsNaN(before) && step > 0 && step < LongestStep;
            Frames(now, timed ? before : now);
            Door(now, timed ? before : now, Time.deltaTime);
            Eyes(now, timed ? before : now);
            Caught();
            Seesaw(now, timed ? before : now, Time.deltaTime);
            Racks(now, timed ? before : now, Time.deltaTime);
            Beam(now, timed ? before : now);
            LouverSounds(now, timed ? before : now);
            Rooms();
            Chutes();
            PlayLater();
            if (double.IsNaN(before) || step > 0) before = now;   // a clock that stands still keeps its last time
        }

        // ① Every frame on its lane's clock (`from` == `to`: no clock step to play the marks of).
        void Frames(double to, double from)
        {
            float t = Time.time;
            foreach (var f in frames)
            {
                if (f.mover == null) continue;
                int lane = f.mover.Lane, j = f.mover.Index;
                float age = (float)T.Mod(to - T.FrameAt[lane] - j * T.FrameEvery, T.FrameCycle);
                // the bearers' steps while it crosses, faded in as it leaves the store door and out as it reaches the bracket
                float carry = age < T.FrameSpan ? Mathf.Clamp01(Mathf.Min(age, T.FrameSpan - age) / CarryFade) : 0f;
                if (f.carry != null) f.carry.volume = VolumeOf("PgFrameCarry") * carry;
                if (!f.mover.isActiveAndEnabled) continue;
                var host = f.mover.transform;
                if (from != to)
                {
                    float a = (float)T.Mod(from - T.FrameAt[lane] - j * T.FrameEvery, T.FrameCycle);
                    if (Crossed(a, age, T.FrameSpan)) Play("PgFrameHang", host.TransformPoint(new Vector3(.3f, 1.6f, 0f)), 2f, 12f);
                }
                // a character pressing on it: the moment it first touches (every PC sees the same characters)
                bool touched = carry > 0f && GalleryKit.InBox(host.TransformPoint(BumpCentre), BumpHalf, host.rotation).Count > 0;
                if (touched && !f.touched && t - f.bumpAt > BumpEvery)
                {
                    f.bumpAt = t;
                    Play("PgFrameBump", host.TransformPoint(new Vector3(0f, 1f, 0f)), 2f, 16f);
                }
                f.touched = touched;
            }
        }

        // ①→② The servant's clock and the door's turn as this PC draws it.
        void Door(double to, double from, float dt)
        {
            if (door == null || !door.isActiveAndEnabled) return;
            var at = door.transform.position;
            float u = (float)T.Mod(to, T.ServantEvery);
            if (from != to)
            {
                float a = (float)T.Mod(from, T.ServantEvery);
                if (Crossed(a, u, BellAt)) Play("PgDoorBell", bell != null ? bell.position : at + Vector3.up * T.DoorH, 3f, 22f);
                if (Crossed(a, u, ShoveAt)) Play("PgDoorShove", at + Vector3.up * 1.2f, 3f, 20f);
            }

            float shown = door.Shown, turned = Mathf.DeltaAngle(lastShown, shown);
            lastShown = shown;
            float rate = Mathf.Abs(door.Rate);   // (not the picture's: on a client that goes from word to word)
            doorRate = Mathf.Lerp(doorRate, rate, 1f - Mathf.Exp(-12f * dt));
            float k = Mathf.Clamp01(doorRate / TurnFull);
            if (doorTurn != null)
            {
                doorTurn.volume = VolumeOf("PgDoorTurn") * Mathf.Clamp01(doorRate / TurnFrom) * Mathf.Lerp(.45f, 1f, k);
                doorTurn.pitch = Mathf.Lerp(.9f, 1.08f, k);
            }

            // how far the servant has turned it back (he pushes counterclockwise) while he pushes; as he lets go, half a
            // quarter or more back means the wing came round against the niche's wall
            bool pushing = T.Servant(to) == 2;
            if (pushing && !servantPushing) pushTurn = 0f;
            if (pushing) pushTurn += turned;
            if (!pushing && servantPushing && pushTurn < -DarkTurn)
            {
                darkAt = Time.time;
                Play("PgDoorDark", at + Vector3.up * 1.2f, 2f, 12f);
            }
            servantPushing = pushing;

            if (doorRate > TurnFrom) doorTurning = true;
            float off = Mathf.Abs(Mathf.DeltaAngle(shown, Mathf.Round(shown / 90f) * 90f));
            if (doorTurning && rate < StopBelow && off < OnQuarter && door.Known)
            {
                doorTurning = false;
                doorRate = 0f;
                // the servant's turn back ends in the dark bump instead
                if (Time.time - darkAt > DarkQuiet) Play("PgDoorSettle", at + Vector3.up * .6f, 3f, 18f);
            }
        }

        // ② Each eye on its own phase of the clock.
        void Eyes(double to, double from)
        {
            if (eyes == null || !eyes.isActiveAndEnabled || from == to) return;
            for (int i = 0; i < eyes.Count && i < T.EyeAt.Length; i++)
            {
                float a = (float)T.Mod(from - T.EyeAt[i], T.EyeCycle), u = (float)T.Mod(to - T.EyeAt[i], T.EyeCycle);
                Vector3 at = eyes.EyePlace(i);
                if (Crossed(a, u, SlideAt)) Play("PgEyeSlide", at, 2f, 14f);
                if (Crossed(a, u, LatchAt)) Play("PgEyeLatch", at, 2f, 14f);
                if (Crossed(a, u, ShutAt)) Play("PgEyeShut", at, 2f, 14f);
                if (Crossed(a, u, LanternAt)) Play("PgKeeperLantern", at + Vector3.down * .8f, 2f, 10f);
            }
        }

        // ② A character this PC sees carried in one step to an eye's set-down place was caught by that eye.
        void Caught()
        {
            if (eyes == null || eyes.Count == 0 || !eyes.isActiveAndEnabled) return;
            var e = eyes.transform;
            nowSeen.Clear();
            var inside = GalleryKit.InBox(e.TransformPoint(watchCentre), watchHalf, e.rotation);
            for (int i = 0; i < inside.Count; i++)
            {
                var driver = inside[i];
                Vector3 p = driver.FollowTarget.position;
                nowSeen[driver] = p;
                if (!lastSeen.TryGetValue(driver, out var was) || (p - was).sqrMagnitude < CarriedFar * CarriedFar) continue;
                for (int k = 0; k < eyes.Count; k++)
                    if ((p - e.TransformPoint(eyes.BackTo(k))).sqrMagnitude < SetDownNear * SetDownNear)
                    {
                        Play("PgCaughtRattle", eyes.EyePlace(k), 3f, 24f);
                        Play("PgSetDown", p, 2f, 16f);
                        break;
                    }
            }
            var swap = lastSeen;
            lastSeen = nowSeen;
            nowSeen = swap;
        }

        // A plank end, local z -SeeHalf (east) or +SeeHalf (west), at the plank's top.
        Vector3 PlankEnd(float side) =>
            plankFrame != null ? plankFrame.TransformPoint(new Vector3(0f, .1f, side * T.SeeHalf)) : seesaw.transform.position;

        // ③ The plank as this PC draws it (the synced angle) and the restorer on the clock.
        void Seesaw(double to, double from, float dt)
        {
            if (seesaw == null || !seesaw.isActiveAndEnabled) return;
            dt = Mathf.Max(dt, 1e-4f);
            float angle = seesaw.Angle, rate = (angle - lastAngle) / dt;
            seeRate = Mathf.Lerp(seeRate, Mathf.Abs(rate), 1f - Mathf.Exp(-10f * dt));
            if (plankCreak != null)
            {
                float k = Mathf.Clamp01(seeRate / T.SeeRate);
                plankCreak.volume = VolumeOf("PgPlankCreak") * Mathf.Clamp01((seeRate - CreakFrom) / CreakFrom) * Mathf.Lerp(.4f, 1f, k);
                plankCreak.pitch = Mathf.Lerp(.92f, 1.06f, k);
            }
            // the ends meeting the fixed planks' (a low knock coming in, a higher tick going out)
            bool wasEven = Mathf.Abs(lastAngle) < EvenDeg, even = Mathf.Abs(angle) < EvenDeg;
            if (even != wasEven)
            {
                Play("PgPlankEven", PlankEnd(-1f), 3f, 18f, .8f, even ? .85f : 1.2f);
                Play("PgPlankEven", PlankEnd(1f), 3f, 18f, .8f, even ? .85f : 1.2f);
            }
            // stopping or turning: the clunk at the trestle and the paint thrown in both buckets
            if (seesaw.Jolts != jolts)
            {
                jolts = seesaw.Jolts;
                float strength = Mathf.Clamp01(.35f + Mathf.Abs(seesaw.JoltRate) / T.SeeRate);
                Play("PgPlankJolt", seesaw.transform.position, 3f, 22f, strength);
                Play("PgPaintSlosh", PlankEnd(-1f), 2f, 14f, .8f * strength);
                Play("PgPaintSlosh", PlankEnd(1f), 2f, 14f, .8f * strength, 1.06f);
            }
            lastAngle = angle;

            // the restorer: painting at an end, then walking the plank to the other (T.Restorer's cycle)
            float walk = T.SeeL / T.RestorerV, paint = T.RestorerPaint;
            float c = (float)T.Mod(to, T.SeeCycle);
            float half = c < paint + walk ? c : c - (paint + walk);   // into this end's paint-then-walk
            float walking = half >= paint ? Mathf.Clamp01(Mathf.Min(half - paint, paint + walk - half) / LoopEdge) : 0f;
            float painting = half < paint ? Mathf.Clamp01(Mathf.Min(half - StrokeAfter, paint - half) / LoopEdge) : 0f;
            if (restorerSteps != null) restorerSteps.volume = VolumeOf("PgRestorerSteps") * walking;
            if (brushStroke != null) brushStroke.volume = VolumeOf("PgBrushStroke") * painting;
            if (restorer == null || !restorer.gameObject.activeInHierarchy) return;
            if (from != to)
            {
                float a = (float)T.Mod(from, T.SeeCycle);
                // she reaches an end: the east one as the cycle starts over, the west one after the first walk
                if (Crossed(a, c, 0f) || Crossed(a, c, paint + walk))
                    Play("PgBrushDip", restorer.TransformPoint(new Vector3(0f, .4f, 0f)), 2f, 10f);
            }
            // a character running into her (every PC sees the same characters)
            bool touched = GalleryKit.InBox(restorer.TransformPoint(RestorerCentre), RestorerHalf, restorer.rotation).Count > 0;
            if (touched && !restorerTouched && Time.time - restorerBumpAt > .5f)
            {
                restorerBumpAt = Time.time;
                Play("PgRestorerBump", restorer.TransformPoint(new Vector3(0f, 1f, 0f)), 2f, 14f);
            }
            restorerTouched = touched;
        }

        // A rack's carriage on its rail (its top, over the panel's middle) and the climbing rack's foot.
        static Vector3 Carriage(HangingRack d) => d.transform.TransformPoint(new Vector3(-T.PanelSlide * .5f, T.PanelH, 0f));
        static Vector3 Foot(HangingRack d) => d.transform.TransformPoint(new Vector3(0f, .2f, 0f));

        // ④ Each rack on its clock: moving while how far out it is changes.
        void Racks(double to, double from, float dt)
        {
            dt = Mathf.Max(dt, 1e-4f);
            foreach (var r in racks)
            {
                var d = r.device;
                if (d == null || !d.isActiveAndEnabled) continue;
                float o = d.Out(to), speed = Mathf.Abs(o - r.lastOut) / dt;   // of the slide, 1 a second at most ~.75
                r.lastOut = o;
                bool moving = speed > .02f;
                float k = Mathf.Clamp01(speed / .5f);
                if (r.roll != null)
                {
                    r.roll.volume = VolumeOf("PgRackRoll") * (moving ? Mathf.Lerp(.35f, 1f, k) : 0f);
                    r.roll.pitch = Mathf.Lerp(.9f, 1.08f, k);
                }
                if (r.scrape != null) r.scrape.volume = VolumeOf("PgRackFootScrape") * (moving ? Mathf.Lerp(.35f, 1f, k) : 0f);
                // R1194 (12-27): where the clock itself stands (a client's over a bad line; the host's between two physics steps,
                // at more frames than steps a second) or leaps the rack has come to no end: it rolls on, or is where it is.
                if (from == to)
                {
                    if (moving) r.moving = false;
                    continue;
                }
                // the end of the rail: out across the passage, or back in the bay
                if (r.moving && !moving) Play("PgRackStop", Carriage(d), 3f, 22f);
                r.moving = moving;
                if (d.Gate >= 0 && d.Gate < T.GateAt.Length)
                {
                    float a = (float)T.Mod(from - T.GateAt[d.Gate], T.GateCycle), u = (float)T.Mod(to - T.GateAt[d.Gate], T.GateCycle);
                    if (Crossed(a, u, HookCatchAt)) Play("PgHookCatch", Carriage(d), 2f, 16f);
                    if (Crossed(a, u, HookPushAt)) Play("PgHookPush", Carriage(d), 2f, 14f);
                }
                else if (d.Gate < 0)
                {
                    float a = (float)T.Mod(from, T.ClimbCycle), u = (float)T.Mod(to, T.ClimbCycle);
                    if (Crossed(a, u, RackLatchAt)) Play("PgRackLatch", Carriage(d), 2f, 14f);
                }
            }
        }

        // ⑤ Every crew's board on the clock. Each mark plays once, in the board it falls in.
        void Beam(double to, double from)
        {
            if (beam == null || !beam.isActiveAndEnabled || from == to) return;
            var frame = beam.transform;
            for (int c = 0; c < T.Crews; c++)
            {
                int s;
                if (CrewPassed(c, from, to, 0f, out s))
                    Play("PgBoardGrip", frame.TransformPoint(new Vector3(0f, .05f, BeamBoards.SlotZ(T.Source(s)))), 2f, 18f);
                // 12-19: the gripped board's two hops (T.BoardHop) each land with a knock
                foreach (float hop in T.HopAt)
                    if (CrewPassed(c, from, to, hop + T.HopLong, out s))
                        Play("PgBoardKnock", frame.TransformPoint(new Vector3(0f, .05f, BeamBoards.SlotZ(T.Source(s)))), 2f, 18f);
                if (CrewPassed(c, from, to, BoardLiftAt, out s))
                    Play("PgBoardLift", frame.TransformPoint(new Vector3(0f, .3f, BeamBoards.SlotZ(T.Source(s)))), 3f, 20f);
                if (CrewPassed(c, from, to, BoardSwingAt, out s))
                {
                    float z = BeamBoards.SlotZ(T.Source(s));
                    // the east end's board goes onto the spare stack instead of over a gap
                    if (T.Target(s) < 0) Play("PgSpareStack", frame.TransformPoint(new Vector3(0f, .3f, z + 1.6f)), 3f, 16f);
                    else Play("PgBoardSwing", frame.TransformPoint(new Vector3(0f, .7f, (z + BeamBoards.SlotZ(T.Target(s))) * .5f)), 3f, 18f);
                }
                var crew = beam.CrewFigure(c);
                if (CrewPassed(c, from, to, CradleGlideAt, out s) && T.Source(s) > 0 && crew != null) Play("PgCradleGlide", crew.position, 3f, 16f);
                if (CrewPassed(c, from, to, BoardLaidAt, out s) && T.Target(s) >= 0)
                {
                    Play("PgBoardLay", frame.TransformPoint(new Vector3(0f, .05f, BeamBoards.SlotZ(T.Target(s)))), 3f, 22f);
                    if (crew != null) Play("PgCradleSway", crew.position, 2f, 12f);
                }
            }
        }

        // ⑥ The louvers on the clock: the crank's wind before each band, every slat's knock down and tick up.
        void LouverSounds(double to, double from)
        {
            if (louvers == null || !louvers.isActiveAndEnabled) return;
            if (crankGears != null) crankGears.volume = VolumeOf("PgCrankGears") * (LouversFx.Turning(to) ? 1f : 0f);
            if (from == to) return;
            var frame = louvers.transform;
            if (louverCrank != null && Crossed((float)T.Mod(from, T.BandEvery), (float)T.Mod(to, T.BandEvery), LouverWindAt))
                Play("PgLouverWind", louverCrank.position, 3f, 20f);
            for (int i = 0; i < T.SlatCount; i++)
            {
                float a = T.Slat(i, from), b = T.Slat(i, to);
                if (a < .999f && b >= .999f)
                    Play("PgSlatFlat", frame.TransformPoint(new Vector3(0f, 0f, ChessFight.PawnRush.Louvers.SlatZ(i))), 2f, 16f, 1f, Random.Range(.94f, 1.06f));
                else if (a > .001f && b <= .001f)
                    Play("PgSlatStand", frame.TransformPoint(new Vector3(0f, .3f, ChessFight.PawnRush.Louvers.SlatZ(i))), 2f, 14f, 1f, Random.Range(.94f, 1.06f));
            }
        }

        // ⑦ A partition's tear and door the moment the synced state first shows them (a round's reset: quiet).
        void Rooms()
        {
            if (rooms == null || !rooms.isActiveAndEnabled) return;
            int n = rooms.Count;
            if (roomTorn == null || roomTorn.Length != n) { roomTorn = new bool[n]; roomOpen = new bool[n]; roomsKnown = false; }
            var f = rooms.transform;
            for (int p = 0; p < n; p++)
            {
                bool torn = rooms.Torn(p), open = rooms.Opened(p);
                if (roomsKnown)
                {
                    int door = rooms.Door(p);
                    float z = T.PartitionZ[p];
                    if (torn && !roomTorn[p])
                    {
                        float x = T.DoorX(p, 1 - door);
                        Play("PgCanvasTear", f.TransformPoint(new Vector3(x, PortraitGalleryBuilder.SkyY + T.DoorTall * .5f, z + .06f)), 3f, 24f);
                        After(FloorDropAfter, "PgBoxFloorDrop", f.TransformPoint(new Vector3(x, PortraitGalleryBuilder.SkyY, z + T.PartT * .5f)), 3f, 20f);
                        After(ShredsAfter, "PgShredsFall", f.TransformPoint(new Vector3(x, PortraitGalleryBuilder.PocketY + .1f, z + T.PartT * .5f)), 2f, 10f);
                    }
                    if (open && !roomOpen[p])
                        Play("PgHiddenDoor", f.TransformPoint(new Vector3(T.DoorX(p, door), PortraitGalleryBuilder.SkyY + 1.2f, z + T.PartT * .5f)), 3f, 22f);
                }
                roomTorn[p] = torn;
                roomOpen[p] = open;
            }
            roomsKnown = true;
        }

        // ⑦ Whoever goes down a torn chute (each PC the characters it sees): the slide once under the box's floor, the
        //    landing once near the passage below.
        void Chutes()
        {
            if (rooms == null || !rooms.isActiveAndEnabled || roomTorn == null) return;
            var f = rooms.transform;
            float top = PortraitGalleryBuilder.SkyY, bottom = PortraitGalleryBuilder.PocketY, now = Time.time;
            for (int p = 0; p < roomTorn.Length; p++)
            {
                if (!roomTorn[p]) continue;
                float x = T.DoorX(p, 1 - rooms.Door(p)), z = T.PartitionZ[p] + T.PartT * .5f;
                var centre = f.TransformPoint(new Vector3(x, (top + bottom) * .5f, z));
                var inside = GalleryKit.InBox(centre, new Vector3(T.DoorW * .5f + .2f, (top - bottom) * .5f + .3f, T.PartT * .5f + .6f), f.rotation);
                for (int i = 0; i < inside.Count; i++)
                {
                    var driver = inside[i];
                    if (driver == null || driver.FollowTarget == null) continue;
                    Vector3 at = driver.FollowTarget.position;
                    float y = f.InverseTransformPoint(at).y;
                    bool sliding = slid.TryGetValue(driver, out float since) && now - since < SlideAgain;
                    if (!sliding && y < top - SlideUnder && y > bottom + LandOver)
                    {
                        slid[driver] = now;
                        landed.Remove(driver);
                        Play("PgChuteSlide", at, 2f, 16f);
                    }
                    else if (sliding && y <= bottom + LandOver && landed.Add(driver)) Play("PgChuteLand", at, 2f, 14f);
                }
            }
        }

        void After(float seconds, string name, Vector3 where, float near, float far) =>
            later.Add(new Later { at = Time.time + seconds, name = name, where = where, near = near, far = far });

        void PlayLater()
        {
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (Time.time < later[i].at) continue;
                var l = later[i];
                later.RemoveAt(i);
                Play(l.name, l.where, l.near, l.far);
            }
        }

        // Did crew c pass `mark` seconds into one of its boards between the two times (and in which board: step)?
        // Clock steps are shorter than a board (LongestStep), so the crew is in the same board or the next.
        static bool CrewPassed(int c, double from, double to, float mark, out int step)
        {
            long a = T.CrewStep(c, from), b = T.CrewStep(c, to);
            T.Crew(c, to, out step, out float r);
            if (b == a) { T.Crew(c, from, out _, out float r0); return r0 < mark && r >= mark; }
            if (b != a + 1) return false;
            if (r >= mark) return true;
            T.Crew(c, from, out step, out float rf);
            return rf < mark;
        }

        // ⑤ On the PC that judged it: sent on as a course hit (OnHeard).
        void BoardStruck(ICharacterDriver driver)
        {
            if (!ready || driver == null || driver.FollowTarget == null) return;
            CourseHitSound.Hit(driver as Component, HitBoardTip, driver.FollowTarget.position, 1f);
        }

        // ④ On the PC that judged it: sent on as a course hit, so every PC hears it (OnHeard).
        void RackStruck(ICharacterDriver driver, bool scraped)
        {
            if (!ready || driver == null || driver.FollowTarget == null) return;
            CourseHitSound.Hit(driver as Component, scraped ? HitRackScrape : HitRackSqueeze, driver.FollowTarget.position, 1f);
        }

        // A course hit raised here (at once on the PC that gave it, on each client as it draws it).
        void OnHeard(int kind, Vector3 at, float strength)
        {
            if (!ready) return;
            if (kind == HitRackSqueeze) Play("PgRackSqueeze", at, 2f, 16f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitRackScrape) Play("PgRackScrapeOff", at, 2f, 16f, Mathf.Lerp(.7f, 1f, strength));
            else if (kind == HitBoardTip) Play("PgBoardTip", at, 3f, 22f, Mathf.Lerp(.7f, 1f, strength));
        }
    }
}
