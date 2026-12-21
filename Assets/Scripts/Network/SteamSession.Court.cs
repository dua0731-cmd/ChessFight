using System.Globalization;
using Steamworks;

namespace ChessFight.Network
{
    public sealed partial class SteamSession
    {
        // Piggyback a compact skin selection and the most recent stamp on the current
        // room's own member metadata. Older clients ignore this key. No gameplay packet
        // or host state, chat channel, join condition or protocol version changes.
        const string CourtKey = "court1";
        ulong courtRoom;
        int courtLast = -1;

        public bool OnJyBranch()
        {
            return Online && SteamApps.GetCurrentBetaName(out string beta, 128)
                && string.Equals(beta, "jy", System.StringComparison.OrdinalIgnoreCase);
        }

        public void ResetCourtLook()
        {
            courtRoom = 0;
            courtLast = -1;
        }

        public void PublishCourtLook(int state)
        {
            ulong room = YardScene ? Yard : Match;
            if (!Online || room == 0 || state < 0 || (room == courtRoom && courtLast == state)) return;
            SteamMatchmaking.SetLobbyMemberData(Id(room), CourtKey, state.ToString(CultureInfo.InvariantCulture));
            courtRoom = room;
            courtLast = state;
        }

        public int ReadCourtLook(ulong member)
        {
            ulong room = YardScene ? Yard : Match;
            if (!Online || room == 0 || member == 0 || member == Self || BotIdentity.IsBot(member)) return 0;
            var raw = MemberData(room, member, CourtKey);
            return !string.IsNullOrEmpty(raw) && raw.Length <= 10 &&
                int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int packet) && packet >= 0
                ? packet : 0;
        }
    }
}
