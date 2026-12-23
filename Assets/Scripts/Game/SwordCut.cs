using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // 매칭 시작 pressed in 소드 파이트 (the user 2026-12-23: "소드 파이트도 매칭 시작 눌렀을 때 소드 파이트 느낌이 나는 연출"): two swords cut across the
    // lobby's leaning block one after the other, crossing as on the mode's medallion. Where they cross the blades clash - a flash, a
    // ring and sparks that fall - the block jolts, and the two cuts glow on the plates until they cool. Under a second. With 화면 흔들림
    // 줄이기 there is no jolt and no flash over the plates.
    public sealed class SwordCut : StartShow
    {
        const float SwingTime = .13f, Second = .12f, Clash = Second + .1f, Cool = .55f, Total = .95f;
        const int Steps = 18, Sparks = 30;
        static readonly Color Core = new Color32(255, 255, 255, 255), Steel = new Color32(158, 200, 246, 255), Hot = new Color32(255, 236, 190, 255),
                              Ember = new Color32(255, 150, 60, 255);

        protected override float Length => Total;

        public SwordCut(VisualElement row, params VisualElement[] plates) : base(row, plates) { }

        // The whole block jolts at each cut, along it, and rings out.
        protected override void Step(float t, bool done)
        {
            if (parent == null) return;
            if (done || GameSettings.ReduceShake) { parent.style.translate = StyleKeyword.Null; return; }
            Vector2 jolt = Jolt(t - .06f, new Vector2(-1f, .55f), 3f) + Jolt(t - Clash, new Vector2(1f, .7f), 5f);
            parent.style.translate = new Translate(jolt.x, jolt.y);
        }

        static Vector2 Jolt(float age, Vector2 along, float far) =>
            age <= 0f ? Vector2.zero : along * (far * Mathf.Cos(age * 48f) * Mathf.Exp(-age * 13f));

        protected override void Paint(float t, float left, float top, float right, float foot)
        {
            float w = right - left, h = foot - top;
            var cross = new Vector2(left + w * .56f, top + h * .5f);
            // From above the right end down to the left; then from above the left end down to the right. Each a little bent, as an arm swings.
            Vector2 a0 = new Vector2(left + w * .98f, top - 16f), a1 = new Vector2(left + w * .10f, foot + 14f),
                    b0 = new Vector2(left + w * .12f, top - 14f), b1 = new Vector2(left + w * 1.0f, foot + 14f);
            if (!GameSettings.ReduceShake)
            {
                float flash = t < Clash ? 0f : Mathf.Exp(-(t - Clash) * 14f);
                if (flash > .02f) Wash(Fade(Steel, .34f * flash));
            }
            Cut(t, a0, a1, cross, -7f);
            Cut(t - Second, b0, b1, cross, -7f);
            Meet(t - Clash, cross);
        }

        static Color Fade(Color c, float alpha) { c.a = alpha; return c; }

        void Cut(float t, Vector2 from, Vector2 to, Vector2 through, float bend)
        {
            if (t <= 0f) return;
            // The curve's middle, so that it goes through the crossing and bends a little over it.
            var side = (to - from).normalized;
            var control = 2f * through - (from + to) * .5f + new Vector2(-side.y, side.x) * bend;
            Vector2 At(float s) => (1f - s) * (1f - s) * from + 2f * s * (1f - s) * control + s * s * to;
            float head = Mathf.Min(1f, t / SwingTime);
            head = 1f - (1f - head) * (1f - head);
            float tail = Mathf.Clamp01((t - SwingTime * .7f) / .16f);
            tail *= tail;
            // What the blade left on the plates: hot, then steel, then gone.
            float cooling = Mathf.Clamp01((t - .02f) / Cool);
            if (cooling < 1f)
                for (int i = 0; i < Steps; i++)
                {
                    float s0 = head * i / Steps, s1 = head * (i + 1f) / Steps;
                    var tone = Color.Lerp(Hot, Steel, cooling * 1.6f);
                    Line(Fade(tone, .28f * (1f - cooling)), At(s0), At(s1), 5f * (1f - cooling * .5f));
                    Line(Fade(tone, .95f * (1f - cooling)), At(s0), At(s1), 1.5f);
                }
            // The blade's sweep: thick in its middle, sharp at both ends, its tail catching its head up.
            if (tail >= head) return;
            for (int i = 0; i < Steps; i++)
            {
                float u0 = i / (float)Steps, u1 = (i + 1f) / Steps;
                Vector2 p = At(Mathf.Lerp(tail, head, u0)), q = At(Mathf.Lerp(tail, head, u1));
                var along = (q - p).normalized;
                var across = new Vector2(-along.y, along.x);
                float w0 = Wide(u0), w1 = Wide(u1);
                Free(Fade(Steel, .42f), p - across * (w0 * 9f), q - across * (w1 * 9f), q + across * (w1 * 5f), p + across * (w0 * 5f));
                Free(Fade(Core, .96f), p - across * (w0 * 4.2f), q - across * (w1 * 4.2f), q + across * (w1 * 1.6f), p + across * (w0 * 1.6f));
            }
        }

        // Nothing at the tail, widest near the head, a point at the head.
        static float Wide(float u) => u < .72f ? Mathf.Pow(u / .72f, 1.3f) : Mathf.Sqrt(Mathf.Max(0f, 1f - (u - .72f) / .28f));

        void Meet(float t, Vector2 at)
        {
            if (t <= 0f) return;
            // the clash: a star of four points and a ring
            float star = Mathf.Clamp01(t / .3f);
            if (star < 1f)
            {
                float size = (1f - star) * (1f - star), turn = 20f + star * 25f;
                for (int i = 0; i < 4; i++) Ray(at, turn + i * 90f, (i % 2 == 0 ? 74f : 46f) * (.55f + .45f * size), 7f * size, Fade(Core, .95f * (1f - star)));
                for (int i = 0; i < 4; i++) Ray(at, turn + 45f + i * 90f, 24f * size, 5f * size, Fade(Hot, .8f * (1f - star)));
                float r = 10f + 62f * (1f - (1f - star) * (1f - star)), thick = 3.2f * (1f - star);
                const int around = 40;
                for (int i = 0; i < around; i++)
                {
                    Vector2 u = Turn(360f * i / around), v = Turn(360f * (i + 1f) / around);
                    Free(Fade(Steel, .7f * (1f - star)), at + u * (r + thick), at + v * (r + thick), at + v * r, at + u * r);
                }
            }
            // the sparks, thrown out and falling (their ways are the same every time: nothing here is by chance)
            for (int i = 0; i < Sparks; i++)
            {
                float a = Loose(i, 1), b = Loose(i, 2), c = Loose(i, 3), life = .34f + .34f * b, age = t / life;
                if (age >= 1f) continue;
                var way = Turn(360f * (i + a) / Sparks);
                float speed = 130f + 330f * c;
                Vector2 Where(float time) => at + way * (speed * (1f - Mathf.Exp(-time * 5f)) / 5f) + new Vector2(0f, 240f * time * time);
                Vector2 p = Where(t), q = Where(Mathf.Max(0f, t - .035f));
                var along = p - q;
                if (along.sqrMagnitude < .01f) continue;
                along.Normalize();
                var across = new Vector2(-along.y, along.x) * (1.5f * (1f - age * .6f));
                Free(Fade(Color.Lerp(Hot, Ember, age), 1f - age * age), q - across * .2f, p - across, p + across, q + across * .2f);
            }
        }

        void Ray(Vector2 at, float degrees, float length, float width, Color colour)
        {
            var along = Turn(degrees);
            var across = new Vector2(-along.y, along.x) * (width * .5f);
            Free(colour, at - across, at + along * length, at + across, at - along * (width * .3f));
        }

        static Vector2 Turn(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        static float Loose(int i, int n) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + n * 78.233f) * 43758.5453f, 1f);
    }
}
