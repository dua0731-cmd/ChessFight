using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.BotPlay
{
    // The royal wardrobe's terraces (WardrobeDoors): on each storey some wardrobes are true - the roof door over the ladder
    // swings up for whoever climbs it - and the rest false - their hat boxes throw the climber out of the doorway. Nothing
    // tells them apart till someone climbs; then the lamp over the doorway shows it (green open, red spilling), and whoever
    // watches knows. The map's own climb links up each ladder are kept as they are; what is seen is what changes them, for
    // everyone (as LinkFailed does):
    //   a spill seen     that wardrobe's ladders are no way any more (LState blocked);
    //   a door seen open its storey's wardrobes not yet seen cost WardrobeUnknown more, so the known one is taken - once a
    //                    storey's true ones (R.TrueCount) are all seen, the rest of it are no way.
    // Logged as way_wardrobe (what was seen, the links changed).
    public sealed partial class WayMap
    {
        const float WardrobeUnknown = 6f;

        sealed class Wardrobe
        {
            public int Index, Storey;
            public Bounds Room;
            public readonly List<int> Links = new List<int>();
            public int Known;          // 0 unknown, 1 true, -1 false
            public bool Dearer;        // its links cost WardrobeUnknown more already
        }

        WardrobeDoors wardrobeDoors;
        readonly List<Wardrobe> wardrobes = new List<Wardrobe>();

        // After ClimbLinks: every climb link from inside a wardrobe of this section's terraces is that wardrobe's.
        void WardrobeLinks()
        {
            wardrobes.Clear();
            wardrobeDoors = null;
            foreach (var doors in Object.FindObjectsByType<WardrobeDoors>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                BoxCollider[] rooms;
                try { rooms = WayDangers.Read<BoxCollider[]>(doors, "rooms"); }
                catch (System.Exception) { continue; }
                if (rooms == null) continue;
                var list = new List<Wardrobe>();
                for (int i = 0; i < rooms.Length; i++)
                {
                    if (rooms[i] == null) continue;
                    var room = rooms[i].bounds;
                    // (the ladder's foot is at the room's back: a node a little in front of it, on the floor)
                    room.Expand(new Vector3(.2f, .6f, .6f));
                    var x = new Wardrobe { Index = i, Storey = R.WardrobeStorey(i), Room = room };
                    for (int l = 0; l < L; l++)
                        if ((How)LHow[l] == How.Climb && room.Contains(P[LA[l]] + Vector3.up * .3f) && P[LB[l]].y > P[LA[l]].y + 1.5f) x.Links.Add(l);
                    list.Add(x);
                }
                int links = 0;
                foreach (var x in list) links += x.Links.Count;
                if (links == 0) continue;   // (another section's wardrobe, or none of its ladders on this map)
                wardrobeDoors = doors;
                wardrobes.AddRange(list);
                BuildText += $" wardrobes={list.Count}/{links}";
                break;
            }
        }

        // What the lamps show now (Advance, every tick): what a watcher learns changes the ladders' ways.
        void WatchWardrobes()
        {
            if (wardrobeDoors == null || wardrobes.Count == 0) return;
            bool changed = false;
            foreach (var x in wardrobes)
            {
                if (x.Known != 0) continue;
                if (wardrobeDoors.Spilling(x.Index)) { x.Known = -1; Block(x); changed = true; Said(x, "spill"); }
                else if (wardrobeDoors.Open(x.Index)) { x.Known = 1; changed = true; Said(x, "open"); }
            }
            if (!changed) return;
            // (a storey with a true one seen: the others not yet seen cost more; all its true ones seen: the rest are false)
            for (int k = 0; k < R.Storeys; k++)
            {
                int trues = 0;
                foreach (var x in wardrobes) if (x.Storey == k && x.Known == 1) trues++;
                if (trues == 0) continue;
                foreach (var x in wardrobes)
                {
                    if (x.Storey != k || x.Known != 0) continue;
                    if (trues >= R.TrueCount[k]) { x.Known = -1; Block(x); Said(x, "deduced"); }
                    else if (!x.Dearer)
                    {
                        x.Dearer = true;
                        foreach (int l in x.Links) LCost[l] += WardrobeUnknown;
                    }
                }
            }
            refield = true;
        }

        void Block(Wardrobe x)
        {
            foreach (int l in x.Links) LState[l] = 2;
        }

        void Said(Wardrobe x, string what) =>
            world.Line("way_wardrobe")?.I("sec", Section).I("wardrobe", x.Index).I("storey", x.Storey).S("seen", what).I("links", x.Links.Count).End();
    }
}
