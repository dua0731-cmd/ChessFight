using System;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // ④ A crab on a PC that only draws the characters, led by the host's word (MenagerieNet, 12-26): when it strikes, with which
    // claw and where to, whether its jaws closed on somebody and when they lost them are the host's; its steps toward whoever
    // comes are its own, by the pawns it draws at the same clock, and the whole course of a catch follows from when it closed.
    public sealed partial class BeachCrab
    {
        struct Word
        {
            public Act act;
            public int side, reach;
            public double since;
            public bool near;
            public Vector3 off, to;        // toward whoever comes: how far, and where it goes
            public float yaw, step, raise; // the strike's aim
        }

        const float SlipW = 10f, Same = .12f;
        readonly MenagerieWords<Word> words = new MenagerieWords<Word>();
        MenagerieSlip slip, slipYaw;
        bool led;

        public bool Led => led;

        static double SlotOf(double caughtAt) => Math.Floor(caughtAt / CrabGrip.SlotT);

        // When the catch this act belongs to closes (or closed).
        static double ClosedAt(Act act, double since) => act == Act.Strike ? since + CrabGrip.StrikeT : act == Act.Shake ? since - CrabGrip.LiftT : since;

        internal bool OnTheMove => Does == Act.Strike;

        // (its aim goes on with them until LockT: said at every turn until then)
        internal double ChangedAt(double now) => Does == Act.Strike && now + phase - DoesAt < CrabGrip.LockT + .06 ? now : DoesAt - phase;

        internal void Say(ref MenagerieBits b, double now)
        {
            double t = now + phase;
            Vector3 o = Off(t, out _);
            b.Put((int)Does, 3);
            b.Put(Side, 1);
            b.Put(Reach, 1);
            b.Ago(t - DoesAt, 128, 10);
            // (a catch's strokes are drawn by the slot it closed in: the same one, however the time is rounded)
            b.Put((int)((long)SlotOf(ClosedAt(Does, DoesAt)) & 1), 1);
            b.Flag(offW > (CrabGrip.NearW + CrabGrip.BackW) * .5f);
            b.Sign(o.x, .8f, 8);
            b.Sign(o.z, .8f, 8);
            b.Sign(o.y, 2f * CrabGrip.FaceMost, 7);
            b.Sign(offTo.x, .8f, 8);
            b.Sign(offTo.z, .8f, 8);
            b.Sign(offTo.y, 2f * CrabGrip.FaceMost, 7);
            b.Sign(Does == Act.Strike ? aimAt : aimYaw, 64f, 10);
            b.Sign(Does == Act.Strike ? reachAt : aimReach, CrabGrip.AimR, 7);
            b.Sign(Does == Act.Strike ? raiseAt : aimRaise, CrabGrip.RaiseMost, 8);
        }

        internal void Hear(ref MenagerieBits b, double at)
        {
            var w = new Word();
            double t = at + phase;
            w.act = (Act)Mathf.Min(b.Get(3), (int)Act.Miss);
            w.side = b.Get(1);
            w.reach = b.Get(1);
            w.since = t - b.Ago(128, 10, out _);
            bool odd = b.Get(1) != 0;
            double closed = ClosedAt(w.act, w.since), slot = SlotOf(closed);
            if (((long)slot & 1) != 0 != odd)
            {
                // on the other side of a slot's edge by the rounding
                double under = slot * CrabGrip.SlotT, over = under + CrabGrip.SlotT, to = closed - under < over - closed ? under - 1e-3 : over + 1e-3;
                if (Math.Abs(to - closed) < .02) w.since += to - closed;
            }
            w.near = b.Flag();
            w.off.x = b.Sign(.8f, 8);
            w.off.z = b.Sign(.8f, 8);
            w.off.y = b.Sign(2f * CrabGrip.FaceMost, 7);
            w.to.x = b.Sign(.8f, 8);
            w.to.z = b.Sign(.8f, 8);
            w.to.y = b.Sign(2f * CrabGrip.FaceMost, 7);
            w.yaw = b.Sign(64f, 10);
            w.step = b.Sign(CrabGrip.AimR, 7);
            w.raise = b.Sign(CrabGrip.RaiseMost, 8);
            words.Add(t, w);
        }

        void Listen(double now)
        {
            led = words.Led(now);
            if (!led) return;
            maybe = null;
            doubt = 0f;
            if (!words.Take(now, out double t, out var w)) return;
            const double step = 1.0 / 120.0;
            Vector3 was = StepAt(now), wasV = (was - StepAt(now - step)) * 120f;
            float yaw = YawAt(now), yawV = Mathf.DeltaAngle(YawAt(now - step), yaw) * 120f;
            slip = slipYaw = default;
            Heed(w, t, now);
            Vector3 off = was - StepAt(now), offV = wasV - (StepAt(now) - StepAt(now - step)) * 120f;
            float offYaw = Mathf.DeltaAngle(YawAt(now), yaw), offYawV = yawV - Mathf.DeltaAngle(YawAt(now - step), YawAt(now)) * 120f;
            // (as it was before the word, when nothing moved it)
            if (off.sqrMagnitude < 1e-8f && Mathf.Abs(offYaw) < 1e-3f) return;
            slip = MenagerieSlip.Of(off, Vector3.ClampMagnitude(offV, 1.5f), now, SlipW);
            slipYaw = MenagerieSlip.Of(offYaw, Mathf.Clamp(offYawV, -120f, 120f), now, SlipW);
        }

        void Heed(in Word w, double t, double now)
        {
            // its own steps: set right only when they have gone another way
            Vector3 o = Off(t, out Vector3 v);
            bool apart = new Vector2(o.x - w.off.x, o.z - w.off.z).sqrMagnitude > .015f * .015f || Mathf.Abs(o.y - w.off.y) > 1f;
            if (apart || w.act == Act.Strike && (offTo - w.to).sqrMagnitude > .01f)
            {
                off = w.off;
                offV = v;
                offAt = t;
                offTo = w.to;
                offW = w.near ? CrabGrip.NearW : CrabGrip.BackW;
            }

            switch (w.act)
            {
                case Act.Strike:
                    if (Does == Act.Strike && Math.Abs(DoesAt - w.since) < Same)
                    {
                        aimAt = w.yaw;
                        reachAt = w.step;
                        raiseAt = w.raise;
                        return;
                    }
                    if (Closed(w.since + CrabGrip.StrikeT)) return;   // judged already
                    Drop(now);
                    StrikeAs(w, now);
                    return;
                case Act.Lift:
                case Act.Shake:
                {
                    double closed = ClosedAt(w.act, w.since);
                    if ((Does == Act.Lift || Does == Act.Shake) && Math.Abs(hold.CaughtAt - closed) < Same) return;
                    // (set down and on guard again by this PC's own clock)
                    if (hold != null && Math.Abs(hold.CaughtAt - closed) < Same && now >= hold.EndAt - .05) return;
                    if (Does == Act.Miss && Math.Abs(DoesAt - closed) < Same) { Misses--; closed = DoesAt; }
                    else Drop(now);
                    CatchAs(w, closed, now);
                    return;
                }
                case Act.Miss:
                    if (Does == Act.Miss && Math.Abs(DoesAt - w.since) < Same) return;
                    if (now >= w.since + CrabGrip.MissT) { if (Does != Act.Walk) { Drop(now); End(now); } return; }
                    if (Does == Act.Walk && readyAt > w.since) return;
                    if ((Does == Act.Lift || Does == Act.Shake) && w.since < hold.CaughtAt + Same)
                    {
                        // nobody in it there
                        double at = hold.CaughtAt;
                        var before = hold.Before;
                        Catches--;
                        Misses++;
                        if (!Gone(Held)) spared.Remove(Held);
                        Let(now);
                        hold = before;
                        Begin(Act.Miss, at);
                        return;
                    }
                    if (Does == Act.Lift || Does == Act.Shake)
                    {
                        // gone from the claw there
                        doubt = 0f;
                        Lose(now);
                        DoesAt = w.since;
                        return;
                    }
                    if (Does == Act.Walk) { Side = w.side; Reach = w.reach; }
                    aimYaw = w.yaw;
                    aimReach = w.step;
                    aimRaise = w.raise;
                    lungeEnd = StepOut();
                    Misses++;
                    Begin(Act.Miss, w.since);
                    return;
                default:
                    if (Does == Act.Walk || t < DoesAt) return;
                    if (Does == Act.Miss && now >= DoesAt + CrabGrip.MissT - .1) return;
                    if (Does == Act.Shake && now >= hold.EndAt - .1) return;
                    Drop(now);
                    End(now);
                    return;
            }
        }

        // Whether this PC's own claw has closed already on a strike closing at `at`.
        bool Closed(double at) =>
            Does == Act.Miss && Math.Abs(DoesAt - at) < Same || hold != null && Math.Abs(hold.CaughtAt - at) < Same;

        // Out of whatever catch it is in the middle of.
        void Drop(double now)
        {
            if (Does != Act.Lift && Does != Act.Shake) return;
            Let(now);
            hold.Cut(now);
        }

        Vector3 StepOut()
        {
            Vector3 g0 = CrabGrip.Table(CrabGrip.StrikeClip(Side, Reach), CrabGrip.StrikeT, CrabGrip.Part.G);
            lungeG = CrabGrip.Swayed(index, DoesAt + CrabGrip.StrikeT, CrabGrip.Raised(g0, Side, Reach, aimRaise));
            lungeG.y = 0f;
            Vector3 way = CrabGrip.Turned(lungeG, aimYaw);
            way.y = 0f;
            return way.sqrMagnitude > 1e-6f ? way.normalized * aimReach : Vector3.zero;
        }

        // The host's strike, from as this one stands: begun a moment ago already, it gets there with it all the same.
        void StrikeAs(in Word w, double now)
        {
            float yaw = YawAt(now), raise = Side == w.side ? RaiseAt(now) : 0f;
            Vector3 lunge = LungeAt(now);
            Side = w.side;
            Reach = w.reach;
            aimYaw = aimAt = w.yaw;
            aimReach = reachAt = w.step;
            aimRaise = raiseAt = w.raise;
            Begin(Act.Strike, w.since);
            Vector3 to = StepOut();
            float e = Mathf.Min(.6f, T.Ease((float)(now - w.since) / CrabGrip.TurnIn));
            yawFrom = Mathf.Clamp((yaw - aimYaw * e) / (1f - e), -60f, 60f);
            raiseFrom = Mathf.Clamp((raise - aimRaise * e) / (1f - e), -CrabGrip.RaiseMost, CrabGrip.RaiseMost);
            lungeFrom = Vector3.ClampMagnitude((lunge - to * e) / (1f - e), .3f);
            offTo.y = 0f;
            off.y = offV.y = 0f;
            Aimed = null;
            Strikes++;
        }

        // The host's claw has somebody (whoever is drawn nearest to it), closed at clock `closed`.
        void CatchAs(in Word w, double closed, double now)
        {
            Side = w.side;
            Reach = w.reach;
            aimYaw = w.yaw;
            aimReach = w.step;
            aimRaise = w.raise;
            DoesAt = closed - CrabGrip.StrikeT;
            lungeEnd = StepOut();
            var course = new CrabGrip.Hold(index, Side, Reach, closed, aimYaw, lungeEnd, aimRaise, hold);
            if (now >= course.EndAt) { hold = course; End(course.EndAt); return; }
            Vector3 g = FileAt(now) + StartRotation * (course.StepAt(now) + Off(now, out _) + course.Local(now, CrabGrip.Part.G));
            ILaunchable best = null;
            float near = 1.2f;
            if (now < course.LetAt)
                foreach (var one in MenagerieReach.Launchables(g, new Vector3(1.6f, 1.6f, 1.6f), StartRotation))
                {
                    if (Gone(one) || heldByAny.Contains(one)) continue;
                    float d = (CrabGrip.Neck(one, out _) - g).magnitude;
                    if (d >= near) continue;
                    near = d;
                    best = one;
                }
            Take(best, course);
            if (now >= course.ShakeAt) Begin(Act.Shake, course.ShakeAt);
        }
    }
}
