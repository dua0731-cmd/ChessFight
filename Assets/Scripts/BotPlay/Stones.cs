using System;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Things to stand on over a depth, a leap from one to the next, that go by a clock or by none (R1152, 12-26): the chapel's
    // floating dishes, its censers and its trumpets, the jewel workshop's sieves and grindstones, the garden's leaning drums
    // (GardenStones.cs). A person's piece over such things is tied to the very ones that person stood on at that very moment. Here the
    // seconds yet are reckoned backwards from the far side, for each of them at every moment of the next few seconds, once for all
    // bots; whoever stands on one asks which leap leaves the least (RoutePilot.Stones.cs). No Unity but its vectors:
    // Tools/BotBench/stones.py crosses them some hundred times without a game (not the drums: how they lean only the game knows).
    public abstract class Stones
    {
        public const float Air = .68f;                // s that a leap on the level takes (measured on the ice pond's floes, 12-26)
        public const float Pull = 5f, Ease = 3.2f;    // m/s² the air has to give one for it at most (it has 6.5), and had better
        public const float AirTop = 3.45f;            // m/s over what it leapt off that a body flies at the most: it keeps that one's own
        const float Leapt = .4f;                      // s that every leap costs beside its time: now and then one falls short
        const float Spare = .12f;                     // m that a leap is thought to be shorter than it is
        const float Rise = .87f, Heavy = 12.8f;       // m that a leap rises; m/s² it comes down with
        const float Dt = .2f, Every = .25f;           // s from one moment to the next; what part of its time ahead goes by before it is reckoned anew
        const int Slice = 9;                          // moments reckoned at a time: a millisecond for the thirty dishes
        const float Never = 1e8f;
        static readonly float Falls = Mathf.Sqrt(2f * Rise / Heavy);

        readonly int moments;
        readonly Vector3[] at;                        // [moment, stone], round and round
        readonly bool[] bad;
        float[] left, leftNew;                        // [moment, stone]: the seconds yet
        int[] next, nextNew;                          // the one to leap to then (-1: none, wait)
        long since, kept = long.MinValue, first = long.MinValue;     // the moments `at` is filled from and to; the one `left` begins with
        long firstNew;
        int todo = -1;                                // the moment the new reckoning has come down to (-1: none is under way)
        double asked = double.NegativeInfinity, sliced;

        protected Stones(float ahead)
        {
            moments = Mathf.RoundToInt(ahead / Dt);
            int all = All;
            at = new Vector3[(moments + 8) * all];
            bad = new bool[(moments + 8) * all];
            left = new float[(moments + 1) * all];
            leftNew = new float[left.Length];
            next = new int[left.Length];
            nextNew = new int[left.Length];
        }

        // ------------------------------------------------------------------ what the stones say of themselves (the course's frame, metres)

        public abstract string Name { get; }          // (what a bot is said to do there)
        public abstract int Count { get; }            // of the stones; the lanes before them and the places behind them come after those
        public abstract int Lanes { get; }            // side by side before the first of them: one sets out from there
        public abstract int All { get; }
        public bool Sets(int k) => k >= Count && k < Count + Lanes;
        public bool Over(int k) => k >= Count + Lanes;               // and has done it there
        public abstract Vector3 At(int k, double t);  // the middle of its top
        public abstract Vector3 Nearest(int k, Vector3 to, double t, float inside);    // the place on it nearest to another, so far from its edge
        public abstract bool On(int k, Vector3 p, double t);   // feet there stand on it
        protected abstract float Reach { get; }       // m from middle to middle that no leap goes over
        protected virtual float Wide => 99f;          // m the same to the far side
        protected abstract float Yet(int k, Vector3 at);       // about how many seconds from there, for what lies too far ahead
        protected abstract float Fall { get; }        // the seconds it costs: the way back, and all of it over again
        public virtual float Rim => .15f;             // m from its edge that one leaps off it at the latest...
        public virtual float Inside => .4f;           // ...and that one had better come down
        protected virtual float Rests => .5f;         // s from coming down to being ready for the next leap
        protected virtual int Lead => 3;              // moments (.2 s) from setting out to run on one of them to the leap off its edge
        protected virtual bool Bad(int k, Vector3 at, double t) => false;     // whoever is on it, there, then, is lost or thrown
        protected virtual bool Barred(Vector3 from, Vector3 to, double t) => false;    // something is in the way of a leap
        // m/s of whoever stands there on it.
        public virtual Vector3 Carried(int k, Vector3 p, double t) => (Where(k, t + .1) - Where(k, t - .1)) * 5f;
        public virtual Vector3 Shy(int k, double t) => default;   // m to stand off its middle, away from what is on one side of it
        public virtual float Run => 8f;               // m/s² that a run up to a leap has on it
        public virtual float Top => 3.4f;             // m/s over the stone that it comes to
        public virtual int Room => 1;                 // for how many
        public virtual float Shared => 2.2f;          // s that one is worse for each that is on it already (it tips, and he shoves)
        public virtual Vector3 Belt(int k) => default;           // m/s that its top runs under whoever is on it, while itself it stays
        public virtual bool Always => true;           // (false: only for whoever stands on it with no piece to go on by)
        public virtual float Keeps(int k) => 0f;      // m to the side of its middle that is as good a place as any
        public virtual float Breadth => 0f;           // m across it that one takes who is on it (0: he takes all of it)
        protected virtual float Early => .1f;         // s before one comes down on it that what is on it counts
        protected virtual float Underway => .5f;      // s that the one it is running for already is better for that
        protected virtual float RunMore => AirMore;   // m/s more than AirTop that the leap may need as long as it is still running up to it
        // (tops that lean, the garden's drums:)
        protected virtual bool Leans => false;        // its top is not as high everywhere: Nearest says how high
        protected virtual float Sinks => 0f;          // m that a leap off its rim is lower for that, mostly
        protected virtual float Lifts(float rises) => 0f;             // m higher that a leap gets off a top which rises so fast under whoever leaps
        protected virtual float Climbs => 99f;        // m that a leap gets up at the most
        protected virtual float Dares(int k, float up) => 0f;         // s that a leap off it is worse for going up so high: some fall short
        protected virtual float Girth => 1.5f;        // m from its middle that one may be on it
        public virtual Vector3 Slips(int k, double t) => default;     // m/s that whoever is on it slips down it, while itself it stays
        protected virtual bool Forth => false;        // nobody goes back to one that he has behind him
        protected virtual void Look(double t) { }     // once a frame, before anything else is asked
        protected virtual void Foresee(int on, int to, Vector3 p, Vector3 own, double t) { }  // somebody there, at that speed on it, looks at that one
        protected virtual float Floor(int k, Vector3 p, double t) => p.y;     // how high its top is there then
        public abstract bool Near(Vector3 p);         // feet there may be on it or before it: roughly, and at once
        public virtual int Places => 0;               // before the first of them: a rank behind the other, each across the lanes
        public virtual Vector3 Place(int i) => default;
        public virtual Vector3 Ahead => Vector3.forward;
        public virtual int Rank(int place) => place / Lanes;
        public virtual int LaneOf(int place) => Count + place % Lanes;
        public virtual bool Before(Vector3 p) => false;          // feet there are before the first of them, on its floor

        // ------------------------------------------------------------------ the reckoning

        // s that a leap lasts which comes down so much higher.
        public static float AirTo(float up) => Air - Falls + Mathf.Sqrt(2f * Mathf.Max(.1f, Rise - up) / Heavy);

        static long Moment(double t) => (long)Math.Floor(t / Dt);
        int Slot(long n) => (int)((n % (moments + 8) + moments + 8) % (moments + 8));

        void Keep(long n, bool follows)
        {
            int all = All, o = Slot(n) * all, o1 = Slot(n - 1) * all;
            double t = n * (double)Dt;
            for (int k = 0; k < all; k++)
            {
                var p = At(k, t);
                at[o + k] = p;
                bool lost = k < Count && Bad(k, p, t);
                // (and between the two of them)
                if (follows && k < Count && !lost && !bad[o1 + k] && Bad(k, (p + at[o1 + k]) * .5f, t - Dt * .5f)) lost = bad[o1 + k] = true;
                bad[o + k] = lost;
            }
        }

        // Once a frame, by whoever is there. A few moments of the next reckoning at a time; meanwhile the last one holds.
        public void Ask(double t)
        {
            if (t == sliced) return;
            sliced = t;
            Look(t);
            if (t < asked || t > asked + moments * Dt * .8) { Forget(); sliced = t; }
            if (todo < 0)
            {
                if (t < asked + moments * Dt * Every) return;
                asked = t;
                long now = Moment(t), to = now + moments + 7, n = kept >= now && kept <= to ? kept + 1 : now;
                if (n == now) since = now;
                for (; n <= to; n++) Keep(n, n > since);
                kept = to;
                since = Math.Max(since, to - moments - 7);
                firstNew = now;
                todo = moments;
            }
            for (int i = 0; i < Slice && todo >= 0; i++) Reckon(todo--);
            if (todo >= 0) return;
            (left, leftNew) = (leftNew, left);
            (next, nextNew) = (nextNew, next);
            first = firstNew;
        }

        public bool Ready => first != long.MinValue;

        // Another round's: all of it anew.
        protected void Forget()
        {
            asked = double.NegativeInfinity;
            kept = first = long.MinValue;
            todo = -1;
        }

        // Where it is then: from what is kept, or by its own rules.
        public Vector3 Where(int k, double t)
        {
            long n = Moment(t);
            if (n < since || n >= kept) return At(k, t);
            var p = at[Slot(n) * All + k];
            return p + (at[Slot(n + 1) * All + k] - p) * (float)(t / Dt - n);
        }

        void Reckon(int m)
        {
            int all = All, lead = Lead, rests = lead + Mathf.RoundToInt((Air + Rests) / Dt), row = m * all, o = Slot(firstNew + m) * all;
            float reach2 = Reach * Reach, wide2 = Wide * Wide;
            bool room = m + rests <= moments;
            // (it leaps so many moments from now, and .68 s after that it is there)
            int go = Slot(firstNew + m + lead) * all, go1 = Slot(firstNew + m + lead + 1) * all, l3 = Slot(firstNew + m + lead + 3) * all, l4 = Slot(firstNew + m + lead + 4) * all,
                l5 = Slot(firstNew + m + lead + 5) * all, b1 = Slot(firstNew + m + 1) * all, b2 = Slot(firstNew + m + 2) * all, l2 = Early > .15f ? Slot(firstNew + m + lead + 2) * all : l3;
            for (int k = 0; k < all; k++)
            {
                nextNew[row + k] = -1;
                if (Over(k)) { leftNew[row + k] = 0f; continue; }
                if (bad[o + k]) { leftNew[row + k] = Fall; continue; }
                float best = m == moments ? Yet(k, at[o + k]) : Dt + leftNew[row + all + k];
                if (room && !bad[go + k] && (lead < 2 || !bad[b1 + k] && !bad[b2 + k]))
                {
                    var p = at[go + k];
                    var v = (at[go1 + k] - p) * (Air / Dt) + Belt(k) * Air;
                    for (int j = 0; j < all; j++)
                    {
                        if (j == k || Sets(j) || Forth && j < k && k < Count) continue;
                        var q = at[l3 + j] + (at[l4 + j] - at[l3 + j]) * .4f;
                        float dx = q.x - p.x - v.x, dz = q.z - p.z - v.z;
                        if (dx * dx + dz * dz > (Over(j) ? wide2 : reach2)) continue;
                        // (nobody leaps to the moment: what the next one leaves counts, too)
                        int land = (m + rests) * all + j;
                        float s = leftNew[land] + rests * Dt + Leapt;
                        if (m + rests < moments) s += Tardy * (leftNew[land + all] + Dt - leftNew[land]);
                        if (s >= best) continue;
                        if (!Over(j) && (bad[l2 + j] || bad[l3 + j] || bad[l4 + j] || bad[l5 + j])) continue;
                        s += Far(k, j, p, q, v, firstNew + m + lead);
                        if (s >= best) continue;
                        best = s;
                        nextNew[row + k] = j;
                    }
                }
                leftNew[row + k] = best;
            }
        }

        // What a leap from the one to the other is worth, with a little in hand: nothing up to a hop's length, more the further it is.
        float Far(int k, int j, Vector3 p, Vector3 q, Vector3 v, long n)
        {
            double t = n * (double)Dt, land = t + Air;
            var from = Nearest(k, q - v, t, Rim);
            var to = Nearest(j, from + v, land, Inside);
            if (!Sets(k)) from.y -= Sinks;
            if (to.y - from.y > Climbs - .08f || Barred(from, to, t + Air * .5)) return Never;
            float up = to.y - from.y, dx = to.x - from.x - v.x, dz = to.z - from.z - v.z, m = Mathf.Sqrt(dx * dx + dz * dz), air = AirTo(up), most = Mathf.Min(Top + Ease * .5f * air, AirTop) * air - Spare;
            return m > most ? Never : Dares(k, up) + (m > most - .5f ? (m - most + .5f) * (m - most + .5f) * 4f : 0f);
        }

        // ------------------------------------------------------------------ what a body asks

        // The seconds yet from that stone then.
        public float Left(int k, double t)
        {
            if (!Ready) return Yet(k, At(k, t));
            float m = (float)(t / Dt - first);
            if (m <= 0f) return left[k];
            if (m >= moments) return left[moments * All + k];
            int i = (int)m;
            float a = left[i * All + k], b = left[(i + 1) * All + k];
            return a + (b - a) * (m - i);
        }

        // The stone it had better leap to from there, and when.
        public int Next(int k, double t, out double when)
        {
            when = double.PositiveInfinity;
            if (!Ready) return -1;
            for (int m = Mathf.Max(0, (int)(Moment(t) - first)); m <= moments; m++)
            {
                int j = next[m * All + k];
                if (j < 0) continue;
                when = Math.Max(t, (first + m) * (double)Dt);
                return j;
            }
            return -1;
        }

        // Is it lost to whoever is on it from then on till then?
        public bool Lost(int k, double from, double to)
        {
            if (k >= Count) return false;
            for (long n = (long)Math.Round(from / Dt), last = (long)Math.Round(to / Dt); n <= last; n++)
                if (n >= since && n <= kept ? bad[Slot(n) * All + k] : Bad(k, At(k, n * (double)Dt), n * (double)Dt)) return true;
            return false;
        }

        // m/s² the air has to give for a leap from there, at that speed (of it `under` is what it leaps off's), on to it; where that
        // comes down, after how long, and how much faster than it can it would have to fly.
        public float Needs(int k, Vector3 p, Vector3 v, Vector3 under, double t, out Vector3 to, out float air, out float fast)
        {
            air = AirTo(Where(k, t + Air).y - p.y);
            to = Nearest(k, p + v * air, t + air, Inside);
            if (Leans)
            {
                air = AirTo(to.y - p.y);
                to = Nearest(k, p + v * air, t + air, Inside);
            }
            float dx = to.x - p.x - v.x * air, dz = to.z - p.z - v.z * air, ox = (to.x - p.x) / air - under.x, oz = (to.z - p.z) / air - under.z;
            fast = Mathf.Sqrt(ox * ox + oz * oz) - AirTop;
            return 2f * Mathf.Sqrt(dx * dx + dz * dz) / (air * air);
        }

        // What one does now on stone `on` (or before the first), there and at that speed: leap to `to` (run 0), run up that `way` for
        // that long to do it (`runs`: it is already running to that one: once under way it goes on with it), or neither (-1): as good
        // as nothing is lost by waiting. `cost`: s that those who are on a stone or on their way there are worth; `late`: s that it has
        // waited too long already. `down`, `flies`: where the leap comes down and how long it is in the air.
        // (the runs finely at first: what one is running for must not fall between two of them)
        static readonly float[] Runs = { 0f, .03f, .06f, .1f, .15f, .2f, .25f, .3f, .35f, .4f, .5f, .6f, .7f, .8f, 1f, 1.2f, 1.5f };
        const float Slack = .3f, AirMore = .3f;       // (m/s more than AirTop that a leap may need which one is running for already)
        const float Stops = .12f;                     // s of its speed that a body slides on when it stops (.085 measured), and before it does
        const float Tardy = .4f;                      // of what a moment's delay costs

        public int Choose(int on, Vector3 p, Vector3 v, double t, int runs, Func<int, float> cost, float late, out float run, out Vector3 way, out Vector3 down, out float flies)
        {
            run = flies = 0f;
            way = down = default;
            int which = -1, all = All;
            var c = Where(on, t);
            var own = v - Carried(on, p, t);
            own.y = 0f;
            float best = Left(on, t + Dt) + Dt + Slack + late, speed = Mathf.Sqrt(own.x * own.x + own.z * own.z);
            // (too fast to stop before its edge: then off it, however far the next is)
            var stop = p + own * Stops;
            var off = Nearest(on, stop, t, 0f) - stop;
            // (a lane has no edge at its sides)
            if (Sets(on)) off = Ahead * (off.x * Ahead.x + off.z * Ahead.z);
            bool must = runs >= 0 && speed > 1f && off.x * off.x + off.z * off.z > .01f;
            if (must) best = 200f;
            // (it may stand outside of where one stands on it, as at a lane's side: from there it runs if that leads no further out)
            var out0 = Nearest(on, p, t, Rim * .5f) - p;
            float outside = Mathf.Max(.0025f, out0.x * out0.x + out0.z * out0.z + .001f);
            for (int k = 0; k < all; k++)
            {
                if (k == on || Sets(k) || Forth && k < on && on < Count) continue;
                var d = (Over(k) ? Nearest(k, p, t, Rim) : Where(k, t)) - p;
                if (d.x * d.x + d.z * d.z > (Reach + Girth) * (Reach + Girth)) continue;
                float crowd = cost == null ? 0f : cost(k), more = k == runs ? Underway : 0f;
                if (crowd > 50f) continue;
                float had = 0f;
                bool brink = false;
                Foresee(on, k, p, own, t);
                for (int i = 0; i < Runs.Length && !brink; i++)
                {
                    float r = Runs[i];
                    Vector3 from = p, w = v, dir = default, under = v - own;
                    if (r == 0f && Leans && on < Count) from.y += Lofts(on, p, v, t);
                    if (r > 0f)
                    {
                        if (!RunUp(on, k, p, own, c, t, r, outside, out from, out w, out under, out dir))
                        {
                            // (over the edge by then: the last moment before that)
                            float off0 = r;
                            for (int q = 0; q < 3; q++)
                            {
                                float mid = (had + off0) * .5f;
                                if (RunUp(on, k, p, own, c, t, mid, outside, out _, out _, out _, out _)) had = mid;
                                else off0 = mid;
                            }
                            if (had <= Runs[i - 1]) break;
                            r = had;
                            brink = true;
                            RunUp(on, k, p, own, c, t, r, outside, out from, out w, out under, out dir);
                        }
                        // (nor does it run into what comes over its own)
                        if (on < Count && Bad(on, from, t + r)) break;
                        had = r;
                    }
                    double go = t + r;
                    // (once it runs it goes on with it: at the edge there is no stopping any more)
                    bool goes = k == runs;
                    float needs = Needs(k, from, w, under, go, out var to, out float air, out float fast), most = (r > 0f ? Ease : Pull) + (goes ? 1.5f : 0f);
                    if (to.y - from.y > Climbs + (goes ? .1f : 0f)) continue;
                    // (nor does it call off a leap at the limit of what it can for a hand's breadth: it lands so much nearer the edge)
                    float over = fast - (!goes ? 0f : r > 0f ? RunMore : AirMore);
                    if (over > 0f) needs += 20f + 10f * over;
                    if (needs >= (must ? 60f : most)) continue;
                    if (Lost(k, go + air - (goes ? Early - .04f : Early), go + air + Rests) || Barred(from, to, go + air * .5)) continue;
                    double ready = go + air + Rests;
                    float yet = Left(k, ready), left = r + air + Rests + Leapt + yet + Tardy * (Left(k, ready + Dt) + Dt - yet) + needs * .1f + crowd - more + Dares(on, to.y - from.y) + (needs >= most ? 20f + needs * 3f : 0f);
                    if (left >= best) continue;
                    best = left;
                    which = k;
                    run = r;
                    way = dir;
                    down = to;
                    flies = air;
                }
            }
            return which;
        }

        // A run of so many seconds on it towards another: where that ends, how fast, what of that is the stone's own, and which way it
        // goes. False if it ends over the edge.
        bool RunUp(int on, int k, Vector3 p, Vector3 own, Vector3 c, double t, float r, float outside, out Vector3 from, out Vector3 w, out Vector3 under, out Vector3 dir)
        {
            double go = t + r;
            // (where the stone will have carried it by then, and how fast)
            var moved = Where(on, go) - c + (Belt(on) + (Slips(on, t) + Slips(on, go)) * .5f) * r;
            under = Carried(on, p + moved, go);
            var at = p + moved + under * Air;
            dir = Nearest(k, at, go + Air, Inside) - at;
            dir.y = 0f;
            // (a round top: not straight at the other, but to where the two come nearest)
            if (Leans && on < Count)
            {
                var rim = Nearest(on, Where(k, go), go, Rim) - p - moved;
                rim.y = 0f;
                if (rim.x * rim.x + rim.z * rim.z > .64f) dir = rim;
            }
            dir *= 1f / Mathf.Max(.01f, Mathf.Sqrt(dir.x * dir.x + dir.z * dir.z));
            var then = own + dir * (Run * r);
            float s = Mathf.Sqrt(then.x * then.x + then.z * then.z);
            if (s > Top) then *= Top / s;
            // (up to its speed first, and on at that)
            var gain = then - own;
            float up = Mathf.Min(r, Mathf.Sqrt(gain.x * gain.x + gain.z * gain.z) / Run);
            from = p + moved + (own + then) * (.5f * up) + then * (r - up);
            w = then + under;
            from.y = Floor(on, from, go) + (Leans && on < Count ? Lofts(on, from, w, go) : 0f);
            var edge = Nearest(on, from, go, Rim * .5f) - from;
            return edge.x * edge.x + edge.z * edge.z <= outside;
        }

        // m that a leap from there gets higher for what its top does under whoever comes there at that speed: down a slope it starts downwards.
        float Lofts(int on, Vector3 p, Vector3 v, double t) => Lifts((Floor(on, p, t) - Floor(on, p - v * .1f, t - .1)) * 10f);

        // Where it waits on a stone: in its middle, or off what is on one side of it, or beside that where it is broad; once it knows
        // where it goes next, a little to the far side for the run-up.
        public Vector3 Waits(int on, Vector3 p, double t)
        {
            const float Behind = .5f, Soon = 1.6f;
            var at = Where(on, t) + Shy(on, t);
            float keeps = Keeps(on);
            if (keeps > 0f)
            {
                var ahead = Ahead;
                float side = Mathf.Clamp((p.x - at.x) * ahead.z - (p.z - at.z) * ahead.x, -keeps, keeps);
                at += new Vector3(ahead.z * side, 0f, -ahead.x * side);
            }
            int j = Next(on, t, out double when);
            if (j < 0 || when - t > Soon) return at;
            var from = Where(on, when) + at - Where(on, t);
            var d = Nearest(j, from, when + Air, Inside) - from - Carried(on, from, when) * Air;
            float m = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            return m < .01f ? at : at - new Vector3(d.x, 0f, d.z) * (Behind / m);
        }

        // Before the first of them: the lane it is in.
        public int Lane(Vector3 p)
        {
            int best = Count;
            float least = float.MaxValue;
            for (int k = Count; k < Count + Lanes; k++)
            {
                var d = At(k, 0) - p;
                float m = d.x * d.x + d.z * d.z;
                if (m < least) { least = m; best = k; }
            }
            return best;
        }

        // Before the first of them: the lane it had better stand in, a step to the side costing what it takes. `cost`: s that those who
        // are in it are worth.
        public int Lane(Vector3 p, double t, Func<int, float> cost)
        {
            int best = Count;
            float least = float.MaxValue;
            for (int k = Count; k < Count + Lanes; k++)
            {
                var d = Where(k, t) - p;
                var ahead = Ahead;
                float side = Mathf.Abs(d.x * ahead.z - d.z * ahead.x), walk = side < .5f ? 0f : side / 2.4f;
                float s = walk + Left(k, t + walk) + (cost == null ? 0f : cost(k));
                if (s < least) { least = s; best = k; }
            }
            return best;
        }

        // The stone those feet are on (-1: none).
        public int Under(Vector3 p, double t)
        {
            for (int k = 0; k < Count; k++) if (On(k, p, t)) return k;
            return -1;
        }
    }
}
