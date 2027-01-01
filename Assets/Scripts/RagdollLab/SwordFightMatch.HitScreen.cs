using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1107 (팀 12-16, 박승규 목록 5번: "소드 파이트 스킬로 인한 타격 시 각 플레이어 화면에 그려지는 드로우 콜"): when an enemy's
    /// skill (F, E, the third skill or the ultimate) lands on the piece played on this PC, this screen - and only this screen -
    /// shows it. Every PC already hears every skill moment, so nothing goes over the wire.
    /// 2027-01-01 (R1229): what is drawn is the effects layer's now (SwordFightSkillFx.HitScreen.cs, SwordHitView.cs: the red edges
    /// and the arc as they were, and each skill's own mark on the picture); the match only says when its player can be struck,
    /// and passes on the ultimates, which are Pawn Rush's.
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        SwordFightSkillFx hitFx;

        void SetUpHitScreen()
        {
            hitFx = GetComponent<SwordFightSkillFx>();
            if (hitFx != null) hitFx.HitScreenLive = HitScreenLive;
        }

        /// <summary>The round runs, this player stands in it, and it is the match one looks at (not the result, not the entrance).</summary>
        bool HitScreenLive()
        {
            var me = game != null ? game.Local : null;
            return me != null && me.Alive && Live(view.Phase) && !ResultUp && !Flying && !ChessFight.Game.LoadingScreenView.Showing;
        }

        /// <summary>An ultimate's blow (Pawn Rush's driven ultimates in Sword Fight, OnRushFx) on this PC's own piece.</summary>
        void HitScreenRush(SkillFxEvent e)
        {
            if (e.kind != SkillFxKind.UltStrike || e.target == null || hitFx == null) return;
            hitFx.HitScreenUlt(e.by, e.target);
        }
    }
}
