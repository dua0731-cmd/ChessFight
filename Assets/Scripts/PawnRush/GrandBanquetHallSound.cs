using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;

namespace ChessFight.PawnRush
{
    // R844 (user 11-26: "대연회장 사운드 작업 읽고 시작해", after the R843 design Docs/PawnRush/PAWN_RUSH_BANQUET_HALL_SFX.md):
    // the grand banquet hall's sounds - the design's first and second tiers (the six cue sounds and twelve device sounds).
    // Before this the hall had only the hearths' crackle (seoungtest's dressing). Every device is a pure function of the
    // shared obstacle clock, so each sound is played on every PC at the same moment by reading that clock here - nothing
    // is sent, the protocol is as it was. As the observatory's RoyalObservatorySound (R742):
    //   waiters (4)        the kitchen half-door's flap as each tray comes through it; their plate stacks clink (loops)
    //   tablecloth trick   a magic spell charging up as the cloth turns red (2 s; was a drum roll), the pull (cymbal + cloth snap), a whoosh on every
    //                      pawn thrown, the cloth's flap as it is laid again
    //   cloche lifts (2)   a service bell 0.6 s before the cloche comes down (at the table: lower at the dais), the clang
    //                      as it meets the platter, the hoist while it rises / goes down, a ring as it lifts off
    //   waltz lamps        two glockenspiel notes as the boarding lamps light (the stage's alighting lamps: higher)
    //   the waltz          a music-box whirr and silk on the three couples nearest the listener (loops)
    //   stage curtain      the conductor's three taps a second before it opens; the rail and velvet while it moves
    //   chocolate fountain its heavy pour (loop)
    //   chandeliers (10)   a crystal tinkle at each end of each rope's swing (where the next one is caught)
    //   the hall           room tone (2D). (The balcony's fanfare is gone: R1176, the user's word.)
    // R845 이어서 (user 11-26 "나머지 사운드 작업 시작"), the design's third tier:
    //   stage curtain      a soft deep thud as its halves meet again (the cycle's end)
    //   great chandelier   the quiet shimmer of its crystals (loop) - the resting place heard as one
    //   guests (west row)  spoons on glasses as the cloth lands back under the ware (the trick's cycle end)
    //   double basses      a low string boom when any pawn bumps one (each PC from what it sees: nothing sent)
    //   chocolate          sticky footsteps on the fountain's bowl and tiers (ChocolateFloor, PawnRushStepSfx)
    //                      12-27: and a sticky climb up them (BhChocoClimb: CourseSurfaceSound, PawnRushClimbSfx)
    // R1027: the curtain stands open for good (no taps, no rail, no thud: its clock stands still), and the timpani -
    //   kettledrums        a boom as the timpanist strikes each (its LaunchPad fires on the clock); R1040 (user 12-09
    //                      "이 소리로 넣어주고") the user's own take, BhTimpani (bake_timpani.py): the small north drum
    //                      C3, the big south one a fourth under it. A checkout without the take (its LFS file not
    //                      there) plays R1027's stand-in, the double bass's boom pitched down.
    // R1045 (the user 12-09: "커튼은 이제 의미 없으니 없애주고"): the curtain and the double basses are gone, and their
    //   sounds with them - the curtain's taps, rail and thud and the basses' boom when bumped (BhCurtainCue, BhCurtainDraw,
    //   BhCurtainMeet stay in the folder, unplayed; BhBassBump is still the timpani's stand-in).
    // Clips: Resources/BanquetHallSfx (ArtSource/PawnRush/BanquetHall/Sound: ElevenLabs takes, bake.py). Every source
    // goes through SectionSoundGate (heard only in the hall, times the effects volume). Added by GrandBanquetHallBuilder
    // in play; works on the grey box (main) and on the dressed hall (seoungtest) alike.
    public sealed class GrandBanquetHallSound : MonoBehaviour
    {
        const string Folder = "BanquetHallSfx/";
        public static bool Enabled = true;

