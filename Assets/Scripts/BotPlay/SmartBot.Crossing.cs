using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Over the war room's conveyor as people went (R1152, 12-24). The bots stepped on when the deck lay against the floor, rode it
    // to the other end and stepped off there: 8 s on it of a cannon every 2.5 s and a turret every 1.5 s, and half their
    // crossings ended in the library below. The two recorded people were on it for 3 s: a jump and a dive on to it over its
    // back drum when it was on its way already, along it at a run, a jump and a dive off over its front. All of that but the
    // turrets' lines goes by the shared clock - the carriage goes round in 16 s, each cannon in 5 -, so what a moment and a place
    // on the deck are worth is worked out once for the 80 s after which it all comes again, back from the far floor.
    // -botNoCrossing: on and off at its ends, as before.
    public sealed partial class SmartBot
    {
        static readonly bool NoCrossing = Array.IndexOf(BotPlayConfig.Args, "-botNoCrossing") >= 0;

        sealed class Crossing
        {
            const float Dt = .1f, Du = .17f, Round = 80f, OnDeck = 2.5f, HitCost = 25f, Never = 1e6f;
            const int Steps = 800, InAir = 7, Down = 10;   // looks from a take-off to the touch-down, and till it runs again
            public const float Leap = 4.1f, Edge = .15f, RunIn = 1.5f, Slide = .8f, Gate = 1f;
            readonly float[] mid = new float[Steps], worth, board = new float[Steps];
            readonly float[] cannonAt, cannonFrom;
            readonly int cells;
            readonly float half, near, far;
            public readonly bool Ok;
            struct Booking { public object Who; public int Lane; public double At; }
            readonly List<Booking> booked = new List<Booking>();

            public Crossing(Shuttle sh, List<Cannon> guns, double now)
            {
                half = sh.Deck.size.z * sh.Deck.transform.lossyScale.z * .5f;
                near = sh.NearFloor;
                far = sh.FarFloor;
                float off = Vector3.Dot(sh.Deck.transform.TransformPoint(sh.Deck.center) - sh.Driver.Carriage.position, sh.Axis);
                double from = Math.Floor(now / Round) * Round;
                for (int i = 0; i < Steps; i++)
                {
                    if (!sh.Driver.CarriageAt(from + i * Dt, out var p) || !sh.Driver.CarriageAt(from + Round + i * Dt, out var again)
                        || (p - again).sqrMagnitude > .01f) return;
                    mid[i] = Vector3.Dot(p, sh.Axis) + off;
                }
                cannonAt = new float[guns.Count];
                cannonFrom = new float[guns.Count];
                for (int g = 0; g < guns.Count; g++)
                {
                    cannonAt[g] = Vector3.Dot(guns[g].Centre, sh.Axis);
                    cannonFrom[g] = Mathf.Repeat(CannonFire - guns[g].Phase, CannonPeriod);
                }
                cells = Mathf.RoundToInt((half * 2f - .6f) / Du) + 1;
                worth = new float[Steps * cells];
                for (int k = 0; k < worth.Length; k++) worth[k] = Never;
                // (twice round: the first time the end of it knows nothing yet of what comes after)
                for (int i = Steps * 2 - 1; i >= 0; i--)
                    for (int c = cells - 1; c >= 0; c--)
                    {
                        float best = Leave(i, U(c));
                        for (int go = -1; go <= 2; go++)
                            if (c + go >= 0 && c + go < cells) best = Mathf.Min(best, OnDeck * Dt + worth[(i + 1) % Steps * cells + c + go]);
                        worth[i % Steps * cells + c] = Mathf.Min(Never, best + (Blown(i, mid[i % Steps] + U(c)) ? HitCost : 0f));
                    }
                for (int i = 0; i < Steps; i++) board[i] = Get(i);
                Ok = true;
            }

            float U(int cell) => -half + .3f + cell * Du;
            int CellOf(float u) => Mathf.Clamp(Mathf.RoundToInt((u + half - .3f) / Du), 0, cells - 1);
            static int StepOf(double t) => (int)((t - Math.Floor(t / Round) * Round) * 10.0) % Steps;   // (the clock is long: no float in it)
            float SpeedAt(int i) => (mid[(i + 1) % Steps] - mid[i % Steps]) / Dt;

            // A cannon blows there in that tenth of a second.
            bool Blown(int i, float z)
            {
                float t = i % Steps * Dt;
                for (int g = 0; g < cannonAt.Length; g++)
                    if (Mathf.Abs(z - cannonAt[g]) < CannonHalfW + .6f && Mathf.Repeat(t - cannonFrom[g] + .1f, CannonPeriod) < CannonBlast + .2f) return true;
                return false;
            }

            // What it costs to leave the deck from u on: the last steps to its front, the leap and the dive on to the far floor. Never: that
            // falls short.
            float Leave(int i, float u)
            {
                float run = half - Edge - u;
                if (run > Gate + .1f) return Never;
                int steps = Mathf.CeilToInt(run / (2.8f * Dt)) + 1, o = i + steps;
                float at = mid[o % Steps] + half - Edge, reach = Leap + .7f * SpeedAt(o);
                if (run < .35f || at + reach < far + .5f) return Never;
                float cost = steps * Dt * OnDeck + Down * Dt;
                for (int k = 1; k <= steps + InAir; k++)
                    if (Blown(i + k, k <= steps ? mid[(i + k) % Steps] + u + run * k / steps : at + reach * (k - steps) / InAir)) return cost + HitCost;
                return cost;
            }

            // The same for the leap on to it from the near floor.
            float Get(int i)
            {
                float down = near + Leap, u = down - mid[(i + InAir) % Steps];
                if (u < -half + .5f || u > half - 1.5f) return Never;
                float cost = Down * Dt + worth[(i + Down) % Steps * cells + CellOf(u + Slide)];
                for (int k = 2; k <= Down; k++)
                    if (Blown(i + k, k <= InAir ? near + Leap * k / InAir : mid[(i + k) % Steps] + u)) return cost + HitCost;
                return cost;
            }

            // Whether it goes off the deck now from where it is on it, else the speed along the deck that is worth most, m/s. (room: how
            // far the way before it is free of others)
            public bool Goes(double t, float u, bool tired, float room, out float speed)
            {
                int i = StepOf(t), c = CellOf(u);
                float best = float.MaxValue, stay = worth[(i + 1) % Steps * cells + c] + OnDeck * Dt, leave = Leave(i, u);
                speed = 0f;
                if (room > 1.2f && leave < Never && leave <= stay + .05f) return true;
                int most = Mathf.Min(tired ? 4 : 6, Mathf.FloorToInt(room / Du));
                for (int go = -3; go <= most; go++)
                {
                    int to = c + go;
                    if (to < 0 || to >= cells) continue;
                    // (three looks on: that far it runs before it asks again)
                    float w = worth[(i + 3) % Steps * cells + to] + Mathf.Abs(go) * .002f;
                    for (int k = 1; k < 3; k++) if (Blown(i + k, mid[(i + k) % Steps] + U(c) + go * Du * k / 3f)) w += HitCost;
                    if (w < best - 1e-4f) { best = w; speed = go * Du / (3f * Dt); }
                }
                return false;
            }

            public bool Boards(double at) => board[StepOf(at)] < Never;

            // The best moment to leave the near floor, and the lane: what is booked by the others already is theirs.
            public bool Book(object who, float across, double ready, double now, float[] lanes, ref int lane, ref double at)
            {
                booked.RemoveAll(b => b.Who == who || b.At < now - .3 || b.At > now + 40.0);
                float best = float.MaxValue;
                int bestLane = -1;
                double bestAt = 0.0;
                for (int k = 0; k < 170; k++)
                {
                    double t = ready + k * Dt;
                    float w = board[StepOf(t)];
                    if (w >= Never) continue;
                    w += (float)(t - now);
                    if (w >= best) continue;
                    for (int l = 0; l < lanes.Length; l++)
                    {
                        float cost = w + Mathf.Abs(across - lanes[l]) * .25f;
                        foreach (var b in booked)
                        {
                            double d = Math.Abs(b.At - t);
                            if (b.Lane == l && d < .85) cost += 100f;
                            else if (Math.Abs(b.Lane - l) == 1 && d < .3) cost += 1f;
                        }
                        if (cost < best) { best = cost; bestLane = l; bestAt = t; }
                    }
                }
                if (bestLane < 0) return false;
                lane = bestLane;
                at = bestAt;
                booked.Add(new Booking { Who = who, Lane = lane, At = at });
                return true;
            }

            public void Leaves(object who) => booked.RemoveAll(b => b.Who == who);

            // How many are booked before it.
            public int Before(double at, int lane)
            {
                int n = 0;
                foreach (var b in booked) if (b.Lane == lane && b.At < at - .01) n++;
                return n;
            }
        }

        static readonly float[] CrossLanes = { -1.5f, -.75f, 0f, .75f, 1.5f };
        const float CrossOut = .7f;                   // m either side of its middle it leaves the deck: its front drum hangs between two frames
        const double CrossDive = .2;                  // s from the take-off to the dive (RoyalVaultRules.DiveAfter)
        int crossLane;
        double crossAt = -1, crossLook, crossJump = -1, crossDodge = -9, crossRun = -9;
        bool crossDove, crossOff;                     // in the air: it has thrown itself; it is on its way off the deck
        Shuttle crossOn;
        public int CrossLeaps, CrossOffs, CrossDodges;

        void CrossNote(string what, Shuttle sh, float along, float across, float wait = 0f) =>
            world.Line("way_cross")?.S("bot", Name).S("what", what).F("in", wait, "0.##").F("z", along - (sh.NearFloor + sh.FarFloor) * .5f, "0.00").F("x", across, "0.00").I("lane", crossLane)
                 .F("phase", (float)(ObstacleClock.Now - Math.Floor(ObstacleClock.Now / 16.0) * 16.0), "0.00").F("sta", crossSta, "0.##").End();
        float crossSta;

        void CrossEnd()
        {
            if (crossOn != null) crossOn.Cross?.Leaves(this);
            crossOn = null;
            crossAt = crossJump = -1;
            crossDove = crossOff = false;
        }

        // True: it steers. (feet along the way over and across it from the deck's middle; `mid`: the deck's middle along it)
        bool CrossStep(RagdollPawn pawn, Shuttle sh, float along, float across, float mid, float half, float halfW, bool onDeck, out PawnInput input)
        {
            input = default;
            if (NoCrossing) return false;
            double now = ObstacleClock.Now;
            if (sh.Cross == null) sh.Cross = new Crossing(sh, cannons, now);
            if (!sh.Cross.Ok) return false;
            if (crossOn != sh) { CrossEnd(); crossOn = sh; }
            crossSta = pawn.Stamina;
            var axis = sh.Axis;
            var side = Vector3.Cross(Vector3.up, axis);
            bool ground = pawn.Grounded;
            Vector3 Dir(float on, float over) => axis * on + side * over;

            if (crossJump >= 0)
            {
                double air = T - crossJump;
                if (air > 2.5 || air > .5 && ground && pawn.State == PawnState.Active)
                {
                    CrossNote(crossOff ? "over" : "on", sh, along, across);
                    bool over = crossOff;
                    CrossEnd();
                    if (over) return false;
                    crossOn = sh;
                }
                else
                {
                    Intent = crossOff ? "컨베이어에서 뛰어내리기" : "컨베이어로 뛰어오르기";
                    float line = CrossLanes[crossLane];
                    if (crossOff) line = Mathf.Clamp(line, -CrossOut, CrossOut);
                    float drift = Mathf.Clamp((line - across) * .6f, -.25f, .25f);
                    input.move = input.aim = Dir(1f, drift).normalized;
                    if (!crossDove)
                    {
                        input.sprint = true;
                        if (ground && air < .15) input.jump = true;
                        else if (air >= CrossDive && !ground) { input.shove = true; input.sprint = false; crossDove = true; }
                    }
                    else if (air < CrossDive + .35 && !ground) input.shove = true;
                    return true;
                }
            }
            if (!ground) return false;
            float u = along - mid;
            if (onDeck)
            {
                rideState = 2;
                sh.Cross.Leaves(this);
                crossAt = -1;
                if (Mathf.Abs(CrossLanes[crossLane] - across) > .9f) crossLane = NearLane(across);
                // (somebody lies or stands in its way: round it, and what is worth most goes by the room there is)
                bool blocked = Ahead(pawn, axis, side, 0f, out float gap);
                if (blocked && !crossOff) crossLane = FreeLane(pawn, axis, side, across);
                float line = Mathf.Clamp(CrossLanes[crossLane], -CrossOut, CrossOut);
                bool tired = pawn.Stamina < .25f, go = sh.Cross.Goes(now, u, tired, blocked ? Mathf.Max(0f, gap - .7f) : 9f, out float speed) || crossOff;
                if (Streak(sh, axis, side, pawn.Hips.position, now, halfW, out var away))
                {
                    if (T - crossDodge > 1.0) { CrossDodges++; CrossNote("dodge", sh, along, across); }
                    crossDodge = T;
                    Intent = "컨베이어 위에서 포탄 피하기";
                    crossOff = false;
                    input.move = input.aim = away;
                    input.sprint = true;
                    return true;
                }
                float over = line - across;
                if (go)
                {
                    // (off over its front: the last steps at a run, and the leap)
                    if (!crossOff) { crossOff = true; crossDove = false; }
                    Intent = "컨베이어 앞으로 달리기";
                    input.move = input.aim = Dir(u > half - .3f && Mathf.Abs(over) > .15f ? 0f : 1f, Mathf.Clamp(over * .8f, -.5f, .5f)).normalized;
                    input.sprint = true;
                    if (u >= half - Crossing.Edge - .12f && Mathf.Abs(across) < CrossOut + .15f)
                    {
                        input.jump = true;
                        crossJump = T;
                        CrossOffs++;
                        RideOffs++;
                        CrossNote("off", sh, along, across);
                    }
                    return true;
                }
                Intent = "컨베이어 위로 달리기";
                var to = Dir(speed / (speed > 2.6f ? 3.6f : 2.5f), Mathf.Abs(over) > .12f ? Mathf.Clamp(over * (blocked ? 2f : 1f), blocked ? -1f : -.5f, blocked ? 1f : .5f) : 0f);
                input.move = Vector3.ClampMagnitude(to, 1f);
                input.aim = speed > .3f ? to.normalized : axis;
                input.sprint = speed > 2.6f && !tired;
                return true;
            }
            // On the near floor.
            float edge = sh.NearFloor - along;
            if (edge < -.35f || edge > 7f) return false;
            rideState = 1;
            // (on its run-in it may be somewhat late: it leaps as long as the deck is there)
            if (crossAt < 0 || crossAt < now - (T - crossRun < .15 ? .9 : .15) || now >= crossLook && crossAt > now + 1.0)
            {
                crossLook = now + .5;
                float run = Mathf.Abs(edge - Crossing.RunIn) / 2.2f + .65f;
                double was = crossAt;
                if (!sh.Cross.Book(this, across, now + run, now, CrossLanes, ref crossLane, ref crossAt)) return false;
                if (Math.Abs(crossAt - was) > .3) CrossNote("book", sh, along, across, (float)(crossAt - now));
            }
            float lane = CrossLanes[crossLane], start = edge - Crossing.Edge, left = (float)(crossAt - now);
            // (the run-in: 1.5 m in 0.6 s)
            if (left <= .12f + Mathf.Max(.25f, start / 2.7f) && Mathf.Abs(lane - across) < .6f && start < Crossing.RunIn + .7f && pawn.Stamina > .2f)
            {
                if (start > .5f || !Landing(pawn, sh, side, lane))
                {
                    Intent = "컨베이어로 달리기";
                    crossRun = T;
                    input.move = input.aim = Dir(1f, Mathf.Clamp((lane - across) * .6f, -.3f, .3f)).normalized;
                    input.sprint = true;
                    if (start <= .12f && Vector3.Dot(pawn.Hips.linearVelocity, axis) > 1.6f)
                    {
                        if (!sh.Cross.Boards(now)) { crossAt = -1; input = default; input.aim = axis; return true; }
                        input.jump = true;
                        crossJump = T;
                        crossOff = crossDove = false;
                        CrossLeaps++;
                        RideBoards++;
                        CrossNote("leap", sh, along, across);
                    }
                    return true;
                }
                crossAt = -1;                         // (somebody lies where it would come down: the next moment)
            }
            // in its lane behind those that go before it, a run-in back from the edge
            Intent = "컨베이어 기다리기";
            RideWaits++;
            float back = Crossing.Edge + Crossing.RunIn + Mathf.Min(3, sh.Cross.Before(crossAt, crossLane)) * .9f;
            var want = Dir(edge - back, lane - across);
            input.move = want.magnitude > .15f ? want.normalized * Mathf.Clamp(want.magnitude / .6f, .35f, 1f) : Vector3.zero;
            input.aim = want.magnitude > .6f ? want.normalized : axis;
            input.sprint = want.magnitude > 3f;
            return true;
        }

        static int NearLane(float across)
        {
            int best = 0;
            for (int i = 1; i < CrossLanes.Length; i++) if (Mathf.Abs(CrossLanes[i] - across) < Mathf.Abs(CrossLanes[best] - across)) best = i;
            return best;
        }

        // Somebody lies or stands where the leap on to the deck comes down.
        static bool Landing(RagdollPawn me, Shuttle sh, Vector3 side, float lane)
        {
            var at = sh.Deck.transform.TransformPoint(sh.Deck.center);
            foreach (var p in RagdollPawn.All)
            {
                if (p == null || p == me || p.Hips == null) continue;
                var q = p.Hips.position;
                float on = Vector3.Dot(q, sh.Axis) - sh.NearFloor + Vector3.Dot(p.Hips.linearVelocity, sh.Axis) * .6f;
                if (Mathf.Abs(q.y - me.Hips.position.y) < 1.4f && on > Crossing.Leap - 2.2f && on < Crossing.Leap + 1.6f && Mathf.Abs(Vector3.Dot(q - at, side) - lane) < .65f) return true;
            }
            return false;
        }

        // Somebody before it, `over` m to the side of its own line, and how far.
        static bool Ahead(RagdollPawn me, Vector3 axis, Vector3 side, float over, out float gap)
        {
            gap = float.MaxValue;
            foreach (var p in RagdollPawn.All)
            {
                if (p == null || p == me || p.Hips == null) continue;
                var q = p.Hips.position - me.Hips.position;
                float on = Vector3.Dot(q, axis), reach = p.State == PawnState.Active ? 1.5f : 2.2f;
                if (on > (over == 0f ? .1f : -.4f) && on < reach && Mathf.Abs(q.y) < 1.2f && Mathf.Abs(Vector3.Dot(q, side) - over) < .5f) gap = Mathf.Min(gap, on);
            }
            return gap < 3f;
        }

        // The nearest of the three lanes in the middle of the deck with nobody in the way (its own when there is none).
        int FreeLane(RagdollPawn me, Vector3 axis, Vector3 side, float across)
        {
            int best = crossLane;
            float cost = float.MaxValue;
            for (int i = 1; i < CrossLanes.Length - 1; i++)
            {
                float over = CrossLanes[i] - across, c = Mathf.Abs(over);
                if (Ahead(me, axis, side, over, out float gap)) c += 3f - Mathf.Max(0f, gap);
                if (c < cost) { cost = c; best = i; }
            }
            return best;
        }

        // A turret has shown the line it is about to shoot along, and that goes by where this body will be then: the quickest way out
        // of it that stays on the deck.
        bool Streak(Shuttle sh, Vector3 axis, Vector3 side, Vector3 hips, double now, float halfW, out Vector3 away)
        {
            away = default;
            foreach (var r in turrets)
            {
                if (r == null || !r.FiresAt(now, out var from, out var to, out double fire, out double impact)) continue;
                if (now - (fire - TurretCharge) < Reaction || now > impact + .03) continue;
                var ab = to - from;
                float len = ab.sqrMagnitude;
                if (len < .01f) continue;
                float pass = Mathf.Max(.02f, (float)(fire - now) + Vector3.Dot(hips - from, ab.normalized) / TurretSpeed);
                float carried = sh.Driver.CarriageAt(now + pass, out var then) ? Vector3.Dot(then - sh.Driver.Carriage.position, axis) : 0f;
                float Miss(Vector3 own)
                {
                    var p = hips + axis * carried + own * pass;
                    return (from + ab * Mathf.Clamp01(Vector3.Dot(p - from, ab) / len) - p).magnitude;
                }
                var vel = Vector3.zero;
                float best = Miss(vel), was = best;
                if (best > TurretReach + .15f) continue;
                var centre = sh.Deck.transform.TransformPoint(sh.Deck.center);
                float half = sh.Deck.size.z * sh.Deck.transform.lossyScale.z * .5f;
                for (int k = 0; k < 12; k++)
                {
                    var d = Quaternion.AngleAxis(k * 30f, Vector3.up) * axis;
                    var end = hips - centre + d * (3.2f * pass + .25f);
                    if (Mathf.Abs(Vector3.Dot(end, side)) > halfW - .25f || Mathf.Abs(Vector3.Dot(end, axis)) > half - .3f) continue;
                    float miss = Miss(d * 3.2f) + (Vector3.Dot(d, axis) > .4f ? .05f : 0f);
                    if (miss > best + .02f) { best = miss; vel = d; }
                }
                if (vel == Vector3.zero || best < was + .1f) continue;
                away = vel;
                return true;
            }
            return false;
        }
    }
}
