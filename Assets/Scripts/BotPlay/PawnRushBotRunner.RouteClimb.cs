using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;
using KS = ChessFight.PawnRush.KnightStablesBuilder;
using KT = ChessFight.PawnRush.KnightStablesTimes;
using RB = ChessFight.PawnRush.RookRampartBuilder;
using RT = ChessFight.PawnRush.RookRampartTimes;

namespace ChessFight.BotPlay
{
    // A climb on a route-walked section's way (a section whose way map knows no way across - the way pilot climbs by its own
    // map's climb links). The route's rules never hold Grab, and the pawn climbs only while Grab is held and its move goes
    // into a face (RagdollPawn.UpdateClimb): at a leg of the route that goes up a face the bots stood at its foot until the
    // rescue - s2 (12-19): every bot of 룩 성벽길 at siege ladder 4 (12 rescues) and at the king's banner (10), 6 of 나이트
    // 마구간's at the tack wall. A climb leg: a leg of the route that rises 1.5 m or more and at least 1.2 m for every metre
    // it goes across; its face is the way the leg goes across (a leg straight up: the way the next one goes on, else the way
    // the last one came). A person lines up with the leg's foot, walks into the face and holds Grab while there is a face to
    // hold within reach (no Grab without one: it would take hold of a pawn), till it stands on top. A leg whose face has a
    // law (KnightStablesTimes, RookRampartTimes) is gone up when it lets a climb through ("route_climb_go"): the tack wall's
    // middle column when no strap the climber is on is lifted on the way up; a siege ladder right after it stands again (and
    // not waited for south of its foot, where it falls); the king's banner in the calm after a gust (waited for beside it).
    // On a section with no such law a leg is taken once the bot has stood 3 s without progress (a leg the route's rules
    // walk up - a lift, a pad - is never touched). -botNoRouteClimb: the route's rules as before.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoRouteClimb = Array.IndexOf(BotPlayConfig.Args, "-botNoRouteClimb") >= 0;
        const float ClimbRise = 1.5f, ClimbSteep = 1.2f, ClimbSide = 4.6f, ClimbReach = .9f, ClimbPress = 2.5f;

        sealed class ClimbLeg
        {
            public int Index;
            public Vector3 A, B, Into;    // world; Into level, unit
            public float Across;          // m from A to B along Into
        }

        sealed class RouteClimbRun
        {
            public ClimbLeg Leg;
            public int Phase;             // 0 to the foot's line, 1 into the face
            public bool Wall, Went, Pressing, Hanging;
            public Vector3 Spot;          // the spot it climbs from (world)
            public float PhaseAt, Since, LatchedAt = -99f, Peak;
            public int Tries, Latches, Offs;
        }

        readonly Dictionary<long, List<ClimbLeg>> climbLegs = new Dictionary<long, List<ClimbLeg>>();
        readonly Dictionary<Bot, RouteClimbRun> climbRuns = new Dictionary<Bot, RouteClimbRun>();
        readonly Dictionary<Bot, float> climbSkip = new Dictionary<Bot, float>();   // a leg with no face seen: not before then
        readonly RaycastHit[] climbHits = new RaycastHit[16];

        static Vector3 ClFlat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        List<ClimbLeg> ClimbLegs(int si, int team)
        {
            long key = si * 4L + team;
            if (climbLegs.TryGetValue(key, out var legs)) return legs;
            legs = new List<ClimbLeg>();
            var route = Route(si, team);
            for (int i = 1; i < route.Count; i++)
            {
                Vector3 a = route[i - 1], c = route[i], d = ClFlat(c - a);
                float rise = c.y - a.y, across = d.magnitude;
                if (rise < ClimbRise || rise < ClimbSteep * across) continue;
                var into = across > .3f ? d / across : Vector3.zero;
                if (into == Vector3.zero && i + 1 < route.Count)
                {
                    var n = ClFlat(route[i + 1] - c);
                    if (n.magnitude > .3f) into = n.normalized;
                }
                if (into == Vector3.zero && i >= 2)
                {
                    var p = ClFlat(a - route[i - 2]);
                    if (p.magnitude > .3f) into = p.normalized;
                }
                if (into == Vector3.zero) continue;
                legs.Add(new ClimbLeg { Index = i, A = a, B = c, Into = into, Across = Mathf.Max(0f, Vector3.Dot(d, into)) });
            }
            climbLegs[key] = legs;
            return legs;
        }

