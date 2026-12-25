using System.Collections.Generic;
using System.Reflection;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The war room's conveyor (LibraryShuttleDriver): a 12.6 m deck on a carriage that goes back and forth over the lower
    // library, 25.2 m end to end, one round trip in 16 s, resting a moment at each end. The way over is on the deck: on at
    // the start floor's end while the deck lies against it, a ride to the far end, off there once it lies against the goal
    // side. The route walked straight on over the gap whenever the deck was away - in a war room pilot all twelve bots fell
    // into the lower library within 3 s of the start (wr0, wr1, 12-18). A person waits at the edge for the deck and walks
    // on along it while it carries them, stopping short of its front until it is home. The bot sees the deck (its
    // "Conveyor collision" box on the carriage) and the carriage's two ends (found once from its run, LibraryShuttleDriver.
    // CarriageAt - what anyone sees after one trip) and does that. Waiting it keeps its own spot back from the edge.
    public sealed partial class SmartBot
    {
        sealed class Shuttle
        {
            public LibraryShuttleDriver Driver;
            public BoxCollider Deck;
            public Vector3 Axis;          // the way over: from the start floor's end to the far end (flat, unit)
            public float Lo, Hi;          // the carriage's two ends along Axis
            public float NearFloor, FarFloor;   // the static floors' edges round the deck's run, along Axis
            public Crossing Cross;              // what a moment and a place on it are worth (SmartBot.Crossing.cs)
        }

        static readonly RaycastHit[] floorHits = new RaycastHit[8];

        // The blower cannons across the conveyor (LibraryAirCannon): each fires every 5 s, at 4.0 s of its round on the
        // shared clock, for 0.3 s, into a box 12 m long and 3.2 m wide in front of its fan; anyone in it is knocked down
        // and shoved across the deck - in wr5 most riders were thrown off the deck so. Its fan spins up and the barrel
        // shivers for 2.6 s before each shot and it keeps one rhythm, so anyone who has watched it knows when it fires.
        sealed class Cannon
        {
            public Vector3 Centre;
            public Quaternion Facing;
            public float Phase;
        }

        static readonly List<Cannon> cannons = new List<Cannon>();
        static readonly FieldInfo CannonFan = typeof(LibraryAirCannon).GetField("fan", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo CannonPhase = typeof(LibraryAirCannon).GetField("phase", BindingFlags.Instance | BindingFlags.NonPublic);
        const float CannonPeriod = 5f, CannonFire = 4f, CannonBlast = .3f, CannonReach = 12f, CannonHalfW = 1.6f, CannonHalfH = 1.4f;

        // The four turrets round the conveyor's well (LibraryRookTurret in a battery): every 1.5 s one of them rises, turns
        // its window to this round's line across the deck at rider height and lights up for 0.55 s, then a streak flies
        // along that line (80 m/s) and staggers anyone within 0.7 m of it. In wr7 one streak knocked down nine riders
        // that stood together. The line shows only once its turret turns to it: a rider sees it a moment (its reaction
        // time) after the charge begins and steps along the deck out of it, as a person would - or does not make it.
        static readonly List<LibraryRookTurret> turrets = new List<LibraryRookTurret>();
        const float TurretCharge = .55f, TurretSpeed = 80f, TurretReach = 1.25f;

        static void FindCannons()
        {
            cannons.Clear();
            turrets.Clear();
            foreach (var r in Object.FindObjectsByType<LibraryRookTurret>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (r.Volley) turrets.Add(r);
            if (CannonFan == null || CannonPhase == null) return;
            foreach (var c in Object.FindObjectsByType<LibraryAirCannon>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!c.enabled || !(CannonFan.GetValue(c) is Transform fan) || fan == null) continue;
                var dir = Flat(fan.position - c.transform.position);
                if (dir.sqrMagnitude < 1e-4f) continue;
                dir.Normalize();
                cannons.Add(new Cannon
                {
                    Centre = fan.position + dir * (CannonReach * .5f) + Vector3.down * .3f,
                    Facing = Quaternion.LookRotation(dir, Vector3.up),
                    Phase = (float)CannonPhase.GetValue(c),
                });
            }
        }

        // Seconds from now to a cannon's next shot (0 while it fires).
        static float CannonNext(Cannon c)
        {
            float t = (float)((ObstacleClock.Now + c.Phase) % CannonPeriod);
            if (t < 0f) t += CannonPeriod;
            if (t >= CannonFire && t < CannonFire + CannonBlast) return 0f;
            return t < CannonFire ? CannonFire - t : CannonPeriod - t + CannonFire;
        }

        // A body whose hips are at p is in that cannon's blast.
        static bool InBlast(Cannon c, Vector3 p)
        {
            var q = Quaternion.Inverse(c.Facing) * (p - c.Centre);
            return Mathf.Abs(q.x) < CannonHalfW + .55f && Mathf.Abs(q.y) < CannonHalfH + .9f && Mathf.Abs(q.z) < CannonReach * .5f + .5f;
        }

        // From `from` along the axis, outward (way -1 back, +1 on), the first static floor at the deck's height: the floor
        // edge a person sees (the carriage and its end drums are not it: between the start floor and the deck's back lies
        // the 1.3 m drum, which only carries anyone while the carriage is home).
        static float FloorEdge(LibraryShuttleDriver driver, Vector3 line, Vector3 axis, float from, float way, float top)
        {
            for (float s = 0f; s <= 6f; s += .1f)
            {
                var o = line + axis * (from + way * s);
                o.y = top + 1.5f;
                int n = Physics.RaycastNonAlloc(o, Vector3.down, floorHits, 2.5f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = floorHits[i].collider;
                    if (c == null || c.transform.IsChildOf(driver.transform) || Mathf.Abs(floorHits[i].point.y - top) > .6f) continue;
                    return from + way * s;
                }
            }
            return from + way * 6f;
        }

        static readonly List<Shuttle> shuttles = new List<Shuttle>(), shuttlesWere = new List<Shuttle>();
        static bool shuttleLogged;
        static float shuttlesAt = -999f;
        const float DeckHome = .45f, DeckFrontKeep = 1.4f, DeckWaitBack = 1f;
        public int RideWaits, RideBoards, RideOffs;
        int rideState;   // 0 none, 1 waiting at the edge, 2 on the deck, 3 stepping off, 4 boarding
        double rideJumpReady;
        public int RideJumps;

        static void FindShuttles(BotWorld world)
        {
            if (Time.time - shuttlesAt < 2f && Time.time >= shuttlesAt) return;
            shuttlesAt = Time.time;
            shuttlesWere.Clear();
            shuttlesWere.AddRange(shuttles);
            shuttles.Clear();
            FindCannons();
            foreach (var driver in Object.FindObjectsByType<LibraryShuttleDriver>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (driver.Carriage == null) continue;
                BoxCollider deck = null;
                foreach (var box in driver.Carriage.GetComponentsInChildren<BoxCollider>(true))
                    if (box.name == "Conveyor collision") { deck = box; break; }
                if (deck == null) continue;
                // (one trip of the carriage, 20 s in quarters: its two ends)
                double now = ObstacleClock.Now;
                var points = new List<Vector3>();
                for (int k = 0; k <= 80; k++)
                    if (driver.CarriageAt(now + k * .25, out var p)) points.Add(p);
                if (points.Count < 10) continue;
                Vector3 a = points[0], b = points[0];
                float far = 0f;
                foreach (var p in points)
                {
                    float d = Flat(p - a).sqrMagnitude;
                    if (d > far) { far = d; b = p; }
                }
                // (the way over points the section's way on: its +z)
                var axis = Flat(b - a).normalized;
                if (axis.sqrMagnitude < .5f) continue;
                var section = driver.GetComponentInParent<PawnRushSection>();
                if (section != null && Vector3.Dot(axis, section.transform.forward) < 0f) axis = -axis;
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var p in points)
                {
                    float s = Vector3.Dot(p, axis);
                    lo = Mathf.Min(lo, s);
                    hi = Mathf.Max(hi, s);
                }
                if (hi - lo < 2f) continue;
                var mid = deck.transform.TransformPoint(deck.center);
                float halfLen = deck.size.z * deck.transform.lossyScale.z * .5f, deckTop = mid.y + deck.size.y * deck.transform.lossyScale.y * .5f;
                float carNow = Vector3.Dot(driver.Carriage.position, axis), midAlong = Vector3.Dot(mid, axis);
                var line = mid - axis * midAlong;
                float near = FloorEdge(driver, line, axis, midAlong - halfLen - (carNow - lo), -1f, deckTop);
                float farF = FloorEdge(driver, line, axis, midAlong + halfLen + (hi - carNow), 1f, deckTop);
                var same = shuttlesWere.Find(x => x.Driver == driver && x.Deck == deck);
                if (same != null) { shuttles.Add(same); continue; }
                shuttles.Add(new Shuttle { Driver = driver, Deck = deck, Axis = axis, Lo = lo, Hi = hi, NearFloor = near, FarFloor = farF });
                if (!shuttleLogged)
                {
                    shuttleLogged = true;
                    var c = deck.transform.TransformPoint(deck.center);
                    world?.Line("way_shuttle")?.V("axis", axis).F("lo", lo, "0.00").F("hi", hi, "0.00")
                        .F("car", Vector3.Dot(driver.Carriage.position, axis), "0.00").F("deck_mid", Vector3.Dot(c, axis), "0.00")
                        .F("deck_len", deck.size.z * deck.transform.lossyScale.z, "0.00").F("deck_top", c.y + deck.size.y * deck.transform.lossyScale.y * .5f, "0.00")
                        .F("near_floor", shuttles[shuttles.Count - 1].NearFloor, "0.00").F("far_floor", shuttles[shuttles.Count - 1].FarFloor, "0.00")
                        .F("clock", (float)ObstacleClock.Now, "0.000").I("cannons", cannons.Count).I("turrets", turrets.Count).End();
                    foreach (var k in cannons)
                        world?.Line("way_cannon")?.V("centre", k.Centre).V("dir", k.Facing * Vector3.forward).F("phase", k.Phase, "0.00").End();
                }
            }
        }

        float dodgeAt = float.NaN;   // the deck spot it last chose, from the deck's middle
        public int CannonDodges;

        // On the deck: where to stand on it (along, now) to be clear of every cannon shot of the next 4.5 s, walking there
        // at a walk (or a run when it must); false when where it is going anyway is clear.
        bool DodgeSpot(Shuttle sh, Vector3 axis, Vector3 side, Vector3 hips, float along, float across, float deckMid, float half,
                       float car, float want, out float spot, out bool hurry)
        {
            spot = want;
            hurry = false;
            double now = ObstacleClock.Now;
            float u0 = along - deckMid, uWant = want - deckMid;
            float lo = -half + .7f, hi = half - .7f;
            var baseLine = side * Vector3.Dot(hips, side) + Vector3.up * hips.y;
            // (the shots of the next 4.5 s: when, and how far the deck has carried everyone by then)
            int shots = 0;
            var when = new float[8];
            var carry = new float[8];
            var which = new Cannon[8];
            foreach (var c in cannons)
            {
                for (float f = CannonNext(c); f < 4.5f && shots < 8; f += CannonPeriod)
                {
                    when[shots] = f;
                    which[shots] = c;
                    carry[shots] = sh.Driver.CarriageAt(now + f + .15, out var then) ? Vector3.Dot(then, axis) - car : 0f;
                    shots++;
                }
            }
            // (the turret volley this rider has seen charging: its line, and when the streak passes)
            int streaks = 0;
            foreach (var r in turrets)
            {
                if (r == null || streaks >= 2 || !r.FiresAt(now, out var from, out var to, out double fire, out double impact)) continue;
                if (now - (fire - TurretCharge) < Reaction || now > impact + .05) continue;
                streakFrom[streaks] = from;
                streakTo[streaks] = to;
                streakFire[streaks] = (float)(fire - now);
                streaks++;
            }
            if (shots == 0 && streaks == 0) { dodgeAt = float.NaN; return false; }
            float Cost(float u, out float tight)
            {
                float cost = 0f;
                tight = 99f;
                for (int i = 0; i < streaks; i++)
                {
                    // (where the rider is when the streak goes past it)
                    var a = streakFrom[i];
                    var ab = streakTo[i] - a;
                    var p0 = baseLine + axis * along;
                    float pass = Mathf.Max(0f, streakFire[i] + Vector3.Dot(p0 - a, ab.normalized) / TurretSpeed);
                    float reach = RunTop * pass;
                    float uAt = u0 + Mathf.Clamp(u - u0, -reach, reach);
                    float carried = sh.Driver.CarriageAt(now + pass, out var then) ? Vector3.Dot(then, axis) - car : 0f;
                    var p = baseLine + axis * (deckMid + carried + uAt);
                    float s = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                    if ((a + ab * s - p).magnitude < TurretReach) cost += 10f;
                    else if (Mathf.Abs(u - u0) > .3f) tight = Mathf.Min(tight, pass - Mathf.Abs(u - u0) / RunTop);
                }
                for (int i = 0; i < shots; i++)
                {
                    float reach = RunWalk * Mathf.Max(0f, when[i] - .1f);
                    float uAt = u0 + Mathf.Clamp(u - u0, -reach, reach);
                    var p = baseLine + axis * (deckMid + carry[i] + uAt);
                    if (InBlast(which[i], p)) cost += 10f;
                    else if (Mathf.Abs(u - u0) > .3f) tight = Mathf.Min(tight, when[i] - Mathf.Abs(u - u0) / RunWalk);
                }
                return cost;
            }
            float here = Cost(Mathf.Clamp(uWant, lo, hi), out _);
            if (here <= 0f && float.IsNaN(dodgeAt)) return false;
            float best = float.MaxValue, bestU = uWant, bestTight = 99f;
            for (float u = lo; u <= hi + .01f; u += .25f)
            {
                float cost = Cost(u, out float tight) + Mathf.Abs(u - u0) * .3f + Mathf.Abs(u - uWant) * .08f
                           + (float.IsNaN(dodgeAt) ? 0f : Mathf.Abs(u - dodgeAt) * .2f);
                if (cost < best) { best = cost; bestU = u; bestTight = tight; }
            }
            if (best >= 10f && here >= 10f && Mathf.Abs(bestU - u0) < .3f) { dodgeAt = float.NaN; return false; }
            if (Mathf.Abs(bestU - uWant) < .3f && here <= 0f) { dodgeAt = float.NaN; return false; }
            if (float.IsNaN(dodgeAt)) CannonDodges++;
            dodgeAt = bestU;
            spot = deckMid + bestU;
            hurry = bestTight < .6f;
            return true;
        }

        const float RunWalk = 2.2f, RunTop = WayMap.RunTop;   // (its walk on the deck, for planning; its run, for a streak)
        readonly Vector3[] streakFrom = new Vector3[2], streakTo = new Vector3[2];
        readonly float[] streakFire = new float[2];
        // (how long after a turret begins to charge this rider sees where it will shoot: a person's 0.25-0.45 s)
        float Reaction => .25f + (Index * 37 % 9) * .025f;
        // Waiting for the deck at the edge or climbing back after a fall off it: not stuck (the safety net's clock waits,
        // as for a boat's queue).
        public bool ConveyorQueued => rideState == 1 || backing;

        void RideNote(string what, float along, float near, float far, float car, Shuttle sh) =>
            world.Line("way_ride")?.S("bot", Name).S("what", what).F("along", along - near, "0.00").F("far", far - near, "0.00")
                 .F("car", car - sh.Lo, "0.00").F("span", sh.Hi - sh.Lo, "0.00").End();

        static double volleyLogged = -1;

        void VolleyNote(Shuttle sh, Vector3 axis)
        {
            double now = ObstacleClock.Now;
            foreach (var r in turrets)
            {
                if (r == null || !r.FiresAt(now, out var from, out var to, out double fire, out double impact) || fire <= volleyLogged) continue;
                volleyLogged = fire;
                float deckMid = sh.Driver.CarriageAt(fire, out var c) ? Vector3.Dot(c, axis) - sh.Lo : float.NaN;
                world.Line("way_volley")?.V("from", from).V("to", to).F("fire", (float)fire, "0.00").F("car", deckMid, "0.00").End();
            }
        }

        // By a conveyor: the input to wait for its deck, ride it and step off at its far end (true), else false.
        bool ConveyorStep(RagdollPawn pawn, out PawnInput input)
        {
            input = default;
            FindShuttles(world);
            if (shuttles.Count == 0) { rideState = 0; return false; }
            if (turrets.Count > 0) VolleyNote(shuttles[0], shuttles[0].Axis);
            var hips = pawn.Hips.position;
            var feet = hips - Vector3.up * HipHeight;
            foreach (var sh in shuttles)
            {
                if (sh.Driver == null || sh.Deck == null) continue;
                var axis = sh.Axis;
                var side = Vector3.Cross(Vector3.up, axis);
                var centre = sh.Deck.transform.TransformPoint(sh.Deck.center);
                float half = sh.Deck.size.z * sh.Deck.transform.lossyScale.z * .5f;
                float halfW = sh.Deck.size.x * sh.Deck.transform.lossyScale.x * .5f;
                float top = centre.y + sh.Deck.size.y * sh.Deck.transform.lossyScale.y * .5f;
                float car = Vector3.Dot(sh.Driver.Carriage.position, axis);
                float deckMid = Vector3.Dot(centre, axis), deckBack = deckMid - half, deckFront = deckMid + half;
                // (the floors' edges round the deck's run; the deck's back when home, its front when there)
                float nearEdge = sh.NearFloor, farEdge = sh.FarFloor, backHome = deckBack - (car - sh.Lo);
                float along = Vector3.Dot(feet, axis);
                float across = Vector3.Dot(feet - centre, side);
                if (Mathf.Abs(across) > halfW + 3f || Mathf.Abs(feet.y - top) > 1.2f) continue;
                if (along < nearEdge - 7f || along > farEdge + .5f) continue;
                bool home = car - sh.Lo < DeckHome, there = sh.Hi - car < DeckHome;
                // (home a while yet: where the carriage will be in 1.5 s, as anyone who watched a trip knows)
                bool stays = home && sh.Driver.CarriageAt(ObstacleClock.Now + 1.5, out var later) && Vector3.Dot(later, axis) - sh.Lo < DeckHome;
                bool onDeck = along > deckBack - .1f && along < deckFront + .1f && Mathf.Abs(across) < halfW + .2f && feet.y > top - .5f;
                if (CrossStep(pawn, sh, along, across, deckMid, half, halfW, onDeck, out input)) return true;
                input = default;
                float lane = ((Index * 7) % 5 - 2) * .45f;   // (its own lane across the deck: a crowd waits side by side)
                float gAlong, gAcross;
                bool stand = false;
                // (at the far end, or there within 0.8 s: anyone who watched a trip knows when)
                bool arriving = there || (sh.Driver.CarriageAt(ObstacleClock.Now + .8, out var soon) && sh.Hi - Vector3.Dot(soon, axis) < DeckHome);
                bool offFront = there && along >= deckFront - .1f && along < farEdge + .3f && Mathf.Abs(across) < halfW + .5f;
                bool sprint = false, hop = false;
                if (onDeck || offFront)
                {
                    if (there)
                    {
                        // (off over the end drum onto the far floor - the drum stands above the deck: a hop over it, wr5;
                        // only once the deck rests there: a hop while it still came on fell into the gap before the drum, wr8)
                        if (rideState != 3) { rideState = 3; RideOffs++; RideNote("off", along, nearEdge, farEdge, car, sh); }
                        gAlong = farEdge + 2.5f;
                        gAcross = Mathf.Clamp(lane, -halfW + .6f, halfW - .6f);
                        sprint = true;
                        hop = along > deckFront - 1.1f && along < farEdge - .2f;
                        Intent = "컨베이어에서 내리기";
                    }
                    else if (arriving)
                    {
                        // (nearly there: to its front, ready)
                        gAlong = deckFront - .6f;
                        gAcross = Mathf.Clamp(lane, -halfW + .6f, halfW - .6f);
                        Intent = "컨베이어에서 내릴 준비";
                    }
                    else
                    {
                        // (on along the deck while it carries it, short of its front)
                        if (rideState != 2) { rideState = 2; RideBoards++; RideNote("ride", along, nearEdge, farEdge, car, sh); }
                        // (each its own spot along the deck - a crowd in one spot falls to one streak - and all to its front
                        // for the last stretch, to be off in the moment it rests there)
                        float spread = (Index * 5 % 6) * 1.5f;
                        gAlong = deckFront - (sh.Hi - car < 4.5f ? (sh.Hi - car < 2.5f ? .9f : DeckFrontKeep) : DeckFrontKeep + spread);
                        gAcross = Mathf.Clamp(lane, -halfW + .6f, halfW - .6f);
                        Intent = "컨베이어 타고 가기";
                        if (cannons.Count > 0 && DodgeSpot(sh, axis, side, hips, along, across, deckMid, half, car, gAlong, out float spot, out bool hurry))
                        {
                            gAlong = spot;
                            sprint = hurry;
                            Intent = "컨베이어 위에서 대포 피하기";
                        }
                        if (Mathf.Abs(along - gAlong) < .2f) stand = true;
                    }
                }
                else if (along < backHome + .2f)
                {
                    gAcross = lane;
                    bool onDrum = along > nearEdge + .05f && deckBack < along + 1.6f;
                    if (stays || onDrum)
                    {
                        // (the deck lies against the floor: on, over the end drum and well onto it)
                        if (rideState != 4) { rideState = 4; RideNote("board", along, nearEdge, farEdge, car, sh); }
                        gAlong = Mathf.Max(backHome, deckBack) + 3.5f;
                        sprint = !stays;
                        Intent = "컨베이어에 올라타기";
                    }
                    else
                    {
                        // (the deck is away: wait back from the edge, on its own spot)
                        if (rideState != 1) { rideState = 1; RideWaits++; RideNote("wait", along, nearEdge, farEdge, car, sh); }
                        gAlong = nearEdge - DeckWaitBack - Mathf.Abs(lane) * .8f;
                        if (along > gAlong - .3f && along < gAlong + .5f) stand = true;
                        Intent = "컨베이어 기다리기";
                    }
                }
                else continue;
                var target = axis * gAlong + side * (Vector3.Dot(centre, side) + gAcross) + Vector3.up * hips.y;
                var to = Flat(target - hips);
                if (stand || to.sqrMagnitude < .04f)
                {
                    input.move = Vector3.zero;
                    input.aim = axis;
                }
                else
                {
                    input.move = to.normalized;
                    input.aim = to.normalized;
                }
                input.sprint = sprint;
                if (hop && pawn.Grounded && T >= rideJumpReady)
                {
                    input.jump = true;
                    rideJumpReady = T + 1.1;
                    RideJumps++;
                }
                return true;
            }
            rideState = 0;
            return false;
        }
    }
}
