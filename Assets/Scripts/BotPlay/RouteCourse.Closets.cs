using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.BotPlay
{
    // The royal wardrobe's terraces (WardrobeDoors) on the prepared ways (R1152): nine wardrobes on three storeys, a ladder in
    // each, and which of them lead up is another every match. The records know the ones that did in theirs, so the book has a way
    // up in every one of them (build_routes.py ROOMS), and here a wardrobe is what a glass square is: not known till somebody has
    // tried it. Then its lamp shows it to everybody - the roof door up, or the hat boxes coming down - and once a storey's true
    // ones are all seen, or all its false ones, the others need no trying. (12-24: with the records' own wardrobes only, 9 of 12
    // bots stood at the first storey for a whole match, climbing into the same false one.)
    public sealed partial class RouteCourse
    {
        const float RoomUp = 1f;                       // m over its floor from which a look in it is a climb, not a step inside

        // What swings open for whoever comes, and shut behind him: never in a piece's way. (A body is a mover only once it has been
        // seen to move. The first one up a true wardrobe was mostly a bot, whose pieces knew nothing of its roof door yet; when a
        // person had been up it before any bot was near, the door that had shut again over the ladder stood in every piece through
        // there, for good: four bots stood 100 s in the open wardrobe till that person climbed it once more, 12-26)
        readonly HashSet<Rigidbody> givesWay = new HashSet<Rigidbody>();

        bool LetsBy(BotEyes.Mover m) => m.Type == "PushGate" || m.Body != null && givesWay.Contains(m.Body);

        void FindClosets(PawnRushSection section)
        {
            foreach (var doors in section.GetComponentsInChildren<WardrobeDoors>(true))
            {
                var rooms = WayDangers.Read<BoxCollider[]>(doors, "rooms");
                var lids = WayDangers.Read<Rigidbody[]>(doors, "lids");
                if (lids != null) foreach (var lid in lids) if (lid != null) givesWay.Add(lid);
                for (int i = 0; rooms != null && i < rooms.Length; i++)
                {
                    if (rooms[i] == null) continue;
                    var b = rooms[i].bounds;
                    var over = new Bounds();
                    // (the hatch over the ladder is of the room as well: whoever is in it is not yet out)
                    over.SetMinMax(new Vector3(b.min.x, b.min.y + RoomUp, b.min.z), new Vector3(b.max.x, b.min.y + (float)R.TerraceRise - .1f, b.max.z + .3f));
                    glass.Add(new Square { Box = rooms[i], Over = over, Doors = doors, Room = i, Storey = R.WardrobeStorey(i) });
                }
            }
        }

        void WatchClosets()
        {
            bool told = false;
            foreach (var q in glass)
            {
                if (q.Doors == null || q.State != 0) continue;
                if (q.Doors.Spilling(q.Room)) { Tell(q, 2); told = true; }
                else if (q.Doors.Open(q.Room)) { Tell(q, 1); told = true; }
            }
            if (!told) return;
            for (int k = 0; k < R.Storeys; k++)
            {
                int trues = 0, falses = 0;
                foreach (var q in glass) if (q.Doors != null && q.Storey == k) { if (q.State == 1) trues++; else if (q.State == 2) falses++; }
                int rest = trues >= R.TrueCount[k] ? 2 : falses >= R.WardrobeCount[k] - R.TrueCount[k] ? 1 : 0;
                if (rest != 0) foreach (var q in glass) if (q.Doors != null && q.Storey == k && q.State == 0) Tell(q, rest);
            }
        }
    }
}
