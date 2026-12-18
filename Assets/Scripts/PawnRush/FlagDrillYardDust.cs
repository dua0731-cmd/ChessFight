using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.FlagDrillYardTimes;

namespace ChessFight.PawnRush
{
    // R1080 (12-18, the user: "바닥을 입자로 만들어서 행진하게 만들어 바닥 재질 입혀주고"): the parade sand kicked up by the
    // drill blocks' boots. Each heel strike of the 'march' clip (the right heel at 0.192 s of its 0.6 s pace, the left at
    // 0.492 s - Rig/fdy_clips_z1.py) throws a little puff of sand dust and a spray of grains off that boot, back against the
    // march; the about-turn's stamp throws one from both feet. The strikes are read off the block's own clock (the shared
    // one plus its phase), so they fall on the clip's steps in every client; the particles themselves are a picture only
    // (no collider, nothing sent, Play only). Blocks off the sand (|x| > 35.5 m) or 60 m from the camera throw none.
    public sealed class FlagDrillYardDust : MonoBehaviour
    {
        const float StrikeR = .192f, StrikeL = .492f, SandHalf = 35.5f, Far = 60f;

        sealed class Block
        {
            public DrillBlock block;
            public List<Transform> left = new List<Transform>(), right = new List<Transform>();
            public double last = double.NaN;
        }

        readonly List<Block> blocks = new List<Block>();
        ParticleSystem dust, grains;
        static Texture2D puff;
        bool ready;

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (!ready) Begin();
            double now = ObstacleClock.Now;
            var cam = Camera.main;
            foreach (var b in blocks)
            {
                if (b.block == null) continue;
                double t = b.block.Clock(now), was = b.last;
                b.last = t;
                if (double.IsNaN(was) || t <= was || t - was > .5) continue;   // first frame, a clock jump: nothing thrown
                if (Mathf.Abs(b.block.X(now)) > SandHalf) continue;
                if (cam != null && (cam.transform.position - b.block.transform.position).sqrMagnitude > Far * Far) continue;
                float u0 = (float)T.Mod(was, T.About), u1 = (float)T.Mod(t, T.About);
                Vector3 back = -content.right * Mathf.Sign(b.block.X(now) - b.block.X(now - .05));
                if (u1 < u0)   // a new leg began
                {
                    u0 -= T.About;
                }
                if (u0 < T.Leg && u1 >= T.Leg)
                {
                    Throw(b.left, Vector3.zero, .6f);
                    Throw(b.right, Vector3.zero, .6f);
                }
                if (u1 >= T.Leg) continue;
                float p0 = (float)T.Mod(Mathf.Max(u0, 0f), DrillStep.Pace), p1 = (float)T.Mod(u1, DrillStep.Pace);
                bool wrapped = p1 < p0;
                if (Crossed(p0, p1, wrapped, StrikeR)) Throw(b.right, back, 1f);
                if (Crossed(p0, p1, wrapped, StrikeL)) Throw(b.left, back, 1f);
            }
        }

        Transform content => transform;

        static bool Crossed(float p0, float p1, bool wrapped, float at) =>
            wrapped ? (at > p0 || at <= p1) : (at > p0 && at <= p1);

        void Begin()
        {
            ready = true;
            foreach (var block in GetComponentsInChildren<DrillBlock>(true))
            {
                var b = new Block { block = block };
                foreach (var t in block.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "foot.L") b.left.Add(t);
                    else if (t.name == "foot.R") b.right.Add(t);
                }
                if (b.left.Count + b.right.Count > 0) blocks.Add(b);
            }
            if (blocks.Count == 0) return;

