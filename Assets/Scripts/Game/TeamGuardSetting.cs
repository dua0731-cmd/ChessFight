using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// 팀원 방해 막기 (dy, 2026-12-30: "ESC 누르면은 그 메뉴바에 뜨는 거고, 트롤 유저를 막는 기능을 활성화할지 안 할지 그리고 그 방식도 거기서 고를 수 있도록"):
    /// this player's own shield against teammates who throw themselves at it, only in 폰 러쉬 추가판 (PawnRushPlus). Each player picks for
    /// itself in the Esc menu and it is kept on this PC. What it does to the bodies: RagdollPawn.TeamGuard.cs, on the PC that simulates them.
    /// </summary>
    public static class TeamGuardSetting
    {
        /// <summary>Off; 딱딱하게: teammates cannot push me at all; 말랑하게: the one who pushes goes soft and slips off to the side.</summary>
        public const int Off = 0, Hard = 1, Soft = 2;

        const string Id = "teamguard";

        public static int Mode
        {
            get => Mathf.Clamp(GameSettings.Int(Id, Off), Off, Soft);
            set
            {
                value = Mathf.Clamp(value, Off, Soft);
                if (value == Mode) return;
                GameSettings.SetInt(Id, value);
            }
        }

        /// <summary>Whether a match's Esc menu shows the choice: a round of 폰 러쉬 추가판, the only one that turns the switch on.</summary>
        public static bool Shown => PawnRushPlus.On;
    }
}
