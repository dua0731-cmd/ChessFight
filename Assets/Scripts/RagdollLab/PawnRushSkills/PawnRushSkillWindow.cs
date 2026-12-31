using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 개발자 폰러쉬 스킬트리 - the developers' skill tree (JY-skill-lab, 2026-11-19; the user: "스킬 창을 따로 만들고, 거기에 각 칸에
    /// 드래그 앤 드롭으로 스킬들이 ... 자유롭게 넣었다 뺐다 할 수 있는 거야. 막 바꿔보면서 테스트할 수 있게 ... 개발자용 테스트",
    /// "창은 k키 같은 걸로 열리게", "아무 기물에다 넣을 수 있게", and its name: "이걸 '개발자 폰러쉬 스킬트리'라 이름짓고"). K opens
    /// it. What it edits is PawnRushSkillParams.loadout, kept on this PC between plays.
    ///
    /// Laid out to the user's sketch on 2026-11-27 ("개발자 스킬트리 UI를 이런식으로 만드는건 어때?", "파란색 동그라미 부분에
    /// 만들어둔 스킬들이 쫙 표시되고, 빨간색 화살표처럼 저 영역에 드래그&amp;드롭으로 스킬들을 교체하는거야", "'3판-가' 이런 용어는 더
    /// 헷갈리니 없애고, 스킬 설명란이나 아이콘에 초급/중급/상급 여부랑 쿨타임, cc기 종류 등 나와있어야해", "마우스 커서를 호버하면
    /// 패널이 떠서 스킬 영상이 재생되면 좋겠어", "일단 이번에 만든 최종 후보 스킬들만"):
    ///   - at the left a strip of the pieces: each its chess icon, its name and the little pictures of what it holds (so
    ///     every piece's loadout still shows at a glance);
    ///   - beside it the piece picked: its picture on top (PawnRushSkillWindow.Clips.cs) and its slots under it, each the
    ///     skill's picture (framed in its grade's colour, the grade's letter in its corner) and what it is: the name, the
    ///     grade and the cooldown, the hindrances with their seconds (PawnRushSkillFacts), one line of what it does; then
    ///     the piece's support (G);
    ///   - in the middle every skill of the tab as cards - "최종 후보" the set 4판's forty-five, "폐기 스킬" every one before
    ///     them (still usable) - the picked piece's own, or every piece's; a card dragged onto a slot goes in, and a slot
    ///     clicked and then a card, or a card clicked and then a slot, too; the cross on a slot under the mouse empties it;
    ///   - at the right the options: how many slots (1, 2, 3), the support on or off, (a room) who may change it, and
    ///     emptying the slots;
    ///   - a skill under the mouse (a card or a slot) opens a panel beside it: its clip playing like a GIF, its grade,
    ///     cooldown and hindrances, and all of what it does.
    /// The sets and their names ("4판 가", "3안-b", ...) are gone from the window (the loadouts that come with the game stay
    /// in PawnRushLoadout.Preset for the code).
    ///
    /// Every change is two numbers (PawnRushLoadout.Apply). Where this PC runs the skills itself (offline, a match's host)
    /// the window makes the change; elsewhere it is asked of the host (<see cref="Send"/>) and shows when the host's
    /// loadout comes back.
    ///
    /// 2026-11-27 (the user: "스킬트리 키는 f1~f4중 빈 것으로, esc를 눌러 나갈 수 있도록", and the options "기물 변경 -
    /// 폰/비숍/나이트/룩/퀸, 스킬 해금 치트 - f/e/r, 궁극기 - on/off, 스킬 쿨타임 - 기본/50%감소/25%감소/없음"): F2, Esc closes
    /// it; under the piece's picture "이 기물로 바꾸기" makes this player's piece that one (PawnRushLoadout.OpPiece).
    ///
    /// R965 (JY-skill-test-1127 merged into main, the team's meeting, the user 2026-11-30: "개발자 스킬트리는 남겨놓되 방장만 열 수
    /// 있고, 방장만 각 기물의 스킬들을 자유롭게 넣었다 뺐다 할 수 있고 그게 모든 유저한테 적용돼. 오른쪽 패널에 치트들도 마찬가지",
    /// "저 스킬들을 '1차 확정'탭을 추가해 거기로 옮겨줘", "스킬 해금 타이밍 옵션도 기본은 처음부터 2개 다 열리는걸로 하면서 '1차
    /// 오프닝-미니게임/2차 미들-미니게임', '앞이랑 동일하되 폰은 스킬 3개+1개는 처음부터'"): it opens for the room's manager alone
    /// (the course's Blocked), who changes every piece's slots and every option and cheat for everyone (the per-player slots
    /// of 11-27 are gone); three tabs - "1차 확정" (PawnRushSkillIds.Confirmed, first), "최종 후보", "폐기 스킬"; the unlock
    /// cheat became the slots' unlock timing. What the manager makes is kept on its PC (<see cref="KeepsOwn"/>) and played
    /// again over the game's loadout in its next room.
    /// </summary>
    [DefaultExecutionOrder(260)]
    public partial class PawnRushSkillWindow : MonoBehaviour
    {
        public const string Title = "개발자 폰러쉬 스킬트리";

        public KeyCode toggleKey = KeyCode.K;

        /// <summary>The numbers whose loadout this window edits.</summary>
        public PawnRushSkillParams Skills;
        /// <summary>May this change (PawnRushLoadout's Op numbers) be made here now? Unset: yes.</summary>
        public Func<int, bool> CanEdit;
        /// <summary>Why not, for the player.</summary>
        public Func<int, string> LockedNote;
        /// <summary>Set where another PC runs the skills (a match's host): a change is asked of it instead of made here.</summary>
        public Action<int, int> Send;
        /// <summary>A change was made here (not one sent on).</summary>
        public Action Changed;
        /// <summary>The names of the slots' keys, as this scene binds them.</summary>
        public Func<int, string> KeyName;
        /// <summary>A room: the "only the manager changes it" switch is shown.</summary>
        public Func<bool> ShowLock;
        /// <summary>The window may not be opened now (the entrance screen still up).</summary>
        public Func<bool> Blocked;
        /// <summary>The slots this player sees and changes (its own in the skill test); unset: the numbers' loadout.</summary>
        public Func<PawnRushLoadout> Own;
        /// <summary>A change made on this PC (unset: made to the numbers' loadout here).</summary>
        public Func<int, int, bool> Apply;
        /// <summary>The piece this player plays now (the piece cheat's button); unset: no button.</summary>
        public Func<PieceKind> MyPiece;
        /// <summary>This player's team, whose pictures are shown (R1158); unset: white's.</summary>
        public Func<int> MyTeam;
        /// <summary>This player may change the options at the right (the room's manager); unset: yes.</summary>
        public Func<bool> Manager;
        /// <summary>A change made through <see cref="Send"/> or <see cref="Apply"/> is kept on this PC as well (R965: the room
        /// manager's own setup for its next room; the course plays it again with PawnRushCourseSkills.ReplaySaved).</summary>
        public bool KeepsOwn;

        PawnRushLoadout OwnLo => (Own != null ? Own() : null) ?? Skills.loadout;
        bool IsManager => Manager == null || Manager();
        /// <summary>The window frees the mouse itself while it is open (the course: GameSettings.PointerTaken, as the
        /// promotion cards do). The lab's scenes keep their own cursor rule (LabGame.UiWantsCursor).</summary>
        public bool OwnCursor;

        /// <summary>For a picture of the window (PawnRushSkillWindowShot): the panel of this skill as if the mouse were on its
        /// card (0: none).</summary>
        [NonSerialized] public int ShotHover;

        /// <summary>For a picture of the window: the piece picked (a PawnRushLoadout row) and whether every piece's skills
        /// show.</summary>
        public void ShotPick(int row, bool every)
        {
            pieceRow = Mathf.Clamp(row, 0, PawnRushLoadout.Rows - 1);
            allPieces = every;
            selSlot = -1;
            scroll = 0f;
        }

        public bool Open { get; private set; }
        /// <summary>A skill tree is open somewhere in this scene: the mouse is its own (the lab's cursor rule reads this).</summary>
        public static bool AnyOpen { get; private set; }
        /// <summary>The window's place on the screen while it is open (for the cursor: clicks on it are its own).</summary>
        public Rect Area { get; private set; }

        // (R965: a key of its own - a setup kept before the 1st confirmed skills, under "ChessFight.PawnRushLoadout", would
        // play the old defaults over the game's.)
        static readonly string Pref = ChessFight.Network.SteamEdition.SavedKey("ChessFight.PawnRushLoadout.R965"),
                               RenewedPref = ChessFight.Network.SteamEdition.SavedKey("ChessFight.PawnRushLoadout.Renewed1227");
        /// <summary>The loadout that comes with the game whose number empties every slot (PawnRushLoadout.Preset).</summary>
        const int EmptyPreset = 2;
        // The "폐기 스킬" tab's groups, in this order.
        static readonly SkillOrigin[] GroupOrder =
            { SkillOrigin.Kits, SkillOrigin.Pool, SkillOrigin.PawnRush, SkillOrigin.IdeaBook, SkillOrigin.QueenHill, SkillOrigin.SwordFight, SkillOrigin.Plan2 };

        int pieceRow;                    // the piece picked in the strip (a PawnRushLoadout row)
        int selSlot = -1;                // the slot picked under it: a card clicked goes there
        bool allPieces;                  // the middle shows every piece's skills (else the picked piece's own)
        // The tab (R965): "1차 확정" (the 1st confirmed skills), "최종 후보", "폐기 스킬".
        const int TabConfirmed = 0, TabPrayer = 1, TabFinal = 2, TabOld = 3;   // (R1251: the bishop's prayer, PawnRushSkillWindow.Prayer.cs)
        int tab = TabConfirmed;
        bool showIdeas;
        int ideasHidden;
        int dragId, pickId, hoverId, hoverNow;
        bool hoverSupport, hoverSupportNow;
        Rect hoverRect, hoverRectNow;
        float hoverSince, scroll;
        readonly string[] countText = { "1개", "2개", "3개" };
        static readonly string[] SupportText = { "켬", "끔" }, LockText = { "모두", "방장만" };
        // Where each skill sits, kept until the loadout changes.
        int activeHash = int.MinValue;
        readonly Dictionary<int, string> placedAt = new Dictionary<int, string>();
        readonly Dictionary<int, int> placedRows = new Dictionary<int, int>();
        string message = "";
        bool messageWarn;
        float messageUntil;
        bool cursorTaken, savedVisible;
        CursorLockMode savedLock;
        GUIStyle label, small, smallOne, smallRight, title, cardName, cardNameWrap, nameBig, center, emptyText, keyHead, glyph, glyphList, tabName, tiny;
        GUIContent measure;
        Texture2D white;
        // R1149: one for the run, as the window's two fonts: made anew every match, every letter of the window was drawn into them again
        // (0.5 s as a room's manager first opened it, in the logs of 12-22).
        static readonly Dictionary<(string, int, int), string> fitted = new Dictionary<(string, int, int), string>();
        static Font letters, symbols;
        readonly int[] slotIndex = new int[PawnRushLoadout.Slots];
        readonly int[] rowIndex = new int[PawnRushLoadout.Rows];

        // The middle's lines this frame: a group's heading (entry null) or a skill's card.
        struct Line
        {
            public SkillEntry entry;
            public string head;
        }

        readonly List<Line> lines = new List<Line>();
        readonly HashSet<int> listed = new HashSet<int>();

        const float StripW = 88f, OptW = 272f, Gap = 14f, HeadH = 44f, CardMinW = 232f, CardH = 118f, CardGap = 10f, GroupH = 28f,
                    PanelW = 392f;

        // The skills' pictures (Tools/SkillIcons), by skill number, loaded when first shown: the white team's, and the black
        // team's in "Black/" (R1158: the same drawings with the pieces' colours changed over).
        const string IconFolder = "PawnRushSkillIcons/";
        static readonly Dictionary<(int id, bool black), Texture2D> icons = new Dictionary<(int id, bool black), Texture2D>();
        static Texture2D unknownIcon;
        static bool unknownTried;

        static readonly Color Panel = new Color(0.05f, 0.07f, 0.12f, 0.97f), Card = new Color(0.14f, 0.17f, 0.25f, 1f),
            CardHover = new Color(0.2f, 0.24f, 0.34f, 1f), CardEdge = new Color(1f, 1f, 1f, 0.2f), Edge = new Color(1f, 1f, 1f, 0.14f),
            Lit = new Color(1f, 0.85f, 0.3f, 1f), PickFill = new Color(1f, 0.85f, 0.3f, 0.14f), SlotEmpty = new Color(1f, 1f, 1f, 0.04f),
            Ink = new Color(0.95f, 0.96f, 0.98f), Faint = new Color(0.62f, 0.66f, 0.74f),
            Warn = new Color(1f, 0.62f, 0.5f), Good = new Color(0.62f, 0.9f, 0.68f),
            Dim = new Color(0.01f, 0.02f, 0.04f, 0.74f), StripFill = new Color(0.08f, 0.1f, 0.16f, 0.96f), StripHover = new Color(0.12f, 0.15f, 0.23f, 0.97f),
            PortraitFill = new Color(0.09f, 0.12f, 0.19f, 1f), HoverFill = new Color(0.04f, 0.05f, 0.09f, 0.98f),
            // The support's teal (the light that ties the two when it arrives, PawnRushSkillFx.Support.cs).
            SupportTint = new Color(0.35f, 0.88f, 0.8f), SupportFill = new Color(0.12f, 0.24f, 0.25f, 1f),
            SupportHover = new Color(0.17f, 0.31f, 0.32f, 1f), SupportEdge = new Color(0.35f, 0.88f, 0.8f, 0.5f);

        /// <summary>The "JY" tag's colour (the user's own skills).</summary>
        static readonly Color JyTint = new Color(1f, 0.55f, 0.42f);
        /// <summary>The 3판 ones brought back: their tag's colour.</summary>
        static readonly Color KeptTint = new Color(0.62f, 0.86f, 1f);

        /// <summary>The grades' colours: 초급 green, 중급 blue, 상급 violet.</summary>
        static readonly Color[] GradeTint =
            { Color.clear, new Color(0.48f, 0.88f, 0.56f, 1f), new Color(0.5f, 0.74f, 1f, 1f), new Color(0.88f, 0.62f, 1f, 1f) };

        /// <summary>The loadout this PC last had, into <paramref name="skills"/> (call once the numbers are set); the game's
        /// (PawnRushLoadout.GameDefault, R965) when it has kept none.</summary>
        public static void LoadSaved(PawnRushSkillParams skills)
        {
            if (skills == null) return;
            if (skills.loadout == null) skills.loadout = PawnRushLoadout.Preset(0);
            // R1232: a build without this window reads nothing back.
            if (!PawnRushCourseSkills.LoadoutEdits)
            {
                skills.loadout.CopyFrom(PawnRushFunHud.GameLoadout());
                return;
            }
            // (12-05 fun test, PawnRushFunHud.cs: while the pawn's F is the old step, a key of its own and the test's loadout.)
            string kept = PlayerPrefs.GetString(PawnRushFunHud.KeptKey(Pref), "");
            var loadout = string.IsNullOrEmpty(kept) ? PawnRushFunHud.GameLoadout() : PawnRushLoadout.Decode(kept);
            // R1227: one kept before the game's own skills changed (the bishop's rope, the queen's shove) gets them, once: what
            // its player picks after that stays.
            if (!PawnRushFunTest.On && !PawnRushPlus.On && PlayerPrefs.GetInt(RenewedPref, 0) == 0)
            {
                if (!string.IsNullOrEmpty(kept) && loadout.RenewOldDefaults()) Save(loadout);
                PlayerPrefs.SetInt(RenewedPref, 1);
            }
            skills.loadout.CopyFrom(loadout);
        }

        /// <summary>Keeps a loadout as this PC's own for the next play.</summary>
        public static void Save(PawnRushLoadout loadout)
        {
            if (loadout != null) PlayerPrefs.SetString(PawnRushFunHud.KeptKey(Pref), loadout.Encode());
        }

        void Update()
        {
            UpdatePick();   // (R1251: PawnRushSkillWindow.Pick.cs)
            if (Open && Blocked != null && Blocked()) Toggle();
            if (LegacyKeys.Down(toggleKey) && !ChatBox.KeysHeld && !GameMenu.IsOpen && !SettingsWindow.IsOpen
                && (Open || Blocked == null || !Blocked())) Toggle();
            // Esc closes it (and the in-game menu leaves that Esc alone: GameMenu.TakeEscape, every frame it is open).
            if (Open)
            {
                GameMenu.TakeEscape();
                if (LegacyKeys.Down(KeyCode.Escape) && !ChatBox.KeysHeld) Toggle();
            }
            if (!OwnCursor) return;
            if (Open || Picking) TakeCursor();
            else GiveCursorBack();
        }

        void OnDisable()
        {
            EndPick();
            if (Open) AnyOpen = false;
            GiveCursorBack();
        }

        public void Toggle()
        {
            Open = !Open;
            AnyOpen = Open;
            dragId = pickId = 0;
        }

        // The mouse is the window's while it is open (every frame: whatever locks the cursor under it would leave it
        // unclickable), and goes back as it was.
        void TakeCursor()
        {
            if (!cursorTaken)
            {
                cursorTaken = true;
                savedLock = Cursor.lockState;
                savedVisible = Cursor.visible;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameSettings.PointerTaken = true;
        }

        void GiveCursorBack()
        {
            if (!cursorTaken) return;
            cursorTaken = false;
            // The menu or the match sheet, opened over the window, holds the mouse on.
            if (GameMenu.IsOpen || VoiceHud.SheetOpen) return;
            GameSettings.PointerTaken = false;
            if (savedLock == CursorLockMode.Locked && !Application.isFocused) return;
            Cursor.lockState = savedLock;
            Cursor.visible = savedVisible;
        }

        bool Allowed(int op) => Skills != null && (CanEdit == null || CanEdit(op));

        void Say(string text, bool warn = true)
        {
            message = text;
            messageWarn = warn;
            messageUntil = Time.unscaledTime + 3f;
        }

        /// <summary>One change: made here, or asked of the PC that runs the skills. False when it is not allowed.</summary>
        bool Change(int op, int value)
        {
            if (Skills == null) return false;
            if (!Allowed(op))
            {
                string why = LockedNote != null ? LockedNote(op) : "";
                Say(string.IsNullOrEmpty(why) ? "지금은 바꿀 수 없어요" : why);
                return false;
            }
            if (KeepsOwn && (Send != null || Apply != null))
            {
                // Kept as it will be once made (R965: the manager's setup, for its next room). R1149: always on what this PC had kept,
                // never on the loadout being played - that is the same one when it plays its own, and else the game's (3, 2, 1 being
                // counted, the host not answered yet) or the last manager's: one change then took the place of everything kept.
                var own = new PawnRushSkillParams();
                LoadSaved(own);
                if (own.loadout.Apply(op, value)) Save(own.loadout);
            }
            if (Send != null)
            {
                Send(op, value);   // the host's loadout coming back shows it
                return true;
            }
            if (Apply != null)
            {
                Apply(op, value);   // (the course starts the skills over)
                return true;
            }
            if (!Skills.loadout.Apply(op, value)) return true;
            Save(Skills.loadout);
            Changed?.Invoke();
            return true;
        }

        void Put(int row, int slot, int id)
        {
            var entry = PawnRushSkillBook.Find(id);
            if (id != 0 && (entry == null || !entry.built))
            {
                Say("아직 칸에 넣을 수 없는 스킬이에요 (계획만 있어요)");
                return;
            }
            pickId = 0;
            if (!Change(row * PawnRushLoadout.Slots + slot, id)) return;
            var piece = PawnRushLoadout.RowPieces[row];
            string where = $"{ChessPieces.Name(piece)} {KeyShort(slot)}";
            if (entry == null) Say($"{where} 칸을 비웠어요", false);
            else if (!ShowsSlot(OwnLo, row, slot)) Say($"{where} ← {entry.name}. 이 칸은 꺼져 있어요 (칸 수를 늘리면 돌아요)");
            else if (entry.Old && entry.home != piece)
                Say($"{where} ← {entry.name}. {ChessPieces.Name(entry.home)}용으로 만든 옛 스킬이라 이펙트와 소리가 안 나올 수 있어요");
            else Say($"{where} ← {entry.name}", false);
        }

        // ---------------------------------------------------------------- drawing parts

        static Font Letters() => letters != null ? letters : letters = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Segoe UI", "Arial" }, 13);

        /// <summary>How many steps <see cref="PrewarmLetters"/> has.</summary>
        internal const int LetterSteps = 6;

        /// <summary>R1149: the window's letters put in its font behind a match's loading screen (PawnRushPrewarm, on the PC of the
        /// room's manager), a frame each step: drawn as the window first opened, they stopped that PC for half a second (12-22) - and
        /// the whole match, where it hosts. Each step asks for the ones before it again (a millisecond), so that none is put out as
        /// the font's picture grows. In EnsureStyles' sizes.</summary>
        internal static void PrewarmLetters(int step)
        {
            const string Fixed = "0123456789.,:%+-×…·()[]'?!~←①②③ABCDEFGKMQRSabcdefgkm폰나이트비숍룩퀸킹초중상급개발자러쉬스킬리차확정최종후보폐기옵션칸수지원궁극게이지치쿨타임해금밍바꿀있는사람물변경켬끔꺼짐모두방장만전체닫기어있음내";
            var named = new HashSet<char>(Fixed);
            foreach (var entry in PawnRushSkillBook.All) named.UnionWith(entry.name ?? "");
            var every = new HashSet<char>(named);
            foreach (var entry in PawnRushSkillBook.All)
            {
                every.UnionWith(PawnRushSkillBook.Card(entry.id) ?? "");
                every.UnionWith(PawnRushSkillBook.How(entry.id) ?? "");
            }
            string names = string.Concat(named), all = string.Concat(every);
            var font = Letters();
            for (int i = 0; i <= step; i++)
                switch (i)
                {
                    case 0: font.RequestCharactersInTexture(all, 11); break;
                    case 1: font.RequestCharactersInTexture(all, 13); break;
                    case 2: font.RequestCharactersInTexture(names, 13, FontStyle.Bold); break;
                    case 3: font.RequestCharactersInTexture(names, 11, FontStyle.Bold); break;
                    case 4: font.RequestCharactersInTexture(names, 17, FontStyle.Bold); break;
                    case 5:
                        font.RequestCharactersInTexture(Fixed, 10);
                        foreach (int size in new[] { 12, 18, 24 }) font.RequestCharactersInTexture(Fixed, size, FontStyle.Bold);
                        break;
                }
        }

        void EnsureStyles()
        {
            if (label != null) return;
            Letters();
            label = new GUIStyle(GUI.skin.label) { font = letters, fontSize = 13, richText = true, wordWrap = false, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            label.normal.textColor = Ink;
            small = new GUIStyle(label) { fontSize = 11, wordWrap = true, alignment = TextAnchor.UpperLeft };
            small.normal.textColor = Faint;
            smallOne = new GUIStyle(small) { wordWrap = false, alignment = TextAnchor.MiddleLeft };
            smallRight = new GUIStyle(smallOne) { alignment = TextAnchor.MiddleRight };
            tiny = new GUIStyle(smallOne) { fontSize = 10, alignment = TextAnchor.MiddleCenter };
            tiny.normal.textColor = Ink;
            title = new GUIStyle(label) { fontSize = 17, fontStyle = FontStyle.Bold };
            cardName = new GUIStyle(label) { fontSize = 13, fontStyle = FontStyle.Bold };
            cardNameWrap = new GUIStyle(cardName) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            nameBig = new GUIStyle(label) { fontSize = 24, fontStyle = FontStyle.Bold };
            tabName = new GUIStyle(label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            center = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            emptyText = new GUIStyle(smallOne) { alignment = TextAnchor.MiddleCenter };
            keyHead = new GUIStyle(label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            keyHead.normal.textColor = Lit;
            if (symbols == null) symbols = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Symbol", "Malgun Gothic", "Arial Unicode MS" }, 34);
            glyph = new GUIStyle(GUI.skin.label) { font = symbols, fontSize = 28, alignment = TextAnchor.MiddleCenter };
            glyph.normal.textColor = Ink;
            glyphList = new GUIStyle(glyph) { fontSize = 22 };
            measure = new GUIContent();
            white = Texture2D.whiteTexture;
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = old * c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        void Frame(Rect r, Color c, float t = 1f)
        {
            Fill(new Rect(r.x, r.y, r.width, t), c);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        float TextW(string text, GUIStyle style)
        {
            measure.text = text;
            return style.CalcSize(measure).x;
        }

        /// <summary>The text as it fits <paramref name="width"/> in <paramref name="style"/>, cut with "…" (kept: every frame
        /// asks for the same ones).</summary>
        string Fit(string text, GUIStyle style, float width)
        {
            if (string.IsNullOrEmpty(text) || width <= 8f) return "";
            var key = (text, Mathf.RoundToInt(width), style.fontSize * 2 + (style.fontStyle == FontStyle.Bold ? 1 : 0));
            if (fitted.TryGetValue(key, out var done)) return done;
            string result = text;
            if (TextW(text, style) > width)
            {
                int lo = 0, hi = text.Length - 1;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) / 2;
                    if (TextW(text.Substring(0, mid) + "…", style) <= width) lo = mid;
                    else hi = mid - 1;
                }
                result = text.Substring(0, lo).TrimEnd() + "…";
            }
            if (fitted.Count > 4000) fitted.Clear();
            fitted[key] = result;
            return result;
        }

        /// <summary>A button drawn by hand (the window takes its own mouse events for the drag).</summary>
        bool Chip(Rect r, string text, bool on)
        {
            bool mouse = r.Contains(Event.current.mousePosition);
            Fill(r, on ? new Color(1f, 0.85f, 0.3f, 0.18f) : mouse ? new Color(1f, 1f, 1f, 0.11f) : new Color(1f, 1f, 1f, 0.05f));
            Frame(r, on ? Lit : Edge);
            var old = label.normal.textColor;
            label.normal.textColor = on ? Lit : Ink;
            var oldAlign = label.alignment;
            label.alignment = TextAnchor.MiddleCenter;
            GUI.Label(r, text, label);
            label.alignment = oldAlign;
            label.normal.textColor = old;
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && mouse)
            {
                e.Use();
                return true;
            }
            return false;
        }

        /// <summary>A small coloured tag at (x, y): its text in <paramref name="tint"/> on a wash of it. Returns its width.</summary>
        float Tag(float x, float y, string text, Color tint, float h = 18f, float wash = 0.2f)
        {
            float w = TextW(text, smallOne) + 12f;
            var r = new Rect(x, y, w, h);
            Fill(r, new Color(tint.r, tint.g, tint.b, wash));
            var oldColor = smallOne.normal.textColor;
            var oldAlign = smallOne.alignment;
            smallOne.normal.textColor = tint;
            smallOne.alignment = TextAnchor.MiddleCenter;
            GUI.Label(r, text, smallOne);
            smallOne.normal.textColor = oldColor;
            smallOne.alignment = oldAlign;
            return w;
        }

        static string Glyph(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.King: return "♚";
                case PieceKind.Queen: return "♛";
                case PieceKind.Rook: return "♜";
                case PieceKind.Bishop: return "♝";
                case PieceKind.Knight: return "♞";
                default: return "♟";
            }
        }

        string KeyOf(int slot) => KeyName != null ? KeyName(slot) : slot == 0 ? "F" : slot == 1 ? "E" : slot == 2 ? "R" : "Q";

        /// <summary>A slot's key alone ("R" of "R (아직 코스 없음)").</summary>
        string KeyShort(int slot)
        {
            string key = KeyOf(slot);
            int cut = key.IndexOf(' ');
            return cut > 0 ? key.Substring(0, cut) : key;
        }

        /// <summary>The keys of the first <paramref name="n"/> slots: "F E R".</summary>
        string KeysUpTo(int n)
        {
            string keys = "";
            for (int k = 0; k < n; k++) keys += (k > 0 ? " · " : "") + KeyShort(k);
            return keys;
        }

        static Texture2D UnknownIcon()
        {
            if (!unknownTried)
            {
                unknownTried = true;
                unknownIcon = Resources.Load<Texture2D>(IconFolder + "Unknown");
            }
            return unknownIcon;
        }

        /// <summary>A skill's picture for a player of <paramref name="team"/> (the skill bar's and its sheet's,
        /// PawnRushSkillBar).</summary>
        public static Texture2D SkillIcon(int id, int team) => id != 0 ? IconOf(id, team) : null;

        /// <summary>A graded skill's cooldown under the room's cooldown option (0: none, or no grade): the 4판's by its grade,
        /// a 3판 one brought back by its own number.</summary>
        public static float CooldownOf(int id, PawnRushSkillParams s)
        {
            if (PawnRushSkillIds.GradeOf(id) == 0 || s == null) return 0f;
            return PawnRushSkillFacts.Cooldown(id, s) * (s.loadout != null ? s.loadout.CooldownFactor : 1f);
        }

        /// <summary>A skill's picture: the one named after its PawnRushSkillIds constant, else its base skill's (a set's
        /// variant), else the question mark. The black team's own where there is one, else the white team's.</summary>
        static Texture2D IconOf(int id, int team)
        {
            bool black = team == ChessFight.Gameplay.Teams.Black;
            bool stole = PawnRushSkillBook.Stole(id);   // (its own picture in 폰 러쉬 추가판)
            int key = stole ? -id : id;
            if (icons.TryGetValue((key, black), out var tex)) return tex;
            string name = stole ? PawnRushSkillBook.StolePicture : PawnRushSkillFacts.IdName(id);
            if (name != null) tex = Picture(name, black);
            if (tex == null && stole) tex = Picture(PawnRushSkillFacts.IdName(id), black);
            int baseId = PawnRushSkillIds.BaseOf(id);
            string baseName = baseId != id ? PawnRushSkillFacts.IdName(baseId) : null;
            if (tex == null && baseName != null) tex = Picture(baseName, black);
            if (tex == null) tex = UnknownIcon();
            icons[(key, black)] = tex;
            return tex;
        }

        static Texture2D Picture(string name, bool black)
        {
            var tex = black ? Resources.Load<Texture2D>(IconFolder + "Black/" + name) : null;
            return tex != null ? tex : Resources.Load<Texture2D>(IconFolder + name);
        }

        /// <summary>The skill's picture in <paramref name="r"/> (a skill that is only a plan: the question mark; no
        /// pictures at all: its piece's glyph).</summary>
        void DrawIcon(Rect r, SkillEntry entry, float alpha = 1f)
        {
            var tex = entry.built ? IconOf(entry.id, MyTeam != null ? MyTeam() : ChessFight.Gameplay.Teams.White) : UnknownIcon();
            var old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * alpha);
            if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
            else GUI.Label(r, Glyph(entry.home), r.height > 34f ? glyph : glyphList);
            GUI.color = old;
        }

        /// <summary>The picture with its grade on it: a frame in the grade's colour and the grade's letter in the corner
        /// (초 · 중 · 상).</summary>
        void DrawSkillIcon(Rect r, SkillEntry entry, float alpha = 1f)
        {
            DrawIcon(r, entry, alpha);
            int g = PawnRushSkillIds.GradeOf(entry.id);
            if (g == 0) return;
            var c = GradeTint[g];
            Frame(r, new Color(c.r, c.g, c.b, 0.95f * alpha), 2f);
            if (r.height < 30f) return;
            var corner = new Rect(r.x, r.yMax - 17f, 19f, 17f);
            Fill(corner, new Color(c.r * 0.35f, c.g * 0.35f, c.b * 0.35f, 0.95f * alpha));
            var old = tiny.normal.textColor;
            tiny.normal.textColor = c;
            GUI.Label(corner, PawnRushPrayer.IsGift(entry.id) ? g.ToString() : GradeName(g).Substring(0, 1), tiny);
            tiny.normal.textColor = old;
        }

        static string TagNames(SkillTag tags)
        {
            string names = "";
            foreach (var tag in PawnRushSkillBook.Tags)
                if ((tags & tag) != 0) names += (names.Length > 0 ? " · " : "") + PawnRushSkillBook.TagName(tag);
            return names;
        }

        // ---------------------------------------------------------------- grades, cooldowns, hindrances

        static string GradeName(int g) => g == 1 ? "초급" : g == 2 ? "중급" : g == 3 ? "상급" : "";

        /// <summary>The grade's cooldown as the numbers have it now, under the cooldown option (0 for a skill of no grade).</summary>
        float Cooldown(int id) => CooldownOf(id, Skills);

        /// <summary>The grade's tag and the cooldown after it ("중급" "쿨 12초") at (x, y); returns where they end (x for a
        /// skill of no grade).</summary>
        float GradeTags(float x, float y, int id, float h = 18f)
        {
            int g = PawnRushSkillIds.GradeOf(id);
            if (g == 0) return x;
            if (PawnRushPrayer.IsGift(id))
            {
                // (R1251: a result of the prayer: its step and whose list; the cooldown is the prayer's.)
                x += Tag(x, y, $"{g}단계", GradeTint[g], h, 0.24f) + 4f;
                return x + Tag(x, y, PawnRushPrayer.IsRelic(id) ? "성유물" : PawnRushPrayer.ForAhead(id) ? "앞설 때" : "뒤처질 때", PawnRushPrayer.IsRelic(id) ? GiftTint : Ink, h, 0.1f) + 4f;
            }
            x += Tag(x, y, id == PawnRushSkillIds.Prayer ? WayName(OwnLo) : GradeName(g), GradeTint[g], h, 0.24f) + 4f;
            float cd = Cooldown(id);
            x += Tag(x, y, cd > 0f ? $"쿨 {cd:0.#}초" : "쿨 없음", Ink, h, 0.08f) + 4f;
            return x;
        }

        /// <summary>The hindrances <paramref name="id"/> gives as tags in their colours, as many as fit before
        /// <paramref name="maxX"/> (then "+n"); "CC 없음" for none. Returns where they end.</summary>
        float CcTags(float x, float y, float maxX, int id, float h = 18f)
        {
            var facts = PawnRushSkillFacts.Cc(id, Skills);
            if (facts.Length == 0) return x + Tag(x, y, "CC 없음", Faint, h, 0.07f) + 4f;
            for (int i = 0; i < facts.Length; i++)
            {
                string text = PawnRushSkillFacts.CcText(facts[i]);
                float w = TextW(text, smallOne) + 12f;
                if (x + w > maxX && i > 0)
                {
                    Tag(x, y, $"+{facts.Length - i}", Faint, h, 0.07f);
                    return maxX;
                }
                x += Tag(x, y, text, PawnRushSkillFacts.CcColor(facts[i]), h, 0.2f) + 4f;
            }
            return x;
        }

        /// <summary>A piece's grades ("초 · 상"), coloured; null when it holds no graded skill.</summary>
        static string GradeMix(PawnRushLoadout lo, int row)
        {
            string mix = null;
            for (int k = 0; k < PawnRushLoadout.Slots; k++)
            {
                int g = PawnRushSkillIds.GradeOf(lo.Raw(row, k));
                if (g == 0 || !lo.Plays(PawnRushLoadout.RowPieces[row], k)) continue;
                string c = ColorUtility.ToHtmlStringRGB(GradeTint[g]);
                string one = $"<color=#{c}>{GradeName(g)}</color>";
                mix = mix == null ? one : mix + " · " + one;
            }
            return mix;
        }

        // ---------------------------------------------------------------- the loadout's rules

        /// <summary>Where each skill sits, worked out again only when the loadout changed.</summary>
        void Refresh(PawnRushLoadout lo)
        {
            int hash = (lo.system * 7 + lo.NormalSlots) * 5 + lo.unlockTiming;
            for (int row = 0; row < PawnRushLoadout.Rows; row++)
                for (int k = 0; k < PawnRushLoadout.Slots; k++)
                    hash = unchecked(hash * 31 + lo.Raw(row, k));
            if (hash == activeHash) return;
            activeHash = hash;
            placedAt.Clear();
            placedRows.Clear();
            for (int row = 0; row < PawnRushLoadout.Rows; row++)
                for (int k = 0; k < PawnRushLoadout.Slots; k++)
                {
                    int id = lo.Raw(row, k);
                    if (id == 0) continue;
                    placedRows[id] = (placedRows.TryGetValue(id, out int mask) ? mask : 0) | (1 << row);
                    string here = $"{ChessPieces.Name(PawnRushLoadout.RowPieces[row])} {KeyShort(k)}" + (ShowsSlot(lo, row, k) ? "" : " 꺼짐");
                    placedAt[id] = placedAt.TryGetValue(id, out string before) ? (before.EndsWith("…") ? before : before + " …") : here;
                }
        }

        /// <summary>A slot of a piece's row plays under the loadout's rules (the growing system's second: what the first grows
        /// into; R965: the pawn's R under "폰 3칸").</summary>
        static bool ShowsSlot(PawnRushLoadout lo, int row, int k) =>
            lo.Plays(PawnRushLoadout.RowPieces[row], k) || (lo.system == PawnRushLoadout.Grow && k == 1);

        /// <summary>A slot under the picked piece: the ones that play (as many of F, E and R as the count), one that does
        /// not but holds a skill (dimmed: it plays again with more slots), and Q only while it holds a skill (no ultimates in
        /// the final candidates) or under "폐기 스킬".</summary>
        bool SlotShown(PawnRushLoadout lo, int row, int k) =>
            k == PawnRushLoadout.UltSlot ? lo.Raw(row, k) != 0 || tab == TabOld : ShowsSlot(lo, row, k) || lo.Raw(row, k) != 0;

        /// <summary>The five pieces always; the king only while he holds a skill (no king in Pawn Rush).</summary>
        static bool ShowsRow(PawnRushLoadout lo, int row)
        {
            if (PawnRushLoadout.RowPieces[row] != PieceKind.King) return true;
            for (int k = 0; k < PawnRushLoadout.Slots; k++)
                if (lo.Raw(row, k) != 0) return true;
            return false;
        }

        /// <summary>Boxes side by side as one switch, the lit one in gold; returns the one clicked (-1: none).</summary>
        int Segments(float x, float y, float h, string[] texts, int lit, float w)
        {
            int clicked = -1;
            var e = Event.current;
            var litRect = new Rect();
            for (int i = 0; i < texts.Length; i++)
            {
                var r = new Rect(x, y, w, h);
                bool on = i == lit, mouse = r.Contains(e.mousePosition);
                Fill(r, on ? new Color(1f, 0.85f, 0.3f, 0.2f) : mouse ? new Color(1f, 1f, 1f, 0.11f) : new Color(1f, 1f, 1f, 0.05f));
                Frame(r, Edge);
                if (on) litRect = r;
                var old = label.normal.textColor;
                var oldAlign = label.alignment;
                label.normal.textColor = on ? Lit : Ink;
                label.alignment = TextAnchor.MiddleCenter;
                GUI.Label(r, texts[i], label);
                label.alignment = oldAlign;
                label.normal.textColor = old;
                if (e.type == EventType.MouseDown && e.button == 0 && mouse)
                {
                    e.Use();
                    clicked = i;
                }
                x += w - 1f;   // (the edges shared)
            }
            if (lit >= 0 && lit < texts.Length) Frame(litRect, Lit, 2f);
            return clicked;
        }

        /// <summary>How many of F, E and R every piece plays (several a piece; one a piece is the count 1).</summary>
        void PickCount(PawnRushLoadout lo, int n)
        {
            bool same = lo.system == PawnRushLoadout.Many ? lo.slotCount == n : lo.system == PawnRushLoadout.One && n == 1;
            if (same || !Change(PawnRushLoadout.OpSlots, n)) return;
            Say($"기물마다 스킬 칸 {n}개 ({KeysUpTo(n)})", false);
        }

        void PickSupport(PawnRushLoadout lo, bool on)
        {
            if (lo.supportOn == on || !Change(PawnRushLoadout.OpSupport, on ? 1 : 0)) return;
            Say(on ? "지원 스킬을 켰어요: 팀 선두가 G로 꼴찌를 데려와요" : "지원 스킬을 껐어요: G가 아무것도 하지 않아요", false);
        }

        void EmptyAll(PawnRushLoadout lo)
        {
            if (Own == null)
            {
                if (!Change(PawnRushLoadout.OpPreset, EmptyPreset)) return;
            }
            else
                for (int row = 0; row < PawnRushLoadout.Rows; row++)
                    for (int k = 0; k < PawnRushLoadout.Slots; k++)
                        if (lo.Raw(row, k) != 0 && !Change(row * PawnRushLoadout.Slots + k, 0)) return;
            selSlot = -1;
            pickId = 0;
            Say("모든 기물의 칸을 비웠어요", false);
        }

        void EmptyPiece(PawnRushLoadout lo, int row)
        {
            bool any = false;
            for (int k = 0; k < PawnRushLoadout.Slots; k++)
                if (lo.Raw(row, k) != 0)
                {
                    if (!Change(row * PawnRushLoadout.Slots + k, 0)) return;
                    any = true;
                }
            selSlot = -1;
            Say(any ? $"{ChessPieces.Name(PawnRushLoadout.RowPieces[row])}의 칸을 비웠어요" : "이미 비어 있어요", false);
        }

        // ---------------------------------------------------------------- the strip of pieces (left)

        void DrawStrip(PawnRushLoadout lo, Rect r, Event e)
        {
            int n = 0;
            for (int row = 0; row < PawnRushLoadout.Rows; row++) if (ShowsRow(lo, row)) rowIndex[n++] = row;
            float tabH = Mathf.Min(122f, r.height / Mathf.Max(1, n));
            for (int i = 0; i < n; i++)
            {
                int row = rowIndex[i];
                var kind = PawnRushLoadout.RowPieces[row];
                bool on = row == pieceRow;
                // The picked one runs into the panel beside it (over its edge).
                var t = new Rect(r.x, r.y + i * tabH, r.width + (on ? 1f : 0f), tabH - 5f);
                bool mouse = t.Contains(e.mousePosition);
                Fill(t, on ? Panel : mouse ? StripHover : StripFill);
                if (on)
                {
                    Fill(new Rect(t.x, t.y, t.width, 1f), Edge);
                    Fill(new Rect(t.x, t.yMax - 1f, t.width, 1f), Edge);
                    Fill(new Rect(t.x, t.y, 4f, t.height), Lit);
                }
                else Frame(t, Edge);
                float s = Mathf.Min(46f, tabH * 0.4f);
                var ir = new Rect(r.x + (r.width - s) * 0.5f, t.y + 8f, s, s);
                var icon = ChessIcon(kind);
                var old = GUI.color;
                if (!on) GUI.color = new Color(old.r, old.g, old.b, old.a * 0.75f);
                if (icon != null) GUI.DrawTexture(ir, icon, ScaleMode.ScaleToFit, true);
                else GUI.Label(ir, Glyph(kind), glyph);
                GUI.color = old;
                var oldName = tabName.normal.textColor;
                tabName.normal.textColor = on ? Lit : Ink;
                GUI.Label(new Rect(r.x, ir.yMax + 1f, r.width, 18f), ChessPieces.Name(kind), tabName);
                tabName.normal.textColor = oldName;
                // What it holds: the little pictures of the slots that play.
                int held = 0;
                for (int k = 0; k < PawnRushLoadout.Slots; k++)
                    if (lo.Raw(row, k) != 0 && ShowsSlot(lo, row, k)) slotIndex[held++] = k;
                float ss = Mathf.Min(20f, (r.width - 10f) / 3f - 3f), sy = ir.yMax + 21f;
                if (sy + ss <= t.yMax - 2f)
                {
                    if (held == 0) GUI.Label(new Rect(r.x, sy, r.width, ss), "비어 있음", emptyText);
                    float sx = r.x + (r.width - (held * ss + (held - 1) * 3f)) * 0.5f;
                    for (int h = 0; h < held; h++)
                    {
                        var entry = PawnRushSkillBook.Find(lo.Raw(row, slotIndex[h]));
                        if (entry != null) DrawIcon(new Rect(sx, sy, ss, ss), entry);
                        sx += ss + 3f;
                    }
                }
                if (e.type == EventType.MouseDown && e.button == 0 && mouse)
                {
                    if (pieceRow != row)
                    {
                        pieceRow = row;
                        selSlot = -1;
                        scroll = 0f;
                    }
                    e.Use();
                }
            }
        }

        // ---------------------------------------------------------------- the piece picked: its picture, its slots

        void DrawPiece(PawnRushLoadout lo, Rect r, Event e)
        {
            var kind = PawnRushLoadout.RowPieces[pieceRow];
            float picH = Mathf.Clamp(r.height * 0.4f, 170f, 340f);
            var pr = new Rect(r.x + 1f, r.y + 1f, r.width - 2f, picH);
            Fill(pr, PortraitFill);
            Fill(new Rect(pr.x, pr.yMax - pr.height * 0.22f, pr.width, pr.height * 0.22f), new Color(1f, 1f, 1f, 0.025f));
            var pic = Portrait(kind);
            if (pic != null)
            {
                float ph = pr.height - 14f, pw = ph * pic.width / Mathf.Max(1f, pic.height);
                GUI.DrawTexture(new Rect(pr.xMax - pw - Mathf.Max(8f, (pr.width - pw) * 0.12f), pr.y + 8f, pw, ph), pic, ScaleMode.ScaleToFit, true);
            }
            else
            {
                var icon = ChessIcon(kind);
                if (icon != null) GUI.DrawTexture(new Rect(pr.center.x - 60f, pr.center.y - 60f, 120f, 120f), icon, ScaleMode.ScaleToFit, true);
            }
            GUI.Label(new Rect(pr.x + 16f, pr.y + 12f, 200f, 34f), ChessPieces.Name(kind), nameBig);
            int slotsHere = lo.NormalSlotsOf(kind);
            GUI.Label(new Rect(pr.x + 17f, pr.y + 48f, 220f, 18f), $"스킬 칸 {slotsHere}개 · {KeysUpTo(slotsHere)}", smallOne);
            string mix = GradeMix(lo, pieceRow);
            if (mix != null) GUI.Label(new Rect(pr.x + 17f, pr.y + 66f, 220f, 18f), mix, smallOne);
            // The piece cheat ("기물 변경"): this player's piece becomes the one shown, at once.
            if (MyPiece != null && kind != PieceKind.King)
            {
                bool mine = MyPiece() == kind;
                var br = new Rect(pr.x + 16f, pr.yMax - 40f, 150f, 28f);
                if (mine)
                {
                    var oldNote = smallOne.normal.textColor;
                    smallOne.normal.textColor = Lit;
                    GUI.Label(br, "지금 내 기물이에요", smallOne);
                    smallOne.normal.textColor = oldNote;
                }
                else if (Chip(br, "이 기물로 바꾸기", false) && Change(PawnRushLoadout.OpPiece, (int)kind))
                    Say($"{ChessPieces.Name(kind)}(으)로 바꿨어요", false);
            }
            Fill(new Rect(r.x, pr.yMax, r.width, 1f), Edge);

            float y = pr.yMax + 10f;
            GUI.Label(new Rect(r.x + 14f, y, r.width - 28f, 20f), "<b>스킬 칸</b>  <size=11><color=#9EA9BD>가운데 스킬을 여기로 끌어다 놓아요</color></size>", label);
            y += 26f;
            int count = 0;
            for (int k = 0; k < PawnRushLoadout.Slots; k++) if (SlotShown(lo, pieceRow, k)) slotIndex[count++] = k;
            const float supH = 44f;
            float rowH = Mathf.Clamp((r.yMax - 12f - supH - 8f - y) / Mathf.Max(1, count), 62f, 102f);
            for (int i = 0; i < count; i++)
            {
                int k = slotIndex[i];
                DrawSlot(lo, pieceRow, k, new Rect(r.x + 10f, y + i * rowH, r.width - 20f, rowH - 8f), e, !ShowsSlot(lo, pieceRow, k));
            }
            float sy = Mathf.Min(y + count * rowH, r.yMax - supH - 10f);
            DrawSupport(lo, pieceRow, new Rect(r.x + 10f, sy, r.width - 20f, supH), e);
        }

        void DrawSlot(PawnRushLoadout lo, int row, int k, Rect box, Event e, bool off)
        {
            int id = lo.Raw(row, k);
            var entry = PawnRushSkillBook.Find(id);
            bool mouse = box.Contains(e.mousePosition);
            bool selected = selSlot == k;
            bool target = mouse && (dragId != 0 || pickId != 0);   // a skill dropped or clicked here goes in
            var tint = GUI.color;
            if (off) GUI.color = new Color(tint.r, tint.g, tint.b, tint.a * 0.45f);
            Fill(box, selected ? PickFill : entry != null ? (mouse ? CardHover : Card) : (mouse ? new Color(1f, 1f, 1f, 0.08f) : SlotEmpty));
            Frame(box, selected || target ? Lit : entry != null ? CardEdge : Edge, selected || target ? 2f : 1f);
            GUI.Label(new Rect(box.x + 2f, box.y, 28f, box.height), KeyShort(k), keyHead);
            float s = Mathf.Min(box.height - 12f, 72f);
            var ir = new Rect(box.x + 32f, box.y + (box.height - s) * 0.5f, s, s);
            float tx = ir.xMax + 10f;
            if (entry != null)
            {
                bool cross = mouse && dragId == 0 && pickId == 0;
                DrawSkillIcon(ir, entry);
                float tw = box.xMax - tx - 8f - (cross ? 20f : 0f), lineW = box.xMax - tx - 8f;
                float top = box.y + Mathf.Max(4f, (box.height - 80f) * 0.5f);
                GUI.Label(new Rect(tx, top, tw, 20f), Fit(entry.name, cardName, tw), cardName);
                if (PawnRushSkillIds.GradeOf(id) > 0)
                {
                    GradeTags(tx, top + 22f, id);
                    CcTags(tx, top + 42f, box.xMax - 8f, id);
                    // (A slot that is off has its note there instead: R965, the pawn's R off by default.)
                    if (box.height >= 84f && !off) GUI.Label(new Rect(tx, top + 62f, lineW, 16f), Fit(PawnRushSkillBook.Card(id), smallOne, lineW), smallOne);
                }
                else
                {
                    string from = entry.home != PawnRushLoadout.RowPieces[row] ? $"{ChessPieces.Name(entry.home)}용 · " : "";
                    GUI.Label(new Rect(tx, top + 22f, lineW, 16f), Fit(from + PawnRushSkillBook.OriginName(entry.origin), smallOne, lineW), smallOne);
                    GUI.Label(new Rect(tx, top + 40f, lineW, 16f), Fit(PawnRushSkillBook.Card(id), smallOne, lineW), smallOne);
                }
                if (mouse && dragId == 0)
                {
                    hoverNow = id;
                    hoverRectNow = box;
                }
                if (cross)
                {
                    var x = new Rect(box.xMax - 21f, box.y + 4f, 17f, 17f);
                    Fill(x, new Color(0f, 0f, 0f, 0.55f));
                    GUI.Label(x, "×", center);
                    if (e.type == EventType.MouseDown && e.button == 0 && x.Contains(e.mousePosition))
                    {
                        GUI.color = tint;
                        Put(row, k, 0);
                        e.Use();
                        return;
                    }
                }
            }
            else
            {
                Frame(ir, Edge);
                GUI.Label(ir, "+", keyHead);
                GUI.Label(new Rect(tx, box.y, box.xMax - tx - 8f, box.height), selected ? "가운데에서 넣을 스킬을 누르세요" : "비어 있음 · 스킬을 끌어다 놓아요", smallOne);
            }
            if (off)
            {
                string why = PawnRushLoadout.RowPieces[row] == PieceKind.Pawn && k == 2 ? "꺼짐 · 칸 3개나 해금 '폰 3칸'이면 돌아요" : "꺼짐 · 칸 수를 늘리면 돌아요";
                GUI.Label(new Rect(box.xMax - 300f, box.yMax - 18f, 294f, 16f), why, smallRight);
            }
            GUI.color = tint;

            if (e.type == EventType.MouseUp && e.button == 0 && dragId != 0 && mouse)
            {
                Put(row, k, dragId);
                dragId = 0;
                e.Use();
            }
            else if (e.type == EventType.MouseDown && e.button == 0 && mouse)
            {
                if (pickId != 0) Put(row, k, pickId);
                else selSlot = selected ? -1 : k;
                e.Use();
            }
        }

        /// <summary>The piece's support (G): its name, lit while the support is on (it is switched for every piece at once,
        /// in the options); a piece without one says so.</summary>
        void DrawSupport(PawnRushLoadout lo, int row, Rect box, Event e)
        {
            var kind = PawnRushLoadout.RowPieces[row];
            bool has = RagdollPawn.HasSupport(kind), on = has && lo.supportOn;
            bool mouse = box.Contains(e.mousePosition);
            Fill(box, on ? (mouse ? SupportHover : SupportFill) : mouse && has ? new Color(1f, 1f, 1f, 0.08f) : SlotEmpty);
            Frame(box, on ? SupportEdge : Edge);
            var oldKey = keyHead.normal.textColor;
            keyHead.normal.textColor = on ? SupportTint : Faint;
            GUI.Label(new Rect(box.x + 2f, box.y, 28f, box.height), "G", keyHead);
            keyHead.normal.textColor = oldKey;
            float tx = box.x + 36f, tw = box.xMax - tx - 8f;
            if (!has)
            {
                GUI.Label(new Rect(tx, box.y, tw, box.height), "지원 스킬 없음", smallOne);
                return;
            }
            if (mouse && dragId == 0)
            {
                hoverSupportNow = true;
                hoverRectNow = box;
            }
            var oldName = cardName.normal.textColor;
            cardName.normal.textColor = on ? Ink : Faint;
            GUI.Label(new Rect(tx, box.y + 4f, tw, 20f), Fit("지원 · " + RagdollPawn.SupportName(kind), cardName, tw), cardName);
            cardName.normal.textColor = oldName;
            var oldSub = smallOne.normal.textColor;
            smallOne.normal.textColor = on ? SupportTint : Faint;
            GUI.Label(new Rect(tx, box.y + 23f, tw, 16f), on ? "켬 · 팀 선두가 꼴찌를 데려와요" : "꺼짐 (옵션에서 켜요)", smallOne);
            smallOne.normal.textColor = oldSub;
            if (e.type == EventType.MouseDown && e.button == 0 && mouse)
            {
                Say("지원 스킬은 오른쪽 옵션의 '지원 스킬' 켬 · 끔으로 모든 기물이 함께 바뀌어요", false);
                e.Use();
            }
        }

        // ---------------------------------------------------------------- the skills (middle)

        /// <summary>The tab a skill is listed under (R965): the 1st confirmed ones under "1차 확정"; the set 4판's and the 3판
        /// ones brought back under "최종 후보" (2026-11-27); every other under "폐기 스킬".</summary>
        static int TabOf(int id) => PawnRushSkillIds.OfPrayer(id) ? TabPrayer : PawnRushSkillIds.FirstConfirmed(id) ? TabConfirmed : PawnRushSkillIds.FinalCandidate(id) ? TabFinal : TabOld;

        void BuildLines()
        {
            lines.Clear();
            listed.Clear();
            ideasHidden = 0;
            var picked = PawnRushLoadout.RowPieces[pieceRow];
            if (tab == TabPrayer)
            {
                BuildPrayerLines();
                return;
            }
            if (tab == TabConfirmed)
            {
                // By piece, in the meeting's order (PawnRushSkillIds.Confirmed).
                for (int row = 0; row < PawnRushLoadout.Rows && row < PawnRushSkillIds.Confirmed.Length; row++)
                {
                    var kind = PawnRushLoadout.RowPieces[row];
                    if (kind == PieceKind.King || (!allPieces && kind != picked)) continue;
                    int start = lines.Count;
                    if (allPieces) lines.Add(new Line { head = ChessPieces.Name(kind) });
                    foreach (int id in PawnRushSkillIds.Confirmed[row])
                    {
                        var entry = PawnRushSkillBook.Find(id);
                        if (entry != null && listed.Add(id)) lines.Add(new Line { entry = entry });
                    }
                    if (allPieces && lines.Count == start + 1) lines.RemoveAt(start);
                }
                return;
            }
            if (tab == TabFinal)
            {
                // By piece; in each the user's own first ("JY", USER_SKILLS 1장), then the others.
                for (int row = 0; row < PawnRushLoadout.Rows; row++)
                {
                    var kind = PawnRushLoadout.RowPieces[row];
                    if (kind == PieceKind.King || (!allPieces && kind != picked)) continue;
                    int start = lines.Count;
                    if (allPieces) lines.Add(new Line { head = ChessPieces.Name(kind) });
                    // (The user's own first, then the 4판's others, then the 3판 ones brought back.)
                    for (int pass = 0; pass < 3; pass++)
                        foreach (var entry in PawnRushSkillBook.All)
                        {
                            if (TabOf(entry.id) != TabFinal || entry.home != kind) continue;
                            int group = PawnRushSkillIds.SetFourJY(entry.id) ? 0 : PawnRushSkillIds.SetFour(entry.id) ? 1 : 2;
                            if (group != pass) continue;
                            if (listed.Add(entry.id)) lines.Add(new Line { entry = entry });
                        }
                    if (allPieces && lines.Count == start + 1) lines.RemoveAt(start);
                }
                return;
            }
            foreach (var origin in GroupOrder)
            {
                int start = lines.Count;
                lines.Add(new Line { head = PawnRushSkillBook.OriginName(origin) });
                foreach (var entry in PawnRushSkillBook.All)
                {
                    if (entry.origin != origin || (!allPieces && entry.home != picked) || TabOf(entry.id) != TabOld) continue;
                    if (!entry.built && !showIdeas)
                    {
                        ideasHidden++;
                        continue;
                    }
                    if (listed.Add(entry.id)) lines.Add(new Line { entry = entry });
                }
                if (lines.Count == start + 1) lines.RemoveAt(start);
            }
        }

        void DrawSkills(PawnRushLoadout lo, Rect r, Event e)
        {
            var kind = PawnRushLoadout.RowPieces[pieceRow];
            // The heading says where a skill clicked goes.
            string head = selSlot >= 0
                ? $"<color=#FFD94D><b>{ChessPieces.Name(kind)} · {KeyShort(selSlot)} 칸</b></color>에 넣을 스킬을 누르세요"
                : pickId != 0 ? $"<color=#FFD94D><b>{PawnRushSkillBook.Name(pickId)}</b></color>: 넣을 칸을 누르세요"
                : tab == TabOld ? $"<b>폐기 스킬</b>  <size=11><color=#9EA9BD>예전에 만든 스킬 (아직 넣을 수 있어요)</color></size>"
                : tab == TabPrayer ? $"<b>기도</b>  <size=11><color=#9EA9BD>카드를 클릭하면 {ChessPieces.Name(kind)} {KeyShort(PraySlot(lo))}에 바로 들어가요</color></size>"
                : tab == TabConfirmed ? $"<b>1차 확정</b>  <size=11><color=#9EA9BD>{(allPieces ? "모든 기물" : ChessPieces.Name(kind))} · 팀 회의에서 정한 스킬 · 끌어다 왼쪽 칸에 놓아요</color></size>"
                : $"<b>최종 후보</b>  <size=11><color=#9EA9BD>{(allPieces ? "모든 기물" : ChessPieces.Name(kind))} · 끌어다 왼쪽 칸에 놓아요</color></size>";
            bool pray = tab == TabPrayer;   // (the prayer's list is the bishop's alone: no "this piece / all")
            float chipsW = pray ? 0f : TextW("이 기물", label) + TextW("전체", label) + 56f;
            GUI.Label(new Rect(r.x, r.y, r.width - chipsW - 10f, 28f), head, label);
            float cx = r.xMax - chipsW + 6f;
            float w1 = TextW("이 기물", label) + 24f;
            if (!pray && Chip(new Rect(cx, r.y, w1, 26f), "이 기물", !allPieces) && allPieces)
            {
                allPieces = false;
                scroll = 0f;
            }
            if (!pray && Chip(new Rect(cx + w1 + 4f, r.y, TextW("전체", label) + 24f, 26f), "전체", allPieces) && !allPieces)
            {
                allPieces = true;
                scroll = 0f;
            }
            float y = r.y + 36f;
            if (pray) y += DrawPrayerSwitches(lo, new Rect(r.x, y, r.width, 26f));
            BuildLines();
            float bottom = r.yMax;
            if (tab == TabOld && (showIdeas || ideasHidden > 0))
            {
                string ideas = showIdeas ? "계획만 있는 스킬 숨기기" : $"계획만 있는 스킬도 보기 ({ideasHidden})";
                bottom -= 30f;
                if (Chip(new Rect(r.x, bottom + 4f, TextW(ideas, label) + 24f, 24f), ideas, showIdeas))
                {
                    showIdeas = !showIdeas;
                    scroll = 0f;
                }
            }
            DrawCards(lo, new Rect(r.x, y, r.width, bottom - y), e);
        }

        void DrawCards(PawnRushLoadout lo, Rect view, Event e)
        {
            const float barW = 8f;
            int cols = Mathf.Max(1, Mathf.FloorToInt((view.width - barW + CardGap) / (CardMinW + CardGap)));
            float cw = (view.width - barW - (cols - 1) * CardGap) / cols;
            // The content's height: a heading takes a line of its own, the cards fill rows of cols.
            float content = 0f;
            int col = 0;
            foreach (var line in lines)
            {
                if (line.entry == null)
                {
                    if (col > 0) content += CardH + CardGap;
                    col = 0;
                    content += GroupH;
                    continue;
                }
                if (++col < cols) continue;
                content += CardH + CardGap;
                col = 0;
            }
            if (col > 0) content += CardH + CardGap;
            float maxScroll = Mathf.Max(0f, content - view.height);
            if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition))
            {
                scroll += e.delta.y * 30f;
                e.Use();
            }
            scroll = Mathf.Clamp(scroll, 0f, maxScroll);
            bool mouseInView = view.Contains(e.mousePosition);
            if (lines.Count == 0) GUI.Label(new Rect(view.x, view.y + 20f, view.width, 24f), "이 기물의 스킬이 없어요 ('전체'를 눌러 보세요)", emptyText);

            GUI.BeginGroup(view);
            float gy = -scroll;
            col = 0;
            foreach (var line in lines)
            {
                if (line.entry == null)
                {
                    if (col > 0) gy += CardH + CardGap;
                    col = 0;
                    if (gy + GroupH >= 0f && gy <= view.height)
                    {
                        GUI.Label(new Rect(2f, gy + 2f, view.width, 22f), $"<b>{line.head}</b>", smallOne);
                        Fill(new Rect(0f, gy + GroupH - 4f, view.width - barW, 1f), Edge);
                    }
                    gy += GroupH;
                    continue;
                }
                var r = new Rect(col * (cw + CardGap), gy, cw, CardH);
                col++;
                if (col == cols)
                {
                    gy += CardH + CardGap;
                    col = 0;
                }
                if (r.yMax < 0f || r.y > view.height) continue;
                bool mouse = mouseInView && r.Contains(e.mousePosition);
                DrawCard(line.entry, r, mouse);
                if (!mouse && ShotHover == line.entry.id && hoverNow == 0)
                {
                    hoverNow = ShotHover;
                    hoverRectNow = new Rect(view.x + r.x, view.y + r.y, r.width, r.height);
                }
                if (!mouse) continue;
                if (dragId == 0)
                {
                    hoverNow = line.entry.id;
                    hoverRectNow = new Rect(view.x + r.x, view.y + r.y, r.width, r.height);
                }
                if (e.type == EventType.MouseUp && e.button == 0 && prayClick == line.entry.id && dragId == prayClick) PutPrayer(lo, prayClick);
                if (e.type == EventType.MouseDown && e.button == 0)
                {
                    var entry = line.entry;
                    if (!entry.built) Say("아직 칸에 넣을 수 없는 스킬이에요 (계획만 있어요)");
                    else if (selSlot >= 0) Put(pieceRow, selSlot, entry.id);   // the slot picked takes it (and stays picked)
                    else if (tab == TabPrayer) dragId = prayClick = entry.id;   // (R1251: let go on the card itself, it goes in at once)
                    else
                    {
                        dragId = entry.id;
                        pickId = pickId == entry.id ? 0 : entry.id;
                    }
                    e.Use();
                }
            }
            GUI.EndGroup();
            if (maxScroll > 0f)
            {
                float barH = Mathf.Max(28f, view.height * view.height / content);
                Fill(new Rect(view.xMax - 5f, view.y, 4f, view.height), new Color(1f, 1f, 1f, 0.04f));
                Fill(new Rect(view.xMax - 5f, view.y + (view.height - barH) * (scroll / maxScroll), 4f, barH), CardEdge);
            }
        }

        /// <summary>A skill's card: its picture, its name, its grade and cooldown, its hindrances, and where it sits now (or
        /// one line of what it does).</summary>
        void DrawCard(SkillEntry entry, Rect r, bool mouse)
        {
            int id = entry.id;
            bool picked = pickId == id;
            int here = KeyHere(id);
            Fill(r, picked ? PickFill : mouse ? CardHover : Card);
            Frame(r, picked ? Lit : here >= 0 ? new Color(1f, 0.85f, 0.3f, 0.55f) : mouse ? CardEdge : Edge, picked ? 2f : 1f);
            float a = entry.built ? 1f : 0.55f;
            const float s = 62f;
            DrawSkillIcon(new Rect(r.x + 8f, r.y + 8f, s, s), entry, a);
            float tx = r.x + s + 18f, tw = r.xMax - tx - 8f;
            // A tag at the top right: the user's own (JY), or a 3판 one brought back (its day, 11-23).
            float tagW = 0f;
            string tagText = PawnRushSkillIds.SetFourJY(id) ? "JY" : PawnRushSkillIds.SetThreeKept(id) ? "11-23" : null;
            if (tagText != null)
            {
                tagW = TextW(tagText, smallOne) + 12f;
                Tag(r.xMax - tagW - 6f, r.y + 7f, tagText, tagText == "JY" ? JyTint : KeptTint, 16f, 0.22f);
                tagW += 6f;
            }
            var oldName = cardNameWrap.normal.textColor;
            cardNameWrap.normal.textColor = entry.built ? Ink : Faint;
            measure.text = entry.name;
            float nameW = tw - tagW;
            bool two = cardNameWrap.CalcHeight(measure, nameW) > 22f;
            if (two) GUI.Label(new Rect(tx, r.y + 6f, nameW, 38f), entry.name, cardNameWrap);
            else GUI.Label(new Rect(tx, r.y + 6f, nameW, 20f), Fit(entry.name, cardName, nameW), cardName);
            cardNameWrap.normal.textColor = oldName;
            float y = r.y + (two ? 44f : 30f);
            if (PawnRushSkillIds.GradeOf(id) > 0)
            {
                GradeTags(tx, y, id);
                if (PawnRushSkillIds.OfPrayer(id))
                    GUI.Label(new Rect(r.x + 8f, r.y + s + 11f, r.width - 16f, 16f), Fit(PawnRushSkillBook.Card(id), smallOne, r.width - 16f), smallOne);
                else CcTags(r.x + 8f, r.y + s + 16f, r.xMax - 8f, id);
                if (PawnRushPrayer.IsGift(id) && Skills != null && OwnLo.prayDraw) DrawPrayerCard(OwnLo, id, r);
            }
            else
            {
                string from = entry.built ? PawnRushSkillBook.OriginName(entry.origin) : "계획만 (아직 못 넣음)";
                GUI.Label(new Rect(tx, y, tw, 16f), Fit($"{ChessPieces.Name(entry.home)}용 · {from}", smallOne, tw), smallOne);
                GUI.Label(new Rect(r.x + 8f, r.y + s + 16f, r.width - 16f, 16f), Fit(PawnRushSkillBook.Card(id), smallOne, r.width - 16f), smallOne);
            }
            // Where it sits: in the picked piece's slot (gold), or on another piece.
            string at = here >= 0 ? $"{KeyShort(here)} 칸에 있음" : placedAt.TryGetValue(id, out string where) ? where : null;
            if (at != null)
            {
                var old = smallRight.normal.textColor;
                smallRight.normal.textColor = here >= 0 ? Lit : Faint;
                GUI.Label(new Rect(r.x + 8f, r.yMax - 20f, r.width - 16f, 16f), at, smallRight);
                smallRight.normal.textColor = old;
            }
        }

        /// <summary>The slot of the picked piece that holds <paramref name="id"/> (-1: none).</summary>
        int KeyHere(int id)
        {
            if (Skills == null || id == 0) return -1;
            var lo = OwnLo;
            for (int k = 0; k < PawnRushLoadout.Slots; k++)
                if (lo.Raw(pieceRow, k) == id) return k;
            return -1;
        }

        // ---------------------------------------------------------------- the options (right)

        static readonly string[] UltText = { "켬", "끔" }, CooldownText = { "기본", "50%", "25%", "없음" };
        // The piece cheat's row, in the user's order ("기물 변경 - 폰/비숍/나이트/룩/퀸").
        static readonly PieceKind[] CheatPieces = { PieceKind.Pawn, PieceKind.Bishop, PieceKind.Knight, PieceKind.Rook, PieceKind.Queen };
        static readonly string[] CheatPieceNames = { "폰", "비숍", "나이트", "룩", "퀸" }, CheatPieceTo = { "폰으로", "비숍으로", "나이트로", "룩으로", "퀸으로" };
        // The unlock timing's three (R965): the switch's words, what it says once picked, the line under it.
        static readonly string[] TimingText = { "처음부터", "미니게임", "폰 3칸" },
            TimingSaid = { "모든 칸이 처음부터 열려요", "F는 1코스, E는 2코스 미니게임을 끝내면 열려요", "폰은 3칸: F는 처음부터, E는 1코스, R은 2코스 미니게임 뒤에 열려요" },
            TimingLine = { "기본 · 모든 칸이 처음부터 열려 있어요", "F 1코스 · E 2코스 미니게임을 끝내면 열려요", "위와 같고 폰만 3칸 (F 처음부터 · E 1코스 · R 2코스)" };

        void DrawOptions(PawnRushLoadout lo, Rect r, Event e)
        {
            bool room = ShowLock != null && ShowLock();
            bool manager = IsManager;
            string help = "① 왼쪽에서 기물을 골라요\n② 가운데 스킬을 왼쪽 칸으로 끌어다 놓아요 (칸을 누른 뒤 스킬을 눌러도 돼요)\n③ 스킬에 마우스를 올리면 영상과 설명이 나와요\n칸에 마우스를 올리면 × 로 비워요. 방장이 바꾼 구성이 모두에게 똑같이 적용돼요";
            float inner = r.width - 28f;
            measure.text = help;
            float helpH = small.CalcHeight(measure, inner);
            float h = 12f + 30f + (MyPiece != null ? 22f + 38f : 0f) + (manager ? 0f : 20f) + 22f + 32f + 22f + 22f + 32f + 22f + 22f + 32f + 22f + 22f + 32f + 22f + 22f + 32f + 22f
                      + (room ? 22f + 32f + 22f : 0f) + 8f + 30f + 34f + 12f + helpH + 12f + 44f;
            r.height = Mathf.Min(r.height, h);
            Fill(r, Panel);
            Frame(r, Edge);
            float x = r.x + 14f, y = r.y + 12f;
            GUI.Label(new Rect(x, y, inner, 26f), "<b>스킬 옵션</b>", title);
            y += 30f;
            // The piece cheat (2026-11-27, the user: "기물 변경 치트는 왜 없냐?" - it was only under the piece's picture): this
            // player's own piece at once - the manager's alone since R965 ("오른쪽 패널에 치트들도 마찬가지").
            if (MyPiece != null)
            {
                GUI.Label(new Rect(x, y, inner, 20f), "<b>기물 변경</b>  <size=11><color=#9EA9BD>내 기물 · 방장만</color></size>", label);
                y += 22f;
                int litPiece = System.Array.IndexOf(CheatPieces, MyPiece());
                int pickPiece = Segments(x, y, 30f, CheatPieceNames, litPiece, (inner + 4f) / 5f);
                if (pickPiece >= 0 && pickPiece != litPiece && Change(PawnRushLoadout.OpPiece, (int)CheatPieces[pickPiece]))
                    Say($"{CheatPieceTo[pickPiece]} 바꿨어요", false);
                y += 38f;
            }
            if (!manager)
            {
                var oldWarn = smallOne.normal.textColor;
                smallOne.normal.textColor = Warn;
                GUI.Label(new Rect(x, y, inner, 18f), "옵션은 방장만 바꿀 수 있어요 (보기만)", smallOne);
                smallOne.normal.textColor = oldWarn;
                y += 20f;
            }
            var tintAll = GUI.color;
            if (!manager) GUI.color = new Color(tintAll.r, tintAll.g, tintAll.b, tintAll.a * 0.55f);

            GUI.Label(new Rect(x, y, inner, 20f), "<b>스킬 칸 수</b>", label);
            y += 22f;
            bool grow = lo.system == PawnRushLoadout.Grow;
            int pick = Segments(x, y, 30f, countText, grow ? -1 : lo.NormalSlots - 1, (inner + 2f) / 3f);
            if (pick >= 0) PickCount(lo, pick + 1);
            y += 32f;
            GUI.Label(new Rect(x, y, inner, 18f), Fit($"기물마다 {KeysUpTo(lo.NormalSlots)} · 기본은 2개", smallOne, inner), smallOne);
            y += 22f;

            GUI.Label(new Rect(x, y, inner, 20f), "<b>지원 스킬 (G)</b>", label);
            y += 22f;
            int sup = Segments(x, y, 30f, SupportText, lo.supportOn ? 0 : 1, (inner + 1f) / 2f);
            if (sup >= 0) PickSupport(lo, sup == 0);
            y += 32f;
            GUI.Label(new Rect(x, y, inner, 18f), Fit("팀 선두가 꼴찌를 데려오는 스킬", smallOne, inner), smallOne);
            y += 22f;

            // The ultimate's slot (Q), and beside it the gauge cheat (2026-11-27, the user: "궁극기 게이지 바로 채워주는 치트도
            // 있어야겠다"): the gauge full at once, and again as soon as an ultimate is over.
            float half = (inner - 10f) / 2f;
            GUI.Label(new Rect(x, y, half, 20f), "<b>궁극기 (Q)</b>", label);
            GUI.Label(new Rect(x + half + 10f, y, half, 20f), "<b>게이지 치트</b>", label);
            y += 22f;
            int ult = Segments(x, y, 30f, UltText, lo.ultOn ? 0 : 1, (half + 1f) / 2f);
            if (ult >= 0 && (ult == 0) != lo.ultOn && Change(PawnRushLoadout.OpUlt, ult == 0 ? 1 : 0))
                Say(ult == 0 ? "궁극기를 켰어요 (Q)" : "궁극기를 껐어요", false);
            int fill = Segments(x + half + 10f, y, 30f, UltText, lo.gaugeCheat ? 0 : 1, (half + 1f) / 2f);
            if (fill >= 0 && (fill == 0) != lo.gaugeCheat && Change(PawnRushLoadout.OpGauge, fill == 0 ? 1 : 0))
                Say(fill == 0 ? "궁극기 게이지를 바로 채워요" : "궁극기 게이지는 게임대로 차요", false);
            y += 32f;
            GUI.Label(new Rect(x, y, inner, 18f), Fit(lo.gaugeCheat ? "게이지가 늘 가득 · 쓰고 나면 바로 다시 차요" : "게이지는 게임대로 차요 (한 판에 한 번)", smallOne, inner), smallOne);
            y += 22f;

            // The cooldowns: as they are, half, a quarter, none.
            GUI.Label(new Rect(x, y, inner, 20f), "<b>스킬 쿨타임</b>", label);
            y += 22f;
            int cd = Segments(x, y, 30f, CooldownText, Mathf.Clamp(lo.cooldownStep, 0, 3), (inner + 3f) / 4f);
            if (cd >= 0 && cd != lo.cooldownStep && Change(PawnRushLoadout.OpCooldown, cd))
                Say(cd == 0 ? "쿨타임을 기본으로" : cd == 3 ? "쿨타임 없이" : $"쿨타임을 {CooldownText[cd]}로 줄였어요", false);
            y += 32f;
            GUI.Label(new Rect(x, y, inner, 18f), Fit(lo.cooldownStep == 0 ? "기본 (초급 6 · 중급 12 · 상급 30초쯤)" : lo.cooldownStep == 3 ? "쿨타임 없이 바로바로" : $"모든 쿨타임 × {PawnRushLoadout.CooldownFactors[lo.cooldownStep]:0.##}", smallOne, inner), smallOne);
            y += 22f;

            // The slots' unlock timing (R965): all at once (the game's), F after the opening mini-game and E (R) after the middle
            // one, or the same with the pawn's three, its F from the start.
            GUI.Label(new Rect(x, y, inner, 20f), "<b>스킬 해금 타이밍</b>", label);
            y += 22f;
            int timing = Mathf.Clamp(lo.unlockTiming, PawnRushLoadout.UnlockAtOnce, PawnRushLoadout.UnlockPawnThree);
            int pickTiming = Segments(x, y, 30f, TimingText, timing, (inner + 2f) / 3f);
            if (pickTiming >= 0 && pickTiming != timing && Change(PawnRushLoadout.OpUnlock, pickTiming))
                Say(TimingSaid[pickTiming], false);
            y += 32f;
            GUI.Label(new Rect(x, y, inner, 18f), Fit(TimingLine[timing], smallOne, inner), smallOne);
            y += 22f;
            GUI.color = tintAll;

            if (room)
            {
                GUI.Label(new Rect(x, y, inner, 20f), "<b>바꿀 수 있는 사람</b>", label);
                y += 22f;
                int who = Segments(x, y, 30f, LockText, lo.hostOnly ? 1 : 0, (inner + 1f) / 2f);
                if (who >= 0 && (who == 1) != lo.hostOnly) Change(PawnRushLoadout.OpHostOnly, who);
                y += 32f;
                GUI.Label(new Rect(x, y, inner, 18f), Fit(lo.hostOnly ? "방장만 바꿔요 (모두에게 똑같이)" : "누가 바꿔도 모두에게 똑같이 적용돼요", smallOne, inner), smallOne);
                y += 22f;
            }

            y += 8f;
            if (Chip(new Rect(x, y, inner, 26f), $"{ChessPieces.Name(PawnRushLoadout.RowPieces[pieceRow])} 칸 비우기", false)) EmptyPiece(OwnLo, pieceRow);
            y += 30f;
            if (Chip(new Rect(x, y, inner, 26f), Own != null ? "내 모든 기물 칸 비우기" : "모든 기물 칸 비우기", false)) EmptyAll(OwnLo);
            y += 34f;
            Fill(new Rect(x, y, inner, 1f), Edge);
            y += 12f;
            GUI.Label(new Rect(x, y, inner, helpH), help, small);
            y += helpH + 12f;
            if (Time.unscaledTime < messageUntil)
            {
                var old = small.normal.textColor;
                small.normal.textColor = messageWarn ? Warn : Good;
                GUI.Label(new Rect(x, y, inner, Mathf.Max(20f, r.yMax - y - 6f)), message, small);
                small.normal.textColor = old;
            }
        }

        // ---------------------------------------------------------------- the panel under the mouse

        /// <summary>Beside the skill under the mouse: its clip playing (a GIF-like sheet), its name, grade, cooldown,
        /// hindrances and all of what it does; beside the support, what it does.</summary>
        void DrawHoverPanel(PawnRushLoadout lo)
        {
            if (dragId != 0 || Time.unscaledTime - hoverSince < 0.12f) return;
            var entry = hoverId != 0 ? PawnRushSkillBook.Find(hoverId) : null;
            if (entry == null && !hoverSupport) return;
            float inner = PanelW - 24f;
            string how, name, meta;
            if (entry != null)
            {
                name = entry.name;
                string tags = TagNames(entry.tags);
                meta = $"{ChessPieces.Name(entry.home)} 스킬" + (tags.Length > 0 ? " · " + tags : "")
                       + (placedAt.TryGetValue(entry.id, out string at) ? " · 지금 " + at : "")
                       + (entry.built ? "" : " · 계획만 (아직 못 넣음)");
                how = PawnRushSkillBook.How(entry.id);   // (12-05 fun test review: the test's words for a skill it changed)
            }
            else
            {
                var kind = PawnRushLoadout.RowPieces[pieceRow];
                name = "지원 · " + RagdollPawn.SupportName(kind);
                meta = $"{ChessPieces.Name(kind)} 지원 스킬 · G · 팀 선두만 · " + (lo.supportOn ? "지금 켬" : "지금 꺼짐");
                how = RagdollPawn.SupportHow(kind) + "\n" + RagdollPawn.SupportRule;
            }
            bool graded = entry != null && PawnRushSkillIds.GradeOf(entry.id) > 0;
            bool clip = entry != null && HasClip(entry.id);
            float clipH = clip ? Mathf.Round(PanelW * cellH / (float)cellW) : 0f;
            measure.text = how;
            float howH = small.CalcHeight(measure, inner);
            float h = clipH + 10f + 22f + 18f + (graded ? 50f : 4f) + howH + 12f;
            float x = hoverRect.xMax + 10f;
            if (x + PanelW > Screen.width - 6f) x = hoverRect.x - PanelW - 10f;
            x = Mathf.Clamp(x, 6f, Mathf.Max(6f, Screen.width - PanelW - 6f));
            float y = Mathf.Clamp(hoverRect.y - 8f, 6f, Mathf.Max(6f, Screen.height - h - 6f));
            var p = new Rect(x, y, PanelW, h);
            Fill(p, HoverFill);
            Frame(p, new Color(1f, 0.85f, 0.3f, 0.6f));
            if (clip && !DrawClip(new Rect(p.x + 1f, p.y + 1f, PanelW - 2f, clipH - 1f), entry.id, Time.unscaledTime - hoverSince))
                GUI.Label(new Rect(p.x, p.y, PanelW, clipH), "영상을 불러오지 못했어요", emptyText);
            float ty = p.y + clipH + 10f, tx = p.x + 12f;
            GUI.Label(new Rect(tx, ty, inner, 22f), Fit(name, title, inner), title);
            ty += 22f;
            GUI.Label(new Rect(tx, ty, inner, 16f), Fit(meta, smallOne, inner), smallOne);
            ty += 18f;
            if (graded)
            {
                GradeTags(tx, ty + 4f, entry.id, 20f);
                CcTags(tx, ty + 28f, tx + inner, entry.id, 20f);
                ty += 50f;
            }
            else ty += 4f;
            var old = small.normal.textColor;
            small.normal.textColor = new Color(0.84f, 0.87f, 0.92f);
            GUI.Label(new Rect(tx, ty, inner, howH), how, small);
            small.normal.textColor = old;
        }

        // ---------------------------------------------------------------- the window

        void OnGUI()
        {
            if (Picking && !Open)
            {
                DrawPick();
                return;
            }
            if (!Open || Skills == null) return;
            if (Skills.loadout == null) Skills.loadout = PawnRushLoadout.Preset(0);
            EnsureStyles();
            GUI.depth = -20;
            var rules = Skills.loadout;
            var lo = OwnLo;
            var e = Event.current;
            Refresh(lo);
            hoverNow = 0;
            hoverSupportNow = false;
            if (pieceRow < 0 || pieceRow >= PawnRushLoadout.Rows || !ShowsRow(lo, pieceRow)) pieceRow = 0;
            if (selSlot >= 0 && !SlotShown(lo, pieceRow, selSlot)) selSlot = -1;

            float W = Mathf.Clamp(Screen.width - 40f, 980f, 1600f), H = Mathf.Clamp(Screen.height - 60f, 560f, 900f);
            float x0 = Mathf.Max(0f, (Screen.width - W) * 0.5f), y0 = Mathf.Max(0f, (Screen.height - H) * 0.5f);
            Area = new Rect(x0, y0, W, H);
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), Dim);
            var main = new Rect(x0 + StripW, y0 + HeadH, W - StripW - Gap - OptW, H - HeadH);
            var strip = new Rect(x0, main.y + 22f, StripW, main.height - 22f);
            var opt = new Rect(main.xMax + Gap, main.y, OptW, main.height);

            // The title line: the name, why nothing can be changed (if so); the tabs on the panel's top edge; the key.
            Fill(new Rect(main.x, y0 + 4f, TextW(Title, title) + 20f, 34f), Panel);
            GUI.Label(new Rect(main.x + 10f, y0 + 6f, 320f, 30f), Title, title);
            if (!Allowed(0))
            {
                string why = LockedNote != null ? LockedNote(0) : "";
                var oldWarn = smallOne.normal.textColor;
                smallOne.normal.textColor = Warn;
                GUI.Label(new Rect(main.x + TextW(Title, title) + 30f, y0 + 6f, 360f, 30f), string.IsNullOrEmpty(why) ? "지금은 바꿀 수 없어요 (보기만)" : why, smallOne);
                smallOne.normal.textColor = oldWarn;
            }
            DrawTabs(main, y0);
            string close = $"닫기 ({toggleKey} · Esc)";
            float closeW = TextW(close, label) + 26f;
            if (Chip(new Rect(opt.xMax - closeW, y0 + 6f, closeW, 28f), close, false))
            {
                Toggle();
                return;
            }

            Fill(main, Panel);
            Frame(main, Edge);
            float leftW = Mathf.Clamp(main.width * 0.37f, 330f, 470f);
            DrawPiece(lo, new Rect(main.x, main.y, leftW, main.height), e);
            Fill(new Rect(main.x + leftW, main.y, 1f, main.height), Edge);
            DrawSkills(lo, new Rect(main.x + leftW + 14f, main.y + 12f, main.width - leftW - 28f, main.height - 24f), e);
            DrawStrip(lo, strip, e);
            DrawOptions(rules, opt, e);
            DrawHoverPanel(lo);

            // The skill being dragged, under the mouse.
            if (dragId != 0)
            {
                var entry = PawnRushSkillBook.Find(dragId);
                if (entry != null && e.type == EventType.Repaint)
                {
                    float dw = TextW(entry.name, cardName) + 56f;
                    var d = new Rect(e.mousePosition.x + 10f, e.mousePosition.y - 19f, dw, 38f);
                    Fill(d, new Color(0.2f, 0.18f, 0.08f, 0.95f));
                    Frame(d, Lit, 2f);
                    DrawIcon(new Rect(d.x + 4f, d.y + 4f, 30f, 30f), entry);
                    GUI.Label(new Rect(d.x + 40f, d.y, d.width - 44f, d.height), entry.name, cardName);
                }
                if (e.type == EventType.MouseUp) dragId = prayClick = 0;
            }
            if (e.type == EventType.Repaint)
            {
                if (hoverNow != hoverId || hoverSupportNow != hoverSupport) hoverSince = Time.unscaledTime;
                hoverId = hoverNow;
                hoverSupport = hoverSupportNow;
                hoverRect = hoverRectNow;
            }
            // A click on the panel away from everything lets the picked slot (or skill) go; the window's own clicks go no
            // further.
            if (e.type == EventType.MouseDown && e.button == 0 && main.Contains(e.mousePosition))
            {
                selSlot = -1;
                pickId = 0;
            }
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseUp) && Area.Contains(e.mousePosition)) e.Use();
        }

        static readonly string[] TabNames = { "1차 확정", "기도", "최종 후보", "폐기 스킬" };

        /// <summary>The three tabs on the panel's top edge, at its right (R965): the 1st confirmed skills, the final
        /// candidates, and everything before them.</summary>
        void DrawTabs(Rect main, float y0)
        {
            float h = main.y - y0 - 6f, total = 0f;
            foreach (var name in TabNames) total += TextW(name, label) + 34f + 2f;
            float x = main.xMax - 12f - total;
            for (int i = 0; i < TabNames.Length; i++)
            {
                float w = TextW(TabNames[i], label) + 34f;
                if (Tab(new Rect(x, main.y - h, w, h + 1f), TabNames[i], tab == i) && tab != i) SwitchTab(i);
                x += w + 2f;
            }
        }

        bool Tab(Rect r, string text, bool on)
        {
            var e = Event.current;
            bool mouse = r.Contains(e.mousePosition);
            Fill(r, on ? Panel : mouse ? StripHover : StripFill);
            Fill(new Rect(r.x, r.y, r.width, on ? 3f : 1f), on ? Lit : Edge);
            Fill(new Rect(r.x, r.y, 1f, r.height), Edge);
            Fill(new Rect(r.xMax - 1f, r.y, 1f, r.height), Edge);
            var old = label.normal.textColor;
            var oldAlign = label.alignment;
            label.normal.textColor = on ? Lit : Faint;
            label.alignment = TextAnchor.MiddleCenter;
            GUI.Label(r, on ? $"<b>{text}</b>" : text, label);
            label.alignment = oldAlign;
            label.normal.textColor = old;
            if (e.type == EventType.MouseDown && e.button == 0 && mouse)
            {
                e.Use();
                return true;
            }
            return false;
        }

        void SwitchTab(int to)
        {
            tab = to;
            scroll = 0f;
            pickId = 0;
            selSlot = -1;
            if (to == TabPrayer) pieceRow = BishopRow;   // (R1251: its cards go into the bishop's slots, unless another piece is picked after)
        }
    }
}
