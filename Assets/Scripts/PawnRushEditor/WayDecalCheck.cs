using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // The way's gold chevrons on every map that has them (WayDecalBox, 2026-12-22): on the floor, not on who stands there.
    // Play in an empty scene, each section prefab placed in turn and given a moment; then, with time held, at every chevron:
    //  - from straight above, the pixels it paints with the box it has and with the old one (1.2 m deep, level): "floor" is
    //    the share of the old picture that is left. A floor that lies out of the box shows as a low share.
    //  - with a stand-in body (a capsule 1.4 m high) on it, seen from the side: the share of the body painted, old and now
    //    (at most 2 % on the level, 4 % on a ramp or stair, 8 % on the stables' bales, whose steps are 0.55 m).
    // A chevron cut by something standing Standing or more over the floor there (a sill, a coping, a cart, a step) is only
    // listed: that is what the thin box is for. A floor merely modelled a little higher than its line fails.
    // Every slope and stair is gone over closely (WayDecalFlow.Ahead, time held): each chevron on one, every Close m of its
    // flow, the floor only. The user 12-22, a chevron cut off on the gallery's stair: "계단에서 데칼을 넣으면 사진과 같이 씹혀서";
    // three moments had not met it.
    // The flowing chevrons are measured at a few moments along their lines. Pictures before and after: each map's first
    // chevron with a body on it, then with the game's pawn and (the menagerie) its crocodile, and every cut one. Offline, nobody in it; nothing in the project is changed.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.WayDecalCheck.RunBatch
    //         -logFile <file> [-wdMaps RoyalMenagerie,KnightStables]
    // Results: Logs/WayDecals/waydecals.txt and *.png. Run it on the copy (Tools/Run-WayDecals.ps1).
    [InitializeOnLoad]
    public static class WayDecalCheck
    {
#if CF_URP
        const string ActiveKey = "ChessFight.WayDecals.Play", ExitKey = "ChessFight.WayDecals.Exit", MapsKey = "ChessFight.WayDecals.Maps",
                     FailKey = "ChessFight.WayDecals.Fail";
        const string Folder = "Logs/WayDecals", Report = "waydecals.txt";
        const double Limit = 540.0;
        const int Moments = 3, N = 96, Closer = 20;
        const float OldDepth = 1.2f, FloorLeast = .8f, BodyMost = .02f, Standing = .2f;

        static readonly string[] Maps =
        {
            "Early_1-7_RoyalMenagerie", "Early_1-6_RoyalIcePond", "Early_1-4_KnightStables", "Early_1-3_FlagDrillYard",
            "Mid_2-2_RoyalClockTower", "Mid_2-5_RoyalKitchen", "Mid_2-6_PortraitGallery",
            // baked lines (WayDecalRoute, WayLineBake)
            "Early_1-1_RoyalWaterGarden", "Early_1-2_RoyalCarriageYard", "Early_1-5_RookRampart", "Mid_2-1_GrandStairHall",
            "Mid_2-4_GrandBanquetHall", "Mid_2-7_RoyalAlchemyLab", "Mid_2-8_RoyalJewelWorkshop", "Late_3-1_RoyalLibrary",
            "Late_3-2_RoyalObservatory", "Late_3-3_RoyalVault", "Late_3-4_RoyalWardrobe", "Late_3-5_KingsCabinet",
            "Final_WarRoom", "Final_AudienceHall_E_ThroneStair",
        };

        struct Hit { public DecalProjector p; public string name; public Vector3 at; public Quaternion turn, level; public Vector3 size, pivot; public float pitch, floor, need, oldBody, body; }

        static readonly List<string> todo = new List<string>();
        static readonly List<Hit> hits = new List<Hit>();
        static GameObject placed, body;
        static Camera camera;
        static RenderTexture small;
        static int map, moment, frames, failed, cuts, closer, closeCount, wholeBody;
        static readonly List<Hit> close = new List<Hit>();
        static double began, waitUntil;

        static WayDecalCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Finish;
        }

        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            Debug.Log("[WayDecals] " + value);
        }

        public static void RunBatch()
        {
            string maps = "";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-wdMaps") maps = args[i + 1];
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "Way chevrons on the floor only, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ", in Play, offline\n");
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
                map = 0; moment = 0; frames = 0; failed = 0; placed = null;
                hits.Clear();
                began = EditorApplication.timeSinceStartup;
                Stage();
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
        }

        static void Stage()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.5f, .5f, .5f);
            var sun = new GameObject("Check sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1f; sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            camera = new GameObject("Check camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Check body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.localScale = new Vector3(.6f, .7f, .6f);
            body.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.blue };
            body.SetActive(false);
            small = new RenderTexture(N, N, 24, RenderTextureFormat.ARGB32);
            small.Create();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (map >= todo.Count) { Stop(); return; }
                if (placed == null)
                {
                    string path = "Assets/Prefabs/PawnRushSections/" + todo[map] + ".prefab";
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null) throw new InvalidOperationException("no prefab at " + path);
                    placed = Object.Instantiate(prefab);
                    waitUntil = Time.timeAsDouble + 1.0;
                    frames = 0; moment = 0; cuts = 0; closer = 0; closeCount = 0; close.Clear();
                    hits.Clear();
                    return;
                }
                if (++frames < 12 || Time.timeAsDouble < waitUntil) return;
                if (closer == 0) Measure();
                frames = 0;
                waitUntil = Time.timeAsDouble + 1.7;
                if (++moment < Moments) return;
                if (closer <= Closer)
                {
                    // one frame each, to let the chevrons move on
                    if (closer == 0) Time.timeScale = 0f;
                    else CloseLook();
                    WayDecalFlow.Ahead = closer * WayDecalFlow.Spacing / WayDecalFlow.Speed / Closer;
                    closer++;
                    moment = Moments - 1;
                    frames = 9;
                    waitUntil = 0.0;
                    return;
                }
                WayDecalFlow.Ahead = 0f;
                Time.timeScale = 1f;
                Judge();
                Object.Destroy(placed);
                placed = null;
                map++;
            }
            catch (Exception e)
            {
                failed++;
                Log("FAIL  " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                Stop();
            }
        }

        static List<DecalProjector> Marks()
        {
            var list = new List<DecalProjector>();
            foreach (var p in placed.GetComponentsInChildren<DecalProjector>())
                if (p.name.EndsWith("way chevron (decal)", StringComparison.Ordinal) || p.name.EndsWith("low third (decal)", StringComparison.Ordinal)) list.Add(p);
            return list;
        }

        static void Old(DecalProjector p, Hit h)
        {
            p.transform.rotation = h.level;
            p.pivot = Vector3.zero;
            p.size = new Vector3(h.size.x, h.size.y, OldDepth);
            p.startAngleFade = 45f; p.endAngleFade = 70f;
        }

        static void Now(DecalProjector p, Hit h, float a0, float a1)
        {
            p.transform.rotation = h.turn;
            p.pivot = h.pivot;
            p.size = h.size;
            p.startAngleFade = a0; p.endAngleFade = a1;
        }

        // All in one frame: nothing moves between a chevron's pictures.
        static void Measure()
        {
            var marks = Marks();
            foreach (var p in marks) p.enabled = false;
            foreach (var p in marks)
            {
                // a flowing chevron coming in or going out at its line's end is faint and half off its floor in the game too
                if (p.fadeFactor < .35f) continue;
                Vector3 along = p.transform.up;
                var h = new Hit
                {
                    p = p, name = p.name, at = p.transform.position, turn = p.transform.rotation, size = p.size, pivot = p.pivot,
                    level = Quaternion.LookRotation(Vector3.down, Vector3.ProjectOnPlane(along, Vector3.up)),
                    pitch = Mathf.Asin(Mathf.Clamp(along.y, -1f, 1f)) * Mathf.Rad2Deg,
                };
                float a0 = p.startAngleFade, a1 = p.endAngleFade, fade = p.fadeFactor;
                p.fadeFactor = 1f;

                // the floor from straight above, under everything over 0.55 m
                camera.orthographic = true;
                camera.orthographicSize = Mathf.Max(h.size.x, h.size.y) * .6f;
                camera.nearClipPlane = .01f; camera.farClipPlane = 1.4f;
                camera.transform.SetPositionAndRotation(h.at + Vector3.up * .55f, h.level);
                var bare = Read();
                p.enabled = true;
                Old(p, h);
                int was = Painted(bare, Read(), null);
                Now(p, h, a0, a1);
                int left = Painted(bare, Read(), null);
                h.floor = was < N ? -1f : (float)left / was;   // hardly any before: nothing to compare

                // too little of it left: how much higher the box would have to end for this floor (m over the line)
                if (Cut(h))
                {
                    h.need = Under(h) ? Standing : -1f;
                    foreach (float top in new[] { .06f, .08f, .1f, .13f, .16f, .2f, .25f, .3f, .4f, .5f })
                    {
                        p.size = new Vector3(h.size.x, h.size.y, top + WayDecalBox.Below);
                        p.pivot = new Vector3(0f, 0f, (WayDecalBox.Below - top) * .5f);
                        if (h.need >= Standing || Painted(bare, Read(), null) < was * .95f) continue;
                        h.need = top;
                        break;
                    }
                }

                // a body on it, from the side and a little above
                body.SetActive(true);
                body.transform.position = h.at + Vector3.up * (.7f - .03f);
                camera.orthographicSize = .9f;
                camera.farClipPlane = 6f;
                Vector3 eye = body.transform.position + (h.level * Vector3.right * 1.6f + Vector3.up * .8f);
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(body.transform.position - eye));
                p.enabled = false;
                bare = Read();
                var mask = new bool[bare.Length];
                int all = 0;
                for (int i = 0; i < bare.Length; i++)
                    if (mask[i] = bare[i].b > 200 && bare[i].r < 40 && bare[i].g < 40) all++;
                // of the whole body, also where something before it hides part
                wholeBody = all = Mathf.Max(all, wholeBody);
                p.enabled = true;
                Old(p, h);
                h.oldBody = all == 0 ? 0f : (float)Painted(bare, Read(), mask) / all;
                Now(p, h, a0, a1);
                h.body = all == 0 ? 0f : (float)Painted(bare, Read(), mask) / all;
                body.SetActive(false);
                if (h.body > Allowed(h) && cuts < 12) Pair(h, "body" + ++cuts, true);
                if (Cut(h) && cuts < 12) Pair(h, "cut" + ++cuts, false);
                p.fadeFactor = fade;
                p.enabled = false;
                hits.Add(h);
            }
            foreach (var p in marks) p.enabled = true;
            if (moment == 0 && hits.Count > 0) { Pair(hits[0], "first", true); Models(hits[0]); }
        }

        static void CloseLook()
        {
            var marks = Marks();
            foreach (var p in marks) p.enabled = false;
            foreach (var p in marks)
            {
                Vector3 along = p.transform.up;
                if (p.fadeFactor < .35f || Mathf.Abs(along.y) < .02f) continue;
                var h = new Hit
                {
                    p = p, name = p.name, at = p.transform.position, turn = p.transform.rotation, size = p.size, pivot = p.pivot,
                    level = Quaternion.LookRotation(Vector3.down, Vector3.ProjectOnPlane(along, Vector3.up)),
                    pitch = Mathf.Asin(Mathf.Clamp(along.y, -1f, 1f)) * Mathf.Rad2Deg,
                };
                float a0 = p.startAngleFade, a1 = p.endAngleFade, fade = p.fadeFactor;
                p.fadeFactor = 1f;
                camera.orthographic = true;
                camera.orthographicSize = Mathf.Max(h.size.x, h.size.y) * .6f;
                camera.nearClipPlane = .01f; camera.farClipPlane = 1.4f;
                camera.transform.SetPositionAndRotation(h.at + Vector3.up * .55f, h.level);
                var bare = Read();
                p.enabled = true;
                // the whole chevron: a deep box along the same slope, up to what counts as standing there (a device passing)
                const float over = Standing + .1f, under = .6f;
                p.size = new Vector3(h.size.x, h.size.y, over + under);
                p.pivot = new Vector3(0f, 0f, (under - over) * .5f);
                int whole = Painted(bare, Read(), null);
                Now(p, h, a0, a1);
                int left = Painted(bare, Read(), null);
                h.floor = whole < N * 2 ? -1f : (float)left / whole;
                closeCount++;
                if (h.floor >= 0f && h.floor < FloorLeast)
                {
                    if (Under(h)) { p.fadeFactor = fade; p.enabled = false; continue; }
                    close.Add(h);
                    if (close.Count <= 4) Pair(h, "stair" + close.Count, false);
                }
                p.fadeFactor = fade;
                p.enabled = false;
            }
            // one stair or slope a map as the player sees it, whole or not
            if (closer == Closer / 2)
                foreach (var p in marks)
                    if (p.fadeFactor > .9f * .56f && Mathf.Abs(p.transform.up.y) > .1f)
                    {
                        p.enabled = true;
                        Pair(new Hit { p = p, at = p.transform.position, turn = p.transform.rotation, size = p.size, pivot = p.pivot,
                                       level = Quaternion.LookRotation(Vector3.down, Vector3.ProjectOnPlane(p.transform.up, Vector3.up)) }, "slope", false);
                        break;
                    }
            foreach (var p in marks) p.enabled = true;
        }

        static void Judge()
        {
            string name = todo[map];
            if (hits.Count == 0) { failed++; Log("FAIL  " + name + ": no chevrons found"); return; }
            float floor = 0f, least = 9f, oldBody = 0f, most = 0f, oldMost = 0f;
            int compared = 0, low = 0, standing = 0, painted = 0, oldPainted = 0;
            var lines = new List<string>();
            foreach (var h in hits)
            {
                if (h.floor >= 0f) { compared++; floor += h.floor; least = Mathf.Min(least, h.floor); }
                if (Cut(h)) { if (h.need >= Standing || Known(name, placed.transform.InverseTransformPoint(h.at))) standing++; else low++; }
                if (h.oldBody > BodyMost) oldPainted++;
                if (h.body > Allowed(h)) painted++;
                oldBody += h.oldBody;
                oldMost = Mathf.Max(oldMost, h.oldBody);
                most = Mathf.Max(most, h.body);
                if (Cut(h) || h.body > Allowed(h))
                    lines.Add("        " + h.name + " at " + placed.transform.InverseTransformPoint(h.at).ToString("0.00") + ", pitch " + F(h.pitch) + ": floor " + F(h.floor) + (h.need != 0f ? " (whole with " + F(h.need) + " m over the line)" : "") + ", body " + F(h.oldBody) + " -> " + F(h.body));
            }
            int gone = 0;
            foreach (var h in close)
            {
                if (Known(name, placed.transform.InverseTransformPoint(h.at))) continue;
                gone++;
                lines.Add("        on a slope at " + placed.transform.InverseTransformPoint(h.at).ToString("0.00") + ", pitch " + F(h.pitch) + ": " + F(h.floor) + " of the chevron");
            }
            bool ok = low == 0 && painted == 0 && gone == 0;
            if (!ok) failed++;
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + hits.Count + " chevrons measured (" + compared + " with a floor to compare); floor kept " +
                F(floor / Mathf.Max(1, compared)) + " on average, least " + F(least) + ", under " + F(FloorLeast) + ": " + low + " (and " + standing + " cut by things standing there); body painted: " + oldPainted +
                " -> " + painted + " chevrons, most " + F(oldMost) + " -> " + F(most) + "; slopes and stairs gone over: " + closeCount + " places, cut at " + gone);
            for (int i = 0; i < lines.Count && i < 40; i++) Log(lines[i]);
            if (lines.Count > 40) Log("        ... and " + (lines.Count - 40) + " more");
        }

        // Looked at in the pictures (2026-12-22). The stables' bale stairs: its loose bales are taken away and thrown back, and
        // a chevron over a missing one has no floor under it. The ice pond: the sledge rails' sleepers, 0.08 m high.
        static bool Known(string name, Vector3 at) =>
            name.EndsWith("KnightStables", StringComparison.Ordinal) && Mathf.Abs(at.x + 35f) < .5f && (at.z > 14f && at.z < 19.1f || at.z > 22.5f && at.z < 29.4f) ||
            name.EndsWith("RoyalIcePond", StringComparison.Ordinal) && Mathf.Abs(at.x + 11f) < .6f && Mathf.Abs(at.z - 42.7f) < .8f ||
            // the ice the saws break up while it is broken; the stables' gutter grating (bars and holes) and the log across its loft's edge
            name.EndsWith("RoyalIcePond", StringComparison.Ordinal) && Mathf.Abs(at.y + 4.37f) < .1f && at.x < -17f && at.x > -23f && at.z > 48f && at.z < 53f ||
            name.EndsWith("KnightStables", StringComparison.Ordinal) && (Mathf.Abs(at.x + 12.9f) < .8f && Mathf.Abs(at.z - 67.5f) < .3f || Mathf.Abs(at.x - 33.7f) < .6f && Mathf.Abs(at.z - 46.2f) < .3f) ||
            // the 3 cm lips of the library's last desks; the silver cover that comes down over the banquet table's end
            name.EndsWith("RoyalLibrary", StringComparison.Ordinal) && at.z > 99f ||
            name.EndsWith("GrandBanquetHall", StringComparison.Ordinal) && Mathf.Abs(at.x - 17f) < .5f && at.z > 50.8f && at.z < 53.5f ||
            // low things passing: the banquet's plates, the broken plates on the kitchen's scullery floor, the carriage yard's falling pole
            name.EndsWith("GrandBanquetHall", StringComparison.Ordinal) && Mathf.Abs(at.x - 20f) < .3f && at.z > 22f && at.z < 50f ||
            name.EndsWith("RoyalKitchen", StringComparison.Ordinal) && Mathf.Abs(at.x + 31f) < .3f && at.z > 20f && at.z < 24f ||
            name.EndsWith("RoyalCarriageYard", StringComparison.Ordinal) && at.z > 97.5f && at.z < 100.5f ||
            // the drill yard's guards, marching up and down its level gallery (no colliders on their legs)
            name.EndsWith("FlagDrillYard", StringComparison.Ordinal) && Mathf.Abs(at.x + 22f) < .3f && at.z > 50f && at.z < 92f;

        // Under a level view a tipped chevron is shorter by the cosine of its pitch.
        static bool Cut(Hit h) => h.floor >= 0f && h.floor < FloorLeast * Mathf.Cos(h.pitch * Mathf.Deg2Rad);

        // On a stair or a ramp the box ends half a step higher (WayDecalBox), so the lowest part of a body's foot is in it.
        static float Allowed(Hit h) => Mathf.Abs(h.pitch) < 1f ? BodyMost : Mathf.Abs(h.pitch) < 25f ? .045f : .09f;   // the last: the stables' bales, steps of 0.55 m

        // Something stands or passes over the chevron (0.35 m and more over its slope, higher than any step sticks out).
        static bool Under(Hit h) => Physics.CheckBox(h.at - h.turn * Vector3.forward * .75f, new Vector3(h.size.x * .4f, h.size.y * .4f, .4f), h.turn, ~0, QueryTriggerInteraction.Ignore);

        // A pixel the decal changed.
        static int Painted(Color32[] bare, Color32[] with, bool[] only)
        {
            int n = 0;
            for (int i = 0; i < bare.Length; i++)
            {
                if (only != null && !only[i]) continue;
                int d = Math.Abs(bare[i].r - with[i].r) + Math.Abs(bare[i].g - with[i].g) + Math.Abs(bare[i].b - with[i].b);
                if (d > 40) n++;
            }
            return n;
        }

        static Color32[] Read() { var t = Picture(small); var px = t.GetPixels32(); Object.DestroyImmediate(t); return px; }

        static Texture2D Picture(RenderTexture texture)
        {
            var before = RenderTexture.active;
            camera.aspect = (float)texture.width / texture.height;
            var request = new RenderPipeline.StandardRequest { destination = texture };
            if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
            else { camera.targetTexture = texture; camera.Render(); camera.targetTexture = null; }
            RenderTexture.active = texture;
            var t = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
            t.Apply();
            RenderTexture.active = before;
            return t;
        }

        // Before and after with the body standing on it, from a player's side.
        static void Pair(Hit h, string which, bool withBody)
        {
            var p = h.p;
            float a0 = p.startAngleFade, a1 = p.endAngleFade, fade = p.fadeFactor;
            var texture = new RenderTexture(960, 640, 24, RenderTextureFormat.ARGB32);
            texture.Create();
            body.SetActive(withBody);
            body.transform.position = h.at + Vector3.up * (.7f - .03f);
            camera.orthographic = false;
            camera.fieldOfView = 45f; camera.nearClipPlane = .05f; camera.farClipPlane = 300f;
            Vector3 look = h.at + Vector3.up * .4f, eye = h.at + h.level * new Vector3(1.4f, -2.2f, 0f) + Vector3.up * 1.9f;
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            p.fadeFactor = 1f;
            foreach (bool now in new[] { false, true })
            {
                if (now) Now(p, h, a0, a1); else Old(p, h);
                var t = Picture(texture);
                File.WriteAllBytes(Path.Combine(Folder, todo[map] + "_" + which + (now ? "_2_now" : "_1_before") + ".png"), t.EncodeToPNG());
                Object.DestroyImmediate(t);
            }
            p.fadeFactor = fade;
            body.SetActive(false);
            texture.Release();
            Object.DestroyImmediate(texture);
        }

        // The game's own pawn, and on the menagerie the crocodile's model, still, standing on the chevron: pictures only.
        static void Models(Hit h)
        {
            Stand(h, "pawn", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/RagdollPawn.prefab"), 0f);
            if (todo[map].EndsWith("RoyalMenagerie", StringComparison.Ordinal))
                Stand(h, "crocodile", Resources.Load<GameObject>("RoyalMenagerie/Animals/RM_A_Crocodile"), 3.5f);
        }

        static void Stand(Hit h, string which, GameObject source, float length)
        {
            if (source == null) { Log("        no model for the " + which + " pictures"); return; }
            var holder = new GameObject("Check model");
            holder.SetActive(false);
            var one = Object.Instantiate(source, holder.transform);
            foreach (var c in one.GetComponentsInChildren<MonoBehaviour>(true)) c.enabled = false;
            foreach (var c in one.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var c in one.GetComponentsInChildren<Rigidbody>(true)) c.isKinematic = true;
            foreach (var mine in one.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var theirs in placed.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (theirs.sharedMesh == mine.sharedMesh) { mine.sharedMaterials = theirs.sharedMaterials; break; }
            holder.SetActive(true);
            Bounds b = Of(one);
            if (length > 0f) { one.transform.localScale *= length / Mathf.Max(b.size.x, b.size.z); b = Of(one); }
            one.transform.position += h.at - Vector3.up * .03f - new Vector3(b.center.x, b.min.y, b.center.z);
            Pair(h, which, false);
            Object.DestroyImmediate(holder);
        }

        static Bounds Of(GameObject one)
        {
            var all = new Bounds();
            bool any = false;
            foreach (var r in one.GetComponentsInChildren<Renderer>())
                if (r.enabled) { if (any) all.Encapsulate(r.bounds); else { all = r.bounds; any = true; } }
            return all;
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            Log((failed == 0 ? "ALL PASS" : failed + " FAILED") + ", " + F(EditorApplication.timeSinceStartup - began) + " s");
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
#else
        public static void RunBatch() { Debug.LogError("[WayDecals] no URP: no decals"); EditorApplication.Exit(1); }
#endif
    }
}
