using System;
using System.Reflection;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.BotPlay
{
    public static partial class WayDangers
    {
        // Is some moment of [a, b] at a cycle time in [on, off)? The imported obstacles' clock: ObstacleContext.PeriodicTime
        // of (time + offset) with a start delay, repeated or once; a cycle time counts from the delay's end.
        internal static bool CycleOn(double a, double b, double offset, float delay, float cycle, bool repeat, float on, float off)
        {
            double u0 = a + offset - Math.Max(0f, delay), u1 = b + offset - Math.Max(0f, delay);
            if (u1 < 0.0 || off <= on) return false;
            u0 = Math.Max(u0, 0.0);
            if (!repeat) return u0 < Math.Min(off, cycle) && u1 >= on;
            double c = Math.Max(.001, cycle);
            if (u1 - u0 >= c) return true;
            double k = Math.Floor(u0 / c) * c;
            return (u0 < k + off && u1 >= k + on) || (u0 < k + c + off && u1 >= k + c + on);
        }

        // A private instance method of a game type as an open delegate (read once; a pure law).
        internal static TDelegate OpenMethod<TDelegate>(Type type, string name) where TDelegate : Delegate
        {
            var mi = type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (mi == null) throw new MissingMethodException(type.Name, name);
            return (TDelegate)Delegate.CreateDelegate(typeof(TDelegate), null, mi, true);
        }

        internal static float PrivateFloat(object o, string property)
        {
            var p = o.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (p == null) throw new MissingMemberException(o.GetType().Name, property);
            return (float)p.GetValue(o);
        }
    }

    // AirVent: its wind box while it blows (it pushes, it does not knock down; a jump is pushed harder - AirborneMultiplier).
    public sealed partial class VentDanger : KindDanger
    {
        readonly AirVent vent;
        readonly ObstacleContext context;
        readonly float step;

        public VentDanger(AirVent v) : base(v)
        {
            vent = v;
            if (v.WindTrigger == null) throw new ArgumentException("no WindTrigger");
            context = v.context != null ? v.context : v.GetComponent<ObstacleContext>();
            step = Time.fixedDeltaTime;
            var w = v.WindTrigger;
            Box = WayDangers.BoxOf(w.transform, w.center - w.size * .5f, w.center + w.size * .5f);
        }

        bool Blows(double a, double b)
        {
            float on = Mathf.Max(0, vent.IdleDuration) + Mathf.Max(0, vent.WarningDuration);
            // (a step early: the state turns on the fixed step after the warning's end, the window's own rounding)
            return WayDangers.CycleOn(a, b + step, vent.phaseOffset, vent.StartDelay, vent.CycleDuration, vent.Repeat, on, vent.CycleDuration);
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off || (context != null && !context.Running) || !Blows(t - half, t + half)) return;
            var w = vent.WindTrigger;
            var s = w.transform.lossyScale;
            into.Box(w.transform.TransformPoint(w.center), w.transform.rotation,
                     Vector3.Scale(w.size * .5f, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z))), false);
        }
    }

    // FallingChessPiece: the piece itself (its colliders, while it is shown) and its shock ring, growing from the impact to
    // shockRadius over shockSeconds - a pawn within heightTolerance of its height is thrown once a cycle when the ring
    // reaches it (cover between is not looked at: marked anyway).
    public sealed partial class PieceDanger : KindDanger
    {
        readonly FallingChessPiece piece;
        readonly WayDangers.Part[] parts;
        readonly Transform frame;
        readonly float step;

        public PieceDanger(FallingChessPiece p) : base(p)
        {
            piece = p;
            step = Time.fixedDeltaTime;
            frame = p.piece != null ? p.piece.parent : null;
            parts = p.piece != null ? WayDangers.PartsOf(p.piece, p.piece) : new WayDangers.Part[0];
            if (parts.Length > 0) Root = p.piece;
            float reach = Mathf.Max(p.shockRadius, WayDangers.ReachOf(parts));
            Box = new Bounds(p.transform.position + Vector3.up * (p.dropHeight * .5f),
                             new Vector3(2f * reach, p.dropHeight + 2f * (p.heightTolerance + WayDangers.ReachOf(parts)), 2f * reach));
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off) return;
            float period = piece.Period, impact = piece.warningSeconds + piece.fallSeconds, shock = piece.shockSeconds;
            double a = t - half, b = t + half;
            // The ring: the cycles whose shock runs over the window.
            double first = Math.Floor((a + piece.phaseOffset) / period) * period - piece.phaseOffset;
            for (int k = -1; k <= 1; k++)
            {
                double start = first + k * period + impact, end = start + shock + step;
                if (end < a || start > b) continue;
                float inner = a > start ? Mathf.Clamp01((float)(a - start) / shock) * piece.shockRadius : 0f;
                float outer = Mathf.Clamp01((float)(Math.Min(b, end) - start) / shock) * piece.shockRadius;
                if (outer <= 0f) outer = .01f;
                into.Disc(piece.transform.position, outer, piece.heightTolerance, piece.heightTolerance, piece.heightTolerance < WayDangers.JumpFeet,
                          Mathf.Max(0f, inner - .01f));
            }
            // The piece: shown until its shock ends, falling over fallSeconds.
            if (parts.Length == 0 || piece.piece == null) return;
            int n = WayDangers.Samples(half, piece.dropHeight / Mathf.Max(.1f, piece.fallSeconds) * 2f, .5f);
            for (int i = 0; i < n; i++)
            {
                double at = WayDangers.SampleAt(t, half, i, n);
                float c = (float)(((at + piece.phaseOffset) % period + period) % period);
                if (c >= impact + shock) continue;
                float drop = Mathf.Clamp01((c - piece.warningSeconds) / piece.fallSeconds);
                var local = piece.piece.localPosition;
                local.y = Mathf.Lerp(piece.dropHeight, .15f, drop * drop);
                var at3 = frame != null ? frame.TransformPoint(local) : local;
                WayDangers.MarkParts(into, parts, at3, piece.piece.rotation, false);
            }
        }
    }

    // KnightCavalryCharge: the landing (a shallow cylinder round LandingPoint, -0.2 to +1 m of its height, LandingRadius) at
    // the step it lands, the charging body's box along its way, and the knight's own solid colliders wherever its law puts it.
    // (The clock its FixedUpdate keeps back while it was switched off, pausedTime, is not followed: the sections never
    // switch a knight off and on again.)
    public sealed partial class KnightDanger : KindDanger
    {
        readonly KnightCavalryCharge knight;
        readonly ObstacleContext context;
        readonly Func<KnightCavalryCharge, double, float> sample;
        readonly WayDangers.Part[] body;
        readonly float landAt, chargeAt, chargeFor, step;
        readonly float maxSpeed;

        public KnightDanger(KnightCavalryCharge k) : base(k)
        {
            knight = k;
            if (k.KnightRoot == null || k.BodyCollider == null || k.StartPoint == null || k.LandingPoint == null || k.ChargeEndPoint == null)
                throw new ArgumentException("unassigned parts");
            context = k.context != null ? k.context : k.GetComponent<ObstacleContext>();
            sample = WayDangers.OpenMethod<Func<KnightCavalryCharge, double, float>>(typeof(KnightCavalryCharge), "SampleTime");
            step = Time.fixedDeltaTime;
            landAt = WayDangers.PrivateFloat(k, "Idle") + WayDangers.PrivateFloat(k, "Warn") + WayDangers.PrivateFloat(k, "Leap");
            chargeAt = landAt + WayDangers.PrivateFloat(k, "Land") + WayDangers.PrivateFloat(k, "Windup");
            chargeFor = WayDangers.PrivateFloat(k, "Charge");
            body = WayDangers.PartsOf(k.KnightRoot.transform, k.KnightRoot.transform, c => !c.isTrigger && c != k.BodyCollider);
            Root = k.KnightRoot.transform;
            float run = Vector3.Distance(k.LandingPoint.position, k.ChargeEndPoint.position);
            maxSpeed = 1.5f * run / chargeFor;   // a smoothstep's top speed
            var box = new Bounds(k.StartPoint.position, Vector3.zero);
            box.Encapsulate(k.LandingPoint.position);
            box.Encapsulate(k.ChargeEndPoint.position);
            box.Encapsulate(Vector3.Lerp(k.StartPoint.position, k.LandingPoint.position, .5f) + Vector3.up * k.LeapHeight);
            float far = Mathf.Max(k.LandingRadius, Mathf.Max(WayDangers.ReachOf(body), Half().magnitude + Offset().magnitude));
            box.Expand(2f * far + 2f);
            Box = box;
        }

        Quaternion Facing => Quaternion.LookRotation((knight.ChargeEndPoint.position - knight.LandingPoint.position).normalized, Vector3.up);
        Vector3 Half() => Vector3.Scale(knight.BodyCollider.size * .5f, knight.BodyCollider.transform.lossyScale);
        Vector3 Offset() => Facing * Vector3.Scale(knight.BodyCollider.center, knight.BodyCollider.transform.lossyScale);

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off || !knight.Active || (context != null && !context.Running)) return;
            double a = t - half, b = t + half;
            float cycle = knight.CycleDuration;
            // The landing, once a cycle at the step it lands.
            if (WayDangers.CycleOn(a, b, knight.phaseOffset, knight.StartDelay, cycle, knight.Repeat, landAt, landAt + step))
                into.Disc(knight.LandingPoint.position, knight.LandingRadius, 1f, .2f, false);
            bool charging = WayDangers.CycleOn(a, b, knight.phaseOffset, knight.StartDelay, cycle, knight.Repeat, chargeAt, chargeAt + chargeFor + step);
            if (!charging && body.Length == 0) return;
            int n = WayDangers.Samples(half, maxSpeed, .5f);
            var facing = Facing;
            for (int i = 0; i < n; i++)
            {
                var s = knight.Evaluate(sample(knight, WayDangers.SampleAt(t, half, i, n)));
                var at = knight.transform.TransformPoint(s.position);
                if (body.Length > 0) WayDangers.MarkParts(into, body, at, facing, false);
                if (charging && (s.state == CavalryState.Charging || s.state == CavalryState.Recovering && i == 0))
                    into.Box(at + Offset(), facing, Half(), false);
            }
        }
    }

    // PendulumSwing: everything its pivot turns (the ball, any solid part, and the hit trigger on it), at the swing's angle.
    public sealed partial class PendulumDanger : KindDanger
    {
        readonly PendulumSwing swing;
        readonly Func<PendulumSwing, double, float> sample;
        readonly Quaternion rest;
        readonly WayDangers.Part[] parts;
        readonly float speed;

        public PendulumDanger(PendulumSwing s) : base(s)
        {
            swing = s;
            sample = WayDangers.OpenMethod<Func<PendulumSwing, double, float>>(typeof(PendulumSwing), "SampleTime");
            // (its rest pose is read in its Awake; one never woken still hangs at it)
            var r = WayDangers.Read<Quaternion>(s, "restLocalRotation");
            rest = r.x == 0f && r.y == 0f && r.z == 0f && r.w == 0f ? s.transform.localRotation : r;
            parts = WayDangers.PartsOf(s.transform, s.transform, c => !c.isTrigger || c.GetComponent<ObstacleImpact>() != null);
            if (parts.Length == 0) throw new ArgumentException("nothing on the pivot");
            Root = s.transform;
            float reach = WayDangers.ReachOf(parts);
            speed = reach * Mathf.Clamp(s.SwingAngle, 0f, 85f) * Mathf.Deg2Rad * Mathf.PI / Mathf.Max(.3f, s.SwingDuration);
            Box = WayDangers.Around(s.transform.position, reach);
        }

        Quaternion Turn(float angle)
        {
            var parent = swing.transform.parent;
            return (parent != null ? parent.rotation : Quaternion.identity) * rest * Quaternion.AngleAxis(angle, Vector3.forward);
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off) return;
            var at = swing.transform.position;
            if (!swing.CanHit)
            {
                // (stopped: it hangs where it was left)
                WayDangers.MarkParts(into, parts, at, swing.transform.rotation, false);
                return;
            }
            int n = WayDangers.Samples(half, speed, .4f);
            for (int i = 0; i < n; i++)
                WayDangers.MarkParts(into, parts, at, Turn(swing.EvaluateAngle(sample(swing, WayDangers.SampleAt(t, half, i, n)))), false);
        }
    }
}
