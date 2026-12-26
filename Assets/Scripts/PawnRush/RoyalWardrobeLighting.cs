using System;
using System.Collections.Generic;
using System.Globalization;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's own light (R1154). The wardrobe is a closed room - its roof keeps the sun out - and the concept art the user
    // chose lives by its light: a cream vault over deep blue shade, gold that shows the room it stands in, folds and stones lit from the
    // side. In code, in Play; nothing is painted on a model and no lightmap is baked:
    //   lamps      Resources/RoyalWardrobe/lamps.txt (join/lamps.py): under every chandelier a wide spot down and one up for the vault, two
    //              before every chest, the wall lights, the brass lamps over the shelves (those near the camera only), one in every closet,
    //              one low from over the doorway up the lanes and one low along the ironing board - under the chandeliers alone, straight
    //              from above, neither quilting nor folds show, and the folds and their going flat are the map's maker's wish. The last two
    //              cast shadows, and the chandeliers next to the camera where that is asked for (shadowNone).
    //   bounce     what the room gives back, metre by metre (RoyalWardrobeGlow, RoyalWardrobeLit.shader): dark pits and closets, a bright
    //              vault. Who walks through it gets the light of the place he is at as the scene's ambient light (ZoneLight.Bounced).
    //   mirror     box-projected reflection probes, each drawn once under the finished light: gold, silver, pearls and the polished floor
    //              show this room and not the sky (without them gold is black here).
    //   place      ZoneLight "Royal wardrobe": the sun and the sky out; ZoneGrade: contrast and colour for a dark room, a soft bloom at the
    //              flames and stones. No light shafts and no dark corners (the user's rule for every map); the dark mood is this room's only.
    // Faded in by the camera's distance from the room's box. With the graphics upgrade off (GameGfx) only the lamps stay.
    // Pictures and light only: nothing a pawn meets changes. The signals' lamps keep their own glow (VaultCue).
    public sealed class RoyalWardrobeLighting : MonoBehaviour
    {
        public const string SectionKey = "3-4_RoyalWardrobe";
        /// <summary>Off: no lamps and no place's light (the grey box as it was).</summary>
        public static bool Enabled = true;

        const string Table = "RoyalWardrobe/lamps";
        static readonly int TuneId = Shader.PropertyToID("_RwTune"), ToRoomId = Shader.PropertyToID("_RwToRoom"), HighId = Shader.PropertyToID("_RwHigh"),
                            MiddleId = Shader.PropertyToID("_RwMiddle");

        [Header("The place")]
        public float bounce = 1f;                             // the light the room gives back, as it was reckoned
        public float people = 1f;                             // the same for whoever walks through it
        public float shadeRed = .02f, shadeGreen = .018f, shadeBlue = .034f; // a cool rest of light in the shade, as the concept art has it
        public float nooks = .85f;                            // how much darker a dark place's reflections are
        public float velvet = 2.2f, jewels = 1.6f;
        public float ambientScale = .9f, ambientNeutral = .5f; // without the reckoned light only
        public float sunScale = 0f, flatSunScale = 1f;        // with the upgrade off the pieces' flat look is lit by the sun alone

        [Header("Shadows of the chandeliers")]
        public float shadowFull = 0f, shadowNone = 0f;        // metres along the room from the camera; 0: none of them casts any
        public float shadowStrength = .85f;

        [Header("Mirrors (reflection probes)")]
        public float probes = 1f;
        public float probePixels = 256f;

        [Header("Colour")]
        public float exposure = .3f, contrast = 25f, saturation = -5f, temperature = 0f, tint = 0f; // as they come out on the screen (Asked)
        public float bloom = .25f, bloomFrom = 1f, bloomScatter = .65f;

        [Header("Haze")]
        public float hazeFrom = 40f, hazeTo = 0f;             // hazeTo at or under hazeFrom: none
        public float hazeRed = .012f, hazeGreen = .014f, hazeBlue = .026f;

        const float BlendMetres = 10f, Chandeliers = 22f;     // a lamp higher than that over the section's floor is a chandelier
        // The room in the section's frame: the chamber's width, from the doorway to the gate, floor to roof.
        static readonly Bounds Area = new Bounds(new Vector3(0f, 14.5f, 93.5f), new Vector3(49f, 33f, 188f));
        // The mirrors: the middle of each one's box and its size, a little more than the walls (a box that only just fits leaves the walls
        // themselves without one); along the hall three, in the robe chamber two.
        static readonly (Vector3 middle, Vector3 size)[] Mirrors =
        {
            (new Vector3(0f, 14.5f, 19.5f), new Vector3(33f, 34f, 44f)), (new Vector3(0f, 14.5f, 60f), new Vector3(33f, 34f, 45f)),
            (new Vector3(0f, 14.5f, 100.5f), new Vector3(33f, 34f, 44f)), (new Vector3(0f, 14.5f, 137.5f), new Vector3(51f, 34f, 38f)),
            (new Vector3(0f, 14.5f, 171f), new Vector3(51f, 34f, 37f)),
        };
        const float MirrorBlend = 3f, MirrorHeight = 13.5f, MirrorEvery = .3f;

        sealed class Layer
        {
            public LightType kind;
            public float strength, made, range, angle, inner, seen;
            public Color colour;
            public bool shadows;
        }

        sealed class Lamp
        {
            public Layer layer;
            public Light light;
            public Vector3 local;
            public bool chandelier;
            public float now = -1f, shade = -1f;
        }

        readonly Dictionary<string, Layer> layers = new Dictionary<string, Layer>();
        readonly List<Layer> kinds = new List<Layer>();       // in the table's order, the one the bounced light was reckoned in
        readonly List<Lamp> lamps = new List<Lamp>();
        readonly List<ReflectionProbe> mirrors = new List<ReflectionProbe>();
        RoyalWardrobeGlow glow;
        ZoneLight zone;
        ZoneGrade grade;
        Transform group;
        Vector3 eye;
        bool eyeSet;
        int drawn;
        float drawAt;

        /// <summary>For the picture tool: how many lamps are lit and how many of them cast shadows, and whether the mirrors are drawn.</summary>
        public int Lit { get; private set; }
        public int Shadowed { get; private set; }
        public bool MirrorsDrawn => drawn >= mirrors.Count;
        public IEnumerable<string> Layers => layers.Keys;

        // ------------------------------------------------------------------ the wardrobe's own map (no course look over it)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterMap()
        {
            Shader.SetGlobalVector(TuneId, Vector4.zero);
            foreach (var m in GfxMapLights.Maps) if (m.Key == SectionKey) return;
            GfxMapLights.Maps.Add(new GfxMapLights.Map
            {
                Key = SectionKey,
                Concept = "the palace's robing room and treasury: chandeliers under a cream vault, ink blue, walnut and gold below (RoyalWardrobeLighting)",
                // OwnLook: GameCourses adds only this look's shafts (none: the sun is out inside) and no grade
                Look = new GameCourses.Look { Name = "Royal wardrobe", ShaftIntensity = 0f },
                // no lid (the room has its own roof), no lamps of the rig's: the chandeliers are hung here
                Rig = new GfxMapLights.Rig
                {
                    Lid = false, ClearGlass = false, FixtureBoost = 1f, FixtureReach = 1f, LampIntensity = 0f, UplightIntensity = 0f,
                    GoalIntensity = 0f, StageIntensity = 0f, HeartIntensity = 0f, FloorGloss = 0f,
                },
                OwnLook = true,
                OwnGrade = false,
            });
        }

        /// <summary>Lights the room; `content` holds the built grey box.</summary>
        public static void Build(GameObject content)
        {
            if (Enabled && content.GetComponent<RoyalWardrobeLighting>() == null) content.AddComponent<RoyalWardrobeLighting>();
        }

        // ------------------------------------------------------------------ hanging the lamps

        void Awake()
        {
            var table = Resources.Load<TextAsset>(Table);
            if (table == null) return;
            group = new GameObject("RW light (lamps)").transform;
            group.SetParent(transform, false);
            foreach (var line in table.text.Split('\n'))
            {
                var w = line.Trim().Split(' ');
                if (w[0] == "layer" && w.Length >= 12)
                    kinds.Add(layers[w[1]] = new Layer
                    {
                        kind = w[2] == "spot" ? LightType.Spot : LightType.Point, strength = Number(w[3]), made = Number(w[3]), range = Number(w[4]), angle = Number(w[5]),
                        inner = Number(w[6]), colour = new Color(Number(w[7]), Number(w[8]), Number(w[9])), shadows = w[10] == "1", seen = Number(w[11]),
                    });
                else if (w[0] == "lamp" && w.Length >= 8 && layers.TryGetValue(w[1], out var layer))
                    Hang(w[1], layer, new Vector3(Number(w[2]), Number(w[3]), Number(w[4])), new Vector3(Number(w[5]), Number(w[6]), Number(w[7])));
            }
            glow = RoyalWardrobeGlow.Load();
        }

        static float Number(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        void Hang(string name, Layer layer, Vector3 at, Vector3 way)
        {
            var go = new GameObject("RW lamp " + name);
            go.transform.SetParent(group, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.LookRotation(way, Mathf.Abs(way.y) > .9f ? Vector3.forward : Vector3.up);
            var light = go.AddComponent<Light>();
            light.type = layer.kind;
            light.bounceIntensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            ZoneLight.Own(light);
            lamps.Add(new Lamp { layer = layer, light = light, local = at, chandelier = at.y > Chandeliers });
        }

        void Start()
        {
            zone = ZoneLight.Add("Royal wardrobe");
            foreach (var (middle, size) in Mirrors) Mirror(middle, size);
            Again();
        }

        /// <summary>Everything anew with the numbers as they stand (after Set).</summary>
        public void Again()
        {
            foreach (var lamp in lamps)
            {
                var (light, layer) = (lamp.light, lamp.layer);
                light.range = layer.range;
                light.color = layer.colour;
                if (layer.kind == LightType.Spot)
                {
                    light.spotAngle = layer.angle;
                    light.innerSpotAngle = layer.inner;
                }
                lamp.now = -1f;
            }
            if (glow != null)
            {
                // one kind in the file: all of them together, as they were reckoned
                var share = new float[glow.Kinds];
                for (int k = 0; k < share.Length; k++) share[k] = share.Length == 1 || k >= kinds.Count ? 1f : kinds[k].strength / Mathf.Max(kinds[k].made, 1e-4f);
                glow.Mix(new Vector3(shadeRed, shadeGreen, shadeBlue), share);
            }
            if (grade != null) DestroyImmediate(grade);
#if CF_URP
            foreach (var old in GetComponents<Volume>()) DestroyImmediate(old);
#endif
            grade = ZoneGrade.Add(gameObject, "Royal wardrobe", new ZoneGrade.Look
            {
                exposure = Asked(exposure, 0), contrast = Asked(contrast, 1), saturation = Asked(saturation, 2),
                temperature = temperature, tint = tint, filter = Color.white, shadows = new Vector4(1f, 1f, 1f, 0f), highlights = new Vector4(1f, 1f, 1f, 0f),
                bloomThreshold = bloomFrom, bloomIntensity = bloom, bloomScatter = bloomScatter, bloomTint = new Color(1f, .93f, .84f), vignette = 0f, vignetteSmoothness = .4f,
            });
            drawn = 0;
        }

        // GameGrade.CourseColour draws a course's exposure, contrast and saturation toward the round's: this is the number that comes out as
        // the one wanted.
        float Asked(float want, int which)
        {
#if CF_URP
            if (!GameGfx.InScope(gameObject.scene)) return want;
            var (round, share) = which == 0 ? (GameGrade.Exposure, .7f) : which == 1 ? (GameGrade.Contrast, .32f) : (GameGrade.Saturation, .4f);
            return (want - round * (1f - share)) / share;
#else
            return want;
#endif
        }

        /// <summary>One number changed by its name, a field of this component ("exposure") or a layer's ("down.strength", "door.shadows"): for trying light out
        /// (RoyalWardrobePlayShots). Again() afterwards.</summary>
        public bool Set(string name, float value)
        {
            int dot = name.IndexOf('.');
            object on = this;
            if (dot > 0)
            {
                if (!layers.TryGetValue(name.Substring(0, dot), out var layer)) return false;
                name = name.Substring(dot + 1);
                on = layer;
                if (name == "red" || name == "green" || name == "blue")
                {
                    layer.colour[name == "red" ? 0 : name == "green" ? 1 : 2] = value;
                    return true;
                }
            }
            var field = on.GetType().GetField(name);
            if (field == null) return false;
            if (field.FieldType == typeof(float)) field.SetValue(on, value);
            else if (field.FieldType == typeof(bool)) field.SetValue(on, value != 0f);
            else return false;
            return true;
        }

        // ------------------------------------------------------------------ while the camera is here

        void LateUpdate()
        {
            if (zone == null) return;
            bool on = GameGfx.Upgrade, reckoned = on && glow != null && bounce > 0f;
            zone.KeepSun = true;
            zone.TurnSun = false;
            zone.SunScale = on ? sunScale : flatSunScale;
            zone.SoftShadows = false;
            zone.AmbientScale = reckoned ? 0f : ambientScale;
            zone.AmbientNeutral = ambientNeutral;
            zone.AmbientTint = new Color(1f, .96f, .91f);
            zone.Fog = on && hazeTo > hazeFrom;
            zone.FogColor = new Color(hazeRed, hazeGreen, hazeBlue);
            zone.FogStart = hazeFrom;
            zone.FogEnd = hazeTo;
            var camera = ZoneLight.View();
            if (reckoned && camera != null) zone.Bounced = Here(camera.transform);
            else zone.Bounced = null;
            float weight = zone.Ease(ZoneLight.Inside(transform, Area, BlendMetres));
            if (grade != null) grade.Weight = on ? weight : 0f;
            Lamps(weight, camera != null ? transform.InverseTransformPoint(camera.transform.position) : Vector3.zero, on);
            Shader.SetGlobalMatrix(ToRoomId, transform.worldToLocalMatrix);
            Shader.SetGlobalFloat(HighId, transform.position.y + Chandeliers);
            Shader.SetGlobalVector(TuneId, new Vector4(reckoned ? bounce : 0f, nooks, velvet, jewels));
            if (reckoned)
            {
                glow.Show();
                Shader.SetGlobalFloat(MiddleId, glow.BrightnessAt(new Vector3(0f, 14f, 60f)));
            }
            Reflect(on && probes > 0f, weight);
        }

        // The room's own light where the one the camera follows is: a little ahead of it, and never at a stroke.
        SphericalHarmonicsL2 Here(Transform camera)
        {
            var want = transform.InverseTransformPoint(camera.position + camera.forward * 6f);
            eye = eyeSet && !ZoneLight.Instant ? Vector3.Lerp(eye, want, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime)) : want;
            eyeSet = true;
            return glow.Ambient(eye, transform.rotation, bounce * people);
        }

        void Lamps(float weight, Vector3 camera, bool shades)
        {
            Lit = Shadowed = 0;
            foreach (var lamp in lamps)
            {
                var (light, layer) = (lamp.light, lamp.layer);
                if (light == null) continue;
                float power = layer.strength * weight;
                if (power > 0f && layer.seen > 0f) power *= Mathf.Clamp01((layer.seen - Vector3.Distance(lamp.local, camera)) / (layer.seen * .25f));
                if (power < layer.made * .004f) power = 0f;
                if (Mathf.Abs(power - lamp.now) > layer.made * .002f || power == 0f && lamp.now != 0f)
                {
                    lamp.now = power;
                    light.intensity = power;
                    light.enabled = power > 0f;
                }
                if (power <= 0f) continue;
                Lit++;
                float shade = !shades ? 0f : layer.shadows ? shadowStrength
                    : lamp.chandelier && light.transform.forward.y < 0f ? shadowStrength * Mathf.Clamp01((shadowNone - Mathf.Abs(lamp.local.z - camera.z)) / Mathf.Max(shadowNone - shadowFull, .01f)) : 0f;
                if (shade > 0f) Shadowed++;
                if (Mathf.Abs(shade - lamp.shade) < .004f) continue;
                lamp.shade = shade;
                light.shadows = shade > 0f ? LightShadows.Soft : LightShadows.None;
                light.shadowStrength = shade;
            }
        }

        // ------------------------------------------------------------------ the mirrors

        void Mirror(Vector3 middle, Vector3 size)
        {
            var go = new GameObject("RW mirror " + (mirrors.Count + 1));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(middle.x, MirrorHeight, middle.z);
            go.transform.rotation = Quaternion.identity;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.boxProjection = true;
            probe.hdr = true;
            probe.nearClipPlane = .3f;
            probe.farClipPlane = 140f;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = Color.black;
            probe.blendDistance = MirrorBlend;
            // the section may stand turned by quarters: a probe's box never turns
            Vector3 Wide(Vector3 v)
            {
                var w = transform.TransformVector(v);
                return new Vector3(Mathf.Abs(w.x), Mathf.Abs(w.y), Mathf.Abs(w.z));
            }
            probe.size = Wide(Vector3.right * size.x) + Wide(Vector3.up * size.y) + Wide(Vector3.forward * size.z);
            probe.center = transform.TransformPoint(middle) - go.transform.position;
            probe.importance = 0;
            probe.enabled = false;
            mirrors.Add(probe);
            GameProbes.Own(probe);
        }

        // Each drawn once, whole, in one frame, when the room's light is all in: on the match's loading tour all at once, else one after the
        // other. Until it is drawn it is off, so that none of them shows another half finished.
        void Reflect(bool on, float weight)
        {
            if (!on || !GameProbes.Ready())
            {
                foreach (var probe in mirrors) if (probe != null && probe.enabled) probe.enabled = false;
                drawn = 0;
                return;
            }
            if (weight < .999f || drawn >= mirrors.Count || !ZoneLight.Instant && Time.unscaledTime < drawAt) return;
            do
            {
                var probe = mirrors[drawn++];
                probe.resolution = Mathf.ClosestPowerOfTwo((int)probePixels);
                probe.importance = GameProbes.OwnImportance;
                probe.enabled = true;
                probe.RenderProbe();
            } while (ZoneLight.Instant && drawn < mirrors.Count);
            drawAt = Time.unscaledTime + MirrorEvery;
        }

        void OnDisable()
        {
            if (zone != null) zone.Weight = 0f;
            if (grade != null) grade.Weight = 0f;
            Shader.SetGlobalVector(TuneId, Vector4.zero);
        }

        void OnDestroy()
        {
            zone?.Remove();
            glow?.Free();
            if (group != null) Destroy(group.gameObject);
            foreach (var probe in mirrors) if (probe != null) Destroy(probe.gameObject);
            if (grade != null) Destroy(grade);
        }
    }
}
