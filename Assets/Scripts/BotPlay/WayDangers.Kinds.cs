using System;
using System.Collections.Generic;
using System.Reflection;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The danger adapters (Tools/BotPlay/PLANNER_SPEC.md "Dangers"): one class an obstacle kind, never one a map. Each reads
    // its numbers from the component itself (public members, else its private fields through reflection, read once) and
    // follows the component's own law as a function of the obstacle clock; a law that writes the component's state when
    // asked (RoamingFleet.At, MeteorShower.At, TimedGate.Evaluate) is computed here from a copy instead. Nothing here writes
    // to a game object. Mark and MarkFresh allocate nothing and return at once when nothing is on in the window.
    //   WayDangers.Imported.cs  AirVent, FallingChessPiece, KnightCavalryCharge, PendulumSwing
    //   WayDangers.Seeded.cs    ChandelierRain, RollingSpawner, MeteorShower, RoamingCarriage (its fleet)
    //   WayDangers.Devices.cs   SolarFlare, FocusBeam, TableclothTrick, CargoSlam, TimedGate, RobotSweep (its knock)
    //   WayDangers.Water.cs     GardenGeyser
    public static partial class WayDangers
    {
        static partial void BuildKnown(PawnRushRound round, BotWorld world, List<WayDanger> into)
        {
            Add<AirVent>(round, world, into, c => new VentDanger(c));
            Add<FallingChessPiece>(round, world, into, c => new PieceDanger(c));
            Add<KnightCavalryCharge>(round, world, into, c => new KnightDanger(c));
            Add<PendulumSwing>(round, world, into, c => new PendulumDanger(c));
            Add<ChandelierRain>(round, world, into, c => new ChandelierDanger(c));
            Add<RollingSpawner>(round, world, into, c => new RollDanger(c));
            Add<SolarFlare>(round, world, into, c => new FlareDanger(c));
            Add<MeteorShower>(round, world, into, c => new MeteorDanger(c));
            Add<FocusBeam>(round, world, into, c => new BeamDanger(c));
            Add<TableclothTrick>(round, world, into, c => new ClothDanger(c));
            Add<CargoSlam>(round, world, into, c => new SlamDanger(c));
            Add<RoamingCarriage>(round, world, into, c => new CarriageDanger(c));
            Add<TimedGate>(round, world, into, c => new GateDanger(c));
            Add<GardenGeyser>(round, world, into, c => new GeyserDanger(c));
            Add<RobotSweep>(round, world, into, c => new SweepDanger(c));
            BuildBlink(round, world, into);      // (WayDangers.Blink.cs)
            BuildClock(round, world, into);      // (WayDangers.Clock.cs)
            BuildGallery(round, world, into);    // (WayDangers.Gallery.cs)
            BuildStables(round, world, into);    // (WayDangers.Stables.cs)
            BuildRampart(round, world, into);    // (WayDangers.Rampart.cs)
        }

        // Every component of one kind under the round (inactive ones too): one danger each; one that fails is logged and
        // left out, the others stand.
        static void Add<T>(PawnRushRound round, BotWorld world, List<WayDanger> into, Func<T, WayDanger> make) where T : Component
        {
            T[] found;
            try { found = round.GetComponentsInChildren<T>(true); }
            catch (Exception e)
            {
                Error(world, typeof(T).Name, "-", "find", e);
                return;
            }
            foreach (var c in found)
            {
                if (c == null) continue;
                try
                {
                    var d = make(c);
                    if (d == null) continue;
                    d.Type = typeof(T).Name;
                    d.Name = c.name;
                    d.Section = SectionOf(round, c.transform);
                    into.Add(d);
                }
                catch (Exception e) { Error(world, typeof(T).Name, c.name, "build", e); }
            }
        }

        internal static void Error(BotWorld world, string type, string name, string what, Exception e) =>
            world?.Line("way_error")?.S("type", type).S("name", name).S("what", what).S("msg", e.GetType().Name + ": " + e.Message).End();

        // The section's index in round.Sections (BotEyes.SectionOf).
        static int SectionOf(PawnRushRound round, Transform t)
        {
            var s = t.GetComponentInParent<PawnRushSection>(true);
            if (s == null) return -1;
            for (int i = 0; i < round.Sections.Count; i++) if (round.Sections[i] == s) return i;
            return -1;
        }

        // ------------------------------------------------------------------ reflection (read once a type and field)

        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly Dictionary<(Type, string), FieldInfo> fieldCache = new Dictionary<(Type, string), FieldInfo>();

        // A field of the object's type or any base; a missing one throws, so the danger is left out and logged.
        internal static FieldInfo FieldOf(Type type, string name)
        {
            if (fieldCache.TryGetValue((type, name), out var f)) return f;
            for (var t = type; t != null && f == null; t = t.BaseType) f = t.GetField(name, Fields | BindingFlags.DeclaredOnly);
            if (f == null) throw new MissingFieldException(type.Name, name);
            fieldCache[(type, name)] = f;
            return f;
        }

        internal static T Read<T>(object o, string name) => (T)FieldOf(o.GetType(), name).GetValue(o);

        // An Obstacle's clock offset, start pose (Obstacle's own private fields).
        internal static float PhaseOf(Obstacle o) => (float)FieldOf(typeof(Obstacle), "phase").GetValue(o);
        internal static Vector3 StartPositionOf(Obstacle o) => (Vector3)FieldOf(typeof(Obstacle), "startPosition").GetValue(o);
        internal static Quaternion StartRotationOf(Obstacle o) => (Quaternion)FieldOf(typeof(Obstacle), "startRotation").GetValue(o);

        // ObstacleMotion.Evaluate (private, a pure function of the clock), as an open delegate (BotEyes does the same).
        static Func<ObstacleMotion, double, Pose> motionEval;
        static MethodInfo motionEvalMI;
        static readonly object[] motionArgs = new object[1];

        internal static Pose MotionAt(ObstacleMotion m, double t)
        {
            if (motionEvalMI == null)
            {
                motionEvalMI = typeof(ObstacleMotion).GetMethod("Evaluate", BindingFlags.Instance | BindingFlags.NonPublic);
                if (motionEvalMI == null) throw new MissingMethodException("ObstacleMotion", "Evaluate");
                try { motionEval = (Func<ObstacleMotion, double, Pose>)Delegate.CreateDelegate(typeof(Func<ObstacleMotion, double, Pose>), null, motionEvalMI, false); }
                catch (Exception) { motionEval = null; }
            }
            if (motionEval != null) return motionEval(m, t);
            motionArgs[0] = t;
            return (Pose)motionEvalMI.Invoke(m, motionArgs);
        }

        // ------------------------------------------------------------------ shapes in a frame

        // A collider as a box or a ball in a frame (position and rotation only): a capsule as its box, a mesh as its bounds box.
        internal struct Part
        {
            public bool Ball;
            public Vector3 C;          // centre in the frame
            public Quaternion R;       // axes in the frame
            public Vector3 H;          // half extents; a ball: x = radius
        }

        // The colliders under `under` (inactive ones too) in `frame`'s space; `keep` says which (null: the solid ones).
        internal static Part[] PartsOf(Transform frame, Transform under, Func<Collider, bool> keep = null)
        {
            var list = new List<Part>();
            if (under == null) return list.ToArray();
            var inv = Quaternion.Inverse(frame.rotation);
            Vector3 origin = frame.position;
            foreach (var c in under.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || (keep != null ? !keep(c) : c.isTrigger)) continue;
                var t = c.transform;
                var ls = t.lossyScale;
                ls = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
                Part p;
                switch (c)
                {
                    case BoxCollider b:
                        p = new Part { C = t.TransformPoint(b.center), R = t.rotation, H = Vector3.Scale(b.size * .5f, ls) };
                        break;
                    case SphereCollider s:
                        p = new Part { Ball = true, C = t.TransformPoint(s.center), R = t.rotation,
                                       H = new Vector3(s.radius * Mathf.Max(ls.x, Mathf.Max(ls.y, ls.z)), 0f, 0f) };
                        break;
                    case CapsuleCollider cp:
                    {
                        int d = cp.direction;
                        float along = d == 0 ? ls.x : d == 1 ? ls.y : ls.z;
                        float across = d == 0 ? Mathf.Max(ls.y, ls.z) : d == 1 ? Mathf.Max(ls.x, ls.z) : Mathf.Max(ls.x, ls.y);
                        float r = cp.radius * across, half = Mathf.Max(r, cp.height * along * .5f);
                        var h = d == 0 ? new Vector3(half, r, r) : d == 1 ? new Vector3(r, half, r) : new Vector3(r, r, half);
                        p = new Part { C = t.TransformPoint(cp.center), R = t.rotation, H = h };
                        break;
                    }
                    case MeshCollider mc when mc.sharedMesh != null:
                    {
                        var mb = mc.sharedMesh.bounds;
                        p = new Part { C = t.TransformPoint(mb.center), R = t.rotation, H = Vector3.Scale(mb.extents, ls) };
                        break;
                    }
                    default: continue;
                }
                p.C = inv * (p.C - origin);
                p.R = inv * p.R;
                list.Add(p);
            }
            return list.ToArray();
        }

        // The parts at a pose of their frame.
        internal static void MarkParts(IWayMarks into, Part[] parts, Vector3 at, Quaternion turn, bool low)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i];
                if (p.Ball) into.Ball(at + turn * p.C, p.H.x, low);
                else into.Box(at + turn * p.C, turn * p.R, p.H, low);
            }
        }

        // How far the parts reach from their frame's origin.
        internal static float ReachOf(Part[] parts)
        {
            float far = 0f;
            foreach (var p in parts) far = Mathf.Max(far, p.C.magnitude + (p.Ball ? p.H.x : p.H.magnitude));
            return far;
        }

        // A box (world) round a point and a size.
        internal static Bounds Around(Vector3 c, float r) => new Bounds(c, Vector3.one * (2f * r));

        // The world box of a box in a frame.
        internal static Bounds BoxOf(Transform frame, Vector3 localMin, Vector3 localMax)
        {
            var b = new Bounds(frame.TransformPoint(localMin), Vector3.zero);
            for (int i = 1; i < 8; i++)
                b.Encapsulate(frame.TransformPoint(new Vector3((i & 1) == 0 ? localMin.x : localMax.x, (i & 2) == 0 ? localMin.y : localMax.y,
                                                               (i & 4) == 0 ? localMin.z : localMax.z)));
            return b;
        }

        // How many poses to sample over a window of 2 half seconds for something that moves up to `speed` m/s, so that two
        // poses are no more than `step` metres apart (at least 2: the window's ends; at most 9).
        internal static int Samples(double half, float speed, float step)
        {
            if (half <= 0.0) return 1;
            int n = 1 + Mathf.CeilToInt((float)(2.0 * half) * speed / Mathf.Max(.05f, step));
            return Mathf.Clamp(n, 2, 9);
        }

        // The k-th of n sample times over [t - half, t + half].
        internal static double SampleAt(double t, double half, int k, int n) => n <= 1 ? t : t - half + 2.0 * half * k / (n - 1);

        // A jump clears what reaches no higher than this over the floor under it (PLANNER_SPEC "Dangers": feet 0.6 m up).
        internal const float JumpFeet = .6f;
    }

    // A kind's danger: the component it follows, and whether it is switched on (a section's relief turns some off).
    public abstract partial class KindDanger : WayDanger
    {
        protected readonly Behaviour Of;

        protected KindDanger(Behaviour of) { Of = of; }

        // Off (inactive, disabled or destroyed): nothing is dangerous.
        protected bool Off => Of == null || !Of.isActiveAndEnabled;
    }
}
