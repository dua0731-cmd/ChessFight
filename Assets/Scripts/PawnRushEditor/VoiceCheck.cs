#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using ChessFight.Game;
using ChessFight.Network;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

namespace ChessFight.PawnRush.Editor
{
    // R1168 (the user 12-24: "마이크도 확인해줘"): the voice chat's Unity end in Play, with no Steam and NO microphone: made-up
    // sound (a tone) goes into the real VoicePlayback as Steam's decoded pieces would, and is listened to where the voice leaves
    // for the speakers - then wiped, so that nothing is heard on this PC. Breaks and clicks are counted with even frames and
    // with stalls, and after the output device changed. The names of those who talk, the match sheet and the settings' voice page
    // are measured as ChatTypingCheck measures the chat: every frame's time and allocations.
    // The settings page starts Unity's microphone when Steam's voice is not there (VoiceLevel null): it is given a made-up one
    // before the window is ever opened, and the check fails if any device records.
    // Tools/Run-VoiceCheck.ps1 (batch Unity on the project copy; -Screens: only the names and the sheet, for measuring again; -voicePieces: VoiceCheck.Pieces.cs). Results: Logs/VoiceCheck/voice.txt, *.png.
    [InitializeOnLoad]
    public static partial class VoiceCheck
    {
        const string ActiveKey = "VoiceCheck.Active", ExitKey = "VoiceCheck.Exit", CodeKey = "VoiceCheck.Code";
        const string Folder = "Logs/VoiceCheck";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        static readonly List<string> lines = new List<string>();
        static readonly List<string> errors = new List<string>();
        static double playRequestedAt, editorIdleAt;

