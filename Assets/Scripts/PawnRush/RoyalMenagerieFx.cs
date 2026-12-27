using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;
using B = ChessFight.PawnRush.RoyalMenagerieBuilder;

namespace ChessFight.PawnRush
{
    // The royal menagerie's staging (R1121, 2026-12-27; the user: "효과 예고 표시부터 해줘"). Pictures only, read off the devices'
    // clock (ObstacleClock) and the animals' own states: no collider, no judging, no online byte; the particles are each PC's
    // own. As the other maps were asked for: a warning is what the thing itself would do, never a red or gold glow, and the
    // dust stays thin (Amount).
    //
    //   ③ elephants   the trunk's shade on the floor (RM_TrunkShade.shader), its edge T.GrabR: wide and faint while it follows
    //                 somebody, close and dark once it has stopped; it breathes in - dust and straw run over the floor to the
    //                 middle, all of it there as the trunk shuts; dust out as it shuts, off its feet, and blown as it trumpets
    //   ⑤ crocodiles  the planks over it wet from below (RM_WetPatch.shader), the edge T.CrocGripR, water up between them; they
    //                 dry after the bite
    //   ④ kangaroos   dust where they land and leave, by how far the hop is
    //   giraffes      leaves off what they tear, crumbs as they chew
    //   ⑥ orangutans  a little dust where a hand is laid down
    //   ⑤ crabs       their beach: RoyalMenagerieSand.cs (this adds the haze over a hard throw); the tigers' hill has its own
    //                 (RoyalMenagerieDressing.Hill.cs)
    // Moments are counted while the camera is away too, so none goes off late in a heap.
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Action<RoyalMenagerieDressing> AfterFx = d =>
        {
            if (RoyalMenagerieFx.Enabled) d.gameObject.AddComponent<RoyalMenagerieFx>().Set(d);
        };
    }

    [DefaultExecutionOrder(1120)]     // after the animals (1090) and the beach (1110)
    public sealed partial class RoyalMenagerieFx : MonoBehaviour
    {
        public static bool Enabled = true;
        public static float Amount = .8f;      // every count and rate times this
        public const float Near = 30f;
        public static Transform CheckEye;      // a check's camera, when it draws by itself (null: the game's)
        const float GritG = 11f;

        static readonly Color Floor = new Color(.66f, .58f, .47f, .50f), Earth = new Color(.54f, .43f, .30f, .74f), Sand = new Color(.88f, .72f, .48f, .30f), Breath = new Color(.86f, .84f, .80f, .30f),
                              Straw = new Color(.56f, .47f, .32f, 1f), Leaf = new Color(.36f, .52f, .17f, 1f), Water = new Color(.88f, .95f, 1f, .85f);

        Transform frame;
        Camera eye;
        bool sees;
        Vector3 eyeAt;       // in the frame
        ParticleSystem dust, drawn, air, grit, leaves, drops;
        double was = double.NaN;
        bool found;

        public int Alive => dust == null ? 0 : dust.particleCount + drawn.particleCount + air.particleCount + grit.particleCount + leaves.particleCount + drops.particleCount;
        public int Thrown { get; private set; }

        public void Set(RoyalMenagerieDressing d)
        {
            frame = d.transform.Find(B.FrameName) ?? d.transform;
            dust = System("RM fx dust", 160, -.004f, ParticleSystemRenderMode.Billboard);
            Puffs(dust, 2.1f, .25f, true);
            drawn = System("RM fx drawn dust", 90, 0f, ParticleSystemRenderMode.Billboard);
            Puffs(drawn, .55f, .8f, false);
            air = System("RM fx straw in the air", 90, 0f, ParticleSystemRenderMode.Billboard);
            Chips(air, .97f, 7f);
            grit = System("RM fx grit", 120, GritG / 9.81f, ParticleSystemRenderMode.Billboard);
            Chips(grit, .92f, 9f);
            leaves = System("RM fx leaves", 60, .09f, ParticleSystemRenderMode.Billboard);
            Chips(leaves, .85f, 2.6f);
            var sway = leaves.noise;
            sway.enabled = true;
            sway.strength = .45f;
            sway.frequency = .6f;
            drops = System("RM fx drops", 140, GritG / 9.81f, ParticleSystemRenderMode.Stretch);
            Fade(drops, .8f);
            Look(drops, Blend(Tex.Dot), .035f, 1.1f);
        }

        void LateUpdate()
        {
            if (frame == null) return;
            if (!found) { found = true; FindDevices(); }      // (the dressing's other actions have all run by now)
            if (eye == null || !eye.isActiveAndEnabled) eye = Camera.main;
            var from = CheckEye != null ? CheckEye : eye != null ? eye.transform : null;
            sees = from != null;
            if (sees) eyeAt = frame.InverseTransformPoint(from.position);
            double now = ObstacleClock.Now;
            float dt = Mathf.Min(Time.deltaTime, .1f);
            // a clock that jumped (joining, another host): start again from here
            if (double.IsNaN(was) || now < was || now - was > 1.0) Restart(now);
            if (dt > 0f)
            {
                Elephants(dt);
                Crocodiles(dt);
                Kangaroos(now);
                Giraffes(dt);
                Orangutans();
            }
            was = now;
        }

        void OnDestroy()
        {
            foreach (var m in made) if (m != null) Destroy(m);
        }

        readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();

        // ------------------------------------------------------------------ counting

        bool Close(Vector3 at, float within = Near) => sees && (at - eyeAt).sqrMagnitude < within * within;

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

        // Whether something `at` s into a cycle came between two phases of it.
        static bool Between(float from, float to, float at) => to >= from ? at > from && at <= to : at > from || at <= to;

        // ------------------------------------------------------------------ one particle (places and speeds in the frame)

        void One(ParticleSystem ps, Vector3 at, Vector3 v, float size, float life, Color c, float spread = .1f)
        {
            float lum = Random.Range(1f - spread, 1f + spread * .6f);
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = frame.TransformPoint(at), velocity = frame.TransformDirection(v), startSize = size, startLifetime = life,
                rotation = Random.Range(0f, 360f), startColor = new Color(c.r * lum, c.g * lum, c.b * lum, c.a),
            }, 1);
            Thrown++;
        }

        void Puff(Vector3 at, Vector3 v, float size, float life, Color c) =>
            One(dust, at, v, size * Random.Range(.75f, 1.25f), life * Random.Range(.75f, 1.2f), c);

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

        void Chip(Vector3 at, Vector3 v, float floor, Color c, float size) =>
            One(grit, at, v, size * Random.Range(.6f, 1.4f), Fall(at.y, v.y, floor), c, .2f);

        void Drop(Vector3 at, Vector3 v, float floor, float size) =>
            One(drops, at, v, size * Random.Range(.6f, 1.3f), Fall(at.y, v.y, floor), Water, 0f);

        // ------------------------------------------------------------------ the systems (the jewel workshop's: RoyalJewelWorkshopFx)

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
            r.maxParticleSize = .35f;          // a puff right before the camera does not fill it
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

        Material Blend(Texture texture)
        {
            var shader = Shader.Find(LitMaterials.ParticlesUnlitName);
            if (shader == null) return null;
            var m = new Material(shader) { mainTexture = texture, color = Color.white, name = "RM fx " + texture.name };
            LitMaterials.MakeTransparent(m, false);
            made.Add(m);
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

        void Chips(ParticleSystem ps, float holdTo, float spin)
        {
            Fade(ps, holdTo);
            var turning = ps.rotationOverLifetime;
            turning.enabled = true;
            turning.z = new ParticleSystem.MinMaxCurve(-spin, spin);
            Look(ps, Blend(Tex.Chip), 0f, 1f);
        }

        // `grow`: how much bigger a puff is at its end (under 1: smaller); `slows`: the air stops it.
        void Puffs(ParticleSystem ps, float grow, float spin, bool slows)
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
            col.color = Alpha(new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, slows ? .12f : .3f), new GradientAlphaKey(.6f, slows ? .5f : .85f), new GradientAlphaKey(0f, 1f));
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = grow > 1f ? new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f / grow), new Keyframe(.4f, .75f), new Keyframe(1f, 1f)))
                                  : new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, grow));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-spin, spin);
            if (!slows) return;
            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = new ParticleSystem.MinMaxCurve(.12f);
            slow.dampen = .07f;
        }

        // Drawn once in code: a soft dot, a splinter (a straw, a leaf), four noise clouds on a 2 x 2 sheet.
        static class Tex
        {
            static Texture2D dot, chip, puffs;

            public static Texture2D Dot => dot != null ? dot : dot = Draw("dot", 32, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 1.6f));

            // long and narrow, pointed at both ends
            public static Texture2D Chip => chip != null ? chip : chip = Draw("splinter", 64, (x, y) =>
                Mathf.Clamp01((.26f * (1f - x * x) + .03f * Mathf.Sin(x * 9f) - Mathf.Abs(y - .10f * Mathf.Sin(x * 2.4f))) * 14f));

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
                        float ox = 23.7f * (tile + 1) + 5.3f, oy = 37.1f * (tile + 1) + 2.9f;
                        int tx = tile % 2 * n, ty = tile / 2 * n;
                        for (int j = 0; j < n; j++)
                            for (int i = 0; i < n; i++)
                            {
                                float x = (i + .5f) / n * 2f - 1f, y = (j + .5f) / n * 2f - 1f, f = 0f, amp = .5f, fr = 1.6f;
                                for (int o = 0; o < 5; o++) { f += amp * Mathf.PerlinNoise(ox + x * fr, oy + y * fr); amp *= .5f; fr *= 2.05f; }
                                // a round soft cloud with a ragged edge (12-27: cut out by the noise alone, a small one was a star)
                                float r = Mathf.Sqrt(x * x + y * y), fall = Mathf.Clamp01(1f - r * (1.04f + .45f * (.5f - f)));
                                float a = Mathf.SmoothStep(0f, 1f, fall) * (.62f + .5f * f) * .85f, lum = .80f + .2f * f;
                                byte l = (byte)(lum * 255f);
                                px[(ty + j) * n * 2 + tx + i] = new Color32(l, l, l, (byte)(Mathf.Clamp01(a) * 255f));
                            }
                    }
                    tex.SetPixels32(px);
                    tex.Apply(true, true);
                    return puffs = tex;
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
