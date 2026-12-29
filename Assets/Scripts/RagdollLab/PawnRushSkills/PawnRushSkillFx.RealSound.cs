using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1227 (the user 2026-12-28: "사운드가 쫀득하지 않고 ai로 만든 사운드 같아서 별로야 재밌고 우리 게임이랑 잘 어울리는 사운드로
    /// 만화풍 같은 실사풍을 지향 해 ... 단 폰은 제외야"): the sounds of the real looks. Recorded-like takes of dough, rubber, stone,
    /// rope and air (ElevenLabs; ArtSource/PawnRush/SkillRealSfx, picked and evened by its bake.py) in place of the code-made
    /// tones, for every piece but the pawn. Only while <see cref="RealSet"/> is on: the matches, Sword Fight and the comic
    /// looks keep their sounds, and so do the cross rope and the eight-way shove but for the hit (PawnRushSkillSfx); no skill has a press sound.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        public const string RealSoundFolder = "PawnRushSkillRealSfx/";

        /// <summary>One moment's sound: its clips Name (or Name0, Name1 ... when it has several takes), its level next to the
        /// others (every clip is baked to the same loudness), and how soon after itself it may sound again.</summary>
        public readonly struct RealVoice
        {
            public readonly int takes;
            public readonly float level, gap;
            public RealVoice(int takes, float level, float gap = 0.08f) { this.takes = takes; this.level = level; this.gap = gap; }
        }

        public static readonly Dictionary<string, RealVoice> RealVoices = new Dictionary<string, RealVoice>
        {
            { "KnReady", new RealVoice(1, 0.7f) }, { "KnJump", new RealVoice(1, 0.8f) }, { "KnDive", new RealVoice(1, 0.65f) },
            { "KnStomp", new RealVoice(1, 1f) }, { "KnShackle", new RealVoice(1, 0.6f, 0.2f) },
            { "KnLand", new RealVoice(1, 0.7f) }, { "KnFlatPress", new RealVoice(1, 0.55f) }, { "KnUnflat", new RealVoice(1, 0.8f) },
            { "KnScrape", new RealVoice(1, 0.6f) }, { "KnSnort", new RealVoice(1, 0.6f) },
            { "KnKickHit", new RealVoice(1, 1f) }, { "KnKickMiss", new RealVoice(1, 0.7f) },
            { "BpFlaskThrow", new RealVoice(1, 0.6f) }, { "BpSplash", new RealVoice(1, 0.85f) },
            { "BpSlip", new RealVoice(1, 0.53f, 0.4f) }, { "BpStep", new RealVoice(2, 0.4f, 0.24f) },
            { "RkGrow", new RealVoice(1, 0.75f) }, { "RkReady", new RealVoice(1, 0.9f) }, { "RkStep", new RealVoice(2, 0.4f) },
            { "RkLift", new RealVoice(1, 0.7f) }, { "RkLetGo", new RealVoice(1, 0.7f) }, { "RkThrow", new RealVoice(1, 0.8f) },
            { "RkCrash", new RealVoice(1, 0.9f) }, { "RkShrink", new RealVoice(1, 0.6f) },
            { "RkBuildStart", new RealVoice(1, 0.7f) }, { "RkBrick", new RealVoice(1, 0.45f) }, { "RkTrap", new RealVoice(1, 0.9f) },
            { "RkDone", new RealVoice(1, 0.85f) }, { "RkFail", new RealVoice(1, 0.6f) }, { "RkCrumble", new RealVoice(1, 0.75f, 0.35f) },
            { "QnBreath", new RealVoice(1, 0.6f) }, { "QnShout", new RealVoice(1, 1f) }, { "QnPop", new RealVoice(3, 0.5f) },
            { "CcFlop", new RealVoice(1, 0.7f) }, { "CcDizzy", new RealVoice(1, 0.55f) },
            { "CcTiny", new RealVoice(1, 0.6f) },
            // The hand feel's, played by PawnRushSkillSfx (its RealShared), the hit also as the queen's shove's.
            { "FeelHit", new RealVoice(1, 0.88f) },
            { "FeelMiss", new RealVoice(1, 0.6f) }, { "FeelMissAfter", new RealVoice(1, 0.5f) },
        };

        sealed class SkSound { public AudioClip[] clips; public int last = -1; public float at = -10f; }
        readonly Dictionary<string, SkSound> skSounds = new Dictionary<string, SkSound>();

        /// <summary>Clip <paramref name="take"/> of a moment as its asset is named.</summary>
        public static string RealClipName(string name, int take) => RealVoices[name].takes > 1 ? name + take : name;

        /// <summary>A take other than the last.</summary>
        public static int RealTake(int takes, int last)
        {
            if (takes <= 1) return 0;
            int i = Random.Range(0, takes);
            return i == last ? (i + 1 + Random.Range(0, takes - 1)) % takes : i;
        }

        /// <summary>Whether what <paramref name="by"/> does sounds as the real set does.</summary>
        internal bool RealSoundFor(RagdollPawn by) => RealFor(by) && !SwordLook;

        /// <summary>Every clip read once, so none is read in the middle of a skill.</summary>
        void SkSoundsLoad()
        {
            if (skSounds.Count > 0) return;
            foreach (var kv in RealVoices)
            {
                var s = new SkSound { clips = new AudioClip[kv.Value.takes] };
                for (int i = 0; i < s.clips.Length; i++) s.clips[i] = Resources.Load<AudioClip>(RealSoundFolder + RealClipName(kv.Key, i));
                skSounds[kv.Key] = s;
            }
        }

        /// <summary>Play a moment's sound at <paramref name="lvl"/> of its level (how near it is: S3Heard). True when the real set
        /// speaks for this moment, played or not; false: the caller's own sound is due.</summary>
        bool SkSay(string name, float lvl, float pitch = 1f, float delay = 0f)
        {
            if (!RealSet || SwordLook) return false;
            SkSoundsLoad();
            if (hush || lvl <= 0f || root == null || !skSounds.TryGetValue(name, out var s)) return true;
            var v = RealVoices[name];
            float at = RealClock + Mathf.Max(0f, delay);
            if (Mathf.Abs(at - s.at) < v.gap) return true;   // (the same thing done to two at once, or told twice: once)
            s.at = at;
            s.last = RealTake(v.takes, s.last);
            UltAudioBuild();
            UltPlay(s.clips[s.last], v.level * lvl, delay, pitch * Random.Range(0.97f, 1.03f));
            return true;
        }

        // The moments the user picked by ear (12-28, the shout "c 통통바람 3번", the strong arms all springy, the wall 1 2 2, the flask "통통 4번") on
        // drafts that had no hand feel sound in them: no shared hit with these.
        static readonly string[] PickedQueen = { "QnBreath", "QnShout" };
        static readonly string[] PickedRook = { "RkGrow", "RkThrow", "RkCrash", "RkBuildStart", "RkTrap" };
        static readonly string[] PickedKnight = { "KnReady", "KnStomp", "KnScrape", "KnKickHit" };
        static readonly string[] PickedBishop = { "BpFlaskThrow", "BpSplash" };   // (its rope keeps its old sounds, knock and all)

        /// <summary>A picked moment of this piece's skill began just now (a use tells it before the hand feel's hit; the back kick
        /// tells its hit first and its kick after, so there it is the hoof's scrape before it that counts).</summary>
        internal bool RealPickedNow(RagdollPawn by)
        {
            if (!RealSoundFor(by)) return false;
            var names = by.Piece == PieceKind.Queen ? PickedQueen : by.Piece == PieceKind.Rook ? PickedRook
                : by.Piece == PieceKind.Knight ? PickedKnight : by.Piece == PieceKind.Bishop ? PickedBishop : null;
            if (names == null) return false;
            foreach (string name in names)
                if (skSounds.TryGetValue(name, out var s) && Mathf.Abs(RealClock - s.at) < (name == "KnScrape" ? 0.3f : 0.1f)) return true;
            return false;
        }

        /// <summary>The slip on the bishop's holy water: just after the splash when the flask breaks at their feet (as the user
        /// heard the two on the draft), at once when they walk into it.</summary>
        bool SkSlip(RagdollPawn by, float lvl)
        {
            bool splashed = skSounds.TryGetValue("BpSplash", out var s) && Mathf.Abs(RealClock - s.at) < 0.05f;
            return SkSayFor(by, "BpSlip", lvl, 1f, splashed ? 0.08f : 0f);
        }

        bool SkSayFor(RagdollPawn by, string name, float lvl, float pitch = 1f, float delay = 0f)
            => RealFor(by) && SkSay(name, lvl, pitch, delay);
    }
}
