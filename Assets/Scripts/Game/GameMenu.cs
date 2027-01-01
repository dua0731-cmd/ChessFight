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
    // R1157 (the user 2026-12-23, drafts "2-A, 3-A"): the lobby's look and press. What is on it: GameMenu.Pages.cs; how it is
    // drawn: GameMenu.Look.cs.
    public sealed partial class GameMenu : MonoBehaviour
    {
        static GameMenu current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { current = null; OnlineHead = null; OnlineCost = null; escapeTakenFrame = shadeTakenFrame = -10; }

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
        // R1157: the match on the menu's top line - the mode's name, and how many a side ("" for a mode of one size, as
        // everywhere). NetworkRuntime sets it with OnlineCost.
        public static Func<(string mode, string size)> OnlineHead;
        bool online;
        bool open, confirm, cursorTaken, savedVisible;
        CursorLockMode savedLock;
        int closedFrame = -10;

        // Esc was the menu's this frame or the last (a scene's own Esc handling skips it).
        public static bool EscapeHeld => current != null && (current.open || Time.frameCount - current.closedFrame <= 1);

        // 2026-11-27: another window that closes on Esc (the Pawn Rush skill tree and its skill sheet) says so every frame
        // it is open, and on the frame it closes; the menu leaves that Esc alone.
        static int escapeTakenFrame = -10;
        public static void TakeEscape() => escapeTakenFrame = Time.frameCount;
        static bool EscapeTaken => Time.frameCount - escapeTakenFrame <= 1;

        // R1157: while matching in the practice yard, the matching card at the top stays lit over the menu's shade. This menu is
        // IMGUI, over every panel, so the yard's HUD draws that shade under its card (PracticeYardHud): how much of it now, and
        // that it did (a yard without that HUD gets the menu's own).
        static int shadeTakenFrame = -10;
        public static float YardShade =>
            current != null && current.open && current.yard && !SettingsWindow.IsOpen && Ask(current.yardMatching, false) ? current.shown * YardDim : 0f;
        public static void TakeShade() => shadeTakenFrame = Time.frameCount;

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
                ? Loc.T("팀은 한 명이 빠진 채로 계속 싸웁니다. 끝나기 전에는 로비에서 돌아올 수 있습니다.")
                : Loc.T("연습을 끝내고 로비로 돌아갑니다. 지금까지의 진행은 저장되지 않습니다.");
            current = menu;
            return menu;
        }

        // The tutorial's own menu (user 11-27: "현재 인게임 나가기 화면과 튜토리얼 나가기 화면이 같아서 분리"). The tutorial is
        // played alone and offline, so this one pauses (Time.timeScale 0 while open), shows the lesson the player is on
        // in place of "경기 진행 중", and its way out is "튜토리얼 건너뛰기": locked (dim, with `locked` saying when it
        // opens) until `canLeave`, never red because nothing is lost, and straight out once
        // `finished`. `progress` is on the top line ("3단계 질주").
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
        // R1157: how many the party has, on the top line from two on ("파티 3명").
        public Func<int> YardParty;

        /// <summary>R1047: the yard's menu starts a matching too (see YardStart). Null takes the block off.</summary>
        public void UseYardStart(YardStart start) => yardStart = start;

        // R1230 (the user 12-28): while a matching that has gone on for long may be asked for farther rooms too (SteamSession.CanLookFar),
        // 먼 방도 찾기 stands over 매칭 취소.
        Func<bool> yardFar;
        Action yardLookFar;
        public void UseYardFar(Func<bool> offered, Action look) { yardFar = offered; yardLookFar = look; }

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
            foreach (var crest in crests.Values) crest.Release();
            crests.Clear();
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
            if (confirm) { Ask(false); return; }
            if (!open && GamePad.BackOnly) return;   // R1233: the controller's B only goes back; its Menu button opens this
            MenuSound.Play(open ? MenuSound.Kind.Close : MenuSound.Kind.Open);
            SetOpen(!open);
        }

        // The leave question, or back from it to the menu.
        void Ask(bool leaving)
        {
            confirm = leaving;
            MenuSound.Play(leaving ? MenuSound.Kind.Open : MenuSound.Kind.Close);
        }

        void SetOpen(bool value)
        {
            if (open == value) return;
            open = value;
            confirm = false;
            shown = 0f;
            pressed.Clear();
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
            savedVisible = Cursor.visible || PadFocus.Active;   // (hidden for the controller only)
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
    }
}
