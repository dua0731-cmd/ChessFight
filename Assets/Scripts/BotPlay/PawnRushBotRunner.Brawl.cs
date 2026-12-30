using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // What bots do in a team's room and on the throne besides the game in it (12-27, from the records of the team's five matches of
    // 12-26; dy: "as clever as people - harass each other, use skills"). There, people went over to the other side while their
    // own had hands enough, floored whoever was at work, and came home again: 16 times in the 76 s one of them was over. No bot ever
    // did, and none of either side lifted a hand at another where both stood on the throne: 60 to 140 s side by side.
    //   Throne   whoever of the other side is on the platform or coming up to it is gone for, people first; nobody about: it
    //            keeps to the platform, looking to where the next one comes from.
    //   Raid     now and then one of a team, by its nature, goes over and has at those at work there for some seconds; more of
    //            them once their own game is done and they wait for the rest of the team at the gate.
    //   Idle     no piece of the game's work left for it: by those at work, behind them, looking about, not like a post.
    //   Leave    the game done: round what they worked at and on to the gate.
    //   Gather   that wait: on the gold plate before the gate (GatherPad), its middle left open for the people it counts, not
    //            against the shut gate (13 to 47 s of pushing at it).
    //   Eagle    a bot left behind in a section that has its relief (CourseEagles) takes hold of the leg over its head, as people do.
    // Which of the others, and how, is the bot's own affair: SmartBot.Rooms.cs. -botNoBrawl: none of it; -botNoRaid, -botNoGather,
    // -botNoEagle: without that one.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoBrawl = Array.IndexOf(BotPlayConfig.Args, "-botNoBrawl") >= 0, NoRaid = Array.IndexOf(BotPlayConfig.Args, "-botNoRaid") >= 0,
            NoGather = Array.IndexOf(BotPlayConfig.Args, "-botNoGather") >= 0, NoEagle = Array.IndexOf(BotPlayConfig.Args, "-botNoEagle") >= 0;

        sealed class RoomTurn
        {
            public System.Random R;
            public MissionStation Station;            // the room this is about
            public GatherPad Pad;
            public bool Raids, There, Home;           // out for them, over there, or on its way back
            public float CrossZ, PreyAt;              // where it crosses the aisle; when it last saw one of them over there
            public float RaidNext, RaidUntil, RaidSince, StuckAt, SpotNext, HopNext, GoAt = -1f, GazeNext;
            public int Falls, Spot = -1;
            public bool Down, ByTheBand;              // (the way over by the room's entry: what is between the stations did not let it by)
            public Vector3 StuckFrom, Stand, Look, Gaze;
            public bool Rides, Thrones;               // under the eagle; been on the throne
            public float EagleSince = -1f, EagleRest, RodeAt;
            public int EagleIn = -1, EagleDrops;      // the section it rode in, and how often it was let fall there
            public Vector3 RodeFrom;
            public Vector3 WalkFrom;                  // at a game's work: since when it has not come on from here
            public float WalkAt = -1f, RoundTill = -1f, IdleAt = -1f;
            public float DoneAt = -1f, LeaveAt = -1f, LeaveNear, LeaveTill = -1f, LeaveRest;   // the game seen done; the way to the gate since
            public int DoneIdx = -1;
        }

        RoomTurn RoomOf(Bot b) => b.Room ?? (b.Room = new RoomTurn { R = new System.Random(seed * 613 + b.Index * 2081 + 7) });

        // Everything that leads a bot about in a room, in order: true when one did. A fight comes over whatever the game had it do.
        bool RoomSteps(Bot b, float clock, ref PawnInput input)
        {
            b.Brawls = false;
            if (NoBrawl || b.Smart == null || b.Pawn == null || b.Pawn.Hips == null || round == null || b.Section < 0 || b.Section >= round.Sections.Count)
                return PadStep(b, clock, ref input) || MiniGameStep(b, clock, ref input);   // (a promotion pad first: .Pads.cs)
            bool room = MiniGameAt(b.Section);
            if (room && b.Smart.RoomDashing && b.Smart.RoomDash(b.Pawn, Vector3.zero, ref input)) { b.Waiting = true; return true; }
            if (EagleStep(b, clock, ref input) || ThroneStep(b, clock, ref input) || PadStep(b, clock, ref input) || RaidStep(b, clock, ref input) || GatherStep(b, clock, ref input)) return true;
            mgGoalFrame = -1;
            bool led = MiniGameStep(b, clock, ref input);
            var kind = mgRuns.TryGetValue(b, out var run) ? run.G.Kind : MgKind.None;
            if (room && led && kind != MgKind.Knight) WorkWalk(b, clock, kind, ref input);
            if (NearStep(b, clock, ref input)) return true;
            if (room && IdleStep(b, clock, led, kind, ref input)) return true;
            if (!led && LeaveStep(b, clock, room, ref input)) return true;
            // (the way to its work, or through the room and out of it: by a jump-dive now and then - not from square to square of
            // the paint board, where a team then took twice as long)
            if (room && kind != MgKind.Knight && (kind != MgKind.Paint || !led))
                b.Smart.RoomDash(b.Pawn, led ? mgGoalFrame == Time.frameCount ? mgGoal : b.Pawn.Hips.position : b.Pawn.Hips.position + input.move * 6f, ref input);
            return led;
        }

        // The games' own steps walk straight at where the next piece of work is: into the .4 m edge of the platform (the paint room,
        // 12-26: 34 s; a test: seven of eight bots, up to 30 s) or into the bell tower between (64 s, and the bells need all of a
        // team). In the paint room it goes the way a person would from the start, elsewhere as soon as it does not come on.
        const float WorkFar = .9f, WorkStuck = .8f, WorkRound = 1.8f;

        void WorkWalk(Bot b, float clock, MgKind kind, ref PawnInput input)
        {
            var t = RoomOf(b);
            var pawn = b.Pawn;
            var hips = pawn.Hips.position;
            bool walks = mgGoalFrame == Time.frameCount && !input.grab && !input.jump && !input.shove && input.move.magnitude > .3f
                         && MgFlat(mgGoal - hips).magnitude > WorkFar && pawn.State == PawnState.Active && !pawn.Climbing;
            if (!walks || t.WalkAt < 0f || MgFlat(hips - t.WalkFrom).magnitude > .45f) { t.WalkFrom = hips; t.WalkAt = clock; }
            if (!walks) { t.RoundTill = -1f; return; }
            if (clock - t.WalkAt > WorkStuck) { t.WalkAt = clock; t.RoundTill = clock + WorkRound; }
            if (kind != MgKind.Paint && clock >= t.RoundTill) return;
            var own = input;
            if (!b.Smart.RoomGo(pawn, mgGoal, input.sprint, ref input)) input = own;
        }

        // ------------------------------------------------------------------ the throne

        const float ThroneRound = 2.6f;               // m round the platform that still belong to the fight for it

        bool ThroneStep(Bot b, float clock, ref PawnInput input)
        {
            if (finish == null || !finish.Found || b.Section != round.Sections.Count - 1) return false;
            var pawn = b.Pawn;
            var off = pawn.Hips.position - finish.Middle;
            float up = off.y;
            off.y = 0f;
            float far = off.magnitude;
            if (far > finish.Radius + ThroneRound || up < -.7f || up > 2.5f) return false;
            var t = RoomOf(b);
            if (!t.Thrones) { t.Thrones = true; world?.Line("throne")?.S("bot", b.Name).I("team", b.Team).V("mid", finish.Middle).F("r", finish.Radius, "0.##").End(); }
            b.Brawls = true;
            var ring = new SmartBot.Ring { Middle = finish.Middle, Radius = finish.Radius + ThroneRound, Reach = 7f, Keen = 1.4f, Seats = 1.5f, Chases = true };
            if (b.Smart.RoomFight(pawn, ring, ref input)) { b.Waiting = true; return true; }
            if (far > finish.Radius - .2f || pawn.State != PawnState.Active) return false;   // (the way on to it is the route's)
            b.Waiting = true;
            // the next one to come: the nearest of them in this room
            Vector3 to = Vector3.zero;
            float near = 22f;
            foreach (var o in bots)
            {
                if (o.Team == b.Team || o.Pawn == null || o.Pawn.Hips == null || o.Section != b.Section) continue;
                var q = o.Pawn.Hips.position - pawn.Hips.position;
                q.y = 0f;
                if (q.magnitude >= near) continue;
                near = q.magnitude;
                to = q;
            }
            if (clock >= t.SpotNext || t.Station != null)
            {
                t.Station = null;
                t.SpotNext = clock + 1.5f + 3.5f * (float)t.R.NextDouble();
                float a = (float)t.R.NextDouble() * Mathf.PI * 2f, r = finish.Radius * (.15f + .55f * (float)t.R.NextDouble());
                var at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                // (with somebody on his way up: on that side of it, to meet him)
                if (to.sqrMagnitude > .01f && t.R.NextDouble() < .7) at = at * .5f + to.normalized * finish.Radius * .5f;
                t.Stand = finish.Middle + at;
            }
            RoomStand(b, t, clock, to, ref input);
            return true;
        }

        // About its spot as people wait: there at a walk, looking at whoever is of interest, a hop now and then.
        void RoomStand(Bot b, RoomTurn t, float clock, Vector3 look, ref PawnInput input)
        {
            input = default;
            var pawn = b.Pawn;
            if (pawn.State != PawnState.Active) return;
            bool there = MgFlat(t.Stand - pawn.Hips.position).magnitude < .35f;
            if (!there && !b.Smart.RoomGo(pawn, t.Stand, false, ref input) && pawn.Grounded) t.SpotNext = Mathf.Min(t.SpotNext, clock + .3f);
            if (!there) { input.move *= .8f; return; }
            input.move = Vector3.zero;
            if (pawn.Grounded) RoomLook(b, t, clock, look, true, ref input);
        }

        void RoomLook(Bot b, RoomTurn t, float clock, Vector3 look, bool hops, ref PawnInput input)
        {
            var pawn = b.Pawn;
            look = MgFlat(look);
            if (clock >= t.GazeNext)
            {
                t.GazeNext = clock + .8f + 1.8f * (float)t.R.NextDouble();
                float turn = (float)t.R.NextDouble() * 120f - 60f;
                t.Gaze = Quaternion.AngleAxis(turn, Vector3.up) * (look.sqrMagnitude > .01f ? look.normalized : MgFlat(pawn.Facing).normalized);
            }
            // (a body turns with a step)
            if (Vector3.Angle(pawn.Facing, t.Gaze) > 25f) { input.move = t.Gaze * .3f; input.aim = t.Gaze; }
            if (!hops || clock < t.HopNext) return;
            bool first = t.HopNext <= 0f;
            t.HopNext = clock + 2f + 7f * (float)t.R.NextDouble();
            if (first) return;
            double roll = t.R.NextDouble();
            if (roll < .7) input.jump = true;
            else if (roll < .78) input.emote = (byte)(1 + t.R.Next(4));
        }

        // ------------------------------------------------------------------ nothing for its hands

        // Two are at the knight, two at the cart, and that is all the check room asks for (a test: a third stood there for 16 s with
        // no key down): it goes to them and waits as people do, behind them - what they push needs the way before it. One whose
        // work is to stand (up on its bell tower till the last of them is up) only looks about.
        bool IdleStep(Bot b, float clock, bool led, MgKind kind, ref PawnInput input)
        {
            var section = round.Sections[b.Section];
            var own = TeamStation(section, b.Team);
            var pawn = b.Pawn;
            var t = RoomOf(b);
            if (own == null || own.Game == null || own.Game.Completed || kind == MgKind.Paint || kind == MgKind.Knight
                || pawn.State != PawnState.Active || !pawn.Grounded || pawn.Climbing || pawn.Grabbing) { t.IdleAt = -1f; return false; }
            var hips = pawn.Hips.position;
            if (led)
            {
                if (input.move.magnitude > .05f || input.grab || input.jump || input.shove) { t.IdleAt = -1f; return false; }
                if (t.IdleAt < 0f) t.IdleAt = clock;
                if (clock - t.IdleAt > .8f) RoomLook(b, t, clock, section.transform.position + section.transform.forward * 12f - hips, false, ref input);
                return true;
            }
            if (!InStation(own, hips)) return false;
            b.Waiting = true;
            b.Brawls = true;
            if (clock >= t.SpotNext)
            {
                t.SpotNext = clock + 2.5f + 5f * (float)t.R.NextDouble();
                t.Stand = hips;
                int n = 0;
                foreach (var o in bots)
                {
                    if (o == b || o.Team != b.Team || o.Section != b.Section || o.Pawn == null || o.Pawn.Hips == null || !InStation(own, o.Pawn.Hips.position) || t.R.Next(++n) != 0) continue;
                    var face = MgFlat(o.Pawn.Facing).normalized;
                    var at = o.Pawn.Hips.position - face * (1.6f + 1.2f * (float)t.R.NextDouble()) + Vector3.Cross(Vector3.up, face) * ((float)t.R.NextDouble() * 3.6f - 1.8f);
                    if (InStation(own, at) && b.Smart.RoomStands(pawn, at - Vector3.up * pawn.standHeight)) t.Stand = at;
                    t.Look = o.Pawn.Hips.position;
                }
            }
            RoomStand(b, t, clock, t.Look - hips, ref input);
            return true;
        }

        // ------------------------------------------------------------------ done, and on to the gate

        // The room itself (MiniGameSectionBuilder, in its own frame): x across, white's side below 0, a station from 2 to 22 on either
        // hand and the aisle between; z along: the entry band to 4, the stations to 24, there a wall through which a passage 4 m
        // wide leads on each side, 10 to 14, its gate at 27, to the corridor behind it at 30.
        const float RoomGateX = 12f, RoomWall = 23.7f, RoomEndZ = 27.2f, RoomBehind = 30.4f;

        // The next point of the way out by the gate on the side `hand` (-1 white's): to the passage's mouth, and through it.
        static Vector3 RoomOut(PawnRushSection section, Vector3 p, float hand)
        {
            float x = RoomGateX * hand, off = Mathf.Clamp(p.x - x, -1.2f, 1.2f);
            if (p.z > RoomWall && Mathf.Abs(p.x - x) < 2.4f) return section.transform.TransformPoint(new Vector3(x + off * .6f, 0f, RoomBehind + 1.5f));
            return section.transform.TransformPoint(Mathf.Abs(p.x - x) > 1.7f ? new Vector3(x + off, .4f, 22.9f) : new Vector3(x + off, 0f, 26.5f));
        }

        // What they worked at stands between them and the gate (the capstan with its bars out, the king's sled), and the bots' own search
        // sees neither that nor the wall: to an open gate it took them 10 to 18 s, before a shut one two of four pushed against the
        // bars for 45 s, their team one short on the plate all the while, and three of a match against the wall between the gates for 18 s
        // (tests of 12-27). One that comes no nearer goes round, as in WorkWalk; one in the aisle or on the other side is led from the start.
        const float LeaveStuck = 1.1f, LeaveNearer = .8f, LeaveRound = 3.5f, LeaveBreak = 4f;

        bool LeaveStep(Bot b, float clock, bool room, ref PawnInput input)
        {
            var t = RoomOf(b);
            if (t.DoneAt >= 0f && b.Section != t.DoneIdx)
            {
                if (b.Section > t.DoneIdx) world?.Line("room_out")?.S("bot", b.Name).I("team", b.Team).I("idx", t.DoneIdx).F("secs", clock - t.DoneAt, "0.#").End();
                t.DoneAt = -1f;
            }
            var section = round.Sections[b.Section];
            var own = room ? TeamStation(section, b.Team) : null;
            if (own == null || own.Game == null || !own.Game.Completed || own.Gate == null) return false;
            var pawn = b.Pawn;
            var hips = pawn.Hips.position;
            var p = section.transform.InverseTransformPoint(hips);
            if (t.DoneAt < 0f)
            {
                t.DoneAt = clock;
                t.DoneIdx = b.Section;
                t.LeaveAt = t.LeaveTill = -1f;
                world?.Line("room_done")?.S("bot", b.Name).I("team", b.Team).I("idx", b.Section).F("x", p.x, "0.#").F("z", p.z, "0.#").End();
            }
            // (over the laundry's tubs the way is KnightStep's)
            if (own.Game is MgKnightPads || p.z < .5f || p.z > RoomBehind || p.y > 4.4f || pawn.State != PawnState.Active || pawn.Climbing || pawn.Grabbing) { t.LeaveAt = t.LeaveTill = -1f; return false; }
            float hand = section.transform.InverseTransformPoint(own.transform.position).x < 0f ? -1f : 1f;
            bool led = p.x * hand < 2.3f && p.z > 4.3f;
            var gate = RoomOut(section, p, hand);
            float far = MgFlat(section.transform.TransformPoint(new Vector3(RoomGateX * hand, 0f, RoomEndZ)) - hips).magnitude;
            if (t.LeaveAt < 0f || far < t.LeaveNear - LeaveNearer || far > t.LeaveNear + 3f) { t.LeaveNear = far; t.LeaveAt = clock; }
            if (clock - t.LeaveAt > (clock < t.LeaveTill ? LeaveRound : LeaveStuck) && clock >= t.LeaveRest)
            {
                // (round it has gone for as long as that already, and no nearer: its own way again for a while)
                if (clock < t.LeaveTill) { t.LeaveTill = -1f; t.LeaveRest = clock + LeaveBreak; }
                else t.LeaveTill = clock + LeaveRound + .5f;
                t.LeaveNear = far;
                t.LeaveAt = clock;
            }
            if (clock >= t.LeaveTill && !(led && clock >= t.LeaveRest)) return false;
            var before = input;
            if (!b.Smart.RoomGo(pawn, gate, true, ref input)) { input = before; t.LeaveTill = -1f; t.LeaveRest = clock + 1f; return false; }
            b.Waiting = true;
            return true;
        }

        // ------------------------------------------------------------------ over to the other side

        const float RaidMid = 1.5f;                   // m past the room's middle where the other side begins
        const float RaidOver = 2.9f;                  // and where it is well up on it (the aisle between lies .4 m lower in most rooms)
        const float RaidStuck = 2.6f;                 // s with no headway till it takes the other way over
        const float RaidLevel = .65f;                 // m, its hips' height on the station's floor (from up a bell tower nobody sets out)
        const float RaidGet = 17f;                    // s it has to get there

        bool RaidStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoRaid || !MiniGameAt(b.Section)) return false;
            var section = round.Sections[b.Section];
            var own = TeamStation(section, b.Team);
            var other = TeamStation(section, 1 - b.Team);
            // (the paint board lies across both sides: there the others are all about it anyway)
            if (own == null || other == null || own.Game == null || other.Game == null || own.Game is MgPaint) return false;
            var t = RoomOf(b);
            if (t.Station != own) { t.Station = own; t.Pad = null; t.Raids = t.Home = t.ByTheBand = false; t.RaidNext = clock + 3f + 6f * (float)t.R.NextDouble(); t.GoAt = -1f; t.Spot = -1; }
            var pawn = b.Pawn;
            var hips = pawn.Hips.position;
            // (the room's frame: x across, the other side past the middle; z along, 0 the entry, 24 the wall with the gates)
            var p = section.transform.InverseTransformPoint(hips);
            float hand = section.transform.InverseTransformPoint(own.transform.position).x < 0f ? 1f : -1f;   // (which way the other side is)
            float over = p.x * hand;
            if (p.z < .5f || p.z > RoomEndZ) { t.Raids = t.Home = false; return false; }
            bool down = pawn.State != PawnState.Active;
            if (down && !t.Down && t.Raids && !b.Smart.OwnDive) t.Falls++;
            t.Down = down;
            bool wait = own.Game.Completed && !own.Gate.IsOpen;
            if (!t.Raids && !t.Home)
            {
                // (thrown over there or into the aisle, or gone after somebody up to their gate: it has its own to go back to, the
                // other lets nobody of its team through even when it is open - TeamBarrier. Two pushed at the wrong one for 26 s, four
                // at the wall between the two for 18, one of them while its team was still at work)
                if (p.z > 4.3f && over > -1.9f)   // (on the entry band the race's own way is right)
                {
                    t.Home = true;
                    t.ByTheBand = false;
                    t.StuckAt = clock;
                    t.StuckFrom = hips;
                    t.CrossZ = RaidCross(section, p.z);
                }
                else
                {
                    if (clock < t.RaidNext) return false;
                    t.RaidNext = clock + .5f;
                    if (own.Gate.IsOpen || own.Game is MgKnightPads && p.z > 6.3f || Mathf.Abs(p.y - RaidLevel) > .6f || down || !pawn.Grounded || pawn.BeingHeld || t.R.NextDouble() > RaidWish(b, own, other, wait) * .5f) return false;
                    t.Raids = true;
                    t.ByTheBand = t.There = false;
                    t.RaidSince = t.StuckAt = t.PreyAt = clock;
                    t.StuckFrom = hips;
                    t.RaidUntil = clock + RaidGet;
                    t.CrossZ = RaidCross(section, p.z);
                    t.Falls = 0;
                    MgEnd(b);
                    world?.Line("raid_go")?.S("bot", b.Name).I("team", b.Team).I("idx", b.Section).B("done", own.Game.Completed).End();
                }
            }
            if (t.Raids && !t.There && over > RaidOver) { t.There = true; t.RaidUntil = clock + 5f + 8f * (float)t.R.NextDouble(); }
            bool prey = t.Raids && RaidPrey(b, section, hand, hips, out _, out _);
            if (prey) t.PreyAt = clock;
            if (t.Raids && (clock > t.RaidUntil || t.Falls >= 3 || own.Gate.IsOpen || clock - t.PreyAt > 2.5f))   // (they come and go over there)
            {
                t.Raids = false;
                t.Home = true;
                t.StuckAt = clock;
                t.StuckFrom = hips;
                t.RaidNext = clock + 7f + 14f * (float)t.R.NextDouble();
                t.CrossZ = RaidCross(section, p.z);
                world?.Line("raid_end")?.S("bot", b.Name).I("team", b.Team).F("secs", clock - t.RaidSince, "0.#").I("falls", t.Falls).F("over", over, "0.#").End();
            }
            if (t.Home && over < -2.6f && (InStation(own, hips) || p.z > RoomWall)) { t.Home = false; return false; }
            if (!t.Raids && !t.Home) return false;
            b.Waiting = true;
            b.Brawls = true;
            if (down) { input = default; return true; }
            if (MgFlat(hips - t.StuckFrom).magnitude > 1.2f) { t.StuckFrom = hips; t.StuckAt = clock; }
            if (over > -RaidMid)
            {
                var ring = new SmartBot.Ring { Middle = other.transform.TransformPoint(new Vector3(0f, .4f, 9f)), Radius = 14f, Reach = t.Home ? 3f : 8.5f, Keen = t.Home ? 1f : 3f, Chases = t.Raids && over > RaidOver };
                if (b.Smart.RoomFight(pawn, ring, ref input)) { t.StuckAt = clock; return true; }
            }
            // (up the edge of the other platform with a jump: in the air it holds on. Left to the way of the race there it was turned
            // back in mid-leap, and five raids of eighteen never got over)
            if (pawn.Grounded && clock - t.StuckAt > RaidStuck)
            {
                t.ByTheBand = !t.ByTheBand;
                t.StuckAt = clock;
                t.CrossZ = RaidCross(section, Mathf.Clamp(p.z + (t.R.NextDouble() < .5 ? -3f : 3f), 4.5f, 22.5f));
            }
            Vector3 to;
            if (t.Raids)
            {
                if (!RaidPrey(b, section, hand, hips, out to, out _)) to = other.transform.TransformPoint(new Vector3(0f, .4f, Mathf.Clamp(p.z - 4f, 2f, 14f)));
                if (over < RaidOver) to = RaidWay(section, p, hand, t.ByTheBand, t.CrossZ);
            }
            else to = over > -RaidOver ? RaidWay(section, p, -hand, t.ByTheBand, t.CrossZ) : own.transform.TransformPoint(new Vector3(0f, .4f, Mathf.Clamp(p.z - 4f, 2f, 10f)));
            // (nobody within reach where he stands - over a gap, up on something: about there, till somebody is)
            if (!b.Smart.RoomGo(pawn, to, true, ref input)) { if (pawn.Grounded) t.StuckAt = Mathf.Min(t.StuckAt, clock - RaidStuck + .5f); }
            else b.Smart.RoomDash(pawn, to, ref input);
            return true;
        }

        // The next point of the way over to the side `hand` is: across the aisle at `cross`, or round by the band before the stations
        // with their two ramps.
        static Vector3 RaidWay(PawnRushSection section, Vector3 p, float hand, bool band, float cross)
        {
            float x = p.x * hand;
            Vector3 q;
            if (p.z > RoomWall) q = new Vector3(p.x + (RoomGateX * Mathf.Sign(p.x) - p.x) * .5f, .4f, 22.4f);   // (first out of the gate's passage)
            else if (!band) q = x < -4.4f || x < -2.2f && Mathf.Abs(p.z - cross) > .7f ? new Vector3(-3.4f * hand, .4f, cross) : new Vector3(4f * hand, .4f, cross);
            else if (p.z > 4.2f && x < 0f) q = new Vector3(-12f * hand, 0f, Mathf.Abs(x + 12f) > 1.6f && p.z > 5.4f ? 5.6f : 2.2f);
            else q = x < 10.6f ? new Vector3(12f * hand, 0f, 2.2f) : new Vector3(12f * hand, .4f, 6.5f);
            return section.transform.TransformPoint(q);
        }

        // Where the aisle between the two stations can be crossed (z in the room's frame, every half metre): floor from one side to the
        // other with nothing standing on it - winches, piles, sword stands and gaps leave lanes of their own in every room. The nearest.
        readonly Dictionary<PawnRushSection, List<float>> raidLanes = new Dictionary<PawnRushSection, List<float>>();
        static readonly RaycastHit[] laneHits = new RaycastHit[24];
        static readonly Collider[] laneIn = new Collider[24];

        float RaidCross(PawnRushSection section, float z)
        {
            if (!raidLanes.TryGetValue(section, out var lanes))
            {
                lanes = raidLanes[section] = new List<float>();
                for (float at = 4.5f; at <= 23.1f; at += .5f) if (LaneFree(section.transform, at)) lanes.Add(at);
                world?.Line("raid_lanes")?.S("room", section.Id).S("z", string.Join(" ", lanes.ConvertAll(q => q.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)))).End();
            }
            float best = Mathf.Clamp(z, 6f, 22.5f), least = float.MaxValue;
            foreach (float at in lanes) if (Mathf.Abs(at - z) < least) { least = Mathf.Abs(at - z); best = at; }
            return best;
        }

        static bool LaneFree(Transform room, float z)
        {
            float y = float.NaN;
            for (float x = -4.25f; x <= 4.26f; x += .25f)
                for (int side = -1; side <= 1; side += 2)
                {
                    var at = room.TransformPoint(new Vector3(x, 1.25f, z + side * .3f));
                    int n = Physics.RaycastNonAlloc(at, Vector3.down, laneHits, 2.4f, ~0, QueryTriggerInteraction.Ignore);
                    float top = float.MinValue;
                    for (int i = 0; i < n; i++)
                        if (laneHits[i].distance > 0f && laneHits[i].normal.y > .6f && !RagdollPawn.ColliderOwner.ContainsKey(laneHits[i].collider)) top = Mathf.Max(top, 1.25f - laneHits[i].distance);
                    if (top < -.6f || !float.IsNaN(y) && Mathf.Abs(top - y) > .55f) return false;
                    y = top;
                    var low = at + Vector3.up * (top - 1.25f + .45f);
                    n = Physics.OverlapCapsuleNonAlloc(low, low + Vector3.up * .45f, .16f, laneIn, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++) if (!RagdollPawn.ColliderOwner.ContainsKey(laneIn[i])) return false;
                }
            return true;
        }

        // Somebody of theirs on their side: the nearest.
        bool RaidPrey(Bot b, PawnRushSection section, float hand, Vector3 hips, out Vector3 at, out int many)
        {
            at = hips;
            many = 0;
            float best = float.MaxValue;
            // (over the knights' tubs nobody is within a raider's reach, and from beyond their moat the way home is 25 s: only by
            // their bridge and round)
            var st = TeamStation(section, b.Team);
            float deep = st == null ? 26.6f : st.Game is MgKnightPads ? 6.3f : st.Game is MgDrawbridge ? 14.6f : 26.6f;
            foreach (var o in bots)
            {
                if (o.Team == b.Team || o.Section != b.Section || o.RespawnTime >= 0f || o.Pawn == null || o.Pawn.Hips == null) continue;
                var q = section.transform.InverseTransformPoint(o.Pawn.Hips.position);
                if (q.x * hand < RaidMid || q.z < 3.5f || q.z > deep) continue;   // (those that wait on their plate too)
                many++;
                float d = MgFlat(o.Pawn.Hips.position - hips).magnitude;
                if (d >= best) continue;
                best = d;
                at = o.Pawn.Hips.position;
            }
            return many > 0;
        }

        static float RaidLove(string type)
        {
            switch (type)
            {
                case "troll": return 1.7f;
                case "goof": return 1.3f;
                case "hothead": return 1f;
                case "follower": return .7f;
                case "winner": return .6f;
                case "newcomer": return .3f;
                default: return .2f;
            }
        }

        // How much it wants to go over, a second: nothing while its own side would miss it.
        float RaidWish(Bot b, MissionStation own, MissionStation other, bool wait)
        {
            int here = 0, brains = 0, over = 0;
            foreach (var o in bots)
            {
                if (o.Team != b.Team || o.Pawn == null || o.Section != b.Section) continue;
                here++;
                if (o.IsSeat) continue;
                brains++;
                if (o.Room != null && o.Room.Raids) over++;
            }
            string type = MindOn ? MindOf(b).Type.Id : "winner";
            float love = RaidLove(type);
            int most = wait ? Mathf.Max(1, (brains + 1) / 2) : here >= 5 ? 2 : here >= 3 || love > 1.2f && here == 2 ? 1 : 0;
            if (over >= most) return 0f;
            var section = round.Sections[b.Section];
            float hand = section.transform.InverseTransformPoint(own.transform.position).x < 0f ? 1f : -1f;
            if (!RaidPrey(b, section, hand, b.Pawn.Hips.position, out _, out _)) return 0f;
            float wish = .04f * love;
            if (wait) wish *= 2.6f;
            else if (!mgRuns.TryGetValue(b, out var run) || run.Target < 0) wish *= 2f;   // (nothing for it to do)
            return wish;
        }

        // ------------------------------------------------------------------ at work, and one of them comes near

        bool NearStep(Bot b, float clock, ref PawnInput input)
        {
            if (!MiniGameAt(b.Section)) return false;
            var pawn = b.Pawn;
            var hips = pawn.Hips.position;
            bool near = false;
            foreach (var o in bots)
                if (o.Team != b.Team && o.Pawn != null && o.Pawn.Hips != null && (o.Pawn.Hips.position - hips).sqrMagnitude < 25f) near = true;
            if (!near) return false;
            b.Brawls = true;
            // (over a gap from pad to pad it minds its feet)
            if (mgRuns.TryGetValue(b, out var run) && run.G.Kind == MgKind.Knight) return false;
            bool board = run != null && run.G.Kind == MgKind.Paint;
            var ring = new SmartBot.Ring { Middle = hips, Radius = 4.6f, Reach = board ? 2.8f : 4.2f, Keen = board ? .7f : 1.5f };
            return b.Smart.RoomFight(pawn, ring, ref input);
        }

        // ------------------------------------------------------------------ the gold plate before the gate

        // Places of it, in the plate's own frame (z towards the gate): its two edges, then before it, off the line to its middle.
        static readonly Vector3[] GatherSpots =
        {
            new Vector3(-1.45f, 0f, .7f), new Vector3(1.45f, 0f, .7f), new Vector3(-1.45f, 0f, -.5f), new Vector3(1.45f, 0f, -.5f),
            new Vector3(-2.1f, 0f, -2.3f), new Vector3(2.1f, 0f, -2.3f), new Vector3(-3.4f, 0f, -2.8f), new Vector3(3.4f, 0f, -2.8f),
            new Vector3(-1.5f, 0f, -3.4f), new Vector3(1.5f, 0f, -3.4f), new Vector3(-2.8f, 0f, -4.1f), new Vector3(2.8f, 0f, -4.1f),
        };
        const float GatherFrom = -5.6f;               // m before the plate's middle from where on it is led

        bool GatherStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoGather || !MiniGameAt(b.Section)) return false;
            var own = TeamStation(round.Sections[b.Section], b.Team);
            if (own == null || own.Game == null || !own.Game.Completed || own.Gate == null) return false;
            var t = RoomOf(b);
            if (t.Pad == null) t.Pad = own.GetComponentInChildren<GatherPad>(true);
            if (t.Pad == null) return false;
            var pawn = b.Pawn;
            var hips = pawn.Hips.position;
            var q = t.Pad.transform.InverseTransformPoint(hips);
            bool open = own.Gate.IsOpen;
            if (open)
            {
                // It opens, and they go one after the other.
                if (t.Spot < 0) return false;
                if (t.GoAt < 0f) t.GoAt = clock + .15f + 1.1f * (float)t.R.NextDouble();
                if (clock >= t.GoAt) { t.Spot = -1; return false; }
            }
            else if (!t.Pad.Waiting) return false;
            if (Mathf.Abs(q.x) > 6.5f || q.z < GatherFrom || q.z > 1.7f || Mathf.Abs(q.y) > 1.6f || pawn.State != PawnState.Active || pawn.Climbing) return false;
            b.Waiting = true;
            b.Brawls = true;
            var ring = new SmartBot.Ring { Middle = hips, Radius = 4.6f, Reach = 4.2f, Keen = 1.6f };
            if (b.Smart.RoomFight(pawn, ring, ref input)) return true;
            if (t.Spot < 0 || clock >= t.SpotNext)
            {
                if (t.Spot < 0) world?.Line("gather")?.S("bot", b.Name).I("team", b.Team).I("idx", b.Section).End();
                t.SpotNext = clock + 4f + 7f * (float)t.R.NextDouble();
                t.Spot = GatherSpot(b, t);
                t.Stand = t.Pad.transform.TransformPoint(GatherSpots[t.Spot]);
            }
            // (it looks for the ones it waits for)
            RoomStand(b, t, clock, own.transform.position - hips, ref input);
            return true;
        }

        // A free one with floor under it: at first the nearest, later any near that - they do not stand like posts.
        int GatherSpot(Bot b, RoomTurn t)
        {
            var pad = t.Pad.transform;
            var hips = b.Pawn.Hips.position;
            int best = 0, plate = 0;
            float least = float.MaxValue;
            var self = finish != null ? finish.Find(b.Driver) : null;
            bool counts = self != null && self.Counts;   // (never in a real match: there the plate waits for the people)
            foreach (var o in bots) if (o != b && o.Team == b.Team && o.Room != null && o.Room.Pad == t.Pad && o.Room.Spot >= 0 && o.Room.Spot < 4) plate++;
            for (int i = 0; i < GatherSpots.Length; i++)
            {
                bool taken = false;
                foreach (var o in bots) taken |= o != b && o.Team == b.Team && o.Room != null && o.Room.Pad == t.Pad && o.Room.Spot == i;
                if (taken) continue;
                var at = pad.TransformPoint(GatherSpots[i]);
                float cost = MgFlat(at - hips).magnitude * (t.Spot < 0 ? 1f : .35f) + 2.5f * (float)t.R.NextDouble();
                if (counts ? i >= 4 : i < 4 && plate >= 2) cost += 4f;   // (two of them on the plate, the rest before it where there is floor)
                if (cost >= least || !b.Smart.RoomStands(b.Pawn, at)) continue;
                least = cost;
                best = i;
            }
            return best;
        }

        // ------------------------------------------------------------------ the eagle

        const float EagleLate = 14f;                  // m to the section's end from where on it is no longer worth the wait
        const float EagleOver = 2.6f;                 // m over a pawn's hips: down to where it hovers (2.45 over the floor)
        readonly Dictionary<PawnRushSection, CourseEagleFlights> eagleFlights = new Dictionary<PawnRushSection, CourseEagleFlights>();

        bool EagleStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoEagle || (b.Section & 1) != 0) return false;
            var section = round.Sections[b.Section];
            if (!SectionRelief.Given(section) || !(b.Driver is ICarriable me)) return false;
            if (!eagleFlights.TryGetValue(section, out var flights) || flights == null)
            {
                if (!section.TryGetComponent(out flights)) return false;
                eagleFlights[section] = flights;
            }
            var t = RoomOf(b);
            var pawn = b.Pawn;
            if (flights.IsCarrying(me))
            {
                if (!t.Rides) { t.Rides = true; t.RodeAt = clock; t.RodeFrom = pawn.Hips.position; world?.Line("eagle_ride")?.S("bot", b.Name).I("team", b.Team).I("idx", b.Section).F("along", b.Along, "0.#").F("of", b.RouteLength, "0.#").End(); }
                input = default;
                input.grab = true;
                b.Waiting = true;
                b.Smart.Intent = "독수리 타기";
                return true;
            }
            if (t.Rides)
            {
                t.Rides = false;
                b.Smart.Replan("eagle");
                // (caught on something and let fall about where it was, as in the kitchen: a while on foot before the next. Longer from the
                // second time on: under the clock tower's dial, which no eagle breaks, one was let go sixteen times on end, 12-28)
                if (t.EagleIn != b.Section) { t.EagleIn = b.Section; t.EagleDrops = 0; }
                if (++t.EagleDrops > 1) t.EagleRest = clock + 30f;
                else if (clock - t.RodeAt < 7f && (pawn.Hips.position - t.RodeFrom).sqrMagnitude < 12f * 12f) t.EagleRest = clock + 9f;
            }
            if (clock < t.EagleRest || pawn.State != PawnState.Active || b.RouteLength - b.Along < EagleLate || !flights.HasEagle(me)) { t.EagleSince = -1f; return false; }
            // (R1234: its eagle lets another by first, a few metres off: on foot meanwhile, not standing the 7 s out)
            if (flights.WaitsTurn(me)) { t.EagleSince = -1f; return false; }
            var at = flights.EagleAt(me, out _, out _) - pawn.Hips.position;
            float up = at.y;
            at.y = 0f;
            float far = at.magnitude;
            // (two side by side: their eagles keep each other half a metre off, neither is ever "over" its pawn, and the legs are
            // in reach all the same, 12-28)
            bool there = flights.Arrived(me) || far < .8f && up < EagleOver;
            if (!there && far > 9f) { t.EagleSince = -1f; return false; }
            // (in the middle of a leap, or where something comes over: first out of that)
            var ways = b.Smart.WayPilotOf?.Prepared;
            if (!pawn.Grounded || pawn.Climbing || ways != null && (ways.Tied(ways.Now) != 0 || ways.Course.Quiet(pawn.Hips.position, ways.Now, 2f) < 1.4f)) return false;
            if (t.EagleSince < 0f) t.EagleSince = clock;
            if (clock - t.EagleSince > 7f) { t.EagleSince = -1f; t.EagleRest = clock + 6f; return false; }   // (it does not come down to here: on by itself)
            input = default;
            input.grab = there && far < 1.2f;
            input.aim = MgFlat(pawn.Facing);
            b.Waiting = true;
            b.Smart.Intent = "독수리 기다리기";
            return true;
        }
    }
}
