using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1135: the mode and the size last picked for random matching on this PC. The lobby shows them on its mode card and
    // 매칭 시작 starts with them, so a new party of one's own begins where the last one was instead of at the defaults
    // (LobbyBootstrap.RestorePick). The mode screen's 선택 완료 and the practice yard's menu save them.
    public static class LobbyPick
    {
        const string ModeKey = "cf.lobby.mode", SizeKey = "cf.lobby.size";

        // Null when nothing is saved, or the saved mode is not one this build plays.
        public static string Mode
        {
            get
            {
                var mode = GameModes.Find(PlayerPrefs.GetString(ModeKey, ""));
                return mode != null && mode.Playable ? mode.Key : null;
            }
        }

        // How many a side, for the modes whose size is picked: Sword Fight's one size does not write over it, so Pawn Rush
        // comes back at the size it had.
        public static int Size => PlayerPrefs.GetInt(SizeKey, MatchFormat.Default);

        public static void Save(string mode, int size)
        {
            if (GameModes.Find(mode) == null) return;
            PlayerPrefs.SetString(ModeKey, mode);
            if (MatchFormat.Fixed(mode) == 0) PlayerPrefs.SetInt(SizeKey, size);
            PlayerPrefs.Save();
        }
    }
}
