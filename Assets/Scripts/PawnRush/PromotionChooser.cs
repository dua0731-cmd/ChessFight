using System;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The promotion choice (R130, user: "로그라이크 게임처럼 기물 목록이 화면에 UI로 보이고, 그 중에서 선택"): when this
    // PC's pawn has held a promotion pad (StationPromotion), four cards slide up - queen, rook, bishop, knight, each
    // with its Pawn Rush skill - and the player picks one with 1-4 or a click. The pawn keeps moving meanwhile;
    // after ChooseSeconds the host picks at random.
    //
    // Offline and on the host the answer goes straight to the pad (StationPromotion.Choose); a client hands it to
    // the match link (Asked), which sends it in its input to the host.
    public sealed class PromotionChooser : MonoBehaviour
    {
        // A client's answer, for the match link to send (the piece). Null offline and on the host.
        public static Action<PieceKind> Asked;

        static PromotionChooser current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Asked = null;
            current = null;
        }

        public static void Ensure()
        {
            if (current != null || !Application.isPlaying) return;
            current = new GameObject("Promotion chooser").AddComponent<PromotionChooser>();
        }

        StationPromotion pad;
        float openedAt, askedAt = -10f;
        PieceKind asked;
        // R1134: the choice under way - its pad from the first moment to the last, the cards up or an answer on its way -, since
        // when, and how many more times its answer is sent again.
        StationPromotion choice;
        float choiceAt;
        bool answered;
        int again;
        const float AnswerWait = 1.5f;
        const int Again = 6;
        bool cursorTaken;
        CursorLockMode savedLock;
        bool savedVisible;
        GUIStyle title, name, skill, line, key;
        Texture2D white;

        // The pad on which this PC's own pawn chooses (the host's word on a client).
        static StationPromotion Mine() => StationPromotion.ChoosingFor(MiniGameBase.LocalDriver);

        void Update()
        {
            var now = Mine();
            if (now != choice)
            {
                choice = now;
                choiceAt = Time.time;
                answered = false;
                again = Again;
            }
            // A client's answer is on its way: hide the cards until the host's state catches up.
            if (now != null && answered)
            {
                if (Time.time - askedAt < AnswerWait) now = null;
                // R1134: not taken - it went with a host that has gone (the next one never heard it): said again, to whoever
                // hosts now, this PC perhaps. The cards came up a second time with ten new seconds on them while the pad's own ran
                // out, and a piece at random came of the choice. (A piece refused for good is not offered any more: the cards.)
                else if (again > 0 && PawnRushPromoTeam.Offered(now, asked))
                {
                    again--;
                    Answer(asked);
                    now = null;
                }
                else answered = false;
            }
            if (now != pad)
            {
                pad = now;
                openedAt = Time.time;
                // 11-22: the charge resolving (sfx_promo_ready, the charge's mallet voice) in place of the coin-like sfx_mg_quarter
                if (pad != null) ArenaFx.Sfx("sfx_promo_ready", pad.transform.position, twoD: true);
            }
            if (pad == null) { GiveCursorBack(); return; }
            TakeCursor();
            for (int i = 0; i < PawnRushPromotion.Pieces.Length && !EmoteKeys.CtrlHeld; i++)   // Ctrl+number is an emote (R967)
                if ((LegacyKeys.Down(KeyCode.Alpha1 + i) || LegacyKeys.Down(KeyCode.Keypad1 + i))
                    && PawnRushPromoTeam.Offered(pad, PawnRushPromotion.Pieces[i])) Pick(PawnRushPromotion.Pieces[i]);   // (12-05 fun test: a held piece's card is shut)
        }

        void Pick(PieceKind piece)
        {
            if (pad == null) return;
            Answer(piece);
            // 11-22 (user "기물 바뀌는 소리도 지금 차오르는 소리랑 맞춰 동전 소리 말고"): the change, in the charge's voice
            ArenaFx.Sfx("sfx_promo_change", pad.transform.position, twoD: true);
            pad = null;
            GiveCursorBack();
        }

        void Answer(PieceKind piece)
        {
            if (!MiniGameBase.Remote) { StationPromotion.Choose(MiniGameBase.LocalDriver, piece); return; }
            Asked?.Invoke(piece);
            askedAt = Time.time;
            asked = piece;
            answered = true;
        }

        // A free mouse while the cards are up (so they can be clicked), given back as it was.
        //
        // R679 (user after the 6 vs 6 test: "승격발판 마우스로도 선택 가능하게"): the mouse is the cards' meanwhile
        // (GameSettings.PointerTaken, as for the menu and the match sheet). Without it the camera locked the cursor
        // again on the very click that meant a card (OrbitCamera), the pointer jumped to the middle of the screen -
        // the gap between the second and third card - and the same click dived: a card could never be clicked.
        // Every frame, not once: whatever locks the cursor under the cards (the menu closing, the window coming
        // back to the front) would leave them unclickable for the rest of the ten seconds.
        void TakeCursor()
        {
            if (!cursorTaken)
            {
                cursorTaken = true;
                savedLock = Cursor.lockState;
                savedVisible = Cursor.visible;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameSettings.PointerTaken = true;
        }

        void GiveCursorBack()
        {
            if (!cursorTaken) return;
            cursorTaken = false;
            // The menu or the match sheet, opened over the cards, holds the mouse on.
            if (GameMenu.IsOpen || VoiceHud.SheetOpen) return;
            GameSettings.PointerTaken = false;
            if (savedLock == CursorLockMode.Locked && !Application.isFocused) return;
            Cursor.lockState = savedLock;
            Cursor.visible = savedVisible;
        }

        void OnDisable() => GiveCursorBack();

        void OnGUI()
        {
            if (pad == null) return;
            if (title == null)
            {
                var font = RuntimePanels.KoreanFont;
                title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 26, alignment = TextAnchor.MiddleCenter, richText = true };
                name = new GUIStyle(title) { fontSize = 30 };
                skill = new GUIStyle(title) { fontSize = 18 };
                line = new GUIStyle(title) { fontSize = 14, wordWrap = true };
                key = new GUIStyle(title) { fontSize = 20 };
                white = Texture2D.whiteTexture;
            }
            float t = Mathf.Clamp01((Time.time - openedAt) / .25f);
            float rise = (1f - t) * 60f;
            int n = PawnRushPromotion.Pieces.Length;
            float w = Mathf.Min(220f, (Screen.width - 80f) / n - 16f), h = 290f, gap = 16f;
            float x0 = (Screen.width - (n * w + (n - 1) * gap)) * .5f, y = Screen.height * .5f - h * .5f + rise;
            var old = GUI.color;

            GUI.color = new Color(0f, 0f, 0f, .45f * t);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
            GUI.color = new Color(1f, 1f, 1f, t);
            float left = Mathf.Max(0f, PawnRushPromotion.ChooseSeconds - (Time.time - choiceAt));
            GUI.Label(new Rect(0, y - 70, Screen.width, 40), "<b>" + Loc.T("승격! 원하는 기물을 고르세요") + "</b>", title);
            GUI.Label(new Rect(0, y - 36, Screen.width, 28), Loc.F("1~4 키나 클릭으로 고르기 ({0}초 뒤 무작위)", Mathf.CeilToInt(left)), line);
            // 12-05 fun test (PawnRushPromoFun): the pieces the team holds are shut until it holds all four.
            bool someShut = false;
            for (int i = 0; i < n; i++) someShut |= !PawnRushPromoTeam.Offered(pad, PawnRushPromotion.Pieces[i]);
            if (someShut) GUI.Label(new Rect(0, y + h + 14, Screen.width, 24), Loc.T("팀에 이미 있는 기물은 네 기물이 다 모일 때까지 못 골라요"), line);

            var mouse = Event.current.mousePosition;
            for (int i = 0; i < n; i++)
            {
                var piece = PawnRushPromotion.Pieces[i];
                var r = new Rect(x0 + i * (w + gap), y, w, h);
                bool offered = PawnRushPromoTeam.Offered(pad, piece);   // (12-05 fun test: no duplicates)
                bool hover = offered && r.Contains(mouse);
                if (hover) r.y -= 8f;
                if (!offered)
                {
                    // A piece the team holds: the card greyed, no key and no click.
                    GUI.color = new Color(.35f, .35f, .38f, t * .6f);
                    GUI.DrawTexture(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), white);
                    GUI.color = new Color(.08f, .08f, .1f, .9f * t);
                    GUI.DrawTexture(r, white);
                    GUI.color = new Color(1f, 1f, 1f, .4f * t);
                    GUI.Label(new Rect(r.x, r.y + 40, r.width, 80), $"<size=64>{Symbol(piece)}</size>", title);
                    GUI.Label(new Rect(r.x, r.y + 126, r.width, 40), "<b>" + Loc.T(ChessPieces.Name(piece)) + "</b>", name);
                    GUI.color = new Color(1f, 1f, 1f, .85f * t);
                    GUI.Label(new Rect(r.x + 12, r.y + 180, r.width - 24, 60), Loc.T("팀에 이미 있어요"), skill);
                    continue;
                }
                // The card: a dark face, a gold rim (brighter under the mouse).
                GUI.color = new Color(.85f, .66f, .2f, t * (hover ? 1f : .75f));
                GUI.DrawTexture(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), white);
                GUI.color = new Color(.11f, .12f, .15f, .96f * t);
                GUI.DrawTexture(r, white);
                GUI.color = new Color(1f, 1f, 1f, t);
                GUI.Label(new Rect(r.x, r.y + 10, r.width, 30), $"<color=#E2B23C>{i + 1}</color>", key);
                GUI.Label(new Rect(r.x, r.y + 40, r.width, 80), $"<size=64>{Symbol(piece)}</size>", title);
                GUI.Label(new Rect(r.x, r.y + 126, r.width, 40), "<b>" + Loc.T(ChessPieces.Name(piece)) + "</b>", name);
                GUI.Label(new Rect(r.x, r.y + 166, r.width, 28), "<color=#E2B23C>" + Loc.T(PawnRushPromotion.SkillName(piece)) + "</color>", skill);
                GUI.Label(new Rect(r.x + 12, r.y + 198, r.width - 24, 80), Loc.T(PawnRushPromotion.SkillLine(piece)), line);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Pick(piece);
            }
            GUI.color = old;
        }

        static string Symbol(PieceKind piece)
        {
            switch (piece)
            {
                case PieceKind.Queen: return "♛";
                case PieceKind.Rook: return "♜";
                case PieceKind.Bishop: return "♝";
                case PieceKind.Knight: return "♞";
                default: return "♟";
            }
        }
    }
}
