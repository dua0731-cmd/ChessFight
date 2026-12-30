using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1259 (dy: "막 화면에 타이틀처럼 뜨면서"): the big words across the screen: "7랭크의 폰" for the one who gets the buff, "승격을 거부한 폰" for
    /// everybody, with the name of the one who has just become a giant. They slam in, stand a moment and slide off. Korean only: a prototype.
    ///
    /// dy 2026-12-31 (it had the buff in its last match and saw nothing of it): once the words are gone, a plate at the top of the screen
    /// stands for as long as the 7th rank lasts - what it is, how far the throne room still is and what happens there. While the room holds
    /// the crown back for those behind (PawnRushRules.LateWait) everyone has one that counts it down.
    /// </summary>
    public sealed class LateHelpTitles : MonoBehaviour
    {
        const float SlamFor = 0.17f, LeaveFor = 0.28f;

        static LateHelpTitles shown;
        string kicker, title, line;
        float began = -100f, stands, high, big;
        Color letters, band, rim;
        RagdollPawn own;        // this PC's own pawn while it is on the 7th rank
        float metres = -1f, behind = -1f, lookAt;   // m it still has to go, and had as the first of all came in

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
            if (e.kind == SkillFxKind.SeventhRank && e.count == RagdollPawn.SeventhComes)
            {
                Ready();
                if (!e.by.IsSelf) return;
                shown.own = e.by;
                shown.metres = shown.behind = -1f;
                shown.Look(true);
                Show(HallReached ? "선두가 알현실에 들어갔다" : "선두가 마지막 코스에 들어섰다", "7랭크의 폰",
                     shown.Grows ? "폰인 채로 알현실에 들어가면 거인이 된다!" : "더 빠르고, 덜 밀리고, 덜 지친다. 따라잡아라!", 3.4f, 0.27f, 78f,
                     HudGlass.Hex(0xFFD777), new Color(0.12f, 0.07f, 0.03f, 0.86f), HudGlass.Hex(0xE0A83C));
            }
            else if (e.kind == SkillFxKind.GiantPawn && e.count == RagdollPawn.GiantBegins)
            {
                bool self = e.by.IsSelf;
                string who = string.IsNullOrEmpty(e.by.DisplayName) ? "뒤처졌던 폰" : e.by.DisplayName;
                Show(self ? "퀸은 필요 없다" : who + ", 거인이 되어 돌아왔다", "승격을 거부한 폰", self ? "좌클릭 덮치기    우클릭 붙잡아 던지기    점프 내려찍기" : null,
                     self ? 2.1f : 1.9f, 0.17f, 84f, HudGlass.Hex(0xFFF1D6), new Color(0.36f, 0.05f, 0.04f, 0.88f), HudGlass.Hex(0xFFC94D));
            }
        }

        static float Since => LateHelp.SinceFirst != null ? LateHelp.SinceFirst() : -1f;

        /// <summary>The first of all is in the throne room. Only the room's early buff comes before that; without it the host's word may be here a
        /// moment before this PC has seen that one walk in.</summary>
        static bool HallReached => Since >= 0f || PawnRushRules.Current.Late != PawnRushRules.LateEarly;

        void Look(bool now)
        {
            if (own == null || !now && Time.time < lookAt) return;
            lookAt = Time.time + 0.15f;
            float left = LateHelp.ToGo != null ? LateHelp.ToGo(own.Team, own.FeetPoint) : -1f;
            if (left < 0f) return;
            metres = left;
            if (behind < 0f && HallReached) behind = left;
        }

        static bool Fetches => PawnRushRules.Current.Late == PawnRushRules.LateFetch;

        /// <summary>Coming in as things stand makes it a giant (LateHelpRule's word is the host's; one only a little late has the buff alone).</summary>
        bool Grows => HallReached && (behind > LateHelp.GiantFrom || Since > LateHelp.LateFrom || Fetches && metres > LateHelp.FetchFar);

        static void Ready()
        {
            if (shown == null)
            {
                var go = new GameObject("Late help titles");
                DontDestroyOnLoad(go);
                shown = go.AddComponent<LateHelpTitles>();
            }
            shown.enabled = true;
        }

        static void Show(string kicker, string title, string line, float stands, float high, float big, Color letters, Color band, Color rim)
        {
            Ready();
            shown.kicker = kicker; shown.title = title; shown.line = line;
            shown.stands = stands; shown.high = high; shown.big = big;
            shown.letters = letters; shown.band = band; shown.rim = rim;
            shown.began = Time.time;
        }

        /// <summary>What stands at the top for as long as it lasts. False: nothing does now.</summary>
        bool Plate(float s)
        {
            float waits = LateHelp.CrownWaits != null ? LateHelp.CrownWaits() : 0f, since = Since;
            bool late = own != null && own.SeventhNow, coming = AnyLate();
            if (!late && waits <= 0f) return false;
            HudGlass.Said said;
            if (late)
            {
                int fetch = Mathf.CeilToInt(LateHelp.FetchAfter - Mathf.Max(0f, since));
                string line = !HallReached ? "더 빠르고, 덜 밀리고, 덜 지친다. 선두를 따라잡아라!"
                    : Fetches && metres > LateHelp.FetchFar
                        ? fetch > 0 ? $"폰인 채로 기다리면 {fetch}초 뒤 알현실 문 앞으로 불려 가 거인이 된다" : "곧 알현실 문 앞으로 불려 간다"
                    : (Grows ? "폰인 채로 알현실에 들어가면 거인이 된다" : "더 빠르고, 덜 밀리고, 덜 지친다") + (waits > 0f ? $". 왕관은 {Mathf.CeilToInt(waits)}초 동안 잠겨 있다" : "");
                said = new HudGlass.Said { Face = PieceKind.Pawn, Team = own.Team, Ring = 1f, Title = "7랭크의 폰", Line = line,
                                           Right = metres >= 0f ? Mathf.CeilToInt(metres) + " m" : null, Strip = HudGlass.Hex(0xFFC93C) };
            }
            else said = new HudGlass.Said { Crowned = true, Title = "왕관이 잠겨 있다", Line = coming ? "뒤처진 폰이 오는 중. 들어오면 곧 열린다" : "거인이 들어왔다. 곧 열린다", Right = Mathf.CeilToInt(waits) + "초" };
            float size = 1.3f * s, room = HudRows.TopRoom;
            var area = HudGlass.NoticeSize(said, size, room);
            HudGlass.Notice(said, new Rect((Screen.width - area.x) * 0.5f, HudRows.Down("late help", HudRows.Crown + 1, 92f * s, area.y), area.x, area.y), size, room);
            return true;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            float t = Time.time - began, end = SlamFor + stands;
            Look(false);
            GUI.depth = -40;
            float s = HudGlass.Scale, w = Screen.width, h = Screen.height;
            if (t > end + LeaveFor)
            {
                // (it stays on while anyone is on the 7th rank: the crown may be held back for them)
                if (!Plate(s) && !AnyLate()) enabled = false;
                return;
            }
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

        static bool AnyLate()
        {
            foreach (var p in RagdollPawn.All) if (p != null && p.SeventhNow) return true;
            return false;
        }
    }
}
