using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Names = ChessFight.PawnRush.RoyalWardrobeBuilder.Names;

namespace ChessFight.BotPlay
{
    // The royal wardrobe's rolling scepters (RoyalWardrobeRules.Chests.cs): a round shaft over the drop from a lane's second
    // chest to its third, rolling now one way and now the other (two swings), carrying whoever is on it sideways. The eyes
    // see it as a platform that turns, which the timetable cannot stand on: s9 (12-19) boarded "RW scepter E", was stuck at
    // once (way_stuck, way_bail) and waited for it again - 600 bot-seconds there, 5 of 7 chest-lane rescues. A way by the
    // hands from the second chest's end, on the lane's middle, to the third chest's floor past the orb: the pilot
    // (WayPilot.Scepter.cs) goes when the next seconds roll it least and runs along it against its roll.
    public sealed partial class WayMap
    {
        public const byte HandScepter = 7;
        const float ScepterAir = .5f, ScepterCost = 9f;

        public sealed class Scepter
        {
            public int Lane;
            public Transform Body, Frame;     // the shaft (it rolls) and the section's frame it stands in
            public Vector3 Shift;             // section point + Shift = Frame's own point (where the section is not the frame's origin)
            public Vector3 World(double x, double y, double z) => Frame.TransformPoint(new Vector3((float)x, (float)y, (float)z) + Shift);
            public Vector3 Section(Vector3 p) => Frame.InverseTransformPoint(p) - Shift;
            public Vector3 Dir(Vector3 d) => Frame.TransformDirection(d);
        }

        readonly Dictionary<Hand, Scepter> scepters = new Dictionary<Hand, Scepter>();
        public Scepter ScepterOf(Hand x) => x != null && scepters.TryGetValue(x, out var s) ? s : null;

        // On this map's grid.
        bool Inside(Vector3 p)
        {
            int ix = Ix(p.x), iz = Iz(p.z);
            return ix >= 0 && iz >= 0 && ix < w && iz < h;
        }

        // Before the floor is flooded: the solids switched on only for a while passed by the eyes (BotEyes.Switched.cs).
        void SwitchedSolids()
        {
            int n = 0;
            foreach (var trunk in Object.FindObjectsByType<WardrobeTrunk>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                BoxCollider[] doors = null;
                try { doors = WayDangers.Read<BoxCollider[]>(trunk, "doors"); }
                catch (System.Exception) { }
                if (doors == null) continue;
                foreach (var d in doors) { eyes.PassThrough(d); n++; }
            }
            if (n > 0) BuildText += $" passed={n}";
        }

        // (mr14 12-19: in whole matches the links were often not made - no "scepters=" in way_map - and then the map had no
        // way over the chest lanes at all: route_way "0m- 82m+", the partial goals at the fork, and 24 bots handed to the
        // route's rules there walked into the drop between the lanes, no_progress. The shafts are looked for under the
        // section's own WardrobeRound now, not by GameObject.Find over the whole scene, and the ends a little round about
        // where they were wanted; way_scepter_link says what was found.)
        void ScepterLinks()
        {
            int made = 0;
            foreach (var round in Object.FindObjectsByType<WardrobeRound>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var all = round.GetComponentsInChildren<Transform>(true);
                for (int lane = 0; lane < R.Lanes; lane++)
                {
                    string want = Names.Scepter(lane);
                    Transform body = null;
                    foreach (var t in all) if (t.name == want) { body = t; break; }
                    if (body == null || body.parent == null) continue;
                    double mid = R.LaneMid(lane), z0 = R.ScepterZ0(lane), z1 = R.ScepterZ1(lane);
                    var sc = new Scepter
                    {
                        Lane = lane, Body = body, Frame = body.parent,
                        Shift = body.localPosition - new Vector3((float)mid, (float)R.ScepterY, (float)((z0 + z1) * .5)),
                    };
                    // (this map's section only: the shaft's middle on its grid. The west's second chest is the staff chest, its
                    // ledge at the shaft's end reached only along its walls, which the map has no way along: no floor there,
                    // and no link - logged as a=-2.)
                    if (!Inside(sc.World(mid, R.ChestY, (z0 + z1) * .5))) continue;
                    if (NodeNear(sc.World(mid, R.ChestY, R.ScepterFloorZ1(lane) - 1.5), 3f, 2f) < 0)
                    {
                        world.Line("way_scepter_link")?.I("sec", Section).I("lane", lane).I("a", -2).I("b", -2).S("why", "no_floor_before").End();
                        continue;
                    }
                    int a = -1, b = -1;
                    foreach (float back in new[] { .5f, .9f, 1.4f })
                        foreach (float side in new[] { 0f, -.5f, .5f })
                            if (a < 0) { int n = NodeNear(sc.World(mid + side, R.ChestY, R.ScepterFloorZ1(lane) - back), .6f, .5f); if (n >= 0 && !Shut[n]) a = n; }
                    foreach (float on in new[] { .6f, 1.1f, 1.7f })
                        foreach (float side in new[] { 0f, -.6f, .6f })
                            if (b < 0) { int n = NodeNear(sc.World(mid + side, R.ChestY, R.OrbFloorZ0(lane) + on), .6f, .5f); if (n >= 0 && !Shut[n]) b = n; }
                    world.Line("way_scepter_link")?.I("sec", Section).I("lane", lane).I("a", a).I("b", b)
                         .V("from", sc.World(mid, R.ChestY, R.ScepterFloorZ1(lane) - .5)).V("to", sc.World(mid, R.ChestY, R.OrbFloorZ0(lane) + .6)).End();
                    if (a < 0 || b < 0 || a == b) continue;
                    var x = new Hand { Kind = HandScepter, Body = body, Origin = sc.World(mid, R.ScepterY, z0), Frame = sc.Frame.rotation };
                    int l = AddLink(a, b, How.Push, ScepterAir, 0f, ScepterCost);
                    hands[l] = x;
                    x.Links.Add(l);
                    handDevices.Add(x);
                    scepters[x] = sc;
                    made++;
                }
            }
            if (made > 0) BuildText += $" scepters={made}";
        }
    }
}
