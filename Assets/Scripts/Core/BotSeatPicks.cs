using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    // R1124 follow-up (the user 2026-12-20: "방 생성에서 방 설정 누르면 봇 성격 고르는 걸로 해서 만들어"): the play type and the
    // level the manager of a room a player made picks for the room's bots, seat by seat, on the room's settings window ("봇
    // 성격"). The physics host's bot brains (BotPlay: PawnRushBotRunner.HostTypes, SwordHostBots) read them from the room as
    // the match starts (Current); a seat a person sits in ignores its pick.
    //   Room data "botpicks": one character a seat (Digits), seat = team * 6 + slot (white 0..5, black 6..11) - the seats
    //   the play records and the cards name W1..W6 / B1..B6 ("BOT n" = slot n - 1). A seat's pick is its type (0 drawn as
    //   ever, 1..7 the mode's types below) plus 8 times its level (0 the usual deck, 1..3 novice / average / good). Every
    //   seat drawn writes "" (a room that says nothing, a random match).
    //   The manager's asks "bottype" / "botlevel": target the seat (AllSeats: every seat at once), team the new value.
    // The types' order is the window's and the brains' alike: Pawn Rush's seven (docs/play-types.md, MindTypes' ids) and
    // Sword Fight's seven (SwordPersona.Types). Core: no Unity, no Steam.
    public static class BotSeatPicks
    {
        public const int Seats = 12, SeatsPerTeam = 6;
        // The ask's target for every seat (the window's "모든 봇").
        public const int AllSeats = Seats;
        public const int Random = 0, TypeCount = 7, LevelCount = 3;
        const string Digits = "0123456789abcdefghijklmnopqrstuv";

        public static readonly string[] RushTypes = { "winner", "troll", "safe", "newcomer", "goof", "hothead", "follower" };
        public static readonly string[] RushNames = { "승부사", "훼방꾼", "안전주의자", "뉴비", "장난꾸러기", "다혈질", "따라쟁이" };
        public static readonly string[] SwordTypes = { "rusher", "counter", "kiter", "opportunist", "team", "survivor", "showoff" };
        public static readonly string[] SwordNames = { "돌격형", "받아치기형", "치고 빠지기형", "기회주의자", "팀 플레이어", "생존형", "과시형" };
        public static readonly string[] Levels = { "novice", "average", "good" };
        public static readonly string[] LevelNames = { "초보", "보통", "잘함" };

        // What the running match's bots play: the match link sets it from the room as the match loads and clears it at the
        // match's end; offline it stays "" (every seat drawn).
        public static string Current = "";

        // R1128 (the user 2026-12-21: "봇 AI를 켜고 끌 수 있게"; asked, they chose: on the settings window's bot page, on
        // when a room is made, and off the bots stand still, in Pawn Rush and in Sword Fight alike - as before R1124): room
        // data "botai", "0" off; anything else, or none (a room random matching found, a PC that does not know the key), on.
        // The manager's ask "botai", team the new value (1 on, 0 off). Set before the start as the picks are; every PC of
        // the match keeps it (AiOn), so whichever PC hosts the bots - now or after a handover - leaves them standing.
        public const string AiKey = "botai";
        public static bool AiOn = true;
        public static bool AiOnOf(string roomValue) => roomValue != "0";
        public static string AiValue(bool on) => on ? "" : "0";

        public static int Seat(int team, int slot) => (team == 0 ? 0 : SeatsPerTeam) + Math.Max(0, Math.Min(SeatsPerTeam - 1, slot));
        public static int TeamOf(int seat) => seat < SeatsPerTeam ? 0 : 1;
        public static int SlotOf(int seat) => seat % SeatsPerTeam;

        // A seat's type: 0 drawn, 1..TypeCount; its level: 0 the deck, 1..LevelCount.
        public static int Type(string packed, int seat) => Value(packed, seat) & 7;
        public static int Level(string packed, int seat) => Math.Min(LevelCount, (Value(packed, seat) >> 3) & 3);

        static int Value(string packed, int seat)
        {
            if (string.IsNullOrEmpty(packed) || seat < 0 || seat >= Seats || seat >= packed.Length) return 0;
            int v = Digits.IndexOf(char.ToLowerInvariant(packed[seat]));
            if (v < 0) return 0;
            if ((v & 7) > TypeCount) v &= ~7;
            return v;
        }

        // The packed picks with a seat's type (level: false) or level (true) changed; AllSeats changes every seat. A value
        // out of range reads as drawn.
        public static string With(string packed, int seat, bool level, int value)
        {
            if (seat < 0 || seat > AllSeats) return Clean(packed);
            int max = level ? LevelCount : TypeCount;
            if (value < 0 || value > max) value = Random;
            var chars = new char[Seats];
            for (int s = 0; s < Seats; s++)
            {
                int type = Type(packed, s), lv = Level(packed, s);
                if (seat == AllSeats || seat == s) { if (level) lv = value; else type = value; }
                chars[s] = Digits[type + 8 * lv];
            }
            return Clean(new string(chars));
        }

        // The picks as the room keeps them: Seats characters, or "" when every seat is drawn.
        public static string Clean(string packed)
        {
            var chars = new char[Seats];
            bool any = false;
            for (int s = 0; s < Seats; s++)
            {
                int v = Value(packed, s);
                any |= v != 0;
                chars[s] = Digits[v];
            }
            return any ? new string(chars) : "";
        }

        public static bool Any(string packed) => Clean(packed).Length > 0;

        // The seat's name as the records and the host's log write it: W1..W6, B1..B6.
        public static string SeatName(int seat) => (TeamOf(seat) == 0 ? "W" : "B") + (SlotOf(seat) + 1);

        // The type's id for the mode (null: drawn), and the level's (null: the deck).
        public static string TypeId(string packed, int seat, bool sword)
        {
            int t = Type(packed, seat);
            return t == Random ? null : (sword ? SwordTypes : RushTypes)[t - 1];
        }

        public static string LevelId(string packed, int seat)
        {
            int l = Level(packed, seat);
            return l == Random ? null : Levels[l - 1];
        }

        // For the logs: "W1 훼방꾼/초보, B3 -/잘함", or "모두 무작위".
        public static string Describe(string packed, bool sword)
        {
            var parts = new List<string>();
            for (int s = 0; s < Seats; s++)
            {
                int t = Type(packed, s), l = Level(packed, s);
                if (t == Random && l == Random) continue;
                parts.Add(SeatName(s) + " " + (t == Random ? "-" : (sword ? SwordNames : RushNames)[t - 1]) + (l == Random ? "" : "/" + LevelNames[l - 1]));
            }
            return parts.Count == 0 ? "모두 무작위" : string.Join(", ", parts);
        }
    }
}
