using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // The actions the player can bind (settings → 조작 → 키 설정), two keys each. Sheet opens the
    // match's player list (R131; it was the unused "Score" on ` until then), Talk is push to talk.
    // R786: Skill2 (Q) and Respawn (R) are gone - nothing in either mode read them, and as hidden bindings they would
    // still have swapped keys with the shown ones. Saved keys go by name (key.<action>.<slot>), so the order is free.
    // Unstuck (R, R786) is held to go back when the match says the pawn is stuck (SteamPawnRushLink.Unstuck, StuckWatch);
    // a new name, so a key once swapped onto the old Respawn does not come back with it.
    // Tease (12-05, the tease loop's 메롱, C; PawnRushTease.KeyPressed): a short picture over the head in a Pawn Rush round.
    public enum GameKey { Forward, Back, Left, Right, Jump, Sprint, Shove, Grab, Skill, Use, Unstuck, Chat, Sheet, Talk, Tease, Spray, YardRide }

    // What the settings window (R64, laid out again in R77) changes, kept on this
    // PC in PlayerPrefs and read by whoever it concerns: the movement code asks
    // for the bound keys, the cameras for the mouse, field of view, distance and
    // shake, the chat for its switches, the match HUD for the ping line,
    // ScreenOverlay for brightness and the frame counter.
    //
    // Every value lives under an id ("master", "fov", ...); the typed properties
    // below are the ones the game reads. R786: the window has no line any more for
    // a feature the game lacks (the "준비 중" lines of R674 are gone); such a value
    // saved before stays in PlayerPrefs, unread.
    //
    // The display settings are applied at start only once the player has changed
    // them, so a PC that never opens the window keeps the project's defaults.
    public static class GameSettings
    {
        const string Prefix = "cf.s2.";

        // Bumped on every change, for views that redraw only when it moves.
        public static int Version { get; private set; }
        public static event Action Changed;

        static readonly Dictionary<string, float> cache = new Dictionary<string, float>();

        // ---------- the store ----------

        public static bool Has(string id) => cache.ContainsKey(id) || PlayerPrefs.HasKey(Prefix + id);

        public static float Float(string id, float fallback)
        {
            if (cache.TryGetValue(id, out var v)) return v;
            v = PlayerPrefs.HasKey(Prefix + id) ? PlayerPrefs.GetFloat(Prefix + id, fallback) : fallback;
            cache[id] = v;
            return v;
        }

        public static int Int(string id, int fallback) => Mathf.RoundToInt(Float(id, fallback));
        public static bool Bool(string id, bool fallback) => Int(id, fallback ? 1 : 0) != 0;

        public static void SetFloat(string id, float v)
        {
            cache[id] = v;
            PlayerPrefs.SetFloat(Prefix + id, v);
            Saved();
        }

        // What the game learned by itself: nothing on the screen changes with it, so nobody is told (Unity writes it when the
        // game ends).
        static void Keep(string id, float v)
        {
            cache[id] = v;
            PlayerPrefs.SetFloat(Prefix + id, v);
        }

        public static void SetInt(string id, int v) => SetFloat(id, v);
        public static void SetBool(string id, bool v) => SetFloat(id, v ? 1 : 0);

        public static void Forget(string id)
        {
            cache.Remove(id);
            PlayerPrefs.DeleteKey(Prefix + id);
            Saved();
        }

        static void Saved()
        {
            Version++;
            PlayerPrefs.Save();
            AudioListener.volume = Master;
            StreamerMode.Set(HideNames, HideCodes);
            try { Changed?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ---------- what the game reads ----------

        public static float Master => Float("master", 1f);
        public static float Music => Float("music", .7f);
        public static float Effects => Float("sfx", .8f);
        public static float UiSound => Float("ui", .6f);
        public static float Voice => Float("vc", .8f);
        public static bool MuteInBackground => Bool("bgmute", true);

        // Vertical field of view of the match camera (the ragdoll camera's own default is 60).
        // R1183: kept to the menu's own range (SettingsWindow), whatever number stands in the registry.
        public static float Fov => Math.Max(50f, Math.Min(80f, Float("fov", 60f)));
        public static float Brightness => Math.Max(.5f, Math.Min(1.5f, Float("bright", 1f)));
        // R1100: the performance line (PerfLine, drawn by ScreenOverlay), each item on its own switch. 핑 표시 is off by default
        // now: it was on while only a placeholder scene's status line read it, and the line must stay away from anyone
        // who did not ask for it. 패킷 손실 표시 is new.
        public static bool ShowFps => Bool("showfps", false);
        public static bool ShowPing => Bool("showping", false);
        public static bool ShowLoss => Bool("showloss", false);

        public static float MouseScale => Float("sens", 1f);
        public static bool InvertY => Bool("invert", false);
        // 0: hold to sprint, 1: press once to sprint until stopping.
        public static bool SprintToggle => Int("sprintmode", 0) == 1;

        public static float CameraDistance => Float("camdist", 3.6f);
        public static bool ReduceShake => Bool("reduceshake", false);
        public static bool ReduceFlash => Bool("reduceflash", false);
        // R786 (접근성 → 번쩍임 줄이기, which reached only the lobby buttons' sparks before): bright flashes are drawn at
        // this share - the skills' and the swords' flash and lens streak, their moment lights, the mini-games' light
        // flashes, the matching screens' and the result screen's white flash, and the buttons.
        public static float FlashScale => ReduceFlash ? .3f : 1f;
        // Camera shake is multiplied by this (settings → 게임플레이 → 카메라 흔들림, and 접근성).
        public static float ShakeScale => ReduceShake ? 0f : Mathf.Clamp01(Float("shake", 100f) / 100f);
        // The sprint's field-of-view kick.
        public static float SprintFovScale => !ReduceShake && Bool("sprintfov", true) ? 1f : 0f;

        // Voice chat (R131, SteamVoice): on at all, which channels to join by themselves, push to talk
        // (else voice activated, from the level VoiceThreshold on the meter's 0..1 scale), and the
        // microphone's gain (the listeners apply it: Steam has none).
        public static bool VoiceOn => Bool("vcon", true);
        public static bool VoicePartyAuto => Bool("vcparty", true);
        public static bool VoiceTeamAuto => Bool("vcteam", true);
        public static bool PushToTalk => Int("vcmode", 0) == 0;
        public static float VoiceThreshold => Mathf.Clamp01(Float("vcthresh", .35f));
        public static float MicGain => Mathf.Clamp(Float("micgain", 1f), 0f, 2f);
        // R1193: a quiet or a loud microphone is brought to the loudness everybody has (MicLevel); how loud this player usually
        // comes out of it, in dB, as it was learned the last time (0: not yet).
        public static bool MicAuto => Bool("micauto", true);
        public static float MicUsual { get => Float("micusual", 0f); set => Keep("micusual", value); }
        // R1193: talking with the whole match - the others hear my piece, not me -, which voice the pieces have on this PC,
        // whether my own side comes out of their pieces too, the speech bubbles, and what "들어 보기" plays my voice as.
        public static bool VoiceAll => Bool("vcall", true);
        public static PieceVoiceKind PieceVoice => Int("vcpiece", 0) == 1 ? PieceVoiceKind.Taps : PieceVoiceKind.Feel;
        public static bool MatesAsPieces => Bool("vcmates", false);
        // How far the pieces are heard: 0 the near ones only, 1 softer from far off, 2 all alike (VoicePlayback).
        public static int PieceReach => Mathf.Clamp(Int("vcfar", 1), 0, 2);
        public static bool Bubbles => Bool("bubbles", true);
        public static bool EchoPiece => Int("vcecho", 0) == 0;
        public static PieceKind EchoKind => EchoKinds[Mathf.Clamp(Int("vcechokind", 0), 0, EchoKinds.Length - 1)];
        static readonly PieceKind[] EchoKinds = { PieceKind.Pawn, PieceKind.Knight, PieceKind.Bishop, PieceKind.Rook, PieceKind.Queen, PieceKind.King };

        // The match sheet holds the mouse (R131): the mouse buttons do nothing in the match meanwhile.
        public static bool PointerTaken { get; set; }

        public static bool ChatOn => Bool("chat", true);
        public static bool ChatFilter => Bool("filter", true);
        // 0 small, 1 normal, 2 large.
        public static int ChatSize => Mathf.Clamp(Int("chatsize", 1), 0, 2);

        // Menus drawn by RuntimePanels (the settings window keeps 1).
        public static float UiScale => Mathf.Clamp(Float("uiscale", 1f), .9f, 1.15f);

        // R674 (the settings window wired to what the game has now):
        // the match name tags (MatchNameplate): 0 always, 1 only near, 2 off; the own one off by default.
        public static int TeamNames => Mathf.Clamp(Int("names", 0), 0, 2);
        public static int EnemyNames => Mathf.Clamp(Int("enemy", 1), 0, 2);
        public static bool ShowMyName => Bool("myname", false);
        // 12-05, the tease loop (PawnRushTease.Shows): whose teases this PC's screen draws and plays - 0 everyone's, 1 my
        // team's only, 2 none but my own.
        public static int TeaseFrom => Mathf.Clamp(Int("teasefrom", 0), 0, 2);
        // The URP profile's bloom (GameLook).
        public static bool Bloom => Bool("bloom", true);
        // The match chat's backing, 0..1 (0: clear, as it was drawn before R674).
        public static float ChatBacking => Mathf.Clamp01(Float("chatalpha", 0f) / 100f);
        // Lines from others the chat shows: 0 every channel, 1 party and team, 2 party only.
        public static int ChatFrom => Mathf.Clamp(Int("chatfrom", 0), 0, 2);
        // Party invites: 0 anyone, 1 Steam friends only, 2 none (SteamSession.TakesInviteFrom).
        public static int InvitesFrom => Mathf.Clamp(Int("invites", 1), 0, 2);
        // The match-found moment is heard even with the window behind another (ScreenOverlay.MatchFound).
        public static bool ReadyDing => Bool("readyding", true);

        // R792, settings → 소셜 → 방송 → 스트리머 모드: on, it hides what the two lines under it pick (both by default) on
        // this PC's screens - Core StreamerMode, which the name sources and the codes ask.
        public static bool Streamer => Bool("streamer", false);
        public static bool HideNames => Streamer && Bool("hidename", true);
        public static bool HideCodes => Streamer && Bool("hidecode", true);

        // R792, settings → 접근성 → 색약 모드: Core ColourAid's kind (0 off, 1 적색약, 2 녹색약, 3 청색약) and its strength
        // 0..1, which GameLook's channel mixer volume applies.
        public static int ColourAidKind => Mathf.Clamp(Int("cb", 0), 0, 3);
        public static float ColourAidStrength => Mathf.Clamp01(Float("cbs", 100f) / 100f);

        // Loaded before the first scene, so the title screen already has them.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Load()
        {
            LoadKeys();
            PipelineSettings.Remember();
            AudioListener.volume = Master;
            StreamerMode.Set(HideNames, HideCodes);
            ApplyDisplay();
            ScreenOverlay.Ensure();
            SettingsBackdrop.Prewarm();
        }

        // ---------- keys ----------

        static readonly Dictionary<GameKey, KeyCode[]> Defaults = new Dictionary<GameKey, KeyCode[]>
        {
            { GameKey.Forward, new[] { KeyCode.W, KeyCode.UpArrow } },
            { GameKey.Back, new[] { KeyCode.S, KeyCode.DownArrow } },
            { GameKey.Left, new[] { KeyCode.A, KeyCode.LeftArrow } },
            { GameKey.Right, new[] { KeyCode.D, KeyCode.RightArrow } },
            { GameKey.Jump, new[] { KeyCode.Space, KeyCode.None } },
            { GameKey.Sprint, new[] { KeyCode.LeftShift, KeyCode.None } },
            { GameKey.Shove, new[] { KeyCode.Mouse0, KeyCode.None } },
            { GameKey.Grab, new[] { KeyCode.Mouse1, KeyCode.None } },
            { GameKey.Skill, new[] { KeyCode.E, KeyCode.None } },
            { GameKey.Use, new[] { KeyCode.F, KeyCode.None } },
            { GameKey.Unstuck, new[] { KeyCode.R, KeyCode.None } },
            { GameKey.Chat, new[] { KeyCode.Return, KeyCode.None } },
            { GameKey.Sheet, new[] { KeyCode.Tab, KeyCode.None } },
            { GameKey.Talk, new[] { KeyCode.V, KeyCode.None } },
            // 12-05: C is free in a Pawn Rush round (only the F4 free camera flies down on it, and that camera takes the
            // pawn's keys away; the emote stages and the skill test bed read it in their own scenes).
            { GameKey.Tease, new[] { KeyCode.C, KeyCode.None } },
            { GameKey.Spray, new[] { KeyCode.G, KeyCode.None } },
            { GameKey.YardRide, new[] { KeyCode.B, KeyCode.None } },
        };
        static readonly Dictionary<GameKey, KeyCode[]> keys = new Dictionary<GameKey, KeyCode[]>();

        static void LoadKeys()
        {
            foreach (var pair in Defaults)
            {
                var slots = new KeyCode[2];
                for (int s = 0; s < 2; s++)
                {
                    int code = Int($"key.{pair.Key}.{s}", (int)pair.Value[s]);
                    slots[s] = Enum.IsDefined(typeof(KeyCode), code) ? (KeyCode)code : pair.Value[s];
                }
                keys[pair.Key] = slots;
            }
        }

        public static KeyCode Key(GameKey key, int slot = 0)
        {
            if (keys.Count == 0) LoadKeys();
            return keys[key][slot];
        }

        // A key already used elsewhere moves to where this one was, so no two
        // places share it. KeyCode.None clears the slot.
        public static void SetKey(GameKey key, int slot, KeyCode code)
        {
            if (keys.Count == 0) LoadKeys();
            var old = keys[key][slot];
            if (code != KeyCode.None)
                foreach (var pair in keys)
                    for (int s = 0; s < 2; s++)
                        if (pair.Value[s] == code && !(pair.Key == key && s == slot))
                        {
                            pair.Value[s] = old;
                            cache[$"key.{pair.Key}.{s}"] = (int)old;
                            PlayerPrefs.SetFloat($"{Prefix}key.{pair.Key}.{s}", (int)old);
                        }
            keys[key][slot] = code;
            SetInt($"key.{key}.{slot}", (int)code);
        }

        public static void ResetKeys(IEnumerable<GameKey> which)
        {
            if (keys.Count == 0) LoadKeys();
            foreach (var key in which)
                for (int s = 0; s < 2; s++)
                {
                    keys[key][s] = Defaults[key][s];
                    cache[$"key.{key}.{s}"] = (int)Defaults[key][s];
                    PlayerPrefs.SetFloat($"{Prefix}key.{key}.{s}", (int)Defaults[key][s]);
                }
            Saved();
        }

        public static bool Held(GameKey key) => Get(Key(key, 0), false) || Get(Key(key, 1), false);
        public static bool Pressed(GameKey key) => Get(Key(key, 0), true) || Get(Key(key, 1), true);

        // R1168: the talk key. Also while the match sheet or the Esc menu has the mouse (PointerTaken): the left and the
        // right button are theirs then, but a side button someone talks with went dead in the middle of the word.
        public static bool TalkHeld => Talks(Key(GameKey.Talk, 0)) || Talks(Key(GameKey.Talk, 1));

        static bool Talks(KeyCode code)
        {
            if (code < KeyCode.Mouse2 || code > KeyCode.Mouse6) return Get(code, false);
            try { return Input.GetKey(code); }
            catch (InvalidOperationException) { return false; }
        }

        static bool Get(KeyCode code, bool down)
        {
            if (code == KeyCode.None) return false;
            if (PointerTaken && code >= KeyCode.Mouse0 && code <= KeyCode.Mouse6) return false;
#if UNITY_EDITOR
            // R1166: a key a check presses (LegacyKeys.Pretend; ChatTypingCheck).
            if (down && code == LegacyKeys.Pretend && Time.frameCount == LegacyKeys.PretendFrame) return true;
#endif
            try { return down ? Input.GetKeyDown(code) : Input.GetKey(code); }
            catch (InvalidOperationException) { return false; }
        }

        // The movement keys as a stick: x right, y forward.
        public static Vector2 Move =>
            new Vector2((Held(GameKey.Right) ? 1 : 0) - (Held(GameKey.Left) ? 1 : 0),
                        (Held(GameKey.Forward) ? 1 : 0) - (Held(GameKey.Back) ? 1 : 0));

        static bool sprintLatched;
        static int sprintFrame = -1;

        // Sprinting this frame: the key held, or, in toggle mode, latched by a
        // press until the player stops moving or presses it again.
        public static bool Sprint
        {
            get
            {
                if (!SprintToggle) return Held(GameKey.Sprint);
                if (sprintFrame != Time.frameCount)
                {
                    sprintFrame = Time.frameCount;
                    if (Pressed(GameKey.Sprint)) sprintLatched = !sprintLatched;
                    if (Move == Vector2.zero) sprintLatched = false;
                }
                return sprintLatched;
            }
        }

        // The mouse this frame with the sensitivity applied; LookY is positive
        // for "look up" (inverted when the player asked for it).
        public static float LookX => Axis("Mouse X") * MouseScale;
        public static float LookY => Axis("Mouse Y") * MouseScale * (InvertY ? -1f : 1f);

        static float Axis(string name)
        {
            try { return Input.GetAxisRaw(name); }
            catch (Exception) { return 0f; }
        }

        public static string KeyName(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.None: return "—";
                case KeyCode.Mouse0: return Loc.T("좌클릭");
                case KeyCode.Mouse1: return Loc.T("우클릭");
                case KeyCode.Mouse2: return Loc.T("휠 클릭");
                case KeyCode.Mouse3: return Loc.T("마우스 4");
                case KeyCode.Mouse4: return Loc.T("마우스 5");
                case KeyCode.Space: return "Space";
                case KeyCode.LeftShift: return Loc.T("왼쪽 Shift");
                case KeyCode.RightShift: return Loc.T("오른쪽 Shift");
                case KeyCode.LeftControl: return Loc.T("왼쪽 Ctrl");
                case KeyCode.RightControl: return Loc.T("오른쪽 Ctrl");
                case KeyCode.LeftAlt: return Loc.T("왼쪽 Alt");
                case KeyCode.RightAlt: return Loc.T("오른쪽 Alt");
                case KeyCode.Return: return "Enter";
                case KeyCode.UpArrow: return "↑";
                case KeyCode.DownArrow: return "↓";
                case KeyCode.LeftArrow: return "←";
                case KeyCode.RightArrow: return "→";
                case KeyCode.BackQuote: return "`";
            }
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9) return ((int)(key - KeyCode.Alpha0)).ToString();
            if (key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9) return Loc.F("숫자판 {0}", (int)(key - KeyCode.Keypad0));
            return key.ToString();
        }

        // R674: the bound key as the HUD's small key squares write it ("F", "Shift", "좌클릭"): the first slot,
        // else the second, "—" when both are empty.
        public static string KeyCap(GameKey action)
        {
            var key = Key(action, 0);
            if (key == KeyCode.None) key = Key(action, 1);
            switch (key)
            {
                case KeyCode.LeftShift: case KeyCode.RightShift: return "Shift";
                case KeyCode.LeftControl: case KeyCode.RightControl: return "Ctrl";
                case KeyCode.LeftAlt: case KeyCode.RightAlt: return "Alt";
                case KeyCode.Mouse2: return Loc.T("휠");
                case KeyCode.Mouse3: return "M4";
                case KeyCode.Mouse4: return "M5";
            }
            if (key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9) return "N" + (int)(key - KeyCode.Keypad0);
            return KeyName(key);
        }

        // ---------- chat filter ----------

        // The swear mask (settings → 채팅 → 욕설 가리기). R1024: the list and the matching moved to Core ChatFilter, which
        // also sees through digits and symbols slipped between the letters ("시1발") - the 12-07 build test.
        public static string Filter(string text) => !ChatFilter || string.IsNullOrEmpty(text) ? text : ChessFight.Network.ChatFilter.Mask(text);

        // ---------- display ----------

        static readonly FullScreenMode[] Modes = { FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };
        public static readonly string[] ModeNames = { "전체 화면", "테두리 없는 창", "창 모드" };
        public static readonly int[] FrameLimits = { 30, 60, 120, 144, 240, 0 };
        public static readonly string[] FrameNames = { "30", "60", "120", "144", "240", "제한 없음" };

        public static int ScreenModeIndex
        {
            get
            {
                var mode = Has("mode") ? Modes[Mathf.Clamp(Int("mode", 1), 0, 2)] : Screen.fullScreenMode;
                if (mode == FullScreenMode.MaximizedWindow) mode = FullScreenMode.Windowed;
                return Mathf.Max(0, Array.IndexOf(Modes, mode));
            }
        }

        public static void SetScreenMode(int index)
        {
            index = Mathf.Clamp(index, 0, Modes.Length - 1);
            SetInt("mode", index);
            var size = CurrentSize;
            Screen.SetResolution(size.x, size.y, Modes[index]);
        }

        // R1099, the sizes worth offering (user 12-15: the monitor's whole mode list, 640 × 480 to 1280 × 600, was
        // unreadable). Like games today: the monitor's own size, marked 권장, and the OtherSizes biggest standard sizes
        // under it in the monitor's own shape (16:9, 16:10, 21:9, 32:9 ...), 1280 wide and up, biggest first - in every
        // screen mode (user 12-15, after a version with the monitor's size alone in full screen: "권장 아닐 때도 한
        // 3개 정도 다른 해상도 3개 정도 고를 수 있게 해줘"). 1920 × 1080: 1600 × 900 · 1366 × 768 · 1280 × 720.
        const int OtherSizes = 3;
        static readonly Vector2Int[] StandardSizes =
        {
            // 16:9
            new Vector2Int(1280, 720), new Vector2Int(1366, 768), new Vector2Int(1600, 900), new Vector2Int(1920, 1080),
            new Vector2Int(2560, 1440), new Vector2Int(3200, 1800), new Vector2Int(3840, 2160),
            // 16:10
            new Vector2Int(1280, 800), new Vector2Int(1440, 900), new Vector2Int(1680, 1050), new Vector2Int(1920, 1200),
            new Vector2Int(2560, 1600), new Vector2Int(2880, 1800), new Vector2Int(3840, 2400),
            // 21:9
            new Vector2Int(2560, 1080), new Vector2Int(3440, 1440), new Vector2Int(3840, 1600), new Vector2Int(5120, 2160),
            // 32:9
            new Vector2Int(3840, 1080), new Vector2Int(5120, 1440),
            // 4:3 · 5:4 (shown only on such a monitor)
            new Vector2Int(1280, 960), new Vector2Int(1600, 1200), new Vector2Int(1280, 1024),
        };

        // The monitor's own size: the biggest mode it offers (Screen.currentResolution is the game's own mode in
        // exclusive full screen, not the monitor's).
        public static Vector2Int NativeSize
        {
            get
            {
                var best = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
                foreach (var r in Screen.resolutions)
                    if ((long)r.width * r.height > (long)best.x * best.y) best = new Vector2Int(r.width, r.height);
                return best;
            }
        }

        static bool SameShape(Vector2Int a, Vector2Int b) =>
            a.y > 0 && b.y > 0 && Mathf.Abs((float)a.x / a.y - (float)b.x / b.y) < 0.03f;

        public static bool Windowed => ScreenModeIndex == 2;

        // What the 해상도 list offers: the monitor's size and OtherSizes under it, and the size picked last if it is
        // none of those (one kept from an older build).
        public static List<Vector2Int> Sizes
        {
            get
            {
                var list = StandardList();
                if (Has("width"))
                {
                    var saved = SavedSize;
                    if (!list.Contains(saved)) list.Add(saved);
                }
                list.Sort((a, b) => a.x != b.x ? b.x.CompareTo(a.x) : b.y.CompareTo(a.y));
                return list;
            }
        }

        static List<Vector2Int> StandardList()
        {
            var native = NativeSize;
            // 전체 화면 (exclusive) takes only a mode the monitor offers; a borderless or framed window any size.
            var offered = new HashSet<Vector2Int>();
            if (ScreenModeIndex == 0) foreach (var r in Screen.resolutions) offered.Add(new Vector2Int(r.width, r.height));
            bool Fits(Vector2Int s) => s.x <= native.x && s.y <= native.y && s != native
                                       && (offered.Count == 0 || offered.Contains(s));
            var under = new List<Vector2Int>();
            foreach (var s in StandardSizes)
                if (Fits(s) && SameShape(s, native) && !under.Contains(s)) under.Add(s);
            // A monitor of an odd shape (a laptop's 1536 × 960, say): the 16:9 sizes that fit, so there is a choice.
            if (under.Count == 0)
                foreach (var s in StandardSizes)
                    if (Fits(s) && SameShape(s, new Vector2Int(16, 9)) && !under.Contains(s)) under.Add(s);
            under.Sort((a, b) => a.x != b.x ? b.x.CompareTo(a.x) : b.y.CompareTo(a.y));
            if (under.Count > OtherSizes) under.RemoveRange(OtherSizes, under.Count - OtherSizes);
            under.Insert(0, native);
            return under;
        }

        // A window never picked: the biggest standard size under the monitor's (1600 × 900 on 1920 × 1080), so the
        // window and its title bar fit on the screen. Full screen never picked: the monitor's size.
        static Vector2Int DefaultSize
        {
            get
            {
                if (!Windowed) return NativeSize;
                var list = StandardList();
                return list.Count > 1 ? list[1] : list[0];
            }
        }

        static Vector2Int SavedSize => new Vector2Int(Int("width", Screen.width), Int("height", Screen.height));

        // "1920 × 1080", the monitor's own size "1920 × 1080 (권장)".
        public static string SizeName(Vector2Int size) =>
            size == NativeSize ? Loc.F("{0} × {1} (권장)", size.x, size.y) : size.x + " × " + size.y;

        public static Vector2Int CurrentSize => Has("width") ? SavedSize : DefaultSize;

        public static void SetSize(Vector2Int size)
        {
            cache["width"] = size.x;
            PlayerPrefs.SetFloat(Prefix + "width", size.x);
            SetInt("height", size.y);
            Screen.SetResolution(size.x, size.y, Modes[ScreenModeIndex]);
        }

        // The 해상도 line's 기본값 복원: the monitor's size, or the default window.
        public static void ResetSize()
        {
            Forget("width");
            Forget("height");
            var size = CurrentSize;
            Screen.SetResolution(size.x, size.y, Modes[ScreenModeIndex]);
        }

        // The monitors, by name; the game's window moves to the one picked.
        public static List<string> Monitors
        {
            get
            {
                var list = new List<string>();
                var layout = new List<DisplayInfo>();
                try { Screen.GetDisplayLayout(layout); } catch (Exception) { }
                for (int i = 0; i < layout.Count; i++)
                    // Windows names them like \\.\DISPLAY1: only a real model name is worth showing.
                    list.Add(Loc.F("모니터 {0}", i + 1) + (string.IsNullOrEmpty(layout[i].name) || layout[i].name.StartsWith("\\") ? "" : $" ({layout[i].name})"));
                if (list.Count == 0) list.Add(Loc.F("모니터 {0}", 1));
                return list;
            }
        }

        public static int MonitorIndex
        {
            get
            {
                var layout = new List<DisplayInfo>();
                try { Screen.GetDisplayLayout(layout); } catch (Exception) { return 0; }
                var main = Screen.mainWindowDisplayInfo;
                for (int i = 0; i < layout.Count; i++)
                    if (layout[i].name == main.name && layout[i].width == main.width && layout[i].height == main.height) return i;
                return 0;
            }
        }

        public static void SetMonitor(int index)
        {
            var layout = new List<DisplayInfo>();
            try { Screen.GetDisplayLayout(layout); } catch (Exception) { return; }
            if (index < 0 || index >= layout.Count) return;
            SetInt("monitor", index);
            Screen.MoveMainWindowTo(layout[index], Vector2Int.zero);
        }

        public static bool VSync => Has("vsync") ? Bool("vsync", true) : QualitySettings.vSyncCount > 0;

        public static void SetVSync(bool on)
        {
            SetBool("vsync", on);
            QualitySettings.vSyncCount = on ? 1 : 0;
        }

        // 0: no limit.
        public static int FrameLimit => Has("fps") ? Int("fps", 0) : Mathf.Max(0, Application.targetFrameRate);

        public static void SetFrameLimit(int fps)
        {
            SetInt("fps", fps);
            Application.targetFrameRate = fps > 0 ? fps : -1;
        }

        // ---------- graphics quality ----------
        // The quality level ("Mobile", "PC"), shadows, MSAA and LOD bias (PipelineSettings: the URP asset's), and on their
        // own the render scale (R792) and the ambient occlusion (JY 2026-12-02). Water and effects have no switch.

        public static readonly string[] Presets = { "낮음", "중간", "높음", "사용자 지정" };
        // shadow, aa, detail. JY 2026-12-02 (the graphics rollback): 중간 is the project's own quality - what a PC that never
        // opens the window draws with (shadows about 40 m, no MSAA).
        static readonly int[][] PresetValues = { new[] { 0, 0, 0 }, new[] { 2, 0, 2 }, new[] { 3, 2, 2 } };

        // For the places that take their own tier from the settings (the carriage yard's light, water and effects): the
        // preset the player picked, and 높음 - all of it - until one is. The window shows the ...Shown ones.
        public static int Preset => Int("preset", 2);
        public static int Shadow => Int("shadow", 3);

        // Whether the player picked it. (Has also says yes once a fallback was read.)
        static bool Picked(string id) => PlayerPrefs.HasKey(Prefix + id);

        // What is on screen: what the player picked, else the project's own (PipelineSettings.Remember). Until 2026-12-02 the
        // window showed 높음 · 4x from the start, though nothing is applied before the player picks something.
        public static int ShadowShown => Picked("shadow") ? Mathf.Clamp(Int("shadow", 2), 0, 3) : PipelineSettings.OwnShadows;
        public static int AntialiasShown => Picked("aa") ? Mathf.Clamp(Int("aa", 0), 0, 3) : PipelineSettings.OwnMsaa;
        public static int DetailShown => Picked("detail") ? Mathf.Clamp(Int("detail", 2), 0, 2) : PipelineSettings.OwnDetail;

        public static int PresetShown
        {
            get
            {
                if (Picked("preset")) return Mathf.Clamp(Int("preset", 3), 0, 3);
                for (int i = 0; i < PresetValues.Length; i++)
                {
                    var v = PresetValues[i];
                    if (v[0] == ShadowShown && v[1] == AntialiasShown && v[2] == DetailShown) return i;
                }
                return 3;
            }
        }

        public static void SetPreset(int preset)
        {
            preset = Mathf.Clamp(preset, 0, 3);
            if (preset < 3)
            {
                var v = PresetValues[preset];
                cache["shadow"] = v[0]; PlayerPrefs.SetFloat(Prefix + "shadow", v[0]);
                cache["aa"] = v[1]; PlayerPrefs.SetFloat(Prefix + "aa", v[1]);
                cache["detail"] = v[2]; PlayerPrefs.SetFloat(Prefix + "detail", v[2]);
            }
            SetInt("preset", preset);
            ApplyGraphics();
        }

        // One of the parts: the preset becomes "사용자 지정".
        public static void SetGraphic(string id, int value)
        {
            cache["preset"] = 3; PlayerPrefs.SetFloat(Prefix + "preset", 3);
            SetInt(id, value);
            ApplyGraphics();
        }

        // The page's "기본값 복원": nothing picked, the project's own quality.
        public static void ResetGraphics()
        {
            foreach (var id in new[] { "preset", "shadow", "aa", "detail" })
            {
                cache.Remove(id);
                PlayerPrefs.DeleteKey(Prefix + id);
            }
            int levels = QualitySettings.names.Length;
            if (levels > 0) QualitySettings.SetQualityLevel(levels - 1, true);
            PipelineSettings.RestoreOwn();
            ApplyGraphics();
            Saved();
        }

        // JY 2026-12-02, settings → 그래픽 품질 → 주변 그림자: the ambient occlusion, off until it is picked (the heaviest single
        // effect on a weak chip). Not part of the presets.
        public static bool AmbientOcclusion => Bool("ssao", false);

        public static void SetAmbientOcclusion(bool on)
        {
            SetBool("ssao", on);
            PipelineSettings.SetAmbientOcclusion(AmbientOcclusion);
        }

        public static void ResetAmbientOcclusion()
        {
            Forget("ssao");
            PipelineSettings.SetAmbientOcclusion(AmbientOcclusion);
        }

        // R792, settings → 그래픽 품질 → 렌더 해상도: the share of the screen's pixels the 3D picture is drawn at (50..100 %),
        // upscaled with FSR; the menus and HUD stay sharp. Not part of the presets: never changed, each quality level
        // keeps its asset's own (PC 100 %, Mobile - the "낮음" preset - 80 %).
        public const float MinRenderScale = .5f;
        public static float RenderScale => Has("renderscale") ? Mathf.Clamp(Float("renderscale", 1f), MinRenderScale, 1f) : PipelineSettings.RenderScale;

        public static void SetRenderScale(float scale)
        {
            SetFloat("renderscale", Mathf.Clamp(scale, MinRenderScale, 1f));
            PipelineSettings.SetRenderScale(RenderScale);
        }

        public static void ResetRenderScale()
        {
            Forget("renderscale");
            PipelineSettings.RestoreRenderScale();
        }

        static void ApplyGraphics()
        {
            int levels = QualitySettings.names.Length;
            if (Picked("preset") && levels > 0) QualitySettings.SetQualityLevel(PresetShown == 0 ? 0 : levels - 1, true);
            // Shadows and multisampling are the URP asset's (PipelineSettings), not QualitySettings'.
            if (Picked("shadow")) PipelineSettings.SetShadows(ShadowShown);
            if (Picked("aa")) PipelineSettings.SetMsaa(new[] { 1, 2, 4, 8 }[AntialiasShown]);
            if (Picked("detail")) QualitySettings.lodBias = new[] { .6f, 1f, 1.6f }[DetailShown];
            PipelineSettings.SetAmbientOcclusion(AmbientOcclusion);
            // R792: a quality level carries its own asset, and with it its render scale; keep the player's.
            if (Has("renderscale")) PipelineSettings.SetRenderScale(RenderScale);
            // A quality level carries its own vsync; keep the player's.
            if (Has("vsync")) QualitySettings.vSyncCount = Bool("vsync", true) ? 1 : 0;
        }

        // The 디스플레이 page's "기본값 복원": borderless at the monitor's size, vsync
        // on, no frame limit.
        public static void ResetDisplay()
        {
            SetInt("mode", 1);
            ResetSize();
            SetVSync(true);
            SetFrameLimit(0);
        }

        static void ApplyDisplay()
        {
            ApplyGraphics();
            if (Has("fps")) Application.targetFrameRate = FrameLimit > 0 ? FrameLimit : -1;
            // The editor's game view ignores both; a build takes them.
            if (!Application.isEditor && (Has("width") || Has("mode")))
            {
                var size = CurrentSize;
                Screen.SetResolution(size.x, size.y, Modes[ScreenModeIndex]);
            }
        }
    }
}
