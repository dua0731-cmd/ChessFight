using System;
using UnityEngine;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.BotPlay
{
    // A way across a hall's void from one wall's opening to the other's, a floor in pieces that come and go (R1152): the portrait
    // gallery's frame beam and its skylight walk. Reckoned in the section's frame; along: m from its middle to where it leads.
    public abstract class CrossingFloor : MovingFloor
    {
        const float Shore = 2.4f, Wall = .5f, Clear = .35f;
        readonly float wx, wz, midX, midZ, wide, long_, face, way, ledge;
        readonly Vector4 near, there;                  // z of the opening it is left by, and of the landing before it; the same over there

        protected CrossingFloor(double cycle, Vector3 from, Vector3 to, float wide, float ledge, Vector4 near, Vector4 there)
            : base(cycle, Mathf.Min(from.x, to.x) - Shore, Mathf.Max(from.x, to.x) + Shore, Mathf.Min(from.z, to.z) - wide - .4f, Mathf.Max(from.z, to.z) + wide + .4f)
        {
            float dx = to.x - from.x, dz = to.z - from.z;
            long_ = Mathf.Sqrt(dx * dx + dz * dz);
            wx = dx / long_;
            wz = dz / long_;
            midX = (from.x + to.x) * .5f;
            midZ = (from.z + to.z) * .5f;
            this.wide = wide;
            this.ledge = ledge;                       // (the opening's floor reaches so far out over the hall)
            face = Mathf.Abs(from.x);
            way = from.x < to.x ? 1f : -1f;           // over the hall
            this.near = near;
            this.there = there;
        }

        protected float Long => long_;

        // Is there floor so many metres on from its middle then?
        protected abstract bool There(in Pose p, float along);

        // Metres on from its middle, and aside of its line.
        protected void Along(float x, float z, out float along, out float aside)
        {
            float dx = x - midX, dz = z - midZ;
            along = dx * wx + dz * wz;
            aside = dx * wz - dz * wx;
        }

        protected override bool Floor(in Pose p, float x, float z, out float vx, out float vz)
        {
            vx = vz = 0f;
            float on = x * way;
            if (Mathf.Abs(on) >= face - ledge)
            {
                // (in the wall's opening, or on the landing behind it)
                var at = on < 0f ? near : there;
                if (Mathf.Abs(on) - face > Wall) return z > at.z && z < at.w;
                if (z > at.x && z < at.y) return true;
                if (Mathf.Abs(on) >= face) return false;
            }
            Along(x, z, out float along, out float aside);
            if (Mathf.Abs(aside) > wide * .5f) return false;
            return Mathf.Abs(along) >= long_ * .5f || There(p, along);
        }

        public override bool Over(float x, float z) => x * way > face + Clear;
        protected override float Yet(float x, float z) => Mathf.Max(0f, face - x * way);
        protected override float Fall => 30f;

        protected override bool Barred(float x, float z, float toX, float toZ) => Walls(-face - Wall * .5f, near, x * way, z, toX * way, toZ) || Walls(face + Wall * .5f, there, x * way, z, toX * way, toZ);

        static bool Walls(float at, Vector4 open, float x, float z, float toX, float toZ)
        {
            if (x >= at == toX >= at) return false;
            float cross = z + (toZ - z) * (at - x) / (toX - x);
            return cross < open.x + Clear || cross > open.y - Clear;
        }
    }

    // The frame beam: fourteen loose boards, and three crews who lift one after another away and lay it down in the gap they left
    // before; whoever is on a lifted one then, or so near that his body reaches over it, or in the air above it, is thrown off.
    // Twelve bots fell off it twenty-five times in a match, and people once or twice each time they crossed it (12-25). (The three
    // do the same a third of a round apart: a third is all there is to reckon.)
    public sealed class BeamFloor : CrossingFloor
    {
        const double Round = (double)T.GapCycle / T.Crews;   // (the clock counts from 1970: a float's third would be a minute out)
        // m a body reaches round its middle, and s before the lift that it had better be gone. A board on its way up stands in the
        // way of whoever flies over its place: walked over without a game (floors.py) nearly every second body dived into one while
        // that was not reckoned with (12-25).
        const float Reach = .6f, Early = .2f, After = T.BoardLift + .05f;
        // s that a board has lain there before anybody counts on it: whoever comes down through the gap as it closes hangs in it with
        // his legs below till the crew lifts it again, seven seconds on, and is in everybody's way (12-25).
        const double Laid = .25;

        public BeamFloor() : base(Round, B.BeamW, B.BeamE, B.BoardWide, B.Ledge, new Vector4(B.BeamOpenZ0, B.StoreZ1, B.StepZ, B.StoreZ1), new Vector4(B.UpZ0, B.UpBeamOpenZ1, B.UpZ0, B.UpLadderZ - 1f)) { }

        public override string Name => "판자 걷히는 들보 건너기";
        public override float Height => B.BeamY;

        protected override Pose At(double t)
        {
            int down = 0;
            for (int j = 0; j < T.Slots; j++) if (T.Board(j, t) != 2 && T.Board(j, t - Laid) != 2 && T.Lifting(j, t, out _) < 0f) down |= 1 << j;
            int lifts = 0;
            for (int c = 0; c < T.Crews; c++)
            {
                T.Crew(c, t, out int step, out float r);
                if (r > T.BoardWarn - Early && r < T.BoardWarn + After) lifts |= 1 << T.Source(step);
            }
            return new Pose { A = down, B = lifts };
        }

        protected override bool Struck(in Pose p, float x, float z)
        {
            int lifts = (int)p.B;
            if (lifts == 0) return false;
            Along(x, z, out float along, out float aside);
            if (Mathf.Abs(aside) > B.BoardWide * .5f + Reach) return false;
            float slot = Long / T.Slots, at = along + Long * .5f;
            for (int j = 0; j < T.Slots; j++) if ((lifts >> j & 1) != 0 && at > j * slot - Reach && at < (j + 1) * slot + Reach) return true;
            return false;
        }

        protected override bool There(in Pose p, float along)
        {
            int j = Mathf.Clamp((int)((along + Long * .5f) / Long * T.Slots), 0, T.Slots - 1);
            return ((int)p.A >> j & 1) != 0;
        }
    }

    // The skylight walk: twenty-one slats that stand on edge, but for a band of four that lie flat and go along it at 2 m/s, a new
    // one every six seconds.
    public sealed class LouverFloor : CrossingFloor
    {
        public LouverFloor() : base(T.BandEvery, B.SkyE, B.SkyW, T.SkyWide, B.SkyLedge, new Vector4(B.SkyOpenZ0, B.SkyOpenZ1, B.UpRampZ1, B.UpZ1), new Vector4(B.SkyW.z - 2f, B.SkyW.z + 2f, B.LandZ0, B.LandZ1)) { }

        public override string Name => "눕는 살창 건너기";
        public override float Height => B.SkyY;

        protected override Pose At(double t)
        {
            int flat = 0;
            for (int i = 0; i < T.SlatCount; i++) if (T.Slat(i, t) >= .999f) flat |= 1 << i;
            return new Pose { A = flat };
        }

        protected override bool There(in Pose p, float along)
        {
            int i = Mathf.Clamp((int)((along + Long * .5f) / T.SlatL), 0, T.SlatCount - 1);
            return ((int)p.A >> i & 1) != 0;
        }
    }
}
