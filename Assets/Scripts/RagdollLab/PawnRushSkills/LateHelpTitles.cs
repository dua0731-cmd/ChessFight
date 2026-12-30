using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1258 (dy: "막 화면에 타이틀처럼 뜨면서"): the big words across the screen: "7랭크의 폰" for the one who gets the buff, "승격을 거부한 폰" for
    /// everybody, with the name of the one who has just become a giant. They slam in, stand a moment and slide off. Korean only: a prototype.
    /// </summary>
    public sealed class LateHelpTitles : MonoBehaviour
    {
        const float SlamFor = 0.17f, LeaveFor = 0.28f;

        static LateHelpTitles shown;
        string kicker, title, line;
        float began, stands, high, big;
        Color letters, band, rim;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            shown = null;
            RagdollPawn.SkillFx -= Hear;
            RagdollPawn.SkillFx += Hear;
        }

        static void Hear(SkillFxEvent e)
        {
            if (e.by == null || e.Old) return;
            if (e.kind == SkillFxKind.SeventhRank && e.count == 1 && e.by.IsSelf)
                Show("승격까지 단 한 칸", "7랭크의 폰", "묵직하게 밀고 나가라! 더 빠르고, 덜 밀리고, 덜 지친다", 2.6f, 0.27f, 78f,
                     HudGlass.Hex(0xFFD777), new Color(0.12f, 0.07f, 0.03f, 0.86f), HudGlass.Hex(0xE0A83C));
            else if (e.kind == SkillFxKind.GiantPawn && e.count == RagdollPawn.GiantBegins)
            {
                bool self = e.by.IsSelf;
                string who = string.IsNullOrEmpty(e.by.DisplayName) ? "뒤처졌던 폰" : e.by.DisplayName;
                Show(self ? "퀸은 필요 없다" : who + ", 거인이 되어 돌아왔다", "승격을 거부한 폰", self ? "좌클릭 덮치기    우클릭 붙잡아 던지기    점프 내려찍기" : null,
                     self ? 2.1f : 1.9f, 0.17f, 84f, HudGlass.Hex(0xFFF1D6), new Color(0.36f, 0.05f, 0.04f, 0.88f), HudGlass.Hex(0xFFC94D));
            }
        }

        static void Show(string kicker, string title, string line, float stands, float high, float big, Color letters, Color band, Color rim)
        {
            if (shown == null)
            {
                var go = new GameObject("Late help titles");
                DontDestroyOnLoad(go);
                shown = go.AddComponent<LateHelpTitles>();
            }
            shown.kicker = kicker; shown.title = title; shown.line = line;
            shown.stands = stands; shown.high = high; shown.big = big;
            shown.letters = letters; shown.band = band; shown.rim = rim;
            shown.began = Time.time;
            shown.enabled = true;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            float t = Time.time - began, end = SlamFor + stands;
            if (t > end + LeaveFor) { enabled = false; return; }
            GUI.depth = -40;
            float s = HudGlass.Scale, w = Screen.width, h = Screen.height;
            float came = Mathf.Clamp01(t / SlamFor), left = Mathf.Clamp01((t - end) / LeaveFor);
            float y = h * high, tall = big * 1.32f * s;
            var matrix = GUI.matrix;
            var colour = GUI.color;

            // The band sweeps in from the left and out to the right.
            float open = 1f - (1f - came) * (1f - came), shut = left * left;
            float from = Mathf.Lerp(-0.1f * w, 1.1f * w, shut), to = Mathf.Lerp(-0.1f * w, 1.1f * w, open);
            var strip = new Rect(from, y - tall * 0.5f, to - from, tall);
            HudGlass.Slant(strip, 0.3f, band);
            HudGlass.Slant(new Rect(from, strip.y - 5f * s, to - from, 3f * s), 0f, rim);
            HudGlass.Slant(new Rect(from, strip.yMax + 2f * s, to - from, 3f * s), 0f, rim);

            // The words slam in from far too big, shake for a moment, then creep on slowly.
            float size = came < 1f ? Mathf.Lerp(2.6f, 1f, came * came) : 1f + 0.018f * (t - SlamFor);
            float shake = came >= 1f ? Mathf.Exp(-(t - SlamFor) * 9f) * 9f * s : 0f;
            var at = new Vector2(w * 0.5f + Mathf.Sin(t * 91f) * shake + shut * w * 0.35f, y + Mathf.Sin(t * 113f) * shake);
            GUI.matrix = matrix * Matrix4x4.TRS(at, Quaternion.identity, new Vector3(size, size, 1f));
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(came * 1.6f) * (1f - left));
            var box = new Rect(-w, -tall * 0.5f, 2f * w, tall);
            HudGlass.Text(box, title, HudGlass.Display(title), big * s, letters, TextAnchor.MiddleCenter, true, 4f * s, true);
            GUI.matrix = matrix;

            // The small lines come a moment later.
            float late = Mathf.Clamp01((t - SlamFor - 0.12f) / 0.2f) * (1f - left);
            GUI.color = new Color(1f, 1f, 1f, late);
            float drift = (1f - late) * 26f * s;
            HudGlass.Text(new Rect(-drift, strip.y - 40f * s, w, 32f * s), kicker, HudGlass.Body, 22f * s, rim, TextAnchor.MiddleCenter, true, 2f * s, true);
            HudGlass.Text(new Rect(drift, strip.yMax + 10f * s, w, 32f * s), line, HudGlass.Body, 20f * s, Color.white, TextAnchor.MiddleCenter, true, 2f * s, true);
            GUI.color = colour;
        }
    }
}
