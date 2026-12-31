using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// R1234 (the user 12-30: "독수리가 붙잡힐 때 아무것도 없어서 어떻게 해야 될 지 모르겠어 UI 표시 있으면 좋을 듯(폰 러쉬에서 스킬 조준 UI처럼)"):
    /// what to do with the eagle over this player's pawn, in the skills' own way (PawnRushSkillPrompts, R1227): a gold ring round the
    /// leg to take and, right of the piece, the grab key held down with "다리 잡기" under it. Dim while the eagle comes, bright as
    /// soon as the key takes the leg (CourseEagleFlights.LegFor, the judgement's own test), gone once the pawn hangs from it.
    /// One for each relieved section (CourseEagles.Begin), on every PC, for its own player only.
    /// </summary>
    public sealed class CourseEaglePrompt : MonoBehaviour
    {
        // The skill prompts' places and sizes (1280 x 720): PawnRushSkillPrompts' Side, Top, WordAt, WordSize and Size. RowOver: this
        // much higher while a skill has its own keys there. MarkScale: HudKeys' mouse as tall as theirs.
        const float Side = 240f, Top = .486f, Tall = 63f, WordAt = 73f, WordSize = 26f, Size = .7f, RowOver = 92f, MarkScale = 3.1f;
        const float Dim = .42f, FadeSeconds = .15f;
        /// <summary>The ring round a leg: its radius out in the course (m), and on the screen at least and at most (1280 x 720).</summary>
        const float RingRadius = .3f, RingLeast = 13f, RingMost = 40f;
        /// <summary>Faster than this with no eagle of its own, a pawn hangs from another's (a client is not told) (m/s).</summary>
        const float Flown = 7f;

        static readonly GameKey[] Grab = { GameKey.Grab };

        CourseEagleFlights flights;
        bool left, reach;
        float shown, bright, middle = .5f;
        Vector3 foot;

        public void Set(CourseEagleFlights of)
        {
            flights = of;
            useGUILayout = false;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || flights == null) return;
            var driver = MiniGameBase.LocalDriver as Component;
            var cam = Camera.main;
            bool on = false;
            if (driver != null && cam != null && !GameMenu.IsOpen && !LoadingScreenView.Showing)
            {
                var me = driver.GetComponentInParent<ICarriable>();
                var pawn = driver.GetComponentInParent<IMiniGamePawn>();
                if (me != null && (pawn == null || flights.HasEagle(me) || pawn.HipsVelocity.sqrMagnitude < Flown * Flown) &&
                    flights.LegFor(me, pawn != null && pawn.Down, ref left, out Vector3 at, out bool takes) && InMiddle(cam, me.HipsPosition))
                {
                    on = true;
                    foot = at;
                    reach = takes;
                }
            }
            float dt = Mathf.Min(.1f, Time.unscaledDeltaTime);
            shown = Mathf.MoveTowards(shown, on ? 1f : 0f, dt / FadeSeconds);
            if (shown <= 0f) { bright = 0f; return; }
            bright = Mathf.MoveTowards(bright, reach ? 1f : 0f, dt / FadeSeconds);
            var was = GUI.color;
            float alpha = was.a * shown * Mathf.Lerp(Dim, 1f, bright);
            if (cam != null) Ring(cam, alpha);
            Key(alpha);
            GUI.color = was;
        }

        // The camera follows this pawn (not another one's race); the marks stand about it, following only a real move (as the skills').
        bool InMiddle(Camera cam, Vector3 hips)
        {
            var at = cam.WorldToViewportPoint(hips + Vector3.up * .3f);
            if (at.z <= 0f || at.x < .25f || at.x > .75f || at.y < -.1f || at.y > 1.1f) return false;
            if (shown <= 0f) middle = at.x;
            else if (Mathf.Abs(at.x - middle) > .02f) middle = Mathf.Lerp(middle, at.x, 1f - Mathf.Exp(-5f * Mathf.Min(.1f, Time.unscaledDeltaTime)));
            return true;
        }

        void Ring(Camera cam, float alpha)
        {
            Vector3 mid = foot + Vector3.down * (CourseEagleBird.LegReach * .3f);
            var at = cam.WorldToScreenPoint(mid);
            if (at.z <= .1f) return;
            float s = HudGlass.Scale;
            float metre = Screen.height / (2f * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) * at.z);
            float r = Mathf.Clamp(RingRadius * metre, RingLeast * s, RingMost * s);
            // (in reach it beats: now)
            r *= 1f + .09f * bright * Mathf.Sin(Time.unscaledTime * 9f);
            float x = at.x, y = Screen.height - at.y, line = 3f * s, rim = 1.6f * s;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            HudGlass.Round(new Rect(x - r - rim, y - r - rim, (r + rim) * 2f, (r + rim) * 2f), HudGlass.Hex(0x2A180E, .8f), r + rim, line + 2f * rim);
            HudGlass.Round(new Rect(x - r, y - r, r * 2f, r * 2f), HudGlass.Gold, r, line);
        }

        void Key(float alpha)
        {
            float u = HudGlass.Scale * Size, k = MarkScale * u, x = Mathf.Round(Screen.width * middle + Side * HudGlass.Scale);
            float y = Mathf.Round(Screen.height * Top) - (HudRows.MarksUp ? RowOver * HudGlass.Scale : 0f);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            float wide = HudKeys.Marks(Grab, true, default, k, false);
            HudKeys.Marks(Grab, true, new Rect(Mathf.Round(x - wide * .5f), y, wide, Tall * u), k, true);
            Word(new Rect(x - 200f * u, y + WordAt * u, 400f * u, WordSize * 1.3f * u), Loc.T("다리 잡기"), WordSize * u, u);
        }

        // As the skill prompts write theirs: a dark edge all round, a thinner one while it is seen through.
        static void Word(Rect r, string word, float size, float u)
        {
            if (GUI.color.a > .99f)
            {
                HudGlass.Edged(r, word, HudGlass.Body, size, HudGlass.Ivory, TextAnchor.MiddleCenter, 2.4f * u, true);
                return;
            }
            var dark = HudGlass.Hex(0x2A180E, .34f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * .25f;
                HudGlass.Text(new Rect(r.x + Mathf.Cos(a) * 2f * u, r.y + Mathf.Sin(a) * 2f * u, r.width, r.height), word, HudGlass.Body, size, dark, TextAnchor.MiddleCenter, true);
            }
            HudGlass.Text(r, word, HudGlass.Body, size, HudGlass.Ivory, TextAnchor.MiddleCenter, true);
        }
    }
}
