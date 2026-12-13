using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // G9 ⑤ (pg-floor 2026-12-13): the lit eyes' beams and the lit stretch of the stair.
    // v2 (12-13, the user with the stair's picture: "이런 예고 그래픽 좋게만들고 ..."): the builder's beams are 6 cm boxes,
    // flat red bars. Their renderers are hidden (forceRenderingOff: the objects, their timing and EyeHoles untouched) and
    // each beam is drawn as a shaft of light instead: one quad from the eye hole to the beam's end that turns about its own
    // axis to face the camera, narrow at the eye and wide at the far end, its texture bright in the middle and soft at the
    // edges and fading toward the end, with a slight shimmer. It follows the same clock (PortraitGalleryTimes.Eye):
    //   - warning (0.8 s): it grows out of the eye, faint, filling up as the warning runs out;
    //   - lit (2 s): full and clear, a short flare at the start;
    //   - then a quick fade (0.15 s) - the judging stopped with the beams (EyeHoles), this is the picture only.
    // The lit stretch on the treads keeps the builder's slab (shown by EyeHoles while lit) with a soft-edged texture,
    // until the common warning decal (PortraitGalleryWarnLook, pg-shell) takes it over. No colliders, no shadows, one
    // shared material (colour per beam through a property block), ten quads - the 25 fps rule.
    public sealed partial class PortraitGalleryLighting
    {
        [Header("Eye beams (G9 ⑤)")]
        public Color beamColor = new Color(1f, .2f, .1f) * 3f;
        public Color poolColor = new Color(1f, .12f, .06f) * .8f;   // the ladder's upright plate
        public Color beamPoolColor = new Color(1f, .16f, .07f);     // the stair's pools (the common decal; LDR)
        public float beamWidthAtEye = .14f, beamWidthAtEnd = .9f;
        [Range(0f, 1f)] public float beamWarnLevel = .5f;   // how bright the warning gets at its end (1 = lit)

        Material beamMaterial, poolMaterial;
        Texture2D beamTexture, poolTexture;
        Mesh beamMesh;

        struct Shaft
        {
            public Transform t;
            public Renderer r;
            public Vector3 axis;   // world, eye -> end
            public float length;
            public int eye;
        }

        readonly List<Shaft> shafts = new List<Shaft>();
        readonly List<(PortraitGalleryWarnLook.FloorPool floor, int eye)> beamPools = new List<(PortraitGalleryWarnLook.FloorPool, int)>();

        string Beams()
        {
            beamTexture = ShaftTexture(32, 64);
            poolTexture = SoftRect(64);
            beamMaterial = LitMaterials.NewAdditiveParticles(beamTexture, Color.white);
            poolMaterial = LitMaterials.NewAdditiveParticles(poolTexture, poolColor);
            if (beamMaterial == null || poolMaterial == null) return "";
            beamMaterial.name = "Gallery eye beam (G9)";
            poolMaterial.name = "Gallery lit stretch (G9)";
            beamMesh = ShaftMesh(beamWidthAtEye, beamWidthAtEnd);
            var holes = new List<Vector3>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "PG eye hole") holes.Add(t.position);
            int pools = 0;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "PG lit stretch")
                {
                    if (PoolDecal(r)) { pools++; continue; }
                    r.sharedMaterial = poolMaterial;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    pools++;
                }
                else if (r.name == "PG eye beam") AddShaft(r, holes);
            }
            if (shafts.Count > 0) RenderPipelineManager.beginCameraRendering += FaceShafts;
            return shafts.Count > 0 ? " · 빛줄기 " + shafts.Count + "개(빛기둥) · 바닥 빛 " + pools + "곳" : "";
        }

        // The lit stretch on the stair treads (a sloped slab): hidden, and drawn instead by the common warning decal
        // (PortraitGalleryWarnLook.Pool, pg-shell: the colour in its texture, no pulse) laid on the steps under it. The ladder's (an upright plate) keeps
        // its slab. Off when the common look is switched off (its before / after pictures).
        bool PoolDecal(Renderer slab)
        {
            if (!PortraitGalleryWarnLook.Enabled) return false;
            var t = slab.transform;
            if (Vector3.Dot(t.up, Vector3.up) < .7f) return false;
            var group = t.parent != null ? t.parent.name : "";
            if (!group.StartsWith("PG eye beams ") || !int.TryParse(group.Substring(13), out int n)) return false;
            var size = new Vector2(t.lossyScale.x, t.lossyScale.z * Mathf.Abs(Vector3.Dot(t.forward, Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized)));
            var f = PortraitGalleryWarnLook.Pool(rig, slab.bounds.center, size, t.forward, beamPoolColor, false, "Eye beam pool " + n);
            if (f == null) return false;
            slab.forceRenderingOff = true;
            beamPools.Add((f, n - 1));
            return true;
        }

        // The builder's box: centre, its length along its forward. Its eye end is the one nearer an eye hole.
        void AddShaft(Renderer box, List<Vector3> holes)
        {
            box.forceRenderingOff = true;
            var bt = box.transform;
            float len = bt.lossyScale.z;
            Vector3 a = bt.position - bt.forward * len * .5f, b = bt.position + bt.forward * len * .5f;
            float da = float.MaxValue, db = float.MaxValue;
            foreach (var h in holes) { da = Mathf.Min(da, (h - a).sqrMagnitude); db = Mathf.Min(db, (h - b).sqrMagnitude); }
            if (db < da) { var s = a; a = b; b = s; }
            int eye = 0;
            var group = bt.parent != null ? bt.parent.name : "";
            if (group.StartsWith("PG eye beams ") && int.TryParse(group.Substring(13), out int n)) eye = n - 1;
            var go = new GameObject("Eye beam shaft " + (eye + 1));
            go.transform.SetParent(rig, false);
            go.transform.position = a;
            go.AddComponent<MeshFilter>().sharedMesh = beamMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = new Material(beamMaterial) { name = "Gallery eye beam (G9) " + (shafts.Count + 1) };   // its own colour
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            shafts.Add(new Shaft { t = go.transform, r = r, axis = (b - a).normalized, length = (b - a).magnitude, eye = eye });
        }

        // Every frame: how far out and how bright, from the clock (FaceShafts turns them to each camera as it draws).
        void BeamShafts(float weight)
        {
            if (shafts.Count == 0) return;
            double now = ObstacleClock.Now;
            float time = Time.time;
            foreach (var s in shafts)
            {
                if (s.t == null) continue;
                float level = BeamLevel(s.eye, now, weight, out float reach);
                bool on = level > .005f;
                if (s.r.enabled != on) s.r.enabled = on;
                if (!on) continue;
                s.t.localScale = new Vector3(1f, 1f, s.length * reach);
                float shimmer = 1f + .07f * Mathf.Sin(time * 6.3f + s.eye * 1.7f) + .04f * Mathf.Sin(time * 15.1f + s.eye);
                s.r.sharedMaterial.color = beamColor * (level * shimmer * weight);
            }
            // the pools: lit only while the beams are (the warning's patch on the stair is Dressing.FxG12's), steady
            foreach (var (floor, eye) in beamPools)
            {
                float u = eye < PortraitGalleryTimes.EyeAt.Length && weight > .001f
                    ? (float)PortraitGalleryTimes.Mod(now - PortraitGalleryTimes.EyeAt[eye], PortraitGalleryTimes.EyeCycle) : -1f;
                const float W = PortraitGalleryTimes.EyeWarn, L = PortraitGalleryTimes.EyeLit, Fade = .15f;
                float k = u < W ? 0f : u < W + L ? Mathf.Clamp01((u - W) / .1f) : u < W + L + Fade ? 1f - (u - W - L) / Fade : 0f;
                PortraitGalleryWarnLook.Set(floor, k * weight);
            }
        }

        // 0 off .. the warning (growing out, reach 0.15 - 1) .. 1 lit (a flare at its start) .. a quick fade.
        float BeamLevel(int eye, double now, float weight, out float reach)
        {
            float level = 0f;
            reach = 1f;
            {
                if (weight > .001f && eye < PortraitGalleryTimes.EyeAt.Length)
                {
                    float u = (float)PortraitGalleryTimes.Mod(now - PortraitGalleryTimes.EyeAt[eye], PortraitGalleryTimes.EyeCycle);
                    const float W = PortraitGalleryTimes.EyeWarn, L = PortraitGalleryTimes.EyeLit, Fade = .15f;
                    if (u < W)
                    {
                        float k = u / W;
                        reach = Mathf.Lerp(.15f, 1f, Ease(k));
                        level = beamWarnLevel * k * k;
                    }
                    else if (u < W + L)
                    {
                        float k = u - W;
                        level = 1f + .35f * Mathf.Exp(-k * 9f);   // the flare as it lights
                    }
                    else if (u < W + L + Fade) level = 1f - (u - W - L) / Fade;
                }
            }
            return level;
        }

        // Before each camera draws (the player's, a picture tool's, the scene view's): every lit shaft turned about its
        // own axis so its face looks at that camera - a flat quad that always reads as a round shaft of light.
        void FaceShafts(ScriptableRenderContext context, Camera cam)
        {
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            foreach (var s in shafts)
            {
                if (s.t == null || !s.r.enabled) continue;
                Vector3 side = Vector3.ProjectOnPlane(eye - s.t.position, s.axis);
                if (side.sqrMagnitude < 1e-6f) side = Vector3.ProjectOnPlane(Vector3.up, s.axis);
                s.t.rotation = Quaternion.LookRotation(s.axis, side.normalized);
            }
        }

        static float Ease(float k) => k * k * (3f - 2f * k);

        // A unit-long quad along +z in the x-z plane (its face +y): wAt0 wide at the eye, wAt1 at the end; u across, v along.
        static Mesh ShaftMesh(float wAt0, float wAt1)
        {
            var m = new Mesh { name = "Eye beam shaft" };
            m.vertices = new[]
            {
                new Vector3(-wAt0 * .5f, 0f, 0f), new Vector3(wAt0 * .5f, 0f, 0f),
                new Vector3(-wAt1 * .5f, 0f, 1f), new Vector3(wAt1 * .5f, 0f, 1f),
            };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3, 0, 1, 2, 1, 3, 2 };   // both faces
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };   // the particle shader multiplies by them
            m.bounds = new Bounds(new Vector3(0f, 0f, .5f), new Vector3(wAt1, wAt1, 1.2f));
            return m;
        }

        // Across (u): a bright core falling off softly to nothing at the edges. Along (v): bright at the eye, fading out
        // toward the end. Linear and white with the shape in alpha only: the additive blend weighs by alpha once (an sRGB
        // texture with rgb = alpha came out as a^3.2 - the first try drew almost nothing past the eye).
        static Texture2D ShaftTexture(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { name = "Eye beam shaft", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + .5f) / h;
                float along = Mathf.Pow(1f - v, .9f) * Mathf.SmoothStep(0f, 1f, v * 12f);   // soft start at the hole too
                for (int x = 0; x < w; x++)
                {
                    float d = Mathf.Abs((x + .5f) / w * 2f - 1f);
                    float across = Mathf.Exp(-d * d * 5f) * .7f + Mathf.Exp(-d * d * 30f) * .5f;   // glow + core
                    across *= 1f - Mathf.SmoothStep(.85f, 1f, d);
                    float a = Mathf.Clamp01(across * along);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        // A square fading softly to nothing over its outer third (the lit stretch's top face).
        static Texture2D SoftRect(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { name = "Eye beam pool", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs((x + .5f) / n * 2f - 1f), dy = Mathf.Abs((y + .5f) / n * 2f - 1f);
                    float a = (1f - Mathf.SmoothStep(.4f, 1f, dx)) * (1f - Mathf.SmoothStep(.4f, 1f, dy));
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        void DestroyBeams()
        {
            RenderPipelineManager.beginCameraRendering -= FaceShafts;
            if (beamMaterial != null) Destroy(beamMaterial);
            if (poolMaterial != null) Destroy(poolMaterial);
            if (beamTexture != null) Destroy(beamTexture);
            if (poolTexture != null) Destroy(poolTexture);
            if (beamMesh != null) Destroy(beamMesh);
            foreach (var s in shafts) if (s.r != null && s.r.sharedMaterial != null) Destroy(s.r.sharedMaterial);
        }
    }
}
