using System;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using GB = ChessFight.PawnRush.RoyalWaterGardenBuilder;

namespace ChessFight.BotPlay
{
    // The Royal Water Garden's eight floating drums (beat 3 on the prepared ways, R1152). Since R1173 a drum leans in earnest: with
    // the swell, towards whoever is on it, and over to the side one comes down on. The pieces were run over drums that lay flat, and
    // their dives in mid-air no longer fit: bots fell in three to six times each (12-27). How a drum leans and rocks can be seen;
    // where its rim will be by the time one gets there is its own spring run on (GardenDrumRules), with everybody on it where they
    // stand and this body where it runs.
    public sealed class DrumStones : Stones
    {
        const int N = GB.PlatformCount, Side = 3, Steps = 45;
        const float R = GB.PlatformDiameter * .5f, West = -25.2f, WestY = 1.8f, East = 25.2f, EastY = 3.8f;
        const float LaneApart = 1.3f, Back = 1.3f, Step = .05f;
        const float Lag = .14f, More = 1.24f, LagX = .12f, MoreX = 1.1f;      // the swell as the spring follows it

        readonly GardenDrumDip[] drums;
        readonly Vector3 origin;
        readonly GardenDrumRules.Rock[] rock = new GardenDrumRules.Rock[N];
        readonly Vector2[] load = new Vector2[N];     // of all who are on it (1: one at its very edge)
        readonly float[] rests = new float[N];        // m: where it lies still (the easy way calms the water); NaN: it bobs
        readonly float[] still = new float[N];        // s that it must be seen where the bob has it before it is thought to bob
        readonly Vector2[] leanOn = new Vector2[Steps + 1], leanTo = new Vector2[Steps + 1];
        double looked = double.NegativeInfinity, foreseen = double.NegativeInfinity;
        int onNow = -1, toNow = -1;

        public DrumStones(GardenDrumDip[] drums, Vector3 origin) : base(12f)
        {
            this.drums = drums;
            this.origin = origin;
            for (int k = 0; k < N; k++) rests[k] = float.NaN;
        }

        public override string Name => "흔들리는 북 건너기";
        public override int Count => N;
        public override int Lanes => Side;
        public override int All => N + Side + 1;
        protected override float Reach => 7.8f;
        protected override float Fall => 20f;
        public override float Inside => .4f;
        protected override float Rests => .35f;
        protected override int Lead => 5;
        // (its run on a leaning top never goes quite as reckoned: with the others' measures two runs in three were called off)
        protected override float Underway => 1.5f;
        protected override float RunMore => 1f;
        public override int Room => 3;
        public override float Shared => .6f;
        protected override float Sinks => .28f;
        protected override bool Leans => true;
        // Of 900 leaps with that taken off or put on, one in fifty fell short up to .7 m, a tenth at .8 to .9, a third at 1.1, two in
        // three at 1.3; and whoever falls goes back to the first.
        protected override float Lifts(float rises) => Mathf.Clamp(.3f * rises - .07f, -.8f, .4f);
        protected override float Climbs => 1.1f;
        protected override float Dares(int k, float up) => up < .65f ? 0f : (up < .95f ? (up - .65f) * .5f : .15f + (up - .95f) * 2f) * (k < N ? 8f + 2.4f * k : 4f);
        protected override float Girth => R + .3f;
        protected override bool Forth => true;

        static float LaneZ(int k) => GB.PlatformTop(0).z + (k - N - (Side - 1) * .5f) * LaneApart;
        static double Bob(int k, double t) => GB.PlatformBob * Math.Sin((t / GB.PlatformPeriod - k / 8.0) % 1.0 * Math.PI * 2.0);

        // ------------------------------------------------------------------ how they lean

