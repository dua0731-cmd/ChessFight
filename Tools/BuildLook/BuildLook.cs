// Pictures of a finished build, without showing a window: which build drew what, at the same place of the same course.
// (R1153, 2026-12-25, dy: "한 5일 전이나 10일 전 빌드에서 그래픽 설정 같은 게 달라진 게 있는지 한번 보고 와줄래?")
//
// This is not part of the game. build-look.ps1 compiles it against a COPY of a build, puts the DLL into that copy and starts
// the copy with -batchmode, so nothing appears on the screen and no key reaches it. The copy has another product name, so its
// settings and logs are its own and the player's are never read or written, and no Steam library, so nobody is shown as playing.
//
//   ChessFight.exe -batchmode -look <folder> [-lookCourses Early_1-1,Early_1-2,Early_1-5] [-lookSize 1600x900,2560x1440]
//                [-lookWalk 12] [-lookSets cf.s2.preset=1,cf.s2.shadow=2]
//
// It opens the match scene without a room, takes the round away that the scene builds, lays the asked courses there one after
// another (drafts too, with the corridors a round joins them by), stands the game's own camera where the player's camera would be at a
// tenth, two fifths and seven tenths of each course's way (the spots of GfxShots, the editor's tool, so the pictures lie on top
// of each other) and writes what it sees as .bmp, with everything that decides the picture's quality in notes.txt: what is
// really applied, not what the settings say. -lookWalk adds that many frames of a walk from the second spot (4 m a second at 60
// frames): thin joints that sparkle and edges that crawl show only in a picture that moves.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class CfBuildLook
{
    // Listed last of what runs before the first scene, so after the game has read its settings and set its volume.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Boot()
    {
        string folder = Arg("-look");
        if (folder == null) return;
        AudioListener.volume = 0f;
        Directory.CreateDirectory(folder);
        Application.runInBackground = true;
        var go = new GameObject("Build look");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<CfBuildLookRunner>().Folder = folder;
    }

    public static string Arg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }
}

[DefaultExecutionOrder(32000)]
public sealed class CfBuildLookRunner : MonoBehaviour
{
    public string Folder;
    readonly StringBuilder notes = new StringBuilder();
    int pictures;

    // Without a window it must not be heard either, nor draw as fast as the card can: somebody may be at the PC.
    void Update() => Quiet();
    void LateUpdate() => Quiet();

    static void Quiet()
    {
        if (AudioListener.volume != 0f) AudioListener.volume = 0f;
        if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0;
        if (Application.targetFrameRate != 30) Application.targetFrameRate = 30;
    }

    IEnumerator Start()
    {
        var inner = Go();
        while (true)
        {
            object next;
            try
            {
                if (!inner.MoveNext()) break;
                next = inner.Current;
            }
            catch (Exception e)
            {
                Note("FAIL " + e);
                break;
            }
            yield return next;
        }
        Note("pictures " + pictures);
        Note("done");
        Application.Quit(pictures > 0 ? 0 : 1);
    }

    void Note(string line)
    {
        notes.AppendLine(line);
        File.WriteAllText(Path.Combine(Folder, "notes.txt"), notes.ToString());
        Debug.Log("[BuildLook] " + line);
    }

    IEnumerator Go()
    {
        var sizes = (CfBuildLook.Arg("-lookSize") ?? "2560x1440").Split(',').Select(s => s.Trim().Split('x').Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToArray();
        int walk = int.Parse(CfBuildLook.Arg("-lookWalk") ?? "0", CultureInfo.InvariantCulture);
        var wanted = (CfBuildLook.Arg("-lookCourses") ?? "Early_1-1").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        Note($"{Application.companyName} / {Application.productName} {Application.version}, Unity {Application.unityVersion}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceVersion}, "
             + $"debug build {Debug.isDebugBuild}, first scene {SceneManager.GetActiveScene().name}");
        // Settings a player had picked (the copy's own registry key): read by the game as it starts, so they count from the next start.
        string sets = CfBuildLook.Arg("-lookSets");
        if (sets != null)
        {
            foreach (var pair in sets.Split(','))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0) PlayerPrefs.SetFloat(pair.Substring(0, eq).Trim(), float.Parse(pair.Substring(eq + 1), CultureInfo.InvariantCulture));
            }
            PlayerPrefs.Save();
            Note("settings written for the next start: " + sets);
            pictures = 1;
            yield break;
        }
        yield return null;
        yield return null;

