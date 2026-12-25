using ChessFight.Game;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// What flies up off the snow (R1159 ③): small heaped clouds, white on top and blue underneath. A plain white puff cannot be
    /// seen over white ground, and the snow a foot or a fall throws up is mostly seen against just that.
    ///   Four of them stand on one picture, a particle takes one by chance and stays nearly upright (their light comes from
    ///   above). They burst open, hang there and shrink away as they fade: one that only grew thinner and thinner would lie like a
    ///   veil over whoever stands behind it. They end softly where they come up to a body or the ground, and right before the camera.
    /// </summary>
    static class YardSnowPuffs
    {
        const int Side = 2, Tile = 96, Heaps = 9;
        /// <summary>How bright their white is: brighter than what lies there in the sun, or they look grey on it. (Reckoned for the
        /// player's camera, with the yard's grade on, as YardSnow.SnowGlow.)</summary>
        const float White = 2.2f;
        // Their underside, as a share of that white.
        static readonly Color Under = new Color(0.42f, 0.48f, 0.7f);
        /// <summary>How near to a surface they fade (m), and from where to where before the camera.</summary>
        const float SoftOver = 0.07f, NearFrom = 0.35f, NearTo = 1.1f;

        static Texture2D picture;

        static Texture2D Picture()
        {
            if (picture != null) return picture;
            const int n = Side * Tile;
            var px = new Color32[n * n];
            var dice = new System.Random(1225);
            float Roll() => (float)dice.NextDouble();
            var light = new Vector3(-0.3f, 0.8f, 0.5f).normalized;
            var heap = new Vector4[Heaps + 1];   // where each lump of one is, how large, and how far to the front
            for (int tile = 0; tile < Side * Side; tile++)
            {
                heap[0] = new Vector4(0f, -0.12f, 0.5f, 0f);
                for (int i = 0; i < Heaps; i++)
                {
                    float angle = 2f * Mathf.PI * (i + 0.6f * Roll()) / Heaps, far = 0.3f + 0.22f * Roll();
                    heap[i + 1] = new Vector4(far * Mathf.Cos(angle), far * 0.86f * Mathf.Sin(angle) - 0.05f, 0.2f + 0.17f * Roll(), 0.1f * Roll());
                }
                for (int y = 0; y < Tile; y++)
                    for (int x = 0; x < Tile; x++)
                    {
                        float u = (x + 0.5f) / Tile * 2f - 1f, v = (y + 0.5f) / Tile * 2f - 1f, open = 1f;
                        Vector3 facing = Vector3.zero;
                        foreach (var lump in heap)
                        {
                            float dx = (u - lump.x) / lump.z, dy = (v - lump.y) / lump.z, off = dx * dx + dy * dy;
                            if (off >= 1f) continue;
                            float high = Mathf.Sqrt(1f - off);
                            facing += new Vector3(dx, dy, high) * Mathf.Exp(7f * (high * lump.z + lump.w));   // the foremost counts most
                            open *= 1f - high * Mathf.Sqrt(high);
                        }
                        float lit = facing.sqrMagnitude > 1e-6f ? Mathf.SmoothStep(0f, 1f, Vector3.Dot(facing.normalized, light) + 0.08f) : 1f;
                        float alpha = Mathf.SmoothStep(0f, 1f, 1.15f * (1f - open)) * Mathf.Clamp01((1f - Mathf.Sqrt(u * u + v * v)) / 0.18f);
                        Color32 c = Color.Lerp(Under, Color.white, lit);
                        c.a = (byte)(255f * alpha);
                        px[(tile / Side * Tile + y) * n + tile % Side * Tile + x] = c;
                    }
            }
            picture = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Yard snow puffs", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            picture.SetPixels32(px);
            picture.Apply(true, true);
            return picture;
        }

        /// <summary>Particles drawn with them, that come only when emitted (YardEffects.Particles). Null without the shader.</summary>
        public static ParticleSystem Particles(Transform parent, string title, int most, out Material look)
        {
            look = YardEffects.PuffLook(Color.white);
            if (look == null) return null;
            look.name = "Yard snow puffs";
            look.mainTexture = Picture();
            float white = Mathf.LinearToGammaSpace(White);   // (the shader's colour is turned back on its way to it)
            look.color = new Color(white, white, white, 1f);
            // The same two switches as Resources/PortraitGallery/Fx/PG Dust: that one keeps them in a build.
            look.SetFloat("_SoftParticlesEnabled", 1f);
            look.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / SoftOver, 0f, 0f));
            look.EnableKeyword("_SOFTPARTICLES_ON");
            look.SetFloat("_CameraFadingEnabled", 1f);
            look.SetVector("_CameraFadeParams", new Vector4(NearFrom, 1f / (NearTo - NearFrom), 0f, 0f));
            look.EnableKeyword("_FADING_ON");
            var system = YardEffects.Particles(parent, title, look, most, 0.14f, 1f, 3.2f);
            if (system == null) return null;
            var size = system.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f, 5f, 5f), new Keyframe(0.3f, 1.5f, 1f, 1f), new Keyframe(0.6f, 1.65f, 0f, 0f), new Keyframe(1f, 0.75f, -3.5f, -3.5f)));
            var fade = system.colorOverLifetime;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var tiles = system.textureSheetAnimation;
            tiles.enabled = true;
            tiles.numTilesX = tiles.numTilesY = Side;
            tiles.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            tiles.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.9999f);
            return system;
        }
    }
}
