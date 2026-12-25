using System;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.BotPlay
{
    // 왕실 금고실's bridge (beat D, R928/R929): from J1 (local z 60.65 - 66.65) three 9 m coins (middles z 71.45, 80.75, 90.05,
    // seams 0.3 m at 76.1 and 85.4) to the climb's landing (z 94.85). The coins turn fast in hashed 7 s slots of a spin and a
    // stop, either way; a dial hammer turns over each seam at 76 deg/s, its head at body height 1.53 s of a 4.74 s turn, and a
    // hit throws the pawn off the railless bridge. The route's bots walk under the heads blind: of vp9's (12-19) bridge falls
    // 43 came off coin 3's south part, inside hammer 2's reach, 39 of them 1 - 2 s after a knockdown there. Here as the game's
    // own vault test bot does it (Assets/Scripts/PawnRushEditor/RoyalVaultBotTest.cs, Hammer, its careful rule): three lanes
    // (the coins' middle line and 0.8 m either side), a front place a lane at J1's north edge (a queue on J1's ends), a place a
    // lane on each coin's middle (where the carry is least); from each a bot goes on only when the way ahead goes - the hop onto
    // a coin while the coins either side of the gap stay calm through it (rims at most 1 m/s), a hammer's zone and its seam
    // while the body's pass under the head fits inside one clear window, the way timed over the turning coins at the moments
    // the body is there (BridgeWalk) - and the next place is free; at the sprint while its stamina holds 0.6 of the bar. On a
    // coin its move is set against the coin's carry (AgainstCarry). After 15 s at one place it drops the margins (a stall
    // break). Through: on its feet on the landing. -botNoVaultBridge: the route's rules as before.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoVaultBridge = Array.IndexOf(BotPlayConfig.Args, "-botNoVaultBridge") >= 0;

        public sealed class VaultBridgeRun
        {
            public int Lane = -1, GoingGap = -1, Hops, Breaks, Goes;
            public bool Going, GoSprint, InAir;
            public float Line, GoingTo, Since, TakeoffAt = -99f, SettledOn = -99f, LastJump = -99f, HeldSince = -1f, HeldMost;
            public string Held;
        }

        const int BridgeLanes = 3;
        const float BridgePitch = .8f, BridgeWaitBack = .6f, ZoneLineBack = .6f, EdgeLineBack = 1f, BridgeSprintStamina = .6f,
                    BridgeStallBreak = 15f, BridgeTakeoffEdge = .2f, BridgeQueueNear = 1.2f;
        const double BridgeStartup = .25;
        const string CoinTurn = "coin turn";
        static readonly double[] zoneMarks = new double[4], zoneSeconds = new double[4], edgeMarks = new double[2], edgeSeconds = new double[2];

        static float LaneXOf(int q) => (float)R.BridgeCoinX + (q == 1 ? -BridgePitch : q == 2 ? BridgePitch : 0f);

        static Vector3 FrontSpotOf(int q) => new Vector3(LaneXOf(q), (float)R.Gallery, (float)R.J1Z1 - BridgeWaitBack);

        static Vector3 CoinSpotOf(int coin, int q) => new Vector3(LaneXOf(q), (float)R.Gallery, (float)R.BridgeCoinZ(coin));

        static int CoinPlaceOf(int coin, int q) => coin * BridgeLanes + q;

        static Vector3 J1QueueOf(Bot b) =>
            new Vector3((b.Index % 2 == 0 ? -1f : 1f) * (3.8f + 1.1f * (b.Index / 2 % 3)), (float)R.Gallery, (float)R.J1Z1 - 1.25f - 1.1f * (b.Index / 6 % 2));

        static float ZoneStartOf(int i) => (float)(R.HammerAxleZ[i] - R.HammerZoneHalf);

        static float ZoneEndOf(int i) => (float)(R.HammerAxleZ[i] + R.HammerZoneHalf);

        static float RestZOf => (ZoneEndOf(0) + ZoneStartOf(1)) / 2f;

        // The gap ahead: 0 J1's edge (on J1), 1 the first seam (coin 1), 2 the second (coin 2), 3 the landing's edge (coin 3), 4 none.
        static int GapAheadOf(Vector3 p) =>
            p.z < R.BridgeZ0 ? 0 : p.z < R.BridgeSeamZ(0) ? 1 : p.z < R.BridgeSeamZ(1) ? 2 : p.z < R.BridgeZ1 ? 3 : 4;

        // The near edge of gap g on the line x: J1's straight north edge, else the north rim of the coin before the gap.
        static double GapNearZOf(int gap, double x)
        {
            if (gap <= 0) return R.BridgeZ0;
            double r = R.BridgeCoinDiameter / 2, dx = x - R.BridgeCoinX;
            return R.BridgeCoinZ(gap - 1) + Math.Sqrt(Math.Max(0, r * r - dx * dx));
        }

        // A body walking north on the line x at v from z0, from clock t: the seconds to each of `marks` - on a coin its move
        // cancels the coin's carry across the way first and goes on at what is left of v, the carry along the way added, the
        // carry the coin's turn at the moment the body is there; false where a coin would carry it sideways faster than v.
        static bool BridgeWalkTimes(double x, double z0, double t, double v, double[] marks, double[] seconds)
        {
            int k = 0;
            while (k < marks.Length && marks[k] <= z0 + 1e-9) seconds[k++] = 0;
            double s = 0, z = z0, last = marks[marks.Length - 1];
            for (int guard = 0; k < marks.Length && z < last - 1e-9 && guard < 10000; guard++)
            {
                double dz = Math.Min(.1, last - z), at = z + dz / 2, u = v;
                int coin = R.BridgeCoinAt(x, at);
                if (coin >= 0)
                {
                    double across = R.BridgeCoinCarryX(coin, x, at, t + s), along = R.BridgeCoinCarryZ(coin, x, at, t + s);
                    if (Math.Abs(across) > v) return false;
                    u = Math.Sqrt(v * v - across * across) + along;
                }
                s += dz / Math.Max(.3, u);
                z += dz;
                while (k < marks.Length && marks[k] <= z + 1e-9) seconds[k++] = s;
            }
            while (k < marks.Length) seconds[k++] = s;
            return true;
        }

        // Whether the coins either side of gap g keep their rims at most BridgeCalmRim through a hop whose body's front meets the
        // near edge at t (BridgeHopLong at v), m either side: both, or (the stall break) at a seam only the one it lands on.
        static bool BridgeHopCalm(int gap, double t, double v, double m, bool both)
        {
            double need = R.BridgeHopLong / v + 2 * m, from = t - m;
            if (gap <= 0) return R.BridgeCoinCalmFor(0, from, R.BridgeCalmRim) >= need;
            if (gap >= 3) return R.BridgeCoinCalmFor(R.BridgeCoinCount - 1, from, R.BridgeCalmRim) >= need;
            return (both ? R.BridgeSeamCalmFor(gap - 1, from, R.BridgeCalmRim) : R.BridgeCoinCalmFor(gap, from, R.BridgeCalmRim)) >= need;
        }

        static bool HammerLetsPass(int i, double at, double cross, double m) => R.HammerSinceClear(i, at) >= m && R.HammerClearFor(i, at) >= cross + m;

        // Why a bot on the line x at z (short of hammer i's zone) that sets off `start` s from t at v does not go over the zone and
        // its seam on to the next coin's middle (null: it goes). RoyalVaultBotTest.ZoneHeld.
        static string ZoneHeldAt(int i, double x, double z, double t, double v, double mh, double mc, bool both, double start)
        {
            double half = R.HammerPassLong / 2, z0 = R.HammerAxleZ[i] - half, z1 = R.HammerAxleZ[i] + half, go = t + start;
            if (!HammerLetsPass(i, go + Math.Max(0, z0 - z) / v, (z1 - Math.Max(z, z0)) / v, mh)) return i == 0 ? "hammer1" : "hammer2";
            zoneMarks[0] = z0;
            zoneMarks[1] = GapNearZOf(i + 1, x) - R.BodyHalf;
            zoneMarks[2] = z1;
            zoneMarks[3] = R.BridgeCoinZ(i + 1);
            if (!BridgeWalkTimes(x, z, go, v, zoneMarks, zoneSeconds) || !HammerLetsPass(i, go + zoneSeconds[0], zoneSeconds[2] - zoneSeconds[0], mh)) return CoinTurn;
            return BridgeHopCalm(i + 1, go + zoneSeconds[1], v, mc, both) ? null : CoinTurn;
        }

        // Why a bot on the line x at z, short of gap g (J1's edge 0, the landing's 3), that sets off `start` s from t at v does
        // not hop it (null: it does). RoyalVaultBotTest.EdgeHeld.
        static string EdgeHeldAt(int gap, double x, double z, double t, double v, double m, double start)
        {
            edgeMarks[0] = GapNearZOf(gap, x) - R.BodyHalf;
            edgeMarks[1] = gap <= 0 ? R.BridgeCoinZ(0) : R.BridgeZ1 + R.BodyHalf;
            if (!BridgeWalkTimes(x, z, t + start, v, edgeMarks, edgeSeconds)) return CoinTurn;
            return BridgeHopCalm(gap, t + start + edgeSeconds[0], v, m, true) ? null : CoinTurn;
        }

        static int BridgeClaimRange(Bot[] t, int first, int count, Bot b)
        {
            int held = -1;
            for (int i = first; i < first + count; i++)
            {
                if (t[i] != null && t[i] != b && t[i].Bridge == null) t[i] = null;
                if (t[i] == b) held = i;
            }
            for (int i = first; i < first + count; i++)
            {
                if (held >= 0 && i >= held) return held;
                if (t[i] == null)
                {
                    if (held >= 0) t[held] = null;
                    t[i] = b;
                    return i;
                }
            }
            return held;
        }

        static bool BridgeClaimAt(Bot[] t, int i, Bot b)
        {
            if (t[i] != null && t[i] != b && t[i].Bridge == null) t[i] = null;
            if (t[i] != null && t[i] != b) return false;
            t[i] = b;
            return true;
        }

        static void BridgeFree(Bot[] t, int first, int count, Bot b)
        {
            for (int i = first; i < first + count; i++)
                if (t[i] == b) t[i] = null;
        }

        void VaultBridgeEnd(Bot b, VaultFace face)
        {
            if (face != null)
            {
                BridgeFree(face.FrontPlaces, 0, face.FrontPlaces.Length, b);
                BridgeFree(face.CoinPlaces, 0, face.CoinPlaces.Length, b);
            }
            b.Bridge = null;
        }

        bool VaultBridgeStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoVaultBridge || b.Pawn == null || b.Pawn.Hips == null || b.InCorridor || round == null || b.Section < 0
                || b.Section >= round.Sections.Count)
            {
                if (b.Bridge != null) VaultBridgeEnd(b, null);
                return false;
            }
            var face = VaultFaceIn(b.Section);
            // (on prepared ways a bot crosses it by those: 18 s from the last coin stacks to the landing, 35 by this, 12-24)
            if (face == null || world?.Way?.RoutesOf(b.Section) != null) { if (b.Bridge != null) VaultBridgeEnd(b, face); return false; }
            var pawn = b.Pawn;
            var frame = face.Vault.transform;
            var p = frame.InverseTransformPoint(pawn.Hips.position);
            var c = b.Bridge;
            bool near = p.z > R.J1Z0 + .8 && p.z < R.LandingZ0 + .4 && Mathf.Abs(p.x) < (float)R.J1X1 + .5f
                        && p.y > R.Gallery - .8 && p.y < R.Gallery + 1.6;
            bool feet = pawn.Grounded && pawn.State == PawnState.Active;
            if (!near)
            {
                if (c != null && p.y < R.Gallery - .8)
                    log.Line("vault_bridge_fall", clock).S("bot", b.Name).I("gap", GapAheadOf(p)).I("lane", c.Lane).F("z", p.z, "0.#")
                       .S("held", c.Held ?? "-").F("secs", clock - c.Since, "0.#").End();
                else if (c != null && p.z >= R.LandingZ0)
                    log.Line("vault_bridge_through", clock).S("bot", b.Name).I("lane", c.Lane).F("secs", clock - c.Since, "0.#").I("goes", c.Goes)
                       .I("hops", c.Hops).I("breaks", c.Breaks).F("held_most", c.HeldMost, "0.#").End();
                if (c != null) VaultBridgeEnd(b, face);
                return false;
            }
            if (c == null)
            {
                // (it starts on its feet on J1, never on a coin it was thrown onto)
                if (!feet || p.z > R.BridgeZ0) return false;
                c = b.Bridge = new VaultBridgeRun { Since = clock, Line = p.x };
                log.Line("vault_bridge_start", clock).S("bot", b.Name).V("at", p).F("stamina", pawn.Stamina, "0.##").End();
            }
            if (c.InAir && feet && clock - c.TakeoffAt > .25f) { c.InAir = false; c.SettledOn = clock; }
            if (c.InAir && clock - c.TakeoffAt > 1.2f) { c.InAir = false; c.SettledOn = clock; }
            if (!c.InAir && feet && p.z >= R.LandingZ0 + .3)
            {
                log.Line("vault_bridge_through", clock).S("bot", b.Name).I("lane", c.Lane).F("secs", clock - c.Since, "0.#").I("goes", c.Goes)
                   .I("hops", c.Hops).I("breaks", c.Breaks).F("held_most", c.HeldMost, "0.#").End();
                VaultBridgeEnd(b, face);
                return false;
            }
            Vector3 dir;
            bool jump = false, waiting = false;
            double t = ObstacleClock.Now;
            if (c.InAir || !feet)
                dir = ScaleToward(p, new Vector3(c.Line, p.y, p.z + 2f));   // in a hop, or down: on along its line
            else
                dir = BridgeDecide(b, c, face, frame, p, clock, t, out waiting) ? BridgeOn(c, p, clock, out jump) : bridgeHold;
            bool sprint = c.Going && c.GoSprint && !waiting;
            if (feet && !c.InAir) dir = AgainstCarryOf(p, dir, sprint && pawn.Stamina >= ScaleSprintStamina, t);
            if (waiting) { c.HeldMost = Mathf.Max(c.HeldMost, c.HeldSince >= 0f ? clock - c.HeldSince : 0f); if (clock - c.Since < 90f) b.Waiting = true; }
            var fwd = frame.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
            var move = frame.TransformDirection(dir);
            move.y = 0f;
            input = default;
            input.move = move.sqrMagnitude > 1e-4f ? Vector3.ClampMagnitude(move, 1f) : Vector3.zero;
            input.aim = move.sqrMagnitude > .01f ? move.normalized : fwd;
            input.sprint = sprint;
            input.jump = jump;
            return true;
        }

        Vector3 bridgeHold;

        // The careful rule's decision (RoyalVaultBotTest.Hammer): false with bridgeHold the move when the bot holds or walks to a
        // place; true when it goes on along its line (BridgeOn).
        bool BridgeDecide(Bot b, VaultBridgeRun c, VaultFace face, Transform frame, Vector3 p, float clock, double t, out bool waiting)
        {
            waiting = false;
            bridgeHold = Vector3.zero;
            if (c.Going && p.z > c.GoingTo) c.Going = false;
            int gap = GapAheadOf(p);
            bool broke = c.HeldSince >= 0f && clock - c.HeldSince >= BridgeStallBreak;
            bool sprintPace = c.Going ? c.GoSprint : b.Pawn.Stamina >= BridgeSprintStamina;
            double v = sprintPace ? R.SprintSpeed : R.RunSpeed;
            bool standing = frame.InverseTransformDirection(b.Pawn.Hips.linearVelocity).z < .5 * v;
            // (from standing it gets going BridgeStartup later - in the decision and in the check on its way alike: a check on
            // its way that left the start out had the bot that just set off from its place give up at once, every other frame)
            double start = standing ? BridgeStartup : 0;
            bool jumper = b.Index % 2 == 1;
            double mh = broke ? 0 : jumper ? .2 : .1, mc = broke ? 0 : jumper ? .1 : .05;
            var front = face.FrontPlaces;
            var coins = face.CoinPlaces;
            if (gap == 0)
            {
                if (!c.Going)
                {
                    int place = BridgeClaimRange(front, 0, BridgeLanes, b);
                    if (place < 0)
                    {
                        waiting = true;
                        bridgeHold = ScaleHold(p, J1QueueOf(b), .3f);
                        c.Held = "front";
                        return false;
                    }
                    c.Lane = place;
                    var spot = FrontSpotOf(place);
                    c.Line = spot.x;
                    if (new Vector2(spot.x - p.x, spot.z - p.z).magnitude >= BridgeQueueNear)
                    {
                        bridgeHold = ScaleToward(p, spot);
                        return false;
                    }
                    string held = !BridgeClaimAt(coins, CoinPlaceOf(0, place), b) ? "hammer1" : EdgeHeldAt(0, spot.x, p.z, t, v, mc, start);
                    if (held != null) return BridgeWaitAt(c, p, spot, held, clock, out waiting, false);
                    BridgeSetOff(b, c, 0, (float)(R.BridgeZ0 + R.BodyHalf), sprintPace, broke, clock, held);
                }
            }
            else if (gap == 1)
            {
                int q = BridgeLaneOf(c, p);
                if (p.z > R.BridgeZ0 + R.BodyHalf) BridgeFree(front, 0, front.Length, b);
                var spot = CoinSpotOf(0, q);
                if (!c.Going)
                {
                    string held = ZoneHeldAt(0, c.Line, p.z, t, v, mh, mc, !broke, start) ?? (BridgeClaimAt(coins, CoinPlaceOf(1, q), b) ? null : "hammer1");
                    if (held != null) return BridgeWaitAt(c, p, spot, held, clock, out waiting, true);
                    BridgeSetOff(b, c, 1, ZoneEndOf(0) + (float)R.BodyHalf, sprintPace, broke, clock, null);
                }
                else if (c.GoingGap == 1 && p.z < ZoneStartOf(0) - ZoneLineBack && ZoneHeldAt(0, c.Line, p.z, t, v, 0, 0, false, start) is string why)
                {
                    c.Going = false;
                    return BridgeWaitAt(c, p, spot, why, clock, out waiting, true);
                }
                if (p.z > ZoneStartOf(0) + R.BodyHalf) BridgeFree(coins, CoinPlaceOf(0, 0), BridgeLanes, b);
            }
            else
            {
                int q = BridgeLaneOf(c, p);
                if (gap <= 2)
                {
                    if (!c.Going)
                    {
                        bool mine = BridgeClaimAt(coins, CoinPlaceOf(1, q), b);
                        var spot = mine ? CoinSpotOf(1, q) : new Vector3(Mathf.Clamp(p.x, LaneXOf(1), LaneXOf(2)), p.y, RestZOf);
                        c.Line = spot.x;
                        if (new Vector2(spot.x - p.x, spot.z - p.z).magnitude >= BridgeQueueNear)
                        {
                            bridgeHold = ScaleToward(p, spot);
                            return false;
                        }
                        string held = ZoneHeldAt(1, c.Line, p.z, t, v, mh, mc, !broke, start) ?? (BridgeClaimAt(coins, CoinPlaceOf(2, q), b) ? null : "hammer2");
                        if (held != null) return BridgeWaitAt(c, p, spot, held, clock, out waiting, false);
                        BridgeSetOff(b, c, 2, ZoneEndOf(1) + (float)R.BodyHalf, sprintPace, broke, clock, null);
                    }
                    else if (c.GoingGap == 2 && p.z < ZoneStartOf(1) - ZoneLineBack && ZoneHeldAt(1, c.Line, p.z, t, v, 0, 0, false, start) is string why)
                    {
                        c.Going = false;
                        return BridgeWaitAt(c, p, CoinSpotOf(1, q), why, clock, out waiting, false);
                    }
                    if (p.z > ZoneStartOf(1) + R.BodyHalf) BridgeFree(coins, CoinPlaceOf(1, 0), BridgeLanes, b);
                }
                else if (gap == 3)
                {
                    BridgeFree(coins, CoinPlaceOf(1, 0), BridgeLanes, b);
                    var spot = CoinSpotOf(2, q);
                    if (!c.Going)
                    {
                        string held = EdgeHeldAt(3, c.Line, p.z, t, v, mc, start);
                        if (held != null) return BridgeWaitAt(c, p, spot, held, clock, out waiting, true);
                        BridgeSetOff(b, c, 3, (float)(R.BridgeZ1 + R.BodyHalf), sprintPace, broke, clock, null);
                    }
                    else if (c.GoingGap == 3 && p.z < GapNearZOf(3, c.Line) - EdgeLineBack && EdgeHeldAt(3, c.Line, p.z, t, v, 0, start) is string why)
                    {
                        c.Going = false;
                        return BridgeWaitAt(c, p, spot, why, clock, out waiting, true);
                    }
                }
                if (p.z > R.BridgeZ1) BridgeFree(coins, 0, coins.Length, b);
            }
            return true;
        }

        // Held at a place: on a coin first on to the place (not a wait: onCoin), there a wait of `kind`, the stall clock running.
        bool BridgeWaitAt(VaultBridgeRun c, Vector3 p, Vector3 spot, string kind, float clock, out bool waiting, bool onCoin)
        {
            waiting = false;
            if (onCoin && new Vector2(spot.x - p.x, spot.z - p.z).magnitude > .35f)
            {
                bridgeHold = ScaleToward(p, spot);
                return false;
            }
            waiting = true;
            c.Held = kind;
            if (c.HeldSince < 0f) c.HeldSince = clock;
            bridgeHold = ScaleHold(p, spot, .3f);
            return false;
        }

        void BridgeSetOff(Bot b, VaultBridgeRun c, int gap, float to, bool sprint, bool broke, float clock, string held)
        {
            c.Going = true;
            c.GoingGap = gap;
            c.GoingTo = to;
            c.GoSprint = sprint;
            c.Goes++;
            if (broke) c.Breaks++;
            log.Line("vault_bridge_go", clock).S("bot", b.Name).I("gap", gap).I("lane", c.Lane).B("sprint", sprint).B("broke", broke)
               .F("waited", c.HeldSince >= 0f ? clock - c.HeldSince : 0f, "0.#").S("held", c.Held ?? "-").F("stamina", b.Pawn.Stamina, "0.##").End();
            c.HeldSince = -1f;
            c.Held = null;
        }

        static int BridgeLaneOf(VaultBridgeRun c, Vector3 p)
        {
            if (c.Lane >= 0) return c.Lane;
            int best = 0;
            for (int q = 1; q < BridgeLanes; q++)
                if (Mathf.Abs(p.x - LaneXOf(q)) < Mathf.Abs(p.x - LaneXOf(best))) best = q;
            c.Lane = best;
            c.Line = LaneXOf(best);
            return best;
        }

        // On along its line (to the rest cell from J1 and coin 1, to the landing from there), hopping the gap ahead within
        // TakeoffEdge of its near edge.
        Vector3 BridgeOn(VaultBridgeRun c, Vector3 p, float clock, out bool jump)
        {
            jump = false;
            float end = GapAheadOf(p) <= 1 ? RestZOf : (float)R.LandingZ0 + 1f;
            var dir = ScaleToward(p, new Vector3(c.Line, p.y, end));
            if (dir.z < .5f || clock - c.SettledOn < .15f || clock - c.LastJump < .6f) return dir;
            float edge;
            if (p.z < R.BridgeZ0) edge = (float)R.BridgeZ0;
            else
            {
                int coin = R.BridgeCoinAt(p.x, p.z);
                if (coin < 0) return dir;
                float r = (float)R.BridgeCoinDiameter / 2f, dx = p.x - (float)R.BridgeCoinX;
                edge = (float)R.BridgeCoinZ(coin) + Mathf.Sqrt(Mathf.Max(0f, r * r - dx * dx));
            }
            if (edge - p.z > BridgeTakeoffEdge) return dir;
            jump = true;
            c.InAir = true;
            c.TakeoffAt = clock;
            c.LastJump = clock;
            c.Hops++;
            return dir;
        }

        // On a bridge coin the move set against the coin's carry at the clock: the carry across the way cancelled first, the
        // rest of the top speed along it (RoyalVaultBotTest.AgainstCarry).
        static Vector3 AgainstCarryOf(Vector3 p, Vector3 dir, bool sprint, double t)
        {
            if (p.y > R.Gallery + 1.2) return dir;
            int coin = R.BridgeCoinAt(p.x, p.z);
            if (coin < 0) return dir;
            var carry = new Vector3((float)R.BridgeCoinCarryX(coin, p.x, p.z, t), 0f, (float)R.BridgeCoinCarryZ(coin, p.x, p.z, t));
            float top = (float)(sprint ? R.SprintSpeed : R.RunSpeed);
            var flat = new Vector3(dir.x, 0f, dir.z);
            float share = Mathf.Min(1f, flat.magnitude);
            if (share < 1e-3f) return Vector3.ClampMagnitude(-carry / top, 1f);
            var way = flat / flat.magnitude;
            var across = -(carry - Vector3.Dot(carry, way) * way) / top;
            float a = across.magnitude;
            if (a >= 1f) return across / a;
            float room = Mathf.Sqrt(1f - a * a), on = Mathf.Clamp((share * top - Vector3.Dot(carry, way)) / top, -room, room);
            return across + way * on;
        }
    }
}
