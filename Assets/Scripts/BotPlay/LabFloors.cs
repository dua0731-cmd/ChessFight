using System;
using Lab = ChessFight.PawnRush.RoyalAlchemyLabBuilder;
using T = ChessFight.PawnRush.RoyalAlchemyLabTimes;

namespace ChessFight.BotPlay
{
    // The Royal Alchemy Lab's three floors that are not the same at every moment (R1152 on R1122), each by its device's own clock and
    // measures (MovingFloor.cs): the stem pipe under the bellows' wind - which carries whoever is in it just as a moving floor does -,
    // the west pipe bridge and its joints, the east athanor's top round the pots that boil over. (The rings of steam over the top deck
    // go by a plain rule, RoutePilot.Steam.cs: reckoned like this there was no way in time after the throw, 125 of 600 got through.)
    static class LabShape
    {
        public static float Angle(float x, float z, float cx, float cz) => (float)(Math.Atan2(z - cz, x - cx) * 180.0 / Math.PI);   // (from east to north)
        public static float Far(float x, float z, float cx, float cz) => (float)Math.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));

        // Round the still: from r0 to r1 of its axis, from one angle to another?
        public static bool Round(float x, float z, float r0, float r1, float from, float to)
        {
            float r = Far(x, z, Lab.StillC.x, Lab.StillC.y);
            if (r < r0 || r > r1) return false;
            float a = Angle(x, z, Lab.StillC.x, Lab.StillC.y);
            if (a < 0f) a += 360f;
            return a >= from && a <= to;
        }

        public static bool Plate(float x, float z) => Round(x, z, Lab.PlateR0, Lab.PlateR1, Lab.PlateFrom, Lab.PlateTo);

        // On a band from a to b, `half` to either side?
        public static bool Band(float x, float z, float ax, float az, float bx, float bz, float half)
        {
            float dx = bx - ax, dz = bz - az, len = (float)Math.Sqrt(dx * dx + dz * dz), on = ((x - ax) * dx + (z - az) * dz) / len;
            return on >= 0f && on <= len && Math.Abs((x - ax) * dz - (z - az) * dx) <= half * len;
        }
    }

    // Up the stem pipe: a gust a second long from the east every five, over its lower and its upper half in turn. Behind an iron
    // post's shield there is none of it.
    public sealed class StemFloor : MovingFloor
    {
        const float OverBy = .4f;
        const double Eases = .1;                      // s till a pawn goes with the wind, and as long after it

        public StemFloor() : base(T.GustCycle, -3.6f, 3.6f, Lab.StemZ0 - .8f, Lab.StemZ1 + 1.4f) { }

        public override string Name => "풀무 바람 지나기";
        public override float Height => Lab.L0;
        public override float HeightAt(float x, float z) => Lab.StemY(z);

        protected override Pose At(double t) => new Pose { A = T.GustOn(0, t - Eases) ? -T.GustDrift : 0f, B = T.GustOn(1, t - Eases) ? -T.GustDrift : 0f };

        protected override bool Floor(in Pose p, float x, float z, out float vx, out float vz)
        {
            vx = vz = 0f;
            if (z < Lab.StemZ0) return true;                                         // (the entry's plate, twice as wide)
            if (z > Lab.StemZ1) return LabShape.Plate(x, z);
            if (x < Lab.StemX0 || x > Lab.StemX1) return LabShape.Plate(x, z);
            bool by = false;
            foreach (float post in Lab.PostsZ) by |= Math.Abs(z - post) <= Lab.ShieldHalf;
            if (by && x > Lab.ShieldX0) return false;
            if (by && x > Lab.LeeX0 || z < Lab.Zones[0].x) return true;
            vx = z < Lab.Zones[0].y ? p.A : p.B;
            return true;
        }

        public override bool Over(float x, float z) => z > Lab.StemZ1 + OverBy;
        protected override float Yet(float x, float z) => Math.Max(0f, Lab.StemZ1 - z);
        protected override float Fall => 11f;
        protected override bool Barred(float x, float z, float toX, float toZ) => Math.Max(x, toX) > Lab.ShieldX0 - .3f;
    }

    // From the cauldron's plate over the west pipe bridge, in the bridge's own frame: x across it to the right, z along it. Six joints
    // slide away one after another, a wave that comes towards whoever walks there.
    public sealed class JointFloor : MovingFloor
    {
        const float Half = Lab.BridgeW * .5f, Tower = 24.4f;       // (on the athanor's top)
        static readonly float Long = LabShape.Far(Lab.BridgeB.x, Lab.BridgeB.z, Lab.BridgeA.x, Lab.BridgeA.z);
        static readonly float Fx = (Lab.BridgeB.x - Lab.BridgeA.x) / Long, Fz = (Lab.BridgeB.z - Lab.BridgeA.z) / Long;

        // (of the plate no more than leads to it: from the plate's inner edge a dive would come down on the bridge as well)
        public JointFloor() : base(T.JointCycle, -1.8f, 1.8f, -6.4f, Tower + 1.6f) { }

        public override string Name => "관 마디 건너기";
        public override float Height => Lab.L1;

        public override void From(float x, float z, out float right, out float on)
        {
            x -= Lab.BridgeA.x;
            z -= Lab.BridgeA.z;
            right = x * Fz - z * Fx;
            on = x * Fx + z * Fz;
        }

        public override void Turn(ref float x, ref float z, bool back)
        {
            float a = x, b = z;
            if (back) { x = a * Fz + b * Fx; z = -a * Fx + b * Fz; }
            else { x = a * Fz - b * Fx; z = a * Fx + b * Fz; }
        }

        protected override Pose At(double t)
        {
            var p = new Pose();
            for (int k = 0; k < T.Joints; k++) if (T.JointOpenAt(k, t)) p.M |= 1UL << k;
            return p;
        }

        protected override bool Floor(in Pose p, float x, float z, out float vx, out float vz)
        {
            vx = vz = 0f;
            if (z >= 0f && z <= Long && Math.Abs(x) <= Half)
            {
                for (int k = 0; k < T.Joints; k++) if (Math.Abs(z - Lab.JointsAt[k]) < Lab.JointGap * .5f) return (p.M >> k & 1UL) == 0;
                return true;
            }
            float sx = Lab.BridgeA.x + x * Fz + z * Fx, sz = Lab.BridgeA.z - x * Fx + z * Fz;
            if (z < Long * .5f) return LabShape.Plate(sx, sz);
            float r = LabShape.Far(sx, sz, Lab.WestT.x, Lab.WestT.y);
            return r <= Lab.TowerR && r > Lab.FlueR;
        }

        public override bool Over(float x, float z) => z > Tower;
        protected override float Yet(float x, float z) => Math.Max(0f, Tower - z);
        protected override float Fall => 10f;
    }

    // From the worm's head round the east athanor's top to its pier. The fire wall shuts the short way; each of the pots boils over
    // for two seconds of six, and the foam reaches nearly to the rim.
    public sealed class PotFloor : MovingFloor
    {
        const float Body = .2f, WallFrom = Lab.FlueR - .1f, WallTo = Lab.TowerR + Lab.FireWallOut, PierX = 25.4f;
        const float Pier = -98f;                      // where it leaves the top, degrees
        static readonly float Cx = Lab.EastT.x, Cz = Lab.EastT.y;
        static readonly float[] PotX = new float[Lab.PotsDeg.Length], PotZ = new float[Lab.PotsDeg.Length];
        static readonly float WallX = (float)Math.Cos(Lab.FireWallDeg * Math.PI / 180.0), WallZ = (float)Math.Sin(Lab.FireWallDeg * Math.PI / 180.0);

        static PotFloor()
        {
            for (int k = 0; k < PotX.Length; k++)
            {
                PotX[k] = Cx + Lab.PotR * (float)Math.Cos(Lab.PotsDeg[k] * Math.PI / 180.0);
                PotZ[k] = Cz + Lab.PotR * (float)Math.Sin(Lab.PotsDeg[k] * Math.PI / 180.0);
            }
        }

        public PotFloor() : base(T.PotCycle, 16.8f, 37.2f, 33.4f, 50.4f) { }

        public override string Name => "증류 단지 돌아가기";
        public override float Height => Lab.L3;

        protected override Pose At(double t)
        {
            var p = new Pose();
            for (int k = 0; k < PotX.Length; k++) if (T.Foaming(k, t)) p.M |= 1UL << k;
            return p;
        }

        static bool Solid(float x, float z)
        {
            if (LabShape.Far(x, z, Cx, Cz) < Lab.FlueR) return true;
            for (int k = 0; k < PotX.Length; k++) if (LabShape.Far(x, z, PotX[k], PotZ[k]) < Lab.PotD * .5f) return true;
            float on = (x - Cx) * WallX + (z - Cz) * WallZ, aside = (x - Cx) * WallZ - (z - Cz) * WallX;
            return on > WallFrom && on < WallTo && Math.Abs(aside) < Lab.FireWallThick * .5f;
        }

        protected override bool Floor(in Pose p, float x, float z, out float vx, out float vz)
        {
            vx = vz = 0f;
            if (Solid(x, z)) return false;
            return LabShape.Far(x, z, Cx, Cz) <= Lab.TowerR || LabShape.Band(x, z, Lab.EastPierA.x, Lab.EastPierA.z, Lab.EastPierB.x, Lab.EastPierB.z, Lab.BridgeW * .5f)
                || Math.Abs(x - Lab.EastPierB.x) <= 1.9f && Math.Abs(z - Lab.EastPierB.z) <= Lab.CircleSide + 2f;
        }

        protected override bool Struck(in Pose p, float x, float z)
        {
            for (int k = 0; k < PotX.Length; k++)
                if ((p.M >> k & 1UL) != 0 && LabShape.Far(x, z, PotX[k], PotZ[k]) < T.FoamReach * T.FoamStretch(x - PotX[k], z - PotZ[k], PotX[k] - Cx, PotZ[k] - Cz, Lab.TowerR) + Body) return true;
            return false;
        }

        protected override bool Barred(float x, float z, float toX, float toZ)
        {
            float d = LabShape.Far(x, z, toX, toZ);
            for (float s = .2f; s < d; s += .2f) if (Solid(x + (toX - x) * s / d, z + (toZ - z) * s / d)) return true;
            return false;
        }

        public override bool Over(float x, float z) => x < PierX;

        protected override float Yet(float x, float z)
        {
            float a = LabShape.Angle(x, z, Cx, Cz);
            if (a > Lab.FireWallDeg) a -= 360f;
            return Math.Abs(a - Pier) * .1f + 2f;
        }

        protected override float Fall => 12f;
    }
}
