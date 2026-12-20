using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Stage 2b-7 (flag idle; STAGE2B_SPEC.md 2b-7 with skeptic corrections M5, M10, M14, M15 and S11): waiting like a
    // person. A waiting bot stands somewhere in a small box round the planner's exact hold spot, steps away once from a
    // waiting neighbour that stands too close, now and then paces to another point of the box while the obstacle leaves
    // it time, and at gates and robots sometimes starts forward and stops (a stutter step). Each key gets its own hold
    // spot (lane, the gate hold's distance, the robot hold's distance, the quay spot). Flag off nothing here runs or draws.
    public sealed partial class SmartBot
    {
        public int Paces, Spaced, Shifts;
        bool idleSet;
        float laneBase;                            // U(-1.2, 1.2) from mrng; each key's lane is this + U(-.4, .4), reflected
        string idleKey;
        double idleSeen = -9;
        float idleBack;                            // this encounter's hold distance: before a gate, past a robot's band, back from the quay spot
        float idleSide;                            // this encounter's shift of the quay spot along x
        Vector2 idleOff;                           // the box point it stands at (along a1, along a2)
        double idleNextFree = -1, idleNextPace = -1, idleMoveUntil = -1, idleDeferFrom = -1;
        float idleFree;                            // FreeFor: s until it could need to go
        bool idleRolled, idlePacing;
        string idleIntent;
        readonly HashSet<SmartBot> idleSpaced = new HashSet<SmartBot>();
        double stutterUntil = -1, stutterAt = -99;
        string stutterKey;
        Vector3 stutterDir;
        float goAcross = float.NaN;                // the run's x (gates) or z (robots), fixed at the go
        double idleShiftWait = -9, idleShiftAt;    // the wait spell its one settling step belongs to, and when it comes
        bool idleShifted;

        // The 2a lane by slot (spread evenly in each team). The drums keep it: with the drawn lane half the waiting bots
        // there stood within .6 m of another and drum:1 fell to 91 % (s2b_idle).
        float LaneSlot => (Slot % 3 - 1) + (Team == 0 ? -.2f : .2f);

        void IdleInit()
        {
            if (!H.Idle || idleSet) return;
            idleSet = true;
            laneBase = (float)(mrng.NextDouble() * 2.4 - 1.2);
            lane = laneBase;
            idleNextFree = T + .25 * mrng.NextDouble();   // its own phase for the 4 Hz FreeFor (S11)
        }

        // A key met (called by the planner every frame it plans for that key): a new encounter draws its own spot. M14:
        // the lane reflects at +-1.2 instead of piling up on the clamp.
        void IdleKey(string k)
        {
            if (!H.Idle) return;
            if (k == idleKey && T - idleSeen <= 1.0) { idleSeen = T; return; }
            ReleasePace();
            idleKey = k;
            idleSeen = T;
            lane = Reflect(laneBase + (float)(mrng.NextDouble() * .8 - .4), 1.2f);
            float u = (float)mrng.NextDouble();
            idleBack = k.StartsWith("gate") ? 1.5f + .7f * u : k.StartsWith("robot") ? .8f + .7f * u : .6f * u;
            idleSide = (float)(mrng.NextDouble() * .7 - .35);
            idleOff = Vector2.zero;
            idleRolled = idlePacing = false;
            idleSpaced.Clear();
            idleFree = 0f;
            idleMoveUntil = idleDeferFrom = -1;
            goAcross = float.NaN;
        }

        static float Reflect(float v, float lim)
        {
            if (v > lim) v = 2f * lim - v;
            else if (v < -lim) v = -2f * lim - v;
            return Mathf.Clamp(v, -lim, lim);
        }

        // The 4 Hz tick of FreeFor, on the bot's own phase (S11).
        bool IdleTick()
        {
            if (!H.Idle || T < idleNextFree) return false;
            idleNextFree = T + .25;
            return true;
        }

        // The gate planner's window check from a start time (delay included) with margin m.
        bool GateOk(GardenModel.Gate next, double from, float m)
        {
            float speed = SprintSpeed - GardenModel.LockCurrent;
            float enter = Mathf.Max(0f, next.Z - .6f - pL.z), exit = next.Z + .65f - pL.z;
            double t0 = from + .12 + enter / speed, t1 = from + .12 + exit / speed;
            for (double t = t0 - m; t <= t1 + m; t += .05)
                if (next.Lift(t) < GateClear) return false;
            return true;
        }

        // The robot planner's window check from a start time (delay included) with margin m.
        bool RobotOk(GardenModel.Robot next, double from, float m)
        {
            const float speed = 3.3f;
            float enter = Mathf.Max(0f, pL.x - (next.X + RobotBand)), exit = pL.x - (next.X - RobotBand);
            double t0 = from + .12 + enter / speed, t1 = from + .12 + exit / speed;
            for (double t = t0 - m; t <= t1 + m; t += .05)
                if (next.Danger(t, 6f)) return false;
            return true;
        }

        // FreeFor (2b-7 b): the planner's own window check scanned forward in .2 s steps up to 6 s, delay = P.Reaction.
        float GateFree(GardenModel.Gate next, float m)
        {
            for (float s = 0f; s <= 6f; s += .2f)
                if (GateOk(next, T + s + P.Reaction, m)) return s;
            return 6f;
        }

        float RobotFree(GardenModel.Robot next, float m)
        {
            for (float s = 0f; s <= 6f; s += .2f)
                if (RobotOk(next, T + s + P.Reaction, m)) return s;
            return 6f;
        }

        bool PacerFree(string k) =>
            !world.Pacer.TryGetValue(k, out var p) || p.who == this || p.until < T;

        void ReleasePace()
        {
            if (idleKey != null && world.Pacer.TryGetValue(idleKey, out var p) && p.who == this) world.Pacer.Remove(idleKey);
            idlePacing = false;
        }

        // A box point (a1 in [-r1, r1], a2 in [0, r2]) pulled toward the exact spot until it and .5 m round it are on
        // walkable ground (2b-7 a).
        Vector2 BoxPoint(Vector3 exact, Vector3 a1, float r1, Vector3 a2, float r2, Vector2 off)
        {
            off.x = Mathf.Clamp(off.x, -r1, r1);
            off.y = Mathf.Clamp(off.y, 0f, r2);
            var side = new Vector3(-a1.z, 0f, a1.x);
            for (int i = 0; i < 4; i++)
            {
                var p = exact + a1 * off.x + a2 * off.y;
                if (Solid(p + a1 * .5f, feetY) && Solid(p - a1 * .5f, feetY) && Solid(p + side * .5f, feetY) && Solid(p - side * .5f, feetY))
                    return off;
                off *= .5f;
            }
            return Vector2.zero;
        }

        // The hold of a wait at a gate (a1 = x), a robot (a1 = z) or the quay (a1 = x, a2 = back from the lip): the
        // planner's exact spot plus the box point the bot stands at. Only while waiting and not Locked (2.2).
        // - Snap-back: once FreeFor <= 1 s + its distance from the spot / 2.5, no step starts and a step under way stops
        //   where the bot stands. (The gate and robot boxes lie across the run and the run keeps the bot's x or z, so
        //   walking back to the exact spot would only be one more synchronized move before the go.)
        // - Personal space: a waiting bot within P.QueueGap sends it to the box point farthest from that bot, once per
        //   neighbour.
        // - Pacing (M10): after 1.5 s of waiting, with FreeFor >= 2 s plus the step's time, the wait becomes a pacing wait
        //   with p .35 if no other bot paces at that key; the pacer steps .3-.8 m to another box point every U(1.5, 4) s.
        // - Settling step (s2b_idle fix): gate and robot waits mostly last 2-4 s, too short for pacing (M10), and 59 % and
        //   55 % of their 1 Hz samples stood still. Once a wait spell, U(.6, 1.6) s in, with p .6, a .3-.5 m step to
        //   another box point while FreeFor >= 1.3 s (the box lies across the run, so the go is not put off).
        Cmd IdleHold(Cmd c, Vector3 a1, float r1, Vector3 a2, float r2)
        {
            if (!H.Idle || idleKey == null || waitKey == null || Locked()) return c;
            var exact = c.Goal;
            var here = Flat(pL - exact);
            float dist = here.magnitude;
            var cur = new Vector2(Vector3.Dot(here, a1), Vector3.Dot(here, a2));
            bool moving = T < idleMoveUntil;
            if (idleFree <= 1f + dist / 2.5f)
            {
                if (moving) { idleOff = BoxPoint(exact, a1, r1, a2, r2, cur); idleMoveUntil = -1; moving = false; }
            }
            else
            {
                if (!moving)
                    foreach (var o in world.Bots)
                    {
                        if (o == this || o.Pawn == null || o.waitKey == null || o.Stage != Stage || idleSpaced.Contains(o)) continue;
                        var d = Flat(o.pL - pL);
                        if (d.magnitude >= P.QueueGap) continue;
                        idleSpaced.Add(o);
                        Vector2 best = idleOff;
                        float far = -1f;
                        for (int i = 0; i < 4; i++)
                        {
                            var cand = new Vector2(i % 2 == 0 ? -r1 : r1, i < 2 ? 0f : r2);
                            float f = Flat(exact + a1 * cand.x + a2 * cand.y - o.pL).magnitude;
                            if (f > far) { far = f; best = cand; }
                        }
                        best = BoxPoint(exact, a1, r1, a2, r2, best);
                        float len = (best - cur).magnitude;
                        if (len < .15f) break;
                        idleOff = best;
                        idleMoveUntil = T + .25 + len / 2.0;
                        idleIntent = "옆 사람과 거리 두기";
                        Spaced++;
                        moving = true;
                        break;
                    }
                if (!idleRolled && Waited >= 1.5f && idleFree >= 2.6f && PacerFree(idleKey))
                {
                    idleRolled = true;
                    idlePacing = mrng.NextDouble() < .35;
                    idleNextPace = T;
                }
                if (idlePacing)
                {
                    world.Pacer[idleKey] = (this, T + .5);
                    if (!moving && T >= idleNextPace)
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            var cand = BoxPoint(exact, a1, r1, a2, r2,
                                new Vector2((float)(mrng.NextDouble() * 2.0 - 1.0) * r1, (float)mrng.NextDouble() * r2));
                            float len = (cand - cur).magnitude;
                            if (len < .3f || len > .8f) continue;
                            if (idleFree < 2f + .25f + len / 2f) break;
                            idleOff = cand;
                            idleMoveUntil = T + .25 + len / 2.0;
                            idleNextPace = T + 1.5 + 2.5 * mrng.NextDouble();
                            idleIntent = "서성이며 기다리기";
                            Paces++;
                            moving = true;
                            break;
                        }
                    }
                }
            }
            if (waitFrom != idleShiftWait)
            {
                idleShiftWait = waitFrom;
                idleShifted = false;
                idleShiftAt = .6 + mrng.NextDouble();
            }
            if (!moving && !idleShifted && T - waitFrom >= idleShiftAt && idleFree > 1f + dist / 2.5f)
            {
                idleShifted = true;
                if (idleFree >= 1.3f && mrng.NextDouble() < .6)
                    for (int i = 0; i < 8; i++)
                    {
                        var cand = BoxPoint(exact, a1, r1, a2, r2,
                            new Vector2((float)(mrng.NextDouble() * 2.0 - 1.0) * r1, (float)mrng.NextDouble() * r2));
                        float len = (cand - cur).magnitude;
                        if (len < .3f || len > .5f) continue;
                        idleOff = cand;
                        idleMoveUntil = T + .25 + len / 2.0;
                        idleIntent = "자세 고쳐 서기";
                        Shifts++;
                        moving = true;
                        break;
                    }
            }
            c.Goal = exact + a1 * idleOff.x + a2 * idleOff.y;
            c.Motor = MotorKind.Bounded;
            if (moving) c.Intent = idleIntent;
            return c;
        }

        // While a pace step, a personal-space step or a stutter is under way, a go the window allows waits for it to end,
        // at most .4 s (2b-7 b).
        bool IdleDefer()
        {
            bool busy = H.Idle && (T < idleMoveUntil || T < stutterUntil);
            if (!busy) { idleDeferFrom = -1; return false; }
            if (idleDeferFrom < 0) idleDeferFrom = T;
            return T - idleDeferFrom < .4;
        }

        bool Stuttering => H.Idle && T < stutterUntil;

        // A stutter step (2b-7 d): the window check failed but would pass with .3 s less margin (not below 0); once a
        // window, with p .05 (good), .08 (average) or .12 (novice), a forward tap of U(.12, .2) s, then the hold brings it
        // back. The planner checks the near miss and that the tap's end and .3 m past it stay out of the obstacle's band
        // (M5) after StutterReady; Guard runs after it as for every Cmd.
        bool StutterReady(string k) =>
            H.Idle && waitKey != null && T >= idleMoveUntil && !Locked() && !(stutterKey == k && T - stutterAt < 4.0);

        bool Stutter(string k, Vector3 fwd)
        {
            stutterKey = k;
            stutterAt = T;
            double p = P.Skill == "good" ? .05 : P.Skill == "novice" ? .12 : .08;
            if (mrng.NextDouble() >= p) return false;
            stutterDir = fwd;
            stutterUntil = T + .12 + .08 * mrng.NextDouble();
            Stutters++;
            world.Line("bot_stutter")?.S("bot", Name).S("at", k).F("free", idleFree, "0.##").End();
            return true;
        }

        Cmd StutterCmd(Cmd hold) =>
            new Cmd { Dir = stutterDir, Speed = RunSpeed, Feed = hold.Feed, Precise = true, Motor = MotorKind.Bounded, Intent = "나가려다 멈칫" };
    }
}
