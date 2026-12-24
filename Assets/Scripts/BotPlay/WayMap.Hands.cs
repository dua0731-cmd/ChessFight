using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Ways by the hands (PLANNER_SPEC.md "Hands"), what a person sees of two kinds of device:
    // - a wheel that carries whoever holds it (VerticalWaterwheel: every part of it is held, never stood on; past its top it
    //   lets go with a push onto the floor beyond). From the floor where its handles come by within a jump's reach.
    // - a heavy gate that opens while somebody holds a leaf (PushGate; it never closes again). From the floor in front of it
    //   to the floor behind; its price is the pushing still to do, and it goes down as the gate opens.
    // Each is a link; the pilot's own hands do the rest (WayPilot.Hands.cs).
    public sealed partial class WayMap
    {
        public const byte HandRide = 1, HandPush = 2;
        // Where a jump's hands are when a paddle comes up into them (m from the feet it left: up, ahead), this long after the
        // take-off: w_c11, 26 holds - the hands close on the paddle's board itself, not its handle, when it sweeps within a
        // tenth of a metre of the palm; so the palm must be where the paddles pass, no further out from the axle than their
        // tips (from more than a third of a metre back from the edge it never is).
        public const float PalmUp = 1.35f, PalmAhead = .45f, PalmTime = .3f, PaddleIn = .1f, PaddleOut = .05f;
        // Carried over a wheel's top the body lies on its rim, the feet about level with the hand (a body hanging under it,
        // the feet 1.5 m lower, would never reach the floor the wheel throws to: the second guess).
        static readonly float[] HangFeet = { .2f, .8f, 1.5f };

        public sealed class Hand
        {
            public byte Kind;
            public VerticalWaterwheel Wheel;
            public PushGate Gate;
            public Transform Body;
            public Rigidbody Rb;
            public Vector3 Origin;              // the wheel's axle; the gate's foot, middle of its opening
            public Quaternion Frame;            // the wheel's upright pose (x its axle); the gate's (+z through it, away from the pushers)
            public float Sign = 1f;             // the wheel: +1 when its local +z is where the top goes
            public float Speed;                 // the wheel: degrees a second
            public float Grip, Lead, Width, Release, Forward, Up;
            public int Blades = 8;
            public float Half, OpenAngle, PushSeconds, Open;   // the gate
            public readonly List<int> Links = new List<int>();

            // The wheel: across (x), towards where the top goes (u) and up (v), of a world point.
            public Vector3 Local(Vector3 p)
            {
                var q = Quaternion.Inverse(Frame) * (p - Origin);
                return new Vector3(q.x, q.y, q.z * Sign);
            }

            public Vector3 World(float x, float u, float v) => Origin + Frame * new Vector3(x, v, u * Sign);

            // The wheel's turn now, read off its body (degrees, the sense its Evaluate turns it).
            public float Turn()
            {
                var up = Quaternion.Inverse(Frame) * Body.rotation * Vector3.up;
                return Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg;
            }

            // Handle b's angle now from the top towards where the top goes (-180..180; negative: coming up the near side).
            public float HandleAngle(int b)
            {
                var p = Quaternion.AngleAxis(Turn(), Vector3.right) * Quaternion.AngleAxis(b * 360f / Blades, Vector3.right) * new Vector3(0f, Grip, Lead);
                return Mathf.Atan2(p.z * Sign, p.y) * Mathf.Rad2Deg;
            }

            public float HandleRadius => Mathf.Sqrt(Grip * Grip + Lead * Lead);

            // Paddle b's board now: the angle of its leading face (as HandleAngle) at `r` from the axle.
            public float FaceAngle(int b, float r) =>
                HandleAngle(b) - Mathf.Atan2(Lead, Grip) * Mathf.Rad2Deg + Mathf.Atan2(.08f, Mathf.Max(r, 1f)) * Mathf.Rad2Deg;

            // From feet at q (Local): the palm PalmTime into a jump lies where the paddles pass, coming up on the near side;
            // its angle (as HandleAngle) and how far out it is.
            public bool PalmMeets(Vector3 q, out float angle, out float r)
            {
                float u = q.z + PalmAhead, v = q.y + PalmUp;
                r = Mathf.Sqrt(u * u + v * v);
                angle = Mathf.Atan2(u, v) * Mathf.Rad2Deg;
                return u < 0f && v < 0f && r >= Grip - .45f + PaddleIn && r <= Grip + .55f - PaddleOut;
            }

            // Seconds till a jump from feet at q (Local) has its palm meet a paddle's board coming up (9: never from there).
            public float NextPaddle(Vector3 q)
            {
                if (!PalmMeets(q, out float meet, out float r)) return 9f;
                float aim = meet - Speed * PalmTime, best = float.MaxValue;
                for (int b = 0; b < Blades; b++)
                {
                    float s = Mathf.DeltaAngle(FaceAngle(b, r), aim);
                    if (s < -.06f * Speed) s += 360f;
                    s /= Speed;
                    if (s < best) best = s;
                }
                return best;
            }

            // The angle on the near side where a handle is `up` metres over the point (u, v); NaN: it never is.
            public float CatchAngle(float u, float v, float up)
            {
                float r = HandleRadius, c = (v + up) / r;
                if (c <= -1f || c >= 1f) return float.NaN;
                return -Mathf.Acos(c) * Mathf.Rad2Deg;
            }

            // The gate: the progress at which it stands open `Open` degrees, and the seconds of one pusher still to it.
            public float PushLeft()
            {
                if (Gate == null || Gate.IsOpen || Gate.Swing >= Open) return 0f;
                float need = 1f;
                for (float p = 0f; p <= 1f; p += .01f)
                    if (OpenAngle * p * p * (3f - 2f * p) >= Open) { need = p; break; }
                return Mathf.Max(0f, need - Gate.Progress) * PushSeconds;
            }
        }

        readonly Dictionary<int, Hand> hands = new Dictionary<int, Hand>();
        readonly List<Hand> handDevices = new List<Hand>();
        double nextHands;

        public Hand HandOf(int l) => hands.TryGetValue(l, out var x) ? x : null;

        static T Field<T>(object o, string name, T or)
        {
            try { return WayDangers.Read<T>(o, name); }
            catch (Exception) { return or; }
        }

        void HandLinks()
        {
            int rides = 0, pushes = 0;
            foreach (var wheel in UnityEngine.Object.FindObjectsByType<VerticalWaterwheel>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                rides += WheelLinks(wheel);
            foreach (var gate in UnityEngine.Object.FindObjectsByType<PushGate>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                pushes += GateLinks(gate);
            if (rides + pushes > 0) BuildText += $" hands={rides}/{pushes}";
        }

        // A wheel as the hands know it (null: it does not carry anybody over).
        public static Hand WheelOf(VerticalWaterwheel wheel)
        {
            var x = new Hand
            {
                Kind = HandRide, Wheel = wheel, Body = wheel.transform, Rb = wheel.GetComponent<Rigidbody>(), Origin = wheel.Axle, Frame = wheel.Upright,
                Sign = wheel.Signed >= 0f ? 1f : -1f, Speed = Mathf.Abs(wheel.Signed), Width = wheel.WheelWidth,
                Blades = Mathf.Max(1, Field(wheel, "bladeCount", 8)), Release = Field(wheel, "releaseAngle", 30f),
                Forward = Field(wheel, "releaseForward", 4f), Up = Field(wheel, "releaseUp", 4.5f),
            };
            if (x.Speed < 1f || wheel.IsNoria) return null;
            x.Grip = Field(wheel, "wheelRadius", 5.2f) - .55f;
            x.Lead = .32f;
            return x;
        }

        int WheelLinks(VerticalWaterwheel wheel)
        {
            var x = WheelOf(wheel);
            if (x == null) return 0;
            float radius = x.Grip + .55f;
            float w = Mathf.Rad2Deg, fr = x.Release / w;
            int made = 0;
            var span = new Bounds(x.Origin, Vector3.one * (2f * radius + 4f));
            for (int n = 0; n < N; n++)
            {
                if (Shut[n] || !span.Contains(P[n])) continue;
                var q = x.Local(P[n]);
                if (Mathf.Abs(q.x) > x.Width * .5f - .35f || q.z > 0f) continue;
                // a jump's palm comes where the paddles sweep, coming up on the near side
                if (!x.PalmMeets(q, out float best, out float R)) continue;
                // let go at Release past the top: the hand there (as far out as it caught), the feet under it, the speed
                // there and the push
                float spin = x.Speed / w * R;
                var push = new Vector2(spin * Mathf.Cos(fr) + x.Forward, -spin * Mathf.Sin(fr) + x.Up);
                var v = x.Frame * new Vector3(0f, push.y, push.x * x.Sign);
                int to = -1;
                float fly = 0f;
                foreach (float hang in HangFeet)
                {
                    to = ThrowTo(x.World(q.x, R * Mathf.Sin(fr), R * Mathf.Cos(fr) - hang), v, GF, out fly);
                    if (to >= 0 && !Shut[to] && P[to].y > x.Origin.y) break;
                    to = -1;
                }
                if (to < 0) continue;
                float ride = (x.Release - best) / x.Speed;
                float wait = 180f / x.Blades / x.Speed;
                int l = AddLink(n, to, How.Ride, ride + fly, 0f, wait + ride + fly + 1.5f);
                hands[l] = x;
                x.Links.Add(l);
                made++;
            }
            if (made > 0) handDevices.Add(x);
            return made;
        }

        // A heavy gate as the hands know it.
        public static Hand GateOf(PushGate gate)
        {
            var t = gate.transform;
            var x = new Hand
            {
                Kind = HandPush, Gate = gate, Body = t, Origin = t.position, Frame = t.rotation,
                Half = Field(gate, "openingWidth", 8f) * .5f, OpenAngle = Field(gate, "openAngle", 100f), PushSeconds = Field(gate, "pushSeconds", 10.5f),
            };
            // A pawn fits through the middle once the leaves' inner edges, each swung `a` about its hinge, leave a body's
            // width between their corners (a leaf's thickness narrows it as it turns).
            float thick = Field(gate, "thickness", .5f);
            x.Open = x.OpenAngle;
            for (float a = 1f; a < x.OpenAngle; a += 1f)
                if (2f * x.Half * (1f - Mathf.Cos(a * Mathf.Deg2Rad)) - thick * Mathf.Sin(a * Mathf.Deg2Rad) >= .85f) { x.Open = a + 2f; break; }
            return x;
        }

        int GateLinks(PushGate gate)
        {
            var x = GateOf(gate);
            int made = 0;
            var span = new Bounds(x.Origin, new Vector3(2f * x.Half + 6f, 8f, 2f * x.Half + 6f));
            for (int n = 0; n < N; n++)
            {
                if (Shut[n] || !span.Contains(P[n]) || ((Ix(P[n].x) + Iz(P[n].z)) & 1) != 0) continue;
                var q = Quaternion.Inverse(x.Frame) * (P[n] - x.Origin);
                if (Mathf.Abs(q.x) > x.Half - 1f || q.z < -1.6f || q.z > -.4f || Mathf.Abs(q.y) > 1.2f) continue;
                // (down on the floor beyond the leaves' reach: a leaf left half open stands across the floor just behind the
                // opening, its tip a body's width from the other's)
                var far = x.Origin + x.Frame * new Vector3(Mathf.Clamp(q.x, -.3f, .3f), q.y, x.Half + 1f);
                int to = NodeNear(far, .8f, .7f);
                if (to < 0 || to == n) continue;
                int l = AddLink(n, to, How.Push, (P[to] - P[n]).magnitude / RunTop + .3f, 0f, GateCost(x));
                hands[l] = x;
                x.Links.Add(l);
                made++;
            }
            if (made > 0) handDevices.Add(x);
            return made;
        }

        // Along the route, every 2 m: where a way from there to the end is known ('+') and where not ('-'), as the metres and
        // the place where that changes ("0m(0,0,0)- 58m(-4.6,0,70)+ ...").
        public string RouteText()
        {
            if (route == null || route.Count < 2) return "";
            float length = 0f;
            for (int i = 1; i < route.Count; i++) length += Vector3.Distance(route[i - 1], route[i]);
            var t = new System.Text.StringBuilder();
            int last = -1;
            for (float m = 0f; m <= length; m += 2f)
            {
                var p = At(m);
                int n = NodeNear(p, 2.5f, 1.6f);
                int has = n >= 0 && V[n] < Reached ? 1 : 0;
                if (has == last) continue;
                if (has == 1 && last == 0 && m >= 2f) Probes.Add(Probe(At(m - 2f)));
                last = has;
                t.Append(t.Length > 0 ? " " : "").Append(Mathf.RoundToInt(m)).Append("m(").Append(Mathf.RoundToInt(p.x)).Append(',')
                 .Append(Mathf.RoundToInt(p.y)).Append(',').Append(Mathf.RoundToInt(p.z)).Append(')').Append(has == 1 ? '+' : '-');
            }
            return t.ToString();
        }

        public readonly List<string> Probes = new List<string>();

        // What the map has at a place where the way stops: the nodes within 1.5 m (height, shut, rim, lip, edge, seconds) and
        // the links from them (how, to where, that node's seconds).
        string Probe(Vector3 p)
        {
            var t = new System.Text.StringBuilder();
            t.Append("at(").Append(p.x.ToString("0.#")).Append(',').Append(p.y.ToString("0.#")).Append(',').Append(p.z.ToString("0.#")).Append(')');
            // (a line along the route's way there, 2 m back to 2 m on)
            var ahead = At(Mathf.Min(RouteLength() , Along(p) + 4f)) - p;
            ahead.y = 0f;
            ahead = ahead.sqrMagnitude > 1e-4f ? ahead.normalized : Vector3.forward;
            int shown = 0;
            for (float m = -2f; m <= 2.01f && shown < 40; m += S)
                {
                    var q = p + ahead * m;
                    int ix = Ix(q.x), iz = Iz(q.z);
                    {
                    if (ix < 0 || iz < 0 || ix >= w || iz >= h) continue;
                    for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                    {
                        if (Mathf.Abs(P[n].y - p.y) > 3f) continue;
                        shown++;
                        t.Append(" n").Append(n).Append('(').Append(P[n].x.ToString("0.#")).Append(',').Append(P[n].y.ToString("0.##")).Append(',')
                         .Append(P[n].z.ToString("0.#")).Append(Shut[n] ? " shut" : "").Append(" r").Append(Rim[n]).Append(" l").Append(Lip[n])
                         .Append(" e").Append(Edge[n].ToString("0.#")).Append(" v").Append(V[n] >= Reached ? "-" : V[n].ToString("0")).Append(')');
                        if (linkFrom != null)
                            for (int l = linkFrom[n]; l >= 0; l = linkFromNext[l])
                                t.Append(" >").Append(((How)LHow[l]).ToString()).Append(':').Append(P[LB[l]].y.ToString("0.#")).Append('/')
                                 .Append(P[LB[l]].z.ToString("0.#")).Append(V[LB[l]] >= Reached ? "-" : "+").Append(LState[l] == 2 ? "x" : "");
                    }
                    }
                }
            return t.ToString();
        }

        float RouteLength()
        {
            float length = 0f;
            for (int i = 1; i < route.Count; i++) length += Vector3.Distance(route[i - 1], route[i]);
            return length;
        }

        // The metres along the route of the route's point nearest to p.
        float Along(Vector3 p)
        {
            float walked = 0f, best = float.MaxValue, at = 0f;
            for (int i = 1; i < route.Count; i++)
            {
                var a = route[i - 1];
                var ab = route[i] - a;
                float len = ab.magnitude;
                float f = len > 1e-4f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / (len * len)) : 0f;
                float d = (a + ab * f - p).sqrMagnitude;
                if (d < best) { best = d; at = walked + f * len; }
                walked += len;
            }
            return at;
        }

        // Pushing still to do (alone: the pilot does not count on help) and the walk through.
        static float GateCost(Hand x) => 1.5f + x.PushLeft() * 1.15f;

        // The gates' prices as they open (every half second; a new field when one has come down).
        void WatchHands(double now)
        {
            if (handDevices.Count == 0 || now < nextHands) return;
            nextHands = now + .5;
            foreach (var x in handDevices)
            {
                if (x.Kind != HandPush || x.Links.Count == 0) continue;
                float c = GateCost(x);
                if (Mathf.Abs(LCost[x.Links[0]] - c) < .5f) continue;
                foreach (int l in x.Links) LCost[l] = c;
                refield = true;
            }
        }
    }
}
