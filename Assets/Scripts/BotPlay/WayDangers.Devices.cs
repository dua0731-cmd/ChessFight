using System;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // SolarFlare: in the burn, every floor spot within its radius that no planet's shadow shelters (its own test,
    // ShelteredBy: the line from the spot to the lamp passes through a planet). The game asks it of the planets' transforms
    // now; here the planets are put where their orbits' ObstacleMotion has them at the time asked, so a spot is judged with
    // the shadows of that moment. Feet from -1 to +4 m of the floor: a jump does not clear it.
    public sealed partial class FlareDanger : KindDanger
    {
        const int MostTimes = 8;
        const double TimeStep = .05;

        readonly SolarFlare flare;
        readonly ObstacleMotion[] motions;
        readonly Vector3[] offsets;          // each planet in its orbit's frame
        readonly Transform[] planets;
        readonly float[] sizes;
        readonly Vector3 sun;
        readonly float grace, radius;
        readonly Vector3[] middles;          // the planets (the flare's frame) at each time asked, MostTimes rows
        readonly bool[] shown;
        readonly Func<Vector3, bool> hit;
        int times;
        Matrix4x4 toLocal;

        public FlareDanger(SolarFlare f) : base(f)
        {
            flare = f;
            planets = (Transform[])WayDangers.Read<Transform[]>(f, "planets").Clone();
            sizes = (float[])WayDangers.Read<float[]>(f, "sizes").Clone();
            sun = f.Sun;
            grace = f.Grace;
            radius = f.Radius;
            motions = new ObstacleMotion[planets.Length];
            offsets = new Vector3[planets.Length];
            for (int i = 0; i < planets.Length; i++)
            {
                if (planets[i] == null) continue;
                var m = planets[i].GetComponentInParent<ObstacleMotion>(true);
                motions[i] = m;
                offsets[i] = m != null ? Quaternion.Inverse(m.transform.rotation) * (planets[i].position - m.transform.position) : planets[i].position;
            }
            middles = new Vector3[MostTimes * Mathf.Max(1, planets.Length)];
            shown = new bool[middles.Length];
            hit = Hit;
            Box = WayDangers.BoxOf(f.transform, new Vector3(-radius, -1f, -radius), new Vector3(radius, 4f, radius));
        }

        // A planet's middle in the flare's frame at time t (false: not between the lamp and the floor - SolarFlare.Body).
        bool Middle(int i, double t, out Vector3 middle)
        {
            middle = Vector3.zero;
            if (planets[i] == null) return false;
            Vector3 world;
            if (motions[i] != null)
            {
                var pose = WayDangers.MotionAt(motions[i], t);
                world = pose.position + pose.rotation * offsets[i];
            }
            else world = offsets[i];
            middle = toLocal.MultiplyPoint3x4(world);
            return middle.y > .05f && middle.y < sun.y - .05f;
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off) return;
            double a = t - half, b = t + half;
            // the burn's moments in the window, TimeStep apart (and the window's last)
            toLocal = flare.transform.worldToLocalMatrix;
            times = 0;
            int n = Math.Min(MostTimes, 1 + (int)Math.Ceiling((b - a) / TimeStep));
            for (int k = 0; k < n && times < MostTimes; k++)
            {
                double at = n <= 1 ? t : a + (b - a) * k / (n - 1);
                if (!flare.Burning(at)) continue;
                for (int i = 0; i < planets.Length; i++) shown[times * planets.Length + i] = Middle(i, at, out middles[times * planets.Length + i]);
                times++;
            }
            if (times == 0) return;
            into.Where(Box, hit, false);
        }

        // Thrown at some moment asked: on the floor's disc, at a height it judges, and out of every shadow then.
        bool Hit(Vector3 feet)
        {
            var at = toLocal.MultiplyPoint3x4(feet);
            if (new Vector2(at.x, at.z).magnitude > radius || at.y < -1f || at.y > 4f) return false;
            var floor = new Vector3(at.x, 0f, at.z);
            for (int k = 0; k < times; k++)
            {
                bool sheltered = false;
                for (int i = 0; i < planets.Length && !sheltered; i++)
                {
                    int j = k * planets.Length + i;
                    if (!shown[j]) continue;
                    var middle = middles[j];
                    float size = i < sizes.Length ? sizes[i] : 1f;
                    float spread = sun.y / Mathf.Max(sun.y - middle.y, .05f);
                    sheltered = SegmentDistance(floor, sun, middle) <= size + grace / spread;
                }
                if (!sheltered) return true;
            }
            return false;
        }

        // SolarFlare.SegmentDistance.
        static float SegmentDistance(Vector3 a, Vector3 b, Vector3 p)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return Vector3.Distance(a + ab * t, p);
        }
    }

    // FocusBeam: its hot spot where it is at the time (SpotAt). A pawn left in it for `dwell` is thrown; crossing it is
    // marked all the same. Feet from -0.6 to +2.6 m of the spot: a jump does not clear it.
    public sealed partial class BeamDanger : KindDanger
    {
        readonly FocusBeam beam;
        readonly float speed;

        public BeamDanger(FocusBeam b) : base(b)
        {
            beam = b;
            float across = WayDangers.Read<float>(b, "across"), along = WayDangers.Read<float>(b, "along");
            float acrossPeriod = WayDangers.Read<float>(b, "acrossPeriod"), alongPeriod = WayDangers.Read<float>(b, "alongPeriod");
            speed = 2f * Mathf.PI * Mathf.Sqrt(across * across / (acrossPeriod * acrossPeriod) + along * along / (alongPeriod * alongPeriod));
            Box = WayDangers.BoxOf(b.transform, new Vector3(-across - b.Radius, -.6f, -along - b.Radius), new Vector3(across + b.Radius, 2.6f, along + b.Radius));
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off) return;
            int n = WayDangers.Samples(half, speed, .3f);
            for (int i = 0; i < n; i++)
                into.Disc(beam.transform.TransformPoint(beam.SpotAt(WayDangers.SampleAt(t, half, i, n))), beam.Radius, 2.6f, .6f, false);
        }
    }

    // TableclothTrick: the pull, once a period (PullAt into it), throws everyone on the cloth whose feet are on it and off a
    // plate. Feet more than 0.08 m over the cloth are spared: a jump clears it. A relieved table (R960) pulls no more.
    public sealed partial class ClothDanger : KindDanger
    {
        readonly TableclothTrick cloth;
        readonly Vector3 min, max;
        readonly Vector2[] plates;
        readonly float plateRadius;
        readonly Func<Vector3, bool> hit;
        Matrix4x4 toLocal;

        public ClothDanger(TableclothTrick c) : base(c)
        {
            cloth = c;
            min = WayDangers.Read<Vector3>(c, "clothMin");
            max = WayDangers.Read<Vector3>(c, "clothMax");
            plates = (Vector2[])WayDangers.Read<Vector2[]>(c, "plates").Clone();
            plateRadius = WayDangers.Read<float>(c, "plateRadius");
            hit = Hit;
            Box = WayDangers.BoxOf(c.transform, new Vector3(min.x, min.y - .3f, min.z), new Vector3(max.x, min.y + .08f, max.z));
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off || cloth.Relieved) return;
            // the pull: the fixed step after each PullAt + k Period (TableclothTrick.FixedUpdate's pull index)
            double period = cloth.Period, a = t - half, b = t + half;
            double k = Math.Ceiling((a - Time.fixedDeltaTime - cloth.PullAt) / period);
            if (cloth.PullAt + k * period > b) return;
            toLocal = cloth.transform.worldToLocalMatrix;
            into.Where(Box, hit, true);
        }

        /// <summary>Seconds from `now` to the next pull (PawnRushBotRunner.Cloth.cs hops over it); a year when there is none.</summary>
        public double PullIn(double now)
        {
            if (Off || cloth.Relieved) return 3e7;
            double u = (now - cloth.PullAt) % cloth.Period;
            return u < 0.0 ? -u : cloth.Period - u;
        }

        /// <summary>Would a pull throw whoever has its feet there?</summary>
        public bool Throws(Vector3 feet)
        {
            toLocal = cloth.transform.worldToLocalMatrix;
            return Hit(feet);
        }

        bool Hit(Vector3 feet)
        {
            var local = toLocal.MultiplyPoint3x4(feet);
            if (local.x < min.x || local.x > max.x || local.z < min.z || local.z > max.z) return false;
            if (local.y > min.y + .08f || local.y < min.y - .3f) return false;
            float r = (plateRadius + .05f) * (plateRadius + .05f);
            for (int i = 0; i < plates.Length; i++)
                if ((new Vector2(local.x, local.z) - plates[i]).sqrMagnitude < r) return false;
            return true;
        }
    }

    // CargoSlam: the landing chest's shock wave, from the chest's edge out to ShockRadius over WaveSeconds; it throws once a
    // trip whoever it reaches whose lowest part is under GroundTolerance over the floor (a jump clears it). The chest itself
    // is an exact mover already (SlamChest, an Obstacle). Its place each trip is the slam's own PlaceOf.
    public sealed partial class SlamDanger : KindDanger
    {
        readonly CargoSlam slam;
        readonly SlamChest chest;
        readonly float edge, step;
        readonly double phase;

        public SlamDanger(CargoSlam s) : base(s)
        {
            slam = s;
            chest = s.Chest != null ? s.Chest : s.GetComponentInChildren<SlamChest>(true);
            if (chest == null) throw new ArgumentException("no chest");
            edge = Mathf.Max(s.ChestSize.x, s.ChestSize.z) * .5f;
            phase = WayDangers.PhaseOf(chest);
            step = Time.fixedDeltaTime;
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < s.PlaceCount; i++) { lo = Mathf.Min(lo, s.PlaceAt(i)); hi = Mathf.Max(hi, s.PlaceAt(i)); }
            Box = WayDangers.BoxOf(s.transform, new Vector3(lo - s.ShockRadius, -1.5f, -s.ShockRadius), new Vector3(hi + s.ShockRadius, s.GroundTolerance, s.ShockRadius));
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off || !chest.isActiveAndEnabled) return;
            double period = Math.Max(.5, slam.Period);
            double a = t - half + phase, b = t + half + phase, wave = slam.WaveSeconds + .1;
            double first = Math.Floor((a - slam.LandsAt - wave) / period);
            for (double trip = first; trip <= first + 2; trip++)
            {
                double land = trip * period + slam.LandsAt, end = land + wave + step;
                if (end < a || land > b) continue;
                float inner = a > land ? Mathf.Lerp(edge, slam.ShockRadius, Mathf.Clamp01((float)(a - land) / slam.WaveSeconds)) : 0f;
                float outer = Mathf.Lerp(edge, slam.ShockRadius, Mathf.Clamp01((float)(Math.Min(b, end) - land) / slam.WaveSeconds));
                var at = slam.transform.TransformPoint(new Vector3(slam.PlaceAt(slam.PlaceOf(trip)), 0f, 0f));
                into.Disc(at, outer, slam.GroundTolerance, 1.5f, slam.GroundTolerance < WayDangers.JumpFeet, Mathf.Max(0f, inner - .01f));
            }
        }
    }

    // TimedGate: its leaves' solids, swinging open over openDuration from the clock time it is told (OpenAt); closed until
    // then. Its Evaluate writes its own state, so the swing is computed here from its numbers.
    public sealed partial class GateDanger : KindDanger
    {
        readonly TimedGate gate;
        readonly WayDangers.Part[] parts;
        readonly float openAngle, openDuration, speed;
        readonly bool left;
        double openAt = double.NaN;
        float phase;
        Vector3 startP;
        Quaternion startR;
        double nextRead = double.NegativeInfinity;

        public GateDanger(TimedGate g) : base(g)
        {
            gate = g;
            parts = WayDangers.PartsOf(g.transform, g.transform);
            if (parts.Length == 0) throw new ArgumentException("no solid leaf");
            openAngle = WayDangers.Read<float>(g, "openAngle");
            openDuration = Mathf.Max(.01f, WayDangers.Read<float>(g, "openDuration"));
            left = WayDangers.Read<bool>(g, "extendsLeft");
            Root = g.transform;
            float reach = WayDangers.ReachOf(parts);
            speed = 1.5f * reach * openAngle * Mathf.Deg2Rad / openDuration;
            ReadState();
            Box = WayDangers.Around(startP, reach);
        }

        // Its open time (handed at run time) and start pose, read again at most every 0.1 s.
        void ReadState()
        {
            openAt = WayDangers.Read<double>(gate, "openAt");
            phase = WayDangers.PhaseOf(gate);
            startP = WayDangers.StartPositionOf(gate);
            startR = WayDangers.StartRotationOf(gate);
            if (startR.x == 0f && startR.y == 0f && startR.z == 0f && startR.w == 0f)
            {
                startP = gate.transform.position;
                startR = gate.transform.rotation;
            }
        }

        public override int Fresh(double now)
        {
            if (now >= nextRead)
            {
                nextRead = now + .1;
                ReadState();
            }
            return 0;
        }

        Quaternion Turn(double time)
        {
            float u = double.IsNaN(openAt) ? 0f : Mathf.Clamp01((float)((time - openAt) / openDuration));
            float swing = openAngle * u * u * (3f - 2f * u);
            return startR * Quaternion.AngleAxis(left ? swing : -swing, Vector3.up);
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off) return;
            bool still = double.IsNaN(openAt) || t + half + phase <= openAt || t - half + phase >= openAt + openDuration;
            int n = still ? 1 : WayDangers.Samples(half, speed, .4f);
            for (int i = 0; i < n; i++) WayDangers.MarkParts(into, parts, startP, Turn(WayDangers.SampleAt(t, half, i, n) + phase), false);
        }
    }

    // RobotSweep: the arm and its hand push like any collider (an exact mover, marked as one); on top of that the authority
    // knocks whatever comes within HandReach of the hand's middle - 0.2 m past the ball - while the hand crosses low
    // (|angle| <= LowAngle) on the sweep and on the way back (RoyalWaterGardenRules.RobotPhase and RobotAngle on its own time).
    public sealed partial class SweepDanger : KindDanger
    {
        readonly Vector3 pivot, hand, axis;
        readonly Quaternion turn0;
        readonly float reach, lowAngle, speed, phase;

        public SweepDanger(RobotSweep s) : base(s)
        {
            if (s.Hand == null) throw new ArgumentException("no hand");
            pivot = WayDangers.StartPositionOf(s);
            turn0 = WayDangers.StartRotationOf(s);
            phase = WayDangers.PhaseOf(s);
            axis = WayDangers.Read<Vector3>(s, "axis");
            // (the hand's middle in the pivot's own frame: the same at any angle)
            hand = Vector3.Scale(s.transform.InverseTransformPoint(s.Hand.position), s.transform.lossyScale);
            reach = s.HandReach;
            lowAngle = s.LowAngle;
            // (the hand's fastest: the sweep's end, 2 x 157 degrees over 0.85 s)
            speed = hand.magnitude * 6.5f;
            Root = s.transform;
            Box = WayDangers.Around(pivot, hand.magnitude + reach);
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off) return;
            int n = WayDangers.Samples(half, speed, .35f);
            for (int i = 0; i < n; i++)
            {
                double u = WayDangers.SampleAt(t, half, i, n) + phase;
                var swing = RoyalWaterGardenRules.RobotPhase(u, out _);
                if (swing != RoyalWaterGardenRules.Swing.Sweep && swing != RoyalWaterGardenRules.Swing.Back) continue;
                float a = (float)RoyalWaterGardenRules.RobotAngle(u);
                if (Mathf.Abs(a) > lowAngle) continue;
                into.Ball(pivot + turn0 * (Quaternion.AngleAxis(a, axis) * hand), reach, false);
            }
        }
    }
}
