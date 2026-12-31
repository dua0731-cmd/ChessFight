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

        // R1261: in the menus' and the HUD's look ("비스듬한 호두나무", R1185). Sizes in units of the 1280 x 720 canvas: a tile, its
        // picture (the shop's, 16 : 9), and how far the tiles' middles stand from the screen's middle, wider than high.
        const float TileWide = 118f, TileTall = 88f, PictureTall = 62f, Across = 158f, Up = 126f;

        void OnGUI()
        {
            if (!open || Event.current.type != EventType.Repaint) return;
            GUI.depth = -6;   // over the notices in the middle (PawnRushTeaseHud, -5)
            float s = HudGlass.Scale, x = Screen.width * .5f, y = Screen.height * .5f;
            var old = GUI.color;
            float shown = Mathf.Clamp01((Time.unscaledTime - openedAt) / .08f), grown = Mathf.Lerp(.86f, 1f, shown);
            GUI.color = new Color(1f, 1f, 1f, shown);

            // the picked one last, over its neighbours
            for (int i = 0; i < places.Length; i++) if (i != at) Tile(i, x, y, grown, s);
            if (at >= 0) Tile(at, x, y, grown, s);

            // where the mouse points, in the middle: letting go here picks nothing
            HudGlass.Disc(x, y + 2f * s, 21f * s, new Color(.08f, .03f, 0f, .45f));
            HudGlass.Disc(x, y, 20f * s, HudGlass.Cream);
            HudGlass.Disc(x, y, 18f * s, HudGlass.Ebony);
            var dot = Vector2.ClampMagnitude(pointer, 1f) * 12f * s;
            HudGlass.Disc(x + dot.x, y - dot.y, 4.5f * s, at >= 0 ? HudGlass.Amber : HudGlass.Soft);

            bool nothing = at >= 0 && places[at] == 0;
            Below(nothing ? Loc.T("상점에서 채울 수 있습니다")
                : GamePad.Showing ? Loc.F("놓으면 실행   {0}로 연타", GamePad.NameOf(GamePad.RT)) : Loc.T("놓으면 실행   좌클릭으로 연타"), x, y, s);
            GUI.color = old;
        }

        void Tile(int i, float x, float y, float grown, float s)
        {
            float turn = i * 2f * Mathf.PI / places.Length;
            bool on = i == at, empty = places[i] == 0;
            float k = on ? 1.1f : 1f;
            if (on && playedAt >= 0f) k += .1f * Mathf.Clamp01(1f - (Time.unscaledTime - playedAt) / .15f);   // each click is felt
            float u = s * k;
            var r = new Rect(x + Mathf.Sin(turn) * Across * grown * s - TileWide * .5f * u, y - Mathf.Cos(turn) * Up * grown * s - TileTall * .5f * u, TileWide * u, TileTall * u);

            HudGlass.Dusk(r, 8f * s, 4f * s, .5f);
            if (on && !empty) HudGlass.Halo(r, 10f * s, 0f, new Color(1f, .76f, .22f, .65f));
            HudGlass.Plate(r, on && !empty ? HudGlass.Wood.Gold : empty ? HudGlass.Wood.Ebony : HudGlass.Wood.Walnut, s, 3f * s);

            string name = Loc.T("빈칸");
            if (!empty)
            {
                int item = CourtInventory.Show(CourtInventory.PageOf(piece), places[i]);
                name = CourtCloset.Name(item);
                // the board's square behind it, as on the shop's shelf
                var square = new Rect(r.x + 4f * u, r.y + 4f * u, r.width - 8f * u, PictureTall * u);
                HudGlass.Slant(square, r, HudGlass.Lean, on ? HudGlass.Hex(0xFFF0C8) : HudGlass.Hex(i % 2 == 0 ? 0xC8935A : 0xA9713E));
                HudGlass.Image(square, GoodsPictures.Of(item));
            }
            var row = empty ? r : new Rect(r.x, r.y + (4f + PictureTall) * u, r.width, (TileTall - PictureTall - 7f) * u);
            // (letters keep their size as the tile swells: a dynamic font makes a texture for each size)
            float size = 12f * s, room = r.width - 14f * u, wide = HudGlass.Width(name, HudGlass.Body, size, true);
            if (wide > room) size = Mathf.Max(9f * s, Mathf.Floor(size * room / wide));
            HudGlass.Text(row, HudGlass.Fit(name, room, size), HudGlass.Body, size, on && !empty ? HudGlass.Ink : empty ? HudGlass.Soft : HudGlass.Ivory, TextAnchor.MiddleCenter, true);

            int key = i + 1;
            if (!GamePad.Showing && (empty || CourtCloset.NativeKey(piece, key) == places[i]))
                HudGlass.KeyCap(new Rect(r.x + 1f * s, r.y - 8f * s, 40f * s, 18f * s), "Ctrl+" + key, s, 9.6f);
        }

        static void Below(string text, float x, float y, float s)
        {
            float size = 12f * s, wide = HudGlass.Width(text, HudGlass.Body, size, true) + 34f * s;
            var r = new Rect(x - wide * .5f, y + 162f * s, wide, 28f * s);
            HudGlass.Dusk(r, 7f * s, 3f * s, .4f);
            HudGlass.Plate(r, HudGlass.Wood.Ebony, s);
            HudGlass.Text(r, text, HudGlass.Body, size, HudGlass.Ivory, TextAnchor.MiddleCenter, true);
        }
    }
}
