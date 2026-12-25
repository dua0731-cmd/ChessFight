// Pictures of the practice yard and of the tutorial in Play, always from the same places: to see a change of TU_Map.fbx in
// the game's own light and grade, before and after. Not a part of the game, so it lies outside Assets: tu_map_try.ps1 puts it
// into a test copy as Assets/Scripts/RagdollLabEditor/YardShots.cs, runs it there and takes it out again.
//   Unity.exe -batchmode -projectPath <copy> -executeMethod ChessFight.RagdollLab.Editor.YardShots.RunBatch -yardShots <tag>
// The pictures: <copy>/Logs/YardShots/<tag>_<scene>_<place>.jpg
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab.Editor
{
    [InitializeOnLoad]
    public static class YardShots
    {
        const string TagKey = "ChessFight.YardShots.Tag", SceneKey = "ChessFight.YardShots.Scene", Folder = "Logs/YardShots";
        const int Width = 1920, Height = 1080;
        static readonly string[] Scenes = { "PracticeYard", "Tutorial" };

        struct Place
        {
            public string name; public Vector3 eye, target; public float fov;
            public Place(string name, Vector3 eye, Vector3 target, float fov) { this.name = name; this.eye = eye; this.target = target; this.fov = fov; }
        }

        static readonly Place[] Places =
        {
            new Place("far", new Vector3(9.5f, 2.6f, 22f), new Vector3(24f, 2f, 48f), 32f),               // the north wall from the yard's edge
            new Place("near", new Vector3(22f, 3.2f, 40f), new Vector3(27.5f, 3f, 47f), 60f),             // the same wall as an eagle's rider sees it
            new Place("seam", new Vector3(22f, 2.1f, 42.2f), new Vector3(23.95f, 2f, 47f), 42f),          // one joint of two pieces
            new Place("top", new Vector3(20f, 9f, 40f), new Vector3(26f, 2.5f, 48f), 50f),
            new Place("north", new Vector3(4.5f, 2.6f, 19f), new Vector3(-3f, 2.6f, 48f), 60f),
            new Place("east", new Vector3(27f, 2.4f, -13f), new Vector3(53f, 1.6f, 3f), 60f),
            new Place("south", new Vector3(9.5f, 2.6f, -13.5f), new Vector3(-8f, .8f, -53f), 60f),
            new Place("west", new Vector3(-37.2f, 7.4f, -9f), new Vector3(-58f, 1.6f, -28f), 60f),
        };

        static double since;
        static int next;

        static YardShots()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (SessionState.GetString(TagKey, "") == "") return;
                if (change == PlayModeStateChange.EnteredPlayMode) { since = EditorApplication.timeSinceStartup; next = 0; EditorApplication.update += Tick; }
                if (change == PlayModeStateChange.EnteredEditMode) Begin(SessionState.GetInt(SceneKey, 0) + 1);
            };
        }

        public static void RunBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            SessionState.SetString(TagKey, args[Array.IndexOf(args, "-yardShots") + 1]);
            Directory.CreateDirectory(Folder);
            Begin(0);
        }

        static void Begin(int scene)
        {
            SessionState.SetInt(SceneKey, scene);
            since = EditorApplication.timeSinceStartup;
            EditorApplication.update += PlayWhenIdle;
        }

        static void PlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { since = now; return; }
            if (now - since < 2.0) return;
            EditorApplication.update -= PlayWhenIdle;
            int scene = SessionState.GetInt(SceneKey, 0);
            if (scene >= Scenes.Length) { Debug.Log("[YardShots] all scenes done"); EditorApplication.Exit(0); return; }
            EditorSceneManager.OpenScene("Assets/Scenes/" + Scenes[scene] + ".unity");
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
            double played = EditorApplication.timeSinceStartup - since;
            var main = Camera.main;
            if (played < 5.0) return;                                             // the pawn stands, the eagles sit on their perches
            if (main != null && next < Places.Length) { Picture(main, Places[next++]); return; }
            if (main == null && played < 60.0) return;
            EditorApplication.update -= Tick;
            Debug.Log("[YardShots] " + Scenes[SessionState.GetInt(SceneKey, 0)] + ": " + next + " pictures" + (main == null ? ", NO CAMERA" : ""));
            EditorApplication.isPlaying = false;
        }

        // Through the player's own camera, so with the scene's sky, shadows and grade. The orbit camera puts it back by itself.
        static void Picture(Camera camera, Place place)
        {
            ShaderUtil.allowAsyncCompilation = false;
            camera.transform.SetPositionAndRotation(place.eye, Quaternion.LookRotation(place.target - place.eye));
            camera.fieldOfView = place.fov;
            camera.aspect = (float)Width / Height;
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            texture.Create();
            var request = new RenderPipeline.StandardRequest { destination = texture };
            for (int i = 0; i < 2; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            var before = RenderTexture.active;
            RenderTexture.active = texture;
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
            picture.Apply();
            RenderTexture.active = before;
            string file = SessionState.GetString(TagKey, "") + "_" + Scenes[SessionState.GetInt(SceneKey, 0)] + "_" + place.name + ".jpg";
            File.WriteAllBytes(Path.Combine(Folder, file), picture.EncodeToJPG(95));
            Debug.Log("[YardShots] " + file);
            camera.ResetAspect();
            UnityEngine.Object.DestroyImmediate(picture);
            texture.Release();
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
