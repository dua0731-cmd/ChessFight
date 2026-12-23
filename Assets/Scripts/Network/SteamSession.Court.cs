using System.Globalization;
using Steamworks;

namespace ChessFight.Network
{
    public sealed partial class SteamSession
    {
        // Piggyback a compact skin selection and the most recent stamp on the current
        // room's own member metadata. Older clients ignore this key. No gameplay packet
        // or host state, chat channel, join condition or protocol version changes.
        const string CourtKey = "court2";
        ulong courtRoom;
        long courtLast = -1;

        public void ResetCourtLook()
        {
            courtRoom = 0;
            courtLast = -1;
        }

        public void PublishCourtLook(long state)
        {
            ulong room = YardScene ? Yard : Match;
            if (!Online || room == 0 || state < 0 || (room == courtRoom && courtLast == state)) return;
            SteamMatchmaking.SetLobbyMemberData(Id(room), CourtKey, state.ToString(CultureInfo.InvariantCulture));
            courtRoom = room;
            courtLast = state;
        }

        public long ReadCourtLook(ulong member)
        {
            ulong room = YardScene ? Yard : Match;
            if (!Online || room == 0 || member == 0 || member == Self || BotIdentity.IsBot(member)) return 0;
            var raw = MemberData(room, member, CourtKey);
            return !string.IsNullOrEmpty(raw) && raw.Length <= 19 &&
                long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out long packet) && packet >= 0
                ? packet : 0;
        }
    }
}