        // (11-26: the user picked the takes by ear on the listening page - picks.json; the pull mixes two takes.)
        // AudioSource volumes from bake.py (`vol`: heard close at the default effects volume as PAWN_RUSH_AUDIO.md
        // section 0 asks; 1 where the take is quieter).
        static readonly Dictionary<string, float> Volume = new Dictionary<string, float>
        {
            { "BhDrumRoll", .425f }, { "BhMagicBuild", .606f }, { "BhClothPull", 1f }, { "BhServiceBell", .771f }, { "BhClocheShut", 1f },
            { "BhLampChime", .856f },
            { "BhHallAmbience", .249f }, { "BhKitchenDoor", .526f }, { "BhTrayClink", 1f }, { "BhClothThrown", .657f },
            { "BhClothLay", .535f }, { "BhClocheOpen", .718f }, { "BhHoistLoop", 1f }, { "BhGownLoop", .556f },
            { "BhChocolateLoop", .395f }, { "BhChandelierSwing", .61f },
            { "BhGreatChandelier", .317f }, { "BhGuestsToast", .416f }, { "BhBassBump", .271f },
            { "BhTimpani", .852f },   // R1040: bake_timpani.py, heard at -20 dB
            { "BhChocoClimb", .558f },   // 12-27: bake_choco_climb.py, heard at -27 dB (CourseSurfaceSound.climbGain)
        };

        // A clock step longer than this (the first frame, a hitch, joining late) plays nothing.
        const float LongestStep = .5f;
        const int Voices = 14, GownLoops = 3;
        const string ClimbClip = "BhChocoClimb";
        // Pitches in F major over the take as baked (design section 4): the bell a little lower at the dais, the stage's
        // lamps a major third over the dais's.
        const float BellAtDais = .84f, StageLamp = 1.26f;

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> missing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            clips.Clear();
            missing.Clear();
            Enabled = true;
        }

        sealed class Lift { public ClocheLift platter; public Loop hoist; public float last; }
        sealed class Lamp { public ClockLamp lamp; public Vector3 at; public float pitch; public bool was; }
        sealed class Swing { public RopeLine rope; public float last, rate; }
        sealed class Drum { public LaunchPad pad; public Vector3 at; public string clip; public float pitch, last; }
        sealed class Loop { public AudioSource a; public float volume; }

        readonly List<BanquetWaiter> waiters = new List<BanquetWaiter>();
        readonly List<Lift> lifts = new List<Lift>();
        readonly List<Lamp> lamps = new List<Lamp>();
        readonly List<Swing> swings = new List<Swing>();
        readonly List<Drum> drums = new List<Drum>();
        readonly List<WaltzCouple> couples = new List<WaltzCouple>();
        readonly List<Loop> gowns = new List<Loop>();
        readonly AudioSource[] voices = new AudioSource[Voices];
        int nextVoice;

        TableclothTrick trick;
        Transform frame;
        AudioListener ear;
        double before = double.NaN;
        bool ready;

        void Start()
        {
            if (!Enabled) return;
            var section = GetComponentInParent<PawnRushSection>();
            frame = section != null ? section.transform : transform;
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Banquet sound " + (i + 1));
                go.transform.SetParent(transform, false);
                voices[i] = Source(go, 3f, 30f);
                voices[i].volume = 1f;
            }
            int started = 0;

            GetComponentsInChildren(true, waiters);
            foreach (var w in waiters)
            {
                var tray = new GameObject("Tray clink spot");
                tray.transform.SetParent(w.transform, false);
                tray.transform.localPosition = new Vector3(0f, B.TrayY + .6f, 0f);
                AddLoop(tray.transform, "BhTrayClink", 2f, 14f, .94f + .04f * started, started++);
            }

            trick = GetComponentInChildren<TableclothTrick>(true);
            if (trick != null) trick.Threw += Thrown;

            foreach (var lift in GetComponentsInChildren<ClocheLift>(true))
            {
                if (lift.Which != ClocheLift.Part.Platter) continue;
                var spot = new GameObject("Hoist spot");
                spot.transform.SetParent(lift.transform, false);
                spot.transform.localPosition = Vector3.up * .8f;
                var hoist = AddLoop(spot.transform, "BhHoistLoop", 3f, 24f, 1f, started++);
                if (hoist != null) hoist.a.volume = 0f;
                lifts.Add(new Lift { platter = lift, hoist = hoist });
            }

