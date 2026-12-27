using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1212 (the team 2026-12-26: "UI problems that block a reviewer"): somebody alone at the game presses 매칭 시작 and waits
    // for players who are not there. After OfferBotsAfter seconds the lobby offers 봇과 바로 하기 (NetworkHudView.BuildBotOffer):
    // the matching is called off, a room of the same mode and size is made, and its empty seats are given to bots. The
    // room's screen is then up with 게임 시작 ready; nothing starts by itself. Each step is one the player can take by hand
    // (매칭 취소, 방 생성, 봇으로 채우기), so no rule of the session changes.
    public sealed partial class LobbyBootstrap
    {
        const float OfferBotsAfter = 15f;
        const float BotRoomGivesUp = 20f;   // a cancel being answered and a room being made take a few seconds at most

        enum BotRoom { None, Leaving, Making }
        BotRoom botRoom;
        int botRoomSize;
        float botRoomUntil;

        void PlayWithBots()
        {
            if (botRoom != BotRoom.None || !session.IsLeader || !session.Busy || session.Started || session.PrivateRoom) return;
            botRoomSize = session.QueueSize;
            botRoomUntil = Time.unscaledTime + BotRoomGivesUp;
            botRoom = BotRoom.Leaving;
            session.CancelMatching();
            refreshAt = 0;
        }

        void StepBotRoom(float now)
        {
            if (botRoom == BotRoom.None) return;
            // A match found while the cancel was on its way is played; a lost connection or a slow Steam ends it quietly.
            if (!session.Online || session.Started || now > botRoomUntil) { botRoom = BotRoom.None; return; }
            if (botRoom == BotRoom.Leaving)
            {
                if (session.Busy) return;
                session.FindMatch(true, botRoomSize);
                // refused (the notice says why), or on its way
                botRoom = session.Busy ? BotRoom.Making : BotRoom.None;
                refreshAt = 0;
                return;
            }
            if (!session.Busy) { botRoom = BotRoom.None; return; }   // left meanwhile
            if (session.Match == 0 || !session.PrivateRoom || !session.CanEditTestBots) return;
            session.FillRoomWithBots();
            botRoom = BotRoom.None;
            refreshAt = 0;
        }
    }
}
