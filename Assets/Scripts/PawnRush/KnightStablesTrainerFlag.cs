using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // R1072 12-18 · the training knights' flags (section 3, six: one by each north pad, one by each south pad). The user,
    // a picture of one by a knight's plinth: "나이트 전투말 깃발 연출이 밋밋하고 모델링도 제대로 잘 안됐어 알아서 연출과
    // 효과를 멋있게 해봐".
    //
    // Before: a cream board (Z2_R18_trainer_flag_cloth, 0.8 x 0.5 m) that jumped from 1.2 m to 3.2 m up its pole for the
    // 0.8 s before the knight leapt from that pad, and back down. Now (the pole model Z2_R17 kept):
    //   - a swallowtail war flag of cloth, 1.3 x 0.72 m: crimson with a gold border and a gold knight's head, made here
    //     (the picture drawn in code, its swallowtail cut out of it), on two brass rings round the pole, with a halyard
    //     running from the pole's top down to a cleat;
    //   - while it waits it hangs limp in folds against the pole, swaying a little;
    //   - hoisted (KnightStablesTimes.Flag): run up in 0.28 s, bouncing on its stop, and at the top it cracks open - a
    //     whip running out to its tails - and flies, a wave running down it, until the knight has leapt; then lowered over
    //     0.9 s, going limp again;
    //   - as it cracks open: the dust of the yard shaken off it downwind, and a glint off the pole's gold top.
    // Pictures only, on each knight's own ride clock (TrainingKnight.FlagState) like the flag's height: nothing judged,
    // nothing on the network.
    [DefaultExecutionOrder(1100)]
    public sealed class KnightStablesTrainerFlag : MonoBehaviour, IStablesPicture
    {
        public static bool On = true;

        const float L = 1.3f, H = .72f, Hoist = .07f;   // the cloth's length out from the pole, its height, the pole's gap
        const int NX = 22, NY = 10;
        const float PoleTop = 3.8f, Cleat = 1.05f;      // the pole's top over its foot (KnightStablesBuilder.Flag), the cleat

        sealed class One
        {
            public TrainingKnight knight;
            public bool north;
            public Transform flag;                       // the builder's flag (TrainingKnight moves it up and down)
            public Vector3 foot;                         // the pole's foot in the flag's parent's space
            public Mesh mesh;
            public Renderer drawn;
            public Vector3[] now;
            public float phase, lastSnap = -1f;
            public Transform ropeUp, ropeDown;
        }

        readonly List<One> flags = new List<One>();
        readonly List<Object> made = new List<Object>();
        ParticleSystem dust, glint;
        Material cloth;

        public int Count => flags.Count;
        public int Snaps { get; private set; }

        public static KnightStablesTrainerFlag Make(Transform content)
        {
            if (!On || content == null) return null;
            var scope = content.parent != null ? content.parent : content;
            var knights = scope.GetComponentsInChildren<TrainingKnight>(true);
            if (knights.Length == 0) return null;
            var go = new GameObject("KS trainer's flags (cloth)");
            go.transform.SetParent(content, false);
            var f = go.AddComponent<KnightStablesTrainerFlag>();
            f.Set(content, scope, knights);
            if (f.flags.Count == 0) { DestroyImmediate(go); return null; }
            return f;
        }

        void Set(Transform content, Transform scope, TrainingKnight[] knights)
        {
            cloth = ClothLook();
            var ring = RingLook();
            var rope = Arena.Lit("M_StablesFlagHalyard", Arena.Hex("#5A4632"), 0f, .9f);
            foreach (var t in scope.GetComponentsInChildren<Transform>(true))
            {
                const string Name = "KS trainer's flag ";
                if (!t.name.StartsWith(Name, System.StringComparison.Ordinal)) continue;
                // "KS trainer's flag N 1" (the flag), "... pole", "... cloth"
                var rest = t.name.Substring(Name.Length).Split(' ');
                if (rest.Length == 3 && rest[2] == "cloth")
                {
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
                    continue;
                }
                if (rest.Length != 2 || !int.TryParse(rest[1], out int k)) continue;
                TrainingKnight knight = null;
                foreach (var kn in knights) if (kn.Index == k - 1) knight = kn;
                if (knight == null) continue;
                var one = new One
                {
                    knight = knight,
                    north = rest[0] == "N",
                    flag = t,
                    foot = new Vector3(t.localPosition.x, 0f, t.localPosition.z),
                    phase = k * 1.7f + (rest[0] == "N" ? 0f : .9f),
                };
                Build(one, ring, rope);
                flags.Add(one);
            }
            // the cream board the dressing hung on each (Z2_R18): gone under the cloth
            int hidden = 0;
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
                for (var p = r.transform; p != null && p != content; p = p.parent)
                    if (p.name.StartsWith("Z2_R18_trainer_flag_cloth", System.StringComparison.Ordinal)) { r.forceRenderingOff = true; hidden++; break; }
            dust = Dust();
            glint = Glint();
            foreach (var one in flags) Pose(one, 0.0, false);
            Debug.Log("[나이트 마구간 조련사 깃발] 깃발 " + flags.Count + "개 · 예전 천 모델 조각 " + hidden + "개 끔");
        }

        // ------------------------------------------------------------------ the cloth, its rings and the halyard

        void Build(One one, Material ring, Material rope)
        {
            int nv = (NX + 1) * (NY + 1);
            var uv = new Vector2[nv * 2];
            var tris = new List<int>(NX * NY * 12);
            for (int side = 0; side < 2; side++)
                for (int j = 0; j <= NY; j++)
                    for (int i = 0; i <= NX; i++)
                        uv[side * nv + j * (NX + 1) + i] = new Vector2((float)i / NX, (float)j / NY);
            for (int j = 0; j < NY; j++)
                for (int i = 0; i < NX; i++)
                {
                    int a = j * (NX + 1) + i, b = a + 1, c = a + NX + 1, d = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d });                              // the front (+z)
                    tris.AddRange(new[] { nv + a, nv + b, nv + c, nv + b, nv + d, nv + c });   // the back
                }
            var mesh = new Mesh { name = "KS trainer's flag cloth" };
            one.now = new Vector3[nv * 2];
            mesh.vertices = one.now;
            mesh.uv = uv;
            mesh.SetTriangles(tris, 0);
            mesh.MarkDynamic();
            made.Add(mesh);
            one.mesh = mesh;

            var go = new GameObject(one.flag.name + " cloth (picture)");
            go.transform.SetParent(one.flag, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = cloth;
            r.shadowCastingMode = ShadowCastingMode.On;
            one.drawn = r;

            // two brass rings round the pole at the cloth's top and foot
            foreach (float y in new[] { H * .5f - .03f, -H * .5f + .03f })
            {
                var c = YardKit.Cylinder(one.flag, one.flag.name + " ring", new Vector3(0f, y, 0f), Vector3.up, .15f, .045f, ring, YardKit.Solid.None);
                foreach (var col in c.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
            }
            // the halyard: from the pole's top down to the top ring, and from the foot ring down to the cleat
            one.ropeUp = Rope(one.flag.parent, one.flag.name + " halyard up", rope);
            one.ropeDown = Rope(one.flag.parent, one.flag.name + " halyard down", rope);
            var cleat = YardKit.Box(one.flag.parent, one.flag.name + " cleat", one.foot + new Vector3(.065f, Cleat, 0f), new Vector3(.04f, .16f, .05f), ring, YardKit.Solid.None);
            foreach (var col in cleat.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
        }

        static Transform Rope(Transform parent, string name, Material look)
        {
            var go = YardKit.Cylinder(parent, name, Vector3.zero, Vector3.up, .014f, 1f, look, YardKit.Solid.None);
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
            var r = go.GetComponentInChildren<Renderer>();
            if (r != null) r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        // a rope of the cylinder's thickness from a to b (both in its parent's space)
        static void Stretch(Transform rope, Vector3 a, Vector3 b)
        {
            if (rope == null) return;
            var d = b - a;
            float len = d.magnitude;
            rope.gameObject.SetActive(len > .02f);
            if (len <= .02f) return;
            rope.localPosition = (a + b) * .5f;
            rope.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
            var s = rope.localScale;
            rope.localScale = new Vector3(s.x, len * .5f, s.z);   // the primitive is 2 m long
        }

        // ------------------------------------------------------------------ each frame (Play) and each picture (Edit)

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            foreach (var one in flags) Pose(one, 0.0, true);
        }

        public void PosePicture(double time)
        {
            if (Application.isPlaying) return;
            if (dust != null) dust.Clear(true);
            if (glint != null) glint.Clear(true);
            foreach (var one in flags)
            {
                Pose(one, time, false);
                // the crack's dust and glint as they are that long after it
                float h = one.knight.FlagState(time, one.north, out float snap);
                if (snap >= 0f && snap < 1.4f && h > .9f)
                {
                    var state = Random.state;
                    Random.InitState(1218 + (int)(one.phase * 100f));
                    Crack(one);
                    Random.state = state;
                    if (dust != null) dust.Simulate(snap, true, false, false);
                    if (glint != null) glint.Simulate(snap, true, false, false);
                }
            }
        }

        readonly Vector2[] foldUp = new Vector2[NY + 1], waveUp = new Vector2[NY + 1];

        void Pose(One one, double time, bool play)
        {
            if (one.knight == null || one.flag == null) return;
            float h = one.knight.FlagState(time, one.north, out float snap);
            float t = play ? (float)(ObstacleClock.Now % 3600.0) : (float)time;
            if (play)
            {
                if (one.lastSnap < 0f && snap >= 0f && snap < .3f) { Crack(one); Snaps++; }
                one.lastSnap = snap;
            }

            // the halyard, on the pole's east face
            var at = one.flag.localPosition;
            var side = new Vector3(.06f, 0f, 0f);
            Stretch(one.ropeUp, one.foot + side + new Vector3(0f, PoleTop - .04f, 0f), new Vector3(one.foot.x, at.y + H * .5f, one.foot.z) + side);
            Stretch(one.ropeDown, new Vector3(one.foot.x, at.y - H * .5f, one.foot.z) + side, one.foot + side + new Vector3(0f, Cleat + .06f, 0f));
            if (play && !SeenNow.Is(one.drawn)) return;   // the cloth is a function of the clock: nothing to catch up on

            // how much it flies: limp while it waits and while it runs up; open from the crack, falling limp as it is
            // lowered
            float w = snap < 0f ? .1f + .15f * Mathf.Clamp01(h) : .1f + .9f * Mathf.Clamp01(h);
            float limp = 1f - w;
            // the bend of the hanging cloth: an arc whose curvature grows as it goes limp
            float k = limp * 1.45f;
            float om = 2f * Mathf.PI * 2.1f;
            int nv = (NX + 1) * (NY + 1);
            // R1232: nearly all of it is the same all the way up a column (0.46 ms a frame when every vertex worked it out);
            // the two waves that also run up the cloth are put together from their parts along it and up it
            for (int j = 0; j <= NY; j++)
            {
                float v = (float)j / NY;
                foldUp[j] = new Vector2(Mathf.Sin(v * 1.5f), Mathf.Cos(v * 1.5f));
                waveUp[j] = new Vector2(Mathf.Sin(v * .9f), Mathf.Cos(v * .9f));
            }
            float sway = .05f * Mathf.Sin(t * 1.3f + one.phase);
            for (int i = 0; i <= NX; i++)
            {
                float u = (float)i / NX;
                float sx, sy;
                if (k < 1e-3f) { sx = u * L; sy = 0f; }
                else { sx = L * Mathf.Sin(k * u) / k; sy = -L * (1f - Mathf.Cos(k * u)) / k; }
                float foldAt = u * 13f + one.phase, waveAt = t * om - u * 7.5f + one.phase;
                float foldSin = Mathf.Sin(foldAt), foldCos = Mathf.Cos(foldAt), waveSin = Mathf.Sin(waveAt), waveCos = Mathf.Cos(waveAt);
                float quick = .35f * Mathf.Sin(t * om * 1.9f - u * 12f + one.phase * 1.3f), reach = w * .15f * Mathf.Pow(u, 1.3f);
                float lift = sy + w * .025f * u * Mathf.Sin(t * om * .7f - u * 6f + one.phase);
                float whip = 0f, tug = 0f;
                // the crack: a whip running out from the pole in 0.3 s, dying away
                if (snap >= 0f && snap < .6f)
                {
                    float crest = snap / .3f, d = (u - crest) / .18f;
                    whip = .3f * Mathf.Exp(-d * d) * Mathf.Exp(-snap * 3.5f) * (.4f + u);
                    tug = .06f * Mathf.Exp(-snap * 8f) * u;
                }
                for (int j = 0; j <= NY; j++)
                {
                    // folds while it hangs, swaying slowly; the flying wave, running out to the tails
                    float fold = foldSin * foldUp[j].y + foldCos * foldUp[j].x, wave = waveSin * waveUp[j].y + waveCos * waveUp[j].x + quick;
                    int a = j * (NX + 1) + i;
                    one.now[a] = one.now[nv + a] = new Vector3(Hoist + sx - w * .05f * u * Mathf.Abs(wave) + tug, ((float)j / NY - .5f) * H + lift,
                        limp * (.07f * fold + sway) * u + reach * wave + whip);
                }
            }
            one.mesh.vertices = one.now;
            one.mesh.RecalculateNormals();
            one.mesh.RecalculateBounds();
        }

        // ------------------------------------------------------------------ the crack: dust off the cloth, a glint on top

        void Crack(One one)
        {
            var f = one.flag;
            var downwind = f.TransformDirection(Vector3.right);
            if (dust != null)
            {
                var sand = new Color(.86f, .74f, .56f, .34f);
                for (int i = 0; i < 18; i++)
                {
                    float u = Random.Range(.1f, 1f), v = Random.Range(0f, 1f);
                    var p = f.TransformPoint(new Vector3(Hoist + u * L, (v - .5f) * H, Random.Range(-.05f, .05f)));
                    var vel = downwind * Random.Range(.6f, 1.8f) * (.5f + u) + Vector3.up * Random.Range(.05f, .45f)
                              + f.TransformDirection(Vector3.forward) * Random.Range(-.5f, .5f);
                    dust.Emit(new ParticleSystem.EmitParams
                    {
                        position = p, velocity = vel, startColor = sand,
                        startSize = Random.Range(.22f, .48f), startLifetime = Random.Range(.8f, 1.4f),
                        rotation = Random.Range(0f, 360f),
                    }, 1);
                }
            }
            if (glint != null)
            {
                var top = f.parent != null ? f.parent.TransformPoint(one.foot + new Vector3(0f, PoleTop + .05f, 0f)) : f.position;
                glint.Emit(new ParticleSystem.EmitParams
                {
                    position = top, velocity = Vector3.zero, startColor = new Color(1f, .86f, .55f, 1f),
                    startSize = .55f, startLifetime = .22f, rotation = Random.Range(0f, 45f),
                }, 1);
            }
        }

        // ------------------------------------------------------------------ looks

        // The war flag's picture: crimson, a woven grain, a gold border and a gold knight's head outlined dark, the
        // swallowtail cut out (alpha); u along the cloth from the pole, v up it.
        Material ClothLook()
        {
            const int W = 512, Ht = 256;
            var tex = new Texture2D(W, Ht, TextureFormat.RGBA32, true) { name = "KS trainer's flag", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            var px = new Color32[W * Ht];
            var field = new Color(.56f, .07f, .08f);
            var gold = new Color(.93f, .7f, .26f);
            var dark = new Color(.24f, .03f, .04f);
            for (int y = 0; y < Ht; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + .5f) / W, v = (y + .5f) / Ht;
                    float notch = .27f * (1f - Mathf.Abs(v - .5f) * 2f);   // the swallowtail: cut back to 0.27 at the middle
                    float a = u > 1f - notch ? 0f : 1f;
                    float edge = Mathf.Min(Mathf.Min(v, 1f - v) * H, u * L, (1f - notch - u) * L);   // metres to the nearest edge
                    var c = field;
                    // the weave: fine threads both ways, and a slow mottle
                    float weave = .06f * Mathf.Sin(x * 2.1f) * Mathf.Sin(y * 2.3f) + .08f * (Mathf.PerlinNoise(u * 9f, v * 5f) - .5f);
                    c *= 1f + weave;
                    if (edge < .055f) c = gold * (1f + weave * .6f);
                    else if (edge < .068f) c = dark;
                    // the knight's head in the hoist half, outlined (12-18 2nd: an angular head over crossed swords was
                    // tried and the user kept this one - "전이 더 낫다")
                    float ex = (u * L - .22f) / .5f, ey = (v * H - .07f) / .58f;
                    if (Knight(ex, ey, 1.08f)) c = Knight(ex, ey, 1f) ? gold * (1f + weave * .5f) : dark;
                    if (Knight(ex, ey, 1f) && (ex - .67f) * (ex - .67f) + (ey - .72f) * (ey - .72f) * .5f < .0011f) c = dark;   // its eye
                    px[y * W + x] = new Color(c.r, c.g, c.b, a);
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            made.Add(tex);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(shader) { name = "KS trainer's flag cloth", enableInstancing = true };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", .18f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", .5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            made.Add(m);
            return m;
        }

        static Material RingLook()
        {
            var m = Arena.Lit("M_StablesFlagBrass", Arena.Hex("#C9962E"), 0f, .35f);
            return m;
        }

        // A chess knight's head and neck facing the fly (x right), in a unit box; `grow` scales it about its middle (an
        // outline drawn a little bigger under it).
        static readonly Vector2[] Shape =
        {
            new Vector2(.12f, 0f), new Vector2(.88f, 0f), new Vector2(.88f, .1f), new Vector2(.74f, .16f),
            new Vector2(.7f, .3f), new Vector2(.74f, .42f), new Vector2(.86f, .5f), new Vector2(.96f, .58f),
            new Vector2(.97f, .67f), new Vector2(.9f, .74f), new Vector2(.72f, .81f), new Vector2(.64f, .9f),
            new Vector2(.62f, 1f), new Vector2(.53f, .9f), new Vector2(.45f, .96f), new Vector2(.41f, .86f),
            new Vector2(.28f, .78f), new Vector2(.19f, .62f), new Vector2(.17f, .45f), new Vector2(.21f, .3f),
            new Vector2(.26f, .17f), new Vector2(.12f, .1f),
        };

        static bool Knight(float x, float y, float grow)
        {
            x = .5f + (x - .5f) / grow;
            y = .5f + (y - .5f) / grow;
            if (x < 0f || x > 1f || y < 0f || y > 1f) return false;
            bool inside = false;
            for (int i = 0, j = Shape.Length - 1; i < Shape.Length; j = i++)
            {
                Vector2 a = Shape[i], b = Shape[j];
                if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        ParticleSystem Dust()
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            var ps = Particles("KS trainer's flags dust", 200, out var r);
            var main = ps.main;
            main.gravityModifier = -.01f;
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.6f;
            drag.multiplyDragByParticleSize = false;
            drag.multiplyDragByParticleVelocity = false;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .1f), new GradientAlphaKey(0f, 1f) });
            fade.color = grad;
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .5f), new Keyframe(1f, 1.8f)));
            r.renderMode = ParticleSystemRenderMode.Billboard;
            var m = new Material(shader) { name = "KS trainer's flags dust", mainTexture = Soft(false) };
            made.Add(m);
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        // A short four-pointed glint on the pole's gold top, additive.
        ParticleSystem Glint()
        {
            var shader = Shader.Find(LitMaterials.ParticlesUnlitName);
            if (shader == null) return null;
            var ps = Particles("KS trainer's flags glint", 12, out var r);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .3f), new Keyframe(.25f, 1f), new Keyframe(1f, 0f)));
            r.renderMode = ParticleSystemRenderMode.Billboard;
            var m = new Material(shader) { name = "KS trainer's flags glint", mainTexture = Soft(true) };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", m.mainTexture);
            LitMaterials.MakeTransparent(m, true, (int)RenderQueue.Transparent + 6);
            made.Add(m);
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        ParticleSystem Particles(string name, int most, out ParticleSystemRenderer r)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.maxParticles = most;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            r = go.GetComponent<ParticleSystemRenderer>();
            ps.Play();
            return ps;
        }

        // a soft round puff, or (star) a thin four-pointed glint
        Texture2D Soft(bool star)
        {
            const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = star ? "KS flag glint" : "KS flag dust", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + .5f) / N * 2f - 1f, dy = (y + .5f) / N * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a *= a;
                    if (star)
                    {
                        float ray = Mathf.Exp(-Mathf.Abs(dx) * 30f) + Mathf.Exp(-Mathf.Abs(dy) * 30f);
                        a = Mathf.Clamp01(Mathf.Pow(Mathf.Clamp01(1f - r), 6f) + ray * Mathf.Clamp01(1f - r) * .8f);
                    }
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            t.SetPixels32(px);
            t.Apply(false, true);
            made.Add(t);
            return t;
        }

        void OnDestroy()
        {
            foreach (var o in made)
            {
                if (o == null) continue;
                if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
            }
            made.Clear();
        }
    }
}