            // Both lamps of a pair light together: one chime between them.
            var pairs = new Dictionary<string, Lamp>();
            foreach (var lamp in GetComponentsInChildren<ClockLamp>(true))
            {
                var post = lamp.transform.parent;
                string pair = post != null ? post.name.Substring(0, post.name.Length - 2) : lamp.name;
                if (pairs.TryGetValue(pair, out var known))
                {
                    known.at = (known.at + lamp.transform.position) * .5f;
                    continue;
                }
                var l = new Lamp { lamp = lamp, at = lamp.transform.position, pitch = pair.Contains("alighting") ? StageLamp : 1f };
                pairs[pair] = l;
                lamps.Add(l);
            }

            foreach (var rope in GetComponentsInChildren<RopeLine>(true))
                if (rope.name.StartsWith("BH chandelier")) swings.Add(new Swing { rope = rope, last = rope.Angle(ObstacleClock.Now) });

            // R1027: the kettledrums' heads (their LaunchPads); R1040: struck with their own take, or the stand-in without it
            bool own = Has(TimpaniClip);
            if (!own) Debug.LogWarning("[대연회장 소리] 팀파니 소리 파일이 없어 콘트라베이스 소리로 대신합니다: Resources/" + Folder + TimpaniClip);
            foreach (var pad in GetComponentsInChildren<LaunchPad>(true))
                if (pad.name.StartsWith("BH timpano", System.StringComparison.Ordinal))
                {
                    bool north = pad.name.Contains(" N ");
                    drums.Add(new Drum { pad = pad, at = pad.transform.position + Vector3.up * .4f, last = pad.SecondsToFire,
                                         clip = own ? TimpaniClip : "BhBassBump",
                                         pitch = own ? (north ? TimpanoN : TimpanoS) : (north ? StandInN : StandInS) });
                }

            GetComponentsInChildren(true, couples);
            for (int i = 0; i < GownLoops && i < couples.Count; i++)
            {
                var go = new GameObject("Waltz couple spot " + (i + 1));
                go.transform.SetParent(transform, false);
                var loop = AddLoop(go.transform, "BhGownLoop", 2f, 12f, .96f + .04f * i, started++);
                if (loop != null) gowns.Add(loop);
            }

            var fountain = new GameObject("Chocolate fountain spot");
            fountain.transform.SetParent(transform, false);
            fountain.transform.position = frame.TransformPoint(new Vector3(B.Fountain.x, B.TierTop[0], B.Fountain.y));
            AddLoop(fountain.transform, "BhChocolateLoop", 4f, 30f, 1f, started++);

            // R845 이어서: the great chandelier's crystals, over its dish
            var great = new GameObject("Great chandelier spot");
            great.transform.SetParent(transform, false);
            great.transform.position = frame.TransformPoint(new Vector3(0f, B.GreatY + .6f, B.GreatZ));
            AddLoop(great.transform, "BhGreatChandelier", 3f, 18f, 1f, started++);

