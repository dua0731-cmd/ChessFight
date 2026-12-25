#if CF_URP
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Game;
using ChessFight.Gameplay;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // -rrFilm: a short film of every device instead of the pictures, with the sound the game itself makes there (R1153, 2026-12-25: the map's
    // sounds, to be heard and judged without opening Unity). Both are taken frame by frame - the picture as the pictures are, the sound as the
    // game's own mix at the camera (AudioRenderer) - so a slow PC gives the same film, and nothing comes out of its speakers meanwhile.
    //   Unity -batchmode ... -executeMethod ChessFight.PawnRush.Editor.RookRampartPlayShots.RunBatch -rrFilm [-rrShots lids,board]
    // Results: Logs/RookRampartShots/film_*.mp4, and in shots.txt how loud each one is (SILENT: the sounds do not work there).
    public static partial class RookRampartPlayShots
    {
        const int FilmRate = 30, FilmWide = 1280, FilmTall = 720;
        const int Before = 45;   // frames each scene runs unfilmed first: the devices go to the clock, the air's tones cross over
        const int Settle = 8;    // the last of them are drawn too, as before a picture

        readonly struct Scene
        {
            public readonly string name;
            public readonly double clock;   // the obstacle clock as the film begins (RookRampartTimes)
            public readonly float seconds, fov;
            public readonly Vector3 eye, target, eyeEnd, targetEnd;

            public Scene(string name, double clock, float seconds, float fov, Vector3 eye, Vector3 target, Vector3 eyeEnd, Vector3 targetEnd)
            {
                this.name = name;
                this.clock = clock;
                this.seconds = seconds;
                this.fov = fov;
                this.eye = eye;
                this.target = target;
                this.eyeEnd = eyeEnd;
                this.targetEnd = targetEnd;
            }
        }

        // In the order of the run, eyes and targets in the section's frame like the pictures'.
        static readonly Scene[] Scenes =
        {
            new Scene("floor", 1.2, 6f, 60f, V(-28.5f, 8.5f, 23.6f), V(-16.5f, 6.4f, 22.6f), V(-11f, 8.5f, 23.6f), V(1f, 6.4f, 22.6f)),
            new Scene("ladders", 1.6, 7f, 60f, V(-24.5f, 4.6f, 3.6f), V(-14.5f, 4.4f, 15f), V(-23.5f, 4.6f, 4.4f), V(-14f, 4.4f, 15f)),
            new Scene("lids", 5.2, 6.4f, 60f, V(-4.5f, 9f, 22.6f), V(8f, 5.6f, 22.4f), V(-3f, 8.8f, 22.6f), V(8f, 5.6f, 22.4f)),
            new Scene("tower", 2.6, 5.8f, 66f, V(22.8f, 8.7f, 19.4f), V(22.8f, 10.2f, 40f), V(22.8f, 8.7f, 20.6f), V(22.8f, 10.2f, 40f)),
            new Scene("bridge", 14.2, 6.7f, 62f, V(23.6f, 17.4f, 67.5f), V(21.4f, 15.4f, 57.5f), V(23.2f, 17.2f, 66.2f), V(21.4f, 15.4f, 57.5f)),
            new Scene("board", 1.9, 6.6f, 60f, V(20f, 17.6f, 62f), V(0f, 14.4f, 70f), V(17.6f, 17.2f, 62.9f), V(0f, 14.4f, 70f)),
            new Scene("cranes", 10.2, 11.4f, 66f, V(-39f, 16.8f, 75.5f), V(-41.6f, 19.4f, 92f), V(-39f, 16.8f, 77f), V(-41.6f, 20.4f, 94f)),
            new Scene("banner", 7.6, 5.4f, 60f, V(-23f, 24.2f, 108.5f), V(-15f, 26.4f, 112f), V(-22f, 24.2f, 108.8f), V(-15f, 26.4f, 112f)),
            new Scene("roof", 2.0, 4.4f, 60f, V(-10.5f, 36.4f, 111.5f), V(1.5f, 34.6f, 142f), V(-7f, 35.6f, 116f), V(1.5f, 34f, 142f)),
        };

        [DefaultExecutionOrder(30000)]   // its LateUpdate after everyone's
        sealed partial class Runner
        {
            Action late;   // what a film does at a frame's end: SectionSoundGate has set how loud each source is by then

            void LateUpdate() => late?.Invoke();

            IEnumerator Film(string[] only)
            {
                cam.gameObject.AddComponent<AudioListener>();
                bool muted = EditorUtility.audioMasterMute;
                EditorUtility.audioMasterMute = false;
                float listener = AudioListener.volume;
                AudioListener.volume = 1f;
                Time.captureFramerate = FilmRate;
                Time.timeScale = 1f;
                int rate = AudioSettings.outputSampleRate, channels = Channels(AudioSettings.GetConfiguration().speakerMode);
                bool recording = AudioRenderer.Start();
                Line("films at " + FilmRate + " a second, the sound " + (recording ? rate + " Hz, " + channels + " channels" : "NOT RECORDED")
                     + ", effects volume " + F(GameSettings.Effects) + ", listener " + F(AudioListener.volume));
                var target = new RenderTexture(FilmWide, FilmTall, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                target.Create();
                var picture = new Texture2D(FilmWide, FilmTall, TextureFormat.RGBA32, false);
                foreach (var scene in Scenes)
                {
                    if (only.Length > 0 && !only.Contains(scene.name)) continue;
                    double begins = Time.timeAsDouble + Before / (double)FilmRate;
                    ObstacleClock.Use(() => scene.clock + (Time.timeAsDouble - begins));
                    ObstacleClock.Jumped();
                    Look(scene, 0f);
                    GameProbes.Now(cam);
                    int frame = -Before, frames = Mathf.RoundToInt(scene.seconds * FilmRate);
                    double power = 0.0, most = 0.0;
                    long heard = 0;
                    using (var film = new MediaEncoder(Path.Combine(Folder, "film_" + scene.name + ".mp4"),
                               new VideoTrackAttributes { frameRate = new MediaRational(FilmRate), width = FilmWide, height = FilmTall, includeAlpha = false, bitRateMode = VideoBitrateMode.High },
                               new AudioTrackAttributes { sampleRate = new MediaRational(rate), channelCount = 2, language = "ko" }))
                    {
                        late = () =>
                        {
                            Look(scene, Mathf.Max(0, frame) / (float)frames);
                            AudioListener.volume = 1f;   // the game goes quiet in the background (ScreenOverlay), where a Unity without a window always is
                            if (frame >= -Settle) Draw(target);
                            if (frame >= 0)
                            {
                                Read(target, picture);
                                film.AddFrame(picture);
                            }
                            Hear(recording, channels, rate, frame >= 0 ? film : null, ref power, ref most, ref heard);
                            frame++;
                        };
                        while (frame < frames) yield return null;
                        late = null;
                    }
                    films++;
                    double loud = heard > 0 ? Math.Sqrt(power / heard) : 0.0;
                    Line("film_" + scene.name + ": clock " + scene.clock.ToString("0.0", CultureInfo.InvariantCulture) + " s, " + frames + " frames, "
                         + (loud > 1e-5 ? "sound " + Db(loud) + " dB, peak " + Db(most) + " dB" : "SILENT") + "; " + Sources());
                }
                if (recording) AudioRenderer.Stop();
                Time.captureFramerate = 0;
                EditorUtility.audioMasterMute = muted;
                AudioListener.volume = listener;
                target.Release();
                Destroy(target);
                Destroy(picture);
            }

            int films;

            // Where the camera is `k` of the way through a scene: slow off the start and slow to the end.
            void Look(in Scene scene, float k)
            {
                k = Mathf.SmoothStep(0f, 1f, k);
                var frame = section.transform;
                var eye = frame.TransformPoint(Vector3.Lerp(scene.eye, scene.eyeEnd, k));
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(frame.TransformPoint(Vector3.Lerp(scene.target, scene.targetEnd, k)) - eye, Vector3.up));
                cam.fieldOfView = scene.fov;
            }

            static void Read(RenderTexture from, Texture2D into)
            {
                var before = RenderTexture.active;
                RenderTexture.active = from;
                into.ReadPixels(new Rect(0f, 0f, into.width, into.height), 0, 0);
                into.Apply(false);
                RenderTexture.active = before;
            }

            // This frame's part of the game's mix, taken every frame (what is not taken would pile up), into the film as two channels.
            static void Hear(bool recording, int channels, int rate, MediaEncoder film, ref double power, ref double most, ref long heard)
            {
                int count = recording ? AudioRenderer.GetSampleCountForCaptureFrame() : rate / FilmRate;
                using (var mix = new NativeArray<float>(count * channels, Allocator.Temp))
                {
                    if (recording) AudioRenderer.Render(mix);
                    if (film == null || count == 0) return;
                    var two = new float[count * 2];
                    for (int i = 0; i < count; i++)
                        for (int side = 0; side < 2; side++)
                        {
                            float v = Mathf.Clamp(mix[i * channels + Mathf.Min(side, channels - 1)], -1f, 1f);
                            two[i * 2 + side] = v;
                            power += v * v;
                            most = Math.Max(most, Math.Abs(v));
                        }
                    heard += two.Length;
                    using (var block = new NativeArray<float>(two, Allocator.Temp)) film.AddSamples(block);
                }
            }

            static int Channels(AudioSpeakerMode mode) => mode switch
            {
                AudioSpeakerMode.Mono => 1,
                AudioSpeakerMode.Quad => 4,
                AudioSpeakerMode.Surround => 5,
                AudioSpeakerMode.Mode5point1 => 6,
                AudioSpeakerMode.Mode7point1 => 8,
                _ => 2,
            };

            // Who plays right now, the loudest three first: a silent film has to say why.
            static string Sources()
            {
                var all = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
                var playing = all.Where(a => a.isPlaying && a.clip != null).OrderByDescending(a => a.volume).ToArray();
                return playing.Length + " of " + all.Length + " sources play, " + playing.Count(a => !a.isVirtual) + " of them mixed, " + FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length
                       + " listener at " + F(AudioListener.volume) + (AudioListener.pause ? " PAUSED" : "")
                       + string.Concat(playing.Take(3).Select(a => ", " + a.clip.name + " " + F(a.volume)));
            }

            static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
            static string Db(double v) => (20.0 * Math.Log10(Math.Max(v, 1e-9))).ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
#endif
