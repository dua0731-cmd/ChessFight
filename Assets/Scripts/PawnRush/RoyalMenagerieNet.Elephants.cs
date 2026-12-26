using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // ② An elephant on a PC that only draws the characters, led by the host's word (MenagerieNet, 12-26): whom it follows, when
    // it reaches and whether it caught them are the host's; its walk is its own (Steer: its steps are planned by what it
    // wants), set on the host's a few times a second, what is off eased away.
    public sealed partial class HuntingElephant
    {
        struct Word
        {
            public Does does;
            public double since;
            public bool aged, missed;
            public Vector3 at, spot;       // spot: the followed one's feet, the ring, where the coil closed
            public float yaw, speed, turn;
        }

        const float SlipW = 8f, FarOff = 2.5f;
        readonly MenagerieWords<Word> words = new MenagerieWords<Word>();
        MenagerieSlip slip, slipYaw;
        Vector3 said;
        bool led, met;                     // met: the host has said once where it is

        // Set where the host has it, far from here: a cut, nobody is swept along.
        double cutAt = double.NaN;
        protected override bool JumpsBetween(double from, double to) => from < cutAt && cutAt <= to;

        public bool Led => led;

        internal bool OnTheMove => does == Does.Track || does == Does.Lock || does == Does.Back;

        internal double ChangedAt(double now) => System.Math.Max(since, swapAt) - phase;

        internal void Say(ref MenagerieBits b, double now)
        {
            double t = now + phase;
            Vector3 p = does == Does.Track ? paceAt : does == Does.Lock ? ringAt : does == Does.Hold || does == Does.Empty ? closedAt : at;
            b.Put((int)does, 3);
            b.Ago(t - since, 100, 9);
            b.Flag(missed);
            b.Span(at.x, T.BoardX0 - 1f, T.BoardX1 + 1f, 11);
            b.Span(at.z, T.BoardZ0 - 1f, T.BoardZ1 + 1f, 11);
            b.Span(yaw, -180f, 180f, 10);
            b.Span(speed, 0f, 1.6f, 7);
            b.Sign(turnRate, 64f, 7);
            b.Span(p.x, T.BoardX0 - 1f, T.BoardX1 + 1f, 11);
            b.Span(p.z, T.BoardZ0 - 1f, T.BoardZ1 + 1f, 11);
            b.Span(p.y, T.ReachLow, T.ReachHigh, 5);
        }

        internal void Hear(ref MenagerieBits b, double at)
        {
            var w = new Word();
            double t = at + phase;
            w.does = (Does)Mathf.Min(b.Get(3), (int)Does.Back);
            w.since = t - b.Ago(100, 9, out w.aged);
            w.missed = b.Flag();
            float x = b.Span(T.BoardX0 - 1f, T.BoardX1 + 1f, 11), z = b.Span(T.BoardZ0 - 1f, T.BoardZ1 + 1f, 11);
            w.at = new Vector3(x, 0f, z);
            w.yaw = b.Span(-180f, 180f, 10);
            w.speed = b.Span(0f, 1.6f, 7);
            w.turn = b.Sign(64f, 7);
            x = b.Span(T.BoardX0 - 1f, T.BoardX1 + 1f, 11);
            z = b.Span(T.BoardZ0 - 1f, T.BoardZ1 + 1f, 11);
            w.spot = new Vector3(x, b.Span(T.ReachLow, T.ReachHigh, 5), z);
            words.Add(t, w);
        }

        // Each step before it moves: whether it is led now, and the host's newest word. On its own again (the host left, or no
        // word): from where it is drawn.
        void Listen(double now, float dt)
        {
            bool was = led;
            led = words.Led(now);
            if (led)
            {
                if (words.Take(now, out double t, out var w)) Heed(w, t, now, dt);
                return;
            }
            if (!was) return;
            at += slip.At(now - dt);
            yaw = Wrapped(yaw + slipYaw.At(now - dt).x);
            slip = slipYaw = default;
            if (does == Does.Track && Gone(target)) { target = null; does = Does.Back; since = now; }
        }

        static float Wrapped(float deg) => Mathf.Repeat(deg + 180f, 360f) - 180f;

        void Heed(in Word w, double t, double now, float dt)
        {
            // where the host's is by its last step (this one comes after), as its word had it going
            double before = now - dt;
            float on = Mathf.Clamp((float)(before - t), -.05f, .3f), to = Wrapped(w.yaw + w.turn * on);
            Vector3 place = w.at + T.Ahead(w.yaw + w.turn * on * .5f) * (w.speed * on), drawn = at + slip.At(before), off = drawn - place;
            place.y = at.y;
            off.y = 0f;
            float offYaw = Mathf.DeltaAngle(to, yaw + slipYaw.At(before).x);
            bool first = !met;                 // (the first time: straight there)
            met = true;
            if (first || off.magnitude > FarOff)
            {
                slip = slipYaw = default;
                if (off.sqrMagnitude > .01f) cutAt = now;
            }
            else
            {
                slip = MenagerieSlip.Of(off, T.Ahead(yaw) * speed + slip.SpeedAt(before) - T.Ahead(to) * w.speed, before, SlipW);
                slipYaw = MenagerieSlip.Of(offYaw, turnRate + slipYaw.SpeedAt(before).x - w.turn, before, SlipW);
            }
            at = place;
            yaw = to;
            speed = w.speed;
            turnRate = w.turn;

            switch (w.does)
            {
                case Does.Track:
                    said = Flat(w.spot);
                    if (does != Does.Track)
                    {
                        if ((does == Does.Lock || does == Does.Hold || does == Does.Empty) && t < since - .02) return;   // (said before that)
                        does = Does.Track;
                        since = w.since;
                        Hunts++;
                        target = By(said, 1.5f);
                        paceOf = null;
                    }
                    else if (Gone(target) || Flat(transform.parent.InverseTransformPoint(target.LaunchFrom) - said).magnitude > 1f)
                    {
                        var one = By(said, 1f);
                        if (one != null && one != target) { target = one; swapAt = now; }
                    }
                    return;
                case Does.Lock:
                    if ((does == Does.Hold || does == Does.Empty) && since > w.since) return;   // closed already
                    if (does == Does.Lock && System.Math.Abs(since - w.since) < .1) { ringAt = Flat(w.spot); return; }
                    ringAt = Flat(w.spot);
                    target = By(ringAt, 2.5f);
                    if (target == null) pace = Vector3.zero;
                    does = Does.Lock;
                    since = actionAt = w.since;
                    Locks++;
                    StartReach();
                    return;
                case Does.Hold:
                case Does.Empty:
                    Closed(w, now);
                    return;
                default:
                    if (does == w.does) return;
                    // (its own Hold or Empty is over by the clock, as the host's; a word from before it began is not of it)
                    if ((does == Does.Lock || does == Does.Hold || does == Does.Empty) && t < since) return;
                    does = w.does;
                    caught = null;
                    since = w.aged ? now - 6.0 : w.since;
                    target = null;
                    return;
            }
        }

        // The host's coil has closed: on whom, or on nobody - whatever this PC made of it.
        void Closed(in Word w, double now)
        {
            bool over = now >= w.since + (w.missed ? T.EmptyT : T.HoldT);
            bool mine = (does == Does.Hold || does == Does.Empty) && System.Math.Abs(since - w.since) < .35;
            if (over)
            {
                if (does == Does.Track || does == Does.Lock) { target = null; does = Does.Back; since = now; }
                return;
            }
            if (mine && missed == w.missed)
            {
                if ((w.spot - closedAt).magnitude > .06f && !missed && now - w.since < .4)
                {
                    reachAt = reachBefore = closedAt = w.spot;
                    grabFeet = closedAt - Vector3.up * T.CoilAbove;
                    HoldsFrom(0f);
                }
                return;
            }
            if (mine) { if (missed) Misses--; else Catches--; }
            else if (does != Does.Lock || System.Math.Abs(actionAt - (w.since - T.LockT)) > .1)
            {
                Locks++;
                actionAt = w.since - T.LockT;
            }
            since = w.since;
            missed = w.missed;
            target = reachFor = lockedOn = null;
            reachV = heldOff = Vector3.zero;
            reachAt = reachBefore = closedAt = w.spot;
            grabFeet = closedAt - Vector3.up * T.CoilAbove;
            does = missed ? Does.Empty : Does.Hold;
            caught = missed ? null : By(Flat(closedAt), 1.5f);
            // (let be for a while as there, should this PC take over)
            if (caught is UnityEngine.Object key) spared[key] = since + T.CarryT + T.DizzyT + T.SpareT;
            if (missed) { Misses++; return; }
            Catches++;
            HoldsFrom(0f);
        }

        // After the one the host's follows, as this PC draws them (nobody there: where the host saw them).
        void Trail(double now, float u, float dt)
        {
            Vector3 p = Gone(target) ? said : Flat(transform.parent.InverseTransformPoint(target.LaunchFrom));
            if ((p - said).magnitude > 3f) p = said;
            After(p, u, dt);
        }

        // Whoever is nearest to `spot` on the board (their feet, flat), within r; null nobody.
        ILaunchable By(Vector3 spot, float r)
        {
            var parent = transform.parent;
            ILaunchable best = null;
            foreach (var one in MenagerieReach.Launchables(parent.TransformPoint(spot + Vector3.up * (T.HuntHigh * .5f)), new Vector3(r + .4f, T.HuntHigh * .5f + .5f, r + .4f), parent.rotation))
            {
                if (Gone(one)) continue;
                float d = Flat(parent.InverseTransformPoint(one.LaunchFrom) - spot).magnitude;
                if (d > r) continue;
                r = d;
                best = one;
            }
            return best;
        }
    }
}
