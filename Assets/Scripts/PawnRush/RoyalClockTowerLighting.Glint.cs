using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush
{
    // R1098 (12-17): "gleaming polished brass gears and pendulum" (concept A). The pendulum's lens, the brass disc 3.6 m
    // across that swings over the pit on every tick, catches the bright doorway behind whoever comes in: a quad on each of
    // its two faces, riding the pendulum's pivot (so it swings with the clock without being told), drawn by
    // ClockTowerLight.shader's _CT_GLINT - the lens's spherical face normal per pixel, the doorway as a rectangular area
    // light by its representative point, GGX + Smith + Schlick with brass's F0 (0.91, 0.78, 0.42). The highlight runs
    // across the lens as it swings, because the face's normal leans out toward its rim. The doorway's radiance is the
    // daylight the door sees (half sky, half sunlit yard: albedo E / pi). Additive over the model's own shading (which has
    // the real sun's highlight already; the doorway is no real light, so nothing is counted twice).
    public sealed partial class RoyalClockTowerLighting
    {
        [Header("Lens glint")]
        public bool lensGlint = true;
        public float glintGain = 4f;
        [Range(.05f, 1f)] public float lensRoughness = .32f;
        public Color brassF0 = new Color(.91f, .78f, .42f);   // linear: polished brass's reflectance at normal incidence

        const float GlintFar = 55f;
        static readonly int AreaColorId = Shader.PropertyToID("_AreaColor");

        Material glintMaterial;
        Mesh glintMesh;
        readonly MeshRenderer[] glints = new MeshRenderer[2];

        string Glint()
        {
            if (!lensGlint || pendulumPivot == null) return "";
            if (lightShader == null) lightShader = Resources.Load<Shader>(ShaderPath);
            if (lightShader == null || !lightShader.isSupported) return "";
            glintMaterial = new Material(lightShader) { name = "Clock tower lens glint" };
            glintMaterial.EnableKeyword("_CT_GLINT");
            glintMaterial.DisableKeyword("_CT_SHAFT");
            glintMaterial.SetFloat("_Cull", (float)CullMode.Off);
            glintMaterial.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            glintMaterial.SetVector("_F0", new Vector4(brassF0.r, brassF0.g, brassF0.b, 1f));
            glintMaterial.SetFloat("_Roughness", lensRoughness);
            float radius = T.BobR, half = T.BobT * .5f;
            glintMaterial.SetFloat("_LensRadius", radius);
            // A biconvex lens of radius r, half thickness s on each face: the face's sphere radius (r^2 + s^2) / 2s.
            glintMaterial.SetFloat("_LensSphere", (radius * radius + half * half) / (2f * half));
            glintMesh = Quad(radius * 1.03f);
            for (int side = 0; side < 2; side++)
            {
                var go = new GameObject("Clock tower lens glint (" + (side == 0 ? "north" : "south") + " face)");
                go.transform.SetParent(pendulumPivot, false);
                // a few centimetres off the lens's face (the model's rim is thinner than its middle)
                go.transform.localPosition = new Vector3(0f, -T.Rod, (side == 0 ? 1f : -1f) * (half + .06f));
                go.transform.localRotation = side == 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                go.AddComponent<MeshFilter>().sharedMesh = glintMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = glintMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.enabled = false;
                glints[side] = r;
            }
            return " · 진자 렌즈 반짝임";
        }

        void GlintTick(float weight, Camera cam)
        {
            if (glintMaterial == null || pendulumPivot == null) return;
            bool on = weight > .002f && cam != null
                      && (pendulumPivot.position - cam.transform.position).sqrMagnitude < GlintFar * GlintFar;
            foreach (var r in glints) if (r != null && r.enabled != on) r.enabled = on;
            if (!on) return;
            // The doorway (its inner face) as the area light, and the daylight it lets in.
            float s = Scale();
            var centre = frame.TransformPoint(new Vector3((B.DoorX0 + B.DoorX1) * .5f, B.DoorH * .5f, B.Z0));
            glintMaterial.SetVector("_AreaCentre", centre);
            glintMaterial.SetVector("_AreaRight", frame.rotation * Vector3.right * ((B.DoorX1 - B.DoorX0) * .5f * s));
            glintMaterial.SetVector("_AreaUp", frame.rotation * Vector3.up * (B.DoorH * .5f * s));
            var sun = SunNow();
            Color sunLight = sun != null ? sun.color.linear * sun.intensity : Color.black;
            float cosSun = sun != null ? Mathf.Max(0f, -sun.transform.forward.y) : 0f;
            var outside = SkyFrom(-(frame.rotation * Vector3.forward)) * .5f + sunLight * (cosSun * yardAlbedo / Mathf.PI) * .5f;
            outside *= glintGain;
            glintMaterial.SetVector(AreaColorId, new Vector4(outside.r, outside.g, outside.b, 1f));
            glintMaterial.SetFloat(IntensityId, weight);
        }

        // A square of half size h in the x-y plane facing +z, uv 0..1.
        static Mesh Quad(float h)
        {
            var m = new Mesh { name = "Clock tower lens glint" };
            m.vertices = new[] { new Vector3(-h, -h, 0f), new Vector3(h, -h, 0f), new Vector3(-h, h, 0f), new Vector3(h, h, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            m.RecalculateBounds();
            return m;
        }

        void DestroyGlint()
        {
            if (glintMaterial != null) Destroy(glintMaterial);
            if (glintMesh != null) Destroy(glintMesh);
        }
    }
}
