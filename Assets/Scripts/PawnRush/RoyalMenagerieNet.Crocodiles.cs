using System;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // ⑤ A crocodile on a PC that only draws the characters, led by the host's word (MenagerieNet, 12-26): where it swims to,
    // when it rears and on whom, and whether its jaws had them are the host's. On the hunt test's path it is the clock's (the
    // path from when it reared), off it the word's place, way and speed carried on; what is off eased away.
    public sealed partial class BridgeCrocodile
    {
        struct Word
        {
            public Does does;
            public double since;            // on the path: when it reared (lockAt)
            public bool backing, judged, caught;
            public float along, aim, deep, rise, yaw, speed, turn, left, eye;
            public Vector3 at;
        }

        const float SlipW = 15f, FarOff = 2.5f, Wide = 20.47f;
        readonly MenagerieWords<Word> words = new MenagerieWords<Word>();
        MenagerieSlip eased, easedYaw;
        // off the path: where it is by the word (its shoulders' way), without what is eased away; idle: how far off its loop
        Vector3 toldAt, loopGap;
        float toldYaw, toldSpeed, toldTurn, loopYaw;
        double toldWhen;
        bool led, met;               // met: the host has said once where it is

        // Set where the host has it, far from here: a cut, nobody is swept along.
        double cutAt = double.NaN;
        protected override bool JumpsBetween(double from, double to) => from < cutAt && cutAt <= to;

        public bool Led => led;

        // (its spot goes on with them as it rears: said at every turn until it stands)
        internal double ChangedAt(double now) => does == Does.Lock && now + phase - since < T.CrocFollowT + .1 ? now : since - phase;

        // On the host: what was said last, and how much another word is wanted - how far off (m) it is from where that word has it
        // by now, more the longer ago, most when what it does has changed.
        Word last;
        double lastSaid = double.NaN;

        internal float Need(double now)
        {
            double t = now + phase;
            if (double.IsNaN(lastSaid) || t < lastSaid) return 100f;
            float need = (float)(t - lastSaid) * .6f + (now - ChangedAt(now) < MenagerieNet.JustNow ? .15f : 0f);
            if (last.does != does || last.backing != Backing || last.judged != judged || last.caught != caught || OnPath && last.since != lockAt) return need + 3f;
            if (OnPath) return need + Mathf.Abs(aim - last.aim) + Mathf.Abs(deep - last.deep) + Mathf.Abs(rise - last.rise);
            Vector3 there = last.at;
            float way = last.yaw;
            if (does == Does.Idle)
            {
                there += T.Croc(index, t, out float loop) - T.Croc(index, lastSaid, out float loopThen);
                way += Mathf.DeltaAngle(loopThen, loop);
            }
            else Swim(ref there, ref way, last.speed, last.turn, Mathf.Min((float)(t - lastSaid), .4f));
            return need + (at - there).magnitude + Mathf.Abs(Mathf.DeltaAngle(way, yawNow)) * .015f;
        }

        internal void Say(ref MenagerieBits b, double now)
        {
            double t = now + phase;
            lastSaid = t;
            last = new Word { does = does, since = lockAt, backing = Backing, judged = judged, caught = caught, aim = aim, deep = deep, rise = rise, at = at, yaw = yawNow, speed = speed, turn = turnRate };
            b.Put((int)does, 3);
            b.Ago(t - (OnPath ? lockAt : since), 128, 10);
            b.Flag(Backing);
            b.Flag(judged);
            b.Flag(caught);
            b.Span(does == Does.Track ? planAlong : frameAlong, 0f, T.BridgeLen, 11);
            if (OnPath)
            {
                b.Sign(aim, T.CrocAimShift, 8);
                b.Span(deep, T.ReachNear, T.ReachFar, 6);
                b.Span(rise, 0f, T.CrocRise, 5);
                return;
            }
            Vector3 p = at - T.BridgeM;
            b.Sign(p.x, Wide, 12);
            b.Sign(p.z, Wide, 12);
            b.Span(at.y, T.PoolWater - 1.2f, T.PoolWater + .4f, 7);
            b.Span(yawNow, -180f, 180f, 10);
            b.Sign(speed, 5f, 8);
            b.Sign(turnRate, 180f, 8);
            b.Span(left, 0f, 3.1f, 5);
            b.Sign(eye, T.CrocEye, 4);
        }

        internal void Hear(ref MenagerieBits b, double when)
        {
            var w = new Word();
            double t = when + phase;
            w.does = (Does)Mathf.Min(b.Get(3), (int)Does.Return);
            w.since = t - b.Ago(128, 10, out _);
            w.backing = b.Flag();
            w.judged = b.Flag();
            w.caught = b.Flag();
            w.along = b.Span(0f, T.BridgeLen, 11);
            if (Path(w.does))
            {
                w.aim = b.Sign(T.CrocAimShift, 8);
                w.deep = b.Span(T.ReachNear, T.ReachFar, 6);
                w.rise = b.Span(0f, T.CrocRise, 5);
            }
            else
            {
                float x = b.Sign(Wide, 12), z = b.Sign(Wide, 12);
                w.at = new Vector3(T.BridgeM.x + x, b.Span(T.PoolWater - 1.2f, T.PoolWater + .4f, 7), T.BridgeM.z + z);
                w.yaw = b.Span(-180f, 180f, 10);
                w.speed = b.Sign(5f, 8);
                w.turn = b.Sign(180f, 8);
                w.left = b.Span(0f, 3.1f, 5);
                w.eye = b.Sign(T.CrocEye, 4);
            }
            words.Add(t, w);
        }

        static bool Path(Does what) => what == Does.Lock || what == Does.Bite || what == Does.Recover;

        // Whether it is led now; on its own again (the host left, or no word), its own hunt from where it is drawn.
        bool Listens(double now)
        {
            bool was = led;
            led = words.Led(now);
            if (was && !led) Alone(now);
            return led;
        }

        // A step of it led: the host's newest word, then its path, its loop or its swim.
        void Follow(double now, float dt)
        {
            Vector3 was = at;
            float wasYaw = yawNow;
            Let();
            if (words.Take(now, out double t, out var w)) Heed(w, t, now, dt);
            if (OnPath)
            {
                if (does == Does.Lock && PathTime(now) >= T.CrocLockH + T.SnapLock) Enter(Does.Bite, now);
                if (does == Does.Bite && PathTime(now) >= T.CrocBiteH)
                {
                    // whom it has by what is drawn here; the host's word puts it right within a moment
                    caught = Bite(now);
                    nearest = null;
                    judged = true;
                    if (!caught) Misses++;
                    Enter(Does.Recover, now);
                }
                PathPose(now, out at, out yawNow);
                speed = Vector3.Dot(Flat(at - was), Forward(yawNow)) / dt;
                turnRate = Mathf.DeltaAngle(wasYaw, yawNow) / dt;
            }
            else
            {
                if (does == Does.Idle)
                {
                    toldAt = T.Croc(index, now, out float yaw) + loopGap;
                    toldYaw = yaw + loopYaw;
                    speed = T.CrocV;
                    turnRate = Mathf.DeltaAngle(wasYaw, yawNow) / dt;
                }
                else
                {
                    if (now - toldWhen > .4) { toldSpeed = Mathf.MoveTowards(toldSpeed, 0f, T.CrocBrake * dt); toldTurn = Mathf.MoveTowards(toldTurn, 0f, T.CrocTurnAccel * dt); }
                    Swim(ref toldAt, ref toldYaw, toldSpeed, toldTurn, dt);
                    left = Mathf.Max(0f, left - Mathf.Max(0f, toldSpeed) * dt);
                    speed = toldSpeed;
                    turnRate = toldTurn;
                }
                at = toldAt + eased.At(now);
                yawNow = Mathf.DeltaAngle(0f, toldYaw + easedYaw.At(now).x);
            }
            vel = (at - was) / dt;
        }

        // On for s seconds: its shoulders the way it faces, its root behind them.
        static void Swim(ref Vector3 root, ref float yaw, float v, float turn, float s)
        {
            Vector3 shoulders = root + Forward(yaw) * T.CrocShoulder + Forward(yaw + turn * s * .5f) * (v * s);
            yaw = Mathf.DeltaAngle(0f, yaw + turn * s);
            root = shoulders - Forward(yaw) * T.CrocShoulder;
        }

        void Heed(in Word w, double t, double now, float dt)
        {
            double before = now - dt;      // where it stands is of its last step
            Vector3 drawn = at, drawnV = vel;
            float drawnYaw = yawNow, drawnTurn = turnRate;
            if (Path(w.does))
            {
                if (OnPath && Math.Abs(lockAt - w.since) < .1)
                {
                    bool flips = w.judged && judged && caught != w.caught, judges = w.judged && !judged;
                    if (!flips && !judges && Mathf.Abs(aim - w.aim) < .012f && Mathf.Abs(deep - w.deep) < .02f && Mathf.Abs(rise - w.rise) < .02f) return;
                    aim = w.aim;
                    deep = w.deep;
                    rise = w.rise;
                    if (flips)
                    {
                        caught = w.caught;
                        Misses += caught ? -1 : 1;
                    }
                    else if (judges)
                    {
                        judged = true;
                        caught = w.caught;
                        if (!caught) Misses++;
                        Enter(Does.Recover, now);
                    }
                }
                else
                {
                    if (does != Does.Track && does != Does.Wait) Snaps++;
                    frameAlong = planAlong = w.along;
                    Frame();
                    aim = w.aim;
                    deep = w.deep;
                    rise = w.rise;
                    lockGap = lockGapV = Vector3.zero;
                    lockYaw = lockYawV = 0f;
                    lockAt = w.since;
                    swapAt = double.NegativeInfinity;
                    backAt = double.NaN;
                    target = nearest = null;
                    judged = w.judged;
                    caught = w.caught;
                    if (judged && !caught) Misses++;
                    does = w.does;
                    leaving = false;
                    since = w.does == Does.Lock ? w.since : w.does == Does.Bite ? w.since + T.SnapLock : w.since + T.SnapLock + T.LungeT;
                    ringFrom = T.BridgeAt(frameAlong, T.CrocRingY(deep, Side));
                }
                Vector3 g = T.CrocGripAt(deep, T.CrocBiteH, frameAlong, aim, pathDir, Side);
                ringAt = new Vector3(g.x, T.BridgeAt(frameAlong, T.CrocRingY(deep, Side)).y, g.z);
                eased = easedYaw = default;
                PathPose(before, out Vector3 p0, out float y0);
                PathPose(now, out Vector3 p1, out float y1);
                Slip(drawn - p0, drawnV - (p1 - p0) / dt, Mathf.DeltaAngle(y0, drawnYaw), drawnTurn - Mathf.DeltaAngle(y0, y1) / dt, before);
                return;
            }

            if (OnPath && t < lockAt) return;      // said before it reared
            if (does != w.does)
            {
                if (w.does == Does.Track && (does == Does.Idle || does == Does.Return)) Snaps++;
                if (w.does == Does.Track || w.does == Does.Wait) judged = caught = false;
                if (w.does == Does.Idle) { mergedAt = before; mergeFor = T.CrocMergeT; }
                Enter(w.does, now);
                since = w.since;
                target = null;
            }
            if (!w.backing) backAt = double.NaN;
            else if (double.IsNaN(backAt)) backAt = now;
            frameAlong = planAlong = w.along;
            if (does == Does.Track || does == Does.Wait) Frame();
            aim = 0f;
            left = w.left;
            eye = w.eye;
            toldWhen = t;
            toldSpeed = w.speed;
            toldTurn = w.turn;
            Vector3 v;
            float turn;
            if (does == Does.Idle)
            {
                loopGap = w.at - T.Croc(index, t, out float ly);
                loopYaw = Mathf.DeltaAngle(ly, w.yaw);
                if (loopGap.sqrMagnitude < 1e-3f && Mathf.Abs(loopYaw) < 1f) { loopGap = Vector3.zero; loopYaw = 0f; }
                Vector3 l0 = T.Croc(index, before, out float a0), l1 = T.Croc(index, now, out float a1);
                toldAt = l0 + loopGap;
                toldYaw = a0 + loopYaw;
                v = (l1 - l0) / dt;
                turn = Mathf.DeltaAngle(a0, a1) / dt;
            }
            else
            {
                toldAt = w.at;
                toldYaw = w.yaw;
                Swim(ref toldAt, ref toldYaw, w.speed, w.turn, Mathf.Clamp((float)(before - t), -.05f, .3f));
                Vector3 on = toldAt;
                float onYaw = toldYaw;
                Swim(ref on, ref onYaw, w.speed, w.turn, dt);
                v = (on - toldAt) / dt;
                turn = w.turn;
            }
            Slip(drawn - toldAt, drawnV - v, Mathf.DeltaAngle(toldYaw, drawnYaw), drawnTurn - turn, before);
        }

        void Slip(Vector3 off, Vector3 v, float offYaw, float turn, double from)
        {
            // (the first time: straight there)
            bool first = !met;
            met = true;
            if (first || off.magnitude > FarOff)
            {
                eased = easedYaw = default;
                if (off.sqrMagnitude > .01f) cutAt = from + Time.fixedDeltaTime * .5;   // (in this step)
                return;
            }
            eased = MenagerieSlip.Of(off, v, from, SlipW);
            easedYaw = MenagerieSlip.Of(offYaw, turn, from, SlipW);
        }

        // Its own hunt goes on from where it is drawn (at, yawNow, vel, speed and turnRate are of its last step).
        void Alone(double now)
        {
            float dt = Time.fixedDeltaTime;
            target = null;
            leaving = false;
            idleFrom = double.NaN;
            if (OnPath) return;            // on the clock's path still, what is off in it dying down
            eased = easedYaw = default;
            backAt = double.NaN;
            planLen = left = 0f;
            planN = planAt = 0;
            switch (does)
            {
                case Does.Idle:
                {
                    Vector3 loop = T.Croc(index, now, out float yaw), loopWas = T.Croc(index, now - dt, out float yawWas);
                    mergeGap = at - loopWas;
                    mergeYaw = Mathf.DeltaAngle(yawWas, yawNow);
                    mergeGapV = vel - (loop - loopWas) / dt;
                    mergeYawV = turnRate - Mathf.DeltaAngle(yawWas, yaw) / dt;
                    mergeFor = Mathf.Max(T.CrocMergeT, Mathf.Max(Flat(mergeGap).magnitude / .5f, Mathf.Abs(mergeYaw) / 30f));
                    mergedAt = now - dt;
                    return;
                }
                case Does.Wait:
                {
                    AtPost(out Vector3 gap, out float gapYaw);
                    if (Flat(gap).magnitude < .7f && Mathf.Abs(gapYaw) < 25f) Lie(now, gap, gapYaw);
                    else Home(now, false);
                    return;
                }
                case Does.Track:
                    if (!PlanTrack(planAlong, 99f)) Home(now, true);
                    return;
                default:
                    PlanJoin(now);
                    return;
            }
        }
    }
}