        void RouteClimbEnd(Bot b, float clock, string why)
        {
            if (!climbRuns.TryGetValue(b, out var c)) return;
            climbRuns.Remove(b);
            if (c.Leg != null && (c.Latches > 0 || c.Went))
                log.Line("route_climb_end", clock).S("bot", b.Name).I("sec", b.Section).I("leg", c.Leg.Index).S("why", why).I("tries", c.Tries)
                   .I("latches", c.Latches).I("offs", c.Offs).F("secs", clock - c.Since, "0.#").End();
        }

        // A face to climb ahead of the bot (as the pawn's own rays judge one: steep, not NoClimb, not grab-only, not a body
        // that moves by itself), within `reach` of its chest.
        bool ClimbFaceAhead(RagdollPawn pawn, Vector3 feet, Vector3 into, float reach)
        {
            for (int k = 0; k < 3; k++)
            {
                var from = feet + Vector3.up * (.75f + .3f * k);
                int n = Physics.RaycastNonAlloc(new Ray(from, into), climbHits, reach, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                bool ok = false;
                for (int i = 0; i < n; i++)
                {
                    var h = climbHits[i];
                    var rb = h.collider.attachedRigidbody;
                    if (rb != null && !rb.isKinematic) continue;   // (a pawn, a loose thing)
                    if (h.collider.GetComponentInParent<RagdollPawn>() != null || h.distance >= best) continue;
                    best = h.distance;
                    ok = !NoClimbSurface.Blocks(h.collider) && !GrabOnlySurface.Marks(h.collider) && Mathf.Abs(h.normal.y) <= .57f;
                }
                if (ok) return true;
            }
            return false;
        }

        bool RouteClimbStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoRouteClimb || b.Pawn == null || b.Pawn.Hips == null || b.InCorridor || round == null || b.Section < 0
                || b.Section >= round.Sections.Count || !RouteWalked(b.Section, b.Team))
            {
                RouteClimbEnd(b, clock, "off");
                return false;
            }
            var pawn = b.Pawn;
            var feet = pawn.Hips.position - Vector3.up * pawn.standHeight;
            climbRuns.TryGetValue(b, out var run);
            bool wall = pawn.Climbing || pawn.ToppingOut;
            if (wall)
            {
                if (run == null || run.Leg == null || (run.Phase != 1 && !run.Wall)) return false;   // (someone else's climb: the vault's, the stables')
                if (!run.Wall)
                {
                    run.Wall = true;
                    run.Latches++;
                    run.LatchedAt = clock;
                    run.Peak = feet.y;
                    log.Line("route_climb_latch", clock).S("bot", b.Name).I("sec", b.Section).I("leg", run.Leg.Index).V("at", feet)
                       .F("stamina", pawn.Stamina, "0.##").I("try", run.Tries).End();
                }
                run.Peak = Mathf.Max(run.Peak, feet.y);
                input = default;
                input.move = ClimbHang(b, run, feet, clock) ? Vector3.zero : run.Leg.Into;
                input.aim = run.Leg.Into;
                input.grab = true;
                return true;
            }
            if (run != null && run.Wall)
            {
                run.Wall = false;
                run.Offs++;
                run.Phase = 0;
                run.PhaseAt = clock;
                log.Line("route_climb_off", clock).S("bot", b.Name).I("sec", b.Section).I("leg", run.Leg.Index).F("peak", run.Peak - run.Leg.A.y, "0.#")
                   .F("wall_s", clock - run.LatchedAt, "0.#").S("state", pawn.State.ToString()).End();
            }
            if (pawn.State != PawnState.Active || !pawn.Grounded) return false;   // (down, or in the air: its own way)
            // the leg it stands at the foot of
            ClimbLeg leg = null;
            float legAlong = 0f, legSide = 0f, bestScore = float.MaxValue;
            foreach (var l in ClimbLegs(b.Section, b.Team))
            {
                var rel = ClFlat(feet - l.A);
                float along = Vector3.Dot(rel, l.Into), side = (rel - l.Into * along).magnitude;
                if (along < -3f || along > l.Across + .8f || side > ClimbSide || feet.y < l.A.y - 1.2f || feet.y > l.B.y - .7f) continue;
                float score = Mathf.Abs(feet.y - l.A.y) + side * .5f;
                if (score < bestScore) { bestScore = score; leg = l; legAlong = along; legSide = side; }
            }
            if (leg == null) { RouteClimbEnd(b, clock, run != null && run.Leg != null && feet.y > run.Leg.B.y - 1f ? "top" : "away"); return false; }
            bool gated = ClimbGate(b, leg, ObstacleClock.Now, out bool go, out var spot, out var waitAt);
            if (gated)
            {
                // (judged for the moment it will be at the face: the walk from here to the foot and a latch)
                float lead = run != null && run.Leg == leg && run.Phase == 1 ? .2f : ClFlat(spot - feet).magnitude / 2.2f + .4f;
                ClimbGate(b, leg, ObstacleClock.Now + lead, out go, out _, out _);
                // (one at a time up a face: the next once the one before has been on it 0.9 s - s7 had two on the tack
                // wall's middle column at once, and four shoving at its foot)
                if (go && !(run != null && run.Leg == leg && run.Phase == 1 && run.Pressing) && ClimbLegBusy(b, leg, clock, spot)) go = false;
            }
            if (run == null || run.Leg != leg)
            {
                // (a leg with no law: only once the route's rules have stood still at it, and a face in sight)
                if (!gated && (Time.time - b.ProgressAt < 3f || (climbSkip.TryGetValue(b, out float skip) && clock < skip))) return false;
                if (run != null) RouteClimbEnd(b, clock, "next");
                climbRuns[b] = run = new RouteClimbRun { Leg = leg, Since = clock, PhaseAt = clock };
                log.Line("route_climb_start", clock).S("bot", b.Name).I("sec", b.Section).I("leg", leg.Index).V("at", feet).B("gated", gated)
                   .F("along", legAlong, "0.#").F("side", legSide, "0.#").End();
            }
            run.Spot = spot;
            var right = Vector3.Cross(Vector3.up, leg.Into);
            var relS = ClFlat(feet - spot);
            float alongS = Vector3.Dot(relS, leg.Into), sideS = Vector3.Dot(relS, right);
            input = default;
            input.aim = leg.Into;
            if (!go)
            {
                // not now: at the spot the law gives to wait on
                var dw = ClFlat(waitAt - feet);
                if (dw.magnitude > .25f)
                {
                    input.move = dw.normalized * Mathf.Clamp(dw.magnitude / .8f, .35f, 1f);
                    input.aim = dw.magnitude > .5f ? dw.normalized : leg.Into;
                }
                run.Phase = 0;
                run.Pressing = false;
                return true;
            }
            if (run.Phase == 1 && (Mathf.Abs(sideS) > .6f || clock - run.PhaseAt > ClimbPress))
            {
                run.Phase = 0;
                run.PhaseAt = clock;
                run.Pressing = false;
            }
            if (run.Phase == 0)
            {
                if (Mathf.Abs(sideS) <= .25f && alongS <= .4f)
                {
                    run.Phase = 1;
                    run.PhaseAt = clock;
                    run.Tries++;
                }
                else
                {
                    // to the foot's line, square in front of the face (past the foot - under a leaning ladder, against the
                    // wall behind it -: back out to a step before the foot first)
                    var to = alongS > .4f ? spot - leg.Into * .3f : spot + leg.Into * Mathf.Max(alongS, -1.5f);
                    var d = ClFlat(to - feet);
                    if (d.magnitude > .08f) input.move = d.normalized * Mathf.Clamp(d.magnitude / .6f, .35f, 1f);
                    return true;
                }
            }
            // into the face; Grab once there is one within reach (a leg with no law: only toward a face it can see - never
            // a walk off an edge after a face that is not there)
            if (!gated && !run.Pressing && !ClimbFaceAhead(pawn, feet, leg.Into, 2.2f))
            {
                climbSkip[b] = clock + 5f;
                RouteClimbEnd(b, clock, "no_face");
                return false;
            }
            if (pawn.Stamina < Mathf.Min(.95f, (leg.B.y - leg.A.y) / 1.2f / 8f + .15f) && !run.Went) return true;
            input.move = (leg.Into - right * Mathf.Clamp(sideS, -.3f, .3f)).normalized;
            input.grab = ClimbFaceAhead(pawn, feet, leg.Into, ClimbReach);
            if (input.grab) run.Pressing = true;
            if (input.grab && !run.Went)
            {
                run.Went = true;
                if (gated)
                    log.Line("route_climb_go", clock).S("bot", b.Name).I("sec", b.Section).I("leg", leg.Index).F("t", (float)ObstacleClock.Now, "0.##").End();
            }
            return true;
        }

        // A climb of column `col` latched at `t0`, simulated as ClimbHang climbs it: through without a strap the body is on
        // (its feet + 0.1 to + 1.6 m) being away, its chest past the top in 7 s (the stamina: 8 s of hanging).
        static bool TackClimbs(int col, double t0)
        {
            float up = (float)ChessFight.Network.RoyalVaultRules.ClimbUpSpeed, top = KS.TowerY - KS.RoofY - 1f, h = 0f;
            const float dt = .05f;
            for (float t = 0f; t < 7f; t += dt)
            {
                if (h >= top) return true;
                double at = t0 + t;
                for (int row = 0; row < KT.TackRows; row++)
                {
                    float y0 = row * KS.RowH, y1 = y0 + KS.RowH;
                    if (y1 - .02f > h + .1f && y0 + .12f < h + 1.6f && KT.Tack(col, row, at) == 2) return false;
                }
                int next = (int)((h + 1.95f) / KS.RowH);
                bool hang = next < KT.TackRows && (KT.Tack(col, next, at) != 0 || KT.Tack(col, next, at + .8) == 2);
                if (!hang) h += up * dt;
            }
            return h >= top;
        }

        // Someone else going up this leg: pressing into its face, or on it for under 0.9 s.
        bool ClimbLegBusy(Bot b, ClimbLeg leg, float clock, Vector3 spot)
        {
            foreach (var kv in climbRuns)
            {
                if (kv.Key == b || kv.Value.Leg != leg) continue;
                var o = kv.Value;
                if (ClFlat(o.Spot - spot).magnitude > 1.5f) continue;   // (another face of the leg: a siege ladder beside it)
                if (o.Wall && (clock - o.LatchedAt < .9f || o.Peak - leg.A.y < 2.2f)) return true;   // (till its feet are 2.2 m up)
                if (!o.Wall && o.Phase == 1 && o.Pressing && clock - o.PhaseAt < ClimbPress) return true;
            }
            return false;
        }

        // On the tack wall: hang still (Grab held, no move) under a strap that is hooked or away, or about to be lifted,
        // while the straps the body is on stay - climbing into an empty strap's place lets go (TackWall.Empty).
        bool ClimbHang(Bot b, RouteClimbRun run, Vector3 feetW, float clock)
        {
            var s = round.Sections[b.Section];
            var ks = s != null ? s.GetComponent<KnightStablesSection>() : null;
            if (ks == null) return false;
            var f = ks.transform.InverseTransformPoint(feetW);
            float pitch = (KS.TackX1 - KS.TackX0) / KT.TackCols, h = f.y - KS.RoofY;
            int col = Mathf.Clamp((int)((f.x - KS.TackX0) / pitch), 0, KT.TackCols - 1);
            if (f.z < KS.TowerZ0 - 1.2f || h < -.3f || h > KS.TowerY - KS.RoofY) return false;
            double now = ObstacleClock.Now;
            // the row the head goes into next (the body reaches about 1.8 m over the feet)
            int next = (int)((h + 1.95f) / KS.RowH);
            if (next >= KT.TackRows) return false;
            bool hang = KT.Tack(col, next, now) != 0 || KT.Tack(col, next, now + .8f) == 2;
            if (hang && !run.Hanging) log.Line("route_climb_hang", clock).S("bot", b.Name).I("col", col).I("row", next).F("h", h, "0.#").End();
            run.Hanging = hang;
            return hang;
        }

        // ------------------------------------------------------------------ the faces' laws

        // A climb leg with a law: whether a climb started in a moment gets through (`go`), the spot (world) it is climbed from
        // and the one it is waited for on. False: the leg has no law (go, its own foot).
        bool ClimbGate(Bot b, ClimbLeg leg, double now, out bool go, out Vector3 spot, out Vector3 waitAt)
        {
            go = true;
            spot = waitAt = leg.A;
            var s = round.Sections[b.Section];
            if (s == null) return false;
            var stables = s.GetComponent<KnightStablesSection>();
            if (stables != null) return TackGate(b, stables.transform, leg, now, out go, out spot, out waitAt);
            var rampart = s.GetComponent<RookRampartSection>();
            if (rampart != null) return RampartGate(b, rampart.transform, leg, now, out go, out spot, out waitAt);
            return false;
        }

        // The tack wall (나이트 마구간 ⑤): the straps are the only holds; the groom hooks one (0.7 s) and lifts it away for 4 s,
        // one every 1.75 s. Climbed by the middle column (the catwalk's: the west column hangs over the roof's slope, the east
        // one behind the catwalk's rail) when, from a latch 0.4 s on, no strap within the climber's reach (its feet + 0.2 to
        // + 1.8 m) is hooked or away on the whole way up at ClimbUpSpeed.
        bool TackGate(Bot b, Transform frame, ClimbLeg leg, double now, out bool go, out Vector3 spot, out Vector3 waitAt)
        {
            go = true;
            spot = waitAt = leg.A;
            var a = frame.InverseTransformPoint(leg.A);
            var c = frame.InverseTransformPoint(leg.B);
            if (Mathf.Abs(a.y - KS.RoofY) > .6f || Mathf.Abs(c.y - KS.TowerY) > .6f || a.z < KS.TowerZ0 - 4f || a.z > KS.TowerZ0) return false;
            const int col = 1;
            float pitch = (KS.TackX1 - KS.TackX0) / KT.TackCols, x = KS.TackX0 + pitch * (col + .5f);
            spot = frame.TransformPoint(new Vector3(x, KS.RoofY, KS.TowerZ0 - KS.Strap - .5f));
            // (waited for a step back from the foot, side by side on the catwalk: the foot's line clear for the one going)
            waitAt = frame.TransformPoint(new Vector3(x + (b.Index % 3 - 1) * .5f, KS.RoofY, KS.TowerZ0 - 1.9f - (b.Index % 2) * .5f));
            // (s8: every climb that went got up - hanging under a lifted strap (ClimbHang) - but a straight climb's window
            // came once in 26 s and the bots queued 30 - 95 s. Now judged as climbed: up while the strap over the head is
            // hung and stays, hanging under it else; through if no strap the body is on is lifted and it is up in 7 s)
            go = TackClimbs(col, now + .4);
            return true;
        }

        // 룩 성벽길: the siege ladders (① - each pushed off the wall every 12 s, raised again 3.2 s later; climbed right after it
        // stands, from beside its foot while it is down) and the king's banner (⑥ - both lengths blown out in each 8 s gust;
        // climbed in the calm, waited for beside it).
        bool RampartGate(Bot b, Transform frame, ClimbLeg leg, double now, out bool go, out Vector3 spot, out Vector3 waitAt)
        {
            go = true;
            spot = waitAt = leg.A;
            var a = frame.InverseTransformPoint(leg.A);
            var c = frame.InverseTransformPoint(leg.B);
            float side = (b.Index % 2 == 0 ? -1f : 1f);
            if (Mathf.Abs(a.y - RB.Mound) < .4f && a.z < RB.Face1)
            {
                int i = 0;
                for (int k = 1; k < RT.Ladders.Length; k++) if (Mathf.Abs(RT.Ladders[k] - a.x) < Mathf.Abs(RT.Ladders[i] - a.x)) i = k;
                // (the bots spread over the route's ladder and the two beside it - s9: all twelve queued at one, one climber
                // in its 12 s, 44 - 62 s each, three rescued; every one of the six reaches the same walk)
                int route = i;
                i = Mathf.Clamp(i + (b.Index % 3 == 1 ? -1 : b.Index % 3 == 2 ? 1 : 0), 0, RT.Ladders.Length - 1);
                if (i != route) side = i < route ? 1f : -1f;   // (waited for toward the route's ladder: within the leg's reach)
                float climb = RB.LadderL / (float)ChessFight.Network.RoyalVaultRules.ClimbUpSpeed + 1.2f;
                float standUp = RT.Wind + RT.Tip + RT.Lie + RT.Raise;   // 3.8 s into its cycle it leans on the wall again
                float u = RT.LadderPhase(i, now);
                // standing from standUp to the next push (PushCycle + Wind): through if the climb fits in what is left
                go = u >= standUp && RT.PushCycle + RT.Wind - u >= climb + .3f;
                spot = frame.TransformPoint(new Vector3(RT.Ladders[i], RB.Mound, RB.LadderFootZ - .55f));
                // (half way to the next ladder: s9 had 87 knock-downs among the waiters 1.4 m beside a foot)
                waitAt = frame.TransformPoint(new Vector3(RT.Ladders[i] + side * 2f, RB.Mound, RB.LadderFootZ - (i == route ? 1.1f : .3f)));
                return true;
            }
            bool lower = Mathf.Abs(a.y - RB.W3) < .5f && Mathf.Abs(c.y - RB.LedgeY) < .5f;
            bool upper = Mathf.Abs(a.y - RB.LedgeY) < .5f && Mathf.Abs(c.y - RB.GateY) < .5f;
            if ((lower || upper) && a.x < RB.GateHX0 + .5f && a.z > RB.BannerZ0 - 3f && a.z < RB.BannerZ1 + 3f)
            {
                float face = lower ? RB.GateHX0 - RB.LedgeDepth - .06f : RB.GateHX0 - .05f, length = lower ? RB.LedgeY - RB.W3 : RB.GateY - RB.LedgeY;
                float climb = length / (float)ChessFight.Network.RoyalVaultRules.ClimbUpSpeed + .9f;
                float u = (float)RT.Mod(now, RT.GustCycle), calm = RT.GustWarn + RT.GustOut + RT.GustHold + RT.GustBack;
                // flat till the next gust's warning ends (GustCycle + GustWarn): through if the climb ends before it
                go = u >= calm - .5f && RT.GustCycle + RT.GustWarn - u >= climb + .4f;
                // (the lower length: waited for on the inner wall's walk out of its swing - it swings out 40 degrees, 2.6 m at its
                // hem -, in front of its middle; the upper one: on the ledge north of the banner, which it sweeps whole)
                float z = (RB.BannerZ0 + RB.BannerZ1) * .5f + (b.Index % 3 - 1) * 1.2f;
                if (lower)
                {
                    spot = frame.TransformPoint(new Vector3(face - .45f, RB.W3, z));
                    waitAt = frame.TransformPoint(new Vector3(face - 3.3f, RB.W3, z));
                    // (behind it - in the recess under the ledge, between the banner and the wall, where a gust swung it over
                    // the bot: s14 had 4 rescues there, the back-out walking into the cloth): along the recess past the
                    // banner's nearer end, out west round it, and back to the line in front
                    var me = frame.InverseTransformPoint(b.Pawn.Hips.position - Vector3.up * b.Pawn.standHeight);
                    if (me.x > face + .02f && me.y < RB.LedgeY - 1f)
                    {
                        go = false;
                        float endZ = me.z > (RB.BannerZ0 + RB.BannerZ1) * .5f ? RB.BannerZ1 + .9f : RB.BannerZ0 - .9f;
                        bool past = me.z > RB.BannerZ1 + .6f || me.z < RB.BannerZ0 - .6f;
                        waitAt = frame.TransformPoint(past ? new Vector3(face - 1.2f, RB.W3, me.z) : new Vector3(Mathf.Min(me.x, RB.GateHX0 - .5f), RB.W3, endZ));
                    }
                }
                else
                {
                    spot = frame.TransformPoint(new Vector3(face - .45f, RB.LedgeY, RB.BannerZ1 - .8f));
                    waitAt = frame.TransformPoint(new Vector3(RB.GateHX0 - RB.LedgeDepth * .5f, RB.LedgeY, RB.BannerZ1 + 1f));
                }
                return true;
            }
            return false;
        }
    }
}
