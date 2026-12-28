using System;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // What a bot makes of the others where no way leads: a team's game room and the throne (12-27; dy: "as clever as people -
    // harass each other"). In the records of 12-26 people floored somebody 1.9 times a minute in the rooms and 3 times on the
    // throne, a bot .25 and .6: all it had for them (SmartBot.WaySocial.cs, .Prey.cs) asks a map of the way what the floor is
    // like, and there is none here. So the floor is looked at as it is this moment, and the same wishes, grudges and dives are at
    // work on it: it throws itself at one it would hit, goes after one, takes hold of him, drags him off and throws him, steps
    // out of a dive's way. Where it may go about that, after whom and how keenly is the runner's (PawnRushBotRunner.Brawl.cs).
    // -botNoRoomFight: none of it.
    public sealed partial class SmartBot
    {
        public static readonly bool NoRoomFight = Array.IndexOf(BotPlayConfig.Args, "-botNoRoomFight") >= 0;

        public struct Ring
        {
            public Vector3 Middle;                    // of the place it keeps to
            public float Radius;                      // m round that, where somebody is worth it
            public float Reach;                       // m from itself that it looks for somebody
            public float Keen;                        // how much it is about fighting here (1: as on its way)
            public float Seats;                       // m nearer a person counts as (the throne is won by people)
            public bool Chases;                       // it goes after somebody; else only a dive from where it is
        }

        Ring ring;
        int roomFrame = -9;
        double roomNext, roomRest, closeAt, handsOff;
        bool roomAct;                                 // what it is about began in a room
        public int RoomChases, RoomHolds;

        bool Roomy => Time.frameCount - roomFrame <= 1;
        bool Grounds => Roomy || Ways != null;        // (some floor to fight on that it knows about)
        int TiedNow => Roomy ? 0 : Ways.Tied(T);

        // On its way again: what it was about in there is over.
        void RoomLeft()
        {
            roomAct = false;
            if (wsAct != WsAct.None) WsEnd("room");
            evadeAt = evadeTill = tauntTill = -1;
            evadeJump = false;
        }

        // ------------------------------------------------------------------ the floor as it is

        static readonly RaycastHit[] roomHits = new RaycastHit[24];

        // The first floor under a place of the feet: things that move count (a bridge let down, a plank laid), bodies do not.
        bool RoomFloor(Vector3 feet, float up, float down, out float y)
        {
            y = feet.y;
            int n = Physics.RaycastNonAlloc(feet + Vector3.up * up, Vector3.down, roomHits, up + down, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = roomHits[i];
                if (h.distance <= 0f || h.distance >= best || h.normal.y < .6f || RagdollPawn.ColliderOwner.ContainsKey(h.collider) || Pawn.PassesThrough(h.collider)) continue;
                best = h.distance;
                y = h.point.y;
            }
            return best < float.MaxValue;
        }

        bool FloorAt(Vector3 hips, out Vector3 at)
        {
            if (!Roomy) return Ways.Course.Under(hips, out at);
            at = hips;
            if (!RoomFloor(hips - Vector3.up * Pawn.standHeight, .3f, 3f, out float y)) return false;
            at.y = y + Pawn.standHeight;
            return true;
        }

        public bool RoomStands(RagdollPawn pawn, Vector3 feet) => RoomFloor(feet, .8f, .9f, out _);

        // Nothing solid between two places of the feet, `over` of the floor and up.
        bool RoomOpen(Vector3 from, Vector3 to, float over)
        {
            var low = from + Vector3.up * over;
            var d = to - from;
            float far = d.magnitude;
            if (far < .05f) return true;
            int n = Physics.CapsuleCastNonAlloc(low, low + Vector3.up * .4f, .2f, d / far, roomHits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (roomHits[i].distance > 0f && !RagdollPawn.ColliderOwner.ContainsKey(roomHits[i].collider) && !Pawn.PassesThrough(roomHits[i].collider))
                {
                    if (RouteCourse.Explain) roomSolid = roomHits[i].collider.name + "<" + (roomHits[i].collider.transform.parent != null ? roomHits[i].collider.transform.parent.name : "");
                    return false;
                }
            return true;
        }
        static string roomSolid = "";

        // Room for a dive from a place on: floor all the way, down a low step at the most, and nothing solid in it.
        bool RoomLane(Vector3 hips, Vector3 way, float len)
        {
            var feet = hips - Vector3.up * Pawn.standHeight;
            float y = feet.y;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / .5f));
            for (int i = 1; i <= n; i++)
            {
                var q = feet + way * (len * i / n);
                q.y = y;
                if (!RoomFloor(q, .35f, .55f, out float f) || f - y > .24f) return false;
                y = f;
            }
            var to = feet + way * len;
            to.y = y;
            return RoomOpen(feet, to, .5f);
        }

        // On foot a short way on: floor, and no more than a step to jump on (how far on that is, 0: none).
        bool RoomWalk(Vector3 hips, Vector3 way, float len, out float lip)
        {
            lip = 0f;
            var feet = hips - Vector3.up * Pawn.standHeight;
            float y = feet.y, top = feet.y;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / .4f));
            for (int i = 1; i <= n; i++)
            {
                float m = len * i / n;
                var q = feet + way * m;
                q.y = y;
                if (!RoomFloor(q, .54f, 1.4f, out float f)) { walkWhy = "floor " + m.ToString("0.0"); return false; }   // (a .6 m pile is no step)
                if (f - y > .23f && lip <= 0f) lip = m;
                y = f;
                top = Mathf.Max(top, f);
            }
            var from = feet;
            from.y = top;
            var to = feet + way * len;
            to.y = top;
            walkWhy = "solid";
            return RoomOpen(from, to, lip > 0f ? .3f : .64f);   // (.64: over the edge of a step that begins just beyond)
        }
        static string walkWhy = "";

        // ------------------------------------------------------------------ going somewhere

        static readonly float[] GoTurns = { 0f, 25f, 50f, -25f, 80f, -50f, -80f, 115f, -115f };
        double goNext;
        Vector3 goFor, goWay;
        float goLip, goHand = 1f;
        double goShut = -1;
        const float PushLong = .45f, PushFar = .22f;  // s of walking without coming that far on: against something
        double pushAt, pushSeen = -9, shunTill;
        int pushes;
        Vector3 pushFrom, shun;

        // Straight there, round what is in the way by the hand it has been going round by, up a step with a jump. False: no way on.
        // What the look ahead does not see (the rim of a ramp, a thin kerb: one pushed at it for 17 s) it feels: a jump over it
        // first, then not that way for a while.
        public bool RoomGo(RagdollPawn pawn, Vector3 to, bool sprint, ref PawnInput input)
        {
            roomFrame = Time.frameCount;
            var me = pawn.Hips.position;
            var d = Flat(to - me);
            float far = d.magnitude;
            input.jump = input.shove = input.grab = false;
            if (far < .15f) { input.move = Vector3.zero; input.sprint = false; goShut = -1; return true; }
            d /= far;
            // (in the air it holds to the way it leapt: a bot that turned aside over the edge of a step came down where it had been)
            if (T >= goNext && (pawn.Grounded || goWay == Vector3.zero) || pawn.Grounded && Vector3.Angle(d, goFor) > 25f)
            {
                goNext = T + .12;
                goFor = d;
                goWay = Vector3.zero;
                foreach (float turn in GoTurns)
                {
                    var w = Quaternion.AngleAxis(turn * goHand, Vector3.up) * d;
                    if (T < shunTill && Vector3.Angle(w, shun) < 40f) continue;
                    if (!RoomWalk(me, w, Mathf.Clamp(far, .3f, 1.5f), out float lip))
                    {
                        if (turn == 0f && RouteCourse.Explain) world.Line("room_turn")?.S("bot", Name).S("why", walkWhy).S("what", roomSolid).V("pos", me).V("way", d).End();
                        continue;
                    }
                    goWay = w;
                    goLip = lip;
                    if (turn < 0f) goHand = -goHand;
                    break;
                }
            }
            if (goWay == Vector3.zero)
            {
                if (goShut < 0) goShut = T;
                input.move = Vector3.zero;
                input.aim = d;
                input.sprint = false;
                return T - goShut < .6;
            }
            goShut = -1;
            input.move = goWay * Mathf.Clamp(far * 1.4f, .35f, 1f);
            input.aim = goWay;
            input.sprint = sprint && far > 1.6f && pawn.Stamina > .15f;
            // (up a step: from as far before it as its run carries it over; .78: its foot may begin right before the body)
            if (goLip > 0f && pawn.Grounded && goLip < Mathf.Clamp(Vector3.Dot(Flat(pawn.Hips.linearVelocity), goWay) * .3f, .78f, 1f)) input.jump = true;
            if (T - pushSeen > .3 || Flat(me - pushFrom).magnitude > PushFar || pawn.State != PawnState.Active) { pushFrom = me; pushAt = T; pushes = 0; }
            else if (T - pushAt > PushLong && pawn.Grounded)
            {
                pushAt = T;
                if (++pushes % 2 == 1) input.jump = true;
                else { shun = goWay; shunTill = T + 1.6; goNext = T; }
            }
            pushSeen = T;
            return true;
        }

        // ------------------------------------------------------------------ a jump-dive along it

        // As people cover a room: 6.5 times a minute in the records of 12-26 with nobody near them. A clear floor ahead, at a run,
        // the place it is going to well beyond.
        const float DashFar = 5.2f, DashLane = 4.7f;
        double dashAt = -9, dashNext;
        bool dashing;
        Vector3 dashWay;
        public int RoomDashes;
        public bool RoomDashing => dashing;
        public bool OwnDive => T - divedAt < 1.5;     // (down by a dive of its own, not by anybody's hand)

        public bool RoomDash(RagdollPawn pawn, Vector3 goal, ref PawnInput input)
        {
            if (dashing)
            {
                if (pawn.State != PawnState.Active || pawn.BeingHeld || T - dashAt > .8) { dashing = false; return false; }
                input = default;
                input.move = input.aim = dashWay;
                if (T - dashAt < dashLag) { input.sprint = true; input.jump = pawn.Grounded; return true; }
                dashing = false;
                if (pawn.Grounded) return false;      // (no jump came of it)
                input.shove = true;
                Dives++;
                ownDive = true;
                tapUp = true;
                divedAt = T;
                return true;
            }
            if (NoRoomFight || T < dashNext || !pawn.Grounded || pawn.State != PawnState.Active || pawn.Grabbing || pawn.BeingHeld || pawn.Diving
                || input.grab || input.jump || input.shove || input.move.magnitude < .9f || T - divedAt < 1.1 || pawn.Stamina < .3f) return false;
            var me = pawn.Hips.position;
            var way = Flat(goal - me);
            float far = way.magnitude;
            if (far < DashFar) return false;
            way /= far;
            if (Vector3.Angle(way, input.move) > 20f || Vector3.Dot(Flat(pawn.Hips.linearVelocity), way) < 2.2f) return false;
            dashNext = T + .2;
            if (!RoomLane(me, way, DashLane)) return false;
            foreach (var o in world.Bots)
            {
                // (not over a mate, nor over the bodies of the others: that one is a pounce's)
                if (o == this || o.Pawn == null || o.Pawn.Hips == null) continue;
                var q = Flat(o.Pawn.Hips.position - me);
                float on = Vector3.Dot(q, way);
                if (on > 0f && on < DashLane + .6f && (q - way * on).magnitude < .8f) return false;
            }
            double u = rng.NextDouble(), w = rng.NextDouble();
            dashNext = T + Math.Max(1.3, P.HopMean * 1.3 * (.45 + .55 * (u + w)));
            dashing = true;
            dashAt = T;
            dashWay = way;
            dashLag = .1 + .1 * rng.NextDouble();
            RoomDashes++;
            world.Line("room_dash")?.S("bot", Name).F("far", far, "0.#").End();
            input = default;
            input.move = input.aim = way;
            input.sprint = input.jump = true;
            return true;
        }
        double dashLag = .14;

        // ------------------------------------------------------------------ and what it does to the others there

        // True, and the input, when it has the body for this frame.
        public bool RoomFight(RagdollPawn pawn, in Ring r, ref PawnInput input)
        {
            if (NoRoomFight || NoPounce || pawn == null || pawn.Hips == null) return false;
            ring = r;
            roomFrame = Time.frameCount;
            world.WatchFloors(T);
            if (wsBudget < 3f) wsBudget = 3f;         // (nothing here holds up a race)
            if (pawn.State != PawnState.Active || pawn.BeingHeld)
            {
                if (wsAct != WsAct.None) WsEnd("down");
                evadeAt = evadeTill = -1;
                return false;
            }
            var me = pawn.Hips.position;
            foreach (var o in world.Bots)
                if (o != this && o.Team != Team && o.Pawn != null && o.Pawn.Hips != null && Flat(o.Pawn.Hips.position - me).sqrMagnitude < 2.6f * 2.6f) wsClose[o] = T;
            // (its last dive or throw: did it put that one down)
            if (wsHitOn != null && (T - wsHitAt > 1.6 || wsHitOn.Pawn == null)) wsHitOn = null;
            if (wsHitOn != null && wsHitOn.Pawn.State != PawnState.Active) { var v = wsHitOn; wsHitOn = null; WsLanded(v); wsToyOn = null; roomNext = T + .3; }
            if (!wsRevRolled && pawn.Grounded) WsRevengeRoll();
            if (wsAct != WsAct.None && !roomAct) WsEnd("room");
            roomAct = true;
            if (evadeJump) { evadeJump = false; if (pawn.Grounded) { input = default; input.jump = true; input.move = input.aim = Flat(pawn.Facing); Jumps++; return true; } }
            if (wsAct == WsAct.Pounce) return PounceStep(pawn, ref input);
            if (wsAct == WsAct.Hold) return RoomHold(pawn, ref input);
            if (!(wsAct == WsAct.Chase && wsGrab) && pawn.HoldingPawn(out var grip) && RoomCaught(pawn, grip, ref input)) return true;
            if (wsAct == WsAct.Chase && gripLeapt >= 0) return RoomChase(pawn, ref input);   // (in the air, at his head: .Grip.cs)
            if (Evade(pawn, ref input)) { input.jump = input.shove = input.grab = false; return true; }
            if (!pawn.Grounded || pawn.Diving) return false;
            if (RoomPounce(pawn, ref input)) return true;
            if (Taunt(pawn, ref input)) { input.move = Vector3.zero; input.jump = input.shove = input.grab = input.sprint = false; return true; }
            if (wsAct == WsAct.Chase) return RoomChase(pawn, ref input);
            if (!ring.Chases || T < roomNext || T < roomRest || pawn.Grabbing) return false;
            roomNext = T + .25 + .15 * rng.NextDouble();
            float like = Malice * Mathf.Clamp(MindSocial, .4f, 1.5f);
            if (rng.NextDouble() > ring.Keen * (.03 + .12 * like)) return false;
            var x = RoomPick(pawn);
            if (x == null || !world.Claim(this, x, T, T + 2.5)) return false;
            wsAct = WsAct.Chase;
            wsTarget = x;
            wsWhy = WsGrudge(x) > .3f ? "revenge" : "room";
            wsSince = T;
            wsUntil = T + 3.0 + 3.0 * rng.NextDouble();
            wsGrab = rng.NextDouble() < P.GrabLove * (.8f + .6f * HeadSkill);
            wsOver = false;
            gripHead = wsGrab && rng.NextDouble() < HeadSkill;
            gripLeapt = -1;
            wsHeldUp = -1;
            closeAt = T;
            RoomChases++;
            world.Line("room_chase")?.S("bot", Name).S("on", x.Name).S("why", wsWhy).B("grab", wsGrab).F("d", WsDist(x), "0.#").F("sta", pawn.Stamina, "0.##").End();
            return RoomChase(pawn, ref input);
        }

        bool InRing(SmartBot x) => Mathf.Abs(x.Pawn.Hips.position.y - Pawn.Hips.position.y) < 1.6f && Flat(x.Pawn.Hips.position - ring.Middle).magnitude < ring.Radius;

        // Whom: the nearest, but rather one it has something against, one that has hold of a mate, or one with his hands full.
        SmartBot RoomPick(RagdollPawn pawn)
        {
            SmartBot best = null;
            float least = ring.Reach;
            foreach (var x in world.Bots)
            {
                if (!Hittable(x) || !InRing(x)) continue;
                float cost = WsDist(x);
                if (cost > ring.Reach) continue;
                cost -= 2.5f * Mathf.Min(1.5f, WsGrudge(x)) + (MindVictim == x && T < MindVictimUntil ? 3f : 0f) + (x.Pawn.HoldingPawn(out _) ? 2.5f : x.Pawn.Grabbing ? 1f : 0f) + (x.Seat ? ring.Seats : 0f);
                if (cost >= least || Enough(x) || WsSpent(x)) continue;
                least = cost;
                best = x;
            }
            return best;
        }

        // One it fancies that a dive now, or with a jump first, would floor.
        bool RoomPounce(RagdollPawn pawn, ref PawnInput input)
        {
            if (T < preyNext || T < preyLook || pawn.Grabbing || pawn.Stamina < .12f * P.G(Gene.Wind) || T - divedAt < .9) return false;
            preyLook = T + .05;
            var me = pawn.Hips.position;
            SmartBot best = null;
            float least = float.MaxValue, soon = 0f, likely = 1f;
            bool leap = false;
            Vector3 way = Vector3.zero;
            foreach (var x in world.Bots)
            {
                if (!Hittable(x)) continue;
                var q = x.Pawn.Hips.position - me;
                float up = Mathf.Abs(q.y);
                q.y = 0f;
                float d = q.magnitude;
                if (d > (ring.Chases ? 6f : ring.Reach) || d < .45f || up > 1.6f || Vector3.Angle(q, pawn.Facing) > 110f || !InRing(x) || x != wsTarget && !Fancies(x)) continue;
                if (!At(pawn, x, out bool jump, out float when, out var to, out float chance)) continue;
                float cost = when - 2f * chance;
                if (cost < least) { least = cost; best = x; leap = jump; way = to; soon = when; likely = chance; }
            }
            if (best == null) return false;
            input = default;
            Throw(pawn, best, leap, way, soon, likely, "room", ref input);
            preyNext = T + (preyNext - T) / Mathf.Max(1f, ring.Keen);
            return true;
        }

        // At him: a dive as soon as one would do it (RoomPounce, before this), or hands on him.
        bool RoomChase(RagdollPawn pawn, ref PawnInput input)
        {
            var x = wsTarget;
            if (x == null || x.Pawn == null || x.Pawn.Hips == null) { RoomEnd("gone"); return false; }
            if (wsGrab && x.Pawn.BeingHeld && pawn.HoldingPawn(out _))
            {
                HoldOn(pawn, x);
                return RoomHold(pawn, ref input);
            }
            if (T > wsUntil || x.Pawn.State != PawnState.Active || x.Pawn.OuterFlying || x.Pawn.BeingHeld || !InRing(x)) { RoomEnd(T > wsUntil ? "time" : "over"); return false; }
            // (a bar, a post: not him. A bot held on to a capstan's bar for four seconds)
            if (pawn.Grabbing && !pawn.HoldingPawn(out _)) { RoomEnd("thing"); input.grab = false; return true; }
            world.Claim(this, x, T, T + 1.0);
            var me = pawn.Hips.position;
            var rel = Flat(x.Pawn.Hips.position - me);
            float d = rel.magnitude;
            if (TooTired(pawn, d)) wsGrab = false;
            if (wsGrab && HeadLeap(pawn, x, ref input)) return true;
            var lead = x.Pawn.Hips.position + Flat(x.Pawn.Hips.linearVelocity) * Mathf.Clamp(d / 6f, .05f, .4f);
            if (!RoomGo(pawn, lead, wsGrab ? HandsRun(pawn, x, rel.normalized, d) : d > 1.6f, ref input)) { RoomEnd("no_way"); return false; }
            Intent = wsWhy == "revenge" ? "복수하러 가기" : "상대에게 달려들기";
            if (wsGrab && d < 1.15f) { input.grab = true; input.jump = false; input.move = rel.normalized; input.aim = rel.normalized; }
            // (up against him already, with no run-up for a dive: hands on him then)
            if (d > .9f) closeAt = T;
            else if (T - closeAt > .35) wsGrab = !Winded(pawn);
            return true;
        }

        // Somebody in its hands that it did not go for (at the rope, at a bar: he got in between - a bot held one so for 17 s):
        // one of them is dragged off and thrown, now and then let go; one of its own is let go at once.
        bool RoomCaught(RagdollPawn pawn, Vector3 grip, ref PawnInput input)
        {
            SmartBot him = null;
            float near = .8f;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Pawn == null || o.Pawn.Hips == null || !o.Pawn.BeingHeld) continue;
                float d = (o.Pawn.Hips.position - grip).magnitude;
                if (d < near) { near = d; him = o; }
            }
            if (him == null) return false;
            if (T >= handsOff && him.Team != Team && Hittable(him) && rng.NextDouble() < .35 + .6 * Malice)
            {
                HoldOn(pawn, him);
                return RoomHold(pawn, ref input);
            }
            if (T >= handsOff) handsOff = T + .3 + .3 * rng.NextDouble();
            input.grab = false;
            return true;
        }

        void HoldOn(RagdollPawn pawn, SmartBot x)
        {
            wsAct = WsAct.Hold;
            wsTarget = x;
            if (string.IsNullOrEmpty(wsWhy)) wsWhy = "room";
            wsSince = T;
            outAt = flingAt = -1;
            outIs = false;
            GripBegins(pawn, x);
            RoomHolds++;
            world.Line("way_social_grab")?.S("bot", Name).S("on", x.Name).End();
        }

        // Dragged off, and thrown.
        bool RoomHold(RagdollPawn pawn, ref PawnInput input)
        {
            var x = wsTarget;
            input = default;
            if (x == null || x.Pawn == null || x.Pawn.Hips == null) { RoomEnd("gone"); return false; }
            if (flingAt < 0 && !pawn.HoldingPawn(out _)) { RoomEnd("let_go"); return false; }
            return GripHaul(pawn, x, ref input);
        }

        void RoomEnd(string why)
        {
            WsEnd(why);
            roomRest = T + (.6 + 2.0 * rng.NextDouble()) / Mathf.Max(.5f, ring.Keen * .6f);
        }
    }
}
