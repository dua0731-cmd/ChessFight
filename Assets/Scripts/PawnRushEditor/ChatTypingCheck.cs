#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using ChessFight.Game;
using ChessFight.Network;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

namespace ChessFight.PawnRush.Editor
{
    // R1166 (the user 12-24: "실제 채팅할 때 번역표 대로 채팅하는 모의 세션을 진행해주고 이 중에서 채팅을 칠 때 끊기거나 버그가 있으면
    // 고쳐"): the real chat box in Play, with no Steam. Lines of the string table in its four languages are typed into it key
    // by key while others talk; what is sent must be what was typed. Every frame's time and allocations are kept, so a
    // hitch shows with what caused it: a letter never drawn before, a line sent, a line arriving. The letters go into
    // Unity's own event queue, which UI Toolkit empties after every Update, as it does a keyboard's; the keys the game itself reads
    // (Enter, Esc, Tab) are pretended (LegacyKeys.Pretend: batch mode has no keyboard). The Korean IME cannot be driven here -
    // its half-made syllables are put into the field as the IME preview puts them.
    // Tools/Run-ChatTypingCheck.ps1 (batch Unity on the project copy). Results: Logs/ChatTypingCheck/chat.txt, *.png.
    [InitializeOnLoad]
    public static class ChatTypingCheck
    {
        const string ActiveKey = "ChatTypingCheck.Active", ExitKey = "ChatTypingCheck.Exit", CodeKey = "ChatTypingCheck.Code";
        const string Folder = "Logs/ChatTypingCheck";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        static readonly List<string> lines = new List<string>();
        static readonly List<string> errors = new List<string>();
        static double playRequestedAt, editorIdleAt;

        static ChatTypingCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        public static void RunPlayBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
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
                Debug.LogError("[ChatTypingCheck] FAIL: Editor startup did not settle before Play Mode");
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
        static double frameBegan;
        static ProfilerRecorder allocated;
        static IEnumerator script;
        static double limitAt;

        // The game's own frame from its first system to its last, without the Editor around it.
        static void Install()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var systems = loop.subSystemList.ToList();
            systems.Insert(0, new PlayerLoopSystem { type = typeof(ChatTypingCheck), updateDelegate = () => frameBegan = watch.Elapsed.TotalMilliseconds });
            systems.Add(new PlayerLoopSystem { type = typeof(ChatTypingCheck), updateDelegate = FrameEnds });
            loop.subSystemList = systems.ToArray();
            PlayerLoop.SetPlayerLoop(loop);
        }

        static void FrameEnds()
        {
            if (script == null) return;
            // The counter holds the frame before this one.
            if (frames.Count > 0) { var last = frames[frames.Count - 1]; last.Bytes = allocated.LastValue; frames[frames.Count - 1] = last; }
            frames.Add(new Frame { Ms = watch.Elapsed.TotalMilliseconds - frameBegan });
            bool more;
            try
            {
                if (EditorApplication.timeSinceStartup > limitAt) throw new Exception("the check took too long");
                more = script.MoveNext();
            }
            catch (Exception e) { errors.Add(e.ToString()); more = false; }
            if (!more) { script = null; EditorApplication.delayCall += Finish; }
        }

        static double Median(IEnumerable<double> values)
        {
            var sorted = values.OrderBy(v => v).ToArray();
            return sorted.Length == 0 ? 0 : sorted[sorted.Length / 2];
        }

        // Frames [from, to) as one line of the report.
        static void Report(string what, int from, int to, Func<int, bool> only = null)
        {
            var picked = Enumerable.Range(from, Math.Max(0, Math.Min(to, frames.Count - 1) - from)).Where(i => only == null || only(i)).Select(i => frames[i]).ToArray();
            if (picked.Length == 0) { lines.Add($"{what,-46} (no frames)"); return; }
            lines.Add($"{what,-46} {picked.Length,5} frames  ms median {Median(picked.Select(f => f.Ms)):0.00}  max {picked.Max(f => f.Ms):0.00}  over 4 ms {picked.Count(f => f.Ms > 4)}  over 16 ms {picked.Count(f => f.Ms > 16)}  bytes median {Median(picked.Select(f => (double)f.Bytes)):0}  max {picked.Max(f => f.Bytes)}");
        }

        // ---------- the chat ----------

