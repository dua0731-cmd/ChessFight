using System;
using System.Collections.Generic;
using System.Linq;

namespace ChessFight.Network
{
    // Pure C#: the host is the only writer. A reservation counts every party member,
    // including members whose asynchronous Steam lobby join has not completed yet.
    public sealed class TeamReservations
    {
        public const int TeamSize = 6;
        // R962: the seats a side of this room - a room found by random matching seats what its players picked
        // (MatchFormat, room data "size"), a room a player made seats TeamSize. Whoever holds the books sets it from
        // the room before seating anyone.
        public int Size { get => size; set => size = value < 1 ? 1 : value > TeamSize ? TeamSize : value; }
        int size = TeamSize;
        // The host cannot see who is really in a party (that lobby is the party's own),
        // so a request may declare made-up members who never come and keep their seats
        // for a reservation's 25 seconds. A sender whose people never came waits this
        // long before it may ask for seats again. (A started match seats nobody but
        // the players it started with, each for themselves: R538, Starters.)
        // Only the host keeps it: a new host starts without it (Docs/Network/SESSION.md §4).
        public const double Cooldown = 60;
        public sealed class Group
        {
            public ulong Leader, Party;
            public string Ticket;
            public ulong[] Members;
            public int Team;
            public double Deadline;
            public bool Committed;
        }
        readonly List<Group> groups = new List<Group>();
        public IReadOnlyList<Group> Groups => groups;
        public int Count => groups.Sum(g => g.Members.Length);
        public int Used(int team) => groups.Where(g => g.Team == team).Sum(g => g.Members.Length);
        public Group Find(ulong id) => groups.Find(g => Array.IndexOf(g.Members, id) >= 0);
        // Senders waiting out the Cooldown, with the time they may ask again.
        readonly Dictionary<ulong, double> cooldowns = new Dictionary<ulong, double>();
        public bool CoolingDown(ulong sender, double now) => cooldowns.TryGetValue(sender, out double until) && now < until;
        // Also for a started match's held seat that nobody came for (SteamSession.Refill).
        public void StartCooldown(ulong sender, double now) { if (sender != 0) cooldowns[sender] = now + Cooldown; }

        public bool Reserve(ulong sender, ulong party, string ticket, ulong[] members, double now, out Group result)
        {
            result = null;
            if (!ValidRequest(sender, party, ticket, members) || CoolingDown(sender, now)) return false;
            return Admit(sender, party, ticket, members, now, out result);
        }