        SceneManager.LoadScene("PawnRush_Round");
        float limit = Time.realtimeSinceStartup + 240f;
        while ((PawnRushRound.Current == null || !PawnRushRound.Current.HasBuilt) && Time.realtimeSinceStartup < limit) yield return null;
        var round = PawnRushRound.Current;
        if (round == null || !round.HasBuilt) { Note("FAIL the match scene built no round"); yield break; }
        Note("scene " + SceneManager.GetActiveScene().name + ", first round " + round.Seed);

        // The scene's own round and the pawn that would play it go; its light, fog and camera stay.
        round.Clear();
        foreach (var script in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (script != null && Array.IndexOf(Players, script.GetType().Name) >= 0) script.enabled = false;
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t != null && t.name.EndsWith(" (Playtest)")) t.gameObject.SetActive(false);
        yield return null;

        // The game's own camera, without the script that flies it after the pawn.
        var cam = Camera.main;
        if (cam == null) { Note("FAIL no main camera"); yield break; }
        foreach (var script in cam.GetComponents<MonoBehaviour>())
            if (!(script is UniversalAdditionalCameraData)) script.enabled = false;
        var data = cam.GetUniversalAdditionalCameraData();
        Note($"main camera as the scene has it: clear {cam.clearFlags}, background {cam.backgroundColor}, HDR {cam.allowHDR}, MSAA allowed {cam.allowMSAA}, fov {cam.fieldOfView}, far {cam.farClipPlane}, "
             + $"post {data.renderPostProcessing}, {data.antialiasing} {data.antialiasingQuality}");
        // As GameLook.Prepare sets every camera that draws to the screen (this one may never have, without a window).
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        var pipe = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        // A camera that draws into a texture takes its MSAA from the texture.
        var targets = sizes.Select(s => new RenderTexture(s[0], s[1], 24, RenderTextureFormat.ARGB32) { antiAliasing = pipe != null ? Mathf.Max(1, pipe.msaaSampleCount) : 1 }).ToArray();
        foreach (var target in targets) target.Create();
        Quality(pipe, targets);

