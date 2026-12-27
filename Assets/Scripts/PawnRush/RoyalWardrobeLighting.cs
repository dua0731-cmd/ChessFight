using System;
using System.Collections.Generic;
using System.Globalization;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.PawnRush
{
    // The royal wardrobe's own light (R1154). The wardrobe is a closed room - its roof keeps the sun out - and the concept art the user
    // chose lives by its light: a cream vault over deep blue shade, gold that shows the room it stands in, folds and stones lit from the
    // side. In code, in Play; nothing is painted on a model and no lightmap is baked:
    //   lamps      Resources/RoyalWardrobe/lamps.txt (join/lamps.py): under every chandelier a wide spot down and one up for the vault, two
    //              before every chest, the wall lights, the brass lamps over the shelves (those near the camera only), one in every closet,
    //              one low from over the doorway up the lanes, two on the clothes that hang on the round rails and one low along the ironing
    //              board - under the chandeliers alone, straight from above, neither quilting nor folds show, and the folds and their going
    //              flat are the map's maker's wish. Shadows: the doorway's and the chandelier's nearest to the piece the camera follows
    //              (shadowFull, shadowNone), so that one sees below a jump where one comes down.
    //   the robe   its lamp shines from far beyond the gate, through the wall, on the robe and the irons alone (RobeLayer). It is no Light:
    //              the pieces' shader takes every one, whatever its layer, and a white pawn on the board burnt out in it. Their own shader
    //              reckons it (_RwRobeWay, _RwRobeLight), while the camera is near the board (robeFrom, robeTo).
    //   the pieces a lamp that lights them alone (PipelineSettings.PiecesLayer) from over the camera's left shoulder: straight under the
    //              chandeliers the side one sees of a black pawn is as dark as the floor behind it.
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
                            RobeWayId = Shader.PropertyToID("_RwRobeWay"), RobeLightId = Shader.PropertyToID("_RwRobeLight"), ShadeId = Shader.PropertyToID("_RwShade"),
                            AirId = Shader.PropertyToID("_RwAir"), PolishId = Shader.PropertyToID("_RwPolish"), ClothId = Shader.PropertyToID("_RwCloth"),
                            StreakId = Shader.PropertyToID("_RwStreak"), WarmId = Shader.PropertyToID("_RwWarm");

        [Header("The place")]
        public float bounce = 1f, bounceColour = 1f;          // the light the room gives back, as it was reckoned; how much of its colour it keeps
        public float people = 1f;                             // the same for whoever walks through it
        public float shadeRed = .044f, shadeGreen = .072f, shadeBlue = .145f; // a cool rest of light in the shade, as the concept art has it
        public float nooks = .85f;                            // how much darker a dark place's reflections are
        public float corners = .9f, overhead = .5f;           // how dark it is where things stand close to one another, and under what hangs or juts out over them
        public float velvet = 2.2f, jewels = 1.6f;
        public float floorGlint = 1.8f, woodGlint = .4f;      // how bright all lamps' highlights together get at most, on a polished floor and on wood and paint
        public float floorBlur = .5f, floorMirror = 1.6f;     // how blurred a floor shows the room, and how strongly
        public float streak = 9f, streakLong = .45f, streakWide = .06f; // a closet lamp's streak on a polished floor: how bright, how far it runs toward the camera, how wide it is
        // the robe on the ironing board (RoyalWardrobeRobe.dye): how much more sheen a fold's crest has, how dark its foot is; how much of the room
        // the freshly ironed velvet mirrors, how much paler it is
        public float robeCrest = 2.4f, robeFoot = .7f, robeSatin = .2f, robePale = 1.2f;
        public float warmRed = 1.2f, warmGreen = 1.7f, warmBlue = .76f; // red velvet where its pile catches the light: salmon, not a paler red, which looks pink
        public float ambientScale = .9f, ambientNeutral = .5f; // without the reckoned light only
        public float sunScale = 0f, flatSunScale = 1f;        // with the upgrade off the pieces' flat look is lit by the sun alone

        [Header("Shadows of the chandeliers")]
        public float shadowFull = 4.5f, shadowNone = 7.5f;    // metres over the floor from the piece the camera follows; none 0: none of them casts any
        public float shadowStrength = .85f;

        [Header("The chandeliers far below (Far)")]
        public float farShears = 1.2f, farShearsFrom = 19.3f; // in the shears' hall their light falls off no more beyond so many metres, up to so many times
        public float farChamber = 3f, farBoard = 1.5f, farChamberFrom = 9f; // in the robe chamber: before the ironing board, and beside and behind it
        public float farWalls = .35f;                         // from the floor to six metres over it this effect sinks to so much of itself
        public float robeShare = .1f;                         // how much of the chandeliers' light the robe and the irons take: from right above no fold shows

        [Header("The robe's lamp and the pieces'")]
        public float robeFrom = 104f, robeTo = 120f;          // it comes in while the camera goes from here to there (metres north of the doorway)
        public float pieces = .8f, piecesAtDoor = .3f;        // how strong the pieces' own lamp is; at the entrance, where the doorway's lamp is on them too
        public float piecesAtShears = .2f;                    // and in the shears' hall, right under its strong chandeliers
        public float closetPieces = .35f;                     // how much of a closet's lamp falls on them: whole, it burnt a white pawn out that climbed right under it

        [Header("Mirrors (reflection probes)")]
        public float probes = 1f;
        public float probePixels = 256f;

        [Header("Colour")]
        public float exposure = .7f, contrast = 14f, saturation = 0f, temperature = 0f, tint = 0f; // as they come out on the screen (Asked)
        public float airRed = .0068f, airGreen = .0034f, airBlue = .0036f; // what the darkest corner still gives off (contrast cuts off all below .003): the concept art knows no black, only deep plum
        public float bloom = .25f, bloomFrom = 1f, bloomScatter = .65f;

        [Header("Haze")]
        public float hazeFrom = 20f, hazeTo = 340f;           // hazeTo at or under hazeFrom: none; from under 0 the game makes .1 of it
        public float hazeRed = .13f, hazeGreen = .12f, hazeBlue = .2f;

        const float BlendMetres = 10f, Chandeliers = 23.4f;   // a lamp higher than that over the section's floor is a chandelier (theirs hang at 23.6, a maid's at 22.8)
        const float Ahead = 6f;                               // so far before the camera is the piece it follows
        const string RobeLamp = "board";                      // in the lamps' table
        const uint RobeLayer = 1u << 3;                       // a rendering layer of the project's that nothing else uses (RoyalWardrobeLit.shader has it too)
        static readonly Vector3 Board = new Vector3(0f, 13f, 152f); // the middle of the robe on the ironing board
        const string ClosetLamp = "closet";
        const uint WholeLayer = 1u << 4;                      // marks a lamp that hangs in the scene weaker than it is, for the pieces' shader takes every lamp as it is;
                                                              // the room's own shader takes it whole (RoyalWardrobeLit.shader, _RwAir.w)
        static readonly Vector3 PiecesWay = new Vector3(-.39f, .65f, -.65f); // from the piece to its lamp, as the camera looks
        const float PiecesFar = 60f, PiecesReach = 400f;
        // The room in the section's frame: the chamber's width, from the doorway to the gate, floor to roof.
        static readonly Bounds Area = new Bounds(new Vector3(0f, 14.5f, 93.5f), new Vector3(49f, 33f, 188f));
        // The mirrors: the middle of each one's box and its size, a little more than the walls (a box that only just fits leaves the walls
        // themselves without one); along the hall three, in the robe chamber two.
        static readonly (Vector3 middle, Vector3 size)[] Mirrors =
        {
            (new Vector3(0f, 15.5f, 19.5f), new Vector3(37f, 37f, 44f)), (new Vector3(0f, 15.5f, 60f), new Vector3(37f, 37f, 45f)),
            (new Vector3(0f, 15.5f, 100.5f), new Vector3(37f, 37f, 44f)), (new Vector3(0f, 15.5f, 137.5f), new Vector3(55f, 37f, 38f)),
            (new Vector3(0f, 15.5f, 171f), new Vector3(55f, 37f, 37f)),
        };
        // Nearer to its box's edge than MirrorBlend URP mixes the open sky into a mirror: no wall may stand there.
        const float MirrorBlend = 1.25f, MirrorHeight = 13.5f, MirrorEvery = .3f;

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
        readonly List<Vector3> northern = new List<Vector3>(); // where the chandeliers of the shears' hall and the robe chamber hang (Far)
        readonly List<ReflectionProbe> mirrors = new List<ReflectionProbe>();
        RoyalWardrobeGlow glow;
        ZoneLight zone;
        ZoneGrade grade;
        Transform group;
        Vector3 eye;
        bool eyeSet, robeFound;
        Light own;
        int drawn;
        float drawAt;

        /// <summary>For the picture tool: how many lamps are lit and how many of them cast shadows, and whether the mirrors are drawn.</summary>
        public int Lit { get; private set; }
        public int Shadowed { get; private set; }
        public bool MirrorsDrawn => drawn >= mirrors.Count;
        public IEnumerable<string> Layers => layers.Keys;
        public byte[] Nooks => glow?.Nooks;

        // ------------------------------------------------------------------ the wardrobe's own map (no course look over it)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterMap()
        {
            Shader.SetGlobalVector(TuneId, Vector4.zero);
            Shader.SetGlobalVector(RobeLightId, Vector4.zero);
            Shader.SetGlobalVector(AirId, Vector4.zero);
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

        // A chandelier's cone is very wide: at the common size a piece's shadow would be five points of the shadow map across. URP takes a size of
        // its own from Light.shadowResolution, where code may write four names only (any number throws, seen in Unity on 2026-12-26), a prefab every
        // number: so these lamps are copies of one that has 2048 stored. Without it the shadow is as coarse as every other lamp's, nothing worse.
        const string SharpLamp = "RoyalWardrobe/SharpLamp";
        // GfxMapLights leaves a light of this name alone. Any other of the section's it holds at the strength it had when the section was built: our
        // lamps come and go with the camera, and what was dark then stayed dark for good (the robe's, the shelves', seen on 2026-12-26).
        const string HandsOff = " (JY-gfx)";

        void Hang(string name, Layer layer, Vector3 at, Vector3 way)
        {
            bool hung = at.y > Chandeliers && way.y < -.99f;
            var sharp = hung ? Resources.Load<GameObject>(SharpLamp) : null;
            var go = sharp != null ? Instantiate(sharp) : new GameObject();
            go.name = "RW lamp " + name + HandsOff;
            go.transform.SetParent(group, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.LookRotation(way, Mathf.Abs(way.y) > .9f ? Vector3.forward : Vector3.up);
            if (!go.TryGetComponent<Light>(out var light)) light = go.AddComponent<Light>();
            light.type = layer.kind;
            light.bounceIntensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            ZoneLight.Own(light);
            if (name == ClosetLamp) Only(light, 1u | WholeLayer);
            lamps.Add(new Lamp { layer = layer, light = light, local = at, chandelier = hung });
        }

        /// <summary>This light for the renderers of these rendering layers only (URP goes by its own component's layers).</summary>
        static void Only(Light light, uint which)
        {
            light.renderingLayerMask = unchecked((int)which);
#if CF_URP
            light.GetUniversalAdditionalLightData().renderingLayers = which;
#endif
        }

        static bool LayersOn
        {
            get
            {
#if CF_URP
                return GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.useRenderingLayers;
#else
                return false;
#endif
            }
        }

        // The robe and the irons are hung by RoyalWardrobeDressing, which may start after this.
        void FindRobe()
        {
            if (robeFound || !TryGetComponent<RoyalWardrobeDressing>(out var dressing) || dressing.Robe == null) return;
            robeFound = true;
            dressing.Robe.View.renderingLayerMask |= RobeLayer;
            foreach (var part in GetComponentsInChildren<Transform>(true))
                if (part.name.StartsWith("RW iron ", StringComparison.Ordinal) && char.IsDigit(part.name[part.name.Length - 1]))
                    foreach (var r in part.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask |= RobeLayer;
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
                northern.Clear();
                foreach (var lamp in lamps) if (lamp.chandelier && lamp.local.z > 80f) northern.Add(lamp.local);
                glow.Mix(new Vector3(shadeRed, shadeGreen, shadeBlue), bounceColour, share, Far);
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

        // How many times the chandeliers' own light counts at a place (section's frame). A lamp as strong as the wide floor asks for would burn all that hangs,
        // stands and runs half way up to it, the pieces first (their shader takes every lamp as it is); so the lamps stay as strong as is good up there, and
        // for the room's own shader their light falls off more slowly further down, the floor most, the walls less.
        float Far(Vector3 at)
        {
            if (at.z < 80f) return 1f;
            float near = float.MaxValue;
            foreach (var lamp in northern) near = Mathf.Min(near, (lamp - at).sqrMagnitude);
            float More(float from, float most) => Mathf.Clamp(near / (from * from), 1f, Mathf.Max(most, 1f)) - 1f;
            float chamber = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(119f, 128f, at.z)), board = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(138f, 156f, at.z));
            float more = Mathf.Lerp(More(farShearsFrom, farShears) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(80f, 88f, at.z)),
                                    Mathf.Lerp(More(farChamberFrom, farChamber), More(farChamberFrom, farBoard), board), chamber);
            return 1f + more * Mathf.Lerp(1f, farWalls, Mathf.InverseLerp(1.5f, 6f, at.y));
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
            zone.Roof = 1f;   // R1221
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
            FindRobe();
            var from = camera != null ? transform.InverseTransformPoint(camera.transform.position) : Vector3.zero;
            var piece = camera != null ? transform.InverseTransformPoint(camera.transform.position + camera.transform.forward * Ahead) : Vector3.zero;
            Lamps(weight, from, piece, on);
            Pieces(camera != null && on && LayersOn ? weight : 0f, piece, camera);
            Shader.SetGlobalMatrix(ToRoomId, transform.worldToLocalMatrix);
            Shader.SetGlobalFloat(HighId, transform.position.y + Chandeliers);
            Shader.SetGlobalVector(TuneId, new Vector4(reckoned ? bounce : 0f, nooks, velvet, jewels));
            Shader.SetGlobalVector(ShadeId, new Vector4(corners, overhead, 0f, 0f));
            Shader.SetGlobalVector(AirId, new Vector4(airRed, airGreen, airBlue, 1f / Mathf.Max(closetPieces, .01f)));
            Shader.SetGlobalVector(PolishId, new Vector4(floorGlint, woodGlint, floorBlur, floorMirror));
            Shader.SetGlobalVector(StreakId, new Vector4(1f / Mathf.Max(streakLong, .01f), 1f / Mathf.Max(streakWide, .01f), streak, 0f));
            Shader.SetGlobalVector(ClothId, new Vector4(robeCrest, robeFoot, robeSatin, robePale));
            Shader.SetGlobalVector(WarmId, new Vector4(warmRed, warmGreen, warmBlue, 0f));
            if (reckoned)
            {
                glow.Show();
            }
            Reflect(on && probes > 0f, weight);
        }

        // The room's own light where the one the camera follows is: a little ahead of it, and never at a stroke.
        SphericalHarmonicsL2 Here(Transform camera)
        {
            var want = transform.InverseTransformPoint(camera.position + camera.forward * Ahead);
            eye = eyeSet && !ZoneLight.Instant ? Vector3.Lerp(eye, want, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime)) : want;
            eyeSet = true;
            return glow.Ambient(eye, transform.rotation, bounce * people);
        }

        // On the pieces alone, from over the camera's left shoulder, from so far that all of them get about as much.
        void Pieces(float weight, Vector3 piece, Camera camera)
        {
            float power = weight * Mathf.Lerp(Mathf.Lerp(piecesAtDoor, pieces, Mathf.InverseLerp(14f, 22f, piece.z)), piecesAtShears,
                                              Mathf.InverseLerp(80f, 88f, piece.z) * Mathf.InverseLerp(128f, 119f, piece.z));
            if (own == null)
            {
                if (power <= 0f || group == null) return;
                own = new GameObject("RW lamp of the pieces" + HandsOff).AddComponent<Light>();
                own.transform.SetParent(group, false);
                own.type = LightType.Point;
                own.range = PiecesReach;
                own.color = new Color(1f, .9f, .82f);
                own.bounceIntensity = 0f;
                own.shadows = LightShadows.None;
                Only(own, PipelineSettings.PiecesLayer);
                ZoneLight.Own(own);
            }
            own.enabled = power > .002f;
            own.intensity = power * PiecesFar * PiecesFar;
            if (own.enabled) own.transform.position = transform.TransformPoint(piece) + Quaternion.Euler(0f, camera.transform.eulerAngles.y, 0f) * PiecesWay.normalized * PiecesFar;
        }

        // The robe's lamp, for the robe's and the irons' own shader: from so far away that its light falls on all of the board alike.
        void OnTheRobe(Lamp lamp, float power)
        {
            var to = transform.TransformPoint(lamp.local) - transform.TransformPoint(Board);
            var light = lamp.layer.colour.linear * (power / Mathf.Max(to.sqrMagnitude, 1f));
            var way = to.normalized;
            Shader.SetGlobalVector(RobeWayId, new Vector4(way.x, way.y, way.z, 1f - robeShare));
            Shader.SetGlobalVector(RobeLightId, new Vector4(light.r, light.g, light.b, power > 0f ? 1f : 0f));
        }

        void Lamps(float weight, Vector3 camera, Vector3 piece, bool shades)
        {
            Lit = Shadowed = 0;
            layers.TryGetValue(RobeLamp, out var robes);
            layers.TryGetValue(ClosetLamp, out var closets);
            float robe = robeFound && LayersOn ? Mathf.InverseLerp(robeFrom, robeTo, camera.z) : 0f;
            foreach (var lamp in lamps)
            {
                var (light, layer) = (lamp.light, lamp.layer);
                if (light == null) continue;
                float power = layer.strength * (layer == robes ? weight * robe : weight);
                if (power > 0f && layer.seen > 0f) power *= Mathf.Clamp01((layer.seen - Vector3.Distance(lamp.local, camera)) / (layer.seen * .25f));
                if (power < layer.made * .004f) power = 0f;
                if (layer == robes)
                {
                    OnTheRobe(lamp, power);
                    if (power > 0f) Lit++;
                    continue;
                }
                if (Mathf.Abs(power - lamp.now) > layer.made * .002f || power == 0f && lamp.now != 0f)
                {
                    lamp.now = power;
                    light.intensity = layer == closets && LayersOn ? power * closetPieces : power;
                    light.enabled = power > 0f;
                }
                if (power <= 0f) continue;
                Lit++;
                float shade = !shades ? 0f : layer.shadows ? shadowStrength
                    : lamp.chandelier ? shadowStrength * Mathf.Clamp01((shadowNone - new Vector2(lamp.local.x - piece.x, lamp.local.z - piece.z).magnitude) / Mathf.Max(shadowNone - shadowFull, .01f)) : 0f;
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
            Shader.SetGlobalVector(RobeLightId, Vector4.zero);
            Shader.SetGlobalVector(AirId, Vector4.zero);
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
