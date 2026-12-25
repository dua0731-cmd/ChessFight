using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // 매칭 시작 pressed in 폰 러쉬 (the user 2026-12-23: "레이스 처럼 되어 있는데 이 부분을 살릴 거야 폰러쉬 매칭 시작을 누르면 이 레이스가
    // 그물망처럼 연출을 나게"): the chequers of the button's right end (SlantPlate.Chequered) run out from there over the whole leaning
    // block like a net being thrown. Each chequer pops as the net reaches it and the net swings; then the chequers draw together,
    // only the net's lines are left, and they go. About a second, over whatever the plates say meanwhile (매칭 취소 is there at once,
    // and nothing here takes a press). With 화면 흔들림 줄이기 the net does not swing.
    public sealed class StartNet : StartShow
    {
        // Seconds: the net's way to the far end; a chequer's pop, its stay and its drawing together; when the lines begin to go and are gone.
        const float Run = .45f, Pop = .12f, Stay = .22f, Draw = .3f, LinesFrom = .3f, LinesGone = .62f;
        const float Swing = 5f, Thick = 1.1f;
        static readonly Color Fresh = new Color32(255, 246, 214, 255), Settled = new Color32(240, 196, 104, 255);

        protected override float Length => Run + LinesGone;

        public StartNet(VisualElement row, params VisualElement[] plates) : base(row, plates) { }

        protected override void Paint(float t, float left, float top, float end, float foot)
        {
            float cell = Row.layout.height / SlantPlate.ChequerRows, right = Row.layout.xMax - SlantPlate.Lean * Row.layout.height;
            int rows = Mathf.CeilToInt((foot - top) / cell), columns = Mathf.CeilToInt((right + SlantPlate.Lean * (foot - top) - left) / cell) + 1;
            if (rows <= 0) return;
            var from = new Vector2(right - cell, foot - Row.layout.height * .5f);
            float reach = Mathf.Sqrt((from.x - left) * (from.x - left) + (foot - top) * (foot - top));

            Vector2 Rest(float i, float j) => new Vector2(right + SlantPlate.Lean * j * cell - i * cell, foot - j * cell);
            float Age(Vector2 p) => t - Run * Vector2.Distance(p, from) / reach;
            Vector2 Node(int i, int j)
            {
                var p = Rest(i, j);
                float age = Age(p);
                if (age <= 0f || GameSettings.ReduceShake) return p;
                return p + (p - from).normalized * (Swing * Mathf.Sin(age * 21f) * Mathf.Exp(-age * 6f));
            }
            Color Tone(float age, float alpha)
            {
                var c = Color.Lerp(Fresh, Settled, age / .18f);
                c.a = alpha;
                return c;
            }

            for (int j = 0; j < rows; j++)
                for (int i = 0; i < columns; i++)
                {
                    if (!SlantPlate.Dark(i, j)) continue;
                    float age = Age(Rest(i + .5f, j + .5f));
                    if (age <= 0f || age >= Stay + Draw) continue;
                    float size = Mathf.Min(1f, age / Pop);
                    size = size < 1f ? 1f - (1f - size) * (1f - size) * (1f - size) : 1f;
                    float off = Mathf.SmoothStep(0f, 1f, (age - Stay) / Draw);
                    size *= 1f - off;
                    Vector2 a = Node(i + 1, j + 1), b = Node(i, j + 1), c = Node(i, j), d = Node(i + 1, j), m = (a + b + c + d) * .25f;
                    OnPlates(Tone(age, .78f * (1f - off * .5f)), m + (a - m) * size, m + (b - m) * size, m + (c - m) * size, m + (d - m) * size);
                }
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= columns; i++)
                {
                    float age = Age(Rest(i, j));
                    if (age <= 0f || age >= LinesGone) continue;
                    float alpha = .85f * Mathf.Min(1f, age / .05f) * (1f - Mathf.SmoothStep(0f, 1f, (age - LinesFrom) / (LinesGone - LinesFrom)));
                    var p = Node(i, j);
                    if (i > 0) Line(Tone(age, alpha), p, Node(i - 1, j), Thick);
                    if (j > 0) Line(Tone(age, alpha), p, Node(i, j - 1), Thick);
                }
        }
    }
}
