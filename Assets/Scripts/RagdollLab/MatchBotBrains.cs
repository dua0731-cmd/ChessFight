using System;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1124 (user 12-20 "규칙 기반 봇으로 연결 해"; JY's handoff `multiplayer-bots-handoff.md`): the host's door for the
    /// brains of a real match's bots. The bot code (ChessFight.BotPlay, Assets/Scripts/BotPlay) references the game and the
    /// game cannot reference it back, so the bot code fills these in when the game starts (PawnRushBotRunner.Boot →
    /// HostedBots.Register) and the host's links call them: SteamPawnRushLink (Pawn Rush) and LabNetLink.Sword (Sword
    /// Fight). Left null - a build without the bot code - the bots stand, as before R1124.
    /// <list type="bullet">
    /// <item>A bot plays only through a player's door: the input a client's packet gives (SetInput) and the skill keys.
    /// It reads only what a player can see. It never moves a body itself.</item>
    /// <item>Only the host runs the brains. The clients draw the host's snapshots as for any player, so nothing new goes
    /// on the wire (no protocol change). A new host makes its own brains (the old one's go with it).</item>
    /// <item>In every build (R1201, the user 12-27: "봇 스위치는 켜줘야지"): a released game's bots, in a room a player made,
    /// play too. Whether a public match takes bots is the session's to say (SteamSession.AllowPublicBots: test builds).</item>
    /// </list>
    /// </summary>
    public static class MatchBotBrains
    {
        /// <summary>Pawn Rush: the brains of one match on the host.</summary>
        public interface IRace : IDisposable
        {
            /// <summary>A seat in the match: a bot (driven) or a person (watched, so the bots see and answer people).</summary>
            void Join(ulong id, RagdollPawn pawn, RagdollDriver driver, int team, int slot, bool bot);
            /// <summary>The seat's pawn goes (its player left, the bot was taken out).</summary>
            void Leave(ulong id);
            /// <summary>The host put this seat back on its checkpoint (a fall, the water, a kill volume, a flung body).</summary>
            void Respawned(ulong id);
            /// <summary>R1156: this bot is pinned and has tried to free itself: it holds a person's R. The host judges it by
            /// the person's rule (StuckWatch: its own count, the wait between two).</summary>
            bool WantsBack(ulong id);
            /// <summary>R1156: the host took it; Respawned follows when the bot has been moved.</summary>
            void SentBack(ulong id);
            /// <summary>R1199: this bot goes round and round: a device puts it back itself (a mini-game's water) and it gets no
            /// further. The host puts it back on a checkpoint (MovesOn: the next one), though it is not pinned.</summary>
            bool Loops(ulong id);
            /// <summary>R1199: the host is about to put this bot back on `checkpoint` (int.MinValue: its start; `asked`: the bot
            /// asked for it, WantsBack). The order of a later checkpoint it is to go to instead - it keeps falling and gets no
            /// further (Core BotFallNet) - or int.MinValue.</summary>
            int MovesOn(ulong id, int checkpoint, bool asked);
        }

        /// <summary>Made by the bot code on the host while a match's start is awaited (R1149; a new host's in the race at once). <c>seed</c>: the match's (each
        /// bot's level and play type), <c>live</c>: the race is on and this PC hosts it (otherwise the bots stand).
        /// Null: no brains (no round in the scene).</summary>
        public static Func<int, Func<bool>, IRace> Race;

        /// <summary>Sword Fight: the brains of a <see cref="SwordFightGame"/>'s bot fighters, stepped every physics step
        /// before the skills while <c>live</c> (this PC hosts the match), disposed when the link goes.</summary>
        public static Func<SwordFightGame, Func<bool>, IDisposable> Sword;

        /// <summary>R1125 (user 12-20 "소드 파이트도 기록 남게 만들어"): a Sword Fight bot's level and play type as the bot
        /// code dealt them on this host, "average/rusher" (SwordPersona's words), or null - not dealt yet, or no brains. The
        /// play record (SwordFightPlayRecord) writes it beside the bot's seat, as the bot build's own log does (bot_info).</summary>
        public static Func<ulong, string> SwordPlayOf;
    }
}
