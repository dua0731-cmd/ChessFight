using ChessFight.PawnRush;
using UnityEngine;
using PB = ChessFight.PawnRush.PortraitGalleryBuilder;
using PG = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.BotPlay
{
    // The portrait gallery's rooms (PortraitRooms) on the prepared ways (R1152): five partitions with two portraits each, one a
    // servants' door, the other a chute's canvas that drops whoever goes through it into the way below - which is which is
    // another every match, and nobody can tell till somebody has gone through one. Then everybody sees it: the door's leaf stands
    // open and its light falls into the room, or the canvas hangs torn. The book has a way from each to each (build_routes.py
    // LAID). (Out of the way below: SmartBot.Pocket.cs)
    public sealed partial class RouteCourse
    {
        void FindPortraits(PawnRushSection section)
        {
            foreach (var rooms in section.GetComponentsInChildren<PortraitRooms>(true))
            {
                var leaves = WayDangers.Read<Transform[]>(rooms, "leaves");
                var torn = WayDangers.Read<GameObject[]>(rooms, "torn");
                for (int p = 0; p < rooms.Count; p++)
                {
                    Square west = null;
                    for (int d = 0; d < 2; d++)
                    {
                        int k = p * 2 + d;
                        if (k >= leaves.Length || k >= torn.Length || leaves[k] == null || torn[k] == null) break;
                        var at = rooms.transform.TransformPoint(new Vector3(PG.DoorX(p, d), PB.SkyY + PG.DoorTall * .5f, PG.PartitionZ[p] + PG.PartT * .5f));
                        var q = new Square { Leaf = leaves[k].gameObject, Torn = torn[k], Room = p, Over = new Bounds(at, new Vector3(PG.DoorW, PG.DoorTall, PG.PartT)) };
                        glass.Add(q);
                        if (west != null) { q.Other = west; west.Other = q; }
                        west = q;
                    }
                }
            }
        }

        void WatchPortraits()
        {
            foreach (var q in glass)
            {
                if (q.Leaf == null || q.State != 0) continue;
                int is_ = q.Leaf.activeSelf ? 1 : q.Torn.activeSelf ? 2 : 0;
                if (is_ == 0) continue;
                Tell(q, is_);
                if (q.Other != null) Tell(q.Other, 3 - is_);
            }
        }
    }
}
