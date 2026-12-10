using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // The in-game menu (R148, user: "ESC를 누르면 바로 나가져. 메뉴 UI창 - 게임으로 돌아가기, 설정, 게임 나가기(정말
    // 나가시겠습니까, 빨간색, 패널티 경고)"). Esc in a match scene opens it instead of leaving: back to the game, the
    // settings window (the same one as the title screen's), and leaving - which first asks "정말 나가시겠습니까?" with
    // a red leave button and the warning. The match does not pause (everyone else plays on); this PC's pawn stops
    // taking input and the mouse is free while it is open.
    //
    // A match scene installs it with what leaving means there (Use): the network match's cancel, Sword Fight's own
    // exit, the offline playtest's way back to the lobby. Esc that closes the chat or the voice sheet is theirs.
    // IMGUI on purpose: its clicks never depend on the UI Toolkit event path (Docs/Architecture/UI.md §2).
    public sealed class GameMenu : MonoBehaviour
    {
        static GameMenu current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => current = null;

        // Open: the game's own input (moving, skills, the camera's mouse) is off.
        public static bool IsOpen => current != null && current.open;
        // This scene has a menu (its Esc is the menu's: the camera does not free the mouse on it).
        public static bool Installed => current != null;

        Action leave;
        string warning;
        // R533: an online match's menu asks what leaving would cost right now and says it first, in place of the old
        // "may be penalised": the desertion this would be and the matchmaking stop it brings, or "" where leaving
        // costs nothing (a private room, a match that is over, the Editor). The game sets it once (NetworkRuntime).
        public static Func<string> OnlineCost;
        bool online;
        bool open, confirm, cursorTaken, savedVisible;
        CursorLockMode savedLock;
        int closedFrame = -10;
        GUIStyle title, sub, button, danger, red, plain;
        Texture2D white;

        // Esc was the menu's this frame or the last (a scene's own Esc handling skips it).
        public static bool EscapeHeld => current != null && (current.open || Time.frameCount - current.closedFrame <= 1);

        // 2026-11-27: another window that closes on Esc (the Pawn Rush skill tree and its skill sheet) says so every frame
        // it is open, and on the frame it closes; the menu leaves that Esc alone.
        static int escapeTakenFrame = -10;
        public static void TakeEscape() => escapeTakenFrame = Time.frameCount;
        static bool EscapeTaken => Time.frameCount - escapeTakenFrame <= 1;

        // This scene's menu: `leave` is what "나가기" does, `online` picks the warning (a match: what leaving costs
        // just now, OnlineCost, and what it does to the team; offline: only the practice ends). Replaces the menu a
        // scene already has.
        public static GameMenu Use(GameObject host, Action leave, bool online)
        {
            if (host == null) return null;
            var menu = host.GetComponent<GameMenu>() ?? host.AddComponent<GameMenu>();
            menu.Unpause();
            menu.tutorial = false;
            menu.yard = false;
            menu.leave = leave;
            menu.online = online;
            menu.warning = online
                ? Loc.T("팀은 한 명이 빠진 채로 계속 싸웁니다. 끝나기 전에는 로비에서 다시 돌아올 수 있어요.")
                : Loc.T("연습을 끝내고 로비로 돌아갑니다. 지금까지의 진행은 저장되지 않습니다.");
            current = menu;
            return menu;
        }

        // The tutorial's own menu (user 11-27: "현재 인게임 나가기 화면과 튜토리얼 나가기 화면이 같아서 분리"). The tutorial is
        // played alone and offline, so this one pauses (Time.timeScale 0 while open), shows the lesson the player is on
        // in place of "경기 진행 중", and its way out is "튜토리얼 건너뛰기": locked (dim, with `locked` saying when it
        // opens) until `canLeave`, asked in gold rather than red because nothing is lost, and straight out once
        // `finished`. `progress` is the line under the title ("3 / 10단계 · 질주").
        public static GameMenu UseTutorial(GameObject host, Action leave, Func<bool> canLeave, Func<bool> finished,
                                           Func<string> progress, Func<string> locked)
        {
            var menu = Use(host, leave, false);
            if (menu == null) return null;
            menu.tutorial = true;
            menu.canLeave = canLeave;
            menu.finished = finished;
            menu.progress = progress;
            menu.locked = locked;
            return menu;
        }

        // R910 (user 11-28, with the match menu over the practice yard: "여기 미니게임은 경기 진행 중 표시를 끄고 게임으로
        // 돌아가기 설정 로비로 가기 매칭 취소를 넣어 메뉴를 열어도 경기는 멈추지 않아요 이런거 넣지마"): the matchmaking
        // practice yard's menu - no "경기 진행 중", no line under the title; back to the game, settings, then 로비로 가기
        // (the matching goes on) and 매칭 취소 (only while there is a matching to call off). Neither asks first: nothing
        // is lost by either. It does not pause (others may be in the yard).
        public static GameMenu UseYard(GameObject host, Action toLobby, Action cancelMatching, Func<bool> matching) =>
            UseYard(host, toLobby != null ? new Action<bool>(_ => toLobby()) : null, cancelMatching, matching, null);

        // R918 (user 11-29, with a sketch of a round check: "파티와 나가기를 누르면 파티랑 방장이랑 같이 나가고 안누르면 나만
        // 나가게 하는 것", "파티원은 못키고 파티장만 킬 수 있게"): while `partyLead` (this player leads a party of two or
        // more) a round check "파티와 나가기" stands under 로비로 가기, on at first; `toLobby` is told whether it was on. A
        // party's member has no such check: its 로비로 가기 is its own.
        public static GameMenu UseYard(GameObject host, Action<bool> toLobby, Action cancelMatching, Func<bool> matching, Func<bool> partyLead)
        {
            var menu = Use(host, null, false);
            if (menu == null) return null;
            menu.yard = true;
            menu.yardLeave = toLobby;
            menu.yardCancel = cancelMatching;
            menu.yardMatching = matching;
            menu.yardLead = partyLead;
            menu.withParty = true;
            return menu;
        }

        // R1047 (the user 12-09: "광장(연습장)에서도 게임 매칭 잡을 수 있게"): the yard's menu also starts a random matching
        // for a player that leads its party (or is alone) and has nothing under way - a visit that came in without one
        // (R1009). The lobby's mode screen in short: the modes, Pawn Rush's sizes (Sword Fight's comes with it, never shown),
        // 매칭 시작; the party's own picks shown picked. What the yard's bootstrap gives it (PracticeYardBootstrap).
        public sealed class YardStart
        {
            // The block shows: this player may start a matching from here now.
            public Func<bool> Shown;
            // The party's mode key and size, and the sizes its mode offers (none for a mode played at one size).
            public Func<string> Mode;
            public Func<int> Size;
            public Func<int[]> Sizes;
            // The fewest a side the party fits in (its members and bots): a smaller size is drawn dim.
            public Func<int> Least;
            // Why it cannot start just now; "" when it can.
            public Func<string> Blocked;
            public Action<string> PickMode;
            public Action<int> PickSize;
            public Action Start;
        }

        YardStart yardStart;

        /// <summary>R1047: the yard's menu starts a matching too (see YardStart). Null takes the block off.</summary>
        public void UseYardStart(YardStart start) => yardStart = start;

        bool yard, withParty = true;
        Action<bool> yardLeave;
        Action yardCancel;
        Func<bool> yardMatching, yardLead;

        bool tutorial, paused;
        float savedScale = 1f;
        Func<bool> canLeave, finished;
        Func<string> progress, locked;

        // A scene that has no menu yet gets this one (an offline playtest; a network match installs its own first).
        public static void UseIfNone(GameObject host, Action leave, bool online)
        {
            if (current == null) Use(host, leave, online);
        }

        public static void Close()
        {
            if (current != null) current.SetOpen(false);
        }

        void OnDestroy()
        {
            if (current == this)
            {
                GiveCursorBack();
                Unpause();
                current = null;
            }
        }

        // An enabled menu only: the tutorial's opening switches this component off (TutorialIntro.HoldMenu) after
        // closing it, and a disabled component must not leave the game frozen.
        void OnDisable() => Unpause();

        void Pause()
        {
            if (!tutorial || paused) return;
            paused = true;
            savedScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }

        void Unpause()
        {
            if (!paused) return;
            paused = false;
            Time.timeScale = savedScale;
        }

        static string Ask(Func<string> line)
        {
            try { return line?.Invoke() ?? ""; }
            catch (Exception e) { Debug.LogException(e); return ""; }
        }

        static bool Ask(Func<bool> check, bool fallback)
        {
            try { return check != null ? check() : fallback; }
            catch (Exception e) { Debug.LogException(e); return fallback; }
        }

        void Update()
        {
            if (current != this) return;
            if (ChatBox.KeysHeld || VoiceHud.EscapeHeld || EscapeTaken) return;
            if (!LegacyKeys.Down(KeyCode.Escape)) return;
            // The settings window over the menu: Esc steps back through it (its lists, then the window).
            if (SettingsWindow.IsOpen) { SettingsWindow.Back(); return; }
            if (confirm) { confirm = false; return; }
            SetOpen(!open);
        }

        void SetOpen(bool value)
        {
            if (open == value) return;
            open = value;
            confirm = false;
            if (open) { TakeCursor(); Pause(); }
            else
            {
                closedFrame = Time.frameCount;
                if (SettingsWindow.IsOpen) SettingsWindow.Close();
                GiveCursorBack();
                Unpause();
            }
        }

        void TakeCursor()
        {
            if (cursorTaken) return;
            cursorTaken = true;
            savedLock = Cursor.lockState;
            savedVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameSettings.PointerTaken = true;
        }

        void GiveCursorBack()
        {
            if (!cursorTaken) return;
            cursorTaken = false;
            GameSettings.PointerTaken = false;
            if (savedLock == CursorLockMode.Locked && Application.isFocused)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = savedLock;
                Cursor.visible = savedVisible;
            }
        }

        void Leave()
        {
            var action = leave;
            SetOpen(false);
            try { action?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ---------- the look ----------

        // 10-30 design A (사용자, https://claude.ai/artifact/GA6MaACNmS8iCFmLj5StYu "경기 메뉴 A"): the settings window's
        // look - smoked dark glass with a thin gold edge, rounded. Back to the game is the gold button (with its ESC cap),
        // settings a plain one, leaving a red-edged one under a line; the leave question is red-edged, the warning in a
        // red box, "남아서 계속하기" beside the red "나가기".
        static readonly Color Gold = new Color(.95f, .71f, .20f), Cream = new Color(.94f, .89f, .82f), Bright = new Color(1f, .96f, .86f),
            Muted = new Color(.66f, .58f, .49f), Dark = new Color(.08f, .05f, .03f, .95f), Plate = new Color(.17f, .13f, .09f),
            PlateEdge = new Color(.29f, .22f, .15f), Red = new Color(.85f, .27f, .23f), RedText = new Color(1f, .54f, .48f),
            RedSoft = new Color(1f, .71f, .66f);

        void Styles()
        {
            if (title != null) return;
            var font = RuntimePanels.KoreanFont;
            white = Texture2D.whiteTexture;
            title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 30, alignment = TextAnchor.MiddleLeft, richText = true, fontStyle = FontStyle.Bold };
            sub = new GUIStyle(title) { fontSize = 14, fontStyle = FontStyle.Normal, wordWrap = true };
            red = new GUIStyle(sub) { fontSize = 15 };
            plain = new GUIStyle(GUI.skin.label) { font = font, fontSize = 18, alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            button = new GUIStyle(plain);
            danger = new GUIStyle(plain);
        }

        // A rounded box: the fill, then (when edge.a > 0) an outline of `line` px.
        void Box(Rect r, Color fill, Color edge, float radius, float line = 1f)
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0f, fill, Vector4.zero, new Vector4(radius, radius, radius, radius));
            if (edge.a > 0f)
                GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0f, edge, new Vector4(line, line, line, line), new Vector4(radius, radius, radius, radius));
        }

        void Say(Rect r, string text, GUIStyle style, Color color, TextAnchor anchor)
        {
            style.normal.textColor = color;
            style.alignment = anchor;
            GUI.Label(r, text, style);
        }

        // A flat rounded button, a little brighter under the mouse; `cap` is a key hint on its right.
        bool Flat(Rect r, string text, Color fill, Color edge, Color ink, string cap = null, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Box(r, hover ? Color.Lerp(fill, Color.white, .12f) : fill, hover && edge.a > 0f ? Color.Lerp(edge, Gold, .4f) : edge, 10f);
            Say(new Rect(r.x + 18, r.y, r.width - 36, r.height), text, plain, ink, anchor);
            if (cap != null)
            {
                var c = new Rect(r.xMax - 18 - 40, r.center.y - 11, 40, 22);
                Box(c, new Color(ink.r, ink.g, ink.b, .16f), Color.clear, 4f);
                sub.fontSize = 12;
                sub.fontStyle = FontStyle.Bold;
                Say(c, cap, sub, ink, TextAnchor.MiddleCenter);
                sub.fontSize = 14;
                sub.fontStyle = FontStyle.Normal;
            }
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void OnGUI()
        {
            if (!open || current != this || SettingsWindow.IsOpen) return;
            Styles();
            GUI.depth = -100;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, .55f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
            GUI.color = old;
            // The same size on any screen as at 1080p (the design's 460 px panel).
            float scale = Mathf.Clamp(Screen.height / 1080f, .75f, 2f);
            var keep = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f)) * keep;
            float sw = Screen.width / scale, sh = Screen.height / scale;
            if (tutorial)
            {
                bool left = DrawTutorial(sw, sh, keep);
                if (!left) GUI.matrix = keep;
                return;
            }
            if (yard)
            {
                bool left = DrawYard(sw, sh, keep);
                if (!left) GUI.matrix = keep;
                return;
            }

            string now = null;
            try { now = online ? OnlineCost?.Invoke() : null; }
            catch (Exception e) { Debug.LogException(e); }
            string[] lines = (string.IsNullOrEmpty(now) ? warning : now + "\n" + warning).Split('\n');
            float w = 460f, h = confirm ? 196f + lines.Length * 46f : 352f;
            var panel = new Rect((sw - w) * .5f, (sh - h) * .5f, w, h);
            Box(panel, Dark, confirm ? new Color(Red.r, Red.g, Red.b, .6f) : new Color(Gold.r, Gold.g, Gold.b, .4f), 16f);

            float x = panel.x + 30, iw = w - 60;
            if (!confirm)
            {
                Say(new Rect(x, panel.y + 26, iw, 40), Loc.T("메뉴"), title, Gold, TextAnchor.MiddleLeft);
                // "경기 진행 중": a red dot pill, the match does not stop.
                var pill = new Rect(panel.xMax - 30 - 118, panel.y + 34, 118, 26);
                Box(pill, new Color(Red.r, Red.g, Red.b, .16f), Color.clear, 13f);
                Box(new Rect(pill.x + 12, pill.center.y - 4, 8, 8), new Color(1f, .42f, .35f), Color.clear, 4f);
                sub.fontStyle = FontStyle.Bold;
                sub.fontSize = 13;
                Say(new Rect(pill.x + 26, pill.y, pill.width - 30, pill.height), Loc.T("경기 진행 중"), sub, RedText, TextAnchor.MiddleLeft);
                sub.fontStyle = FontStyle.Normal;
                sub.fontSize = 14;
                Say(new Rect(x, panel.y + 74, iw, 22), Loc.T("메뉴를 열어도 경기는 멈추지 않아요"), sub, Muted, TextAnchor.MiddleLeft);
                float y = panel.y + 112;
                if (Flat(new Rect(x, y, iw, 56), Loc.T("게임으로 돌아가기"), Gold, Color.clear, new Color(.1f, .07f, .04f), "ESC")) SetOpen(false);
                y += 64;
                if (Flat(new Rect(x, y, iw, 52), Loc.T("설정"), Plate, PlateEdge, Cream, "›")) SettingsWindow.Open();
                y += 52 + 14;
                GUI.color = new Color(1f, 1f, 1f, .07f);
                GUI.DrawTexture(new Rect(x, y, iw, 1), white);
                GUI.color = old;
                y += 14;
                plain.fontSize = 16;
                if (Flat(new Rect(x, y, iw, 48), Loc.T("게임 나가기"), Color.clear, new Color(Red.r, Red.g, Red.b, .45f), RedText)) confirm = true;
                plain.fontSize = 18;
            }
            else
            {
                Box(new Rect(x, panel.y + 28, 44, 44), new Color(Red.r, Red.g, Red.b, .16f), Color.clear, 22f);
                title.fontSize = 26;
                Say(new Rect(x, panel.y + 28, 44, 44), "!", title, new Color(1f, .42f, .35f), TextAnchor.MiddleCenter);
                Say(new Rect(x + 58, panel.y + 28, iw - 58, 44), Loc.T("정말 나가시겠습니까?"), title, Bright, TextAnchor.MiddleLeft);
                title.fontSize = 30;
                var note = new Rect(x, panel.y + 90, iw, lines.Length * 46f + 16f);
                Box(note, new Color(Red.r, Red.g, Red.b, .08f), new Color(Red.r, Red.g, Red.b, .3f), 10f);
                for (int i = 0; i < lines.Length; i++)
                    Say(new Rect(note.x + 16, note.y + 8 + i * 46f, note.width - 32, 46), "• " + lines[i], red, i == 0 ? RedSoft : Cream, TextAnchor.MiddleLeft);
                float y = note.yMax + 18, bw = (iw - 10) / 2f;
                if (Flat(new Rect(x, y, bw, 52), Loc.T("남아서 계속하기"), Plate, PlateEdge, Cream, null, TextAnchor.MiddleCenter)) confirm = false;
                if (Flat(new Rect(x + bw + 10, y, bw, 52), Loc.T("나가기"), Red, Color.clear, Color.white, null, TextAnchor.MiddleCenter)) { GUI.matrix = keep; Leave(); return; }
            }
            GUI.matrix = keep;
        }

        // R918: the green at the heart of the round check when it is on (the user's sketch).
        static readonly Color CheckGreen = new Color(.36f, .80f, .42f);

        // R910: the practice yard's menu. True once it has left (or called the matching off).
        bool DrawYard(float sw, float sh, Matrix4x4 keep)
        {
            var old = GUI.color;
            bool matching = Ask(yardMatching, false);
            bool lead = Ask(yardLead, false);
            bool starting = !matching && yardStart != null && Ask(yardStart.Shown, false);
            string startMode = starting ? Ask(yardStart.Mode) : "";
            int[] startSizes = starting ? AskSizes(yardStart.Sizes) : null;
            string startBlocked = starting ? Ask(yardStart.Blocked) : "";
            float w = 460f, h = (matching ? 364f : 308f) + (lead ? 40f : 0f)
                              + (starting ? StartHeight(startSizes, startBlocked) : 0f);
            var panel = new Rect((sw - w) * .5f, (sh - h) * .5f, w, h);
            Box(panel, Dark, new Color(Gold.r, Gold.g, Gold.b, .4f), 16f);
            float x = panel.x + 30, iw = w - 60;
            Say(new Rect(x, panel.y + 26, iw, 40), Loc.T("메뉴"), title, Gold, TextAnchor.MiddleLeft);
            float y = panel.y + 86;
            if (Flat(new Rect(x, y, iw, 56), Loc.T("게임으로 돌아가기"), Gold, Color.clear, new Color(.1f, .07f, .04f), "ESC")) SetOpen(false);
            y += 64;
            if (Flat(new Rect(x, y, iw, 52), Loc.T("설정"), Plate, PlateEdge, Cream, "›")) SettingsWindow.Open();
            y += 52 + 14;
            GUI.color = new Color(1f, 1f, 1f, .07f);
            GUI.DrawTexture(new Rect(x, y, iw, 1), white);
            GUI.color = old;
            y += 14;
            if (starting)
            {
                if (DrawYardStart(ref y, x, iw, startMode, startSizes, startBlocked))
                {
                    GUI.matrix = keep;
                    return true;
                }
                GUI.color = new Color(1f, 1f, 1f, .07f);
                GUI.DrawTexture(new Rect(x, y, iw, 1), white);
                GUI.color = old;
                y += 14;
            }
            plain.fontSize = 16;
            if (Flat(new Rect(x, y, iw, 48), Loc.T("로비로 가기"), Color.clear, new Color(Gold.r, Gold.g, Gold.b, .45f), Cream))
            {
                plain.fontSize = 18;
                GUI.matrix = keep;
                var go = yardLeave;
                bool all = lead && withParty;
                SetOpen(false);
                try { go?.Invoke(all); }
                catch (Exception e) { Debug.LogException(e); }
                return true;
            }
            // R918: the leader's 파티와 나가기, under 로비로 가기.
            if (lead)
            {
                y += 54;
                if (RoundCheck(new Rect(x + 6, y, iw - 12, 32), Loc.T("파티와 나가기"), withParty)) withParty = !withParty;
                y -= 14;
            }
            if (matching)
            {
                y += 56;
                if (Flat(new Rect(x, y, iw, 48), Loc.T("매칭 취소"), Color.clear, new Color(Red.r, Red.g, Red.b, .45f), RedText))
                {
                    plain.fontSize = 18;
                    GUI.matrix = keep;
                    var cancel = yardCancel;
                    SetOpen(false);
                    try { cancel?.Invoke(); }
                    catch (Exception e) { Debug.LogException(e); }
                    return true;
                }
            }
            plain.fontSize = 18;
            return false;
        }

        // R1047: the yard's 매칭 시작 block - mode chips, Pawn Rush's size chips, then the gold 매칭 시작 (dim, with why
        // under it, while it cannot start). Its height, the line under it included: StartHeight.
        const float StartChip = 44f, StartSize = 40f, StartButton = 52f, StartGap = 8f, StartNote = 46f, StartRule = 28f;

        static float StartHeight(int[] sizes, string blocked) =>
            StartChip + StartGap + (sizes != null && sizes.Length > 0 ? StartSize + StartGap : 0f) + StartButton
            + (string.IsNullOrEmpty(blocked) ? 0f : StartNote) + StartRule;

        static int[] AskSizes(Func<int[]> sizes)
        {
            try { return sizes?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); return null; }
        }

        // True once the matching has been started (the menu shuts).
        bool DrawYardStart(ref float y, float x, float iw, string mode, int[] sizes, string blocked)
        {
            var dark = new Color(.1f, .07f, .04f);
            plain.fontSize = 16;
            // The modes, side by side: the party's (its Pawn Rush version on Pawn Rush's chip) lit.
            var modes = new System.Collections.Generic.List<GameModeInfo>();
            foreach (var m in GameModes.All) if (m.Playable) modes.Add(m);
            float cw = (iw - StartGap * (modes.Count - 1)) / Mathf.Max(1, modes.Count);
            for (int i = 0; i < modes.Count; i++)
            {
                var m = modes[i];
                bool on = GameModes.CardKey(mode) == m.Key;
                var r = new Rect(x + i * (cw + StartGap), y, cw, StartChip);
                bool hit = on ? Flat(r, Loc.T(m.Name), new Color(Gold.r, Gold.g, Gold.b, .9f), Color.clear, dark, null, TextAnchor.MiddleCenter)
                              : Flat(r, Loc.T(m.Name), Plate, PlateEdge, Cream, null, TextAnchor.MiddleCenter);
                if (hit && !on) Call(yardStart.PickMode, m.Key);
            }
            y += StartChip + StartGap;
            // Pawn Rush's sizes (3 대 3 · 6 대 6); a mode played at one size has none.
            if (sizes != null && sizes.Length > 0)
            {
                int size = 0, least = 0;
                try { size = yardStart.Size?.Invoke() ?? 0; least = yardStart.Least?.Invoke() ?? 0; }
                catch (Exception e) { Debug.LogException(e); }
                float sw = (iw - StartGap * (sizes.Length - 1)) / sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    int n = sizes[i];
                    var r = new Rect(x + i * (sw + StartGap), y, sw, StartSize);
                    string words = Loc.F("{0} 대 {1}", n, n);
                    if (n < least)
                    {
                        Box(r, Color.clear, new Color(Muted.r, Muted.g, Muted.b, .25f), 10f);
                        Say(r, words, plain, new Color(Muted.r, Muted.g, Muted.b, .6f), TextAnchor.MiddleCenter);
                        continue;
                    }
                    bool on = n == size;
                    bool hit = on ? Flat(r, words, new Color(Gold.r, Gold.g, Gold.b, .22f), Gold, Bright, null, TextAnchor.MiddleCenter)
                                  : Flat(r, words, Plate, PlateEdge, Cream, null, TextAnchor.MiddleCenter);
                    if (hit && !on) Call(yardStart.PickSize, n);
                }
                y += StartSize + StartGap;
            }
            plain.fontSize = 18;
            // 매칭 시작: gold while it can start; dim, not a button, with why under it while it cannot.
            var go = new Rect(x, y, iw, StartButton);
            bool started = false;
            if (string.IsNullOrEmpty(blocked))
            {
                if (Flat(go, Loc.T("매칭 시작"), Gold, Color.clear, dark, null, TextAnchor.MiddleCenter))
                {
                    var start = yardStart.Start;
                    SetOpen(false);
                    try { start?.Invoke(); }
                    catch (Exception e) { Debug.LogException(e); }
                    started = true;
                }
                y += StartButton;
            }
            else
            {
                Box(go, Color.clear, new Color(Muted.r, Muted.g, Muted.b, .25f), 10f);
                Say(go, Loc.T("매칭 시작"), plain, new Color(Muted.r, Muted.g, Muted.b, .6f), TextAnchor.MiddleCenter);
                y += StartButton;
                Say(new Rect(x, y + 4f, iw, 40f), blocked, sub, RedText, TextAnchor.MiddleLeft);   // two lines at most
                y += StartNote;
            }
            y += 14f;
            return started;
        }

        static void Call<T>(Action<T> action, T value)
        {
            try { action?.Invoke(value); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // R918: a round check and its words, as the user drew it - a ring, green at its heart when on. True when clicked.
        bool RoundCheck(Rect r, string text, bool on)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            var ring = new Rect(r.x, r.center.y - 11f, 22f, 22f);
            Box(ring, new Color(0f, 0f, 0f, .25f), hover ? Gold : new Color(Cream.r, Cream.g, Cream.b, .75f), 11f, 2f);
            if (on) Box(new Rect(ring.x + 5f, ring.y + 5f, 12f, 12f), CheckGreen, Color.clear, 6f);
            sub.fontSize = 15;
            sub.fontStyle = FontStyle.Bold;
            Say(new Rect(ring.xMax + 10f, r.y, r.width - ring.width - 10f, r.height), text, sub, on ? Bright : Muted, TextAnchor.MiddleLeft);
            sub.fontStyle = FontStyle.Normal;
            sub.fontSize = 14;
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // The tutorial's menu: the same glass panel, all gold (nothing here costs anything). True once it has left.
        bool DrawTutorial(float sw, float sh, Matrix4x4 keep)
        {
            var old = GUI.color;
            bool done = Ask(finished, false), free = done || Ask(canLeave, true);
            string line = Ask(progress), lockedNote = free ? "" : Ask(locked);
            float w = 460f, x, iw;
            if (!confirm)
            {
                float h = string.IsNullOrEmpty(lockedNote) ? 352f : 384f;
                var panel = new Rect((sw - w) * .5f, (sh - h) * .5f, w, h);
                Box(panel, Dark, new Color(Gold.r, Gold.g, Gold.b, .4f), 16f);
                x = panel.x + 30; iw = w - 60;
                Say(new Rect(x, panel.y + 26, iw, 40), Loc.T("튜토리얼"), title, Gold, TextAnchor.MiddleLeft);
                // "일시정지": a gold pill with two bars - unlike a match, the tutorial waits for the player.
                var pill = new Rect(panel.xMax - 30 - 104, panel.y + 34, 104, 26);
                Box(pill, new Color(Gold.r, Gold.g, Gold.b, .16f), Color.clear, 13f);
                Box(new Rect(pill.x + 12, pill.center.y - 5, 3, 10), Gold, Color.clear, 1f);
                Box(new Rect(pill.x + 18, pill.center.y - 5, 3, 10), Gold, Color.clear, 1f);
                sub.fontStyle = FontStyle.Bold;
                sub.fontSize = 13;
                Say(new Rect(pill.x + 28, pill.y, pill.width - 32, pill.height), Loc.T("일시정지"), sub, Gold, TextAnchor.MiddleLeft);
                sub.fontStyle = FontStyle.Normal;
                sub.fontSize = 14;
                Say(new Rect(x, panel.y + 74, iw, 22), line, sub, Muted, TextAnchor.MiddleLeft);
                float y = panel.y + 112;
                if (Flat(new Rect(x, y, iw, 56), Loc.T("튜토리얼로 돌아가기"), Gold, Color.clear, new Color(.1f, .07f, .04f), "ESC")) SetOpen(false);
                y += 64;
                if (Flat(new Rect(x, y, iw, 52), Loc.T("설정"), Plate, PlateEdge, Cream, "›")) SettingsWindow.Open();
                y += 52 + 14;
                GUI.color = new Color(1f, 1f, 1f, .07f);
                GUI.DrawTexture(new Rect(x, y, iw, 1), white);
                GUI.color = old;
                y += 14;
                plain.fontSize = 16;
                string exit = done ? Loc.T("로비로 가기") : Loc.T("튜토리얼 건너뛰기");
                if (free)
                {
                    if (Flat(new Rect(x, y, iw, 48), exit, Color.clear, new Color(Gold.r, Gold.g, Gold.b, .45f), Cream))
                    {
                        if (done) { plain.fontSize = 18; GUI.matrix = keep; Leave(); return true; }
                        confirm = true;
                    }
                }
                else
                {
                    // Locked: drawn dim and not a button, with when it opens underneath.
                    var r = new Rect(x, y, iw, 48);
                    Box(r, Color.clear, new Color(Muted.r, Muted.g, Muted.b, .25f), 10f);
                    Say(new Rect(r.x + 18, r.y, r.width - 36, r.height), exit, plain, new Color(Muted.r, Muted.g, Muted.b, .6f), TextAnchor.MiddleLeft);
                    Say(new Rect(x, y + 54, iw, 22), lockedNote, sub, Muted, TextAnchor.MiddleLeft);
                }
                plain.fontSize = 18;
                return false;
            }

            string[] lines =
            {
                Loc.T("로비로 돌아가고, 튜토리얼은 마친 것으로 처리돼요."),
                Loc.T("설정의 '튜토리얼 다시 하기'로 언제든 다시 할 수 있어요."),
            };
            float ch = 196f + lines.Length * 46f;
            var box = new Rect((sw - w) * .5f, (sh - ch) * .5f, w, ch);
            Box(box, Dark, new Color(Gold.r, Gold.g, Gold.b, .5f), 16f);
            x = box.x + 30; iw = w - 60;
            Say(new Rect(x, box.y + 28, iw, 44), Loc.T("튜토리얼을 건너뛸까요?"), title, Bright, TextAnchor.MiddleLeft);
            var note = new Rect(x, box.y + 90, iw, lines.Length * 46f + 16f);
            Box(note, new Color(Gold.r, Gold.g, Gold.b, .07f), new Color(Gold.r, Gold.g, Gold.b, .25f), 10f);
            for (int i = 0; i < lines.Length; i++)
                Say(new Rect(note.x + 16, note.y + 8 + i * 46f, note.width - 32, 46), "• " + lines[i], red, Cream, TextAnchor.MiddleLeft);
            float by = note.yMax + 18, bw = (iw - 10) / 2f;
            if (Flat(new Rect(x, by, bw, 52), Loc.T("계속 배우기"), Plate, PlateEdge, Cream, null, TextAnchor.MiddleCenter)) confirm = false;
            if (Flat(new Rect(x + bw + 10, by, bw, 52), Loc.T("로비로 가기"), Gold, Color.clear, new Color(.1f, .07f, .04f), null, TextAnchor.MiddleCenter))
            {
                GUI.matrix = keep;
                Leave();
                return true;
            }
            return false;
        }
    }
}
