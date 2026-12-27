#if CF_URP
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEditor.Media;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // With -courtFilm, and nothing else then: the way out of a mini-game into the next course, filmed as its player sees it
    // (R1192; the ask came with such a film). A pawn runs out of the white team's door, through the passage and on into the
    // course, the game's own follow camera behind it (Ride). The game goes a fixed time a picture, however long that takes
    // to draw: the film is as smooth on any PC and says nothing about its speed.
    //   Tools/Run-SectionCourts.ps1 -Film [-Sections 2-1,3-5]      (here -Sections are the courses gone into; without it those
    //   a round draws)
    // Results in Logs/SectionCourts: film_into_<course>.mp4 (no sound), report.txt.
    public static partial class SectionCourtCheck
    {
        // A film's file, a picture every other frame of the game.
        sealed class Film : IDisposable
        {
            const int Wide = 1280, Tall = 720, Rate = 30, Each = 2;
            public const float Step = 1f / (Rate * Each);

            readonly RenderTexture target;
            readonly Texture2D picture;
            readonly Action<RenderTexture> draw;
            readonly MediaEncoder file;
            int frame;
            public int Pictures { get; private set; }

            public Film(string path, Action<RenderTexture> draw, Func<int, int, RenderTexture> texture)
            {
                this.draw = draw;
                target = texture(Wide, Tall);
                picture = new Texture2D(Wide, Tall, TextureFormat.RGBA32, false);
                file = new MediaEncoder(path, new VideoTrackAttributes
                    { frameRate = new MediaRational(Rate), width = Wide, height = Tall, includeAlpha = false, bitRateMode = UnityEditor.VideoBitrateMode.Medium });
            }

            // Drawn and not kept: the shadows, the exposure and the place's light settle.
            public void Settle() => draw(target);

            public void Add()
            {
                if (frame++ % Each != 0) return;
                draw(target);
                Read(target, picture);
                if (file.AddFrame(picture)) Pictures++;
            }

            static void Read(RenderTexture from, Texture2D into)
            {
                var before = RenderTexture.active;
                RenderTexture.active = from;
                into.ReadPixels(new Rect(0f, 0f, from.width, from.height), 0, 0);
                into.Apply(false);
                RenderTexture.active = before;
            }

            public void Dispose()
            {
                file.Dispose();
                target.Release();
                UnityEngine.Object.Destroy(picture);
            }
        }

        sealed partial class Runner
        {
            IEnumerator Films(PawnRushSectionSet set, string[] asked)
            {
                int done = 0;
                foreach (var way in Into(set))
                {
                    if (asked.Length > 0 ? !asked.Contains(way.course) : !set[way.slot + 2].prefabs.Contains(way.next)) continue;
                    yield return Safely("F0 into " + way.course, Filmed(way.course, way.slot, way.section, way.game, way.next));
                    Time.captureDeltaTime = 0f;
                    ZoneLight.Instant = true;
                    done++;
                    yield return Clear();
                }
                Check("F0 films", done > 0, done + " made");
            }

            IEnumerator Filmed(string course, int slot, GameObject section, GameObject game, GameObject next)
            {
                string name = "film_into_" + course;
                red.Clear();
                yield return Build(slot, section, game, next);
                yield return Shells(name);
                var stations = Game.GetComponent<MiniGameSection>().Stations.Where(s => s != null).ToArray();
                yield return OpenDoors(stations);
                var station = stations.OrderBy(s => s.Team == Teams.White ? 0 : 1).First();
                var way = On(station);
                way.RemoveAt(way.Count - 1);
                way.AddRange(First(round.Sections[2], station.Team, 18f));
                var reel = new Reel();
                using (var film = new Film(Path.Combine(Folder, name + ".mp4"), Draw, (w, h) => Texture(w, h, 24, full.antiAliasing)))
                {
                    yield return Ride(reel, station.Team, way, null, film);
                    Check("F1 " + name, red.Count == 0 && film.Pictures > 60 && reel.end.Length == 0, "from " + Short(section) + " and " + Short(game) + ", " + film.Pictures + " pictures; the camera " + reel +
                        (red.Count == 0 ? "" : "; " + red.Count + " errors: " + string.Join(" | ", red.Take(4))));
                }
            }
        }
    }
}
#endif
