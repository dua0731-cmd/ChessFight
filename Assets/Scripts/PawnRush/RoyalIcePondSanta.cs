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
        static readonly Action<RoyalIcePondDressing> FlyingSanta = d => RoyalIcePondSanta.Make(d.Frame);
    }

    // Santa, Rudolph and the sleigh over the pond, a rainbow bridge behind them (R1120 12-25, the user: "얼음 연못에 산타랑 루돌프 루돌프
    // 썰매가 하늘에서 움직이면서 무지개 다리를 만들면서 그 연출을 하고 싶은데"). The models are the user's from Tripo
    // (ArtSource/PawnRush/RoyalIcePondModels/ip_sky_santa.py: bones, no takes). A picture only: no colliders, nothing sent.
    // All of it is a function of the obstacle clock, wrapped to one round, so every PC sees the same: the team goes round the
    // pond once in Period seconds, clockwise seen from above (the pond on its right hand), in four leaps - high and near over the
    // pond's corners, low and further out over the market between them. The bones turn by sums whose every frequency goes a
    // whole number of times into the round. The rainbow, the powder and the nose's glow: IP_Rainbow.shader. The reins: two
    // traces from the sleigh to the rings of Rudolph's harness and two lines from Santa's hands to his collar.
    [DefaultExecutionOrder(1090)]
    [DisallowMultipleComponent]
    public sealed class RoyalIcePondSanta : MonoBehaviour
    {
        public const double Period = 40.0;
        const string Models = "RoyalIcePond/Models/Sky/", Materials = "RoyalIcePond/Materials/";
        const float Stride = 1.25f, Seen = 230f, Near = 95f, Lean = 20f;
        const float Big = 1.35f;                  // of the models' own metres: seen from across the pond, 100 m away
        const float Ahead = 7.6f * Big, Trace = 5.4f * Big;
        static readonly Vector3 Hook = new Vector3(0f, 2.34f, 2.457f), Ring = new Vector3(0f, 2.256f, .312f);   // the traces' ends, on the sleigh and on Rudolph
        // in the sleigh's own metres: where Santa's hips sit, and how high they are in his model
        static readonly Vector3 Seat = new Vector3(0f, 2.1775f, .3575f);
        const float SantaHips = 1.512f;

        public static bool On = true;
        public static bool RunUnseen;             // the checks: the camera's distance does not matter
        public static float CheckLaid = -1f;      // the checks: how long the bridge has been laid (s), else by itself

        sealed class Body
        {
            public Transform root;
            public Transform[] bones;
            public int[] parent;
            public Quaternion[] rest, turned;
            public readonly Dictionary<string, int> at = new Dictionary<string, int>();
            public Vector3[] turn;                // pitch, yaw, roll (degrees)
            public void Set(string bone, float pitch, float yaw, float roll) { if (at.TryGetValue(bone, out int i)) turn[i] = new Vector3(pitch, yaw, roll); }
            public Transform this[string bone] => at.TryGetValue(bone, out int i) ? bones[i] : root;
        }

        readonly List<Object> made = new List<Object>();
        readonly List<Renderer> drawn = new List<Renderer>();
        Body santa, deer, sleigh;
        Body[] riders;
        Material[] looks;
        Material bridge, powder, nose;
        Transform glow;
        Mesh ropes;
        Vector3[] ropeV, ropeN;
        bool shown = true;
        double began = -1.0;                      // when this PC's camera first came to the pond (scene time)

        public Transform Sleigh => sleigh.root;
        public Transform Deer => deer.root;
        public Transform Santa => santa.root;
        public IReadOnlyList<Renderer> Drawn => drawn;
        public float RopeGap { get; private set; }
        public float Laid { get; private set; }

        public static RoyalIcePondSanta Make(Transform frame)
        {
            if (!On || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            // "(model)": the dressing's searches for grey pieces do not go in; "fx": no camera shells
            var go = new GameObject("IP flying santa fx (model)");
            go.transform.SetParent(frame, false);
            var s = go.AddComponent<RoyalIcePondSanta>();
            if (s.Init()) return s;
            Destroy(go);
            return null;
        }

        bool Init()
        {
            sleigh = Load("sleigh", "IP_SkySleigh");
            deer = Load("reindeer", "IP_SkyReindeer");
            santa = Load("santa", "IP_SkySanta");
            var shader = Resources.Load<Shader>("RoyalIcePond/Fx/IP_Rainbow");
            if (sleigh == null || deer == null || santa == null || shader == null || !shader.isSupported)
            {
                Debug.LogWarning("[왕실 얼음 연못 산타] Resources/" + Models + "ip_sky_* 모델이나 IP_Rainbow 셰이더가 없음: 하늘의 산타가 보이지 않음");
                return false;
            }
            bridge = Look(shader, 0, "bridge");
            powder = Look(shader, 1, "powder");
            nose = Look(shader, 2, "nose");
            riders = new[] { deer, santa };
            looks = new[] { bridge, powder, nose };
            Draw("rainbow fx", transform, Bridge(), bridge);
            Draw("powder fx", transform, Powder(), powder);
            glow = Draw("nose glow fx", transform, Quad(), nose).transform;
            ropes = Keep(new Mesh { name = "IP santa's reins" });
            ropes.MarkDynamic();
            Ropes(true);
            var leather = Resources.Load<Material>(Materials + "IP_Cranberry");
            if (leather != null) { leather = Keep(new Material(leather)); leather.color = new Color(.95f, .42f, .32f); }      // the sky's light turns it pink
            Draw("ropes", transform, ropes, leather);
            LateUpdate();
            return true;
        }

        K Keep<K>(K one) where K : Object { made.Add(one); return one; }

        Material Look(Shader s, int part, string label)
        {
            var m = Keep(new Material(s) { name = "IP santa's " + label });
            m.SetFloat("_Part", part);
            m.SetFloat("_Period", (float)Period);
            m.SetVector("_Tilt", new Vector4(Lean, 78f, 0f, 0f));
            m.SetVector("_Width", new Vector4(3.6f * Big, 8f, 0f, 0f));
            m.SetFloat("_Size", .9f * Big);
            return m;
        }

        MeshRenderer Draw(string label, Transform at, Mesh mesh, Material material)
        {
            var go = new GameObject(label);
            go.transform.SetParent(at, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.lightProbeUsage = LightProbeUsage.Off;
            drawn.Add(r);
            return r;
        }

        void OnDestroy()
        {
            foreach (var o in made) if (o != null) Destroy(o);
        }

        // ------------------------------------------------------------------ the models

        // The model under a holder that faces +z with +x to its right (the FBX is written so), its half beside it.
        Body Load(string part, string material)
        {
            var near = Resources.Load<GameObject>(Models + "ip_sky_" + part);
            var half = Resources.Load<GameObject>(Models + "LOD/ip_sky_" + part + "_LOD1");
            var paint = Resources.Load<Material>(Materials + material);
            if (near == null || paint == null) return null;
            var root = new GameObject("rigged " + part).transform;
            root.SetParent(transform, false);
            root.localScale = Vector3.one * Big;
            var body = Rig(root, Instantiate(near, root, false), paint, out var a);
            if (half == null) return body;
            var other = Rig(root, Instantiate(half, root, false), paint, out var b);
            var group = root.gameObject.AddComponent<LODGroup>();
            // metres at LOD bias 1 (PC quality: about twice): it seldom comes nearer than 25
            group.SetLODs(new[] { new LOD(.2f, a), new LOD(.004f, b) });
            group.RecalculateBounds();
            others[body] = other;
            return body;
        }

        readonly Dictionary<Body, Body> others = new Dictionary<Body, Body>();

        Body Rig(Transform root, GameObject model, Material paint, out Renderer[] seen)
        {
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var a in model.GetComponentsInChildren<Animator>(true)) Destroy(a);      // the bones are turned here
            seen = model.GetComponentsInChildren<Renderer>(true);
            foreach (var r in seen)
            {
                r.sharedMaterial = paint;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                if (r is SkinnedMeshRenderer skin)
                {
                    var b = skin.localBounds;
                    b.Expand(b.size.magnitude * .35f);
                    skin.localBounds = b;
                    skin.updateWhenOffscreen = false;
                }
                drawn.Add(r);
            }
            var body = new Body { root = root };
            var all = new List<Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t != model.transform && !t.TryGetComponent<Renderer>(out _)) all.Add(t);
            body.bones = all.ToArray();
            body.parent = new int[all.Count];
            body.rest = new Quaternion[all.Count];
            body.turned = new Quaternion[all.Count];
            body.turn = new Vector3[all.Count];
            var home = Quaternion.Inverse(root.rotation);
            for (int i = 0; i < all.Count; i++)
            {
                body.at[all[i].name] = i;
                body.parent[i] = all.IndexOf(all[i].parent);      // a parent comes before its children
                body.rest[i] = home * all[i].rotation;
            }
            return body;
        }

        // Each bone turned in the model's own frame, carried by its parent (ip_sky_santa.py: pose). Pitch takes forward to up, yaw
        // forward to right, roll up to right.
        static void Pose(Body b)
        {
            var home = b.root.rotation;
            for (int i = 0; i < b.bones.Length; i++)
            {
                var d = b.turn[i];
                var q = Quaternion.AngleAxis(d.y, Vector3.up) * Quaternion.AngleAxis(-d.x, Vector3.right) * Quaternion.AngleAxis(-d.z, Vector3.forward);
                b.turned[i] = b.parent[i] < 0 ? q : b.turned[b.parent[i]] * q;
                b.bones[i].rotation = home * b.turned[i] * b.rest[i];
            }
        }

        static float S(float turns) => Mathf.Sin(2f * Mathf.PI * (turns - Mathf.Floor(turns)));

        static void Gallop(Body d, float p)
        {
            d.Set("hips", 3.5f * S(p + .1f), 0f, 0f);
            d.Set("chest", -6f * S(p + .1f), 0f, 0f);
            d.Set("neck1", -6f + 5f * S(p + .22f), 0f, 0f);
            d.Set("neck2", -4f + 3f * S(p + .27f), 6f, 0f);
            d.Set("head", 4f - 5f * S(p + .24f), 7f, 0f);
            d.Set("tail", 14f + 9f * S(p + .5f), 6f * S(p * .5f), 0f);
            d.Set("ear_l", 0f, -8f - 6f * S(p + .3f), 0f);
            d.Set("ear_r", 0f, 8f + 6f * S(p + .3f), 0f);
            for (int k = 0; k < 2; k++)
            {
                string side = k == 0 ? "l" : "r";
                float q = p - (k == 0 ? 0f : .09f);
                d.Set("f_up_" + side, 16f + 40f * S(q), 0f, 0f);
                d.Set("f_low_" + side, -34f - 36f * S(q + .17f), 0f, 0f);
                d.Set("f_hoof_" + side, -20f - 22f * S(q + .1f), 0f, 0f);
                d.Set("h_up_" + side, -8f + 32f * S(q + .42f), 0f, 0f);
                d.Set("h_low_" + side, 6f + 24f * S(q + .30f), 0f, 0f);
                d.Set("h_hoof_" + side, -14f - 18f * S(q + .2f), 0f, 0f);
            }
        }

        static void Ride(Body d, float t, float wave)
        {
            float j = S(t * Stride), still = 1f - wave;
            d.Set("hips", 4f, 0f, 0f);
            d.Set("spine", -3f + 1.5f * j, 0f, 2f * S(t * .3f));
            d.Set("chest", -2f + 1.5f * j, 8f * wave, -4f * wave);
            d.Set("head", 2f - 2f * j, 24f * wave + 5f * S(t * .175f) * still, 6f * wave);
            d.Set("hat1", 0f, 0f, -8f + 6f * S(t * Stride + .2f));
            d.Set("hat2", 26f + 10f * S(t * Stride + .35f), 0f, 10f * S(t * .9f));
            for (int k = 0; k < 2; k++)
            {
                string side = k == 0 ? "l" : "r";
                float m = k == 0 ? -1f : 1f, w = k == 0 ? 0f : wave;
                d.Set("arm_" + side, Mathf.Lerp(14f + 6f * j, 6f, w), Mathf.Lerp(-52f * m, 0f, w), Mathf.Lerp(-14f * m, -66f * m, w));
                d.Set("fore_" + side, Mathf.Lerp(22f, 0f, w), Mathf.Lerp(-34f * m, 0f, w), Mathf.Lerp(0f, (-38f - 24f * S(t * 1.6f)) * m, w));
                d.Set("hand_" + side, 0f, 0f, -14f * S(t * 1.6f - .12f) * m * w);
                d.Set("thigh_" + side, 74f, 9f * m, 0f);
                d.Set("shin_" + side, -58f, 0f, 0f);
                d.Set("foot_" + side, 6f, 0f, 0f);
            }
        }

        // ------------------------------------------------------------------ the round

        // u 0 - 1: the middle of the runners, in the builder's frame. Four arches, their tops 52 m from the pond's middle over
        // its corners, their feet 62 m out over its east, south, west and north: rounded only at the foot, so each reads as a bridge.
        public static Vector3 Path(float u)
        {
            float a = -2f * Mathf.PI * u, s = Mathf.Sin(2f * a), h = (Mathf.Sqrt(s * s + .06f) - .245f) / .785f, r = 62f - 10f * h;
            return new Vector3(T.C.x + r * Mathf.Cos(a), 21.5f + 11.5f * h, T.C.y + r * Mathf.Sin(a));
        }

        // Which way it goes there, its level right hand (the pond's side) and its up.
        public static void Way(float u, out Vector3 on, out Vector3 right, out Vector3 up)
        {
            on = (Path(u + .0004f) - Path(u - .0004f)).normalized;
            right = Vector3.Cross(Vector3.up, on).normalized;
            up = Vector3.Cross(on, right);
        }

        static float Speed(float u) => (Path(u + .0004f) - Path(u - .0004f)).magnitude / (.0008f * (float)Period);

        // Twice a round, on the top of an arch (5 s and 25 s), Santa waves down for some five seconds.
        public static float Wave(float t)
        {
            float x = Mathf.Abs(Mathf.Repeat(t + 5f, 20f) - 10f);
            return 1f - Mathf.SmoothStep(0f, 1f, (x - 2.2f) / .8f);
        }

        void Stand(Transform what, float u, float lift, float pitch, float roll)
        {
            Way(u, out var on, out _, out var up);
            what.localPosition = Path(u) + up * (lift * Big);
            what.localRotation = Quaternion.LookRotation(on, up) * Quaternion.Euler(-pitch, 0f, -(Lean + roll));
        }

        void LateUpdate()
        {
            var eye = Camera.main;
            float away = eye == null ? 0f : (eye.transform.position - transform.TransformPoint(new Vector3(T.C.x, 0f, T.C.y))).magnitude;
            bool see = RunUnseen || away < Seen;
            // The sky is empty when one comes to the pond (12-26, the user: "시작하자 마자 무지개가 칠해져 있어"): the bridge is laid
            // from that moment on, each PC's own - after 24 s all see the same. Not under the loading screen.
            if (began < 0.0 && (eye != null || RunUnseen) && away < Near && !LoadingScreenView.Showing) began = Time.timeAsDouble;
            Laid = CheckLaid >= 0f ? CheckLaid : began < 0.0 ? 0f : (float)Math.Min(Time.timeAsDouble - began, 99.0);
            if (see != shown)
            {
                shown = see;
                foreach (var r in drawn) if (r != null) r.enabled = see;
            }
            if (!see) return;
            // the clock may be Unix seconds: wrapped to the round as a double, then a float
            float t = (float)T.Mod(ObstacleClock.Now, Period), u = t / (float)Period;
            float wave = Wave(t), p = t * Stride;
            Stand(sleigh.root, u, .06f * S(p + .3f), 1.2f * S(t * .5f), 2f * S(t * .3f));
            float on = Ahead / (Speed(u) * (float)Period);
            for (int i = 0; i < 4; i++)      // as far ahead as the traces are long, over a top and through a foot
            {
                Stand(deer.root, u + on, .3f + .16f * S(p + .05f), 1.5f * S(p), 1.5f * S(t * .3f + .1f));
                on *= 1f + (Trace - Vector3.Distance(sleigh.root.TransformPoint(Hook), deer.root.TransformPoint(Ring))) / Ahead;
            }
            santa.root.SetPositionAndRotation(sleigh.root.TransformPoint(Seat - new Vector3(0f, SantaHips, 0f)), sleigh.root.rotation);
            Gallop(deer, p);
            Ride(santa, t, wave);
            foreach (var b in riders)
            {
                Pose(b);
                if (!others.TryGetValue(b, out var o)) continue;
                Same(b, o);
                Pose(o);
            }
            Ropes(false, wave);
            glow.position = deer["at_nose"].position;
            float head = Mathf.Repeat(u + 1.5f / (Speed(u) * (float)Period), 1f);      // it begins under the runners' front
            foreach (var m in looks) { m.SetFloat("_Head", head); m.SetFloat("_Now", t); m.SetFloat("_Laid", Laid); }
        }

        // the half takes its body's turns (the same bones in the same order)
        static void Same(Body from, Body to) => Array.Copy(from.turn, to.turn, Mathf.Min(from.turn.Length, to.turn.Length));

        // ------------------------------------------------------------------ the reins

        const int Rings = 14, Sides = 5, Lines = 4;

        void Ropes(bool first, float wave = 0f)
        {
            if (first)
            {
                ropeV = new Vector3[Lines * Rings * Sides];
                ropeN = new Vector3[ropeV.Length];
                var uv = new Vector2[ropeV.Length];
                var tri = new List<int>();
                for (int l = 0; l < Lines; l++)
                    for (int i = 0; i < Rings; i++)
                        for (int s = 0; s < Sides; s++)
                        {
                            int at = (l * Rings + i) * Sides + s, next = (l * Rings + i) * Sides + (s + 1) % Sides;
                            uv[at] = new Vector2(i * .5f, s / (float)Sides);
                            if (i < Rings - 1) tri.AddRange(new[] { at, next, at + Sides, at + Sides, next, next + Sides });
                        }
                ropes.vertices = ropeV;
                ropes.normals = ropeN;
                ropes.uv = uv;
                var along = new Vector4[ropeV.Length];
                for (int i = 0; i < along.Length; i++) along[i] = new Vector4(1f, 0f, 0f, 1f);
                ropes.tangents = along;      // (the leather's normal map needs some)
                ropes.SetTriangles(tri, 0);
                ropes.bounds = new Bounds(new Vector3(T.C.x, 24f, T.C.y), new Vector3(160f, 40f, 160f));
                return;
            }
            Vector3 left = santa["at_hand_l"].position, right = Vector3.Lerp(santa["at_hand_r"].position, left, wave);   // the waving hand gives its line to the other
            Vector3 fl = sleigh["at_front_l"].position, fr = sleigh["at_front_r"].position;
            Vector3 rl = deer["at_ring_l"].position, rr = deer["at_ring_r"].position, cl = deer["at_collar_l"].position, cr = deer["at_collar_r"].position;
            RopeGap = Mathf.Max(Vector3.Distance(fl, rl), Vector3.Distance(fr, rr));
            Rope(0, fl, rl, .30f * Big, .055f * Big);
            Rope(1, fr, rr, .30f * Big, .055f * Big);
            Rope(2, left, cl, .45f * Big, .04f * Big);
            Rope(3, right, cr, .45f * Big, .04f * Big);
            ropes.vertices = ropeV;
            ropes.normals = ropeN;
        }

        void Rope(int line, Vector3 a, Vector3 b, float sag, float thick)
        {
            a = transform.InverseTransformPoint(a);
            b = transform.InverseTransformPoint(b);
            Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized;
            for (int i = 0; i < Rings; i++)
            {
                float k = i / (Rings - 1f), slope = -4f * sag * (1f - 2f * k);
                Vector3 p = Vector3.Lerp(a, b, k) + Vector3.down * (4f * sag * k * (1f - k));
                Vector3 up = Vector3.Cross(b - a + Vector3.up * slope, side).normalized;
                for (int s = 0; s < Sides; s++)
                {
                    float q = 2f * Mathf.PI * s / Sides;
                    int at = (line * Rings + i) * Sides + s;
                    ropeN[at] = side * Mathf.Cos(q) + up * Mathf.Sin(q);
                    ropeV[at] = p + ropeN[at] * thick;
                }
            }
        }

        // ------------------------------------------------------------------ the rainbow's meshes

        Mesh Bridge()
        {
            const int along = 480, across = 8;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<Vector4>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= along; i++)
            {
                float u = i / (float)along;
                Way(u, out _, out var right, out var up);
                for (int j = 0; j <= across; j++)
                {
                    v.Add(Path(u)); n.Add(up); t.Add(new Vector4(right.x, right.y, right.z, 1f)); uv.Add(new Vector2(u, j / (float)across));
                    if (i == along || j == across) continue;
                    int at = i * (across + 1) + j, next = at + across + 1;
                    tri.AddRange(new[] { at, next, at + 1, at + 1, next, next + 1 });
                }
            }
            return Fill("rainbow", v, n, t, uv, null, tri);
        }

        Mesh Powder()
        {
            const int count = 1500;
            var rng = new System.Random(24);
            float R() => (float)rng.NextDouble();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var more = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i < count; i++)
            {
                float u = (i + R()) / count;
                Way(u, out var on, out var right, out var up);
                Vector3 p = Path(u) + right * Mathf.Lerp(-2.2f, 2.2f, R()) + up * Mathf.Lerp(-.2f, .5f, R());
                Vector3 way = right * (R() * 2f - 1f) + up * (R() - .35f) - on * R() * .4f;
                var who = new Vector2(u, R());
                for (int k = 0; k < 4; k++) { v.Add(p); n.Add(way); uv.Add(new Vector2(k & 1, k >> 1)); more.Add(who); }
                int at = i * 4;
                tri.AddRange(new[] { at, at + 2, at + 1, at + 1, at + 2, at + 3 });
            }
            return Fill("powder", v, n, null, uv, more, tri);
        }

        Mesh Quad()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            for (int k = 0; k < 4; k++) { v.Add(Vector3.zero); n.Add(Vector3.up); uv.Add(new Vector2(k & 1, k >> 1)); }
            var m = Fill("nose", v, n, null, uv, null, new List<int> { 0, 2, 1, 1, 2, 3 });
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 2.5f);
            return m;
        }

        Mesh Fill(string label, List<Vector3> v, List<Vector3> n, List<Vector4> t, List<Vector2> uv, List<Vector2> more, List<int> tri)
        {
            var m = Keep(new Mesh { name = "IP santa's " + label });
            m.SetVertices(v);
            m.SetNormals(n);
            if (t != null) m.SetTangents(t);
            m.SetUVs(0, uv);
            if (more != null) m.SetUVs(1, more);
            m.SetTriangles(tri, 0);
            m.bounds = new Bounds(new Vector3(T.C.x, 24f, T.C.y), new Vector3(160f, 40f, 160f));
            m.UploadMeshData(true);
            return m;
        }
    }
}
