using ChessFight.RagdollLab;

namespace ChessFight.BotPlay
{
    // R1124 (user 12-20 "규칙 기반 봇으로 연결 해"): the bot code's brains offered to a real match's host through the
    // game's door (MatchBotBrains, Assets/Scripts/RagdollLab/MatchBotBrains.cs). Called from PawnRushBotRunner.Boot when
    // the game starts; the host's links decide whether to use them (the room's test rules on, a bot in the match).
    //  - Pawn Rush: PawnRushBotRunner hosted (PawnRushBotRunner.Host.cs) - SmartBot with the way planner, the people's
    //    numbers, the gait, the mind (play types), every room's own steps and the mini-games, as JY played them 12-20.
    //  - Sword Fight: SwordHostBots - SwordBrain, the game's own SwordReworkBot inside it (skills, ultimate, charge),
    //    as the bots were measured (user 12-20 "함께 돌려서 쓰게 해").
    public static class HostedBots
    {
        public static void Register()
        {
            MatchBotBrains.Race = PawnRushBotRunner.Host;
            MatchBotBrains.Sword = SwordHostBots.Attach;
            MatchBotBrains.SwordPlayOf = SwordHostBots.PlayOf;   // R1125: the play record's bot_info
        }
    }
}
