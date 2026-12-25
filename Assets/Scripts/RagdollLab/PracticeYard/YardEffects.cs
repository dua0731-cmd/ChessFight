using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// What the yard's newer games share for how they look and sound (R1159: YardPieces, YardSnow): a soft cloudy puff to draw
    /// particles with, a particle system that throws out only what it is told to, a voice in space and a sound made from numbers.
    /// </summary>
    static class YardEffects
    {
        static Texture2D puff;

        // A white puff: a soft disc broken up by a little noise.
        static Texture2D Puff()
        {
            if (puff != null) return puff;
            const int n = 64;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = new Vector2((x + .5f) / n * 2f - 1f, (y + .5f) / n * 2f - 1f).magnitude;
                    float cloud = Mathf.PerlinNoise(x * .11f + 5.3f, y * .11f + 2.9f) * .6f + Mathf.PerlinNoise(x * .27f, y * .27f + 9f) * .4f;
                    float a = Mathf.Clamp01(1f - r) * Mathf.Lerp(.55f, 1.15f, cloud);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a * a * (3f - 2f * a)) * 255f));
                }
            puff = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Yard puff", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            puff.SetPixels32(px);
            puff.Apply(true);
            return puff;
        }

        /// <summary>The puff to draw particles with, blended over what is behind it (additive: light). Null without the shader.</summary>
        public static Material PuffLook(Color tint, bool additive = false)
        {
            var shader = Shader.Find(LitMaterials.ParticlesUnlitName);
            if (shader == null) return null;
            var m = new Material(shader) { mainTexture = Puff(), color = tint, name = additive ? "Yard glow" : "Yard puff" };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Puff());
            LitMaterials.MakeTransparent(m, additive);
            return m;
        }

        /// <summary>Particles in the world that come only when emitted, fade out and swell or shrink to <paramref name="grow"/>
        /// times the size they came with. Null without a look to draw them with.</summary>
        public static ParticleSystem Particles(Transform parent, string title, Material look, int most, float gravity, float grow, float drag = 0f)
        {
            if (look == null) return null;
            var go = new GameObject(title);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;   // kept playing with no emission of its own: Emit adds to it
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.gravityModifier = gravity;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.8f, .45f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, grow));
            if (drag > 0f)
            {
                var slow = system.limitVelocityOverLifetime;
                slow.enabled = true;
                slow.limit = 100f;   // only the drag slows them
                slow.drag = drag;
                slow.multiplyDragByParticleSize = false;
                slow.multiplyDragByParticleVelocity = false;
            }
            var draw = go.GetComponent<ParticleSystemRenderer>();
            draw.sharedMaterial = look;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            system.Play();
            return system;
        }

        /// <summary>A voice that sounds from where it is put: whole within <paramref name="near"/> metres, gone at
        /// <paramref name="far"/>. Null in batch mode (no sound device there).</summary>
        public static AudioSource Voice(Transform parent, string title, float near, float far)
        {
            if (Application.isBatchMode) return null;
            var go = new GameObject(title);
            go.transform.SetParent(parent, false);
            var voice = go.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = .9f;
            voice.dopplerLevel = 0f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = near;
            voice.maxDistance = far;
            return voice;
        }

        public static AudioClip Clip(string title, float[] samples, int rate)
        {
            var clip = AudioClip.Create(title, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