        static ChatBox chat;
        static ChatLog log;
        static readonly List<string> sent = new List<string>();
        static double sayAgainAt;
        static RenderTexture picture;

        static TextField Field => (TextField)typeof(ChatBox).GetField("field", Any).GetValue(chat);
        static bool Typing => (bool)typeof(ChatBox).GetProperty("Typing", Any).GetValue(chat);
        static double Now => Time.realtimeSinceStartup;

        static string Say(ChatChannel channel, string typed)
        {
            sent.Add(typed);
            log.Add(channel, 1, "철벽 룩", ChatText.Clean(typed), false, true, Now);
            return "";
        }

        static void Other(string text, ChatChannel channel = ChatChannel.All) =>
            log.Add(channel, 2, "번개 폰", ChatText.Clean(text), false, false, Now);

        static readonly Action<Event> Queue = (Action<Event>)Delegate.CreateDelegate(typeof(Action<Event>), typeof(Event).GetMethod("QueueEvent", Any));

        static void Key(KeyCode code, char letter = '\0', bool up = false) =>
            Queue(new Event { type = up ? EventType.KeyUp : EventType.KeyDown, keyCode = code, character = letter });

        // As a keyboard sends it: the key, then the letter it makes; the game's own keys read it in the next frame's Update.
        static void Press(KeyCode code, char letter = '\0')
        {
            LegacyKeys.Pretend = code;
            LegacyKeys.PretendFrame = Time.frameCount + 1;
            Key(code);
            if (letter != '\0') Key(KeyCode.None, letter);
            Key(code, '\0', true);
        }

        static void Letter(char c) => Key(KeyCode.None, c);

        static void Begin()
        {
            lines.Clear(); errors.Clear(); frames.Clear(); sent.Clear();
            Directory.CreateDirectory(Folder);
            Application.logMessageReceived += OnLog;
            limitAt = EditorApplication.timeSinceStartup + 240;
            lines.Add("R1166 chat typing check: the real chat box in Play, no Steam, lines of the string table typed key by key.");
            // Settings as they come out of the box, in memory only (PlayerPrefs is shared with this PC's open Editor).
            var cache = (Dictionary<string, float>)typeof(GameSettings).GetField("cache", Any).GetValue(null);
            cache["chat"] = 1; cache["filter"] = 1; cache["chatsize"] = 1; cache["chatfrom"] = 0;
            GameSettings.Key(GameKey.Chat);
            Keys()[GameKey.Chat][0] = KeyCode.Return;
            Application.targetFrameRate = -1;
            // Nobody looks at a batch Unity, and UI Toolkit drops the keys of a window without the focus - unless a phone is
            // the keyboard (Unity Remote), which it is told here.
            typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.DefaultEventSystem").GetField("IsEditorRemoteConnected", Any)
                .SetValue(null, (Func<bool>)(() => true));
            QualitySettings.vSyncCount = 0;
            allocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            Install();
            script = Run();
        }

        static Dictionary<GameKey, KeyCode[]> Keys() => (Dictionary<GameKey, KeyCode[]>)typeof(GameSettings).GetField("keys", Any).GetValue(null);

        static void Build()
        {
            picture = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { name = "Chat" };
            picture.Create();
            RuntimePanels.CaptureTarget = picture;
            try { chat = new GameObject("Chat").AddComponent<ChatBox>(); chat.Build(); }
            finally { RuntimePanels.CaptureTarget = null; }
            log = new ChatLog();
            chat.Connect(log, c => true, Say);
            chat.FriendTarget = () => "캐슬링";
            chat.Where = ChatBox.Layout.Match;
        }

        static string[][] Table()
        {
            var all = new List<string[]>();
            foreach (var raw in File.ReadAllLines("Assets/Resources/Localization/Strings.txt"))
            {
                var line = raw.TrimStart('\uFEFF');
                if (line.Trim().Length == 0 || line[0] == '#' || line.StartsWith("@")) continue;
                all.Add(line.Split('\t').Select(StringTable.Unescape).ToArray());
            }
            all.RemoveAt(0);
            return all.ToArray();
        }

        static readonly string[] Languages4 = { "ko", "en", "zh-Hans", "ru" };