        // Once a frame: how each of them leans and rocks now, and who is on it.
        protected override void Look(double t)
        {
            float dt = (float)(t - looked);
            for (int k = 0; k < N; k++)
            {
                load[k] = default;
                var body = drums[k] == null ? null : drums[k].transform;
                if (body == null) continue;
                var up = body.up;
                float flat = Mathf.Sqrt(up.x * up.x + up.z * up.z), deg = Mathf.Atan2(flat, up.y) * Mathf.Rad2Deg;
                double x = flat < 1e-4f ? 0 : up.x / flat * deg, z = flat < 1e-4f ? 0 : up.z / flat * deg;
                if (dt > .005f && dt < .3f)
                {
                    float take = Mathf.Min(1f, dt / .05f);
                    rock[k].SpeedX += ((x - rock[k].X) / dt - rock[k].SpeedX) * take;
                    rock[k].SpeedZ += ((z - rock[k].Z) / dt - rock[k].SpeedZ) * take;
                }
                else rock[k].SpeedX = rock[k].SpeedZ = 0;
                rock[k].X = x;
                rock[k].Z = z;
                float y = body.position.y - origin.y, off = Mathf.Abs(y - GB.PlatformTop(k).y - (float)Bob(k, t));
                still[k] = off > .15f ? 2f : off > .05f ? still[k] : Mathf.Max(0f, still[k] - dt);
                rests[k] = still[k] > 0f ? y : float.NaN;
            }
            looked = t;
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o.Hips == null) continue;
                var p = o.Hips.position - origin;
                int k = Mathf.RoundToInt((p.x + 21f) / 6f);
                if (k < 0 || k >= N) continue;
                var off = Off(k, p);
                if (off.sqrMagnitude > 1.15f || p.y < GB.PlatformTop(k).y - .5f || p.y > GB.PlatformTop(k).y + 2.1f) continue;
                load[k] += Vector2.ClampMagnitude(off, 1f);
            }
        }

        static Vector2 Off(int k, Vector3 p)
        {
            var c = GB.PlatformTop(k);
            return new Vector2(p.x - c.x, p.z - c.z) / R;
        }

        // The two seconds ahead of the one it stands on, with its run on it, and of the one it is going to.
        protected override void Foresee(int on, int to, Vector3 p, Vector3 own, double t)
        {
            onNow = on < N ? on : -1;
            toNow = to < N ? to : -1;
            foreseen = t;
            if (onNow >= 0)
            {
                var d = (to < N ? GB.PlatformTop(to) : At(to, t)) - p;
                d.y = 0f;
                Rocks(leanOn, on, true, p, own, d.normalized, t);
            }
            if (toNow >= 0) Rocks(leanTo, to, false, default, default, default, t);
        }

        void Rocks(Vector2[] into, int k, bool runs, Vector3 p, Vector3 v, Vector3 way, double t)
        {
            var r = rock[k];
            var rest = load[k];
            if (runs) rest -= Vector2.ClampMagnitude(Off(k, p), 1f);
            into[0] = new Vector2((float)r.X, (float)r.Z);
            bool calm = !float.IsNaN(rests[k]);
            for (int i = 1; i <= Steps; i++)
            {
                var on = rest;
                if (runs)
                {
                    v = Vector3.ClampMagnitude(v + way * (Run * Step), Top);
                    p += v * Step;
                    var off = Off(k, p);
                    if (off.sqrMagnitude < 1.1f) on += Vector2.ClampMagnitude(off, 1f);
                }
                GardenDrumRules.Step(ref r, k, t + i * Step, on.x, on.y, calm, Step);
                into[i] = new Vector2((float)r.X, (float)r.Z);
            }
        }

        // Degrees that its east and its north side are down then.
        Vector2 Lean(int k, double t)
        {
            float s = (float)(t - foreseen);
            if (s < 0f && s > -.15f) return new Vector2((float)(rock[k].X + rock[k].SpeedX * s), (float)(rock[k].Z + rock[k].SpeedZ * s));
            if (s >= 0f && s < Steps * Step && (k == onNow || k == toNow))
            {
                var a = k == onNow ? leanOn : leanTo;
                int i = (int)(s / Step);
                return Vector2.Lerp(a[i], a[i + 1], s / Step - i);
            }
            if (!float.IsNaN(rests[k]) || Math.Abs(t - looked) < .12) return new Vector2((float)rock[k].X, (float)rock[k].Z);
            GardenDrumRules.Swell(k, t - Lag, out _, out double z);
            GardenDrumRules.Swell(k, t - LagX, out double x, out _);
            return new Vector2((float)x * MoreX, (float)z * More);
        }

        float TopAt(int k, float y, Vector3 p, double t)
        {
            var c = GB.PlatformTop(k);
            var l = Lean(k, t) * Mathf.Deg2Rad;
            return y - (p.x - c.x) * Mathf.Tan(l.x) - (p.z - c.z) * Mathf.Tan(l.y);
        }

        protected override float Floor(int k, Vector3 p, double t) => k < N ? TopAt(k, Where(k, t).y, p, t) : p.y;

        public override Vector3 Carried(int k, Vector3 p, double t) => Slips(k, t);

        public override Vector3 Slips(int k, double t)
        {
            if (k >= N) return default;
            var l = Lean(k, t);
            GardenDrumRules.Slide(new GardenDrumRules.Rock { X = l.x, Z = l.y }, out double x, out double z);
            return new Vector3((float)x, 0f, (float)z);
        }

        // ------------------------------------------------------------------ where they are

        public override Vector3 At(int k, double t)
        {
            if (Sets(k)) return new Vector3(West, WestY, LaneZ(k));
            if (Over(k)) return new Vector3(East, EastY, GB.PlatformTop(N - 1).z);
            var p = GB.PlatformTop(k);
            p.y = float.IsNaN(rests[k]) ? p.y + (float)Bob(k, t) : rests[k];
            return p;
        }

        public override Vector3 Nearest(int k, Vector3 to, double t, float inside)
        {
            if (Sets(k)) return new Vector3(Mathf.Clamp(to.x, -34f, West - inside), WestY, Mathf.Clamp(to.z, LaneZ(k) - .65f, LaneZ(k) + .65f));
            // (off the last drum where it comes nearest to the bank, not where one happens to stand on it)
            if (Over(k)) return new Vector3(Mathf.Clamp(to.x, East + inside, 34f), EastY, Mathf.Clamp(to.z, GB.PlatformTop(N - 1).z - 1.3f, GB.PlatformTop(N - 1).z + 1.3f));
            var c = Where(k, t);
            var d = new Vector3(to.x - c.x, 0f, to.z - c.z);
            float m = Mathf.Sqrt(d.x * d.x + d.z * d.z), most = R - inside;
            if (m > most) d *= most / m;
            var p = new Vector3(c.x + d.x, 0f, c.z + d.z);
            p.y = TopAt(k, c.y, p, t);
            return p;
        }

        public override bool On(int k, Vector3 p, double t)
        {
            var off = Off(k, p);
            if (off.sqrMagnitude > 1.1f) return false;
            float over = p.y - TopAt(k, Where(k, t).y, p, t);
            return over > -.5f && over < .45f;
        }

        protected override float Yet(int k, Vector3 at) => (Sets(k) ? N + 1 : N - k) * 2f;

        public override bool Near(Vector3 p) => p.x > -29.5f && p.x < 26f && p.z > -1.5f && p.z < 10.5f && p.y > .3f && p.y < 7f;
        public override int Places => 12;
        public override Vector3 Ahead => Vector3.right;
        public override Vector3 Place(int i) => new Vector3(West - Back - 1.2f * (i / Side), WestY, LaneZ(LaneOf(i)));
        public override bool Before(Vector3 p) => Mathf.Abs(p.y - WestY) < .6f && p.x > -29.5f && p.x < West + .15f && p.z > -.9f && p.z < 7.9f;
    }
}
