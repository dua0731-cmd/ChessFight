using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // QA 16 · 17 (2026-12-09, the team's QA list: "폰러시 시작하고 입장 시 로딩 중일 때 카운트다운 1에서 로딩 중이라 이상함",
    // "폰러시 출발 전에 왕좌부터 시작 지점까지 카메라 무빙으로 전체 코스를 한 번 보여준 후 3,2,1 출발하도록 해야 함"):
    // the 3, 2, 1 left the entrance screen (it stood on its 1 while the match scene loaded) and plays here, in the match,
    // after a fly-over of the whole course.
    //
    // An online round's start bar sinks at the shared start plus FlySeconds plus its countdown (SteamPawnRushLink
    // ArmStartBar). From the shared start this flies the camera from the throne (CrownFinish) back over every section to
    // the start, eases into the player's own camera at the end, then shows 3, 2, 1 and "출발!" over the sinking bar. It
    // only reads the bar's time (StartBar.Remaining, on the obstacle clock), so every PC flies and counts alike. Offline
    // tests (no clocked bar) are left as they were. Drawn after OrbitCamera (order 150), which recomputes its own pose each
    // frame, so taking the camera for a while leaves nothing behind.
    [DefaultExecutionOrder(10000)]
    public sealed class PawnRushIntroFly : MonoBehaviour
    {
        /// <summary>The fly-over's length (s), added before the bar's countdown in an online round. Every PC must use the
        /// same number (SteamSession.Protocol v83 on main - R1051; the 12.9-test build's v80).</summary>
        public const float FlySeconds = 7f;
        const float BlendSeconds = 1.1f, GoShown = .8f;
        const float Height = 16f, Behind = 15f, LookAhead = 18f;

        static PawnRushIntroFly current;

        readonly List<Vector3> path = new List<Vector3>();
        readonly List<float> along = new List<float>();
        float length;
        bool built, flew, instantHeld;
        GUIStyle numberStyle;

        /// <summary>Once per online round, when its start bar is set to the shared clock.</summary>
        public static void Ensure()
        {
            if (current != null) return;
            current = new GameObject("Pawn Rush intro fly-over").AddComponent<PawnRushIntroFly>();
        }

        void OnDestroy()
        {
            HoldInstant(false);
            if (current == this) current = null;
        }

        void OnDisable() => HoldInstant(false);

        // R1052 (the user after the 12-09 build test: "폰 러쉬 마차뜰 시작 할 때 ... 폰 러쉬 조명 후처리가 자연스럽게 이어지지
        // 않았어"): the places' light (ZoneLight - the course looks, the yard, the library, the observatory, the vault) follows
        // the camera at once while it flies, as on RoundPrewarm's tour. Eased (ZoneLight.EaseSeconds), each look trailed the
        // camera by most of a second - a hundred metres and more at the fly's speed - so a hall was shown in the light of the
        // ones before it, and the throne was first seen in the start's light.
        void HoldInstant(bool on)
        {
            if (on == instantHeld) return;
            instantHeld = on;
            ZoneLight.Instant = on;
        }

        float Remaining => StartBar.Current != null && StartBar.Current.Clocked ? StartBar.Current.Remaining : -1f;
        float Countdown => StartBar.Current != null ? StartBar.Current.Countdown : 3f;

        void LateUpdate()
        {
            float left = Remaining;
            if (left < 0f || LoadingScreenView.Showing) { HoldInstant(false); return; }
            float flyLeft = left - Countdown;
            if (flyLeft <= 0f || flyLeft > FlySeconds + .5f) { if (flyLeft <= 0f) flew = true; HoldInstant(false); return; }
            if (flew) { HoldInstant(false); return; }
            if (!built) Build();
            if (path.Count < 2) return;
            var cam = Camera.main;
            if (cam == null) return;
            HoldInstant(true);

            float u = Mathf.Clamp01(1f - flyLeft / FlySeconds);
            float eased = u * u * (3f - 2f * u);
            float s = eased * length;
            Vector3 here = At(s), ahead = At(s + LookAhead);
            Vector3 dir = ahead - here;
            dir.y = 0f;
            if (dir.sqrMagnitude < .01f) dir = Vector3.forward;
            dir.Normalize();
            Vector3 pos = here + Vector3.up * Height - dir * Behind;
            var rot = Quaternion.LookRotation((ahead + Vector3.up * 1.5f) - pos, Vector3.up);

            // The last BlendSeconds ease into the player's own camera (OrbitCamera already put it where it wants to be).
            float blend = Mathf.Clamp01((BlendSeconds - flyLeft) / BlendSeconds);
            blend = blend * blend * (3f - 2f * blend);
            var own = cam.transform;
            cam.transform.SetPositionAndRotation(Vector3.Lerp(pos, own.position, blend), Quaternion.Slerp(rot, own.rotation, blend));
        }

        // The path from the throne back to the start: the crown, each section's middle (last slot first), the start bar.
        void Build()
        {
            built = true;
            path.Clear();
            var round = PawnRushRound.Current;
            var sections = new List<PawnRushSection>();
            if (round != null) foreach (var section in round.Sections) if (section != null) sections.Add(section);
            sections.Sort((a, b) => b.Slot.CompareTo(a.Slot));
            if (CrownFinish.Current != null) path.Add(CrownFinish.Current.transform.position);
            foreach (var section in sections) path.Add(Middle(section.transform));
            if (StartBar.Current != null) path.Add(StartBar.Current.transform.position);
            along.Clear();
            length = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                if (i > 0) length += Vector3.Distance(path[i - 1], path[i]);
                along.Add(length);
            }
        }

        // A section's middle by its colliders (the floors and walls one runs on); its pivot when they say nothing sane.
        static Vector3 Middle(Transform section)
        {
            bool any = false;
            var bounds = new Bounds();
            foreach (var c in section.GetComponentsInChildren<Collider>())
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                if (!any) { bounds = c.bounds; any = true; }
                else bounds.Encapsulate(c.bounds);
            }
            if (!any || bounds.size.magnitude > 600f) return section.position;
            return new Vector3(bounds.center.x, bounds.min.y + Mathf.Min(bounds.size.y, 4f), bounds.center.z);
        }

        Vector3 At(float s)
        {
            if (s <= 0f) return path[0];
            for (int i = 1; i < path.Count; i++)
            {
                if (s > along[i]) continue;
                float span = along[i] - along[i - 1];
                return span > 0f ? Vector3.Lerp(path[i - 1], path[i], (s - along[i - 1]) / span) : path[i];
            }
            return path[path.Count - 1];
        }

        // 3, 2, 1 over the bar's last seconds, "출발!" as it sinks.
        void OnGUI()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            if (StartBar.Current == null || !StartBar.Current.Clocked || LoadingScreenView.Showing || SettingsWindow.IsOpen) return;
            float left = StartBar.Current.Remaining;
            float since = -(float)(StartBar.Current.ReleaseClock - Gameplay.ObstacleClock.Now);
            string text;
            float age;
            if (left > 0f && left <= Countdown) { int n = Mathf.CeilToInt(left); text = n.ToString(); age = n - left; }
            else if (left <= 0f && since >= 0f && since < GoShown) { text = Loc.T("출발!"); age = since; }
            else return;
            float h = Screen.height;
            if (numberStyle == null)
            {
                numberStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow, fontStyle = FontStyle.Bold };
                var font = RuntimePanels.TitleFont != null ? RuntimePanels.TitleFont : RuntimePanels.KoreanFont;
                if (font != null) numberStyle.font = font;
            }
            // each number slams in from 1.6x and fades over its second
            float pop = 1f + .6f * Mathf.Pow(1f - Mathf.Clamp01(age / .18f), 3f);
            float alpha = 1f - Mathf.Clamp01((age - .7f) / .3f);
            numberStyle.fontSize = Mathf.RoundToInt(h * (text.Length > 1 ? .13f : .22f) * pop);
            var box = new Rect(0f, h * .18f, Screen.width, h * .32f);
            var old = GUI.color;
            numberStyle.normal.textColor = Color.white;
            float off = Mathf.Max(2f, h * .006f);
            GUI.color = new Color(.55f, .38f, .12f, .95f * alpha);   // the entrance screen's hard brass shadow
            GUI.Label(new Rect(box.x + off, box.y + off, box.width, box.height), text, numberStyle);
            GUI.color = new Color(1f, .97f, .9f, alpha);
            GUI.Label(box, text, numberStyle);
            GUI.color = old;
        }
    }
}
