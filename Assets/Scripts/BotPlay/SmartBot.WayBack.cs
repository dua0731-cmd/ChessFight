using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The way back up after a fall off a route-walked section's way (a section whose way map knows no way across: the war
    // room's conveyor, the royal library). In the war room a fall off the conveyor lands in the lower library 8 m under
    // it, and its four return stairs (two a side, out through the side walls) climb back to the start floor. The route
    // bot headed for the route's next point - straight over its head - and stood under the conveyor until the net moved it
    // on (ch8008, 12-18: 9 moved on in the room, the crown waiting 150 s on three bots of one team there). A person looks
    // round for the stairs. The bot is given the section's map of the way back (WayWorld.BackOf: the section's beat boxes
    // mapped, the seconds to the route's own floor) and walks down that field: at the furthest point of it, up to 3 m on,
    // that a straight walk reaches over mapped floor clear of its drops (a door's jamb or a stair's open side is not cut
    // across: aimed 3 m on blindly, bots stood a minute against the lower landing's door jamb and walked off the return
    // stair's open inner side, wr1); at a walk; pressed against something without getting on, it jumps. Back on the
    // route's floor the route's rules again.
    public sealed partial class SmartBot
    {
        public int RouteOnlySection = -1;   // set by the runner: the route-walked section the bot is in, or -1
        const float BackBelow = 2.5f, BackFrom = 1.2f, BackDone = .4f, BackAhead = 3f, BackEdge = .45f;
        bool backing;
        double backSince, backPressSince = -1, backJumpReady, backNodeAt;
        Vector3 backPressAt, backAim;
        public int BackStarts, BackDoneCount, BackFrames, BackJumps;

        bool WayBackStep(RagdollPawn pawn, Vector3 routeTarget, out PawnInput input)
        {
            input = default;
            if (world.Way == null || RouteOnlySection < 0) { BackEnd(false); return false; }
            var hips = pawn.Hips.position;
            var feet = hips - Vector3.up * HipHeight;
            // (only well under the route: on its own floor, or a little off it, the route's rules)
            if (!backing && routeTarget.y - feet.y < BackBelow) return false;
            var map = world.Way.BackOf(RouteOnlySection, Team);
            if (map == null) { BackEnd(false); return false; }
            int n = map.NodeNear(feet, 1.5f, 1.2f);
            if (n < 0 || map.V[n] >= WayMap.Reached)
            {
                // (off the map a moment - in the air, on a step's edge: on at the last aim)
                if (backing && T - backNodeAt < 1.5) { BackMove(pawn, hips, backAim, ref input); return true; }
                BackEnd(false);
                return false;
            }
            backNodeAt = T;
            if (map.V[n] < (backing ? BackDone : BackFrom)) { BackEnd(true); return false; }
            if (!backing)
            {
                backing = true;
                backSince = T;
                backPressSince = -1;
                BackStarts++;
                world.Line("way_back")?.S("bot", Name).I("sec", RouteOnlySection).V("pos", feet).F("v", map.V[n], "0.0").End();
            }
            // down the field (a static way that is no walk: its far end, and no further), as far as a straight walk goes
            int at = n, from = -1, aim = -1;
            float walked = 0f;
            for (int k = 0; k < 48 && walked < BackAhead; k++)
            {
                int via = map.Via[at], nx = -1;
                if (via >= 0) { from = at; nx = map.LB[via]; }
                else
                {
                    float best = map.V[at];
                    for (int d = 0; d < 8; d++)
                    {
                        int j = map.Nb[at * 8 + d];
                        if (j >= 0 && map.V[j] < best) { best = map.V[j]; nx = j; }
                    }
                }
                if (nx < 0) break;
                walked += Flat(map.P[nx] - map.P[at]).magnitude;
                at = nx;
                if (via >= 0) { if (aim < 0 || from == n) aim = nx; break; }
                if (aim < 0 || BackClear(map, map.P[n], map.P[at])) aim = at;
                else break;
            }
            if (aim < 0) { BackEnd(false); return false; }
            backAim = map.P[aim];
            BackMove(pawn, hips, backAim, ref input);
            // (a static way to jump from right here; or pressed against something 0.7 s without getting on)
            bool jump = false;
            if (from >= 0)
            {
                var how = (WayMap.How)map.LHow[map.Via[from]];
                jump = how != WayMap.How.Walk && how != WayMap.How.Drop && Flat(map.P[from] - feet).magnitude < .8f;
            }
            if (backPressSince < 0 || Flat(feet - backPressAt).sqrMagnitude > .16f) { backPressSince = T; backPressAt = feet; }
            else if (T - backPressSince > .7) { jump = true; backPressSince = -1; }
            if (jump && pawn.Grounded && T >= backJumpReady)
            {
                input.jump = true;
                backJumpReady = T + 1.1;
                BackJumps++;
            }
            return true;
        }

        void BackMove(RagdollPawn pawn, Vector3 hips, Vector3 aim, ref PawnInput input)
        {
            var to = Flat(aim - hips);
            if (to.sqrMagnitude < .0025f) return;
            var dir = to.normalized;
            input.move = dir;
            input.aim = dir;
            input.sprint = false;
            BackFrames++;
            Intent = "계단 찾아 올라가기";
        }

        // A straight walk from a to b over mapped floor (a node every 0.2 m, near the line's height, clear of drops).
        static bool BackClear(WayMap map, Vector3 a, Vector3 b)
        {
            var d = b - a;
            float len = new Vector2(d.x, d.z).magnitude;
            for (float s = .2f; s < len; s += .2f)
            {
                var q = a + d * (s / len);
                int m = map.NodeNear(q, .25f, .4f);
                if (m < 0 || map.Edge[m] < BackEdge) return false;
            }
            return true;
        }

        void BackEnd(bool reached)
        {
            if (!backing) return;
            backing = false;
            if (reached) BackDoneCount++;
            world.Line("way_back_end")?.S("bot", Name).I("sec", RouteOnlySection).I("reached", reached ? 1 : 0).F("secs", (float)(T - backSince), "0.0").End();
        }
    }
}
