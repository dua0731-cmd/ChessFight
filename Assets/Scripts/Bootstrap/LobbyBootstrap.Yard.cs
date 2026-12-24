using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R870 (user 11-27: "랜덤 매칭을 누르면 바로 가지 말고 미니게임 둘러보기를 눌러서 가는 방향"): random matching stays in the
    // lobby as before (its card counts the time); the card has one more button, "미니게임 둘러보기", which goes to the
    // practice yard (its own scene, the tutorial's map - Game.PracticeYard) while the matching goes on. A match found
    // there loads from there; the matching ended there comes back here (PracticeYardBootstrap). Not for a room of one's
    // own, the test room, waiting for the party or going back into a left match: those stay on this screen.
    // Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md. (R864's yard built inside the lobby is gone.)
    //
    // R918 (§4-A; user 11-29: "파티장이 누르면 다같이 들어감"): the yard is the waiting room, a Steam room of its own
    // (SteamSession.Yard.cs). The button is the party leader's (or a player alone's); a member is taken along when its
    // leader calls the party in - the lobby goes as soon as nothing is in the way (FollowYard). A member that went back
    // to the lobby on its own has "파티가 있는 연습장으로" to go back to its party; any other member only reads that it goes
    // with its leader.
    //
    // R1135 (JY's layout, 2026-12-22): 연습장 is a button of the lobby itself, beside 매칭 시작, one press; while matching the
    // way in is the mode screen the matching card opens.
    //
    // R1009 (the user 12-05): the leader's way in was the lobby's mode screen - its 연습장 card, matching or not, the screen
    // staying open over the matching it started ("매칭 시작을 눌러도 게임 모드 선택 창에 그대로 남아 있고 여기서 연습장을
    // 가는 구조로"). The matching card has no yard row any more ("상대를 찾는 중 이랑 취소 버튼만 남기고 연습장으로 가기는
    // 빼줘"): no button, no member's line; a member whose party is in the yard without it while idle has the lobby's
    // button (연습장에서 파티 합류).
    public sealed partial class LobbyBootstrap
    {
        bool enteringYard;

        bool YardTravel => PracticeYard.Available && session.Online && !SceneTransition.Busy && !NameScreen.Showing;

        // The yard may be gone to now: the leader (the lobby's 연습장) or a member back in the lobby on its own.
        bool YardOffered
        {
            get
            {
                if (!YardTravel || enteringYard) return false;
                var offer = session.YardOfferNow;
                return offer == SteamSession.YardOffer.Browse || offer == SteamSession.YardOffer.JoinParty;
            }
        }

        string YardLabel => session.YardOfferNow == SteamSession.YardOffer.JoinParty ? Loc.T("연습장에서 파티 합류") : Loc.T("연습장 입장");

        // Back from the yard while still matching: the clock goes on from when the matching began, not from 00:00.
        void Start()
        {
            if (session != null && session.Busy && PracticeYard.MatchingSince >= 0f) busySince = PracticeYard.MatchingSince;
        }

        // Every refresh after the model: the matching's start, for the yard to carry on counting from.
        void Yard(in HudModel model)
        {
            PracticeYard.MatchingSince = model.Busy && busySince >= 0f ? busySince : -1f;
        }

        // The lobby's 연습장 (no matching needed), the mode screen's while matching, and a member's lobby button while its
        // party is in the yard without it.
        void OnBrowseYard()
        {
            bool matching = session.Busy;
            if (!YardOffered || !session.GoToYard()) return;
            EnterYard(matching ? "[ChessFight] 매칭 중 연습장으로 갑니다." : "[ChessFight] 매칭 없이 연습장으로 갑니다.");
        }

        // R918: the session has this PC in the yard (its party's leader called the party in): the lobby takes it there
        // once no transition, name screen or settings window is in the way. A build without the yard's scene stays here.
        void FollowYard()
        {
            if (session == null || !session.Online || !session.YardWanted || enteringYard) return;
            if (!PracticeYard.Available) { session.LeaveYard(false); return; }
            if (SceneTransition.Busy || NameScreen.Showing || SettingsWindow.IsOpen) return;
            EnterYard("[ChessFight] 파티장을 따라 연습장으로 갑니다.");
        }

        void EnterYard(string log)
        {
            PracticeYard.MatchingSince = busySince;
            if (!PracticeYard.Enter(new Vector2(.5f, .5f))) return;
            enteringYard = true;
            Debug.Log(log);
        }
    }
}