        // R1183: a party as other rooms know it (SteamSession.PartyMark): out of its lobby's number and the word its maker drew
        // for it, which only the party can read. Never 0.
        public static ulong Mark(ulong party, string key)
        {
            if (party == 0) return 0;
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var hash = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(
                    "party:" + party.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + (key ?? "")));
                return Math.Max(1, BitConverter.ToUInt64(hash, 0));
            }
        }

        // The shape every seat request must have, in a waiting room or from a player
        // coming back into a started match (R538: then for themselves alone).
        public static bool ValidRequest(ulong sender, ulong party, string ticket, ulong[] members)
        {
            // A bot has no Steam presence, so it can never be the sender of a request.
            if (BotIdentity.IsBot(sender)) return false;
            if (sender == 0 || party == 0 || string.IsNullOrEmpty(ticket) || ticket.Length > 64 ||
                members == null || members.Length < 1 || members.Length > TeamSize ||
                !members.Contains(sender) || members.Any(id => id == 0) || members.Distinct().Count() != members.Length)
                return false;
            // A declared bot must be derived from the leader declaring it, so one
            // client cannot claim slots using another party's bot identifiers.
            return !members.Any(id => BotIdentity.IsBot(id) && !BotIdentity.OwnedBy(id, sender));
        }

        // R1138 (gap P of the 12-22 matchmaking load simulation, Docs/Network/SESSION.md §18): a leader's ticket is new only
        // when it comes into a room, so one that asks under another ticket than its seats here have left this room and
        // came back. A host that has just taken the room over can still hold those seats: it starts from the room's last
        // record, and what the host before it wrote on its way out is lost.
        public bool CameBack(ulong sender, string ticket) =>
            groups.Any(g => g.Ticket != ticket && (g.Leader == sender || Array.IndexOf(g.Members, sender) >= 0));
        // Its party's old seats go (Reserve then seats it like any party that comes in). The new request used to be refused
        // for the old group's sake, and the old group - it had arrived once, so it had no time left to arrive - lost the
        // mates still on their way back: a party of two went on as one. Whoever else sat in the old group keeps their seat.
        // Seats whose people never all came (Cooldown) are nobody's to let go: the same people asking again have the rest of
        // their 25 seconds under the new ticket, others are refused as before. False when nothing changed.
        public bool LetGo(ulong sender, ulong party, string ticket, ulong[] members)
        {
            var old = Find(sender) ?? groups.Find(g => g.Leader == sender);
            if (old != null && !old.Committed && old.Ticket != "seat:" + sender)
            {
                if (old.Leader != sender || !old.Members.SequenceEqual(members)) return false;
                old.Party = party; old.Ticket = ticket;
                return true;
            }
            foreach (ulong id in members)
            {
                var g = Find(id);
                // (A seat of its own - a party seated apart, Seat - is no party's lease: it goes too.)
                if (g != null && (g.Committed || g.Ticket == "seat:" + id)) RemoveMember(id);
                Unlead(id);
            }
            return true;
        }

        // Host-only. Filler bots exist to reach 12 pawns without 12 testers; they
        // have no lobby membership and therefore no chat path to arrive on.
        public bool ReserveBots(ulong host, ulong[] members, double now, out Group result)
            => ReserveBots(host, members, now, -1, out result);

        // A private test may deliberately be asymmetric. Never rebalance an
        // explicitly chosen team or split a human party to make room for bots.
        public bool ReserveBots(ulong host, ulong[] members, double now, int team, out Group result)
        {
            result = null;
            if (team < -1 || team > 1 || host == 0 || BotIdentity.IsBot(host) || members == null || members.Length < 1 || members.Length > TeamSize ||
                members.Distinct().Count() != members.Length ||
                members.Any(id => !BotIdentity.OwnedBy(id, host)))
                return false;
            return Admit(members[0], host, "bots:" + members[0], members, now, out result, team);
        }

        bool Admit(ulong leader, ulong party, string ticket, ulong[] members, double now, out Group result, int requestedTeam = -1)
        {
            result = null;
            var prior = groups.Find(g => g.Leader == leader);
            if (prior != null)
            {
                if (prior.Party != party || prior.Ticket != ticket || !prior.Members.SequenceEqual(members) ||
                    (requestedTeam >= 0 && prior.Team != requestedTeam)) return false;
                result = prior; // Retries must not extend the lease forever.
                return true;
            }
            if (members.Any(id => Find(id) != null)) return false;
            int a = Used(0), b = Used(1), team = requestedTeam >= 0 ? requestedTeam : a <= b ? 0 : 1;
            if (requestedTeam < 0 && Used(team) + members.Length > Size) team = 1 - team;
            if (Used(team) + members.Length > Size)
            {
                // R1011: a room that may move whole groups across makes room on one side that way.
                List<Group> moving;
                if (requestedTeam >= 0 || !Rebalance || !Room(members.Length, out team, out moving)) return false;
                foreach (var g in moving) g.Team = 1 - team;
            }
            result = new Group { Leader = leader, Party = party, Ticket = ticket,
                Members = (ulong[])members.Clone(), Team = team, Deadline = now + 25 };
            groups.Add(result);
            return true;
        }

        // R1011 (gap D of the 12-05 matchmaking load simulation; the user: "규칙을 안바꾸는 개선을 해주고"): a room found
        // by random matching (SteamSession sets this, never for a room a player made, whose sides are the players' own
        // pick) may move whole groups - a party is never split (HANDOFF rule 8) - from one side to the other when a new
        // party fits neither side as it stands but both sides together have the seats. [3+2] v [1+1+1+1+1] at six a side
        // used to turn every party of two away; one of the five moves over and the two sit down. Before the start
        // only: the books hold the waiting room, and a started match seats nobody new this way (R538).
        public bool Rebalance;

        // The side a party of `count` can sit on once the groups in `moving` (all on that side) go to the other one;
        // the fewest groups move, then the fewest people. False when no such move exists.
        bool Room(int count, out int team, out List<Group> moving)
        {
            team = -1; moving = null;
            int bestGroups = int.MaxValue, bestPeople = int.MaxValue;
            for (int side = 0; side < 2; side++)
            {
                var mine = groups.Where(g => g.Team == side).ToList();
                if (mine.Count > 16) continue;   // never: a side seats at most TeamSize people
                int least = Used(side) + count - Size, most = Size - Used(1 - side);
                if (least <= 0 || least > most) continue;
                for (int mask = 1; mask < 1 << mine.Count; mask++)
                {
                    int people = 0, picked = 0;
                    for (int i = 0; i < mine.Count; i++)
                        if ((mask & (1 << i)) != 0) { people += mine[i].Members.Length; picked++; }
                    if (people < least || people > most) continue;
                    if (picked > bestGroups || (picked == bestGroups && people >= bestPeople)) continue;
                    bestGroups = picked; bestPeople = people; team = side;
                    moving = mine.Where((g, i) => (mask & (1 << i)) != 0).ToList();
                }
            }
            return moving != null;
        }

        // R1011: the largest party this room can still seat whole, moving groups across when it may (Rebalance) -
        // room data "fit", what a search compares with its party's size (SteamSession.Search). 0 when full.
        public int MostThatFits
        {
            get
            {
                for (int count = Size; count >= 1; count--)
                    if (Used(0) + count <= Size || Used(1) + count <= Size || (Rebalance && Room(count, out _, out _))) return count;
                return 0;
            }
        }

        // Before the start: a group whose people never all came is released whole and starts its
        // sender's Cooldown. R644 (user 11-14: "그 사람만 나가고, 나머지 파티원과 방은 그대로"): a group
        // that came and then lost a member keeps the others - only the one who left (or whose PC
        // died) gives up its seat. It used to be released whole, so one player's crash threw its
        // party mates out of the waiting room. A group with no person left goes (its bots with it).
        // Returns the groups removed whole.
        public List<Group> Reconcile(HashSet<ulong> present, double now)
        {
            var removed = new List<Group>();
            foreach (var g in groups.ToArray())
            {
                // Bots never join the Steam lobby, so they always count as arrived.
                bool all = g.Members.All(id => BotIdentity.IsBot(id) || present.Contains(id));
                if (all) g.Committed = true;
                if (!g.Committed && now > g.Deadline)
                {
                    groups.Remove(g); removed.Add(g);
                    StartCooldown(g.Leader, now);
                }
                else if (g.Committed && !all)
                {
                    g.Members = g.Members.Where(id => BotIdentity.IsBot(id) || present.Contains(id)).ToArray();
                    if (!g.Members.Any(id => !BotIdentity.IsBot(id))) { groups.Remove(g); removed.Add(g); }
                }
            }
            return removed;
        }
        // R644: one player out of a group, the others keep their seats (a host that leaves the
        // waiting room alone). False when the player had no seat.
        public bool RemoveMember(ulong id)
        {
            var g = Find(id);
            if (g == null) return false;
            g.Members = g.Members.Where(m => m != id).ToArray();
            if (!g.Members.Any(m => !BotIdentity.IsBot(m))) groups.Remove(g);
            return true;
        }
        // R694 (a room a player made, the user 2026-11-17: "팀을 옮길 수 있음"): one player to the other side. The rest
        // of its group keep their seats under another leader; the last person of a group takes the group's bots along.
        // False when the player has no seat, sits there already, is a bot, or the side has no room.
        public bool Move(ulong id, int team)
        {
            var g = Find(id);
            if (g == null || BotIdentity.IsBot(id) || team < 0 || team > 1 || g.Team == team) return false;
            bool alone = !g.Members.Any(m => m != id && !BotIdentity.IsBot(m));
            if (Used(team) + (alone ? g.Members.Length : 1) > Size) return false;
            if (alone) { g.Team = team; return true; }
            Detach(g, id);
            Unlead(id);
            groups.Add(new Group { Leader = id, Party = g.Party, Ticket = g.Ticket, Members = new[] { id }, Team = team, Deadline = g.Deadline, Committed = g.Committed });
            return true;
        }
        // R694: a player takes a seat on a side by itself - out of a spectator's seat (in the room already: committed),
        // or a member of a party that fits no single side (still on its way: the usual 25 s to arrive).
        public bool Seat(ulong id, int team, double now, bool committed = true)
        {
            if (id == 0 || BotIdentity.IsBot(id) || team < 0 || team > 1 || Find(id) != null || Used(team) >= Size) return false;
            Unlead(id);
            groups.Add(new Group { Leader = id, Party = id, Ticket = "seat:" + id, Members = new[] { id }, Team = team, Deadline = now + 25, Committed = committed });
            return true;
        }
        // R694: a player gives up its seat (for a spectator's). The rest of its group keep theirs; bots it leaves alone
        // stay as a group of their own. False when it had no seat.
        public bool Unseat(ulong id)
        {
            var g = Find(id);
            if (g == null || BotIdentity.IsBot(id)) return false;
            Detach(g, id);
            return true;
        }
        // R1214: a room a player made takes another size with everybody still in it. Going down, the bots go first (the
        // room's own fillers, then a party's), from a side that is over and from the other one where a person needs the
        // seat; then people, the last seated first and `keep` (the manager) last of all, take a free seat on the other
        // side, or else one of the `watch` free spectators' seats (`watching`: they have no seat here any more).
        // False, and nothing changed, when the people do not fit even so.
        public bool Resize(int wanted, int watch, ulong keep, out List<ulong> watching)
        {
            watching = new List<ulong>();
            if (wanted < 1 || wanted > TeamSize || Count - Bots > 2 * wanted + Math.Max(0, watch)) return false;
            Size = wanted;
            for (int team = 0; team < 2; team++) while (Used(team) > Size && DropBot(team)) { }
            for (int team = 0; team < 2; team++)
                while (Used(team) > Size)
                {
                    int side = team;
                    var people = groups.Where(g => g.Team == side).SelectMany(g => g.Members).ToList();
                    ulong last = people.FindLast(id => id != keep);
                    if (Used(1 - team) >= Size) DropBot(1 - team);
                    if (Move(last, 1 - team)) continue;
                    Unseat(last);
                    watching.Add(last);
                }
            return true;
        }
        public int People(int team) => groups.Where(g => g.Team == team).Sum(g => g.Members.Count(id => !BotIdentity.IsBot(id)));
        // R1223 (dy 2026-12-28, the public rooms: seats are filled with bots, and a bot gives its seat to a person who comes in):
        // the seats a party asks for, bots or not in them. It sits on the side with fewer people that has room for all of
        // it once bots have gone from there; no more of them go than it needs. False, and nobody has gone, when no one
        // side has (GiveWay is for a party that may sit apart).
        public bool ReserveOverBots(ulong sender, ulong party, string ticket, ulong[] members, double now, out Group result)
        {
            result = null;
            if (!ValidRequest(sender, party, ticket, members) || CoolingDown(sender, now)) return false;
            if (groups.Any(g => g.Leader == sender)) return Admit(sender, party, ticket, members, now, out result);
            if (members.Any(id => Find(id) != null)) return false;
            int team = People(0) < People(1) || People(0) == People(1) && Used(0) <= Used(1) ? 0 : 1;
            if (People(team) + members.Length > Size) team = 1 - team;
            if (People(team) + members.Length > Size) return false;
            while (Used(team) + members.Length > Size && DropBot(team)) { }
            return Admit(sender, party, ticket, members, now, out result, team);
        }
        // R1223: bots go until `count` people find seats on the two sides together, from the side with fewer people first.
        // False, and nobody has gone, when people hold too many of them.
        public bool GiveWay(int count)
        {
            if (People(0) + People(1) + count > 2 * Size) return false;
            while (Count + count > 2 * Size)
            {
                int team = People(0) <= People(1) ? 0 : 1;
                if (!DropBot(team) && !DropBot(1 - team)) return false;
            }
            return true;
        }
        // The last bot of a side goes: a filler before a party's own.
        bool DropBot(int team)
        {
            if (RemoveFillerBot(team)) return true;
            var g = groups.FindLast(x => x.Team == team && x.Members.Any(BotIdentity.IsBot));
            if (g == null) return false;
            Detach(g, g.Members.Last(BotIdentity.IsBot));
            return true;
        }
        void Detach(Group g, ulong id)
        {
            g.Members = g.Members.Where(m => m != id).ToArray();
            if (g.Members.Length == 0) { groups.Remove(g); return; }
            if (g.Leader == id) Relead(g);
        }
        // A group is known by its leader (Remove, the grant): no group keeps a leader that is no longer one of it.
        void Unlead(ulong id)
        {
            foreach (var g in groups)
                if (g.Leader == id && Array.IndexOf(g.Members, id) < 0 && g.Members.Length > 0) Relead(g);
        }
        static void Relead(Group g)
        {
            ulong person = g.Members.FirstOrDefault(m => !BotIdentity.IsBot(m));
            g.Leader = person != 0 ? person : g.Members[0];
        }
        // Every seat of both sides taken and everyone arrived: a room found by random matching starts (R962: at its
        // own size, twelve only for six a side).
        public bool Ready => Count == 2 * Size && groups.All(g => g.Committed);
        // R148 (Pawn Rush): the host may start before twelve once each side has at least MinTeamToStart and the
        // two sides are the same size (3v3, 4v4, 5v5), everyone arrived.
        public const int MinTeamToStart = 3;
        public bool ReadyEarly => ReadyEarlyFrom(MinTeamToStart);
        // R525: the same from another minimum a side (a development build's host starts from one: SteamSession.MinTeamToStart).
        public bool ReadyEarlyFrom(int minimum) => Used(0) >= Math.Max(1, minimum) && Used(0) == Used(1) && groups.All(g => g.Committed);
        public int Bots => groups.Sum(g => g.Members.Count(BotIdentity.IsBot));
        public int FillerBots(int team) => groups.Where(g => g.Team == team && BotIdentity.IsBot(g.Leader)).Sum(g => g.Members.Length);
        public bool RemoveFillerBot(int team)
        {
            var group = groups.FindLast(g => g.Team == team && BotIdentity.IsBot(g.Leader));
            if (group == null) return false;
            // Remove from the tail so the group's leader remains its first member.
            if (group.Members.Length == 1) groups.Remove(group);
            else group.Members = group.Members.Take(group.Members.Length - 1).ToArray();
            return true;
        }
        // R159: the waiting room's host role moves to the best PC in it, and the
        // reservations move with it (the room carries them, "resv"). The new host
        // takes them as they are; a group that does not fit (a clash, a full team)
        // is dropped, and its party asks again on its next try.
        public void Restore(IEnumerable<Group> list)
        {
            groups.Clear();
            foreach (var g in list ?? Enumerable.Empty<Group>())
            {
                if (g == null || g.Leader == 0 || g.Members == null || g.Members.Length < 1 || g.Members.Length > TeamSize ||
                    g.Team < 0 || g.Team > 1 || g.Members.Any(id => id == 0) || g.Members.Distinct().Count() != g.Members.Length ||
                    g.Members.Any(id => Find(id) != null) || groups.Any(o => o.Leader == g.Leader) ||
                    Used(g.Team) + g.Members.Length > Size) continue;
                groups.Add(new Group { Leader = g.Leader, Party = g.Party, Ticket = g.Ticket ?? "", Members = (ulong[])g.Members.Clone(),
                                       Team = g.Team, Deadline = g.Deadline, Committed = g.Committed });
            }
        }
        public void Remove(ulong leader) => groups.RemoveAll(g => g.Leader == leader);
        public void RemoveFillerBots() => groups.RemoveAll(g => BotIdentity.IsBot(g.Leader));
        // A new room, or the host role gone elsewhere: nothing reserved, nobody waiting.
        public void Clear() { groups.Clear(); cooldowns.Clear(); }
    }
}
