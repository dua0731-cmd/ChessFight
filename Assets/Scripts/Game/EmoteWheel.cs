using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// The emote wheel (R1220; dy 2026-12-28: "감정 표현은 연타하면서 약 올리는 것도 중요한 요소라서 ... 물결표로도 파일 메뉴가 뜨게 하고"),
    /// beside the Ctrl+number keys, which stay as they are. While its key (GameKey.EmoteWheel, ~) is held the piece's five
    /// places stand round the middle of the screen in the order of its Ctrl keys (CourtInventory.Wheel). The mouse points at
    /// one instead of turning the camera; letting the key go plays it. A left click plays it with the wheel still up, as often
    /// as it is clicked, and the letting go then plays nothing more. Back in the middle nothing is picked.
    ///
    /// Moving, jumping and holding on (the right button) go on under it; only the left button is the wheel's
    /// (GameSettings.WheelClick). A pick goes where a Ctrl key's goes (EmoteKeys.Pressed), so nothing new is sent online.
    /// On the controller (R1233) d-pad up holds it, the right stick points and RT is the click.
    /// It opens only where the game reads the emote keys and the player has a piece that has emotes.
    /// </summary>
    [DefaultExecutionOrder(-10000)]   // before anything reads the keys of the frame
    public sealed class EmoteWheel : MonoBehaviour
    {
        /// <summary>How far the mouse goes from the middle to the rim, in the camera's units, and the still part in the middle.</summary>
        const float Travel = 6f, Still = .3f;

        static EmoteWheel instance;
        static int pick, pickFrame = -1;

        /// <summary>The emote (native slot 1..5) picked on the wheel in this frame, 0 for none.</summary>
        public static int Picked => pickFrame == Time.frameCount ? pick : 0;

        bool open, clicked;
        Vector2 pointer;
        PieceKind piece;
        int[] places;
        int at = -1;
        float openedAt, playedAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            pickFrame = -1;
            GameSettings.WheelUp = GameSettings.WheelClick = false;
            var holder = new GameObject("EmoteWheel");
            DontDestroyOnLoad(holder);
            instance = holder.AddComponent<EmoteWheel>();
        }

        static bool Usable =>
            Application.isFocused && Cursor.lockState == CursorLockMode.Locked && !EmoteKeys.Blocked && !LoadingScreenView.Showing
            && Time.frameCount - EmoteKeys.AskedFrame <= 2 && EmoteKeys.PlayerHere != null && EmoteKeys.PlayerHere();

        void Update()
        {
            bool left = Input.GetMouseButton(0);
            if (!left) GameSettings.WheelClick = false;
            if (!Usable) { Close(); return; }
            if (!open)
            {
                if (GameSettings.Pressed(GameKey.EmoteWheel)) Open();
                return;
            }
            var now = EmoteKeys.PlayerPiece?.Invoke() ?? piece;
            if (now != piece) { Close(); return; }   // promoted under it: not the emote that was pointed at

            if (GamePad.Showing) pointer = GamePad.Pointing(out var stick) ? stick : Vector2.zero;
            else pointer = Vector2.ClampMagnitude(pointer + GameSettings.PointerMove / Travel, 1f);
            at = EmoteSlots.PlaceAt(pointer.x, pointer.y, places.Length, Still);
            if (Input.GetMouseButtonDown(0))
            {
                GameSettings.WheelClick = true;
                if (Play()) clicked = true;
            }
            else if (GamePad.Pressed(GamePad.RT) && Play()) clicked = true;
            if (GameSettings.Held(GameKey.EmoteWheel)) return;
            if (!clicked) Play();
            Close();
        }

        void Open()
        {
            piece = EmoteKeys.PlayerPiece?.Invoke() ?? PieceKind.Pawn;
            if (!EmoteSlots.HasEmotes(piece)) return;
            places = CourtCloset.Wheel(piece);
            open = GameSettings.WheelUp = true;
            clicked = false;
            pointer = Vector2.zero;
            at = -1;
            openedAt = Time.unscaledTime;
            playedAt = -1f;
        }

        bool Play()
        {
            if (at < 0 || places[at] == 0) return false;
            pick = places[at];
            pickFrame = Time.frameCount;
            playedAt = Time.unscaledTime;
            return true;
        }

        void Close()
        {
            if (!open) return;
            open = GameSettings.WheelUp = false;
            GamePad.HoldBack(GamePad.RT);   // still down from the wheel: not a dive
        }

        void OnDisable()
        {
            Close();
            GameSettings.WheelClick = false;
        }

        void OnGUI()
        {
            if (!open || Event.current.type != EventType.Repaint) return;
            GUI.depth = -6;   // over the notices in the middle (PawnRushTeaseHud, -5)
            float s = HudGlass.Scale, x = Screen.width * .5f, y = Screen.height * .5f;
            var old = GUI.color;
            float shown = Mathf.Clamp01((Time.unscaledTime - openedAt) / .08f);
            GUI.color = new Color(1f, 1f, 1f, shown);

            HudGlass.Disc(x, y, 176f * s, HudGlass.Alpha(HudGlass.Glass, .55f));
            int page = CourtInventory.PageOf(piece);
            for (int i = 0; i < places.Length; i++)
            {
                float turn = i * 2f * Mathf.PI / places.Length;
                float px = x + Mathf.Sin(turn) * 116f * s, py = y - Mathf.Cos(turn) * 116f * s;
                bool on = i == at, empty = places[i] == 0;
                float size = (on ? 52f : 46f) * s;
                if (on && playedAt >= 0f) size += 6f * s * Mathf.Clamp01(1f - (Time.unscaledTime - playedAt) / .15f);
                HudGlass.Disc(px, py, size, on && !empty ? HudGlass.Gold : HudGlass.Line);
                HudGlass.Disc(px, py, size - (on ? 3f : 1.5f) * s, HudGlass.Hex(on ? 0x3B322A : 0x17120E, .96f));
                if (!empty)
                {
                    // (the shop's pictures are wide: the middle of them, cut to the disc)
                    float half = size - 4f * s;
                    HudGlass.Image(new Rect(px - half, py - half, half * 2f, half * 2f), GoodsPictures.Of(CourtInventory.Show(page, places[i])),
                        on ? 1f : .8f, 1f, half, ScaleMode.ScaleAndCrop);
                }
                int key = i + 1;
                if (!GamePad.Showing && (empty || CourtCloset.NativeKey(piece, key) == places[i]))
                    HudGlass.KeyCap(new Rect(px - 23f * s, py + 34f * s, 46f * s, 19f * s), "Ctrl+" + key, s, 10f);
            }

            if (at >= 0)
            {
                bool empty = places[at] == 0;
                string name = empty ? Loc.T("빈칸") : CourtCloset.Name(CourtInventory.Show(page, places[at]));
                HudGlass.Text(new Rect(x - 60f * s, y - 14f * s, 120f * s, 28f * s), HudGlass.Fit(name, 116f * s, 15f * s), HudGlass.Body, 15f * s,
                    empty ? HudGlass.Alpha(HudGlass.Ivory, .6f) : HudGlass.Ivory, TextAnchor.MiddleCenter, true);
                if (empty) Below(Loc.T("상점에서 채울 수 있습니다"), x, y, s);
            }
            else HudGlass.Disc(x + pointer.x * 30f * s, y - pointer.y * 30f * s, 4f * s, HudGlass.Gold);
            if (at < 0 || places[at] != 0) Below(GamePad.Showing ? Loc.F("놓으면 실행   {0}로 연타", GamePad.NameOf(GamePad.RT)) : Loc.T("놓으면 실행   좌클릭으로 연타"), x, y, s);
            GUI.color = old;
        }

        static void Below(string text, float x, float y, float s) =>
            HudGlass.Text(new Rect(x - 240f * s, y + 184f * s, 480f * s, 24f * s), text, HudGlass.Body, 14f * s, HudGlass.Ivory,
                TextAnchor.MiddleCenter, true, 0f, true);
    }
}
