using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 태우고 달리기 (223, RagdollPawn.KnightRide.cs) on the screens it matters to: to its own player how many it carries and the seconds
    /// left, to a rider how he gets off. Read from the piece's public state: the same on a client.
    /// </summary>
    public partial class PawnRushPlanMarks
    {
        void DrawKnightRide(RagdollPawn me)
        {
            if (me.KgGallops)
            {
                int n = me.KgCarries;
                KrBar(n > 0 ? Loc.F("{0}명 태우고 달리는 중!", n) : Loc.T("부딪히면 태운다!"), me.KgLeft, me.KgShare, me.KgLeft < 2f ? KrLast : KrFree, null, 9f);
                return;
            }
            var horse = me.KgCarrier;
            if (horse == null) return;
            bool friend = horse.Team == me.Team && me.Team != Teams.None;
            KrBar(friend ? Loc.T("등에 탔다! 점프로 내리기") : Loc.F("나이트에게 실려 간다! 점프 {0}번", Mathf.Max(1, KnightRideFeel.OffPresses - me.KgPresses)), horse.KgLeft,
                  friend ? horse.KgShare : Mathf.Clamp01(me.KgPresses / (float)KnightRideFeel.OffPresses), friend ? KrFree : KrLast, null, 9f);
        }
    }
}
