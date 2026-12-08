using System.Globalization;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1025 (user 12-07 2v2 test: "대연회장 왈츠가 너무 불친절함"): a line of help for this PC's own pawn at the waltz.
    // At the boarding opening in the dais balustrade it counts down to the next queen standing still there and says
    // "now" while the green lamps are lit; on a queen's shoulders it counts down to the moment *that* queen stands still
    // in front of the stage (8.4 s from the dais; a lap, 48 s, if that stop is missed) and says "now" while the stage lamps are lit.
    // Read-only: it looks at the same clock as the couples (BanquetWaltz) and draws nothing in the world.
    public sealed class BanquetWaltzCoach : MonoBehaviour
    {
        // The lamps' window around a stop (ClockLamp's from/to in GrandBanquetHallBuilder).
        const float Before = 1.2f, After = .4f;
        string line;
        bool now;

        static float Period => BanquetWaltz.Stop / BanquetWaltz.Speed;

        void LateUpdate()
        {
            line = null;
            var target = MiniGameBase.LocalDriver?.FollowTarget;
            if (target == null || GameMenu.IsOpen) return;
            var p = transform.InverseTransformPoint(target.position);
            double clock = ObstacleClock.Now;
            float period = Period;
            const float daisY = GrandBanquetHallBuilder.DaisY, daisZ = GrandBanquetHallBuilder.DaisZ, stageY = GrandBanquetHallBuilder.StageY;

            // At the boarding opening: some queen stands still there at every whole period (couple 0 at clock 0).
            if (Mathf.Abs(p.x - BanquetWaltz.BoardX) < 5f && p.z > daisZ - 1.5f && p.z < daisZ + 5f && p.y > daisY - .6f && p.y < daisY + 3f)
            {
                Say(Wait(clock, 0.0, period), "지금! 여왕 드레스로 뛰어 붙기 (우클릭)", "다음 여왕이 멈출 때까지 {0}초");
                return;
            }

            // Riding: on top of the nearest queen's gown, away from the stage.
            if (p.y < stageY - .4f || p.y > stageY + 3.5f || p.x < GrandBanquetHallBuilder.StageX1 + .8f) return;
            int couple = -1;
            float best = 1.7f;
            for (int i = 0; i < BanquetWaltz.Couples; i++)
            {
                float d = Vector2.Distance(BanquetWaltz.Queen(i, clock), new Vector2(p.x, p.z));
                if (d < best) { best = d; couple = i; }
            }
            if (couple < 0) return;
            // Couple i is i stops ahead of couple 0, so it stands in front of the stage i periods before couple 0 does.
            Say(Wait(clock, GrandBanquetHallBuilder.AlightAt - couple * period, BanquetWaltz.Lap), "지금! 무대로 건너 내리기",
                "무대 앞에 멈출 때까지 {0}초 · 어깨 위에서 기다리기");
        }

        // Seconds until the next stop at `at` (mod `every`), or a negative number while the lamps are lit.
        static float Wait(double clock, double at, float every)
        {
            double u = (clock - at) % every;
            if (u < 0.0) u += every;
            if (u <= After || u >= every - Before) return -1f;
            return (float)(every - u);
        }

        void Say(float wait, string go, string count)
        {
            now = wait < 0f;
            line = now ? Loc.T(go) : Loc.F(count, wait.ToString("0.0", CultureInfo.InvariantCulture));
        }

        void OnGUI()
        {
            if (line == null || Event.current.type != EventType.Repaint || LoadingScreenView.Showing) return;
            float s = HudGlass.Scale;
            float size = 16f * s, need = HudGlass.Width(line, HudGlass.Body, size, true) + 48f * s;
            float width = Mathf.Min(need, Screen.width - 16f), h = 34f * s;
            if (need > width) size *= width / need;
            var box = new Rect((Screen.width - width) * .5f, Screen.height * .62f, width, h);
            HudGlass.Shadow(box, s, 6f, 2f, .35f);
            HudGlass.Box(box, s);
            float edge = Mathf.Max(1f, s);
            // the lamps' green while they are lit, their unlit brass otherwise
            HudGlass.Round(new Rect(box.x + edge, box.y + edge, 4f * s, h - 2f * edge), now ? new Color(.45f, 1f, .5f) : new Color(.8f, .65f, .3f), 0f);
            HudGlass.Text(new Rect(box.x + 4f * s, box.y, width - 4f * s, h), line, HudGlass.Body, size, now ? new Color(.7f, 1f, .7f) : HudGlass.Ivory, TextAnchor.MiddleCenter, true);
        }
    }
}
