using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ChessFight.Network;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The sword skins in the skill arena (SwordFight_SkillTest played alone): each of the five pieces with the default sword
    /// and with every skin set (SwordFightPawn.SkinSet), one row a set, as the arena's own lights and post-processing show
    /// them. Logs/SwordSkinShot: blade.png (the sword's flat side), held.png (the piece holding it), game.png (the player's
    /// own camera), report.txt (model, textures, and that the tip and the hand stay the default sword's). Batch on the test
    /// copy: Tools/Run-SwordSkinShot.ps1. Pictures and sizes, not a play test.
    /// </summary>
    [InitializeOnLoad]
    public static class SwordSkinShot
    {
        const string ActiveKey = "ChessFight.SwordSkinShot.Active", ExitKey = "ChessFight.SwordSkinShot.Exit", CodeKey = "ChessFight.SwordSkinShot.Code";
        const double RuntimeLimit = 180, StartLimit = 180, FirstWait = 4, PieceWait = 1.2;
        const int Wide = 700, High = 1000;
        static readonly PieceKind[] Kinds = { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight };
        static readonly string[] Names = { "blade", "held", "game" };

        static double requestedAt, idleAt, beganAt, setAt;
        static int step = -1, errors;
        static Texture2D[] sheets;
        static List<string> report;
        static readonly Dictionary<PieceKind, (float tip, float hand)> defaults = new();

        static SwordSkinShot()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        [MenuItem("ChessFight/Sword Fight/Sword Skin Pictures", false, 43)]
        public static void RunMenu() => RunPlayBatch();

        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(SwordFightSkillTestMenu.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 1);
            requestedAt = idleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - requestedAt > StartLimit)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Debug.LogError("[SwordSkinShot] FAIL: the Editor did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idleAt = now; return; }
            if (now - idleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                beganAt = EditorApplication.timeSinceStartup;
                step = -1; errors = 0; report = new List<string>(); defaults.Clear();
                Application.logMessageReceived += OnLog;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static void OnLog(string text, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            errors++;
            if (errors <= 10) report.Add("ERROR " + text.Split('\n')[0]);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            double now = EditorApplication.timeSinceStartup;
            int rows = SwordFightPawn.SkinSetCount + 1, last = rows * Kinds.Length;
            var bed = Object.FindFirstObjectByType<SwordFightSkillBed>();
            var me = bed != null ? bed.Local : null;
            if (now - beganAt > RuntimeLimit) { report.Add("FAIL: out of time at step " + step); Finish(false); return; }
            if (me == null || me.Pawn == null || now - beganAt < FirstWait) return;
            if (step < 0)
            {
                SwordFightSkillBed.Scripted = true;
                sheets = Names.Select(_ => new Texture2D(Wide * Kinds.Length, High * rows, TextureFormat.RGB24, false)).ToArray();
                Set(bed, me, 0);
                return;
            }
            if (now - setAt < PieceWait) return;
            Take(me, step / Kinds.Length, Kinds[step % Kinds.Length], rows);
            if (step + 1 < last) { Set(bed, me, step + 1); return; }
            Finish(true);
        }

        static void Set(SwordFightSkillBed bed, SwordFightPawn me, int to)
        {
            step = to;
            setAt = EditorApplication.timeSinceStartup;
            bed.swordSkin = to / Kinds.Length;
            bed.SetPieceNow(me, Kinds[to % Kinds.Length]);
        }

        static void Take(SwordFightPawn me, int set, PieceKind kind, int rows)
        {
            Vector3 hand = me.Pawn.Hips.transform.TransformPoint(me.WeaponOffset);
            // The drawn model nearest this piece's sword (the bishop's second sword is a copy under another name).
            var mf = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)
                .Where(m => m.sharedMesh != null && m.GetComponentsInParent<Transform>().Any(t => t.name == "Sword model"))
                .OrderBy(m => (m.GetComponentsInParent<Transform>().First(t => t.name == "Sword model").parent.position - hand).sqrMagnitude).FirstOrDefault();
            string who = $"set {set} ({SwordFightPawn.SkinSetTitle(set)}) {kind}";
            if (mf == null) { errors++; report.Add("FAIL " + who + ": no sword model"); return; }
            var model = mf.GetComponentsInParent<Transform>().First(t => t.name == "Sword model");
            var sword = model.parent;
            var b = mf.sharedMesh.bounds;
            var mat = mf.GetComponent<Renderer>().sharedMaterial;
            float scale = model.localScale.x, lift = model.localPosition.z, tip = lift + b.max.y * scale, pommel = lift + b.min.y * scale;
            string line = $"{who}: {mf.sharedMesh.name} {mf.sharedMesh.triangles.Length / 3} tris, tip {tip:0.000} m, pommel {pommel:0.000} m, "
                          + $"guard width {b.size.x * scale:0.000} m, {mat.name}";
            if (set == 0) defaults[kind] = (tip, lift);
            else
            {
                Texture map = mat.GetTexture("_BaseMap"), ms = mat.GetTexture("_MetallicGlossMap"), nm = mat.GetTexture("_BumpMap");
                bool looks = map != null && ms != null && nm != null && mat.IsKeywordEnabled("_NORMALMAP") && mat.IsKeywordEnabled("_METALLICSPECGLOSSMAP");
                var importer = nm != null ? AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(nm)) as TextureImporter : null;
                looks &= importer != null && importer.textureType == TextureImporterType.NormalMap && AssetDatabase.GetAssetPath(mf.sharedMesh).StartsWith("Assets/Art/SwordFightSkins/");
                bool fits = defaults.TryGetValue(kind, out var d) && Mathf.Abs(d.tip - tip) < .01f && Mathf.Abs(d.hand - lift) < .01f;
                if (!looks || !fits) errors++;
                line += $" | textures {(looks ? "OK" : "FAIL")} | tip and hand as the default {(fits ? "OK" : $"FAIL (default tip {d.tip:0.000}, lift {d.hand:0.000}; lift {lift:0.000})")}";
            }
            report.Add(line);

            var cam = Camera.main;
            if (cam == null) { errors++; report.Add("FAIL: no camera"); return; }
            var keepAt = cam.transform.position;
            var keepTurn = cam.transform.rotation;
            float keepFov = cam.fieldOfView;
            Shot(cam, 2, set, kind, rows);
            Vector3 along = sword.forward, middle = sword.position + along * (tip + pommel) * .5f;
            Vector3 body = me.Pawn.Hips.transform.position, flat = sword.up;
            // the flat side the body does not cover
            if (Vector3.Dot(flat, middle - body) < 0f) flat = -flat;
            float length = tip - pommel;
            cam.fieldOfView = 24f;
            cam.transform.SetPositionAndRotation(middle + flat * length * 1.12f / (2f * Mathf.Tan(12f * Mathf.Deg2Rad)), Quaternion.LookRotation(-flat, along));
            Shot(cam, 0, set, kind, rows);
            Vector3 front = Vector3.ProjectOnPlane(me.Pawn.Hips.transform.forward, Vector3.up).normalized;
            Vector3 from = body + front * 1.3f + Vector3.Cross(Vector3.up, front) * 1.5f + Vector3.up * 2.3f;
            cam.fieldOfView = 36f;
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(Vector3.Lerp(body, middle, .6f) - from));
            Shot(cam, 1, set, kind, rows);
            cam.transform.SetPositionAndRotation(keepAt, keepTurn);
            cam.fieldOfView = keepFov;
        }

        static void Shot(Camera cam, int sheet, int set, PieceKind kind, int rows)
        {
            var rt = new RenderTexture(Wide, High, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var keep = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = keep;
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            sheets[sheet].ReadPixels(new Rect(0, 0, Wide, High), Wide * System.Array.IndexOf(Kinds, kind), High * (rows - 1 - set));
            RenderTexture.active = was;
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        static void Finish(bool done)
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            SwordFightSkillBed.Scripted = false;
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "SwordSkinShot");
            Directory.CreateDirectory(folder);
            for (int i = 0; sheets != null && i < sheets.Length; i++)
            {
                sheets[i].Apply();
                File.WriteAllBytes(Path.Combine(folder, Names[i] + ".png"), sheets[i].EncodeToPNG());
                Object.DestroyImmediate(sheets[i]);
            }
            sheets = null;
            bool good = done && errors == 0;
            report.Add(good ? "PASS" : $"FAIL ({errors} problems)");
            File.WriteAllLines(Path.Combine(folder, "report.txt"), report);
            foreach (var l in report) Debug.Log("[SwordSkinShot] " + l);
            SessionState.SetInt(CodeKey, good ? 0 : 1);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void CompleteExit()
        {
            if (!SessionState.GetBool(ExitKey, false)) return;
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }
    }
}
