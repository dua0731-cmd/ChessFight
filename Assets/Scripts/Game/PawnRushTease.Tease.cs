using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// The tease loop's tease (놀림 고리 1, part B; spec 폰러쉬-스킬-재미_12-05/04_구현/요청_놀림고리.md 2절, 3절, 5절): the 메롱 key
    /// (C, GameKey.Tease) and the emote keys pressed on the move each put a short picture over the piece's head
    /// (TeaseSeconds, 1.2 s) with a short sound of the piece's emote set - the mood the moment picks, the piece never stops:
    ///
    ///   just made an enemy fall over or fall (it is blamed, PawnRushTease.LastBlameAsAttacker)   도발 "메롱~"
    ///   ... and that was a revenge                                                               기쁨 "갚았다!"
    ///   just made to fall over or fall (PawnRushTease.LastBlameAsVictim)                         분노 "으으!" / 당황 "엥?"
    ///   anything else                                                                            기본 "안녕~"
    ///   an emote key while the whole-body emote cannot start (running, in the air, down)         that key's mood
    ///
    /// The PC that simulates the pieces decides (RagdollPawn.Tease.cs) and raises it as a SkillFxKind.Tease moment (count:
    /// the moment in bits 0-2 - MomentTease, MomentReply, MomentSticker - the mood in 3-5, half size in 6, "paid back" in 7;
    /// <see cref="Pack"/>); every PC writes what it hears here (<see cref="HeardTease"/>) and draws it: over the head
    /// (PawnRushTeaseShow), the victim's own screen (a tease, big), the blamer's screen edge (a reply) and the key hints
    /// (PawnRushTeaseHud). Nothing here gives any power: the free and paid sets are the same, the camera is never moved.
    /// Off with the rest of the loop (Enabled, -noTease); each part has its own switch below.
    /// </summary>
    public static partial class PawnRushTease
    {
        // ------------------------------------------------------------------ knobs (part B)

        /// <summary>The 메롱 key (C): off, the key does nothing.</summary>
        public static bool TeaseKey = true;
        /// <summary>An emote key pressed while the whole-body emote cannot start (running, jumping, down) shows that key's
        /// picture over the head instead of nothing. Standing, the whole-body emote plays as before.</summary>
        public static bool MovingSticker = true;
        /// <summary>The blamer's tease big on the victim's own screen (the fall notice's middle while falling, else the
        /// top middle).</summary>
        public static bool VictimScreen = true;
        /// <summary>The victim's reply on its blamer's screen edge.</summary>
        public static bool ReplyEdge = true;
        /// <summary>The small key hints at the bottom ("C 메롱!", "C 대꾸!", the start's "Ctrl+1~5 감정표현 · C 메롱").</summary>
        public static bool KeyHints = true;
        /// <summary>The avenger's own joy picture ("갚았다!") right after a revenge, by itself.</summary>
        public static bool RevengeJoy = true;

        /// <summary>How long a tease picture stays up over a head, and big on the victim's screen (s).</summary>
        public static float TeaseSeconds = 1.2f;
        /// <summary>One tease (C, or an emote key on the move) a piece in this many seconds; a press sooner is dropped.</summary>
        public static float TeaseEvery = 3f;
        /// <summary>How soon after a blame the tease's mood follows it, the victim's screen shows the tease and a reply
        /// shows on the blamer's screen (s; the key hints stay this long too).</summary>
        public static float TeaseContext = 3f;
        /// <summary>Added to TeaseContext on the host for a remote player's press, which arrives a round trip and its
        /// playback after that player's key hint began counting (s; offline and the host's own piece: none).</summary>
        public static float TeaseLagSlack = .5f;
        /// <summary>A plain press (nothing to tease about) this many seconds before a fall's blame on that piece (either
        /// side) becomes the tease, past the wait (s; 0: off). A fall is blamed only when a fall rule fires: the 8 m drop
        /// rule after about 1.3 s of free fall, more for a piece thrown upwards.</summary>
        public static float TeaseLate = 2f;
        /// <summary>The same piece teased again within this many seconds: the picture at RepeatScale.</summary>
        public static float RepeatSeconds = 10f;
        public static float RepeatScale = .5f;
        /// <summary>How long a reply stays on the blamer's screen edge (s).</summary>
        public static float ReplySeconds = 1.5f;
        /// <summary>The picture's letters over a head (m), never under StickerMinScreen of the picture's height, so it reads
        /// 15 m off (as the hindrance names, 04_구현/cc.md NamePop); not drawn past StickerRange (m).</summary>
        public static float StickerHeight = .45f, StickerMinScreen = .035f, StickerRange = 40f;
        /// <summary>... and never over this much of the picture's height (a piece close to a camera; the bubble round the
        /// letters is about 1.75 times as tall), so it never hides the course from someone racing.</summary>
        public static float StickerMaxScreen = .08f;
        /// <summary>How long the winner shows on the course before the result scenes (CrownFinish; 3.5 s without the loop),
        /// so both teams can emote (s).</summary>
        public static float FinishBannerSeconds = 6f;
        /// <summary>The start bar's countdown, the scene's own if that is longer (StartBar; 3 s in the scenes) (s).</summary>
        public static float StartCountdownSeconds = 5f;
        /// <summary>Whose teases this PC shows: -1 the settings line (GameSettings.TeaseFrom: 0 everyone's, 1 my team's, 2 none
        /// but my own); 0..2 overrides it.</summary>
        public static int OthersFrom = -1;

        // ------------------------------------------------------------------ the wire

        /// <summary>The emote ask that means the tease key (PawnInput.emote, the lab input's emoteAsk): past every emote slot
        /// (Ctrl+1 .. Ctrl+9).</summary>
        public const byte Ask = 10;

        /// <summary>The Tease moment's own moments (bits 0-2; 0 a blame and 1 a revenge are PawnRushBlame's): a tease on the
        /// piece just blamed (target: it), a reply to the blamer (target: it), any other picture (target: none, or the one a
        /// chained reply is for).</summary>
        public const int MomentTease = 2, MomentReply = 3, MomentSticker = 4;

        public static int Pack(int moment, int mood, bool small, bool paid) =>
            (moment & 7) | (mood & 7) << 3 | (small ? 1 << 6 : 0) | (paid ? 1 << 7 : 0);

        public static void Unpack(int count, out int moment, out int mood, out bool small, out bool paid)
        {
            moment = count & 7;
            mood = Mathf.Clamp((count >> 3) & 7, 0, EmoteSlots.PerPiece - 1);
            small = (count & 1 << 6) != 0;
            paid = (count & 1 << 7) != 0;
        }

        // ------------------------------------------------------------------ the key

        /// <summary>The tease key went down this frame (LegacyMoveInputSource into MoveIntent.Tease). Not while the chat or a
        /// name is typed, the menu or the settings are open; it works under the promotion cards and the other screens that
        /// take the mouse (unlike Ctrl+1 .., EmoteKeys.Blocked), since it is a key of its own.</summary>
        public static bool KeyPressed()
        {
            if (!Enabled || !TeaseKey) return false;
            if (ChatBox.KeysHeld || GameMenu.IsOpen || SettingsWindow.IsOpen || NameScreen.Showing || NameChange.Showing) return false;
            return GameSettings.Pressed(GameKey.Tease);
        }

        /// <summary>The emote ask a Pawn Rush round sends for the tease key (<paramref name="pressed"/>: pressed in a round),
        /// 0 for none.</summary>
        public static byte AskFor(bool pressed) => pressed && Enabled && TeaseKey ? Ask : (byte)0;

        // ------------------------------------------------------------------ what each mood looks and sounds like

        /// <summary>The picture's words (the free set; Korean, the string table's key - Loc.T them to draw).</summary>
        public static string Word(int mood, bool paid)
        {
            switch (mood)
            {
                case EmoteSlots.Taunt: return "메롱~";
                case EmoteSlots.Joy: return paid ? "갚았다!" : "야호!";
                case EmoteSlots.Dismay: return "엥?";
                case EmoteSlots.Rage: return "으으!";
                default: return "안녕~";
            }
        }

        /// <summary>The words' ink on the white bubble, one colour a mood.</summary>
        public static Color Ink(int mood)
        {
            switch (mood)
            {
                case EmoteSlots.Taunt: return new Color(.85f, .28f, .06f);
                case EmoteSlots.Joy: return new Color(.78f, .47f, 0f);
                case EmoteSlots.Dismay: return new Color(.11f, .43f, .82f);
                case EmoteSlots.Rage: return new Color(.79f, .16f, .16f);
                default: return new Color(.11f, .14f, .25f);
            }
        }

        /// <summary>The set's name under the picture on the victim's screen. There is one set a piece for now, so a stand-in
        /// ("폰 기본 세트"); the shop's sets will name themselves here.</summary>
        public static string SetName(PieceKind piece) => Loc.F("{0} 기본 세트", Loc.T(ChessPieces.Name(piece)));

        /// <summary>The short sound of the piece's emote set for that mood (Resources/Emotes/Sfx; one of the sounds that
        /// mood's whole-body emote already plays). Picked by name, not by ear: 추측 that each is short.</summary>
        public static string Sound(PieceKind piece, int mood)
        {
            mood = Mathf.Clamp(mood, 0, EmoteSlots.PerPiece - 1);
            switch (piece)
            {
                case PieceKind.Rook: return RookSounds[mood];
                case PieceKind.Bishop: return BishopSounds[mood];
                case PieceKind.Knight: return KnightSounds[mood];
                case PieceKind.Queen: return QueenSounds[mood];
                default: return PawnSounds[mood];
            }
        }

        // basic, taunt, joy, dismay, rage (EmoteSlots order)
        static readonly string[] PawnSounds = { "chime", "rubber", "clap", "boing", "kettle" };
        static readonly string[] RookSounds = { "rook_cute_bonk", "rook_clang", "rook_whistle", "rook_boing", "rook_kettle" };
        static readonly string[] BishopSounds = { "bishop_bell_ding", "bishop_bell_long", "bishop_jingle", "bishop_bell_drop", "bishop_book_slam" };
        static readonly string[] KnightSounds = { "knight_snort", "knight_toot", "knight_ching", "knight_boing", "knight_neigh" };
        static readonly string[] QueenSounds = { "queen_bell_ding", "queen_fan_open", "queen_harp_up", "queen_glass_crack", "queen_ground_crack" };

        // ------------------------------------------------------------------ whose teases this screen shows

        /// <summary>This PC's choice: 0 everyone's, 1 my team's only, 2 none but my own.</summary>
        public static int OthersShown => OthersFrom >= 0 ? Mathf.Clamp(OthersFrom, 0, 2) : GameSettings.TeaseFrom;

        /// <summary>This screen draws and plays a tease by <paramref name="by"/> (team <paramref name="byTeam"/>); <paramref
        /// name="me"/> is this PC's own piece (null: none), <paramref name="myTeam"/> its team.</summary>
        public static bool Shows(GameObject by, int byTeam, GameObject me, int myTeam)
        {
            if (by != null && by == me) return true;
            switch (OthersShown)
            {
                case 2: return false;
                case 1: return me != null && byTeam == myTeam;
                default: return true;
            }
        }

        /// <summary>This PC's own piece and its team as the pieces' side sees them (RagdollPawn.IsSelf; PawnRushTeaseShow keeps
        /// it), for a HUD that cannot see the pieces; null and -1 for none.</summary>
        public static GameObject SelfPawn;
        public static int SelfTeam = -1;

        // ------------------------------------------------------------------ what every PC heard

        /// <summary>A tease as this PC heard it.</summary>
        public struct TeaseNote
        {
            /// <summary>The piece that teased, and the one it was at (a tease: its victim; a reply: its blamer; else null).</summary>
            public GameObject By, On;
            public string ByName;
            public PieceKind ByPiece;
            public int ByTeam;
            /// <summary>MomentTease, MomentReply or MomentSticker.</summary>
            public int Moment;
            /// <summary>EmoteSlots.Basic .. Rage.</summary>
            public int Mood;
            /// <summary>Half size (the same piece teased again soon); "갚았다!" (a revenge's).</summary>
            public bool Small, Paid;
            /// <summary>This PC's Time.time when it heard it.</summary>
            public float At;

            public float Age => Time.time - At;
            public string Word => PawnRushTease.Word(Mood, Paid);
            /// <summary>A key's (C, or an emote key on the move), not the automatic joy after a revenge (a plain picture
            /// with "갚았다!": a press never makes one).</summary>
            public bool Pressed => !(Moment == MomentSticker && Paid);
        }

        static readonly Dictionary<GameObject, TeaseNote> teasesBy = new Dictionary<GameObject, TeaseNote>();
        static readonly Dictionary<GameObject, TeaseNote> teasesOn = new Dictionary<GameObject, TeaseNote>();
        static readonly Dictionary<GameObject, TeaseNote> repliesTo = new Dictionary<GameObject, TeaseNote>();

        /// <summary>A tease heard on this PC (every PC; after it is written down).</summary>
        public static event Action<TeaseNote> Teased;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void BootTease()
        {
            teasesBy.Clear();
            teasesOn.Clear();
            repliesTo.Clear();
            SelfPawn = null;
            SelfTeam = -1;
        }

        /// <summary>The newest tease <paramref name="pawn"/>'s player pressed (any moment; not the automatic joy after a
        /// revenge, so the key hints do not take it for a press).</summary>
        public static bool LastTeaseBy(GameObject pawn, out TeaseNote tease) => FindTease(teasesBy, pawn, out tease);

        /// <summary>The newest tease at <paramref name="pawn"/> by the enemy that had just made it fall over or fall.</summary>
        public static bool LastTeaseOn(GameObject pawn, out TeaseNote tease) => FindTease(teasesOn, pawn, out tease);

        /// <summary>The newest reply to <paramref name="pawn"/> by a piece it had just made fall over or fall.</summary>
        public static bool LastReplyTo(GameObject pawn, out TeaseNote reply) => FindTease(repliesTo, pawn, out reply);

        static bool FindTease(Dictionary<GameObject, TeaseNote> table, GameObject pawn, out TeaseNote tease)
        {
            tease = default;
            if (!Enabled || pawn == null || !table.TryGetValue(pawn, out tease)) return false;
            return true;
        }

        /// <summary>The tease moment's listener (PawnRushTeaseShow) on every PC: a tease as it arrived.</summary>
        public static void HeardTease(TeaseNote tease)
        {
            if (tease.By == null) return;
            if (teasesBy.Count + teasesOn.Count + repliesTo.Count >= 96)
            {
                PruneTeases(teasesBy);
                PruneTeases(teasesOn);
                PruneTeases(repliesTo);
            }
            if (tease.Pressed) teasesBy[tease.By] = tease;
            if (tease.On != null && tease.Moment == MomentTease) teasesOn[tease.On] = tease;
            if (tease.On != null && tease.Moment == MomentReply) repliesTo[tease.On] = tease;
            var e = Teased;
            if (e == null) return;
            try { e(tease); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        // Pieces gone with their scene leave their lines behind: dropped once the lists grow (as the blames').
        static void PruneTeases(Dictionary<GameObject, TeaseNote> table)
        {
            gone.Clear();
            foreach (var key in table.Keys) if (key == null) gone.Add(key);
            foreach (var key in gone) table.Remove(key);
            gone.Clear();
        }

        /// <summary>The words the match log's tease and reply lines carry ("mood=taunt").</summary>
        public static string MoodWord(int mood)
        {
            switch (mood)
            {
                case EmoteSlots.Taunt: return "taunt";
                case EmoteSlots.Joy: return "joy";
                case EmoteSlots.Dismay: return "dismay";
                case EmoteSlots.Rage: return "rage";
                default: return "basic";
            }
        }
    }
}
