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
    //
    // The cards themselves: PromotionChooser.Cards.cs (R1160).
    public sealed partial class PromotionChooser : MonoBehaviour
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
                if (pad != null) CloseCards();
            }
            if (pad == null) { GiveCursorBack(); return; }
            TakeCursor();
            Portraits();
            // Ctrl+number is an emote (R967); a number typed in the chat is a letter of the line (R1166)
            for (int i = 0; i < PawnRushPromotion.Pieces.Length && !EmoteKeys.CtrlHeld && !ChatBox.KeysHeld; i++)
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
                savedVisible = Cursor.visible || PadFocus.Active;   // (hidden for the controller only)
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = !PadFocus.Active;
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
    }
}
