using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // G9 (pg-floor, 2026-12-13; the user: "조명 하니까 프레임이 확 줄었어 이 pc로 프레임 25이상은 나와야 해"): how heavy
    // the royal portrait gallery is with its models and its light, the observatory's way (RoyalObservatoryPerf). Called by
    // PortraitGalleryPlayShots with -pgPerf, after its pictures, in the same Play Mode batch on the project copy.
    //   - totals under the section: renderers, triangles, shadow casters and their triangles, lights; the heaviest groups;
    //   - for a few views at a player's height: how long one 1920x1080 frame takes with the shots camera (post-processing on
    //     with -pgLit), until the GPU is done, four ways taken in turns - as it is; the small far parts drawn too (no
    //     PortraitGalleryDressing.Culls); and the models casting their own shadows too (the way before G9's fixes); as it is
    //     without the sun's shadow - so each one's cost shows.
    // With the far LOD (PortraitGalleryDressing.Lod, pg-air 12-13) a part's whole and its half are both renderers: the totals
    // count them apart (LOD0 - the most detailed, as before; LOD1 - the halves), and each view counts what is drawn there -
    // in view, and for a part in a LOD group the level its size on screen picks at the quality's LOD bias (or none when
    // culled) - as Unity picks it.
    // The Editor's batch mode is not a player: the times compare settings and views; they are not a frame rate.
    public static class PortraitGalleryPerf
    {
        struct View { public string name; public Vector3 eye, target; public float fov; }

        static readonly View[] Views =
        {
            new View { name = "foyer, looking in", eye = new Vector3(0f, 1.6f, 2f), target = new Vector3(0f, 3f, 40f), fov = 60f },
            new View { name = "workshop, down the hall", eye = new Vector3(0f, 1.6f, 12f), target = new Vector3(0f, 4f, 80f), fov = 60f },
            new View { name = "keepers (z 50)", eye = new Vector3(2f, 1.6f, 46f), target = new Vector3(8f, 3f, 70f), fov = 60f },
            new View { name = "mid hall (z 90)", eye = new Vector3(0f, 1.6f, 86f), target = new Vector3(0f, 6f, 140f), fov = 60f },
            new View { name = "north end (z 140)", eye = new Vector3(0f, 1.6f, 136f), target = new Vector3(0f, 6f, 160f), fov = 60f },
        };

        public static void Measure(Transform section, Camera camera, string folder)
        {
            var text = new StringBuilder("Royal portrait gallery - what is drawn and how long a frame takes (G9). Editor batch mode on the copy, not a player.\n");
            text.Append("GPU: ").Append(SystemInfo.graphicsDeviceName).Append(", quality level '").Append(QualitySettings.names[QualitySettings.GetQualityLevel()])
                .Append("', shadow distance ").Append(QualitySettings.shadowDistance.ToString("0", CultureInfo.InvariantCulture)).Append(" m\n\n");
            // (forceRenderingOff: a still model stood in for by a rigged one, or a hidden builder piece - neither drawn nor casting)
            var renderers = section.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy).ToList();
            // the renderers a LOD group draws only from afar (levels past the first); a one-level group (Cull) is not one
            var groupOf = new Dictionary<Renderer, (LODGroup group, int level)>();
            foreach (var g in section.GetComponentsInChildren<LODGroup>(false))
            {
                var lods = g.GetLODs();
                for (int i = 0; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers) if (r != null) groupOf[r] = (g, i);
            }
            bool far(Renderer r) => groupOf.TryGetValue(r, out var gl) && gl.level > 0;
            long tris = 0, shadowTris = 0, lod1 = 0;
            int casters = 0;
            var byGroup = new Dictionary<string, (long tris, long shadow)>();
            foreach (var r in renderers)
            {
                long t = Triangles(r);
                if (far(r)) { lod1 += t; continue; }
                bool cast = r.shadowCastingMode != ShadowCastingMode.Off;
                tris += t;
                if (cast) { casters++; shadowTris += t; }
                string g = Group(r.transform);
                byGroup.TryGetValue(g, out var v);
                byGroup[g] = (v.tris + t, v.shadow + (cast ? t : 0));
            }
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.activeInHierarchy).ToList();
            int farCount = renderers.Count(far);
            text.Append($"Under the section: {renderers.Count - farCount} renderers, {tris:N0} triangles at their most detailed (LOD0); {casters} cast shadows ({shadowTris:N0} triangles).\n")
                .Append($"Far halves (LOD1, PortraitGalleryDressing.Lod): {farCount} renderers, {lod1:N0} triangles; drawn instead of their LOD0 from afar.\n")
                .Append($"Lights in the scene: {lights.Count} ({lights.Count(l => l.shadows != LightShadows.None)} casting shadows).\n\n")
                .Append("Heaviest groups (triangles, of them casting shadows):\n");
            foreach (var kv in byGroup.OrderByDescending(kv => kv.Value.tris).Take(25))
                text.Append($"  {kv.Key,-48} {kv.Value.tris,11:N0} {kv.Value.shadow,11:N0}\n");

            var sun = RenderSettings.sun;
            var shadows0 = sun != null ? sun.shadows : LightShadows.None;
            var light = section.GetComponentInChildren<PortraitGalleryLighting>(true);
            var target0 = camera.targetTexture;
            var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { name = "Gallery perf 1080p" };
            var sync = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            camera.targetTexture = target;
            // Four ways, taken in turns (6 rounds of 4 frames each) so the integrated GPU's clock drifting does not favour one.
            var dressing = section.GetComponentInChildren<PortraitGalleryDressing>(true);
            // (G9 ⑧) the third way was the models casting their own shadows (the way before the grey-box shadows); now it is the
            // reflection probes off (QualitySettings.realtimeReflectionProbes, which PortraitGalleryLighting turns on in the gallery).
            bool probes0 = QualitySettings.realtimeReflectionProbes;
            string[] ways = { "as it is", "small far drawn", "no reflection probes", "as it is, no sun shadow" };
            text.Append("\nViews (1920x1080; ms per frame until the GPU is done, median of 24 taken in turns):\n");
            text.Append($"  {"view",-28} {"in view",8} {"drawn tris",11}");
            foreach (var w in ways) text.Append($" {w,22}");
            text.Append('\n');
            var csv = new StringBuilder("view,renderers_in_view,triangles_in_view," + string.Join(",", ways.Select(w => w.Replace(' ', '_').Replace(",", "").Replace("'", ""))) + "\n");
            foreach (var v in Views)
            {
                var eye = section.TransformPoint(v.eye);
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(section.TransformPoint(v.target) - eye, Vector3.up));
                camera.fieldOfView = v.fov;
                camera.aspect = 16f / 9f;
                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                int inView = 0;
                long trisInView = 0;
                var picked = new Dictionary<LODGroup, int>();
                foreach (var r in renderers)
                {
                    if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                    if (groupOf.TryGetValue(r, out var gl))
                    {
                        if (!picked.TryGetValue(gl.group, out int level)) picked[gl.group] = level = Level(gl.group, camera);
                        if (level != gl.level) continue;
                    }
                    inView++;
                    trisInView += Triangles(r);
                }
                var samples = new List<double>[ways.Length];
                for (int k = 0; k < ways.Length; k++) samples[k] = new List<double>();
                for (int round = -1; round < 6; round++)
                    for (int k = 0; k < ways.Length; k++)
                    {
                        QualitySettings.realtimeReflectionProbes = k == 2 ? false : probes0;
                        if (dressing != null) foreach (var g in dressing.Culls) g.enabled = k == 0 || k == 3;
                        if (sun != null) sun.shadows = k == 3 ? LightShadows.None : shadows0;
                        for (int i = 0; i < 2; i++) { Render(camera, target); Wait(target, sync); }
                        for (int i = 0; i < 4; i++)
                        {
                            long t0 = Stopwatch.GetTimestamp();
                            Render(camera, target);
                            Wait(target, sync);
                            if (round >= 0) samples[k].Add((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency);
                        }
                    }
                text.Append($"  {v.name,-28} {inView,8} {trisInView,11:N0}");
                csv.Append('"').Append(v.name).Append("\",").Append(inView).Append(',').Append(trisInView);
                foreach (var list in samples)
                {
                    list.Sort();
                    double m = list[list.Count / 2];
                    text.Append($" {m,22:0.0}");
                    csv.Append(',').Append(m.ToString("0.##", CultureInfo.InvariantCulture));
                }
                text.Append('\n');
                csv.Append('\n');
            }
            if (light != null) light.Shadows(light.greyShadows);
            if (dressing != null) foreach (var g in dressing.Culls) g.enabled = true;
            if (sun != null) sun.shadows = shadows0;
            QualitySettings.realtimeReflectionProbes = probes0;
            camera.targetTexture = target0;
            Object.Destroy(target);
            Object.Destroy(sync);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "perf.txt"), text.ToString());
            File.WriteAllText(Path.Combine(folder, "perf_views.csv"), csv.ToString());
        }

        // The level a LOD group draws for this camera (LODs.Length: none, culled), as Unity picks it: its world size over the
        // view's height at its distance, times the quality's LOD bias, against each level's transition height.
        static int Level(LODGroup group, Camera camera)
        {
            var t = group.transform;
            var scale = t.lossyScale;
            float size = group.size * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            float distance = Vector3.Distance(camera.transform.position, t.TransformPoint(group.localReferencePoint));
            float height = size / (2f * Mathf.Max(distance, 1e-4f) * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad)) * QualitySettings.lodBias;
            var lods = group.GetLODs();
            for (int i = 0; i < lods.Length; i++) if (height >= lods[i].screenRelativeTransitionHeight) return i;
            return lods.Length;
        }

        static void Render(Camera camera, RenderTexture target)
        {
            var request = new RenderPipeline.StandardRequest { destination = target };
            if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(camera, request))
                RenderPipeline.SubmitRenderRequest(camera, request);
            else camera.Render();
        }

        static void Wait(RenderTexture rt, Texture2D sync)
        {
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            sync.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
            RenderTexture.active = was;
        }

        static long Triangles(Renderer r)
        {
            var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
            if (mesh == null) return 0;
            long n = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
                if (mesh.GetTopology(i) == MeshTopology.Triangles) n += mesh.GetIndexCount(i) / 3;
            return n;
        }

        // A hung model's name ("pg_g8_salon (model)") or the builder's piece the renderer is under.
        static string Group(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
                if (p.name.EndsWith(" (model)", System.StringComparison.Ordinal)) return p.name;
            return "grey box: " + (t.parent != null ? t.parent.name : t.name);
        }
    }
}
