using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1234 (the user 12-30: "독수리가 2개가 겹쳐서 오는 일이 잦음"): two eagles are never drawn into one another.
    //
    // Pawns wait for their eagles where they are stuck, side by side: the two eagles appeared in one place at one moment,
    // flew the same line and came down over two heads a metre apart, held off each other by a push that gave way (Spread:
    // 3 m at most, the wings are 4.2 m tip to tip). Now, on the PC that decides (the others draw where it says):
    //
    //   starting   none appears within StartRoom of another: it comes once that one is on its way.
    //   turns      one eagle comes down at a time where two pawns stand nearer than their eagles have room (TurnFree). The
    //              others wait behind on the way or beside it (WaitPlaces), clear of every eagle and of the lines of those
    //              that carry, and come down as soon as it has taken its pawn or the pawns part, and nothing flies on their
    //              line down. One whose pawn does not take it for TurnFor s stands aside for the next, and comes again after
    //              all that had no turn yet: a pawn nobody plays holds nobody up. With no place aside (a narrow way) it flies
    //              off, and another comes for that pawn later.
    //   on the way one behind another keeps its distance; over one that hovers or comes the other way it goes higher
    //              where there is room.
    //   carrying   one that catches up with another slows until that is RideNear ahead.
    //
    // (Another pawn may still take the free leg of an eagle in its reach, as before.)
    public sealed partial class CourseEagleFlights
    {
        /// <summary>Two pawns nearer than this (flat, up; m): one eagle comes down at a time. TurnNear: both over their
        /// pawns already, how near these may walk before one of the two stands aside.</summary>
        const float TurnFree = 5.2f, TurnNear = 4.2f, TurnHigh = 3f;
        /// <summary>Near its pawn within this an eagle takes its turn (m). Over a pawn that does not take it this long, or
        /// this long after its turn began, it lets a waiting one come (s).</summary>
        const float TurnAt = 10f, TurnFor = 6f, TurnMost = 14f;
        /// <summary>An eagle waiting keeps this far from every other (flat; m), looks for a better place this often (s).</summary>
        const float WaitRoom = 4.4f, WaitLook = 1f;
        /// <summary>Where it waits: this far along the way from its pawn and beside the way (m), the first with room. Behind
        /// first; never on the way ahead: there the ones that carry come through.</summary>
        static readonly Vector2[] WaitPlaces =
        {
            new Vector2(-7f, 0f), new Vector2(-9f, 0f), new Vector2(-11.5f, 0f), new Vector2(-14f, 0f), new Vector2(-16f, 0f),
            new Vector2(-1f, 7f), new Vector2(-1f, -7f), new Vector2(-6f, 6f), new Vector2(-6f, -6f), new Vector2(4f, 7.5f), new Vector2(4f, -7.5f),
            new Vector2(-1f, 11.5f), new Vector2(-1f, -11.5f), new Vector2(8f, 8f), new Vector2(8f, -8f),
            new Vector2(-18.5f, 0f), new Vector2(-21f, 0f), new Vector2(-23.5f, 0f), new Vector2(-26f, 0f)
        };
        /// <summary>None appears this near another (m), for this long at most, and then one at a time (s).</summary>
        const float StartRoom = 6f, StartMost = 30f, StartEach = 2.5f;
        /// <summary>One comes down to its pawn only with nobody this near its line (flat; m): the ones that carry looked at
        /// this far ahead (s), one that stands aside at most this long (s). A waiting place is off a carrying line for CarryFor s.</summary>
        const float PassRoom = 3.6f, PassFor = 3f, AsideFor = 4f, CarryFor = 6f;
        /// <summary>One that had its turn lets a newer one, still on its way in, come first until that is this old (s).</summary>
        const float NewFor = 12f;
        /// <summary>Behind another going the same way it slows from TrailFar on, down to a crawl at TrailNear (m).</summary>
        const float TrailFar = 6f, TrailNear = 3f;
        /// <summary>Over another it passes this much higher (m), from this near on.</summary>
        const float LiftOver = 2.6f, LiftReach = 7f;
        /// <summary>Carrying behind another that carries: it slows from RideFar on and stops at RideNear (m).</summary>
        const float RideFar = 7.5f, RideNear = 4.5f;

        readonly Dictionary<object, float> startHeld = new Dictionary<object, float>();

        static bool Near(Vector3 a, Vector3 b, float flat, float up = TurnHigh)
        {
            Vector3 d = a - b;
            if (Mathf.Abs(d.y) >= up) return false;
            d.y = 0f;
            return d.sqrMagnitude < flat * flat;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // Over a pawn's hips, where its eagle hovers (about: the floor under it is looked at in Aim).
        static Vector3 OverHips(Vector3 hips) => hips + Vector3.up * (CourseEaglePlanner.HoverUp - .3f);

        // ------------------------------------------------------------------ starting

        // Where an eagle for a pawn at sPawn on its way appears (Scan asks before one is made).
        bool StartTaken(ICarriable carry, int route, float sPawn, float time)
        {
            Vector3 from = StartAt(ways[route], sPawn, out _);
            bool taken = false, justNow = false;
            foreach (var o in eagles)
            {
                if (o.done || o.doing == Doing.Leaving || (o.pos - from).sqrMagnitude >= StartRoom * StartRoom) continue;
                taken = true;
                justNow |= o.age < StartEach;
                o.blocks = time;
                o.blockAt = from;
            }
            if (!taken) { startHeld.Remove(carry); return false; }
            if (!startHeld.TryGetValue(carry, out float since)) { startHeld[carry] = time; return true; }
            if (time - since < StartMost || justNow) return true;
            startHeld.Remove(carry);
            return false;
        }

        // ------------------------------------------------------------------ turns

        // (The PC that decides, each physics step before they fly.) Who is over its pawn or on its way there, who waits.
        void StepTurns(float time)
        {
            foreach (var e in eagles)
            {
                if (e.done || e.doing != Doing.Fetching || Gone(e.carry))
                {
                    e.turn = e.waiting = e.crowded = false;
                    e.queued = time;
                }
                else if (e.turn) KeepTurn(e, time);
            }
            foreach (var e in eagles)
                if (!e.done && e.doing == Doing.Fetching && !e.turn && !Gone(e.carry)) SeekTurn(e, time);
        }

        void KeepTurn(Eagle e, float time)
        {
            if (e.arrived && e.overSince < 0f) e.overSince = time;
            Vector3 hips = e.carry.HipsPosition;
            bool crowded = false, wanted = Blocks(e, time);   // (another cannot even appear for it)
            foreach (var o in eagles)
            {
                if (o == e || o.done || o.doing != Doing.Fetching || Gone(o.carry)) continue;
                if (o.turn) crowded |= Near(hips, o.carry.HipsPosition, TurnNear) && (o.turnFrom < e.turnFrom || o.turnFrom == e.turnFrom && o.order < e.order);
                else if (o.waiting) wanted |= Near(hips, o.carry.HipsPosition, TurnFree);
            }
            e.crowded = crowded;
            if (time < e.asideAt) return;
            bool longEnough = e.overSince >= 0f && time - e.overSince > TurnFor || time - e.turnFrom > TurnMost;
            if (!crowded && !(wanted && longEnough)) return;
            // Aside only where it gets to without going through anything: else it goes for now (another comes for its pawn, Again s
            // on) - or, two over pawns that walked together, stays (pushed apart as far as Spread does) and is asked again.
            if (!FindWait(e, hips, true))
            {
                if (!crowded)
                {
                    doneAt[e.carry] = time;
                    Leave(e);
                    return;
                }
                e.asideAt = time + WaitLook;
                return;
            }
            e.turn = e.crowded = false;
            e.waiting = true;
            e.queued = time;
            e.waitLook = time + WaitLook;
        }

        void SeekTurn(Eagle e, float time)
        {
            Vector3 hips = e.carry.HipsPosition;
            Vector3 over = OverHips(hips);
            bool rivals = false, blocked = e.waiting && e.had >= 0f && Blocks(e, time);
            foreach (var o in eagles)
            {
                if (o == e || o.done || o.doing == Doing.Leaving) continue;
                if (o.Carrying) { blocked |= Near(o.pos, over, WaitRoom) || CarriesBy(o, e.pos, over, PassFor); continue; }
                if (Gone(o.carry)) continue;
                blocked |= o.waiting && time - o.queued < AsideFor && (o.pos - o.waitAt).sqrMagnitude > 1f && OnLine(o.pos, e.pos, over);
                if (!Near(hips, o.carry.HipsPosition, TurnFree)) continue;
                rivals = true;
                // The one that has its turn; then those that had none yet, the one that has waited longest before the others.
                blocked |= o.turn || Before(o, e) && (o.waiting || e.had >= 0f && o.age < NewFor);
            }
            if (blocked)
            {
                if (!e.waiting || time >= e.waitLook)
                {
                    e.waitLook = time + WaitLook;
                    // One that had its turn and finds no room is in the others' way: off, another comes for its pawn later.
                    if (!FindWait(e, hips, false) && e.had >= 0f)
                    {
                        doneAt[e.carry] = time;
                        Leave(e);
                        return;
                    }
                }
                e.waiting = true;
                return;
            }
            bool waited = e.waiting;
            e.waiting = false;
            // Two still flying in: the first one near its pawn takes the turn.
            if (rivals && !waited && (e.pos - hips).sqrMagnitude > TurnAt * TurnAt) return;
            e.turn = true;
            e.turnFrom = e.had = time;
            e.overSince = -1f;
            if (!waited) return;
            e.aimAt = 0f;
            e.carrot = ways[e.route].Nearest(e.pos, out _);
        }

        // Another could not appear just now, this one is so near its place.
        static bool Blocks(Eagle e, float time) => time - e.blocks < ScanEvery * 2f;

        // Which of two comes down first: the one whose last turn is longer ago (none yet: before all that had one).
        static bool Before(Eagle o, Eagle e) =>
            o.had != e.had ? o.had < e.had : o.queued < e.queued || o.queued == e.queued && o.order < e.order;

        // p is on the way of one that flies from a to b in a straight line (not where it starts: it is leaving that).
        static bool OnLine(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a, flat = Flat(ab);
            float m = flat.magnitude;
            if (m < .5f) return Near(p, b, PassRoom, LiftOver);
            float t = Mathf.Clamp01(Vector3.Dot(Flat(p - a), flat) / (m * m));
            return t * m > 1f && Near(p, a + ab * t, PassRoom, LiftOver);
        }

        // One that carries comes over the line from a to b within the next seconds (a == b: by that place).
        static bool CarriesBy(Eagle o, Vector3 a, Vector3 b, float seconds)
        {
            if (o.run == null) return OnLine(o.pos, a, b);
            for (float t = 0f; t <= seconds; t += .3f)
                if (OnLine(o.run.Path.At(o.run.SAt(o.runT + t, out _)), a, b)) return true;
            return false;
        }

        // A place to wait (e.waitAt, e.waitS along the way): kept while it is good, else the first of WaitPlaces with room.
        // aside: from over its pawn - only one it reaches in a straight line with no other eagle on it; false: there is none.
        bool FindWait(Eagle e, Vector3 hips, bool aside)
        {
            var way = ways[e.route];
            float sPawn = way.Nearest(hips, out _);
            // A pawn before the way's start: so far before it, or "behind the pawn" would be ahead of it.
            if (sPawn < 1f) sPawn = Mathf.Min(sPawn, -Vector3.Dot(way.At(0f) - hips, StartDir(way)));
            way.Nearest(e.pos, out float off);
            if (e.waiting && !WaitTaken(e, e.waitAt) && !Near(e.waitAt, OverHips(hips), WaitRoom, 6f) && Near(e.waitAt, hips, 28f, 28f)) return true;
            foreach (Vector2 place in WaitPlaces)
            {
                float s = sPawn + place.x;
                if (s > way.Length - 1f) continue;
                Vector3 p = s >= 0f ? way.At(s) : BeforeWay(way, -s);
                if (place.y != 0f)
                {
                    Vector3 dir = Flat(way.Dir(Mathf.Clamp(s, 0f, way.Length)));
                    if (dir.sqrMagnitude < 1e-4f) continue;
                    p += Vector3.Cross(Vector3.up, dir.normalized) * place.y;
                }
                if (Near(p, OverHips(hips), WaitRoom + 1f, 6f) || WaitTaken(e, p) || aside && Crowds(e, p)) continue;
                bool line = planner.ClearLine(e.pos, p, AloneDepth, AloneDepth);
                // On the way it follows the way there; beside it, off it (over a pawn below, on a searched way), before its start: straight.
                if (!line && (aside || s < 0f || place.y != 0f || off > OffOwnWay * .5f)) continue;
                e.waitAt = p;
                e.waitS = s;
                e.waitStraight = line;
                return true;
            }
            if (aside) return false;
            // No room anywhere: where it is.
            e.waitAt = e.pos;
            e.waitS = way.Nearest(e.pos, out _);
            e.waitStraight = true;
            return false;
        }

        static Vector3 StartDir(CourseEaglePath way)
        {
            Vector3 dir = Flat(way.Dir(0f));
            return dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
        }

        static Vector3 BeforeWay(CourseEaglePath way, float back) => way.At(0f) - StartDir(way) * back + Vector3.up * Mathf.Min(3f, back * .15f);

        // Another eagle is on its straight way to p.
        bool Crowds(Eagle e, Vector3 p)
        {
            foreach (var o in eagles)
                if (o != e && !o.done && o.doing != Doing.Leaving && OnLine(o.pos, e.pos, p)) return true;
            return false;
        }

        // Another eagle waits there, is to come down there or comes by there with its pawn - or one is to appear there.
        bool WaitTaken(Eagle e, Vector3 p)
        {
            if (Blocks(e, Time.time) && (p - e.blockAt).sqrMagnitude < (StartRoom + .5f) * (StartRoom + .5f)) return true;
            foreach (var o in eagles)
            {
                if (o == e || o.done || o.doing == Doing.Leaving) continue;
                if (o.Carrying) { if (CarriesBy(o, p, p, CarryFor)) return true; }
                else if (o.waiting) { if (Near(o.waitAt, p, WaitRoom)) return true; }
                else if (o.doing == Doing.Fetching && !Gone(o.carry) && Near(OverHips(o.carry.HipsPosition), p, WaitRoom)) return true;
            }
            return false;
        }

        // Waiting for its turn: to its place on the way, and there.
        void Wait(Eagle e, Vector3 hips, float dt, float time, float sMe, float offMe)
        {
            var way = ways[e.route];
            e.aimOk = e.wantOk = e.tight = e.cramped = e.straight = e.arrived = e.holding = false;
            e.path = null;
            e.search = null;
            e.failed = 0;
            e.waitSince = -1f;
            if (time >= e.aimAt)
            {
                e.aimAt = time + AimEvery;
                e.sPawn = way.Nearest(hips, out _);   // (which way it looks)
            }
            Vector3 target = e.waitAt;
            float left = Vector3.Distance(target, e.pos);
            if (!e.waitStraight)
            {
                float lead = Mathf.Max(4f, e.vel.magnitude * .8f);
                e.carrot = e.waitS >= sMe ? Mathf.Min(e.waitS, sMe + lead) : Mathf.Max(e.waitS, sMe - lead);
                target = way.At(e.carrot);
                left = Mathf.Abs(e.waitS - sMe) + offMe;
            }
            else e.carrot = sMe;
            float d = Vector3.Distance(target, e.pos);
            Steer(e, target, Mathf.Min(FetchSpeed, Mathf.Sqrt(2f * FetchAccel * .6f * left), d * 2.5f), false, dt, time);
        }

        // ------------------------------------------------------------------ past one another

        // How much slower for one ahead that goes the same way (1: none).
        float Trail(Eagle e, Vector3 go)
        {
            float k = 1f;
            foreach (var o in eagles)
            {
                if (o == e || o.done || o.doing == Doing.Leaving || !Near(o.pos, e.pos, TrailFar, 2f)) continue;
                Vector3 d = Flat(o.pos - e.pos), its = Flat(o.vel);
                if (Vector3.Dot(d, go) < .5f || its.sqrMagnitude < 4f || Vector3.Dot(its, go) < 0f) continue;
                k = Mathf.Min(k, Mathf.Clamp((d.magnitude - TrailNear) / (TrailFar - TrailNear), .15f, 1f));
            }
            return k;
        }

        // How high it has to be here to pass over one that hovers in its way or comes towards it (float.MinValue: no matter).
        float Over(Eagle e, Vector3 go, float time)
        {
            if (time < e.liftAt) return e.liftY;
            e.liftAt = time + AimEvery;
            e.liftY = float.MinValue;
            float y = float.MinValue;
            foreach (var o in eagles)
            {
                if (o == e || o.done || o.doing == Doing.Leaving || !Near(o.pos, e.pos, LiftReach, 6f)) continue;
                Vector3 d = Flat(o.pos - e.pos), its = Flat(o.vel);
                float m = d.magnitude;
                bool coming = m > .1f && Vector3.Dot(its, d) < -m;                               // towards it, over 1 m/s
                bool trailed = !coming && its.sqrMagnitude > 4f && Vector3.Dot(its, go) > 0f;    // (Trail keeps off that one)
                float ahead = Vector3.Dot(d, go);
                bool inWay = ahead > -2f && (d - go * ahead).sqrMagnitude < 3.5f * 3.5f;
                if (coming || inWay && !trailed) y = Mathf.Max(y, o.pos.y + LiftOver);
            }
            if (y <= e.pos.y - LiftOver) return float.MinValue;
            Vector3 up = new Vector3(e.pos.x, Mathf.Max(y, e.pos.y), e.pos.z);
            if (planner.ClearLine(e.pos, up, AloneDepth, AloneDepth) && planner.ClearLine(up, up + go * 3f, AloneDepth, AloneDepth)) e.liftY = y;
            return e.liftY;
        }

        // Carrying: how fast its clock may run for another that carries ahead of it (1: as it likes).
        float RideGap(Eagle e, Vector3 dir)
        {
            float k = 1f;
            foreach (var o in eagles)
            {
                if (o == e || o.done || !o.Carrying || !Near(o.pos, e.pos, RideFar)) continue;
                Vector3 d = o.pos - e.pos;
                float m = d.magnitude;
                if (Vector3.Dot(dir, d) < .25f * m) continue;
                // Each before the other (two lines that meet): the one that came first goes first.
                Vector3 its = o.vel.sqrMagnitude > .01f ? o.vel.normalized : o.run != null ? o.run.Path.Dir(o.run.SAt(o.runT, out _)) : dir;
                if (Vector3.Dot(its, -d) >= .25f * m && e.order < o.order) continue;
                k = Mathf.Min(k, Mathf.Clamp01((m - RideNear) / (RideFar - RideNear)));
            }
            return k;
        }

        // ------------------------------------------------------------------ the prompt (CourseEaglePrompt; on every PC)

        /// <summary>From how near its eagle's coming is said to a pawn (m).</summary>
        const float PromptFrom = 14f;
        /// <summary>A pawn's head over its hips, and its girth: what TakeLegs' look round a leg finds of it (m).</summary>
        const float HeadOver = .6f, Girth = .2f;

        /// <summary>The leg this pawn is to take: a free one in its reach (reach: the grab button takes it now, as TakeLegs
        /// judges), else the nearer one of its own eagle on its way to it. left: the leg said last, kept while the two are
        /// about as near. False: none (none comes, or it hangs from one).</summary>
        public bool LegFor(ICarriable me, bool down, ref bool left, out Vector3 foot, out bool reach)
        {
            foot = Vector3.zero;
            reach = false;
            if (!ready || Gone(me) || Riding(me) != null) return false;
            Vector3 hips = me.HipsPosition;
            float best = float.MaxValue;
            bool found = false, was = left;
            foreach (var e in eagles)
            {
                if (e.done) continue;
                if (e.Carrying && ReferenceEquals(e.carry, me)) return false;   // (a client knows no riders, only whom the host names)
                if (e.doing != Doing.Fetching) continue;
                bool mine = ReferenceEquals(e.carry, me);
                if (!mine && !Near(e.pos, hips, GrabFlat + 1f, 4f) || mine && (e.pos - hips).sqrMagnitude > PromptFrom * PromptFrom) continue;
                foreach (bool side in Legs)
                {
                    var leg = e.bird.Leg(side);
                    if (leg == null) continue;
                    Vector3 at = leg.position, grip = at + Vector3.down * (CourseEagleBird.LegReach * .5f);
                    Vector3 body = hips + Vector3.up * Mathf.Clamp(grip.y - hips.y, 0f, HeadOver);
                    bool takes = !down && e.age > FadeIn * .5f && InReach(at, hips) && (grip - body).sqrMagnitude < (Reach + Girth) * (Reach + Girth);
                    if (!takes && !mine) continue;
                    float far = (at - hips).magnitude + (takes ? 0f : 100f) + (side == was ? 0f : .25f);
                    if (far >= best) continue;
                    best = far;
                    foot = at;
                    reach = takes;
                    left = side;
                    found = true;
                }
            }
            return found;
        }

        // ------------------------------------------------------------------ for the bots and the checks

        /// <summary>Its eagle waits for another to be done near it (on the PC that decides).</summary>
        public bool WaitsTurn(ICarriable carry) => carry != null && Fetcher(carry) is Eagle e && e.waiting;

        /// <summary>Each eagle in a few words (the check).</summary>
        public string Told()
        {
            string all = "";
            foreach (var e in eagles)
                all += $"[{e.order} {e.doing}{(e.turn ? " turn" : "")}{(e.waiting ? " waits" : "")}{(e.arrived ? " there" : "")} {e.pos:0.0}"
                       + (Gone(e.carry) ? "] " : $" pawn {e.carry.HipsPosition:0.0}] ");
            return all;
        }

        /// <summary>Where every eagle flying is that has not begun to go (the check: how near two come).</summary>
        public void EaglesAt(List<Vector3> at)
        {
            foreach (var e in eagles) if (!e.done && e.doing != Doing.Leaving && e.age > FadeIn * .5f) at.Add(e.pos);
        }
    }
}
