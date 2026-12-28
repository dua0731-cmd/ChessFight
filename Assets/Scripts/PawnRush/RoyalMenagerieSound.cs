using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Random = UnityEngine.Random;
using B = ChessFight.PawnRush.RoyalMenagerieBuilder;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // R1121 (user 12-28: "전체 사운드 다 넣어주고 그 중에서 가장 잘 어울리는 소리로 넣어줘"; the list:
    // Docs/PawnRush/PAWN_RUSH_ROYAL_MENAGERIE_SFX.md): the royal menagerie's sounds, made as the royal ice pond's are
    // (RoyalIcePondSound, R1120). The tigers, kangaroos and giraffes are pure functions of the shared obstacle clock; the
    // elephants, crabs, crocodiles and orangutans go by the host's word already (RoyalMenagerieNet): each PC hears what it draws
    // and nothing more is sent, but the three knocks only the PC that moves the pawns sees (CourseHitSound).
    //   floors  (A) each its own steps and landings (Gameplay.CourseSurfaceSound). The carpets and the chess squares are
    //        pictures on one floor: the mark is asked place by place (`now`).
    //   the tigers .Tigers.cs    the elephants .Elephants.cs    the kangaroos and giraffes .Pens.cs    the crabs, the crocodiles
    //   and the bridge .Pond.cs    the orangutans .Orangutans.cs    the water, falling in and the air .Air.cs
    // Kept: the warnings (B) are the loudest and never left out; everything else only from the two or three nearest of its kind;
    // an orangutan's right and wrong hand sound the same until 1.25 s; no human voice; nothing from the empty pens.
    // Clips: Resources/RoyalMenagerieSfx (ArtSource/PawnRush/RoyalMenagerieModels/Sound: ElevenLabs takes, bake.py).
    // Every source goes through SectionSoundGate. Added by RoyalMenagerieBuilder in play; works on the grey box too.
    public sealed partial class RoyalMenagerieSound : MonoBehaviour
    {
        const string Folder = "RoyalMenagerieSfx/";
        public static bool Enabled = true;

        // AudioSource volumes from bake.py (`vol`: heard close at the default effects volume as PAWN_RUSH_AUDIO.md section 0
        // asks; 1 where the take is quieter). The takes were picked by the numbers - the user picks by ear.
        static readonly Dictionary<string, float> Volume = new Dictionary<string, float>
        {
            { "RmBranchTear0", 1f }, { "RmBranchTear1", 1f }, { "RmCageHum", .157f }, { "RmCageTick0", .208f }, { "RmCageTick1", .159f },
            { "RmCageTick2", .249f }, { "RmClawMiss0", 1f }, { "RmClawMiss1", 1f }, { "RmClawOpen", 1f }, { "RmClawSnap0", 1f },
            { "RmClawSnap1", 1f }, { "RmClimbRope", .938f }, { "RmCrabBubble0", .426f }, { "RmCrabBubble1", .346f }, { "RmCrabLeg0", .450f },
            { "RmCrabLeg1", .665f }, { "RmCrabLeg2", .658f }, { "RmCrabLeg3", .304f }, { "RmCrabLeg4", .335f }, { "RmCrabLift", .581f },
            { "RmCrabRock0", .311f }, { "RmCrabRock1", .215f }, { "RmCrabRock2", .270f }, { "RmCrabSet", .758f }, { "RmCrabShake0", .893f },
            { "RmCrabShake1", .436f }, { "RmCrabShake2", .476f }, { "RmCrabShake3", .456f }, { "RmCrocBite0", 1f }, { "RmCrocBite1", 1f },
            { "RmCrocClack0", 1f }, { "RmCrocClack1", 1f }, { "RmCrocDrag", .969f }, { "RmCrocFall0", 1f }, { "RmCrocFall1", 1f },
            { "RmCrocLunge0", 1f }, { "RmCrocLunge1", 1f }, { "RmCrocRoll", .544f }, { "RmCrocSink0", .231f }, { "RmCrocSink1", .211f },
            { "RmCrocSwim", .280f }, { "RmCrocWell", 1f }, { "RmDitchThud", 1f }, { "RmElephantEar0", .292f }, { "RmElephantEar1", .255f },
            { "RmElephantEar2", .457f }, { "RmElephantNotice0", .549f }, { "RmElephantNotice1", .454f }, { "RmElephantRumble0", .192f },
            { "RmElephantRumble1", .244f }, { "RmElephantStepMarble0", .884f }, { "RmElephantStepMarble1", 1f },
            { "RmElephantStepMarble2", .957f }, { "RmElephantStepWood0", 1f }, { "RmElephantStepWood1", 1f }, { "RmElephantStepWood2", 1f },
            { "RmElephantTail0", .517f }, { "RmElephantTail1", .575f }, { "RmElephantTrumpet0", .599f }, { "RmElephantTrumpet1", .622f },
            { "RmElephantTrumpet2", .668f }, { "RmFallsFar", .280f }, { "RmFallsLip", .392f }, { "RmFallsNear", .498f },
            { "RmGiraffeBreath0", .187f }, { "RmGiraffeBreath1", .258f }, { "RmGiraffeChew0", .735f }, { "RmGiraffeChew1", .753f },
            { "RmGiraffeChew2", .507f }, { "RmGiraffeHoof0", .437f }, { "RmGiraffeHoof1", .385f }, { "RmGiraffeHoof2", .559f },
            { "RmGiraffeTail0", .212f }, { "RmGiraffeTail1", .241f }, { "RmGiraffeWarn", .630f }, { "RmGrassLand0", 1f }, { "RmGrassLand1", 1f },
            { "RmGrassLand2", 1f }, { "RmHayPull0", .500f }, { "RmHayPull1", .358f }, { "RmHideLand0", 1f }, { "RmHideLand1", 1f },
            { "RmHideLand2", 1f }, { "RmHighWind", .249f }, { "RmHillWind", .222f }, { "RmLeafBite0", .600f }, { "RmLeafBite1", .835f },
            { "RmLeafBite2", .604f }, { "RmMeatDrag", .352f }, { "RmMeatDrop0", .601f }, { "RmMeatDrop1", .605f }, { "RmMeatRope0", .425f },
            { "RmMeatRope1", .988f }, { "RmMeatRope2", .860f }, { "RmNeckLower", .978f }, { "RmNeckRest0", 1f }, { "RmNeckRest1", 1f },
            { "RmNeckRise", .419f }, { "RmNeckSlide", .397f }, { "RmNetCreak0", .336f }, { "RmNetCreak1", .282f }, { "RmNetCreak2", .298f },
            { "RmOrangBum0", .808f }, { "RmOrangBum1", .846f }, { "RmOrangBum2", .920f }, { "RmOrangDance0", .440f }, { "RmOrangDance1", .421f },
            { "RmOrangDance2", .338f }, { "RmOrangDrum0", .551f }, { "RmOrangDrum1", .463f }, { "RmOrangDrum2", .559f }, { "RmOrangDrum3", .519f },
            { "RmOrangFlop0", .649f }, { "RmOrangFlop1", .862f }, { "RmOrangFlop2", .480f }, { "RmOrangKiss0", .701f }, { "RmOrangKiss1", .678f },
            { "RmOrangKiss2", .470f }, { "RmOrangKnuckle0", 1f }, { "RmOrangKnuckle1", 1f }, { "RmOrangKnuckle2", 1f }, { "RmOrangLaugh0", 1f },
            { "RmOrangLaugh1", 1f }, { "RmOrangLaugh2", 1f }, { "RmOrangSnicker0", .979f }, { "RmOrangSnicker1", .670f }, { "RmOrangNose0", .860f }, { "RmOrangNose1", .400f }, { "RmOrangPeer0", .230f }, { "RmOrangPeer1", .192f },
            { "RmOrangScratch0", .339f }, { "RmOrangScratch1", .358f }, { "RmOrangWave0", .361f }, { "RmOrangWave1", .238f },
            { "RmPalmDown", .327f }, { "RmPalmEmpty0", .397f }, { "RmPalmEmpty1", .364f }, { "RmPalmLift", .327f }, { "RmPalmSet0", .981f },
            { "RmPalmSet1", .520f }, { "RmPalmUnder", .425f }, { "RmPalmUp", .259f }, { "RmPawnSpin", .416f }, { "RmPlankCreak0", .393f },
            { "RmPlankCreak1", .469f }, { "RmPlankCreak2", .264f }, { "RmPlankDrip0", .356f }, { "RmPlankDrip1", .309f }, { "RmPlankThump0", 1f },
            { "RmPlankThump1", .895f }, { "RmPondLap", 1f }, { "RmPouchBounce", 1f }, { "RmPouchIn0", 1f }, { "RmPouchIn1", .953f },
            { "RmPouchPour", .512f }, { "RmPouchRide0", .264f }, { "RmPouchRide1", .284f }, { "RmPouchRoll", 1f }, { "RmPouchShut", .467f },
            { "RmReeds", .182f }, { "RmRooAir", .234f }, { "RmRooHop0", .668f }, { "RmRooHop1", 1f }, { "RmRooHop2", 1f }, { "RmRooLand0", 1f },
            { "RmRooLand1", 1f }, { "RmRooLand2", 1f }, { "RmRooLeap0", 1f }, { "RmRooLeap1", 1f }, { "RmRooSniff0", .291f },
            { "RmRooSniff1", .222f }, { "RmRooSniff2", .227f }, { "RmRooStamp0", 1f }, { "RmRooStamp1", 1f }, { "RmRooStamp2", 1f },
            { "RmRooTail0", .259f }, { "RmRooTail1", .224f }, { "RmRopeSway0", .581f }, { "RmRopeSway1", .485f }, { "RmSaddleJingle0", .358f },
            { "RmSaddleJingle1", .609f }, { "RmSaddleJingle2", .323f }, { "RmTelescope0", .161f }, { "RmTelescope1", .138f }, { "RmTigerBite0", 1f },
            { "RmTigerBite1", .879f }, { "RmTigerBrake0", .511f }, { "RmTigerBrake1", .488f }, { "RmTigerChew0", .346f }, { "RmTigerChew1", .494f },
            { "RmTigerGrowl0", .749f }, { "RmTigerGrowl1", .519f }, { "RmTigerGrowl2", .619f }, { "RmTigerHit0", 1f }, { "RmTigerHit1", 1f },
            { "RmTigerPawGrass0", 1f }, { "RmTigerPawGrass1", 1f }, { "RmTigerPawGrass2", 1f }, { "RmTigerPawStone0", 1f },
            { "RmTigerPawStone1", 1f }, { "RmTigerPawStone2", 1f }, { "RmTigerPawStone3", 1f }, { "RmTigerRump0", .417f },
            { "RmTigerRump1", .466f }, { "RmTigerRush0", .647f }, { "RmTigerRush1", .574f }, { "RmTigerShove", 1f }, { "RmTigerSpring0", 1f },
            { "RmTigerSpring1", 1f }, { "RmTigerTear0", .724f }, { "RmTigerTear1", .915f }, { "RmTigerTear2", 1f }, { "RmTigerTurnPaw0", .659f },
            { "RmTigerTurnPaw1", .977f }, { "RmTrunkCoil0", 1f }, { "RmTrunkCoil1", 1f }, { "RmTrunkEmpty0", 1f }, { "RmTrunkEmpty1", 1f },
            { "RmTrunkInhale", .707f }, { "RmTrunkLift", .952f }, { "RmTrunkPeer", .260f }, { "RmTrunkReach0", 1f }, { "RmTrunkReach1", 1f },
            { "RmTrunkSnuffle0", .200f }, { "RmTrunkSnuffle1", .191f }, { "RmTrunkSnuffle2", .181f }, { "RmTrunkUnwind", .804f },
            { "RmWallElephantBreath0", .163f }, { "RmWallElephantBreath1", .165f }, { "RmWallElephantMunch0", .840f },
            { "RmWallElephantMunch1", .529f }, { "RmWallElephantMunch2", .446f }, { "RmWetPlankLand0", 1f }, { "RmWetPlankLand1", 1f },
            { "RmWetPlankLand2", 1f }, { "RmWinchTurn", .314f }, { "RmZooFar0", .059f }, { "RmZooFar1", .054f }, { "RmZooFar2", .055f },
            { "RmZooFar3", .072f }, { "RmZooTone", .157f },
            // other maps' own files: one take for one thing
            { WaterFloat + "0", .240f }, { WaterFloat + "1", .374f }, { HayHeap, 1f },
        };

        const string WaterFloat = "RoyalIcePondSfx/IpWaterFloat", HayHeap = "KnightStablesSfx/KsHayHeapFall";
        const string WoodLand = "PortraitGallerySfx/PgWoodLand", WoodStep = "PawnRushStepSfx/WoodWalk", Jewel = "RoyalJewelWorkshopSfx/", Shared = "PawnRushStepSfx/";
        const int Voices = 28;
        const float LongestStep = .5f;             // a clock's step longer than this is a jump: nothing it skipped is played

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> missing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            clips.Clear();
            missing.Clear();
            Enabled = true;
        }

        // For the check (RoyalMenagerieSoundCheck): each one-off as it starts, how loud (0 .. 1 of its own volume).
        public event Action<string, Vector3, float> Heard;
        public static IEnumerable<string> Names => Volume.Keys;
        public static float VolumeOf(string name) => Volume.TryGetValue(name, out var v) ? v : .5f;

        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly float[] busyUntil = new float[Voices];   // when each voice's last sound ends (game time)
        readonly Dictionary<string, int> lastTake = new Dictionary<string, int>();
        readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>();
        Transform frame;
        Vector3 ear;                                      // where it is heard from, in the world
        int nextVoice;
        bool ready;
        float findAt;

        double before = double.NaN;                       // the clock at the last look
        readonly List<(float at, string name, Func<Vector3> spot, float near, float far, float gain, float pitch)> later = new List<(float, string, Func<Vector3>, float, float, float, float)>();
        readonly List<(int voice, float until, Func<Vector3> at)> carried = new List<(int, float, Func<Vector3>)>();

        void Start()
        {
            frame = transform.Find(B.FrameName);
            if (frame == null) frame = transform;
            MarkFloors();
            if (!Enabled) return;
            // the whole pit is the menagerie's: its beats are its floors, and the animals stand in the pens between them
            var section = GetComponentInParent<PawnRushSection>();
            if (section != null)
            {
                var pit = new Bounds();
                pit.SetMinMax(new Vector3(-T.CageR - 2f, -4f, 0f), new Vector3(T.CageR + 2f, 40f, T.Exit.z));
                pit.center += section.transform.InverseTransformPoint(frame.position);
                section.HeardIn = pit;
            }
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Menagerie sound " + (i + 1));
                go.transform.SetParent(transform, false);
                voices[i] = Source(go, 2f, 18f);
                voices[i].volume = 1f;
            }
            FindTigers();
            FindPond();
            FindOrangutans();
            FindAir();
            ready = true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (!ready || dt <= 0f) return;
            ear = SectionSoundGate.EarOr(frame.position);
            // the dressing hangs the models up some frames after the start
            if (Time.time >= findAt)
            {
                findAt = Time.time + 1f;
                FindElephants();
                FindPens();
                FindApes();
            }
            double now = ObstacleClock.Now, step = now - before;
            bool ticks = !double.IsNaN(before) && step > 0.0 && step < LongestStep;
            Waiting();
            Tigers(ticks, dt);
            Elephants(ticks, dt);
            WallElephant(ticks, dt);
            Kangaroos(ticks, dt);
            Giraffes(ticks, dt);
            Crabs(ticks, dt);
            Crocodiles(ticks, dt);
            Orangutans(ticks);
            Feet(dt);
            AirAndWater(dt);
            if (double.IsNaN(before) || step > 0.0 || step < -LongestStep) before = now;
        }

        // ------------------------------------------------------------------ helpers

        Vector3 World(Vector3 inFrame) => frame.TransformPoint(inFrame);
        Vector3 Local(Vector3 world) => frame.InverseTransformPoint(world);
        float Off(Vector3 world) => Vector3.Distance(ear, world);

        // Is `at` among the `keep` nearest of `all` to the ear (itself one of them)?
        bool Among(Vector3 at, List<Vector3> all, int keep)
        {
            float d = (at - ear).sqrMagnitude;
            int nearer = 0;
            foreach (var p in all) if ((p - ear).sqrMagnitude < d - 1e-4f && ++nearer >= keep) return false;
            return true;
        }

        static bool Gone(ILaunchable one) => one == null || one is UnityEngine.Object o && o == null;
        static Vector3 Chest(ILaunchable one, Vector3 otherwise) => Gone(one) ? otherwise : one.LaunchFrom + Vector3.up * .8f;

        // A one-off `s` seconds from now, where it is then.
        void After(float s, string name, Func<Vector3> at, float near, float far, float gain = 1f, float pitch = 1f) =>
            later.Add((Time.time + s, name, at, near, far, gain, pitch));

        // A one-off that goes along with what makes it.
        int Ride(string name, Func<Vector3> at, float near, float far, float gain = 1f, float pitch = 1f)
        {
            int voice = Play(name, at(), near, far, gain, pitch);
            if (voice >= 0) carried.Add((voice, busyUntil[voice], at));
            return voice;
        }

        void Waiting()
        {
            for (int i = later.Count - 1; i >= 0; i--)
            {
                var one = later[i];
                if (Time.time < one.at) continue;
                later.RemoveAt(i);
                Ride(one.name, one.spot, one.near, one.far, one.gain, one.pitch);
            }
            for (int i = carried.Count - 1; i >= 0; i--)
            {
                var one = carried[i];
                if (Time.time >= one.until || busyUntil[one.voice] != one.until) carried.RemoveAt(i);     // over, or the voice taken for another
                else voices[one.voice].transform.position = one.at();
            }
        }

        // For the check: is a loop heard now, how loud (0 .. 1 of its own volume).
        public float Loud(string name)
        {
            float loudest = 0f;
            foreach (var kv in loops)
                if (kv.Value != null && kv.Value.isPlaying && kv.Key.StartsWith(name + "#", StringComparison.Ordinal)) loudest = Mathf.Max(loudest, kv.Value.volume / VolumeOf(name));
            return loudest;
        }

        // A loop's source, started standing still; `which` tells several of one name apart.
        AudioSource Loop(string name, int which, float near, float far)
        {
            var clip = Clip(name);
            if (clip == null) return null;
            var go = new GameObject("Menagerie loop " + name + " " + which);
            go.transform.SetParent(frame, false);
            var a = Source(go, near, far);
            a.clip = clip;
            a.loop = true;
            a.time = Random.Range(0f, clip.length * .9f);
            loops[name + "#" + which] = a;
            return a;
        }

        // A loop where it is now and as loud as it is, standing still while nobody could hear it.
        static void Hold(AudioSource a, string name, Vector3 at, float gain, float pitch = 1f)
        {
            if (a == null) return;
            a.transform.position = at;
            a.volume = VolumeOf(name) * gain;
            a.pitch = pitch;
            bool heard = gain > .001f && (SectionSoundGate.EarOr(at) - at).sqrMagnitude < a.maxDistance * a.maxDistance;
            if (!heard) { if (a.isPlaying) a.Pause(); return; }
            if (a.isPlaying) return;
            a.UnPause();
            if (!a.isPlaying) a.Play();
        }

        static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(name.IndexOf('/') < 0 ? Folder + name : name);   // another map's own by its path
            clips[name] = clip;
            if (clip == null && missing.Add(name)) Debug.LogWarning("[왕실 동물원 소리] 소리 파일이 없어 재생하지 않습니다: Resources/" + Folder + name);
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

        // A one-off at a world spot, heard `near` .. `far` metres; out of the listener's earshot it takes no voice, and a new sound
        // takes a voice that has finished (else the one that finishes first). The voice, or -1. Played in Update, so the gate (its
        // LateUpdate) has each pooled voice's new spot the same frame.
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
