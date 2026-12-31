using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The Pawn Rush skills' sounds in the test bed (R114). 승규 picked on the R107 page (each piece its own family, no
    /// coin-like rings, the moments run on into each other): pawn = the Queen of the Hill pawn's sounds as they are
    /// ("퀸 오브 더 힐 사운드랑 똑같게"), queen A 만화 효과음, rook A 만화 효과음, bishop B 마법 줄, knight E 묵직한 말.
    /// R647 (승규 님 11-14 "퀸 사운드만 다시 넣어줘 스킬에 맞게"): the queen's three clips made again for her real look (air,
    /// light, a shock wave - no longer cartoon): QueenWindup = air drawn in, rising for exactly her 0.35 s windup and peaking
    /// on the "펑"; QueenBlast = a punchy air-cannon thump and outward gust over a low air boom; QueenHit = a short hard
    /// wooden knock (the piece struck). ElevenLabs takes, cut and mixed (no ring, no voice); same names, so nothing else changed.
    ///
    /// The clips are in Resources/PawnRushSkillSfx, named after the moment (Tools/Sfx/PawnRushSkills/export_unity.py
    /// wrote them); the pawn's come from Resources/SharedSkills/Sfx (PawnDash, PawnBump, PawnCrouch). Prepared once when
    /// loaded with the shared normalization: the quiet lead-in and the silent tail are cut and the loudest 0.3 s is brought
    /// to −21 dB (R119, was −15; at most ×8, peaks under 0.98). Played flat (2D), panned a little by where the moment is on screen.
    ///
    /// What starts a sound: the effect signals (<see cref="RagdollPawn.SkillFx"/> — online a client raises them from the
    /// host's messages, so it hears the same) and the pieces' skill stages, which every PC sees: the queen's windup, the
    /// rook's aim, lock and charge, the bishop's throw, its wire being armed and going away. Three sounds are held while
    /// something lasts and faded out when it ends, so the moments join: the rook's charge, the bishop's taut rope (from
    /// armed until a trip, at most its own length) and the knight's flight (from the leap to the landing or the stomp).
    /// Repeats rise in pitch like on the mockup page: the rook's four aim ticks and the pawn's second step (not the rook's
    /// hits since R115: one heavy impact each, the stopping fourth lower); the knight's dive onto a head is a higher turn.
    /// </summary>
    [DefaultExecutionOrder(211)]
    public class PawnRushSkillSfx : MonoBehaviour
    {
        public bool sound = true;
        [Range(0f, 1f)] public float volume = 1f;

        public sealed class Sound
        {
            public string name;
            public AudioClip clip;
            public float Length => clip != null ? clip.length : 0f;
        }

        /// <summary>Every sound started: its clip name, volume and pan (−1 left .. 1 right).</summary>
        public static event Action<string, float, float> Played;

        /// <summary>How loud each sound is next to the others (1 = the matched level). Times the settings' effects volume.</summary>
        static readonly Dictionary<string, float> Level = new Dictionary<string, float>
        {
            // R652: the movement moments (ArtSource/PawnRush/Sfx/bake_moves.py), set under the skills: after Prepare the
            // pawn's dash plays at -22 dB and the hits at -15 to -17 (50 ms loudness); the dive at -21, the grab -23,
            // the jump -24, a landing on the feet -23 (quieter for a small drop), a flop -19.
            // R656 (사용자 "신규로 만든 사운드들이 대체적으로 음량이 작아. 지금보다 1.5배는 음량을 키워도 돼"): all 1.5x, the
            // flop 1.9x (it was hardly heard), about 3.5 dB nearer the skills' hits.
            { "CourseDive", 0.62f }, { "CourseGrab", 0.48f }, { "CourseJump", 0.62f },
            { "CourseLandLight", 0.5f }, { "CourseLandFlop", 1f },
            // 2026-11-25 (user "이건 실제 인게임에서도 플레이어들끼리 작동이 되야해 단 플레이 연타 같은 건 자기 화면에만"; the
            // tutorial's sounds, ArtSource/PawnRush/Sfx/bake_reactions.py): a pawn taken hold of, the cork '뿍' (after
            // Prepare -13 dB; x0.51 sets it at the grab's -19), heard by every PC; and a struggle click '탁', six taps
            // (after Prepare -20 to -21 dB; x0.6 sets them at the footsteps' -25), heard only by the one struggling
            // (PawnRushCourseSkills.Mash).
            { "CourseGrabbed", 0.51f },
            // The ledge catch '톡탁' (bake_ledge.py; after Prepare -19.5 dB, the grab's level).
            { "CourseLedgeGrab", 0.48f },
            { "CourseMash0", 0.6f }, { "CourseMash1", 0.6f }, { "CourseMash2", 0.6f },
            { "CourseMash3", 0.6f }, { "CourseMash4", 0.6f }, { "CourseMash5", 0.6f },
            { "PawnDash", 0.6f }, { "PawnBump", 0.85f }, { "PawnCrouch", 0.65f },
            { "QueenWindup", 0.7f }, { "QueenBlast", 1f }, { "QueenHit", 0.8f },
            // 2026-11-26: the old rook dash's (RookLock, RookDash, RookHit, RookWall), the old X tripwire's (BishopThrow,
            // BishopLand, BishopArm, BishopHum, BishopTrip, BishopEnd) and KnightDaze are gone - nothing played them (the rook
            // throws its chain, bishopRope is on). The tripwire's Play calls below stay and are silent if it is turned back on.
            { "RookTick", 0.35f },
            { "KnightLeap", 0.7f }, { "KnightTurn", 0.7f }, { "KnightLand", 0.8f }, { "KnightStomp", 1f },
            { "KnightAir", 0.3f },
            // R153 2nd (승규 님 10-16: "그에 맞는 사슬 소리 모든 sfx 적용 해줘"): the rook's chain, one heavy iron chain for every
            // moment (ElevenLabs, low-passed and taken 2-3 semitones down so no bright jingle rings), and the "no target" knock.
            { "ChainThrow", 0.7f }, { "ChainRun", 0.45f }, { "ChainBite", 0.9f }, { "ChainPull", 0.75f }, { "ChainOffer", 0.5f },
            { "ChainGrab", 0.7f }, { "ChainLand", 0.8f }, { "ChainRewind", 0.6f }, { "ChainBreak", 0.8f }, { "SkillFail", 0.5f },
            // 10-26 (승규 님: "그에 맞는 사운드도 실사에 맞게"): the bishop's X rope, a real hemp rope for every moment (ElevenLabs):
            // thrown, wrapped round the waist, creaking under strain (held, louder the more it is stretched), hauled in or let
            // out a hand at a time, let go slapping down, snapped.
            { "BishopRopeThrow", 0.7f }, { "BishopRopeHook", 0.85f }, { "BishopRopeStrain", 0.55f }, { "BishopRopeReel", 0.5f },
            { "BishopRopeRelease", 0.75f }, { "BishopRopeSnap", 1f },
            // JY-skill-lab 11-20: the hand feel's slots (FeelSound), for when their own clips are made.
            { "FeelPress", 0.5f }, { "FeelHit", 0.8f }, { "FeelMiss", 0.6f }, { "FeelMissAfter", 0.5f },
        };

        public const string Folder = "PawnRushSkillSfx";
        static readonly string[] PawnClips = { "PawnDash", "PawnBump", "PawnCrouch" };
        const int Voices = 16;
        const float HeldFade = 0.12f;
        static readonly float[] TickSteps = { 0f, 2f, 4f, 5f };

        readonly Dictionary<string, Sound> sounds = new Dictionary<string, Sound>();
        readonly Dictionary<string, int> lastFrame = new Dictionary<string, int>();
        AudioSource[] voices;
        int next;
        PawnRushSkillFx fx;

        /// <summary>A sound to start a little later (the rook's ticks, the knight's daze), in unscaled time.</summary>
        struct Later { public float at; public string name; public float semitones, level; public Vector3 where; }
        readonly List<Later> later = new List<Later>();

        /// <summary>A held sound and what it lasts as long as.</summary>
        sealed class Held { public AudioSource voice; public float fadeFrom = -1f, gain; }

        sealed class Watch
        {
            public SkillStage stage;
            public bool aiming, dashing;
            public Held charge, flight;
            public ChainPhase chain;
            // 10-26: the bishop's rope: its strain (held), the length the last haul was heard at, when.
            public Held strain;
            public float strainBase, lastRest = -1f, reelAt;
            public int swung;   // turns of the loop heard in this swing (R1250)
        }
        readonly Dictionary<RagdollPawn, Watch> watched = new Dictionary<RagdollPawn, Watch>();

        sealed class WireWatch { public bool armed; public Vector3 at; public Held hum; }
        readonly Dictionary<SkillTripwire, WireWatch> wires = new Dictionary<SkillTripwire, WireWatch>();
        readonly List<SkillTripwire> gone = new List<SkillTripwire>();

        public static PawnRushSkillSfx Current { get; private set; }
        public IReadOnlyDictionary<string, Sound> Sounds => sounds;
        /// <summary>How many times each clip started since the scene began.</summary>
        public readonly Dictionary<string, int> Count = new Dictionary<string, int>();

        /// <summary>R1135 ⑤: the effects it goes with, where they are made anew for each skill and the sounds stay (CodexSkillShow).</summary>
        internal void Follow(PawnRushSkillFx effects) => fx = effects;

        void Awake()
        {
            Current = this;
            fx = GetComponent<PawnRushSkillFx>();
            foreach (var clip in Resources.LoadAll<AudioClip>(Folder)) Add(clip);
            foreach (var name in PawnClips) Add(Resources.Load<AudioClip>("SharedSkills/Sfx/" + name));
            var holder = new GameObject("Pawn Rush skill sounds").transform;
            holder.SetParent(transform, false);
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var a = holder.gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0f;
                voices[i] = a;
            }
            RagdollPawn.SkillFx += OnFx;
        }

        void Add(AudioClip clip)
        {
            if (clip == null) return;
            var made = Prepare(clip);
            if (made != null) sounds[clip.name] = new Sound { name = clip.name, clip = made };
        }

        void OnDestroy()
        {
            RagdollPawn.SkillFx -= OnFx;
            if (Current == this) Current = null;
            foreach (var s in sounds.Values) Destroy(s.clip);
        }

        // ---------------------------------------------------------------- the effect signals

        void OnFx(SkillFxEvent e)
        {
            switch (e.kind)
            {
                // R652: movement, one per pawn even when two pawns do the same thing in one frame (each keeps its own
                // place on screen), a little off pitch each time so twelve pawns' jumps are not one machine.
                case SkillFxKind.CourseDive: Play("CourseDive", e.at, Wobble(), groupHits: false); break;
                // count 1 (2026-11-25): not a hand taking hold but a pawn being taken hold of, at that pawn: the '뿍'.
                // count 2: the hold is a wall's top edge: the ledge catch '톡탁', after the grab's own sound.
                case SkillFxKind.CourseGrab:
                    Play(e.count == 1 ? "CourseGrabbed" : e.count == 2 ? "CourseLedgeGrab" : "CourseGrab", e.at, Wobble(), groupHits: false);
                    break;
                case SkillFxKind.CourseJump: Play("CourseJump", e.at, Wobble() + (e.count == 1 ? 1f : 0f), e.count == 1 ? .8f : 1f, false); break;
                case SkillFxKind.CourseLand:
                {
                    // 12-19 (R1083): on a floor marked with its own landing (Gameplay.CourseSurfaceSound, e.g. the
                    // portrait gallery's boards) the '톡' is that floor's knock, and a flop keeps its '털썩' with the knock under it (flopGain).
                    string board = SurfaceLand(e, out float boardGain);
                    // R1159 ③: in the practice yard's snow the floor is only just heard, under the snow's own sounds.
                    float soft = PawnRushStepSfx.Soft != null && PawnRushStepSfx.Soft.Covers(e.at) ? .35f : 1f;
                    if (e.count == 1)
                    {
                        Play("CourseLandFlop", e.at, Wobble(), soft * Mathf.Lerp(.8f, 1f, Mathf.InverseLerp(.7f, 5f, e.size)), false);
                        if (board != null) Play(board, e.at, Wobble(), boardGain, false);
                    }
                    else if (board != null)
                        Play(board, e.at, Wobble(), Mathf.Lerp(.6f, 1f, Mathf.InverseLerp(2.2f, 6f, e.size)) * boardGain, false);
                    else
                        Play("CourseLandLight", e.at, Wobble(), soft * Mathf.Lerp(.6f, 1f, Mathf.InverseLerp(2.2f, 6f, e.size)), false);
                    break;
                }
                case SkillFxKind.PawnStep: Play("PawnDash", e.at, e.count >= 2 ? 3f : 0f); break;
                // Straight shove and diagonal knock-over: the same bump, the knock-over lower and heavier.
                case SkillFxKind.PawnHit:
                    if (fx == null) fx = GetComponent<PawnRushSkillFx>();
                    if (fx != null && fx.KwSwordShoveOf(e)) break;   // R1028: Sword Fight's king walk shove - no pawn bump
                    if (fx != null && e.count == 1 && e.by != null && e.by.Piece == PieceKind.Knight && fx.RealSoundFor(e.by)) break;   // R1227: its hind kick has its own hit there
                    Play("PawnBump", e.at, e.count == 1 ? -3f : 0f, e.count == 1 ? 1.1f : 1f); break;
                case SkillFxKind.PawnHelp: Play("PawnCrouch", e.at, 2f); break;
                case SkillFxKind.QueenBlast: Play("QueenBlast", e.at); break;
                // 10-25 (the queen drawn for real): each piece her shock hits, the knocked-down one lower and heavier. Silent
                // until Resources/PawnRushSkillSfx/QueenHit is there.
                case SkillFxKind.QueenHit:
                    if (RealShared("FeelHit", e.by, out string struck)) { Play(struck, e.at); break; }
                    Play("QueenHit", e.at, e.count == 1 ? -2f : 0f, e.count == 1 ? 1.1f : 0.85f); break;
                case SkillFxKind.BishopWire:
                    Play("BishopLand", e.at);
                    if (e.source is SkillTripwire w && !wires.ContainsKey(w)) wires[w] = new WireWatch { armed = w.Armed, at = e.at };
                    break;
                case SkillFxKind.BishopTrip:
                    Play("BishopTrip", e.at);
                    if (e.source is SkillTripwire tw && wires.TryGetValue(tw, out var ww)) EndHeld(ww.hum, true);
                    break;
                case SkillFxKind.KnightLeap: Play("KnightLeap", e.at); break;
                case SkillFxKind.KnightTurn: Play("KnightTurn", e.at); break;
                case SkillFxKind.KnightHome: Play("KnightTurn", e.at, 2f); break;
                case SkillFxKind.KnightStomp:
                    Play("KnightStomp", e.at);
                    EndHeld(OwnerWatch(e.by)?.flight, true);
                    break;
                case SkillFxKind.KnightLand:
                    Play("KnightLand", e.at);
                    EndHeld(OwnerWatch(e.by)?.flight, true);
                    break;
                // R153 2nd: the rook's chain. Thrown: the whip; an enemy hooked: the bite, then the haul; the handle held out:
                // the chain swaying; a teammate grabbing it: the grip, then a lighter haul; set down: the thud and the links;
                // broken: the slack clunk. (The chain running out and back in is held below.)
                case SkillFxKind.RookThrow: Play("ChainThrow", e.at); break;
                case SkillFxKind.RookHook:
                    if (e.count == 0) { Play("ChainBite", e.at); PlayLater(0.06f, "ChainPull", e.at, 0f); }
                    else if (e.count == 1) Play("ChainOffer", e.at);
                    else { Play("ChainGrab", e.at); PlayLater(0.05f, "ChainPull", e.at, 2f, 0.7f); }
                    break;
                case SkillFxKind.RookPullEnd: Play("ChainLand", e.at, e.count == 1 ? 2f : 0f, e.count == 1 ? 0.75f : 1f); break;
                case SkillFxKind.RookChainBreak: Play("ChainBreak", e.at); break;
                case SkillFxKind.SkillFail: Play("SkillFail", e.at); break;
                // 10-26: the bishop's X rope (its strain and hauls are held below).
                case SkillFxKind.BishopRopeThrow: Play("BishopRopeThrow", e.at); break;
                case SkillFxKind.BishopRopeHook: Play("BishopRopeHook", e.at); break;
                case SkillFxKind.BishopRopeRelease:
                    Play("BishopRopeRelease", e.at, e.count == 1 ? -1f : 1f, e.count == 1 ? 1f : 0.7f);
                    EndStrain(e.by);
                    break;
                case SkillFxKind.BishopRopeSnap:
                    Play("BishopRopeSnap", e.at);
                    EndStrain(e.by);
                    break;
                // R1250: the rest of what it does, out of the same rope's sounds (the user keeps them, 2026-12-29) and the game's own fall:
                // caught on the course, swung over (its start; down on the floor or against a wall), leaned out and hauled in
                // (3: he thumps into the pillar), the knot (its start; pulled tight), someone over it, wound up, come loose.
                case SkillFxKind.RopeAnchor: Play("BishopRopeHook", e.at, -2f, 0.8f); break;
                case SkillFxKind.RopeSlam:
                    if (e.count < 2) { Play("BishopRopeReel", e.at, -2f); PlayLater(0.12f, "BishopRopeThrow", e.at, -4f, 0.9f); if (e.size > 0.66f) PlayLater(e.size * 0.55f, "BishopRopeThrow", e.at, -6f, 0.8f); break; }   // (the stole's whole round: once more as he goes over)
                    Play("CourseLandFlop", e.at, -3f, 1.3f, false);
                    Play("BishopRopeRelease", e.at, -3f, 0.5f);
                    if (e.count == 3) Play("QueenHit", e.at, -4f, 0.8f);
                    EndStrain(e.by);
                    break;
                case SkillFxKind.RopeYank:
                    if (e.count == 0) Play("BishopRopeReel", e.at, -3f, 0.8f);
                    else if (e.count == 3) { Play("CourseLandFlop", e.at, -4f, 1.4f, false); Play("QueenHit", e.at, -4f, 0.8f); }
                    else { Play("BishopRopeHook", e.at, 2f); Play("BishopRopeThrow", e.at, 1f); EndStrain(e.by); }
                    break;
                case SkillFxKind.RopeTie:
                    if (e.count == 0) { Play("BishopRopeReel", e.at); PlayLater(0.16f, "BishopRopeReel", e.at, 2f, 0.8f); break; }
                    Play("BishopRopeHook", e.at, -3f, 0.8f);
                    if (e.count != 3) Play("RookTick", e.at, -5f, 1.6f);   // (the stake)
                    EndStrain(e.by);
                    break;
                case SkillFxKind.RopeTrip:
                    Play("BishopRopeHook", e.at, 4f, 0.7f);
                    PlayLater(0.24f, "CourseLandFlop", e.at, -1f);
                    break;
                case SkillFxKind.RopeWound:
                    Play("BishopRopeReel", e.at, -4f);
                    Play("BishopRopeHook", e.at, -1f, 0.9f);
                    PlayLater(0.3f, "CourseLandFlop", e.at, -2f);
                    break;
                case SkillFxKind.RopeLoose: Play("BishopRopeRelease", e.at, -1f, 0.6f); break;
                // JY-skill-lab 11-20: the hand feel (RagdollPawn.HandFeel.cs).
                case SkillFxKind.SkillFeel: FeelSound(e); break;
            }
        }

        /// <summary>
        /// The hand feel's three sound slots (Docs/Skills/PAWN_RUSH_SKILL_POOL.md 1.3 #6): the press (the piece's prop, at
        /// once), the hit (a piece set down on a wooden board, "탁", with the hit stop; the skill's own hit sound plays with it)
        /// and the miss (a swish, then a funny sound 0.3 s later). Each plays its own clip once Resources/PawnRushSkillSfx has
        /// one named FeelPress, FeelHit, FeelMiss or FeelMissAfter; until then a sound already here stands in.
        /// </summary>
        void FeelSound(SkillFxEvent e)
        {
            switch (e.count)
            {
                case RagdollPawn.FeelPressMoment:
                    // R1227: the real set has no press sound, whoever and whichever key (the user 2026-12-29: "누름은 f e나 모든 스킬이 통일 되야", then "누름 소리는 빼주고").
                    if (fx == null) fx = GetComponent<PawnRushSkillFx>();
                    if (fx != null && fx.RealSoundFor(null)) break;
                    Play(Slot("FeelPress", "RookTick"), e.at, 3f); break;
                case RagdollPawn.FeelHitMoment:
                    if (fx == null) fx = GetComponent<PawnRushSkillFx>();
                    // R1033 ③ (the bishop's blow), R1028 · R1029 · R1030 · R1038 ③ 이어서: a Sword Fight ultimate's hit has its
                    // own sound (PawnRushSkillFx.SwordLook.cs, SwordUltFeelOf), so no Pawn Rush knock with it.
                    if (fx != null && (fx.SwordUltFeelOf(e) || fx.RealPickedNow(e.by))) break;   // (R1227: nor the shared hit)
                    if (RealShared("FeelHit", e.by, out string hit)) { Play(hit, e.at); break; }
                    Play(Slot("FeelHit", "QueenHit"), e.at); break;
                case RagdollPawn.FeelMissMoment:
                    if (fx == null) fx = GetComponent<PawnRushSkillFx>();
                    if (fx != null && fx.SwordUltFeelOf(e)) break;   // R1038 ③ 이어서: the knight's empty landing is KnightUltMiss
                    if (RealShared("FeelMiss", e.by, out string swish) && RealShared("FeelMissAfter", e.by, out string after))
                    {
                        Play(swish, e.at);
                        PlayLater(0.3f, after, e.at);
                        break;
                    }
                    Play(Slot("FeelMiss", "BishopRopeThrow"), e.at, 2f, 0.8f);
                    PlayLater(0.3f, Slot("FeelMissAfter", "SkillFail"), e.at);
                    break;
            }
        }

        string Slot(string own, string standIn) => sounds.ContainsKey(own) ? own : standIn;

        /// <summary>R1227 (the user's picks by ear, 2026-12-29): the shared hit and miss of the real set, where
        /// <paramref name="by"/> is drawn for real (never the pawn, never Sword Fight). Read on first use.</summary>
        bool RealShared(string moment, RagdollPawn by, out string key)
        {
            key = "Real/" + moment;
            if (fx == null) fx = GetComponent<PawnRushSkillFx>();
            if (fx == null || !fx.RealSoundFor(by)) return false;
            if (sounds.ContainsKey(key)) return true;
            var asset = Resources.Load<AudioClip>(PawnRushSkillFx.RealSoundFolder + PawnRushSkillFx.RealClipName(moment, 0));
            var ready = asset != null ? Prepare(asset) : null;
            if (ready == null) return false;
            sounds[key] = new Sound { name = key, clip = ready };
            Level[key] = PawnRushSkillFx.RealVoices[moment].level;
            return true;
        }

        Watch OwnerWatch(RagdollPawn by) => by != null && watched.TryGetValue(by, out var w) ? w : null;

        void EndStrain(RagdollPawn by)
        {
            var w = OwnerWatch(by);
            if (w == null || w.strain == null) return;
            EndHeld(w.strain, true);
            w.strain = null;
        }

        /// <summary>10-26: a bishop holding its rope: the strain creaks louder (and a little lower) the more the rope is
        /// stretched, silent while it hangs slack; every 0.2 m it is hauled in or let out, a hand's worth of rope through
        /// the hands (higher hauling in).</summary>
        void WatchLasso(RagdollPawn pawn, Watch w, Vector3 at, float now)
        {
            bool holding = pawn.BishopLassoPhase == LassoPhase.Hold;
            if (holding && w.strain == null)
            {
                w.strain = StartHeld("BishopRopeStrain", at);
                if (w.strain != null)
                {
                    w.strain.voice.loop = true;
                    w.strainBase = w.strain.gain;
                }
            }
            if (!holding && w.strain != null) EndStrain(pawn);
            if (w.strain != null && w.strain.voice != null && w.strain.fadeFrom < 0f)
            {
                float k = Mathf.Clamp01((pawn.BishopLassoStretch + 0.05f) / 0.8f);
                w.strain.gain = w.strainBase * k;
                w.strain.voice.volume = w.strain.gain;
                w.strain.voice.pitch = 1f - 0.08f * k;
            }
            float rest = pawn.BishopLassoRest;
            if (!holding) { w.lastRest = -1f; return; }
            if (w.lastRest < 0f) w.lastRest = rest;
            if (Mathf.Abs(rest - w.lastRest) >= 0.2f && now - w.reelAt > 0.14f)
            {
                Play("BishopRopeReel", at, rest < w.lastRest ? 1f : -2f, rest < w.lastRest ? 1f : 0.75f);
                w.lastRest = rest;
                w.reelAt = now;
            }
        }

        /// <summary>The same for 폰 러쉬 추가판's rope (R1250), and the loop going round over its head.</summary>
        void WatchCord(RagdollPawn pawn, Watch w, Vector3 at, float now)
        {
            // R1250: the loop swung over the head, once a turn: the throw's own whistle, low and slow.
            int round = pawn.BishopCordPhase != CordPhase.Swing ? 0 : Mathf.FloorToInt(RagdollPawn.CordRound(pawn.PawnRushSkills, pawn.BishopCordTime) + 0.75f);
            if (round > w.swung) Play("BishopRopeThrow", at, -7f, 0.7f);
            w.swung = round;
            bool holding = pawn.BishopCordPhase == CordPhase.Hold;
            if (holding && w.strain == null)
            {
                w.strain = StartHeld("BishopRopeStrain", at);
                if (w.strain != null)
                {
                    w.strain.voice.loop = true;
                    w.strainBase = w.strain.gain;
                }
            }
            if (!holding && w.strain != null) EndStrain(pawn);
            if (w.strain != null && w.strain.voice != null && w.strain.fadeFrom < 0f)
            {
                float k = Mathf.Clamp01((pawn.BishopCordStretch + 0.05f) / 0.8f);
                w.strain.gain = w.strainBase * k;
                w.strain.voice.volume = w.strain.gain;
                w.strain.voice.pitch = 1f - 0.08f * k;
            }
            float rest = pawn.BishopCordRest;
            if (!holding) { w.lastRest = -1f; return; }
            if (w.lastRest < 0f) w.lastRest = rest;
            if (Mathf.Abs(rest - w.lastRest) >= 0.2f && now - w.reelAt > 0.14f)
            {
                Play("BishopRopeReel", at, rest < w.lastRest ? 1f : -2f, rest < w.lastRest ? 1f : 0.75f);
                w.lastRest = rest;
                w.reelAt = now;
            }
        }

        // ---------------------------------------------------------------- the skill stages

        void Update()
        {
            float now = Time.unscaledTime;
            for (int i = later.Count - 1; i >= 0; i--)
                if (now >= later[i].at)
                {
                    var l = later[i];
                    later.RemoveAt(i);
                    Play(l.name, l.where, l.semitones, l.level);
                }

            foreach (var pawn in RagdollPawn.All)
            {
                if (pawn == null || pawn.PawnRushSkills == null) continue;
                if (!watched.TryGetValue(pawn, out var w)) watched[pawn] = w = new Watch();
                var stage = pawn.SkillStage;
                Vector3 at = pawn.FeetPoint;
                switch (pawn.Piece)
                {
                    case PieceKind.Queen:
                        if (stage == SkillStage.Windup && w.stage != SkillStage.Windup) Play("QueenWindup", at);
                        break;
                    case PieceKind.Rook:
                    {
                        // R153: the aim, one tick; the chain running out, a held rattle, faded when it stops; wound back,
                        // the ratchet.
                        bool aiming = pawn.SkillAiming;
                        if (aiming && !w.aiming) Play("RookTick", at);
                        var phase = pawn.RookChainPhase;
                        bool running = phase == ChainPhase.Fly;
                        if (running && !w.dashing) w.charge = StartHeld("ChainRun", at);
                        if (!running && w.dashing) EndHeld(w.charge, false);
                        if (phase == ChainPhase.Rewind && w.chain != ChainPhase.Rewind) Play("ChainRewind", at);
                        w.aiming = aiming;
                        w.dashing = running;
                        w.chain = phase;
                        break;
                    }
                    case PieceKind.Bishop:
                        if (pawn.PawnRushSkills.bishopRope && RagdollPawn.CordOn) WatchCord(pawn, w, at, now);
                        else if (pawn.PawnRushSkills.bishopRope) WatchLasso(pawn, w, at, now);
                        else if (stage == SkillStage.Active && w.stage == SkillStage.Windup) Play("BishopThrow", at);
                        break;
                    case PieceKind.Knight:
                        if (stage == SkillStage.Active && w.stage != SkillStage.Active) w.flight = StartHeld("KnightAir", at);
                        if (stage != SkillStage.Active && w.stage == SkillStage.Active) EndHeld(w.flight, false);
                        break;
                }
                w.stage = stage;
            }

            // The bishop's wires: armed, then gone (tripped out, timed out, broken or replaced by a new throw).
            // A destroyed wire compares equal to null but stays a key under its old reference until removed here.
            foreach (var kv in wires)
            {
                var wire = kv.Key;
                var ww = kv.Value;
                if (!wire)
                {
                    EndHeld(ww.hum, true);
                    Play("BishopEnd", ww.at);
                    gone.Add(wire);
                    continue;
                }
                ww.at = wire.transform.position;
                if (wire.Armed && !ww.armed)
                {
                    Play("BishopArm", ww.at);
                    ww.hum = StartHeld("BishopHum", ww.at);
                }
                ww.armed = wire.Armed;
            }
            foreach (var wire in gone) wires.Remove(wire);
            gone.Clear();

            FadeHeld(now);
            if (watched.Count > RagdollPawn.All.Count + 8)
            {
                var dropped = new List<RagdollPawn>();
                foreach (var kv in watched) if (kv.Key == null) dropped.Add(kv.Key);
                foreach (var d in dropped) watched.Remove(d);
            }
        }

        // ---------------------------------------------------------------- playing

        void PlayLater(float delay, string name, Vector3 at, float semitones = 0f, float level = 1f)
            => later.Add(new Later { at = Time.unscaledTime + delay, name = name, where = at, semitones = semitones, level = level });

        /// <summary>R652: up to a third of a semitone either way, for the movement sounds.</summary>
        static float Wobble() => UnityEngine.Random.Range(-.35f, .35f);

        /// <summary>2026-11-25: one struggle click of this PC's own pawn (PawnRushCourseSkills.Mash), at its hips: one of
        /// the six '탁' taps, never the same one twice running. Not sent: only the one struggling hears it.</summary>
        public void PlayMash(Vector3 at)
        {
            int i = UnityEngine.Random.Range(0, 6);
            if (i == lastMash) i = (i + 1 + UnityEngine.Random.Range(0, 5)) % 6;
            lastMash = i;
            Play("CourseMash" + i, at, Wobble(), groupHits: false);
        }

        int lastMash = -1;

        // The landing take of the marked floor under a landing (one of its takes, loaded on first use), or null.
        string SurfaceLand(SkillFxEvent e, out float gain)
        {
            gain = 1f;
            var floor = ChessFight.Gameplay.CourseSurfaceSound.Under(e.at, 1.2f, e.by != null ? (Func<Collider, bool>)e.by.Owns : null);
            if (floor == null || string.IsNullOrEmpty(floor.land)) return null;
            bool flop = e.count == 1;
            if (flop && floor.flopGain <= 0f) return null;   // R1120 12-27: that floor leaves a flop to the shared '털썩'
            string path = floor.land + UnityEngine.Random.Range(0, Mathf.Max(1, floor.landTakes));
            string name = System.IO.Path.GetFileName(path);
            if (!sounds.ContainsKey(name)) Add(Resources.Load<AudioClip>(path));
            if (!sounds.ContainsKey(name)) return null;
            gain = flop ? floor.landGain * floor.flopGain : floor.landGain;
            return name;
        }

        AudioSource Play(string name, Vector3 at, float semitones = 0f, float level = 1f, bool groupHits = true)
        {
            if (!sound || !sounds.TryGetValue(name, out var s)) return null;
            // The same sound twice in one frame (two pieces hit at once) plays once. Not the movement sounds (R652):
            // each pawn's keeps its own distance and pan.
            if (groupHits)
            {
                string key = name + semitones;
                if (lastFrame.TryGetValue(key, out int f) && f == Time.frameCount) return null;
                lastFrame[key] = Time.frameCount;
            }
            Count[name] = Count.TryGetValue(name, out int n) ? n + 1 : 1;
            float gain = Mathf.Clamp01(volume * level * (Level.TryGetValue(name, out float l) ? l : 1f) * ChessFight.Game.GameSettings.Effects);
            // R529: in a course section, heard only inside it and quieter with distance (1 anywhere else)
            gain *= ChessFight.Gameplay.CourseSoundPlace.Gain(at);
            float pan = Pan(at);
            var a = FreeVoice();
            a.Stop();
            a.clip = s.clip;
            a.loop = false;
            a.volume = gain;
            a.pitch = Mathf.Pow(2f, semitones / 12f);
            a.panStereo = pan;
            a.Play();
            Played?.Invoke(name, gain, pan);
            return a;
        }

        readonly List<Held> held = new List<Held>();

        Held StartHeld(string name, Vector3 at)
        {
            var a = Play(name, at);
            if (a == null) return null;
            var h = new Held { voice = a, gain = a.volume };
            held.Add(h);
            return h;
        }

        /// <summary>Fade a held sound out; <paramref name="soon"/> fades from now even if it was already fading.</summary>
        void EndHeld(Held h, bool soon)
        {
            if (h == null || (h.fadeFrom >= 0f && !soon)) return;
            h.fadeFrom = Time.unscaledTime;
        }

        void FadeHeld(float now)
        {
            for (int i = held.Count - 1; i >= 0; i--)
            {
                var h = held[i];
                if (h.voice == null || !h.voice.isPlaying) { held.RemoveAt(i); continue; }
                if (h.fadeFrom < 0f) continue;
                float k = 1f - (now - h.fadeFrom) / HeldFade;
                if (k <= 0f) { h.voice.Stop(); held.RemoveAt(i); continue; }
                h.voice.volume = h.gain * k;
            }
        }

        /// <summary>A voice not holding a sound that is still meant to last (the held ones are skipped while busy).</summary>
        AudioSource FreeVoice()
        {
            for (int tries = 0; tries < voices.Length; tries++)
            {
                var a = voices[next];
                next = (next + 1) % voices.Length;
                bool busyHeld = false;
                foreach (var h in held) if (h.voice == a && a.isPlaying) { busyHeld = true; break; }
                if (!busyHeld) return a;
            }
            var v = voices[next];
            next = (next + 1) % voices.Length;
            return v;
        }

        float Pan(Vector3 at)
        {
            var cam = fx != null ? fx.ViewCamera : Camera.main;
            if (cam == null) return 0f;
            var v = cam.WorldToViewportPoint(at);
            return v.z <= 0f ? 0f : Mathf.Clamp(v.x * 2f - 1f, -1f, 1f) * 0.4f;
        }

        /// <summary>Cut the quiet lead-in and the silent tail, match the loudness (see the class notes).</summary>
        static AudioClip Prepare(AudioClip clip)
        {
            if (clip.loadState != AudioDataLoadState.Loaded && !clip.LoadAudioData()) return null;
            int ch = Mathf.Max(1, clip.channels), rate = clip.frequency, frames = clip.samples;
            var raw = new float[frames * ch];
            if (frames == 0 || !clip.GetData(raw, 0)) return null;

            float Peak(int frame)
            {
                float m = 0f;
                for (int c = 0; c < ch; c++) m = Mathf.Max(m, Mathf.Abs(raw[frame * ch + c]));
                return m;
            }
            float top = 0f;
            for (int i = 0; i < frames; i++) top = Mathf.Max(top, Peak(i));
            if (top <= 1e-5f) return null;
            // Lead-in: up to 5 ms before the first sample over 1/16 of the peak. Tail: 30 ms after the last over 1/300.
            int first = 0, last = frames - 1;
            while (first < frames && Peak(first) < top / 16f) first++;
            while (last > first && Peak(last) < top / 300f) last--;
            first = Mathf.Max(0, first - rate / 200);
            last = Mathf.Min(frames - 1, last + rate * 3 / 100);
            int count = last - first + 1;
            var data = new float[count * ch];
            Array.Copy(raw, first * ch, data, 0, data.Length);

            // Loudest 0.3 s (RMS over the channels) → −21 dB, at most ×8, peaks under 0.98. R119: it was −15 dB; the online
            // test found the sounds loud ("기본 사운드가 크다"), so everything sits 6 dB (half as loud) lower.
            int win = Mathf.Min(count, Mathf.RoundToInt(rate * 0.3f));
            double sum = 0, best = 0;
            for (int i = 0; i < count; i++)
            {
                for (int c = 0; c < ch; c++) sum += data[i * ch + c] * (double)data[i * ch + c];
                if (i >= win)
                    for (int c = 0; c < ch; c++) sum -= data[(i - win) * ch + c] * (double)data[(i - win) * ch + c];
                if (i >= win - 1) best = Math.Max(best, sum);
            }
            float rms = (float)Math.Sqrt(best / Math.Max(1, win * ch));
            float gain = Mathf.Min(8f, Mathf.Pow(10f, -21f / 20f) / Mathf.Max(1e-5f, rms), 0.98f / top);
            int fade = Mathf.Min(count, rate * 3 / 100);
            for (int i = 0; i < count; i++)
            {
                float g = gain * (i >= count - fade ? (count - 1 - i) / (float)fade : 1f);
                for (int c = 0; c < ch; c++) data[i * ch + c] *= g;
            }

            var made = AudioClip.Create(clip.name, count, ch, rate, false);
            made.SetData(data, 0);
            return made;
        }
    }
}
