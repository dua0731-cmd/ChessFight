using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R738 (user 11-21: "설정창, 플레이, 기물도감, 전적 UI 사운드도 넣어야 해"): the lobby's menu sounds (MenuSound). Every button
    // sounds as the pointer comes onto it and when clicked; which click sound by what it does:
    //   Tab      the top bar's 로비 · 기물 도감 · 전적, that page's 내 전적 / 순위 (R1135), the codex's "전적 보기"
    //   MatchStart  매칭 시작 (R1184: its own; a member's 연습장에서 파티 합류 on the same button is Confirm, RenderStation)
    //   Confirm  경기 시작, the mode screen's 선택 완료 and 방 만들기, 연습장 (the lobby's and, while matching, the
    //            mode screen's), joining a party or a room, back into a left match, an invite taken
    //   Open     a window opening from the top bar (파티 · 친구 · 정보 · 설정), a match in the record's list, or the bottom (코드로 참가), the mode screen (the
    //            lobby's mode card or an empty record's button, R1135) and its 방 생성 and 방 번호로 참가
    //            (꾸미기's one button is Confirm too, its 취소 Close, its ‹ › Page)
    //   Close    a window's ✕, 매칭 취소 (the lobby's and the mode screen's), 파티 나가기, an invite turned down, the mode
    //            screen's and the 전적 page's 돌아가기
    //   Piece    a piece's card in the codex
    //   Item     something else set down on a page's stand (R1135, R1184: no longer Piece): a challenge, a thing in 꾸미기
    //            and the next one on its 크게 보기
    //   Toggle   백 / 흑, 폰 러쉬 / 소드 파이트 there, 꾸미기's kinds, 보유만 보기 and 기본 칼 보기, the bots' − +, the friend
    //            list's 온라인 / 전체, the ranking's 전체 / 내 주변 / 친구, the mode screen's cards, their size and version, the
    //            room's mode and size
    //   Page     the record's filters and ‹ ›, the friend list's pages, the ranking's boards and its ‹ › (R745)
    //   Click    everything else (a friend's 초대, the name, 복사 …)
    // R1184: the shop's button and its keys sound by what they did (PressDress, PutOnKey: Buy, Wear).
    // Esc closing a window or leaving a tab, and Enter starting or opening the mode screen, play their own.
    public sealed partial class NetworkHudView
    {
        static MenuSound.Kind? LobbySound(Button b)
        {
            string n = b.name ?? "";
            switch (n)
            {
                case "tab-play": case "tab-codex": case "tab-record": case "tab-goals": case "tab-dress": case "party-open": case "party-friends": case "next-goal": case "goal-banner":
                case "lt-mine": case "lt-rank": return MenuSound.Kind.Tab;
                case "play": return MenuSound.Kind.MatchStart;
                case "yard": case "ms-yard": case "ms-done": case "far":
                case "start": case "join-party": case "join-test": case "rejoin": return MenuSound.Kind.Confirm;
                case "mode-card": case "ms-room": case "ms-code": case "friends-open": case "code-open": return MenuSound.Kind.Open;
                case "party-close": case "code-close": case "friends-close": case "ms-back": case "lt-back":
                case "cancel": case "ms-cancel": case "leave-party": return MenuSound.Kind.Close;
                case "bots-more": case "bots-less": case "ally-more": case "ally-less": case "enemy-more": case "enemy-less":
                case "friends-online": case "friends-all": return MenuSound.Kind.Toggle;
                case "friends-prev": case "friends-next": return MenuSound.Kind.Page;
            }
            if (b.ClassListContains("cx-item")) return MenuSound.Kind.Piece;
            if (b.ClassListContains("gl-row") || b.ClassListContains("ds-card")) return MenuSound.Kind.Item;
            if (b.ClassListContains("ds-main") || b.ClassListContains("ds-slot")) return MenuSound.Kind.None;   // by what it did (PressDress, PutOnKey)
            if (b.ClassListContains("ds-cancel")) return MenuSound.Kind.Close;
            if (b.ClassListContains("ds-compare") || b.ClassListContains("ds-owned") || b.ClassListContains("nr-held")) return MenuSound.Kind.Toggle;
            if (b.ClassListContains("ds-near")) return MenuSound.Kind.None;   // the page it opens plays its own (OpenNear)
            if (b.ClassListContains("nr-step")) return MenuSound.Kind.Item;
            if (b.ClassListContains("gl-go")) return MenuSound.Kind.Tab;
            if (b.ClassListContains("rc-filter") || b.ClassListContains("rc-page-btn")) return MenuSound.Kind.Page;
            if (b.ClassListContains("rc-row") || b.ClassListContains("rc-empty-go")) return MenuSound.Kind.Open;
            // R743: the 순위 page's boards (폰 러쉬 · 소드 파이트, and the left's rows) and 전체 / 내 주변 / 친구.
            if (b.ClassListContains("rk-tab") || b.ClassListContains("rk-mode-row")) return MenuSound.Kind.Page;
            if (b.ClassListContains("rk-pin-row")) return MenuSound.Kind.Toggle;   // R1161: to 내 주변, as that pick
            if (b.ClassListContains("pg-pick") || b.ClassListContains("ms-card") || b.ClassListContains("ms-pick")) return MenuSound.Kind.Toggle;
            if (b.ClassListContains("cx-record")) return MenuSound.Kind.Tab;
            if (b.ClassListContains("invite-accept")) return MenuSound.Kind.Confirm;
            if (b.ClassListContains("invite-decline")) return MenuSound.Kind.Close;
            return null;
        }

        void WireSounds() => MenuSound.Wire(root, LobbySound);

        // A click the fallback router fired (no real pointer events reach the panel): the same sound.
        static void FallbackSound(Button button) => MenuSound.Play(MenuSound.KindOf(button, LobbySound));
    }
}
