using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-29 (the user's skill rework, Docs/GameModes/SwordFight/SKILL_REWORK_PLAN_v0.1.md): says on the screen which
    /// Sword Fight this run plays while 개편판 (SwordVariant.Trio) is on - through the development switch SwordTrial
    /// (Core/SwordVariants.cs: the launch option, or F6 in the match scene offline), because the room's host plays it, or in the
    /// skill test bed (SwordFightSkillBed: it starts on it, F6 there too) -
    /// so nobody takes 개편판 for the user's fixed version, or the other way round. Development builds and the Editor only.
    /// While the fixed version plays it draws nothing, except for a few seconds after 개편판 went back to it.
    /// SwordFightMatch adds it to itself (ReworkAwake). Text for the team, never for players: no string table.
    /// </summary>
    public sealed class SwordTrialBadge : MonoBehaviour
    {
        const float BackSeconds = 4f;
        static Texture2D fill;
        GUIStyle title, note;
        SwordVariant last;
        float backAt = -100f;

        void OnEnable() { last = SwordReworkNow.Variant; }

        void Update()
        {
            var now = SwordReworkNow.Variant;
            if (now == last) return;
            if (last == SwordVariant.Trio && now == SwordVariant.Final) backAt = Time.unscaledTime;
            last = now;
        }

        void OnGUI()
        {
            if (!Debug.isDebugBuild || Event.current.type != EventType.Repaint) return;
            bool trio = SwordReworkNow.Variant == SwordVariant.Trio;
            if (!trio && Time.unscaledTime - backAt >= BackSeconds) return;
            float ui = Mathf.Max(0.6f, Screen.height / 1080f);
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, richText = false };
                note = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, richText = false };
                title.normal.textColor = new Color(1f, 0.82f, 0.35f);
                note.normal.textColor = new Color(0.92f, 0.92f, 0.92f);
            }
            if (fill == null)
            {
                fill = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                fill.SetPixel(0, 0, Color.white);
                fill.Apply();
            }
            title.fontSize = Mathf.RoundToInt(15 * ui);
            note.fontSize = Mathf.RoundToInt(11 * ui);
            var box = new Rect(10f * ui, 8f * ui, (trio ? 430f : 150f) * ui, (trio ? 62f : 26f) * ui);
            var was = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.62f);
            GUI.DrawTexture(box, fill);
            GUI.color = was;
            float x = box.x + 8f * ui, w = box.width - 16f * ui;
            if (trio)
            {
                GUI.Label(new Rect(x, box.y + 3f * ui, w, 20f * ui), "개편판 (개발용 · 확정판 아님)", title);
                GUI.Label(new Rect(x, box.y + 23f * ui, w, 18f * ui), "모아 베기 · 피해 게이지 · 늦게 일어남 없음   오프라인 F6: 확정판", note);
                GUI.Label(new Rect(x, box.y + 41f * ui, w, 18f * ui), "연계 베기(스킬 뒤 1.5초 안 베기 1.35배) · 셋째 스킬 우클릭 · 퀸은 F · E도 새것", note);
            }
            else GUI.Label(new Rect(x, box.y + 3f * ui, w, 20f * ui), "확정판", title);
        }
    }
}
