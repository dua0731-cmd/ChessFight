using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using ChessFight.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush.Editor
{
    // R1098 (2026-12-17): the royal clock tower's own light (RoyalClockTowerLighting) walked through in Play, the shared
    // walk's way (ZoneLightWalk, R734) on the real section: an empty scene with a sun, a sky ambient and the round's far
    // fog; the section prefab placed, dressed and lit as in a round; a camera (MainCamera) runs the route at a pawn's 7 m/s
    // from 60 m south of the yard - the yard, in at the door, over the pendulum pit, up to the machine room and the bell
    // loft, out over the louvres' top onto the top, down past the dial onto the bridge and 40 m on - then stands, is thrown
    // back into the machine room (a respawn), and thrown far away. Every frame the sun, the ambient light (up and level)
    // and the haze are read after the mixer; the largest change in a sixtieth of a second must stay under the shared walk's
    // limits (no jump at the door, at the louvres' top-out or at the section's edge), the inside share must reach 1 inside
    // and 0 on the top and the bridge, both shafts and the lens glint must have been drawn somewhere on the way, and with
    // the camera far away the scene's own light must be back exactly. Pictures of the light are RoyalClockTowerPlayShots'
    // (-ctLit). Not a play test with people and not online; run it on the copy, never in the user's open Editor:
    //   Tools/Run-RoyalClockTower.ps1 -LightWalk
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalClockTowerLightWalk.RunPlayBatch
    // Report: Logs/RoyalClockTowerValidation/light_walk.txt.
    [InitializeOnLoad]
    public static class RoyalClockTowerLightWalk
    {
        const string ActiveKey = "ChessFight.R1098.LightWalk.Active", CodeKey = "ChessFight.R1098.LightWalk.Code";

        static string Folder => Path.Combine(Directory.GetCurrentDirectory(), "Logs", "RoyalClockTowerValidation");

        static RoyalClockTowerLightWalk()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Clock Tower Light Walk (Play)", false, 218)]
        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(CodeKey, 1);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode) new GameObject("Clock tower light walk").AddComponent<Walker>();
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(ActiveKey);
                if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
            }
        }

        static void Done(string report, bool pass)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "light_walk.txt"), report);
            Debug.Log("[RoyalClockTowerLightWalk]\n" + report);
            SessionState.SetInt(CodeKey, pass ? 0 : 1);
            EditorApplication.isPlaying = false;
        }

        sealed class Walker : MonoBehaviour
        {
            const float Speed = 7f;
            // The shared walk's limits (ZoneLightWalk): the most that may change in a sixtieth of a second.
            const float MaxIntensityStep = .03f, MaxColourStep = .02f, MaxAmbientStep = .02f, MaxTurnStep = 1.5f, MaxFogStep = .03f;

            // The route in the section's frame (RoyalClockTowerBuilder's coordinates): where a following camera goes.
            static readonly (string what, Vector3 at)[] Route =
            {
                ("60 m south of the yard", new Vector3(0f, 3f, -60f)),
                ("the clock yard", new Vector3(2f, 3f, 8f)),
                ("in at the door", new Vector3(4f, 2.6f, 20f)),
                ("over the east causeway", new Vector3(3f, 2.6f, 30f)),
                ("round the weight wall's end", new Vector3(0f, 2.6f, 50f)),
                ("the west causeway", new Vector3(-3f, 2.6f, 30f)),
                ("the stair", new Vector3(-9f, 6f, 21f)),
                ("the machine room", new Vector3(-4f, 12f, 30f)),
                ("the oil store's roof", new Vector3(-12f, 15.5f, 48f)),
                ("the bell loft", new Vector3(-9f, 20.5f, 34f)),
                ("the bell frame's south beam", new Vector3(0f, 20.5f, 23f)),
                ("up the louvres", new Vector3(6f, 21f, 20f)),
                ("onto the top", new Vector3(6f, 25f, 22f)),
                ("over the noon chime hammers", new Vector3(0f, 25f, 50f)),
                ("down the dial", new Vector3(-4f, 18f, 58f)),
                ("the bridge", new Vector3(0f, 11f, 68f)),
                ("40 m past the exit", new Vector3(0f, 11f, 114f)),
            };

            readonly StringBuilder report = new StringBuilder();
            int failures;
            Light sun;
            Camera cam;
            Transform frame;
            RoyalClockTowerLighting lit;
            readonly System.Collections.Generic.List<MeshRenderer> lights = new System.Collections.Generic.List<MeshRenderer>();
            SphericalHarmonicsL2 baseProbe;
            Quaternion baseWay;

            float lastIntensity, lastFogStart, lastFogEnd;
            Color lastColour, lastUp, lastLevel, lastFog;
            Quaternion lastWay;
            float stepIntensity, stepColour, stepAmbient, stepTurn, stepFog;
            float mostInside, leastInsideOnTop = 1f, leastInsideOnBridge = 1f;
            bool sawLouvres, sawDoor, sawGlint;

            IEnumerator Start()
            {
                Application.targetFrameRate = 60;
                QualitySettings.vSyncCount = 0;
                report.AppendLine("Royal clock tower light walk (R1098): the section's own light, a camera along the route at 7 m/s.");

                sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(52f, -30f, 0f);
                sun.intensity = 1.2f;
                sun.color = new Color(1f, .97f, .92f);
                sun.shadows = LightShadows.Soft;
                RenderSettings.sun = sun;
                baseWay = sun.transform.rotation;
                RenderSettings.ambientMode = AmbientMode.Skybox;
                baseProbe = ZoneLight.Gradient(new Color(.42f, .5f, .62f), new Color(.38f, .4f, .42f), new Color(.2f, .19f, .17f));
                RenderSettings.ambientProbe = baseProbe;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogStartDistance = ZoneLight.NoFogStart;
                RenderSettings.fogEndDistance = ZoneLight.NoFogEnd;
                RenderSettings.fogColor = new Color(.5f, .5f, .5f);

                cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
                cam.nearClipPlane = .1f;
                cam.farClipPlane = 800f;
                cam.transform.position = new Vector3(0f, 3f, -400f);

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalClockTowerValidation.SectionPrefab);
                if (prefab == null) { Check(false, "the section prefab at " + RoyalClockTowerValidation.SectionPrefab); Finish(); yield break; }
                var placed = Instantiate(prefab);
                // The models hang in the dressing's Start, the light a frame later.
                for (int i = 0; i < 30 && lit == null; i++)
                {
                    yield return null;
                    lit = placed.GetComponentInChildren<RoyalClockTowerLighting>(true);
                }
                Check(lit != null, "the dressing added the tower's light (RoyalClockTowerLighting)");
                if (lit == null) { Finish(); yield break; }
                frame = lit.transform;
                for (int i = 0; i < 10; i++) yield return null;
                // The shafts hang under the light's rig, the glint's faces under the pendulum's pivot: the whole section.
                foreach (var r in placed.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name.StartsWith("Clock tower shaft", System.StringComparison.Ordinal)
                        || r.name.StartsWith("Clock tower lens glint", System.StringComparison.Ordinal)) lights.Add(r);
                report.AppendLine("light renderers found: " + lights.Count + " (2 shafts, 2 glint faces expected)");
                Read(true);

                Reset();
                cam.transform.position = frame.TransformPoint(Route[0].at);
                for (int i = 1; i < Route.Length; i++)
                    yield return Leg(Route[i - 1].at, Route[i].at);
                Steps("the route, from 60 m south of the yard to 40 m past the exit");
                yield return Stand("stand past the exit (4 s)", 4f);

                Check(mostInside > .97f, "inside the walls the inside look is whole (most " + F(mostInside) + ")");
                Check(leastInsideOnTop < .05f, "on the top (open bell-cote) the outside look takes over (inside " + F(leastInsideOnTop) + ")");
                Check(leastInsideOnBridge < .02f, "on the bridge the outside look (inside " + F(leastInsideOnBridge) + ")");
                Check(sawLouvres, "the louvres' shaft was drawn on the way");
                Check(sawDoor, "the door's shaft was drawn on the way");
                Check(sawGlint, "the lens glint was drawn on the way");

                Reset();
                cam.transform.position = frame.TransformPoint(new Vector3(-4f, 12f, 30f));   // thrown back into the machine room
                yield return Stand("a respawn: the camera thrown into the machine room (3 s)", 3f);
                Check(lit.Weight > .99f && lit.InsideShare > .99f, "after the respawn the inside look is whole (W " + F(lit.Weight) + ", k " + F(lit.InsideShare) + ")");
                Reset();
                cam.transform.position = frame.TransformPoint(new Vector3(0f, 3f, -300f));
                yield return Stand("thrown far away (4 s)", 4f);
                CheckBack("far from the tower, the scene's own light is back");
                Finish();
            }

            void Finish()
            {
                report.AppendLine(failures == 0 ? "RESULT: PASS" : "RESULT: FAIL (" + failures + ")");
                Done(report.ToString(), failures == 0);
            }

            IEnumerator Leg(Vector3 from, Vector3 to)
            {
                float length = Vector3.Distance(from, to), gone = 0f;
                while (gone < length)
                {
                    yield return null;   // the reading is of the frame before (batch mode), the same lag throughout
                    float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
                    Read(false);
                    Watch();
                    gone = Mathf.Min(length, gone + Speed * Mathf.Min(dt, .05f));
                    cam.transform.position = frame.TransformPoint(Vector3.Lerp(from, to, gone / Mathf.Max(length, 1e-3f)));
                    cam.transform.rotation = Quaternion.LookRotation(frame.rotation * (to - from).normalized + Vector3.down * .2f, Vector3.up);
                }
            }

            IEnumerator Stand(string what, float seconds)
            {
                Reset();
                float until = Time.realtimeSinceStartup + seconds;
                while (Time.realtimeSinceStartup < until)
                {
                    yield return null;
                    Read(false);
                }
                Steps(what);
            }

            // The inside share where it should be whole or none, and whether the shafts and the glint were drawn.
            void Watch()
            {
                var p = frame.InverseTransformPoint(cam.transform.position);
                mostInside = Mathf.Max(mostInside, lit.InsideShare);
                if (p.y > RoyalClockTowerBuilder.TopY + 2.5f && p.z > 30f && p.z < 50f) leastInsideOnTop = Mathf.Min(leastInsideOnTop, lit.InsideShare);
                if (p.z > 64f && p.z < 74f) leastInsideOnBridge = Mathf.Min(leastInsideOnBridge, lit.InsideShare);
                foreach (var r in lights)
                {
                    if (r == null || !r.enabled) continue;
                    if (r.name == "Clock tower shaft (louvres)") sawLouvres = true;
                    else if (r.name == "Clock tower shaft (door)") sawDoor = true;
                    else if (r.name.StartsWith("Clock tower lens glint", System.StringComparison.Ordinal)) sawGlint = true;
                }
            }

            void Read(bool first)
            {
                var got = new Color[2];
                RenderSettings.ambientProbe.Evaluate(new[] { Vector3.up, Vector3.forward }, got);
                var way = sun.transform.rotation;
                if (!first)
                {
                    float k = (1f / 60f) / Mathf.Max(Time.unscaledDeltaTime, 1f / 240f);
                    stepIntensity = Mathf.Max(stepIntensity, k * Mathf.Abs(sun.intensity - lastIntensity));
                    stepColour = Mathf.Max(stepColour, k * Diff(sun.color, lastColour));
                    stepAmbient = Mathf.Max(stepAmbient, k * Mathf.Max(Diff(got[0], lastUp), Diff(got[1], lastLevel)));
                    stepTurn = Mathf.Max(stepTurn, k * Quaternion.Angle(way, lastWay));
                    float seen = 0f;
                    foreach (float d in HazeAt)
                        seen = Mathf.Max(seen, Mathf.Abs(Haze(d, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance)
                                                         - Haze(d, lastFogStart, lastFogEnd)));
                    stepFog = Mathf.Max(stepFog, k * Mathf.Max(Diff(RenderSettings.fogColor, lastFog), seen));
                }
                lastIntensity = sun.intensity;
                lastColour = sun.color;
                lastUp = got[0];
                lastLevel = got[1];
                lastWay = way;
                lastFog = RenderSettings.fogColor;
                lastFogStart = RenderSettings.fogStartDistance;
                lastFogEnd = RenderSettings.fogEndDistance;
            }

            static readonly float[] HazeAt = { 10f, 30f, 100f, 250f };

            static float Haze(float d, float start, float end) => Mathf.Clamp01((d - start) / Mathf.Max(.1f, end - start));

            void Reset() { stepIntensity = stepColour = stepAmbient = stepTurn = stepFog = 0f; }

            void Steps(string what)
            {
                report.AppendLine(what + ": largest change per 1/60 s - sun strength " + F(stepIntensity) + ", sun colour " + F(stepColour)
                                  + ", ambient " + F(stepAmbient) + ", sun turn " + F(stepTurn) + " deg, haze " + F(stepFog));
                Check(stepIntensity <= MaxIntensityStep && stepColour <= MaxColourStep && stepAmbient <= MaxAmbientStep
                      && stepTurn <= MaxTurnStep && stepFog <= MaxFogStep, "  no jump in " + what);
            }

            void CheckBack(string what)
            {
                bool back = RenderSettings.ambientProbe == baseProbe && Mathf.Abs(sun.intensity - 1.2f) < 1e-5f
                            && Quaternion.Angle(sun.transform.rotation, baseWay) < .01f
                            && Mathf.Abs(RenderSettings.fogStartDistance - ZoneLight.NoFogStart) < .01f
                            && RenderSettings.ambientMode == AmbientMode.Skybox && lit.Weight == 0f;
                Check(back, what);
            }

            void Check(bool ok, string what)
            {
                report.AppendLine((ok ? "PASS: " : "FAIL: ") + what.Trim());
                if (!ok) failures++;
            }

            static float Diff(Color x, Color y) => Mathf.Max(Mathf.Abs(x.r - y.r), Mathf.Max(Mathf.Abs(x.g - y.g), Mathf.Abs(x.b - y.b)));

            static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);
        }
    }
}