        // What the Korean IME shows on the way to each syllable: ㅎ, 하, 한.
        static IEnumerable<string> Stages(char syllable)
        {
            if (syllable < 0xAC00 || syllable > 0xD7A3) { yield return syllable.ToString(); yield break; }
            const string first = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
            int n = syllable - 0xAC00;
            yield return first[n / 588].ToString();
            if (n % 28 != 0) yield return ((char)(syllable - n % 28)).ToString();
            yield return syllable.ToString();
        }

        static IEnumerator Run()
        {
            for (int i = 0; i < 60; i++) yield return null;
            int at = frames.Count;
            for (int i = 0; i < 120; i++) yield return null;
            Report("nothing on screen", at, frames.Count);

            Build();
            for (int i = 0; i < 60; i++) yield return null;
            at = frames.Count;
            for (int i = 0; i < 120; i++) yield return null;
            Report("chat shut, nobody talks", at, frames.Count);

            // Enter opens it, and the letters of the very next frames are already the line's (a mouse button held or not:
            // the field must have the keyboard from the frame it opens in).
            Press(KeyCode.Return, '\n');
            Letter('가');
            yield return null;
            bool first = Typing;
            Letter('나');
            yield return null;
            Letter('다');
            for (int i = 0; i < 3; i++) yield return null;
            lines.Add($"opened by Enter: open {chat.IsOpen}, typing in the same frame {first}, the letters typed with it [{Field.value}]");
            if (!chat.IsOpen) { errors.Add("Enter did not open the chat"); yield break; }
            if (!first || Field.value != "가나다") errors.Add("letters typed as the chat opens are lost");
            Field.value = "";
            for (int i = 0; i < 30; i++) yield return null;
            at = frames.Count;
            for (int i = 0; i < 120; i++) yield return null;
            Report("chat open, nothing typed", at, frames.Count);

            // The box's own Update, alone.
            { string what = Alone("ChatBox.Update, open"); int f = frames.Count - 1; yield return null; yield return null; AloneBytes(what, f); }

            // Letters, one every four frames: never drawn before, then the same line again.
            var table = Table();
            for (int l = 0; l < 4; l++)
            {
                var seen = new HashSet<char>();
                var text = new string(table.Where((row, i) => i % 61 == 7 && row.Length > l).SelectMany(row => row[l]).Where(c => !char.IsControl(c) && !char.IsWhiteSpace(c)).Distinct().Take(60).ToArray());
                foreach (var pass in new[] { "new", "seen" })
                {
                    int from = frames.Count;
                    foreach (char c in text)
                    {
                        Letter(c);
                        for (int i = 0; i < 4; i++) yield return null;
                    }
                    Report($"typing {Languages4[l]}, {pass} letters", from, frames.Count);
                    if (Field.value != text) errors.Add($"typed [{text}] but the field holds [{Field.value}]");
                    Field.value = "";
                    for (int i = 0; i < 4; i++) yield return null;
                }
            }
            // Korean as the IME shows it, half-made syllables too.
            {
                string text = table[100][0].Length > 12 ? table[100][0] : table[101][0];
                text = new string(string.Concat(table.Where((row, i) => i % 37 == 11).Select(row => row[0])).Where(c => c >= 0xAC00 && c <= 0xD7A3).Distinct().Take(60).ToArray());
                foreach (var pass in new[] { "new", "seen" })
                {
                    int from = frames.Count;
                    string whole = "";
                    foreach (char c in text)
                    {
                        foreach (var stage in Stages(c)) { Field.value = whole + stage; for (int i = 0; i < 3; i++) yield return null; }
                        whole += c;
                    }
                    Report($"typing ko as the IME shows it, {pass}", from, frames.Count);
                    Field.value = "";
                    for (int i = 0; i < 4; i++) yield return null;
                }
            }
            Shot("open");

            // Sending: the frames after Enter (the field is made anew, the line drawn).
            {
                var after = new HashSet<int>();
                int from = frames.Count;
                for (int n = 0; n < 12; n++)
                {
                    if (!chat.IsOpen) { Press(KeyCode.Return, '\n'); for (int i = 0; i < 6; i++) yield return null; }
                    foreach (char c in "가자") { Letter(c); yield return null; yield return null; }
                    Press(KeyCode.Return, '\n');
                    int press = frames.Count;
                    for (int i = 0; i < 14; i++) { after.Add(press + i); yield return null; }
                }
                Report("the 14 frames after Enter sends a line", from, frames.Count, after.Contains);
                if (sent.Count != 12 || sent.Any(s => s != "가자")) errors.Add("12 lines of [가자] typed, sent: " + string.Join("|", sent));
                sent.Clear();
            }

            // Lines arriving, shut and open.
            for (int openNow = 0; openNow < 2; openNow++)
            {
                if (openNow == 1) { Press(KeyCode.Return, '\n'); for (int i = 0; i < 20; i++) yield return null; }
                foreach (var pass in new[] { "new", "seen" })
                {
                    int from = frames.Count;
                    var after = new HashSet<int>();
                    for (int n = 0; n < 24; n++)
                    {
                        Other(table[(200 + n * 29 + openNow * 700) % table.Length][n % 4], openNow == 1 ? ChatChannel.Team : ChatChannel.All);
                        for (int i = 0; i < 8; i++) { if (i < 2) after.Add(frames.Count + i); yield return null; }
                    }
                    Report($"a line arrives, {(openNow == 1 ? "open" : "shut")}, {pass} lines", from, frames.Count, after.Contains);
                    Shot((openNow == 1 ? "arrived_open_" : "arrived_shut_") + pass);
                }
            }
            { string what = Alone("ChatBox.Update, open, 24 lines"); int f = frames.Count - 1; yield return null; yield return null; AloneBytes(what, f); }

            // Shut and opened again on a full panel.
            {
                var opened = new HashSet<int>();
                var closed = new HashSet<int>();
                int from = frames.Count;
                for (int n = 0; n < 8; n++)
                {
                    Press(KeyCode.Escape);
                    for (int i = 0; i < 8; i++) { if (i < 2) closed.Add(frames.Count + i); yield return null; }
                    if (n % 2 == 1) Other(table[(30 + n * 57) % table.Length][0], ChatChannel.Team);
                    for (int i = 0; i < 4; i++) yield return null;
                    Press(KeyCode.Return, '\n');
                    for (int i = 0; i < 8; i++) { if (i < 2) opened.Add(frames.Count + i); yield return null; }
                }
                Report("the chat opens on 8 lines", from, frames.Count, opened.Contains);
                Report("the chat shuts", from, frames.Count, closed.Contains);
            }
            Press(KeyCode.Escape);
            for (int i = 0; i < 10; i++) yield return null;
            if (chat.IsOpen) errors.Add("Esc did not shut the chat");
            { string what = Alone("ChatBox.Update, shut"); int f = frames.Count - 1; yield return null; yield return null; AloneBytes(what, f); }

            // A match among Koreans: every line in one language.
            foreach (var pass in new[] { "new", "seen" })
            {
                int from = frames.Count;
                var after = new HashSet<int>();
                for (int n = 0; n < 24; n++)
                {
                    Other(table[(905 + n * 23) % table.Length][0]);
                    for (int i = 0; i < 8; i++) { if (i < 2) after.Add(frames.Count + i); yield return null; }
                }
                Report($"a line arrives, shut, Korean only, {pass}", from, frames.Count, after.Contains);
            }
            Shot("arrived_shut_korean");

            // Where a slow frame's time goes: the same again under the profiler, the slowest frames taken apart.
            {
                ProfilerDriver.ClearAllFrames();
                ProfilerDriver.profileEditor = false;
                ProfilerDriver.enabled = true;
                for (int n = 0; n < 16; n++)
                {
                    Other(table[(211 + n * 31) % table.Length][n % 4]);
                    for (int i = 0; i < 6; i++) yield return null;
                }
                ProfilerDriver.enabled = false;
                yield return null;
                TakeApart("a line arrives, shut", 1);
            }

            // The talk: lines of the table typed as people type them, while the others talk.
            {
                sent.Clear();
                var typed = new List<string>();
                int from = frames.Count, spoke = 0;
                var script = new List<string>();
                for (int i = 0; i < table.Length; i += 41) script.Add(table[i][(i / 41) % 4]);
                script.AddRange(new[] { "<color=#ff0000>빨강</color> <size=200>크게</size>", "{0} {1} {{0}}", "\\n \\t \\\\", "CFC1|a|가짜", new string('가', 100), "gg", "ㅋㅋㅋㅋ", "100% :) ^^;;" });
                foreach (var raw in script)
                {
                    // A line break cannot be typed: Enter sends.
                    string line = new string(raw.Where(c => c != '\n' && c != '\t').ToArray());
                    Press(KeyCode.Return, '\n');
                    yield return null;
                    for (int i = 0; i < line.Length; i++)
                    {
                        Letter(line[i]);
                        if (i % 3 == 2) { if (++spoke % 5 == 0) Other(table[spoke % table.Length][spoke % 4], (ChatChannel)(spoke % 3)); yield return null; }
                    }
                    Press(KeyCode.Return, '\n');
                    typed.Add(line.Length > ChatText.MaxLength ? line.Substring(0, ChatText.MaxLength) : line);
                    for (int i = 0; i < 6; i++) yield return null;
                }
                Report("the talk: lines typed while others talk", from, frames.Count);
                int wrong = 0;
                for (int i = 0; i < Math.Max(typed.Count, sent.Count); i++)
                {
                    string a = i < typed.Count ? typed[i] : "(nothing)", b = i < sent.Count ? sent[i] : "(nothing)";
                    if (a == b) continue;
                    if (++wrong <= 5) errors.Add($"line {i + 1}: typed [{a}], sent [{b}]");
                }
                lines.Add($"the talk: {typed.Count} lines typed, {sent.Count} sent, {wrong} not as typed");
            }

            // A letter as the chat key (settings → 조작): the letter must not land in the line.
            {
                Keys()[GameKey.Chat][0] = KeyCode.T;
                for (int i = 0; i < 4; i++) yield return null;
                Press(KeyCode.T, 't');
                for (int i = 0; i < 6; i++) yield return null;
                lines.Add($"chat key T: open {chat.IsOpen}, the field holds [{Field.value}]");
                if (Field.value != "") errors.Add($"the key that opened the chat was typed into it: [{Field.value}]");
                Press(KeyCode.Escape);
                for (int i = 0; i < 6; i++) yield return null;
                Keys()[GameKey.Chat][0] = KeyCode.Return;
            }

            // R1234 (12-30, the user: Enter opens the chat in the lobby, a room and a match alike; Esc shuts the chat first, and only the
            // next Esc is the settings' or the menu's: they wait while ChatBox.KeysHeld).
            string foldKey = (string)typeof(ChatBox).GetField("FoldKey", Any).GetValue(null);
            int foldSaved = PlayerPrefs.GetInt(foldKey, 0);   // shared with this PC's open Editor: put back below
            foreach (var where in new[] { ChatBox.Layout.Lobby, ChatBox.Layout.Room, ChatBox.Layout.Match })
            {
                ChatBox.LobbyShows = () => true;
                chat.Where = where;
                for (int i = 0; i < 6; i++) yield return null;
                if (chat.IsOpen || ChatBox.KeysHeld) errors.Add($"{where}: open before any key");
                Press(KeyCode.Return, '\n');
                yield return null;
                bool opened = chat.IsOpen, held = ChatBox.KeysHeld;
                for (int i = 0; i < 6; i++) yield return null;
                Letter('가');
                for (int i = 0; i < 3; i++) yield return null;
                bool kept = chat.IsOpen && Field.value == "가";
                Press(KeyCode.Escape);
                yield return null;
                bool shut = !chat.IsOpen, spent = ChatBox.KeysHeld;
                for (int i = 0; i < 6; i++) yield return null;
                bool stays = !chat.IsOpen, free = !ChatBox.KeysHeld;
                lines.Add($"{where}: Enter opens it {opened} and has the keys {held}, a letter lands {kept}; Esc shuts it {shut}, that Esc is nobody else's {spent}, it stays shut {stays}, the next Esc is free {free}");
                if (!(opened && held && kept && shut && spent && stays && free)) errors.Add($"{where}: Enter or Esc is not the chat's first");
                // 12-30: where the chat stands all the time that Esc folded it, and one that is out goes in without typing in it.
                {
                    var stood = typeof(ChatBox).GetProperty("Folded", Any);
                    bool docked = where != ChatBox.Layout.Match;
                    bool went = (bool)stood.GetValue(chat);
                    typeof(ChatBox).GetMethod("Fold", Any).Invoke(chat, new object[] { false, false });
                    for (int i = 0; i < 4; i++) yield return null;
                    bool put = ChatBox.PutAway(), again = ChatBox.PutAway();
                    lines.Add($"{where}: Esc folds it {went}; out and idle it is put away {put}, and only once {!again}");
                    if (went != docked || put != docked || again) errors.Add($"{where}: the chat that is out does not go in first");
                }
                if (where != ChatBox.Layout.Lobby) continue;
                // Folded up: Enter opens it out.
                var folded = typeof(ChatBox).GetField("folded", Any);
                bool was = (bool)folded.GetValue(chat);
                folded.SetValue(chat, true);
                for (int i = 0; i < 4; i++) yield return null;
                Press(KeyCode.Return, '\n');
                for (int i = 0; i < 6; i++) yield return null;
                if (!chat.IsOpen || (bool)folded.GetValue(chat)) errors.Add("folded up in the lobby, Enter did not open it");
                Press(KeyCode.Escape);
                for (int i = 0; i < 6; i++) yield return null;
                typeof(ChatBox).GetMethod("Fold", Any).Invoke(chat, new object[] { was, false });
            }
            PlayerPrefs.SetInt(foldKey, foldSaved);
            ChatBox.LobbyShows = null;
            chat.Where = ChatBox.Layout.Match;
            for (int i = 0; i < 4; i++) yield return null;

            // In a match with its own Esc menu: the first Esc shuts the chat, the second opens the menu.
            {
                var host = new GameObject("Menu");
                GameMenu.Use(host, () => { }, true);
                yield return null;
                Press(KeyCode.Return, '\n');
                for (int i = 0; i < 6; i++) yield return null;
                bool typing = chat.IsOpen;
                Press(KeyCode.Escape);
                for (int i = 0; i < 6; i++) yield return null;
                bool alone = !chat.IsOpen && !GameMenu.IsOpen;
                Press(KeyCode.Escape);
                for (int i = 0; i < 6; i++) yield return null;
                bool menu = GameMenu.IsOpen;
                lines.Add($"Match, with its menu: typing {typing}, the first Esc shuts the chat alone {alone}, the second opens the menu {menu}");
                if (!(typing && alone && menu)) errors.Add("Match: Esc is not the chat's first, then the menu's");
                GameMenu.Close();
                UnityEngine.Object.Destroy(host);
                for (int i = 0; i < 4; i++) yield return null;
            }

            // The friend 1:1 window of the lobby: lines arriving in it.
            {
                var other = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
                other.Create();
                RuntimePanels.CaptureTarget = other;
                FriendChatWindow window;
                try { window = new GameObject("Friend chat").AddComponent<FriendChatWindow>(); window.Build(); }
                finally { RuntimePanels.CaptureTarget = null; }
                var book = new FriendChatBook();
                window.Connect(book, _ => "캐슬링", _ => "", (_, __) => "", _ => FriendPresence.InGame);
                window.Open(12);
                for (int i = 0; i < 20; i++) yield return null;
                foreach (var pass in new[] { "new", "seen" })
                {
                    int from = frames.Count;
                    var after = new HashSet<int>();
                    for (int n = 0; n < 20; n++)
                    {
                        book.Add(12, n % 3 == 0, table[(1100 + n * 19) % table.Length][0], Now);
                        for (int i = 0; i < 8; i++) { if (i < 2) after.Add(frames.Count + i); yield return null; }
                    }
                    Report($"friend window, a line arrives, {pass}", from, frames.Count, after.Contains);
                }
                foreach (var name in new[] { "placeholder", "hint" })
                {
                    var label = (Label)typeof(FriendChatWindow).GetField(name, Any).GetValue(window);
                    if (label.enableRichText || label.parseEscapeSequences) errors.Add("fc-" + name + " reads markup (a friend's name)");
                }
                Shot("friend_window", other);
                // R1234: open in the lobby, Enter is its own.
                ChatBox.LobbyShows = () => true;
                chat.Where = ChatBox.Layout.Lobby;
                for (int i = 0; i < 4; i++) yield return null;
                Press(KeyCode.Return, '\n');
                for (int i = 0; i < 3; i++) yield return null;
                if (chat.IsOpen) errors.Add("the friend window open, Enter opened the lobby's chat too");
                ChatBox.LobbyShows = null;
                chat.Where = ChatBox.Layout.Match;
                window.Close();
            }

            var chatFont = RuntimePanels.ChatFont;
            lines.Add(chatFont == null ? "chat font: none" : $"chat font: {chatFont.faceInfo.familyName} {chatFont.faceInfo.pointSize} points, {chatFont.atlasTextureCount} page(s) of {chatFont.atlasWidth}, {chatFont.characterTable.Count} letters"
                + (chatFont.fallbackFontAssetTable == null ? "" : string.Concat(chatFont.fallbackFontAssetTable.Select(f => $"; behind it {f.faceInfo.familyName}, {f.atlasTextureCount} page(s), {f.characterTable.Count} letters"))));
            if (chatFont == null || chatFont.atlasWidth < 2048) errors.Add("the chat font was not made with its large page");

            // Marks in what is typed and in a friend's name are never read as markup.
            foreach (var name in new[] { "placeholder", "hint" })
            {
                var label = (Label)typeof(ChatBox).GetField(name, Any).GetValue(chat);
                if (label.enableRichText || label.parseEscapeSequences) errors.Add("chat-" + name + " reads markup (a friend's name, a mistyped command)");
            }
        }

