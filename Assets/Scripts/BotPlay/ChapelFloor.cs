using System;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.BotPlay
{
    // The Royal Chapel's bridge of light (R1152 on R1186 ⑤), in the bridge's own frame: x across it to the right, z along it from the
    // west gallery's edge. What holds is what the rose window's wheel lets the sun fall on, a lozenge for as long as it is lit and
    // CrackSeconds more. The wheel's pattern and the way it turns are the round's; the clock is the wheel's own, so what was reckoned
    // for one round serves every other with the same two.
    public sealed class LightFloor : MovingFloor
    {
        const float Half = (float)RC.LightHalf, Long = (float)RC.LightLong, OverBy = .5f, Rail = .3f;
        static readonly float West = (float)((RC.NaveX0 - RC.GalleryX1) * 1.41421356) + Rail;     // (the west gallery's wall)
        readonly int pattern, way;
        int seed;

        public LightFloor(int seed) : base(RC.WheelTurn, -7f, 7f, -2.4f, Long + 1.6f)
        {
            this.seed = seed;
            pattern = RC.ShutterPattern(seed);
            way = RC.ShutterWay(seed);
        }

        // The same wheel in another round; false: another wheel.
        public bool Take(int seed)
        {
            if (RC.ShutterPattern(seed) != pattern || RC.ShutterWay(seed) != way) return false;
            this.seed = seed;
            return true;
        }

        public override string Name => "빛다리 건너기";
        public override float Height => (float)(RC.GalleryY - RC.PaneUnder);

        protected override double Own(double t) => RC.WheelTime(t, seed);
        public override void From(float x, float z, out float right, out float on)
        {
            RC.LightFrame.From(x, z, out double r, out double o);
            right = (float)r;
            on = (float)o;
        }
        public override void Turn(ref float x, ref float z, bool back)
        {
            float fx = (float)RC.LightFrame.Fx, fz = (float)RC.LightFrame.Fz, a = x, b = z;
            if (back) { x = a * fz + b * fx; z = -a * fx + b * fz; }
            else { x = a * fz - b * fx; z = a * fx + b * fz; }
        }

        // Which panes hold: a bit each, from the bridge's start.
        protected override Pose At(double w)
        {
            var p = new Pose();
            for (int i = 0; i < RC.PaneCount; i++)
                if (RC.PaneHoldsAt(w, pattern, way, i))
                {
                    if (i < 64) p.M |= 1UL << i;
                    else p.N |= 1UL << i - 64;
                }
            return p;
        }

        protected override bool Floor(in Pose p, float x, float z, out float vx, out float vz)
        {
            vx = vz = 0f;
            if (z >= Long) return true;                                              // (the east gallery)
            if (x + z <= 0f) return x + z > West;                                      // (the west one: its edge crosses the lattice slantwise)
            if (z <= 0f) return x + z < Half - Rail;                                   // (the corner before the lattice's start line)
            const float Size = (float)RC.PaneSize;
            if (x <= -Half || x >= Half) return false;
            int i = RC.PaneRows * (int)(z / Size) + (int)((x + Half) / Size);
            return i < 64 ? (p.M >> i & 1UL) != 0 : (p.N >> i - 64 & 1UL) != 0;
        }

        public override bool Over(float x, float z) => z > Long + OverBy;

        protected override float Yet(float x, float z) => Math.Max(0f, Long - z);
        protected override float Fall => 18f;

        // The rail along the west gallery's edge, north of where the lattice leaves it.
        protected override bool Barred(float x, float z, float toX, float toZ) => z < Half + 2f && x + z <= 0f != toX + toZ <= 0f && Math.Max(z, toZ) > Half + .1f && Math.Min(x, toX) < -Half + .2f;
    }
}
