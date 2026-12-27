using System;
using System.Reflection;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The seeded dangers: each event is known only from its warning on (Fresh), never before.
    // A known event is kept in a ring; Fresh adds those whose warning has come on since the last call, MarkFresh marks just
    // that last batch (the live planner lays it on its map, where it stays), and MarkKnown every one that is not over yet.
    public abstract partial class SeededDanger<TEvent> : KindDanger where TEvent : struct
    {
        protected readonly TEvent[] ring = new TEvent[128];
        readonly double[] ends = new double[128];
        protected long known, batchFrom;          // events known in all; the last batch starts at batchFrom
        protected double batchUntil;
        long first;                               // the first one that may still be on
        double knownUntil = double.NegativeInfinity;

        protected SeededDanger(Behaviour of) : base(of) { }

        public override double FreshUntil => batchUntil;
        public override double KnownUntil => knownUntil;

        // Starts a batch, adds to it, and says how many it holds.
        protected void Begin(double now)
        {
            batchFrom = known;
            batchUntil = 0.0;
            first = Math.Max(first, known - ring.Length);
            while (first < known && ends[first % ring.Length] < now - .5) first++;
        }

        protected void Keep(in TEvent e, double until)
        {
            ring[known % ring.Length] = e;
            ends[known % ring.Length] = until;
            known++;
            batchUntil = Math.Max(batchUntil, until);
            knownUntil = Math.Max(knownUntil, until);
        }
        protected int Batch => (int)Math.Min(known - batchFrom, ring.Length);

        // Another plan (a new start or seed): nothing of the old one is true any more.
        protected void Forget()
        {
            first = known;
            knownUntil = double.NegativeInfinity;
        }

        public override void MarkFresh(IWayMarks into, double t, double half)
        {
            for (long i = Math.Max(batchFrom, known - ring.Length); i < known; i++) MarkOne(into, ring[i % ring.Length], t, half);
        }

        public override void MarkKnown(IWayMarks into, double t, double half)
        {
            for (long i = Math.Max(first, known - ring.Length); i < known; i++)
                if (ends[i % ring.Length] >= t - half) MarkOne(into, ring[i % ring.Length], t, half);
        }

        // One event's marks at [t - half, t + half] (nothing when it is not on then).
        protected abstract void MarkOne(IWayMarks into, in TEvent e, double t, double half);
    }

    // ChandelierRain: a chandelier strikes once, at its impact (warning + fall after its shadow shows), everything within
    // outerRadius and heightTolerance of its floor point (the inner ring knocks down, the outer staggers; the king statue's
    // shelter is not looked at). Its drops are read from the rain's own schedule (read only), each once its shadow is on.
    public sealed partial class ChandelierDanger : SeededDanger<ChandelierDanger.Drop>
    {
        public struct Drop { public double Impact; public Vector3 At; }

        readonly ChandelierRain rain;
        readonly float warning, fall, floorY, outer, inner, tolerance, step;
        ChandelierSchedule seen;
        long lastSerial = -1;

        public ChandelierDanger(ChandelierRain r) : base(r)
        {
            rain = r;
            warning = WayDangers.Read<float>(r, "warning");
            fall = WayDangers.Read<float>(r, "fall");
            floorY = WayDangers.Read<float>(r, "floorY");
            outer = WayDangers.Read<float>(r, "outerRadius");
            inner = WayDangers.Read<float>(r, "innerRadius");
            tolerance = WayDangers.Read<float>(r, "heightTolerance");
            step = Time.fixedDeltaTime;
            var min = WayDangers.Read<Vector2>(r, "areaMin");
            var max = WayDangers.Read<Vector2>(r, "areaMax");
            Box = WayDangers.BoxOf(r.transform, new Vector3(min.x - outer, floorY - tolerance, min.y - outer),
                                   new Vector3(max.x + outer, floorY + tolerance, max.y + outer));
        }

        public override int Fresh(double now)
        {
            Begin(now);
            var s = rain.Schedule;
            if (Off || s == null) return 0;
            if (s != seen) { seen = s; lastSerial = -1; Forget(); }
            for (int i = 0; i < s.Count; i++)
            {
                var d = s[i];
                if (d.Time > now) break;
                if (d.Serial <= lastSerial) continue;
                lastSerial = d.Serial;
                double impact = d.Time + warning + fall;
                if (impact + step < now) continue;
                Keep(new Drop { Impact = impact, At = rain.transform.TransformPoint(new Vector3((float)d.X, floorY, (float)d.Z)) }, impact + step);
            }
            return Batch;
        }

        protected override void MarkOne(IWayMarks into, in Drop d, double t, double half)
        {
            if (d.Impact + step < t - half || d.Impact > t + half) return;
            into.Disc(d.At, into is IRouteMarks m && m.Mild ? inner : outer, tolerance, tolerance, tolerance < WayDangers.JumpFeet);
        }
    }

    // RollingSpawner: a roll's body from when it rises out of its hole to the drain (its strike volume: the capsule, or a
    // disc's box, StrikeReach bigger), known from its hole's glow on. Low only when its top over the riding surface is under
    // the jump's feet (a carpet is 0.62 m with its reach: not low).
    public sealed partial class RollDanger : SeededDanger<RollDanger.Roll>
    {
        public struct Roll { public double Time; public int Lane; public bool Big; }

        readonly RollingSpawner spawner;
        readonly Func<RollingSpawner, float, float> profile;
        readonly float[] laneX;
        readonly float holeZ, drainZ, speed, warning, emerge, reach;
        readonly float bigR, bigLength, smallR, smallLength;
        readonly bool sinks;
        RollingSchedule seen;
        long lastSerial = -1;

        public RollDanger(RollingSpawner s) : base(s)
        {
            spawner = s;
            profile = WayDangers.OpenMethod<Func<RollingSpawner, float, float>>(typeof(RollingSpawner), "Profile");
            laneX = (float[])WayDangers.Read<float[]>(s, "laneX").Clone();
            holeZ = WayDangers.Read<float>(s, "holeZ");
            drainZ = WayDangers.Read<float>(s, "drainZ");
            speed = Mathf.Max(.1f, WayDangers.Read<float>(s, "speed"));
            warning = WayDangers.Read<float>(s, "warning");
            emerge = WayDangers.Read<float>(s, "emerge");
            bigR = WayDangers.Read<float>(s, "statueDiameter") * .5f;
            bigLength = WayDangers.Read<float>(s, "statueLength");
            smallR = WayDangers.Read<float>(s, "carpetDiameter") * .5f;
            smallLength = WayDangers.Read<float>(s, "carpetLength");
            var reachField = typeof(RollingSpawner).GetField("StrikeReach", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (reachField == null) throw new MissingFieldException("RollingSpawner", "StrikeReach");
            reach = Convert.ToSingle(reachField.GetValue(null));
            // A spawner set up from code (R927) sinks its rolls into the grate: no strike, no body past the drain.
            sinks = WayDangers.Read<object>(s, "look") != null;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (float x in laneX) { lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x); }
            float half = Mathf.Max(bigLength, smallLength) * .5f + reach + 1f, r = Mathf.Max(bigR, smallR) + reach;
            float yLo = Mathf.Min(Profile(holeZ), Profile(drainZ - 1f)) - 2f * r - 1f, yHi = Mathf.Max(Profile(holeZ), Profile(drainZ)) + 2f * r + 1f;
            Box = WayDangers.BoxOf(s.transform, new Vector3(lo - half, yLo, drainZ - 1f - r), new Vector3(hi + half, yHi, holeZ + r));
        }

        float Profile(float z) => profile(spawner, z);

        // Seconds from leaving the hole to the drain, or to sinking into the grate.
        float End => sinks ? (holeZ - drainZ) / speed : spawner.Duration;

        public override int Fresh(double now)
        {
            Begin(now);
            var s = spawner.Schedule;
            if (Off || s == null) return 0;
            if (s != seen) { seen = s; lastSerial = -1; Forget(); }
            for (int i = 0; i < s.Count; i++)
            {
                var e = s[i];
                if (e.Time - warning > now) break;
                if (e.Serial <= lastSerial) continue;
                lastSerial = e.Serial;
                if (e.Time + End < now) continue;
                Keep(new Roll { Time = e.Time, Lane = e.Lane, Big = e.Statue }, e.Time + End);
            }
            return Batch;
        }

        protected override void MarkOne(IWayMarks into, in Roll e, double t, double half)
        {
            double a = t - half - e.Time, b = t + half - e.Time;   // ages
            if (b < -emerge || a > End || e.Lane < 0 || e.Lane >= laneX.Length) return;
            float r = e.Big ? bigR : smallR, length = e.Big ? bigLength : smallLength;
            // the strike's volume: a disc's box (length under its diameter), else the capsule's box
            var size = new Vector3((length < 2f * r ? length : Mathf.Max(length, 2f * r)) * .5f + reach, r + reach, r + reach);
            bool low = 2f * r + reach <= WayDangers.JumpFeet;
            int n = WayDangers.Samples(half, speed, .5f);
            for (int i = 0; i < n; i++)
            {
                // (R1149: in a real match's clock a float steps by 128 s - the age is taken before the cast there)
                double at = WayDangers.SampleAt(t, half, i, n);
                float age = Math.Abs(e.Time) < 1e6 ? (float)at - (float)e.Time : (float)(at - e.Time);
                if (age < -emerge || age > End) continue;
                float z = holeZ - Mathf.Max(0f, age) * speed, y;
                if (age < 0f) y = Profile(holeZ) - r - .1f + Mathf.Clamp01(1f + age / Mathf.Max(.01f, emerge)) * (2f * r + .1f);
                else
                {
                    y = Profile(z) + r;
                    if (z < drainZ) y -= (drainZ - z) * (2f * r + .3f);
                }
                into.Box(spawner.transform.TransformPoint(new Vector3(laneX[e.Lane], y, z)), spawner.transform.rotation, size, low);
            }
        }
    }

    // MeteorShower: a meteor strikes once as it lands, everything within outerRadius and heightTolerance of its point;
    // known from its ring on (warning seconds before). Its law (MeteorShower.At) shuffles into the shower's own arrays, so it
    // is computed here from the shower's seed and start with arrays of its own.
    public sealed partial class MeteorDanger : SeededDanger<MeteorDanger.Hit>
    {
        public struct Hit { public double Time; public Vector3 At; }

        readonly MeteorShower shower;
        readonly float outer, inner, tolerance, step;
        uint seed;
        double start = double.NaN;
        long next;
        int[] order = new int[0], before = new int[0];

        public MeteorDanger(MeteorShower m) : base(m)
        {
            shower = m;
            outer = m.OuterRadius;
            inner = m.InnerRadius;
            tolerance = WayDangers.Read<float>(m, "heightTolerance");
            step = Time.fixedDeltaTime;
            var box = new Bounds(m.transform.position, Vector3.zero);
            for (int i = 0; i < m.LineCount; i++)
            {
                var line = m.LineAt(i);
                box.Encapsulate(m.transform.TransformPoint(line.from));
                box.Encapsulate(m.transform.TransformPoint(line.to));
                box.Encapsulate(m.transform.TransformPoint((line.from + line.to) * .5f + Vector3.up * line.arch));
            }
            box.Expand(2f * (outer + tolerance));
            Box = box;
        }

        public string Name => shower.name;

        // The middles of the lines they come down on, from there.
        public Vector3[] Places(Vector3 origin)
        {
            var mid = new Vector3[shower.LineCount];
            for (int i = 0; i < mid.Length; i++) mid[i] = shower.transform.TransformPoint((shower.LineAt(i).from + shower.LineAt(i).to) * .5f) - origin;
            return mid;
        }

        // Those whose ring has been showing for `seen` s and that are still to land.
        public void ToCome(double now, float seen, System.Collections.Generic.List<Hit> into)
        {
            into.Clear();
            for (long i = Math.Max(0L, known - ring.Length); i < known; i++)
            {
                var h = ring[i % ring.Length];
                if (h.Time > now - .06 && now - (h.Time - shower.Warning) >= seen) into.Add(h);
            }
        }

        // MeteorShower.At and LineOf, the same numbers.
        MeteorShower.Meteor At(long n)
        {
            var random = new SeededRandom(SeededSchedule.Hash(seed, unchecked((uint)n)));
            double jitter = random.Range(-.25, .25);
            float along = (float)random.NextDouble();
            return new MeteorShower.Meteor { Serial = n, Time = start + (n + .5 + jitter) * shower.Interval, Line = LineOf(n), Along = along };
        }

        int LineOf(long n)
        {
            int count = shower.LineCount;
            if (count <= 1) return 0;
            if (count == 2) return (int)((n + (seed & 1u)) % 2);
            if (order.Length != count)
            {
                order = new int[count];
                before = new int[count];
            }
            long block = n / count;
            Shuffle(block, order);
            if (block > 0)
            {
                Shuffle(block - 1, before);
                if (order[0] == before[count - 1])
                {
                    int first = order[0];
                    order[0] = order[1];
                    order[1] = first;
                }
            }
            return order[(int)(n % count)];
        }

        void Shuffle(long block, int[] into)
        {
            var random = new SeededRandom(SeededSchedule.Hash(seed ^ 0x9E3779B9u, unchecked((uint)block)));
            for (int i = 0; i < into.Length; i++) into[i] = i;
            for (int i = into.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                int t = into[i];
                into[i] = into[j];
                into[j] = t;
            }
        }

        public override int Fresh(double now)
        {
            Begin(now);
            if (Off || shower.LineCount == 0 || double.IsNaN(shower.StartClock)) return 0;
            uint s = WayDangers.Read<uint>(shower, "seed");
            if (s != seed || shower.StartClock != start)
            {
                // a new round's seed or start: from the meteors about to land
                seed = s;
                start = shower.StartClock;
                next = Math.Max(0L, (long)Math.Floor((now - start) / shower.Interval) - 2);
                Forget();
            }
            for (int guard = 0; guard < 64; guard++)
            {
                var m = At(next);
                if (m.Time - shower.Warning > now) break;
                next++;
                if (m.Time + step < now) continue;
                Keep(new Hit { Time = m.Time, At = shower.transform.TransformPoint(shower.Point(m)) }, m.Time + step);
            }
            return Batch;
        }

        protected override void MarkOne(IWayMarks into, in Hit h, double t, double half)
        {
            if (h.Time + step < t - half || h.Time > t + half) return;
            into.Disc(h.At, into is IRouteMarks m && m.Mild ? inner : outer, tolerance, tolerance, tolerance < WayDangers.JumpFeet);
        }
    }

    // RoamingCarriage: its body (the hit shell, reaching ahead while it charges) while it turns, stands with its lamps red,
    // charges and rests - each leg known from the start of its turn (the red strip on the floor), never before. The plan
    // (RoamingFleet) plans legs as At is asked, so a copy of it is made here from the same seed and start (the fleet's own
    // Plan, or a lone carriage's Alone) and followed instead.
    public sealed partial class CarriageDanger : SeededDanger<RoamingFleet.Leg>
    {
        readonly RoamingCarriage carriage;
        readonly CarriageFleet fleet;
        readonly int index;
        readonly Vector3 shellC, shellH;
        readonly Quaternion shellR;
        readonly float topSpeed;
        RoamingFleet game, copy;
        // R1149 (JY's way, their R1128): in real time the game's own legs are read, each once its turn has begun. The copy planned
        // the whole fleet's legs again from the race's start for every carriage, at the frame a bot first came near, and one made
        // before a jump of the shared clock (RoamingFleet.Leapt starts its plan afresh) followed another plan than the game's.
        // Simulated runs keep the copy: it knows a leg the frame it begins, the game's own a frame later.
        readonly bool own = WayWorld.BuildBudgetMs > 0;
        RoamingFleet Read => own ? game : copy;
        double lastStart = double.NegativeInfinity;
        float phase;
        Vector3 startP;
        Quaternion startR;

        public CarriageDanger(RoamingCarriage c) : base(c)
        {
            carriage = c;
            fleet = WayDangers.Read<CarriageFleet>(c, "fleet");
            index = WayDangers.Read<int>(c, "index");
            Root = c.transform;
            var shell = WayDangers.Read<BoxCollider>(c, "shell");
            var look = c.Kind;
            if (shell != null)
            {
                var inv = Quaternion.Inverse(c.transform.rotation);
                var size = WayDangers.Read<Vector3>(c, "shellSize");
                var centre = WayDangers.Read<Vector3>(c, "shellCentre");
                shellC = inv * (shell.transform.TransformPoint(centre) - c.transform.position);
                shellR = inv * shell.transform.rotation;
                shellH = Vector3.Scale(size * .5f, shell.transform.lossyScale);
            }
            else
            {
                shellC = Vector3.up * (RoamingCarriage.HeightOf(look) * .5f);
                shellR = Quaternion.identity;
                shellH = new Vector3(RoamingCarriage.WidthOf(look), RoamingCarriage.HeightOf(look), RoamingCarriage.LengthOf(look)) * .5f;
            }
            Refresh();
            topSpeed = Read != null ? (float)Read.TopSpeed(index) : 10f;
            // the whole area the plan may put its centre in, and the body round it
            var plan = Read ?? game;
            float far = shellC.magnitude + shellH.magnitude + RoamingCarriage.Lead;
            if (plan != null)
            {
                plan.Area(index, out double x0, out double x1, out double z0, out double z1);
                var box = new Bounds(startP + startR * new Vector3((float)x0, 0f, (float)z0), Vector3.zero);
                box.Encapsulate(startP + startR * new Vector3((float)x1, 0f, (float)z0));
                box.Encapsulate(startP + startR * new Vector3((float)x0, 0f, (float)z1));
                box.Encapsulate(startP + startR * new Vector3((float)x1, 0f, (float)z1));
                box.Expand(2f * far);
                Box = box;
            }
            else Box = WayDangers.Around(c.transform.position, far);
        }

        // The game's plan, and a copy of it when it is new (a match hands the start and seed: StartAt).
        void Refresh()
        {
            phase = WayDangers.PhaseOf(carriage);
            startP = WayDangers.StartPositionOf(carriage);
            startR = WayDangers.StartRotationOf(carriage);
            if (startR.x == 0f && startR.y == 0f && startR.z == 0f && startR.w == 0f)
            {
                // (not awake yet)
                startP = carriage.transform.position;
                startR = carriage.transform.rotation;
            }
            var now = fleet != null ? fleet.Fleet : WayDangers.Read<RoamingFleet>(carriage, "own");
            if (now == game) return;
            game = now;
            copy = null;
            lastStart = double.NegativeInfinity;
            Forget();
            if (game == null || own) return;
            if (fleet != null)
            {
                var plan = typeof(CarriageFleet).GetMethod("Plan", BindingFlags.Instance | BindingFlags.NonPublic);
                if (plan == null) throw new MissingMethodException("CarriageFleet", "Plan");
                copy = (RoamingFleet)plan.Invoke(fleet, new object[] { game.StartTime });
            }
            else
            {
                var alone = typeof(RoamingCarriage).GetMethod("Alone", BindingFlags.Instance | BindingFlags.NonPublic);
                if (alone == null) throw new MissingMethodException("RoamingCarriage", "Alone");
                copy = (RoamingFleet)alone.Invoke(carriage, new object[] { game.StartTime });
            }
        }

        public override int Fresh(double now)
        {
            Begin(now);
            if (Off) return 0;
            Refresh();
            var plan = Read;
            if (plan == null || plan.Held) return 0;
            double clock = now + phase;
            if (!own)
            {
                copy.Advance(clock);
                copy.Prune(clock - 30.0);
            }
            for (int i = 0; i < plan.LegCount(index); i++)
            {
                var leg = plan.LegAt(index, i);
                if (leg.Start > clock) break;
                if (leg.Start <= lastStart) continue;
                lastStart = leg.Start;
                if (leg.End < clock) continue;
                Keep(leg, leg.End - phase);
            }
            return Batch;
        }

        // A plan held at home (a match not started yet): the body stands there.
        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off || Read == null || !Read.Held) return;
            var p = Read.At(index, t + phase);
            Body(into, p, 0f);
        }

        void Body(IWayMarks into, in RoamingFleet.Pose p, float ahead)
        {
            var turn = startR * Quaternion.Euler(0f, (float)p.Yaw, 0f);
            var at = startP + startR * new Vector3((float)p.X, 0f, (float)p.Z);
            var r = turn * shellR;
            var h = shellH;
            h.z += ahead * .5f;
            into.Box(at + turn * shellC + r * (Vector3.forward * (ahead * .5f)), r, h, false);
        }

        protected override void MarkOne(IWayMarks into, in RoamingFleet.Leg leg, double t, double half)
        {
            double a = t - half + phase, b = t + half + phase;
            if (b < leg.Start || a > leg.End) return;
            int n = WayDangers.Samples(half, topSpeed * 1.5f, .5f);
            for (int i = 0; i < n; i++)
            {
                double at = Math.Min(Math.Max(WayDangers.SampleAt(t, half, i, n) + phase, leg.Start), leg.End);
                var p = own ? game.PoseOn(leg, at) : copy.At(index, at);
                float ahead = p.Stage == RoamingFleet.Stage.Charging
                    ? Mathf.Clamp(new Vector2((float)(p.ToX - p.X), (float)(p.ToZ - p.Z)).magnitude, 0f, RoamingCarriage.Lead - .25f) : 0f;
                Body(into, p, ahead);
            }
        }
    }
}