        // The slowest profiled frames of the game's loop, and what took over half a millisecond in them.
        static void TakeApart(string what, int count)
        {
            var slow = new List<KeyValuePair<float, int>>();
            for (int f = ProfilerDriver.firstFrameIndex; f >= 0 && f <= ProfilerDriver.lastFrameIndex; f++)
                using (var view = View(f))
                    if (view != null && view.valid) slow.Add(new KeyValuePair<float, int>(Total(view, Loop(view)), f));
            foreach (var pair in slow.OrderByDescending(p => p.Key).Take(count))
                using (var view = View(pair.Value))
                {
                    lines.Add($"{what}, a slow frame under the profiler: {pair.Key:0.0} ms");
                    Tree(view, Loop(view), 1);
                }
        }

        static HierarchyFrameDataView View(int frame) => ProfilerDriver.GetHierarchyFrameDataView(frame, 0,
            HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false);

        static float Total(HierarchyFrameDataView view, int item) => item < 0 ? 0 : view.GetItemColumnDataAsFloat(item, HierarchyFrameDataView.columnTotalTime);

        static int Loop(HierarchyFrameDataView view)
        {
            var children = new List<int>();
            view.GetItemChildren(view.GetRootItemID(), children);
            foreach (int c in children) if (view.GetItemName(c) == "PlayerLoop") return c;
            return -1;
        }