            // the fountain's chocolate underfoot (its bowl and tiers): sticky steps (PawnRushStepSfx)
            // 12-27: and in the hands - climbed, it squelches instead of the shared taps on stone (PawnRushClimbSfx)
            bool ownClimb = Clip(ClimbClip) != null;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c.name != "BH fountain bowl" && !c.name.StartsWith("BH chocolate tier", System.StringComparison.Ordinal)) continue;
                if (c.GetComponent<ChocolateFloor>() == null) c.gameObject.AddComponent<ChocolateFloor>();
                if (!ownClimb) continue;
                var s = c.GetComponent<CourseSurfaceSound>();
                if (s == null) s = c.gameObject.AddComponent<CourseSurfaceSound>();
                s.climb = Folder + ClimbClip;
                s.climbGain = VolumeOf(ClimbClip);
            }

            // The room tone, 2D, on a spot inside the hall so the gate counts it as this section's.
            var room = new GameObject("Hall room tone");
            room.transform.SetParent(transform, false);
            room.transform.position = frame.TransformPoint(new Vector3(0f, 1f, 30f));
            var tone = AddLoop(room.transform, "BhHallAmbience", 1f, 2f, 1f, started++);
            if (tone != null) tone.a.spatialBlend = 0f;

            ready = true;
            Debug.Log($"[대연회장 소리] 웨이터 {waiters.Count} · 식탁보 {(trick != null ? 1 : 0)} · 은 뚜껑 {lifts.Count} · 등 {lamps.Count}"
                      + $" · 샹들리에 {swings.Count} · 팀파니 {drums.Count} · 춤추는 쌍 {couples.Count}(가까운 {gowns.Count}쌍에 소리)");
        }

        void OnDestroy()
        {
            if (trick != null) trick.Threw -= Thrown;
        }

        static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(Folder + name);
            clips[name] = clip;
            if (clip == null && missing.Add(name)) Debug.LogWarning("[대연회장 소리] 소리 파일이 없어 재생하지 않습니다: Resources/" + Folder + name);
            return clip;
        }

        // R1040: whether a clip is there, without Clip's warning (the caller has a stand-in; cached as Clip caches).
        static bool Has(string name)
        {
            if (!clips.TryGetValue(name, out var clip)) clips[name] = clip = Resources.Load<AudioClip>(Folder + name);
            return clip != null;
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

        Loop AddLoop(Transform on, string name, float near, float far, float pitch, int index)
        {
            var clip = Clip(name);
            if (clip == null) return null;
            var go = new GameObject("Sound: " + name);
            go.transform.SetParent(on, false);
            var a = Source(go, near, far);
            a.clip = clip;
            a.loop = true;
            a.pitch = pitch;
            a.volume = VolumeOf(name);
            a.time = clip.length * ((index * .37f) % 1f);   // two of a kind never drone in step
            a.Play();
            return new Loop { a = a, volume = a.volume };
        }

        // A one-off at a world spot (3D, `near` .. `far` metres), or flat for this PC alone (twoD).
        // (R1040: `spread`, the random pitch either way - a tuned drum takes less)
        void Play(string name, Vector3 at, float near, float far, float pitch = 1f, bool twoD = false, float spread = .03f)
        {
            var clip = Clip(name);
            if (clip == null) return;
            var a = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            a.transform.position = at;
            a.spatialBlend = twoD ? 0f : 1f;
            a.minDistance = near;
            a.maxDistance = far;
            a.pitch = pitch * Random.Range(1f - spread, 1f + spread);
            a.volume = 1f;
            a.PlayOneShot(clip, VolumeOf(name));
            SoundTap.Say(clip, at, VolumeOf(name));   // editor only: the map online check (R1194)
        }

        // R905 (LooseChandeliers): a loose chandelier's chain running out, then (`stopped`) its crystals clashing as the
        // chain snaps taut. No takes of its own yet: the hoist's cable run fast and the swing's tinkle and the cloche's
        // clang pitched down.
        public void ChandelierFell(Vector3 at, bool stopped)
        {
            if (!ready) return;
            if (!stopped)
            {
                Play("BhHoistLoop", at, 4f, 40f, 1.7f);
                return;
            }
            Play("BhChandelierSwing", at, 4f, 40f, .62f);
            Play("BhClocheShut", at, 4f, 40f, .7f);
        }

        Vector3 At(float x, float y, float z) => frame.TransformPoint(new Vector3(x, y, z));

        // Whether `mark` (seconds into a cycle) was passed going from cycle time `from` to `to` (a wrap counts).
        static bool Crossed(float from, float to, float mark)
        {
            if (to >= from) return from < mark && mark <= to;
            return from < mark || mark <= to;
        }

        static float Cycle(double time, float cycle)
        {
            if (cycle <= 0f) return 0f;
            double t = time % cycle;
            return (float)(t < 0 ? t + cycle : t);
        }

        // Played in Update, so the gate (its LateUpdate) has each pooled voice's new spot the same frame.
        void Update()
        {
            if (!ready) return;
            double now = ObstacleClock.Now;
            double step = now - before;
            bool live = !double.IsNaN(before) && step > 0 && step < LongestStep;
            if (live)
            {
                Waiters(before, now);
                Tablecloth(before, now);
                Lamps(now);
                Chandeliers(now);
            }
            Lifts(before, now, live, (float)step);
            if (double.IsNaN(before) || step > 0) before = now;   // a clock that stands still keeps its last time
            Gowns();
            Timpani();
        }

        // R1027: a stroke on a kettledrum: its spring's count to the next throw jumps back up to the period.
        // R1040: the user's take has its principal tone at 128 Hz (C3 36 cents flat; bake_timpani.py prints it): tuned
        // to C3 on the small north drum and a fourth under it, G2, on the big south one - two notes of the round music's
        // F major - and spread 1 % only (a tuned drum; the others' 3 % is half a semitone). The stand-in's pitches are R1027's.
        const string TimpaniClip = "BhTimpani";
        const float TimpanoN = 1.021f, TimpanoS = .765f, TimpanoSpread = .01f, StandInN = .72f, StandInS = .58f;

        void Timpani()
        {
            foreach (var d in drums)
            {
                if (d.pad == null || !d.pad.isActiveAndEnabled) continue;
                float s = d.pad.SecondsToFire;
                if (s > d.last + .5f * d.pad.Period) Play(d.clip, d.at, 5f, 45f, d.pitch, spread: TimpanoSpread);
                d.last = s;
            }
        }

        // The kitchen half-door flaps as each tray comes out through it (z = KitchenZ1).
        void Waiters(double from, double to)
        {
            float door = B.KitchenZ1 - B.WaiterZ0;
            foreach (var w in waiters)
            {
                if (w == null || !w.isActiveAndEnabled) continue;
                float a = (float)w.Along(from), b = (float)w.Along(to);
                if (Crossed(a, b, door)) Play("BhKitchenDoor", At(29f, 2.4f, B.KitchenZ1), 3f, 22f);
            }
        }

        void Tablecloth(double from, double to)
        {
            if (trick == null || !trick.isActiveAndEnabled) return;
            float a = trick.Phase(from), b = trick.Phase(to);
            // (11-26 the user: "드럼 사운드 보다는 마법 같은 소리가 더 잘어울리겠어") a spell charging up for the two seconds, not the drum
            if (Crossed(a, b, trick.RollAt)) Play("BhMagicBuild", At(B.RunnerX, B.TableY + 1.5f, B.TableZ0 - 1f), 10f, 60f);
            if (Crossed(a, b, trick.PullAt)) Play("BhClothPull", At(B.RunnerX, B.TableY + 1f, (B.TableZ0 + B.ClothZ1) * .5f), 8f, 50f);
            if (Crossed(a, b, trick.LayAt)) Play("BhClothLay", At(B.RunnerX, B.TableY + .5f, B.TableZ0 + 8f), 5f, 36f);
            // R845 이어서: the guests toast the trick as the cloth lands back (the cycle's end; their figurines clap then)
            if (Crossed(a, b, .05f)) Play("BhGuestsToast", At(12.8f, B.TableY + 1f, (B.TableZ0 + B.ClothZ1) * .5f), 4f, 26f);
        }

        // TableclothTrick.Pull, for every pawn it throws (FixedUpdate: the voice is placed now, the gate follows).
        void Thrown(Vector3 from)
        {
            if (ready) Play("BhClothThrown", from, 3f, 28f);
        }

        void Lifts(double from, double to, bool live, float step)
        {
            foreach (var l in lifts)
            {
                var p = l.platter;
                if (p == null || !p.isActiveAndEnabled) continue;
                p.Heights(to, out float platter, out _);
                // (R1059: not across the moment it switches to the relief's cycle - its seconds into the cycle jump there)
                if (live && !p.Switched(from, to))
                {
                    float a = p.CycleAt(from), b = p.CycleAt(to);
                    var at = p.transform.position + Vector3.up * 1.2f;
                    // the bell 0.6 s before the cloche starts down; the clang as it lands; a ring as it lifts off
                    if (Crossed(a, b, p.BoardEnds - .6f)) Play("BhServiceBell", at, 3f, 24f);
                    if (Crossed(a, b, p.TopEnds - .6f)) Play("BhServiceBell", at, 3f, 24f, BellAtDais);
                    if (Crossed(a, b, p.ShutAtTable) || Crossed(a, b, p.ShutAtTop)) Play("BhClocheShut", at, 3f, 26f);
                    if (Crossed(a, b, p.UpEnds + .05f) || Crossed(a, b, p.DownEnds + .05f)) Play("BhClocheOpen", at + Vector3.up, 3f, 22f);
                }
                // the hoist as loud as the platter moves fast (1 at its fastest), a little higher going up
                if (l.hoist != null)
                {
                    float fastest = p.Rise * Mathf.PI * .5f / (p.UpEnds - p.ShutAtTable);
                    float speed = live && step > 0f ? (platter - l.last) / step : 0f;
                    float k = Mathf.Clamp01(Mathf.Abs(speed) / Mathf.Max(.01f, fastest) * 1.6f);
                    l.hoist.a.volume = l.hoist.volume * k;
                    if (Mathf.Abs(speed) > .01f) l.hoist.a.pitch = speed > 0f ? 1.1f : .9f;
                }
                l.last = platter;
            }
        }

        // Two notes as a pair of lamps lights (a queen stands still in front of it 1.2 s later).
        void Lamps(double now)
        {
            foreach (var l in lamps)
            {
                if (l.lamp == null || !l.lamp.isActiveAndEnabled) continue;
                bool lit = l.lamp.Lit(now);
                if (lit && !l.was) Play("BhLampChime", l.at, 3f, 22f, l.pitch);
                l.was = lit;
            }
        }

        // A tinkle at each end of a rope's swing, where it turns back (its angle stops growing). Neighbours swing half a
        // period apart and meet at those ends, so the tinkle is when to change ropes. The long ropes ring lower.
        // R1059: a rope held at its ends (the relief) rings as it comes to stand there, not as it sets off again.
        void Chandeliers(double now)
        {
            foreach (var s in swings)
            {
                if (s.rope == null || !s.rope.isActiveAndEnabled) continue;
                // R1194: a loose one that has just fallen hangs straight at once: that is no turn at the end of a swing. (A client
                // hears of the fall a moment after the middle of the swing, so there it came back a little and rang once more.)
                if (s.rope.SwingDegrees == 0f) { s.rate = s.last = 0f; continue; }
                float angle = s.rope.Angle(now), rate = angle - s.last;
                bool turned = s.rate != 0f && rate != 0f && Mathf.Sign(rate) != Mathf.Sign(s.rate);
                bool stood = s.rope.Held && s.rate != 0f && rate == 0f && Mathf.Abs(angle) > 1e-3f;
                if (turned || stood)
                    Play("BhChandelierSwing", s.rope.Point(s.rope.Length, now), 3f, 16f, s.rope.Length > 7f ? .85f : 1f);
                if (rate != 0f || stood) s.rate = rate;
                s.last = angle;
            }
        }

        // The music box and silk on the couples nearest the listener (ten couples would only be noise).
        void Gowns()
        {
            if (gowns.Count == 0 || couples.Count == 0) return;
            if (ear == null || !ear.isActiveAndEnabled) ear = FindAnyObjectByType<AudioListener>();
            var e = ear != null ? ear.transform.position : frame.position;
            couples.Sort((x, y) => (x.transform.position - e).sqrMagnitude.CompareTo((y.transform.position - e).sqrMagnitude));
            for (int i = 0; i < gowns.Count; i++)
                gowns[i].a.transform.position = couples[Mathf.Min(i, couples.Count - 1)].transform.position + Vector3.up * 1.5f;
        }
    }
}
