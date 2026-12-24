using System.Globalization;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using BE = ChessFight.Network.BanquetEasyRules;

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
    // R1059 (the relief, BanquetEasyRules): once the waltz stands at its stops it counts to the moment a gate is down at
    // the boarding place, and on a queen to the moment *her* gate is down at the rostrum; nothing to hold any more.
    // Read-only: it looks at the same clock as the couples (BanquetWaltz) and draws nothing in the world.
    public sealed class BanquetWaltzCoach : MonoBehaviour
    {
        // The lamps' window around a stop (ClockLamp's from/to in GrandBanquetHallBuilder).
        const float Before = 1.2f, After = .4f;
        const float DaisY = GrandBanquetHallBuilder.DaisY, DaisZ = GrandBanquetHallBuilder.DaisZ, Shoulder = BanquetWaltz.Shoulder;
        string line;
        bool now;
        WaltzCouple[] couples;

        static float Period => BanquetWaltz.Stop / BanquetWaltz.Speed;

        // On a queen's shoulders or hanging from her collar, off the gallery and the stage.
        static bool Riding(Vector3 p) =>
            p.y > Shoulder - 1.6f && p.y < Shoulder + 3.5f && p.z < DaisZ - .2f && p.x > GrandBanquetHallBuilder.StageX1 + .3f;

        // At the boarding opening in the dais's balustrade.
        static bool Boarding(Vector3 p) =>
            Mathf.Abs(p.x - BanquetWaltz.BoardX) < 5f && p.z > DaisZ - 1.5f && p.z < DaisZ + 5f && p.y > DaisY - .6f && p.y < DaisY + 3f;

        void LateUpdate()
        {
            line = null;
            var target = MiniGameBase.LocalDriver?.FollowTarget;
            if (target == null || GameMenu.IsOpen) return;
            var p = transform.InverseTransformPoint(target.position);
            double clock = ObstacleClock.Now;
            float period = Period;

            if (couples == null && transform.parent != null) couples = transform.parent.GetComponentsInChildren<WaltzCouple>(true);
            if (couples != null && couples.Length > 0 && couples[0] != null && couples[0].Eased && clock >= couples[0].EasedFrom)
            {
                Eased(p, clock, couples[0].EasedFrom);
                return;
            }

            // Riding: on the shoulders of the nearest queen or hanging from her collar, off the gallery and the stage.
            if (Riding(p))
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
                    Say(wait, "지금! 옷깃을 놓고 단상으로 걸어 내리기", "단상 앞에 멈출 때까지 {0}초, 옷깃을 잡고 기다리기");
                    return;
                }
            }

            // At the boarding opening: some queen stands still there at every whole period (couple 0 at clock 0).
            if (Boarding(p))
                Say(Wait(clock, 0.0, period), "지금! 여왕 어깨로 건너가 금 옷깃 잡기 (우클릭)", "다음 여왕이 멈출 때까지 {0}초");
        }

        // R1059: the waltz eased from `from`. On a queen: to the moment her gate is down at the rostrum; at the boarding
        // opening: to the moment the next one's is down there.
        void Eased(Vector3 p, double clock, double from)
        {
            if (Riding(p))
            {
                WaltzCouple mine = null;
                float best = BanquetWaltz.ShoulderR + .4f;
                foreach (var c in couples)
                {
                    if (c == null) continue;
                    float d = Vector2.Distance(c.Queen(clock), new Vector2(p.x, p.z));
                    if (d < best)
                    {
                        best = d;
                        mine = c;
                    }
                }
                if (mine != null)
                {
                    double at = Down(clock, from, 1), cycle = 2.0 * BanquetWaltz.Period;
                    for (int k = 0; k < BanquetWaltz.Couples && BanquetWaltz.CoupleAt(mine.Dance(at), 1) != mine.Couple; k++) at += cycle;
                    Say(at <= clock ? -1f : (float)(at - clock), "지금! 금 발판을 건너 단상으로 내리기", "단상 앞에 멈출 때까지 {0}초, 난간 안에서 기다리기");
                    return;
                }
            }
            if (Boarding(p))
            {
                double at = Down(clock, from, 0);
                Say(at <= clock ? -1f : (float)(at - clock), "지금! 금 발판을 건너 여왕 어깨로", "다음 여왕이 멈출 때까지 {0}초");
            }
        }

        // When the gate at `stop` is next fully down - the start of the stand under way, if one is.
        static double Down(double clock, double from, int stop)
        {
            double period = BanquetWaltz.Period, alight = BanquetWaltz.AlightAt;
            double wait = BE.WaltzWait(clock, from, period, alight, stop);
            if (wait > 0.0) return clock + wait;
            double before = clock - BE.WaltzHold(period) - .001;
            if (before < from) before = from;
            return before + BE.WaltzWait(before, from, period, alight, stop);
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
            var box = new Rect((Screen.width - width) * .5f, HudRows.Down("waltz", HudRows.Waltz, Screen.height * .62f, h), width, h);
            HudGlass.Shadow(box, s, 6f, 2f, .35f);
            HudGlass.Box(box, s);
            float edge = Mathf.Max(1f, s);
            // the lamps' green while they are lit, their unlit brass otherwise
            HudGlass.Round(new Rect(box.x + edge, box.y + edge, 4f * s, h - 2f * edge), now ? new Color(.45f, 1f, .5f) : new Color(.8f, .65f, .3f), 0f);
            HudGlass.Text(new Rect(box.x + 4f * s, box.y, width - 4f * s, h), line, HudGlass.Body, size, now ? new Color(.7f, 1f, .7f) : HudGlass.Ivory, TextAnchor.MiddleCenter, true);
        }
    }
}
