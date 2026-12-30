using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // Bakes the lines WayDecalRoute's chevrons flow along (2026-12-22), for the maps without a *WayDecals of their own.
    // Play in an empty scene, each section placed in turn and looked at Moments times, two of them with another seed. Along
    // its ProgressPath, every Step m:
    //  - the height of what is drawn there (WayLineHeight, from above: the model's treads, not the collider's ramp), in the
    //    middle and under the chevron's two arms; a collider under it; room for a body over it.
    //  - kept where that floor is the same at nearly every moment and level across. A device passing over it does not matter;
    //    a floor that moves, opens or is missing does.
    // What is left is cut into lines, smoothed over a chevron's length (a stair becomes the slope through its treads) and
    // thinned to its corners. Results: Logs/WayDecals/lines/<id>.txt, to be put into Assets/Resources/WayDecals after a look.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.WayLineBake.RunBatch [-wdMaps ...]
    [InitializeOnLoad]
    public static class WayLineBake
    {
        const string ActiveKey = "ChessFight.WayLines.Play", ExitKey = "ChessFight.WayLines.Exit", MapsKey = "ChessFight.WayLines.Maps",
                     FailKey = "ChessFight.WayLines.Fail";
        const string Folder = "Logs/WayDecals/lines";
        const int Moments = 6;
        const float Step = .1f, Reach = .8f, Lift = .03f, Across = .4f, Shortest = 1.6f, Pixel = .04f;

        public static readonly string[] Maps =
        {
            "Early_1-1_RoyalWaterGarden", "Early_1-2_RoyalCarriageYard", "Mid_2-1_GrandStairHall",
            "Mid_2-4_GrandBanquetHall", "Mid_2-7_RoyalAlchemyLab", "Mid_2-8_RoyalJewelWorkshop", "Late_3-1_RoyalLibrary",
            "Late_3-2_RoyalObservatory", "Late_3-3_RoyalVault", "Late_3-4_RoyalWardrobe", "Late_3-5_KingsCabinet",
            "Final_WarRoom", "Final_AudienceHall_E_ThroneStair",
        };

        // No line here (section frame, x y z .. x y z): where the map asks which way is right (staging.md 4 - the ProgressPath
        // runs through one of the alike ones, so its chevrons would name one), and on floors that turn, fling or open.
        static readonly (string map, float x0, float y0, float z0, float x1, float y1, float z1)[] None =
        {
            ("Mid_2-1_GrandStairHall", -8f, 15f, 96f, 6f, 17f, 121f),              // the dais's edge before the glass pairs
            ("Mid_2-4_GrandBanquetHall", -8f, 15f, 5.3f, 8f, 21f, 61f),            // the chandeliers' two lines
            ("Mid_2-7_RoyalAlchemyLab", -13.5f, 17f, 52.4f, .5f, 19f, 59f),        // the pressure fork's circles (the lid's show themselves)
            ("Mid_2-8_RoyalJewelWorkshop", -27f, -1f, 3.5f, -3.5f, 1f, 6.5f),      // the shaking sieves
            ("Mid_2-8_RoyalJewelWorkshop", 20f, 8f, 77.2f, 30f, 10f, 96.9f),       // the grindstones
            ("Mid_2-8_RoyalJewelWorkshop", 1.3f, 8f, 95f, 23.7f, 10f, 101f),
            ("Mid_2-8_RoyalJewelWorkshop", 14f, 12f, 111.4f, 32f, 15f, 125f),      // the prisms' three rings
            ("Mid_2-8_RoyalJewelWorkshop", -10f, 17f, 128.9f, 21.6f, 19f, 140f),
            ("Late_3-1_RoyalLibrary", -20f, -1f, -58f, 20f, 3f, -30.3f),           // the typewriter's keys
            ("Late_3-1_RoyalLibrary", -20f, -1f, -28.2f, 20f, 1f, -25.8f),         // a desk's round edge, a hand high
            ("Late_3-3_RoyalVault", -8f, 9f, 179.2f, 8f, 11f, 191.6f),             // the chess trap board
            ("Late_3-4_RoyalWardrobe", -5f, 6f, 36.5f, 5f, 8.5f, 46f),             // the tray and the cushion: the way on leads to either side
            ("Late_3-4_RoyalWardrobe", -3f, 6f, 59.5f, 3f, 8.5f, 65.5f),
            ("Late_3-4_RoyalWardrobe", -2f, 11f, 154.2f, 2f, 13f, 157.2f),         // a high fold of the robe on the ironing board
            ("Late_3-5_KingsCabinet", -2f, -1f, 15.2f, 2f, 2f, 20.8f),             // the second bank of shelves: its aisle moves
            ("Late_3-5_KingsCabinet", -2f, -1f, 23f, 2f, 2.6f, 37f),               // the intake belt
            ("Late_3-5_KingsCabinet", -3.5f, 17f, 34.4f, 3.4f, 19f, 38f),          // before the three tubes, one of them right
        };

        static bool Told(Vector3 p)
        {
            foreach (var n in None)
                if (n.map == todo[map] && p.x >= n.x0 && p.x <= n.x1 && p.y >= n.y0 && p.y <= n.y1 && p.z >= n.z0 && p.z <= n.z1) return false;
            return true;
        }

        // Ways the ProgressPath does not run that the arrows show too (section frame).
        static readonly (string map, Vector3[] way)[] Also =
        {
            // the lab's west athanor: its top is walked either way round its flue (12-30, the user: "화살표가 왼쪽으로 가라는데
            // 굳이 왼쪽으로 갈 필요가 없어 오른쪽으로 갈 우회로가 있잖아"); from where the bridge lands round the east to the pier
            ("Mid_2-7_RoyalAlchemyLab", Round(-29f, 50f, 6f, 4.4f, -106f, 87f)),
        };

        // The way round (x, z) at r m, `from` to `to` degrees (0: +x, 90: +z), m up.
        static Vector3[] Round(float x, float z, float r, float y, float from, float to)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) / 12f));
            var way = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(from, to, (float)i / n) * Mathf.Deg2Rad;
                way[i] = new Vector3(x + r * Mathf.Cos(a), y, z + r * Mathf.Sin(a));
            }
            return way;
        }

        sealed class Spot
        {
            public Vector3 at, dir;      // section frame, on the route
            public bool broken;          // no way on from the spot before
            public string leg;
            public readonly float[] height = new float[Moments];   // NaN: something is in the way; -inf: no floor
            public float floor = float.NaN;
        }

        static readonly List<string> todo = new List<string>();
        static readonly List<Spot> spots = new List<Spot>();
        static GameObject placed;
        static Material positions;
        static int map, moment, failed;
        static double began, waitUntil;

        static WayLineBake()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Finish;
        }

        static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        static void Log(string value)
        {
            File.AppendAllText(Path.Combine(Folder, "bake.txt"), value + "\n");
            Debug.Log("[WayLines] " + value);
        }

        public static void RunBatch()
        {
            string maps = "";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-wdMaps") maps = args[i + 1];
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "bake.txt"), "Way lines, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "\n");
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
                foreach (var m in Maps)
                    if (pick.Length == 0 || Array.Exists(pick, x => m.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)) todo.Add(m);
                map = 0; failed = 0; placed = null;
                began = EditorApplication.timeSinceStartup;
                positions = new Material(Shader.Find("Hidden/ChessFight/WayLineHeight"));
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
                if (map >= todo.Count) { Stop(); return; }
                if (placed == null)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/PawnRushSections/" + todo[map] + ".prefab");
                    if (prefab == null) throw new InvalidOperationException("no prefab for " + todo[map]);
                    placed = Object.Instantiate(prefab);
                    moment = 0;
                    waitUntil = Time.timeAsDouble + 1.5;
                    return;
                }
                if (Time.timeAsDouble < waitUntil) return;
                if (moment == 0) Along();
                Look();
                waitUntil = Time.timeAsDouble + 1.3;
                if (++moment < Moments)
                {
                    var section = placed.GetComponent<PawnRushSection>();
                    if (section != null && moment == 2) section.Configure(section.Slot, 7717, 3, section.StartClock);
                    if (section != null && moment == 4) section.Configure(section.Slot, 90210, 6, section.StartClock);
                    return;
                }
                Write();
                Object.Destroy(placed);
                placed = null;
                map++;
            }
            catch (Exception e)
            {
                failed++;
                Log("FAIL  " + (map < todo.Count ? todo[map] : "") + " " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                Object.Destroy(placed);
                placed = null;
                map++;
            }
        }

        static void Along()
        {
            spots.Clear();
            var path = placed.GetComponentInChildren<ProgressPath>();
            if (path == null) throw new InvalidOperationException("no ProgressPath");
            bool cut = true;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = placed.transform.InverseTransformPoint(path.Point(i - 1, 0)), b = placed.transform.InverseTransformPoint(path.Point(i, 0));
                Vector3 flat = Vector3.ProjectOnPlane(b - a, Vector3.up);
                string leg = path.Section(i - 1);
                if (flat.magnitude < .15f || Mathf.Abs(b.y - a.y) > flat.magnitude * 1.2f) { cut = true; continue; }
                int n = Mathf.Max(1, Mathf.RoundToInt(flat.magnitude / Step));
                for (int k = cut ? 0 : 1; k <= n; k++)
                {
                    spots.Add(new Spot { at = Vector3.Lerp(a, b, (float)k / n), dir = flat.normalized, broken = cut && k == 0, leg = leg });
                }
                cut = false;
            }
            foreach (var also in Also)
            {
                if (also.map != todo[map]) continue;
                for (int i = 1; i < also.way.Length; i++)
                {
                    Vector3 a = also.way[i - 1], b = also.way[i], flat = Vector3.ProjectOnPlane(b - a, Vector3.up);
                    int n = Mathf.Max(1, Mathf.RoundToInt(flat.magnitude / Step));
                    for (int k = i == 1 ? 0 : 1; k <= n; k++)
                        spots.Add(new Spot { at = Vector3.Lerp(a, b, (float)k / n), dir = flat.normalized, broken = i == 1 && k == 0, leg = "also" });
                }
            }
        }

        // ------------------------------------------------------------------ looking down on it

        static readonly List<Renderer> drawn = new List<Renderer>();

        static void Look()
        {
            Physics.SyncTransforms();
            drawn.Clear();
            var far = new HashSet<Renderer>();
            foreach (var group in placed.GetComponentsInChildren<LODGroup>())
            {
                var lods = group.GetLODs();
                for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r != null) far.Add(r);
                if (lods.Length > 0) foreach (var r in lods[0].renderers) if (r != null) far.Remove(r);
            }
            foreach (var r in placed.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (!r.enabled || r.forceRenderingOff || far.Contains(r) || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                if (r.name.IndexOf("arrow", StringComparison.OrdinalIgnoreCase) >= 0 || r.GetComponent<TextMesh>() != null) continue;
                drawn.Add(r);
            }
            const int chunk = 16;
            for (int from = 0; from < spots.Count;)
            {
                int to = from + 1;
                while (to < spots.Count && to - from < chunk && !spots[to].broken && Vector3.Dot(spots[to].dir, spots[from].dir) > .9999f) to++;
                Strip(from, to);
                from = to;
            }
        }

        static void Strip(int from, int to)
        {
            var frame = placed.transform;
            Vector3 dir = frame.TransformDirection(spots[from].dir), side = Vector3.Cross(Vector3.up, dir);
            Vector3 a = frame.TransformPoint(spots[from].at), b = frame.TransformPoint(spots[to - 1].at), mid = (a + b) * .5f;
            float length = Vector3.ProjectOnPlane(b - a, Vector3.up).magnitude + .2f, rise = Mathf.Abs(b.y - a.y) * .5f;
            float above = Reach + rise + .5f, depth = above + Reach + rise + .5f;
            int w = Mathf.CeilToInt(1.2f / Pixel), h = Mathf.CeilToInt(length / Pixel);
            Vector3 eye = mid + Vector3.up * above;
            var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(eye, Quaternion.LookRotation(Vector3.down, dir), Vector3.one).inverse;
            var projection = Matrix4x4.Ortho(-w * Pixel * .5f, w * Pixel * .5f, -h * Pixel * .5f, h * Pixel * .5f, 0f, depth);
            var box = new Bounds(mid, Vector3.zero);
            foreach (float x in new[] { -.6f, .6f })
                foreach (float z in new[] { -length * .5f, length * .5f })
                    foreach (float y in new[] { -depth + above, above })
                        box.Encapsulate(mid + side * x + dir * z + Vector3.up * y);

            var target = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var cmd = new CommandBuffer();
            cmd.SetRenderTarget(target);
            cmd.ClearRenderTarget(true, true, Color.clear);
            cmd.SetViewProjectionMatrices(view, projection);
            foreach (var r in drawn)
            {
                if (r == null || !r.bounds.Intersects(box)) continue;
                var materials = r.sharedMaterials;
                for (int m = 0; m < materials.Length; m++)
                    if (materials[m] != null && materials[m].renderQueue <= 2500) cmd.DrawRenderer(r, positions, m, 0);
            }
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Release();
            var was = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true);
            picture.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(target);
            var px = picture.GetRawTextureData<Vector4>();

            int n = to - from;
            var sum = new float[3, n];
            var count = new int[3, n];
            float each = n > 1 ? Vector3.ProjectOnPlane(b - a, Vector3.up).magnitude / (n - 1) : 1f;
            foreach (var p in px)
            {
                if (p.w < .5f) continue;
                Vector3 d = new Vector3(p.x, p.y, p.z) - a;
                float u = Vector3.Dot(d, side), s = Vector3.Dot(d, dir) / each;
                int k = Mathf.RoundToInt(s);
                if (k < 0 || k >= n) continue;
                int lane = Mathf.Abs(u) < .1f ? 0 : Mathf.Abs(u - Across) < .1f ? 1 : Mathf.Abs(u + Across) < .1f ? 2 : -1;
                if (lane < 0) continue;
                sum[lane, k] += p.y;
                count[lane, k]++;
            }
            Object.DestroyImmediate(picture);

            for (int k = 0; k < n; k++)
            {
                var spot = spots[from + k];
                spot.height[moment] = float.NegativeInfinity;
                if (count[0, k] == 0 || count[1, k] == 0 || count[2, k] == 0) continue;
                Vector3 at = frame.TransformPoint(spot.at);
                float y = sum[0, k] / count[0, k];
                if (y < at.y - Reach) continue;
                spot.height[moment] = float.NaN;
                if (y > at.y + Reach) continue;
                if (Mathf.Abs(sum[1, k] / count[1, k] - y) > .07f || Mathf.Abs(sum[2, k] / count[2, k] - y) > .07f) continue;
                Vector3 on = new Vector3(at.x, y, at.z);
                if (!Physics.Raycast(on + Vector3.up * .35f, Vector3.down, out var hit, .7f, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < .6f) continue;
                if (Physics.CheckCapsule(on + Vector3.up * .65f, on + Vector3.up * 1.1f, .22f, ~0, QueryTriggerInteraction.Ignore)) continue;
                spot.height[moment] = y - frame.position.y;
            }
        }

        // ------------------------------------------------------------------ lines

        static void Write()
        {
            int stood = 0;
            foreach (var spot in spots)
            {
                // the height most moments agree on, and none of them lower: it does not open
                int best = 0;
                foreach (float h in spot.height)
                {
                    if (float.IsNaN(h) || float.IsInfinity(h)) continue;
                    int same = 0;
                    foreach (float o in spot.height) if (!float.IsNaN(o) && Mathf.Abs(o - h) < .025f) same++;
                    if (same > best) { best = same; spot.floor = h; }
                }
                if (best < Moments - 2 || !Told(new Vector3(spot.at.x, spot.floor, spot.at.z))) { spot.floor = float.NaN; continue; }
                foreach (float o in spot.height) if (!float.IsNaN(o) && o < spot.floor - .05f) { spot.floor = float.NaN; break; }
                if (!float.IsNaN(spot.floor)) stood++;
            }

            var text = new StringBuilder("# " + todo[map] + ": baked by WayLineBake, " + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ". step | x,y,z ... (section frame, m)\n");
            int lines = 0;
            float metres = 0f;
            for (int i = 0; i < spots.Count;)
            {
                if (float.IsNaN(spots[i].floor)) { i++; continue; }
                var run = new List<Vector3>();
                var seen = new List<float>();
                int k = i;
                for (; k < spots.Count; k++)
                {
                    var s = spots[k];
                    if (k > i && s.broken) break;
                    if (k > i && Vector3.Dot(s.dir, spots[k - 1].dir) < -.8f) break;   // the route turns back on itself: a new line
                    if (float.IsNaN(s.floor))
                    {
                        // a few spots only (a seam, a rail) between floors of about one height
                        int on = k;
                        while (on < spots.Count && on - k < 4 && float.IsNaN(spots[on].floor) && !spots[on].broken) on++;
                        if (on >= spots.Count || on - k >= 4 || float.IsNaN(spots[on].floor) || spots[on].broken || Mathf.Abs(spots[on].floor - seen[seen.Count - 1]) > .25f) break;
                        k = on - 1;
                        continue;
                    }
                    if (seen.Count > 0 && Mathf.Abs(s.floor - seen[seen.Count - 1]) > .4f) break;
                    run.Add(new Vector3(s.at.x, 0f, s.at.z));
                    seen.Add(s.floor);
                }
                i = Mathf.Max(k, i + 1);
                var line = Line(run, seen, out float step);
                if (line == null) continue;
                lines++;
                text.Append(F(step)).Append(" |");
                for (int p = 0; p < line.Count; p++)
                {
                    text.Append(' ').Append(F(line[p].x)).Append(',').Append(F(line[p].y)).Append(',').Append(F(line[p].z));
                    if (p > 0) metres += Vector3.Distance(line[p - 1], line[p]);
                }
                text.Append('\n');
            }
            File.WriteAllText(Path.Combine(Folder, todo[map] + ".txt"), text.ToString());
            Log(todo[map] + ": " + lines + " lines, " + F(metres) + " m of " + F(spots.Count * Step) + " m walked level or sloped; " + stood + " of " + spots.Count + " spots with a floor that stays");
            var legs = new List<string>();
            var kept = new Dictionary<string, Vector2Int>();
            foreach (var s in spots)
            {
                if (!kept.TryGetValue(s.leg, out var v)) legs.Add(s.leg);
                kept[s.leg] = new Vector2Int(v.x + (float.IsNaN(s.floor) ? 0 : 1), v.y + 1);
            }
            foreach (var l in legs) Log("        " + l + ": " + F(kept[l].x * Step) + " of " + F(kept[l].y * Step) + " m");
        }

        static List<Vector3> Line(List<Vector3> run, List<float> seen, out float step)
        {
            step = 0f;
            int n = run.Count;
            if (n < 2) return null;
            var s = new float[n];
            for (int i = 1; i < n; i++) s[i] = s[i - 1] + Vector3.Distance(run[i - 1], run[i]);
            if (s[n - 1] < Shortest) return null;

            // the slope through the treads: the mean over a chevron's length, less at the ends (even on both sides)
            var all = new List<Vector3>(n);
            for (int i = 0; i < n; i++)
            {
                float half = Mathf.Min(.5f, Mathf.Min(s[i], s[n - 1] - s[i])), sum = 0f;
                int count = 0;
                for (int k = i; k >= 0 && s[i] - s[k] <= half + 1e-3f; k--) { sum += seen[k]; count++; }
                for (int k = i + 1; k < n && s[k] - s[i] <= half + 1e-3f; k++) { sum += seen[k]; count++; }
                all.Add(new Vector3(run[i].x, sum / count, run[i].z));
            }
            // Level but for low rims, coins and sills: over the highest of them, for the box reaches far down and little up
            // (WayDecalBox).
            var top = new float[n];
            var isLevel = new bool[n];
            for (int i = 0; i < n; i++)
            {
                float low = seen[i], high = seen[i];
                int a = i, b = i;
                while (a > 0 && s[i] - s[a - 1] <= .7f) { a--; low = Mathf.Min(low, seen[a]); high = Mathf.Max(high, seen[a]); }
                while (b < n - 1 && s[b + 1] - s[i] <= .7f) { b++; low = Mathf.Min(low, seen[b]); high = Mathf.Max(high, seen[b]); }
                int quarter = Mathf.Max(1, (b - a) / 4);
                float before = 0f, after = 0f;
                for (int k = 0; k < quarter; k++) { before += seen[a + k]; after += seen[b - k]; }
                top[i] = high;
                isLevel[i] = high - low < .16f && Mathf.Abs(after - before) / quarter < .06f;
            }
            // short changes of mind are none, and one goes over into the other gently
            for (int i = 0; i < n;)
            {
                int k = i;
                while (k < n && isLevel[k] == isLevel[i]) k++;
                if (k - i < 10 && i > 0 && k < n) for (int j = i; j < k; j++) isLevel[j] = isLevel[i - 1];
                i = k;
            }
            var raw = new float[n];
            for (int i = 0; i < n; i++) raw[i] = isLevel[i] ? top[i] : all[i].y;
            for (int i = 0; i < n; i++)
            {
                float half = Mathf.Min(.4f, Mathf.Min(s[i], s[n - 1] - s[i])), sum = 0f;
                int count = 0;
                for (int k = i; k >= 0 && s[i] - s[k] <= half + 1e-3f; k--) { sum += raw[k]; count++; }
                for (int k = i + 1; k < n && s[k] - s[i] <= half + 1e-3f; k++) { sum += raw[k]; count++; }
                all[i] = new Vector3(all[i].x, sum / count, all[i].z);
            }
            var keep = new bool[n];
            keep[0] = keep[n - 1] = true;
            Thin(all, 0, n - 1, .025f, keep);
            var line = new List<Vector3>();
            for (int i = 0; i < n; i++) if (keep[i]) line.Add(all[i]);

            // how far the floor stands over it on the slopes: half a step
            int at = 0;
            float over = 0f;
            for (int i = 0; i < n; i++)
            {
                while (at + 2 < line.Count && Along(line[at], line[at + 1], all[i]) > 1f) at++;
                Vector3 a = line[at], b = line[at + 1];
                if (Mathf.Abs(b.y - a.y) < .02f * Vector3.Distance(a, b)) continue;
                over = Mathf.Max(over, seen[i] - Mathf.Lerp(a.y, b.y, Along(a, b, all[i])));
            }
            step = over < .02f ? 0f : Mathf.Min(.36f, over * 2f);
            for (int i = 0; i < line.Count; i++) line[i] += Vector3.up * Lift;
            return line;
        }

        static float Along(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 d = Vector3.ProjectOnPlane(b - a, Vector3.up);
            return Vector3.Dot(p - a, d) / Mathf.Max(1e-6f, d.sqrMagnitude);
        }

        static void Thin(List<Vector3> p, int a, int b, float most, bool[] keep)
        {
            if (b - a < 2) return;
            int worst = -1;
            float off = most;
            Vector3 d = p[b] - p[a];
            for (int i = a + 1; i < b; i++)
            {
                float t = d.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector3.Dot(p[i] - p[a], d) / d.sqrMagnitude);
                float away = Vector3.Distance(p[i], p[a] + d * t);
                if (away > off) { off = away; worst = i; }
            }
            if (worst < 0) return;
            keep[worst] = true;
            Thin(p, a, worst, most, keep);
            Thin(p, worst, b, most, keep);
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            Log((failed == 0 ? "BAKED" : failed + " FAILED") + ", " + F((float)(EditorApplication.timeSinceStartup - began)) + " s");
            SessionState.SetInt(FailKey, failed);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(FailKey, 1) == 0 ? 0 : 1);
        }
    }
}
