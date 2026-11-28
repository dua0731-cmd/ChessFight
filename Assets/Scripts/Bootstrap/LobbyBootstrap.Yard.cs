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
    public sealed partial class LobbyBootstrap
    {
        bool enteringYard;

        bool YardTravel => PracticeYard.Available && session.Online && !SceneTransition.Busy && !NameScreen.Showing;

        // The button on the matching card: the leader's 미니게임 둘러보기 or a member's 파티가 있는 연습장으로.
        bool YardOffered
        {
            get
            {
                if (!YardTravel || enteringYard) return false;
                var offer = session.YardOfferNow;
                return offer == SteamSession.YardOffer.Browse || offer == SteamSession.YardOffer.JoinParty;
            }
        }

        string YardLabel => session.YardOfferNow == SteamSession.YardOffer.JoinParty ? Loc.T("파티가 있는 연습장으로") : Loc.T("미니게임 둘러보기");

        // A member while its party is not in the yard: the line in place of the button.
        string YardHint => PracticeYard.Available && session.Online && session.YardOfferNow == SteamSession.YardOffer.WithLeader
            ? Loc.T("파티장이 연습장으로 가면 함께 갑니다") : "";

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

        void OnBrowseYard()
        {
            if (!YardOffered || !session.GoToYard()) return;
            EnterYard("[ChessFight] 매칭 중 연습장으로 갑니다.");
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
