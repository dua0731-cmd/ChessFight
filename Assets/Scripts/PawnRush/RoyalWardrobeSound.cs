using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Random = UnityEngine.Random;
using B = ChessFight.PawnRush.RoyalWardrobeBuilder;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's sounds (R1154, 2026-12-26; the user, 12-25: "그리고 그 사운드 같은 것도 같이 작업해야 되는데" -> the last takes come
    // from a team member's paid tool, "우리가 할 때는 임시로 무료로 구현해서 넣어도 되겠다"; the list with every sound's reason:
    // Docs/PawnRush/PAWN_RUSH_ROYAL_WARDROBE_SFX.md). Made as the royal clock tower's are (RoyalClockTowerSound, R1098): every device is a
    // pure function of the shared obstacle clock (RoyalWardrobeRules), so each PC plays its sounds by reading that clock and nothing is
    // sent; a pawn knocked away is judged on one PC and goes out as a course hit (Gameplay.CourseHitSound); the closets' roof doors and hat
    // boxes are read from what the host sends (WardrobeDoors).
    //
    // TO CHANGE A SOUND, PUT A FILE IN Resources/RoyalWardrobeSfx WITH ITS NAME BELOW (several takes: a 1, 2, 3 behind the name; the floors'
    // takes count from 0). Nothing else is to be done: how loud a file is and where its blow falls are measured when it is loaded.
    //
    //   the closets     a roof door swinging up and down, the hat boxes coming down and going back. Until somebody is up a ladder a true
    //                   closet and a false one sound alike: not at all
    //   the galleries   the garment racks' wheels
    //   the west lane   the rings (their hole about to face the way, the faster the higher), the queen's staff (its tassel before a head comes
    //                   to a wall), the scepter (catching before it rolls back), the crown (its chain before it drops, the drop, the rise)
    //   the east lane   the tiaras on their rails, the scepter, the earrings (chiming faster before they swing out), the trunk (its hinge
    //                   before the lid slams, the slam, the shaking, the lid's rise)
    //   the shears      the blades' ring as they begin to open and as they stand open, their steel while they move, the click as they shut
    //   the robe        the irons (steam before one leaves an end, the glide, as fast as it goes), the folds pressed flat and rising again
    //   the rails       their rings turning, the maids' bulbs drawing in (the warning), the puffs
    //   the hits        iron, rack, ring, staff, tiara, earring, puff, on every PC
    //   the floors      velvet, hat boxes, walnut, brass, the shears' bosses; the ladders; the robes in one's hands
    //   the air         the room's quiet, the crystals of the chandelier nearest by, the steam over the ironing board
    //
    // Every source goes through SectionSoundGate (heard only in the wardrobe, times the effects volume). Added by RoyalWardrobeBuilder in play.
    public sealed class RoyalWardrobeSound : MonoBehaviour
    {
        const string Folder = "RoyalWardrobeSfx/";
        public static bool Enabled = true;
        // Every blow and call as a voice gets it, by its file, for tests and logs.
        public static event Action<string> Played;

        // ------------------------------------------------------------------ the sounds

        // One sound. Heard: how loud close by, at the settings' default effects volume (dBFS: the loudest .4 s of a take, the whole of a
        // loop; PAWN_RUSH_AUDIO.md section 0). Blow: its loudest moment falls on the device's moment, so it starts that much early; without
        // it the take starts at the moment.
        sealed class Sound
        {
            public float Heard;
            public bool Blow, Loop;
            public Take[] Takes;
        }

        sealed class Take
        {
            public string Path;
            public AudioClip Clip;
            public float Volume, Lead;
        }

        static Sound Blow(float heard) => new Sound { Heard = heard, Blow = true };
        static Sound Run(float heard) => new Sound { Heard = heard };
        static Sound Loop(float heard) => new Sound { Heard = heard, Loop = true };

        static readonly Dictionary<string, Sound> Sounds = new Dictionary<string, Sound>
        {
            // the closets and the galleries
            { "RwHatchUp", Run(-21f) }, { "RwHatchDown", Run(-24f) }, { "RwHatBoxSpill", Run(-21f) }, { "RwHatBoxBack", Run(-24f) },
            { "RwRackRoll", Loop(-30f) },
            // the west lane
            { "RwRingFace", Run(-23f) }, { "RwRingTurn", Loop(-32f) },
            { "RwStaffTassel", Run(-22f) },
            { "RwScepterCatch", Run(-23f) }, { "RwScepterRoll", Loop(-30f) },
            { "RwCrownChain", Run(-21f) }, { "RwCrownLand", Blow(-18f) }, { "RwCrownRise", Run(-24f) },
            // the east lane
            { "RwTiaraSlide", Loop(-32f) }, { "RwTiaraStop", Blow(-26f) },
            { "RwEarringRise", Run(-22f) }, { "RwEarringWhirl", Loop(-28f) },
            { "RwTrunkCreak", Run(-20f) }, { "RwTrunkSlam", Blow(-18f) }, { "RwTrunkShake", Run(-22f) }, { "RwTrunkLift", Run(-22f) },
            // the shears
            { "RwShearStrain", Run(-22f) }, { "RwShearMove", Loop(-30f) }, { "RwShearShut", Blow(-21f) },
            // the robe on the ironing board
            { "RwIronHiss", Run(-21f) }, { "RwIronGlide", Loop(-30f) }, { "RwFoldPress", Run(-28f) }, { "RwFoldRise", Run(-30f) },
            // the round rails and the maids
            { "RwRailTurn", Loop(-32f) }, { "RwBulbDraw", Run(-22f) }, { "RwPuffShort", Run(-21f) }, { "RwPuffLong", Run(-21f) },
            // the hits
            { "RwIronHit", Run(-18f) }, { "RwRackHit", Run(-20f) }, { "RwRingHit", Run(-20f) }, { "RwStaffHit", Run(-20f) }, { "RwTiaraPush", Run(-22f) },
            { "RwEarringHit", Run(-20f) }, { "RwPuffHit", Run(-20f) },
            // the floors and holds (Gameplay.CourseSurfaceSound plays them)
            { "RwVelvetStep", Run(-26f) }, { "RwVelvetLand", Run(-24f) }, { "RwHatBoxLand", Run(-23f) }, { "RwBossTap", Run(-26f) }, { "RwClimbCloth", Loop(-28f) },
            // the air
            { "RwHallTone", Loop(-36f) }, { "RwChandelier", Loop(-36f) }, { "RwPressRoom", Loop(-34f) },
        };

        // The wardrobe's kinds of course hit (CourseHitSound's `kind`, sent as a byte; the rook rampart uses 110 - 112): FirstHit and on, in this
        // order. A part that strikes is known by the beginning of its name (RoyalWardrobeBuilder.Names); the giant crown only pushes, and its fall is loud.
        public const int FirstHit = 120;
        static readonly (string part, string sound)[] Strikes =
        {
            ("RW iron ", "RwIronHit"), ("RW garment rack ", "RwRackHit"), ("RW ring ", "RwRingHit"), ("RW staff", "RwStaffHit"),
            ("RW tiara ", "RwTiaraPush"), ("RW earring ", "RwEarringHit"), ("RW perfume ", "RwPuffHit"), ("RW scent", "RwPuffHit"),
        };

        // Shared with the other maps, one take for one thing: a landing on boards, a wooden ladder climbed, brass under the feet (the volumes
        // from their own bakes: PortraitGallerySound, RoyalClockTowerSound).
        const string WoodLand = "PortraitGallerySfx/PgWoodLand", LadderClimb = "PortraitGallerySfx/PgClimbLadder", BrassStep = "RoyalClockTowerSfx/CtBrassStep",
                     BrassLand = "RoyalClockTowerSfx/CtBrassLand";
        const float WoodLandGain = 1f, LadderClimbGain = .892f, BrassStepGain = .5f, BrassLandGain = 1f;

        const float Effects = .8f;        // the settings' default effects volume, at which Heard is meant
        const float LongestLead = .7f;    // no take starts earlier than this before its blow
        const float LongestStep = .5f;    // a clock step longer than this (the first frame, a hitch, joining late) plays nothing
        const int Voices = 20, MostTakes = 6;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var s in Sounds.Values) s.Takes = null;
            Enabled = true;
        }

        // A sound's files: its name alone, or with a number behind it.
        static Take[] Takes(string name)
        {
            var s = Sounds[name];
            if (s.Takes != null) return s.Takes;
            var found = new List<Take>();
            for (int i = -1; i < MostTakes; i++)
            {
                string path = Folder + name + (i < 0 ? "" : i.ToString());
                var clip = Resources.Load<AudioClip>(path);
                if (clip == null) continue;
                var take = new Take { Path = path, Clip = clip };
                Measure(take, s);
                found.Add(take);
            }
            if (found.Count == 0) Debug.LogWarning("[옷방 소리] 소리 파일이 없어 재생하지 않습니다: " + name);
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

        // A loop that is there all the time and heard while it is wanted, at a place that may move.
        sealed class Hum
        {
            public AudioSource Source;
            public float Full, Fade;

            // want: 0 .. 1 of its volume
            public void Go(Vector3 at, float want, float pitch = 1f)
            {
                Source.transform.position = at;
                Source.pitch = pitch;
                float v = Source.volume = Mathf.MoveTowards(Source.volume, want * Full, Full * Time.deltaTime / Fade);
                if (v > 0f && !Source.isPlaying) Source.Play();
                else if (v <= 0f && Source.isPlaying) Source.Stop();
            }
        }

        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly float[] busyUntil = new float[Voices];   // when each voice's last sound ends (game time)
        int nextVoice;
        WardrobeRound round;
        WardrobeDoors doors;
        WardrobeScent scent;
        readonly double[] scentSince = new double[R.BottleCount];   // each of the tray's bottles as it was at the last frame
        int[] doorPhase;          // each closet as it was at the last frame: what it does, and for how long
        float[] doorSince;
        SectionBeat[] beats;
        Hum[] racks, rings, scepters, tiaras, shears, irons, rails;
        Hum earrings, press, crystals, tone;
        double before = double.NaN, from, to;   // the clock at the last frame; the step being played
        bool ready;

        int Seed => round != null ? round.Seed : 1;

        void Start()
        {
            MarkSurfaces();
            if (!Enabled) return;
            for (int i = 0; i < Voices; i++)
            {
                voices[i] = Source("RW sound " + (i + 1), 3f, 30f);
                voices[i].volume = 1f;
            }
            round = GetComponentInChildren<WardrobeRound>(true);
            beats = B.Beats();
            doors = GetComponentInChildren<WardrobeDoors>(true);
            int closets = doors != null ? doors.Count : 0;
            doorPhase = new int[closets];
            doorSince = new float[closets];
            for (int i = 0; i < closets; i++)
            {
                doorPhase[i] = doors.Phase(i);
                doorSince[i] = doors.Since(i);
            }

            scent = GetComponentInChildren<WardrobeScent>(true);
            for (int i = 0; i < scentSince.Length; i++) scentSince[i] = scent != null ? scent.Since(i) : -1;

            racks = Many(R.Storeys, "RwRackRoll", 3f, 22f, .25f);
            rings = Many(R.RingCount, "RwRingTurn", 2f, 13f, .3f);
            scepters = Many(R.Lanes, "RwScepterRoll", 3f, 18f, .2f);
            tiaras = Many(R.TiaraCount, "RwTiaraSlide", 2f, 13f, .2f);
            shears = Many(R.ShearCount, "RwShearMove", 5f, 34f, .25f);
            irons = Many(R.IronCount, "RwIronGlide", 3f, 24f, .15f);
            rails = Many(R.RailCount, "RwRailTurn", 5f, 26f, .5f);
            earrings = Humming("RwEarringWhirl", 3f, 22f, .3f);
            press = Humming("RwPressRoom", 8f, 28f, 1f);
            crystals = Humming("RwChandelier", 7f, 20f, 1f);
            tone = Humming("RwHallTone", 1f, 500f, 1.5f);
            if (tone != null) tone.Source.spatialBlend = 0f;
            YardKit.HitGiven += Gave;
            CourseHitSound.Heard += OnHeard;
            ready = true;

            int files = 0;
            foreach (string name in Sounds.Keys) if (Takes(name).Length > 0) files++;
            Debug.Log($"[옷방 소리] 소리 {Sounds.Count}가지 가운데 파일이 있는 것 {files}");
        }

        void OnDestroy()
        {
            YardKit.HitGiven -= Gave;
            CourseHitSound.Heard -= OnHeard;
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

        // A loop heard `near` .. `far` metres, faded over `fade` seconds. Null without a file.
        Hum Humming(string name, float near, float far, float fade)
        {
            var takes = Takes(name);
            if (takes.Length == 0) return null;
            var a = Source("RW sound: " + name, near, far);
            a.clip = takes[0].Clip;
            a.loop = true;
            a.time = Random.value * a.clip.length;   // two of a kind do not run in step
            return new Hum { Source = a, Full = takes[0].Volume, Fade = fade };
        }

        Hum[] Many(int count, string name, float near, float far, float fade)
        {
            var hums = new Hum[count];
            for (int i = 0; i < count; i++) hums[i] = Humming(name, near, far, fade);
            return hums;
        }

        // The floors' steps and landings, the climbs. Every PC marks its own copy.
        void MarkSurfaces()
        {
            int floors = 0, climbs = 0;
            var cloth = Takes("RwClimbCloth");
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                string n = c.name;
                if (n.StartsWith("RW chest ", StringComparison.Ordinal) || n == B.Names.IronBoard || n == B.Names.IronNose || n == B.Names.RidgeBody || n == B.Names.RobeBulk || n == B.Names.RobeFur || n == B.Names.RobeCloth || n == B.Names.StaffTray)
                {
                    Stepped(c, "RwVelvetStep");
                    Landed(c, "RwVelvetLand");
                }
                else if (n.StartsWith("RW hat box ", StringComparison.Ordinal)) Landed(c, "RwHatBoxLand");
                else if (n.StartsWith("RW shears boss ", StringComparison.Ordinal))
                {
                    Stepped(c, "RwBossTap");
                    Landing(c, BrassLand, 3, BrassLandGain);
                }
                else if (n == B.Names.BladeBody || n == B.Names.ShankBody || n == B.Names.LoopBody || n == B.Names.ScepterShaft || n == B.Names.ScepterOrb)
                {
                    Stepping(c, BrassStep, 6, BrassStepGain);
                    Landing(c, BrassLand, 3, BrassLandGain);
                }
                else if (Walnut(n))
                {
                    if (c.GetComponent<WoodFloor>() == null) c.gameObject.AddComponent<WoodFloor>();
                    Landing(c, WoodLand, 3, WoodLandGain);
                }
                else if (n.StartsWith("Climb ladder ", StringComparison.Ordinal)) Climbed(c, LadderClimb, LadderClimbGain);
                else if (cloth.Length > 0 && (n.StartsWith("Climb robe ", StringComparison.Ordinal) || n.StartsWith(B.Names.StaffWall, StringComparison.Ordinal)))
                    Climbed(c, cloth[0].Path, cloth[0].Volume);
            }
            Debug.Log($"[옷방 소리] 소리 나는 바닥 {floors} · 오르는 면 {climbs}");

            // The closets' roofs (the top gallery is marble) and the doors in them.
            bool Walnut(string n)
            {
                if (n == B.Names.LidBody) return true;
                for (int k = 1; k < R.Storeys; k++) if (n.StartsWith(B.Names.Gallery(k), StringComparison.Ordinal)) return true;
                return false;
            }

            void Stepped(Collider c, string name)
            {
                var takes = Takes(name);
                if (takes.Length > 0) Stepping(c, Folder + name, takes.Length, Even(takes));
            }

            void Landed(Collider c, string name)
            {
                var takes = Takes(name);
                if (takes.Length > 0) Landing(c, Folder + name, takes.Length, Even(takes));
            }

            void Stepping(Collider c, string files, int takes, float gain)
            {
                var s = Surface(c);
                s.step = files;
                s.stepTakes = takes;
                s.stepGain = gain;
            }

            void Landing(Collider c, string files, int takes, float gain)
            {
                var s = Surface(c);
                s.land = files;
                s.landTakes = takes;
                s.landGain = gain;
                floors++;
            }

            void Climbed(Collider c, string clip, float gain)
            {
                var s = Surface(c);
                s.climb = clip;
                s.climbGain = gain;
                climbs++;
            }
        }

        // One volume for all of a floor's takes.
        static float Even(Take[] takes)
        {
            float sum = 0f;
            foreach (var t in takes) sum += t.Volume;
            return sum / takes.Length;
        }

        static CourseSurfaceSound Surface(Collider c)
        {
            var s = c.GetComponent<CourseSurfaceSound>();
            return s != null ? s : c.gameObject.AddComponent<CourseSurfaceSound>();
        }

        // ------------------------------------------------------------------ playing

        // A spot in the section's frame (the Rules' coordinates), in the world; and the listener's in the section's.
        Vector3 W(double x, double y, double z) => transform.TransformPoint(new Vector3((float)x, (float)y, (float)z));
        Vector3 Ear => transform.InverseTransformPoint(SectionSoundGate.EarOr(transform.position));

        // Plays a sound if its moment came in this step: `mark` seconds into a cycle of `cycle` seconds that starts at clock time `start` (all
        // of it as the device's own times count it: online the clock is Unix seconds, and a cycle a hair off would drift by minutes). Takes
        // take turns, each starting as much before the moment as its blow comes into it.
        void Once(string name, double start, double cycle, double mark, Vector3 at, float near, float far, float pitch = 1f)
        {
            var takes = Takes(name);
            for (int i = 0; i < takes.Length; i++)
            {
                double first = start + mark - takes[i].Lead, turn = Math.Floor((to - first) / cycle);
                if (first + turn * cycle > from && (int)R.Wrap(turn, takes.Length) == i) Play(takes[i], at, near, far, 1f, pitch);
            }
        }

        // One of a sound's takes, now.
        void Now(string name, Vector3 at, float near, float far, float gain = 1f, float pitch = 1f)
        {
            var takes = Takes(name);
            if (takes.Length > 0) Play(takes[Random.Range(0, takes.Length)], at, near, far, gain, pitch);
        }

        // A take at a world spot, heard `near` .. `far` metres; out of the listener's earshot it takes no voice, and a new sound takes a voice
        // that has finished, else the one that finishes first (the clock tower's way).
        void Play(Take take, Vector3 at, float near, float far, float gain, float pitch)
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
            double now = ObstacleClock.Now, step = now - before;
            if (step > 0 && step < LongestStep)
            {
                from = before;
                to = now;
                WestLane();
                EastLane();
                Shears();
                Irons();
                Folds();
                Perfume();
            }
            Closets();
            Scent();
            Hums(now);
            Air();
            // A clock that stands still keeps its last time; one set back (the prefab tests' online clock turned off again, a film's next
            // scene) goes on from there, or nothing would sound until it has caught up.
            if (double.IsNaN(before) || step > 0 || step < -LongestStep) before = now;
        }

        // ------------------------------------------------------------------ the devices

        // The tray's scent bottles, by how long ago each one's bulb was pressed.
        void Scent()
        {
            if (scent == null) return;
            for (int i = 0; i < scentSince.Length; i++)
            {
                double last = scentSince[i], since = scentSince[i] = scent.Since(i);
                if (since < 0) continue;
                if (last < 0 || since < last - .5) { last = -1; Now("RwBulbDraw", W(R.BulbX(i), R.ChestY + R.BulbUp, R.BulbZ(i)), 5f, 32f); }
                if (last < R.ScentSwell && since >= R.ScentSwell) Now("RwPuffShort", W(R.BottleX[i], R.ChestY + R.NozzleUp, R.BottleZ), 5f, 34f);
            }
        }

        // The roof doors and the hat boxes, by what each closet does and how long it has done so.
        void Closets()
        {
            const float spills = (float)R.PileDelay, returns = (float)(R.PileDelay + R.PileSeconds + R.PileHold);
            for (int i = 0; i < doorPhase.Length; i++)
            {
                int phase = doors.Phase(i), storey = R.WardrobeStorey(i);
                float since = doors.Since(i), last = phase == doorPhase[i] ? doorSince[i] : -1f;
                Vector3 at = W(R.WardrobeX[storey][R.WardrobeSlot(i)], R.GalleryY(storey) + 1.6, R.StoreyFrontZ(storey) + .8);
                if (doors.True(i))
                {
                    if (last < 0f && phase == R.DoorOpen) Now("RwHatchUp", at, 3f, 24f);
                    else if (last < 0f && phase == R.DoorClosing) Now("RwHatchDown", at, 3f, 20f);
                }
                else if (phase == R.DoorOpen)
                {
                    if (last < spills && since >= spills) Now("RwHatBoxSpill", at, 3f, 26f);
                    if (last < returns && since >= returns) Now("RwHatBoxBack", at, 3f, 20f);
                }
                doorPhase[i] = phase;
                doorSince[i] = Mathf.Max(last, since);
            }
        }

        static readonly float[] Quick = { .86f, 1f, 1.18f };   // a ring's pitch at its three speeds

        void WestLane()
        {
            const double faces = .3, tassel = .8;
            for (int i = 0; i < R.RingCount; i++)
                if (Math.Floor(R.RingFace(i, from + faces, Seed) / 180) != Math.Floor(R.RingFace(i, to + faces, Seed) / 180))
                    Now("RwRingFace", Ring(i), 2f, 14f, 1f, Quick[R.RingPace(i, to, Seed)]);

            // The staff's two heads come to the two long walls at once: the wall nearer the listener is heard for both.
            double mid = R.LaneMid(R.LaneWest), wall = mid + (Ear.x < mid ? -1 : 1) * R.StaffReach;
            Once("RwStaffTassel", 0, R.StaffPeriod / 2, R.StaffPeriod / 4 - tassel, W(wall, R.ChestY, R.StaffZ), 2f, 17f);
            Scepter(R.LaneWest);

            Vector3 crown = W(mid, R.ChestY + 1, R.CrownZ);
            Once("RwCrownChain", 0, R.CrownCycle, R.CrownRise + R.CrownUp - R.CrownCue, crown, 4f, 26f);
            Once("RwCrownLand", 0, R.CrownCycle, R.CrownRise + R.CrownUp + R.CrownDrop, crown, 4f, 34f);
            Once("RwCrownRise", 0, R.CrownCycle, 0, crown, 3f, 22f);
        }

        void EastLane()
        {
            for (int i = 0; i < R.TiaraCount; i++) Once("RwTiaraStop", (.25 - R.TiaraPhase[i]) * R.TiaraPeriod[i], R.TiaraPeriod[i] / 2, 0, Tiara(i, to), 2f, 14f);
            Scepter(R.LaneEast);
            Once("RwEarringRise", 0, R.EarringCycle, R.EarringSlow - 1, Earrings, 3f, 22f);

            const double shut = R.TrunkOpen + R.TrunkSlam;
            Vector3 trunk = W(R.LaneMid(R.LaneEast), R.ChestY + 1.4, (R.TrunkZ0 + R.TrunkZ1) / 2);
            Once("RwTrunkCreak", 0, R.TrunkCycle, R.TrunkOpen - R.TrunkCue, trunk, 6f, 30f);
            Once("RwTrunkSlam", 0, R.TrunkCycle, shut, trunk, 7f, 42f);
            Once("RwTrunkShake", 0, R.TrunkCycle, shut, trunk, 6f, 30f);
            Once("RwTrunkLift", 0, R.TrunkCycle, shut + R.TrunkShut, trunk, 6f, 30f);
        }

        void Scepter(int lane)
        {
            if (R.ScepterRate(lane, from + R.RollCue) >= 0 != R.ScepterRate(lane, to + R.RollCue) >= 0) Now("RwScepterCatch", Shaft(lane), 2f, 18f);
        }

        void Shears()
        {
            for (int i = 0; i < R.ShearCount; i++)
            {
                double start = -R.ShearLead[i];
                Vector3 screw = W(R.ShearX, R.ShearY, R.ShearZ[i]);
                Once("RwShearStrain", start, R.ShearCycle, R.ShearShut, screw, 5f, 36f);
                Once("RwShearStrain", start, R.ShearCycle, R.ShearShut + R.ShearOpening, screw, 5f, 36f, 1.08f);
                Once("RwShearShut", start, R.ShearCycle, 0, screw, 5f, 38f);
            }
        }

        // The oval iron never stops: its glide is its warning.
        void Irons()
        {
            for (int i = 0; i < R.IronCount; i++)
                if (i != R.IronOval) Once("RwIronHiss", R.IronLag[i], R.IronSlide[i] + R.IronDwell[i], -R.IronCue, Iron(i, to), 4f, 28f);
        }

        // Of all the folds an iron presses flat in this step, and of all that rise again, the one nearest the listener.
        void Folds()
        {
            const float reach = 12f;
            Vector3 ear = Ear;
            if (Mathf.Abs(ear.y - (float)R.BoardY) > reach || ear.z < R.BoardZ0 - reach || ear.z > R.BoardZ1 + reach) return;
            Vector3 flat = ear, up = ear;
            float flatFar = reach * reach, upFar = flatFar;
            for (int row = 0; row < R.RidgeRows; row++)
                for (int col = 0; col < R.RidgeCols; col++)
                {
                    var at = new Vector3((float)R.RidgeX(col), (float)R.BoardY, (float)R.RidgeZ(row));
                    float d = (at - ear).sqrMagnitude;
                    if (d >= flatFar && d >= upFar) continue;
                    double was = R.RidgeFlat(row, col, from), now = R.RidgeFlat(row, col, to);
                    if (was <= 0 && now > 0 && d < flatFar) { flatFar = d; flat = at; }
                    if (was >= 1 && now < 1 && d < upFar) { upFar = d; up = at; }
                }
            if (flat != ear) Now("RwFoldPress", transform.TransformPoint(flat), 2f, reach);
            if (up != ear) Now("RwFoldRise", transform.TransformPoint(up), 2f, reach);
        }

        void Perfume()
        {
            for (int rail = 0; rail < R.RailCount; rail++)
                for (int side = -1; side <= 1; side += 2)
                {
                    double period = R.SprayPeriod[rail], start = R.SprayLag[rail] + (side > 0 ? period / 2 : 0);
                    Vector3 nozzle = W(side * R.NozzleX, R.NozzleY(rail), R.RailZ(rail));
                    Once("RwBulbDraw", start, period, -R.SprayWarn, nozzle, 5f, 32f);
                    Once(rail == 0 ? "RwPuffShort" : "RwPuffLong", start, period, 0, nozzle, 5f, 34f);
                }
        }

        // Where the moving parts are.
        Vector3 Ring(int i) => W(R.RingX(i), R.ChestY + R.RingRise, R.RingZ[i]);
        Vector3 Shaft(int lane)   // the spot nearest the listener
        {
            double along = Math.Max(0, Math.Min(R.ScepterLong(lane), R.ScepterAlong(lane, Ear.x, Ear.z)));
            return W(R.ScepterX(lane, along), R.ScepterY, R.ScepterZ(lane, along));
        }
        Vector3 Tiara(int i, double t) => W(R.LaneMid(R.LaneEast) + R.TiaraX(i, t), R.ChestY + .4, R.TiaraZ[i]);
        Vector3 Earrings => W(R.LaneMid(R.LaneEast), R.ChestY + 1.5, R.EarringZ);
        Vector3 Iron(int i, double t) => W(R.IronXAt(i, t), R.BoardY + .5, R.IronZAt(i, t));

        // The loops, by how fast their device goes now.
        void Hums(double now)
        {
            const double dt = .05;
            for (int g = 0; g < racks.Length; g++)
            {
                double x = R.RackX(g, now), speed = Math.Abs(R.RackX(g, now + dt) - x) / dt;
                racks[g]?.Go(W(x, R.GalleryY(g) + .5, R.GalleryZ0(g) + R.RackStrip / 2), Share(speed, R.RackSpeed));
            }
            for (int i = 0; i < rings.Length; i++) rings[i]?.Go(Ring(i), 1f, Quick[R.RingPace(i, now, Seed)]);
            for (int lane = 0; lane < scepters.Length; lane++)
            {
                float rate = Share(Math.Abs(R.ScepterRate(lane, now)), 90);
                scepters[lane]?.Go(Shaft(lane), rate, Mathf.Lerp(.85f, 1.1f, rate));
            }
            for (int i = 0; i < tiaras.Length; i++)
            {
                float rate = Share(Math.Abs(R.TiaraX(i, now + dt) - R.TiaraX(i, now)) / dt, R.TiaraFastest(i));
                tiaras[i]?.Go(Tiara(i, now), rate, Mathf.Lerp(.9f, 1.05f, rate));
            }
            float whirl = (float)R.EarringShare(now);
            earrings?.Go(Earrings, .3f + .7f * whirl, .85f + .25f * whirl);
            for (int i = 0; i < shears.Length; i++)
            {
                float rate = Share(Math.Abs(R.ShearRate(i, now)), 1.5 * R.ShearOpen / R.ShearOpening);
                shears[i]?.Go(W(R.ShearX, R.ShearY, R.ShearZ[i]), rate, Mathf.Lerp(.9f, 1.08f, rate));
            }
            for (int i = 0; i < irons.Length; i++)
            {
                float rate = Share(R.IronSpeed(i, now), 6);
                irons[i]?.Go(Iron(i, now), rate, Mathf.Lerp(.88f, 1.1f, rate));
            }
            for (int rail = 0; rail < rails.Length; rail++) rails[rail]?.Go(W(0, R.RestY(rail + 1) + R.RobeTall, R.RailZ(rail)), 1f);

            static float Share(double speed, double most) => Mathf.Clamp01((float)(speed / most));
        }

        // ------------------------------------------------------------------ the air

        // The room's quiet stays at the spot of the section's beats nearest the listener: SectionSoundGate counts a source there as the
        // wardrobe's and fades it out past it (one outside every beat would be heard in the next section too).
        void Air()
        {
            Vector3 ear = Ear, at = ear;
            float best = float.MaxValue;
            foreach (var beat in beats)
            {
                Vector3 p = Vector3.Max(beat.min, Vector3.Min(beat.max, ear));
                float d = (p - ear).sqrMagnitude;
                if (d < best) { best = d; at = p; }
            }
            tone?.Go(transform.TransformPoint(at), 1f);
            press?.Go(W(0, R.BoardY + 1, Mathf.Clamp(ear.z, (float)R.BoardZ0, (float)R.BoardZ1)), 1f);

            // The chandelier nearest the listener, of those that hang down the middle of the room.
            const float first = 13.34f, apart = 9.314f, count = 17f, hangs = 23.6f;
            float n = Mathf.Clamp(Mathf.Round((ear.z - first) / apart), 0f, count - 1f);
            crystals?.Go(W(0, hangs, first + apart * n), 1f);
        }

        // ------------------------------------------------------------------ the hits

        // On the PC that gave the knock-back.
        void Gave(ICharacterDriver who, Component by, Vector3 push, float down)
        {
            if (by == null || !by.transform.IsChildOf(transform) || !(who is Component c) || c == null) return;
            int kind = Array.FindIndex(Strikes, s => by.name.StartsWith(s.part, StringComparison.Ordinal));
            if (kind >= 0) CourseHitSound.Hit(c, FirstHit + kind, who.FollowTarget != null ? who.FollowTarget.position : c.transform.position, down > 0f ? 1f : .6f);
        }

        // At once on the PC that gave it, on every other as it draws it.
        void OnHeard(int kind, Vector3 at, float strength)
        {
            int i = kind - FirstHit;
            if (ready && i >= 0 && i < Strikes.Length) Now(Strikes[i].sound, at, 3f, 28f, Mathf.Lerp(.7f, 1f, strength));
        }
    }
}
