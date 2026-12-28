using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A section with prepared ways (R1152) is gone along by RoutePilot; the planner makes no map of it (WayWorld.Routes.cs).
    // Whoever asks this pilot where it stands and what is free there is answered by that one (RoutePilot.Free.cs).
    // One that the pieces do not get on - fallen to where no piece is near, or failing at one place - goes by the planner's own
    // map until the pieces can have it again (route_help, route_help_end). Making that map takes whole frames of the host
    // (20-35 ms at a time), and the pieces get all twelve through every course without it (12-24): so it is the last resort,
    // for one that has got nowhere for a very long while. -botRouteHelp: as soon as one fails at a place; -botRouteNoHelp: never.
    public sealed partial class WayPilot
    {
        RoutePilot prepared;
        bool routed;

        public RoutePilot Prepared => routed ? prepared : null;
        public RoutePilot PreparedOf => prepared;

        static readonly bool NoHelp = System.Array.IndexOf(BotPlayConfig.Args, "-botRouteNoHelp") >= 0;
        static readonly bool LateHelp = System.Array.IndexOf(BotPlayConfig.Args, "-botRouteHelp") < 0;
        const double HelpMost = 90.0, HelpShort = 30.0;   // s at the most (the short one: on a map with no way through)
        bool helpShort, helpHole;                     // (Hole: over a place that no piece goes through, RouteCourse.Holes.cs)
        bool helping;
        int helpSection = -1;
        double helpSince, helpLook, helpAgain = -1;
        float helpUnder;                              // s left to the end by the book under which the pieces have it again
        float helpFrom;                               // the same where it was when it had to be helped: enough after a while
        const double HelpLong = 25.0;
        bool helpAway;                                // the pieces round here did not get it going at all: some way on first
        Vector3 helpAt;
        readonly Dictionary<int, RouteCourse.Spot> helpNear = new Dictionary<int, RouteCourse.Spot>();
        public int Helps { get; private set; }
        public float HelpSeconds { get; private set; }

        // A fault on the prepared ways (SmartBot.WayStep caught it): the pieces are begun again. The third one in a course, and
        // this bot goes by the planner's own map there, rather than throw in every frame.
        const int FaultsMost = 3;
        int faults, faultsIn = -1, offIn = -1;

        // The course whose pieces it is on. Its first piece may begin a step or two behind the line between two courses: asked
        // for by where it stood, the course changed there and back with every step, and bots ran to and fro over the vault's exit
        // for 150 s and the library's for 46 (12-24). It is the one behind again once the bot is some way back in it - from that
        // one's exit: ten metres of corridor may lie before the next one's first floor.
        int routedIn = -1;
        const float BackIn = 4f;

        int Course(RagdollPawn pawn, int section)
        {
            if (section >= 0 && section == routedIn - 1 && way.RoutesOf(routedIn) != null && pawn.Hips.position.z > way.ExitZ(section) - BackIn) return routedIn;
            routedIn = section;
            return section;
        }

        // On its back: the pieces look for the way on from there meanwhile (RoutePilot.Lying.cs). The game's own time to get up
        // comes on top of the lying (PawnRushPhysicsParams.getUpBlendTime).
        const float GetUp = .1f;

        public bool LooksLying => routed && prepared != null && prepared.LooksLying;

        public void Lies(RagdollPawn pawn, double T)
        {
            if (routed && !helping && prepared != null) prepared.Lies(pawn, way.RoutesOf(routedIn), T, pawn.KnockdownLeft + GetUp);
        }

        // Over a floor no piece knows (RoutePilot.Cross.cs): false where this course has no prepared ways.
        public bool Cross(RagdollPawn pawn, int section, Vector3 to, bool fast, bool dive, double T, out PawnInput input, out bool dived, out bool jumped)
        {
            input = default;
            dived = jumped = false;
            var course = routed && prepared != null ? way.RoutesOf(section) : null;
            if (course == null) return false;
            input = prepared.Cross(pawn, course, to, fast, dive, T, out dived, out jumped);
            Waiting = prepared.Waiting;
            return true;
        }

        public bool Fling(RagdollPawn pawn, int section, Vector3 to, bool floor, double T, out PawnInput input, out bool dived, out bool jumped)
        {
            input = default;
            dived = jumped = false;
            var course = routed && prepared != null ? way.RoutesOf(section) : null;
            if (course == null) return false;
            input = prepared.Fling(pawn, course, to, floor, T, out dived, out jumped);
            Waiting = false;
            return true;
        }

        public void Faulted()
        {
            if (routed)
            {
                if (faultsIn != section) { faultsIn = section; faults = 0; }
                if (++faults >= FaultsMost && offIn != section) { offIn = section; way.HelpMap(section, team); }
            }
            Reset("error");
        }

        // Is it where the pieces go on from (past the place it was helped at)?
        bool HelpOver(RouteCourse course, RagdollPawn pawn, double T)
        {
            if (T < helpLook) return false;
            helpLook = T + .3;
            if (T - helpSince < 1.0 || !pawn.Grounded || leap != null || deck != null || ropeOn != null || holding) return false;
            if (T - helpSince > (helpShort ? HelpShort : HelpMost)) return true;
            var at = pawn.Hips.position;
            if (helpAway && T - helpSince < 10.0 && (at - helpAt).sqrMagnitude < 25f) return false;
            course.Round(at, 1.5f, helpNear);
            bool aboard = helpNear.Count == 0;
            if (aboard) course.Aboard(at, T, 1.6f, helpNear);   // (on a part that moves the planner knows no way on)
            // (one that fell far back is not led all the way to where it once was: 93 s of the banquet hall, 12-24)
            float under = T - helpSince > HelpLong && !helpHole ? Mathf.Max(helpUnder, helpFrom - 3f) : helpUnder;
            foreach (var s in helpNear.Values)
            {
                var c = course.Book.Clips[s.Clip];
                if (course.ToGo(c) > 9000f || (helpHole ? course.ToGo(c) : c.ToGo) + (c.R.Length - 1 - s.Row) * RouteBook.Step >= under) continue;
                if (aboard || course.Walk(at, course.Place(c, s.Row, T))) return true;
            }
            return false;
        }

        bool Routed(RagdollPawn pawn, int section, double T, float dt, ref PawnInput input, out bool dived, out bool jumped)
        {
            dived = jumped = false;
            section = Course(pawn, section);
            var course = way.RoutesOf(section);
            routed = course != null && section != offIn;
            if (helping && (course == null || section != helpSection || HelpOver(course, pawn, T)))
            {
                helping = false;
                helpAgain = T + 5.0;
                prepared.Helped(T);
                world.Line("route_help_end")?.S("bot", name).I("sec", helpSection).F("secs", (float)(T - helpSince), "0.#").V("pos", pawn.Hips.position).End();
            }
            if (helping) { HelpSeconds += dt; routed = false; }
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
            if (!NoHelp && T >= helpAgain && pawn.Grounded && prepared.Stuck(T, LateHelp, out string why, out helpUnder))
            {
                long t0 = HostBotCost.Now;
                var m = way.HelpMap(section, team);
                HostBotCost.Inside("help_map", t0);
                if (m != null && m.Building) m = null;   // (on a real host it takes some seconds: the pieces have it till then)
                // (at a place the pieces fail at again and again, a map with no way through knows none on either: the rampart's
                // bots stood 90 s at the foot of its ladders, 12-24)
                if (m != null && (!m.NoWay || m.PartialAt >= 0f && why != "stuck"))
                {
                    helping = true;
                    helpFrom = prepared.Left < 0f ? float.MaxValue : prepared.Left;
                    helpSection = section;
                    helpSince = helpLook = T;
                    helpAway = why == "stuck" && helpUnder > 9000f;
                    helpHole = why == "hole";
                    helpShort = m.NoWay;
                    helpAt = hips;
                    Helps++;
                    world.Line("route_help")?.S("bot", name).I("sec", section).S("why", why).F("under", Mathf.Min(helpUnder, 9999f), "0.#").V("pos", hips).End();
                    prepared.Reset("help");
                    dived = jumped = routed = false;
                    input = default;
                    return false;
                }
                if (m != null) helpAgain = T + 30.0;
            }
            prepared.Wriggle(ref input, T, ref dived, ref jumped);
            prepared.Tell(T, input);
            Lost = prepared.Lost;
            LostWhy = prepared.LostWhy;
            Intent = prepared.Intent;
            Waiting = prepared.Waiting;
            return true;
        }
    }
}
