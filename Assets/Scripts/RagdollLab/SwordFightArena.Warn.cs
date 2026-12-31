using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 12-06 (사용자 "2분 후에 판이 떨어지는 효과를 교체 … 지금 있는 시스템에서 더 잘보이게 효과를 넣어줘", then "유령 기물은
    /// 빼주고", then "빨간색 예고를 그래픽을 더 좋게 만들어"): the passes stay as they were (R149: the squares glow and
    /// tremble, then drop onto the desk) without the big ghost piece that glided over them; on top (the frame and the
    /// cracks painted on the square, so they stay red on the pale maple too; the curtain and the embers added as light in
    /// the air):
    /// <list type="bullet">
    /// <item>a warned square wears a frame of light on its top: a hot yellow-white line just inside its edge with a red-orange
    /// glow round it, brighter corner brackets and a band of caution stripes inside; it pulses with the square's own
    /// quickening glow;</item>
    /// <item>glowing cracks spread across the square from one point as the drop nears (two crack patterns, four turns, so
    /// neighbours differ) and fall with it, cooling;</item>
    /// <item>a curtain of light stands up round its sides in shimmering rays, rising as the drop nears, and embers float up
    /// from its seams, more and more;</item>
    /// <item>on the drop the curtain shoots up and the frame flashes where the square was, then both fade (MarkFade); the
    /// square breaks loose with a burst: wood chips and a few embers flying out of its seams, a puff of dust rolling out
    /// along the board's top.</item>
    /// </list>
    /// Every PC draws these from the plan (warn / drop times), nothing on the wire. A late joiner sees no burst for a
    /// square that fell long ago.
    /// </summary>
    public sealed partial class SwordFightArena
    {
        /// <summary>Draw the frame, the cracks, the curtain and the embers on warned squares.</summary>
        public static bool WarnMarks = true;
        /// <summary>The curtain's height (m) at the end of the warning (it starts at a quarter of it).</summary>
        public static float WarnCurtain = 1.1f;
        /// <summary>Seconds the frame and the curtain take to fade after the drop.</summary>
        public static float MarkFade = 0.45f;
        /// <summary>Embers a second rising from one square at the end of its warning (none at its start).</summary>
        public static float WarnSparks = 14f;
        /// <summary>Seconds the cracks keep glowing on the falling square.</summary>
        public static float CrackCool = 0.7f;
        /// <summary>What one square's drop throws: wood chips, embers, dust puffs at the board's top.</summary>
        public static int DropChips = 16, DropEmbers = 6, DropPuffs = 10;

        static readonly Color WarnHot = SwordFightShapes.Hex("#ffd98a"), WarnRed = SwordFightShapes.Hex("#ff4a1c"),
            WarnDeep = SwordFightShapes.Hex("#c81e0a");
        const int CrackStages = 5, CrackLooks = 2;

        sealed class Mark
        {
            public GameObject root;
            public Transform curtain, crack;
            public Material frameMat, curtainMat, crackMat;
            public int look, stage = -1;
            public float sparks;
        }

        Texture2D frameTex, curtainTex, chipTex, sparkTex;
        Texture2D[,] crackTex;
        Mesh frameMesh, curtainMesh, crackMesh;
        ParticleSystem chips, sparks;

        /// <summary>The marks over <paramref name="s"/> at <paramref name="clock"/>, following its tremble
        /// (<paramref name="jit"/>); the burst the first frame it is seen dropping.</summary>
        void StepMark(Square s, double clock, float jit)
        {
            float a = 0f, rise = 0f, crackA = 0f, u = 0f, pulse = 0f;
            bool warning = false;
            if (!double.IsNaN(s.drop))
            {
                if (clock >= s.warn && clock < s.drop)
                {
                    warning = true;
                    float age = (float)(clock - s.warn);
                    u = age / (float)(s.drop - s.warn);
                    // The square's own pulse (Step's glow): faster and faster, never quite off.
                    pulse = 0.5f + 0.5f * Mathf.Sin(age * (5f + u * 18f) * Mathf.PI);
                    a = Mathf.Clamp01(age / 0.15f) * (0.55f + 0.45f * pulse);
                    rise = Mathf.Lerp(0.25f, 1f, u);
                    crackA = Mathf.Clamp01((u - 0.15f) / 0.15f) * (0.6f + 0.4f * pulse);
                }
                else if (clock >= s.drop)
                {
                    float f = (float)(clock - s.drop);
                    a = Mathf.Max(0f, 1f - f / Mathf.Max(0.05f, MarkFade));
                    rise = 1f + f * 4f;
                    u = 1f;
                    crackA = Mathf.Max(0f, 1f - f / Mathf.Max(0.05f, CrackCool));
                    if (!s.burst)
                    {
                        s.burst = true;
                        if (f < 0.3f) DropBurst(s);
                    }
                }
            }
            if (!WarnMarks || (a <= 0f && crackA <= 0f))
            {
                if (s.mark != null)
                {
                    if (s.mark.root.activeSelf) s.mark.root.SetActive(false);
                    if (s.mark.crack.gameObject.activeSelf) s.mark.crack.gameObject.SetActive(false);
                }
                return;
            }
            var m = s.mark ?? (s.mark = NewMark(s));

            bool framed = a > 0f;
            if (m.root.activeSelf != framed) m.root.SetActive(framed);
            if (framed)
            {
                m.root.transform.localPosition = new Vector3(s.home.x + jit, 0f, s.home.z - jit);
                m.curtain.localScale = new Vector3(1f, WarnCurtain * rise, 1f);
                m.frameMat.color = new Color(1f, 1f, 1f, a);
                // The rays drift round the square and flicker a little, as heat does.
                float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 23f + s.cell * 1.7f) * Mathf.Sin(Time.time * 9f + s.cell);
                m.curtainMat.color = new Color(1f, 1f, 1f, a * 0.8f * flicker);
                m.curtainMat.mainTextureOffset = new Vector2(Time.time * 0.06f + s.cell * 0.37f, 0f);
            }

            // The cracks ride the square (they are its own) and grow in steps with the warning.
            bool cracked = crackA > 0f && s.t.gameObject.activeInHierarchy;
            if (m.crack.gameObject.activeSelf != cracked) m.crack.gameObject.SetActive(cracked);
            if (cracked)
            {
                int stage = Mathf.Clamp(Mathf.CeilToInt((u - 0.15f) / 0.85f * CrackStages) - 1, 0, CrackStages - 1);
                if (stage != m.stage)
                {
                    m.stage = stage;
                    m.crackMat.mainTexture = crackTex[m.look, stage];
                }
                m.crackMat.color = new Color(1f, 1f, 1f, crackA);
            }

            if (warning && WarnSparks > 0f)
            {
                m.sparks += WarnSparks * u * u * Time.deltaTime;
                if (m.sparks >= 1f) RiseSparks(s, (int)m.sparks, jit);
                m.sparks -= (int)m.sparks;
            }
        }

        /// <summary>The marks' textures and meshes, made once while the arena is built (the cracks take a moment to draw:
        /// not at 2:00 in the middle of a fight).</summary>
        void WarmMarks()
        {
            float side = cell - 0.04f;
            if (frameTex == null)
            {
                frameTex = Own(FrameTexture());
                curtainTex = Own(CurtainTexture());
                crackTex = new Texture2D[CrackLooks, CrackStages];
                for (int k = 0; k < CrackLooks; k++)
                {
                    var stages = CrackTextures(k);
                    for (int n = 0; n < CrackStages; n++) crackTex[k, n] = Own(stages[n]);
                }
                frameMesh = Own(FlatSquare(side, 0.015f));
                crackMesh = Own(FlatSquare(side * 0.96f, 0f));
                curtainMesh = Own(OpenBox(side * 1.02f));
            }
        }

        /// <summary>Drop the marks' textures, meshes and particles (Clear destroys them, at the end of the frame: a Build
        /// in the same frame must make new ones).</summary>
        void ForgetMarks()
        {
            frameTex = curtainTex = chipTex = sparkTex = null;
            crackTex = null;
            frameMesh = curtainMesh = crackMesh = null;
            chips = sparks = null;
            holeMat = null;
        }

        /// <summary>R1199: the warned squares' marks to the warm-up behind the loading screen (SwordFightPrewarm): their
        /// pictures are made with the arena (WarmMarks), but nothing had drawn them before the board's first warning.</summary>
        internal void PrewarmMarks(System.Action<Material, Mesh> draw)
        {
            if (root == null) return;
            WarmMarks();
            draw(Paint("Warn frame", frameTex, 3090), frameMesh);
            draw(Light("Warn curtain", curtainTex, 3095), curtainMesh);
            draw(Paint("Warn cracks", crackTex[0, 0], 3085), crackMesh);
            draw(HoleMaterial(), frameMesh);   // R1237
        }

        Mark NewMark(Square s)
        {
            WarmMarks();
            var m = new Mark { root = new GameObject($"Warn mark {s.t.name}"), look = s.cell / 4 % CrackLooks };
            m.root.transform.SetParent(root, false);
            m.frameMat = Paint("Warn frame", frameTex, 3090);
            m.curtainMat = Light("Warn curtain", curtainTex, 3095);
            m.crackMat = Paint("Warn cracks", crackTex[m.look, 0], 3085);
            foreach (var (name, mesh, mat, parent) in new[]
                     { ("Frame", frameMesh, m.frameMat, m.root.transform), ("Curtain", curtainMesh, m.curtainMat, m.root.transform), ("Cracks", crackMesh, m.crackMat, s.t) })
            {
                var go = SwordFightShapes.MeshObject(name, mesh, mat, parent);
                var r = go.GetComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (name == "Curtain") m.curtain = go.transform;
                if (name == "Cracks")
                {
                    m.crack = go.transform;
                    // On the square's top (its origin is 0.3 below it), a quarter turn per square so neighbours differ.
                    m.crack.localPosition = new Vector3(0f, 0.3f + 0.012f, 0f);
                    m.crack.localRotation = Quaternion.Euler(0f, 90f * (s.cell % 4), 0f);
                    go.SetActive(false);
                }
            }
            return m;
        }

        /// <summary>A material that paints its texture over what is under it (the sprite shader: both faces, no light).</summary>
        Material Paint(string name, Texture tex, int queue) =>
            Own(new Material(Shader.Find("Sprites/Default")) { name = name, mainTexture = tex, renderQueue = queue });

        /// <summary>A material that adds light (URP's particle shader, additive), or the sprite one where that shader is
        /// missing. The texture carries the colour; the material's alpha is how strong.</summary>
        Material Light(string name, Texture tex, int queue)
        {
            var m = LitMaterials.NewAdditiveParticles(tex, Color.white) ?? new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
            m.name = name;
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);   // both faces (the curtain is seen from in and out)
            m.renderQueue = queue;
            return Own(m);
        }

        /// <summary>Embers floating up from a warned square's seams.</summary>
        void RiseSparks(Square s, int count, float jit)
        {
            if (root == null) return;
            if (sparks == null) sparks = SparkSystem();
            float half = (cell - 0.04f) / 2f;
            Vector3 mid = root.TransformPoint(new Vector3(s.home.x + jit, 0f, s.home.z - jit));
            for (int n = 0; n < count; n++)
            {
                Vector3 edge = Rim(half);
                var dir = new Vector3(edge.x, 0f, edge.z).normalized;
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = mid + new Vector3(edge.x, 0.02f, edge.z),
                    velocity = dir * Random.Range(0.05f, 0.25f) + Vector3.up * Random.Range(0.5f, 1.3f),
                    startSize = Random.Range(0.035f, 0.075f),
                    startLifetime = Random.Range(0.5f, 0.95f),
                    startColor = Color.Lerp(WarnHot, WarnRed, Random.value),
                }, 1);
            }
        }

        /// <summary>A square breaking loose: chips of its wood and a few embers out of its seams, dust rolling out along
        /// the board's top.</summary>
        void DropBurst(Square s)
        {
            if (root == null) return;
            if (chips == null) chips = ChipSystem();
            if (deskDust == null) deskDust = DustSystem("Desk dust", -0.02f, 0.2f, true);
            float half = (cell - 0.04f) / 2f;
            Vector3 mid = root.TransformPoint(new Vector3(s.home.x, 0f, s.home.z));
            for (int n = 0; n < DropChips + DropEmbers; n++)
            {
                bool ember = n >= DropChips;
                Vector3 edge = Rim(half);
                var dir = new Vector3(edge.x, 0f, edge.z).normalized;
                Color wood = s.wood * Random.Range(0.6f, 1f);
                wood.a = 1f;
                chips.Emit(new ParticleSystem.EmitParams
                {
                    position = mid + edge + Vector3.up * Random.Range(-0.1f, 0.02f),
                    velocity = dir * Random.Range(1.2f, 3.2f) + Vector3.up * Random.Range(ember ? 2.5f : 1.5f, ember ? 5f : 4f),
                    startSize = ember ? Random.Range(0.04f, 0.08f) : Random.Range(0.07f, 0.18f),
                    startLifetime = ember ? Random.Range(0.6f, 1.1f) : Random.Range(1.3f, 2f),
                    startColor = ember ? new Color(1f, Random.Range(0.45f, 0.7f), 0.2f, 1f) : wood,
                    rotation = Random.Range(0f, 360f),
                    angularVelocity = Random.Range(-720f, 720f),
                }, 1);
            }
            Color dust = SwordFightShapes.Hex("#6e5e4e");
            for (int n = 0; n < DropPuffs; n++)
            {
                float a = n / (float)Mathf.Max(1, DropPuffs) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float rim = half / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z));
                deskDust.Emit(new ParticleSystem.EmitParams
                {
                    position = mid + dir * rim + Vector3.up * 0.05f,
                    velocity = dir * Random.Range(0.8f, 1.8f) + Vector3.up * Random.Range(0.1f, 0.5f),
                    startSize = Random.Range(0.4f, 0.8f),
                    startLifetime = Random.Range(0.9f, 1.5f),
                    startColor = new Color(dust.r, dust.g, dust.b, Random.Range(0.35f, 0.55f)),
                    rotation = Random.Range(0f, 360f),
                }, 1);
            }
        }

        /// <summary>Flying flecks (wood chips, embers): falling, spinning, fading at the end of their life.</summary>
        ParticleSystem ChipSystem()
        {
            if (chipTex == null) chipTex = Own(ChipTexture());
            return Flecks("Drop chips", 1200, 1f, Own(new Material(Shader.Find("Sprites/Default")) { name = "Drop chips", mainTexture = chipTex }));
        }

        /// <summary>The warning's embers: soft dots of light drifting up, fading out.</summary>
        ParticleSystem SparkSystem()
        {
            if (sparkTex == null) sparkTex = Own(SparkTexture());
            return Flecks("Warn sparks", 1500, -0.15f, Light("Warn sparks", sparkTex, 3100));
        }

        ParticleSystem Flecks(string name, int most, float gravity, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = most;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>The frame, in its own colours (alpha = how much light): a hot line just inside the edge with a red glow
        /// either side, brighter corner brackets, a band of caution stripes inside, a faint red fill.</summary>
        static Texture2D FrameTexture()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Warn frame", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float d = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));   // 0 at the rim, 0.5 at the middle
                    float line = Mathf.Exp(-Sq((d - 0.035f) / 0.009f));
                    float glow = Mathf.Exp(-d * 13f) * 0.9f;
                    // Corner brackets: the line runs thicker and brighter for the first fifth of each side from a corner.
                    bool corner = Mathf.Min(u, 1f - u) < 0.2f && Mathf.Min(v, 1f - v) < 0.2f;
                    if (corner) line = Mathf.Max(line, Mathf.Exp(-Sq((d - 0.04f) / 0.02f)));
                    // Caution stripes: a band inside the frame, stripes slanting at 45 degrees.
                    float band = Mathf.Clamp01((d - 0.075f) / 0.01f) * Mathf.Clamp01((0.15f - d) / 0.01f);
                    float stripe = Mathf.Clamp01((Mathf.Abs(Mathf.Repeat((u + v) * 9f, 1f) - 0.5f) - 0.2f) * 12f);
                    float fill = 0.1f;
                    float hot = line;
                    float red = Mathf.Max(glow, band * stripe * 0.7f, fill);
                    float a = Mathf.Clamp01(hot + red);
                    Color c = a > 0f ? (WarnHot * hot + Color.Lerp(WarnDeep, WarnRed, glow) * red) / Mathf.Max(1e-4f, hot + red) : Color.black;
                    c.a = a;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        /// <summary>The curtain: rays of light of uneven strength round its sides (u repeats), bright at its foot, gone at
        /// its top (v up).</summary>
        static Texture2D CurtainTexture()
        {
            const int w = 64, h = 32;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Warn curtain", wrapMode = TextureWrapMode.Repeat };
            t.wrapModeV = TextureWrapMode.Clamp;
            for (int x = 0; x < w; x++)
            {
                float s = x / (float)w * Mathf.PI * 2f;
                float ray = 0.55f + 0.25f * Mathf.Sin(s * 3f + 0.7f) + 0.2f * Mathf.Sin(s * 7f + 2.1f) * Mathf.Sin(s * 5f + 0.4f);
                for (int y = 0; y < h; y++)
                {
                    float v = (y + 0.5f) / h;
                    float body = (1f - v) * (1f - v) * Mathf.Lerp(1f, ray, Mathf.Clamp01(v * 3f));
                    float foot = Mathf.Exp(-v * 22f) * 0.6f;
                    float a = Mathf.Clamp01(body + foot);
                    Color c = Color.Lerp(WarnRed, WarnHot, Mathf.Clamp01(foot * 1.4f));
                    c.a = a;
                    t.SetPixel(x, y, c);
                }
            }
            t.Apply();
            return t;
        }

        /// <summary>The cracks of one look, as <see cref="CrackStages"/> textures, each with more of them: a few cracks
        /// running out from one point to the edges and branching, drawn in the order they grow (a hot core in a red glow).</summary>
        static Texture2D[] CrackTextures(int look)
        {
            var rnd = new System.Random(4127 + look * 31);
            float R() => (float)rnd.NextDouble();
            var segs = new List<(Vector2 a, Vector2 b, float t, float w)>();
            var start = new Vector2(0.35f + R() * 0.3f, 0.35f + R() * 0.3f);
            int arms = 4 + rnd.Next(2);
            float turn0 = R() * Mathf.PI * 2f;
            for (int k = 0; k < arms; k++)
            {
                float ang = turn0 + k * Mathf.PI * 2f / arms + (R() - 0.5f) * 0.8f;
                Grow(start, ang, 0f, 1f, 9);
            }

            void Grow(Vector2 p, float ang, float t0, float width, int steps)
            {
                for (int i = 0; i < steps; i++)
                {
                    ang += (R() - 0.5f) * 0.9f;
                    var q = p + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (0.045f + R() * 0.03f);
                    float t = t0 + (i + 1) * 0.09f;
                    segs.Add((p, q, t, width * (1f - i * 0.06f)));
                    if (q.x < 0.03f || q.x > 0.97f || q.y < 0.03f || q.y > 0.97f) return;
                    if (width > 0.6f && i > 1 && R() < 0.3f) Grow(q, ang + (R() < 0.5f ? 1f : -1f) * (0.6f + R() * 0.6f), t, width * 0.6f, 4);
                    p = q;
                }
            }

            // Each pixel's light from the cracks of each stage (a crack shows from the stage it has grown by), then
            // every stage keeps the earlier ones' light. Only pixels near a crack are worked out.
            const int n = 128;
            const float reach = 12f / n;
            float last = 0f;
            foreach (var sg in segs) last = Mathf.Max(last, sg.t);
            var hot = new float[CrackStages, n * n];
            var red = new float[CrackStages, n * n];
            foreach (var sg in segs)
            {
                int k = Mathf.Clamp(Mathf.CeilToInt(sg.t / last * CrackStages) - 1, 0, CrackStages - 1);
                int x0 = Mathf.Max(0, (int)((Mathf.Min(sg.a.x, sg.b.x) - reach) * n)), x1 = Mathf.Min(n - 1, (int)((Mathf.Max(sg.a.x, sg.b.x) + reach) * n));
                int y0 = Mathf.Max(0, (int)((Mathf.Min(sg.a.y, sg.b.y) - reach) * n)), y1 = Mathf.Min(n - 1, (int)((Mathf.Max(sg.a.y, sg.b.y) + reach) * n));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float d = Distance(new Vector2((x + 0.5f) / n, (y + 0.5f) / n), sg.a, sg.b) * n;   // in pixels
                        int i = y * n + x;
                        hot[k, i] = Mathf.Max(hot[k, i], Mathf.Exp(-Sq(d / (0.9f * sg.w))));
                        red[k, i] = Mathf.Max(red[k, i], Mathf.Exp(-d / (2.6f * sg.w)) * 0.7f);
                    }
            }
            var stages = new Texture2D[CrackStages];
            var px = new Color[n * n];
            for (int k = 0; k < CrackStages; k++)
            {
                for (int i = 0; i < n * n; i++)
                {
                    if (k > 0)
                    {
                        hot[k, i] = Mathf.Max(hot[k, i], hot[k - 1, i]);
                        red[k, i] = Mathf.Max(red[k, i], red[k - 1, i]);
                    }
                    float h = hot[k, i], r = red[k, i], a = Mathf.Clamp01(h + r);
                    Color c = a > 0.002f ? (WarnHot * h + WarnRed * r) / (h + r) : Color.black;
                    c.a = a;
                    px[i] = c;
                }
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = $"Warn cracks {look}.{k}", wrapMode = TextureWrapMode.Clamp };
                t.SetPixels(px);
                t.Apply();
                stages[k] = t;
            }
            return stages;
        }

        static float Distance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * k);
        }

        static float Sq(float x) => x * x;

        /// <summary>A soft round dot of light (white; the particle's colour tints it).</summary>
        static Texture2D SparkTexture()
        {
            const int n = 16;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Warn spark", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f);
                    float a = Mathf.Clamp01(Mathf.Exp(-r * r * 5f) * 1.2f - 0.05f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            return t;
        }

        /// <summary>A chip: a small square with softened corners.</summary>
        static Texture2D ChipTexture()
        {
            const int n = 16;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Drop chip", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs(x - n / 2f + 0.5f) / (n / 2f), dy = Mathf.Abs(y - n / 2f + 0.5f) / (n / 2f);
                    float a = Mathf.Clamp01((1f - Mathf.Max(dx * 1.1f, dy * 0.7f)) * 6f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            return t;
        }

        /// <summary>A flat square <paramref name="side"/> wide lying at <paramref name="y"/>, facing up (white vertex
        /// colours: the particle shader multiplies by them).</summary>
        static Mesh FlatSquare(float side, float y)
        {
            float h = side / 2f;
            var m = new Mesh { name = "Warn square" };
            m.SetVertices(new List<Vector3> { new Vector3(-h, y, -h), new Vector3(-h, y, h), new Vector3(h, y, h), new Vector3(h, y, -h) });
            m.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            m.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Four upright walls round a square <paramref name="side"/> wide, from y 0 to 1 (v the height, u once
        /// round all four; its material draws both faces).</summary>
        static Mesh OpenBox(float side)
        {
            float h = side / 2f;
            var corners = new[] { new Vector3(-h, 0f, -h), new Vector3(-h, 0f, h), new Vector3(h, 0f, h), new Vector3(h, 0f, -h) };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int k = 0; k < 4; k++)
            {
                Vector3 a = corners[k], b = corners[(k + 1) % 4];
                float u0 = k / 4f, u1 = (k + 1) / 4f;
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(b + Vector3.up); verts.Add(a + Vector3.up);
                uvs.Add(new Vector2(u0, 0f)); uvs.Add(new Vector2(u1, 0f)); uvs.Add(new Vector2(u1, 1f)); uvs.Add(new Vector2(u0, 1f));
                tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            var m = new Mesh { name = "Warn curtain" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            var white = new List<Color>();
            for (int k = 0; k < verts.Count; k++) white.Add(Color.white);
            m.SetColors(white);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
