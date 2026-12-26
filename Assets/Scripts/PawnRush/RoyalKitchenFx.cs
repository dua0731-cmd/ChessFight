using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;
using B = ChessFight.PawnRush.RoyalKitchenBuilder;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush
{
    // The royal kitchen's staging (R1097, 2026-12-16; the user: "이제 연출 효과 vfx를 넣을거야 약간의 실사 같은 느낌을
    // 추구하면서 게임적인 요소도 섞어줘"). Pictures only, read off the devices' clock (ObstacleClock, so every PC sees the same
    // moments) and the loose roasts' turns - no collider, no judging, no online byte of its own; the particles themselves are
    // each PC's own.
    //   real:  the fire (12-16, the user: "작은 것들을 이어 붙여서 불 같이 보이게 하는데 그런 방식보다 불 그래픽을 더 좋게 해봐"):
    //          no heap of small flame sprites and no cards but a volume of fire over each bed of coals - Resources/
    //          RoyalKitchenFx/KitchenFire.shader raymarched through a box (FireBox) - with cinders and a flickering light; its
    //          smoke rising into the roiling layer where a fall from the roasts ends, the ash pit's low fire and the sparks off
    //          it, the burners under the pans and pots, steam off the stock pots, water off the wet plates, the pump and the
    //          drum brushes, leek bits off the cleavers, fat dripping off the roasts.
    //   game:  each device's warning has a picture of its own, on its own beat: the pan's fire flares and its oil spits for the
    //          0.5 s before the toss and a gust of steam goes up with it; the wet plates drip for the 0.6 s before they come
    //          down and splash; the board tipped into the pot throws soup and a cloud of steam; the pump spouts while its
    //          handle rises; a roast that turns over sends the fire under it up in a burst. The smoke over the hearth - the
    //          KillVolume - is a thick, rolling layer, so where it kills is plain from the mantel. The cleavers (12-16, the
    //          user: "칼 예고를 금 빛이 아닌 다른 연출로 교체" - they glowed orange all through their strokes): a steel glint
    //          runs down each blade as it comes down from its pause to start (KitchenGlint.shader over the blade's own
    //          steel), and its shadow lies on the board under it, faint and wide while it hangs high, dark and sharp as it
    //          comes down - where it will land.
    //   soup:  (12-16, the user: "실제 국물 같은 효과를 낼 것" - a flat disc of painted squares) KitchenSoup.shader on the stock
    //          pots' soup: a deep broth, fat, leek rings and carrot coins afloat and turning, the simmer's bubbles bursting,
    //          scum at the wall; a board tipped in sends rings out from where it fell.
    // The fire and smoke pictures the grey box drew (RK hearth fire, RK smoke over the fire, RK embers, the burners) become
    // dark ember beds or stop drawing; their KillVolumes are the builder's and stay.
    public sealed partial class RoyalKitchenDressing
    {
        static readonly Action<RoyalKitchenDressing> AfterFx = d =>
        {
            if (RoyalKitchenFx.Enabled) d.gameObject.AddComponent<RoyalKitchenFx>().Set(d);
        };
    }

    [DefaultExecutionOrder(1100)]
    public sealed class RoyalKitchenFx : MonoBehaviour
    {
        public static bool Enabled = true;
        // R1097 12-20 (D3): a log popped in the hearth here (world) - RoyalKitchenAmbience gives it its crack.
        public static event System.Action<Vector3> HearthPopped;

        const string FireShader = "RoyalKitchenFx/KitchenFire";   // Resources, so a build keeps it
        const string SoupShader = "RoyalKitchenFx/KitchenSoup", GlintShader = "RoyalKitchenFx/KitchenGlint", ShadeShader = "RoyalKitchenFx/KitchenShade";
        static readonly Color FireLight = new Color(1f, .5f, .2f);
        static readonly Color Water = new Color(.82f, .9f, 1f, .75f), Soup = new Color(.74f, .52f, .27f, 1f), Foam = new Color(.96f, .92f, .82f, .95f), Fat = new Color(1f, .72f, .3f, .9f);

        Transform kitchen;
        ParticleSystem sparks, spits, smoke, steam, drops, bits;
        Material hearthFire;
        Transform hearthBox;
        readonly Material[] panFire = new Material[3];
        readonly float[] panPower = { 1f, 1f, 1f };
        readonly List<Light> hearthLights = new List<Light>(), pitLights = new List<Light>();
        readonly Light[] panLights = new Light[3];
        readonly Transform[] pans = new Transform[3], blades = new Transform[4];
        readonly Transform[] brushes = new Transform[4];
        Transform spout;
        LooseRoasts roasts;
        int[] roastTurns;
        int roastsPut;
        readonly List<(float along, float at)> flares = new List<(float, float)>();

        // previous frame's device states (for the moments: a stroke landing, a board tipping, plates coming down)
        readonly int[] panWas = new int[3], boardWas = new int[2], rackWas = new int[6];
        readonly bool[] knifeHit = new bool[4];
        double lastT = double.NaN;
        float sparkDebt, pitSparkDebt, pitSmokeDebt, potDebt, fatDebt;
        readonly float[] spitDebt = new float[3], sizzleDebt = new float[3], dripDebt = new float[6], brushDebt = new float[4];
        float spoutDebt, popAt;

        // ③ the cleavers' warning: each one's steel glint (on its blade's steel) and its shadow on the board
        readonly Transform[] knives = new Transform[4], shades = new Transform[4];
        readonly Material[] glints = new Material[4], shadeLooks = new Material[4];
        static readonly int FrameId = Shader.PropertyToID("_Frame"), SweepId = Shader.PropertyToID("_Sweep"), StrengthId = Shader.PropertyToID("_Strength");

        // ④ the soup: one material on both pots (each pot's middle and radius from its soup's bounds), a board's splash
        Material soup;
        readonly Renderer[] soupSeen = new Renderer[2];
        readonly double[] splashAt = { double.NaN, double.NaN };
        readonly Vector2[] splashXZ = new Vector2[2];
        static readonly int NowId = Shader.PropertyToID("_Now"), Pot0Id = Shader.PropertyToID("_Pot0"), Pot1Id = Shader.PropertyToID("_Pot1"),
                            Splash0Id = Shader.PropertyToID("_Splash0"), Splash1Id = Shader.PropertyToID("_Splash1");

        Vector3 K(float x, float y, float z) => kitchen.TransformPoint(new Vector3(x, y, z));
        Vector3 Kd(Vector3 v) => kitchen.TransformDirection(v);

        public void Set(RoyalKitchenDressing d)
        {
            kitchen = d.transform.Find(B.KitchenName) ?? d.transform;
            Systems();
            Fires();
            Beds(d);
            Find(d);
            Lights();
            SoupPots();
            KnifeLooks();
            // a fire and its smoke are already going when the kitchen is first seen
            for (int i = 0; i < 60; i++) Step(.1f, ObstacleClock.Now - (60 - i) * .1, true);
            foreach (var ps in new[] { sparks, spits, smoke, steam, drops, bits }) ps.Play();   // Simulate left them paused
        }

        // ------------------------------------------------------------------ the parts

        void Systems()
        {
            sparks = System("RK fx cinders", 900, -.06f, ParticleSystemRenderMode.Stretch);
            var sc = sparks.colorOverLifetime;
            sc.enabled = true;
            var sg = new Gradient();
            sg.SetKeys(new[] { new GradientColorKey(new Color(1f, .85f, .55f), 0f), new GradientColorKey(new Color(1f, .42f, .1f), .55f),
                               new GradientColorKey(new Color(.55f, .1f, .02f), 1f) },
                       new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .7f), new GradientAlphaKey(0f, 1f) });
            sc.color = sg;
            var sn = sparks.noise;
            sn.enabled = true;
            sn.strength = .7f;
            sn.frequency = .5f;
            Look(sparks, LitMaterials.NewAdditiveParticles(Tex.Dot, new Color(3f, 1.6f, .55f)), .04f, 1f);

            spits = System("RK fx oil spits", 300, 1.4f, ParticleSystemRenderMode.Stretch);
            Fade(spits, 1f, 0f, .6f);
            Look(spits, LitMaterials.NewAdditiveParticles(Tex.Dot, new Color(2.6f, 2f, 1.1f)), .05f, 1f);

            smoke = System("RK fx smoke", 700, -.01f, ParticleSystemRenderMode.Billboard);
            Puffs(smoke, 1.9f, .2f);
            steam = System("RK fx steam", 500, -.02f, ParticleSystemRenderMode.Billboard);
            Puffs(steam, 2.6f, .35f);

            drops = System("RK fx drops", 900, 1.6f, ParticleSystemRenderMode.Stretch);
            Fade(drops, 1f, 0f, .75f);
            Look(drops, Blend(Tex.Dot), .03f, 1.2f);

            bits = System("RK fx leek bits", 300, 2f, ParticleSystemRenderMode.Billboard);
            Fade(bits, 1f, 0f, .7f);
            var br = bits.rotationOverLifetime;
            br.enabled = true;
            br.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
            bits.GetComponent<ParticleSystemRenderer>().sharedMaterial = Blend(Tex.Chip);
        }

        ParticleSystem System(string name, int max, float gravity, ParticleSystemRenderMode mode)
        {
            var go = new GameObject(name);
            go.transform.SetParent(kitchen, false);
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
            var m = new Material(shader) { mainTexture = texture, color = Color.white, name = "RK fx " + texture.name };
            LitMaterials.MakeTransparent(m, false);
            return m;
        }

        static void Fade(ParticleSystem ps, float peak, float inAt, float holdTo)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      inAt <= 0f
                          ? new[] { new GradientAlphaKey(peak, 0f), new GradientAlphaKey(peak, holdTo), new GradientAlphaKey(0f, 1f) }
                          : new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, inAt), new GradientAlphaKey(peak, holdTo), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        // Soft puffs off a 2 x 2 sheet of noise clouds, turning slowly, growing `grow` times over their life.
        void Puffs(ParticleSystem ps, float grow, float spin)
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
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .18f), new GradientAlphaKey(.75f, .6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f / grow), new Keyframe(1f, 1f)));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-spin, spin);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .25f;
            noise.frequency = .15f;
            noise.scrollSpeed = .2f;
        }

        // The fire: a volume over each bed (KitchenFire.shader marches the view ray through a box and gathers the fire in
        // it). Each box stands on its bed: `bottom` the middle of the bed's top (kitchen metres), `size` its length (x),
        // height and depth (z).
        static Shader fireShader;
        static Mesh cube;

        Material FireMaterial(string name, float reach, float intensity, bool round)
        {
            if (fireShader == null) fireShader = Resources.Load<Shader>(FireShader) ?? Shader.Find("ChessFight/VFX/Kitchen Fire");
            if (fireShader == null) return null;
            var m = new Material(fireShader) { name = name };
            m.SetTexture("_Noise", Tex.Noise3);
            m.SetFloat("_Reach", reach);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_Round", round ? 1f : 0f);
            m.renderQueue = 2990;   // before the particles (steam, cinders, spits): they are drawn over it
            return m;
        }

        Transform FireBox(string name, Vector3 bottom, Vector3 size, Material m)
        {
            if (m == null) return null;
            if (cube == null)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);   // only for its mesh (Unity's cube, faces wound outward)
                cube = c.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(c);
            }
            var go = new GameObject(name);
            go.transform.SetParent(kitchen, false);
            go.transform.localPosition = bottom + Vector3.up * size.y * .5f;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.transform;
        }

        void Fires()
        {
            // ⑤ the hearth: 41 m of fire along the chimney's foot (its bed's top at 1 m), 4 m deep; the flames' tips reach
            //   about 5 m, a leap up to the roasts
            hearthFire = FireMaterial("RK hearth fire (fx)", 2.6f, 1f, false);
            // the smoke layer in the same volume: from the KillVolume's foot (4 m) to its top (T.SmokeTop), in metres
            // over the bed (1 m)
            if (hearthFire != null)
            {
                hearthFire.SetFloat("_SmokeLow", 3.2f);
                hearthFire.SetFloat("_SmokeTop", T.SmokeTop - 1f + .15f);
                hearthFire.SetFloat("_SmokeDensity", 1.1f);   // 12-17: rising plumes with clear air between (was a .75 layer)
            }
            hearthBox = FireBox("RK fx hearth fire", new Vector3((B.WestX0 + B.LandingX0) * .5f, 1f, (B.MantleZ0 + B.MantleZ1) * .5f),
                                new Vector3(B.LandingX0 - B.WestX0 - .6f, 10f, B.MantleZ1 - B.MantleZ0 + .8f), hearthFire);
            // ③→④ the ash pit: a low heap of fire on each bed of embers (every 6 m)
            var pit = FireMaterial("RK ash pit fire (fx)", 1.1f, 1f, true);
            for (float z = B.HobZ0 + 3f; z < B.HobZ1; z += 6f)
                FireBox("RK fx ash pit fire", new Vector3((B.PitX0 + B.PitX1) * .5f, B.PitY + .35f, z), new Vector3(4.6f, 4.5f, 3.2f), pit);
            // ④ the burners on the range: low rings of fire
            var burner = FireMaterial("RK burner fire (fx)", .45f, .85f, true);
            for (float z = B.HobZ0 + 4f; z < B.WoodZ0; z += 8f)
                FireBox("RK fx burner fire", new Vector3(45f, B.HobY + .02f, z), new Vector3(3.4f, 2.6f, 3.4f), burner);
            // ④ under each pan its own fire, so its warning can make that one leap
            //   - a ring licking up round the pan (its middle left out: the pan is not on fire). R1097 12-20 (the user: "불은
            //     전이 더 나은 것 같아 전에서 후라이팬에서는 안 닿게 해", then "후라이팬 아래에서 불이 나와야지"): the same
            //     volume, but laid along the pan's wall (KitchenFire.shader's _Wall) - out from under its foot (the model's
            //     wall: 1.58 m out at 0.1 m up, 1.72 m at the 0.6 m rim), up and out beside the wall, never drawing in over
            //     the rim into the pan; and a gap where the handle goes out west over it (its strap and rivets reach 1.9 m)
            const float panBox = 6f, slot = .45f;
            for (int i = 0; i < 3; i++)
            {
                panFire[i] = FireMaterial("RK pan " + (i + 1) + " fire (fx)", .55f, .9f, true);
                if (panFire[i] != null)
                {
                    panFire[i].SetFloat("_Hole", .5f);
                    panFire[i].SetVector("_Wall", new Vector4(1.55f, 1.9f, T.PanRim, .6f));
                    panFire[i].SetFloat("_Slot", slot);
                }
                FireBox("RK fx pan " + (i + 1) + " fire", new Vector3(T.PanX, B.HobY + .02f, T.PanZ[i]), new Vector3(panBox, 8f, panBox), panFire[i]);
            }
        }

        // The grey box's fire pictures become beds of coal - black lumps, the cracks between them glowing and breathing -
        // under the new fire; its smoke slab stops drawing (the smoke particles are the layer now).
        readonly List<Material> beds = new List<Material>();
        static readonly Color BedGlow = new Color(1f, .36f, .08f) * 2.6f;

        Material Bed(Vector2 tiles)
        {
            var m = LitMaterials.NewLit(Color.white, .15f);
            m.name = "RK coal bed";
            m.mainTexture = Tex.Coal;
            m.mainTextureScale = tiles;
            m.SetTexture("_EmissionMap", Tex.CoalGlow);
            m.SetTextureScale("_EmissionMap", tiles);
            LitMaterials.SetEmission(m, BedGlow);
            beds.Add(m);
            return m;
        }

        void Beds(RoyalKitchenDressing d)
        {
            Material hearth = null, pit = null, burner = null;
            var arrowBars = new List<Renderer>();
            foreach (var r in d.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                if (n == "RK arrow") { arrowBars.Add(r); continue; }
                if (n == "RK hearth fire") r.sharedMaterial = hearth ??= Bed(new Vector2(14f, 1.4f));
                else if (n == "RK embers") r.sharedMaterial = pit ??= Bed(new Vector2(1.6f, 1f));
                else if (n == "RK burner" || (n.StartsWith("RK pan ") && n.EndsWith(" burner"))) r.sharedMaterial = burner ??= Bed(new Vector2(1.2f, 1.2f));
                else if (n == "RK smoke over the fire") r.enabled = false;
                else if (n == "RK sink water") r.sharedMaterial = water ??= SinkWater(new Vector2(1.2f, 13f));
                else if (n.StartsWith("RK stock pot ") && n.EndsWith(" soup")) SoupOn(r, n);
            }
            // R1097 12-17: the way is gold decals now (RoyalKitchenWayDecals hides the bars); brass strips only with those off
            if (!RoyalKitchenWayDecals.Active) Arrows(arrowBars);
        }

        // The route's arrows (the grey box's yellow bars, two to a ">", RoyalKitchenBuilder.Chevron): polished brass
        // strips let into the floor, faintly warm so they read in the dark, and a glint that runs through them the way
        // they point (each ">" lights as the glint passes its tip, so a row of them flashes in turn towards the way on).
        static readonly Color ArrowGlow = new Color(1f, .6f, .22f);
        readonly List<(Renderer a, Renderer b, float along)> arrows = new List<(Renderer, Renderer, float)>();
        MaterialPropertyBlock arrowBlock;

        void Arrows(List<Renderer> bars)
        {
            if (bars.Count == 0) return;
            var brass = LitMaterials.NewLit(new Color(.83f, .62f, .3f), .82f, .95f);
            brass.name = "RK brass arrow";
            LitMaterials.SetEmission(brass, ArrowGlow * .3f);
            foreach (var r in bars) r.sharedMaterial = brass;
            // the builder makes each ">" as two bars in a row; its tip is where the bars' far ends meet
            for (int k = 0; k + 1 < bars.Count; k += 2)
            {
                Transform a = bars[k].transform, b = bars[k + 1].transform;
                Vector3 dir = a.forward + b.forward;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-4f) continue;
                dir.Normalize();
                Vector3 tip = (a.position + b.position) * .5f + dir * .45f;
                arrows.Add((bars[k], bars[k + 1], Vector3.Dot(tip, dir)));
            }
            arrowBlock = new MaterialPropertyBlock();
        }

        void Glint()
        {
            if (arrows.Count == 0) return;
            float t = Time.time;
            foreach (var (a, b, along) in arrows)
            {
                // a crest every 9 m running 5 m/s the way the arrow points
                float wave = .5f + .5f * Mathf.Cos(2f * Mathf.PI * (along / 9f - t * 5f / 9f));
                float glint = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.8f, 1f, wave));
                arrowBlock.SetColor("_EmissionColor", ArrowGlow * (.3f + 1.5f * glint));
                a.SetPropertyBlock(arrowBlock);
                b.SetPropertyBlock(arrowBlock);
            }
        }

        // The sinks' water: dark, deep, glossy, its ripples drifting (the grey box's flat blue slab). R1097 12-20 (the user,
        // with a picture of it - a navy satin with long pale streaks: "물 넣어주고"): KitchenWater.shader - dishwater you
        // see the stone through, murkier where deeper, the kitchen's fires and windows glinting on its ripples, soap scum
        // drifting on it; the old lit slab only if that shader is missing.
        const string WaterShader = "RoyalKitchenFx/KitchenWater";
        Material water;
        bool waterShaded;

        Material SinkWater(Vector2 tiles)
        {
            var shader = Resources.Load<Shader>(WaterShader) ?? Shader.Find("ChessFight/VFX/Kitchen Water");
            if (shader != null)
            {
                waterShaded = true;
                var w = new Material(shader) { name = "RK sink water" };
                w.SetTexture("_Noise", Tex.Noise3);
                return w;
            }
            var m = LitMaterials.NewLit(new Color(.1f, .17f, .18f), .86f);
            m.name = "RK sink water";
            m.SetTexture("_BumpMap", Tex.Ripples);
            m.SetTextureScale("_BumpMap", tiles);
            m.SetFloat("_BumpScale", .55f);
            m.EnableKeyword("_NORMALMAP");
            return m;
        }

        void Find(RoyalKitchenDressing d)
        {
            // by the grey box's own parts (the models over them may hide their renderers; the transforms still move)
            foreach (var t in d.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n == "RK pump spout") spout = t;
                else if (n.StartsWith("RK scrubbing brush (gap ")) Put(brushes, n, "RK scrubbing brush (gap ", t.Find("RK brush head"));
                else if (n.StartsWith("RK chopper ") && n.EndsWith(" knife")) Put(blades, n, "RK chopper ", t.Find("RK knife blade"));
                else if (n.StartsWith("RK pan ") && t.Find("RK pan bottom") is Transform bottom) Put(pans, n, "RK pan ", bottom);
            }
            roasts = d.GetComponentInChildren<LooseRoasts>(true);
            var racks = d.GetComponentInChildren<PlateRacks>(true);
            if (racks != null) racks.Broke += Shatter;
        }

        // ① A plate breaking on the scullery's flagstones (12-19, "유리가 깨져 보이게"): the pieces are models
        // (PlateRacks.Shard); here the crumbs and chips too small to model spray out of the point it hit, low and fast,
        // north the way it came, and a puff of its dust.
        void Shatter(Vector3 at)
        {
            if (bits == null || smoke == null || !isActiveAndEnabled) return;
            Vector3 north = Kd(Vector3.forward);
            for (int i = 0; i < 22; i++)
            {
                Vector3 v = Kd(Spread(2.4f, .6f, 3.6f)) + north * Random.Range(.5f, 2.2f);
                Puff(bits, at + Kd(Spread(.15f, 0f, .1f)), v, Random.Range(.04f, .1f), Random.Range(.35f, .7f),
                     Random.value < .2f ? new Color(.86f, .66f, .25f) : new Color(1f, .97f, .9f));
            }
            for (int i = 0; i < 4; i++)
                Puff(smoke, at + Kd(Spread(.25f, .05f, .2f)), Kd(Spread(.6f, .15f, .5f)) + north * .4f, Random.Range(.5f, .9f), Random.Range(.45f, .75f),
                     new Color(.93f, .91f, .86f, .32f));
        }

        // "RK pan 2" -> pans[1]
        static void Put(Transform[] list, string name, string head, Transform part)
        {
            int n = 0, at = head.Length;
            while (at < name.Length && char.IsDigit(name[at])) n = n * 10 + (name[at++] - '0');
            if (part != null && n >= 1 && n <= list.Length && list[n - 1] == null) list[n - 1] = part;
        }

        void Lights()
        {
            foreach (float x in new[] { -6f, 4f, 14f, 24f })
                hearthLights.Add(Lamp("RK fx hearth light", K(x, 3f, 101f), FireLight, 24f));
            foreach (float z in new[] { 64f, 80f, 94f })
                pitLights.Add(Lamp("RK fx ash pit light", K(31f, -1.5f, z), new Color(1f, .4f, .14f), 15f));
            for (int i = 0; i < 3; i++)
            {
                panLights[i] = Lamp("RK fx pan light", K(T.PanX, B.HobY + 1f, T.PanZ[i]), new Color(1f, .55f, .2f), 9f);
                panLights[i].intensity = 0f;
            }
        }

        // R1097 kitchen light (12-17): what this fire's lights are given each frame, kept so (1) RoyalKitchenLighting's shader
        // lights the room with this same fire - its breath and the roasts' flares, not a second flicker of its own - and
        // (2) the strengths are put back in LateUpdate: GfxMapRig (course 2's rig) holds every light it found in a section
        // at the strength it had then, every LateUpdate, and it finds the section after these lights are made, so in a
        // round the fire stood still. This LateUpdate runs after the rig's (DefaultExecutionOrder 1100 > 0).
        readonly Dictionary<Light, float> wanted = new Dictionary<Light, float>();

        void Want(Light l, float intensity)
        {
            if (l == null) return;
            l.intensity = intensity;
            wanted[l] = intensity;
        }

        float Wanted(Light l) => l != null && wanted.TryGetValue(l, out var v) ? v : 0f;

        void LateUpdate()
        {
            foreach (var kv in wanted)
                if (kv.Key != null) kv.Key.intensity = kv.Value;
        }

        /// <summary>The hearth's lights' mean strength over a calm fire's (1 calm; a roast's flare takes it up to 2.5).</summary>
        public float HearthGlow { get; private set; } = 1f;
        /// <summary>The ash pit's lights' mean strength over a calm bed's (about .7 .. 1.3).</summary>
        public float PitGlow { get; private set; } = 1f;
        /// <summary>Pan i's light over its burner's low flame (1 low; up to about 5 at a toss's warning).</summary>
        public float PanGlow(int i) => i >= 0 && i < 3 ? Wanted(panLights[i]) / PanLow : 0f;
        /// <summary>The fire's lights (hearth, ash pit, pans), for their colour.</summary>
        public IReadOnlyList<Light> HearthLights => hearthLights;
        public IReadOnlyList<Light> PitLights => pitLights;
        public IReadOnlyList<Light> PanLights => panLights;
        /// <summary>The strength this fire gives light `l` this frame (0 for a light that is not the fire's).</summary>
        public float WantedOf(Light l) => Wanted(l);
        const float HearthCalm = 7f, PitCalm = 5f, PanLow = 1.2f;

        Light Lamp(string name, Vector3 at, Color colour, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(kitchen, false);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = colour;
            l.range = range;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.Auto;
            return l;
        }

        // ------------------------------------------------------------------ each frame

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, .1f);
            if (dt <= 0f) return;
            Step(dt, ObstacleClock.Now, false);
            for (int i = 0; i < beds.Count; i++)
                beds[i].SetColor("_EmissionColor", BedGlow * (.75f + .45f * Mathf.PerlinNoise(Time.time * .9f, i * 7.3f)));
            if (water != null && !waterShaded) water.SetTextureOffset("_BumpMap", new Vector2(Time.time * .013f, Time.time * .021f));
            Glint();
            KnifeCues(ObstacleClock.Now);
            SoupNow(ObstacleClock.Now);
        }

        void Step(float dt, double t, bool warm)
        {
            bool fresh = double.IsNaN(lastT);
            Hearth(dt, t);
            Pit(dt);
            Burners(dt, t, fresh);
            Pots(dt, t, fresh);
            Racks(dt, t, fresh);
            Pump(dt, t);
            Brushes(dt, t);
            Knives(t, fresh);
            Roasts(dt, warm);
            lastT = t;
            if (warm)
                foreach (var ps in new[] { sparks, spits, smoke, steam, drops, bits }) ps.Simulate(dt, false, false, false);
        }

        static void Emit(ref float debt, float count, Action one)
        {
            debt += count;
            while (debt >= 1f) { debt -= 1f; one(); }
        }

        void Spark(Vector3 at, Vector3 v, float life, float size) => sparks.Emit(new ParticleSystem.EmitParams
        {
            position = at, velocity = v, startLifetime = life, startSize = size, startColor = Color.white,
        }, 1);

        void Puff(ParticleSystem ps, Vector3 at, Vector3 v, float size, float life, Color c) => ps.Emit(new ParticleSystem.EmitParams
        {
            position = at, velocity = v, startSize = size, startLifetime = life, startColor = c, rotation = Random.Range(0f, 360f),
        }, 1);

        void Drop(Vector3 at, Vector3 v, float size, float life, Color c) => drops.Emit(new ParticleSystem.EmitParams
        {
            position = at, velocity = v, startSize = size, startLifetime = life, startColor = c,
        }, 1);

        static Vector3 Spread(float xz, float y0, float y1) => new Vector3(Random.Range(-xz, xz), Random.Range(y0, y1), Random.Range(-xz, xz));

        // ⑤ The hearth: a 42 m fire along the chimney's foot, cinders up through the smoke, the smoke rising into the layer
        //   over it (T.SmokeTop, the KillVolume's top - drawn in the fire's volume), lights that breathe with it.
        void Hearth(float dt, double t)
        {
            float x0 = B.WestX0 + 1f, x1 = B.LandingX0 - 1f, z0 = B.MantleZ0 + .4f, z1 = B.MantleZ1 - .2f;
            Vector3 OnBed(float y) => K(Random.Range(x0, x1), y, Random.Range(z0, z1));
            Emit(ref sparkDebt, 40f * dt, () => Spark(OnBed(2f), Kd(Spread(1f, 2.5f, 6f)), Random.Range(1.6f, 3f), Random.Range(.08f, .16f)));
            if (Time.time > popAt)
            {
                popAt = Time.time + Random.Range(.4f, 1.1f);
                Vector3 p = OnBed(.8f);
                HearthPopped?.Invoke(p);
                for (int i = 0; i < 14; i++) Spark(p, Kd(Spread(2.2f, 3f, 7f)), Random.Range(.8f, 1.8f), Random.Range(.08f, .15f));
            }
            // (its smoke and the smoke layer over it are in the fire's own volume: KitchenFire.shader)
            // a roast turned over: the fire under it leaps (the shader's flares, up to four at once) for 1.4 s
            float flare = 0f;
            Vector4 at = Vector4.zero, strength = Vector4.zero;
            for (int i = flares.Count - 1; i >= 0; i--)
            {
                float age = Time.time - flares[i].at;
                if (age > FlareTime) { flares.RemoveAt(i); continue; }
                float k = Mathf.Clamp01(age / .12f) * Mathf.Pow(1f - age / FlareTime, 1.5f);
                int slot = flares.Count - 1 - i;
                if (slot < 4) { at[slot] = flares[i].along; strength[slot] = k; }
                flare = Mathf.Max(flare, k);
            }
            if (hearthFire != null)
            {
                hearthFire.SetVector("_FlareS", at);
                hearthFire.SetVector("_FlareK", strength);
            }
            float sum = 0f;
            for (int i = 0; i < hearthLights.Count; i++)
            {
                float k = .75f + .5f * Mathf.PerlinNoise(Time.time * 2.7f, i * 3.1f);
                Want(hearthLights[i], HearthCalm * k * (1f + 1.5f * flare));
                sum += k * (1f + 1.5f * flare);
            }
            HearthGlow = hearthLights.Count > 0 ? sum / hearthLights.Count : 1f;
        }

        const float FlareTime = 1.4f;

        // ③→④ The ash pit under the boards' way: low fire on its ember beds (FireBox), sparks that rise past the board.
        void Pit(float dt)
        {
            Vector3 Spot(float y)
            {
                float z = B.HobZ0 + 3f + 6f * Random.Range(0, 7) + Random.Range(-1.2f, 1.2f);
                return K(Random.Range(B.PitX0 + 1f, B.PitX1 - 1f), y, z);
            }
            Emit(ref pitSparkDebt, 17f * dt,   // 12-17 "약간만 더": 12 -> 17 a second, smoke 3 -> 4
                () => Spark(Spot(B.PitY + 1f), Kd(Spread(.6f, 4f, 7.5f)), Random.Range(1.6f, 2.6f), Random.Range(.05f, .1f)));
            Emit(ref pitSmokeDebt, 4f * dt, () => Puff(smoke, Spot(B.PitY + 2f), Kd(Spread(.3f, 1f, 1.6f)), Random.Range(2f, 3f), Random.Range(3f, 4f), new Color(.16f, .14f, .13f, .25f)));
            float sum = 0f;
            for (int i = 0; i < pitLights.Count; i++)
            {
                float k = .7f + .6f * Mathf.PerlinNoise(Time.time * 3.3f, 10f + i);
                Want(pitLights[i], PitCalm * k);
                sum += k;
            }
            PitGlow = pitLights.Count > 0 ? sum / pitLights.Count : 1f;
        }

        const float PanBuild = 1.2f, PanBuildTo = 1.7f;   // s of swelling before a pan's warning, and the height it reaches

        // R1097 12-17 (the user, by the ash pit and the pans: "지금 연출에서 금빛으로 변하는 부분 있으면 하지말고 전용 연출을
        // 넣어줘" - a pan's warning turned its model gold-orange, the gallery's warning look through Hang.warn, now gone):
        // the pan's own warning is what a hot pan does - it rattles on its burner (the model only, a few cm and a degree or
        // two, from the clock; its collider and the toss are untouched), its oil smokes, its fire swells (Burners) and
        // spits. `amount` 0 .. 1.
        readonly Transform[] panModels = new Transform[3];
        readonly Vector3[] panModelAt = new Vector3[3];
        readonly Quaternion[] panModelTurn = new Quaternion[3];
        readonly float[] oilSmokeDebt = new float[3];

        void PanRattle(int i, float amount, float t)
        {
            if (panModels[i] == null)
            {
                var host = pans[i] != null ? pans[i].parent : null;
                var m = host != null ? RoyalKitchenDressing.ModelOn(host, "RK_K2_Pan" + (i + 1)) : null;
                if (m == null) return;
                panModels[i] = m;
                panModelAt[i] = m.localPosition;
                panModelTurn[i] = m.localRotation;
            }
            float f = 23f;   // rattles a second
            float a = .03f * amount, r = 1.6f * amount;
            var shake = new Vector3(Mathf.PerlinNoise(t * f, 3.1f + i) - .5f, Mathf.Abs(Mathf.Sin(t * f * 1.3f + i)) * .5f, Mathf.PerlinNoise(t * f, 7.7f + i) - .5f);
            panModels[i].localPosition = panModelAt[i] + shake * (2f * a);
            panModels[i].localRotation = panModelTurn[i] * Quaternion.Euler((Mathf.PerlinNoise(t * f, 11f + i) - .5f) * 2f * r, 0f,
                                                                           (Mathf.PerlinNoise(t * f, 17f + i) - .5f) * 2f * r);
        }

        // ④ The burners: a low ring of fire under each pan; a pan's warning (0.5 s) makes it flare and spit its oil, the toss
        //   sends a gust of steam up with it.
        void Burners(float dt, double t, bool fresh)
        {
            for (int i = 0; i < 3; i++)
            {
                int s = T.Pan(i, t, out float k);
                Vector3 c = pans[i] != null ? pans[i].position + Vector3.up * .3f : K(T.PanX, B.HobY + .4f, T.PanZ[i]);
                // the warning: the fire under the pan rises to 3.4 times as tall and dies back down through the toss.
                // R1097 12-17 (the user: "팬 뒤집기 구간 불길이 갑자기 확 나게 하지말고 서서히 확나게 해줘" - it jumped up in
                // 0.2 s): it swells, eased, over the PanBuild s before the warning (to PanBuildTo) and on through the whole
                // warning, so it climbs over 1.7 s and still peaks as the pan flicks; the toss's die-back eased too. A
                // pure function of the clock (no MoveTowards lag); the toss's times are unchanged.
                float build = s == 0 ? Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(T.PanUntilWarn(i, t) / PanBuild)) : 0f;
                float power = s == 1 ? Mathf.Lerp(PanBuildTo, 3.4f, Mathf.SmoothStep(0f, 1f, k))
                            : s == 2 ? Mathf.Lerp(3.4f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.25f)))
                            : Mathf.Lerp(1f, PanBuildTo, build);
                panPower[i] = power;
                if (panFire[i] != null) panFire[i].SetFloat("_Power", power);
                // R1097 (12-18 Steam test): the clock reduced in double first (3600 s is 750 pan cycles) - online it is
                // Steam's Unix seconds, whose float only steps every 128 s, so the pans' rattle stood still online.
                PanRattle(i, s == 1 ? Mathf.Lerp(.35f, 1f, Mathf.SmoothStep(0f, 1f, k)) : s == 0 ? .35f * build : 0f, (float)(t % 3600.0));
                if (s == 1 || (s == 0 && build > .3f))
                {
                    // the oil smoking hot: grey-blue wisps off the pan's inside, thickening into the warning
                    float hot = s == 1 ? Mathf.Lerp(.4f, 1f, k) : .4f * Mathf.InverseLerp(.3f, 1f, build);
                    Emit(ref oilSmokeDebt[i], 16f * hot * dt, () => Puff(smoke, c + Kd(new Vector3(Random.Range(-1.1f, 1.1f), .15f, Random.Range(-1.1f, 1.1f))),
                        Kd(Spread(.35f, 1.1f, 2f)), Random.Range(.7f, 1.2f), Random.Range(1.1f, 1.7f), new Color(.42f, .43f, .46f, .3f)));
                }
                if (s == 1)
                {
                    Emit(ref spitDebt[i], 55f * Mathf.SmoothStep(.15f, 1f, k) * dt, () => spits.Emit(new ParticleSystem.EmitParams
                    {
                        position = c + Kd(new Vector3(Random.Range(-1.3f, 1.3f), .3f, Random.Range(-1.3f, 1.3f))),
                        velocity = Kd(Spread(1.3f, 2f, 4.5f)), startLifetime = Random.Range(.25f, .45f), startSize = Random.Range(.08f, .14f), startColor = Color.white,
                    }, 1));
                    Emit(ref sizzleDebt[i], 18f * dt, () => Puff(steam, c + Kd(Spread(1.2f, .3f, .6f)), Kd(Spread(.3f, 1.2f, 2.2f)), Random.Range(1.2f, 2f), Random.Range(.9f, 1.4f), new Color(1f, 1f, 1f, .35f)));
                }
                if (s == 2 && panWas[i] != 2 && !fresh)
                    for (int j = 0; j < 26; j++)
                        Puff(steam, c + Kd(Spread(1.4f, .3f, .9f)), Kd(Spread(.9f, 3f, 7f)), Random.Range(1.6f, 3f), Random.Range(1.2f, 1.9f), new Color(1f, 1f, 1f, .32f));
                panWas[i] = s;
                if (panLights[i] != null)
                {
                    float target = PanLow + 4.8f * Mathf.Clamp01((power - 1f) / 2.4f);   // follows the fire's height
                    Want(panLights[i], Mathf.MoveTowards(Wanted(panLights[i]), target * (.85f + .3f * Mathf.PerlinNoise(Time.time * 6f, i)), 40f * dt));
                }
            }
        }

        // ④ The stock pots: steam off the soup all the time; a board tipped in throws soup out and a cloud of steam.
        void Pots(float dt, double t, bool fresh)
        {
            float soupY = T.PotRim - .6f;
            Emit(ref potDebt, 12f * dt, () =>
            {
                Vector2 p = T.Pots[Random.Range(0, T.Pots.Length)];
                float a = Random.Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Random.value) * (T.PotR - .6f);
                Puff(steam, K(p.x + r * Mathf.Cos(a), soupY, p.y + r * Mathf.Sin(a)), Kd(Spread(.25f, .9f, 1.5f)), Random.Range(2.6f, 4f), Random.Range(3.5f, 5f), new Color(1f, 1f, 1f, .2f));
            });
            for (int b = 0; b < 2; b++)
            {
                int s = T.Board(b, t, out _, out _);
                if (s == 5 && boardWas[b] != 5 && !fresh)
                {
                    Vector2 p = T.Pots[b];
                    Vector3 c = K(p.x - 1.5f, soupY + .2f, p.y);
                    splashAt[b] = t;
                    splashXZ[b] = new Vector2(c.x, c.z);
                    for (int j = 0; j < 70; j++)
                        Drop(c + Kd(Spread(1.2f, 0f, .2f)), Kd(Spread(2.5f, 3.5f, 7.5f)), Random.Range(.25f, .45f), Random.Range(.8f, 1.3f), j % 3 == 0 ? Foam : Soup);
                    for (int j = 0; j < 22; j++)
                        Puff(steam, c + Kd(Spread(1.6f, .2f, 1f)), Kd(Spread(.8f, 2.5f, 5f)), Random.Range(2.6f, 4.4f), Random.Range(1.6f, 2.4f), new Color(1f, 1f, 1f, .38f));
                }
                boardWas[b] = s;
            }
        }

        // ① The wet plates drip while they are held over the gap (the warning) and splash as they come down.
        void Racks(float dt, double t, bool fresh)
        {
            for (int row = 0; row < T.RackZ.Length; row++)
                for (int gap = 0; gap < 2; gap++)
                {
                    int k = row * 2 + gap, s = T.RackGap(row, gap, t);
                    float zm = T.RackZ[row] - T.Plate * .5f, y = B.TierY[row];
                    // 12-19: their wire basket hangs over the drop just north of the gap, over a pawn's head (PlateRacks)
                    Vector3 held = new Vector3(0f, T.HoverY, T.HoverZ);
                    if (s == 2)
                        Emit(ref dripDebt[k], 50f * dt, () => Drop(K(T.GapX[gap] + Random.Range(-.65f, .65f), y + held.y - .1f, zm + held.z + Random.Range(-.5f, .5f)),
                                                                Kd(new Vector3(0f, -Random.Range(0f, .6f), 0f)), Random.Range(.12f, .2f), Random.Range(.7f, 1f), Water));
                    if (s == 3 && rackWas[k] != 3 && !fresh)
                        for (int j = 0; j < 40; j++)
                            Drop(K(T.GapX[gap] + Random.Range(-.7f, .7f), y + .3f, zm + Random.Range(-.5f, .5f)), Kd(Spread(2.6f, 1.5f, 4f)), Random.Range(.12f, .22f), Random.Range(.5f, .8f), Water);
                    rackWas[k] = s;
                }
        }

        // ② The pump spouts while its handle rises (and a little at the top), into the sink.
        void Pump(float dt, double t)
        {
            float u = (float)T.Mod(t, T.PumpCycle);
            float flow = u < T.PumpLift ? Mathf.Sin(Mathf.PI * u / T.PumpLift) : u < T.PumpLift + T.PumpTop ? .25f : 0f;
            if (flow <= 0f) return;
            // the spout's picture is a unit box scaled to it: its far end's underside
            Vector3 mouth = spout != null ? spout.TransformPoint(new Vector3(0f, -.3f, .5f)) : K(-36f, B.TableY + 1.5f, T.PumpPivot.z + 1.9f);
            Emit(ref spoutDebt, 260f * flow * dt, () => Drop(mouth + Kd(Spread(.06f, 0f, 0f)), Kd(new Vector3(Random.Range(-.1f, .1f), -Random.Range(.8f, 1.6f), Random.Range(.4f, .8f))),
                                                           Random.Range(.16f, .28f) * (.6f + .4f * flow), Random.Range(.45f, .6f), Water));
        }

        // ② A brush scrubbing in the drum throws suds and water off its head.
        void Brushes(float dt, double t)
        {
            for (int k = 0; k < brushes.Length; k++)
            {
                if (brushes[k] == null) continue;
                int s = T.Brush(k, t, out _, out _);
                if (s != 2 && s != 3) continue;
                Vector3 c = brushes[k].position;
                Emit(ref brushDebt[k], 60f * dt, () => Drop(c + Kd(Spread(1.1f, -.2f, .2f)), Kd(Spread(2f, 1.2f, 3.4f)), Random.Range(.14f, .26f), Random.Range(.5f, .8f),
                                                           Random.value < .4f ? new Color(1f, 1f, 1f, .85f) : Water));
            }
        }

        // ③ A cleaver's stroke landing throws leek bits off the board.
        void Knives(double t, bool fresh)
        {
            for (int i = 0; i < blades.Length; i++)
            {
                if (blades[i] == null) continue;
                int s = T.Knife(i, t, out _, out float h);
                bool down = s == 1 && h < .25f;
                if (down && !knifeHit[i] && !fresh)
                {
                    Vector3 at = blades[i].TransformPoint(new Vector3(0f, -.45f, 0f));   // the edge (a unit box scaled to the blade)
                    for (int j = 0; j < 16; j++)
                        bits.Emit(new ParticleSystem.EmitParams
                        {
                            position = at + Kd(Spread(.5f, 0f, .1f)), velocity = Kd(Spread(1.6f, 1.5f, 3.2f)), startLifetime = Random.Range(.6f, 1f),
                            startSize = Random.Range(.25f, .45f), rotation = Random.Range(0f, 360f),
                            startColor = Color.Lerp(new Color(.55f, .78f, .3f), new Color(.93f, .96f, .82f), Random.value),
                        }, 1);
                }
                knifeHit[i] = down;
            }
        }

        // ③ The cleavers' warning, each frame from where its blade is: the shadow under it (the blade's middle is the grey
        //    box's blade, a unit box scaled to it; its edge BladeH / 2 under that) on the chopping blocks' top (0.1 m proud
        //    of the table: rk_k2_worktable.py BOARD_TOP), and the glint's band in the pause's last 0.7 s, while the knife
        //    comes down from 2.6 m to start its strokes.
        void KnifeCues(double t)
        {
            for (int i = 0; i < knives.Length; i++)
            {
                if (knives[i] == null || blades[i] == null) continue;
                Vector3 b = kitchen.InverseTransformPoint(blades[i].position);
                float k = Mathf.Clamp01((b.y - T.BladeH * .5f - BlockTop) / T.ChopHighH);
                if (shades[i] != null)
                {
                    shades[i].localPosition = new Vector3(b.x, BlockTop + .015f, b.z);
                    shades[i].localScale = new Vector3(Mathf.Lerp(.3f, 1.1f, k), T.ChopBlade + Mathf.Lerp(.2f, .8f, k), 1f);
                    // strong alphas: the blend is in linear light, so on the dark board .4 only took the wood from 37 to 29 (sRGB),
                    // and at .6 the band still passed for one more dark seam between the planks
                    shadeLooks[i].color = new Color(0f, 0f, 0f, Mathf.Lerp(.97f, .8f, k));
                }
                if (glints[i] != null)
                {
                    float u = (float)T.Mod(t - T.ChopAt[i], T.ChopCycle), p = (u - T.ChopBusy) / T.ChopPause;
                    bool on = p >= .6f;
                    glints[i].SetMatrix(FrameId, knives[i].worldToLocalMatrix);
                    glints[i].SetFloat(SweepId, on ? Mathf.Lerp(-.3f, 1.3f, (p - .6f) / .4f) : -1f);
                    glints[i].SetFloat(StrengthId, on ? 1f : 0f);
                }
            }
        }

        // ③ Made once: the glint over each cleaver model's steel (its blade's faces only, as a mesh of their own, on the
        //    model's nearest level), the shadow a soft dark patch lying on the board.
        static Mesh quad;
        // the blocks' top (rk_k2_worktable.py BOARD_TOP; the board lane model's faces sit at 4.49 - 4.5 - its bounds reach
        // 4.87 only by the rims, and a shadow there floated over the leeks)
        const float BlockTop = B.TableY + .1f;

        void KnifeLooks()
        {
            var glintShader = Resources.Load<Shader>(GlintShader) ?? Shader.Find("ChessFight/VFX/Kitchen Glint");
            var shadeShader = Resources.Load<Shader>(ShadeShader) ?? Shader.Find("ChessFight/VFX/Kitchen Shade");
            if (quad == null)
            {
                // Unity's quad (1 x 1, facing -z; KitchenShade draws both faces)
                quad = new Mesh { name = "RK fx quad" };
                quad.SetVertices(new[] { new Vector3(-.5f, -.5f, 0f), new Vector3(.5f, -.5f, 0f), new Vector3(-.5f, .5f, 0f), new Vector3(.5f, .5f, 0f) });
                quad.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) });
                quad.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
                quad.SetTriangles(new[] { 0, 3, 1, 3, 0, 2 }, 0);
            }
            for (int i = 0; i < blades.Length; i++)
            {
                if (blades[i] == null) continue;
                knives[i] = blades[i].parent;
                MeshRenderer steel = null;
                int sub = -1, most = -1;
                foreach (var mr in knives[i].GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    var mats = mr.sharedMaterials;
                    for (int s = 0; s < mats.Length && s < mf.sharedMesh.subMeshCount; s++)
                        if (mats[s] != null && mats[s].name.Contains("Blade") && mf.sharedMesh.vertexCount > most)
                        {
                            steel = mr;
                            sub = s;
                            most = mf.sharedMesh.vertexCount;
                        }
                }
                if (steel != null && glintShader != null)
                {
                    var src = steel.GetComponent<MeshFilter>().sharedMesh;
                    var mesh = new Mesh { name = "RK cleaver steel (glint)", indexFormat = src.indexFormat };
                    mesh.SetVertices(src.vertices);
                    mesh.SetNormals(src.normals);
                    mesh.SetTriangles(src.GetTriangles(sub), 0);
                    var go = new GameObject("RK fx cleaver glint");
                    go.transform.SetParent(steel.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var gr = go.AddComponent<MeshRenderer>();
                    gr.sharedMaterial = glints[i] = new Material(glintShader) { name = "RK cleaver glint (fx)" };
                    gr.shadowCastingMode = ShadowCastingMode.Off;
                    gr.receiveShadows = false;
                    gr.lightProbeUsage = LightProbeUsage.Off;
                    gr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                if (shadeShader == null) continue;
                var shadeLook = shadeLooks[i] = new Material(shadeShader) { name = "RK cleaver shadow (fx)", color = new Color(0f, 0f, 0f, .5f) };
                var sh = new GameObject("RK fx cleaver shadow");
                sh.transform.SetParent(kitchen, false);
                sh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // lying face up: its x across the blade, y along it
                sh.AddComponent<MeshFilter>().sharedMesh = quad;
                var sr = sh.AddComponent<MeshRenderer>();
                sr.sharedMaterial = shadeLook;
                sr.shadowCastingMode = ShadowCastingMode.Off;
                sr.receiveShadows = false;
                sr.lightProbeUsage = LightProbeUsage.Off;
                sr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                shades[i] = sh.transform;
            }
        }

        // ④ The soup (KitchenSoup.shader) on every renderer of a pot's soup - the model's and the grey box's (hidden); the
        //    one drawn gives the pot's middle and radius.
        void SoupOn(Renderer r, string name)
        {
            if (soup == null)
            {
                var shader = Resources.Load<Shader>(SoupShader) ?? Shader.Find("ChessFight/VFX/Kitchen Soup");
                if (shader == null) return;
                soup = new Material(shader) { name = "RK soup (fx)" };
                soup.SetTexture("_Noise", Tex.Noise3);
            }
            r.sharedMaterial = soup;
            int pot = name.StartsWith("RK stock pot 2") ? 1 : 0;
            if (!r.enabled || r.bounds.size.x < 1f) return;   // the grey box's (covered)
            soupSeen[pot] = r;
            // Drawn on a flat disc of its own at the soup's top: the model's soup is a 0.1 m puck, and on it the broth
            // showed one thin bright line from the middle out (its own shadow on itself / the puck's mesh). Casts no
            // shadow (the pot's wall still shades it).
            r.shadowCastingMode = ShadowCastingMode.Off;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null) return;
            var b = r.bounds;
            mf.sharedMesh = Disc(r.transform, new Vector3(b.center.x, b.max.y, b.center.z), (b.extents.x + b.extents.z) * .5f);
        }

        // A flat disc facing up (world), in `t`'s own space: 96 steps round, its middle welded.
        static Mesh Disc(Transform t, Vector3 middle, float radius)
        {
            const int n = 96;
            var v = new Vector3[n + 1];
            var nr = new Vector3[n + 1];
            var tri = new int[n * 3];
            Vector3 up = t.InverseTransformDirection(Vector3.up).normalized;
            v[0] = t.InverseTransformPoint(middle);
            nr[0] = up;
            for (int k = 0; k < n; k++)
            {
                float a = k * Mathf.PI * 2f / n;
                v[k + 1] = t.InverseTransformPoint(middle + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
                nr[k + 1] = up;
                tri[k * 3] = 0;
                tri[k * 3 + 1] = (k + 1) % n + 1;   // clockwise seen from above: Unity's front
                tri[k * 3 + 2] = k + 1;
            }
            var m = new Mesh { name = "RK soup disc (fx)" };
            m.SetVertices(v);
            m.SetNormals(nr);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        void SoupPots()
        {
            if (soup == null) return;
            for (int k = 0; k < 2; k++)
            {
                Vector4 v;
                if (soupSeen[k] != null)
                {
                    var b = soupSeen[k].bounds;   // a disc's box is its radius however it is turned about y
                    v = new Vector4(b.center.x, b.center.y, b.center.z, (b.extents.x + b.extents.z) * .5f);
                }
                else
                {
                    Vector3 c = K(T.Pots[k].x, T.PotRim - .65f, T.Pots[k].y);
                    v = new Vector4(c.x, c.y, c.z, T.PotR - .2f);
                }
                soup.SetVector(k == 0 ? Pot0Id : Pot1Id, v);
            }
        }

        void SoupNow(double t)
        {
            if (soup == null) return;
            soup.SetFloat(NowId, Time.time);
            for (int b = 0; b < 2; b++)
                soup.SetVector(b == 0 ? Splash0Id : Splash1Id, double.IsNaN(splashAt[b])
                    ? new Vector4(0f, 0f, -1f, 0f)
                    : new Vector4(splashXZ[b].x, splashXZ[b].y, (float)(t - splashAt[b]), 1f));
        }

        // ⑤ The roasts drip fat into the fire; one that turns over (someone was on it) sends the fire under it up.
        void Roasts(float dt, bool warm)
        {
            if (roasts == null) return;
            int gaps = T.RoastGapX0.Length;
            if (roastTurns == null)
            {
                roastTurns = new int[gaps * 2];
                for (int g = 0; g < gaps; g++) for (int l = 0; l < 2; l++) roastTurns[g * 2 + l] = roasts.Turns(g, l);
            }
            if (roasts.PutAsTheyStand != roastsPut) { roastsPut = roasts.PutAsTheyStand; warm = true; }   // (a late PC's first word)
            Emit(ref fatDebt, 6f * dt, () =>
            {
                int g = Random.Range(0, gaps);
                Drop(K(T.RoastX(g) + Random.Range(-2f, 2f), T.SpitY - T.RoastD * .5f, T.RoastLaneZ[Random.Range(0, 2)] + Random.Range(-.4f, .4f)),
                     Vector3.zero, Random.Range(.12f, .2f), Random.Range(.7f, 1f), Fat);
            });
            for (int g = 0; g < gaps; g++)
                for (int l = 0; l < 2; l++)
                {
                    int n = roasts.Turns(g, l);
                    if (n == roastTurns[g * 2 + l]) continue;
                    roastTurns[g * 2 + l] = n;
                    if (!warm) Flare(T.RoastX(g), T.RoastLaneZ[l]);
                }
        }

        void Flare(float x, float z)
        {
            // metres along the hearth's fire box from its west end (the shader's _FlareS)
            float along = hearthBox != null ? (hearthBox.InverseTransformPoint(K(x, 0f, z)).x + .5f) * hearthBox.localScale.x : 0f;
            flares.Add((along, Time.time));
            for (int j = 0; j < 70; j++)
                Spark(K(x + Random.Range(-2.5f, 2.5f), 2f, z), Kd(Spread(3f, 5f, 12f)), Random.Range(1.2f, 2.4f), Random.Range(.08f, .16f));
        }

        // Pictures for the play shots: the moment a roast turns over (RoyalKitchenPlayShots).
        public void FlareForPicture(int gap, int lane) => Flare(T.RoastX(gap), T.RoastLaneZ[lane]);

        // ------------------------------------------------------------------ textures drawn once

        static class Tex
        {
            static Texture2D dot, chip, puffs;

            public static Texture2D Dot => dot != null ? dot : dot = Draw("dot", 32, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 1.6f));

            // a leek ring's bit: a ragged, hard-edged fleck
            public static Texture2D Chip => chip != null ? chip : chip = Draw("chip", 32, (x, y) =>
            {
                float a = Mathf.Atan2(y, x), r = Mathf.Sqrt(x * x + y * y);
                float edge = .7f + .18f * Mathf.Sin(a * 3f + 1f) + .08f * Mathf.Sin(a * 7f);
                return Mathf.Clamp01((edge - r) * 12f);
            });

            // four clouds on a 2 x 2 sheet: layered noise under a soft round falloff, white, the shape in alpha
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
                        float ox = 17.3f * tile + 3.1f, oy = 41.7f * tile + 9.4f;
                        int tx = tile % 2 * n, ty = tile / 2 * n;
                        for (int j = 0; j < n; j++)
                            for (int i = 0; i < n; i++)
                            {
                                float x = (i + .5f) / n * 2f - 1f, y = (j + .5f) / n * 2f - 1f;
                                float f = 0f, amp = .5f, fr = 2.2f;
                                for (int o = 0; o < 5; o++) { f += amp * Mathf.PerlinNoise(ox + x * fr, oy + y * fr); amp *= .5f; fr *= 2.05f; }
                                float r = Mathf.Sqrt(x * x + y * y);
                                // the noise eats the round edge away: torn, uneven billows, not a ball
                                float fall = Mathf.Clamp01(1f - r * (1.1f + .9f * (.55f - f)));
                                float a = Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, fall) * Mathf.Clamp01((f - .28f) * 2.4f)) * .85f;
                                float lum = .7f + .3f * f;
                                px[(ty + j) * n * 2 + tx + i] = new Color32((byte)(lum * 255f), (byte)(lum * 255f), (byte)(lum * 255f), (byte)(a * 255f));
                            }
                    }
                    tex.SetPixels32(px);
                    tex.Apply(true, true);
                    return puffs = tex;
                }
            }

            static Texture3D noise3;

            // Three fbm fields (r g b) of periodic value noise in one tiling 48^3 volume, each stretched to 0..1.
            public static Texture3D Noise3
            {
                get
                {
                    if (noise3 != null) return noise3;
                    const int n = 48;
                    var px = new Color32[n * n * n];
                    var field = new float[n * n * n];
                    var i0 = new int[n];
                    var i1 = new int[n];
                    var w = new float[n];
                    for (int c = 0; c < 3; c++)
                    {
                        Array.Clear(field, 0, field.Length);
                        float amp = .5f;
                        for (int o = 0, cells = 4; o < 4; o++, cells *= 2, amp *= .5f)
                        {
                            var rnd = new System.Random(1097 + 31 * c + 7 * o);
                            var lat = new float[cells * cells * cells];
                            for (int k = 0; k < lat.Length; k++) lat[k] = (float)rnd.NextDouble();
                            for (int x = 0; x < n; x++)
                            {
                                float u = x * (float)cells / n;
                                int a = (int)u;
                                float f = u - a;
                                i0[x] = a % cells;
                                i1[x] = (a + 1) % cells;
                                w[x] = f * f * (3f - 2f * f);
                            }
                            for (int z = 0; z < n; z++)
                                for (int y = 0; y < n; y++)
                                {
                                    int z0 = i0[z] * cells * cells, z1 = i1[z] * cells * cells, y0 = i0[y] * cells, y1 = i1[y] * cells;
                                    float wy = w[y], wz = w[z];
                                    for (int x = 0; x < n; x++)
                                    {
                                        int x0 = i0[x], x1 = i1[x];
                                        float wx = w[x];
                                        float a00 = lat[z0 + y0 + x0] + (lat[z0 + y0 + x1] - lat[z0 + y0 + x0]) * wx;
                                        float a10 = lat[z0 + y1 + x0] + (lat[z0 + y1 + x1] - lat[z0 + y1 + x0]) * wx;
                                        float a01 = lat[z1 + y0 + x0] + (lat[z1 + y0 + x1] - lat[z1 + y0 + x0]) * wx;
                                        float a11 = lat[z1 + y1 + x0] + (lat[z1 + y1 + x1] - lat[z1 + y1 + x0]) * wx;
                                        float b0 = a00 + (a10 - a00) * wy, b1 = a01 + (a11 - a01) * wy;
                                        field[(z * n + y) * n + x] += amp * (b0 + (b1 - b0) * wz);
                                    }
                                }
                        }
                        float lo = float.MaxValue, hi = float.MinValue;
                        foreach (float v in field) { lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); }
                        for (int k = 0; k < field.Length; k++)
                        {
                            byte b = (byte)(Mathf.Clamp01((field[k] - lo) / Mathf.Max(1e-5f, hi - lo)) * 255f);
                            if (c == 0) px[k].r = b;
                            else if (c == 1) px[k].g = b;
                            else px[k].b = b;
                            px[k].a = 255;
                        }
                    }
                    noise3 = new Texture3D(n, n, n, TextureFormat.RGBA32, false)
                    {
                        name = "RK fire noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear,
                    };
                    noise3.SetPixels32(px);
                    noise3.Apply(false, true);
                    return noise3;
                }
            }

            static Texture2D ripples;

            // A tiling normal map of small, soft ripples (its heights a periodic sum of waves, so it repeats seamlessly).
            public static Texture2D Ripples
            {
                get
                {
                    if (ripples != null) return ripples;
                    const int n = 128;
                    var h = new float[n * n];
                    var rnd = new System.Random(55);
                    var waves = new (int kx, int ky, float ph, float a)[14];
                    for (int w = 0; w < waves.Length; w++)
                        waves[w] = (rnd.Next(-6, 7), rnd.Next(-6, 7), (float)rnd.NextDouble() * 6.283f, .4f + (float)rnd.NextDouble());
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            float v = 0f;
                            foreach (var w in waves) v += w.a * Mathf.Sin(6.283f * (w.kx * x + w.ky * y) / n + w.ph);
                            h[y * n + x] = v;
                        }
                    var px = new Color32[n * n];
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            float dx = h[y * n + (x + 1) % n] - h[y * n + (x + n - 1) % n];
                            float dy = h[(y + 1) % n * n + x] - h[(y + n - 1) % n * n + x];
                            var nn = new Vector3(-dx * .35f, -dy * .35f, 1f).normalized;
                            px[y * n + x] = new Color32((byte)((nn.x * .5f + .5f) * 255f), (byte)((nn.y * .5f + .5f) * 255f), (byte)((nn.z * .5f + .5f) * 255f), 255);
                        }
                    ripples = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "ripples", wrapMode = TextureWrapMode.Repeat };
                    ripples.SetPixels32(px);
                    ripples.Apply(true, true);
                    return ripples;
                }
            }

            static Texture2D coal, coalGlow;
            public static Texture2D Coal { get { if (coal == null) Coals(); return coal; } }
            public static Texture2D CoalGlow { get { if (coalGlow == null) Coals(); return coalGlow; } }

            // Lumps of coal (cells), black-grey with ash on their tops; the glow lives in the cracks between them and in a
            // few lumps burning through.
            static void Coals()
            {
                const int n = 256, cells = 9;
                var pts = new Vector2[cells * cells];
                var rnd = new System.Random(1097);
                for (int j = 0; j < cells; j++)
                    for (int i = 0; i < cells; i++)
                        pts[j * cells + i] = new Vector2((i + (float)rnd.NextDouble()) / cells, (j + (float)rnd.NextDouble()) / cells);
                var albedo = new Color32[n * n];
                var glow = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        var p = new Vector2((x + .5f) / n, (y + .5f) / n);
                        float d1 = 9f, d2 = 9f;
                        int near = 0;
                        for (int k = 0; k < pts.Length; k++)
                            for (int oy = -1; oy <= 1; oy++)
                                for (int ox = -1; ox <= 1; ox++)
                                {
                                    float d = (p - pts[k] - new Vector2(ox, oy)).sqrMagnitude;
                                    if (d < d1) { d2 = d1; d1 = d; near = k; }
                                    else if (d < d2) d2 = d;
                                }
                        float edge = (Mathf.Sqrt(d2) - Mathf.Sqrt(d1)) * cells;            // 0 at a crack
                        float grain = Mathf.PerlinNoise(x * .09f, y * .09f), fine = Mathf.PerlinNoise(x * .4f + 50f, y * .4f);
                        float crack = Mathf.Clamp01(1f - edge / .22f);
                        float lumpHot = (near * 37 % 11) < 2 ? Mathf.Clamp01(.6f - Mathf.Sqrt(d1) * cells) : 0f;
                        float ash = Mathf.Clamp01((edge - .35f) * 1.6f) * Mathf.Clamp01((grain - .45f) * 3f);
                        float v = Mathf.Lerp(.06f, .14f, fine) + ash * .35f;
                        albedo[y * n + x] = new Color32((byte)(v * 255f), (byte)(v * .92f * 255f), (byte)(v * .88f * 255f), 255);
                        float g = Mathf.Clamp01(Mathf.Pow(crack, 1.6f) * (.55f + .6f * grain) + lumpHot * (.5f + .5f * fine)) * (1f - ash);
                        glow[y * n + x] = new Color32((byte)(g * 255f), (byte)(g * g * 200f), (byte)(g * g * g * 90f), 255);
                    }
                coal = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "coal", wrapMode = TextureWrapMode.Repeat };
                coal.SetPixels32(albedo);
                coal.Apply(true, true);
                coalGlow = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "coal glow", wrapMode = TextureWrapMode.Repeat };
                coalGlow.SetPixels32(glow);
                coalGlow.Apply(true, true);
            }

            static Texture2D Draw(string name, int n, Func<float, float, float> mask)
            {
                var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
                var pixels = new Color32[n * n];
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                        pixels[j * n + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(mask((i + .5f) / n * 2f - 1f, (j + .5f) / n * 2f - 1f)) * 255f));
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                return texture;
            }
        }
    }
}
