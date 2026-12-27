using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // The royal jewel workshop's staging (R1123, 2026-12-22; the user: "세공실 연출 vfx 작업이어가고 ... 나머지 전체 연출 vfx 예고
    // 시작해"). Pictures only, read off the devices' clock (ObstacleClock) and the claws' and prisms' own states: no collider,
    // no judging, no online byte; the particles are each PC's own. The way the other maps were asked for: a warning is what the
    // thing itself would do (a jolt, dust, grit, a shadow), never a red or gold glow, and the dust stays thin (Amount).
    //
    //   ① claws     the shadow under each (JewelShade.shader): its edge is the jaws' reach, faint and wide while it follows,
    //               sharp and dark once it has stopped; grit off its trolley as it stops, steel glints on the jaws' tips, a
    //               ring of dust and sparks where they shut, dust up out of the pit where it lets go
    //   ① sieves    jewel dust and small stones through the mesh, a burst just before each turns back (SieveLead)
    //   ②④⑤ lights  motes going along each light the way it carries one, a sparkle in its ring and when somebody goes in or out
    //   ④⑤ arms     polish off the pad, flung out at each end of its swing; a glint as it goes through the light
    //   ③ carts     sparks, stone dust and water at the saw; for CartLead before a cart comes back its model jolts, its chain
    //               snaps taut and grit falls off the stone (the warning); dust at the wheels' lead side as it runs, a puff
    //               where it stops
    //   ⑤ stones    water carried up and flung the way each stone's top runs: it shows which way it will carry a pawn
    //   ⑥⑦ prisms   somebody in a wrong frame: its catch rattles and drips dust for the T.TipS before it tips, then bursts; the
    //               right one lights up with a sparkle
    // Moments are counted while the camera is away too, so none goes off late in a heap.
    public sealed partial class RoyalJewelWorkshopDressing
    {
        static readonly Action<RoyalJewelWorkshopDressing> AfterFx = d =>
        {
            if (RoyalJewelWorkshopFx.Enabled) d.gameObject.AddComponent<RoyalJewelWorkshopFx>().Set(d);
        };
    }

    [DefaultExecutionOrder(1100)]
    public sealed partial class RoyalJewelWorkshopFx : MonoBehaviour
    {
        public static bool Enabled = true;
        public static float Amount = 1f;      // every count and rate times this
        public const float Near = 30f, SieveLead = .45f, CartLead = .55f;

        static readonly Color Dust = new Color(.74f, .7f, .63f, .5f), StoneDust = new Color(.82f, .8f, .76f, .5f), Stone = new Color(.56f, .53f, .49f, 1f), StoneBit = new Color(.8f, .93f, .92f, 1f), Mist = new Color(.85f, .92f, .97f, .34f),
                              Water = new Color(.86f, .94f, 1f, .85f), Polish = new Color(.62f, .42f, .8f, .8f), Glass = new Color(.86f, .95f, 1f, 1f);
        static readonly Color[] Gems = { new Color(.35f, .75f, .8f, 1f), new Color(.6f, .42f, .78f, 1f), new Color(.8f, .35f, .4f, 1f), new Color(.45f, .7f, .45f, 1f), new Color(.85f, .84f, .8f, 1f) };

        Transform frame;
        Camera eye;
        Vector3 eyeAt;       // in the frame
        ParticleSystem dust, grit, sparks, drops, glints;
        double was = double.NaN;
        readonly List<(double at, Action go)> later = new List<(double, Action)>();

        public int Alive => dust == null ? 0 : dust.particleCount + grit.particleCount + sparks.particleCount + drops.particleCount + glints.particleCount;

        public void Set(RoyalJewelWorkshopDressing d)
        {
            frame = d.transform.Find(B.FrameName) ?? d.transform;
            dust = System("JW fx dust", 220, -.004f, ParticleSystemRenderMode.Billboard);
            Puffs(dust, 2.1f, .25f);
            grit = System("JW fx grit", 260, GritG / 9.81f, ParticleSystemRenderMode.Billboard);
            Fade(grit, .92f);
            var turning = grit.rotationOverLifetime;
            turning.enabled = true;
            turning.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
            Look(grit, Blend(Tex.Chip), 0f, 1f);
            sparks = System("JW fx sparks", 260, 1f, ParticleSystemRenderMode.Stretch);
            Fade(sparks, .6f);
            Look(sparks, LitMaterials.NewAdditiveParticles(Tex.Dot, new Color(2.8f, .85f, .14f)), .035f, 1f);
            drops = System("JW fx drops", 320, GritG / 9.81f, ParticleSystemRenderMode.Stretch);
            Fade(drops, .8f);
            Look(drops, Blend(Tex.Dot), .035f, 1.1f);
            glints = System("JW fx glints", 260, 0f, ParticleSystemRenderMode.Billboard);
            Twinkle(glints);
            Look(glints, LitMaterials.NewAdditiveParticles(Tex.Star, new Color(2.4f, 2.4f, 2.4f)), 0f, 1f);
            FindDevices(d);
        }

        void LateUpdate()
        {
            if (frame == null) return;
            if (eye == null || !eye.isActiveAndEnabled) eye = Camera.main;
            if (eye != null) eyeAt = frame.InverseTransformPoint(eye.transform.position);
            double now = ObstacleClock.Now;
            float dt = Mathf.Min(Time.deltaTime, .1f);
            // a clock that jumped (joining, another host): start again from here
            if (double.IsNaN(was) || now < was || now - was > 1.0) { later.Clear(); Restart(now); }
            for (int i = later.Count - 1; i >= 0; i--)
                if (now >= later[i].at) { var go = later[i].go; later.RemoveAt(i); go(); }
            if (dt > 0f)
            {
                Claws(now, dt);
                Sieves(now, dt);
                Lights(now, dt);
                ArmsFx(now, dt);
                Carts(now, dt);
                Stones(dt);
                Prisms(dt);
                Air(dt);
            }
            was = now;
        }

        // ------------------------------------------------------------------ counting

        bool Close(Vector3 at, float within = Near) => eye != null && (at - eyeAt).sqrMagnitude < within * within;

        static int Due(ref float debt, float rate, float dt)
        {
            debt += rate * Amount * dt;
            int n = Mathf.FloorToInt(debt);
            debt -= n;
            return Mathf.Min(n, 12);
        }

        static int Many(float n)
        {
            n *= Amount;
            int k = Mathf.FloorToInt(n);
            return k + (Random.value < n - k ? 1 : 0);
        }

        // Whether the clock passed a multiple of `period` (shifted by `at`) since the last frame.
        bool Passed(double now, double period, double at) => Math.Floor((now - at) / period) > Math.Floor((was - at) / period);

        // ------------------------------------------------------------------ one particle (places and speeds in the frame)

        const float GritG = 12f;

        void Puff(Vector3 at, Vector3 v, float size, float life, Color c)
        {
            var e = new ParticleSystem.EmitParams
            {
                position = frame.TransformPoint(at), velocity = frame.TransformDirection(v), startSize = size * Random.Range(.75f, 1.25f),
                startLifetime = life * Random.Range(.75f, 1.2f), rotation = Random.Range(0f, 360f),
            };
            float lum = Random.Range(.92f, 1.06f);
            e.startColor = new Color(c.r * lum, c.g * lum, c.b * lum, c.a);
            dust.Emit(e, 1);
        }

        // Low dust going out over the floor from `at`, starting `radius` out.
        void Ring(Vector3 at, float radius, float n, float size, float speed, Color c)
        {
            int count = Many(n);
            float turn = Random.value * Mathf.PI * 2f;
            for (int i = 0; i < count; i++)
            {
                float a = turn + (i + Random.value * .7f) / count * Mathf.PI * 2f;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Puff(at + way * radius + Vector3.up * size * .3f, way * speed * Random.Range(.7f, 1.2f) + Vector3.up * .12f, size, 1.1f, c);
            }
        }

        // Falling, gone as it meets `floor`.
        static float Fall(float y, float vy, float floor) =>
            Mathf.Clamp((vy + Mathf.Sqrt(Mathf.Max(0f, vy * vy + 2f * GritG * Mathf.Max(0f, y - floor)))) / GritG, .08f, 2.2f);

        void Chip(Vector3 at, Vector3 v, float floor, Color c, float size = .06f)
        {
            float lum = Random.Range(.8f, 1.1f);
            grit.Emit(new ParticleSystem.EmitParams
            {
                position = frame.TransformPoint(at), velocity = frame.TransformDirection(v), startSize = size * Random.Range(.6f, 1.4f),
                startLifetime = Fall(at.y, v.y, floor), rotation = Random.Range(0f, 360f), startColor = new Color(c.r * lum, c.g * lum, c.b * lum, c.a),
            }, 1);
        }

        void Drop(Vector3 at, Vector3 v, float floor, Color c, float size = .045f) =>
            drops.Emit(new ParticleSystem.EmitParams
            {
                position = frame.TransformPoint(at), velocity = frame.TransformDirection(v), startSize = size * Random.Range(.6f, 1.3f),
                startLifetime = Fall(at.y, v.y, floor), startColor = c,
            }, 1);

        void Spark(Vector3 at, Vector3 v, float life = .45f, float size = .05f) =>
            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = frame.TransformPoint(at), velocity = frame.TransformDirection(v), startSize = size * Random.Range(.6f, 1.3f),
                startLifetime = life * Random.Range(.5f, 1.2f), startColor = Color.white,
            }, 1);

        void Glint(Vector3 at, Vector3 v, float size, float life, Color c) =>
            glints.Emit(new ParticleSystem.EmitParams
            {
                position = frame.TransformPoint(at), velocity = frame.TransformDirection(v), startSize = size * Random.Range(.6f, 1.3f),
                startLifetime = life * Random.Range(.7f, 1.2f), rotation = Random.Range(-20f, 20f), startColor = c,
            }, 1);

        void Sparkle(Vector3 at, float radius, float n, float up = .8f)
        {
            for (int i = Many(n); i > 0; i--)
            {
                Vector3 d = Random.insideUnitSphere;
                Glint(at + d * radius, d * .5f + Vector3.up * up * Random.value, .24f, .7f, Color.Lerp(Glass, Gems[Random.Range(0, Gems.Length)], .35f));
            }
        }

        // ------------------------------------------------------------------ the systems (the kitchen's way: RoyalKitchenFx)

        ParticleSystem System(string name, int max, float gravity, ParticleSystemRenderMode mode)
        {
            var go = new GameObject(name);
            go.transform.SetParent(frame, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = mode;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static void Look(ParticleSystem ps, Material m, float velocityScale, float lengthScale)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            r.velocityScale = velocityScale;
            r.lengthScale = lengthScale;
        }

        static Material Blend(Texture texture)
        {
            var shader = Shader.Find(LitMaterials.ParticlesUnlitName);
            if (shader == null) return null;
            var m = new Material(shader) { mainTexture = texture, color = Color.white, name = "JW fx " + texture.name };
            LitMaterials.MakeTransparent(m, false);
            return m;
        }

        static Gradient Alpha(params GradientAlphaKey[] keys)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, keys);
            return g;
        }

        static void Fade(ParticleSystem ps, float holdTo)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Alpha(new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdTo), new GradientAlphaKey(0f, 1f));
        }

        static void Twinkle(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Alpha(new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(.35f, .45f), new GradientAlphaKey(.9f, .65f), new GradientAlphaKey(0f, 1f));
        }

        static void Puffs(ParticleSystem ps, float grow, float spin)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Blend(Tex.Puffs);
            r.sortingFudge = 2f;
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 2;
            sheet.numTilesY = 2;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.99f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Alpha(new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .12f), new GradientAlphaKey(.6f, .5f), new GradientAlphaKey(0f, 1f));
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f / grow), new Keyframe(.4f, .75f), new Keyframe(1f, 1f)));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-spin, spin);
            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = new ParticleSystem.MinMaxCurve(.12f);
            slow.dampen = .07f;
        }

        // Drawn once in code: a soft dot, a stone's splinter, a four-pointed twinkle, four noise clouds on a 2 x 2 sheet.
        static class Tex
        {
            static Texture2D dot, chip, star, puffs;

            public static Texture2D Dot => dot != null ? dot : dot = Draw("dot", 32, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 1.6f));

            public static Texture2D Chip => chip != null ? chip : chip = Draw("chip", 32, (x, y) =>
            {
                float a = Mathf.Atan2(y, x), r = Mathf.Sqrt(x * x + y * y);
                float edge = .62f + .2f * Mathf.Sin(a * 2f + 1f) + .1f * Mathf.Sin(a * 5f);
                return Mathf.Clamp01((edge - r) * 12f);
            });

            public static Texture2D Star => star != null ? star : star = Draw("star", 64, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y), ax = Mathf.Abs(x), ay = Mathf.Abs(y);
                float core = Mathf.Pow(Mathf.Clamp01(1f - r * 2.6f), 2f);
                float rays = Mathf.Clamp01(1f - ay * 22f) * Mathf.Pow(Mathf.Clamp01(1f - ax), 3f) + Mathf.Clamp01(1f - ax * 22f) * Mathf.Pow(Mathf.Clamp01(1f - ay), 3f);
                return Mathf.Clamp01(core + rays * .7f);
            });

            public static Texture2D Puffs
            {
                get
                {
                    if (puffs != null) return puffs;
                    const int n = 128;
                    var tex = new Texture2D(n * 2, n * 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "puffs" };
                    var px = new Color32[n * n * 4];
                    for (int tile = 0; tile < 4; tile++)
                    {
                        float ox = 23.7f * tie(tile) + 5.3f, oy = 37.1f * tie(tile) + 2.9f;
                        int tx = tile % 2 * n, ty = tile / 2 * n;
                        for (int j = 0; j < n; j++)
                            for (int i = 0; i < n; i++)
                            {
                                float x = (i + .5f) / n * 2f - 1f, y = (j + .5f) / n * 2f - 1f, f = 0f, amp = .5f, fr = 2.4f;
                                for (int o = 0; o < 5; o++) { f += amp * Mathf.PerlinNoise(ox + x * fr, oy + y * fr); amp *= .5f; fr *= 2.05f; }
                                float r = Mathf.Sqrt(x * x + y * y), fall = Mathf.Clamp01(1f - r * (1.1f + .9f * (.55f - f)));
                                float a = Mathf.SmoothStep(0f, 1f, fall) * Mathf.Clamp01((f - .28f) * 2.4f) * .85f, lum = .72f + .28f * f;
                                byte l = (byte)(lum * 255f);
                                px[(ty + j) * n * 2 + tx + i] = new Color32(l, l, l, (byte)(Mathf.Clamp01(a) * 255f));
                            }
                    }
                    tex.SetPixels32(px);
                    tex.Apply(true, true);
                    return puffs = tex;
                    float tie(int k) => k + 1;
                }
            }

            static Texture2D Draw(string name, int n, Func<float, float, float> alpha)
            {
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = name };
                var px = new Color32[n * n];
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                        px[j * n + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha((i + .5f) / n * 2f - 1f, (j + .5f) / n * 2f - 1f)) * 255f));
                tex.SetPixels32(px);
                tex.Apply(true, true);
                return tex;
            }
        }
    }
}
