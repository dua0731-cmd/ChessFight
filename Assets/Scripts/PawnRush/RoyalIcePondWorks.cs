using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalIcePondTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalIcePondDressing
    {
        // R1120 12-22 "나머지 연출 진행해줘": the smaller works, after the models
        static readonly Action<RoyalIcePondDressing> SmallWorks = d => RoyalIcePondWorks.Make(d.Frame);
    }

    // The royal ice pond's smaller works (R1120 12-22, the user: "나머지 연출 진행해줘"), pictures only:
    //  ⑤ the glazed bridge - a wave down the deck that freezes behind (IP_GlazeSheet.shader: ice where RoyalIcePondTimes.Glazed
    //    is slippery, sand where it is not), the bank of sand that heaves the ice up in plates and buries it
    //    (IP_GlazePlates.shader), the slush out of the sprinkler's mouth on the right and the sand off the hopper's disc on the
    //    left (IP_GlazePour.shader, 12-25);
    //  ③ snow off the windmill's sails and the skating carousel's arms;
    //  ① ② ④ ice shaved up by whoever slides fast over the ice or the sled run, a burst where one lands;
    //    snow smoke creeping over the ice band;
    //  ⑦ the three flags as cloth (IP_Cloth.shader).
    // What a machine does comes from the obstacle clock; the grains are each PC's own (nothing is sent, nothing pushes a pawn).
    [DisallowMultipleComponent]
    public sealed class RoyalIcePondWorks : MonoBehaviour
    {
        public const int Count = 8192;
        const int Stride = 64;
        const float Near = 48f;
        const string Folder = "RoyalIcePond/Fx/";
        public static float Amount = 1f;
        public static bool On = true;
        public static bool RunUnseen;                 // the checks: the camera's distance does not matter
        public static Transform CheckEye;             // the checks: their camera

        enum Kind { Drop, Mist, Sand, Snow, Powder, Ice, Dust }

        struct Bit { public Vector3 p; public float age; public Vector3 v; public float life, size, seed, kind, rest; public Vector4 ground; }

        ComputeShader cs;
        ComputeBuffer bits;
        Material dots, glaze, plates;
        Material pour;
        MeshRenderer platesDrawn, pourDrawn;
        readonly List<Object> made = new List<Object>();
        readonly List<Material> cloths = new List<Material>();
        MeshRenderer grains;
        int kernel, next;
        readonly Bit[] fresh = new Bit[1024];
        int waiting;
        float lastDies;
        System.Random rng = new System.Random(7);
        readonly float[] owed = new float[24];

        GlazeBridge bridge;
        SkateCarousel carousel;
        Transform sails;
        RoyalIcePondChuteSnow chuteSnow;
        double clockWas = double.NaN;

        public int Flags => cloths.Count;
        public int Born { get; private set; }
        public int Shaved { get; private set; }
        public int Landings { get; private set; }
        public bool GlazeDrawn => glaze != null;
        public bool PourMade => pour != null;
        public bool PourDrawn => pourDrawn != null && pourDrawn.enabled;

        public static RoyalIcePondWorks Make(Transform frame)
        {
            if (!On || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var go = new GameObject("IP smaller works");
            go.transform.SetParent(frame, false);
            var w = go.AddComponent<RoyalIcePondWorks>();
            w.Init(frame);
            return w;
        }

        void Init(Transform frame)
        {
            bridge = frame.GetComponentInChildren<GlazeBridge>(true);
            carousel = frame.GetComponentInChildren<SkateCarousel>(true);
            foreach (var t in frame.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "IP windmill sails") sails = t;
            }
            Cloths(frame);
            Glaze();
            var compute = Resources.Load<ComputeShader>(Folder + "IP_Works");
            var shader = Resources.Load<Shader>(Folder + "IP_Works");
            if (!SystemInfo.supportsComputeShaders || compute == null || shader == null || !shader.isSupported || !compute.HasKernel("Works") ||
                !compute.IsSupported(compute.FindKernel("Works")))
            {
                Debug.LogWarning("[왕실 얼음 연못 작은 연출] Resources/" + Folder + "IP_Works 셰이더가 없거나 안 됨: 물보라 · 모래 · 얼음 가루가 보이지 않음");
                return;
            }
            cs = Keep(Instantiate(compute));
            kernel = cs.FindKernel("Works");
            bits = new ComputeBuffer(Count, Stride);
            bits.SetData(new float[Count * Stride / 4]);
            cs.SetBuffer(kernel, "_Bits", bits);
            cs.SetInt("_Count", Count);
            cs.SetVector("_Wind", new Vector4(.9f, 0f, -.65f, 0f));
            dots = Keep(new Material(shader) { name = "IP smaller works' grains" });
            dots.SetBuffer("_Bits", bits);
            var all = new Bounds(new Vector3(T.C.x, 6f, T.C.y), new Vector3(120f, 30f, 130f));
            grains = Child("IP smaller works' grains", transform, Keep(RoyalIcePondSaws.Quads(Count, all, "IP smaller works' grains")), dots, ShadowCastingMode.Off);
            grains.enabled = false;
            chuteSnow = RoyalIcePondChuteSnow.Make(frame);
        }

        K Keep<K>(K one) where K : Object { made.Add(one); return one; }

        static MeshRenderer Child(string label, Transform at, Mesh mesh, Material material, ShadowCastingMode shadows)
        {
            var go = new GameObject(label);
            go.transform.SetParent(at, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.lightProbeUsage = LightProbeUsage.Off;
            return r;
        }

        // ------------------------------------------------------------------ the flags

        void Cloths(Transform frame)
        {
            var shader = Resources.Load<Shader>(Folder + "IP_Cloth");
            if (shader == null || !shader.isSupported) return;
            const int w = 40, h = 14;
            var uv = new List<Vector2>(); var v = new List<Vector3>(); var t = new List<int>();
            for (int j = 0; j <= h; j++)
                for (int i = 0; i <= w; i++) { uv.Add(new Vector2(i / (float)w, j / (float)h)); v.Add(new Vector3(i / (float)w, j / (float)h - .5f, 0f)); }
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++) { int p = j * (w + 1) + i, q = p + w + 1; t.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 }); }
            foreach (var r in frame.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool mast = r.name == "IP skating yard mast's pennant", gate = r.name == "IP jetty gate's pennant", tower = r.name == "IP tower flag";
                if (!mast && !gate && !tower) continue;
                var grey = r.transform;
                var size = new Vector2(grey.localScale.x, grey.localScale.y);
                var m = Keep(new Material(shader) { name = "IP flag cloth" });
                if (gate) m.SetColor("_ColorA", new Color(.55f, .09f, .10f));
                m.SetVector("_Flag", new Vector4(size.x * 1.12f, size.y, 0f, mast ? .1f : gate ? .43f : .77f));
                m.SetFloat("_Tail", mast ? .34f : .22f);
                var mesh = Keep(new Mesh { name = "IP flag cloth" });
                mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
                mesh.bounds = new Bounds(new Vector3(size.x * .5f, 0f, 0f), new Vector3(size.x * 1.6f, size.y * 2.4f, size.x * 1.4f));
                var cloth = Child(r.name + " (cloth)", grey.parent, mesh, m, ShadowCastingMode.On);
                cloth.transform.SetPositionAndRotation(grey.TransformPoint(new Vector3(-.5f, 0f, 0f)), grey.rotation);
                r.enabled = false;
                cloths.Add(m);
            }
        }

        // ------------------------------------------------------------------ ⑤ the glaze

        void Glaze()
        {
            var shader = Resources.Load<Shader>(Folder + "IP_GlazeSheet");
            var broken = Resources.Load<Shader>(Folder + "IP_GlazePlates");
            var ice = Resources.Load<Material>("RoyalIcePond/Materials/IP_Ice");
            if (bridge == null || shader == null || !shader.isSupported) return;
            const int w = 36, h = 150;
            float len = T.GlazeLen, half = T.BridgeW * .5f - .04f;
            var all = new Bounds(new Vector3(0f, bridge.Rise * .5f, len * .5f), new Vector3(T.BridgeW + .6f, bridge.Rise + 2f, len + 1f));
            var v = new List<Vector3>(); var t = new List<int>();
            for (int j = 0; j <= h; j++)
                for (int i = 0; i <= w; i++) v.Add(new Vector3((i / (float)w * 2f - 1f) * half, 0f, len * j / h));
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++) { int p = j * (w + 1) + i, q = p + w + 1; t.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 }); }
            var mesh = Keep(new Mesh { name = "IP glaze" });
            mesh.SetVertices(v); mesh.SetTriangles(t, 0, false); mesh.bounds = all;
            glaze = Keep(new Material(shader) { name = "IP glaze" });
            var deck = new Vector4(len, bridge.Rise, T.GlazeCycle, T.WaterY - T.GlazeY0);
            glaze.SetVector("_Deck", deck);
            if (ice != null) glaze.SetTexture("_BaseMap", ice.GetTexture("_BaseMap"));
            Child("IP glaze (water, ice, sand)", bridge.transform, mesh, glaze, ShadowCastingMode.Off);
            bridge.HidePatches();
            var thrown = Resources.Load<Shader>(Folder + "IP_GlazePour");
            if (thrown != null && thrown.isSupported)
            {
                pour = Keep(new Material(thrown) { name = "IP glaze pours" });
                pour.SetVector("_Deck", deck);
                var wide = all;
                wide.Expand(new Vector3(3f, 2f, 3f));
                pourDrawn = Child("IP glaze (slush and sand from the carts)", bridge.transform, Keep(Pours(wide)), pour, ShadowCastingMode.Off);
                pourDrawn.enabled = false;
            }
            if (broken == null || !broken.isSupported) return;
            plates = Keep(new Material(broken) { name = "IP glaze plates" });
            plates.SetVector("_Deck", deck);
            if (ice != null) plates.SetTexture("_BaseMap", ice.GetTexture("_BaseMap"));
            all.Expand(new Vector3(9f, 11f, 6f));
            platesDrawn = Child("IP glaze (plates thrown off)", bridge.transform, Keep(Plates(half, len, all)), plates, ShadowCastingMode.On);
        }

        // Both fans and the sand on the chute as grids of numbers (IP_GlazePour.shader places them): across the fan, along the
        // flight, across the mouth. A fan is four curtains one behind the other and three layers that lie across the mouth.
        static Mesh Pours(Bounds bounds)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Grid(int nx, int ny, float kind, float layer, Func<float, float, Vector3> at)
            {
                int from = v.Count;
                for (int j = 0; j <= ny; j++)
                    for (int i = 0; i <= nx; i++) { v.Add(at(i / (float)nx, j / (float)ny)); uv.Add(new Vector2(kind, layer)); }
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++) { int p = from + j * (nx + 1) + i, q = p + nx + 1; t.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 }); }
            }
            for (int kind = 0; kind < 2; kind++)
            {
                for (int k = 0; k < 4; k++) { float w = k / 3f * 2f - 1f; Grid(40, 22, kind, .06f + .11f * k, (a, s) => new Vector3(a, s, w)); }
                for (int k = 0; k < 3; k++) { float a0 = .22f + .30f * k; Grid(8, 22, kind, .56f + .11f * k, (w, s) => new Vector3(a0, s, w * 2f - 1f)); }
            }
            Grid(12, 30, 2f, .9f, (w, s) => new Vector3(0f, s, w * 2f - 1f));
            var m = new Mesh { name = "IP glaze pours" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0, false);
            m.bounds = bounds;
            return m;
        }

        // The sheet in 9 x 18 plates with crooked edges in common, 5 cm thick.
        static Mesh Plates(float half, float len, Bounds bounds)
        {
            const int nx = 9, nz = 18;
            var rnd = new System.Random(1120);
            float N() => (float)rnd.NextDouble();
            var corner = new Vector2[nx + 1, nz + 1];
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                    corner[i, j] = new Vector2((i / (float)nx * 2f - 1f) * half + (i == 0 || i == nx ? 0f : (N() - .5f) * .26f), len * j / nz + (j == 0 || j == nz ? 0f : (N() - .5f) * .26f));
            var v = new List<Vector3>(); var n = new List<Vector3>(); var mid = new List<Vector2>(); var own = new List<Vector4>(); var t = new List<int>();
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var q = new[] { corner[i, j], corner[i + 1, j], corner[i + 1, j + 1], corner[i, j + 1] };
                    var c = (q[0] + q[1] + q[2] + q[3]) * .25f;
                    var mine = new Vector4(N(), N(), N(), N());
                    void Face(Vector3 a, Vector3 b, Vector3 e, Vector3 f, Vector3 normal)
                    {
                        int at = v.Count;
                        v.Add(a); v.Add(b); v.Add(e); v.Add(f);
                        for (int k = 0; k < 4; k++) { n.Add(normal); mid.Add(c); own.Add(mine); }
                        t.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
                    }
                    Vector3 P(int k, float y) => new Vector3(q[k & 3].x - c.x, y, q[k & 3].y - c.y);
                    Face(P(0, .025f), P(1, .025f), P(2, .025f), P(3, .025f), Vector3.up);
                    Face(P(3, -.025f), P(2, -.025f), P(1, -.025f), P(0, -.025f), Vector3.down);
                    for (int k = 0; k < 4; k++)
                    {
                        var along = P(k + 1, 0f) - P(k, 0f);
                        Face(P(k, .025f), P(k, -.025f), P(k + 1, -.025f), P(k + 1, .025f), new Vector3(along.z, 0f, -along.x).normalized);
                    }
                }
            var m = new Mesh { name = "IP glaze plates" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, mid); m.SetUVs(1, own); m.SetTriangles(t, 0, false);
            m.bounds = bounds;
            return m;
        }

        // ------------------------------------------------------------------ the grains

        float R() => (float)rng.NextDouble();
        float R(float a, float b) => a + (b - a) * R();
        Vector3 Ball() => new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f));

        static readonly Vector4 NoGround = new Vector4(-50f, 0f, 0f, 0f);
        static Vector4 Flat(float y, bool water = false) => new Vector4(y, 0f, 0f, water ? 1f : 0f);

        // Everything in the pond's frame.
        void Throw(Kind kind, Vector3 p, Vector3 v, float size, float life, Vector4 ground)
        {
            if (waiting >= fresh.Length) return;
            fresh[waiting++] = new Bit { p = p, v = v, size = size, life = life, seed = R(), kind = (float)kind, ground = ground };
            lastDies = Mathf.Max(lastDies, Time.time + life + .1f);
            Born++;
        }

        // Crumbs a foot kicks up as it comes down in deep snow (the pavilion's roof, RoyalIcePondSnow.Tracks.cs); went: its way (m/s).
        public void Kick(Vector3 world, Vector3 went)
        {
            var at = transform.InverseTransformPoint(world);
            if (!Close(at)) return;
            var v = Vector3.ClampMagnitude(transform.InverseTransformDirection(went), 6f);
            v.y = 0f;
            float hard = Mathf.Clamp01(v.magnitude / 5f);
            // (they lie where they fall: a plane at the snow's top, sloping with the roof)
            var out_ = new Vector2(at.x - T.C.x, at.z - T.C.y).normalized * -.15f;
            var ground = new Vector4(at.y - out_.x * at.x - out_.y * at.z, out_.x, out_.y, 0f);
            int m = (int)((9f + 17f * hard) * Amount);
            for (int i = 0; i < m; i++)
            {
                float a = R(0f, 2f * Mathf.PI); var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                bool puff = i % 11 == 10;
                Throw(puff ? Kind.Powder : Kind.Snow, at + dir * R(.07f, .16f), dir * R(.2f, .8f) + v * R(.1f, .5f) + Vector3.up * R(.4f, .9f + 1.1f * hard),
                      puff ? R(.08f, .18f) : R(.006f, .018f), puff ? R(.4f, .8f) : 1.1f, ground);
            }
        }

        int Owe(int slot, float perSecond, float dt)
        {
            owed[slot] += perSecond * Amount * dt;
            int n = Mathf.Min((int)owed[slot], 400);
            owed[slot] -= (int)owed[slot];
            return n;
        }

        bool Close(Vector3 at) => RunUnseen || eye != null && (eye.position - transform.TransformPoint(at)).sqrMagnitude < Near * Near;
        Transform eye;

        void LateUpdate()
        {
            double now = ObstacleClock.Now;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            float flutter = (float)T.Mod(now, 60.0);
            foreach (var m in cloths) { var f = m.GetVector("_Flag"); f.z = flutter; m.SetVector("_Flag", f); }
            if (glaze != null)
            {
                var clock = new Vector4((float)T.Mod(now, T.GlazeCycle), T.SheetV, T.GlazeHold, T.SandV);
                glaze.SetVector("_Glaze", clock);
                if (pour != null)
                {
                    pour.SetVector("_Glaze", clock);
                    float over = T.GlazeLen / T.SheetV + .6f, sandOver = T.GlazeHold + T.GlazeLen / T.SandV + .65f;
                    pourDrawn.enabled = clock.x < over || clock.x > T.GlazeHold - .15f && clock.x < sandOver;
                }
                if (plates != null)
                {
                    plates.SetVector("_Glaze", clock);
                    // (2.4 s: IP_GlazePlates' longest flight)
                    platesDrawn.enabled = clock.x > T.GlazeHold - .05f && clock.x < T.GlazeHold + T.GlazeLen / T.SandV + 2.4f;
                }
            }
            if (bits == null || dt <= 0f) return;
            if (CheckEye != null) eye = CheckEye;
            else if (eye == null && Camera.main != null) eye = Camera.main.transform;
            bool jumped = !double.IsNaN(clockWas) && Math.Abs(now - clockWas) > .5;
            clockWas = now;
            if (!jumped)
            {
                Bridge(now, dt);
                Mill(now, dt);
                Carousel(now, dt);
                Smoke(dt);
                Feet(dt);
            }
            if (chuteSnow != null) chuteSnow.Tick(dt, RunUnseen || eye != null && chuteSnow.Within(eye.position, RoyalIcePondChuteSnow.Near));
            if (waiting > 0)
            {
                int first = Mathf.Min(waiting, Count - next);
                bits.SetData(fresh, 0, next, first);
                if (waiting > first) bits.SetData(fresh, first, 0, waiting - first);
                next = (next + waiting) % Count;
                waiting = 0;
            }
            bool any = Time.time < lastDies;
            if (grains.enabled != any) grains.enabled = any;
            if (!any) return;
            cs.SetFloat("_FrameDt", dt);
            cs.SetFloat("_Time_", (float)T.Mod(Time.timeAsDouble, 1000.0));
            cs.Dispatch(kernel, (Count + 255) / 256, 1, 1);
        }

        // ⑤ What flies off the two pours: drops and splinters of ice out of the sprinkler's mouth on the right, grains and dust off
        // the sand cart's disc on the left, the crest's spray, the ice the bank breaks, and what runs over the deck's edges.
        void Bridge(double now, float dt)
        {
            if (bridge == null) return;
            var b = bridge.transform;
            float len = T.GlazeLen, slope = bridge.Rise / len;
            if (!Close(b.localPosition)) return;
            Vector3 At(float x, float y, float d) { float z = len - d; return transform.InverseTransformPoint(b.TransformPoint(new Vector3(x, slope * z + y, z))); }
            Vector3 Way(Vector3 v) => transform.InverseTransformDirection(b.TransformDirection(v));
            // the deck as y = x + y * p.x + z * p.z in the pond's frame
            var foot = At(0f, .05f, len); var up = Way(new Vector3(0f, 0f, 1f));
            var ground = new Vector4(foot.y - slope * (up.x * foot.x + up.z * foot.z), slope * up.x, slope * up.z, 0f);
            float half = T.BridgeW * .5f;
            float spray = T.SprayAt(now), sand = T.SandAt(now);
            var pond = Flat(T.WaterY, true);
            double water = T.Mod(now, T.GlazeCycle), gritty = T.Mod(now - T.GlazeHold, T.GlazeCycle);
            float cart = T.CartAt(water, T.SheetV), barrow = T.CartAt(gritty, T.SandV);
            // IP_GlazePour's mouth, disc and flights: across, over the deck, below the crown from the cart
            const float mouthX = T.CartRail - .682f, mouthY = .65f, mouthD = .114f, discX = -T.CartRail + .60f, discY = .37f, discD = .057f;
            Vector3 Slung(float x0, float y0, float x1, float fly, float along) =>
                Way(new Vector3((x1 - x0) / fly, 4.905f * fly - y0 / fly - slope * along, -along));

            // before they set off: cold smoke and drops push out under the rattling flap, sand trickles through the gate
            float hiss = T.CartReady(water), trickle = T.CartReady(gritty);
            for (int n = Owe(6, 95f * hiss, dt); n > 0; n--)
            {
                float k = R();
                var kind = k < .34f ? Kind.Powder : k < .72f ? Kind.Drop : Kind.Ice;
                Throw(kind, At(mouthX, mouthY - R(.02f, .07f), cart + mouthD + R(-.24f, .24f)), Way(new Vector3(-R(.3f, 1.5f), R(-.3f, .5f), R(-.3f, .3f))),
                      kind == Kind.Powder ? R(.05f, .12f) : kind == Kind.Drop ? R(.003f, .007f) : R(.006f, .014f), kind == Kind.Powder ? R(.5f, 1f) : .9f, ground);
            }
            for (int n = Owe(7, 420f * trickle, dt); n > 0; n--)
            {
                float k = R();
                Throw(Kind.Sand, At(-T.CartRail + Mathf.Lerp(.12f, .46f, k), Mathf.Lerp(.63f, .48f, k), barrow + .09f + R(-.10f, .10f)), Way(new Vector3(R(.5f, 1.1f), -R(.1f, .5f), R(-.1f, .1f))), R(.003f, .007f), .5f, NoGround);
            }
            if (spray >= 0f)
            {
                float from = spray + mouthD;
                for (int n = Owe(0, 1100f, dt); n > 0; n--)
                {
                    float q = R(-.05f, 1.06f), fly = Mathf.Lerp(.24f, .56f, q) * R(.88f, 1.12f);
                    Throw(Kind.Drop, At(mouthX, mouthY + R(-.05f, .06f), from + R(-.25f, .25f)), Slung(mouthX, mouthY, Mathf.Lerp(1.62f, -1.98f, q), fly, T.SheetV * R(.86f, 1f)) + Ball() * .25f, R(.002f, .005f), 1.1f, ground);
                }
                // the ice in it, some lumps as big as a thumb: they skip down the deck with the wave
                for (int n = Owe(12, 420f, dt); n > 0; n--)
                {
                    float q = R(), fly = Mathf.Lerp(.24f, .56f, q) * R(.9f, 1.15f), big = R();
                    Throw(Kind.Ice, At(mouthX, mouthY + R(-.05f, .05f), from + R(-.24f, .24f)), Slung(mouthX, mouthY, Mathf.Lerp(1.62f, -1.95f, q), fly, T.SheetV * R(.86f, 1f)) + Ball() * .3f, .007f + .026f * big * big * big, 1.5f, ground);
                }
                // cold smoke rolls out of the hole over the fan
                for (int n = Owe(13, 60f, dt); n > 0; n--)
                    Throw(Kind.Powder, At(mouthX - R(0f, .5f), mouthY + R(-.05f, .10f), from + R(-.25f, .25f)), Way(new Vector3(-R(.6f, 2.6f), R(-.2f, .5f), -T.SheetV * R(.25f, .6f))), R(.07f, .17f), R(.6f, 1.2f), ground);
                // torn off the crest, and over the deck's two sides down into the pond
                for (int n = Owe(1, 1300f, dt); n > 0; n--)
                    Throw(Kind.Drop, At(R(-half, half), R(.16f, .36f), Mathf.Clamp(spray - R(0f, .35f), 0f, len)), Way(new Vector3(R(-.9f, .3f), R(.2f, 1.9f), -T.SheetV * R(.7f, 1.2f))), R(.002f, .006f), 1f, ground);
                for (int n = Owe(8, 1000f, dt); n > 0; n--)
                {
                    float s = R() < .7f ? -1f : 1f;                                                        // (the pour pushes it to the far side)
                    Throw(Kind.Drop, At(s * (half + .06f), R(0f, .12f), Mathf.Clamp(spray - R(0f, 2.2f), 0f, len)), Way(new Vector3(s * R(.4f, 1.6f), R(-.2f, .5f), -R(1f, 3.5f))), R(.005f, .014f), 2f, pond);
                }
                for (int n = Owe(9, 70f, dt); n > 0; n--)
                    Throw(Kind.Mist, At(R(-half, half), R(.1f, .35f), Mathf.Clamp(spray + R(-.8f, .2f), 0f, len)), Way(new Vector3(R(-.5f, .5f), R(.3f, 1f), -R(1.5f, 4f))), R(.16f, .38f), R(.6f, 1.2f), ground);
            }
            else if (water < 2.4)
            {
                // the cold off the fresh ice; the last of it drips off the lip
                for (int n = Owe(10, 42f, dt); n > 0; n--)
                    Throw(Kind.Powder, At(R(-half, half), .08f, R(0f, len)), Way(new Vector3(R(-.2f, .2f), R(.05f, .25f), -R(.2f, .8f))), R(.18f, .36f), R(1f, 1.8f), ground);
                for (int n = Owe(14, 90f * (float)(1.0 - (water - 1.3) / 1.1), dt); n > 0; n--)
                    Throw(R() < .75f ? Kind.Drop : Kind.Ice, At(mouthX, mouthY - .07f, cart + mouthD + R(-.25f, .25f)), Way(new Vector3(-R(0f, .35f), -R(0f, .2f), 0f)), R(.004f, .009f), .8f, ground);
            }
            if (sand >= 0f)
            {
                float from = sand + discD;
                for (int n = Owe(2, 2100f, dt); n > 0; n--)
                {
                    float q = R(-.06f, 1.08f), fly = Mathf.Lerp(.20f, .58f, q) * R(.86f, 1.16f);
                    Throw(Kind.Sand, At(discX + R(0f, .12f), discY + R(-.02f, .03f), from + R(-.20f, .20f)), Slung(discX, discY, Mathf.Lerp(-1.62f, 2.05f, q), fly, T.SandV * R(.86f, 1.02f)) + Ball() * .3f, R(.0018f, .0042f), 1.7f, ground);
                }
                // dust hangs over the bank
                for (int n = Owe(15, 85f, dt); n > 0; n--)
                    Throw(Kind.Dust, At(R(-half, half), R(.12f, .40f), Mathf.Clamp(sand - R(-.1f, .9f), 0f, len)), Way(new Vector3(R(-.2f, .9f), R(.1f, .6f), -T.SandV * R(.15f, .5f))), R(.10f, .24f), R(.7f, 1.5f), ground);
                // the ice splitting under it: splinters jump out of the bank's foot
                for (int n = Owe(11, 1100f, dt); n > 0; n--)
                {
                    float x = R(-half, half), big = R();
                    Throw(Kind.Ice, At(x, .06f, Mathf.Clamp(sand + R(-.15f, .30f), 0f, len)), Way(new Vector3(R(-1.1f, 1.5f), R(.5f, 2.9f), -R(.5f, 4.5f))), .006f + .022f * big * big * big, 1.5f, ground);
                }
                // and the bank spills over both edges
                for (int n = Owe(16, 1500f, dt); n > 0; n--)
                {
                    float s = R() < .6f ? 1f : -1f;
                    Throw(Kind.Sand, At(s * (half + R(0f, .06f)), R(.02f, .14f), Mathf.Clamp(sand - R(0f, 1.8f), 0f, len)), Way(new Vector3(s * R(.15f, .9f), R(-.2f, .3f), -R(.3f, 2.2f))), R(.0025f, .006f), 2f, pond);
                }
            }
            // it goes on trickling over the edges for a moment
            else if (gritty < 3.2)
                for (int n = Owe(17, 340f * (float)(1.0 - (gritty - 1.3) / 1.9), dt); n > 0; n--)
                {
                    float s = R() < .6f ? 1f : -1f;
                    Throw(Kind.Sand, At(s * (half + R(0f, .05f)), .02f, (Mathf.Floor(R(0f, 12f)) + R(.3f, .5f)) * len / 12f), Way(new Vector3(s * R(.05f, .25f), 0f, -R(0f, .2f))), R(.003f, .006f), 2f, pond);
                }
        }

        // ③ The windmill's sails throw off the snow that lies on them.
        void Mill(double now, float dt)
        {
            if (sails == null || !Close(transform.InverseTransformPoint(sails.position))) return;
            const float turn = 24f * Mathf.Deg2Rad;
            var floor = Flat(T.BankY);
            for (int n = Owe(3, 190f, dt); n > 0; n--)
            {
                float r = R(1.4f, 4.7f), a = (rng.Next(4) * 90f + 90f) * Mathf.Deg2Rad;
                var on = new Vector3(Mathf.Cos(a) * r + R(-.35f, .35f) * Mathf.Sin(a), Mathf.Sin(a) * r + R(-.35f, .35f) * Mathf.Cos(a), .08f);
                var go = new Vector3(-on.y, on.x, 0f) * turn;
                bool puff = R() < .28f;
                Throw(puff ? Kind.Powder : Kind.Snow, transform.InverseTransformPoint(sails.TransformPoint(on)), transform.InverseTransformDirection(sails.TransformDirection(go)) + Ball() * .25f,
                      puff ? R(.25f, .60f) : R(.012f, .034f), puff ? 2.2f : 2.6f, floor);
            }
        }

        // ③ Snow shakes off the carousel's arms and trails behind the handles.
        void Carousel(double now, float dt)
        {
            if (carousel == null || !Close(new Vector3(T.K.x, 1f, T.K.y))) return;
            var c = carousel.transform;
            float speed = 2f * Mathf.PI / T.Turn;
            for (int n = Owe(4, 260f, dt); n > 0; n--)
            {
                float a = 60f * rng.Next(T.Arms), r = R() < .6f ? T.RArm - R(0f, 1f) : R(T.HubR, T.RArm);
                var p = T.Dir(a) * r + new Vector3(0f, T.ArmY - .1f, 0f);
                var at = transform.InverseTransformPoint(c.TransformPoint(p));
                var out_ = new Vector3(at.x - T.K.x, 0f, at.z - T.K.y);
                var go = new Vector3(out_.z, 0f, -out_.x) * speed;
                bool puff = R() < .12f;
                Throw(puff ? Kind.Powder : Kind.Snow, at + Ball() * .1f, go * (puff ? .5f : .8f) + Ball() * .3f, puff ? R(.16f, .34f) : R(.009f, .024f), puff ? 1.6f : 2f, Flat(T.WaterY, true));
            }
        }

        // Snow smoke low over the ice band, with the wind.
        void Smoke(float dt)
        {
            if (eye == null) return;
            var at = transform.InverseTransformPoint(eye.position);
            for (int n = Owe(5, 60f, dt); n > 0; n--)
            {
                var p = new Vector3(at.x + R(-20f, 20f), .12f, at.z + R(-20f, 20f));
                float r = new Vector2(p.x - T.C.x, p.z - T.C.y).magnitude, deg = Mathf.Repeat(Mathf.Atan2(p.z - T.C.y, p.x - T.C.x) * Mathf.Rad2Deg, 360f);
                if (r < T.RIceIn + 1f || r > T.RIceOut - 1f || deg < T.BandA0 || deg > T.BandA1 || at.y > 14f) continue;
                if (Mathf.Abs(p.z - T.K.y) < 6f && p.x < 0f) continue;                             // the carousel's open lane
                Throw(Kind.Powder, p, new Vector3(2.4f, .05f, -1.7f) * R(.6f, 1.2f), R(.30f, .65f), R(1.6f, 2.6f), Flat(.02f));
            }
        }

        // ------------------------------------------------------------------ the feet

        sealed class Foot { public Vector3 was; public float vy, landedAt = -9f; public bool on, seen; public int slot; public float owed; }
        readonly Dictionary<ICharacterDriver, Foot> feet = new Dictionary<ICharacterDriver, Foot>();
        readonly List<ICharacterDriver> gone = new List<ICharacterDriver>();
        static readonly RaycastHit[] under = new RaycastHit[12];
        float lookAgain;

        void Look()
        {
            foreach (var f in feet.Values) f.seen = false;
            foreach (var body in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                var one = body.GetComponentInParent<ICharacterDriver>();
                if (one == null) continue;
                if (!feet.TryGetValue(one, out var f)) feet[one] = f = new Foot { was = transform.InverseTransformPoint(IcePondReach.Feet(one)) };
                f.seen = true;
            }
            gone.Clear();
            foreach (var kv in feet) if (!kv.Value.seen) gone.Add(kv.Key);
            foreach (var g in gone) feet.Remove(g);
        }

        // Whoever slides over the ice or down the sled run shaves it up; a landing on it bursts.
        void Feet(float dt)
        {
            if (Time.time >= lookAgain) { lookAgain = Time.time + 1f; Look(); }
            foreach (var kv in feet)
            {
                if (kv.Key as Component == null) continue;
                var f = kv.Value;
                var world = IcePondReach.Feet(kv.Key);
                var at = transform.InverseTransformPoint(world);
                var v = (at - f.was) / Mathf.Max(Time.deltaTime, 1e-4f);
                var from = f.was;
                f.was = at;
                if (v.sqrMagnitude > 900f || !Close(at)) { f.on = false; f.vy = 0f; continue; }
                bool ice = false, snow = false, chute = false;
                var normal = Vector3.up;
                int n = Physics.RaycastNonAlloc(world + Vector3.up * .3f, Vector3.down, under, .55f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue, y = at.y;
                for (int i = 0; i < n; i++)
                {
                    var c = under[i].collider;
                    if (under[i].distance >= best || c.GetComponentInParent<ICharacterDriver>() != null) continue;
                    best = under[i].distance;
                    ice = c.GetComponentInParent<PondIce>() != null;
                    chute = c.name == "IP chute";
                    snow = chute || c.name.StartsWith("IP ice house roof boards", StringComparison.Ordinal);
                    normal = transform.InverseTransformDirection(under[i].normal);
                    y = transform.InverseTransformPoint(under[i].point).y;
                }
                bool on = ice || snow;
                float fell = f.vy;
                f.vy = Mathf.Lerp(f.vy, v.y, .5f);
                if (!on) { f.on = false; continue; }
                var ground = new Vector4(y + (normal.x * at.x + normal.z * at.z) / Mathf.Max(normal.y, .2f), -normal.x / Mathf.Max(normal.y, .2f), -normal.z / Mathf.Max(normal.y, .2f), 0f);
                var foot = new Vector3(at.x, y + .03f, at.z);
                if (!f.on && fell < -2.2f && Time.time - f.landedAt > .4f)
                {
                    f.landedAt = Time.time;
                    Landings++;
                    float hard = Mathf.Clamp01(-fell / 8f);
                    int m = (int)((110f + 220f * hard) * Amount);
                    for (int i = 0; i < m; i++)
                    {
                        float a = R(0f, 2f * Mathf.PI); var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        bool puff = i % 12 == 0;
                        Throw(puff ? Kind.Powder : Kind.Snow, foot + dir * R(.1f, .32f), dir * R(.8f, 1.2f + 2.6f * hard) + v * .25f + Vector3.up * R(.3f, .8f + 2.4f * hard),
                              puff ? R(.18f, .40f) : R(.007f, .026f), puff ? R(.7f, 1.3f) : 1.6f, ground);
                    }
                }
                f.on = true;
                if (chute && chuteSnow != null) chuteSnow.Press(transform.TransformPoint(from), world);
                float speed = new Vector2(v.x, v.z).magnitude;
                float work = Mathf.Clamp01((speed - 2.6f) / 5f);
                if (work <= 0f) { f.owed = 0f; continue; }
                f.owed += (snow ? 620f : 480f) * (.25f + .75f * work) * Amount * dt;
                int k = Mathf.Min((int)f.owed, 60);
                f.owed -= (int)f.owed;
                Shaved += k;
                var back = new Vector3(v.x, 0f, v.z) / Mathf.Max(speed, .1f);
                var side = new Vector3(back.z, 0f, -back.x);
                for (int i = 0; i < k; i++)
                {
                    bool puff = R() < (snow ? .10f : .06f);
                    float s = R() < .5f ? -1f : 1f;
                    // two fans off the edges of its feet, thrown out and a little behind
                    Throw(puff ? Kind.Powder : Kind.Snow, foot + side * s * R(.05f, .2f) - v * (dt * R()), v * R(.25f, .7f) + side * s * R(.3f, 1f + 1.6f * work) + Vector3.up * R(.3f, 1f + 1.5f * work),
                          puff ? R(.13f, .32f) : R(.006f, .020f), puff ? R(.6f, 1.1f) : 1.4f, ground);
                }
            }
        }

        public int LiveBits()
        {
            if (bits == null) return 0;
            var data = new Bit[Count];
            bits.GetData(data);
            int n = 0;
            foreach (var b in data) if (b.age < b.life) n++;
            return n;
        }

        void OnDestroy()
        {
            bits?.Release();
            foreach (var o in made) if (o != null) Destroy(o);
        }
    }
}
