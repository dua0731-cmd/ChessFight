using System;

namespace ChessFight.Network
{
    /// <summary>
    /// 폰 러쉬 추가판 (R1257, 2026-12-30; dy: "이름은 폴러시 개선판이 아니라 폴러시 추가판으로 바꾸고 ... 우리 최신 기본 폴러시에서 추가적인
    /// 패치들인 거예요"): the one switch for dy's prototypes, for the team to try together. On, a round is the newest 폰 러쉬 plus those
    /// patches; off, not one thing differs from 폰 러쉬. Whatever a prototype changes in what 폰 러쉬 already has asks this first; a skill of
    /// a number of its own needs no question, only its place in the loadout this edition starts with (PawnRushFunHud.GameLoadout).
    ///
    /// Online the room's mode sets it on every PC for its match (GameModes.PawnRushPlus, SteamPawnRushLink), and gives each PC its own
    /// back after it. Offline: "-plus" on a test build's command line, or the editor's menu.
    /// </summary>
    public static class PawnRushPlus
    {
        static bool read, on;

        public static bool On
        {
            get
            {
                if (!read) ReadCommandLine();
                return on;
            }
            set
            {
                read = true;
                if (on == value) return;
                on = value;
                Changed?.Invoke(value);
            }
        }

        /// <summary>Raised when <see cref="On"/> changes.</summary>
        public static event Action<bool> Changed;

        /// <summary>The single-use promotion pads each team has in a mini-game section: one, as 폰 러쉬, or the two the room's manager picked
        /// (PawnRushRules.Pads).</summary>
        public static int PadsEach => On && PawnRushRules.Current.Pads == PawnRushRules.PadsTwo ? 2 : 1;

        // ---- the eight throne rooms (R1215): a room of either edition may pick one (dy, 2026-12-30: "알현실 수정본 이건 기본 버전에도 자유롭게
        // 선택할 수 있어야 돼"). The ending slot's list in Assets/Settings/PawnRushSections.asset is 1 = the game's own hall, then the
        // eight. Nothing picked: 폰 러쉬 plays its own hall, 추가판 one of the eight ----

        /// <summary>The ending's slot in a round's course.</summary>
        public const int EndingSlot = PawnRushSections.SlotCount - 1;
        /// <summary>The first new throne room on the ending's list, and how many there are.</summary>
        public const int FirstRoom = 2, Rooms = 8;

        /// <summary>추가판 with no throne room picked: one of the eight new ones, drawn alike on every PC from the match's seed (its next
        /// round draws anew).</summary>
        public static int DrawnEnding(int course, int seed) =>
            PawnRushCoursePicks.Get(course, EndingSlot) != PawnRushCoursePicks.Random
                ? course
                : PawnRushCoursePicks.With(course, EndingSlot, FirstRoom + (int)(SeededSchedule.Hash(seed, 0x1257) % Rooms));

        static void ReadCommandLine()
        {
            read = true;
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            if (!TestSwitch.Allowed(false)) return;   // R1183: no launch option changes a released game's rules
#endif
            try { on = Array.IndexOf(Environment.GetCommandLineArgs(), "-plus") >= 0; }
            catch { }
        }
    }
}
