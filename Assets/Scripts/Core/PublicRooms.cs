using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ChessFight.Network
{
    // R1223 (dy 2026-12-26: "지금은 그냥 매칭 딸깍 버튼 누르면은 자동으로 유저들이 매칭 잡혀가지고 하는 거잖아. 그거 말고 그냥 다른
    // 온라인 게임들처럼 온라인 방들이 있고, 현재 진행 중인 것과 사람 모으고 있는 방들이 있고"; 12-28: "바로 진행해서 게임에 넣어"):
    // the list of public rooms (방 목록). A room on it is a room a player made (방 생성) that Steam's searches find. This file
    // has the list's rules: what a room says of itself, who still fits, the order of the rows, where 빠른 입장 goes.
    // Steam's side is SteamSession.Rooms.cs, the screen NetworkHudView.Rooms.cs; Docs/Network/SESSION.md §24.
    // Core: no Unity, no Steam.
    public static class PublicRooms
    {
        // The lobby's gold button. false: 빠른 입장 - into the fullest room that still gathers people, or a new one. true: 매칭
        // 시작, random matching exactly as it was before R1223; none of it is gone (the meeting of 12-26: the list first,
        // matching by itself again once there are players enough). The list's own button stays beside it either way.
        public static bool AutoMatching = false;

        // How long a room's name may be, and how many rooms a page of the list shows.
        public const int TitleLength = 20, PageRows = 8;
        // Steam's own limit for a room on the list. A lobby that is full is in no search's answer (ISteamMatchmaking,
        // RequestLobbyList), and a match with all seats and spectators' seats taken must stay on the list: 12 + 4, and four
        // places that nobody gets to sit in.
        public const int MemberLimit = 20;
        // Seconds between two looks at Steam's list while it is on the screen, and at the room of a booking. A waiting room
        // says every BeatEvery that a PC still runs it (a running one does so anyway); one silent for BeatStale is not shown.
        public const float RefreshEvery = 5f, BookingEvery = 5f, BeatEvery = 10f, BeatStale = 45f;
        // R1260: and the rooms past the near regions this often, while the list stands open.
        public const float BeyondEvery = 15f;
        // How many rooms one press on 빠른 입장 knocks at before it opens one of its own.
        public const int QuickTries = 5;

        // A name as every screen shows it, whoever wrote it: one line, nothing invisible, no text formatting, nobody passing
        // for the game's staff (PlayerNames.FromSteam), no swear words. "": the room goes by its manager's name.
        public static string CleanTitle(string typed)
        {
            string title = ChatFilter.Mask(PlayerNames.FromSteam(typed));
            if (title.Length <= TitleLength) return title;
            return title.Substring(0, char.IsHighSurrogate(title[TitleLength - 1]) ? TitleLength - 1 : TitleLength).TrimEnd();
        }

        // The seats as the room says them (room data "count"): the white side's people and bots, the black side's, and how many watch.
        public static string SeatText(int people0, int bots0, int people1, int bots1, int watching) =>
            string.Join(",", new[] { people0, bots0, people1, bots1, watching }.Select(n => n.ToString(CultureInfo.InvariantCulture)));

        // False, and nothing read, for a text that is no such room's.
        public static bool ReadSeats(string text, int size, PublicRoom into)
        {
            var parts = (text ?? "").Split(',');
            if (parts.Length != 5) return false;
            var n = new int[5];
            for (int i = 0; i < 5; i++)
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n[i])) return false;
            if (n[0] > size || n[1] > size || n[2] > size || n[3] > size || n[0] + n[1] > size || n[2] + n[3] > size || n[4] > MatchFormat.SpectatorSeats) return false;
            into.People0 = n[0]; into.Bots0 = n[1]; into.People1 = n[2]; into.Bots1 = n[3]; into.Watching = n[4];
            return true;
        }

        // What the list offers a party of that many people at a room. A running match takes nobody in (R538): its next one can be
        // booked, and so can a room that has no seats for them just now - they go in as soon as it has.
        public static RoomDoor Door(PublicRoom room, int party, ulong booked) =>
            room.Gone ? RoomDoor.Gone : room.PutOut ? RoomDoor.PutOut : room.Id == booked ? RoomDoor.Booked :
            !room.Playing && room.Fits(party) ? RoomDoor.Enter : RoomDoor.Book;

        // The list's order: rooms that gather people, the fullest first; then the full ones; then the running ones, the one that
        // has run longest first (the next to end). Equal ones by their connection, then the older first, so that they stand still.
        // R1260: of each kind those that are near before the far ones, and these before the very far ones (Weigh).
        public static int Compare(PublicRoom a, PublicRoom b)
        {
            int by = Rank(a).CompareTo(Rank(b));
            if (by == 0) by = a.Far.CompareTo(b.Far);
            if (by == 0) by = a.Playing ? b.Seconds.CompareTo(a.Seconds) : b.People.CompareTo(a.People);
            if (by == 0) by = Distance(a).CompareTo(Distance(b));
            return by != 0 ? by : a.Id.CompareTo(b.Id);
        }
        static int Rank(PublicRoom r) => r.Playing ? 2 : r.Free <= 0 ? 1 : 0;
        // Not to the millisecond: two rooms would change places with every look.
        static int Distance(PublicRoom r) => r.Ping < 0 ? int.MaxValue : r.Ping / 40;

        // Whether a room stands under one of the list's filters: a mode's card (GameModes.CardKey), or null for all of them.
        public static bool Under(string card, PublicRoom room) => string.IsNullOrEmpty(card) || GameModes.CardKey(room.Mode) == card;

        // 빠른 입장: the rooms to knock at, one after another. Only where the whole party sits on one side; the most people
        // first; equals the nearer and then the older one, so that players who press at the same time meet in one room.
        // R1260: no farther off than random matching goes without a word to the player (MatchReach.Usual: a round trip of 130 ms, 120
        // in Sword Fight), and before all of these the near ones (100). With none of them it opens a room of its own.
        public static List<PublicRoom> Quick(IEnumerable<PublicRoom> rooms, int party) =>
            rooms.Where(r => Takes(r, party) && r.Stage <= MatchReach.Usual)
                 .OrderBy(r => r.Stage).ThenByDescending(r => r.People).ThenBy(Distance).ThenBy(r => r.Id).ToList();
        // It gathers people and seats the whole party on one side, however far it is.
        public static bool Takes(PublicRoom r, int party) => !r.Playing && !r.Gone && !r.PutOut && r.FitsTogether(party);

        // R1260 (while MatchReach is on; else a room stays near, as every room was): what a room's distance (Ping) means for a party
        // whose two farthest members are `apart` ms from each other: how the list marks it, and which stage of a matching goes there.
        // Hardly farther than its own friends are from each other is near: no room would be nearer to both. One that Steam names only
        // past the near regions (Beyond) counts as far when nobody can say how far it is, and 빠른 입장 leaves it alone.
        public static void Weigh(PublicRoom room, int apart)
        {
            bool lost = room.Beyond && room.Ping < 0;
            room.Stage = lost ? MatchReach.Stages : MatchReach.StageOf(room.Mode, room.Ping, apart);
            room.Far = lost ? 1 : room.Ping <= apart + MatchReach.Margin ? 0 : MatchReach.Told(room.Mode, room.Ping);
        }
    }

    public enum RoomDoor { Enter, Book, Booked, PutOut, Gone }

    // One room of the list, as this PC read it from Steam.
    public sealed class PublicRoom
    {
        public ulong Id;
        // "" goes by the manager's name (PublicRooms.CleanTitle).
        public string Title = "";
        public ulong Manager;
        public string ManagerName = "";
        public string Mode = "";
        public int Size = MatchFormat.Default;
        public int People0, Bots0, People1, Bots1, Watching;
        // Its match runs, and for how many seconds.
        public bool Playing;
        public double Seconds;
        // Round trip to the PC that runs it in milliseconds - of a party, its farthest member's - as Steam's pings let it be told,
        // -1 while nobody knows.
        public int Ping = -1;
        // R1260 (Weigh), 0 while MatchReach is off. For the screen: 0 near enough, 1 far ("멀다"), 2 very far ("아주 멀다").
        public int Far;
        // And for 빠른 입장: the stage of a matching that lets it in (MatchReach.StageOf).
        public int Stage;
        // Steam named it only to a look past the near regions (SteamSession.LookForRooms).
        public bool Beyond;
        // A friend of this player who is in it ("" for none).
        public string FriendName = "";
        // Its manager has put this player (or one of the party) out of it.
        public bool PutOut;
        // It was on the list a moment ago and is not any more (RoomBoard).
        public bool Gone;

        public bool Friend => FriendName != "";
        public int People => People0 + People1;
        public int Bots => Bots0 + Bots1;
        public int Seats => 2 * Size;
        // A bot gives its seat to a person who comes in: only people take seats away.
        public int Free => Math.Max(0, Seats - People);
        public bool Fits(int party) => party <= Free;
        public bool FitsTogether(int party) => party <= Size - Math.Min(People0, People1);
    }

    // The rows the screen shows. They keep their places while somebody reads them: a room must not slip away from under the
    // pointer because another one was opened.
    public sealed class RoomBoard
    {
        readonly List<PublicRoom> rows = new List<PublicRoom>();
        public IReadOnlyList<PublicRoom> Rows => rows;

        // Steam's newest answer. `sort`: in the list's order from the top. Else every room stays where it stands, a room that is
        // gone too (as Gone), and new ones come in after the rest. R1260: `all` false: it has the near regions alone, and says nothing
        // of the rooms beyond them: they stand as they were.
        public void Take(IEnumerable<PublicRoom> found, bool sort, bool all = true)
        {
            var fresh = found.GroupBy(r => r.Id).Select(g => g.First()).ToList();
            if (sort)
            {
                if (!all) fresh.AddRange(rows.Where(r => r.Beyond && !r.Gone && fresh.All(f => f.Id != r.Id)).ToList());
                rows.Clear(); rows.AddRange(fresh);
                rows.Sort(PublicRooms.Compare);
                return;
            }
            for (int i = 0; i < rows.Count; i++)
            {
                int at = fresh.FindIndex(r => r.Id == rows[i].Id);
                if (at < 0) { rows[i].Gone |= all || !rows[i].Beyond; continue; }
                rows[i] = fresh[at]; fresh.RemoveAt(at);
            }
            fresh.Sort(PublicRooms.Compare);
            rows.AddRange(fresh);
        }
        public void Clear() => rows.Clear();

        // How many gather people and how many play, under a filter.
        public int Count(string card, bool playing) => rows.Count(r => !r.Gone && r.Playing == playing && PublicRooms.Under(card, r));

        // A page of the rows under a filter, from 0. `page` past the end becomes the last one; there is always one.
        public List<PublicRoom> Page(string card, ref int page, out int pages)
        {
            var shown = rows.Where(r => PublicRooms.Under(card, r)).ToList();
            pages = Math.Max(1, (shown.Count + PublicRooms.PageRows - 1) / PublicRooms.PageRows);
            page = Math.Max(0, Math.Min(page, pages - 1));
            return shown.Skip(page * PublicRooms.PageRows).Take(PublicRooms.PageRows).ToList();
        }
    }
}
