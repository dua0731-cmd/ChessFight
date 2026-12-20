using UnityEngine;

namespace ChessFight.BotPlay
{
    // Gates the course opens and shuts (a collider switched on and off: the drill yard's sabre pairs): the room there for a
    // standing pawn when they are left out of it.
    public sealed partial class BotEyes
    {
        // RoomlessAt, passing `a` and `b`.
        public bool RoomlessBut(Vector3 feet, Collider a, Collider b)
        {
            int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (RoomLift + RoomRadius), feet + Vector3.up * (RoomHeight - RoomRadius), RoomRadius,
                                                   roomHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = roomHits[i];
                if (c == null || c == a || c == b) continue;
                int id = c.GetInstanceID();
                if (byCollider.ContainsKey(id) || KindOf(c, id) != 0) continue;
                return true;
            }
            return false;
        }
    }
}
