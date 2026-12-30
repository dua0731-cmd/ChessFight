using System;

namespace ChessFight.Network
{
    /// <summary>
    /// 폰 러쉬 추가판 (R1257, 2026-12-30; dy: "이름은 폴러시 개선판이 아니라 폴러시 추가판으로 바꾸고 ... 우리 최신 기본 폴러시에서 추가적인
    /// 패치들인 거예요"): the one switch for dy's prototypes, for the team to try together. On, a round is the newest 폰 러쉬 plus those
    /// patches; off, not one thing differs from 폰 러쉬. Whatever a prototype changes in what 폰 러쉬 already has asks this first; a skill of
    /// a number of its own needs no question, only its place in <see cref="PawnRushPlusLoadout"/>.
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