            dust = System("FDY parade dust", out var dr);
            var main = dust.main;
            main.maxParticles = 1200;
            main.gravityModifier = -.015f;                     // fine dust hangs, then settles
            var drag = dust.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 2.2f;
            drag.multiplyDragByParticleSize = false;
            var fade = dust.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .12f), new GradientAlphaKey(.55f, .5f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var grow = dust.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .45f, 1f, 1f));
            dr.renderMode = ParticleSystemRenderMode.Billboard;
            dr.sharedMaterial = Puff("FDY parade dust");
            dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dr.receiveShadows = false;
            dr.sortingFudge = 10f;

            grains = System("FDY parade grains", out var gr);
            var gm = grains.main;
            gm.maxParticles = 1500;
            gm.gravityModifier = 1f;                           // sand grains: thrown and straight back down
            var shrink = grains.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, .7f));
            var hit = grains.collision;                        // they land on the parade's floor plane, not through it
            hit.enabled = true;
            hit.type = ParticleSystemCollisionType.Planes;
            var floor = new GameObject("FDY parade grains floor").transform;
            floor.SetParent(transform, false);
            floor.localPosition = new Vector3(0f, .01f, 0f);
            hit.SetPlane(0, floor);
            hit.bounce = .15f;
            hit.dampen = .7f;
            hit.lifetimeLoss = .3f;
            gr.renderMode = ParticleSystemRenderMode.Billboard;
            gr.sharedMaterial = Puff("FDY parade grains");
            gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gr.receiveShadows = false;
        }

        ParticleSystem System(string name, out ParticleSystemRenderer r)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;                                  // kept playing with no emission of its own: Emit adds to it
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            r = go.GetComponent<ParticleSystemRenderer>();
            ps.Play();
            return ps;
        }

        static Material Puff(string name)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            var m = new Material(shader) { name = name };
            m.mainTexture = Soft();
            return m;
        }

        // A soft round puff (the dust) - small, it is a grain.
        static Texture2D Soft()
        {
            if (puff != null) return puff;
            const int N = 32;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "FDY sand puff", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + .5f) / N * 2f - 1f, dy = (y + .5f) / N * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            t.SetPixels32(px);
            t.Apply(false, true);
            return puff = t;
        }

        static float R(float a, float b) => Random.Range(a, b);

        // The parade sand's colour (FDY_Z1_ParadeSand), a little lighter as dust in the light.
        static readonly Color Sand = new Color(.86f, .76f, .58f);

        void Throw(List<Transform> feet, Vector3 back, float strength)
        {
            if (dust == null) return;
            foreach (var foot in feet)
            {
                if (foot == null || !foot.gameObject.activeInHierarchy) continue;
                Vector3 at = foot.position;
                at.y = transform.position.y + .03f;
                for (int i = 0; i < 2; i++)
                {
                    var v = back * R(.15f, .35f) + Vector3.up * R(.12f, .35f) + new Vector3(R(-.2f, .2f), 0f, R(-.2f, .2f));
                    dust.Emit(new ParticleSystem.EmitParams
                    {
                        position = at + new Vector3(R(-.08f, .08f), R(0f, .05f), R(-.08f, .08f)),
                        velocity = v * strength,
                        startSize = R(.28f, .55f) * (.7f + .3f * strength),
                        startLifetime = R(.9f, 1.5f),
                        startColor = new Color(Sand.r * R(.92f, 1.02f), Sand.g * R(.92f, 1.02f), Sand.b * R(.92f, 1f), R(.22f, .34f)),
                        rotation = R(0f, 360f),
                    }, 1);
                }
                int n = Mathf.RoundToInt(R(5f, 9f) * strength);
                for (int i = 0; i < n; i++)
                {
                    var v = back * R(.5f, 1.2f) + Vector3.up * R(.6f, 1.4f) + new Vector3(R(-.35f, .35f), 0f, R(-.35f, .35f));
                    float tone = R(.62f, .95f);
                    grains.Emit(new ParticleSystem.EmitParams
                    {
                        position = at + new Vector3(R(-.06f, .06f), R(0f, .03f), R(-.06f, .06f)),
                        velocity = v * Mathf.Lerp(.7f, 1f, strength),
                        startSize = R(.015f, .03f),
                        startLifetime = R(.35f, .6f),
                        startColor = new Color(Sand.r * tone, Sand.g * tone, Sand.b * tone * .95f, 1f),
                    }, 1);
                }
            }
        }

        void OnDestroy()
        {
            foreach (var ps in new[] { dust, grains })
                if (ps != null)
                {
                    var r = ps.GetComponent<ParticleSystemRenderer>();
                    if (r != null && r.sharedMaterial != null) Destroy(r.sharedMaterial);
                }
        }
    }
}
