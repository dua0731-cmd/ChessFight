using System;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace ChessFight.Game
{
    /// <summary>
    /// The player's controller (R1233): an Xbox pad read through XInput (XInputPad), so the project's input settings stay as they are.
    ///
    /// In a match it answers the same questions the keyboard does (GameSettings.Held, Pressed, Move, Sprint, LookX), so both modes,
    /// the practice yard and the tutorial take it without knowing. Where the cursor is free (<see cref="InMenu"/>: the lobby, the Esc
    /// menu, the promotion cards, the match sheet) the left stick and the d-pad go from one button to the next, A presses it, B and
    /// Menu are Esc (R1237, PadFocus; until then the stick moved the cursor). The real cursor stays where it is, unseen.
    ///
    /// The buttons are fixed. Nothing is read while the window is behind another one: XInput would go on reporting.
    /// </summary>
    public static class GamePad
    {
        public const int Up = 0x1, Down = 0x2, Left = 0x4, Right = 0x8, Menu = 0x10, View = 0x20, LS = 0x40, RS = 0x80,
                         LB = 0x100, RB = 0x200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000, LT = 0x10000, RT = 0x20000;
        /// <summary>Sword Fight's ultimate (Q on the keyboard).</summary>
        public const int Ultimate = RB;

        /// <summary>Full tilt: the cameras turn by LookX times their own 2.2 degrees, so 100 is 220 degrees a second.</summary>
        const float TurnUnits = 100f, PitchShare = .6f, TurnCurve = 1.7f;
        const float ReelEvery = .12f, KeepAim = .25f, Quiet = .3f, MouseWakes = 1.5f;

        static int down, held, fresh, heldBack, carried;
        static int slot = -1, restFrame = -10, waitsFrame = -10, reelFrame = -10, sidesFrame = -10, escapeFrame = -1;
        static bool backOnly, latched, sided;
        static bool newly, spent;   // a button went down this frame; the keyboard or the mouse was taken up with a stick or a button of the pad still held
        static Vector2 left, right, aim;
        static float reelAt, aimedAt = -10f, quietUntil, mouseMoved;
        static CursorLockMode lockWas;

        /// <summary>A controller is plugged in (told while it is switched off in the settings too).</summary>
        public static bool Connected { get; private set; }
        /// <summary>The controller is what the player used last: the key marks show its buttons.</summary>
        public static bool Showing { get; private set; }
        /// <summary>The cursor is free, and the game is not merely waiting for a click to take it; or a line is being written.</summary>
        public static bool InMenu { get; private set; }
        /// <summary>A button went down or a stick is held this frame.</summary>
        public static bool Stirred { get; private set; }
        /// <summary>Any button went down this frame.</summary>
        public static bool AnyPressed => fresh != 0;
        /// <summary>The buttons that are down, for the picture of the controller (PadPage).</summary>
        public static int Buttons => down;

        static bool On => GameSettings.Bool("pad", true);
#if UNITY_EDITOR
        internal static bool Pretending => XInputPad.Pretend.HasValue;
#else
        internal const bool Pretending = false;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            down = held = fresh = heldBack = carried = 0;
            slot = escapeFrame = -1;
            restFrame = waitsFrame = reelFrame = sidesFrame = -10;
            backOnly = latched = sided = told = hid = false;
            newly = spent = holding = false;
            holdAsked = holdDone = -10;
            PadFocus.Clear();
            Connected = Showing = InMenu = Stirred = false;
            left = right = aim = Look = Vector2.zero;
            reelAt = quietUntil = mouseMoved = Reel = 0f;
            aimedAt = -10f;
            lockWas = CursorLockMode.None;
        }

        // ---------------------------------------------------------------- said by others, every frame it holds

        /// <summary>The cursor is free only until the player clicks into the game (OrbitCamera): the pad plays, it does not point.</summary>
        public static void GameWaits() => waitsFrame = Time.frameCount;
        /// <summary>The pads are somebody else's (the ragdoll lab's second player).</summary>
        public static void Rest() => restFrame = Time.frameCount;
        /// <summary>The wheel is a skill's now (the bishop's rope): d-pad up and down turn it.</summary>
        public static void TakeReel() => reelFrame = Time.frameCount;
        /// <summary>The two mouse buttons are two sides now (R1250: the bishop's rope slams an enemy to the left or the right): the left
        /// trigger is the left one's, the right trigger the right one's - otherwise it is the other way round.</summary>
        public static void TakeSides() => sidesFrame = Time.frameCount;
        /// <summary>These buttons count for nothing until they are let go.</summary>
        public static void HoldBack(int buttons)
        {
            heldBack |= buttons & down;
            held &= ~heldBack;
            fresh &= ~heldBack;
        }

        // ---------------------------------------------------------------- what the match reads

        static int ButtonOf(GameKey key)
        {
            switch (key)
            {
                case GameKey.Jump: return A;
                case GameKey.Use: return X;
                case GameKey.Skill: return Y;
                case GameKey.Shove: return Sided ? LT : RT;
                case GameKey.Grab: return Sided ? RT : LT;
                case GameKey.Sprint: return LB;
                case GameKey.Unstuck: return B;    // only a match reads it ...
                case GameKey.YardRide: return B;   // ... and this only the practice yard
                case GameKey.Sheet: return View;
                case GameKey.EmoteWheel: return Up;
                case GameKey.Tease: return Down;
                case GameKey.Spray: return Left;
                case GameKey.Talk: return Right;
                case GameKey.Chat: return RS;      // (R1237; in a menu its line is gone to and pressed)
                default: return 0;
            }
        }

        static bool Reeling => Time.frameCount - reelFrame <= 1;
        static bool Sided => Time.frameCount - sidesFrame <= 1;

        static int Live(GameKey key)
        {
            // The match sheet's button and talking go on while the sheet has the mouse (talking only when it began before).
            if (key == GameKey.Sheet) return down;
            if (key == GameKey.Talk) return InMenu ? carried : held;
            if (InMenu || GameSettings.PointerTaken) return 0;
            int live = held;
            if (GameSettings.WheelUp) live &= ~RT;
            if (Reeling) live &= ~(Up | Down);
            return live;
        }

        public static bool Held(GameKey key) => (Live(key) & ButtonOf(key)) != 0;
        public static bool Pressed(GameKey key) => key == GameKey.Chat && InMenu ? MenuPressed(RS) : (Live(key) & ButtonOf(key) & fresh) != 0;
        /// <summary>One of these buttons went down in the match (not in a menu, and not the d-pad while it is the rope's wheel).</summary>
        public static bool Pressed(int buttons) =>
            !InMenu && !GameSettings.PointerTaken && (held & fresh & buttons & (Reeling ? ~(Up | Down) : ~0)) != 0;

        /// <summary>The left stick, x right and y forward, up to 1 long.</summary>
        public static Vector2 Move => InMenu ? Vector2.zero : left;
        public static bool Sprinting => !InMenu && (latched || (held & LB) != 0);
        /// <summary>What the right stick adds to the mouse this frame (GameSettings.LookX, LookY).</summary>
        public static Vector2 Look { get; private set; }
        /// <summary>The wheel notches the d-pad stands for this frame, while a skill has the wheel.</summary>
        public static float Reel { get; private set; }

        /// <summary>Where the right stick points on the emote wheel. The last direction stays for a moment, so that the stick going
        /// back to the middle as the thumbs let go does not take the choice away.</summary>
        public static bool Pointing(out Vector2 at)
        {
            at = aim;
            return Showing && Time.unscaledTime - aimedAt < KeepAim;
        }

        // ---------------------------------------------------------------- what the menus read

        /// <summary>Esc from the pad: Menu anywhere, B where the cursor is free (LegacyKeys.Down).</summary>
        public static bool Escape => escapeFrame == Time.frameCount;
        /// <summary>That Esc was B: it goes back, and must not open a menu where there is nothing to go back from.</summary>
        public static bool BackOnly => Escape && backOnly;

        const float HoldFor = .8f, HoldQuiet = .12f;
        static int holdAsked = -10, holdDone = -10;
        static float holdFrom;
        static bool holding;

        /// <summary>
        /// B held calls a matching off (user 2026-12-30: "매칭 취소는 A로 ... 그리고 B키로 꾹 눌르면 되게 해"). A screen says so every
        /// frame its 매칭 취소 can be pressed: B then goes back as it is let go, not as it goes down, and held down it is this, true once.
        /// <paramref name="share"/>: how far it is, 0..1, for the button (WalnutPlate.Fill).
        /// </summary>
        public static bool HeldToCancel(out float share)
        {
            holdAsked = Time.frameCount;
            bool done = Time.frameCount - holdDone <= 2;
            if (done) holdDone = -10;
            share = holding ? Mathf.Clamp01((Time.unscaledTime - holdFrom - HoldQuiet) / (HoldFor - HoldQuiet)) : 0f;
            return done;
        }

        // B went back: as it goes down, or as it is let go where it can also be held.
        static bool Back()
        {
            bool asked = InMenu && Time.frameCount - holdAsked <= 2;
            if ((fresh & B) != 0 && InMenu)
            {
                if (PadFocus.Release()) return false;
                if (!asked) return true;
                holding = true;
                holdFrom = Time.unscaledTime;
                return false;
            }
            if (!holding) return false;
            if (!asked) { holding = false; return false; }   // (the matching ended meanwhile, or another window came)
            if ((held & B) == 0) { holding = false; return true; }
            if (Time.unscaledTime - holdFrom >= HoldFor) { holding = false; holdDone = Time.frameCount; }
            return false;
        }

        /// <summary>One of these buttons went down in a menu, no line being written there.</summary>
        public static bool MenuPressed(int buttons) => InMenu && Showing && !PadKeyboard.IsOpen && (fresh & buttons) != 0;
        /// <summary>One of these buttons is down in a menu.</summary>
        public static bool MenuHeld(int buttons) => InMenu && Showing && !PadKeyboard.IsOpen && (held & buttons) != 0;
        /// <summary>The right stick in a menu (what turns the piece on show).</summary>
        public static Vector2 MenuStick => InMenu && Showing && !PadKeyboard.IsOpen ? right : Vector2.zero;

        // ---------------------------------------------------------------- the names on the key marks

        /// <summary>The left stick as a key mark.</summary>
        public const string StickName = "LS";
        public static string ReelName => Loc.F("십자 {0}", "↑↓");
        /// <summary>The ultimate's mark: Q whatever the settings bind (SwordFightMatch), or the pad's button.</summary>
        public static string UltimateName => Showing ? NameOf(Ultimate) : "Q";

        /// <summary>Null for an action no button does.</summary>
        public static string NameOf(GameKey key)
        {
            switch (key)
            {
                case GameKey.Forward: return StickName + " ↑";
                case GameKey.Back: return StickName + " ↓";
                case GameKey.Left: return StickName + " ←";
                case GameKey.Right: return StickName + " →";
                default: return NameOf(ButtonOf(key));
            }
        }

        public static string NameOf(int button)
        {
            switch (button)
            {
                case A: return "A";
                case B: return "B";
                case X: return "X";
                case Y: return "Y";
                case LB: return "LB";
                case RB: return "RB";
                case LT: return "LT";
                case RT: return "RT";
                case LS: return "L3";
                case RS: return "R3";
                case View: return "View";
                case Menu: return "Menu";
                case Up: return Loc.F("십자 {0}", "↑");
                case Down: return Loc.F("십자 {0}", "↓");
                case Left: return Loc.F("십자 {0}", "←");
                case Right: return Loc.F("십자 {0}", "→");
                default: return null;
            }
        }

        // ---------------------------------------------------------------- the frame (GamePadDriver, before everything else)

        internal static void Frame()
        {
            var pad = Time.frameCount - restFrame > 1 ? Take() : default;
            Tell();
#if UNITY_EDITOR
            if (pad.connected && On && !Pretending)
            {
                if (!Application.isFocused) WakeGameView(pad);
                else { heldBack |= asleep; asleep = 0; }
            }
#endif
            bool listens = pad.connected && On && (Application.isFocused || Pretending);
            if (!listens) pad = default;

            int before = down;
            down = pad.buttons | (Pulled(pad.leftTrigger, LT, before) ? LT : 0) | (Pulled(pad.rightTrigger, RT, before) ? RT : 0);
            float dead = Mathf.Clamp(GameSettings.Float("paddead", 20f), 5f, 50f) / 100f;
            left = Tilt(pad.rawLeft, dead);
            right = Tilt(pad.rawRight, dead);
            fresh = down & ~before;
            newly = fresh != 0;
            Stirred = fresh != 0 || left.sqrMagnitude > .02f || right.sqrMagnitude > .02f;

            // Into the game with a button still down (the A that pressed 계속하기): not a jump until it is pressed again.
            bool menu = Cursor.lockState != CursorLockMode.Locked && Time.frameCount - waitsFrame > 1 || PadKeyboard.IsOpen;
            if (menu != InMenu)
            {
                InMenu = menu;
                if (menu) carried = before & Right & ~heldBack;
                else heldBack |= down & before;
            }
            // The triggers change places, or back: one still pulled (for the throw) is not a slam until it is pulled again.
            if (sided != Sided)
            {
                sided = !sided;
                heldBack |= down & before & (LT | RT);
            }
            heldBack &= down;
            carried &= down;
            held = down & ~heldBack;
            fresh &= held;

            escapeFrame = -1;
            if (!listens) holding = false;
            bool back = !PadKeyboard.IsOpen && Back();
            if (back || !PadKeyboard.IsOpen && (fresh & Menu) != 0)
            {
                escapeFrame = Time.frameCount;
                backOnly = (fresh & Menu) == 0;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if ((fresh & LS) != 0 && !InMenu) latched = !latched;
            if (InMenu || left == Vector2.zero) latched = false;
            if (right.sqrMagnitude > .02f)
            {
                aim = right;
                aimedAt = Time.unscaledTime;
            }
            Turn(dt);
            Wind();
            LastUsed(listens);
            if (PadKeyboard.IsOpen && !Showing) PadKeyboard.Dropped();
            PadFocus.Frame(listens && InMenu && Showing, held, fresh, left, right, dt);
        }

        static bool told;
        // One line in the console (and so in a player's log) when the controller comes or goes.
        static void Tell()
        {
            if (told == Connected) return;
            told = Connected;
            Debug.Log(told ? "[ChessFight] 컨트롤러 연결됨" + (On ? "" : " (설정에서 꺼져 있음)") : "[ChessFight] 컨트롤러 연결 끊김");
        }

#if UNITY_EDITOR
        static int asleep;   // the buttons that are down while the Game view is not the chosen window
        /// <summary>
        /// The editor says the game has the focus only while the Game view is the chosen window: after Play without a click in it, or a
        /// click in the Inspector, the pad did nothing (user 2026-12-30). A button pressed while the editor is in front chooses the Game
        /// view, as a click in it would; that press does nothing else.
        /// </summary>
        static void WakeGameView(XInputPad.Pad pad)
        {
            int now = pad.buttons | (pad.leftTrigger > .5f ? LT : 0) | (pad.rightTrigger > .5f ? RT : 0), pressed = now & ~asleep;
            asleep = now;
            if (pressed == 0 || !UnityEditorInternal.InternalEditorUtility.isApplicationActive) return;
            var view = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (view != null) UnityEditor.EditorWindow.FocusWindowIfItsOpen(view);
        }
#endif

        // The pad in use, while it is there; else the first one plugged in, and another as soon as a button of it is pressed.
        static XInputPad.Pad Take()
        {
            XInputPad.Poll();
            if (slot >= 0 && !XInputPad.Get(slot).connected) slot = -1;
            for (int i = 0; i < XInputPad.MaxPads; i++)
            {
                var other = XInputPad.Get(i);
                if (other.connected && i != slot && (slot < 0 || (other.buttons != 0 && down == 0))) slot = i;
            }
            Connected = slot >= 0;
            return slot >= 0 ? XInputPad.Get(slot) : default;
        }

        static bool Pulled(float trigger, int bit, int before) => trigger > ((before & bit) != 0 ? .35f : .5f);

        static Vector2 Tilt(Vector2 raw, float dead)
        {
            float m = raw.magnitude;
            if (m <= dead) return Vector2.zero;
            return raw / m * Mathf.Clamp01((m - dead) / (.95f - dead));   // (.95: a worn stick does not reach the rim)
        }

        static void Turn(float dt)
        {
            Look = Vector2.zero;
            if (InMenu || right == Vector2.zero) return;
            float m = right.magnitude;
            Vector2 way = right / m * (Mathf.Pow(m, TurnCurve) * TurnUnits * dt * Mathf.Clamp(GameSettings.Float("padsens", 1f), .1f, 3f));
            way.y *= PitchShare * (GameSettings.Bool("padinvert", false) ? -1f : 1f);
            Look = way;
        }

        static void Wind()
        {
            Reel = 0f;
            int way = Reeling && !InMenu ? ((held & Up) != 0 ? 1 : 0) - ((held & Down) != 0 ? 1 : 0) : 0;
            if (way == 0) { reelAt = 0f; return; }
            if (Time.unscaledTime < reelAt) return;
            Reel = way;
            reelAt = Time.unscaledTime + ReelEvery;
        }

        // Which of the two the player used last: any key of the keyboard is the keyboard's, as is the mouse; any button or a tilted stick
        // is the pad's, at once (user 2026-12-30). A stick still held as a key went down says nothing until it was let go: the marks
        // would jump back and forth. The mouse says nothing for a moment after the cursor was taken or given back: that movement is not
        // the player's.
        static void LastUsed(bool listens)
        {
            if (Cursor.lockState != lockWas)
            {
                lockWas = Cursor.lockState;
                quietUntil = Time.unscaledTime + Quiet;
            }
            bool holds = Stirred || down != 0;
            if (!holds || newly) spent = false;
            if (newly) { mouseMoved = 0f; Show(true); return; }
            if (Showing && (!listens || KeyPressed())) { spent = holds; Show(false); return; }
            if (holds) { if (!spent) { mouseMoved = 0f; Show(true); } return; }
            if (Showing && MouseUsed()) Show(false);
        }

        static void Show(bool pad)
        {
            if (Showing == pad) return;
            Showing = pad;
            mouseMoved = 0f;
            if (!pad) ShowCursor();
            GameSettings.MarksChanged();
        }

        static string composed = "";
        static bool KeyPressed()
        {
#if UNITY_EDITOR
            if (LegacyKeys.PretendFrame == Time.frameCount) return true;
#endif
            try
            {
                // (a syllable being written may come as no key at all)
                string writing = Input.compositionString;
                bool wrote = writing != composed && writing != "";
                composed = writing;
                if (wrote) return true;
                if (!Input.anyKeyDown) return false;
                for (var key = KeyCode.Mouse0; key <= KeyCode.Mouse6; key++) if (Input.GetKeyDown(key)) return false;
                // (Unity's own word of the same pad may come a frame later than XInput's)
                for (var key = KeyCode.JoystickButton0; key <= KeyCode.JoystickButton19; key++) if (Input.GetKeyDown(key)) return false;
                return true;
            }
            catch (InvalidOperationException) { return false; }
        }

        static bool MouseUsed()
        {
            if (Time.unscaledTime < quietUntil) { mouseMoved = 0f; return false; }
            try
            {
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.mouseScrollDelta.y != 0f) return true;
                mouseMoved = Mathf.Max(0f, mouseMoved - Time.unscaledDeltaTime) + Mathf.Abs(Input.GetAxisRaw("Mouse X")) + Mathf.Abs(Input.GetAxisRaw("Mouse Y"));
            }
            catch (Exception) { return false; }   // (as GameSettings.Axis)
            return mouseMoved > MouseWakes;
        }

        // ---------------------------------------------------------------- the cursor

        // The pad neither moves the real cursor nor presses its button (user 2026-12-30: "마우스가 같이 따라가면서 패드랑 같이 움직였어"):
        // hidden or not, it stays where the player left it. PadFocus sends what is chosen its presses.
        static bool hid;

        /// <summary>At the end of every frame (PadRing): others show the cursor each frame a menu is up.</summary>
        internal static void HideCursor()
        {
            if (!PadFocus.Active) return;
            hid = true;
            Cursor.visible = false;
        }

        // The mouse or the keyboard was taken up again.
        static void ShowCursor()
        {
            if (hid && Cursor.lockState != CursorLockMode.Locked) Cursor.visible = true;
            hid = false;
        }

        // ---------------------------------------------------------------- UI Toolkit's own reading of the pad

        /// <summary>
        /// Unity's Input Manager gives the pad's A and the stick to UI Toolkit as well (Submit, Cancel, Horizontal and Vertical), which
        /// moves the focus about and presses the focused button: one A would press the button under the cursor and the focused one.
        /// While the pad is in use those events go no further. The keyboard's are left alone.
        /// </summary>
        public static void GuardFocus(VisualElement root)
        {
            if (root == null) return;
            if (root.panel != null) { Guard(root.panel.visualTree); return; }
            EventCallback<AttachToPanelEvent> once = null;
            once = _ =>
            {
                root.UnregisterCallback(once);
                if (root.panel != null) Guard(root.panel.visualTree);
            };
            root.RegisterCallback(once);
        }

        static void Guard(VisualElement top)
        {
            top.RegisterCallback<NavigationSubmitEvent>(Stop, TrickleDown.TrickleDown);
            top.RegisterCallback<NavigationCancelEvent>(Stop, TrickleDown.TrickleDown);
            top.RegisterCallback<NavigationMoveEvent>(Stop, TrickleDown.TrickleDown);
        }

        static void Stop(EventBase e)
        {
            if (!Showing) return;
            e.StopImmediatePropagation();
            (e.currentTarget as VisualElement)?.focusController?.IgnoreEvent(e);
        }
    }

    /// <summary>Reads the pad once a frame before anything asks for it (GamePad.Frame).</summary>
    [DefaultExecutionOrder(-20000)]
    public sealed class GamePadDriver : MonoBehaviour
    {
        static GamePadDriver instance;

        public static void Ensure()
        {
            if (instance != null) return;
            var host = new GameObject("Game Pad");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<GamePadDriver>();
        }

        void Start() => PadRing.Ensure();
        void Update() => GamePad.Frame();
        void OnApplicationFocus(bool focused) { if (!focused) PadFocus.LetGo(); }
        void OnDisable() => PadFocus.LetGo();
    }
}
