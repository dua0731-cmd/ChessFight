using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1211: how high what is drawn stands over the floor that is walked on. The skills' marks are laid on the collider under
    // them; a carpet, an inlay or a rug drawn over it with no collider of its own hides them. Play in an empty scene, each
    // section placed in turn (its dressing builds itself on Start). From above, in slabs of Slab metres, every Pixel metres:
    // the world height of what is drawn and which renderer it is (SkillFloorScan.shader), against the collider under it.
    // Results: Logs/SkillFloors/<id>.txt (square metres per height, the renderers that make them) and floors.txt. Then a mark
    // is laid on the covered places and looked at (SkillFloorTry: marks_maps.txt, try_<id>.jpg).
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.SkillFloorScan.RunBatch [-sfMaps a,b] [-sfMore]
    // The dressings keep much of what they make: 21 sections in one go took 13.5 GB and all but the last of the PC's memory
    // (2026-12-27). So what is unused goes after each section, and past MostMemory the run ends with a line "LEFT <ids>":
    // Tools/Run-SkillFloors.ps1 goes on with those in a new Unity (-sfMore: written after what is there).
    [InitializeOnLoad]
    public static class SkillFloorScan
    {
        const string ActiveKey = "ChessFight.SkillFloors.Play", ExitKey = "ChessFight.SkillFloors.Exit", MapsKey = "ChessFight.SkillFloors.Maps",
                     FailKey = "ChessFight.SkillFloors.Fail";
        const string Folder = "Logs/SkillFloors";
        const float Slab = .5f, Pixel = .1f, Most = .45f;
        const long MostMemory = 3L << 30;
        static readonly float[] Edges = { .005f, .01f, .02f, .03f, .05f, .08f, .12f, .2f, .3f, Most };

        static readonly List<string> todo = new List<string>();
        static GameObject placed;
        static Material shader;
        static int map, failed;
        static double waitUntil;
        static AsyncOperation unload;

        static SkillFloorScan()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Finish;
        }

        static string F(float v, string f = "0.###") => v.ToString(f, CultureInfo.InvariantCulture);

        static void Log(string value)
        {
            File.AppendAllText(Path.Combine(Folder, "floors.txt"), value + "\n");
            Debug.Log("[SkillFloors] " + value);
        }

        public static void RunBatch()
        {
            string maps = "";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-sfMaps") maps = args[i + 1];
            bool more = Array.IndexOf(args, "-sfMore") >= 0;
            Directory.CreateDirectory(Folder);
            if (!more) File.Delete(Path.Combine(Folder, "marks_maps.txt"));
            if (!more) File.WriteAllText(Path.Combine(Folder, "floors.txt"), "What is drawn over the walked floor, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                + "\nsquare metres by height over the collider (cm): " + string.Join(" | ", Enumerable.Range(0, Edges.Length - 1).Select(i => F(Edges[i] * 100f) + "-" + F(Edges[i + 1] * 100f))) + "\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetString(MapsKey, maps);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(FailKey, 1);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                todo.Clear();
                var pick = SessionState.GetString(MapsKey, "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var path in Directory.GetFiles("Assets/Prefabs/PawnRushSections", "*.prefab").OrderBy(p => p, StringComparer.Ordinal))
                {
                    string id = Path.GetFileNameWithoutExtension(path);
                    if (pick.Length == 0 || Array.Exists(pick, x => id.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)) todo.Add(id);
                }
                map = 0; failed = 0; placed = null;
                shader = new Material(Shader.Find("Hidden/ChessFight/SkillFloorScan"));
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (unload != null)
                {
                    if (!unload.isDone) return;
                    unload = null;
                    GC.Collect();
                    long held = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() + UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver();
                    Debug.Log($"[SkillFloors] {held >> 20} MB held after {map} of {todo.Count}");
                    if (map < todo.Count && held > MostMemory)
                    {
                        Log("LEFT " + string.Join(",", todo.Skip(map)));
                        Stop();
                        return;
                    }
                }
                if (map >= todo.Count) { Stop(); return; }
                if (placed == null)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/PawnRushSections/" + todo[map] + ".prefab");
                    placed = Object.Instantiate(prefab);
                    waitUntil = Time.timeAsDouble + 2.5;
                    return;
                }
                if (Time.timeAsDouble < waitUntil) return;
                Look();
            }
            catch (Exception e)
            {
                failed++;
                Log("FAIL  " + (map < todo.Count ? todo[map] : "") + " " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
            }
            Object.DestroyImmediate(placed);
            placed = null;
            map++;
            unload = Resources.UnloadUnusedAssets();
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(FailKey, failed > 0 ? 1 : 0);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(FailKey, 1));
        }

        sealed class Who { public string name; public readonly float[] area = new float[Edges.Length]; public float all; public Bounds box; public bool any; }

        static readonly RaycastHit[] hits = new RaycastHit[32];

        static bool FloorIn(Vector3 from, float down, out float y)
        {
            y = 0f;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, down, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].normal.y < .6f || hits[i].distance >= best) continue;
                var rb = hits[i].collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                best = hits[i].distance;
                y = hits[i].point.y;
            }
            return best < float.MaxValue;
        }

        static void Look()
        {
            Physics.SyncTransforms();
            var drawn = new List<Renderer>();
            var far = new HashSet<Renderer>();
            foreach (var group in placed.GetComponentsInChildren<LODGroup>())
            {
                var lods = group.GetLODs();
                for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r != null) far.Add(r);
                if (lods.Length > 0) foreach (var r in lods[0].renderers) if (r != null) far.Remove(r);
            }
            SkillFloorTry.Clear();
            var solids = new Bounds();
            bool any = false;
            foreach (var c in placed.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || !c.enabled) continue;
                if (!any) { solids = c.bounds; any = true; } else solids.Encapsulate(c.bounds);
            }
            foreach (var r in placed.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (!r.enabled || r.forceRenderingOff || far.Contains(r) || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly || r.GetComponent<TextMesh>() != null) continue;
                drawn.Add(r);
            }
            // Walls, roofs and grounds far out: no more than 160 m either way of the section's own frame.
            Vector3 lo = Vector3.Max(solids.min, placed.transform.position + new Vector3(-60f, -12f, -120f)), hi = Vector3.Min(solids.max, placed.transform.position + new Vector3(60f, 45f, 260f));
            int w = Mathf.CeilToInt((hi.x - lo.x) / Pixel), h = Mathf.CeilToInt((hi.z - lo.z) / Pixel);
            var who = new Dictionary<string, Who>();
            var total = new float[Edges.Length];
            float floors = 0f, cell = Pixel * Pixel;
            var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var picture = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true);
            for (float bottom = lo.y - .05f; bottom < hi.y; bottom += Slab)
            {
                // floors lying in [bottom, bottom + Slab): what is drawn up to Most over them
                float top = bottom + Slab + Most;
                var eye = new Vector3((lo.x + hi.x) * .5f, top, (lo.z + hi.z) * .5f);
                var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(eye, Quaternion.LookRotation(Vector3.down, Vector3.forward), Vector3.one).inverse;
                var projection = Matrix4x4.Ortho(-w * Pixel * .5f, w * Pixel * .5f, -h * Pixel * .5f, h * Pixel * .5f, 0f, Slab + Most + .1f);
                var cmd = new CommandBuffer();
                cmd.SetRenderTarget(target);
                cmd.ClearRenderTarget(true, true, Color.clear);
                cmd.SetViewProjectionMatrices(view, projection);
                int shown = 0;
                for (int i = 0; i < drawn.Count; i++)
                {
                    var r = drawn[i];
                    if (r == null || r.bounds.max.y < bottom - .1f || r.bounds.min.y > top) continue;
                    var materials = r.sharedMaterials;
                    for (int m = 0; m < materials.Length; m++)
                    {
                        if (materials[m] == null || materials[m].renderQueue > 2500) continue;
                        cmd.SetGlobalFloat("_ScanId", i + 1);
                        cmd.DrawRenderer(r, shader, m, 0);
                        shown++;
                    }
                }
                if (shown == 0) { cmd.Release(); continue; }
                Graphics.ExecuteCommandBuffer(cmd);
                cmd.Release();
                var was = RenderTexture.active;
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = was;
                var px = picture.GetRawTextureData<Vector4>();
                for (int k = 0; k < px.Length; k++)
                {
                    var p = px[k];
                    if (p.w < .5f || p.y < bottom) continue;
                    if (!FloorIn(new Vector3(p.x, top, p.z), Slab + Most, out float y) || y < bottom || y >= bottom + Slab) continue;
                    // a floor somebody can stand on: nothing solid from knee to head
                    if (Physics.CheckCapsule(new Vector3(p.x, y + .75f, p.z), new Vector3(p.x, y + 1.1f, p.z), .15f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    floors += cell;
                    float over = p.y - y;
                    if (over < Edges[0] || over > Most) continue;
                    int bin = 0;
                    while (bin < Edges.Length - 2 && over >= Edges[bin + 1]) bin++;
                    total[bin] += cell;
                    var rr = drawn[Mathf.RoundToInt(p.w) - 1];
                    string name = rr.name + " [" + string.Join(",", rr.sharedMaterials.Where(m => m != null).Select(m => m.name).Take(3)) + "]";
                    if (!who.TryGetValue(name, out var one)) who[name] = one = new Who { name = name };
                    one.area[bin] += cell;
                    one.all += cell;
                    SkillFloorTry.Note(new Vector3(p.x, y, p.z), over, rr.name);
                    Vector3 at = placed.transform.InverseTransformPoint(new Vector3(p.x, p.y, p.z));
                    if (!one.any) { one.box = new Bounds(at, Vector3.zero); one.any = true; } else one.box.Encapsulate(at);
                }
            }
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(picture);
            string Row(float[] a) => string.Join(" | ", a.Take(Edges.Length - 1).Select(v => v < .05f ? "." : F(v, "0.0")));
            var text = new StringBuilder();
            text.Append(todo[map]).Append("  floor ").Append(F(floors, "0")).Append(" m2 : ").Append(Row(total));
            Log(text.ToString());
            text.Append('\n');
            foreach (var one in who.Values.OrderByDescending(x => x.all).Where(x => x.all > .3f).Take(70))
                text.Append(F(one.all, "0.0")).Append(" m2  ").Append(one.name).Append("  : ").Append(Row(one.area))
                    .Append("  at ").Append(F(one.box.min.x, "0.#")).Append(',').Append(F(one.box.min.y, "0.##")).Append(',').Append(F(one.box.min.z, "0.#"))
                    .Append(" .. ").Append(F(one.box.max.x, "0.#")).Append(',').Append(F(one.box.max.y, "0.##")).Append(',').Append(F(one.box.max.z, "0.#")).Append('\n');
            File.WriteAllText(Path.Combine(Folder, todo[map] + ".txt"), text.ToString());
            string tried = SkillFloorTry.Run(todo[map], Folder);
            File.AppendAllText(Path.Combine(Folder, "marks_maps.txt"), tried + "\n");
            Debug.Log("[SkillFloors] " + tried);
        }
    }
}
