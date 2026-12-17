using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The portrait gallery's one dust (pg-shell 2026-12-13; the user: "먼지 그래픽을 더 좋게 해주고", PLAN.md 2 '먼지 그래픽 ·
    // 동작 다듬기'). Before it, FxG12 · FxAir · FxTop each drew a round blot in code and threw it as an unlit particle, so dust
    // read as round smudges. Now every effect in the gallery calls these few functions and they all share one particle system:
    //  - the texture is an atlas of eight smoke puffs drawn from warped noise (grain, ragged edges, a lighter top), one picked at
    //    random for each particle;
    //  - a puff turns slowly, grows and thins as it ages, is held back by the air (drag) and wanders a little (low noise);
    //  - its material (Resources/PortraitGallery/Fx/PG Dust, kept as an asset so a build keeps the variant) fades where it meets
    //    a wall or the floor (soft particles: both render assets keep the depth texture) and near the camera;
    //  - floor dust (Floor) is wide and low and spreads out along the floor instead of rising;
    //  - the colour is the gallery's warm grey-brown at a low alpha, a little brighter where the sun reaches it (a ray toward the
    //    sun at the puff's birth: a skylight shaft lifts it, a ceiling over it does not).
    // Pictures only (no collider, no time, no sound): where and how much is the caller's, from the clocks every PC shares.
    // Kept faint (the user, 12-13: "먼지는 지금 과하게 나와 약간만"): a few puffs at a time, thin and short-lived, so it is felt
    // rather than seen. Scale thins every call at once (a count of 5 at Scale .35 gives one or two; a steady emitter's motes
    // are kept with that chance), so the other effects need not cut their own numbers; the defaults are small too.
    //
    //   PortraitGalleryDust.Puff(at, dir, amount, size)    a burst going dir (|dir| m/s), e.g. shaken off a moving thing
    //   PortraitGalleryDust.Floor(at, radius, amount, size) a ring of low dust spreading over the floor (a landing, a foot)
    //   PortraitGalleryDust.Mote(at, velocity, size, life)  one puff with its own velocity (for steady emitters: the caller
    //                                                       counts the rate, e.g. dust per wing per second)
    public static class PortraitGalleryDust
    {
        public const int MaxParticles = 160;
        public static float Scale = .35f;     // every call's count (or a mote's chance) times this
        public static float Opacity = 1f;     // every puff's alpha times this
        const string MaterialPath = "PortraitGallery/Fx/PG Dust";
        const int Tiles = 4, Rows = 2, Tile = 128;

        static readonly Color Base = new Color(.80f, .74f, .64f, .16f);   // the gallery's warm grey-brown, faint
        static readonly Color Sunlit = new Color(1f, .95f, .84f, .2f);    // the same in a skylight shaft

        static ParticleSystem system;
        static Texture2D atlas;
        static Light sun;
        static float sunLooked = -10f;

        // A burst of `amount` puffs at `at` going `dir` (its length is the speed, m/s), spreading a little, `size` m across.
        public static void Puff(Vector3 at, Vector3 dir, int amount = 3, float size = .35f)
        {
            var ps = System();
            amount = Thin(amount);
            if (ps == null || amount <= 0) return;
            float speed = dir.magnitude;
            Vector3 way = speed > 1e-4f ? dir / speed : Vector3.up;
            Color tint = Tint(at);
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < amount; i++)
            {
                Vector3 spread = Random.insideUnitSphere * .45f;
                e.position = at + Random.insideUnitSphere * size * .25f;
                e.velocity = (way + spread).normalized * speed * Random.Range(.55f, 1.15f) + Vector3.up * Random.Range(.02f, .1f);
                float s = size * Random.Range(.75f, 1.25f);
                e.startSize3D = new Vector3(s, s, s);
                e.startLifetime = Random.Range(.9f, 1.5f);
                e.rotation = Random.Range(0f, 360f);
                e.startColor = Jitter(tint);
                ps.Emit(e, 1);
            }
        }

        // A ring of `amount` low puffs on the floor at `at` (its y the floor) spreading out to about `radius`.
        public static void Floor(Vector3 at, float radius, int amount = 4, float size = .4f)
        {
            var ps = System();
            amount = Thin(amount);
            if (ps == null || amount <= 0) return;
            Color tint = Tint(at + Vector3.up * .3f);
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < amount; i++)
            {
                float a = (i + Random.value * .8f) / amount * Mathf.PI * 2f;
                Vector3 out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float s = size * Random.Range(.8f, 1.2f);
                e.position = at + out_ * radius * .15f + Vector3.up * s * .2f;
                e.velocity = out_ * radius * Random.Range(.9f, 1.6f) + Vector3.up * Random.Range(0f, .05f);
                e.startSize3D = new Vector3(s * 1.7f, s * .6f, s);   // wide and low: it lies along the floor
                e.startLifetime = Random.Range(1f, 1.6f);
                e.rotation = Random.Range(-12f, 12f);                  // kept flat
                e.startColor = Jitter(tint);
                ps.Emit(e, 1);
            }
        }

        // One puff with its own velocity: for steady emitters that count their own rate.
        public static void Mote(Vector3 at, Vector3 velocity, float size = .3f, float life = 1.1f)
        {
            var ps = System();
            if (ps == null || Random.value >= Scale) return;
            var e = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize3D = Vector3.one * size,
                startLifetime = life * Random.Range(.8f, 1.2f),
                rotation = Random.Range(0f, 360f),
                startColor = Jitter(Tint(at)),
            };
            ps.Emit(e, 1);
        }

        // a count times Scale, the fraction kept by chance (so small counts still give a puff now and then)
        static int Thin(int amount)
        {
            float k = Mathf.Max(0, amount) * Mathf.Max(0f, Scale);
            int n = (int)k;
            return n + (Random.value < k - n ? 1 : 0);
        }

        // ------------------------------------------------------------------ the colour

        static Color Tint(Vector3 at)
        {
            if (Time.unscaledTime - sunLooked > 5f)
            {
                sunLooked = Time.unscaledTime;
                sun = RenderSettings.sun;
                if (sun == null || !sun.isActiveAndEnabled)
                {
                    sun = null;
                    foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (l.type == LightType.Directional && l.isActiveAndEnabled && (sun == null || l.intensity > sun.intensity)) sun = l;
                }
            }
            if (sun == null) return Base;
            bool lit = !Physics.Raycast(at, -sun.transform.forward, 80f, ~0, QueryTriggerInteraction.Ignore);
            return lit ? Sunlit : Base;
        }

        static Color32 Jitter(Color c)
        {
            float v = Random.Range(.93f, 1.05f);
            return new Color(Mathf.Clamp01(c.r * v), Mathf.Clamp01(c.g * v), Mathf.Clamp01(c.b * v), c.a * Opacity * Random.Range(.8f, 1.1f));
        }

        // ------------------------------------------------------------------ the system (made once per scene)

        static ParticleSystem System()
        {
            if (system != null) return system;
            var source = Resources.Load<Material>(MaterialPath);
            if (source == null)
            {
                Debug.LogWarning("[초상화 회랑 먼지] 재질이 없습니다: Resources/" + MaterialPath);
                return null;
            }
            var go = new GameObject("PG dust (fx)");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.maxParticles = MaxParticles;
            main.gravityModifier = -.012f;                 // warm air: it lifts a hair instead of falling
            main.ringBufferMode = ParticleSystemRingBufferMode.PauseUntilReplaced;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;

            // one of the eight puffs, kept for the particle's life
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = Tiles;
            sheet.numTilesY = Rows;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, .999f);
            sheet.cycleCount = 1;

            // grows (fast, then slowly), thins in and out, turns slowly, slows in the air, wanders a little
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            var g = new AnimationCurve(new Keyframe(0f, .55f, 3f, 3f), new Keyframe(.35f, 1.35f, 1.2f, 1.2f), new Keyframe(1f, 2.1f, .6f, .6f));
            grow.size = new ParticleSystem.MinMaxCurve(1f, g);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(.96f, .96f, .98f), 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .12f), new GradientAlphaKey(.55f, .55f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            var turn = ps.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-.2f, .2f);         // rad/s: slow, so floor dust stays near flat
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 2f;
            drag.drag = 1.6f;
            drag.multiplyDragByParticleSize = false;
            drag.multiplyDragByParticleVelocity = false;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .12f;
            noise.frequency = .55f;
            noise.scrollSpeed = .25f;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.damping = true;

            var r = go.GetComponent<ParticleSystemRenderer>();
            var m = new Material(source) { name = "PG Dust (atlas)" };
            m.mainTexture = Atlas();
            m.SetTexture("_BaseMap", m.mainTexture);
            r.sharedMaterial = m;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 1.5f;
            ps.Play();
            system = ps;
            return ps;
        }

        // Eight smoke puffs, 128 px each, in a 4 x 2 atlas: warped fractal noise under a ragged round edge, lighter on top.
        static Texture2D Atlas()
        {
            if (atlas != null) return atlas;
            int w = Tiles * Tile, h = Rows * Tile;
            atlas = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Portrait gallery dust atlas" };
            var pixels = new Color32[w * h];
            for (int f = 0; f < Tiles * Rows; f++)
            {
                int ox = (f % Tiles) * Tile, oy = (Rows - 1 - f / Tiles) * Tile;   // frame 0 top left, as the sheet reads it
                float sx = 13.7f * f + 3.1f, sy = 7.3f * f + 11.9f;
                float lobe = f * 1.7f;
                for (int j = 0; j < Tile; j++)
                    for (int i = 0; i < Tile; i++)
                    {
                        float x = (i + .5f) / Tile * 2f - 1f, y = (j + .5f) / Tile * 2f - 1f;
                        // warp the place, then read three octaves
                        float wx = Fbm(x * 1.6f + sx, y * 1.6f + sy, 2) - .5f, wy = Fbm(x * 1.6f + sy, y * 1.6f + sx + 4f, 2) - .5f;
                        float n = Fbm(x * 2.4f + wx * 1.4f + sx, y * 2.4f + wy * 1.4f + sy, 3);
                        float a = Mathf.Atan2(y, x), r = Mathf.Sqrt(x * x + y * y);
                        float edge = .78f + .12f * Mathf.Sin(a * 2f + lobe) + .07f * Mathf.Sin(a * 5f + lobe * 2.3f) + (n - .5f) * .35f;
                        float body = Mathf.Clamp01(1f - r / Mathf.Max(.2f, edge));
                        body = body * body * (3f - 2f * body);
                        float alpha = Mathf.Clamp01(body * (.35f + 1.05f * n) - .04f);
                        float shade = Mathf.Lerp(.84f, 1f, Mathf.Clamp01(.55f + .45f * y + (n - .5f) * .6f));   // lighter where the top catches the light
                        byte c = (byte)(shade * 255f);
                        pixels[(oy + j) * w + ox + i] = new Color32(c, c, c, (byte)(alpha * 255f));
                    }
            }
            atlas.SetPixels32(pixels);
            atlas.Apply(true, true);
            return atlas;
        }

        static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amp = .5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Mathf.PerlinNoise(x, y);
                norm += amp;
                x = x * 2.03f + 17.1f;
                y = y * 2.03f + 5.3f;
                amp *= .5f;
            }
            return sum / norm;
        }
    }
}
