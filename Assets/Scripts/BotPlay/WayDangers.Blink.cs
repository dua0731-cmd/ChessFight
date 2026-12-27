using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Floors that come and go: a device switches its floor pieces' colliders on and off by its own law (WayMap.Blink.cs keeps
    // every piece as floor). Each kind's law is the game's own:
    //   Louvers (the portrait gallery's skylight walk)  a slat is floor while PortraitGalleryTimes.Slat is 1 (Louvers.Apply)
    //   BeamBoards (its frame beam)                       a board is floor while Board is 0 (1: gripped, red - lifted next)
    //   ChimeHammers (the clock tower's noon levers)      a lever struck is gone for the round; a lever whose row's other one
    //                                                     shows its catch gold (crossed) is the loose one, as anyone can see
    //   MurderHoles (the rook rampart's walk over its gate)  a lid is floor but for the 1.5 s it hangs open (12-24: 12 bots
    //                                                     fell through them 60 times in a match, on their ways and off them)
    public static class WayBlink
    {
        public sealed class Device
        {
            public Behaviour Of;
            public Collider[] Floors;
            public Func<int, double, bool> Present;
            public float Margin;   // round a piece's footprint while Wide: a lifted board tips whoever its crew's box finds, a body's width round it
            public Func<int, double, bool> Wide;   // (null: never) - not a gap: a jump over one lands next to it
            // For the prepared ways, which know when the feet are down: 0 floor, 1 nothing to stand on (a body in the air passes),
            // 2 it strikes whoever is over it or within the margin. (null: as Present has it, for a body in the air too)
            public Func<int, double, int> Route;
        }

        public static List<Device> All()
        {
            var list = new List<Device>();
            foreach (var l in UnityEngine.Object.FindObjectsByType<Louvers>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var d = Make(l, "slats", (i, t) => PortraitGalleryTimes.Slat(i, t) >= .999f);
                if (d != null) { d.Route = (i, t) => PortraitGalleryTimes.Slat(i, t) >= .999f ? 0 : 1; list.Add(d); }
            }
            foreach (var b in UnityEngine.Object.FindObjectsByType<BeamBoards>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var d = Make(b, "boards", (j, t) => PortraitGalleryTimes.Board(j, t) == 0);
                // (BeamBoards.Tip: RampartShake.Off over the board and 0.05 m more, on the body's colliders - feet 0.3 m onto
                // the next board are in it; 12-19 s8: 10 of 12 bots tipped off the beam, 14 m down to the hall floor)
                // (12-19 s9, the margin round gaps too: 5 bots waited at the beam's west end for a crossing with no jump left)
                if (d != null) { d.Margin = .35f; d.Wide = (j, t) => PortraitGalleryTimes.Board(j, t) == 1; d.Route = BoardState; list.Add(d); }
            }
            foreach (var h in UnityEngine.Object.FindObjectsByType<MurderHoles>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var holes = h;
                var d = Make(h, "floors", (n, t) => holes.State(n / holes.Rows, n % holes.Rows, t) != 2);
                if (d != null) list.Add(d);
            }
            foreach (var c in UnityEngine.Object.FindObjectsByType<ChimeHammers>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var hammers = c;
                var d = Make(c, "levers", (k, t) => !hammers.Struck(k / 2, k % 2) && !hammers.Crossed(k / 2, 1 - k % 2));
                if (d != null) list.Add(d);
            }
            return list;
        }

        // A board of the frame beam: people run over a gripped one and jump its gap; it throws whoever is on it as the lift begins
        // (BeamBoards.Tip) and rises through its slot for half a second. (12-24: with a gap marked for jumpers too, every way
        // over the beam was shut at every moment, the ones people had gone at that very phase as well)
        static int BoardState(int slot, double t)
        {
            for (int c = 0; c < PortraitGalleryTimes.Crews; c++)
            {
                PortraitGalleryTimes.Crew(c, t, out int step, out float r);
                if (PortraitGalleryTimes.Source(step) != slot) continue;
                if (r >= PortraitGalleryTimes.BoardWarn - .05f && r < PortraitGalleryTimes.BoardWarn + PortraitGalleryTimes.BoardLift) return 2;
            }
            return PortraitGalleryTimes.Board(slot, t) == 2 ? 1 : 0;
        }

        static Device Make(Behaviour of, string field, Func<int, double, bool> present)
        {
            try
            {
                var floors = WayDangers.Read<Collider[]>(of, field);
                return floors == null || floors.Length == 0 ? null : new Device { Of = of, Floors = floors, Present = present };
            }
            catch (Exception) { return null; }
        }

        // Every piece of every device in the scene (the map keeps those in its own bounds).
        public static IEnumerable<Collider> Floors()
        {
            foreach (var d in All())
                if (d.Of != null && d.Of.isActiveAndEnabled)
                    foreach (var c in d.Floors)
                        if (c != null) yield return c;
        }
    }

    // A piece's footprint while it is gone (or about to go) at some moment of the window: no floor there (not low: a jump
    // over it is a link of its own, WayMap.BlinkLinks).
    public sealed class BlinkDanger : KindDanger
    {
        const float Hold = .2f;                    // m past its floor's edge a body still stands at
        readonly WayBlink.Device device;
        readonly Bounds[] areas, wideAreas, strikes;
        readonly Func<Vector3, bool>[] hits, wideHits, gaps;
        readonly Bounds routeBox;
        public override Bounds RouteBox => device.Route != null ? routeBox : Box;

        public BlinkDanger(WayBlink.Device d) : base(d.Of)
        {
            device = d;
            int n = d.Floors.Length;
            areas = new Bounds[n];
            hits = new Func<Vector3, bool>[n];
            wideAreas = new Bounds[n];
            wideHits = new Func<Vector3, bool>[n];
            strikes = new Bounds[n];
            gaps = new Func<Vector3, bool>[n];
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                if (!(d.Floors[i] is BoxCollider box)) continue;
                var tr = box.transform;
                var ls = tr.lossyScale;
                Vector3 half = Vector3.Scale(box.size * .5f, new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
                Vector3 top = tr.TransformPoint(box.center) + tr.up * half.y, ax = tr.right, az = tr.forward;
                for (int w = 0; w < 2; w++)
                {
                    float mg = w == 0 ? 0f : d.Margin;
                    float ex = Mathf.Abs(ax.x) * (half.x + mg) + Mathf.Abs(az.x) * (half.z + mg) + .05f, ez = Mathf.Abs(ax.z) * (half.x + mg) + Mathf.Abs(az.z) * (half.z + mg) + .05f;
                    var area = new Bounds(top, new Vector3(2f * ex, 1.4f, 2f * ez));
                    float hx = half.x + mg, hz = half.z + mg;
                    Func<Vector3, bool> hit = p =>
                    {
                        var q = new Vector3(p.x - top.x, 0f, p.z - top.z);
                        return Mathf.Abs(Vector3.Dot(q, ax)) <= hx && Mathf.Abs(Vector3.Dot(q, az)) <= hz;
                    };
                    if (w == 0) { areas[i] = area; hits[i] = hit; }
                    else { wideAreas[i] = area; wideHits[i] = hit; }
                }
                float ix = Mathf.Max(.05f, half.x - Hold), iz = Mathf.Max(.05f, half.z - Hold);
                gaps[i] = p =>
                {
                    var q = new Vector3(p.x - top.x, 0f, p.z - top.z);
                    return Mathf.Abs(Vector3.Dot(q, ax)) <= ix && Mathf.Abs(Vector3.Dot(q, az)) <= iz;
                };
                strikes[i] = new Bounds(top + Vector3.up * .3f, new Vector3(wideAreas[i].size.x, 2f, wideAreas[i].size.z));
                if (!any) { Box = wideAreas[i]; any = true; }
                else Box.Encapsulate(wideAreas[i]);
                if (routeBox.size == Vector3.zero) routeBox = strikes[i];
                else routeBox.Encapsulate(strikes[i]);
            }
            if (!any) Box = new Bounds(d.Of.transform.position, Vector3.zero);
        }

        public override void MarkRoute(IWayMarks into, double t, double half)
        {
            if (device.Route == null || !(into is IRouteMarks route)) { Mark(into, t, half); return; }
            if (Off) return;
            for (int i = 0; i < gaps.Length; i++)
            {
                if (gaps[i] == null || device.Floors[i] == null) continue;
                // (gone for the whole of the look: at the edge of a turning slat people walk on)
                int a = device.Route(i, t - half), b = device.Route(i, t + half);
                if (a == 2 || b == 2) into.Where(strikes[i], wideHits[i], false);
                else if (a == 1 && b == 1 && !route.Air) into.Where(areas[i], gaps[i], false);
            }
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off) return;
            int n = half <= 0.0 ? 1 : Mathf.Clamp(1 + (int)Math.Ceiling(2.0 * half / .05), 2, 9);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] == null || device.Floors[i] == null) continue;
                for (int k = 0; k < n; k++)
                {
                    double at = WayDangers.SampleAt(t, half, k, n);
                    if (device.Present(i, at)) continue;
                    bool wide = device.Wide != null && device.Margin > 0f && device.Wide(i, at);
                    into.Where(wide ? wideAreas[i] : areas[i], wide ? wideHits[i] : hits[i], false);
                    break;
                }
            }
        }
    }

    public static partial class WayDangers
    {
        // (WayDangers.Kinds.cs BuildKnown calls it)
        static void BuildBlink(PawnRushRound round, BotWorld world, List<WayDanger> into)
        {
            Add<Louvers>(round, world, into, c => BlinkOf(c));
            Add<BeamBoards>(round, world, into, c => BlinkOf(c));
            Add<ChimeHammers>(round, world, into, c => BlinkOf(c));
            Add<MurderHoles>(round, world, into, c => BlinkOf(c));
        }

        static WayDanger BlinkOf(Behaviour c)
        {
            foreach (var d in WayBlink.All())
                if (d.Of == c) return new BlinkDanger(d);
            return null;
        }
    }
}
