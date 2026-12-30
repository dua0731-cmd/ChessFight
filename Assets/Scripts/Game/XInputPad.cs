using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// Minimal XInput reader (Windows) so the game (GamePad) and the lab support gamepads without
    /// changing the project's input settings.
    /// </summary>
    public static class XInputPad
    {
        public const ushort Up = 0x0001, Down = 0x0002, Left = 0x0004, Right = 0x0008;
        public const ushort Start = 0x0010, Back = 0x0020, LeftThumb = 0x0040, RightThumb = 0x0080;
        public const ushort LB = 0x0100, RB = 0x0200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;
        public const int MaxPads = 4;

        public struct Pad
        {
            public bool connected;
            public ushort buttons;
            public Vector2 left;
            public Vector2 right;
            /// <summary>The sticks as they stand, without the dead zone.</summary>
            public Vector2 rawLeft, rawRight;
            public float leftTrigger;
            public float rightTrigger;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativeGamepad
        {
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX;
            public short sThumbLY;
            public short sThumbRX;
            public short sThumbRY;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativeState
        {
            public uint dwPacketNumber;
            public NativeGamepad Gamepad;
        }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        static extern int GetState14(int index, out NativeState state);

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
        static extern int GetState910(int index, out NativeState state);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryW(string path);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr library, string name);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetStateCall(int index, out NativeState state);

        static GetStateCall own;
        static bool ownTried;
        static readonly bool[] byOwn = new bool[MaxPads];   // the slots the copy answers for

        // Windows' XInput under another name, which Steam leaves alone. Written once into the game's own temporary folder, and again
        // when it is not byte for byte what this Windows has.
        static GetStateCall Own()
        {
            if (ownTried) return own;
            ownTried = true;
            try
            {
                byte[] windows = File.ReadAllBytes(Path.Combine(Environment.SystemDirectory, "xinput1_4.dll"));
                string path = Path.Combine(Application.temporaryCachePath, "chessfight_pad.dll");
                if (!File.Exists(path) || !Same(File.ReadAllBytes(path), windows)) File.WriteAllBytes(path, windows);
                IntPtr library = LoadLibraryW(path), call = library == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(library, "XInputGetState");
                if (call != IntPtr.Zero) own = Marshal.GetDelegateForFunctionPointer<GetStateCall>(call);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { }
            if (own == null) Debug.LogWarning("[ChessFight] 컨트롤러를 Steam과 따로 읽지 못합니다.");
            return own;
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
#endif

        /// <summary>
        /// The game runs under Steam's test App ID (NetworkRuntime says so once Steam is up). From SteamAPI.Init on Steam answers XInput
        /// in the game's place, and that App ID's controller layout is not an Xbox pad: every slot is empty, in the editor and in builds
        /// (user 2026-12-30). Then an empty slot is asked again of Windows itself. Under an App ID of the game's own Steam hands its pad
        /// over as an Xbox one, with the player's own Steam layout, and that is the one to read.
        /// </summary>
        public static bool PastSteam;

        static int api; // 0 untried, 1 xinput1_4, 2 xinput9_1_0, -1 unavailable
        static readonly Pad[] current = new Pad[MaxPads];
        static readonly Pad[] previous = new Pad[MaxPads];
        static readonly int[] nextProbeFrame = new int[MaxPads];
        static int polledFrame = -1;
#if UNITY_EDITOR
        /// <summary>A pad a check holds in place of the real ones (LobbyTabsCapture); GamePad leaves the real cursor alone meanwhile.</summary>
        public static Pad? Pretend;
#endif

        public static void Poll()
        {
            if (polledFrame == Time.frameCount) return;
            polledFrame = Time.frameCount;
            for (int i = 0; i < MaxPads; i++)
            {
                previous[i] = current[i];
                // Polling an empty slot is slow in XInput, so probe disconnected pads only once a second, one slot a frame.
                if (!current[i].connected && Time.frameCount < nextProbeFrame[i]) continue;
                current[i] = Read(i);
                if (!current[i].connected) nextProbeFrame[i] = Time.frameCount + 60 + 7 * i;
            }
        }

        public static Pad Get(int index)
        {
            Poll();
#if UNITY_EDITOR
            if (Pretend.HasValue) return index == 0 ? Pretend.Value : default;
#endif
            return current[index];
        }

        public static bool Held(int index, ushort button)
        {
            Poll();
            return current[index].connected && (current[index].buttons & button) != 0;
        }

        public static bool Pressed(int index, ushort button)
        {
            Poll();
            return current[index].connected && (current[index].buttons & button) != 0 && (previous[index].buttons & button) == 0;
        }

        /// <summary>The right trigger went past halfway this frame (a trigger has no button bit).</summary>
        public static bool RightTriggerPressed(int index)
        {
            Poll();
            return current[index].connected && current[index].rightTrigger > 0.5f && previous[index].rightTrigger <= 0.5f;
        }

        static Pad Read(int index)
        {
            var pad = new Pad();
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (api < 0) return pad;
            NativeState state = default;
            int result = -1;
            if (PastSteam && byOwn[index] && own != null) result = own(index, out state);
            if (result == 0) return Of(state);
            byOwn[index] = false;
            if (api == 0 || api == 1)
            {
                try
                {
                    result = GetState14(index, out state);
                    api = 1;
                }
                catch (Exception)
                {
                    api = 2;
                }
            }
            if (api == 2)
            {
                try
                {
                    result = GetState910(index, out state);
                }
                catch (Exception)
                {
                    api = -1;
                }
            }
            if (result != 0 && PastSteam && Own() != null)
            {
                result = own(index, out state);
                byOwn[index] = result == 0;
            }
            if (result == 0) return Of(state);
#endif
            return pad;
        }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        static Pad Of(NativeState state)
        {
            var pad = new Pad { connected = true };
            pad.buttons = state.Gamepad.wButtons;
            pad.left = Stick(state.Gamepad.sThumbLX, state.Gamepad.sThumbLY);
            pad.right = Stick(state.Gamepad.sThumbRX, state.Gamepad.sThumbRY);
            pad.rawLeft = new Vector2(state.Gamepad.sThumbLX / 32767f, state.Gamepad.sThumbLY / 32767f);
            pad.rawRight = new Vector2(state.Gamepad.sThumbRX / 32767f, state.Gamepad.sThumbRY / 32767f);
            pad.leftTrigger = state.Gamepad.bLeftTrigger / 255f;
            pad.rightTrigger = state.Gamepad.bRightTrigger / 255f;
            return pad;
        }
#endif

        static Vector2 Stick(short x, short y)
        {
            var v = new Vector2(x / 32767f, y / 32767f);
            float m = v.magnitude;
            const float dead = 0.24f;
            if (m < dead) return Vector2.zero;
            return v / m * Mathf.Min(1f, (m - dead) / (1f - dead));
        }
    }
}
