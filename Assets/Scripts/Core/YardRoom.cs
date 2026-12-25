using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ChessFight.Network
{
    // R918 (Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md §4-A; user 11-29: "폰 러쉬랑 소드 파이트를 돌린 사람이 이 미니게임
    // 둘러보기 씬에 같이 들어 올 수 있음", "그냥 각자 매칭이 되고 각자 알아서 되게 하는거야 단 파티는 함께 같이 움직임",
    // "오버워치 매칭 처럼", "파티방은 로비방이고 대기방=연습장방이야"): the waiting room is the practice yard - a Steam room
    // of its own (the yard's room), apart from the hidden match room that puts a match together. Whoever is matching, in
    // any mode and any match room, waits there; a match found takes only its own players out. These are the rules every
    // PC of a yard's room works out alike from the room's data, apart from Steam (SteamSession.Yard.cs uses them).
    public static class YardRoom
    {
        // Players in one yard (the user 11-29: "연습장 정원은 최대 12명").
        public const int Capacity = 12;
        // The yard's own version (room data "yardv"): a room of another one is never joined. Raised when what the yard
        // sends changes (YardWire) or these rules do; the match protocol (SteamSession.Protocol) is apart from it.
        // R1138: 2 - an input's four bytes of time say another thing (YardPicture).
        // R1159: 3 - an input says what piece and side its player wants to be, its snow key and the point it aims at; and there
        // are two new packets, everybody's side and hands (YardWire.People) and the snowballs (YardWire.Snow).
        // R1159 ②: 4 - the right button in the snow stands where the snow key did, a throw is aimed for as long as the left one is
        // held and leaves when it comes up, and there are big snowballs and snowmen (YardWire.Big).
        // R1159 ③: 5 - those may be of any size, and who is rolled along in one is told (YardWire.People).
        public const string Version = "5";
        // Seats a party leader holds for its members on their way in (member data "hold"), as long as a match room
        // holds a reserved party's (TeamReservations, 25 s).
        public const float HoldSeconds = 25f;
        // How long a player may go without hearing the PC that simulates the yard before it says so (member data
        // "deaf"), as a waiting room's host is taken as silent (SteamSession.WaitingSilence is 3 s; the yard is lighter).
        public const float SilenceSeconds = 2f;
        // A player whose match starts within this many seconds says so (member data "soon"): the yard is handed on
        // before the match scene loads, not in the middle of it.
        public const float SoonLead = 10f;
        // A PC that simulates the yard and leaves it says so first and stays this long, for its last word to reach the
        // next one (YardNet's hand-over).
        public const float HandOverSeconds = 1.5f;
        // A party alone in its yard looks for an older yard with seats for it this often (the match rooms' merge, 8 s).
        public const float MergeEvery = 8f;
        // A yard this PC could not get into (full, or it filled under it) is not tried again for this long.
        public const float AvoidFor = 30f;
        // Between two searches that found nowhere to go or failed, and a member's next try at its party's room.
        public const float SearchEvery = 4f, RetryEvery = 6f;
        // How long the matching must look over before the yard is left (R908: one read of the room's data between two
        // writes, Steam a moment slow, once sent a player back to the lobby while the matching went on). A match found
        // is not waited for.
        public const float EndedFor = 1.5f;

        // One player of a yard's room as every PC reads it: in the yard's scene (Ready), about to leave (Soon - its match
        // is starting, or it is going back to the lobby), the number it simulates the yard under (Lead, 0 none), its
        // machine score (Fit), when it came (Since, Steam's clock), and the PCs simulating the yard it has stopped
        // hearing (Deaf).
        public struct Person
        {
            public ulong Id;
            public bool Ready, Soon;
            public int Lead, Fit;
            public long Since;
            public ulong[] Deaf;
        }

        // Who simulates the yard, 0 for nobody (no one's scene is up). Of the players whose scene is up:
        //   1. not one most of the others have stopped hearing (a PC that froze or died: Steam keeps it in the room a
        //      while) - unless that leaves nobody;
        //   2. not one about to leave - unless that leaves nobody;
        //   3. the one simulating it already (the highest Lead): a better PC that comes in later never takes it over;
        //   4. nobody yet (it left, went quiet, is about to leave): the best machine, then the earliest there, then the
        //      lowest number. That one then takes the next Lead, so it stays.
        // Every PC reaches the same answer from the same data; while the data travels they may differ for a moment.
        public static ulong Owner(IReadOnlyList<Person> people)
        {
            if (people == null) return 0;
            var ready = new List<Person>();
            foreach (var p in people) if (p.Id != 0 && p.Ready) ready.Add(p);
            if (ready.Count == 0) return 0;
            var alive = ready.Where(p => !Deafened(p, ready)).ToList();
            if (alive.Count == 0) alive = ready;
            var pool = alive.Where(p => !p.Soon).ToList();
            if (pool.Count == 0) pool = alive;
            bool found = false;
            Person lead = default;
            foreach (var p in pool)
                if (p.Lead > 0 && (!found || p.Lead > lead.Lead || (p.Lead == lead.Lead && p.Id < lead.Id))) { lead = p; found = true; }
            if (found) return lead.Id;
            return pool.OrderByDescending(p => p.Fit).ThenBy(p => p.Since).ThenBy(p => p.Id).First().Id;
        }

        // Most of the other players in the yard have stopped hearing this one (more than half: one player's bad line
        // does not move the yard away from a PC everybody else hears).
        public static bool Deafened(Person person, IReadOnlyList<Person> ready)
        {
            int others = 0, deaf = 0;
            foreach (var o in ready)
            {
                if (o.Id == person.Id || !o.Ready) continue;
                others++;
                if (o.Deaf != null && Array.IndexOf(o.Deaf, person.Id) >= 0) deaf++;
            }
            return others > 0 && deaf * 2 > others;
        }

        // The Lead a PC takes when the yard has come to it: above every one in the room, so it outranks whoever had it.
        public static int NextLead(IReadOnlyList<Person> people)
        {
            int top = 0;
            if (people != null) foreach (var p in people) top = Math.Max(top, p.Lead);
            return top + 1;
        }

        // Where a player going into the yard looks first: the busiest yard (fewest seats left - most players to play with),
        // then the oldest. A room whose seats left are not known yet counts as empty.
        public static int Order(string free) => int.TryParse(free, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : Capacity;

        // A party alone in its yard (`mine`, `mineFree` seats left) moves, all of it (`size`), to another yard with seats
        // for it: one of several parties (those never move, so the lone party goes to them), or a lone party's yard that
        // is busier, or as busy and older. Two lone parties never swap: of any two, only one is the better.
        public static bool MoveTo(ulong mine, int mineFree, ulong other, int otherFree, int otherGroups, int size)
        {
            if (other == 0 || other == mine || otherFree < size) return false;
            if (otherGroups >= 2) return true;
            return otherFree < mineFree || (otherFree == mineFree && other < mine);
        }

        // Seats left: the room's players and the seats held for those on their way.
        public static int Free(int members, int held) => Math.Max(0, Capacity - Math.Max(0, members) - Math.Max(0, held));
        // A party of `coming` more fits beside `members` players and `held` seats.
        public static bool Fits(int members, int held, int coming) => members + held + coming <= Capacity;

        // The party's call into the yard (party room data "yard", the leader's): the yard's room and how many times the
        // leader has called the party in. A new number takes every member that is matching into the yard; the same
        // number with another room moves only those already there (the party went to another yard). "" for none.
        public static string Call(ulong room, int number) =>
            room == 0 ? "" : room.ToString(CultureInfo.InvariantCulture) + ":" + Math.Max(0, number).ToString(CultureInfo.InvariantCulture);

        public static bool ParseCall(string text, out ulong room, out int number)
        {
            room = 0; number = 0;
            if (string.IsNullOrEmpty(text)) return false;
            int colon = text.IndexOf(':');
            if (colon <= 0 || colon == text.Length - 1) return false;
            if (!ulong.TryParse(text.Substring(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out ulong r) || r == 0) return false;
            if (!int.TryParse(text.Substring(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int n)) return false;
            room = r; number = n;
            return true;
        }

        // Ids as member data: "id,id,id", at most `max`, no zeros or repeats.
        public static string Ids(IEnumerable<ulong> ids) =>
            ids == null ? "" : string.Join(",", ids.Where(id => id != 0).Distinct().OrderBy(id => id).Select(id => id.ToString(CultureInfo.InvariantCulture)));

        public static ulong[] ParseIds(string text, int max = Capacity)
        {
            var list = new List<ulong>();
            if (string.IsNullOrEmpty(text)) return list.ToArray();
            foreach (string part in text.Split(','))
                if (list.Count < max && ulong.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id) && id != 0 && !list.Contains(id)) list.Add(id);
            return list.ToArray();
        }

        // A leader's held seats (member data "hold"): the members on their way and until when (Steam's clock, seconds).
        public static string Hold(IEnumerable<ulong> ids, long until)
        {
            string list = Ids(ids);
            return list == "" ? "" : list + ";" + until.ToString(CultureInfo.InvariantCulture);
        }

        public static bool ParseHold(string text, out ulong[] ids, out long until)
        {
            ids = Array.Empty<ulong>(); until = 0;
            if (string.IsNullOrEmpty(text)) return false;
            int semi = text.IndexOf(';');
            if (semi <= 0) return false;
            if (!long.TryParse(text.Substring(semi + 1), NumberStyles.None, CultureInfo.InvariantCulture, out until)) return false;
            ids = ParseIds(text.Substring(0, semi), Capacity - 1);
            return ids.Length > 0;
        }

        // Seats a hold still takes at `now`: those of its members not in the room yet, while it lasts.
        public static int Held(string hold, ICollection<ulong> inRoom, long now)
        {
            if (!ParseHold(hold, out var ids, out long until) || now >= until) return 0;
            int n = 0;
            foreach (ulong id in ids) if (inRoom == null || !inRoom.Contains(id)) n++;
            return n;
        }
    }

    // R1138 (BUGS_FOUND_R1134 Y1): whether the yard on a PC is the one of the room it is in. Alone, every PC runs a yard of its
    // own, so one that came into somebody's room sent that - the eagles on their perches, the bots at their starts - as its
    // last word (YardNet), and the PC whose yard it was took it: the eagle its player flew went home empty and the player
    // fell. Only a yard that has been the room's for a while is handed over, and one that has been is not given up for another.
    public sealed class YardRun
    {
        // Seconds. Longer than Steam takes to bring the others' data to a PC that has just come in, which until then takes
        // itself for the one that simulates the yard.
        public const double Settled = 5;
        // A frame counts as this much at most: a scene still loading is not a yard running.
        const double LongestFrame = 0.1;

        ulong room;
        double ran, last;

        // Every frame, before what the room's data says now is acted on. `here`: this PC simulates the yard of `match`, or
        // draws it from the one that does. True when it had done so for Settled up to the last frame.
        public bool Step(ulong match, bool here, double now)
        {
            bool settled = match != 0 && match == room && ran >= Settled;
            if (here && match != 0 && match == room) ran += Math.Max(0, Math.Min(LongestFrame, now - last));
            else { room = here ? match : 0; ran = 0; }
            last = now;
            return settled;
        }
    }

    // R1138 (Y5): which picture a player of the yard pressed its keys on. The simulating PC's snapshots carry its physics
    // clock (YardNet.YardTime), every other PC says with its keys which moment of it was on its screen, and the simulating
    // PC takes the time between for that player's look-back (SkillLag): measured, not reckoned from a ping. The packet is as
    // long as it was: its four bytes of time held the sender's own clock, which nobody read.
    public static class YardPicture
    {
        // A picture older than this (ms) says that something else is wrong (a PC that stopped): no look-back.
        public const int MostMs = 1000;

        // The yard's time (s) as an input carries it (ms; the low 32 bits); 0 for none yet.
        public static uint Stamp(double yardTime)
        {
            if (!(yardTime > 0) || yardTime > 1e12) return 0;
            return Math.Max(1u, unchecked((uint)(long)(yardTime * 1000)));
        }

        // How far back (s) the skills of a player look whose keys came at `now`; 0 - everything as it stands now, as before -
        // when they said nothing, or what cannot be.
        public static float Lag(double now, uint stamp)
        {
            uint at = Stamp(now);
            if (stamp == 0 || at == 0) return 0f;
            int age = unchecked((int)(at - stamp));
            return age > 0 && age <= MostMs ? SkillLag.Seconds(age, 0) : 0f;
        }
    }
}
