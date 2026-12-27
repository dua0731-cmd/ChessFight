using System;
using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // What a bot on prepared ways makes of the others' moves (12-24; dy: "as clever as people - harass each other, dive at
    // whoever jumps and floor him"). It has it in for one or another of those round it, for some seconds at a time, as its
    // nature, its mood and what that one did to it go; for that one it works out, twenty times a second, whether throwing
    // itself off now - from the floor, or with a jump first - would meet him: where he runs, lands or stands by then, how high
    // both are, and whether it hits him hard enough (a runner's back is not floored by one hardly faster). The moment it would,
    // and the floor beyond bears the slide, it goes. Whoever stands by a drop with it on the inner side is grabbed, walked to the
    // edge and thrown. And one that comes flying at it is jumped over or stepped aside from. -botNoPounce: none of it.
    public sealed partial class SmartBot
    {
        public static readonly bool NoPounce = Array.IndexOf(BotPlayConfig.Args, "-botNoPounce") >= 0;

        // A dive (RagdollPawn.Dive with Pawn Rush's numbers; the slide off the bots' own dives, 12-24): 3 m/s over its run along
        // it, 2.2 up off the floor or half a metre a second more than it had in the air, and 2.6 m of slide at the end.
        const float DiveAdds = 3f, DiveTop = 8f, DiveUp = 2.2f, DiveSoft = .55f, SlideFast = 5.2f, SlideFor = 6.5f;
        const float HitFast = 3.5f;                   // m/s it has to come at him with (the rule's 3 and some)
        const float ArmsOut = .5f, BodyBack = .3f;    // m the arms are before its hips, m of it still behind them
        const float BodyUnder = -.4f, BodyOver = .7f; // its hips over his at the most and the least for the bodies to meet

        struct Flight
        {
            public float S, H, Vy, Up, Top, Land;

            public Flight(float speed, float high, float vy)
            {
                S = speed; H = Mathf.Max(0f, high); Vy = vy;
                Up = Mathf.Max(0f, vy) / WayMap.GR;
                Top = H + (vy > 0f ? vy * vy / (2f * WayMap.GR) : 0f);
                float down = Mathf.Max(0f, -vy);
                Land = Up + (Mathf.Sqrt(down * down + 2f * WayMap.GF * Top) - down) / WayMap.GF;
            }

            // Where it is t seconds after the key: how far along, how high, how fast.
            public void At(float t, out float along, out float high, out float fast)
            {
                if (t <= Land)
                {
                    along = S * t;
                    fast = S;
                    float f = t - Up, down = Mathf.Max(0f, -Vy);
                    high = t <= Up ? H + Vy * t - .5f * WayMap.GR * t * t : Top - down * f - .5f * WayMap.GF * f * f;
                    return;
                }
                float u = Mathf.Min(1f, t - Land), part = S / SlideFor;
                along = S * Land + (SlideFast * u - .5f * SlideFast * u * u) * part;
                fast = SlideFast * (1f - u) * part;
                high = 0f;
            }

            public float Whole => S * Land + .5f * SlideFast * S / SlideFor;
        }

        // Another one as it is now, and where that takes it.
        struct Moving
        {
            public Vector3 P, V;
            public bool Air;
            public float Floor;                       // its hips' height once it is down (far below: nothing under it)
            public float Lead;                        // of its run that it is reckoned to keep up

            public Vector3 At(float t)
            {
                var p = P + new Vector3(V.x, 0f, V.z) * (t * Lead);
                if (!Air) return p;
                float up = Mathf.Max(0f, V.y) / WayMap.GR;
                float y = t <= up ? P.y + V.y * t - .5f * WayMap.GR * t * t
                    : P.y + (V.y > 0f ? V.y * V.y / (2f * WayMap.GR) : 0f) - Mathf.Max(0f, -V.y) * (t - up) - .5f * WayMap.GF * (t - up) * (t - up);
                p.y = Mathf.Max(y, Floor);
                return p;
            }
        }

        Moving Sees(SmartBot x)
        {
            var m = new Moving { P = x.Pawn.Hips.position, V = x.Pawn.Hips.linearVelocity, Air = !x.Pawn.Grounded, Floor = -999f, Lead = x.Pawn.Grounded ? P.G(Gene.Lead) : 1f };
            if (m.Air && FloorAt(m.P + Flat(m.V) * .3f, out var on)) m.Floor = on.y;
            return m;
        }

        RoutePilot Ways => wayPilot?.Prepared;

        // Throwing itself off now, `lag` seconds after a jump first or at once: does it meet him, when, which way, over how much floor?
        bool Meets(RagdollPawn pawn, in Moving him, float lag, out float when, out Vector3 way, out float whole)
        {
            when = whole = 0f;
            way = Vector3.zero;
            var me = pawn.Hips.position;
            var v = pawn.Hips.linearVelocity;
            float stands = me.y, arms = ArmsOut * P.G(Gene.Arms), least = HitFast * P.G(Gene.HitFast);
            bool air = !pawn.Grounded;
            if (air) { if (!FloorAt(me, out var on)) return false; stands = on.y; }
            for (float t = lag + .06f; t < lag + 1f; t += .04f)
            {
                var q = him.At(t) - me;
                float hisHigh = q.y + me.y - stands;
                q.y = 0f;
                float d = q.magnitude;
                if (d < .2f) return false;
                q /= d;
                float own = Mathf.Clamp(v.x * q.x + v.z * q.z, 0f, 3.7f);
                var f = lag > 0f ? new Flight(Mathf.Min(DiveTop, own + DiveAdds), WayMap.Kick * lag - .5f * WayMap.GR * lag * lag, WayMap.Kick - WayMap.GR * lag + DiveSoft)
                    : air ? new Flight(Mathf.Min(DiveTop, own + DiveAdds), me.y - stands, v.y + DiveSoft)
                    : new Flight(Mathf.Min(DiveTop, own + DiveAdds), 0f, DiveUp * Mathf.Lerp(.5f, 1f, own / 2.5f));
                f.At(t - lag, out float along, out float high, out float fast);
                along += own * lag;
                if (d > along + arms) continue;
                if (d < along - BodyBack) return false;   // (over him and past)
                if (high - hisHigh < BodyUnder || high - hisHigh > BodyOver) continue;
                if (fast - (him.V.x * q.x + him.V.z * q.z) < least) return false;
                when = t;
                way = q;
                whole = f.Whole + own * lag;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ whom it has it in for

        struct Wish { public double Till; public bool Go, Bold; }
        readonly Dictionary<SmartBot, Wish> wants = new Dictionary<SmartBot, Wish>();
        double preyNext, preyLook;
        float malice = -1f;
        public int Pounces, PounceLeaps, PounceNone, PounceLane, Edges, Evades, EvadeJumps, Taunts;

        // How much it likes flooring people, 0 - 1.
        float Malice
        {
            get
            {
                if (malice >= 0f) return malice;
                switch (P.Social)
                {
                    case "hunter": malice = .8f; break;
                    case "joker": malice = .7f; break;
                    case "returner": malice = .5f; break;
                    case "answerer": malice = .42f; break;
                    case "novice": malice = .2f; break;
                    case "bystander": malice = .08f; break;
                    default: malice = .28f; break;
                }
                if (P.Style == "troublemaker") malice += .2f;
                else if (P.Style == "careful") malice *= .75f;
                return malice = Mathf.Clamp01(malice);
            }
        }

        // Settled for some seconds at a time: nobody makes up his mind ten times a second.
        Wish Has(SmartBot x)
        {
            if (wants.TryGetValue(x, out var w) && T < w.Till) return w;
            float like = Malice * Mathf.Clamp(MindSocial, .4f, 1.5f), go = (.04f + .34f * like) * P.G(Gene.Go);
            if (wsRevOn == x || wsFeudOn == x || MindVictim == x && T < MindVictimUntil) go += .5f;
            if (Roomy) go *= ring.Keen;
            go += .25f * Mathf.Min(1.5f, WsGrudge(x)) * Mathf.Clamp01(P.Revenge + .3f);
            if (x.Pawn != null && x.Pawn.HoldingPawn(out _)) go += .35f;
            if (WsSpent(x) || Enough(x)) go = 0f;
            else if (world.Floors(x, T, 20.0) == 2) go *= .4f;
            w = new Wish { Go = rng.NextDouble() < go, Bold = rng.NextDouble() < (.2f + .75f * like) * P.G(Gene.Bold) };
            w.Till = T + (w.Go ? 2.5 + 1.5 * rng.NextDouble() : 1.5 + 2.0 * rng.NextDouble());
            wants[x] = w;
            return w;
        }

        // One in the way of a dive along its line: does it mind?
        public bool Dares(SmartBot x) { var w = Has(x); return w.Go || w.Bold; }
        public bool Wants(SmartBot x) => Has(x).Go;

        // The one to throw itself at now: the one it has it in for - or one who has just left the floor. He comes down where he
        // comes down and cannot get out of the way, and nobody who likes a fight lets that go by. (seen a tenth of a second after)
        const float Seen = .1f;
        bool Fancies(SmartBot x)
        {
            if (x == comboOn && T < comboTill) return !Enough(x);
            var w = Has(x);
            return w.Go || w.Bold && !x.Pawn.Grounded && x.Pawn.Hips.linearVelocity.y < WayMap.Kick - WayMap.GR * Seen && !Enough(x) && !WsSpent(x);
        }

        // He has been on the floor three times in the last twenty seconds.
        public bool Enough(SmartBot x) => world.Floors(x, T, 20.0) >= 3;

        bool Hittable(SmartBot x) => x != this && x.Team != Team && x.Pawn != null && x.Pawn.Hips != null && x.Pawn.State == PawnState.Active && !x.Pawn.OuterFlying;

        // In the air on a dive along its way: one of them it could have by throwing itself a little to the side.
        public bool InReach(Vector3 way, float most, out Vector3 at, out SmartBot who)
        {
            at = way;
            who = null;
            if (NoPounce || Ways == null || Pawn == null) return false;
            float first = float.MaxValue;
            foreach (var x in world.Bots)
            {
                if (!Hittable(x)) continue;
                var q = x.Pawn.Hips.position - Pawn.Hips.position;
                if (q.sqrMagnitude > 42f || Mathf.Abs(q.y) > 1.8f || Vector3.Angle(Flat(q), way) > most + 25f || !Fancies(x)) continue;
                if (!Meets(Pawn, Sees(x), 0f, out float when, out var to, out _) || when >= first || Vector3.Angle(to, way) > most) continue;
                first = when;
                at = to;
                who = x;
            }
            return who != null;
        }

        // (it threw itself at that one: did it get him - WsLanded)
        public void DoveAt(SmartBot x) { wsHitOn = x; wsHitAt = T; world.Claim(this, x, T, T + 1.5); }

        // ------------------------------------------------------------------ throwing itself at him

        bool psLeap;
        double psJumpAt, psDiveAt;
        Vector3 psWay;

        // One of those it has it in for can be had this moment, on its way or near it.
        bool Pounce(RagdollPawn pawn, ref PawnInput input)
        {
            if (NoPounce || Ways == null || T < preyNext || T < preyLook) return false;
            preyLook = T + .05;
            if (!pawn.Grounded || pawn.Grabbing || pawn.Stamina < .12f * P.G(Gene.Wind) || T - divedAt < 1.0 || wsBudget < 1f || Ways.Tied(T) != 0 || WsBrawled()) return false;
            var me = pawn.Hips.position;
            Ways.Track(pawn, T);
            bool ahead = Ways.Ahead(out var along);
            float wide = (45f + 75f * Malice) * P.G(Gene.Wide);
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
                if (d > 6.2f || d < .6f || up > 1.8f || Vector3.Angle(q, pawn.Facing) > 100f || !Fancies(x)) continue;
                if (ahead && Vector3.Angle(q, along) > wide) continue;
                if (!At(pawn, x, out bool jump, out float when, out var to, out float chance)) continue;
                // (the surest; with nothing to choose by, the soonest)
                float cost = when - 2f * chance;
                if (cost < least) { least = cost; best = x; leap = jump; way = to; soon = when; likely = chance; }
            }
            if (best == null) return false;
            Throw(pawn, best, leap, way, soon, likely, "pounce", ref input);
            return true;
        }

        // The least chance it throws itself at somebody for: a good one waits for his moment, a novice goes at anything.
        float Sure => (P.Skill == "good" ? .42f : P.Skill == "novice" ? .22f : .33f) * P.G(Gene.Sure);
        static readonly bool NoChance = Array.IndexOf(BotPlayConfig.Args, "-botNoChance") >= 0;

        // What its own dives have taught it of one like this: BotChance.
        float ChanceOf(RagdollPawn pawn, SmartBot x, bool leap, float when, Vector3 way)
        {
            var o = x.Pawn;
            var q = o.Hips.position - pawn.Hips.position;
            float up = q.y, d = Flat(q).magnitude;
            q = Flat(q).normalized;
            var his = Flat(o.Hips.linearVelocity);
            float al = Vector3.Dot(his, q);
            return BotChance.Of(leap, !o.Grounded, d, al, (his - q * al).magnitude, Vector3.Dot(Flat(pawn.Hips.linearVelocity), q), up, o.Hips.linearVelocity.y, when,
                Vector3.Angle(Flat(o.Facing), -q), Vector3.Angle(Flat(pawn.Facing), way));
        }

        // Would it get him by throwing itself off now, how likely, and does the floor bear it?
        bool At(RagdollPawn pawn, SmartBot x, out bool leap, out float when, out Vector3 way, out float chance)
        {
            leap = false;
            chance = 1f;
            var him = Sees(x);
            float whole, far = P.G(Gene.Flight), sure = NoChance ? 0f : Sure;
            bool can = Meets(pawn, him, 0f, out when, out way, out whole) && when <= .75f * far;
            if (sure < .02f)
            {
                if (!can)
                {
                    leap = true;
                    if (!Meets(pawn, him, JumpLag, out when, out way, out whole) || when > 1.25f * far) return false;
                }
            }
            else
            {
                chance = can ? ChanceOf(pawn, x, false, when, way) : 0f;
                if (Meets(pawn, him, JumpLag, out float later, out var over, out float most) && later <= 1.25f * far)
                {
                    float c = ChanceOf(pawn, x, true, later, over);
                    if (c > chance) { leap = true; chance = c; when = later; way = over; whole = most; }
                }
                if (chance < sure) return false;
            }
            if (!Roomy && ChessForbids(pawn, way)) return false;
            if (!(Roomy ? RoomLane(pawn.Hips.position, way, Mathf.Min(whole, when * 5f + .8f)) : Ways.Course.Lane(pawn.Hips.position, way, whole + .3f, T, 5.3f, .35f, .35f)) || !Alone(pawn.Hips.position, way, when * 6f, x)) { PounceLane++; return false; }
            return true;
        }

        float JumpLag => (P.Skill == "good" ? .1f : P.Skill == "novice" ? .22f : .14f) * P.G(Gene.LeapLag);

        // None of its own side before him in that lane.
        bool Alone(Vector3 from, Vector3 way, float len, SmartBot him)
        {
            foreach (var o in world.Bots)
            {
                if (o == this || o == him || o.Team != Team || o.Pawn == null || o.Pawn.Hips == null) continue;
                if (RoutePilot.RunsOver(from, way, len, false, o.Pawn)) return false;
            }
            return true;
        }

        void Throw(RagdollPawn pawn, SmartBot x, bool leap, Vector3 way, float when, float chance, string why, ref PawnInput input)
        {
            if (!world.Claim(this, x, T, T + 1.5)) { preyNext = T + .5; return; }
            float off = BotPersona.Gauss(rng, P.AimNoise * .35f);
            way = Quaternion.AngleAxis(off, Vector3.up) * way;
            Pounces++;
            if (leap) PounceLeaps++;
            wsBudget -= 1f;
            preyNext = T + Mathf.Lerp(10f, 3f, Malice) * P.G(Gene.Rest) * (.6 + .8 * rng.NextDouble());
            var o = x.Pawn;
            // (what it saw of him when it went: what a dive that lands is made of is found from these, Tools/BotBench/evolve.py)
            var q = Flat(o.Hips.position - pawn.Hips.position).normalized;
            var his = Flat(o.Hips.linearVelocity);
            world.Line("way_pounce")?.S("bot", Name).S("on", x.Name).S("why", why).B("leap", leap).B("air", !o.Grounded).F("d", WsDist(x), "0.##").F("v", o.HorizontalSpeed, "0.#")
                .F("when", when, "0.##").F("p", chance, "0.##").F("own", Vector3.Dot(Flat(pawn.Hips.linearVelocity), q), "0.##").F("al", Vector3.Dot(his, q), "0.##").F("ac", (his - q * Vector3.Dot(his, q)).magnitude, "0.##")
                .F("up", o.Hips.position.y - pawn.Hips.position.y, "0.##").F("vy", o.Hips.linearVelocity.y, "0.##").F("sees", Vector3.Angle(Flat(o.Facing), -q), "0").F("turn", Vector3.Angle(Flat(pawn.Facing), way), "0")
                .V("pos", pawn.Hips.position).End();
            wsTarget = x;
            wsWhy = why;
            wsSince = T;
            wsUntil = T + 1.5;
            wsAct = WsAct.Pounce;
            psLeap = leap;
            psWay = way;
            psJumpAt = T;
            psDiveAt = T + (leap ? JumpLag * (.8 + .4 * rng.NextDouble()) : 0.0);
            PounceStep(pawn, ref input);
        }

        bool PounceStep(RagdollPawn pawn, ref PawnInput input)
        {
            var x = wsTarget;
            Intent = "덮치기";
            input.move = input.aim = psWay;
            if (T < psDiveAt || psLeap && pawn.Grounded && T - psJumpAt < .16)
            {
                input.sprint = true;
                input.jump = pawn.Grounded;
                return true;
            }
            if (psLeap && pawn.Grounded) { WsEnd("no_jump"); return false; }
            if (psLeap)
            {
                // (he has moved on since: at where he will be now, or not at all if that is no use)
                if (!Hittable(x)) { WsEnd("gone"); return false; }
                if (Meets(pawn, Sees(x), 0f, out _, out var to, out _) && Vector3.Angle(to, psWay) < 40f) psWay = to;
                else if (rng.NextDouble() < .5) { WsEnd("missed"); return false; }
                input.move = input.aim = psWay;
            }
            input.shove = true;
            Dives++;
            ownDive = true;
            tapUp = true;
            divedAt = T;
            wsDives++;
            DoveAt(x);
            WsEnd("dived");
            return true;
        }

        // ------------------------------------------------------------------ over the edge with him

        const float EdgeNear = 1.7f;

        // Somebody near stands by a drop, and it is on the inner side of him: grabbed, walked out and thrown.
        bool WsEdge(RagdollPawn pawn)
        {
            if (NoPounce || Ways == null || Winded(pawn) || pawn.Stamina < .15f || wsBudget < 2f) return false;
            var me = pawn.Hips.position;
            foreach (var x in world.Bots)
            {
                if (!Hittable(x) || !x.Pawn.Grounded || x.Pawn.BeingHeld) continue;
                var q = x.Pawn.Hips.position - me;
                if (Mathf.Abs(q.y) > .5f) continue;
                q.y = 0f;
                float d = q.magnitude;
                if (d > 3.4f || d < .3f || x.Pawn.HorizontalSpeed > 2.6f || !Has(x).Go) continue;
                // (one that stands there, it goes round to the inner side of; one on his way only if it is there already)
                float most = x.Pawn.HorizontalSpeed < 1.2f && d < 2.6f ? 110f : 60f;
                bool still = Ways.Course.Under(x.Pawn.Hips.position, out var on) && Mathf.Abs(on.y - x.Pawn.Hips.position.y) < .35f;
                if (still && Ways.Course.BrinkAt(x.Pawn.Hips.position).At > EdgeNear || rng.NextDouble() > (.35 + .6 * Mathf.Max(Malice, P.GrabLove)) * P.G(Gene.Edge)) continue;
                var brink = Ways.Course.EdgeNow(x.Pawn.Hips.position, EdgeNear);
                if (brink.At > EdgeNear || Vector3.Angle(q, brink.Way) > most) continue;
                if (!world.Claim(this, x, T, T + 3.0)) continue;
                WsStart(x, "edge", 4f, "edge");
                wsGrab = wsThrow = wsOver = true;
                Edges++;
                return true;
            }
            return false;
        }

        // At him from the inner side of him, hands towards the drop. False: not there yet, and on its way round him.
        bool WsInside(SmartBot x, Vector3 me, float d, Vector3 dir, Vector3 face, ref PawnInput input)
        {
            if (T >= edgeNext || edgeOf != x) { edgeNext = T + .1; edgeOf = x; edgeIs = Ways.Course.EdgeNow(x.Pawn.Hips.position, EdgeNear + .5f); }
            var brink = edgeIs;
            if (brink.At > EdgeNear + .5f) return true;
            float slant = Vector3.Angle(dir, brink.Way);
            if (slant < 30f && (d > 1.15f || Vector3.Angle(face, brink.Way) < 40f)) return true;
            if (d > 2f) return true;
            var to = slant < 30f ? brink.Way : Flat(x.Pawn.Hips.position - brink.Way * 1.05f - me);
            input.move = input.aim = to.sqrMagnitude > .01f ? to.normalized : brink.Way;
            input.sprint = false;
            return false;
        }

        // A hold ends in a throw by the dive key, a push of FlingFor along what the hands point at; and a body that holds another cannot
        // turn. So the one that means to throw somebody off comes at him from the inner side, walks him out as he stands, and throws
        // while there is floor for the push under its own feet. (With the key and the hands let go of at once it was no throw at all:
        // of 14 thrown off by an edge 2 went down it, 12-25.)
        const double FlingFor = .22;
        const float FlingFar = .6f;                   // m that push takes the thrower itself
        Vector3 outRim, outWay;                       // the edge he is to go over: a point of it, and the way out
        double outAt = -1, outNext, flingAt = -1, backTill = -1;
        bool outIs, wsOver;                           // (wsOver: it is after him to throw him over an edge)
        SmartBot comboOn;                             // thrown just now, back up the floor: a dive after him, till comboTill
        double comboTill = -1;
        double edgeNext;
        SmartBot edgeOf;
        RouteCourse.Brink edgeIs;                     // the edge nearest to edgeOf, looked at every tenth of a second

        // The edge nearest to him, more or less where the hands point.
        bool OutOver(Vector3 him, Vector3 face)
        {
            float best = float.MaxValue;
            for (int k = 0; k < 5; k++)
            {
                float turn = (k + 1) / 2 * ((k & 1) == 0 ? 22.5f : -22.5f);
                var way = Quaternion.AngleAxis(turn, Vector3.up) * face;
                if (!Ways.Course.Rim(him, way, EdgeNear + .5f, out float at) || at + Mathf.Abs(turn) * .012f >= best) continue;
                best = at + Mathf.Abs(turn) * .012f;
                outRim = him + way * at;
                outWay = way;
            }
            return best < float.MaxValue;
        }

        // Holding him with a drop near: on towards it, and over it with him. False: no drop to throw him off.
        bool WsWalkOut(RagdollPawn pawn, SmartBot x, ref PawnInput input)
        {
            if (Ways == null) return false;
            var him = x.Pawn.Hips.position;
            var me = pawn.Hips.position;
            var face = Flat(pawn.Facing).normalized;
            if (outAt < 0) { outAt = T; outNext = T + .1; outIs = OutOver(him, face); }
            // (it moves, or he is over it already)
            else if (outIs && T >= outNext) { outNext = T + .1; if (Ways.Course.Rim(him, outWay, EdgeNear + .5f, out float now)) outRim = him + outWay * now; }
            if (!outIs) return false;
            float his = Vector3.Dot(outRim - him, outWay), own = Vector3.Dot(outRim - me, outWay), slant = Vector3.Angle(face, outWay);
            Intent = "가장자리로 끌고 가기";
            input.move = input.aim = outWay;
            input.grab = true;
            wsPull = outWay;
            bool flings = slant < 40f && own > FlingFar * Mathf.Cos(slant * Mathf.Deg2Rad) + .12f;
            if (flings ? his < .5f : his < .02f || own < .45f) { wsThrow = flings; wsHoldUntil = T; }
            else if (T >= wsHoldUntil) wsThrow = flings;
            return true;
        }

        // The end of a hold: thrown (true: still at it), or let go of.
        bool WsFling(RagdollPawn pawn, SmartBot x, ref PawnInput input)
        {
            if (wsThrow && flingAt < 0) { flingAt = T; wsThrows++; input.shove = true; }
            else if (!wsThrow || T - flingAt >= FlingFor || !pawn.Grabbing)
            {
                if (outIs && outAt >= 0) { backTill = T + .3; input.move = -outWay; }
                // (thrown clear on the open floor, he has not his feet under him yet: the dive after him)
                else if (wsThrow && Ways != null && rng.NextDouble() < .35 + .6 * Malice) { comboOn = x; comboTill = T + 1.3; preyNext = T + .24; }
                wsHitOn = x;
                wsHitAt = T;
                WsEnd(wsThrow ? "threw" : "released");
                return true;
            }
            input.grab = true;
            input.move = Vector3.zero;
            input.aim = Flat(pawn.Facing).normalized;
            Intent = "던지기";
            return true;
        }

        // Back from the edge that somebody has just gone over.
        bool WsBack(RagdollPawn pawn, ref PawnInput input)
        {
            if (backTill < 0) return false;
            if (T >= backTill || !pawn.Grounded) { backTill = -1; wayPilot.Rejoin(T, "thrown"); return false; }
            input.move = input.aim = -outWay;
            Intent = "가장자리에서 물러서기";
            return true;
        }

        // ------------------------------------------------------------------ out of the way of one

        readonly Dictionary<SmartBot, double> evadeSeen = new Dictionary<SmartBot, double>();
        double evadeAt = -1, evadeTill = -1;
        Vector3 evadeWay;
        bool evadeJump;
        SmartBot evadeFrom;

        bool Evade(RagdollPawn pawn, ref PawnInput input)
        {
            if (NoPounce || !Grounds) return false;
            if (T < evadeTill) { Intent = "다이빙 피하기"; input.move = input.aim = evadeWay; input.sprint = true; return true; }
            if (evadeTill > 0) { evadeTill = -1; wayPilot?.Rejoin(T, "evade"); }
            var me = pawn.Hips.position;
            var v = Flat(pawn.Hips.linearVelocity);
            if (evadeAt < 0)
            {
                foreach (var o in world.Bots)
                {
                    if (o == this || o.Pawn == null || o.Pawn.Hips == null || !o.Pawn.Diving) continue;
                    var q = Flat(me - o.Pawn.Hips.position);
                    var w = Flat(o.Pawn.Hips.linearVelocity);
                    if (q.sqrMagnitude > 25f || w.sqrMagnitude < 9f || Mathf.Abs(o.Pawn.Hips.position.y - me.y) > 1.5f) continue;
                    var rel = w - v;
                    float t = Vector3.Dot(q, rel) / Mathf.Max(1f, rel.sqrMagnitude);
                    if (t < .1f || t > .75f || (q - rel * t).sqrMagnitude > .64f * P.G(Gene.DodgeNear) * P.G(Gene.DodgeNear)) continue;
                    if (evadeSeen.TryGetValue(o, out double seen) && T - seen < 1.2) continue;
                    evadeSeen[o] = T;
                    bool minds = rng.NextDouble() <= Mathf.Min(.85f, P.Dodge * 1.7f * P.G(Gene.Dodge));
                    world.Line("way_incoming")?.S("bot", Name).S("on", o.Name).B("minds", minds).F("in", t, "0.##").F("by", (q - rel * t).magnitude, "0.##").F("up", o.Pawn.Hips.position.y - me.y, "0.##").F("fast", rel.magnitude, "0.#").F("own", v.magnitude, "0.#").B("floor", pawn.Grounded).End();
                    if (!minds) continue;
                    evadeAt = T + P.Reaction * (.4 + .4 * rng.NextDouble());
                    evadeFrom = o;
                    break;
                }
                return false;
            }
            if (T < evadeAt) return false;
            evadeAt = -1;
            var x = evadeFrom;
            if (x == null || x.Pawn == null || x.Pawn.Hips == null) return false;
            if (!x.Pawn.Diving || !pawn.Grounded || TiedNow != 0)
            {
                world.Line("way_noevade")?.S("bot", Name).S("on", x.Name).S("why", !x.Pawn.Diving ? "over" : !pawn.Grounded ? "air" : "tied" + TiedNow).F("d", WsDist(x), "0.##").End();
                return false;
            }
            Evades++;
            // (over it, also when it is higher than itself just now: it has come down by the time it is there. Of 2041 dives that came at a
            // bot, 12-25, 13 % of those jumped over floored it, 17 % of those stepped aside from, 24 % of the rest.)
            if (x.Pawn.Hips.position.y - me.y < 1.2f * P.G(Gene.DodgeHigh) && EdgeRoom(pawn)) { evadeJump = true; EvadeJumps++; world.Line("way_evade")?.S("bot", Name).S("on", x.Name).S("how", "jump").F("up", x.Pawn.Hips.position.y - me.y, "0.##").F("d", WsDist(x), "0.##").End(); return false; }
            // (it comes from above: aside, to the hand it is on already)
            var come = Flat(x.Pawn.Hips.linearVelocity).normalized;
            var side = Vector3.Cross(Vector3.up, come);
            if (Vector3.Dot(me - x.Pawn.Hips.position, side) < 0f) side = -side;
            if (!Roomy) Ways.Track(pawn, T);
            if (Roomy ? !RoomLane(me, side, 1.3f) : !Ways.ShortClear(me, side, 1.3f, T, .5)) { world.Line("way_noevade")?.S("bot", Name).S("on", x.Name).S("why", "no_room").End(); return false; }
            world.Line("way_evade")?.S("bot", Name).S("on", x.Name).S("how", "side").F("up", x.Pawn.Hips.position.y - me.y, "0.##").F("d", WsDist(x), "0.##").End();
            evadeWay = side;
            evadeTill = T + .3;
            Intent = "다이빙 피하기";
            input.move = input.aim = side;
            input.sprint = true;
            return true;
        }

        // On prepared ways and in the middle of something with somebody: thrown at him, holding him, or out of his way.
        // (for the bench: what it is about - PawnRushBotRunner.Turns.cs)
        public string About => wsAct != WsAct.None ? wsAct + " " + wsWhy : T < evadeTill ? "Evade" : wsToyOn != null ? "Toy" : Intent;

        public bool Acting => !Roomy && Ways != null && Pawn != null && (wsAct == WsAct.Pounce || wsAct == WsAct.Hold || wsAct == WsAct.Lurk || wsAct == WsAct.Chase && wsOver || T < evadeTill || T < backTill || T - divedAt < .3);

        // Somebody else has its body for this frame (the vault's coins and scales, a promotion pad): on from wherever that leaves it.
        public void Led() => Ways?.Led(T);

        // What it is at with somebody just now, for a camera (BotFilm): how much there is to see in it, and who the other one is.
        public float Doing(out RagdollPawn other, out string what)
        {
            other = null;
            what = Intent;
            if (Pawn == null || Pawn.Hips == null) return 0f;
            if (wsAct != WsAct.None && wsTarget != null && wsTarget.Pawn != null)
            {
                other = wsTarget.Pawn;
                float d = (other.Hips.position - Pawn.Hips.position).magnitude;
                return wsAct == WsAct.Pounce || wsAct == WsAct.Hold ? 3f : d < 5f ? 2f : 1f;
            }
            if (wsHitOn != null && wsHitOn.Pawn != null) { other = wsHitOn.Pawn; return 3f; }
            if (evadeFrom != null && evadeFrom.Pawn != null && (T < evadeTill || evadeJump)) { other = evadeFrom.Pawn; return 2f; }
            return tauntTill > 0 ? 2f : 0f;
        }

        // ------------------------------------------------------------------ and laughing at him

        double tauntTill = -1, tauntFor = -1;
        bool tauntSent;
        int tauntsLeft = 2;

        // Its dive put one down: now and then a moment's stop to make fun of him, where nobody is near enough to pay for it.
        bool Taunt(RagdollPawn pawn, ref PawnInput input)
        {
            if (tauntTill > 0)
            {
                bool near = Others(pawn, 2.2f);
                if (T < tauntTill && !near && pawn.Grounded && Grounds)
                {
                    Intent = "놀리기(감정표현)";
                    if (!tauntSent && pawn.HorizontalSpeed < .35f) { input.emote = 2; tauntSent = true; tauntTill = T + 1.5; Taunts++; world.TauntsLeft--; world.Line("way_taunt")?.S("bot", Name).End(); }
                    return true;
                }
                tauntTill = -1;
                wayPilot?.Rejoin(T, "taunt");
                return false;
            }
            if (NoPounce || !Grounds || LandedAt < 0 || LandedAt == tauntFor || T - LandedAt < .15 || !pawn.Grounded) return false;
            tauntFor = LandedAt;
            if (T - LandedAt > 2.0 || tauntsLeft <= 0 || world.TauntsLeft <= 0 || TiedNow != 0 || rng.NextDouble() > .05 + .4 * Malice || Others(pawn, 3f)) return false;
            if (!Roomy)
            {
                Ways.Track(pawn, T);
                if (!Ways.AtEase(T, true)) return false;
            }
            tauntsLeft--;
            tauntSent = false;
            tauntTill = T + 1.2;
            return true;
        }

        // Somebody of the other side on his feet within so many metres.
        bool Others(RagdollPawn pawn, float near)
        {
            foreach (var o in world.Bots)
                if (Hittable(o) && (o.Pawn.Hips.position - pawn.Hips.position).sqrMagnitude < near * near) return true;
            return false;
        }

        bool EdgeRoom(RagdollPawn pawn) => Roomy || Ways.Course.BrinkAt(pawn.Hips.position + Flat(pawn.Hips.linearVelocity) * .7f).At > 1f;

        void PreySummary(BotPlayLog line)
        {
            var r = wayPilot != null ? wayPilot.PreparedOf : null;
            if (r == null) return;
            line.I("pounces", Pounces).I("pounce_leaps", PounceLeaps).I("pounce_lane", PounceLane).I("edges", Edges).I("evades", Evades).I("evade_jumps", EvadeJumps).I("taunts", Taunts).I("lurks", Lurks).I("lurk_meets", LurkMeets)
                .I("rhops", r.Hops).I("rhops_floor", r.HopsFloor).I("rhops_short", r.HopShort).I("rhops_lane", r.HopLane).I("rhops_crowd", r.HopCrowd).I("rhops_off", r.HopOff).I("rhops_aimed", r.HopAims);
        }
    }
}
