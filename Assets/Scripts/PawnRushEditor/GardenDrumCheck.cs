using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1173: the royal water garden's rocking drums with the real player pawn (RagdollPawn prefab, Pawn Rush physics), in Play
    // Mode, offline:
    //   D1  an empty drum rocks on the swell; its collider and its stone model lean together
    //   D2  a pawn doing nothing in the middle of a drum stays on for a while; D3 one a metre from its side slips off it
    //   D4  two pawns on the same side lean it further than one; its lean never passes its stop; nobody is thrown up
    //   D5  a simple runner (waits for the next edge to be low enough, sprints, jumps) crosses from the west landing to the
    //       east one Runs times: how long, how long it waited, how often it fell
    //   D6  the easy way: the drums lie level
    // Pictures of the leaning drums from the side. Nobody plays it: how it feels is for a person.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.GardenDrumCheck.RunBatch -logFile <file>
    //   (Tools/Run-GardenDrums.ps1 does it on a copy of the project)
    // Results: Logs/GardenDrums/report.txt and *.jpg.
    [InitializeOnLoad]
    public static class GardenDrumCheck
    {
        const string ActiveKey = "ChessFight.R1173.Drums.Play", ExitKey = "ChessFight.R1173.Drums.Exit", BadKey = "ChessFight.R1173.Drums.Bad";
        const string Folder = "Logs/GardenDrums", PawnPath = "Assets/Prefabs/RagdollPawn.prefab",
            SectionPath = "Assets/Prefabs/PawnRushSections/Early_1-1_RoyalWaterGarden.prefab";
        const int Runs = 6;
        const float EdgeHeight = .38f, Quick = 3f;

        const double GiveUp = 480;   // real seconds in Play Mode

        static int bad;
        static double began;

        // A run that hangs ends here with what it had, rather than hold the copy of the project.
        static void Watch()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Watch; return; }
            // PITFALLS: the console's Error Pause (an editor setting of this PC) stops Play at any error, the editor's own too.
            if (EditorApplication.isPaused)
            {
                EditorApplication.isPaused = false;
                Log(Clock("let go of a pause"));
            }
            if (EditorApplication.timeSinceStartup - began < GiveUp) return;
            Check("D0 run", false, "not done after " + F(GiveUp) + " s;" + Clock("the end"));
            End();
        }

        static string Clock(string what) => "      " + what + ": time " + F(Time.time) + ", frame " + Time.frameCount + ", scale " + F(Time.timeScale) + ", paused " + EditorApplication.isPaused;

        static void End()
        {
            EditorApplication.update -= Watch;
            Time.timeScale = 1f;
            SessionState.SetInt(BadKey, bad);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static GardenDrumCheck()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
                {
                    bad = 0;
                    began = EditorApplication.timeSinceStartup;
                    EditorApplication.update += Watch;
                    new Runner().Begin();
                }
                if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
            };
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Garden Drums (Play)", false, 231)]
        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder, "*.jpg")) File.Delete(old);
            File.WriteAllText(Path.Combine(Folder, "report.txt"), "R1173 garden drums (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), Play, offline, the player pawn (" + PawnPath + ")\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(BadKey, 1);
            EditorApplication.isPlaying = true;
        }

        static void Finish()
        {
            SessionState.SetBool(ExitKey, false);
            int n = SessionState.GetInt(BadKey, 1);
            Log(n == 0 ? "ALL PASS" : n + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(n == 0 ? 0 : 1);
        }

        static void Log(string line)
        {
            File.AppendAllText(Path.Combine(Folder, "report.txt"), line + "\n");
            Debug.Log("[GardenDrums] " + line);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) bad++;
        }

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        sealed class Pawn
        {
            public GameObject go;
            public ICharacterDriver driver;
            public Rigidbody hips;
            public Vector3 At => hips.position;
            public void Go(Vector3 move, bool sprint = false, bool jump = false) =>
                driver.SetCommand(new CharacterCommand { Move = move, Sprint = sprint, Jump = jump });
        }

        // The section's own component runs its coroutine.
        sealed class Runner
        {
            GameObject placed;
            PawnRushSection section;
            GardenDrumDip[] drums;
            Camera eye;

            public void Begin()
            {
                Application.runInBackground = true;   // or a batch Unity, never in front, stands still
                Time.timeScale = 1f;
                Log(Clock("Play Mode"));
                try
                {
                    placed = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(SectionPath));
                    section = placed.GetComponent<PawnRushSection>();
                    Log(Clock("section made, active " + section.isActiveAndEnabled));
                    section.StartCoroutine(Run());
                }
                catch (Exception e) { Check("D0 run", false, e.ToString()); End(); }
            }

            IEnumerator Run()
            {
                var work = Work();
                while (true)
                {
                    bool more;
                    try { more = work.MoveNext(); }
                    catch (Exception e) { Check("D0 run", false, e.ToString()); more = false; }
                    if (!more) break;
                    yield return work.Current;
                }
                End();
            }

            // Section coordinates to the world's.
            Vector3 W(Vector3 p) => section.transform.TransformPoint(p);
            Vector3 Dir(Vector3 v) => section.transform.TransformDirection(v);
            static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

            IEnumerator Work()
            {
                eye = new GameObject("eye").AddComponent<Camera>();
                eye.enabled = false;
                eye.farClipPlane = 600f;
                var sun = new GameObject("sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
                for (double from = Time.realtimeSinceStartupAsDouble; Time.realtimeSinceStartupAsDouble - from < 1.5;) yield return null;
                Log(Clock("waited"));
                drums = placed.GetComponentsInChildren<GardenDrumDip>(true).OrderBy(d => d.name, StringComparer.Ordinal).ToArray();
                Check("D0 eight rocking drums", drums.Length == RoyalWaterGardenBuilder.PlatformCount, drums.Length.ToString());

                // D1: the swell alone, and whether what is drawn leans with what is stood on
                float most = 0f, apart = 0f;
                var collider = drums[3].transform.Find("Drum").GetComponent<Collider>();
                var drawn = drums[3].GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
                var first = new Dictionary<MeshRenderer, Quaternion>();
                for (float t = 0f; t < 8f; t += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    foreach (var d in drums) most = Mathf.Max(most, Vector3.Angle(d.transform.up, Vector3.up));
                    foreach (var r in drawn)
                    {
                        var turn = Quaternion.Inverse(collider.transform.rotation) * r.transform.rotation;
                        if (!first.TryGetValue(r, out var was)) first[r] = turn;
                        else apart = Mathf.Max(apart, Quaternion.Angle(was, turn));
                    }
                }
                Check("D1 an empty drum rocks", most > 4f && most < 12f, "up to " + F(most) + " degrees");
                Log("      drawn under drum 4: " + string.Join(", ", drawn.Select(r => r.name).Distinct().Take(6)) + "; collider " + collider.GetType().Name + "; the drawn parts and the collider turned apart by up to " + F(apart) + " degrees");
                yield return Shot("empty", drums[3].transform.position);

                // D2, D3: a pawn that does nothing, in the middle and by either side
                foreach (float side in new[] { 0f, 1f, 2f, -2f })
                {
                    var pawn = Put(drums[2], side);
                    float stayed = 0f, lean = 0f, high = 0f;
                    bool on = true, shot = false, near = false;
                    for (; stayed < 15f && on; stayed += Time.fixedDeltaTime)
                    {
                        yield return new WaitForFixedUpdate();
                        pawn.Go(Vector3.zero);
                        lean = Mathf.Max(lean, Vector3.Angle(drums[2].transform.up, Vector3.up));
                        float over = Vector3.Dot(pawn.At - drums[2].transform.position, drums[2].transform.up);
                        if (stayed > 1f) high = Mathf.Max(high, over);
                        on = pawn.At.y > drums[2].transform.position.y - 1.6f;
                        if (!shot && lean > 11f) { shot = true; yield return Shot("one_side" + F(side), drums[2].transform.position); }
                        if (!near && stayed > .7f) { near = true; yield return Shot("feet" + F(side), pawn.At + Vector3.down * .6f, true); }
                    }
                    string told = (on ? "still on after " : "in the water after ") + F(stayed) + " s, the drum up to " + F(lean) + " degrees, its hips up to " + F(high) + " m over the top";
                    if (side == 0f) Check("D2 idle in the middle holds a while", stayed > 5f, told);
                    else if (Mathf.Abs(side) > 1.5f) Check("D3 idle " + F(side) + " m to the side slips off", !on && stayed > .8f, told);
                    else Log("      idle " + F(side) + " m to the side: " + told);
                    Object.Destroy(pawn.go);
                    yield return new WaitForSeconds(2f);
                }

                // D4: two on one side
                {
                    Pawn a = Put(drums[4], 1.8f, -.6f), b = Put(drums[4], 1.8f, .6f);
                    float lean = 0f, high = 0f;
                    bool shot = false;
                    for (float t = 0f; t < 6f; t += Time.fixedDeltaTime)
                    {
                        yield return new WaitForFixedUpdate();
                        a.Go(Vector3.zero); b.Go(Vector3.zero);
                        lean = Mathf.Max(lean, Vector3.Angle(drums[4].transform.up, Vector3.up));
                        if (t > 1f) high = Mathf.Max(high, Mathf.Max(a.At.y, b.At.y) - drums[4].transform.position.y);
                        if (!shot && lean > 13f) { shot = true; yield return Shot("two", drums[4].transform.position); }
                    }
                    Check("D4 two on one side lean it to its stop, nobody thrown", lean > 13f && lean < (float)GardenDrumRules.MaxTilt + .5f && high < 1.2f,
                        F(lean) + " degrees, the higher hips " + F(high) + " m over its middle");
                    Object.Destroy(a.go); Object.Destroy(b.go);
                }

                // D5: across
                Time.timeScale = Quick;
                var times = new List<float>();
                int falls = 0, jumps = 0;
                float waited = 0f;
                for (int run = 0; run < Runs; run++)
                {
                    var pawn = Put(null, 0f);
                    float t = 0f, wait = 0f;
                    int on = -1;
                    bool air = false, going = false;
                    float airFor = 0f;
                    while (on < drums.Length && t < 150f)
                    {
                        yield return new WaitForFixedUpdate();
                        float dt = Time.fixedDeltaTime;
                        t += dt;
                        Vector3 here = on < 0 ? W(new Vector3(-28.2f, RoyalWaterGardenBuilder.WestLandingY, 2.5f)) : drums[on].transform.position;
                        Vector3 next = on + 1 < drums.Length ? drums[on + 1].transform.position : W(new Vector3(28.2f, RoyalWaterGardenBuilder.Upper, 6.5f));
                        Vector3 way = Flat(next - here).normalized;
                        float along = Vector3.Dot(Flat(pawn.At - here), way);
                        if (pawn.At.y < Mathf.Min(here.y, next.y) - 1.3f)
                        {
                            falls++;
                            t += 1.5f;
                            Object.Destroy(pawn.go);
                            pawn = Put(null, 0f);
                            on = -1; air = going = false;
                            continue;
                        }
                        if (air)
                        {
                            airFor += dt;
                            pawn.Go(Flat(next - pawn.At).normalized, true);
                            if (airFor > .3f && Flat(pawn.At - next).magnitude < 3f && pawn.At.y - next.y < .95f)
                            {
                                on++;
                                air = going = false;
                            }
                            else if (airFor > 1.5f) air = false;
                            continue;
                        }
                        Vector3 edge = here + way * 2.7f, far = next - way * 2.7f;
                        if (!going)
                        {
                            var ready = here + way * 1.3f;
                            var to = Flat(ready - pawn.At);
                            pawn.Go(to.magnitude > .15f ? to.normalized * Mathf.Clamp01(to.magnitude * 2f) : Vector3.zero);
                            if (to.magnitude > .45f) continue;
                            wait += dt;
                            if (Top(far, next) - Top(edge, here) < EdgeHeight || wait > 60f) going = true;
                            continue;
                        }
                        bool jump = along > 2.45f;
                        pawn.Go(jump ? way : Flat(edge + way - pawn.At).normalized, true, jump);
                        if (jump) { air = true; airFor = 0f; jumps++; }
                    }
                    waited += wait;
                    if (on >= drums.Length) times.Add(t);
                    Log("      run " + (run + 1) + ": " + (on >= drums.Length ? "across in " + F(t) + " s" : "not across") + ", waited " + F(wait) + " s, falls so far " + falls);
                    Object.Destroy(pawn.go);
                    yield return new WaitForSeconds(1f);
                }
                Check("D5 a simple runner gets across", times.Count >= Runs - 1, times.Count + " of " + Runs + (times.Count > 0 ? ", " + F(times.Average()) + " s on average" : "") +
                    ", waited " + F(waited / Runs) + " s a run, " + falls + " falls in " + jumps + " jumps");
                Time.timeScale = 1f;

                // D6: the easy way
                foreach (var d in drums) d.Calm();
                yield return new WaitForSeconds(3f);
                float left = drums.Max(d => Vector3.Angle(d.transform.up, Vector3.up));
                Check("D6 calm water: level", left < .3f, F(left) + " degrees");
            }

            // How high the floor is at a point near `at`'s height.
            static float Top(Vector3 p, Vector3 at)
            {
                float best = -1000f;
                foreach (var hit in Physics.RaycastAll(new Vector3(p.x, at.y + 1.5f, p.z), Vector3.down, 3.5f, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.collider.GetComponentInParent<ICharacterDriver>() == null) best = Mathf.Max(best, hit.point.y);
                return best;
            }

            // A pawn on a drum, `side` m north of its middle (null: on the west landing).
            Pawn Put(GardenDrumDip drum, float side, float east = 0f)
            {
                var at = drum != null ? drum.transform.position + Dir(new Vector3(east, 0f, side)) + Vector3.up * .25f
                                      : W(new Vector3(-28.2f, RoyalWaterGardenBuilder.WestLandingY + .15f, 2.5f));
                var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), at, Quaternion.LookRotation(Dir(Vector3.right)));
                var driver = go.GetComponentInChildren<ICharacterDriver>();
                if (driver is ITeamAssignable member) member.AssignTeam(Teams.White);
                // The Pawn Rush physics (this assembly does not know the ragdoll's own types).
                var body = go.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(c => c != null && c.GetType().GetProperty("PawnRushPhysics") != null);
                if (body == null) throw new InvalidOperationException("no PawnRushPhysics on the pawn");
                var physics = body.GetType().GetProperty("PawnRushPhysics");
                physics.SetValue(body, Activator.CreateInstance(physics.PropertyType));
                return new Pawn { go = go, driver = driver, hips = driver.FollowTarget.GetComponent<Rigidbody>() };
            }

            // From the way's west, a little up: the side to side lean is seen square on.
            IEnumerator Shot(string name, Vector3 at, bool close = false)
            {
                yield return null;   // WaitForEndOfFrame never comes in batch mode
                eye.transform.position = at + Dir(close ? new Vector3(-2.6f, .45f, 0f) : new Vector3(-9.5f, 3.2f, 0f));
                eye.transform.rotation = Quaternion.LookRotation(at - eye.transform.position);
                eye.fieldOfView = 55f;
                const int width = 1600, height = 900;
                eye.aspect = (float)width / height;
                var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(eye, request))
                    RenderPipeline.SubmitRenderRequest(eye, request);
                else { eye.targetTexture = texture; eye.Render(); eye.targetTexture = null; }
                var before = RenderTexture.active;
                RenderTexture.active = texture;
                var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                picture.Apply();
                RenderTexture.active = before;
                File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), picture.EncodeToJPG(88));
                Object.Destroy(picture);
                texture.Release();
                Object.Destroy(texture);
                Log("      picture " + name + ".jpg");
            }
        }
    }
}
