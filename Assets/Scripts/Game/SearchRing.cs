using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // What goes round the lobby card's medallion while a match is looked for (the user 2026-12-23: "아이콘 로딩이 뜨는데 좀 다듬고 이 부분도
    // 연출 넣어줘"), close round its rim. 폰 러쉬: a racing flag's chequers run round, bright at the head and dim behind. 소드 파이트: the
    // sweeps of two blades chase each other round, a glint on each point.
    public sealed class SearchRing : VisualElement
    {
        // Of the ring's own box, half of which is 1.
        const float Inner = .85f, Outer = .985f, TurnTime = 1.5f;
        const int Chequers = 44, Steps = 26;
        static readonly Color Dark = new Color32(18, 11, 6, 255), Gold = new Color32(255, 219, 142, 255), Steel = new Color32(196, 218, 240, 255);

        readonly SlantPlate.Shapes shapes = new SlantPlate.Shapes();
        readonly List<Vector2> piece = new List<Vector2>();
        bool sword;
        float shown, seconds;

        public SearchRing()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            generateVisualContent += Draw;
        }

        // `shown`: 0 away, 1 all there; `seconds`: since the search began.
        public void Set(bool sword, float shown, float seconds)
        {
            this.sword = sword;
            this.shown = shown;
            this.seconds = seconds;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            float half = layout.width * .5f;
            if (shown <= .01f || float.IsNaN(half) || half < 4f) return;
            shapes.Clear();
            var middle = new Vector2(half, half);
            // quicker over the top than under it, as a wheel that is pushed
            float head = 360f * seconds / TurnTime + 26f * Mathf.Sin(2f * Mathf.PI * seconds / TurnTime);
            if (sword) Blades(middle, half, head); else Flag(middle, half, head);
            shapes.Send(context);
        }

        void Flag(Vector2 middle, float half, float head)
        {
            float centre = (Inner + Outer) * .5f;
            for (int k = 0; k < Chequers; k++)
            {
                float from = 360f * k / Chequers, to = 360f * (k + 1) / Chequers;
                Arc(middle, from, to, Inner * half, Outer * half, With(Dark, .62f));
                float behind = Mathf.Repeat(head - (from + to) * .5f, 360f), bright = Mathf.Clamp01(1f - behind / 250f);
                var c = Color.Lerp(Gold, Color.white, Mathf.Clamp01(1f - behind / 40f) * .7f);
                c.a = shown * (.16f + .84f * bright * Mathf.Sqrt(bright));
                bool outer = (k & 1) == 0;
                Arc(middle, from, to, (outer ? centre : Inner) * half, (outer ? Outer : centre) * half, c);
            }
        }

        void Blades(Vector2 middle, float half, float head)
        {
            float centre = (Inner + Outer) * .5f;
            for (int k = 0; k < Chequers; k++)
                Arc(middle, 360f * k / Chequers, 360f * (k + 1) / Chequers, (centre - .012f) * half, (centre + .012f) * half, With(Steel, .28f));
            for (int b = 0; b < 2; b++)
            {
                float point = head + 180f * b;
                const float sweep = 138f;
                for (int i = 0; i < Steps; i++)
                {
                    float u0 = i / (float)Steps, u1 = (i + 1f) / Steps;
                    float a0 = (point - sweep * (1f - u0)) * Mathf.Deg2Rad, a1 = (point - sweep * (1f - u1)) * Mathf.Deg2Rad;
                    float w0 = Wide(u0) * .085f, w1 = Wide(u1) * .085f;
                    var c = Color.Lerp(Steel, Color.white, u1);
                    c.a = shown * (.1f + .9f * u1 * u1);
                    Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                    Add(c, middle + d0 * ((centre + w0) * half), middle + d1 * ((centre + w1) * half), middle + d1 * ((centre - w1 * .7f) * half), middle + d0 * ((centre - w0 * .7f) * half));
                }
                // the glint
                float at = (point - 7f) * Mathf.Deg2Rad, wink = .75f + .25f * Mathf.Sin(seconds * 17f + b * 2f);
                var tip = middle + new Vector2(Mathf.Cos(at), Mathf.Sin(at)) * (centre * half);
                for (int k = 0; k < 4; k++)
                {
                    float r = (k * 90f + 45f) * Mathf.Deg2Rad;
                    Vector2 along = new Vector2(Mathf.Cos(r), Mathf.Sin(r)), across = new Vector2(-along.y, along.x) * (half * .035f);
                    Add(new Color(1f, 1f, 1f, .95f * shown), tip - across, tip + along * (half * .2f * wink), tip + across, tip - along * (half * .02f));
                }
            }
        }

        static float Wide(float u) => u < .8f ? Mathf.Pow(u / .8f, 1.2f) : Mathf.Sqrt(Mathf.Max(0f, 1f - (u - .8f) / .2f));

        Color With(Color c, float alpha) { c.a = alpha * shown; return c; }

        void Arc(Vector2 middle, float from, float to, float inner, float outer, Color colour)
        {
            float a = from * Mathf.Deg2Rad, b = to * Mathf.Deg2Rad;
            Vector2 u = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), v = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
            Add(colour, middle + u * outer, middle + v * outer, middle + v * inner, middle + u * inner);
        }

        void Add(Color colour, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            piece.Clear();
            piece.Add(a); piece.Add(b); piece.Add(c); piece.Add(d);
            shapes.Add(piece, colour);
        }
    }
}
