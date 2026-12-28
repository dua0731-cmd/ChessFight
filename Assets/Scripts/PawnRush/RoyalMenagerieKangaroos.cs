using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // ③ The pouch kangaroos (왕실 동물원, R1121; made again 12-25, the user: "캥거루 주머니 늘려주고 주머니 판정 제대로해 주머니에들어가면
    // 약간 쳐지게 디테일 넣어주고 ... 점프 뛰고 돌아서는 과정"). The drawn hop and what is judged come from one motion: its clips
    // and the numbers in KangarooTable are written by the same scripts (ArtSource/PawnRush/RoyalMenagerieModels/animals/
    // kangaroo/rm_roo_motion.py), so the judged pouch is where the drawn one is.
    public static partial class KangarooTable
    {
        // Its feet on the ground: when they come down and leave (s into its cycle), where it stands and which way it faces.
        public readonly struct Stance
        {
            public readonly float Land, Off, Yaw;
            public readonly Vector3 At;

            public Stance(float land, float off, float x, float y, float z, float yaw)
            {
                Land = land;
                Off = off;
                At = new Vector3(x, y, z);
                Yaw = yaw;
            }
        }

        // The drawn pouch at a moment, in the kangaroo's own frame (its root: x right, y up, z ahead): the middle of its floor
        // (where a rider's feet are) and its turn; how far its floor hangs under its rest; how far it may sink before it
        // touches the ground; how much further it swings with someone in it (+ down); the kangaroo's hips (across, ahead).
        public struct Pouch
        {
            public Vector3 Seat;
            public Quaternion Turn;
            public float Bob, Room, Heavy;
            public Vector2 Hips;
        }

        static float[] numbers;

        static float[] Numbers
        {
            get
            {
                if (numbers != null) return numbers;
                var raw = Convert.FromBase64String(Data);
                var all = new float[raw.Length / 2];
                for (int n = 0; n < all.Length; n++)
                {
                    int c = n % Columns;
                    all[n] = (short)(raw[2 * n] | raw[2 * n + 1] << 8) * (c >= 3 && c < 7 ? Turn : Long);
                }
                return numbers = all;
            }
        }

        // Kangaroo i's pouch `u` s into its cycle, straight between two samples as its clip is.
        public static Pouch At(int i, float u)
        {
            var d = Numbers;
            float x = Mathf.Max(0f, u) * (Samples / T.RooCycle);
            int n = (int)x;
            float f = x - n;
            int a = (i * Samples + n % Samples) * Columns, b = (i * Samples + (n + 1) % Samples) * Columns;
            float V(int c) => d[a + c] + (d[b + c] - d[a + c]) * f;
            var qa = new Quaternion(d[a + 3], d[a + 4], d[a + 5], d[a + 6]);
            var qb = new Quaternion(d[b + 3], d[b + 4], d[b + 5], d[b + 6]);
            return new Pouch
            {
                Seat = new Vector3(V(0), V(1), V(2)), Turn = Quaternion.Slerp(qa, qb, f),
                Bob = V(7), Room = V(8), Heavy = V(9), Hips = new Vector2(V(10), V(11)),
            };
        }

        // Which of its stances it is in, -1 in the air.
        public static int On(int i, float u)
        {
            var s = Stances[i];
            for (int k = 0; k < s.Length; k++) if (u >= s[k].Land && u < s[k].Off) return k;
            return -1;
        }

        // Where it is and faces: still while its feet stand, thrown between two stances (even speed across, a parabola under
        // T.RooG), turning from the one's way to the other's as it flies.
        public static Vector3 Root(int i, float u, out float yaw)
        {
            var s = Stances[i];
            int k = 0;
            while (k + 1 < s.Length && u >= s[k + 1].Land) k++;
            var from = s[k];
            yaw = from.Yaw;
            if (u < from.Off) return from.At;
            bool last = k + 1 == s.Length;
            var to = s[last ? 0 : k + 1];
            float sec = to.Land + (last ? T.RooCycle : 0f) - from.Off, t = u - from.Off, f = Mathf.Clamp01(t / sec);
            yaw += (to.Yaw + (last ? Winds[i] : 0f) - from.Yaw) * T.Ease(f);
            var p = Vector3.Lerp(from.At, to.At, f);
            p.y = from.At.y + (to.At.y - from.At.y + .5f * T.RooG * sec * sec) / sec * t - .5f * T.RooG * t * t;
            return p;
        }
    }

    // The drawn pouch's shape at rest in numbers (rm_pouch_shape.py), from the middle of its floor: x across, y up, z ahead.
    // Its plan is an ellipse squared off a little, its lining a bowl, its rim a roll that is lowest ahead.
    public static class KangarooPouchShape
    {
        public const float HalfX = .70f, Front = .54f, Back = .46f, Middle = -.02f, Lining = .93f, RimR = .075f;
        public const float RimFront = .42f, RimSide = .61f, RimBack = .92f;
        public const float In = .27f;                          // feet this high over the floor are below the front lip as it is held open
        const float Power = 2.5f;
        const int Round = 14;                                  // pieces round
        // The lining as its skin has it: how far out (against the rim) at these parts of the way up from the floor.
        static readonly float[] Levels = { .05f, .2f, .45f }, Plan = { .49f, .69f, .875f };
        // Outside, the wall goes straight down from the rim to the ground: a pawn is wide at its feet, and with them in under the
        // rim it could not jump in. (Upright beside a pouch tilted 8 degrees: its foot this much further ahead.)
        const float Apron = 1.11f, ApronDown = -.19f, ApronLean = .07f;
        const float Skirt = .11f;                              // the wall goes on this far down inside the sack's skin (m), so that no gap opens as the floor sags

        // How far out a point is against the rim's middle line (1: on it), over the plan.
        public static float Out(Vector3 p)
        {
            float z = p.z - Middle, b = z > 0f ? Front : Back;
            return Mathf.Pow(Mathf.Pow(Mathf.Abs(p.x) / HalfX, Power) + Mathf.Pow(Mathf.Abs(z) / b, Power), 1f / Power);
        }

        // The rim's height at `phi` (radians from straight ahead).
        public static float Rim(float phi)
        {
            float a = Mathf.Abs(Mathf.DeltaAngle(0f, phi * Mathf.Rad2Deg));
            return a <= 90f ? RimFront + (RimSide - RimFront) * T.Ease((a - 15f) / 75f) : RimSide + (RimBack - RimSide) * T.Ease((a - 90f) / 70f);
        }

        static Vector3 On(float phi, float k, float y)
        {
            float c = Mathf.Cos(phi), s = Mathf.Sin(phi), b = c > 0f ? Front : Back;
            float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(s) / HalfX, Power) + Mathf.Pow(Mathf.Abs(c) / b, Power), -1f / Power) * k;
            return new Vector3(r * s, y, r * c + Middle);
        }

        // Its mouth held open while it waits, which is when it is judged (rm_roo_motion.py's GAPE: the lip let down 20 degrees, the
        // sides 8): where a point of the resting pouch then is. `h` is how far up to the rim it is.
        static Vector3 Opened(Vector3 p, float phi, float h)
        {
            float a = Mathf.Abs(Mathf.DeltaAngle(0f, phi * Mathf.Rad2Deg)), f = T.Ease((h - .2f) / .75f);
            float ahead = 1f - T.Ease((a - 20f) / 55f), side = T.Ease((a - 20f) / 60f) * (1f - T.Ease((a - 105f) / 55f));
            return p + new Vector3(.07f * f * f * side * Mathf.Sign(Mathf.Sin(phi)), -f * (.15f * ahead + .045f * side), .105f * f * f * ahead);
        }

        // The rim's middle line as it is held open.
        public static Vector3 RimAt(float phi) => Opened(On(phi, 1f, Rim(phi)), phi, 1f);

        // The rim holds no foot: whoever gets onto it slips in (or off).
        static PhysicsMaterial slick;
        public static PhysicsMaterial Slick => slick != null ? slick : slick = new PhysicsMaterial("Kangaroo's pouch rim")
        {
            dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum
        };

        static Mesh[] floor, rim;

        // The judged pouch in convex pieces, the same for all three: what its floor carries down as it sags, and the wall up
        // to its rim.
        public static Mesh[] FloorParts => floor != null && floor[0] != null ? floor : floor = Build(false);
        public static Mesh[] RimParts => rim != null && rim[0] != null ? rim : rim = Build(true);

        static Mesh[] Build(bool wall)
        {
            var parts = new List<Mesh>();
            var p = new List<Vector3>();
            float Phi(int n) => 2f * Mathf.PI * n / Round;
            if (!wall)
            {
                for (int n = 0; n < Round; n++)
                {
                    float phi = Phi(n), y = Levels[0] * Rim(phi) * .5f;
                    p.Add(On(phi, Plan[0], y));
                    p.Add(On(phi, Plan[0], y - .07f));
                }
                parts.Add(Hull(p, "RM kangaroo's pouch floor"));
                for (int l = 0; l + 1 < Levels.Length; l++)
                    for (int n = 0; n < Round; n++)
                    {
                        p.Clear();
                        for (int e = 0; e < 2; e++)
                        {
                            float phi = Phi(n + e), r = Rim(phi), y0 = Levels[l] * r * (l == 0 ? .5f : 1f), y1 = Levels[l + 1] * r;
                            float k0 = Plan[l], k1 = Plan[l + 1];
                            p.Add(Opened(On(phi, k0, y0), phi, Levels[l]));
                            p.Add(Opened(On(phi, k1, y1), phi, Levels[l + 1]));
                            p.Add(Opened(On(phi, k1 + .13f, y1), phi, Levels[l + 1]));
                            p.Add(Opened(On(phi, k0 + .06f, y0 - .07f), phi, Levels[l]));
                        }
                        parts.Add(Hull(p, "RM kangaroo's pouch bowl"));
                    }
                return parts.ToArray();
            }
            float up = Levels[Levels.Length - 1];
            for (int n = 0; n < Round; n++)
            {
                p.Clear();
                for (int e = 0; e < 2; e++)
                {
                    float phi = Phi(n + e), r = Rim(phi);
                    void At(float k, float y, float h) => p.Add(Opened(On(phi, k, y), phi, h));
                    At(Plan[Plan.Length - 1], up * r, up);
                    At(.895f, r, 1f);
                    At(.95f, r + RimR * .75f, 1f);
                    At(1.05f, r + RimR * .75f, 1f);
                    At(Apron, r, 1f);
                    At(1.02f, up * r, up);
                    At(.845f, up * r - Skirt, up - Skirt / r);
                    At(.815f, up * r - Skirt, up - Skirt / r);
                    if (Mathf.Abs(Mathf.DeltaAngle(0f, phi * Mathf.Rad2Deg)) > 105f) continue;
                    Vector3 foot = Opened(On(phi, Apron, r), phi, 1f);
                    p.Add(new Vector3(foot.x, ApronDown, foot.z + ApronLean * Mathf.Max(0f, Mathf.Cos(phi))));
                }
                parts.Add(Hull(p, "RM kangaroo's pouch wall"));
            }
            return parts.ToArray();
        }

        static Mesh Hull(List<Vector3> p, string name)
        {
            var tris = new int[(p.Count - 2) * 3];
            for (int n = 0; n + 2 < p.Count; n++) { tris[3 * n] = n; tris[3 * n + 1] = n + 1; tris[3 * n + 2] = n + 2; }
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(p);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    // A kangaroo at the ha-ha. It waits at home with its pouch open; the first one inside it is its rider: the pouch sinks under
    // them, bobs and settles, and whoever drops in after them is bounced off. When the pouch shuts (T.RooShut) the rider is
    // carried in it (IMachineCarry, on the PC that simulates them): up to the ha-ha's edge, over it, down on the north-east
    // tier, and out over the lip as it tips - one roll, onto their feet. Its body can be bumped into while it sits, its hips
    // wherever it stands, nothing of it while it flies.
    //
    // Who rides cannot be told from the clock, so each PC takes the pawn it sees in the pouch, writes down when they got in and
    // out, and works the sag out from that.
    public sealed class PouchKangaroo : RampartMover
    {
        // The seat: hips over the pouch's floor, the body's middle over the hips (m).
        public const float HipsUp = .27f, MiddleUp = .20f;
        // While it is carried its legs hang out straight and swing after it: held this much up off the floor, and ahead so that
        // its head clears the kangaroo's chest (m).
        const float RideUp = .06f, RideAhead = .05f, PushUp = .06f, PushT = .17f;
        const float LiftT = .07f;        // whoever is lower than they belong as they are taken is up again in this (s)
        const float TakeT = .1f;         // the rider is taken this long before the pouch shuts (s)
        const float OutT = .7f;          // whoever is shoved out from under it is let through it this long (s)
        const float SettleT = .25f;      // whoever is at its floor this soon after it lands was standing there (s)
        // The sag: how far a rider's weight sinks the pouch's floor (m), its spring (rad/s, damping) and how much of it the
        // whole kangaroo goes down with (its legs give; the rest is the sack's own).
        public const float SagMost = .12f, SagW = 10f, SagZ = .30f, HipsShare = .35f;
        // Someone bounced off it: how far it jumps (m), how fast (rad/s) and how soon that dies (1/s).
        const float BumpA = .055f, BumpW = 15f, BumpZ = 5f;
        // Brought from where they stand onto the seat's course over AlignT s; out of it (gone by a skill, a checkpoint) once
        // LostR m off; its colliders let them through FreeT s more after it lets go.
        const float AlignT = .35f, FaceT = .5f, LostR = 1f, FreeT = .5f, LeaveT = .15f, DoubtT = .3f;
        const double BounceAgain = 1.0;                        // a bounced one still over the pouch is bounced again only after this

        [SerializeField] int index;
        [SerializeField] KangarooPouch pouch;
        [SerializeField] Collider[] body = new Collider[0], core = new Collider[0];

        readonly List<(double at, int more)> loads = new List<(double, int)>();
        readonly List<double> bumps = new List<double>();
        readonly Dictionary<ILaunchable, double> bouncedAt = new Dictionary<ILaunchable, double>();
        readonly List<(Collider[] parts, double until)> freed = new List<(Collider[], double)>();
        readonly List<(ILaunchable one, Collider[] parts, Collider[] set)> through = new List<(ILaunchable, Collider[], Collider[])>();

        double inAt, hungAt, pourAt, outAt;
        bool loaded, hung;
        float away, faceOff;
        IMachineCarry carry;
        Transform riderBody;
        Rigidbody hips;
        Collider[] riderParts;
        Vector3 caughtOff;

        public int Index => index;
        public double Clock => ObstacleClock.Now + phase;      // its own clock (KangarooMotion samples its clip on it)
        public ILaunchable Rider { get; private set; }
        public bool Hung => hung;                              // the rider is being carried
        public int Carried { get; private set; }               // riders it hopped off with
        public int Poured { get; private set; }                // ... put on their feet over there
        public int Lost { get; private set; }                  // ... gone from the pouch before that
        public int Bounced { get; private set; }
        public float Off { get; private set; }                 // how far the rider's hips are from where they belong (m)
        public KangarooPouch Pouch => pouch;

        public void Configure(int i, KangarooPouch itsPouch, Collider[] bodyParts, Collider[] corePart)
        {
            index = i;
            pouch = itsPouch;
            body = bodyParts;
            core = corePart;
        }

        // ---------------------------------------------------------------- where things are

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = T.Roo(index, time, out float yaw, out _) - T.RooHome(index);
            turn = Quaternion.Euler(0f, yaw, 0f);
        }

        // 0 -> 1 as a weight that got in `x` s ago sinks the sack: past it, back, settled.
        static float Sunk(float x)
        {
            if (x <= 0f) return 0f;
            float w = SagW * Mathf.Sqrt(1f - SagZ * SagZ);
            return 1f - Mathf.Exp(-SagZ * SagW * x) * (Mathf.Cos(w * x) + SagZ * SagW / w * Mathf.Sin(w * x));
        }

        // How far (m) the pouch's floor hangs lower at clock t than in its clip: the rider's weight, more as it lands and less
        // as it flies, never into the ground.
        public float SagAt(double t)
        {
            float load = 0f, more = 0f;
            foreach (var l in loads) load += l.more * Sunk((float)(t - l.at));
            foreach (double b in bumps)
            {
                float x = (float)(t - b);
                if (x > 0f && x < 1.5f) more += BumpA * Mathf.Exp(-BumpZ * x) * Mathf.Sin(BumpW * x);
            }
            if (Mathf.Abs(load) < 1e-4f && Mathf.Abs(more) < 1e-4f) return 0f;
            var p = KangarooTable.At(index, T.RooPhase(index, t));
            float want = load * (SagMost + p.Heavy) + more;
            const float Soft = .015f;
            float room = Mathf.Max(p.Room, .01f);
            return -Soft * Mathf.Log((Mathf.Exp(-want / Soft) + Mathf.Exp(-room / Soft)) / (1f + Mathf.Exp(-room / Soft)));
        }

        // The pouch's floor at clock t in the section's frame, sagged.
        public void PouchAt(double t, out Vector3 at, out Quaternion turn) => PouchAt(t, 0f, out at, out turn);

        // ... its pose `ahead` s ahead of its place: as it is drawn, the body between two physics steps and so a step late, the
        // clip on the clock.
        void PouchAt(double t, float ahead, out Vector3 at, out Quaternion turn)
        {
            Vector3 root = KangarooTable.Root(index, T.RooPhase(index, t), out float yaw);
            var p = KangarooTable.At(index, T.RooPhase(index, t + ahead));
            var q = Quaternion.Euler(0f, yaw, 0f);
            at = root + q * p.Seat + Vector3.down * SagAt(t + ahead);
            turn = q * p.Turn;
        }

        static float Herm(float s, float a, float b, float va, float vb) =>
            a * (1f + 2f * s) * (1f - s) * (1f - s) + va * s * (1f - s) * (1f - s) + b * s * s * (3f - 2f * s) + vb * s * s * (s - 1f);

        // The rider's course at clock t (rm_roo_rider.py: tried against the skin there), in the section's frame: standing on the
        // pouch's floor, upright to it, until it has tipped; then their middle on a curve out over the lip while they roll once
        // forward, onto their feet T.RooDropAhead ahead of it.
        public void Course(double t, out Vector3 at, out Vector3 facing, out float lean)
        {
            if (t <= pourAt)
            {
                Seat(t, out at, out facing, out lean);
                return;
            }
            Seat(pourAt, out Vector3 h0, out facing, out float a0);
            Seat(pourAt - 1.0 / 60.0, out _, out _, out float a1);
            float s = Mathf.Min(1.1f, (float)(t - pourAt) / T.RooRoll), sec = T.RooRoll;
            Vector3 ground = T.RooLand(index);
            Vector3 Along(Vector3 ahead, float deg) => ahead * Mathf.Sin(deg * Mathf.Deg2Rad) + Vector3.up * Mathf.Cos(deg * Mathf.Deg2Rad);
            Vector3 c0 = h0 + Along(facing, a0) * MiddleUp, c1 = ground + facing * T.RooDropAhead + Vector3.up * (HipsUp + MiddleUp + .02f);
            // (quick off the seat: any slower and the second one's rider had their head in the lip at 50 Hz, a step or two late)
            Vector3 v0 = facing * 6.2f + Vector3.up * .9f, v1 = facing * 2.6f + Vector3.down * 1.4f;
            lean = Herm(s, a0, 360f, (a0 - a1) * 60f * sec * .8f, 160f * sec);
            Vector3 c = new Vector3(Herm(s, c0.x, c1.x, v0.x * sec, v1.x * sec), Herm(s, c0.y, c1.y, v0.y * sec, v1.y * sec), Herm(s, c0.z, c1.z, v0.z * sec, v1.z * sec));
            at = c - Along(facing, lean) * MiddleUp;
        }

        void Seat(double t, out Vector3 at, out Vector3 facing, out float lean)
        {
            PouchAt(t, Time.fixedDeltaTime, out at, out Quaternion turn);
            T.Roo(index, t, out float yaw, out _);
            facing = T.Ahead(yaw);
            Vector3 up = turn * Vector3.up;
            lean = Mathf.Atan2(Vector3.Dot(up, facing), up.y) * Mathf.Rad2Deg;
            // (their legs are left behind as it pushes off: held higher just then, or their feet went through the sack's floor)
            float push = 1f - T.Ease(Mathf.Abs(T.RooPhase(index, t) - T.RooLeapAt(index) + .05f) / PushT);
            at += up * (HipsUp + RideUp + PushUp * push) + turn * Vector3.forward * RideAhead;
        }

        // Where the rider's hips are to be at clock t (world), brought there from where they stood as the pouch shut.
        Vector3 HipsFor(double t)
        {
            Course(t, out Vector3 at, out _, out _);
            float x = (float)(t - hungAt);
            Vector3 off = caughtOff * (1f - T.Ease(x / AlignT));
            if (caughtOff.y < 0f) off.y = caughtOff.y * (1f - T.Ease(x / LiftT));      // (the pouch comes up under them: not through its floor)
            return transform.parent.TransformPoint(at) + off;
        }

        // ---------------------------------------------------------------- each step

        static bool Gone(ILaunchable one) => one == null || one is UnityEngine.Object o && o == null;

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            double now = Clock;
            float u = T.RooPhase(index, now);
            Solids(now, u);
            for (int i = freed.Count - 1; i >= 0; i--)
                if (now >= freed[i].until) { Pass(freed[i].parts, All(), false); freed.RemoveAt(i); }
            Forget(now);
            if (hung) { CarryOn(now, Time.fixedDeltaTime); return; }
            bool open = u >= T.RooOpen && u < T.RooShut;
            // (a PC that only draws them takes whoever it sees riding, had it not seen them get in)
            if (open || Rider != null || !ObstacleClock.Authority && u >= T.RooShut && u < T.RooPourAt(index)) Watch(now, open);
            // (taken up just before it springs up from its crouch, while the pouch is still open to others)
            if (Rider != null && u >= T.RooShut - TakeT) Hang(now, Time.fixedDeltaTime);
        }

        void Forget(double now)
        {
            while (loads.Count >= 2 && now - loads[1].at > 4.0) loads.RemoveRange(0, 2);   // (one in and the same one out)
            while (bumps.Count > 0 && now - bumps[0] > 2.0) bumps.RemoveAt(0);
            if (loads.Count > 0 && loads[loads.Count - 1].at > now + 1.0) { loads.Clear(); bumps.Clear(); }   // the clock was set back
            if (bouncedAt.Count > 32) bouncedAt.Clear();
        }

        // Someone's feet in the pouch: how far out over its plan (1: on the rim's middle line) and how high over its floor.
        void In(ILaunchable one, Vector3 at, Quaternion inverse, out float outBy, out float up)
        {
            Vector3 p = inverse * (transform.parent.InverseTransformPoint(one.LaunchFrom) - at);
            outBy = KangarooPouchShape.Out(p);
            up = p.y;
        }

        // Who is in the pouch: the first one in keeps it as long as they stay, whoever drops in on them is bounced back the way
        // they came (T.RooBouncePush; once a second while they stay over it).
        void Watch(double now, bool open)
        {
            PouchAt(now, out Vector3 at, out Quaternion turn);
            var inverse = Quaternion.Inverse(turn);
            var world = transform.parent;
            if (Rider != null)
            {
                bool stays = false;
                if (!Gone(Rider))
                {
                    In(Rider, at, inverse, out float k, out float y);
                    stays = k < 1.05f && y > -.25f && y < .95f;
                    if (stays && !loaded && (y < .2f || now - inAt > .3)) Load(1, now);
                }
                away = stays ? 0f : away + Time.fixedDeltaTime;
                if (away > LeaveT) Leave(now);
            }
            ILaunchable first = null;
            float least = KangarooPouchShape.Lining;
            bool settling = T.RooPhase(index, now) < T.RooOpen + SettleT;
            foreach (var one in MenagerieReach.Launchables(world.TransformPoint(at + turn * new Vector3(0f, .6f, 0f)), new Vector3(.8f, 1f, .7f), world.rotation * turn))
            {
                if (ReferenceEquals(one, Rider) || Gone(one)) continue;
                In(one, at, inverse, out float k, out float y);
                if (k >= KangarooPouchShape.Lining || y < -.5f || y > 1.3f) continue;
                if (y < -.06f || settling && y < .15f)
                {
                    // Feet under its floor, or no higher as it lands: not in it, but standing where it comes down. Shoved out ahead of it.
                    if (open) Bounce(one, now, true);
                    continue;
                }
                if (Rider == null)
                {
                    if (bouncedAt.TryGetValue(one, out double shoved) && now >= shoved && now - shoved < BounceAgain) continue;   // on their way out
                    if (y < KangarooPouchShape.In && k < least) { least = k; first = one; }
                }
                else if (open) Bounce(one, now);
            }
            if (first == null) return;
            Rider = first;
            inAt = now;
            loaded = false;
            away = 0f;
        }

        // `under`: their feet are below its floor, with its walls round them: let through it on their way out.
        void Bounce(ILaunchable one, double now, bool under = false)
        {
            if (bouncedAt.TryGetValue(one, out double at) && now >= at && now - at < BounceAgain) return;
            bouncedAt[one] = now;
            bumps.Add(now);
            Bounced++;
            if (!ObstacleClock.Authority) return;
            CourseHitSound.Hit(one as Component, RoyalMenagerieSound.HitPouch, one.LaunchFrom, 1f);   // 12-28: heard on every PC
            if (under)
            {
                var parts = PartsOf(one);
                for (int i = through.Count - 1; i >= 0; i--) if (ReferenceEquals(through[i].one, one)) through.RemoveAt(i);
                Pass(parts, All(), true);
                if (parts != null) freed.Add((parts, now + OutT));
            }
            MenagerieReach.HitsOf(one)?.ApplyHit(transform.TransformDirection(new Vector3(0f, 1.5f, T.RooBouncePush)), T.RooBounceKnock, 0f, true);
        }

        void Load(int more, double now)
        {
            loads.Add((now, more));
            loaded = more > 0;
        }

        // Out of the pouch: walked out, poured out, gone.
        void Leave(double now)
        {
            if (loaded) Load(-1, now);
            if (riderParts != null) freed.Add((riderParts, now + FreeT));
            Rider = null;
            hung = false;
            carry = null;
            riderBody = null;
            hips = null;
            riderParts = null;
            away = 0f;
        }

        // ---------------------------------------------------------------- the ride

        Vector3 HipsAt() => hips != null ? hips.position : riderBody != null ? riderBody.position : Rider.LaunchFrom + Vector3.up * .256f;

        void Hang(double now, float dt)
        {
            double start = now - T.RooPhase(index, now);
            hungAt = now;
            Off = 0f;
            pourAt = start + T.RooPourAt(index);
            outAt = pourAt + T.RooRoll;
            caughtOff = Vector3.zero;
            hung = true;
            if (!loaded) Load(1, now);
            Carried++;
            if (!ObstacleClock.Authority) return;
            var c = Rider as Component;
            carry = c != null ? c.GetComponentInParent<IMachineCarry>() : null;
            if (carry == null) { Lose(now); return; }
            var driver = c.GetComponentInParent<ICharacterDriver>();
            riderBody = driver != null && !(driver is UnityEngine.Object d && d == null) ? driver.FollowTarget : null;
            hips = riderBody != null ? riderBody.GetComponent<Rigidbody>() : null;
            riderParts = (driver is Component whole && whole != null ? whole : c).GetComponentsInChildren<Collider>();
            Pass(riderParts, All(), true);
            Course(now, out _, out Vector3 facing, out _);
            Vector3 toward = transform.parent.TransformDirection(facing), face = riderBody != null ? riderBody.forward : toward;
            face.y = 0f;
            faceOff = face.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(toward, face, Vector3.up) : 0f;
            Vector3 speed = hips != null ? hips.linearVelocity : Vector3.zero;
            caughtOff = Vector3.ClampMagnitude(HipsAt() + speed * dt - HipsFor(now), .6f);
            CarryOn(now, dt);
        }

        // Each step of the ride. What is asked for here moves them in the next physics step; their body is turned onto what it
        // is asked over about three steps, so the turn is asked for that much sooner (as the crab's, BeachCrab.CarryOn).
        void CarryOn(double now, float dt)
        {
            if (Gone(Rider)) { Lose(now); return; }
            if (now >= pourAt && loaded) Load(-1, pourAt);
            if (!ObstacleClock.Authority)
            {
                Course(now, out Vector3 at, out _, out _);
                away = (Rider.LaunchFrom + Vector3.up * .256f - transform.parent.TransformPoint(at)).sqrMagnitude > 1.44f ? away + dt : 0f;
                if (now >= outAt) { Poured++; Leave(now); }
                else if (away > DoubtT || now < hungAt - .5) Lose(now);
                return;
            }
            if (carry == null || carry is UnityEngine.Object co && co == null || now < hungAt - .5) { Lose(now); return; }
            // Where the kangaroo itself is at the end of this step (Obstacle moves it to `now`): asked for a step sooner the rider
            // was drawn a whole step ahead of it, 0.18 m into the sack at 9 m/s and 50 Hz.
            Vector3 a = HipsFor(now), b = HipsFor(now + dt), v = (b - a) / Mathf.Max(1e-4f, dt);
            if (now >= outAt)
            {
                Vector3 on = v;
                on.y = Mathf.Max(on.y, -.6f);
                carry.Drop(on);
                Poured++;
                Leave(now);
                return;
            }
            Off = (HipsAt() - HipsFor(now - dt)).magnitude;
            if (Off > LostR) { Lose(now); return; }
            Course(now + 3.0 * dt, out _, out Vector3 facing, out float lean);
            facing = Quaternion.AngleAxis(faceOff * (1f - T.Ease((float)(now - hungAt) / FaceT)), Vector3.up) * transform.parent.TransformDirection(facing);
            if (!carry.Carry(a, v, facing, lean)) Lose(now);
        }

        // Let go of somewhere on the way. One who is suddenly somewhere else (a skill, a checkpoint) is let go of standing still:
        // their body still has a step of flight toward the pouch in it, which would throw them after it.
        void Lose(double now)
        {
            Lost++;
            if (ObstacleClock.Authority && carry != null && !(carry is UnityEngine.Object c && c == null) && !Gone(Rider))
                carry.Drop(Off > LostR || hips == null ? Vector3.zero : hips.linearVelocity);
            Leave(now);
        }

        void OnDisable()
        {
            if (Rider != null) Leave(Clock);
            foreach (var f in freed) Pass(f.parts, All(), false);
            foreach (var t in through) Pass(t.parts, t.set, false);
            freed.Clear();
            through.Clear();
            loads.Clear();
            bumps.Clear();
            bouncedAt.Clear();
        }

        // ---------------------------------------------------------------- what can be bumped into

        Collider[] all;

        Collider[] All()
        {
            if (all != null) return all;
            var list = new List<Collider>(body);
            list.AddRange(core);
            if (pouch != null) list.AddRange(pouch.Parts);
            return all = list.ToArray();
        }

        void Solids(double now, float u)
        {
            int on = KangarooTable.On(index, u);
            var s = on >= 0 ? KangarooTable.Stances[index][on] : default;
            bool stands = on >= 0 && u >= s.Land + .04f, sits = stands && on == 1;
            if (pouch != null) Solid(pouch.Parts, u >= T.RooOpen && u < T.RooShut, now);
            Solid(body, sits, now);
            if (core.Length > 0 && core[0] != null)
            {
                var hipsAt = KangarooTable.At(index, u).Hips;
                core[0].transform.localPosition = new Vector3(hipsAt.x, 0f, hipsAt.y);
                Solid(core, stands && !sits, now);
            }
            for (int i = through.Count - 1; i >= 0; i--)
            {
                var t = through[i];
                bool clear = Gone(t.one) || t.set.Length == 0 || t.set[0] == null || !t.set[0].enabled || !Touches(t.one, t.set);
                if (!clear) continue;
                Pass(t.parts, t.set, false);
                through.RemoveAt(i);
            }
        }

        // Its colliders come and go whole. Whoever stands where they come on is let through them until they are clear: nobody is
        // crushed or shot out by a kangaroo that lands on them. (Unity forgets what ignores what as a collider goes off.)
        void Solid(Collider[] set, bool on, double now)
        {
            if (set.Length == 0 || set[0] == null || set[0].enabled == on) return;
            foreach (var c in set) if (c != null) c.enabled = on;
            if (!on || !ObstacleClock.Authority) return;
            if (riderParts != null) Pass(riderParts, set, true);
            foreach (var f in freed) if (now < f.until) Pass(f.parts, set, true);
            foreach (var one in MenagerieReach.Launchables(transform.position + Vector3.up * 1.2f, new Vector3(2f, 1.8f, 4.8f), transform.rotation))
            {
                if (Gone(one) || !Touches(one, set)) continue;
                var parts = PartsOf(one);
                if (parts == null) continue;
                Pass(parts, set, true);
                through.Add((one, parts, set));
            }
        }

        static Collider[] PartsOf(ILaunchable one)
        {
            var c = one as Component;
            var driver = c != null ? c.GetComponentInParent<ICharacterDriver>() : null;
            return (driver is Component whole && whole != null ? whole : c)?.GetComponentsInChildren<Collider>();
        }

        // A pawn's hips or chest within its own thickness of any of them.
        static bool Touches(ILaunchable one, Collider[] set)
        {
            Vector3 low = one.LaunchFrom + Vector3.up * .27f, high = low + Vector3.up * .45f;
            foreach (var c in set)
                if (c != null && c.enabled && ((c.ClosestPoint(low) - low).sqrMagnitude < .0576f || (c.ClosestPoint(high) - high).sqrMagnitude < .0576f)) return true;
            return false;
        }

        static void Pass(Collider[] parts, Collider[] others, bool through)
        {
            if (parts == null || others == null) return;
            foreach (var a in parts)
                if (a != null)
                    foreach (var b in others)
                        if (b != null && a != b) Physics.IgnoreCollision(a, b, through);
        }
    }

    // The judged pouch: a body of its own that goes with the drawn one (its kangaroo's place, turn, tilt, bob and sag). Its floor
    // and bowl sink by the whole sag, the wall up to the rim only with the hips.
    public sealed class KangarooPouch : RampartMover
    {
        [SerializeField] PouchKangaroo roo;
        [SerializeField] Transform rim;
        [SerializeField] Collider[] parts = new Collider[0];

        public Collider[] Parts => parts;
        public PouchKangaroo Roo => roo;

        public void Configure(PouchKangaroo k, Transform wall, Collider[] pieces)
        {
            roo = k;
            rim = wall;
            parts = pieces;
            foreach (var c in pieces) if (c != null && c.transform == wall) c.sharedMaterial = KangarooPouchShape.Slick;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            roo.PouchAt(time, out Vector3 at, out turn);
            offset = at - T.RooHome(roo.Index);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            float sag = roo.SagAt(ObstacleClock.Now + phase);
            Vector3 to = transform.InverseTransformDirection(Vector3.up) * (sag * (1f - PouchKangaroo.HipsShare));
            if ((rim.localPosition - to).sqrMagnitude > 1e-8f) rim.localPosition = to;
        }
    }
}
