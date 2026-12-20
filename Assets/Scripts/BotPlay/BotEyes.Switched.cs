using UnityEngine;

namespace ChessFight.BotPlay
{
    // Solids the course switches on only for a while - the royal wardrobe's trunk doorways, there only while its lid is shut
    // (WardrobeTrunk) - read as passed, as triggers are: the floor and the room as they are at the start and most of the
    // time, not as the moment a map's floor happens to be made finds them. (mr15 12-19: maps whose floor was made while the
    // trunk was shut had no floor on its porch - cut off by both doorways - so no end for the scepter's way, way_scepter_link
    // b=-1, and no way over the chest lanes: 11 bots no_progress at the fork.) A bot that walks into a doorway while it is
    // shut waits there a moment, as at any door.
    public sealed partial class BotEyes
    {
        public void PassThrough(Collider c)
        {
            if (c != null) colliderKind[c.GetInstanceID()] = 3;
        }
    }
}