        foreach (string name in wanted)
        {
            var prefab = Find(round.Set, name, out int slot, out bool draft);
            if (prefab == null) { Note($"{name}: not in this build"); continue; }
            var holder = new GameObject("Course being looked at");
            holder.SetActive(false);
            var course = Instantiate(prefab, holder.transform);
            course.name = prefab.name;
            var section = course.GetComponent<PawnRushSection>();
            // Its entry on the scene's origin, as the round puts the first section.
            section.PlaceEntryOn(new Pose(Vector3.zero, Quaternion.identity));
            section.Configure(slot, 1, 6, ObstacleClock.Now);
            holder.SetActive(true);
            var joins = Joins(section, round.Set.SlotCount);
            // Awake and Start dress the section; the code that looks after it looks every two seconds.
            for (float until = Time.realtimeSinceStartup + 8f; Time.realtimeSinceStartup < until;) yield return null;
            Inventory(section, draft);
            foreach (var spot in Spots(section))
            {
                cam.fieldOfView = spot.Fov;
                // The light of the place eases in as the camera comes, and the watches look every two seconds.
                for (float until = Time.realtimeSinceStartup + 5f; Time.realtimeSinceStartup < until;)
                {
                    cam.transform.SetPositionAndRotation(spot.Eye, Quaternion.LookRotation(spot.Target - spot.Eye, Vector3.up));
                    Draw(cam, targets[0]);
                    yield return null;
                }
                Light(spot.Name);
                foreach (var target in targets) Capture(cam, target, spot.Name + "_" + target.width);
                if (!spot.Name.EndsWith("_2")) continue;
                var step = spot.Target - spot.Eye;
                step.y = 0f;
                step = step.normalized * (4f / 60f);
                for (int i = 0; i < walk; i++)
                {
                    cam.transform.position = spot.Eye + step * i;
                    Capture(cam, targets[0], $"{spot.Name}_walk_{i:00}");
                    yield return null;
                }
            }
            Destroy(joins);
            Destroy(holder);
            yield return null;
            yield return null;
        }
        foreach (var target in targets) target.Release();
    }

    // What plays the offline round: its pawn's spawner, the test's keys and records, the finish.
    static readonly string[] Players = { "PlaytestSpawner", "SectionPlaytest", "CrownFinish", "PawnRushFallNotice", "PawnRushRoundMusic" };

    // The course with this in its name, among every slot's prefabs and then its drafts.
    static GameObject Find(PawnRushSectionSet set, string name, out int slot, out bool draft)
    {
        draft = false;
        for (slot = 0; slot < set.SlotCount; slot++)
        {
            if (set[slot] == null) continue;
            foreach (var prefab in set[slot].prefabs ?? new GameObject[0])
                if (prefab != null && prefab.name.Contains(name)) return prefab;
        }
        draft = true;
        for (slot = 0; slot < set.SlotCount; slot++)
        {
            if (set[slot] == null) continue;
            foreach (var prefab in set[slot].drafts ?? new GameObject[0])
                if (prefab != null && prefab.name.Contains(name)) return prefab;
        }
        return null;
    }

    // The corridors a round builds at a course's entry and exit, so no sun or sky comes in at its ends (GfxShots.Joins).
    static GameObject Joins(PawnRushSection section, int slots)
    {
        var holder = new GameObject("Corridors");
        if (section.Slot > 0)
        {
            var entry = section.EntryWorld;
            var at = new Pose(entry.position - entry.rotation * Vector3.forward * SectionCorridor.Length, entry.rotation);
            SectionCorridor.Build(holder.transform, at, StandIn(holder.transform, section.Slot - 1, slots), section, 1);
        }
        if (section.Slot < slots - 1) SectionCorridor.Build(holder.transform, section.ExitWorld, section, StandIn(holder.transform, section.Slot + 1, slots), 2);
        return holder;
    }

    // A corridor asks its neighbours only their slot and kind.
    static PawnRushSection StandIn(Transform holder, int slot, int slots)
    {
        var go = new GameObject("Neighbour in slot " + slot + " (stand-in)");
        go.SetActive(false);
        go.transform.SetParent(holder, false);
        var section = go.AddComponent<PawnRushSection>();
        bool last = slot == slots - 1;
        section.Describe("", "", slot % 2 == 1 && !last ? PawnRushSection.SlotKind.MiniGame : PawnRushSection.SlotKind.Obstacle, Vector3.zero, Vector3.zero, 0f, null);
        section.Configure(slot, 1, 1, double.NaN);
        // The last slot is the war room: its corridor is wider at the far end and has its own kit.
        if (last) go.AddComponent<WarRoomSection>();
        return section;
    }

    // ---------------------------------------------------------------- where the camera stands (GfxShots.Spots)

    sealed class Spot
    {
        public string Name;
        public Vector3 Eye, Target;
        public float Fov = 60f;
    }

    List<Spot> Spots(PawnRushSection section)
    {
        var list = new List<Spot>();
        string name = section.name;
        var path = section.GetComponentInChildren<ProgressPath>(true);
        var route = path != null ? path.World(0) : null;
        if (route == null || route.Count < 2) route = new List<Vector3> { section.EntryWorld.position, section.ExitWorld.position };
        float length = ProgressPath.Length(route);
        Physics.SyncTransforms();
        var at = new[] { .1f, .4f, .72f };
        for (int i = 0; i < at.Length; i++)
        {
            var p = Ground(PointAt(route, at[i] * length));
            var a = PointAt(route, Mathf.Max(0f, at[i] * length - 3f));
            var b = PointAt(route, Mathf.Min(length, at[i] * length + 3f));
            var way = b - a;
            way.y = 0f;
            way = way.sqrMagnitude > 1e-4f ? way.normalized : section.transform.forward;
            var look = Quaternion.LookRotation(way, Vector3.up) * Quaternion.Euler(15f, 0f, 0f);
            var pivot = p + Vector3.up * .6f + Vector3.Cross(Vector3.up, way).normalized * .45f;
            float back = 6f;
            if (Physics.SphereCast(pivot, .2f, -(look * Vector3.forward), out var hit, back, ~0, QueryTriggerInteraction.Ignore))
                back = Mathf.Max(1.5f, hit.distance - .05f);
            var eye = pivot - look * Vector3.forward * back;
            list.Add(new Spot { Name = name + "_" + (i + 1), Eye = eye, Target = eye + look * Vector3.forward * 10f });
        }
        var p0 = PointAt(route, 0f);
        var along = PointAt(route, Mathf.Min(length, 40f)) - p0;
        along.y = 0f;
        along = along.sqrMagnitude > 1e-4f ? along.normalized : section.transform.forward;
        list.Add(new Spot { Name = name + "_0wide", Eye = p0 - along * 10f + Vector3.up * 9f, Target = PointAt(route, Mathf.Min(length, 30f)) + Vector3.up, Fov = 62f });
        foreach (var spot in list)
        {
            var eye = section.transform.InverseTransformPoint(spot.Eye);
            Note($"spot {spot.Name}: eye in the section ({eye.x:0.00}, {eye.y:0.00}, {eye.z:0.00})");
        }
        return list;
    }

    static Vector3 Ground(Vector3 p) =>
        Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : p;

    static Vector3 PointAt(List<Vector3> route, float distance)
    {
        for (int i = 1; i < route.Count; i++)
        {
            float leg = Vector3.Distance(route[i - 1], route[i]);
            if (distance <= leg) return Vector3.Lerp(route[i - 1], route[i], leg > 0f ? distance / leg : 0f);
            distance -= leg;
        }
        return route[route.Count - 1];
    }

    // ---------------------------------------------------------------- what is really applied

    void Quality(UniversalRenderPipelineAsset pipe, RenderTexture[] targets)
    {
        Note($"quality level {QualitySettings.GetQualityLevel()} of {string.Join("/", QualitySettings.names)}, LOD bias {QualitySettings.lodBias}, highest LOD {QualitySettings.maximumLODLevel}, "
             + $"anisotropic {QualitySettings.anisotropicFiltering}, textures cut by {QualitySettings.globalTextureMipmapLimit} mips, streaming {QualitySettings.streamingMipmapsActive}, colour space {QualitySettings.activeColorSpace}");
        if (pipe != null)
        {
            Note($"pipeline {pipe.name}: MSAA {pipe.msaaSampleCount}, render scale {pipe.renderScale}, upscaling {pipe.upscalingFilter}, HDR {pipe.supportsHDR}, shadows {pipe.shadowDistance} m in {pipe.shadowCascadeCount} cascades, "
                 + $"map {pipe.mainLightShadowmapResolution}, soft {pipe.supportsSoftShadows}");
            foreach (var renderer in pipe.rendererDataList)
                if (renderer != null)
                    Note($"renderer {renderer.name}: " + string.Join(", ", renderer.rendererFeatures.Where(f => f != null).Select(f => f.name + (f.isActive ? " on" : " off"))));
        }
        Note("pictures " + string.Join(", ", targets.Select(t => $"{t.width}x{t.height}, samples {t.antiAliasing}")));
        foreach (var id in new[] { "preset", "shadow", "aa", "detail", "renderscale", "ssao", "bloom" })
            if (PlayerPrefs.HasKey("cf.s2." + id)) Note($"saved cf.s2.{id} = {PlayerPrefs.GetFloat("cf.s2." + id)}");
        foreach (var shader in new[] { "Universal Render Pipeline/Lit", "ChessFight/Gfx Lit" })
        {
            var found = Shader.Find(shader);
            Note($"shader {shader}: {(found == null ? "not in this build" : found.isSupported ? "there" : "not supported")}");
        }
    }

    void Light(string spot)
    {
        var sun = RenderSettings.sun;
        if (sun == null) sun = FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional && l.shadows != LightShadows.None);
        var stack = VolumeManager.instance.stack;
        string grade = "none";
        if (stack != null)
        {
            var colour = stack.GetComponent<ColorAdjustments>();
            var tone = stack.GetComponent<Tonemapping>();
            var bloom = stack.GetComponent<Bloom>();
            var vignette = stack.GetComponent<Vignette>();
            var balance = stack.GetComponent<WhiteBalance>();
            grade = $"tone {tone.mode.value}, exposure {colour.postExposure.value:0.00}, contrast {colour.contrast.value:0.0}, saturation {colour.saturation.value:0.0}, temperature {balance.temperature.value:0.0}, "
                + $"bloom {bloom.intensity.value:0.00}, vignette {vignette.intensity.value:0.00}";
        }
        Note($"light at {spot}: sun {(sun == null ? "none" : $"{sun.intensity:0.00} ({sun.color.r:0.00}, {sun.color.g:0.00}, {sun.color.b:0.00}) {sun.transform.eulerAngles}")}, "
             + $"directional lights {FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.type == LightType.Directional && l.enabled)}, sky {(RenderSettings.skybox != null ? RenderSettings.skybox.name : "none")}, "
             + $"ambient {RenderSettings.ambientMode} x{RenderSettings.ambientIntensity:0.00}, fog {RenderSettings.fog} {RenderSettings.fogStartDistance:0}-{RenderSettings.fogEndDistance:0} m; {grade}");
    }

    // How rich a course is: its drawn pieces, triangles, materials by shader, those with a normal map, and its pictures' pixels.
    void Inventory(PawnRushSection section, bool draft)
    {
        long triangles = 0;
        int drawn = 0;
        var materials = new HashSet<Material>();
        foreach (var r in section.GetComponentsInChildren<Renderer>(false))
        {
            if (!r.enabled) continue;
            drawn++;
            foreach (var m in r.sharedMaterials) if (m != null) materials.Add(m);
            var filter = r.GetComponent<MeshFilter>();
            var mesh = filter != null ? filter.sharedMesh : r is SkinnedMeshRenderer skin ? skin.sharedMesh : null;
            if (mesh == null) continue;
            for (int i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
        }
        var textures = new HashSet<Texture>();
        int bumped = 0;
        foreach (var m in materials)
        {
            foreach (int id in m.GetTexturePropertyNameIDs())
            {
                var t = m.GetTexture(id);
                if (t != null) textures.Add(t);
            }
            if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null) bumped++;
        }
        Note($"{section.name}{(draft ? " (a draft in this build)" : "")}: {drawn} renderers, {triangles} triangles, {materials.Count} materials ({bumped} with a normal map), {textures.Count} pictures, {textures.Sum(t => (long)t.width * t.height) / 1e6:0} million pixels; shaders "
             + string.Join(", ", materials.GroupBy(m => m.shader.name).OrderByDescending(g => g.Count()).Take(8).Select(g => g.Key + " " + g.Count())));
    }

    // ---------------------------------------------------------------- the picture

    static void Draw(Camera cam, RenderTexture target)
    {
        var request = new RenderPipeline.StandardRequest { destination = target };
        if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
    }

    void Capture(Camera cam, RenderTexture target, string name)
    {
        Draw(cam, target);
        var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        var active = RenderTexture.active;
        RenderTexture.active = target;
        picture.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
        picture.Apply();
        RenderTexture.active = active;
        Bitmap(Path.Combine(Folder, name + ".bmp"), picture.GetRawTextureData(), target.width, target.height);
        Destroy(picture);
        pictures++;
    }

    // A plain 24 bit bitmap: the build may have been made without Unity's picture writers.
    static void Bitmap(string file, byte[] rgb, int w, int h)
    {
        int row = (w * 3 + 3) & ~3;
        var bytes = new byte[54 + row * h];
        void Put(int at, int value) { for (int i = 0; i < 4; i++) bytes[at + i] = (byte)(value >> (8 * i)); }
        bytes[0] = (byte)'B';
        bytes[1] = (byte)'M';
        Put(2, bytes.Length);
        Put(10, 54);
        Put(14, 40);
        Put(18, w);
        Put(22, h);
        bytes[26] = 1;
        bytes[28] = 24;
        Put(34, row * h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int from = (y * w + x) * 3, to = 54 + y * row + x * 3;
                bytes[to] = rgb[from + 2];
                bytes[to + 1] = rgb[from + 1];
                bytes[to + 2] = rgb[from];
            }
        File.WriteAllBytes(file, bytes);
    }
}
