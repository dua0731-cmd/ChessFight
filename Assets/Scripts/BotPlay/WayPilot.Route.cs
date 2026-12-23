using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A section with prepared ways (R1152) is gone along by RoutePilot; the planner makes no map of it (WayWorld.Routes.cs).
    // To everyone who asks this pilot, such a bot is busy (no map, no node): the person layer and the mind leave it be.
    public sealed partial class WayPilot
    {
        RoutePilot prepared;
        bool routed;

        public RoutePilot Prepared => routed ? prepared : null;

        bool Routed(RagdollPawn pawn, int section, double T, float dt, ref PawnInput input, out bool dived, out bool jumped)
        {
            dived = jumped = false;
            var course = way.RoutesOf(section);
            routed = course != null;
            if (!routed) return false;
            if (map != null || leap != null || deck != null)
            {
                map = null;
                leap = null;
                deck = null;
                node = -1;
                plan.Ok = false;
            }
            this.section = section;
            hips = pawn.Hips.position;
            vel = pawn.Hips.linearVelocity;
            stand = pawn.standHeight;
            feet = hips - Vector3.up * stand;
            if (prepared == null) prepared = new RoutePilot(world, name, persona, seedOf);
            input = prepared.Drive(pawn, course, T, dt, out dived, out jumped);
            Lost = prepared.Lost;
            LostWhy = prepared.LostWhy;
            Intent = prepared.Intent;
            Waiting = prepared.Waiting;
            return true;
        }
    }
}
