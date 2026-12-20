using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChessFight.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;

namespace ChessFight.PawnRush.Editor
{
    // R1083 (12-16, the user: "액자 나르는 고리 거는 구간에 가면 카메라가 뚫어서 전체가 보이게 돼"): where the follow
    // camera (OrbitCamera) ends up inside a wall of the portrait gallery's grey box. Edit mode, the section built at its
    // reference pose: a body (hips) stood on every floor a pawn can stand on (a 1 m grid, every level; 0.25 m in the workshop's wall doors), standing and at a
    // jump's top, the camera turned all round (yaw 16 x pitch 6) at the round's numbers (6 m back, 0.2 m sphere, 0.45 m
    // shoulder, 0.6 m look height, 0.3 m near plane, 60 degrees), placed the old way (before R1083) and the new way
    // (OrbitCamera.Pivot / Free), steady state. Counted: the camera's eye inside a collider; a near plane corner inside one
    // (the wall's face is clipped away and the inside shows). Results: Logs/PortraitGalleryValidation/camera.txt.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.PortraitGalleryCameraScan.RunBatch
    //   (Tools/Run-PortraitGallery.ps1 -Camera)
    public static class PortraitGalleryCameraScan
    {
        const string Folder = "Logs/PortraitGalleryValidation", Report = "camera.txt";
        const float Reach = 6f, Radius = .2f, Shoulder = .45f, LookHeight = .6f, Near = .3f, Fov = 60f, Aspect = 16f / 9f;
        const float Hips = .75f, Jump = 1.1f;

        static readonly RaycastHit[] hits = new RaycastHit[16];
        static readonly Collider[] inside = new Collider[8], found = new Collider[8];

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        [MenuItem("ChessFight/Pawn Rush/Validate/Portrait Gallery camera scan", false, 214)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            var log = new StringBuilder();
            int bad = 0;
            try { bad = Run(log); }
            catch (Exception e) { log.AppendLine("FAIL run: " + e); bad = -1; }
            File.WriteAllText(Path.Combine(Folder, Report), log.ToString());
            Debug.Log("[PortraitGalleryCameraScan] " + log);
            if (Application.isBatchMode) EditorApplication.Exit(bad == 0 ? 0 : 1);
        }

        static bool InWall(Vector3 p)
        {
            int n = Physics.OverlapSphereNonAlloc(p, .01f, inside, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!CameraSeeThrough.Skips(inside[i])) return true;
            return false;
        }

        sealed class Tally
        {
            public int eye, corner;
            public readonly Dictionary<string, int> places = new Dictionary<string, int>();
            public void Add(Vector3 body, bool eyeIn, bool cornerIn)
            {
                if (!eyeIn && !cornerIn) return;
                if (eyeIn) eye++; else corner++;
                // the place: a 2 m cell of the section (x, level, z)
                string key = (eyeIn ? "eye " : "corner ") + "x " + F(Mathf.Floor(body.x / 2f) * 2f) + " y " + F(Mathf.Round(body.y - Hips)) + " z " + F(Mathf.Floor(body.z / 2f) * 2f);
                places.TryGetValue(key, out int c);
                places[key] = c + 1;
            }
        }

        static int Run(StringBuilder log)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PortraitGalleryValidation.SectionPrefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            B.Build(go.GetComponent<PortraitGallerySection>());
            Physics.SyncTransforms();
            log.AppendLine("R1083 portrait gallery follow-camera scan (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) +
                           "). Edit mode, reference pose, steady state; not a play test.");

            // The bodies: every floor top with 1.8 m free above it (a pawn fits) - a 1 m grid over the section, 0.25 m in
            // the workshop's east and west wall doors (the frames' hanging places and store doors).
            var bodies = new List<Vector3>();
            var down = new RaycastHit[32];
            foreach (var (x0, x1, z0, z1, step) in new[] { (-16f, 16f, -2f, B.ExitZ + 2f, 1f), (9f, 12.5f, 14f, 36.5f, .25f), (-12.5f, -9f, 14f, 36.5f, .25f) })
            for (float x = x0; x <= x1; x += step)
                for (float z = z0; z <= z1; z += step)
                {
                    int n = Physics.RaycastNonAlloc(new Vector3(x, B.CeilY + 5f, z), Vector3.down, down, B.CeilY + 7f, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                    {
                        var top = down[i].point;
                        if (down[i].normal.y < .7f) continue;
                        if (Physics.CheckCapsule(top + Vector3.up * .45f, top + Vector3.up * 1.4f, .35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        bodies.Add(top + Vector3.up * Hips);
                    }
                }
            log.AppendLine("bodies: " + bodies.Count + " (standing; each also at a jump's top when it fits)");

            var old = new Tally();
            var now = new Tally();
            int views = 0;
            foreach (var stand in bodies)
                for (int lift = 0; lift < 2; lift++)
                {
                    var body = stand + Vector3.up * (lift * Jump);
                    if (lift == 1 && Physics.CheckSphere(body + Vector3.up * .3f, .35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var focus = body + Vector3.up * LookHeight;
                    for (int yi = 0; yi < 16; yi++)
                        for (int pi = 0; pi < 6; pi++)
                        {
                            var rot = Quaternion.Euler(-30f + pi * 20f, yi * 22.5f, 0f);
                            var back = rot * Vector3.back;
                            var side = rot * Vector3.right * Shoulder;
                            views++;

                            // before R1083: the pivot unchecked, at least 0.3 m back
                            var p0 = focus + side;
                            var a0 = p0 + back * Mathf.Max(.3f, OrbitCamera.Free(p0, back, Reach, Radius, null, hits));
                            old.Add(body, InWall(a0), CornerIn(a0, rot, Near));

                            var p1 = OrbitCamera.Pivot(body, focus, side, Radius, null, hits);
                            float allowed = OrbitCamera.Rest(p1, back, Reach, Radius, null, hits, found, body, rot * Vector3.right);   // R1127 ② ③
                            var a1 = p1 + back * Mathf.Min(Mathf.Max(.3f, allowed), allowed);
                            now.Add(body, InWall(a1), CornerIn(a1, rot, OrbitCamera.NearFor(a1, Near, Fov, Aspect, null, found)));
                        }
                }
            log.AppendLine("views: " + views);
            Write(log, "before R1083", old, views);
            Write(log, "now", now, views);
            return now.eye;
        }

        static bool CornerIn(Vector3 eye, Quaternion rot, float near)
        {
            float h = near * Mathf.Tan(Fov * .5f * Mathf.Deg2Rad), w = h * Aspect;
            var c = eye + rot * Vector3.forward * near;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    if (InWall(c + rot * new Vector3(sx * w, sy * h, 0f))) return true;
            return false;
        }

        static void Write(StringBuilder log, string name, Tally t, int views)
        {
            log.AppendLine("");
            log.AppendLine("== " + name + ": eye inside a collider " + t.eye + " views (" + F(100.0 * t.eye / Math.Max(1, views)) +
                           " %), only a near-plane corner inside " + t.corner + " (" + F(100.0 * t.corner / Math.Max(1, views)) + " %)");
            var list = new List<KeyValuePair<string, int>>(t.places);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            foreach (string kind in new[] { "eye ", "corner " })
            {
                int shown = 0;
                foreach (var e in list)
                    if (e.Key.StartsWith(kind, StringComparison.Ordinal) && shown++ < 25) log.AppendLine("   " + e.Value + "  " + e.Key);
            }
        }
    }
}
