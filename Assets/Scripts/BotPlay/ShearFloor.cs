using System;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.BotPlay
{
    // The wardrobe's two pairs of shears, from the landing to the cutting table (R1152; RoyalWardrobeRules.Shears.cs): the four arms
    // as they turn, the two bosses that never move, and the two floors' mouths with a rail on either side.
    public sealed class ShearFloor : MovingFloor
    {
        const float Half = 6f, Before = 2.6f, Behind = 1.6f, Rail = .3f, OverBy = .5f;
        static readonly float Land = (float)R.LandZ1, Table = (float)R.TableZ0, Mouth = (float)R.ShearMouth, Boss = (float)R.BossRadius;

        public ShearFloor() : base(R.ShearCycle, -Half, Half, (float)R.LandZ1 - Before, (float)R.TableZ0 + Behind) { }

        public override string Name => "가위 다리 건너기";
        public override float Height => (float)R.ShearY;

        protected override Pose At(double t)
        {
            double a = R.ShearAngle(0, t) * Math.PI / 180.0, b = R.ShearAngle(1, t) * Math.PI / 180.0;
            return new Pose
            {
                A = (float)Math.Cos(a), B = (float)Math.Sin(a), C = (float)(R.ShearRate(0, t) * Math.PI / 180.0),
                D = (float)Math.Cos(b), E = (float)Math.Sin(b), F = (float)(R.ShearRate(1, t) * Math.PI / 180.0)
            };
        }

        protected override bool Floor(in Pose p, float x, float z, out float vx, out float vz)
        {
            vx = vz = 0f;
            if (z <= Land) return z <= Land - Rail || Math.Abs(x) < Mouth;
            if (z >= Table) return z >= Table + Rail || Math.Abs(x) < Mouth;
            for (int i = 0; i < R.ShearCount; i++)
            {
                float face = R.ShearFace[i], ox = x - (float)R.ShearX, oz = (z - (float)R.ShearZ[i]) * face, d2 = ox * ox + oz * oz;
                if (d2 <= Boss * Boss) return true;
                if (d2 > (float)(R.HandleReach * R.HandleReach)) continue;
                float cos = i == 0 ? p.A : p.D, sin = i == 0 ? p.B : p.E, rate = i == 0 ? p.C : p.F;
                for (int side = -1; side <= 1; side += 2)
                {
                    float u = ox * face * side;
                    if (!Arm(u * cos - oz * sin, u * sin + oz * cos)) continue;
                    vx = face * side * oz * rate;
                    vz = -face * u * rate;
                    return true;
                }
            }
            return false;
        }

        // A place of the right arm, as it lies shut: on its blade, its shank or its loop?
        static bool Arm(float x, float z)
        {
            if (z > 0f)
            {
                const float From = (float)R.ArmFrom, To = (float)R.BladeLength, Root = (float)R.BladeRoot, Tip = (float)R.BladeTip;
                return z >= From && z <= To && x >= 0f && x <= Root + (Tip - Root) * (z - From) / (To - From);
            }
            const float Wide = (float)R.ShankWide, Flare = (float)R.ShankFlare, Slit = (float)R.HandleSlit * .5f;
            const float S0 = (float)R.ArmFrom, S1 = (float)R.ShankTo, S2 = (float)R.ShankPoint;
            float d = -z;
            if (x <= -Slit && d >= S0 && d <= S2)
            {
                float wide = d <= S1 ? Wide + (Flare - Wide) * (d - S0) / (S1 - S0) : Flare * (S2 - d) / (S2 - S1);
                if (-x - Slit <= wide) return true;
            }
            float lx = x + (float)R.LoopAside, lz = z + (float)R.LoopAlong;
            float ax = lx / (float)R.LoopHalfWide, az = lz / (float)R.LoopHalfLong;
            if (ax * ax + az * az > 1f) return false;
            ax = lx / (float)R.EyeHalfWide;
            az = lz / (float)R.EyeHalfLong;
            return ax * ax + az * az >= 1f;
        }

        public override bool Over(float x, float z) => z > Table + OverBy;

        protected override float Yet(float x, float z) => Math.Max(0f, Table - z);
        protected override float Fall => 32f;

        protected override bool Barred(float x, float z, float toX, float toZ) => Rails(Land, x, z, toX, toZ) || Rails(Table, x, z, toX, toZ);

        static bool Rails(float at, float x, float z, float toX, float toZ)
        {
            if (z >= at == toZ >= at) return false;
            float cross = x + (toX - x) * (at - z) / (toZ - z);
            return Math.Abs(cross) > Mouth - .35f;
        }
    }
}
