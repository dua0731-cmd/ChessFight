using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // R1123 (user 12-26: "1. 흔들 체 2.  3. 이런식으로 글 안내 표지 붙어 있는 것 순으로 할거야 1번부터 시작하자"; the list:
    // Docs/PawnRush/PAWN_RUSH_ROYAL_JEWEL_WORKSHOP_SFX.md): the royal jewel workshop's sounds, sign by sign, made as the royal
    // clock tower's are (RoyalClockTowerSound, R1098). Every device is a pure function of the shared obstacle clock
    // (RoyalJewelWorkshopTimes), so each sound is played on every PC at the same moment by reading that clock here - nothing
    // is sent.
    //   sign 1, the swinging sieves  the chains drawing tight TurnWarn before a sieve turns round (the warning, B3, the
    //        nearest sieve only); all five jerking round together (C1: the nearest in full, the next two softly); somebody
    //        coming down on a net (C2, louder the harder) and leaving it (C3); the stones rolling with the swing (C4), one
    //        kicked by a foot (C5); dust sifting through (C6); the shaft over them turning (C7); a fall into a dust pit (D3).
    //        The stones are each PC's own picture (JewelSieveGems), so C2, C3 and C5 are what this PC sees.
    //   sign 1, the claws that pick players  RoyalJewelWorkshopSound.Claws.cs.
    //   sign 2, riding a light, and the brass where one steps in  RoyalJewelWorkshopSound.Light.cs.
    //   signs 3 to 7 (12-27)  the saw carts Carts.cs, the polishing arms Arms.cs, the grindstones Stones.cs, the prisms' frames
    //        Prisms.cs; the bed of sound under it all RoyalJewelWorkshopAmbience.
    //   floors  each steps and lands with its own takes (Gameplay.CourseSurfaceSound): the marble (A1: the yard, the entry
    //        apron, the polishing loft, the north shelf), the sieves' nets (A4), the cutting loft's grit (A2), the wet grinding
    //        loft and the steps between its stones (A3), the stones (A5), the crown stand's carpet (A7), the frames (A8).
    //   falls  into the dust (D3), the vats (D1), the stones' troughs (D2).
    // Clips: Resources/RoyalJewelWorkshopSfx (ArtSource/PawnRush/RoyalJewelWorkshopModels/Sound: ElevenLabs takes, bake.py).
    // Every source goes through SectionSoundGate (heard only in the workshop, times the effects volume). Added by
    // RoyalJewelWorkshopBuilder in play; works on the grey box and on the dressed workshop alike.
    public sealed partial class RoyalJewelWorkshopSound : MonoBehaviour
    {
        const string Folder = "RoyalJewelWorkshopSfx/";
        public static bool Enabled = true;

        // AudioSource volumes from bake.py (`vol`: heard close at the default effects volume as PAWN_RUSH_AUDIO.md
        // section 0 asks; 1 where the take is quieter). The takes were picked by the numbers - the user picks by ear.
        static readonly Dictionary<string, float> Volume = new Dictionary<string, float>
        {
            { "JwSieveTurn", .718f }, { "JwSieveJerk0", 1f }, { "JwSieveLand0", 1f }, { "JwSieveOff", .536f },
            { "JwGemKick0", .931f }, { "JwGemRoll", .651f }, { "JwSiftDust", .198f }, { "JwSieveShaft", .249f },
            { "JwPitPoof0", 1f }, { "JwSieveJerk1", 1f }, { "JwSieveJerk2", .946f }, { "JwSieveLand1", .781f },
            { "JwSieveLand2", .833f }, { "JwGemKick1", 1f }, { "JwGemKick2", .942f }, { "JwGemKick3", .648f },
            { "JwPitPoof1", .975f },
            { "JwClawWake", 1f }, { "JwClawLock", .878f }, { "JwClawRun", .444f }, { "JwClawBrake", .873f },
            { "JwClawDrop", 1f }, { "JwClawShut", 1f }, { "JwClawGrab", 1f }, { "JwClawLift", .723f },
            { "JwClawSway0", .41f }, { "JwClawSway1", .547f }, { "JwClawLet", .854f }, { "JwPitThud", .485f },
            { "JwLightIn", .471f }, { "JwLightRide", .626f }, { "JwMirrorBend", 1f }, { "JwLightOut", .445f },
            { "JwLightFall", .604f }, { "JwRiderBump", 1f }, { "JwRiderShove", .813f },
            { "JwLightWind", .789f }, { "JwCartWarn", .977f }, { "JwCartRoll", .64f }, { "JwRailJoint0", .889f },
            { "JwSawSpin", .662f }, { "JwSawCut", .483f }, { "JwSawDown", .241f }, { "JwCartStop", .858f },
            { "JwCartHit", 1f }, { "JwRailJoint1", .65f }, { "JwRailJoint2", .72f }, { "JwArmSwing", .489f },
            { "JwLoftDrip0", .394f }, { "JwLoftDrip1", .384f }, { "JwLoftDrip2", .253f }, { "JwLoftDrip3", .457f },
            { "JwArmTurn", .254f }, { "JwArmHit", .993f }, { "JwWheelTurn", .444f },
            { "JwBeltRun", .444f }, { "JwWheelCarry", 1f }, { "JwTroughSplash0", 1f }, { "JwFrameLatch", .957f },
            { "JwFrameTip", .932f }, { "JwLightDie", .766f }, { "JwFrameLamp", .954f },
            { "JwTroughSplash1", 1f }, { "JwTroughSplash2", .822f },
        };

        // D1: the garden's splashes, lower - the vats are deeper (AudioSource volume: heard at -20 dB as the list asks).
        const string Splash = "PawnRushGardenSfx/GardenSplash";
        const float SplashVolume = .46f;

        const string MarbleStep = Folder + "JwMarbleStep", MarbleLand = Folder + "JwMarbleLand", MeshStep = Folder + "JwMeshStep", MeshLand = Folder + "JwMeshLand";
        const int FloorSteps = 6, FloorLands = 3;
        const float FloorStepGain = .5f, MarbleLandGain = .79f, MeshLandGain = .883f, GritLandGain = 1f, WetLandGain = 1f, WheelLandGain = .916f, CarpetLandGain = .519f, FrameLandGain = 1f;   // the middle of their three takes' volumes

        // A clock step longer than this (the first frame, a hitch, joining late) plays nothing.
        const float LongestStep = .5f;
        const int Voices = 24;
        // Seconds into the sieves' half round: they all turn at TurnAt; the chains draw tight TurnWarn before it. A jerk's
        // loudest moment comes JerkLead into its clip (bake.py's `lead`), so each starts that much early.
        const float Half = T.SieveT * .5f, TurnAt = T.SieveT * .25f, TurnWarn = .45f;
        static readonly float[] JerkLead = { .042f, .154f, .1f };
        const float FarJerk = .4f;                 // the second and third nearest sieves' jerks
        const float OffRest = .3f, LandRest = .12f, PitRest = .25f;
        // A loop follows the nearest sieve (or the ear along the shaft) no faster than this, so it never jumps ear to ear.
        const float Glide = 14f, GlideMost = 12f;

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> missing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            clips.Clear();
            missing.Clear();
            Enabled = true;
        }

        // For the check (RoyalJewelWorkshopSoundCheck): each one-off as it starts, how loud (0 .. 1 of its own volume).
        public event System.Action<string, Vector3, float> Heard;
        public static IEnumerable<string> Names => Volume.Keys;
        public static float LeadOf(string jerk) => JerkLead[jerk[jerk.Length - 1] - '0'];

        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly float[] busyUntil = new float[Voices];   // when each voice's last sound ends (game time)
        readonly int[] order = new int[T.LineSieves[0]];  // the sieves, nearest the ear first
        readonly float[] away = new float[T.LineSieves[0]];
        readonly Dictionary<string, int> lastTake = new Dictionary<string, int>();
        Transform frame;
        AudioSource roll, dust, shaft;
        int nextVoice;
        double before = double.NaN;
        float landFrom, offFrom, pitFrom;
        bool ready;

        void Start()
        {
            MarkFloors();
            if (!Enabled) return;
            frame = transform.Find(B.FrameName);
            if (frame == null) frame = transform;
            // the air between the lofts, which the lights cross, is the workshop's too (12-27: the sounds stopped out there)
            var section = GetComponentInParent<PawnRushSection>();
            if (section != null)
            {
                var hall = new Bounds();
                hall.SetMinMax(new Vector3(B.HallX0, B.VatFloor, 0f), new Vector3(B.HallX1, B.Ceiling - 6f, B.HallZ1));
                hall.center += section.transform.InverseTransformPoint(frame.position);
                section.HeardIn = hall;
            }
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Jewel workshop sound " + (i + 1));
                go.transform.SetParent(transform, false);
                voices[i] = Source(go, 2f, 18f);
                voices[i].volume = 1f;
            }
            roll = Loop("JwGemRoll", Sieve(0, 0.0), 1f, 9f);
            dust = Loop("JwSiftDust", Sieve(0, 0.0), 1f, 7f);
            shaft = Loop("JwSieveShaft", ShaftSpot(), 3f, 18f);
            FindClaws();
            FindLights();
            FindCarts();
            FindArms();
            FindStones();
            frame.gameObject.AddComponent<RoyalJewelWorkshopAmbience>();
            CourseHitSound.Heard += OnHeard;
            JewelSieveGems.CameDown += CameDown;
            JewelSieveGems.WentOff += WentOff;
            JewelSieveGems.Kicked += Kicked;
            KillVolume.Entered += Fell;
            ready = true;
        }

        void OnDestroy()
        {
            JewelSieveGems.CameDown -= CameDown;
            JewelSieveGems.WentOff -= WentOff;
            JewelSieveGems.Kicked -= Kicked;
            KillVolume.Entered -= Fell;
            CourseHitSound.Heard -= OnHeard;
            ForgetLights();
        }

        // A1 - A5, A7, A8: every PC marks its own copy; nothing is sent.
        void MarkFloors()
        {
            int marble = 0, nets = 0, others = 0;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                string n = c.name;
                if (n == "JW sieve bed")
                {
                    Floor(c, MeshStep, MeshLand, MeshLandGain);
                    nets++;
                }
                else if (n == "JW entry apron" || n == "JW north shelf" || n.StartsWith("JW yard (", System.StringComparison.Ordinal)
                         || n.StartsWith("JW polishing loft (", System.StringComparison.Ordinal))
                {
                    Floor(c, MarbleStep, MarbleLand, MarbleLandGain);
                    marble++;
                }
                else foreach (var (begins, sound, gain) in Floors)
                {
                    if (!n.StartsWith(begins, System.StringComparison.Ordinal)) continue;
                    Floor(c, Folder + sound + "Step", Folder + sound + "Land", gain);
                    others++;
                    break;
                }
            }
            var root = transform.Find(B.FrameName);
            int brass = MarkBrass(root != null ? root : transform);
            if (Application.isPlaying) Debug.Log($"[왕실 세공실 소리] 바닥: 대리석 {marble} · 체 그물 {nets} · 다른 재질 {others} · 놋쇠 {brass}");
        }

        // The rest, by how their colliders' names begin.
        static readonly (string begins, string sound, float landGain)[] Floors =
        {
            ("JW cutting loft (", "JwGrit", GritLandGain),
            ("JW grinding loft (", "JwWet", WetLandGain), ("JW grindstone step (", "JwWet", WetLandGain), ("JW trough ", "JwWet", WetLandGain),
            ("JW grindstone (stone)", "JwWheel", WheelLandGain),
            ("JW crown stand (", "JwCarpet", CarpetLandGain), ("JW crown stand", "JwCarpet", CarpetLandGain),
            ("JW catching frame floor", "JwFrame", FrameLandGain),
        };

        static void Floor(Collider c, string step, string land, float landGain)
        {
            var s = c.GetComponent<CourseSurfaceSound>();
            if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
            s.step = step;
            s.stepTakes = FloorSteps;
            s.stepGain = FloorStepGain;
            s.land = land;
            s.landTakes = FloorLands;
            s.landGain = landGain;
        }

        static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(name.IndexOf('/') < 0 ? Folder + name : name);   // another map's own by its path
            clips[name] = clip;
            if (clip == null && missing.Add(name)) Debug.LogWarning("[왕실 세공실 소리] 소리 파일이 없어 재생하지 않습니다: Resources/" + Folder + name);
            return clip;
        }

        static float VolumeOf(string name) => Volume.TryGetValue(name, out var v) ? v : name.StartsWith(Splash, System.StringComparison.Ordinal) ? SplashVolume : .5f;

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

        AudioSource Loop(string name, Vector3 at, float near, float far)
        {
            var clip = Clip(name);
            if (clip == null) return null;
            var go = new GameObject("Jewel workshop loop " + name);
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var a = Source(go, near, far);
            a.clip = clip;
            a.loop = true;
            a.Play();
            return a;
        }

        // A one-off at a world spot, heard `near` .. `far` metres; out of the listener's earshot it takes no voice, and a
        // new sound takes a voice that has finished (else the one that finishes first) - the clock tower's way.
        void Play(string name, Vector3 at, float near, float far, float gain = 1f, float pitch = 1f)
        {
            var clip = Clip(name);
            if (clip == null || (SectionSoundGate.EarOr(at) - at).sqrMagnitude > far * far) return;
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
        }

        // One of `name`0 .. `name`(takes - 1), never the same twice running.
        string Take(string name, int takes)
        {
            int take = Random.Range(0, takes);
            if (lastTake.TryGetValue(name, out int last) && take == last) take = (take + 1) % takes;
            lastTake[name] = take;
            return name + take;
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
            Rank(now);
            bool ticks = !double.IsNaN(before) && step > 0 && step < LongestStep;
            if (ticks) Sieves(before, now);
            Loops(now);
            Claws(now, Time.deltaTime);
            Lights(Time.deltaTime);
            Carts(ticks ? before : now, now, Time.deltaTime);
            Arms(ticks ? before : now, now);
            Stones(Time.deltaTime);
            Frames(Time.deltaTime);
            // a clock that stands still or is set back a little keeps its last time; one set far back starts from there (12-27:
            // from the online clock to a scene's own, every sound by the clock kept silent until it had caught up)
            if (double.IsNaN(before) || step > 0 || step < -LongestStep) before = now;
        }

        // ------------------------------------------------------------------ sign 1, the swinging sieves

        // The middle of sieve k's net at `now`, in the world (its swing alone; what it gives under a pawn is a few cm).
        Vector3 Sieve(int k, double now)
        {
            Vector2 at = T.SieveAt(0, k) + T.LineDir[0] * T.SieveShift(k, now);
            return frame.TransformPoint(new Vector3(at.x, 0f, at.y));
        }

        // The spot on the shaft over the sieves nearest the ear.
        Vector3 ShaftSpot()
        {
            Vector2 a = T.LineStart[0], b = a + T.LineDir[0] * T.LineLength(0);
            Vector3 ear = frame.InverseTransformPoint(SectionSoundGate.EarOr(frame.position));
            return frame.TransformPoint(new Vector3(Mathf.Clamp(ear.x, Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x)), B.ShaftY, a.y));
        }

        void Rank(double now)
        {
            for (int k = 0; k < order.Length; k++)
            {
                Vector3 at = Sieve(k, now);
                float d = (SectionSoundGate.EarOr(at) - at).sqrMagnitude;
                int i = k;
                for (; i > 0 && away[i - 1] > d; i--) { away[i] = away[i - 1]; order[i] = order[i - 1]; }
                away[i] = d;
                order[i] = k;
            }
        }

        void Sieves(double from, double to)
        {
            float a = (float)T.Mod(from, Half), b = (float)T.Mod(to, Half);
            if (Crossed(a, b, TurnAt - TurnWarn)) Play("JwSieveTurn", Sieve(order[0], to) + Vector3.up * 2.5f, 2f, 14f);
            // three takes, each on a sieve of its own (one take on all would only add up), dealt round turn by turn
            int turn = T.Wrap((long)System.Math.Floor(to / Half), JerkLead.Length);
            for (int take = 0; take < JerkLead.Length; take++)
            {
                if (!Crossed(a, b, TurnAt - JerkLead[take])) continue;
                int rank = (take + turn) % JerkLead.Length;
                Play("JwSieveJerk" + take, Sieve(order[rank], to) + Vector3.up, 2f, 16f, rank == 0 ? 1f : FarJerk);
            }
        }

        void Loops(double now)
        {
            Vector3 near = Sieve(order[0], now);
            // how fast the sieves swing, of their fastest: all alike (neighbours in opposite phase)
            float swing = Mathf.Abs((float)System.Math.Cos(2.0 * System.Math.PI * T.Mod(now, T.SieveT) / T.SieveT));
            float since = JewelSieveGems.SinceTurn(now), shaken = since < 0f ? 0f : Mathf.Exp(-since * 2.5f);
            Keep(roll, "JwGemRoll", near, Mathf.Lerp(.2f, 1f, swing));
            Keep(dust, "JwSiftDust", near + Vector3.down * 1.2f, Mathf.Lerp(.6f, 1f, shaken));
            Keep(shaft, "JwSieveShaft", ShaftSpot(), 1f);
        }

        static void Keep(AudioSource a, string name, Vector3 at, float gain)
        {
            if (a == null) return;
            Vector3 was = a.transform.position;
            a.transform.position = (at - was).sqrMagnitude > GlideMost * GlideMost ? at : Vector3.MoveTowards(was, at, Glide * Time.deltaTime);
            a.volume = VolumeOf(name) * gain;
        }

        // C2, C3, C5: what this PC's stones and nets do under the pawns it sees.
        void CameDown(JewelSieveGems from, Vector3 at, float hard)
        {
            if (!Mine(from) || Time.time < landFrom) return;
            landFrom = Time.time + LandRest;
            Play(Take("JwSieveLand", 3), at, 2f, 18f, Mathf.Lerp(.45f, 1f, hard));
        }

        void WentOff(JewelSieveGems from, Vector3 at)
        {
            if (!Mine(from) || Time.time < offFrom) return;
            offFrom = Time.time + OffRest;
            Play("JwSieveOff", at, 2f, 12f, 1f, Random.Range(.94f, 1.06f));
        }

        void Kicked(JewelSieveGems from, Vector3 at, float hard)
        {
            if (Mine(from)) Play(Take("JwGemKick", 4), at, 1f, 7f, Mathf.Lerp(.5f, 1f, hard), Random.Range(.92f, 1.08f));
        }

        bool Mine(JewelSieveGems from) => ready && from != null && from.transform.IsChildOf(transform);

        // D1 - D3: somebody falling into a dust pit, the vats or a trough, left where they went in (they are back at the checkpoint at once). Told
        // from where it is judged, as the carts' and pads' hits are (12-27): another PC is shown the body .1 s late and in steps, and
        // it is mostly back up before one of them has it in the water - the online check heard none of eleven splashes there.
        void Fell(ICharacterDriver driver, KillVolume volume)
        {
            if (!ready || !ObstacleClock.Authority || driver == null || volume == null || Time.time < pitFrom || !volume.transform.IsChildOf(transform)) return;
            bool dust = volume.name.StartsWith("JW dust pit ", System.StringComparison.Ordinal), vat = volume.name.StartsWith("JW polishing vats'", System.StringComparison.Ordinal);
            if (!dust && !vat && !volume.name.StartsWith("JW trough ", System.StringComparison.Ordinal)) return;
            pitFrom = Time.time + PitRest;
            var hips = driver.FollowTarget;
            Bounds pit = volume.Bounds;
            Vector3 at = pit.ClosestPoint(hips != null ? hips.position : pit.center);   // (if already carried back: the pit's near edge)
            at.y = pit.max.y;
            if (!dust)
            {
                at.y += T.WaterKill;   // the water's face
            }
            // C16: out of a claw's jaws, from high up
            CourseHitSound.Hit(driver as Component, vat ? FellVat : !dust ? FellTrough : Dropped(at) ? FellThud : FellDust, at, 1f);
        }
    }
}
