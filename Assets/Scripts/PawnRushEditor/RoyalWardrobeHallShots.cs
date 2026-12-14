using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using N = ChessFight.PawnRush.RoyalWardrobeBuilder.Names;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1061: pictures of the royal wardrobe's hall as a room (RoyalWardrobeBuilder.Hall.cs), for the test copy in batch mode:
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalWardrobeHallShots.RunBatch
    // (no -quit, no -nographics; Tools/Run-WardrobeCopy.ps1 -Method 'RoyalWardrobeHallShots.RunBatch' -Results
    // 'RoyalWardrobeHall' -Report 'hall.txt'). Edit mode: the section built in an empty scene (every mover in its rest pose),
    // the validation's sun and sky, the roof on as in a round; then the views below - from where pawns stand, the same room
    // with the course switched off, the walls straight on, and the plan with the ceiling off. With the pictures it notes
    // how much the dressing is (parts, meshes, triangles). Pictures and notes: Logs/RoyalWardrobeHall. Not a check: the
    // checks are RoyalWardrobeValidation's (E10).
    public static class RoyalWardrobeHallShots
    {
        const string Folder = "Logs/RoyalWardrobeHall";
        static readonly StringBuilder notes = new StringBuilder();
        static Camera cam;
        static Transform frame, content;

        struct View
        {
            public string Name;
            public Vector3 Eye, Target, Up;
            public float Field;
            public bool Flat, Bare, Open;
            public int Width, Height;
        }

        // From a place, looking at a place. `bare`: the course switched off, the room alone.
        static View Look(string name, Vector3 eye, Vector3 target, float field, bool bare = false) =>
            new View { Name = name, Eye = eye, Target = target, Up = Vector3.up, Field = field, Bare = bare, Width = 1536, Height = 1024 };

        // A wall straight on (no perspective), the room alone: `half` metres up and down from the eye.
        static View Straight(string name, Vector3 eye, Vector3 target, float half) =>
            new View { Name = name, Eye = eye, Target = target, Up = Vector3.up, Field = half, Flat = true, Bare = true, Width = 1536, Height = 1024 };

        // From straight above, north up, the roof and the ceiling off: `half` metres either way from z.
        static View Plan(string name, float z, float half, bool bare) =>
            new View { Name = name, Eye = new Vector3(0f, 120f, z), Target = new Vector3(0f, 0f, z), Up = Vector3.forward, Field = half, Flat = true, Bare = bare, Open = true, Width = 1024, Height = 1536 };

        static readonly View[] Views =
        {
            Look("01_from_the_doorway", new Vector3(0f, 1.5f, 1.2f), new Vector3(0f, 10f, 45f), 78f),
            Look("02_from_the_fork", new Vector3(0f, 9.4f, 14.5f), new Vector3(0f, 10f, 70f), 78f),
            Look("03_east_lane_to_the_west_wall", new Vector3(7.5f, 9f, 30f), new Vector3(-15f, 12f, 44f), 72f),
            Look("04_west_lane_along_the_wall", new Vector3(-7.5f, 9f, 20f), new Vector3(-13f, 12f, 60f), 72f),
            Look("05_on_the_shears", new Vector3(0f, 9.2f, 92.1f), new Vector3(0f, 12f, 143.7f), 78f),
            Look("06_gallery_and_upper_order", new Vector3(2f, 21f, 119.7f), new Vector3(-15f, 21f, 128.7f), 62f),
            Look("07_from_the_board", new Vector3(0f, 14f, 141.7f), new Vector3(0f, 19f, 186.7f), 80f),
            // The robe chamber, its maids and the ironing board (R1062).
            Look("30_maids_from_the_table", new Vector3(0f, 9.2f, 120.2f), new Vector3(0f, 13f, 131.4f), 88f),
            Look("31_east_maid_close", new Vector3(2f, 14f, 121.7f), new Vector3(17.4f, 10f, 131.4f), 64f),
            Look("32_maid_face_and_bottle", new Vector3(6.6f, 13.2f, 126.7f), new Vector3(15f, 11.6f, 131.4f), 50f),
            Look("33_rail_1_from_above", new Vector3(0f, 27f, 115.7f), new Vector3(0f, 9f, 133.7f), 78f),
            Look("34_board_from_its_south_end", new Vector3(0f, 14.6f, 139.3f), new Vector3(0f, 12.4f, 159.7f), 76f),
            Look("35_board_from_above", new Vector3(15f, 29f, 133.7f), new Vector3(0f, 12f, 152.2f), 60f),
            Look("36_rail_2_and_its_maids", new Vector3(0f, 14f, 160.7f), new Vector3(0f, 18f, 173f), 88f),
            Look("37_chamber_from_its_corner", new Vector3(-21f, 24f, 125.7f), new Vector3(6f, 9f, 173f), 72f),
            Look("38_chamber_west_wall", new Vector3(0f, 14f, 151.7f), new Vector3(-24f, 13f, 149.7f), 80f),
            Look("39_nave_into_the_chamber", new Vector3(0f, 9.4f, 106.1f), new Vector3(0f, 14f, 153.7f), 80f),
            Look("40_maid_from_behind", new Vector3(22f, 12f, 121.7f), new Vector3(15f, 9f, 131.4f), 70f),
            Look("41_robe_of_rail_1", new Vector3(3.5f, 9.6f, 121.3f), new Vector3(0f, 9.4f, 125.3f), 55f),
            // The gown on the ironing board (R1064).
            new View { Name = "42_gown_from_straight_above", Eye = new Vector3(0f, 23f, 152.2f), Target = new Vector3(0f, 0f, 152.2f), Up = Vector3.forward, Field = 15f, Flat = true, Open = true, Width = 1024, Height = 1536 },
            Look("43_gown_from_over_the_nose", new Vector3(0f, 18.5f, 166.7f), new Vector3(0f, 12f, 150.7f), 72f),
            Look("44_gown_hanging_down_the_east_side", new Vector3(15f, 13.5f, 142.7f), new Vector3(8.6f, 10.6f, 150.7f), 62f),
            Look("45_gown_bodice_and_sleeves", new Vector3(0f, 16.5f, 154.2f), new Vector3(0f, 12f, 161.2f), 64f),
            // The lanes as the user had them on 12-15 (R1101): the hat boxes, the staff chest, the east scepter.
            Look("46_hat_boxes_west", new Vector3(-7.5f, 10.2f, 33f), new Vector3(-7.5f, 7f, 47f), 70f),
            Look("47_hat_boxes_east_from_the_side", new Vector3(1.5f, 12f, 36f), new Vector3(7.5f, 7f, 43f), 70f),
            Look("48_staff_chest_from_above", new Vector3(-1.5f, 17f, 47f), new Vector3(-7.5f, 6.5f, 53.6f), 62f),
            Look("49_staff_chest_from_the_tray", new Vector3(-6f, 7f, 50f), new Vector3(-10f, 7.2f, 57f), 80f),
            Look("50_east_scepter", new Vector3(7.5f, 10.5f, 53f), new Vector3(7.5f, 7f, 62f), 72f),
            Look("08_gate", new Vector3(0f, 18.6f, 173.7f), new Vector3(0f, 22f, 186.7f), 78f),
            Look("09_ceiling", new Vector3(0f, 10f, 92.1f), new Vector3(0f, 30f, 118.7f), 85f),
            Look("10_back_to_the_doorway", new Vector3(0f, 12f, 45f), new Vector3(0f, 14f, 0f), 78f),
            Look("11_floor_under_the_shears", new Vector3(0f, 9.5f, 84.5f), new Vector3(0f, 0f, 104.1f), 78f),
            Look("12_wardrobe_bay_close", new Vector3(-5f, 9f, 74f), new Vector3(-15f, 9f, 76.4f), 62f),
            Look("13_alcove_close", new Vector3(-6.5f, 20.4f, 74.5f), new Vector3(-15f, 20.6f, 76.4f), 58f),
            Look("14_window_close", new Vector3(-6.5f, 20.4f, 65.5f), new Vector3(-15f, 20.6f, 67.4f), 58f),
            Look("15_chandeliers", new Vector3(6f, 21f, 52f), new Vector3(0f, 27f, 70f), 70f),
            Look("16_terraces_west_wall", new Vector3(-6f, 1.5f, 3f), new Vector3(-15f, 6f, 9f), 78f),
            Look("20_room_alone_from_the_doorway", new Vector3(0f, 1.5f, 1.2f), new Vector3(0f, 12f, 60f), 78f, true),
            Look("21_room_alone_long_view", new Vector3(0f, 12f, 20f), new Vector3(0f, 14f, 186.7f), 70f, true),
            Look("22_room_alone_north_end", new Vector3(0f, 14f, 143.7f), new Vector3(0f, 18f, 186.7f), 72f, true),
            Straight("23_west_wall_straight_on", new Vector3(8f, 15.2f, 72f), new Vector3(-15f, 15.2f, 72f), 15.6f),
            Straight("24_west_wall_by_the_terraces", new Vector3(8f, 15.2f, 23f), new Vector3(-15f, 15.2f, 23f), 15.6f),
            Straight("25_north_wall_straight_on", new Vector3(0f, 15.2f, 153.7f), new Vector3(0f, 15.2f, 186.7f), 15.6f),
            Straight("26_south_wall_straight_on", new Vector3(0f, 15.2f, 30f), new Vector3(0f, 15.2f, 0f), 15.6f),
            Plan("27_plan_south", 51f, 52f, false),
            Plan("28_plan_north", 145.7f, 42f, false),
            Plan("29_plan_chamber", 154.7f, 34f, false),
            Plan("51_plan_lanes", 51f, 24f, false),
        };

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Wardrobe hall pictures", false, 211)]
        public static void RunBatch()
        {
            int code = 1;
            notes.Clear();
            Directory.CreateDirectory(Folder);
            try
            {
                Run();
                code = 0;
            }
            catch (Exception e) { Note("FAIL: " + e); }
            File.WriteAllText(Path.Combine(Folder, "hall.txt"), notes.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        static void Note(string line)
        {
            notes.AppendLine(line);
            Debug.Log("[RoyalWardrobeHall] " + line);
        }

        static void Run()
        {
            Note("R1061 royal wardrobe, pictures of the hall (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), Edit mode, every mover in its rest pose. Not a check.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalWardrobeValidation.SectionPrefab);
            if (prefab == null) throw new InvalidOperationException("no section prefab at " + RoyalWardrobeValidation.SectionPrefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var wardrobe = go.GetComponent<RoyalWardrobeSection>();
            if (wardrobe == null) throw new InvalidOperationException("the prefab has no RoyalWardrobeSection");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            RoyalWardrobeBuilder.Build(wardrobe);
            Note("built in " + watch.ElapsedMilliseconds + " ms (the first time: the hall's meshes are made)");
            frame = go.transform;
            content = frame.Find(RoyalWardrobeSection.ContentName);
            if (content == null) throw new InvalidOperationException("the wardrobe did not build its " + RoyalWardrobeSection.ContentName);
            Count();

            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.15f;
            DynamicGI.UpdateEnvironment();
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.color = Color.white;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -25f, 0f);
            RenderSettings.sun = sun;

            // Two pawn-sized figures to tell the size by: at the doorway and on the last platform.
            foreach (var at in new[] { new Vector3(2.2f, 0f, 4f), new Vector3(2.2f, 16.8f, 160f) })
            {
                var figure = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                figure.name = "Pawn-sized figure (pictures only)";
                Object.DestroyImmediate(figure.GetComponent<Collider>());
                figure.transform.position = frame.TransformPoint(at + Vector3.up * .51f);
                figure.transform.localScale = new Vector3(.5f, .51f, .5f);
            }

            cam = new GameObject("Capture camera").AddComponent<Camera>();
            cam.enabled = false;
            cam.nearClipPlane = .1f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.Skybox;
            string only = Argument("-hallShot");
            foreach (var view in Views)
                if (only == null || view.Name.StartsWith(only, StringComparison.Ordinal)) Capture(view);
            Object.DestroyImmediate(cam.gameObject);
        }

        static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        // How much the dressing is.
        static void Count()
        {
            var hall = content.Find(N.Hall);
            if (hall == null) throw new InvalidOperationException("no '" + N.Hall + "' under the content");
            var meshes = new HashSet<Mesh>();
            int parts = 0, colliders = hall.GetComponentsInChildren<Collider>(true).Length;
            long triangles = 0, points = 0, own = 0;
            foreach (var filter in hall.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (mesh == null) continue;
                parts++;
                long t = 0;
                for (int s = 0; s < mesh.subMeshCount; s++) t += mesh.GetIndexCount(s) / 3;
                triangles += t;
                points += mesh.vertexCount;
                if (meshes.Add(mesh)) own += t;
            }
            int others = 0;
            foreach (var renderer in content.GetComponentsInChildren<MeshRenderer>(true))
                if (!renderer.transform.IsChildOf(hall)) others++;
            Note("the hall's dressing: " + parts + " parts of " + meshes.Count + " meshes, " + triangles + " triangles and " + points + " points drawn (" + own +
                 " triangles in the meshes themselves), " + colliders + " colliders; the course beside it has " + others + " renderers");
        }

        // The course switched off (or on again): everything under the content but the hall's dressing and the shell.
        static void Bare(bool on)
        {
            foreach (Transform child in content)
            {
                string name = child.name;
                bool room = name == N.Hall || name == N.HallFloor || name == "RW roof" || name.StartsWith("RW wall", StringComparison.Ordinal) || name.Contains("lintel");
                if (!room) child.gameObject.SetActive(!on);
            }
        }

        // The roof and the ceiling's dressing off (or on again).
        static void Open(bool on)
        {
            var roof = content.Find("RW roof");
            if (roof != null) roof.gameObject.SetActive(!on);
            var ceiling = content.Find(N.Hall + "/" + N.HallCeiling);
            if (ceiling != null) ceiling.gameObject.SetActive(!on);
        }

        static void Capture(View view)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Note("NOT RUN: picture " + view.Name + " (no graphics device)"); return; }
            Bare(view.Bare);
            Open(view.Open);
            cam.transform.position = frame.TransformPoint(view.Eye);
            cam.transform.rotation = Quaternion.LookRotation(frame.TransformPoint(view.Target) - frame.TransformPoint(view.Eye), frame.TransformDirection(view.Up));
            cam.orthographic = view.Flat;
            if (view.Flat) cam.orthographicSize = view.Field;
            else cam.fieldOfView = view.Field;
            cam.aspect = (float)view.Width / view.Height;
            var texture = new RenderTexture(view.Width, view.Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    if (!RenderPipeline.SupportsRenderRequest(cam, request)) { Note("NOT RUN: picture " + view.Name + " (render request unsupported)"); return; }
                    RenderPipeline.SubmitRenderRequest(cam, request);
                }
                else
                {
                    cam.targetTexture = texture;
                    cam.Render();
                    cam.targetTexture = null;
                }
                RenderTexture.active = texture;
                picture = new Texture2D(view.Width, view.Height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, view.Width, view.Height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(Folder, view.Name + ".png"), picture.EncodeToPNG());
                Note("picture " + view.Name + ".png");
            }
            finally
            {
                Bare(false);
                Open(false);
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }
    }
}
