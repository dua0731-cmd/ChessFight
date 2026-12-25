using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;
using T = ChessFight.PawnRush.RookRampartTimes;

namespace ChessFight.BotPlay
{
    // What the rampart throws people off with, beside its moving parts themselves (RampartShake): a siege ladder pushed past upright
    // and a length of the king's banner out on the gust take whoever is within a metre of their face, on it or on the floor under it.
    // Bots knew the ladder's sixty centimetres and the cloth, waited their turn right beside them, and went down with every push of
    // the ladder, three or four at a time, and under the banner every eight seconds: 39 of the 62 knock-downs by obstacles in one
    // match (12-25). For the prepared ways, as the stables' devices are (WayDangers.Stables.cs).
    public abstract class ShakeDanger : KindDanger
    {
        const float Arms = .12f;                       // m: any part of a body in the box counts, a hand as well
        readonly Vector3 at;
        readonly Quaternion rest;
        readonly float phase, speed;
        readonly Bounds all;

        protected ShakeDanger(Obstacle of, float reach, float fastest) : base(of)
        {
            at = WayDangers.StartPositionOf(of);
            rest = WayDangers.StartRotationOf(of);
            phase = WayDangers.PhaseOf(of);
            speed = reach * fastest * Mathf.Deg2Rad;
            all = WayDangers.Around(at, reach + 1.5f);
            Box = new Bounds(at + Vector3.down * 1000f, Vector3.zero);
        }

        public override Bounds RouteBox => all;

        // Does it shake people off at that time; its box then, in the part's own frame, and how the part is turned.
        protected abstract bool Shakes(double time, out Quaternion turn, out Vector3 centre, out Vector3 half);

        public override void MarkRoute(IWayMarks into, double t, double half)
        {
            if (Off) return;
            int n = WayDangers.Samples(half, speed, .4f);
            for (int i = 0; i < n; i++)
            {
                if (!Shakes(WayDangers.SampleAt(t, half, i, n) + phase, out var turn, out var centre, out var box)) continue;
                var r = rest * turn;
                into.Box(at + r * centre, r, box + Vector3.one * Arms, false);
            }
        }
    }

    // SiegeLadder.FixedUpdate: from upright to all but down, and the same on its way up again.
    public sealed class LadderShakeDanger : ShakeDanger
    {
        readonly SiegeLadder ladder;
        readonly float length, width;

        public LadderShakeDanger(SiegeLadder l) : base(l, WayDangers.Read<float>(l, "length"), 2f * (T.Fallen - T.Lean) / T.Tip)
        {
            ladder = l;
            length = WayDangers.Read<float>(l, "length");
            width = WayDangers.Read<float>(l, "width");
        }

        protected override bool Shakes(double time, out Quaternion turn, out Vector3 centre, out Vector3 half)
        {
            float angle = ladder.Angle(time);
            turn = Quaternion.Euler(90f - angle, 0f, 0f);
            centre = new Vector3(0f, length * .5f, -.45f);
            half = new Vector3(width * .5f + .45f, length * .5f, .75f);
            return angle > 90f && angle < T.Fallen - 1f;
        }
    }

    // KingsBanner.FixedUpdate: while it stands out further than one can climb.
    public sealed class BannerShakeDanger : ShakeDanger
    {
        readonly float length, width;

        public BannerShakeDanger(KingsBanner b) : base(b, WayDangers.Read<float>(b, "length"), 2f * T.Billow / T.GustOut)
        {
            length = WayDangers.Read<float>(b, "length");
            width = WayDangers.Read<float>(b, "width");
        }

        protected override bool Shakes(double time, out Quaternion turn, out Vector3 centre, out Vector3 half)
        {
            float angle = T.BannerAngle(time);
            turn = Quaternion.Euler(0f, 0f, -angle);
            centre = new Vector3(-.45f, -length * .5f - .075f, 0f);
            half = new Vector3(.6f, length * .5f - .075f, width * .5f + .3f);
            return angle >= 90f - 55f;
        }
    }

    public static partial class WayDangers
    {
        static void BuildRampart(PawnRushRound round, BotWorld world, List<WayDanger> into)
        {
            Add<SiegeLadder>(round, world, into, c => new LadderShakeDanger(c));
            Add<KingsBanner>(round, world, into, c => new BannerShakeDanger(c));
        }
    }
}
