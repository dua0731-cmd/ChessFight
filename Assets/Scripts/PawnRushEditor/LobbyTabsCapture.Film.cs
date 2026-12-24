using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChessFight.Game;
using ChessFight.Network;
using UnityEditor.Media;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // A film of 매칭 시작 pressed and called off again: the start's show, the lobby block's flight to the top centre (StationFlight.cs)
    // and back, in 폰 러쉬 (film_net) and 소드 파이트 (film_cut), and one of another mode picked (film_pick). Only when asked for: -Only film_net_,film_cut_ (or with -Language
    // "ko=film_net_"). Every moment is held and drawn by itself at 60 a second, so the film is as smooth as the game however slow the
    // drawing is: <folder>/film_net.mp4, with every third picture beside it.
    public static partial class LobbyTabsCapture
    {
        const int FilmRate = 60, FilmHold = 3;

        static MediaEncoder film;
        static string filming;
        static int filmFrames;

        static bool Filmed(string name) => name.StartsWith("film_");

        static IEnumerable<(string name, Action show)> Films()
        {
            foreach (string which in new[] { "film_net", "film_cut" })
            {
                bool sword = which == "film_cut";
                string mode = sword ? GameModes.SwordFight.Key : GameModes.KingRush.Key;
                int size = sword ? 4 : 5, n = 0;
                (string, Action) One(Action show) => ($"{which}_{n++:000}", show);
                HudModel Busy()
                {
                    var m = MatchingCard();
                    m.ModeKey = mode;
                    m.MatchSize = size;
                    m.BusySub = sword ? "00:00" : Loc.F("{0} 대 {1}", size, size) + " · 00:00";
                    return m;
                }
                for (int i = 0; i < 24; i++) { bool first = i == 0; yield return One(() => { if (first) { hud.PreviewStartShow(-1f); hud.Render(Picking(mode, size, true)); } }); }
                for (int i = 0; i <= 104; i++)
                {
                    float at = i / (float)FilmRate;
                    yield return One(() => { if (at == 0f) hud.Render(Busy()); hud.PreviewStartShow(at); });
                }
                for (int i = 0; i < 40; i++) { bool first = i == 0; yield return One(() => { if (first) hud.PreviewStartShow(-1f); }); }
                for (int i = 0; i <= 66; i++)
                {
                    float at = i / (float)FilmRate;
                    yield return One(() => { if (at == 0f) hud.Render(Picking(mode, size, true)); hud.HoldStation(at); });
                }
                for (int i = 0; i < 24; i++) { bool first = i == 0; yield return One(() => { if (first) hud.HoldStation(-1f); }); }
            }
            // R1169: the other mode picked, there and back: its medallion large, then on its way to its seal.
            int k = 0;
            foreach (string mode in new[] { GameModes.SwordFight.Key, GameModes.KingRush.Key })
                for (int i = 0; i < 108; i++)
                {
                    float at = i / (float)FilmRate;
                    yield return ($"film_pick_{k++:000}", () => { if (at == 0f) hud.Render(Picking(mode, mode == GameModes.SwordFight.Key ? 4 : 5, true)); hud.PreviewPick(at); });
                }
        }

        static void FilmFrame(string name, Texture2D picture)
        {
            string which = name.Substring(0, name.LastIndexOf('_'));
            if (film == null || filming != folder + "/" + which)
            {
                FilmEnd();
                filming = folder + "/" + which;
                film = new MediaEncoder(filming + ".mp4", new VideoTrackAttributes
                {
                    frameRate = new MediaRational(FilmRate), width = (uint)Width, height = (uint)Height, includeAlpha = false, bitRateMode = UnityEditor.VideoBitrateMode.High
                });
            }
            film.AddFrame(picture);
            filmFrames++;
        }

        static void FilmEnd()
        {
            if (film == null) return;
            film.Dispose();
            film = null;
            lines.Add($"film {filming}.mp4: {filmFrames} pictures at {FilmRate} a second");
            filmFrames = 0;
        }
    }
}
