using System;
using ChessFight.RagdollLab;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using Do = ChessFight.BotPlay.RouteBook.Do;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // Over open floor nobody who knows the game runs. A jump with a dive right after it is 6.3 m on 1.2 s later, up and at a run
    // again, where a sprint makes 4.2, and it takes half the breath of one (off the bots' own dives, 12-24: the dive .1 s after
    // the jump 5.8 m in its first second, .2 s 5.4, .3 s 4.9; from the floor 4.0 m in .8 s). The pieces have that only where the
    // one person recorded there did it: 2.9 dives a bot a minute against people's 8 to 12. So wherever its way goes on - over
    // floor, stairs, a gap or a hurdle the person jumped - a bot looks where such a flight would take it (RouteCourse.Flies) and
    // throws itself on, as often as somebody of its skill would (BotPersona.HopMean); up again it goes on at the look it came down
    // by. The same out of a jump of the piece that has room behind it. -botRouteNoHops: never.
    public sealed partial class RoutePilot
    {
        public static readonly bool NoHops = Array.IndexOf(BotPlayConfig.Args, "-botRouteNoHops") >= 0;

        float HopFrom = 2.1f;                         // m/s it has to be going at for one
        const float JumpFar = .97f, FloorFar = .69f;  // metres of the whole of it on the level, for each m/s of the dive's own speed (its run's and 3)
        const float HopBoost = 3f, HopFast = 8f, HopLift = 2.8f, HopSoften = .55f;   // (RagdollPawn.Dive, the course's own physics)
        // (at whatever speed it left the floor, but for the slowest: reckoned with 3.2 at the least, a bot at 2.3 threw itself at the far
        // side of a gap and came down a metre before it, 13 of 15 falls out of these - 1600 of them measured on the level, 12-25)
        const float HopSlow = 2.2f;
        const float HopTakes = .15f, HopSide = .55f;
        float HopBreath = .14f, HopTurn = .6f;
        float HopOnto = 1.3f, HopLeft = 1.2f;         // m from where it comes down to its way; m of it that have to be left there
        const double HopLook = .1;
        float hopMean, hopLagOf;                      // its own: s from one to the next, s from the jump to the dive
        // The breath it wants for one. The game asks for none: with an empty bar a dive goes just as far and takes nothing (people
        // begin one in six of theirs so). Somebody good knows that and spends his breath on running; the others spare theirs. (All bots
        // did till 12-25, and ran themselves out of it: 2 to 4 of these a minute, where the quickest people do 25.)
        float hopNeeds;
        bool Winded => hopNeeds > 0f && (exhausted || breath < hopNeeds);
        bool bounding, hopDove, rejoin;                // (rejoin: somebody else had the body, its piece has to be found again)
        bool hopMust;                                 // away from where it is, whoever is in the way (RoutePilot.Cross.cs)
        double boundAt, hopDiveAt = -1, boundNext = -1, hopOutLook;
        float hopLag, hopLen;
        Vector3 hopWay, hopFrom;
        public int Hops, HopsFloor, HopsOut, HopShort, HopLane, HopCrowd, HopOff, HopAims;

        void HopsOf(BotPersona p)
        {
            hopMean = (p.HopMean > 0f ? p.HopMean : 1.7f) * p.G(Gene.HopMean);
            HopFrom *= p.G(Gene.HopFrom);
            HopBreath *= p.G(Gene.HopBreath);
            HopTurn = Mathf.Min(.98f, HopTurn * p.G(Gene.HopTurn));
            HopOnto *= p.G(Gene.HopOnto);
            HopLeft *= p.G(Gene.HopOnto);
            float own = (float)rng.NextDouble();
            sprintUse = Mathf.Clamp01(p.SprintUse <= 0f ? 1f : p.SprintUse);
            hopNeeds = p.Skill == "good" ? 0f : p.Skill == "novice" ? HopBreath * 2f : HopBreath;
            spareAt = p.Skill == "good" ? .1f : p.Skill == "novice" ? 0f : .16f;
            spareTill = p.Skill == "good" ? .38f : p.Skill == "novice" ? 0f : .5f;
            // (the sooner after the jump the more of its rise the dive keeps: the quickest people throw themselves on some .07 s after they
            // have left the floor, rise .6 m from there and come down 1.2 m further on. Bots did at .13 s, rose .36 m, 12-25)
            hopLagOf = p.Skill == "good" ? .03f + .04f * own : p.Skill == "novice" ? .2f + .15f * own : .09f + .09f * own;
        }

        void HopReset() { bounding = hopDove = hopOpen = false; }

        // Where nothing asks for its speed somebody holds the sprint key only now and then: in spells of 2 to 6 s, each one on with
        // its level's SprintUse (somebody good: always). Never before a leap or a wall, on a part that moves, or on a piece that has its time.
        const int IdlyBefore = 40;                    // looks before its piece's next leap from which it runs as fast as it can
        float sprintUse = 1f;
        bool idly, spellOff;
        double spellTill;

        void Spell(double T)
        {
            if (T >= spellTill)
            {
                spellTill = T + 2.0 + 4.0 * rng.NextDouble();
                spellOff = rng.NextDouble() >= sprintUse;
            }
            idly = spellOff && clip != null && ground && !leaping && !bounding && !hanging && !Engaged && course.Plain(clip) && clip.R[row].Kind == On.Ground
                && (act >= clip.Acts.Length || clip.Acts[act].Row - row > IdlyBefore);
        }

        // Along the piece: is it time for one, and is there the room?
        bool HopNow(ref PawnInput input, double T, ref bool dived, ref bool jumped)
        {
            if (!HopReady(T, out float v)) return false;
            boundNext = T + HopLook;
            return HopAlong(ref input, v, false, T, ref dived, ref jumped) || HopOpen(ref input, v, T, ref dived, ref jumped) || HopAlong(ref input, v, true, T, ref dived, ref jumped);
        }

        // One of the two along its way: out of a jump, or from the floor (two metres shorter).
        bool HopAlong(ref PawnInput input, float v, bool floor, double T, ref bool dived, ref bool jumped)
        {
            float far = (v + HopBoost) * (floor ? FloorFar : JumpFar);
            if (!Aim(far, T, out var to)) { HopShort++; NoHop(T, "short: " + hopWhy); return false; }
            if (!HopLine(to, out var way, out float along)) { HopShort++; NoHop(T, "turning"); return false; }
            if (!HopFlies(way, along, floor, T, true, out var end, out float secs, out bool crossed)) return false;
            if (!Comes(end, crossed, T + secs)) { HopShort++; NoHop(T, hopWhy); return false; }
            if (!HopFree(way, Flat(end - hips).magnitude, !floor, T)) { HopCrowd++; NoHop(T, "somebody"); return false; }
            HopGo(ref input, way, end, floor, T, ref dived, ref jumped);
            return true;
        }

        // On the straight way to a place of the floor `d` metres off.
        bool HopTo(ref PawnInput input, Vector3 to, float d, double T, ref bool dived, ref bool jumped)
        {
            if (d < HopLeast || !HopReady(T, out float v)) return false;
            boundNext = T + HopLook;
            return HopStraight(ref input, to, d, v, T, ref dived, ref jumped);
        }

        const float HopLeast = 4.5f;                  // m off a place has to be for one that way

        // On the way to a look of its piece - its start, or one further on that it walks straight to: over that and on along what comes
        // after it, or as far as that.
        bool HopOver(ref PawnInput input, int from, double T, ref bool dived, ref bool jumped)
        {
            if (clip.R[from].Kind != On.Ground || !HopReady(T, out float v)) return false;
            boundNext = T + HopLook;
            int was = row, wasAct = act;
            row = from;
            act = ActAfter(from);
            if (HopAlong(ref input, v, false, T, ref dived, ref jumped) || HopAlong(ref input, v, true, T, ref dived, ref jumped))
            {
                if (!going)
                {
                    going = true;
                    wentAt = T;
                    wentRow = row;
                    if (course.GoesUp(clip)) course.Gone(clip, t0, this);
                }
                rowSince = T;
                slipped = 0;
                stroll = -1;
                return true;
            }
            row = was;
            act = wasAct;
            var to = course.Place(clip, from, T);
            float d = Flat(to - hips).magnitude;
            return d >= HopLeast && HopStraight(ref input, to, d, v, T, ref dived, ref jumped);
        }

        bool HopStraight(ref PawnInput input, Vector3 to, float d, float v, double T, ref bool dived, ref bool jumped)
        {
            bool floor = d < (v + HopBoost) * JumpFar + .8f;
            if (d < (v + HopBoost) * FloorFar + .8f) return false;
            if (!HopLine(to, out var way, out float along)) { HopShort++; return false; }
            if (!HopFlies(way, along, floor, T, false, out var end, out _, out _)) return false;
            float len = Flat(end - hips).magnitude;
            if (len > d - .4f || Mathf.Abs(end.y - to.y) > 1.6f) { HopShort++; return false; }
            if (!HopFree(way, len, !floor, T)) { HopCrowd++; return false; }
            HopGo(ref input, way, end, floor, T, ref dived, ref jumped);
            return true;
        }

        // Out of a jump of the piece, up in the air: on with a dive where there is the room behind it.
        bool HopOut(ref PawnInput input, in RouteBook.Act a, double T, ref bool dived)
        {
            if (NoHops || a.What != Do.Jump && a.What != Do.Off || a.Climbs || a.Hung || ride != null || ground || T < hopOutLook || T - leapAt < hopLagOf || T < boundNext - .4
                || Winded || !RouteCourse.Room() || !course.Flown(clip, leapAct)) return false;
            hopOutLook = T + .06;
            float v = Mathf.Min(3.7f, Flat(vel).magnitude);
            if (v < 1.5f || !Aim((v + HopBoost) * .8f, T, out var to) || !HopLine(to, out var way, out float along)) return false;
            if (!course.Flies(hips, way, Mathf.Min(HopFast, along + HopBoost), vel.y + HopSoften, T, HopSide, true, out var end, out float secs, out bool crossed)) return false;
            if (!Comes(end, crossed, T + secs) || !HopFree(way, Flat(end - hips).magnitude, false, T)) return false;
            leaping = false;
            HopsOut++;
            HopStart("out", way, end, 1.0, T);
            HopDive(ref input, T, ref dived);
            return true;
        }

        bool HopReady(double T, out float v)
        {
            v = 0f;
            if (NoHops) return false;
            if (boundNext < 0) boundNext = T + (skill == "good" ? .05 : .2 + hopMean * rng.NextDouble());
            if (T < boundNext || !ground || Winded || clip != null && clip.R[row].Kind != On.Ground || !RouteCourse.Room())
            {
                if (RouteCourse.Explain) Kept(!ground ? "air" : Winded ? exhausted ? "exhausted" : "breath" : clip != null && clip.R[row].Kind != On.Ground ? "ride" : T < boundNext ? T < keptTill ? keptBy : "not yet" : "busy", T);
                return false;
            }
            v = Mathf.Min(3.7f, Flat(vel).magnitude);
            // (a dive goes as far as it was fast: somebody good gets up to his run first, half a second of it, and is the quicker for it)
            float from = hopNeeds <= 0f && T - stoodAt < HopRun ? Mathf.Max(HopFrom, exhausted || sparing && Spares() ? 2.3f : 2.9f) : HopFrom;
            if (v < from && RouteCourse.Explain) Kept("slow", T);
            return v >= from;
        }

        const double HopRun = .8;                     // s after it is up that it goes on getting faster for

        // Straight at a place: which way, and how much of its speed goes there.
        bool HopLine(Vector3 to, out Vector3 way, out float along)
        {
            way = Flat(to - hips);
            along = 0f;
            if (way.sqrMagnitude < 1f) return false;
            way.Normalize();
            var own = Flat(vel);
            along = Mathf.Min(3.7f, Vector3.Dot(own, way));
            return along >= own.magnitude * HopTurn;
        }

        bool HopFlies(Vector3 way, float along, bool floor, double T, bool gaps, out Vector3 end, out float secs, out bool crossed)
        {
            float v = Mathf.Min(HopFast, along + HopBoost), lag = hopLagOf;
            bool yes;
            if (floor) yes = course.Flies(hips, way, v, HopLift * Mathf.Lerp(.5f, 1f, along / 2.5f), T, HopSide, gaps, out end, out secs, out crossed);
            else
            {
                // (up first, at its run)
                float rise = WayMap.Kick * lag - .5f * WayMap.GR * lag * lag, speed = Mathf.Max(along, HopSlow);
                yes = course.Flies(hips + way * (speed * lag) + Vector3.up * rise, way, Mathf.Min(HopFast, speed + HopBoost), WayMap.Kick - WayMap.GR * lag + HopSoften, T + lag, HopSide, gaps, out end, out secs, out crossed);
                secs += lag;
            }
            if (!yes) { HopLane++; NoHop(T, (floor ? "floor " : "jump ") + course.LaneWhy); }
            return yes;
        }

        void HopStart(string how, Vector3 way, Vector3 end, double least, double T)
        {
            float len = Flat(end - hips).magnitude;
            Hops++;
            world.Line("route_hop")?.S("bot", name).S("how", how).F("len", len, "0.##").F("v", Flat(vel).magnitude, "0.##").F("along", Vector3.Dot(vel, way), "0.##").F("brink", course.BrinkAt(end).At, "0.##").F("rise", end.y - hips.y, "0.##")
                .V("pos", hips - course.Origin).V("end", end - course.Origin).End();
            bounding = true;
            hopDove = hopMust = false;
            hopWay = way;
            hopLen = len;
            hopFrom = hips;
            boundAt = T;
            double u = rng.NextDouble(), w = rng.NextDouble();
            boundNext = T + (hopNeeds <= 0f ? .9 : Math.Max(least, hopMean * (.45 + .55 * (u + w))));
        }

        void HopGo(ref PawnInput input, Vector3 way, Vector3 end, bool floor, double T, ref bool dived, ref bool jumped, string how = null)
        {
            HopStart(how ?? (floor ? "floor" : "jump"), way, end, floor ? 1.0 : 1.3, T);
            hopLag = Mathf.Max(.02f, hopLagOf + .04f * (float)(rng.NextDouble() - .5));
            if (floor) { HopsFloor++; HopDive(ref input, T, ref dived); }
            else { input.jump = true; jumped = true; Move(ref input, way * 3.6f, true); Intent = "점프 다이빙으로 달리기"; }
        }

        // (-botRouteWhy: what keeps it on its feet)
        string hopWhy = "";
        double noHopAt;

        void NoHop(double T, string why)
        {
            if (!RouteCourse.Explain) return;
            keptTill = T + HopLook + .02;
            Kept(keptBy = why, T);
            if (T < noHopAt) return;
            noHopAt = T + .5;
            world.Line("route_nohop")?.S("bot", name).S("why", why).I("piece", clip != null ? clip.Index : -1).I("row", row).I("legs", legs.Count).V("pos", hips - course.Origin).End();
        }

        void HopDive(ref PawnInput input, double T, ref bool dived)
        {
            input.move = input.aim = hopWay;
            input.shove = true;
            input.sprint = false;
            dived = true;
            if (!hopDove) { Dives++; hopDiveAt = T; }
            hopDove = true;
            Intent = "점프 다이빙으로 달리기";
        }

        // Under way (true), or down again and on along the piece (false).
        bool Hopping(ref PawnInput input, double T, double gap, ref bool dived, ref bool jumped)
        {
            double since = T - boundAt;
            if (hopDove)
            {
                // (thrown, it is limp till it is up again and nobody asks here; still asked: it did not take - again)
                if (gap < .12 && T - hopDiveAt < .3) { HopDive(ref input, T, ref dived); return true; }
                HopDown(T);
                return false;
            }
            if (ground && since > .3) { HopDown(T); return false; }   // (no dive came of it, or the jump did not take)
            Intent = "점프 다이빙으로 달리기";
            Move(ref input, hopWay * 3.6f, true);
            if (ground && since < .12) { input.jump = true; jumped = true; }
            else if (!ground && since >= hopLag && since < .5)
            {
                // (somebody of the other side just beside the line: at him)
                var self = Me;
                if (self != null && self.InReach(hopWay, 32f, out var at, out var who)
                    && course.Flies(hips, at, Mathf.Min(HopFast, Mathf.Max(0f, Vector3.Dot(vel, at)) + HopBoost), vel.y + HopSoften, T, .4f, false, out _, out _, out _))
                {
                    hopWay = at;
                    HopAims++;
                    world.Line("route_hopaim")?.S("bot", name).S("on", who.Name).End();
                    self.DoveAt(who);
                    HopDive(ref input, T, ref dived);
                }
                else if (hopMust || HopFree(hopWay, hopLen - .4f, false, T)) HopDive(ref input, T, ref dived);
            }
            return true;
        }

        // Nobody of its own side in the lane, nobody lying there, and none of the others for one who does not care to run into them.
        bool HopFree(Vector3 way, float len, bool jump, double T)
        {
            var self = Me;
            foreach (var b in world.Bots)
            {
                if (b == self || b.Pawn == null || b.Pawn.Hips == null) continue;
                if (self != null && b.Team != self.Team && b.Pawn.State == PawnState.Active && self.Dares(b)) continue;
                if (RunsOver(hips, way, len, jump, b.Pawn)) return false;
            }
            return true;
        }

        // A dive of so many metres that way (jump: out of one yet to come): does it catch up with that one, who goes on as he goes? It
        // is twice as fast as a run, so whoever runs two metres before it is had from behind long before the end - looked at for where
        // both are at the end only, a bot floored one of its own side in every second match of its own (12-25: 196 of 7329 dives).
        public static bool RunsOver(Vector3 from, Vector3 way, float len, bool jump, RagdollPawn o)
        {
            var q = o.Hips.position - from;
            if (Mathf.Abs(q.y) > 1.5f || q.sqrMagnitude > 100f) return false;
            q.y = 0f;
            var v = Flat(o.Hips.linearVelocity);
            bool limp = o.State != PawnState.Active;
            for (float t = 0f; t < 1.3f; t += .125f)
            {
                var at = q + v * (limp ? Mathf.Min(t, .35f) : t);
                float on = Vector3.Dot(at, way), gap = on - Mathf.Min(len, jump ? 3.4f * Mathf.Min(t, .2f) + 6.2f * Mathf.Max(0f, t - .2f) : 6.2f * t);
                if (on >= 0f && gap > -.5f && gap < .7f && (at - way * on).sqrMagnitude < .56f) return true;
            }
            return false;
        }

        // The place about `far` metres off that its way goes through, past the leaps a flight can take it over.
        bool Aim(float far, double T, out Vector3 to)
        {
            to = hips;
            var c = clip;
            int r = row, a = act, leg = 0;
            float sum = 0f;
            var last = hips;
            bool any = false;
            for (int guard = 0; guard < 40; guard++)
            {
                int stop = a < c.Acts.Length ? c.Acts[a].Row : c.R.Length - 1;
                for (; r <= stop; r += 2)
                {
                    if (!c.R[r].Stands) continue;
                    if (c.R[r].Kind != On.Ground) { hopWhy = "ride"; return any; }
                    var p = course.Origin + c.R[r].P;
                    sum += Flat(p - last).magnitude;
                    last = p;
                    any = true;
                    to = p;
                    if (Flat(p - hips).magnitude >= far) return true;
                    if (sum > far * 1.8f) return Flat(p - hips).magnitude > far * .7f;
                }
                if (a < c.Acts.Length)
                {
                    if (!course.Flown(c, a)) { hopWhy = c.Acts[a].Climbs ? "climb" : "leap"; return any && Flat(to - hips).magnitude > far * .75f; }
                    r = c.Acts[a].Land;
                    while (a < c.Acts.Length && c.Acts[a].Row < r) a++;
                    continue;
                }
                if (c.Goal) { to = last + Way(c, c.R.Length - 1) * Mathf.Max(0f, far - Flat(last - hips).magnitude); return true; }
                if (!HopsInto(c, leg))
                {
                    hopWhy = leg >= legs.Count ? "no more" : "timed";
                    return any && Flat(to - hips).magnitude > far * .75f;
                }
                c = legs[leg++].C;
                r = a = 0;
            }
            return any;
        }

        // Where it will lie is on its way: near a look of it, past a leap if there was a gap, with the run-up left for what comes
        // next - and, along a piece with its time, still clear that much sooner.
        bool Comes(Vector3 end, bool crossed, double then)
        {
            var c = clip;
            int r = row, a = act, leg = -1, leaps = leaping ? 1 : 0, best = -1, bestLeg = -1, over = 0;   // (leaping: over that one already)
            float least = HopOnto, sum = 0f, reach = Flat(end - hips).magnitude + 2.5f;
            var last = hips;
            var by = clip;
            for (int guard = 0; guard < 40; guard++)
            {
                int stop = a < c.Acts.Length ? c.Acts[a].Row : c.R.Length - 1;
                for (; r <= stop; r++)
                {
                    if (!c.R[r].Stands || c.R[r].Kind != On.Ground) continue;
                    var p = course.Origin + c.R[r].P;
                    sum += Flat(p - last).magnitude;
                    last = p;
                    var q = p - end;
                    float d = Flat(q).magnitude + Mathf.Max(0f, Mathf.Abs(q.y) - .35f) * 3f;
                    if (d < least - .01f) { least = d; best = r; bestLeg = leg; by = c; over = leaps; }
                }
                if (sum > reach * 1.5f) break;
                if (a < c.Acts.Length)
                {
                    if (!course.Flown(c, a)) break;
                    if (!course.Needless(c, a)) leaps++;
                    r = c.Acts[a].Land;
                    while (a < c.Acts.Length && c.Acts[a].Row < r) a++;
                    continue;
                }
                if (c.Goal && Flat(end - last).magnitude < 7f && Vector3.Dot(end - last, Way(c, c.R.Length - 1)) > -.3f) return true;
                if (!HopsInto(c, leg + 1)) break;
                c = legs[++leg].C;
                r = a = 0;
            }
            if (best < 0) { hopWhy = "off its way"; return false; }
            if (crossed && over == 0) { hopWhy = "gap"; return false; }
            if (!course.Plain(by) && !course.Still(by, best, then - best * Step, 100)) { hopWhy = "its time"; return false; }
            // what comes after it
            c = by;
            a = 0;
            while (a < c.Acts.Length && c.Acts[a].Row < best) a++;
            leg = bestLeg;
            r = best;
            sum = 0f;
            for (int guard = 0; guard < 12 && sum < 6f; guard++)
            {
                while (a < c.Acts.Length && course.Needless(c, a)) a++;
                int stop = a < c.Acts.Length ? c.Acts[a].Row : c.R.Length - 1;
                sum += Flat(c.R[stop].P - c.R[r].P).magnitude;
                if (a < c.Acts.Length) { hopWhy = "run-up " + c.Acts[a].What; return After(c, c.Acts[a], sum); }
                if (c.Goal) return true;
                hopWhy = "piece's end";
                if (!HopsInto(c, leg + 1)) return sum > HopLeft;
                c = legs[++leg].C;
                r = a = 0;
            }
            return true;
        }

        // Can a flight take it past the end of that piece into the next one? One that has its time as well, where it comes down on it at
        // a moment at which it goes (Comes): then it is that much further along - but not past that one too.
        bool HopsInto(Clip c, int leg) => leg < legs.Count && legs[leg].From == 0
            && (course.AnyTime(c, legs[leg].C) || (c == clip || course.Plain(c)) && !course.Plain(legs[leg].C) && !course.GoesUp(legs[leg].C));

        // Is `left` metres after it comes down enough for that one? A wall wants its breath, too: seconds of rest at its foot
        // are worth more than what a dive gains.
        bool After(Clip c, in RouteBook.Act a, float left)
        {
            if (a.Climbs)
            {
                float then = breath - HopTakes + Mathf.Max(0f, left / 2.5f - .8f) * .25f;
                return left >= 1f && then >= Mathf.Min(.85f, a.Breath + .05f);
            }
            if (a.What == Do.Off) return left >= .5f;
            if (a.What != Do.Jump || a.Land >= c.R.Length) return left >= 1f;
            // (a gap: the speed it takes, off the run the person had - and the breath for that run, half a second of it)
            if (Pace(c, a.Row) > 2.9f)
            {
                float then = Mathf.Max(0f, breath - .075f) + Mathf.Max(0f, left / 2.5f - .3f) * .25f;
                if (then < (exhausted || breath < .08f ? .33f : .08f)) return false;
            }
            return left >= Mathf.Clamp(RouteCourse.RunNeed(Mathf.Min(3.6f, Pace(c, a.Row))) + .3f, 1f, 2.4f);
        }

        // Up again: on at the look nearest to where it is, of this piece or one it was going to go on by.
        void HopDown(double T)
        {
            bool flew = hopDove;
            HopReset();
            boundNext = Math.Max(boundNext, T + .1);
            rowWas = -1;
            rowSince = T;
            asideSince = -1;
            slipped = 0;
            if (flew) world.Line("route_hop")?.S("bot", name).F("far", Flat(hips - hopFrom).magnitude, "0.##").F("of", hopLen, "0.##").F("secs", (float)(T - boundAt), "0.##").I("piece", clip != null ? clip.Index : -1).I("row", row).V("pos", hips - course.Origin).End();
            if (clip == null || !going) return;
            if (stroll >= 0) { strollLeft = float.MaxValue; strollAt = T; return; }
            if (!Refind(T, row, 1.6f, hopLen + 3f) && !WalkAlong(T, row)) { HopOff++; Drop("aside"); }
        }

        // The look nearest to it of its piece from `from` on and of those after it (timed: of one that has its time as well).
        bool Nearest(int from, float most, float reach, bool timed, out int best, out int bestLeg)
        {
            best = bestLeg = -1;
            int leg = -1, r = from, a = ActAfter(from);
            float least = most, sum = 0f;
            var c = clip;
            Vector3 last = course.Origin + c.R[from].P;
            for (int guard = 0; guard < 40; guard++)
            {
                int stop = a < c.Acts.Length ? c.Acts[a].Row : c.R.Length - 1;
                for (; r <= stop; r++)
                {
                    if (!c.R[r].Stands || c.R[r].Kind != On.Ground) continue;
                    var p = course.Origin + c.R[r].P;
                    sum += Flat(p - last).magnitude;
                    last = p;
                    var q = p - hips;
                    float d = Flat(q).magnitude + Mathf.Max(0f, Mathf.Abs(q.y) - .25f) * 3f;
                    if (d < least - .01f) { least = d; best = r; bestLeg = leg; }
                }
                if (sum > reach) break;
                if (a < c.Acts.Length)
                {
                    if (!course.Flown(c, a)) break;
                    r = c.Acts[a].Land;
                    while (a < c.Acts.Length && c.Acts[a].Row < r) a++;
                    continue;
                }
                if (c.Goal || !(timed ? HopsInto(c, leg + 1) : leg + 1 < legs.Count && legs[leg + 1].From == 0 && course.AnyTime(c, legs[leg + 1].C))) break;
                c = legs[++leg].C;
                r = a = 0;
            }
            return best >= 0;
        }

        // Its place along its piece and the ones after it anew, from where it stands: the nearest look within `most` metres, past
        // leaps it may have flown over as far as `reach` metres on.
        bool Refind(double T, int from, float most, float reach)
        {
            if (!Nearest(from, most, reach, true, out int best, out int bestLeg)) return false;
            if (bestLeg >= 0 && !course.Plain(legs[bestLeg].C) && !course.Still(legs[bestLeg].C, best, T - best * Step, 100)
                && !Nearest(from, most, reach, false, out best, out bestLeg)) return false;
            Onto(best, bestLeg, T);
            double t1 = T - row * Step;
            if (Math.Abs(t1 - t0) < .08) return true;
            t0 = t1;
            if (course.Plain(clip) || Goes(T)) { if (clip != null) Later(); }
            return true;
        }

        // On to a look of the so manieth piece after this one (-1: of this one).
        void Onto(int best, int bestLeg, double T)
        {
            for (; bestLeg >= 0; bestLeg--)
            {
                // (the pieces it threw itself over are done)
                Pieces++;
                cameFrom = clip.Index;
                stood = clip;
                if (bad.Count > 0) bad.Remove(clip.Index);
                course.Went(clip, 0f);
                var l = legs[0];
                legs.RemoveAt(0);
                l.From = bestLeg == 0 ? best : 0;
                l.T0 = T - l.From * Step;
                Take(l, T);
                going = true;
            }
            row = best;
            act = ActAfter(row);
        }

        // On to the look that it gets on by soonest, of those a straight walk away: of its piece and of what comes after it, on the
        // far side of a leap as well - the floor in between is there to be walked on. (Before a leap only, till 12-25: a bot that had
        // come down past the spot where somebody had thrown himself on over open stairs went back 4 m to do the same. Walking back
        // took 4 to 7 s of the 30 to 39 on the grand staircase, 0.2 of a person's 21.)
        const float WalkMost = 8f, WalkOn = 12f;      // m to it; m along its way that it is looked for

        bool WalkAlong(double T, int from)
        {
            int best = -1, bestLeg = -1, leg = -1, r = from, a = ActAfter(from);
            float least = float.MaxValue, sum = 0f, gone = 0f;
            var c = clip;
            Vector3 last = course.Origin + c.R[from].P;
            for (int guard = 0; guard < 40 && sum < WalkOn; guard++)
            {
                int stop = a < c.Acts.Length ? c.Acts[a].Row : c.R.Length - 1, first = r;
                for (; r <= stop; r++)
                {
                    if (!c.R[r].Stands || c.R[r].Kind != On.Ground) continue;
                    var at = course.Origin + c.R[r].P;
                    sum += Flat(at - last).magnitude;
                    last = at;
                    if ((r - first) % 5 != 0 && r != stop) continue;
                    float d = Flat(at - hips).magnitude, cost = d / 3f - (gone + r * Step);
                    if (d > WalkMost || cost >= least || Mathf.Abs(at.y - hips.y) > 1.2f || !course.Walk(hips, at)) continue;
                    least = cost;
                    best = r;
                    bestLeg = leg;
                }
                if (a < c.Acts.Length)
                {
                    if (c.Acts[a].Land >= c.R.Length) break;
                    r = Mathf.Max(r, c.Acts[a].Land);
                    while (a < c.Acts.Length && c.Acts[a].Row < r) a++;
                    continue;
                }
                if (c.Goal || leg + 1 >= legs.Count || legs[leg + 1].From != 0 || !course.AnyTime(c, legs[leg + 1].C)) break;
                gone += c.R.Length * Step;
                c = legs[++leg].C;
                r = a = 0;
            }
            if (best < 0) return false;
            Onto(best, bestLeg, T);
            t0 = T - row * Step;
            return StrollTo(best, T);
        }

        // Somebody else had the body for a while (a chase, a tackle, a dodge): on along the same piece if one of its looks can be
        // walked straight to, by another otherwise.
        void Rejoined(double T)
        {
            rejoin = false;
            HopReset();
            rowWas = -1;
            rowSince = T;
            asideSince = -1;
            stroll = -1;
            if (clip == null) { legs.Clear(); searching = false; nextThink = 0; idleSince = -1; return; }
            if (!going)
            {
                // (carried off from the way to its start: another one from here, not all the way back)
                if (Flat(course.Place(clip, row, T) - hips).magnitude > 2.5f) Drop("social");
                return;
            }
            int from = row;
            while (from > 0 && row - from < 120 && clip.R[from - 1].Stands && clip.R[from - 1].Kind == On.Ground) from--;
            if (Refind(T, from, 1.1f, 6f)) return;
            if (WalkAlong(T, from)) return;
            Drop("social");
        }

        public void Rejoin() => rejoin = true;

        // Somebody else gave the body its keys this frame: its piece is found again once that is over (Drive).
        double ledAt = -1;
        public void Led(double T) { ledAt = T; HopReset(); }
    }
}
