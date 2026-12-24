using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;

namespace ChessFight.PawnRush.Editor
{
    // R1148: the searching card and then the found card opening in its place (NetworkHudView.Found.cs), as a film of each mode
    // (LobbyTabsCapture.Film.cs draws it, 60 a second): -Only film_found_pawn_,film_found_sword_.
    public static partial class LobbyTabsCapture
    {
        static HudModel FoundIn(GameModeInfo mode, int size)
        {
            var m = Found(Loc.T("상대를 찾았습니다"), "");
            m.ModeKey = mode.Key;
            m.MatchSize = size;
            m.RoomSeats = size * 2;
            m.OursFilled = m.TheirsFilled = size;
            return m;
        }

        static IEnumerable<(string name, Action show)> FoundFilms()
        {
            foreach (bool sword in new[] { false, true })
            {
                var mode = sword ? GameModes.SwordFight : GameModes.KingRush;
                int size = sword ? 4 : 5, n = 0;
                (string, Action) One(Action show) => ($"film_found_{(sword ? "sword" : "pawn")}_{n++:000}", show);
                HudModel Searching(int seconds)
                {
                    var m = MatchingCard();
                    m.ModeKey = mode.Key;
                    m.MatchSize = size;
                    m.BusySub = sword ? $"00:{seconds}" : Loc.F("{0} 대 {1}", size, size) + $" · 00:{seconds}";
                    return m;
                }
                for (int i = 0; i < 120; i++)
                {
                    int at = i;
                    yield return One(() => { if (at == 0) Stand(false); if (at % 60 == 0) hud.Render(Searching(41 + at / 60)); });
                }
                for (int i = 0; i < 150; i++)
                {
                    int at = i;
                    yield return One(() => { hud.HoldFound(at / (float)FilmRate); if (at == 0) hud.Render(FoundIn(mode, size)); });
                }
            }
        }
    }
}
