using ChessFight.Game;
using ChessFight.Network;
using ChessFight.RagdollLab;

namespace ChessFight.RagdollLab.Net
{
    /// <summary>
    /// 팀원 방해 막기 online (폰 러쉬 추가판): the way each player picked in its own Esc menu goes to the host, which simulates the bodies
    /// (RagdollPawn.TeamGuard.cs). Sent when it changes, and again now and then while it is on: a new host starts without it.
    /// The host's own pawn reads the setting itself.
    /// </summary>
    public sealed partial class SteamPawnRushLink
    {
        const float GuardAgain = 2f;   // s
        int guardTold;
        float guardToldAt = -10f;

        void SendTeamGuard(float now)
        {
            if (!PawnRushPlus.On || Spectating) return;
            int mode = TeamGuardSetting.Mode;
            bool same = mode == guardTold;
            if (same && (mode == TeamGuardSetting.Off || now - guardToldAt < GuardAgain)) return;
            if (!Send(session.Host, RagdollNetProtocol.TeamGuard(session.Match, mode), !same)) return;
            guardTold = mode;
            guardToldAt = now;
        }

        void ReceiveTeamGuard(Runner r, byte[] bytes)
        {
            if (RagdollNetProtocol.ReadTeamGuard(bytes, session.Match, out int mode) && r.Pawn != null) r.Pawn.GiveTeamGuard(mode);
        }
    }
}
