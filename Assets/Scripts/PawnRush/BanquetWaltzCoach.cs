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
    // in front of the stage and says "now" while the stage lamps are lit.
    // R1027 (the user 12-09: "왈츠는 여왕 옷깃이나 어깨를 잡는 걸로 해줘"): the queens' shoulders are level with the gallery
    // and a pawn holds on by a queen's gold collar. R1045: it gets off where she stands still in front of the stage's
    // north end (5.0 s from the dais), walking across onto the rostrum, which is level with her shoulders (her next stop,
    // by the big kettledrum, is no way off any more): the count is to that stop. Riding is looked at first: a queen
    // standing at the boarding opening is inside the opening's area.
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
            const float daisY = GrandBanquetHallBuilder.DaisY, daisZ = GrandBanquetHallBuilder.DaisZ, shoulder = BanquetWaltz.Shoulder;

            // Riding: on the shoulders of the nearest queen or hanging from her collar, off the gallery and the stage.
            if (p.y > shoulder - 1.6f && p.y < shoulder + 3.5f && p.z < daisZ - .2f && p.x > GrandBanquetHallBuilder.StageX1 + .3f)
            {
                int couple = -1;
                float best = BanquetWaltz.ShoulderR + .4f;
                for (int i = 0; i < BanquetWaltz.Couples; i++)
                {
                    float d = Vector2.Distance(BanquetWaltz.Queen(i, clock), new Vector2(p.x, p.z));
                    if (d < best) { best = d; couple = i; }
                }
                if (couple >= 0)
                {
                    // Couple i is i stops ahead of couple 0, so it stands in front of the stage i periods before couple 0
                    // does (StageStops: the rostrum's one stop).
                    float wait = float.MaxValue;
                    for (int k = 0; k < BanquetWaltz.StageStops && wait >= 0f; k++)
                    {
                        float w = Wait(clock, BanquetWaltz.AlightAt + (k - couple) * period, BanquetWaltz.Lap);
                        wait = w < 0f ? -1f : Mathf.Min(wait, w);
                    }
                    Say(wait, "지금! 옷깃을 놓고 단상으로 걸어 내리기", "단상 앞에 멈출 때까지 {0}초 · 옷깃을 잡고 기다리기");
                    return;
                }
            }

            // At the boarding opening: some queen stands still there at every whole period (couple 0 at clock 0).
            if (Mathf.Abs(p.x - BanquetWaltz.BoardX) < 5f && p.z > daisZ - 1.5f && p.z < daisZ + 5f && p.y > daisY - .6f && p.y < daisY + 3f)
                Say(Wait(clock, 0.0, period), "지금! 여왕 어깨로 건너가 금 옷깃 잡기 (우클릭)", "다음 여왕이 멈출 때까지 {0}초");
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