        static VoiceCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        public static void RunPlayBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            // An empty scene: the game's network runtime, and Steam with it, does not start (NetworkRuntime.Boot).
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 1);
            playRequestedAt = editorIdleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - playRequestedAt > 90f)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Debug.LogError("[VoiceCheck] FAIL: Editor startup did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { editorIdleAt = now; return; }
            if (now - editorIdleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false)) Begin();
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static void CompleteExit()
        {
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }

        static void OnLog(string text, string trace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            errors.Add(type + ": " + text + " " + (trace ?? "").Split('\n')[0]);
        }

        // ---------- the frames ----------

        struct Frame { public double Ms; public long Bytes; }
        static readonly List<Frame> frames = new List<Frame>();
        static readonly Stopwatch watch = Stopwatch.StartNew();
        static double frameBegan, nextFrame, limitAt, endedAt, longest;
        static ProfilerRecorder allocated;
        static IEnumerator script;

        static void Install()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var systems = loop.subSystemList.ToList();
            systems.Insert(0, new PlayerLoopSystem { type = typeof(VoiceCheck), updateDelegate = () => frameBegan = watch.Elapsed.TotalMilliseconds });
            systems.Add(new PlayerLoopSystem { type = typeof(VoiceCheck), updateDelegate = FrameEnds });
            loop.subSystemList = systems.ToArray();
            PlayerLoop.SetPlayerLoop(loop);
        }

        static void FrameEnds()
        {
            if (script == null) return;
            // The counter holds the frame before this one.
            if (frames.Count > 0) { var last = frames[frames.Count - 1]; last.Bytes = allocated.LastValue; frames[frames.Count - 1] = last; }
            frames.Add(new Frame { Ms = watch.Elapsed.TotalMilliseconds - frameBegan });
            AudioListener.volume = 0f;
            double ended = watch.Elapsed.TotalMilliseconds;
            longest = Math.Max(longest, ended - endedAt);
            endedAt = ended;
            bool more;
            try
            {
                if (EditorApplication.timeSinceStartup > limitAt) throw new Exception("the check took too long");
                more = script.MoveNext();
            }
            catch (Exception e) { errors.Add(e.ToString()); more = false; }
            if (!more) { script = null; EditorApplication.delayCall += Finish; return; }
            // Sixty frames a second, as the game is played.
            nextFrame = Math.Max(nextFrame + 1000.0 / 60, watch.Elapsed.TotalMilliseconds);
            while (watch.Elapsed.TotalMilliseconds < nextFrame - 1.5) Thread.Sleep(1);
        }

        static double Median(IEnumerable<double> values)
        {
            var sorted = values.OrderBy(v => v).ToArray();
            return sorted.Length == 0 ? 0 : sorted[sorted.Length / 2];
        }

        static void Report(string what, int from, int to, Func<int, bool> only = null)
        {
            var picked = Enumerable.Range(from, Math.Max(0, Math.Min(to, frames.Count - 1) - from)).Where(i => only == null || only(i)).Select(i => frames[i]).ToArray();
            if (picked.Length == 0) { lines.Add($"{what,-50} (no frames)"); return; }
            lines.Add($"{what,-50} {picked.Length,5} frames  ms median {Median(picked.Select(f => f.Ms)):0.00}  max {picked.Max(f => f.Ms):0.00}  over 4 ms {picked.Count(f => f.Ms > 4)}  over 16 ms {picked.Count(f => f.Ms > 16)}  bytes median {Median(picked.Select(f => (double)f.Bytes)):0}  max {picked.Max(f => f.Bytes)}");
        }

        // One frame of 60 a second: longer than that and it shows.
        static void Smooth(string what, HashSet<int> which)
        {
            double most = which.Where(i => i < frames.Count).Select(i => frames[i].Ms).DefaultIfEmpty(0).Max();
            if (most > 16) errors.Add($"{what}: a frame of {most:0} ms");
        }

        // ---------- the sound ----------

        const double Tone = 233, Loud = .3;

        // On the speaker's own object after VoiceOutput: what it is about to play. Counted, then wiped.
        sealed class Ear : MonoBehaviour
        {
            public volatile int Blocks, Heard, Breaks, Silent, Clicks;
            public volatile bool Begun, Dry;
            float before;
            public void Forget() { Breaks = Silent = Clicks = Heard = Blocks = 0; Begun = Dry = false; }

            void OnAudioFilterRead(float[] data, int channels)
            {
                int n = data.Length / channels, heard = 0;
                double step = Loud * 2 * Math.PI * Tone / Rate * 2.5;
                for (int i = 0; i < n; i++)
                {
                    float v = data[i * channels];
                    if (v != 0f) heard++;
                    if (Math.Abs(v - before) > step) Clicks++;
                    before = v;
                }
                Blocks++;
                Heard += heard;
                // The tone crosses 0 now and then: under a millisecond of zeros in a block is no silence.
                bool quiet = n - heard > n / 20;
                if (Begun && quiet) { if (!Dry) Breaks++; Silent += n - heard; }
                Dry = Begun && quiet;
                if (heard > 0) Begun = true;
                Array.Clear(data, 0, data.Length);
            }
        }

        // The listener's: anything else that plays (the settings' menu sounds) is wiped too.
        sealed class Hush : MonoBehaviour
        {
            void OnAudioFilterRead(float[] data, int channels) => Array.Clear(data, 0, data.Length);
        }

        static volatile int Rate = 48000;
        static VoicePlayback speakers;

        static void Listen()
        {
            foreach (var output in speakers.GetComponentsInChildren<VoiceOutput>())
                if (output.GetComponent<Ear>() == null) output.gameObject.AddComponent<Ear>();
        }

        static Ear[] Ears => speakers.GetComponentsInChildren<Ear>();

        // One who talks: a tone in pieces of 60 ms, handed over in the frame they are due.
        sealed class Talk
        {
            public ulong Id;
            public double Began;
            long pieces, samples;
            const double Piece = .06;

            public void Frame()
            {
                double now = Time.realtimeSinceStartupAsDouble;
                int rate = speakers.DecodeRate, piece = (int)(Piece * rate);
                int due = (int)((now - Began) / Piece - pieces);
                if (due <= 0) return;
                var pcm = new byte[due * piece * 2];
                for (int i = 0; i < due * piece; i++)
                {
                    short v = (short)(Loud * 32767 * Math.Sin(2 * Math.PI * Tone * (samples + i) / rate));
                    pcm[2 * i] = (byte)v;
                    pcm[2 * i + 1] = (byte)(v >> 8);
                }
                pieces += due;
                samples += due * piece;
                speakers.Push(Id, pcm, pcm.Length, 1f);
            }
        }

        static void Sound(string what) => lines.Add($"{what,-50} breaks {Ears.Sum(e => e.Breaks)} (at most {Ears.Max(e => e.Breaks)} each), silent {Ears.Sum(e => e.Silent) * 1000L / Rate} ms, clicks {Ears.Sum(e => e.Clicks)} (of {Ears.Length} speakers), waiting {Behind():0} ms; longest from frame to frame {longest:0} ms");

        // How far behind the slowest of them is played.
        static double Behind() => speakers.GetComponentsInChildren<VoiceOutput>().Select(o => o.Stream.Buffered * 1000.0 / o.Stream.SampleRate).DefaultIfEmpty(0).Max();

        // ---------- the screens ----------

        static VoiceHud hud;
        static RenderTexture picture;
        static readonly List<(ulong id, VoiceChannel channel)> talking = new List<(ulong, VoiceChannel)>();
        static readonly string[] Names = { "철벽 룩", "번개 폰", "캐슬링", "Белая ладья", "Queen's Gambit", "白马王子", "앙파상", "체크메이트", "꿀잠 비숍", "Ночной конь", "프로모션", "스테일메이트" };

        static void Talkers(params int[] who)
        {
            talking.Clear();
            foreach (int i in who) talking.Add(((ulong)i + 1, i % 3 == 0 ? VoiceChannel.Party : VoiceChannel.Team));
        }

        static SheetData Sheet()
        {
            var data = new SheetData();
            for (int i = 0; i < 12; i++)
                (i < 6 ? data.Mine : data.Theirs).Add(new SheetPlayer { Id = (ulong)i + 1, Name = Names[i], Me = i == 0, Party = i < 3, Bot = i == 11, VoiceOff = i == 5 });
            return data;
        }

        static string NameOf(ulong id) => Names[(int)(id - 1) % Names.Length];

        static void Begin()
        {
            lines.Clear(); errors.Clear(); frames.Clear();
            Directory.CreateDirectory(Folder);
            Application.logMessageReceived += OnLog;
            limitAt = EditorApplication.timeSinceStartup + 240;
            lines.Add("R1168 voice check: made-up sound through the real VoicePlayback in Play, no Steam, no microphone, nothing audible.");
            // Settings as they come out of the box, in memory only (PlayerPrefs is shared with this PC's open Editor).
            SettingsWindow.VoiceLevel = () => .4f;
            SettingsWindow.VoiceProblem = () => problem;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            allocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            Install();
            script = Run();
        }

        static string problem = "";

        static IEnumerator Run()
        {
            var ears = new GameObject("Listener");
            ears.AddComponent<AudioListener>();
            ears.AddComponent<Hush>();
            AudioListener.volume = 0f;
            Rate = AudioSettings.outputSampleRate;
            for (int i = 0; i < 60; i++) yield return null;
            if (Environment.GetCommandLineArgs().Contains("-voicePieces"))
            {
                var pieces = Pieces();   // R1193 (VoiceCheck.Pieces.cs)
                while (pieces.MoveNext()) yield return null;
                yield break;
            }
            int at = frames.Count;
            for (int i = 0; i < 120; i++) yield return null;
            Report("nothing on screen", at, frames.Count);

            picture = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { name = "Voice" };
            picture.Create();
            RuntimePanels.CaptureTarget = picture;
            try { hud = new GameObject("Voice HUD").AddComponent<VoiceHud>(); hud.Build(); }
            finally { RuntimePanels.CaptureTarget = null; }
            hud.NameOf = NameOf;
            hud.Sheet = Sheet;
            // Behind the loading screen, as the runtime has it: what is drawn for the first time is drawn here. The runtime tells
            // the board of the voice chat in every frame, a loading one too: without it the sheet's channel buttons were left for
            // the first opening (11 ms).
            VoiceBoard.Running = true;
            VoiceBoard.Self = 1;
            VoiceBoard.PartyUsable = VoiceBoard.TeamUsable = true;
            VoiceBoard.Target = VoiceChannel.Party;
            hud.Where = VoiceHud.Layout.Hidden;
            hud.Behind = true;
            at = frames.Count;
            for (int i = 0; i < 20; i++) yield return null;
            Report("behind the loading screen", at, frames.Count);
            hud.Behind = false;
            hud.Where = VoiceHud.Layout.Match;
            speakers = new GameObject("Voice speakers").AddComponent<VoicePlayback>();
            for (int i = 0; i < 60; i++) yield return null;
            at = frames.Count;
            for (int i = 0; i < 120; i++) { VoiceBoard.SetTalking(talking); yield return null; }
            Report("the HUD is there, nobody talks", at, frames.Count);

            // The name of one who begins to talk comes up: never drawn before, then again.
            foreach (var pass in new[] { "new", "seen" })
            {
                var after = new HashSet<int>();
                int from = frames.Count;
                for (int who = 0; who < 8; who++)
                {
                    Talkers(who);
                    VoiceBoard.SetTalking(talking);
                    for (int i = 0; i < 20; i++) { if (i < 3) after.Add(frames.Count + i); yield return null; }
                    Talkers();
                    VoiceBoard.SetTalking(talking);
                    for (int i = 0; i < 12; i++) yield return null;
                }
                Report($"a name comes up, {pass}", from, frames.Count, after.Contains);
                Smooth($"a name comes up, {pass}", after);
            }
            Talkers(0, 1, 2, 3, 4, 5, 6, 7);
            VoiceBoard.SetTalking(talking);
            for (int i = 0; i < 30; i++) yield return null;
            at = frames.Count;
            for (int i = 0; i < 120; i++) { VoiceBoard.SetTalking(talking); yield return null; }
            Report("eight names up", at, frames.Count);
            Shot("talkers");

            // The match sheet: the frame it opens in, and what it costs each frame it is open.
            {
                var set = typeof(VoiceHud).GetMethod("SetOpen", Any);
                var after = new HashSet<int>();
                int from = frames.Count;
                for (int n = 0; n < 4; n++)
                {
                    set.Invoke(hud, new object[] { true });
                    typeof(VoiceHud).GetField("sheetAlpha", Any).SetValue(hud, 1f);   // no key held: it fades from there
                    for (int i = 0; i < 20; i++) { if (i < 2) after.Add(frames.Count + i); if (i == 4 && n == 0) typeof(VoiceHud).GetField("sheetAlpha", Any).SetValue(hud, 1f); if (i == 6 && n == 0) Shot("sheet"); yield return null; }
                    if (n == 0) { Report("the match sheet opens, first time", from, frames.Count, after.Contains); Smooth("the match sheet opens, first time", after); from = frames.Count; after.Clear(); }
                }
                Report("the match sheet opens, later", from, frames.Count, after.Contains);
                typeof(VoiceHud).GetField("open", Any).SetValue(hud, true);
                var refresh = (Action)Delegate.CreateDelegate(typeof(Action), hud, typeof(VoiceHud).GetMethod("Refresh", Any));
                const int times = 1000;
                refresh();
                double begin = watch.Elapsed.TotalMilliseconds;
                for (int i = 0; i < times; i++) refresh();
                double us = (watch.Elapsed.TotalMilliseconds - begin) / times * 1000;
                typeof(VoiceHud).GetField("open", Any).SetValue(hud, false);
                int f = frames.Count - 1;
                yield return null;
                yield return null;
                lines.Add($"the open sheet, each frame: {us:0.0} us, {frames[f].Bytes / (times + 1.0):0} bytes");
            }
            for (int i = 0; i < 20; i++) yield return null;
            if (Environment.GetCommandLineArgs().Contains("-voiceScreens")) yield break;

            // The sound itself. The first piece of a speaker makes its source.
            {
                var after = new HashSet<int>();
                int from = frames.Count;
                var talks = new List<Talk>();
                for (int who = 0; who < 8; who++)
                {
                    talks.Add(new Talk { Id = (ulong)who + 1, Began = Time.realtimeSinceStartupAsDouble });
                    for (int i = 0; i < 20; i++)
                    {
                        int made = speakers.GetComponentsInChildren<VoiceOutput>().Length;
                        foreach (var t in talks) t.Frame();
                        Listen();
                        if (speakers.GetComponentsInChildren<VoiceOutput>().Length > made) { after.Add(frames.Count); after.Add(frames.Count + 1); }
                        yield return null;
                    }
                }
                Report("a speaker's first word", from, frames.Count, after.Contains);
                double until = Time.realtimeSinceStartupAsDouble + 1;
                while (Time.realtimeSinceStartupAsDouble < until) { foreach (var t in talks) t.Frame(); yield return null; }
                if (Ears.Length != 8 || Ears.Any(e => e.Blocks == 0)) { errors.Add("no sound runs in this Unity: " + Ears.Length + " speakers, blocks " + string.Join(" ", Ears.Select(e => e.Blocks))); yield break; }

                foreach (var e in Ears) e.Forget();
                longest = 0;
                from = frames.Count;
                until = Time.realtimeSinceStartupAsDouble + 12;
                while (Time.realtimeSinceStartupAsDouble < until) { foreach (var t in talks) t.Frame(); yield return null; }
                Report("eight talk for 12 s", from, frames.Count);
                Sound("eight talk for 12 s");
                if (Ears.Sum(e => e.Breaks) > 0 && longest < 50) errors.Add("the talk breaks up with even frames");

                // Frames of 30 to 60 ms among them, as a match has while things load.
                foreach (var e in Ears) e.Forget();
                longest = 0;
                until = Time.realtimeSinceStartupAsDouble + 12;
                for (int n = 0; Time.realtimeSinceStartupAsDouble < until; n++)
                {
                    foreach (var t in talks) t.Frame();
                    yield return null;
                    if (n % 40 == 39) Thread.Sleep(n % 80 == 79 ? 30 : 60);
                }
                Sound("the same, every 40th frame 30 or 60 ms long");

                // One stop of a second: how far behind are they 8 seconds later?
                foreach (var e in Ears) e.Forget();
                Thread.Sleep(1000);
                until = Time.realtimeSinceStartupAsDouble + 8;
                while (Time.realtimeSinceStartupAsDouble < until) { foreach (var t in talks) t.Frame(); yield return null; }
                Sound("a stop of a second, 8 s later");
                if (Behind() > 200) errors.Add($"8 s after a stop of a second the voices are still {Behind():0} ms late");

                // Another output device: another rate, all sources stopped, the clips made in code empty.
                var config = AudioSettings.GetConfiguration();
                int was = config.sampleRate;
                config.sampleRate = was == 44100 ? 48000 : 44100;
                bool changed = AudioSettings.Reset(config);
                Rate = AudioSettings.outputSampleRate;
                foreach (var e in Ears) e.Forget();
                double began = Time.realtimeSinceStartupAsDouble, first = -1;
                until = began + 5;
                while (Time.realtimeSinceStartupAsDouble < until)
                {
                    foreach (var t in talks) t.Frame();
                    Listen();
                    if (first < 0 && Ears.Count(e => e.Heard > 0) == 8) first = Time.realtimeSinceStartupAsDouble - began;
                    yield return null;
                }
                lines.Add($"another output device ({was} -> {AudioSettings.outputSampleRate} Hz, reset {changed}): " + (first < 0 ? "nothing heard for 5 s" : $"all eight heard again after {first * 1000:0} ms"));
                if (first < 0) errors.Add("nobody is heard after the output device changed");
                Sound("eight talk on the other device");
                config.sampleRate = was;
                AudioSettings.Reset(config);
                Rate = AudioSettings.outputSampleRate;
                for (int i = 0; i < 10; i++) yield return null;
                speakers.Clear();
            }

            // The settings' voice page: a problem that Steam only tells once the microphone runs, and all off when it is shut.
            {
                Talkers();
                VoiceBoard.SetTalking(talking);
                var other = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                other.Create();
                var tabs = (IList)typeof(SettingsWindow).GetMethod("Schema", Any).Invoke(null, null);
                for (int t = 0; t < tabs.Count; t++)
                {
                    var pages = (Array)tabs[t].GetType().GetField("Pages", Any).GetValue(tabs[t]);
                    for (int p = 0; p < pages.Length; p++)
                        if ((string)pages.GetValue(p).GetType().GetField("Name", Any).GetValue(pages.GetValue(p)) == "음성 채팅")
                        {
                            typeof(SettingsWindow).GetField("tabIndex", Any).SetValue(null, t);
                            typeof(SettingsWindow).GetField("pageIndex", Any).SetValue(null, p);
                        }
                }
                int count = 0;
                var looked = new List<string>();
                for (int i = 0; i < 5; i++)
                {
                    double begin = watch.Elapsed.TotalMilliseconds;
                    count = Microphone.devices.Length;   // the list only: nothing records
                    looked.Add($"{watch.Elapsed.TotalMilliseconds - begin:0.0}");
                }
                lines.Add($"microphones listed: {count}, five looks at the list: {string.Join(" ", looked)} ms");
                RuntimePanels.CaptureTarget = other;
                try { SettingsWindow.Open(); }
                finally { RuntimePanels.CaptureTarget = null; }
                for (int i = 0; i < 90; i++) yield return null;
                if (!SettingsWindow.VoicePageOpen) errors.Add("the voice page did not open");
                var note = Note(out var meter);
                string none = Loc.T("마이크가 없어요"), blocked = Loc.T("Steam이 이 계정의 음성을 막았어요.");
                lines.Add($"voice page: note [{Shown(note)}], meter {(meter.resolvedStyle.display != DisplayStyle.None ? "shown" : "hidden")}");
                if (Shown(note) != (count == 0 ? none : "")) errors.Add("the note does not fit " + count + " microphones");
                Shot("settings_voice", other);
                int from = frames.Count;
                for (int i = 0; i < 300; i++) yield return null;
                Report("the voice page open", from, frames.Count);
                lines.Add("  its frames over 4 ms: " + string.Join(" ", Enumerable.Range(from, frames.Count - from).Where(i => frames[i].Ms > 4).Select(i => $"{i - from}:{frames[i].Ms:0.0}")));
                problem = blocked;
                for (int i = 0; i < 60; i++) yield return null;
                lines.Add($"a second after Steam refused: note [{Shown(note)}]");
                if (Shown(note) != blocked) errors.Add("the page does not say that Steam refused");
                Shot("settings_voice_refused", other);
                problem = "";
                typeof(SettingsWindow).GetProperty("VoiceEcho", Any).SetValue(null, true);
                SettingsWindow.Close();
                yield return null;
                yield return null;
                lines.Add($"shut: page open {SettingsWindow.VoicePageOpen}, my voice played back {SettingsWindow.VoiceEcho}");
                if (SettingsWindow.VoicePageOpen || SettingsWindow.VoiceEcho) errors.Add("the microphone test goes on after the window was shut");
                foreach (var device in Microphone.devices) if (Microphone.IsRecording(device)) errors.Add("a microphone records");
            }
        }

        static Label Note(out VisualElement meter)
        {
            var window = typeof(SettingsWindow).GetField("current", Any).GetValue(null);
            var root = (VisualElement)typeof(SettingsWindow).GetField("root", Any).GetValue(window);
            meter = root.Q(className: "s2-meter");
            var note = root.Q(className: "s2-mic-note");
            return note as Label ?? note.Q<Label>();
        }

        static string Shown(Label note) => note.resolvedStyle.display == DisplayStyle.None ? "" : note.text;

        static void Shot(string name, RenderTexture from = null)
        {
            var source = from ?? picture;
            var was = RenderTexture.active;
            RenderTexture.active = source;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply();
            RenderTexture.active = was;
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), copy.EncodeToPNG());
            UnityEngine.Object.Destroy(copy);
        }

        static void Finish()
        {
            Application.logMessageReceived -= OnLog;
            if (allocated.Valid) allocated.Dispose();
            foreach (var e in errors) lines.Add("ERROR " + e);
            int code = errors.Count == 0 ? 0 : 1;
            lines.Add(code == 0 ? "PASS" : "FAIL: " + errors.Count + " errors above");
            File.WriteAllLines(Path.Combine(Folder, "voice.txt"), lines);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetInt(CodeKey, code);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }
    }
}
#endif
