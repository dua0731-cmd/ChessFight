using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    /// <summary>
    /// R1234 (the user, 12-30), three of that day's points in one Play:
    /// eagles - three stuck pawns a metre apart, one of whom never takes its leg: how near two eagles come, whether each comes
    /// down in the end; gate - the carriage yard's last gate pushed to the first gap and let go: it goes on until it stands
    /// wide open (with pictures); dais - hall E's throne stair looked at from far and near, the eye moved a hair between two
    /// pictures: what flickers there. With TH_StairBefore.fbx beside TH_Stair.fbx (Tools/Run-PlayCheck.ps1 -Over) both models.
    /// Tools/Run-PlayCheck.ps1 -Method ChessFight.PawnRush.Editor.EagleGateDaisCheck.RunBatch -Report EagleGateDais/check.txt
    /// (-Arguments "-egdOnly eagles,gate,dais", "-egdMaps GrandStairHall,RoyalKitchen").
    /// </summary>
    [InitializeOnLoad]
    public static class EagleGateDaisCheck
    {
        const string Folder = "Logs/EagleGateDais", Prefabs = "Assets/Prefabs/PawnRushSections/", PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const string ActiveKey = "ChessFight.EagleGateDais.Active", CodeKey = "ChessFight.EagleGateDais.Code", ExitKey = "ChessFight.EagleGateDais.Exit";
        const double Limit = 420.0;
        const int W = 1280, H = 720;
        static readonly List<string> lines = new List<string>();
        static double requestedAt, idleAt, beganAt;
        static int bad;
        static bool done;
        static Camera cam;

        sealed class Runner : MonoBehaviour { }

        static EagleGateDaisCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Quit;
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 1);
            requestedAt = idleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update += BeginWhenIdle;
        }

        static void BeginWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - requestedAt > 300.0) { EditorApplication.update -= BeginWhenIdle; Quit(); return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idleAt = now; return; }
            if (now - idleAt < 2.0) return;
            EditorApplication.update -= BeginWhenIdle;
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                lines.Clear();
                bad = 0;
                done = false;
                beganAt = EditorApplication.timeSinceStartup;
                EditorApplication.update += Watch;
                new GameObject("R1234 check").AddComponent<Runner>().StartCoroutine(Guarded(Run()));
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Quit();
        }

        static void Watch()
        {
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            if (!done && EditorApplication.timeSinceStartup - beganAt < Limit) return;
            EditorApplication.update -= Watch;
            if (!done) { bad++; Say("FAIL  ran over " + Limit + " s"); }
            Directory.CreateDirectory(Folder);
            lines.Add(bad == 0 ? "PASS" : "FAILED: " + bad);
            File.WriteAllLines(Path.Combine(Folder, "check.txt"), lines);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, bad == 0 ? 0 : 1);
            EditorApplication.isPlaying = false;
        }

        static void Quit()
        {
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }

        // (A nested IEnumerator is run here too: an exception anywhere ends the check with its text.)
        static IEnumerator Guarded(IEnumerator run)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(run);
            while (stack.Count > 0)
            {
                object step;
                try
                {
                    if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                    step = stack.Peek().Current;
                }
                catch (Exception e) { bad++; Say("FAIL  " + e); break; }
                if (step is IEnumerator inner) { stack.Push(inner); continue; }
                yield return step;
            }
            done = true;
        }

        static void Say(string line)
        {
            lines.Add(line);
            Debug.Log("[EagleGateDais] " + line);
        }

        static void Check(bool ok, string line)
        {
            if (!ok) bad++;
            Say((ok ? "PASS  " : "FAIL  ") + line);
        }

        static string Arg(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : fallback;
        }

        static IEnumerator Run()
        {
            Directory.CreateDirectory(Folder);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.enabled = false;
            cam.nearClipPlane = .1f;     // (as the game's: OrbitCamera)
            cam.farClipPlane = 600f;
            cam.fieldOfView = 60f;
            string only = Arg("-egdOnly", "");
            if (only == "" || only.Contains("dais")) yield return Dais();
            if (only == "" || only.Contains("gate")) yield return Gate();
            if (only == "" || only.Contains("eagles"))
                foreach (string map in Arg("-egdMaps", "RoyalCarriageYard,GrandStairHall").Split(',')) yield return Eagles(map);
        }

        static GameObject Put(string part)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Prefabs.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path).EndsWith(part)) return Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            }
            throw new InvalidOperationException("no section prefab ends in " + part);
        }

        static Color32[] Shoot(Vector3 eye, Vector3 at, string file)
        {
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            var kept = RenderTexture.active;
            RenderTexture.active = rt;
            var read = new Texture2D(W, H, TextureFormat.RGB24, false);
            read.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = kept;
            RenderTexture.ReleaseTemporary(rt);
            var px = read.GetPixels32();
            if (file != null) File.WriteAllBytes(Path.Combine(Folder, file), read.EncodeToJPG(90));
            Object.Destroy(read);
            return px;
        }

        // ---------------------------------------------------------------- the throne's dais

        static IEnumerator Dais()
        {
            var hall = Put("E_ThroneStair");
            yield return new WaitForSeconds(1f);
            var stair = new List<MeshFilter>();
            foreach (var f in hall.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh != null && AssetDatabase.GetAssetPath(f.sharedMesh).EndsWith("TH_Stair.fbx")) stair.Add(f);
            Check(stair.Count > 0, $"dais: hall E draws {stair.Count} meshes of TH_Stair");
            var now = new List<Mesh>();
            foreach (var f in stair) now.Add(f.sharedMesh);
            var before = new Dictionary<string, Mesh>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/PawnRushThroneHall/TH_StairBefore.fbx"))
                if (o is Mesh m) before[m.name] = m;
            Vector3 dais = hall.transform.TransformPoint(new Vector3(0f, ThroneHallSection.Top, ThroneHallSection.CircleZ + ThroneHallSection.ArtZ));
            // From where a player's camera looks at it: up the stair, on the dais, above it, from the side.
            var eyes = new[] { new Vector3(3f, 3f, -7f), new Vector3(-2.5f, 1.8f, -4f), new Vector3(0f, 9f, -12f), new Vector3(5.5f, 2.2f, 1f), new Vector3(1.5f, 13f, -24f) };
            for (int pass = before.Count > 0 ? 0 : 1; pass < 2; pass++)
            {
                for (int i = 0; i < stair.Count; i++)
                    stair[i].sharedMesh = pass == 0 && before.TryGetValue(now[i].name, out var old) ? old : now[i];
                yield return null;
                int most = 0;
                string each = "", around = "";
                for (int v = 0; v < eyes.Length; v++)
                {
                    // What of the picture is the stair and its dais: what changes with it taken away. The hall's walls behind it
                    // are counted apart.
                    foreach (var f in stair) f.GetComponent<Renderer>().enabled = false;
                    var without = Shoot(dais + eyes[v], dais, null);
                    foreach (var f in stair) f.GetComponent<Renderer>().enabled = true;
                    var first = Shoot(dais + eyes[v], dais, $"dais_{(pass == 0 ? "before" : "now")}_{v + 1}.jpg");
                    var seen = new bool[first.Length];
                    for (int k = 1; k <= 4; k++)
                    {
                        // A hair to the side: nothing moves on the picture, only what lies in one plane swaps.
                        var next = Shoot(dais + eyes[v] + new Vector3(.0015f * k, .001f * k, .0012f * k), dais + new Vector3(.0015f * k, .001f * k, .0012f * k), null);
                        for (int p = 0; p < first.Length; p++)
                        {
                            if (seen[p]) continue;
                            int d = Mathf.Max(Mathf.Abs(first[p].r - next[p].r), Mathf.Max(Mathf.Abs(first[p].g - next[p].g), Mathf.Abs(first[p].b - next[p].b)));
                            if (d < 40) continue;
                            seen[p] = true;
                        }
                    }
                    // (An edge that moved by part of a pixel is a line: only a pixel whose neighbours all changed counts.)
                    int n = 0, walls = 0;
                    var shown = new Color32[first.Length];
                    for (int y = 1; y < H - 1; y++)
                        for (int x = 1; x < W - 1; x++)
                        {
                            bool all = true;
                            for (int j = -1; all && j <= 1; j++) for (int i = -1; all && i <= 1; i++) all = seen[(y + j) * W + x + i];
                            int p = y * W + x;
                            shown[p] = all ? new Color32(255, 0, 0, 255) : new Color32((byte)(first[p].r / 3), (byte)(first[p].g / 3), (byte)(first[p].b / 3), 255);
                            if (!all) continue;
                            if (Mathf.Abs(first[p].r - without[p].r) + Mathf.Abs(first[p].g - without[p].g) + Mathf.Abs(first[p].b - without[p].b) > 6) n++;
                            else walls++;
                        }
                    if (n + walls > 0)
                    {
                        var map = new Texture2D(W, H, TextureFormat.RGB24, false);
                        map.SetPixels32(shown);
                        File.WriteAllBytes(Path.Combine(Folder, $"dais_{(pass == 0 ? "before" : "now")}_{v + 1}_flicker.jpg"), map.EncodeToJPG(90));
                        Object.Destroy(map);
                    }
                    most = Mathf.Max(most, n);
                    each += (v == 0 ? "" : ", ") + n;
                    around += (v == 0 ? "" : ", ") + walls;
                }
                string line = $"dais {(pass == 0 ? "before" : "now")}: pixels of {W * H} that flicker, by view: {each} (of the hall around it: {around})";
                if (pass == 0) Say("      " + line);
                else Check(most < 60, line);
            }
            Object.Destroy(hall);
            yield return null;
        }

        // ---------------------------------------------------------------- the carriage yard's last gate

        static IEnumerator Gate()
        {
            var yard = Put("RoyalCarriageYard");
            yield return new WaitForSeconds(1.5f);
            var gate = yard.GetComponentInChildren<PushGate>();
            if (gate == null) { Check(false, "gate: none in the carriage yard"); yield break; }
            var leaf = gate.transform.Find("Left leaf");
            float Turned() => Quaternion.Angle(gate.transform.rotation, leaf.rotation);
            Vector3 mid = gate.transform.position + Vector3.up * 3f, eye = gate.transform.position - gate.transform.forward * 11f + Vector3.up * 4.5f + gate.transform.right * 1.5f;
            gate.SetProgress(.34f);
            yield return new WaitForSeconds(1.5f);
            float held = Turned();
            Check(!gate.IsOpen && held > 20f && held < 30f, $"gate: pushed to {held:0} degrees and let go, no pawn fits yet: it stays");
            gate.SetProgress(.375f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            float gap = Turned(), from = Time.time;
            Shoot(eye, mid, "gate_gap.jpg");
            while (!gate.IsOpen && Time.time - from < 8f) yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            float took = Time.time - from;
            Shoot(eye, mid, "gate_open.jpg");
            Check(gate.IsOpen && Turned() > 95f, $"gate: from {gap:0} degrees, nobody at it, to {Turned():0} degrees in {took:0.0} s");
            Object.Destroy(yard);
            yield return null;
        }

        // ---------------------------------------------------------------- eagles

        static IEnumerator Eagles(string map)
        {
            var placed = Put(map);
            yield return new WaitForSeconds(1.5f);
            var section = placed.GetComponent<PawnRushSection>();
            SectionRelief.Apply(section);
            var flights = section.GetComponent<CourseEagleFlights>();
            if (flights == null) { Check(false, $"eagles {map}: none after the relief"); yield break; }
            float from = Time.realtimeSinceStartup;
            while (!flights.Ready && Time.realtimeSinceStartup - from < 60f) yield return null;
            if (!flights.Ready) { Check(false, $"eagles {map}: the ways were not planned in 60 s"); yield break; }
            var entry = section.EntryWorld;
            Vector3 ahead = Vector3.ProjectOnPlane(entry.rotation * Vector3.forward, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, ahead);
            var pawns = new List<GameObject>();
            var riders = new List<ICarriable>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath);
            for (int i = 0; i < 3; i++)
            {
                Vector3 spot = entry.position + ahead * 2.5f + side * (i - 1);
                float near = float.MaxValue;
                Vector3 floor = spot;
                foreach (var hit in Physics.RaycastAll(spot + Vector3.up * 2f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.collider.attachedRigidbody == null && hit.distance < near) { near = hit.distance; floor = hit.point; }
                var pawn = Object.Instantiate(prefab, floor + Vector3.up * .15f, Quaternion.LookRotation(ahead));
                if (pawn.GetComponentInChildren<ICharacterDriver>() is ITeamAssignable member) member.AssignTeam(Teams.White);
                pawns.Add(pawn);
                riders.Add(pawn.GetComponentInChildren<ICarriable>());
            }
            // The pawn whose eagle is over it first never takes its leg (nobody at its keys: the worst for the others); the others
            // do a second after theirs is over them.
            int idle = -1, carried = 0;
            Time.timeScale = 3f;
            var over = new[] { -1f, -1f, -1f };
            var gone = new[] { -1f, -1f, -1f };
            var at = new List<Vector3>();
            float began = Time.time, nearest = float.MaxValue, overlapped = 0f, last = Time.time;
            int most = 0;
            Vector3 nearA = default, nearB = default;
            float told = 0f, toldLap = -9f;
            while (Time.time - began < 75f && (carried < 2 || Time.time - Mathf.Max(gone[0], Mathf.Max(gone[1], gone[2])) - began < 4f))
            {
                yield return new WaitForFixedUpdate();
                float now = Time.time - began, dt = Time.time - last;
                last = Time.time;
                at.Clear();
                flights.EaglesAt(at);
                most = Mathf.Max(most, at.Count);
                bool lap = false;
                for (int a = 0; a < at.Count; a++)
                    for (int b = a + 1; b < at.Count; b++)
                    {
                        Vector3 d = at[a] - at[b];
                        if (d.magnitude < nearest) { nearest = d.magnitude; nearA = at[a]; nearB = at[b]; }
                        // Drawn into one another: the wings are 4.2 m tip to tip, a body and its legs about 1.6 m high.
                        lap |= Mathf.Abs(d.y) < 1.6f && new Vector2(d.x, d.z).magnitude < 3f;
                    }
                if (lap) overlapped += dt;
                if (now >= told || lap && now - toldLap > 1f)
                {
                    told = now + 4f;
                    if (lap) toldLap = now;
                    Say($"      {now:0.0} s{(lap ? " LAP" : "")} {flights.Told()}");
                }
                for (int i = 0; i < 3; i++)
                {
                    if (over[i] < 0f && flights.Arrived(riders[i])) over[i] = now;
                    if (idle < 0 && over[i] >= 0f) idle = i;
                    if (i == idle || gone[i] >= 0f || over[i] < 0f || now - over[i] <= 1f || !flights.Arrived(riders[i]) || !flights.Board(riders[i], i == 1)) continue;
                    gone[i] = now;
                    carried++;
                }
            }
            Time.timeScale = 1f;
            string When(float t) => t < 0f ? "never" : t.ToString("0.0") + " s";
            string each = "";
            for (int i = 0; i < 3; i++) each += (i > 0 ? "; " : "") + (i == idle ? $"over it after {When(over[i])}, never taken" : $"over it after {When(over[i])}, carried off after {When(gone[i])}");
            Check(carried == 2, $"eagles {map}: {each}");
            Check(overlapped < .3f, $"eagles {map}: up to {most} at once, drawn into one another for {overlapped:0.0} s; the nearest two {nearest:0.0} m apart ({new Vector2(nearA.x - nearB.x, nearA.z - nearB.z).magnitude:0.0} m flat, {Mathf.Abs(nearA.y - nearB.y):0.0} m up)");
            foreach (var p in pawns) Object.Destroy(p);
            Object.Destroy(placed);
            yield return null;
        }
    }
}
