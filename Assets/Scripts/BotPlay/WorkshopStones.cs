using System;
using UnityEngine;
using JT = ChessFight.PawnRush.RoyalJewelWorkshopTimes;
using JW = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;

namespace ChessFight.BotPlay
{
    // The Royal Jewel Workshop's things to leap over (R1123 on the prepared ways, R1152): the line of five sieves that swing to and fro
    // against each other over the dust pit, and the two rows of grindstones with short steps between them over their troughs. The
    // clock's, in the course's own frame.
    public sealed class SieveStones : Stones
    {
        const int N = 5, Side = 4;
        const float Half = JT.SieveL * .5f, Broad = JT.SieveW * .5f - .45f, LaneApart = 1.2f, Back = 1f;

        public SieveStones() : base(9f) { }

        public override string Name => "흔들리는 체 건너기";
        public override int Count => N;
        public override int Lanes => Side;
        public override int All => N + Side + 1;
        protected override float Reach => 7f;
        protected override float Fall => 14f;
        public override float Rim => .08f;
        public override float Inside => .22f;
        protected override float Rests => .35f;
        protected override int Lead => 2;
        public override int Room => 5;
        public override float Shared => .25f;

        // Along the line from its brink, and across it to the right.
        static Vector3 On(float s, float d) => new Vector3(JT.LineStart[0].x + JT.LineDir[0].x * s + JT.LineDir[0].y * d, 0f, JT.LineStart[0].y + JT.LineDir[0].y * s - JT.LineDir[0].x * d);
        static float S(Vector3 p) => (p.x - JT.LineStart[0].x) * JT.LineDir[0].x + (p.z - JT.LineStart[0].y) * JT.LineDir[0].y;
        static float D(Vector3 p) => (p.x - JT.LineStart[0].x) * JT.LineDir[0].y - (p.z - JT.LineStart[0].y) * JT.LineDir[0].x;
        static float Lane(int k) => (k % Side - (Side - 1f) * .5f) * LaneApart;
        static float Far => JT.LineLength(0);

        public override Vector3 At(int k, double t) => Sets(k) ? On(0f, Lane(k - N)) : Over(k) ? On(Far, 0f) : On(JT.SieveRest(k) + JT.SieveShift(k, t), 0f);

        public override Vector3 Nearest(int k, Vector3 to, double t, float inside)
        {
            float s = S(to), d = D(to);
            if (Sets(k)) return On(Mathf.Clamp(s, -2.6f, -inside), Mathf.Clamp(d, Lane(k - N) - .55f, Lane(k - N) + .55f));
            if (Over(k)) return On(Mathf.Max(Far + inside, s), Mathf.Clamp(d, -3f, 3f));
            float mid = S(Where(k, t)), h = Half - inside;
            return On(Mathf.Clamp(s, mid - h, mid + h), Mathf.Clamp(d, -Broad, Broad));
        }

        public override bool On(int k, Vector3 p, double t) => p.y > -.5f && p.y < .5f && Mathf.Abs(S(p) - S(Where(k, t))) < Half + .14f && Mathf.Abs(D(p)) < JT.SieveW * .5f + .14f;
        protected override float Yet(int k, Vector3 at) => (Sets(k) ? N + 1 : N - k) * 1.7f;

        // (a person's width beside where it is: five metres of sieve is a road)
        public override float Keeps(int k) => .9f;
        public override bool Near(Vector3 p) => p.y > -2f && p.y < 1.5f && S(p) > -3.5f && S(p) < Far + 1f && Mathf.Abs(D(p)) < 3.2f;
        public override int Places => 12;
        public override Vector3 Ahead => On(1f, 0f) - On(0f, 0f);
        public override Vector3 Place(int i) => On(-Back - 1.1f * (i / Side), Lane(i));
        public override bool Before(Vector3 p) => Mathf.Abs(p.y) < .6f && S(p) > -3f && S(p) < .15f && Mathf.Abs(D(p)) < 2.5f;
    }

