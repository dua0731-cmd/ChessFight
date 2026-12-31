using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1253: what the screen of its own player says of the knight's dance - the seconds left as a bar over the stamina (a success
    /// shown as "+1.5초" on it, red at the last three) and how many steps and heads the flurry has, then how long it stays spent -
    /// and the warning to an enemy its vault's mark lies under (as the older stomp's, DrawJyScreen). Read from the piece's public
    /// state: the same on a client.
    /// </summary>
    public partial class PawnRushPlanMarks
    {
        static readonly Color KrFree = HudGlass.Hex(0xFFC03A), KrLast = HudGlass.Hex(0xFF5A3C), KrTired = HudGlass.Hex(0x7FB4E6);

        void DrawKnightRush(RagdollPawn me)
        {
            if (me == null || me.PawnRushSkills == null || Event.current.type != EventType.Repaint) return;
            if (me.RageSeen)
            {
                float left = me.RageLeft, since = me.RageGainAgo;
                bool last = left <= KnightRushFeel.LastSeconds;
                float beat = last ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 14f) : 1f;
                KrBar(last ? Loc.T("힘 빠지기 전에 빠져나와!") : Loc.T("나이트댄스"), left, me.RageShare, Color.Lerp(HudGlass.Ebony, last ? KrLast : KrFree, beat),
                      since < 1.1f && me.RageGain > 0.05f ? "+" + Loc.F("{0}초", me.RageGain.ToString("0.#")) : null, since, me.KdFlurry, me.KdFlurryAgo);
            }
            else if (me.SpentSeen)
                KrBar(Loc.T("헥헥… 힘이 다 빠졌다"), me.SpentLeft, Mathf.Clamp01(me.SpentLeft / Mathf.Max(0.1f, KnightRushFeel.SpentSeconds)), KrTired, null, 9f);
            foreach (var k in RagdollPawn.All)
            {
                if (k == null || k == me || k.KrMarked != me || (me.Team != Teams.None && k.Team == me.Team)) continue;
                JyStyles();
                string stomp = "∩  " + Loc.T("나이트 밟기! 바닥 편자를 피하세요");
                float w = Mathf.Max(270f, jySmall.CalcSize(new GUIContent(stomp)).x + 32f), h = 46f, x = (Screen.width - w) * 0.5f;
                float y = HudRows.Down("stomp", HudRows.Stomp, 18f, h);
                Panel(Texture2D.whiteTexture, new Rect(x, y, w, h));
                var old = jySmall.normal.textColor;
                jySmall.normal.textColor = new Color(1f, 0.55f, 0.4f);
                GUI.Label(new Rect(x, y + 4f, w, h - 8f), stomp, jySmall);
                jySmall.normal.textColor = old;
                break;
            }
        }

        /// <summary>A leaning gauge with its name on the left, the seconds on the right and what was just won over it; in the middle the
        /// flurry's count, jumping at each step.</summary>
        static void KrBar(string name, float seconds, float share, Color colour, string won, float since, int flurry = 0, float ago = 9f)
        {
            float s = HudGlass.Scale, w = 330f * s, h = 46f * s;
            float x = (Screen.width - w) * 0.5f, y = HudRows.Up("rage", HudRows.Skill, 24f, h, w);
            float jump = won != null && since < 0.25f ? Mathf.Sin(since / 0.25f * Mathf.PI) : 0f;
            HudGlass.Edged(new Rect(x + 4f * s, y, w, 24f * s), name, HudGlass.Body, 17f * s, HudGlass.Ivory, TextAnchor.MiddleLeft, 2f * s, true);
            HudGlass.Edged(new Rect(x - 4f * s, y - 3f * s, w, 27f * s), Loc.F("{0}초", Mathf.Max(0f, seconds).ToString("0.0")), HudGlass.Body, (21f + 7f * jump) * s, HudGlass.Ivory, TextAnchor.MiddleRight, 2f * s, true);
            HudGlass.Gauge(new Rect(x, y + 28f * s, w, (12f + 4f * jump) * s), share, colour, s);
            if (flurry >= 2)
            {
                float hop = ago < 0.16f ? 1f - ago / 0.16f : 0f;
                var tint = HudGlass.GoldText;
                tint.a = Mathf.Clamp01((KnightRushFeel.ChainKeep - ago) / 0.3f);
                HudGlass.Edged(new Rect(x, y - (12f + 10f * hop) * s, w, 36f * s), "×" + flurry, HudGlass.Body, (27f + Mathf.Min(12f, flurry) * 0.6f + 11f * hop) * s, tint, TextAnchor.MiddleCenter, 2.6f * s, true);
            }
            if (won == null) return;
            var gold = HudGlass.GoldText;
            gold.a = Mathf.Clamp01((1.1f - since) / 0.35f);
            HudGlass.Edged(new Rect(x, y - (20f + 16f * Mathf.Clamp01(since / 1.1f)) * s, w, 26f * s), won, HudGlass.Body, (24f + 8f * jump) * s, gold, TextAnchor.MiddleRight, 2.4f * s, true);
        }
    }
}
