using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;
using KS = ChessFight.PawnRush.KnightStablesBuilder;
using KT = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.BotPlay
{
    // 나이트 마구간 (Early_1-4_KnightStables) while its way map knows no way across (the training knights' L-leap over the ditch is
    // a ride the map cannot see: the knight sets off when someone gets on, so its pose at a later time is not a function of the
    // clock - TrainingKnight.Local reads Time.timeAsDouble - and the map's floor has no way over the ditch's water). The route's
    // rules walked it, and s2 (12-19) had 33 rescues in 12 bots: 10 stood in a hay stall under the loft's first hatch at its
    // ladder (no Grab), 5 fell into the ditch's water in a loop walking the route over it, 5 stood against the forge stair's
    // rail at its foot (the route's line from the ring's gate to the stair's foot cuts the rail's south end), 11 stood in the
    // east wing's gutter (swept off the catwalk) or at the foot of the tack wall. What a person does there, from the parts'
    // own laws (KnightStablesTimes, the shared obstacle clock):
    //   - the loft's hatches: wait clear of the broom's stroke (2.8 m south of the lid) and cross when the lid has just shut,
    //     with time to spare before it opens again ("stables_hatch_go").
    //   - a fall into a stall: to the stall ladder north of the hatch, Grab and up it ("stables_pit").
    //   - the training knights: to a knight at home that this bot has not seen stray (a knight seen leaping to a spot that
    //     is not its south pad is remembered as the stray till another is seen straying - what a person in the yard sees;
    //     never TrainingKnight.Wild), onto its step and its top by two jumps, still at its middle while it leaps, off to the
    //     south once it stands on its south pad; a knight away is waited for 3.3 m north of its pad, out of its landing
    //     stomp ("stables_knight_*", "stables_stray_seen").
    //   - the forge stair: round the rail's south end first ("stables_stair").
    //   - the gutter: to its compartment's sweep's ladder, Grab and up it when its chimney will be quiet as it tops out
    //     ("stables_gutter").
    //   - the roof landing, the ridge catwalk and the forge chimneys' sparks: PawnRushBotRunner.StablesRoof.cs.
    // The tack wall is a climb leg of the route: PawnRushBotRunner.RouteClimb.cs (its gate: the straps' lifts). The step acts
    // only while the section is walked by the route's rules (RouteOnly); -botNoStables: the route's rules as before.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoStables = Array.IndexOf(BotPlayConfig.Args, "-botNoStables") >= 0;

        sealed class StablesRun
        {
            public int Hatch = -1, Knight = -1, Hatches, Pits, Rides, Jumps;
            public int Stray = -1;                // the knight this bot last saw stray (-1: none seen)
            public int Spark = -1, Sparks;        // the chimney it has set off past (StablesRoof)
            public int BuckRow = -1, BuckLane = -1, BuckStep = -1;
            public bool Crossing, InPit, OnTop, OffLogged, Stair, InGutter, Roof, Back, GutterWait;
            public float CrossAt, NextJump, PickAt = -99f, TopAt = -1f, PitAt, Wait = -1f, SparkWait = -1f;
        }

        sealed class Stables
        {
            public Transform Frame;
            public TrainingKnight[] Knights;   // by index (null: missing)
            public BuckingKnights Buck;        // the gatehouse bridge's rows (null: missing)
        }

        readonly Dictionary<Bot, StablesRun> stablesRuns = new Dictionary<Bot, StablesRun>();
        readonly Dictionary<int, Stables> stablesBy = new Dictionary<int, Stables>();
        readonly Dictionary<int, object> stablesSections = new Dictionary<int, object>();

        Stables StablesIn(int si)
        {
            var s = round.Sections[si];
            if (stablesBy.TryGetValue(si, out var st) && stablesSections.TryGetValue(si, out var was) && ReferenceEquals(was, s)) return st;
            var ks = s != null ? s.GetComponent<KnightStablesSection>() : null;
            st = null;
            if (ks != null)
            {
                st = new Stables { Frame = ks.transform, Knights = new TrainingKnight[KT.PadNorth.Length], Buck = ks.GetComponentInChildren<BuckingKnights>(true) };
                foreach (var k in ks.GetComponentsInChildren<TrainingKnight>(true))
                    if (k != null && k.Index >= 0 && k.Index < st.Knights.Length) st.Knights[k.Index] = k;
            }
            stablesBy[si] = st;
            stablesSections[si] = s;
            return st;
        }

        // The section is walked by the route's rules (no eyes, no planner, or its map knows no way across).
        bool RouteWalked(int si, int team) => world == null || world.Way == null || RouteOnly(si, team);

        static Vector3 StFlat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        void StablesEnd(Bot b) => stablesRuns.Remove(b);

        StablesRun StablesRunOf(Bot b)
        {
            if (!stablesRuns.TryGetValue(b, out var r)) stablesRuns[b] = r = new StablesRun();
            return r;
        }

        // One frame of a bot in the stables: true when it has set the input.
        bool StablesStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoStables || b.Pawn == null || b.Pawn.Hips == null || b.InCorridor || round == null || b.Section < 0 || b.Section >= round.Sections.Count)
            {
                StablesEnd(b);
                return false;
            }
            if (KitchenPansStep(b, clock, ref input)) return true;   // (왕궁 주방's pans: .KitchenPans.cs)
            var s = StablesIn(b.Section);
            if (s == null || !RouteWalked(b.Section, b.Team))
            {
                StablesEnd(b);
                return false;
            }
            var pawn = b.Pawn;
            var feet = s.Frame.InverseTransformPoint(pawn.Hips.position - Vector3.up * pawn.standHeight);
            var r = StablesRunOf(b);
            if (StablesPit(b, s, r, pawn, feet, clock, ref input)) return true;
            if (StablesHatches(b, s, r, pawn, feet, clock, ref input)) return true;
            if (StablesKnights(b, s, r, pawn, feet, clock, ref input)) return true;
            if (StablesStair(b, s, r, pawn, feet, clock, ref input)) return true;
            if (StablesRoof(b, s, r, pawn, feet, clock, ref input)) return true;
            if (StablesBuck(b, s, r, pawn, feet, clock, ref input)) return true;
            if (StablesGutter(b, s, r, pawn, feet, clock, ref input)) return true;
            return false;
        }

        // A walk (section frame) toward `to` at the section's level: slow within `slowIn` m; the aim `face` once there.
        void StWalk(Stables s, Vector3 feet, Vector3 to, Vector3 face, float slowIn, bool sprint, ref PawnInput input)
        {
            var d = StFlat(to - feet);
            float dist = d.magnitude;
            input = default;
            if (dist > .12f)
            {
                var dir = d / dist;
                input.move = s.Frame.TransformDirection(dir) * Mathf.Clamp(dist / Mathf.Max(.1f, slowIn), .35f, 1f);
                input.aim = s.Frame.TransformDirection(dir);
                input.sprint = sprint && dist > slowIn;
            }
            else input.aim = s.Frame.TransformDirection(face);
        }

        // ------------------------------------------------------------------ the loft's hatches

        bool StablesHatches(Bot b, Stables s, StablesRun r, RagdollPawn pawn, Vector3 feet, float clock, ref PawnInput input)
        {
            bool loft = feet.y > KS.LoftY - .7f && feet.y < KS.LoftY + 1.6f && feet.x > KS.WalkX0 - .4f && feet.x < KS.WalkX1 + .4f
                        && feet.z > KS.StackZ0 - 1f && feet.z < KT.HatchZ[KT.HatchZ.Length - 1] + 2f;
            if (!loft) { r.Crossing = false; r.Hatch = -1; return false; }
            // the next hatch not yet crossed (the stall ladder's top comes out 0.4 m north of its lid: past it)
            int i = -1;
            for (int k = 0; k < KT.HatchZ.Length; k++)
                if (feet.z < KT.HatchZ[k] + KT.HatchL * .5f + .2f) { i = k; break; }
            if (i < 0) { r.Crossing = false; r.Hatch = -1; return false; }
            float h0 = KT.HatchZ[i] - KT.HatchL * .5f, h1 = KT.HatchZ[i] + KT.HatchL * .5f, waitZ = h0 - 2.8f, clearZ = h1 + .35f;
            float laneX = Mathf.Clamp(-35.6f + (b.Index % 4) * .65f, KS.LadderX + .4f, KS.WalkX1 - .45f);
            if (r.Hatch != i) { r.Hatch = i; r.Crossing = false; r.Wait = -1f; }
            if (pawn.State != PawnState.Active) return false;
            if (r.Crossing)
            {
                if (feet.z >= clearZ) { r.Crossing = false; return false; }
                StWalk(s, feet, new Vector3(laneX, feet.y, clearZ + 1.5f), Vector3.forward, .1f, true, ref input);
                return true;
            }
            if (feet.z < waitZ - .6f) return false;   // (the route's rules up to the waiting spot)
            double now = ObstacleClock.Now;
            float u = (float)KT.Mod(now - KT.HatchAt[i], KT.HatchCycle);
            // seconds the lid still lies shut: the rest of its shut spell and the next creak (shut, rattling)
            float shutLeft = u >= KT.Creak + KT.LidOpen ? KT.HatchCycle - u + KT.Creak : u < KT.Creak ? KT.Creak - u : 0f;
            float need = (clearZ - feet.z) / 3.2f + .5f;
            bool atWait = Mathf.Abs(feet.z - waitZ) < .45f && Mathf.Abs(feet.x - laneX) < .5f;
            if ((atWait || feet.z > waitZ + .3f) && shutLeft >= need && pawn.Grounded)
            {
                r.Crossing = true;
                r.CrossAt = clock;
                r.Hatches++;
                log.Line("stables_hatch_go", clock).S("bot", b.Name).I("hatch", i).F("shut_left", shutLeft, "0.##").F("need", need, "0.##")
                   .F("waited", r.Wait >= 0f ? clock - r.Wait : 0f, "0.#").F("z", feet.z, "0.#").End();
                StWalk(s, feet, new Vector3(laneX, feet.y, clearZ + 1.5f), Vector3.forward, .1f, true, ref input);
                return true;
            }
            if (atWait && r.Wait < 0f) r.Wait = clock;
            // back (or on) to the waiting spot, out of the broom's stroke
            StWalk(s, feet, new Vector3(laneX, feet.y, waitZ), Vector3.forward, .8f, false, ref input);
            return true;
        }

        // ------------------------------------------------------------------ a fall into a stall: its ladder

        bool StablesPit(Bot b, Stables s, StablesRun r, RagdollPawn pawn, Vector3 feet, float clock, ref PawnInput input)
        {
            int i = -1;
            if (feet.x > KS.PitX0 - .4f && feet.x < KS.PitX1 + .4f && feet.y > KS.StallHay - 1.5f && feet.y < KS.LoftY - .9f)
                for (int k = 0; k < KT.HatchZ.Length; k++)
                    if (Mathf.Abs(feet.z - KT.HatchZ[k]) < KS.PitHalf + .4f) { i = k; break; }
            bool wall = pawn.Climbing || pawn.ToppingOut;
            if (i < 0 && !(wall && r.InPit)) { r.InPit = false; return false; }
            var into = s.Frame.TransformDirection(Vector3.right);
            if (wall)
            {
                input = default;
                input.move = into;
                input.aim = into;
                input.grab = true;
                return true;
            }
            if (!r.InPit)
            {
                r.InPit = true;
                r.PitAt = clock;
                r.Pits++;
                log.Line("stables_pit", clock).S("bot", b.Name).I("stall", i).V("at", feet).End();
            }
            if (pawn.State != PawnState.Active || !pawn.Grounded) return false;
            float h1 = KT.HatchZ[i] + KT.HatchL * .5f;
            var foot = new Vector3(KS.LadderX - .42f, feet.y, h1 + KS.LadderHole * .5f);
            // (east of the ladder - its block stands from h1 to h1 + LadderHole - round its south end first: s5 had bots
            // walk into its east face for a minute)
            if (feet.x > KS.LadderX - .3f && feet.z > h1 - .45f)
            {
                StWalk(s, feet, new Vector3(Mathf.Max(feet.x, KS.LadderX + .5f), feet.y, h1 - .65f), Vector3.back, .3f, false, ref input);
                return true;
            }
            if (feet.x > KS.LadderX - .3f)
            {
                StWalk(s, feet, new Vector3(KS.LadderX - .6f, feet.y, h1 - .65f), Vector3.left, .3f, false, ref input);
                return true;
            }
            if (StFlat(foot - feet).magnitude > .25f)
            {
                StWalk(s, feet, foot, Vector3.right, .6f, false, ref input);
                return true;
            }
            input = default;
            input.aim = into;
            if (pawn.Stamina < .62f) return true;   // (4.2 m of ladder: half the bar and a little)
            input.move = into;
            input.grab = true;
            return true;
        }

        // ------------------------------------------------------------------ the training knights

        // A knight's phase now and seconds into its ride (KnightStablesTimes.Ride on the knight's own clock).
        static int KnightPhase(TrainingKnight k, out double u, out Vector3 at, out float left)
        {
            u = Time.timeAsDouble - k.RideAt;
            return KT.Ride(k.Index, u, k.Spot, out at, out left);
        }

        bool OnKnightTop(Stables s, TrainingKnight k, Vector3 feet, out Vector3 baseL)
        {
            baseL = s.Frame.InverseTransformPoint(k.transform.position);
            var d = feet - baseL;
            return StFlat(d).magnitude <= KS.KnTopD * .5f + .2f && d.y >= KS.KnTop - .35f && d.y <= KS.KnTop + 1.4f;
        }

        // Others standing on a knight's top (they set it off within KnMount).
        int KnightRiders(Stables s, TrainingKnight k, Bot self)
        {
            int n = 0;
            foreach (var o in bots)
            {
                if (o == self || o.Pawn == null || o.Pawn.Hips == null) continue;
                var f = s.Frame.InverseTransformPoint(o.Pawn.Hips.position - Vector3.up * o.Pawn.standHeight);
                if (OnKnightTop(s, k, f, out _)) n++;
            }
            return n;
        }

        bool StablesKnights(Bot b, Stables s, StablesRun r, RagdollPawn pawn, Vector3 feet, float clock, ref PawnInput input)
        {
            // On a knight's top: still at its middle while it waits and leaps; off once it stands on its south pad.
            for (int k = 0; k < s.Knights.Length; k++)
            {
                var kn = s.Knights[k];
                if (kn == null || !OnKnightTop(s, kn, feet, out var baseL)) continue;
                int p = KnightPhase(kn, out _, out _, out float left);
                if (!r.OnTop)
                {
                    r.OnTop = true;
                    r.OffLogged = false;
                    r.TopAt = clock;
                    r.Knight = k;
                    log.Line("stables_knight_on", clock).S("bot", b.Name).I("knight", k).I("phase", p).B("seen_stray", k == r.Stray).I("jumps", r.Jumps).End();
                }
                if (pawn.State != PawnState.Active) return true;
                bool landed = p == 3 || p == 4;
                if (p == 0 && k == r.Stray)
                {
                    // (the one it saw stray, at home: off it to the north before it sets off, and another one)
                    StWalk(s, feet, new Vector3(baseL.x, feet.y, baseL.z + 3.4f), Vector3.forward, .1f, false, ref input);
                    return true;
                }
                if (!landed)
                {
                    // (its middle: a rider at the rim is thrown off by the leap's turn)
                    StWalk(s, feet, new Vector3(baseL.x, feet.y, baseL.z), Vector3.back, .9f, false, ref input);
                    if (StFlat(baseL - feet).magnitude < .35f) input.move = Vector3.zero;
                    return true;
                }
                bool south = kn.Spot < 0;
                if (!r.OffLogged)
                {
                    r.OffLogged = true;
                    if (south) r.Rides++;
                    log.Line("stables_knight_off", clock).S("bot", b.Name).I("knight", k).B("south", south).I("phase", p).F("left", left, "0.##")
                       .F("ride_s", clock - r.TopAt, "0.#").End();
                }
                // south of its pad (the route goes on from there); a stray's spot: back north into the yard, to try again
                var off = south ? new Vector3(baseL.x, feet.y, baseL.z - 3.4f) : new Vector3(baseL.x, feet.y, baseL.z + 3.4f);
                StWalk(s, feet, off, south ? Vector3.back : Vector3.forward, .1f, false, ref input);
                if (p == 4 && left < .5f && pawn.Grounded) input.jump = true;   // (about to leap back: off it now)
                return true;
            }
            if (r.OnTop) { r.OnTop = false; r.Knight = -1; r.PickAt = -99f; }
            StablesWatchKnights(b, s, r, feet, clock);
            // The north yard round the pads.
            bool yard = feet.z > KS.DitchZ1 + .05f && feet.z < 64f && Mathf.Abs(feet.x) < 13.5f && feet.y < 1.4f && feet.y > -.6f;
            if (!yard) { r.Knight = -1; return false; }
            if (pawn.State != PawnState.Active) return false;
            // the knight to take: soonest home, not the stray, fewest takers; picked again each second
            if (r.Knight < 0 || clock - r.PickAt > 1f)
            {
                int best = -1;
                float bestCost = float.MaxValue;
                for (int k = 0; k < s.Knights.Length; k++)
                {
                    var kn = s.Knights[k];
                    if (kn == null || k == r.Stray) continue;
                    int p = KnightPhase(kn, out double u, out _, out _);
                    float back = p == 0 ? 0f : (float)(KT.KnRide - u);
                    int takers = 0;
                    foreach (var kv in stablesRuns) if (kv.Key != b && kv.Value.Knight == k) takers++;
                    var pad = new Vector3(KT.PadNorth[k].x, 0f, KT.PadNorth[k].y);
                    float cost = StFlat(pad - feet).magnitude / 2.5f + back + 2.5f * Mathf.Max(0, takers - 1) + (k == r.Knight ? -.5f : 0f);
                    if (cost < bestCost) { bestCost = cost; best = k; }
                }
                if (best != r.Knight && best >= 0)
                    log.Line("stables_knight_pick", clock).S("bot", b.Name).I("knight", best).F("cost", bestCost, "0.#").End();
                r.Knight = best;
                r.PickAt = clock;
            }
            if (r.Knight < 0)
            {
                // (every knight the one seen stray or missing: wait north of the middle pad)
                StWalk(s, feet, new Vector3(KT.PadNorth[1].x, feet.y, KT.PadNorth[1].y + 3.3f), Vector3.back, .8f, false, ref input);
                return true;
            }
            var knight = s.Knights[r.Knight];
            int phase = KnightPhase(knight, out _, out _, out _);
            var centre = new Vector3(KT.PadNorth[r.Knight].x, 0f, KT.PadNorth[r.Knight].y);
            var waitAt = centre + new Vector3((b.Index % 3 - 1) * 1.1f, 0f, 3.3f);
            float dist = StFlat(centre - feet).magnitude;
            bool onStep = feet.y > KS.KnStep - .25f && dist < KS.KnStepD * .5f + .2f;
            // away, leaving, or someone on it about to set it off before this one is up: wait out of its stomp
            bool home = phase == 0 && (onStep || KnightRiders(s, knight, b) == 0);
            if (!home)
            {
                StWalk(s, feet, new Vector3(waitAt.x, feet.y, waitAt.z), Vector3.back, .8f, false, ref input);
                return true;
            }
            // from the north: to the waiting spot first, then straight at the knight's middle; a jump onto its step, one onto
            // its top
            if (dist > 3.6f)
            {
                StWalk(s, feet, new Vector3(waitAt.x, feet.y, waitAt.z), Vector3.back, .8f, false, ref input);
                return true;
            }
            StWalk(s, feet, new Vector3(centre.x, feet.y, centre.z), Vector3.back, 1.2f, false, ref input);
            if (!pawn.Grounded) return true;
            bool jump = onStep ? dist <= KS.KnTopD * .5f + .55f : dist <= KS.KnStepD * .5f + .55f;
            if (jump && clock >= r.NextJump)
            {
                input.jump = true;
                r.NextJump = clock + .75f;
                r.Jumps++;
            }
            return true;
        }

        // What a person in the yard (or on the ramp above it, or riding) sees: a knight leaping, or standing, at a spot that
        // is not its south pad is the stray - remembered till another one is seen straying (the stray changes when it comes
        // home). Its leap's end is in sight from its start (the knight turns toward it).
        void StablesWatchKnights(Bot b, Stables s, StablesRun r, Vector3 feet, float clock)
        {
            bool sees = feet.z > KS.DitchZ0 - 12f && feet.z < 72f && feet.x > -24f && feet.x < 26f && feet.y < 8f;
            if (!sees) return;
            for (int k = 0; k < s.Knights.Length; k++)
            {
                var kn = s.Knights[k];
                if (kn == null || k == r.Stray || kn.Spot < 0) continue;
                int p = KnightPhase(kn, out _, out _, out _);
                if (p < 2) continue;
                r.Stray = k;
                log.Line("stables_stray_seen", clock).S("bot", b.Name).I("knight", k).I("phase", p).V("at", feet).End();
            }
        }

        // ------------------------------------------------------------------ the forge stair's foot

        // The route's line from the ring's south-east gate to the stair's foot meets the rail's south end (x 26.3 - 26.5 from z
        // 24, 1.1 m high there): round it, to a point south-west of the foot, and the route's rules up the stair from there.
        bool StablesStair(Bot b, Stables s, StablesRun r, RagdollPawn pawn, Vector3 feet, float clock, ref PawnInput input)
        {
            float ring = new Vector2(feet.x - KS.RingX, feet.z - KS.RingZ).magnitude;
            bool west = feet.x > 12f && feet.x < KS.StairX0 - .15f && feet.z > KS.StairZ0 - .9f && feet.z < 37f && feet.y < .9f && feet.y > -.5f
                        && ring > KS.RingR + .4f;
            if (!west) { r.Stair = false; return false; }
            if (pawn.State != PawnState.Active) return false;
            if (!r.Stair)
            {
                r.Stair = true;
                log.Line("stables_stair", clock).S("bot", b.Name).V("at", feet).End();
            }
            // (south of the rail's end by a body and more: from there the route's next point up the stair is clear of it)
            StWalk(s, feet, new Vector3(KS.StairX0 + .5f, feet.y, KS.StairZ0 - 1.6f), Vector3.right, .3f, false, ref input);
            return true;
        }

        // ------------------------------------------------------------------ the gutter: the sweep's ladders

        bool StablesGutter(Bot b, Stables s, StablesRun r, RagdollPawn pawn, Vector3 feet, float clock, ref PawnInput input)
        {
            bool gutter = feet.x > KS.EastX0 + .1f && feet.x < KS.CatX0 - .6f && feet.z > KS.LandZ0 + .2f && feet.z < KS.CatZ1
                          && feet.y > KS.EaveY - .6f && feet.y < KS.RoofY - 1.2f;
            bool wall = pawn.Climbing || pawn.ToppingOut;
            if (!gutter && !(wall && r.InGutter)) { r.InGutter = false; return false; }
            var into = s.Frame.TransformDirection(Vector3.right);
            if (wall)
            {
                input = default;
                input.move = into;
                input.aim = into;
                input.grab = true;
                return true;
            }
            // its compartment (between the gutter's walls) and that one's ladder
            float ladder = KT.ChimneyZ[0];
            for (int k = 0; k < KT.ChimneyZ.Length; k++)
            {
                float lo = k == 0 ? KS.LandZ0 : KS.GutterWalls[k], hi = k + 1 < KS.GutterWalls.Length ? KS.GutterWalls[k + 1] : KS.CatZ1;
                if (feet.z >= lo && feet.z < hi) { ladder = KT.ChimneyZ[k]; break; }
            }
            if (!r.InGutter)
            {
                r.InGutter = true;
                log.Line("stables_gutter", clock).S("bot", b.Name).F("ladder_z", ladder, "0.#").V("at", feet).End();
            }
            if (pawn.State != PawnState.Active || !pawn.Grounded) return false;
            var foot = new Vector3(KS.GutterX1 - .38f, feet.y, ladder);
            if (StFlat(foot - feet).magnitude > .25f)
            {
                StWalk(s, feet, foot, Vector3.right, .6f, false, ref input);
                return true;
            }
            input = default;
            input.aim = into;
            if (pawn.Stamina < .45f) return true;
            // (its chimney quiet as it tops out onto the catwalk - about 2.4 s up the 60-degree roof - and for the run out of
            // the gust's 3 m after: a person watches the vent; StablesRoof runs it on north from the top)
            int ci = Array.IndexOf(KT.ChimneyZ, ladder);
            double now = ObstacleClock.Now;
            if (ci >= 0 && !ChimneyQuiet(ci, now + 2.2, now + 3.9))
            {
                if (!r.GutterWait) { r.GutterWait = true; log.Line("stables_gutter_wait", clock).S("bot", b.Name).I("chimney", ci).End(); }
                return true;
            }
            r.GutterWait = false;
            input.move = into;
            input.grab = true;
            return true;
        }
    }
}
