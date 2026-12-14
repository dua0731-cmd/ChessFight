using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The vault's shared effect parts: a few world-space particle systems that every moment emits into (no per-moment
    // objects), a star and a soft-dot texture, and four pooled flash lights. Brightness after the VFX ladder (docs/VFX):
    // body <= 1.2, soft glow 1.5 - 3, hot core 4 - 8, a flash under 0.1 s 10 - 20 - carried by the materials' HDR tints.
    public sealed partial class RoyalVaultShow
    {
        ParticleSystem sparks, hotSparks, dust, smoke, steam, glints, gold, goldFloat, grit;
        static Texture2D dotTex, starTex;
        static readonly Color GlintWhite = new Color(1f, .97f, .9f), GlintWarm = new Color(1f, .82f, .55f);

        readonly Light[] flashLights = new Light[4];
        readonly float[] flashStart = new float[4], flashLength = new float[4], flashPeak = new float[4];
        int nextFlash;

        void MakeFx()
        {
            if (dotTex == null) dotTex = RoyalVaultLighting.SoftDot();
            if (starTex == null) starTex = Star();
            var root = new GameObject("Vault effects").transform;
            root.SetParent(transform, false);
            sparks = MakeSystem(root, "Sparks", Additive(dotTex, new Color(4f, 2.6f, 1.2f)), 400, 1.2f, true);
            hotSparks = MakeSystem(root, "Red sparks", Additive(dotTex, new Color(6f, 1.2f, .8f)), 200, 1f, true);
            glints = MakeSystem(root, "Glints", Additive(starTex, new Color(3f, 3f, 3f)), 120, 0f, false);
            gold = MakeSystem(root, "Gold", Additive(starTex, new Color(2.2f, 1.7f, .8f)), 300, 1.1f, false);
            goldFloat = MakeSystem(root, "Gold motes", Additive(dotTex, new Color(1.2f, 1f, .6f)), 300, 0f, false);
            dust = MakeSystem(root, "Dust", Alpha(dotTex, new Color(.72f, .66f, .58f, .55f)), 400, -.02f, false);
            smoke = MakeSystem(root, "Smoke", Alpha(dotTex, new Color(.54f, .52f, .5f, .35f)), 120, -.05f, false);
            steam = MakeSystem(root, "Steam", Alpha(dotTex, new Color(1f, 1f, 1f, .45f)), 200, -.08f, false);
            grit = MakeSystem(root, "Grit", Alpha(dotTex, new Color(.85f, .84f, .8f, .8f)), 300, 1f, false);
            for (int i = 0; i < flashLights.Length; i++)
            {
                var go = new GameObject("Vault flash " + (i + 1));
                go.transform.SetParent(root, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.bounceIntensity = 0f;
                l.enabled = false;
                flashLights[i] = l;
            }
        }

        Material Additive(Texture tex, Color tint)
        {
            var m = ChessFight.Game.LitMaterials.NewAdditiveParticles(tex, tint);
            if (m != null) made.Add(m);
            return m;
        }

        Material Alpha(Texture tex, Color tint)
        {
            var m = ChessFight.Game.LitMaterials.NewAdditiveParticles(tex, tint);
            if (m == null) return null;
            ChessFight.Game.LitMaterials.MakeTransparent(m, false);
            made.Add(m);
            return m;
        }

        // A world-space system that only Emit fills: fading out over its life, gravity `gravity` (negative rises).
        static ParticleSystem MakeSystem(Transform parent, string name, Material mat, int max, float gravity, bool stretch)
        {
            var go = new GameObject("FX " + name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.startSize = .1f;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.85f, .5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var size = ps.sizeOverLifetime;
            size.enabled = !stretch;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .6f, 1f, 1.4f));
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = stretch ? 1.2f : 2f;
            drag.limit = 100f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretch) { r.velocityScale = .04f; r.lengthScale = 1f; }
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            ps.Play();
            return ps;
        }

        static void Emit(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, Color colour)
        {
            if (ps == null) return;
            ps.Emit(new ParticleSystem.EmitParams { position = at, velocity = velocity, startSize = size, startLifetime = life, startColor = colour }, 1);
        }

        // Hot sparks flying out along `dir` (a cone), falling; red: the guards' laser.
        void Sparks(Vector3 at, Vector3 dir, int count, float speed, bool red = false)
        {
            var ps = red ? hotSparks : sparks;
            for (int i = 0; i < count; i++)
            {
                var v = (dir.normalized + Random.insideUnitSphere * .8f).normalized * speed * Random.Range(.5f, 1.2f);
                Emit(ps, at, v, Random.Range(.025f, .05f), Random.Range(.25f, .6f), Color.white);
            }
        }

        // A ring of dust kicked out and up from `at` (radius `radius`), drifting.
        void Dust(Vector3 at, int count, float radius, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                var a = Random.insideUnitCircle.normalized;
                var out_ = new Vector3(a.x, 0f, a.y);
                Emit(dust, at + out_ * radius, out_ * speed * Random.Range(.5f, 1f) + Vector3.up * Random.Range(.1f, .5f),
                     Random.Range(.25f, .5f), Random.Range(.8f, 1.4f), Color.white);
            }
        }

        // R990 (2) (the user 12-02, a picture of a glint on the gold trim: "그냥 빛 효과 다 지우고"): no star glints anywhere
        // (the still gold's L7, the gems' facets L8, the arch, the scales' pans, a gem hit, the guards' "!" and wall hits) and
        // no sparkles or warm pools on the landing tops (Landing.cs R1). True brings them all back.
        static readonly bool Sparkles = false;

        void Glint(Vector3 at, float size, float life, Color colour)
        {
            if (Sparkles) Emit(glints, at, Vector3.zero, size, life, colour);
        }

        // A point light at `at` flaring to `intensity` and gone in `length` seconds (one of four, the oldest reused).
        void Flash(Vector3 at, Color colour, float intensity, float range, float length)
        {
            int i = nextFlash;
            nextFlash = (nextFlash + 1) % flashLights.Length;
            var l = flashLights[i];
            if (l == null) return;
            l.transform.position = at;
            l.color = colour;
            l.range = range;
            l.intensity = intensity;
            l.enabled = true;
            flashStart[i] = Time.time;
            flashLength[i] = Mathf.Max(.02f, length);
            flashPeak[i] = intensity;
        }

        void Flashes()
        {
            for (int i = 0; i < flashLights.Length; i++)
            {
                var l = flashLights[i];
                if (l == null || !l.enabled) continue;
                float u = (Time.time - flashStart[i]) / flashLength[i];
                if (u >= 1f) { l.enabled = false; continue; }
                l.intensity = flashPeak[i] * (1f - u) * (1f - u);
            }
        }

        // A four-point star (the glints; RoyalVaultGoldFloor's twinkles too).
        internal static Texture2D Star()
        {
            const int S = 64;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Vault star" };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = Mathf.Abs((x + .5f) / S * 2f - 1f), dy = Mathf.Abs((y + .5f) / S * 2f - 1f);
                    float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2.2f);
                    float rays = Mathf.Clamp01(1f - dx * 14f) * Mathf.Clamp01(1f - dy) + Mathf.Clamp01(1f - dy * 14f) * Mathf.Clamp01(1f - dx);
                    float a = Mathf.Clamp01(core * core + rays * .9f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            return t;
        }
    }
}