    // One of the two rows of grindstones: stone, step, stone ... and the way is a run over it by the pieces. For whoever was
    // stopped on it: a stone's top turns against him, and no piece can be begun again from there.
    public sealed class GrindStones : Stones
    {
        const int N = JT.RowSplit * 2 - 1;
        const float Half = 1.05f, StepHalf = JT.StepL * .5f, Broad = JT.StoneW * .5f - .2f, Length = JT.RowSplit * JT.StonePitch;

        readonly int first;

        public GrindStones(int row) : base(6f) => first = row * JT.RowSplit;

        public override string Name => "숫돌 줄 건너기";
        public override int Count => N;
        public override int Lanes => 1;
        public override int All => N + 2;
        protected override float Reach => 4.2f;
        protected override float Fall => 12f;
        protected override int Lead => 1;
        protected override float Rests => .3f;
        public override bool Always => false;

        static bool Stone(int k) => (k & 1) == 0;
        Vector2 Way => JT.StoneWay(first);
        Vector2 From => JT.StoneAt(first) - Way * (JT.StonePitch * .5f);
        Vector3 On(float s, float d, float y) => new Vector3(From.x + Way.x * s + Way.y * d, y, From.y + Way.y * s - Way.x * d);
        float S(Vector3 p) => (p.x - From.x) * Way.x + (p.z - From.y) * Way.y;
        float D(Vector3 p) => (p.x - From.x) * Way.y - (p.z - From.y) * Way.x;
        static float Mid(int k) => (k + 1) * JT.StonePitch * .5f;
        static float Crown(int k) => JW.GrindY + (Stone(k) ? JT.StoneOver : JT.StepOver);

        public override Vector3 At(int k, double t) => Sets(k) ? On(StepHalf, 0f, JW.GrindY + JT.StepOver) : Over(k) ? On(Length - StepHalf, 0f, JW.GrindY + JT.StepOver) : On(Mid(k), 0f, Crown(k));

        public override Vector3 Nearest(int k, Vector3 to, double t, float inside)
        {
            float s = S(to), d = Mathf.Clamp(D(to), -Broad, Broad);
            if (Sets(k)) return On(Mathf.Clamp(s, -1f, StepHalf - inside), d, JW.GrindY + JT.StepOver);
            if (Over(k)) return On(Mathf.Max(Length - StepHalf + inside * .5f, s), d, JW.GrindY + JT.StepOver);
            float h = Stone(k) ? Half - inside : Mathf.Max(.12f, StepHalf - inside), at = Mathf.Clamp(s - Mid(k), -h, h);
            // (its top is round)
            float r = JT.StoneD * .5f;
            return On(Mid(k) + at, d, Crown(k) - (Stone(k) ? r - Mathf.Sqrt(r * r - at * at) : 0f));
        }

        public override bool On(int k, Vector3 p, double t) => p.y > Crown(k) - .75f && p.y < Crown(k) + .45f
            && Mathf.Abs(S(p) - Mid(k)) < (Stone(k) ? 1.3f : StepHalf + .14f) && Mathf.Abs(D(p)) < JT.StoneW * .5f + .14f;

        public override Vector3 Belt(int k) => k < N && Stone(k) ? new Vector3(Way.x, 0f, Way.y) * JT.TopAlong(first + k / 2) : default;
        public override Vector3 Carried(int k, Vector3 p, double t) => Belt(k);
        // (as long as a leap to the next takes, no less: nothing here is worth waiting for)
        protected override float Yet(int k, Vector3 at) => (Sets(k) ? N + 1 : N - k) * 1.65f;
        public override float Keeps(int k) => .3f;

        public override bool Near(Vector3 p) => p.y > JW.GrindY - 1f && p.y < JW.GrindY + 1.8f && S(p) > -.2f && S(p) < Length + .2f && Mathf.Abs(D(p)) < .9f;
        public override Vector3 Ahead => new Vector3(Way.x, 0f, Way.y);
    }
}
