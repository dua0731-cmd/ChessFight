using System.Collections.Generic;
using ChessFight.VFX;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1114 (user 12-18: "원형 하얀색을 지워주고 지금 보다 훨씬 멋있게 이펙트랑 vfx 만들어봐"): the parts the charged cut's
    /// pictures (SwordFightPawn.ChargeFx.cs) are made of. Every one is drawn with a Sword Fight VFX shader (Assets/VFX/Shaders,
    /// kept in every player build by Resources/VfxShaderKeep); none is a ring or a disc on the floor, none is white:
    /// <list type="bullet">
    /// <item>sprays of glowing particles (Soft Glow Additive on Unity's own particle systems): the motes drawn into the
    /// blade, embers, sparks, wind streaks, the rising aura;</item>
    /// <item>a star glint (Glint Additive, turned to the camera by its shader);</item>
    /// <item>the colour that fills the blade (Blade Fill on the sword's own mesh, <see cref="BladeFill"/>; until 12-27 a straight
    /// strip of light along it, which the user saw as a bar beside the sword);</item>
    /// <item>the band of light a charged blade sweeps (Trail Additive on a mesh made here, <see cref="Sweep"/>);</item>
    /// <item>the light running along the floor, lying flat on it (Trail Additive on a mesh made here, <see cref="FloorBand"/>),
    /// and the furrow it burns into the floor (Scorch Premultiplied: dark char ringed by embers, so its colour holds on a
    /// light floor too, <see cref="Furrow"/>);</item>
    /// <item>the queen's flying crescent (Crescent Additive, VfxCrescent), cracks in the floor (Crack Decal), chips and
    /// dust (Burst Particles, VfxParticleBurst).</item>
    /// </list>
    /// One material a shader, made the first time and dropped with the last fighter (SwordFightPawn.ChargeFxGone); each
    /// part's colours and light are its own (a property block, or the particles' own colour).
    /// </summary>
    internal static class SwordChargeLook
    {
        const string GlowShader = "ChessFight/VFX/Soft Glow Additive", GlintShader = "ChessFight/VFX/Glint Additive",
            BladeShader = "ChessFight/VFX/Blade Fill", TrailShader = "ChessFight/VFX/Trail Additive",
            CrescentShader = "ChessFight/VFX/Crescent Additive", CrackShader = "ChessFight/VFX/Crack Decal",
            BurstShader = "ChessFight/VFX/Burst Particles", ScorchShader = "ChessFight/VFX/Scorch Premultiplied";

        internal static Material Glow, Glint, Blade, Trail, Crescent, Crack, Burst, Scorch;
        internal static Mesh Quad, Cube;

        internal static readonly int ColorId = Shader.PropertyToID("_Color"), CoreColorId = Shader.PropertyToID("_CoreColor"),
            EdgeColorId = Shader.PropertyToID("_EdgeColor"), HotColorId = Shader.PropertyToID("_HotColor"),
            GlowColorId = Shader.PropertyToID("_GlowColor"), IntensityId = Shader.PropertyToID("_Intensity"),
            FadeId = Shader.PropertyToID("_Fade"), ChargeId = Shader.PropertyToID("_Charge"),
            FlashId = Shader.PropertyToID("_Flash"), BaseMapId = Shader.PropertyToID("_BaseMap"), BumpMapId = Shader.PropertyToID("_BumpMap"), TurnId = Shader.PropertyToID("_Turn"), FillId = Shader.PropertyToID("_Fill"),
            FrontId = Shader.PropertyToID("_Front"), FromId = Shader.PropertyToID("_From"), ToId = Shader.PropertyToID("_To"), FaceId = Shader.PropertyToID("_Face"), CoreBoostId = Shader.PropertyToID("_CoreBoost"),
            FalloffId = Shader.PropertyToID("_Falloff"), HeadSoftId = Shader.PropertyToID("_HeadSoft"),
            CoreWidthId = Shader.PropertyToID("_CoreWidth"), GlowFalloffId = Shader.PropertyToID("_GlowFalloff"),
            StreaksId = Shader.PropertyToID("_Streaks"), StreakSharpId = Shader.PropertyToID("_StreakSharp"),
            StreakMixId = Shader.PropertyToID("_StreakMix"), StreakSpreadId = Shader.PropertyToID("_StreakSpread"),
            ReachId = Shader.PropertyToID("_Reach"), MaxReachId = Shader.PropertyToID("_MaxReach"), HeatId = Shader.PropertyToID("_Heat"),
            BoxId = Shader.PropertyToID("_Box"), SeedId = Shader.PropertyToID("_Seed"), LightId = Shader.PropertyToID("_Light"),
            DentId = Shader.PropertyToID("_Dent"), DentDarkId = Shader.PropertyToID("_DentDark"), WidthId = Shader.PropertyToID("_Width"),
            EdgeBoostId = Shader.PropertyToID("_EdgeBoost"), DissolveId = Shader.PropertyToID("_Dissolve"),
            RaggedId = Shader.PropertyToID("_Ragged"), ScrollSpeedId = Shader.PropertyToID("_ScrollSpeed"),
            NoiseScaleId = Shader.PropertyToID("_NoiseScale"), UFadeId = Shader.PropertyToID("_UFade"),
            VFadeId = Shader.PropertyToID("_VFade"), EdgeSoftnessId = Shader.PropertyToID("_EdgeSoftness"),
            WispId = Shader.PropertyToID("_Wisp"), GlowWidthId = Shader.PropertyToID("_GlowWidth");

        /// <summary>The materials and meshes; false when a shader is missing (then nothing is drawn).</summary>
        internal static bool Ready()
        {
            if (Glow != null && Glint != null && Blade != null && Trail != null && Crescent != null && Crack != null && Burst != null
                && Scorch != null && Quad != null && Cube != null) return true;
            if (Glow == null) Glow = Make(GlowShader);
            if (Glint == null) Glint = Make(GlintShader);
            if (Blade == null) Blade = Make(BladeShader);
            if (Trail == null) Trail = Make(TrailShader);
            if (Crescent == null) Crescent = Make(CrescentShader);
            if (Crack == null) Crack = Make(CrackShader);
            if (Burst == null) Burst = Make(BurstShader);
            if (Scorch == null) Scorch = Make(ScorchShader);
            if (Quad == null) Quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (Cube == null) Cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            return Glow != null && Glint != null && Blade != null && Trail != null && Crescent != null && Crack != null && Burst != null
                   && Scorch != null && Quad != null && Cube != null;
        }

        static Material Make(string shader)
        {
            var s = VfxShaderKeep.Find(shader);   // R526: Shader.Find alone can miss it in a player build
            if (s == null) return null;
            var m = new Material(s) { name = "Charge " + shader.Substring(shader.LastIndexOf('/') + 1), hideFlags = HideFlags.HideAndDontSave };
            // The looks that are the same on every part (the rest per part, in its property block).
            if (shader == TrailShader)
            {
                // A core only a little over the glow: a hot core far over it goes white under the tonemapper.
                m.SetFloat(CoreBoostId, 1f);
                m.SetFloat(FalloffId, 1.25f);
                m.SetFloat(HeadSoftId, .06f);
                m.SetFloat(CoreWidthId, .16f);
                m.SetFloat(GlowFalloffId, .9f);
                // Few and soft: many sharp ones read as the grooves of a record round the fighter (12-28).
                m.SetFloat(StreaksId, 7f);
                m.SetFloat(StreakSharpId, 2.2f);
                m.SetFloat(StreakMixId, .5f);
                m.SetFloat(WispId, .85f);
                m.SetFloat(StreakSpreadId, .6f);
            }
            else if (shader == CrackShader)
            {
                // A small dent: the cracks are the picture, not a ring round them.
                m.SetFloat(DentId, .22f);
                m.SetFloat(DentDarkId, .3f);
                m.SetFloat(LightId, 1.25f);
                // Fine lines: at the shader's own width they filled a ring of light in the first moment, and lay on the
                // board as thick worms after it (12-28).
                m.SetFloat(WidthId, .045f);
                m.SetFloat(GlowWidthId, 1.7f);
            }
            else if (shader == CrescentShader) m.SetFloat(EdgeBoostId, 1.3f);
            else if (shader == ScorchShader)
            {
                // Its own ends are faded by the furrow's vertex alpha (u runs in metres, not 0..1 over the furrow).
                m.SetFloat(UFadeId, 0f);
                m.SetFloat(VFadeId, .35f);
                m.SetFloat(CoreWidthId, .24f);
                m.SetFloat(RaggedId, .6f);
                m.SetFloat(EdgeSoftnessId, .18f);
                m.SetVector(ScrollSpeedId, new Vector4(.9f, 0f, 0f, 0f));
                m.SetVector(NoiseScaleId, new Vector4(Furrow.Cells, 2f, 0f, 0f));
            }
            return m;
        }

        internal static void Drop()
        {
            foreach (var m in new[] { Glow, Glint, Blade, Trail, Crescent, Crack, Burst, Scorch })
                if (m != null) Object.Destroy(m);
            Glow = Glint = Blade = Trail = Crescent = Crack = Burst = Scorch = null;
        }

        /// <summary>Every material drawn once (SwordFightPrewarm, under the loading screen), so no shader is first built in
        /// the middle of a fight.</summary>
        internal static void Prewarm(System.Action<Material, Mesh> draw)
        {
            if (!Ready()) return;
            draw(Glow, Quad);
            draw(Glint, Quad);
            draw(Blade, Quad);
            draw(Trail, Quad);
            draw(Crescent, Quad);
            draw(Crack, Cube);
            draw(Burst, Quad);
            draw(Scorch, Quad);
        }

        internal static void Quiet(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>A colour brought into 0..1 keeping its hue (a particle's colour cannot go past 1; its light is the
        /// spray's <see cref="Spray.light"/>).</summary>
        internal static Color Ldr(Color c)
        {
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (m > 1f) c = new Color(c.r / m, c.g / m, c.b / m);
            c.a = 1f;
            return c;
        }

        // ---------------------------------------------------------------- parts

        /// <summary>One mesh part under the kit's root with its own property block.</summary>
        internal sealed class Part
        {
            public GameObject go;
            public Renderer view;
            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            public Transform T => go.transform;
            public void Apply() { if (view != null) view.SetPropertyBlock(block); }
        }

        internal static Part MakePart(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject("Charge " + name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            Quiet(r);
            return new Part { go = go, view = r };
        }

        /// <summary>The colour filling a charging blade: the sword's own mesh drawn once more with the Blade Fill shader, so it
        /// lies on the blade whatever its outline. Beside the model under the sword, not under the model: a skill's copy of
        /// the model (SwordFightPawn.BuildSwordCopy) must not take it along.</summary>
        internal sealed class BladeFill
        {
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            MeshRenderer source, view;

            /// <summary>Drawn this frame on <paramref name="model"/> (null: none to draw on), filled
            /// <paramref name="fill"/> of the way from <paramref name="start"/> (metres up the mesh) to its point;
            /// <paramref name="full"/> 0..1 = fully charged, <paramref name="flash"/> 1 as a level is reached, dying away.</summary>
            internal void Draw(Transform sword, Transform model, float start, float fill, float front, float full, float flash,
                float light, float fade, Color glow, Color core)
            {
                if (model == null || !model.gameObject.activeInHierarchy) { Hide(); return; }
                if (source == null || view == null || !source.transform.IsChildOf(model))
                {
                    // The first frame, or the sword changed (another piece, a skin come in).
                    Destroy();
                    source = model.GetComponentInChildren<MeshRenderer>();
                    var shape = source != null ? source.GetComponent<MeshFilter>() : null;
                    if (shape == null || shape.sharedMesh == null) { source = null; return; }
                    var part = MakePart(sword, "blade fill", shape.sharedMesh, Blade);
                    part.go.layer = source.gameObject.layer;
                    view = (MeshRenderer)part.view;
                    block.Clear();
                    block.SetFloat(ToId, shape.sharedMesh.bounds.max.y);
                    // The sword's own picture and relief: its engraving is what lights up.
                    var steel = source.sharedMaterial;
                    Texture picture = steel != null && steel.HasTexture(BaseMapId) ? steel.GetTexture(BaseMapId) : null;
                    Texture relief = steel != null && steel.HasTexture(BumpMapId) ? steel.GetTexture(BumpMapId) : null;
                    if (picture != null) block.SetTexture(BaseMapId, picture);
                    if (relief != null) block.SetTexture(BumpMapId, relief);
                }
                var from = source.transform;
                view.transform.SetPositionAndRotation(from.position, from.rotation);
                Vector3 size = from.lossyScale, under = sword.lossyScale;
                view.transform.localScale = new Vector3(size.x / under.x, size.y / under.y, size.z / under.z);
                view.enabled = source.enabled;
                view.forceRenderingOff = source.forceRenderingOff;
                if (!view.gameObject.activeSelf) view.gameObject.SetActive(true);
                block.SetFloat(FromId, start);
                block.SetFloat(FillId, fill);
                block.SetFloat(FrontId, front);
                block.SetFloat(ChargeId, full);
                block.SetFloat(FlashId, flash);
                block.SetFloat(IntensityId, light);
                block.SetFloat(FadeId, fade);
                block.SetColor(ColorId, glow);
                block.SetColor(CoreColorId, core);
                view.SetPropertyBlock(block);
            }

            void Hide() { if (view != null) view.gameObject.SetActive(false); }

            internal void Destroy()
            {
                if (view != null) Object.Destroy(view.gameObject);
                view = null;
                source = null;
            }
        }

        // ---------------------------------------------------------------- particle sprays

        /// <summary>How a spray of glowing particles looks and moves (Soft Glow Additive; each particle's colour between
        /// <see cref="a"/> and <see cref="b"/>, its light times <see cref="light"/>).</summary>
        internal struct Spray
        {
            public Vector2 life, speed, size;
            public float gravity, drag, stretch, light, noise;
            public bool local;
            public Color a, b;
            public int max;
        }

        /// <summary>A particle system for <paramref name="s"/>, made off and still: the caller shapes and places it, then
        /// <see cref="Start"/>s it.</summary>
        internal static ParticleSystem MakeSpray(Transform parent, string name, Spray s)
        {
            var go = new GameObject("Charge " + name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(s.life.x, s.life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(s.speed.x, s.speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(s.size.x, s.size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(Ldr(s.a), Ldr(s.b));
            main.gravityModifier = s.gravity;
            main.simulationSpace = s.local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(4, s.max);
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .02f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .1f), new GradientAlphaKey(.8f, .55f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var shrink = ps.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, .35f));
            if (s.drag > 0f)
            {
                var limit = ps.limitVelocityOverLifetime;
                limit.limit = 1000f;
                limit.dampen = 0f;
                limit.drag = s.drag;
                limit.multiplyDragByParticleSize = false;
                limit.multiplyDragByParticleVelocity = false;
                limit.enabled = true;
            }
            if (s.noise > 0f)
            {
                var noise = ps.noise;
                noise.strength = s.noise;
                noise.frequency = 1.4f;
                noise.scrollSpeed = .6f;
                noise.quality = ParticleSystemNoiseQuality.Low;
                noise.enabled = true;
            }
            var view = go.GetComponent<ParticleSystemRenderer>();
            view.sharedMaterial = Glow;
            Quiet(view);
            if (s.stretch > 0f)
            {
                view.renderMode = ParticleSystemRenderMode.Stretch;
                view.velocityScale = s.stretch;
                view.lengthScale = 1f;
            }
            var block = new MaterialPropertyBlock();
            block.SetColor(ColorId, Color.white);
            block.SetFloat(IntensityId, s.light);
            block.SetFloat(FadeId, 1f);
            view.SetPropertyBlock(block);
            return ps;
        }

        /// <summary>Shapes: from a ball's surface (radius in metres, thickness 0 the surface .. 1 all of it).</summary>
        internal static void BallShape(ParticleSystem ps, float radius, float thickness = 0f)
        {
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            shape.radiusThickness = thickness;
        }

        /// <summary>Out along the system's +Z within <paramref name="angle"/> degrees, from a disc of <paramref name="radius"/>.</summary>
        internal static void ConeShape(ParticleSystem ps, float angle, float radius, float thickness = 1f)
        {
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = Mathf.Max(.001f, radius);
            shape.radiusThickness = thickness;
        }

        /// <summary>Out from a flat circle round the system's place (lying level), along the floor.</summary>
        internal static void FlatCircleShape(ParticleSystem ps, float radius, float thickness = 0f)
        {
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Max(.001f, radius);
            shape.radiusThickness = thickness;
            shape.arc = 360f;
            shape.rotation = new Vector3(90f, 0f, 0f);
        }

        /// <summary>From a thin box along the system's +Z (a blade's length), each way at random.</summary>
        internal static void BladeShape(ParticleSystem ps, float length)
        {
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(.04f, .04f, Mathf.Max(.05f, length));
            shape.randomDirectionAmount = 1f;
        }

        /// <summary>Turned on (its emission from now on is the caller's: a rate, or <see cref="Emit"/>).</summary>
        internal static void Start(ParticleSystem ps)
        {
            ps.gameObject.SetActive(true);
            ps.Play(true);
        }

        /// <summary><paramref name="count"/> at once (times the quality's particle share, VfxCue.Density).</summary>
        internal static void Emit(ParticleSystem ps, int count)
        {
            if (ps == null) return;
            ps.Emit(Mathf.Max(1, Mathf.RoundToInt(count * VfxCue.Density)));
        }

        internal static void Rate(ParticleSystem ps, float perSecond)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.rateOverTime = perSecond * VfxCue.Density;
        }

        /// <summary>Sparks shed by a blade's point as it goes round <paramref name="grip"/> from <paramref name="was"/> to
        /// <paramref name="now"/> (a frame's worth): each from its own place on the arc, on the way the point was going there
        /// but at its own speed and a little its own way. Given one by one: a rate over distance with the point's speed
        /// inherited threw a frame's sparks off as one bundle of parallel needles, right across the board (12-28).
        /// <paramref name="carry"/> keeps the part of a spark left over for the next frame.</summary>
        internal static void Shed(ParticleSystem ps, Vector3 grip, Vector3 was, Vector3 now, float perMetre, ref float carry)
        {
            if (ps == null) return;
            Vector3 a = was - grip, b = now - grip;
            carry = Mathf.Min(carry + Vector3.Distance(was, now) * perMetre * VfxCue.Density, 24f);
            for (; carry >= 1f; carry -= 1f)
            {
                float t = Random.value;
                Vector3 arm = Vector3.Slerp(a, b, t), on = Vector3.Slerp(a, b, t + .05f) - Vector3.Slerp(a, b, t - .05f);
                if (on.sqrMagnitude < 1e-8f) on = b - a;
                float r = Random.value;
                var one = new ParticleSystem.EmitParams
                {
                    position = grip + arm * Random.Range(.82f, 1.03f),
                    // Most of them slow, a few quick.
                    velocity = on.normalized * Mathf.Lerp(.6f, 5.5f, r * r) + arm.normalized * Random.Range(-.2f, 1.3f)
                               + Random.insideUnitSphere * 1.1f,
                    startSize = Mathf.Lerp(.014f, .042f, Random.value * Random.value),
                };
                ps.Emit(one, 1);
            }
        }

        /// <summary>No more from it; it goes once its last particles have died (or with the kit's root before that).</summary>
        internal static void Linger(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Object.Destroy(ps.gameObject, ps.main.startLifetime.constantMax + .1f);
        }

        /// <summary>A one-off burst: made, shaped by <paramref name="shape"/>, <paramref name="count"/> thrown at once and
        /// gone after its longest life.</summary>
        internal static ParticleSystem Puff(Transform parent, string name, Spray s, Vector3 at, Quaternion turn,
            System.Action<ParticleSystem> shape, int count)
        {
            s.max = Mathf.Max(s.max, count + 4);
            var ps = MakeSpray(parent, name, s);
            ps.transform.SetPositionAndRotation(at, turn);
            shape?.Invoke(ps);
            Start(ps);
            Emit(ps, count);
            Linger(ps);
            return ps;
        }

        // ---------------------------------------------------------------- chips, dust and embers (Burst Particles)

        /// <summary>A VfxParticleBurst at <paramref name="at"/> (its floor), made off with plain values: the caller sets its
        /// look and throw, then <see cref="Fire"/>s it.</summary>
        internal static VfxParticleBurst NewBurst(Transform parent, string name, Vector3 at, int seed)
        {
            var go = new GameObject("Charge " + name, typeof(MeshFilter), typeof(MeshRenderer));
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.identity);
            var view = go.GetComponent<MeshRenderer>();
            view.sharedMaterial = Burst;
            Quiet(view);
            var b = go.AddComponent<VfxParticleBurst>();
            b.burstAt = 0f;
            b.seed = seed;
            b.floor = true;
            b.delay = 0f;
            b.spin = 0f;
            b.depthFade = .05f;
            return b;
        }

        /// <summary>Thrown now; it and its mesh go after its longest life.</summary>
        internal static void Fire(VfxParticleBurst b)
        {
            b.count = Mathf.Max(1, Mathf.RoundToInt(b.count * VfxCue.Density));
            b.gameObject.SetActive(true);
            var mesh = b.GetComponent<MeshFilter>().sharedMesh;
            float after = b.life.y + b.delay + .15f;
            Object.Destroy(b.gameObject, after);
            // Its mesh is its own (made as it was turned on) and outlives it otherwise.
            if (mesh != null && mesh != Quad && mesh != Cube) Object.Destroy(mesh, after);
        }

        /// <summary>Stone chips thrown up from where a blow lands (dark, laid over the floor's colour, falling back).</summary>
        internal static void Chips(Transform parent, Vector3 at, int count, float up, float spread)
        {
            var b = NewBurst(parent, "chips", at, Random.Range(1, 9999));
            b.count = count;
            b.ringRadius = new Vector2(.05f, .3f);
            b.startHeight = new Vector2(.02f, .12f);
            b.outSpeed = new Vector2(.6f, spread);
            b.upSpeed = new Vector2(up * .55f, up);
            b.life = new Vector2(.45f, .8f);
            b.sizeScale = new Vector2(.6f, 1.3f);
            b.gravity = 15f;
            b.drag = .6f;
            b.spin = 540f;
            b.colorStart = new Color(.16f, .13f, .11f);
            b.colorEnd = new Color(.1f, .085f, .07f);
            b.brightness = 1f;
            b.alphaStart = 1f;
            b.alphaEnd = 0f;
            b.fadeIn = .02f;
            b.sizeStart = .055f;
            b.sizeEnd = .03f;
            b.stretch = 0f;
            b.soft = .15f;
            b.hard = .85f;
            b.additive = 0f;
            Fire(b);
        }

        /// <summary>Dust rolled out along the floor from round <paramref name="at"/> (dull, never white: a warm dark grey).</summary>
        internal static void Dust(Transform parent, Vector3 at, int count, float ring, float speed)
        {
            var b = NewBurst(parent, "dust", at, Random.Range(1, 9999));
            b.count = count;
            b.ringRadius = new Vector2(ring * .5f, ring);
            b.startHeight = new Vector2(.02f, .2f);
            b.outSpeed = new Vector2(speed * .6f, speed);
            b.upSpeed = new Vector2(.2f, .9f);
            b.life = new Vector2(.5f, .85f);
            b.sizeScale = new Vector2(.7f, 1.3f);
            b.gravity = .5f;
            b.drag = 3.2f;
            b.colorStart = new Color(.34f, .29f, .24f);
            b.colorEnd = new Color(.27f, .23f, .2f);
            b.brightness = 1f;
            b.alphaStart = .55f;
            b.alphaEnd = 0f;
            b.fadeIn = .08f;
            b.sizeStart = .28f;
            b.sizeEnd = .85f;
            b.stretch = 0f;
            b.soft = .9f;
            b.hard = 0f;
            b.additive = 0f;
            Fire(b);
        }

        /// <summary>Embers thrown up from a blow (adding light, the piece's colour, cooling as they fall).</summary>
        internal static void Embers(Transform parent, Vector3 at, int count, float up, Color glow, Color core, float light)
        {
            var b = NewBurst(parent, "embers", at, Random.Range(1, 9999));
            b.count = count;
            b.ringRadius = new Vector2(.05f, .35f);
            b.startHeight = new Vector2(.05f, .25f);
            b.outSpeed = new Vector2(.8f, 2.6f);
            b.upSpeed = new Vector2(up * .5f, up);
            b.life = new Vector2(.45f, .85f);
            b.sizeScale = new Vector2(.6f, 1.3f);
            b.gravity = 7f;
            b.drag = 1.2f;
            b.colorStart = Ldr(core);
            b.colorEnd = Ldr(glow);
            b.brightness = light;
            b.alphaStart = 1f;
            b.alphaEnd = 0f;
            b.fadeIn = .02f;
            // Small and drawn out by their speed: at 7 cm they were grains of rice (12-28).
            b.sizeStart = .036f;
            b.sizeEnd = .01f;
            b.stretch = .05f;
            b.soft = .7f;
            b.hard = 0f;
            b.additive = 1f;
            Fire(b);
        }

        // ---------------------------------------------------------------- the band a charged blade sweeps

        /// <summary>Quads across a band that comes to a point: with one, its texture zigzags where it narrows (each triangle
        /// stretches it its own way).</summary>
        const int Across = 8;

        /// <summary>A band's next row, from <paramref name="from"/> (v 0) to <paramref name="to"/> (v 1).</summary>
        static void Row(List<Vector3> verts, List<Vector3> uvs, List<Color> colors, Vector3 from, Vector3 to, float u, float along, float alpha)
        {
            // The shader multiplies by the vertex colour (a mesh without colours is not white on every graphics API).
            var c = new Color(1f, 1f, 1f, alpha);
            for (int j = 0; j <= Across; j++)
            {
                float v = j / (float)Across;
                verts.Add(Vector3.Lerp(from, to, v));
                uvs.Add(new Vector3(u, v, along));
                colors.Add(c);
            }
        }

        static void Rows(List<int> tris, int verts)
        {
            const int Wide = Across + 1;
            for (int row = 0; row + 2 * Wide <= verts; row += Wide)
                for (int j = 0; j < Across; j++)
                {
                    int i = row + j;
                    tris.Add(i); tris.Add(i + Wide); tris.Add(i + 1);
                    tris.Add(i + 1); tris.Add(i + Wide); tris.Add(i + Wide + 1);
                }
        }

        /// <summary>0 at a band's end, 1 from <paramref name="over"/> metres in: a point, rounding off into the full width.</summary>
        static float Taper(float metres, float over)
        {
            float t = Mathf.Clamp01(metres / over);
            return t * (2f - t);
        }

        /// <summary>
        /// The band of light a charged blade sweeps (Trail Additive): from <see cref="inner"/> metres in from the blade's
        /// point to <see cref="outer"/> past it. Made from the blade as it is drawn on this screen, a sample a frame and a
        /// smooth curve between them (a step every few degrees, so a slow screen's cut is an arc too, not chords).
        /// 12-28 (user: "모아서 베기 끝 vfx 자연스럽게 해줘"): a stroke, not a sheet cut out with scissors - it comes to a point
        /// where the cut began and, as the blade slows, where it ended; each stretch draws in to the line the point ran as it
        /// ages over <see cref="life"/> seconds, and is torn into wisps (the shader's _Wisp). A blade that hardly moves lays
        /// nothing down.
        /// </summary>
        internal sealed class Sweep
        {
            struct Sample
            {
                public Vector3 grip, way;
                public float length, time, along;
            }

            /// <summary>Degrees a step of the curve; metres of the point's way over which the stroke opens out where it began;
            /// and closes at its head, while the blade runs and once it has stopped.</summary>
            const float StepDegrees = 4f, OpenIn = 1f, CloseIn = .4f, CloseStopped = 1.2f;
            /// <summary>Metres the point must move to lay down more; the point's speed (m/s) under which the head closes, and how
            /// fast it does (metres a second).</summary>
            const float Least = .02f, Quick = 12f, Closing = 16f;
            readonly List<Sample> samples = new List<Sample>();
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector3> uvs = new List<Vector3>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> tris = new List<int>();
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            public readonly GameObject go;
            readonly Mesh mesh;
            readonly MeshRenderer view;
            public float life, inner, outer;
            float close = CloseIn, drawnAt = -1f, peak;
            bool ended;

            public Sweep(Transform parent, float life, float inner, float outer)
            {
                this.life = life;
                this.inner = inner;
                this.outer = outer;
                go = new GameObject("Charge sweep", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                // Its mesh is in world space.
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                mesh = new Mesh { name = "Charge sweep", hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                view = go.GetComponent<MeshRenderer>();
                view.sharedMaterial = Trail;
                Quiet(view);
                view.enabled = false;
            }

            public void Add(Vector3 guard, Vector3 point, float time)
            {
                Vector3 along = point - guard;
                float length = along.magnitude;
                if (length < .05f || ended) return;
                float ran = 0f;
                if (samples.Count > 0)
                {
                    var last = samples[samples.Count - 1];
                    Vector3 went = point - (last.grip + last.way * last.length);
                    float step = went.magnitude;
                    if (step < Least) return;
                    // The cut is over once the blade has slowed well under its best, or turns back: what it does after that
                    // (the follow-through, the way home) hung a curl on the stroke's end.
                    // Over a few hundredths of a second: a seen fighter's sword can stand for a frame between two snapshots.
                    int from = samples.Count - 1;
                    while (from > 0 && time - samples[from].time < .04f) from--;
                    float speed = (last.along + step - samples[from].along) / Mathf.Max(time - samples[from].time, .02f);
                    peak = Mathf.Max(peak, speed);
                    if (peak > 7f && speed < .3f * peak) { ended = true; return; }
                    if (samples.Count > 1)
                    {
                        var before = samples[samples.Count - 2];
                        Vector3 was = last.grip + last.way * last.length - (before.grip + before.way * before.length);
                        if (peak > 7f && Vector3.Dot(was, went) < 0f) { ended = true; return; }
                    }
                    ran = last.along + step;
                }
                samples.Add(new Sample { grip = guard, way = along / length, length = length, time = time, along = ran });
            }

            /// <summary>Drawn as it is at <paramref name="now"/>; false once all of it has died away.</summary>
            public bool Draw(float now, Color glow, Color core, float light)
            {
                while (samples.Count > 1 && now - samples[1].time > life) samples.RemoveAt(0);
                int n = samples.Count;
                if (n < 2 || now - samples[n - 1].time > life)
                {
                    view.enabled = false;
                    return n > 0 && now - samples[n - 1].time <= life;
                }
                verts.Clear(); uvs.Clear(); colors.Clear(); tris.Clear();
                float end = samples[n - 1].along;
                // The head draws to a point as the blade slows (its speed over the last few hundredths of a second).
                int back = n - 1;
                while (back > 0 && samples[n - 1].time - samples[back].time < .04f) back--;
                float pace = (end - samples[back].along) / Mathf.Max(now - samples[back].time, 1e-3f);
                float want = ended ? CloseStopped : Mathf.Lerp(CloseStopped, CloseIn, pace / Quick);
                close = Mathf.MoveTowards(close, want, (drawnAt < 0f ? 0f : now - drawnAt) * Closing);
                drawnAt = now;
                for (int i = 0; i < n; i++)
                {
                    var a = samples[i];
                    var b = i < n - 1 ? samples[i + 1] : a;
                    int steps = i == n - 1 ? 1 : Mathf.Clamp(Mathf.CeilToInt(Vector3.Angle(a.way, b.way) / StepDegrees), 1, 24);
                    // The blade's turning at the two ends, from their neighbours: the curve runs on through every sample.
                    Vector3 leave = Turning(i), arrive = Turning(Mathf.Min(i + 1, n - 1));
                    float span = b.time - a.time;
                    for (int k = 0; k < steps; k++)
                    {
                        float t = k / (float)steps, t2 = t * t, t3 = t2 * t;
                        Vector3 way = (2f * t3 - 3f * t2 + 1f) * a.way + (t3 - 2f * t2 + t) * span * leave
                                      + (3f * t2 - 2f * t3) * b.way + (t3 - t2) * span * arrive;
                        way = way.sqrMagnitude > 1e-4f ? way.normalized : a.way;
                        Vector3 point = Vector3.Lerp(a.grip, b.grip, t) + way * Mathf.Lerp(a.length, b.length, t);
                        float ran = Mathf.Lerp(a.along, b.along, t);
                        float aged = Mathf.Clamp01((now - Mathf.Lerp(a.time, b.time, t)) / life);
                        float wide = Taper(ran, OpenIn) * Taper(end - ran, close);
                        Row(verts, uvs, colors, point - way * (inner * wide * (1f - .8f * aged)),
                            point + way * (outer * wide * (1f - .35f * aged)), 1f - aged, ran, Mathf.Lerp(.25f, 1f, wide));
                    }
                }
                Rows(tris, verts.Count);
                mesh.Clear();
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(colors);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                block.SetColor(ColorId, glow);
                block.SetColor(CoreColorId, core);
                block.SetFloat(IntensityId, light);
                block.SetFloat(FadeId, 1f);
                view.SetPropertyBlock(block);
                view.enabled = true;
                return true;
            }

            /// <summary>How fast the blade's direction was turning at sample <paramref name="i"/> (a second).</summary>
            Vector3 Turning(int i)
            {
                var a = samples[Mathf.Max(i - 1, 0)];
                var b = samples[Mathf.Min(i + 1, samples.Count - 1)];
                return (b.way - a.way) / Mathf.Max(b.time - a.time, 1e-4f);
            }

            public void Destroy()
            {
                if (mesh != null) Object.Destroy(mesh);
                if (go != null) Object.Destroy(go);
            }
        }

        // ---------------------------------------------------------------- cracks in the floor

        /// <summary>Cracks run out from <paramref name="floor"/> (Crack Decal on Unity's cube: only floor facing up inside the
        /// box), up to <paramref name="reach"/> m, hot in the piece's colours and cooling to dark scorched lines.</summary>
        internal static Part MakeCrack(Transform parent, Vector3 floor, float reach, Color hot, Color glow)
        {
            const float Height = 1.6f, Sink = .7f;
            var p = MakePart(parent, "cracks", Cube, Crack);
            float side = 2.3f * reach;
            p.T.SetPositionAndRotation(floor + Vector3.up * (Height * .5f - Sink), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            p.T.localScale = new Vector3(side, Height, side);
            p.block.SetColor(HotColorId, hot);
            p.block.SetColor(GlowColorId, glow);
            p.block.SetFloat(MaxReachId, reach);
            p.block.SetFloat(BoxId, side);
            p.block.SetFloat(SeedId, Random.Range(0f, 100f));
            return p;
        }

        /// <summary>The cracks <paramref name="age"/> seconds after the blow: run out in <paramref name="grow"/>, cooled over
        /// about <paramref name="cool"/>, gone over the last <paramref name="fadeOut"/> of <paramref name="life"/>.</summary>
        internal static void DrawCrack(Part p, float reach, float age, float grow, float cool, float life, float fadeOut)
        {
            float run = Mathf.Clamp01(age / grow);
            // From well out at once: from nothing, the first moment was a small ring of light with no crack in it (12-28).
            p.block.SetFloat(ReachId, reach * Mathf.Lerp(.45f, 1f, 1f - (1f - run) * (1f - run)));
            p.block.SetFloat(HeatId, Mathf.Exp(-3f * age / cool));
            p.block.SetFloat(FadeId, 1f - Mathf.SmoothStep(0f, 1f, (age - (life - fadeOut)) / fadeOut));
            p.Apply();
        }

        // ---------------------------------------------------------------- the light running along the floor

        /// <summary>
        /// A band of light lying flat on the floor along where something runs (Trail Additive, as <see cref="Sweep"/>): the
        /// caller lays its head down a frame at a time (<see cref="Add"/>, points on the floor), <see cref="width"/> across
        /// at the head and narrowing toward its tail; each stretch dies away over <see cref="life"/> seconds from when it
        /// was laid, its streaks of light running along it. Flat on the floor, not turned to the camera (VfxPathRibbon's
        /// way, which stood a floor path up on its edge), so it is light on the ground seen from every side.
        /// </summary>
        internal sealed class FloorBand
        {
            struct Sample
            {
                public Vector3 at;
                public float time;
            }

            /// <summary>Metres over the floor: clear of it, under any piece's feet.</summary>
            const float Lift = .035f;
            readonly List<Sample> samples = new List<Sample>();
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector3> uvs = new List<Vector3>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> tris = new List<int>();
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            public readonly GameObject go;
            readonly Mesh mesh;
            readonly MeshRenderer view;
            public float life, width;

            public FloorBand(Transform parent, float life, float width)
            {
                this.life = life;
                this.width = width;
                go = new GameObject("Charge floor band", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
                mesh = new Mesh { name = "Charge floor band", hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                view = go.GetComponent<MeshRenderer>();
                view.sharedMaterial = Trail;
                Quiet(view);
                view.enabled = false;
            }

            /// <summary>The head laid down at <paramref name="at"/> (on the floor) at <paramref name="time"/>.</summary>
            public void Add(Vector3 at, float time)
            {
                if (samples.Count > 0 && (at - samples[samples.Count - 1].at).sqrMagnitude < .03f * .03f) return;
                samples.Add(new Sample { at = at, time = time });
            }

            /// <summary>Drawn as it is at <paramref name="now"/>; false once all of it has died away.</summary>
            public bool Draw(float now, Color glow, Color core, float light)
            {
                while (samples.Count > 1 && now - samples[1].time > life) samples.RemoveAt(0);
                if (samples.Count < 2 || now - samples[samples.Count - 1].time > life)
                {
                    view.enabled = false;
                    return samples.Count > 0 && now - samples[samples.Count - 1].time <= life;
                }
                verts.Clear(); uvs.Clear(); colors.Clear(); tris.Clear();
                int n = samples.Count;
                float length = 0f, along = 0f;
                for (int i = 1; i < n; i++) length += Vector3.Distance(samples[i].at, samples[i - 1].at);
                for (int i = 0; i < n; i++)
                {
                    Vector3 way = samples[Mathf.Min(i + 1, n - 1)].at - samples[Mathf.Max(i - 1, 0)].at;
                    way.y = 0f;
                    if (way.sqrMagnitude < 1e-6f) way = Vector3.forward;
                    Vector3 side = Vector3.Cross(Vector3.up, way.normalized);
                    float u = 1f - Mathf.Clamp01((now - samples[i].time) / life);
                    if (i > 0) along += Vector3.Distance(samples[i].at, samples[i - 1].at);
                    // A point at both ends, a streak: it was a bar of light.
                    float wide = Taper(along, .9f) * Taper(length - along, .5f);
                    float half = .5f * width * Mathf.Lerp(.3f, 1f, u) * wide;
                    Vector3 p = samples[i].at + Vector3.up * Lift;
                    Row(verts, uvs, colors, p - side * half, p + side * half, u, 0f, Mathf.Lerp(.2f, 1f, wide));
                }
                Rows(tris, verts.Count);
                mesh.Clear();
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(colors);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                block.SetColor(ColorId, glow);
                block.SetColor(CoreColorId, core);
                block.SetFloat(IntensityId, light);
                block.SetFloat(FadeId, 1f);
                // A smooth line with a hot core: the sweep's fine streaks broke into dashes seen along the floor.
                block.SetFloat(StreakMixId, .2f);
                block.SetFloat(WispId, 0f);
                block.SetFloat(CoreWidthId, .34f);
                view.SetPropertyBlock(block);
                view.enabled = true;
                return true;
            }

            public void Destroy()
            {
                if (mesh != null) Object.Destroy(mesh);
                if (go != null) Object.Destroy(go);
            }
        }

        /// <summary>
        /// The furrow a running blow burns into the floor (Scorch Premultiplied on a flat mesh made here): dark char down
        /// the middle, embers in the piece's colour round it, hot where the head has just gone and cooling behind it, then
        /// eaten away from where it began (12-28: each stretch by its own age, thinning as it goes). Its darkening is what keeps the colour on a light floor (an additive light alone goes pale there).
        /// u runs along it in metres (over <see cref="Metres"/>), so its noise stays put as it grows.
        /// </summary>
        internal sealed class Furrow
        {
            struct Sample
            {
                public Vector3 at;
                public float time, along;
            }

            /// <summary>Metres a u of 1 covers, and the noise cells in it (a whole number: the shader wraps u).</summary>
            internal const float Metres = 6f, Cells = 18f;
            const float Lift = .03f, EndIn = .3f, HeadIn = .45f;
            readonly List<Sample> samples = new List<Sample>();
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> tris = new List<int>();
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            public readonly GameObject go;
            readonly Mesh mesh;
            readonly MeshRenderer view;
            readonly float width, cool, hold, fade;
            float lastAt = -1f;

            /// <param name="width">Across it, metres.</param>
            /// <param name="cool">Seconds a stretch's embers take to cool to a glow.</param>
            /// <param name="hold">Seconds a stretch stays whole after it was burnt.</param>
            /// <param name="fade">Seconds it then takes to thin out and be eaten away.</param>
            public Furrow(Transform parent, float width, float cool, float hold, float fade)
            {
                this.width = width;
                this.cool = cool;
                this.hold = hold;
                this.fade = fade;
                go = new GameObject("Charge furrow", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
                mesh = new Mesh { name = "Charge furrow", hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                view = go.GetComponent<MeshRenderer>();
                view.sharedMaterial = Scorch;
                Quiet(view);
                view.enabled = false;
            }

            /// <summary>The head burnt in at <paramref name="at"/> (on the floor) at <paramref name="time"/>.</summary>
            public void Add(Vector3 at, float time)
            {
                float along = 0f;
                if (samples.Count > 0)
                {
                    var last = samples[samples.Count - 1];
                    float step = Vector3.Distance(at, last.at);
                    if (step < .04f) return;
                    along = last.along + step;
                }
                samples.Add(new Sample { at = at, time = time, along = along });
                lastAt = time;
            }

            /// <summary>Drawn as it is at <paramref name="now"/>; false once it has been eaten away.</summary>
            public bool Draw(float now, Color ember, Color char_, float light)
            {
                if (samples.Count < 2)
                {
                    view.enabled = false;
                    return samples.Count == 0 || now - lastAt < hold + fade;
                }
                float gone = Mathf.Clamp01((now - lastAt - hold) / Mathf.Max(.01f, fade));
                if (gone >= 1f)
                {
                    view.enabled = false;
                    return false;
                }
                verts.Clear(); uvs.Clear(); colors.Clear(); tris.Clear();
                int n = samples.Count;
                float length = samples[n - 1].along;
                for (int i = 0; i < n; i++)
                {
                    Vector3 way = samples[Mathf.Min(i + 1, n - 1)].at - samples[Mathf.Max(i - 1, 0)].at;
                    way.y = 0f;
                    if (way.sqrMagnitude < 1e-6f) way = Vector3.forward;
                    Vector3 side = Vector3.Cross(Vector3.up, way.normalized);
                    float along = samples[i].along, toHead = length - along;
                    // Narrow at both ends (a split, not a strip): full width once clear of them.
                    float ends = Mathf.Clamp01(along / EndIn) * Mathf.Clamp01(toHead / HeadIn);
                    float age = now - samples[i].time, left = 1f - Mathf.SmoothStep(0f, 1f, (age - hold) / Mathf.Max(.01f, fade));
                    float half = .5f * width * Mathf.Lerp(.08f, 1f, Mathf.Sqrt(ends)) * Mathf.Lerp(.45f, 1f, left);
                    // Embers hot where the head has just been, gone cold behind it: kept glowing, they were a pale outline
                    // drawn round the char.
                    float heat = 1f - Mathf.Clamp01(age / Mathf.Max(.01f, cool));
                    heat = Mathf.Lerp(.04f, 1f, heat * heat);
                    float show = Mathf.Lerp(.15f, 1f, ends) * left;
                    Vector3 p = samples[i].at + Vector3.up * Lift;
                    verts.Add(p - side * half);
                    verts.Add(p + side * half);
                    float u = along / Metres;
                    uvs.Add(new Vector2(u, 0f));
                    uvs.Add(new Vector2(u, 1f));
                    var c = new Color(heat, heat, heat, show);
                    colors.Add(c);
                    colors.Add(c);
                }
                for (int i = 0; i + 3 < verts.Count; i += 2)
                {
                    tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                    tris.Add(i + 1); tris.Add(i + 2); tris.Add(i + 3);
                }
                mesh.Clear();
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(colors);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                block.SetColor(ColorId, ember);
                block.SetColor(CoreColorId, char_);
                block.SetFloat(IntensityId, light);
                block.SetFloat(FadeId, 1f);
                block.SetFloat(DissolveId, gone * .6f);
                view.SetPropertyBlock(block);
                view.enabled = true;
                return true;
            }

            public void Destroy()
            {
                if (mesh != null) Object.Destroy(mesh);
                if (go != null) Object.Destroy(go);
            }
        }
    }
}
