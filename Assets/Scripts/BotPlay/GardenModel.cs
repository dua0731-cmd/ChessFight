using System;
using System.Collections.Generic;
using System.Reflection;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.ProtectKing;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    public enum GardenStage { None, Plaza, Canal, Ramp, WestLanding, Drums, EastLanding, Lock, Dyke, Quay, Boats, GateYard, Exit }

    // What a smart bot knows of the royal water garden (AI bot pilot, 2026-12-05): where every moving thing is now
    // and where it will be. Everything in the garden is a pure function of the shared obstacle clock (spin bars,
    // drums and sluice gates are ObstacleMotion; the boats, geysers and robot arms RoyalWaterGardenRules), so a
    // bot can look ahead exactly, as a practised player reads the rhythm. The bots' human limits (reaction time,
    // timing spread, margins) are put on top of this in SmartBot, not here.
    //
    // Coordinates: the garden's own frame (the builder's numbers: x east, z north, y up; RoyalWaterGardenBuilder).
    public sealed class GardenModel
    {
        public const float Upper = RoyalWaterGardenBuilder.Upper, WestY = RoyalWaterGardenBuilder.WestLandingY;
        public const float DrumRadius = RoyalWaterGardenBuilder.PlatformDiameter * .5f;
        public const float QuayEdgeZ = 33f, YardZ = 48.6f, ExitZ = 60.5f, DeckHalfZ = 1.2f, DeckHalfX = 3f;
        public const float EaveX = 18f, LockCurrent = 1.5f;
        public static readonly float[] LaneZ = RoyalWaterGardenBuilder.LaneZ;

        public readonly PawnRushSection Section;
        public readonly int Index;
        public readonly Transform Frame;
        public readonly List<SpinBar> Bars = new List<SpinBar>();
        public readonly Drum[] Drums = new Drum[RoyalWaterGardenBuilder.PlatformCount];
        public readonly List<Gate> Gates = new List<Gate>();
        public readonly List<Robot> Robots = new List<Robot>();
        public readonly List<Geyser> Geysers = new List<Geyser>();
        public readonly List<Boat> Boats = new List<Boat>();
        public readonly List<string> Problems = new List<string>();

        public bool Relief => SectionRelief.Given(Section);
        public static double Now => ObstacleClock.Now;

        public Vector3 L(Vector3 world) => Frame.InverseTransformPoint(world);
        public Vector3 W(Vector3 local) => Frame.TransformPoint(local);
        public Vector3 LDir(Vector3 world) => Frame.InverseTransformDirection(world);
        public Vector3 WDir(Vector3 local) => Frame.TransformDirection(local);

        // The garden in a built round, or null.
        public static GardenModel Find(PawnRushRound round)
        {
            if (round == null) return null;
            for (int i = 0; i < round.Sections.Count; i++)
            {
                var s = round.Sections[i];
                if (s == null) continue;
                var garden = s.GetComponentInChildren<RoyalWaterGarden>(true);
                if (garden != null) return new GardenModel(s, i, garden.transform);
            }
            return null;
        }

        GardenModel(PawnRushSection section, int index, Transform frame)
        {
            Section = section;
            Index = index;
            Frame = frame;
            foreach (var m in frame.GetComponentsInChildren<ObstacleMotion>(true))
            {
                var mover = new Mover(m);
                var at = L(m.transform.position);
                string name = m.gameObject.name;
                if (m.kind == MotionKind.Rotate && at.z < -18f) Bars.Add(new SpinBar(this, mover));
                else if (name.StartsWith("Bobbing platform P", StringComparison.Ordinal)
                         && int.TryParse(name.Substring("Bobbing platform P".Length), out int n) && n >= 1 && n <= Drums.Length)
                    Drums[n - 1] = new Drum { I = n - 1, Motion = mover, Centre = RoyalWaterGardenBuilder.PlatformTop(n - 1) };
                else if (m.kind == MotionKind.Gate && name.StartsWith("Sluice gate", StringComparison.Ordinal))
                    Gates.Add(new Gate { Motion = mover, Z = at.z, X = at.x });
            }
            Gates.Sort((a, b) => a.Z.CompareTo(b.Z));
            for (int i = 0; i < Gates.Count; i++) Gates[i].I = i;
            foreach (var r in frame.GetComponentsInChildren<RobotSweep>(true)) Robots.Add(new Robot { R = r, X = L(r.transform.position).x });
            Robots.Sort((a, b) => b.X.CompareTo(a.X));   // east first: the bots come along the dyke westward
            for (int i = 0; i < Robots.Count; i++) Robots[i].I = i;
            foreach (var g in frame.GetComponentsInChildren<GardenGeyser>(true))
                Geysers.Add(new Geyser { G = g, Pos = L(g.transform.position), Order = g.Order, Radius = g.Radius });
            foreach (var b in frame.GetComponentsInChildren<GardenBoat>(true)) Boats.Add(new Boat(this, b));
            for (int i = 0; i < Drums.Length; i++) if (Drums[i] == null) Problems.Add("drum " + (i + 1) + " missing");
            if (Bars.Count == 0) Problems.Add("no spin bars");
            int tall = 0;
            foreach (var bar in Bars) if (bar.Tall) tall++;
            if (Bars.Count > 0 && tall != 1) Problems.Add("tall spin bars: " + tall + " (the plaza has one)");
            if (Gates.Count == 0) Problems.Add("no sluice gates");
            if (Robots.Count == 0) Problems.Add("no robots");
            if (Boats.Count == 0) Problems.Add("no boats");
            if (!Mover.Readable) Problems.Add("ObstacleMotion origin/rotation not readable");
        }

        // ------------------------------------------------------------------ where a pawn is

        public GardenStage StageAt(Vector3 p)
        {
            if (p.z < -62f || p.z > 76f || p.x < -40f || p.x > 40f) return GardenStage.None;
            if (p.z < -18.5f) return GardenStage.Plaza;
            // Hips up to 2 m count as the canal too (not on the ramp): a bot on the canal bank at y 1.25-1.35 fell through
            // to "Quay" and waited for a boat there for 96 s (s2_a_v5b 3001 W3).
            if (p.z < -12.5f && (p.y < 1.2f || (p.y < 2f && p.x >= -26.8f))) return GardenStage.Canal;
            if (p.x < -26.8f && p.z < -1f && p.y < WestY + 1.2f) return GardenStage.Ramp;
            if (p.x < -25.2f && p.z < 9f && p.y > .9f) return GardenStage.WestLanding;
            if (p.x >= -25.2f && p.x <= 25.2f && p.z > -2f && p.z < 11f) return GardenStage.Drums;
            if (p.x > 25.2f && p.z < 10f) return GardenStage.EastLanding;
            if (p.x > 26.5f && p.z < 24f) return GardenStage.Lock;
            if (p.z < QuayEdgeZ + .2f && (p.x > 10f || (p.x > 7.5f && p.z < 27f))) return GardenStage.Dyke;
            if (p.z < QuayEdgeZ + .2f) return GardenStage.Quay;
            if (p.z < YardZ - .1f) return GardenStage.Boats;
            if (p.z < ExitZ) return GardenStage.GateYard;
            return GardenStage.Exit;
        }

        // The boat lanes the section's seed rolled (way, speed, offset), as text for the log; "unset" before the round
        // has set them.
        public string LanesText()
        {
            var lanes = Section != null ? Section.GetComponentInChildren<BoatLanes>(true) : null;
            if (lanes == null) return "no BoatLanes";
            if (lanes.Lanes == null) return "unset";
            var parts = new List<string>();
            foreach (var l in lanes.Lanes) parts.Add($"{l.Dir},{l.Speed:0.##},{l.Offset:0.###}");
            return string.Join(";", parts);
        }

        // Which drum (0..7) a point stands over, or -1.
        public int DrumUnder(Vector3 p, float slack = .15f)
        {
            for (int i = 0; i < Drums.Length; i++)
            {
                var d = Drums[i];
                if (d == null) continue;
                float dx = p.x - d.Centre.x, dz = p.z - d.Centre.z;
                if (dx * dx + dz * dz <= (DrumRadius + slack) * (DrumRadius + slack)) return i;
            }
            return -1;
        }

        // The boat whose deck holds (x, z) now, or null.
        public Boat BoatUnder(Vector3 p, double t, float slack = .2f)
        {
            foreach (var b in Boats)
            {
                if (Mathf.Abs(p.z - b.Z) > DeckHalfZ + slack) continue;
                if (Mathf.Abs(p.x - b.XAt(t)) <= DeckHalfX + slack) return b;
            }
            return null;
        }

        public static int LaneOf(float z)
        {
            int best = -1;
            float bestD = 1.6f;
            for (int i = 0; i < LaneZ.Length; i++)
            {
                float d = Mathf.Abs(z - LaneZ[i]);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        // ------------------------------------------------------------------ the ground (pawns left out)

        readonly RaycastHit[] hits = new RaycastHit[24];
        readonly Dictionary<int, bool> pawnColliders = new Dictionary<int, bool>();

        // The highest solid top under a world point within [up above, down below], pawns and triggers left out.
        public bool Floor(Vector3 world, float up, float down, out float y)
        {
            y = 0f;
            int n = Physics.RaycastNonAlloc(world + Vector3.up * up, Vector3.down, hits, up + down, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || IsPawn(c)) continue;
                if (hits[i].distance < best) { best = hits[i].distance; y = hits[i].point.y; found = true; }
            }
            return found;
        }

        // Stage 2b-6's lane probes (skeptic correction S5): the static course only. Pawns, triggers and the moving things
        // (spin bars, ObstacleMotion parts such as the gates, robot arms, boats, geysers) are left out.
        public bool StaticFloor(Vector3 world, float up, float down, out float y)
        {
            y = 0f;
            int n = Physics.RaycastNonAlloc(world + Vector3.up * up, Vector3.down, hits, up + down, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || IsPawn(c) || IsMoving(c)) continue;
                if (hits[i].distance < best) { best = hits[i].distance; y = hits[i].point.y; found = true; }
            }
            return found;
        }

        // The distance to the nearest static collider along a ray (world), or float.MaxValue.
        public float StaticHit(Vector3 from, Vector3 dir, float dist)
        {
            int n = Physics.RaycastNonAlloc(from, dir, hits, dist, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || IsPawn(c) || IsMoving(c)) continue;
                best = Mathf.Min(best, hits[i].distance);
            }
            return best;
        }

        readonly Dictionary<int, bool> movingColliders = new Dictionary<int, bool>();

        bool IsMoving(Collider c)
        {
            int id = c.GetInstanceID();
            if (!movingColliders.TryGetValue(id, out bool m))
                movingColliders[id] = m = c.GetComponentInParent<ObstacleMotion>() != null || c.GetComponentInParent<SpinningBar>() != null
                    || c.GetComponentInParent<RobotSweep>() != null || c.GetComponentInParent<GardenBoat>() != null
                    || c.GetComponentInParent<GardenGeyser>() != null;
            return m;
        }

        bool IsPawn(Collider c)
        {
            int id = c.GetInstanceID();
            if (!pawnColliders.TryGetValue(id, out bool pawn)) pawnColliders[id] = pawn = c.GetComponentInParent<RagdollPawn>() != null;
            return pawn;
        }

        // ------------------------------------------------------------------ the moving things

        // ObstacleMotion's pose at any time, as its own Evaluate works it out (its start pose is private: read once).
        public sealed class Mover
        {
            static readonly FieldInfo OriginField = typeof(ObstacleMotion).GetField("origin", BindingFlags.Instance | BindingFlags.NonPublic);
            static readonly FieldInfo RotationField = typeof(ObstacleMotion).GetField("rotation", BindingFlags.Instance | BindingFlags.NonPublic);
            public static bool Readable => OriginField != null && RotationField != null;

            public readonly ObstacleMotion M;
            Vector3 origin;
            Quaternion rotation;
            bool read;

            public Mover(ObstacleMotion m) { M = m; }

            public Vector3 Origin { get { Read(); return origin; } }

            void Read()
            {
                if (read) return;
                if (Readable)
                {
                    origin = (Vector3)OriginField.GetValue(M);
                    rotation = (Quaternion)RotationField.GetValue(M);
                }
                // Not awake yet (its start pose is all zeros): where it stands is the best there is.
                if (!Readable || (rotation.x == 0f && rotation.y == 0f && rotation.z == 0f && rotation.w == 0f))
                {
                    origin = M.transform.position;
                    rotation = M.transform.rotation;
                    return;
                }
                read = true;
            }

            public Pose At(double time)
            {
                Read();
                var unit = M.axis.sqrMagnitude > .001f ? M.axis.normalized : Vector3.right;
                if (M.kind != MotionKind.Rotate && M.useLocalTranslationAxes) unit = rotation * unit;
                if (M.kind == MotionKind.Rotate)
                    return new Pose(origin, rotation * Quaternion.AngleAxis((float)((time * M.degreesPerSecond + M.phase * 360) % 360), unit));
                float wave = (float)Math.Sin((time / Math.Max(.5f, M.period) + M.phase) % 1 * Math.PI * 2);
                float fraction = M.kind == MotionKind.Gate ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.35f, .35f, wave)) : wave;
                return new Pose(origin + unit * (M.distance * fraction), rotation);
            }
        }

        // A spin bar on the plaza: low ones (two arms, a log at shin height) are jumped; the tall one (three arms, a
        // log at the shins and one at the chest) cannot be jumped and is gone round.
        public sealed class SpinBar
        {
            public readonly Mover Motion;
            public readonly Vector3 Pivot;
            public readonly Quaternion[] Arms;
            public readonly bool Tall;
            public readonly float Reach, Inner = .3f, LogRadius;
            readonly GardenModel g;

            public SpinBar(GardenModel g, Mover motion)
            {
                this.g = g;
                Motion = motion;
                Pivot = g.L(motion.M.transform.position);
                var arms = new List<Quaternion>();
                // The builder's arm groups only ("Arm 1".."Arm 3"): GardenSpinBarFit puts its "Arm hull n" colliders
                // under the same transform, and counting those made every low bar a tall one.
                foreach (Transform child in motion.M.transform)
                    if (System.Text.RegularExpressions.Regex.IsMatch(child.name, @"^Arm \d+$")) arms.Add(child.localRotation);
                Tall = arms.Count >= 3;
                if (arms.Count == 0)
                    for (int i = 0; i < 2; i++) arms.Add(Quaternion.Euler(0f, i * 180f, 0f));
                Arms = arms.ToArray();
                Reach = Tall ? 5f : 4.5f;
                LogRadius = Tall ? .27f : .19f;
            }

            public Vector3 ArmDir(int i, double t)
            {
                var d = g.LDir(Motion.At(t).rotation * Arms[i] * Vector3.right);
                d.y = 0f;
                return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.right;
            }

            // How near (m) the closest arm passes a point at a time (horizontal).
            // How fast the sweep moves at a point (local, horizontal): what a pawn pinned to an arm there is carried at.
            public Vector3 SweepVelocity(Vector3 p, double t)
            {
                const float dt = .05f;
                var a = Motion.At(t).rotation;
                var b = Motion.At(t + dt).rotation;
                var rel = g.WDir(new Vector3(p.x - Pivot.x, 0f, p.z - Pivot.z));
                var v = (g.LDir(b * Quaternion.Inverse(a) * rel) - g.LDir(rel)) / dt;
                v.y = 0f;
                return v;
            }

            public float Gap(Vector3 p, double t)
            {
                float best = float.MaxValue;
                var q = new Vector2(p.x - Pivot.x, p.z - Pivot.z);
                for (int i = 0; i < Arms.Length; i++)
                {
                    var d = ArmDir(i, t);
                    var dir = new Vector2(d.x, d.z);
                    float along = Mathf.Clamp(Vector2.Dot(q, dir), Inner, Reach);
                    float gap = (q - dir * along).magnitude - LogRadius;
                    if (gap < best) best = gap;
                }
                return best;
            }

            // The next time an arm comes within `clearance` of a pawn going at v (local, m/s) from p: seconds from t
            // to its start and its end, or false.
            public bool NextContact(Vector3 p, Vector3 v, double t, float horizon, float clearance, out float start, out float end)
            {
                start = end = -1f;
                for (float dt = 0f; dt <= horizon; dt += .02f)
                {
                    bool touching = Gap(p + v * dt, t + dt) < clearance;
                    if (touching && start < 0f) start = dt;
                    else if (!touching && start >= 0f) { end = dt; return true; }
                }
                if (start < 0f) return false;
                end = horizon;
                return true;
            }
        }

        // A bobbing drum (beat 3): its root is the middle of its top.
        public sealed class Drum
        {
            public int I;
            public Mover Motion;
            public Vector3 Centre;
            public float Top(GardenModel g, double t) => g.L(Motion.At(t).position).y;
        }

        // A sluice gate (beat 4): a panel from the lock floor up 2.6 m that lifts 3 m to let pawns through.
        public sealed class Gate
        {
            public int I;
            public Mover Motion;
            public float Z, X;
            public float Lift(double t) => Motion.At(t).position.y - Motion.Origin.y;
        }

        // A robot arm over the dyke (beat 5): its hand crosses the dyke low on the sweep and on the way back.
        public sealed class Robot
        {
            public int I;
            public RobotSweep R;
            public float X;
            public double Offset => R.Now - ObstacleClock.Now;

            public bool Danger(double t, float extraDegrees)
            {
                double rt = t + Offset;
                var swing = RoyalWaterGardenRules.RobotPhase(rt, out _);
                if (swing != RoyalWaterGardenRules.Swing.Sweep && swing != RoyalWaterGardenRules.Swing.Back) return false;
                return Math.Abs(RoyalWaterGardenRules.RobotAngle(rt)) <= R.LowAngle + extraDegrees;
            }
        }

        // A geyser on the canal walk or the ramp (beat 2).
        public sealed class Geyser
        {
            public GardenGeyser G;
            public Vector3 Pos;
            public int Order;
            public float Radius;

            // Up (or about to be, warnLead s before its jet) at a time.
            public bool Up(double t, float warnLead)
            {
                var s = RoyalWaterGardenRules.GeyserState(Order, t, out double into);
                if (s == RoyalWaterGardenRules.Jet.Jet) return true;
                return s == RoyalWaterGardenRules.Jet.Warn && into >= RoyalWaterGardenRules.GeyserWarn - warnLead;
            }
        }

        // A boat on the reservoir (beat 6). X is along its lane in the garden's frame; it wraps from one end to the
        // other under the water.
        public sealed class Boat
        {
            public readonly GardenBoat B;
            public readonly int Lane;
            public readonly float Z;
            readonly GardenModel g;
            float offset;
            bool offsetRead;

            public Boat(GardenModel g, GardenBoat b)
            {
                this.g = g;
                B = b;
                var at = g.L(b.Afloat);
                Lane = LaneOf(at.z);
                Z = Lane >= 0 ? LaneZ[Lane] : at.z;
            }

            // m/s along x (the garden's frame), signed.
            public float Vx => g.LDir(B.LaneVelocity).x;

            float Offset
            {
                get
                {
                    if (!offsetRead) { offset = g.L(B.Afloat).x - B.X; offsetRead = true; }
                    return offset;
                }
            }

            public float XAt(double t)
            {
                double x = B.X + Vx * (t - ObstacleClock.Now) + RoyalWaterGardenRules.Loop * .5;
                x %= RoyalWaterGardenRules.Loop;
                if (x < 0) x += RoyalWaterGardenRules.Loop;
                return (float)(x - RoyalWaterGardenRules.Loop * .5) + Offset;
            }

            // In sight and afloat with its deck at the quay's height.
            public bool Open(double t, float limit = EaveX) => Mathf.Abs(XAt(t)) <= limit;
        }
    }
}
