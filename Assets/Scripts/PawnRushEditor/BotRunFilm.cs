#if CF_URP
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ChessFight.Game;
using ChessFight.Gameplay;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush.Editor
{
    // Bots run a course in the match's own scene, one of them filmed as its player would see it: the game's own follow camera behind it,
    // the game's own sound, no window (R1153, 2026-12-25: the dressed rook rampart had been photographed place by place, never run). The bots'
    // bench plays the match (Assets/Scripts/BotPlay/BotHostBench.cs, Tools/BotBench); its switches stand on the same command line, in
    // simulated time, so a slow PC gives the same film. Works for any course the bench knows; nothing in the project is changed.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.BotRunFilm.RunBatch -logFile <file>
    //         -botMatch pawnrush -botPilot early_1-5 -botHostBench 300 -botBrain route -botPersonas good -botWayPartial -botFrame 60
    //         -botRecord 0 -noPlayRecord -botSound -botOnlineSize -botOut <folder> [-brWho W1] [-brSeconds 240]
    // Results in <folder>: run_1.mp4 ... (a part every 40 s, 30 pictures a second), run.csv (ten lines a second: where the one filmed is
    // in the section's own frame, how far the camera stands from it and what holds it there), run.txt (what the camera did, which of the rampart's sounds
    // were heard) and the bench's own bench.json (who got through, and when).
    [InitializeOnLoad]
    public static class BotRunFilm
    {
        const string ScenePath = "Assets/Scenes/PawnRush_Round.unity";
        const string ActiveKey = "ChessFight.BotRunFilm.Active", CodeKey = "ChessFight.BotRunFilm.Code", StartKey = "ChessFight.BotRunFilm.Start";
        const float GiveUpSeconds = 1500f;
        const int FilmRate = 30, Wide = 1280, Tall = 720;
        const float PartSeconds = 40f, Beyond = 2f;   // one film file; how long it goes on after the course's end

        static BotRunFilm()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
        }

        static string Arg(string name, string otherwise = "")
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : otherwise;
        }

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (Arg("-botMatch") != "pawnrush" || Arg("-botPilot") == "" || Arg("-botHostBench") == "" || Arg("-botOut") == "")
            {
                Debug.LogError("[BotRunFilm] needs the bench's switches: -botMatch pawnrush -botPilot <course> -botHostBench <seconds> -botOut <folder>");
                if (Application.isBatchMode) EditorApplication.Exit(2);
                return;
            }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(CodeKey, 1);
            SessionState.SetFloat(StartKey, (float)EditorApplication.timeSinceStartup);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode) new GameObject("Bot run film").AddComponent<Runner>();
            if (change != PlayModeStateChange.EnteredEditMode) return;
            SessionState.EraseBool(ActiveKey);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }

        static void Watchdog()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(StartKey, 0f) < GiveUpSeconds) return;
            SessionState.EraseBool(ActiveKey);
            Debug.LogError("[BotRunFilm] gave up after " + GiveUpSeconds + " s");
            if (Application.isBatchMode) EditorApplication.Exit(3);
            else EditorApplication.isPlaying = false;
        }

        [DefaultExecutionOrder(30000)]   // its LateUpdate after the camera's and after every sound's
        sealed class Runner : MonoBehaviour
        {
            // The player's mouse: the follow camera's own heading and pitch, which nothing but the mouse sets in the game.
            static readonly FieldInfo YawField = Of("yaw"), PitchField = Of("pitch");
            // Its aim point this frame, and how much of the way to it (up to head height, then over the shoulder) is clear.
            static readonly FieldInfo FocusField = Of("focus"), HeadField = Of("headShare"), SideField = Of("shoulderShare"), AsideField = Of("shoulder");
            const float Pitch = 14f;

            readonly StringBuilder report = new StringBuilder(),
                                   rows = new StringBuilder("s,x,y,z,speed,camera,beat,with,without,touched,aim,head,side,now,now_touched,now_why\n");
            readonly SortedDictionary<string, int> heard = new SortedDictionary<string, int>(StringComparer.Ordinal);
            readonly SortedDictionary<string, float> hummed = new SortedDictionary<string, float>(StringComparer.Ordinal);   // the loops, seconds each was to be heard
            AudioSource[] loops = Array.Empty<AudioSource>();
            string folder, who;
            float seconds, begun = -1f, passedAt = -1f, partAt, yaw, yawSpeed, nextRow, lastRow, nextLook;
            Vector3 heading, last;
            OrbitCamera orbit;
            Camera cam;
            Transform body;
            Rigidbody hips;
            PawnRushSection section;
            RenderTexture target;
            Texture2D picture;
            MediaEncoder film;
            int part, frame, every, drawn, putBack;
            bool recording, muted, over;
            int rate, channels;
            double power, most;
            long samples;
            readonly List<float> away = new List<float>();   // the camera's distance, every frame of the game

            static FieldInfo Of(string name) => typeof(OrbitCamera).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);

            void Awake()
            {
                folder = Arg("-botOut");
                who = Arg("-brWho", "W1");
                float.TryParse(Arg("-brSeconds", "240"), NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
                Directory.CreateDirectory(folder);
                muted = EditorUtility.audioMasterMute;
                EditorUtility.audioMasterMute = false;
                rate = AudioSettings.outputSampleRate;
                channels = Channels(AudioSettings.GetConfiguration().speakerMode);
                recording = AudioRenderer.Start();   // from the first frame on: the mix goes to the film, never to this PC's speakers
                RookRampartSound.Played += Count;
                Line("R1153 bots on " + Arg("-botPilot") + " in Play, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ", behind " + who + ", " + SystemInfo.graphicsDeviceName
                     + ", quality " + QualitySettings.names[QualitySettings.GetQualityLevel()] + ", the sound " + (recording ? rate + " Hz, " + channels + " channels" : "NOT RECORDED"));
                if (YawField == null || PitchField == null) Line("the follow camera has no yaw or pitch of these names any more: it will not turn");
                if (Time.captureDeltaTime <= 0f) Line("NO fixed step (-botRealtime?): the film and its sound will not fit");
            }

            void Count(string take) => heard[take] = heard.TryGetValue(take, out int n) ? n + 1 : 1;

            void Line(string text)
            {
                report.AppendLine(text);
                Debug.Log("[BotRunFilm] " + text);
            }

            void Update()
            {
                if (over) return;
                if (body == null) { if (Time.unscaledTime >= nextLook) { nextLook = Time.unscaledTime + .2f; Find(); } return; }
                Steer();
                // From its first steps on (the start's three seconds are only looked at).
                if (begun < 0f && Flat(hips.linearVelocity).magnitude > 1f) Begin();
            }

            void Find()
            {
                var pawn = GameObject.Find("Bot " + who);
                var driver = pawn != null ? pawn.GetComponent<ICharacterDriver>() : null;
                orbit = FindFirstObjectByType<OrbitCamera>();
                if (driver == null || driver.FollowTarget == null || orbit == null) return;
                string key = Arg("-botPilot").ToLowerInvariant();
                section = FindObjectsByType<PawnRushSection>(FindObjectsSortMode.None).FirstOrDefault(s => (s.Id ?? "").ToLowerInvariant().Contains(key) || (s.DisplayName ?? "").ToLowerInvariant().Contains(key));
                if (section == null) return;
                body = driver.FollowTarget;
                hips = body.GetComponent<Rigidbody>();
                cam = orbit.GetComponent<Camera>();
                heading = Flat(pawn.transform.forward).normalized;
                yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
                last = body.position;
                orbit.Follow(body, pawn.transform, heading);
                target = new RenderTexture(Wide, Tall, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                target.Create();
                picture = new Texture2D(Wide, Tall, TextureFormat.RGBA32, false);
                every = Mathf.Max(1, Mathf.RoundToInt(1f / FilmRate / Mathf.Max(Time.captureDeltaTime, .001f)));
                Line(section.Id + " (" + section.DisplayName + "), a picture every " + every + " frames, camera walls " + FindObjectsByType<CameraShells>(FindObjectsSortMode.None).Length);
                foreach (var dressing in section.GetComponentsInChildren<RookRampartDressing>(true))
                    Line("models " + dressing.Models + (dressing.Missing.Length > 0 ? ", MISSING" + dressing.Missing : ""));
            }

            static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

            // A player looks where it goes, and at what it climbs: the view turns after that, no faster than a hand would.
            void Steer()
            {
                float dt = Time.deltaTime;
                bool climbs = OrbitCamera.Climbs != null && OrbitCamera.Climbs(body);
                var to = Flat(climbs ? body.forward : hips.linearVelocity);
                if (to.magnitude > (climbs ? .3f : 1f)) heading = Vector3.RotateTowards(heading, to.normalized, 3f * dt, 0f);
                yaw = Mathf.SmoothDampAngle(yaw, Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg, ref yawSpeed, .45f, 150f, dt);
                YawField?.SetValue(orbit, yaw);
                PitchField?.SetValue(orbit, Pitch);
            }

            void Begin()
            {
                begun = Time.time;
                loops = section.GetComponentsInChildren<AudioSource>(true).Where(a => a.loop && a.clip != null).ToArray();
                Part();
            }

            // The next film file.
            void Part()
            {
                film?.Dispose();
                part++;
                partAt = Time.time;
                film = new MediaEncoder(Path.Combine(folder, "run_" + part + ".mp4"),
                    new VideoTrackAttributes { frameRate = new MediaRational(FilmRate), width = Wide, height = Tall, includeAlpha = false, bitRateMode = VideoBitrateMode.High },
                    new AudioTrackAttributes { sampleRate = new MediaRational(rate), channelCount = 2, language = "ko" });
            }

            void LateUpdate()
            {
                if (recording) AudioListener.volume = 1f;   // the game goes quiet in the background (ScreenOverlay), where a Unity without a window always is
                if (film != null)
                {
                    if (frame % every == 0)
                    {
                        if (Time.time - partAt >= PartSeconds) Part();
                        Draw();
                        Read();
                        film.AddFrame(picture);
                        drawn++;
                    }
                    frame++;
                }
                Hear();
                if (film != null) Follow();
                if (!over && File.Exists(Path.Combine(folder, "bench.json"))) End();
            }

            // Where it is, how far the camera stands from it, and whether it is through.
            void Follow()
            {
                if (body == null) { Stop("the one filmed is gone"); return; }
                float t = Time.time - begun, camera = Vector3.Distance(cam.transform.position, body.position);
                if (away.Count > 0 && away[away.Count - 1] - camera > CutBy) Cut(t, away[away.Count - 1], camera);
                away.Add(camera);
                if ((body.position - last).magnitude > 4f) putBack++;   // on its checkpoint again
                last = body.position;
                if (t >= nextRow)
                {
                    foreach (var loop in loops)
                        if (loop != null && loop.isPlaying && loop.volume > .01f
                            && (loop.spatialBlend <= 0f || Vector3.Distance(loop.transform.position, cam.transform.position) < loop.maxDistance))
                            hummed[loop.clip.name] = (hummed.TryGetValue(loop.clip.name, out float s) ? s : 0f) + (t - lastRow);
                    lastRow = t;
                    nextRow = t + .1f;
                    var at = section.transform.InverseTransformPoint(body.position);
                    rows.Append(F(t)).Append(',').Append(F(at.x)).Append(',').Append(F(at.y)).Append(',').Append(F(at.z)).Append(',').Append(F(hips.linearVelocity.magnitude)).Append(',')
                        .Append(F(camera)).Append(',').Append(section.BeatAt(body.position)).Append(',');
                    // what holds the camera: where it would come to rest with the models' camera walls and without them, and what it touches
                    float turn = cam.transform.eulerAngles.y, down = Mathf.DeltaAngle(0f, cam.transform.eulerAngles.x);
                    var rests = PawnRushCameraClip.Rests(Steady, turn, down, body.root);
                    rows.Append(F(rests.with)).Append(',').Append(F(rests.without)).Append(',').Append(Cell(rests.touched)).Append(',');
                    // and from where it is really pulled back: its aim point trails the body (most of all up a ladder, .6 m over it at rest),
                    // and what stands round the body cuts the way there short
                    if (Pivot(out var pivot, out float aim, out float head, out float side))
                    {
                        var now = PawnRushCameraClip.RestsFrom(pivot, Steady, turn, down, body.root);
                        rows.Append(F(aim)).Append(',').Append(F(head)).Append(',').Append(F(side)).Append(',').Append(F(now.allowed)).Append(',')
                            .Append(Cell(now.touched)).Append(',').Append(Cell(now.why));
                    }
                    else rows.Append(",,,,,");
                    rows.Append('\n');
                }
                var exit = section.ExitWorld;
                if (passedAt < 0f && Vector3.Dot(body.position - exit.position, exit.rotation * Vector3.forward) > 0f)
                {
                    passedAt = Time.time;
                    Line(who + " is through the course after " + F(t) + " s");
                }
                if (passedAt >= 0f && Time.time - passedAt > Beyond) Stop("through");
                else if (t > seconds) Stop("filmed for " + F(seconds) + " s, not through");
            }

            static string Cell(string text) => text.Replace(',', ' ');

            // The point of the body the follow camera follows (its hips do not keep still).
            Vector3 Steady => OrbitCamera.SteadyPoint != null ? OrbitCamera.SteadyPoint(body) ?? body.position : body.position;

            // Where the follow camera is pulled back from in this frame, how high its aim point stands over the body, and the clear share of the
            // two legs of the way there.
            bool Pivot(out Vector3 pivot, out float aim, out float head, out float side)
            {
                pivot = Steady;
                aim = head = side = 0f;
                if (!(FocusField?.GetValue(orbit) is Vector3 focus && HeadField?.GetValue(orbit) is float up && SideField?.GetValue(orbit) is float over
                      && AsideField?.GetValue(orbit) is float aside)) return false;
                aim = focus.y - pivot.y;
                head = up;
                side = over;
                pivot += (focus - pivot) * head + cam.transform.right * (aside * side);
                return true;
            }

            // The view was cut in, from one frame of the game to the next: what was wrong with where the camera stood.
            const float CutBy = 1f;
            int cuts;

            void Cut(float t, float from, float to)
            {
                if (++cuts > 60 || !Pivot(out var pivot, out float aim, out float head, out float side)) return;
                Line("cut in at " + F(t) + " s from " + F(from) + " to " + F(to) + " m, aim " + F(aim) + " m over the body (clear " + F(head) + ", " + F(side) + "): "
                     + PawnRushCameraClip.Spots(pivot, Steady, cam.transform.eulerAngles.y, Mathf.DeltaAngle(0f, cam.transform.eulerAngles.x), body.root));
            }

            void Stop(string why)
            {
                film.Dispose();
                film = null;
                Line("filmed " + drawn + " pictures in " + part + " parts (" + why + "), put back " + putBack + " times");
                double loud = samples > 0 ? Math.Sqrt(power / samples) : 0.0;
                Line(loud > 1e-5 ? "sound " + Db(loud) + " dB, peak " + Db(most) + " dB" : "SILENT");
                CameraDid();
            }

            // How the follow camera behaved: how near it stood, and how often it jumped.
            void CameraDid()
            {
                if (away.Count == 0) return;
                int step = Mathf.Max(1, Mathf.RoundToInt(.1f / Mathf.Max(Time.captureDeltaTime, .001f))), jumps = 0, quiet = 0;
                for (int i = step; i < away.Count; i++)
                {
                    quiet--;
                    if (quiet > 0 || Mathf.Abs(away[i] - away[i - step]) < 1.5f) continue;   // 1.5 m within a tenth of a second
                    jumps++;
                    quiet = step * 5;
                }
                var sorted = away.OrderBy(a => a).ToArray();
                Line("the camera stood " + F(sorted[sorted.Length / 2]) + " m from it in the middle, under 3 m " + Share(a => a < 3f) + ", under 1.5 m " + Share(a => a < 1.5f) + ", jumped " + jumps + " times");
                string Share(Func<float, bool> which) => (100.0 * away.Count(which) / away.Count).ToString("0.0", CultureInfo.InvariantCulture) + "% of the time";
            }

            // The bench has written its book: the match is over.
            void End()
            {
                over = true;
                if (film != null) Stop("the bench ended first");
                Line("the rampart's sounds heard: " + (heard.Count == 0 ? "none" : string.Join(", ", heard.Select(h => h.Key + " " + h.Value))));
                Line("the course's loops heard, seconds: " + (hummed.Count == 0 ? "none" : string.Join(", ", hummed.Select(h => h.Key + " " + F(h.Value)))));
                File.WriteAllText(Path.Combine(folder, "run.csv"), rows.ToString());
                File.WriteAllText(Path.Combine(folder, "run.txt"), report.ToString());
                SessionState.SetInt(CodeKey, drawn > 0 ? 0 : 1);
                EditorApplication.isPlaying = false;
            }

            void OnDestroy()
            {
                RookRampartSound.Played -= Count;
                film?.Dispose();
                film = null;
                AudioListener.volume = 0f;
                if (recording) AudioRenderer.Stop();
                EditorUtility.audioMasterMute = muted;
                if (target != null) target.Release();
            }

            void Draw()
            {
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                else { cam.targetTexture = target; cam.Render(); cam.targetTexture = null; }
            }

            void Read()
            {
                var before = RenderTexture.active;
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0f, 0f, Wide, Tall), 0, 0);
                picture.Apply(false);
                RenderTexture.active = before;
            }

            // This frame's part of the game's mix, taken every frame (what is not taken would pile up), into the film as two channels.
            void Hear()
            {
                if (!recording) return;
                int count = AudioRenderer.GetSampleCountForCaptureFrame();
                using (var mix = new NativeArray<float>(count * channels, Allocator.Temp))
                {
                    AudioRenderer.Render(mix);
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
                    samples += two.Length;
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

            static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
            static string Db(double v) => (20.0 * Math.Log10(Math.Max(v, 1e-9))).ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
#endif
