using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The route's helpers on a map with no way across (-botWayPartial): where the royal library's typewriter or giant chess
    // board, or the war room's conveyor, is, the helper made for it steers, as it does on the route - the planner's ways there
    // know nothing of named keys, red squares or a deck to wait for (s5 12-19: the library 100% -> 0, the war room 92% -> 0
    // with the planner on those maps). A full way across is the planner's alone, as before. way_route_help: a helper takes a
    // bot over, and lets it go.
    public sealed partial class SmartBot
    {
        bool routeHelping;

        bool RouteHelp(RagdollPawn pawn, Vector3 routeTarget, out PawnInput input)
        {
            input = default;
            // (R1152: with prepared ways the conveyor is still its helper's: the records know nothing of the turrets' volleys)
            bool on = eyesSection >= 0
                      && (world.Way.NoWay(eyesSection, Team) && (TypewriterStep(pawn, out input) || ChessStep(pawn, out input) || ConveyorStep(pawn, out input))
                          || world.Way.RoutesOf(eyesSection) != null && ConveyorStep(pawn, out input));
            if (on != routeHelping)
            {
                routeHelping = on;
                wayPilot?.Reset(on ? "route_help" : "route_help_end");
                world.Line("way_route_help")?.S("bot", Name).I("sec", eyesSection).B("on", on).End();
            }
            return on;
        }
    }
}