        static void Tree(HierarchyFrameDataView view, int item, int depth)
        {
            if (item < 0 || depth > 14) return;
            var children = new List<int>();
            view.GetItemChildren(item, children);
            foreach (int c in children)
            {
                float ms = Total(view, c);
                if (ms < .5f) continue;
                lines.Add(new string(' ', depth * 2) + $"{ms:0.00} ms  self {view.GetItemColumnDataAsFloat(c, HierarchyFrameDataView.columnSelfTime):0.00}  x{view.GetItemColumnData(c, HierarchyFrameDataView.columnCalls)}  {view.GetItemColumnData(c, HierarchyFrameDataView.columnGcMemory)}  {view.GetItemName(c)}");
                Tree(view, c, depth + 1);
            }
        }

        // The box's own Update, called 2000 times in one frame: its time and what it allocates.
        static string Alone(string what)
        {
            var update = (Action)Delegate.CreateDelegate(typeof(Action), chat, typeof(ChatBox).GetMethod("Update", Any));
            const int times = 2000;
            for (int i = 0; i < 50; i++) update();
            double from = watch.Elapsed.TotalMilliseconds;
            for (int i = 0; i < times; i++) update();
            double ms = watch.Elapsed.TotalMilliseconds - from;
            return $"{what,-46} {ms / times * 1000:0.0} us";
        }

        static void AloneBytes(string what, int frame) => lines.Add($"{what}, {frames[frame].Bytes / 2050.0:0} bytes a call");

        static void Shot(string name, RenderTexture from = null)
        {
            var picture = from ?? ChatTypingCheck.picture;
            var was = RenderTexture.active;
            RenderTexture.active = picture;
            var copy = new Texture2D(picture.width, picture.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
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
            File.WriteAllLines(Path.Combine(Folder, "chat.txt"), lines);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetInt(CodeKey, code);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }
    }
}
#endif
