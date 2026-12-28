using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// 놀림 고리 1, the tease loop (2026-12-05; JY: "감정표현을 쓸 틈도 너무 없었어. 상대를 놀리는 재미를 주고싶었고 사람들이 사게
    /// 만들고 싶었는데 게임에서는 그럴 틈이 없더라."; the spec: 폰러쉬-스킬-재미_12-05/04_구현/요청_놀림고리.md): its master switch and
    /// knobs, and what every PC knows of it - which enemy made which piece fall over or fall (a blame) and who paid whom
    /// back (a revenge).
    ///
    /// Pawn Rush rounds only (CourseSkills.SkillTree: not the tutorial, not the practice yard). The PC that simulates the
    /// pieces (offline that PC, online the host) decides each blame and revenge (ChessFight.RagdollLab.PawnRushBlame) and
    /// sends it as a skill moment (SkillFxKind.Tease) on the host's timed stream; every PC, that one included, writes what it
    /// hears here (HeardBlame, HeardRevenge), so the victim's fall notice (PawnRushFallNotice, which cannot see the pawns), the
    /// name plates and the tease read the same thing on every screen. Nothing here gives any power: no piece goes faster,
    /// hits harder or takes less.
    ///
    /// The pieces are keyed by their GameObject (the RagdollPawn's, which its RagdollDriver shares): the one thing every
    /// assembly sees. Times are this PC's Time.time when it heard the moment.
    ///
    /// All off: Enabled = false, or start the game with -noTease; the game then plays exactly as before. The knobs are
    /// static (no prefab or scene keeps an old value); a screen's knobs are each PC's own, the host's decide.
    /// </summary>
    public static partial class PawnRushTease
    {
        // ------------------------------------------------------------------ knobs

        /// <summary>The whole tease loop: its own knob (<see cref="Knob"/>, default on) and Pawn Rush's fun test switch
        /// (12-05 merge: the loop is part of the first fun test, PawnRushFunTest - off, the game plays as origin/main). Off:
        /// nothing is decided, sent or drawn. Setting it sets the knob only.</summary>
        public static bool Enabled
        {
            get => enabled && PawnRushFunTest.On;
            set => enabled = value;
        }
        static bool enabled = true;
        /// <summary>The loop's own knob, the fun test switch aside (false after -noTease or Enabled = false).</summary>
        public static bool Knob => enabled;
        /// <summary>Starting the game with this argument turns the whole loop off.</summary>
        public const string OffArgument = "-noTease";

        // Each part's own switch (Enabled must be on as well).
        /// <summary>The host decides which enemy made a piece fall over or fall, and tells every PC.</summary>
        public static bool Blame = true;
        /// <summary>The victim's fall notice names the enemy ("룩 철수에게 떨어졌어요!").</summary>
        public static bool FallNoticeName = true;
        /// <summary>Making the last enemy that made you fall over or fall do the same, within RevengeWindow, is a revenge.</summary>
        public static bool Revenge = true;
        /// <summary>"복수!" over the avenger's head on every screen near it (and on the two players' own screens).</summary>
        public static bool RevengeStamp = true;
        /// <summary>The enemy that just made this PC's pawn fall over or fall shows its name from farther off.</summary>
        public static bool RevengeNameplate = true;

        /// <summary>An enemy's grab, throw, dive tackle or skill this many seconds before a fall (or a knockdown nothing else
        /// explains) makes it that enemy's doing (s).</summary>
        public static float BlameWindow = 3f;
        /// <summary>A knockdown by a body bump ("캐릭터 충돌") that nothing else explains goes to the nearest enemy body
        /// within this (m).</summary>
        public static float BumpRange = 2.5f;
        /// <summary>A skill hit this short a time before a knockdown or a fall is that moment's own (s).</summary>
        public static float MomentWindow = 0.1f;
        /// <summary>The course's fall rules firing this close together for one piece are one fall (s, as PawnRushMatchLog).</summary>
        public static float SameFall = 1.5f;
        /// <summary>How long a piece keeps the last enemy that made it fall over or fall, for its revenge (s).</summary>
        public static float RevengeWindow = 60f;
        /// <summary>How long "복수!" stays up (s).</summary>
        public static float RevengeStampSeconds = 1.5f;
        /// <summary>How far from the camera "복수!" over a head is still drawn (m).</summary>
        public static float RevengeStampRange = 40f;
        /// <summary>How long after the blame the enemy's name shows from farther off on the victim's screen (s).</summary>
        public static float RevengeNameplateSeconds = 10f;
        /// <summary>... and from how far (m; the other team's names are otherwise full to 15 m and gone at 22 m).</summary>
        public static float RevengeNameplateRange = 40f;
        /// <summary>The tease's price (우쭐, spec 2절; RagdollPawn.TeasePushScale): while a piece's own tease picture (C, or an
        /// emote key on the move) is up the pushes it takes are this many times as strong, on the host's physics only.
        /// 1: off - the default since the coordinator's 22:20 call (a hidden number rule); 1.3 to try it.</summary>
        public static float TeaseKnockbackMul = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Boot()
        {
            attackers.Clear();
            victims.Clear();
            revenges.Clear();
            if (OffByArgument()) Enabled = false;
            // 12-05 review: a new scene (a match, a round, the lobby) starts with nothing heard - no revenge on the last
            // round's pieces, no lines kept for pieces gone with their scene.
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= NewScene;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += NewScene;
        }

        static void NewScene(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single) Forget();
        }

        static bool OffByArgument()
        {
            if (!TestSwitch.Allowed(UnityEngine.Debug.isDebugBuild)) return false;   // R1226
            try
            {
                foreach (var arg in Environment.GetCommandLineArgs())
                    if (string.Equals(arg, OffArgument, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (Exception) { }
            return false;
        }

        // ------------------------------------------------------------------ what every PC heard

        /// <summary>How the enemy did it (3 bits on the wire).</summary>
        public enum BlameHow : byte { Skill = 0, Grab = 1, Throw = 2, Dive = 3, Bump = 4 }

        /// <summary>What happened to the piece (2 bits on the wire): it fell over (a knockdown), or one of the course's fall
        /// rules took it - off the course, into the water, into the other team's zone.</summary>
        public enum BlameWhat : byte { Down = 0, Fall = 1, Water = 2, Zone = 3 }

        /// <summary>A blame or a revenge as this PC heard it.</summary>
        public struct BlameNote
        {
            /// <summary>The enemy blamed (a revenge: the avenger) and the piece that went (a revenge: the one paid back).</summary>
            public GameObject By, On;
            /// <summary>Their names, pieces and teams as they were then.</summary>
            public string ByName, OnName;
            public PieceKind ByPiece, OnPiece;
            public int ByTeam, OnTeam;
            public BlameHow How;
            public BlameWhat What;
            /// <summary>12-05 merge: the skill that did it when How is Skill and the host knew which (its number, rides the
            /// moment's size; 0: not a skill, or a skill not known), and its name as the skill book has it ("" for 0) - the
            /// fall notice's "○○의 핀!에 떨어졌어요!" (PawnRushFallNotice cannot see the skill book).</summary>
            public int Skill;
            public string SkillName;
            /// <summary>This PC's Time.time when it heard it.</summary>
            public float At;

            /// <summary>A fall (not a knockdown).</summary>
            public bool Fall => What != BlameWhat.Down;
            /// <summary>Seconds since this PC heard it.</summary>
            public float Age => Time.time - At;
        }

        static readonly Dictionary<GameObject, BlameNote> attackers = new Dictionary<GameObject, BlameNote>();
        static readonly Dictionary<GameObject, BlameNote> victims = new Dictionary<GameObject, BlameNote>();
        static readonly Dictionary<GameObject, BlameNote> revenges = new Dictionary<GameObject, BlameNote>();
        static readonly List<GameObject> gone = new List<GameObject>();

        /// <summary>A blame heard on this PC (every PC, the host too; after it is written down).</summary>
        public static event Action<BlameNote> Blamed;
        /// <summary>A revenge heard on this PC (every PC, the host too; after it is written down).</summary>
        public static event Action<BlameNote> Revenged;

        /// <summary>The newest blame that named <paramref name="pawn"/> as the enemy who did it.</summary>
        public static bool LastBlameAsAttacker(GameObject pawn, out BlameNote blame) => Find(attackers, pawn, out blame);

        /// <summary>The newest blame on <paramref name="pawn"/> (its By: the last enemy that made it fall over or fall).</summary>
        public static bool LastBlameAsVictim(GameObject pawn, out BlameNote blame) => Find(victims, pawn, out blame);

        /// <summary>The newest revenge <paramref name="pawn"/> took (its On: the one it paid back).</summary>
        public static bool LastRevenge(GameObject pawn, out BlameNote revenge) => Find(revenges, pawn, out revenge);

        /// <summary>The fall notice's: the blame for <paramref name="pawn"/>'s fall heard since <paramref name="since"/>
        /// (Time.time), if the loop and its fall line are on.</summary>
        public static bool FallBlame(GameObject pawn, float since, out BlameNote blame)
        {
            blame = default;
            if (!Enabled || !FallNoticeName || !LastBlameAsVictim(pawn, out blame)) return false;
            return blame.Fall && blame.At >= since && blame.By != null;
        }

        static bool Find(Dictionary<GameObject, BlameNote> table, GameObject pawn, out BlameNote blame)
        {
            blame = default;
            if (!Enabled || pawn == null || !table.TryGetValue(pawn, out blame)) return false;
            return true;
        }

        /// <summary>The tease moment's listener (PawnRushBlame) on every PC: a blame as it arrived.</summary>
        public static void HeardBlame(BlameNote blame)
        {
            if (blame.By == null || blame.On == null) return;
            Prune();
            attackers[blame.By] = blame;
            victims[blame.On] = blame;
            Raise(Blamed, blame);
        }

        /// <summary>The tease moment's listener (PawnRushBlame) on every PC: a revenge as it arrived.</summary>
        public static void HeardRevenge(BlameNote revenge)
        {
            if (revenge.By == null || revenge.On == null) return;
            Prune();
            revenges[revenge.By] = revenge;
            Raise(Revenged, revenge);
        }

        /// <summary>Everything heard is forgotten (a new round; 12-05 review: every scene loaded alone, NewScene) - the blames,
        /// the revenges and the teases (PawnRushTease.Tease.cs).</summary>
        public static void Forget()
        {
            attackers.Clear();
            victims.Clear();
            revenges.Clear();
            teasesBy.Clear();
            teasesOn.Clear();
            repliesTo.Clear();
        }

        // Pieces gone with their scene leave their lines behind: dropped once the lists grow.
        static void Prune()
        {
            if (attackers.Count + victims.Count + revenges.Count < 96) return;
            PruneOne(attackers);
            PruneOne(victims);
            PruneOne(revenges);
        }

        static void PruneOne(Dictionary<GameObject, BlameNote> table)
        {
            gone.Clear();
            foreach (var key in table.Keys) if (key == null) gone.Add(key);
            foreach (var key in gone) table.Remove(key);
            gone.Clear();
        }

        static void Raise(Action<BlameNote> e, BlameNote blame)
        {
            if (e == null) return;
            // (A listener's mistake must not stop the others or the moment.)
            try { e(blame); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        // ------------------------------------------------------------------ the match log's hook

        /// <summary>For the match log ([PRLOG]; the coordinator joins it to PawnRushPlayLog): ev "blame", "tease", "reply" or
        /// "revenge", the piece that did it, the one it was done to (their GameObjects; either may be null) and key=value
        /// words (e.g. "how=grab what=fall"). Raised once, on the PC that decides (offline that PC, online the host).</summary>
        public static event Action<string, GameObject, GameObject, string> Logged;

        public static void Log(string ev, GameObject who, GameObject target, string kv)
        {
            var e = Logged;
            if (e == null) return;
            try { e(ev, who, target, kv ?? ""); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        /// <summary>The log's words for a blame's how and what.</summary>
        public static string Words(BlameHow how) => how switch
        {
            BlameHow.Grab => "grab", BlameHow.Throw => "throw", BlameHow.Dive => "dive", BlameHow.Bump => "bump", _ => "skill",
        };

        public static string Words(BlameWhat what) => what switch
        {
            BlameWhat.Fall => "fall", BlameWhat.Water => "water", BlameWhat.Zone => "zone", _ => "down",
        };
    }
}
