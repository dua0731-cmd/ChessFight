using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.BotPlay
{
    // EyeHoles (the portrait gallery's servants' stair): while an eye's beams are lit (PortraitGalleryTimes.Eye == 2, 2 s in 6)
    // whoever moves faster than 0.5 m/s in its zone for a quarter second is caught and carried back down the stair. A person
    // waits outside a lit zone (standing in it is safe, but a plan cannot stand still and walk through at once, so the zone is
    // kept clear while lit). Its own zones (EyeHoles' box, in its frame). The last eye watches the climbers' bodies on the
    // ladder to the bridge: its zone holds no floor, so it marks nothing here.
    // (The gallery's louvers and frame-beam boards are floors that come and go: WayDangers.Blink.cs.)
    public sealed class EyeDanger : KindDanger
    {
        readonly Bounds[] areas;
        readonly Func<Vector3, bool>[] hits;

        public EyeDanger(EyeHoles eyes) : base(eyes)
        {
            int n = eyes.Count;
            areas = new Bounds[n];
            hits = new Func<Vector3, bool>[n];
            var toLocal = eyes.transform.worldToLocalMatrix;
            for (int i = 0; i < n; i++)
            {
                Vector3 c = eyes.ZoneCentre(i), h = eyes.ZoneSize(i) * .5f;
                areas[i] = WayDangers.BoxOf(eyes.transform, c - h - new Vector3(.1f, 1f, .1f), c + h + new Vector3(.1f, 0f, .1f));
                hits[i] = p =>
                {
                    // (the box holds the body: feet up to 1 m under its bottom count, as the hips are then in it)
                    var q = toLocal.MultiplyPoint3x4(p) - c;
                    return Mathf.Abs(q.x) <= h.x && Mathf.Abs(q.z) <= h.z && q.y >= -h.y - 1f && q.y <= h.y;
                };
                if (i == 0) Box = areas[i];
                else Box.Encapsulate(areas[i]);
            }
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off) return;
            int n = half <= 0.0 ? 1 : Mathf.Clamp(1 + (int)Math.Ceiling(2.0 * half / .1), 2, 9);
            for (int i = 0; i < hits.Length && i < T.EyeZ.Length; i++)
                for (int k = 0; k < n; k++)
                {
                    if (T.Eye(i, WayDangers.SampleAt(t, half, k, n)) != 2) continue;
                    into.Where(areas[i], hits[i], false);
                    break;
                }
        }
    }

    // The restorer on the gallery's seesaw: she stands in the way on one side of the plank and moves along it by the clock. Only
    // for the prepared ways (RouteCourse), which pass her on the other side; the way planner has her as a part of the plank.
    public sealed class RestorerDanger : KindDanger
    {
        const float Side = .55f;                       // m from the plank's middle line (PortraitGalleryBuilder.Devices)
        static readonly Vector3 Half = new Vector3(.24f, 1.9f, .2f);   // her body, and up and down as far as the plank tips
        readonly Transform at;
        readonly Bounds box;

        public RestorerDanger(SeesawPlank plank) : base(plank)
        {
            at = plank.transform;
            box = WayDangers.BoxOf(at, new Vector3(Side - Half.x, -Half.y, -T.SeeHalf), new Vector3(Side + Half.x, 1f + Half.y, T.SeeHalf));
            Box = new Bounds(at.position + Vector3.down * 1000f, Vector3.zero);
        }

        public override Bounds RouteBox => box;

        public override void MarkRoute(IWayMarks into, double t, double half)
        {
            if (!Off) into.Box(at.TransformPoint(new Vector3(Side, .85f, T.RestorerStands(t))), at.rotation, Half, false);
        }
    }

    public static partial class WayDangers
    {
        static void BuildGallery(PawnRushRound round, BotWorld world, List<WayDanger> into)
        {
            Add<EyeHoles>(round, world, into, c => new EyeDanger(c));
            Add<SeesawPlank>(round, world, into, c => new RestorerDanger(c));
        }
    }
}
