using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1260: on the building rook's own screen: the cross in the middle that says which cell it looks at (the camera's line, as in
    /// Minecraft), and at the bottom the block in its hand with how many are left and the time. The two clicks and the way out stand
    /// beside the piece with the other skills' keys (PawnRushSkillPrompts).
    /// </summary>
    public sealed partial class PawnRushPlanMarks
    {
        static readonly Color RbCross = new Color(1f, 1f, 1f, 0.95f), RbCrossNo = new Color(1f, 0.3f, 0.24f, 1f), RbInk = new Color(0f, 0f, 0f, 0.55f);

        void DrawRookBuild(RagdollPawn me)
        {
            if (me == null || !me.RookBuilding || Event.current.type != EventType.Repaint || GameMenu.IsOpen) return;
            float s = HudGlass.Scale, now = Time.time;
            var aim = me.RookLooks;
            int blocks = me.RookBuildBlocks;
            bool denied = now - me.RookDeniedAt < 0.25f, dull = !aim.on || aim.why != RookBlocks.Why.Fine && !aim.under && aim.foe == null && !(aim.looked != null && aim.hangs);

            // The cross: it gives a little at each click, shakes its head when nothing may go there.
            float click = Mathf.Clamp01((now - me.RookClickAt) / 0.14f), arm = (9f + 5f * (1f - click)) * s, thick = Mathf.Max(2f, Mathf.Round(2.4f * s));
            float x = Mathf.Round(Screen.width * 0.5f + (denied ? Mathf.Sin(now * 70f) * 4f * s : 0f)), y = Mathf.Round(Screen.height * 0.5f);
            Color c = denied ? RbCrossNo : RbCross;
            if (dull && !denied) c.a = 0.45f;
            var ink = RbInk;
            ink.a *= c.a;
            RbBar(x, y, arm + 1.5f * s, thick * 0.5f + 1.5f * s, ink);
            RbBar(x, y, thick * 0.5f + 1.5f * s, arm + 1.5f * s, ink);
            RbBar(x, y, arm, thick * 0.5f, c);
            RbBar(x, y, thick * 0.5f, arm, c);

            // The block in its hand, the count on it, the time under it.
            float box = 62f * s, w = 150f * s, h = box + 16f * s, left = (Screen.width - w) * 0.5f, top = HudRows.Up("rookbuild", HudRows.Skill, 24f, h, w);
            float hop = 1f + 0.1f * Mathf.Sin(Mathf.Clamp01((now - me.RookClickAt) / 0.18f) * Mathf.PI);
            var slot = new Rect((Screen.width - box) * 0.5f, top, box, box);
            HudGlass.Round(new Rect(slot.x - 3f * s, slot.y - 3f * s, box + 6f * s, box + 6f * s), HudGlass.Hex(0x2A180E, 0.92f), 9f * s);
            HudGlass.Round(slot, HudGlass.Hex(0x6B4A30, 0.95f), 7f * s);
            float stone = box * 0.7f * hop;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, old.a * (blocks > 0 ? 1f : 0.3f));
            GUI.DrawTexture(new Rect(Mathf.Round(slot.center.x - stone * 0.5f), Mathf.Round(slot.center.y - stone * 0.5f), Mathf.Round(stone), Mathf.Round(stone)), PawnRushSkillFx.RookStone(me.Team == Gameplay.Teams.Black), ScaleMode.StretchToFill);
            GUI.color = old;
            HudGlass.Edged(new Rect(slot.x, slot.yMax - 28f * s, box + 5f * s, 30f * s), blocks.ToString(), HudGlass.Body, 25f * s, blocks > 5 ? HudGlass.Ivory : new Color(1f, 0.55f, 0.42f), TextAnchor.MiddleRight, 2.6f * s, true);
            float share = Mathf.Clamp01(me.RookBuildLeft / RookBuildFeel.ModeSeconds);
            HudGlass.Gauge(new Rect(left, slot.yMax + 7f * s, w, 8f * s), share, me.RookBuildLeft < 4f ? new Color(1f, 0.45f, 0.3f, 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 12f)) : HudGlass.Gold, s);
        }

        static void RbBar(float x, float y, float halfWide, float halfTall, Color c)
        {
            var old = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * old.a);
            GUI.DrawTexture(new Rect(x - halfWide, y - halfTall, halfWide * 2f, halfTall * 2f), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
