using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush
{
    // R1098 (12-17): the daylight in the tower's air - "sunlight pours in" (concept A), "남쪽 창의 덧살로 들어오는 빛" (design
    // v0.2). One box a beam, ray-marched by RoyalClockTower/Light/ClockTowerLight.shader (_CT_SHAFT; the shader's head says
    // the math). Two openings:
    //   louvres   the bell loft's south window (x 4 .. 8, y 18.5 .. 22): its seven slats are the beam's gobo, turned by the
    //             louvres' own clock (RoyalClockTowerTimes.LouvreTilt - the same function the slats' picture and the climb
    //             use), so the light in the loft opens and shuts with them: a cue that reads from inside
    //   door      the tower door (x 2 .. 6, y 0 .. 4): the doorway's light low over the pendulum pit, the brass lens
    //             swinging through it as a disc in the light's way (RoyalClockTowerTimes' pendulum, read off its pivot)
    // Which light: the scene's own sun when it shines in through the opening (sun mode: its colour and strength, its shadow
    // map, the sun disc's penumbra); else the daylight the opening sees (sky mode: half the sky's light from the way it comes
    // in, half the sunlit yard's bounce - albedo E / pi - along a set downward way, a soft penumbra, no shadow map, and the
    // opening's image laid on what it lands on, since no real light does). The sun never moves (one time of day), so this
    // is settled for the section's way in the round; it is looked at again only if the section turns.
    // Cost (min-spec matters): the boxes are off with the graphics upgrade off, out of the place (weight 0) and more than
    // FarOff metres away; the march takes 24 / 16 steps near, two thirds from 20 m and a third from 45 m.
    public sealed partial class RoyalClockTowerLighting
    {
        [Header("Shafts (daylight in the air)")]
        public bool shafts = true;
        [Tooltip("Sun mode: the sun's colour x strength x this")]
        public float sunShaftGain = 1f;
        [Tooltip("Sky mode: the opening's daylight x this")]
        public float skyShaftGain = 3f;
        public int louvreSteps = 24, doorSteps = 16;
        [Tooltip("The sunlit yard's albedo (cream paving) for the bounce the openings see")]
        [Range(0f, 1f)] public float yardAlbedo = .55f;

        const string ShaderPath = "RoyalClockTower/Light/ClockTowerLight";
        const float FarOff = 90f;
        static readonly int LightColorId = Shader.PropertyToID("_LightColor"), IntensityId = Shader.PropertyToID("_Intensity"),
                            StepsId = Shader.PropertyToID("_Steps"), LightDirId = Shader.PropertyToID("_LightDir"),
                            UseShadowId = Shader.PropertyToID("_UseShadow"), ApSizeId = Shader.PropertyToID("_ApSize"),
                            LouvreId = Shader.PropertyToID("_Louvre"), GoboDirId = Shader.PropertyToID("_GoboDir"),
                            OccluderId = Shader.PropertyToID("_Occluder"), OccluderNormalId = Shader.PropertyToID("_OccluderNormal"),
                            SurfaceId = Shader.PropertyToID("_Surface"), ApCentreId = Shader.PropertyToID("_ApCentre"),
                            ApRightId = Shader.PropertyToID("_ApRight"), ApUpId = Shader.PropertyToID("_ApUp"),
                            ApNormalId = Shader.PropertyToID("_ApNormal"), FloorYId = Shader.PropertyToID("_FloorY");

        sealed class Opening
        {
            public string name;
            public Vector3 centre, normal;          // section frame; right = +x, up = +y for both openings
            public float halfW, halfH;
            public int slats;                       // 0: an open doorway
            public float boardFraction;
            public float skyDip;                    // sky mode's way: this many degrees down from the opening's normal
            public float floorY, lowestY, farZ;     // section frame: the dust's floor, how far down and north a beam may run
            public bool lens;                       // the pendulum lens stands in this beam's way
            public int steps;
            public float scatter, extinction, falloff, g;
            // made
            public Material mat;
            public MeshRenderer box;
            public Vector3 madeWay = Vector3.zero;  // the way (section frame) the box was laid along
            public bool sunMode;
        }

        readonly List<Opening> openings = new List<Opening>();
        Shader lightShader;
        Transform pendulumPivot;

        string Shafts()
        {
            if (!shafts) return "";
            lightShader = Resources.Load<Shader>(ShaderPath);
            if (lightShader == null || !lightShader.isSupported) return " · 빛줄기 셰이더 없음";
            var pivots = new List<Transform>();
            FindNamed(transform, "CT pendulum pivot", pivots);
            pendulumPivot = pivots.Count > 0 ? pivots[0] : null;
            float h = B.TopY - B.BeamY;
            openings.Add(new Opening
            {
                name = "louvres", centre = new Vector3((B.LouvreX0 + B.LouvreX1) * .5f, (B.BeamY + B.TopY) * .5f, B.LouvreZ1 - .04f),
                normal = Vector3.forward, halfW = (B.LouvreX1 - B.LouvreX0) * .5f, halfH = h * .5f,
                slats = 7, boardFraction = (h / 7f - .04f) / (h / 7f),   // the builder's boards: h / 7 - 4 cm on a h / 7 pitch
                skyDip = 30f, floorY = B.MachineY, lowestY = B.MachineY, farZ = B.Z1, steps = louvreSteps,
                scatter = .035f, extinction = .01f, falloff = .05f, g = .55f,
            });
            openings.Add(new Opening
            {
                name = "door", centre = new Vector3((B.DoorX0 + B.DoorX1) * .5f, B.DoorH * .5f, B.Z0),
                normal = Vector3.forward, halfW = (B.DoorX1 - B.DoorX0) * .5f, halfH = B.DoorH * .5f,
                skyDip = 14f, floorY = B.SandY, lowestY = B.SandY, farZ = B.PitZ1, lens = pendulumPivot != null, steps = doorSteps,
                scatter = .02f, extinction = .01f, falloff = .08f, g = .45f,
            });
            foreach (var o in openings) Make(o);
            return " · 빛줄기 " + openings.Count + "곳(덧살 창 · 문" + (pendulumPivot != null ? ", 진자 렌즈 그림자" : "") + ")";
        }

        void Make(Opening o)
        {
            o.mat = new Material(lightShader) { name = "Clock tower shaft (" + o.name + ")" };
            o.mat.EnableKeyword("_CT_SHAFT");
            o.mat.DisableKeyword("_CT_GLINT");
            o.mat.SetFloat("_Cull", (float)CullMode.Front);
            o.mat.SetFloat("_ZTest", (float)CompareFunction.Always);
            o.mat.SetFloat("_Scatter", o.scatter);
            o.mat.SetFloat("_Extinction", o.extinction);
            o.mat.SetFloat("_HeightFalloff", o.falloff);
            o.mat.SetFloat("_G", o.g);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Clock tower shaft (" + o.name + ")";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(rig, false);
            o.box = go.GetComponent<MeshRenderer>();
            o.box.sharedMaterial = o.mat;
            o.box.shadowCastingMode = ShadowCastingMode.Off;
            o.box.receiveShadows = false;
            o.box.lightProbeUsage = LightProbeUsage.Off;
            o.box.reflectionProbeUsage = ReflectionProbeUsage.Off;
            o.box.enabled = false;
        }

        // The sun the mixer drives (the scene's own while the place keeps it).
        static Light SunNow()
        {
            var s = ZoneLight.Sun != null ? ZoneLight.Sun : RenderSettings.sun;
            return s != null && s.isActiveAndEnabled && s.type == LightType.Directional ? s : null;
        }

        void ShaftsTick(float weight, Camera cam)
        {
            if (openings.Count == 0) return;
            bool on = weight > .002f && GameGfx.Upgrade && cam != null;
            var sun = SunNow();
            Vector3 sunWay = sun != null ? Quaternion.Inverse(frame.rotation) * sun.transform.forward : Vector3.down;   // section frame
            Color sunLight = sun != null ? sun.color.linear * sun.intensity : Color.black;
            float tilt = T.LouvreTilt(ObstacleClock.Now) * Mathf.Deg2Rad;
            foreach (var o in openings)
            {
                if (o.box == null) continue;
                bool show = on && o.box.bounds.SqrDistance(cam.transform.position) < FarOff * FarOff;
                if (o.box.enabled != show) o.box.enabled = show;
                if (!show) continue;
                // Sun mode while the sun comes in through the opening from above.
                bool sunMode = sun != null && sun.intensity > .05f && Vector3.Dot(sunWay, o.normal) > .2f && sunWay.y < -.15f;
                Vector3 way = sunMode ? sunWay.normalized : SkyWay(o);
                if (sunMode != o.sunMode || Vector3.Angle(way, o.madeWay) > .5f) Lay(o, way, sunMode);
                Color light;
                if (sunMode) light = sunLight * sunShaftGain;
                else
                {
                    // What the opening sees: half sky (the way the light comes from), half sunlit yard (albedo E / pi).
                    var sky = SkyFrom(frame.rotation * -way);
                    float cosSun = sun != null ? Mathf.Max(0f, -sun.transform.forward.y) : 0f;
                    var yard = sunLight * (cosSun * yardAlbedo / Mathf.PI);
                    light = (sky * .5f + yard * .5f) * skyShaftGain;
                }
                o.mat.SetVector(LightColorId, new Vector4(light.r, light.g, light.b, 1f));   // linear (SetColor would convert)
                o.mat.SetFloat(IntensityId, weight);
                float d2 = o.box.bounds.SqrDistance(cam.transform.position);
                o.mat.SetFloat(StepsId, d2 < 20f * 20f ? o.steps : d2 < 45f * 45f ? Mathf.Max(6, o.steps * 2 / 3) : Mathf.Max(6, o.steps / 3));
                if (o.slats > 0)
                {
                    // The gobo's way in the opening's (up, normal) frame: the sun's own; in sky mode square on (the light
                    // that crosses the slats level), the rest of the way set by the dip.
                    var gobo = sunMode ? new Vector2(way.y, Vector3.Dot(way, o.normal)) : new Vector2(0f, 1f);
                    o.mat.SetVector(LouvreId, new Vector4(o.slats, tilt, o.boardFraction, 0f));
                    o.mat.SetVector(GoboDirId, new Vector4(gobo.x, gobo.y, 0f, 0f));
                }
                if (o.lens && pendulumPivot != null)
                {
                    var centre = pendulumPivot.TransformPoint(0f, -T.Rod, 0f);
                    o.mat.SetVector(OccluderId, new Vector4(centre.x, centre.y, centre.z, T.BobR * Scale()));
                    var n = pendulumPivot.TransformDirection(Vector3.forward);
                    o.mat.SetVector(OccluderNormalId, new Vector4(n.x, n.y, n.z, 0f));
                }
            }
        }

        static readonly Vector3[] oneWay = new Vector3[1];
        static readonly Color[] oneColour = new Color[1];

        // The ambient light (the mixer's, as drawn) coming from world direction `from`.
        static Color SkyFrom(Vector3 from)
        {
            oneWay[0] = from.normalized;
            RenderSettings.ambientProbe.Evaluate(oneWay, oneColour);
            return oneColour[0];
        }

        // Sky mode's way (section frame): the opening's normal turned down by its dip.
        static Vector3 SkyWay(Opening o) => (o.normal * Mathf.Cos(o.skyDip * Mathf.Deg2Rad) + Vector3.down * Mathf.Sin(o.skyDip * Mathf.Deg2Rad)).normalized;

        float Scale() => frame != null ? frame.lossyScale.x : 1f;

        // The beam's box: from a metre before the opening along the light until it meets the beam's floor or its far
        // wall, wide enough for the opening's diagonal and its penumbra.
        void Lay(Opening o, Vector3 way, bool sunMode)
        {
            o.madeWay = way;
            o.sunMode = sunMode;
            float top = o.centre.y + o.halfH;
            float down = way.y < -.02f ? (top - o.lowestY) / -way.y : 60f;
            float north = way.z > .02f ? (o.farZ - o.centre.z) / way.z : 60f;
            float length = Mathf.Clamp(Mathf.Min(down, north), 4f, 60f);
            float across = Mathf.Sqrt(4f * o.halfW * o.halfW + 4f * o.halfH * o.halfH) + 1.5f + length * (sunMode ? .01f : .05f);
            var t = o.box.transform;
            var wayWorld = frame.rotation * way;
            t.SetPositionAndRotation(frame.TransformPoint(o.centre + way * (length * .5f - 1f)),
                                     Quaternion.LookRotation(wayWorld, Mathf.Abs(wayWorld.y) > .98f ? frame.forward : Vector3.up));
            t.localScale = new Vector3(across, across, length + 2f);
            o.mat.SetVector(LightDirId, wayWorld);
            o.mat.SetFloat(UseShadowId, sunMode ? 1f : 0f);
            o.mat.SetFloat(SurfaceId, sunMode ? 0f : .35f);
            float s = Scale();
            o.mat.SetVector(ApSizeId, new Vector4(o.halfW * s, o.halfH * s, sunMode ? .0094f : .05f, .03f));
            var c = frame.TransformPoint(o.centre);
            o.mat.SetVector(ApCentreId, c);
            o.mat.SetVector(ApRightId, frame.rotation * Vector3.right);
            o.mat.SetVector(ApUpId, frame.rotation * Vector3.up);
            o.mat.SetVector(ApNormalId, frame.rotation * o.normal);
            o.mat.SetFloat(FloorYId, frame.TransformPoint(new Vector3(0f, o.floorY, 0f)).y);
        }

        // Never into a hung model: its parts may carry the graybox's names (the dressing's own rule).
        static void FindNamed(Transform t, string name, List<Transform> into)
        {
            if (t.name == name) into.Add(t);
            if (t.name.EndsWith(" (model)", System.StringComparison.Ordinal)) return;
            for (int i = 0; i < t.childCount; i++) FindNamed(t.GetChild(i), name, into);
        }

        void DestroyShafts()
        {
            foreach (var o in openings) if (o.mat != null) Destroy(o.mat);
            openings.Clear();
        }
    }
}
