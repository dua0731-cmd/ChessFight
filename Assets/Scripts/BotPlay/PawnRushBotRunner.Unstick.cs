using System;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // R1156 (dy 12-23: the bots stay in, their big faults fixed - getting lost first): a bot that is stuck gets itself out,
    // on a real match's host too, where nothing did (R1124: no rescue teleport there, and the progress clock did not run).
    //  - Pinned (Core BotUnstick: it pushes and stays within a metre): it backs off, goes round one side, then the other,
    //    then walks the route for a while instead of the planner's way; if it is still held there it asks the host to be put
    //    back on a checkpoint behind it - a person's R, by the person's rule and wait (SteamPawnRushLink.Unstuck.cs).
    //  - Lost (it moves or stands, but gets no further for StuckSeconds, or LoopSeconds when it keeps falling): its plans go
    //    and the other way of walking has it for OtherWayFor, then its own again, in turns until it gets on. No teleport.
    //  - Outside: thrown to where no way leads on from (the kitchen's pans and boards throw over the side walls, 12-24: 90 s
    //    about the floor out there). As soon as it has looked at all the floor it can get to and no way leads back (OutSure), or
    //    after a good while with neither a prepared way nor the planner's map (OutLong), it treads on the spot and asks to be
    //    put back likewise.
    // Not where standing or pushing is right: a mini-game, a queue, a deck, a leap, a rope, a grip, a promotion pad, a
    // device that holds it. A step it makes itself keeps to floor it can see. -botNoUnstick: none of it, to compare.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoUnstick = Array.IndexOf(BotPlayConfig.Args, "-botNoUnstick") >= 0;
        const float BackFor = .8f, RoundFor = 1.3f, OtherWayFor = 12f, LoopSeconds = 45f;
        const int LoopFalls = 3;

        sealed class Unstick
        {
            public readonly BotUnstick Ladder = new BotUnstick();
            public BotUnstick.Move Doing;
            public float Until = -1f, Began;
            public Vector3 Dir, Push;         // where this try walks; where it pushed when it was pinned
            public bool Hopped;
            public float RouteUntil = -1f;    // the route's rules instead of the planner's until then (RouteOnlyFor)
            public float NextLost = -1f;      // the next change of ways while it gets no further
            public bool Asked;                // put back at its own asking: no fall
            public float OutFor, OutAt = -1f; // how long it has stood outside the course, and when it was last seen there
            public bool IsOut;
            public Vector3 OutSpot, OutWay;   // ... and where it began to tread there, facing which way
            public readonly int[] Did = new int[5];   // how often each BotUnstick.Move was made, and the other way for being
            public int LostWays, Backs;               // lost, and the R (the bench's count, .HostBench.cs)
        }

        bool ForcedRoute(Bot b) => b.Unstick.RouteUntil >= 0f && Time.time < b.Unstick.RouteUntil;

        // After every other hand on its input, before SetInput (Update and HostStep alike).
        void UnstickStep(Bot b, float now, float dt, ref PawnInput input)
        {
            if (NoUnstick || b.IsSeat || b.Smart == null || b.Pawn == null || b.Pawn.Hips == null) return;
            var u = b.Unstick;
            var pawn = b.Pawn;
            Vector3 at = pawn.Hips.position;
            Vector3 push = new Vector3(input.move.x, 0f, input.move.z);
            bool barred = UnstickBarred(b, input);
            if (barred) { u.Until = -1f; u.Doing = BotUnstick.Move.None; }
            if (Outside(b, u, now, dt, barred))
            {
                u.Until = -1f;
                u.Doing = BotUnstick.Move.None;
                // a short step to one side and one to the other at half a walk (the host counts a bot's push from 0.41 on), and back to
                // the spot when they have led it off: whoever leaves its metre has the count begin again (StuckWatch)
                var off = Flat(u.OutSpot - at);
                var side = Vector3.Cross(Vector3.up, u.OutWay) * (Mathf.Repeat(now, .4f) < .2f ? 1f : -1f);
                var tread = (off.sqrMagnitude > .06f ? off.normalized : side) * .5f;
                input = new PawnInput { move = tread, aim = tread };
                u.Ladder.Step(dt, now, at.x, at.y, at.z, true, false, true);
                return;
            }
            bool busy = u.Until >= 0f && now < u.Until;
            if (u.Until >= 0f && !busy)
            {
                // The try is over: a fresh plan from where it stands now.
                u.Until = -1f;
                u.Doing = BotUnstick.Move.None;
                b.Smart.Replan("unstick");
            }
            var todo = u.Ladder.Step(dt, now, at.x, at.y, at.z, push.sqrMagnitude > .04f, barred, busy);
            if (todo != BotUnstick.Move.None) Begin(b, u, todo, now, at, push);
            if (u.Until >= 0f && now < u.Until) { Carry(b, u, now, at, ref input); return; }
            if (!barred) Lost(b, u, now);
        }

        // Neither a prepared way nor the planner's map where it stands, for a good while and without getting on.
        const float OutLong = 12f, OutLonger = 25f;
        // Sooner where it has looked at all the floor it can get to and no way leads back (RoutePilot.NoWayFor): a person sees that
        // much at once. Till 12-27 only the long way round counted, and what it did meanwhile kept setting that back - the eyes'
        // few steps along a wall were progress, its own hops to get free were a way found: 45 to 118 s behind a wall.
        const float OutSure = 4f;

        bool Outside(Bot b, Unstick u, float now, float dt, bool barred)
        {
            var wp = b.Smart.WayPilotOf;
            if (u.Asked || b.RespawnTime >= 0f) u.OutFor = 0f;   // (on its way back: it begins anew there)
            else if (!barred && wp != null && wp.Lost && b.Pawn.Grounded && (wp.LostWhy == "off_map" || wp.LostWhy == "no_piece"))
            {
                if (now - u.OutAt > 3f) u.OutFor = 0f;
                u.OutAt = now;
                u.OutFor += dt;
            }
            else if (now - u.OutAt > 3f) u.OutFor = 0f;
            var pilot = wp != null ? wp.PreparedOf : null;
            float most = pilot != null ? OutLong : OutLonger;
            bool outside = !barred && (pilot != null && pilot.NoWayFor > OutSure || u.OutFor > most && now - b.ProgressAt > most);
            if (outside && !u.IsOut)
            {
                u.OutSpot = b.Pawn.Hips.position;
                u.OutWay = Flat(b.Pawn.Facing).sqrMagnitude > .01f ? Flat(b.Pawn.Facing).normalized : Vector3.forward;
                world?.Line("bot_outside")?.S("bot", b.Name).I("sec", b.Section).F("noway", pilot != null ? pilot.NoWayFor : 0f, "0.#").F("out", u.OutFor, "0.#").V("pos", u.OutSpot).End();
                log?.Line("unstick", RaceClock).S("bot", b.Name).I("idx", b.Section).S("what", "Outside").V("pos", b.Pawn.Hips.position).S("intent", b.Smart.Intent).End();
            }
            u.IsOut = outside;
            return outside;
        }

        bool UnstickBarred(Bot b, in PawnInput input)
        {
            var pawn = b.Pawn;
            if (b.Waiting || b.RespawnTime >= 0f || pawn.State != PawnState.Active || pawn.BeingHeld || pawn.OuterFlying || pawn.Climbing
                || pawn.Floating || pawn.Grabbing || input.grab || padRuns.ContainsKey(b) || b.ChoosingSince >= 0f) return true;
            var smart = b.Smart;
            if (smart.BoatQueued || smart.ConveyorQueued || smart.SocialHold) return true;
            var wp = smart.WayPilotOf;
            if (wp != null && !wp.Lost && !b.Smart.OnRoute && (wp.OnDeck != null || wp.InHands || (wp.Going != null && !pawn.Grounded))) return true;
            return DeviceHold.Holds(pawn.Hips.position);
        }

        void Begin(Bot b, Unstick u, BotUnstick.Move todo, float now, Vector3 at, Vector3 push)
        {
            u.Push = push.sqrMagnitude > .0001f ? push.normalized : Flat(b.Pawn.Facing).normalized;
            u.Began = now;
            u.Hopped = false;
            u.Did[(int)todo]++;
            log?.Line("unstick", RaceClock).S("bot", b.Name).I("idx", b.Section).S("what", todo.ToString()).V("pos", at)
               .V("push", u.Push).S("intent", b.Smart.Intent).End();
            if (todo == BotUnstick.Move.OtherWay)
            {
                OtherWay(b, u, now, "pinned");
                return;
            }
            Vector3 side = Vector3.Cross(Vector3.up, u.Push);
            if (todo == BotUnstick.Move.Back) { u.Dir = SafeDir(b, at, -u.Push, side); u.Until = now + BackFor; }
            else
            {
                // The side with more room first, the other one next time.
                bool right = Room(at, side) >= Room(at, -side);
                if (todo == BotUnstick.Move.RoundOther) right = !right;
                Vector3 go = right ? side : -side;
                u.Dir = SafeDir(b, at, (go - u.Push * .35f).normalized, -go);
                u.Until = now + RoundFor;
            }
            u.Doing = todo;
            if (u.Dir == Vector3.zero) u.Until = now + .4f;   // (no floor to step to: a hop on the spot)
        }

        // One frame of a try under way: the step back, or round and then on past it with a hop.
        void Carry(Bot b, Unstick u, float now, Vector3 at, ref PawnInput input)
        {
            Vector3 dir = u.Dir;
            float gone = now - u.Began;
            bool on = u.Doing != BotUnstick.Move.Back && gone > RoundFor * .6f;
            if (on)
            {
                Vector3 past = (u.Push + u.Dir * .6f).normalized;
                if (Floor(b, at, past)) dir = past;
            }
            if (dir != Vector3.zero && !Floor(b, at, dir)) dir = Vector3.zero;
            bool hop = !u.Hopped && b.Pawn.Grounded && (on || u.Dir == Vector3.zero);
            if (hop) u.Hopped = true;
            input = new PawnInput { move = dir, aim = dir != Vector3.zero ? dir : u.Push, jump = hop };
        }

        // No further along the course for a while, whatever its feet do.
        void Lost(Bot b, Unstick u, float now)
        {
            // (on prepared ways waiting for what moves is no being lost, and RoutePilot.Stuck asks for help itself: at the banquet's
            // waiters bots were led off their places eleven times a match, just before their start, 12-24)
            var pilot = b.Smart.WayPilotOf;
            if (pilot != null && pilot.Prepared != null && !pilot.Lost) { u.NextLost = -1f; return; }
            float idle = now - b.ProgressAt;
            if (idle < config.StuckSeconds || (b.FallsSinceBest > 0 && (idle < LoopSeconds || b.FallsSinceBest < LoopFalls)))
            {
                u.NextLost = -1f;
                return;
            }
            if (now < u.NextLost) return;
            var wp = b.Smart.WayPilotOf;
            if (!b.Pawn.Grounded || (wp != null && !wp.Lost && wp.Going != null)) return;   // (not in the middle of a leap)
            u.NextLost = now + 2f * OtherWayFor;   // (the other way, then its own for as long)
            u.LostWays++;
            OtherWay(b, u, now, "lost");
        }

        void OtherWay(Bot b, Unstick u, float now, string why)
        {
            u.RouteUntil = now + OtherWayFor;
            b.Smart.Replan(why);
            if (hosted)
                Debug.Log($"[BotPlay] host: {b.Name} {why} in section {b.Section + 1}, {now - b.ProgressAt:0} s without progress - the route's way for {OtherWayFor:0} s");
        }

        /// <summary>The host's link asks (MatchBotBrains.IRace.WantsBack): this bot has tried all it can where it is pinned.</summary>
        bool WantsBack(Bot b) => !NoUnstick && !b.IsSeat && b.RespawnTime < 0f
            && (b.Unstick.Ladder.WantsBack || b.Unstick.IsOut && b.Unstick.Ladder.Pushed >= StuckWatch.StuckAfter + StuckWatch.HoldSeconds);

        // ------------------------------------------------------------------ the floor and the room round it

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // A step that way stays on floor (1.2 m; the eyes' own look, else a ray).
        bool Floor(Bot b, Vector3 at, Vector3 dir)
        {
            Vector3 feet = at - Vector3.up * b.Pawn.standHeight;
            for (float d = .4f; d <= 1.25f; d += .4f)
            {
                Vector3 p = feet + dir * d;
                bool floor = world != null && world.Eyes != null ? world.Eyes.StaticFloor(p, out _)
                    : Physics.Raycast(p + Vector3.up * .6f, Vector3.down, 1.6f, ~0, QueryTriggerInteraction.Ignore);
                if (!floor) return false;
            }
            return true;
        }

        // `want` if there is floor that way, else halfway to `other`, `other`, or none (zero).
        Vector3 SafeDir(Bot b, Vector3 at, Vector3 want, Vector3 other)
        {
            if (Floor(b, at, want)) return want;
            Vector3 half = (want + other).normalized;
            if (Floor(b, at, half)) return half;
            half = (want - other).normalized;
            if (Floor(b, at, half)) return half;
            return Vector3.zero;
        }

        // Metres free that way at the hips, up to 2. (It starts outside its own body: that is no wall.)
        static float Room(Vector3 at, Vector3 dir) =>
            Physics.Raycast(at + dir * .45f, dir, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 2f;

        // The bench's bench.json (.HostBenchBook.cs): what each bot did to get itself out.
        partial void BenchMore(Bot host, System.Text.StringBuilder o)
        {
            if (host == null) return;
            var u = host.Unstick;
            o.Append(",\"unstick\":[").Append(u.Did[1]).Append(',').Append(u.Did[2]).Append(',').Append(u.Did[3]).Append(',').Append(u.Did[4])
             .Append(',').Append(u.LostWays).Append("],\"moved\":").Append(host.Moved);
        }
    }
}
