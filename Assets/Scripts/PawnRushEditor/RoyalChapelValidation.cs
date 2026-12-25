using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using N = ChessFight.PawnRush.RoyalChapelBuilder.Names;
using Object = UnityEngine.Object;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush.Editor
{
    // R1131: the Royal Chapel's own checks (왕실 예배당), on the wardrobe's framework (RoyalWardrobeValidation), for v8 (12-25: the fountain
    // court, a stair of water on either side, the three doors, the swinging censers). Two runs, both on a copy of the project
    // in batch mode (Tools/Run-RoyalChapel.ps1):
    //   Edit  the prefab's stored values and the section set's draft entry; the chapel built by RoyalChapelBuilder in a
    //         scratch scene without waking: what is there and the state bytes (E2), what may be climbed (E3), the section
    //         checks (SectionValidator, E5), and rays with the section at the origin (E6): the font's dishes, water and rim,
    //         the jet's way up, both stairs with their shells, balustrades and the way past them, the doors' openings and shells, the
    //         wax's flow, every votive candle and socket, the organ's keys,
    //         ledge, trumpets and pit, every pane of the bridge of light and the holes where there is none, the censers over their
    //         depth; what every picture wears (E7: no part left grey, none that reads the light), and nothing right before a sign.
    //   Play  the chapel alone in Play Mode: every body kinematic and the seed through (P1); the angel's jet set off by hand and
    //         watched through its phases (P6); at several moments of the clock every door, dish, key
    //         and censer where the Rules have it, the doors' and the keys' lamps with them (P2, P3, P5) and every pane solid exactly while its
    //         light holds it (P4); the waves of water drawn just as high as the Rules have it, and nowhere in a shell's lee, between its points neither (P10); every
    //         view as bright with the scene's lights out as with them on, and no view with a dark part (P7); no error logged
    //         (P9); pictures.
    // Every timing and layout number comes from RoyalChapelRules or the built geometry; the tolerances are the checks' own.
    // Not a play test with people and not online (the bots are RoyalChapelBotTest).
    [InitializeOnLoad]
    public static class RoyalChapelValidation
    {
        const string ActiveKey = "ChessFight.R1131.Chapel.ValidatePlay";
        const string ExitKey = "ChessFight.R1131.Chapel.ValidateExit";
        const string CodeKey = "ChessFight.R1131.Chapel.ValidateCode";
        const string Folder = "Logs/RoyalChapelValidation";
        const string Report = "chapel.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Late_3-6_RoyalChapel.prefab";
        const string SetPath = "Assets/Settings/PawnRushSections.asset";
        const int LateSlot = 4;

        static readonly Vector3 PlayEntry = new Vector3(100f, 30f, 200f);
        const double T0 = 1762000003.25, StartLead = 30;
        const int PlaySeed = 7;
        const float Settle = 1f, RuntimeLimit = 400f;

        static readonly List<string> failures = new List<string>(), errors = new List<string>();
        static readonly Queue<Action> pictures = new Queue<Action>();
        static Transform frame, content;
        static PawnRushSection section;
        static Camera captureCamera;
        static int stage;
        static float stageAt;
        static double beganAt;
        static bool stopping;

        static RoyalChapelValidation()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        // ------------------------------------------------------------------ the report

        static void Header(string mode, string what)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1131 royal chapel, " + mode + " checks (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "): " + what + "\n");
        }

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[RoyalChapel] " + value);
        }

        static void Check(bool ok, string failure)
        {
            if (ok) return;
            failures.Add(failure);
            Log("FAIL " + failure);
        }

        static void Pass(string what) => Log("PASS " + what);

        static int End(string mode)
        {
            Log("");
            Log("Royal chapel " + mode + " result: " + (failures.Count == 0 ? "PASS" : "FAIL (" + failures.Count + ")"));
            foreach (var f in failures) Log("  " + f);
            try { File.Copy(Path.Combine(Folder, Report), Path.Combine(Folder, "chapel_" + mode.ToLowerInvariant() + ".txt"), true); }
            catch (IOException) { }
            return failures.Count;
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (condition.Contains("Host type is not matching")) return;
            errors.Add(condition);
        }

        static Vector3 W(Vector3 local) => frame.TransformPoint(local);
        static Vector3 L(Vector3 world) => frame.InverseTransformPoint(world);
        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        static float F(double v) => (float)v;
        static string D(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        static string Fmt(Vector3 p) => string.Format(CultureInfo.InvariantCulture, "({0:0.00}, {1:0.00}, {2:0.00})", p.x, p.y, p.z);

        // ------------------------------------------------------------------ Edit

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Chapel (Edit)", false, 213)]
        public static void RunEditMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            int bad = RunEdit(false);
            EditorUtility.DisplayDialog("Royal Chapel (Edit)", bad == 0 ? "왕실 예배당 Edit 검사 통과 (오류 0)"
                : "왕실 예배당 Edit 검사 실패 " + bad + "개 - " + Folder + "/" + Report + "를 보세요", "확인");
        }

        public static void RunEditBatch()
        {
            int bad;
            try { bad = RunEdit(true); }
            catch (Exception e)
            {
                Log("FAIL: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                bad = 1;
            }
            if (Application.isBatchMode) EditorApplication.Exit(bad == 0 ? 0 : 1);
        }

        static int RunEdit(bool batch)
        {
            failures.Clear(); errors.Clear();
            Header("Edit", "the prefab's stored values; the chapel built by RoyalChapelBuilder in a scratch scene at (0, 0, 20000) without waking, " +
                   "E1-E6 and the section checks (SectionValidator).\nNot a play test and not online.");
            E1Prefab();
            var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, batch ? NewSceneMode.Single : NewSceneMode.Additive);
            Application.logMessageReceived += OnLog;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
                if (prefab == null) { Check(false, "E1 no section prefab at " + SectionPrefab); return End("Edit"); }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scratch);
                go.transform.position = new Vector3(0f, 0f, 20000f);
                var chapel = go.GetComponent<RoyalChapelSection>();
                section = go.GetComponent<PawnRushSection>();
                if (chapel == null || section == null) { Check(false, "E1 " + SectionPrefab + " lacks RoyalChapelSection or PawnRushSection"); return End("Edit"); }
                RoyalChapelBuilder.Build(chapel);
                frame = section.transform;
                content = frame.Find(RoyalChapelSection.ContentName);
                if (content == null) { Check(false, "E1 RoyalChapelBuilder.Build left no " + RoyalChapelSection.ContentName); return End("Edit"); }
                Physics.SyncTransforms();
                E2Inventory();
                E3NoClimb();
                E5Sections();
                E7Look();
                E7Signs();
                Vector3 home = frame.position;
                frame.position = Vector3.zero;
                Physics.SyncTransforms();
                try { E6Rays(); }
                finally
                {
                    frame.position = home;
                    Physics.SyncTransforms();
                }
                Check(errors.Count == 0, "E0 " + errors.Count + " error(s) logged while building and checking, the first: " + (errors.Count > 0 ? errors[0].Split('\n')[0] : ""));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                if (!batch) EditorSceneManager.CloseScene(scratch, true);
            }
            return End("Edit");
        }

        // E1: the prefab holds only its root, with the Rules' entry and exit; the late slot lists it as a draft.
        static void E1Prefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (prefab == null) { Check(false, "E1 no prefab at " + SectionPrefab); return; }
            var root = prefab.GetComponent<PawnRushSection>();
            Check(root != null && prefab.GetComponent<RoyalChapelSection>() != null, "E1 " + SectionPrefab + " lacks PawnRushSection or RoyalChapelSection");
            Check(prefab.transform.childCount == 0, "E1 " + SectionPrefab + " is not root-only (" + prefab.transform.childCount + " children)");
            if (root != null)
            {
                Check((root.ExitLocal.position - RoyalChapelSection.Exit).magnitude < 1e-4f, "E1 the prefab stores exit " + Fmt(root.ExitLocal.position) + ", the Rules say " + Fmt(RoyalChapelSection.Exit));
                Check((root.EntryLocal.position - RoyalChapelSection.Entry).magnitude < 1e-4f && root.Id == RoyalChapelSection.Id,
                      "E1 the prefab stores entry " + Fmt(root.EntryLocal.position) + " (the Rules say " + Fmt(RoyalChapelSection.Entry) + ") and id " + root.Id);
            }
            var set = AssetDatabase.LoadAssetAtPath<PawnRushSectionSet>(SetPath);
            if (set == null) { Check(false, "E1 no section set at " + SetPath); return; }
            int drafted = 0, drawn = 0;
            for (int s = 0; s < set.SlotCount; s++)
            {
                var slot = set[s];
                if (slot == null) continue;
                if (slot.prefabs != null && slot.prefabs.Contains(prefab)) drawn++;
                if (slot.drafts != null && slot.drafts.Contains(prefab)) drafted += s == LateSlot ? 1 : 100;
            }
            Check(drafted == 1 && drawn == 0, "E1 the set lists the chapel " + (drafted % 100) + " time(s) in slot " + LateSlot + "'s drafts, " + (drafted / 100) + " in another slot's, " + drawn + " among the prefabs a round draws");
            if (failures.Count == 0)
                Pass("E1 the prefab is root-only with the Rules' entry " + Fmt(RoyalChapelSection.Entry) + " and exit " + Fmt(RoyalChapelSection.Exit) + "; the set drafts the chapel in slot " + LateSlot);
        }

        // E2: the devices, the checkpoints, the course parts; the state bytes; every body kinematic.
        static void E2Inventory()
        {
            int Count<T>() where T : Component => content.GetComponentsInChildren<T>(true).Length;
            int drums = Count<ChapelDrum>(), dishes = Count<ChapelDish>(), keys = Count<ChapelKey>(), censers = Count<ChapelCenser>();
            int fonts = Count<ChapelFont>(), roses = Count<ChapelRose>(), votives = Count<ChapelVotives>(), flows = Count<ChapelWaxFlow>(), boards = Count<ChapelKeyboards>(), trumpets = Count<ChapelTrumpets>(), smokes = Count<ChapelSmoke>(), shades = Count<ChapelPawnShade>();
            int waves = Count<ChapelWave>(), scallops = Enumerable.Range(0, RC.StairCount * RC.ScallopCount).Count(k => content.Find(N.Scallop(k / RC.ScallopCount, k % RC.ScallopCount)) != null);
            int jars = Enumerable.Range(0, RC.StairCount).Count(side => content.Find(N.Wave(side) + "/" + N.Jar(side)) != null);
            Check(waves == RC.StairCount && scallops == RC.StairCount * RC.ScallopCount && jars == RC.StairCount, "E2 the stairs: " + waves + " waves of water, " + scallops + " scallops, " + jars + " jars");
            int cps = Count<CourseCheckpoint>(), kills = Count<KillVolume>(), paths = Count<ProgressPath>(), gaps = Count<IntendedGap>();
            bool all = drums == RC.DrumCount && dishes == RC.DishCount && keys == RC.AllKeys && censers == RC.CenserCount && fonts == 1 && roses == 1 && votives == 1 && flows == 1 && boards == 1 && trumpets == 1 && smokes == 1 && shades == 1;
            Check(all, "E2 devices: " + drums + " drums, " + dishes + " dishes, " + keys + " organ keys, " + censers + " censers, " + fonts + " fonts, " + roses + " rose windows, " + votives + " votive stands, " + flows + " flows, " + boards + " keyboards, " + trumpets + " trumpets, " + smokes + " censers' smokes, " + shades + " pawn shades");
            Check(cps == RC.CheckpointX.Length && kills == 9 && paths == 1 && gaps == 6, "E2 course: " + cps + " checkpoints, " + kills + " kill volumes, " + paths + " progress paths, " + gaps + " meant gaps");
            int bytes = section.GetComponentsInChildren<ISectionNetPart>(true).Sum(p => p.NetBytes);
            Check(bytes == RC.NetBytes, "E2 the state takes " + bytes + " bytes, the Rules " + RC.NetBytes);
            int bodies = 0, loose = 0;
            foreach (var body in content.GetComponentsInChildren<Rigidbody>(true))
            {
                bodies++;
                if (!body.isKinematic) loose++;
            }
            Check(loose == 0, "E2 " + loose + " of " + bodies + " bodies are not kinematic");
            Check(content.GetComponent<ChapelRound>() != null, "E2 no ChapelRound on Content");
            int renderers = content.GetComponentsInChildren<MeshRenderer>(true).Length, colliders = content.GetComponentsInChildren<Collider>(true).Count(c => !c.isTrigger);
            if (all && bytes == RC.NetBytes && loose == 0)
                Pass("E2 " + drums + " drums, the font with " + dishes + " dishes, the rose window, the votive candles on the running wax, " + keys + " organ keys, the trumpets, " + censers + " censers; " + cps + " checkpoints, " + kills +
                     " kill volumes, the progress path, " + gaps + " meant gaps; " + bytes + " state bytes; " + bodies + " bodies all kinematic; " + renderers + " pictures, " + colliders + " solids");
        }

        // E3: every solid is unclimbable (NoClimbSurface): since v4 nothing in the chapel is climbed or held.
        static void E3NoClimb()
        {
            int solids = 0;
            var bad = new List<string>();
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                solids++;
                if (c.GetComponent<NoClimbSurface>() == null) bad.Add(c.name);
            }
            Check(bad.Count == 0, "E3 " + bad.Count + " solid(s) climbable: " + string.Join(", ", bad.Take(8)));
            if (bad.Count == 0) Pass("E3 all " + solids + " solids are unclimbable");
        }

        // E7: what the pictures wear: the chapel's own materials, which read no light; the cues' and the signs' aside, nothing is
        // left in the builder's grey.
        static void E7Look()
        {
            int before = failures.Count, own = 0, cues = 0, verts = 0;
            var grey = new List<string>();
            var lit = new List<string>();
            Check(ChapelLook.Shader != null && ChapelLook.Shader.isSupported, "E7 the chapel's shader is " + (ChapelLook.Shader == null ? "not there" : "not supported"));
            foreach (var r in content.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<TextMesh>() != null) continue;
                var m = r.sharedMaterial;
                var filter = r.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null) verts += filter.sharedMesh.vertexCount;
                if (m == null || m == RoyalVaultLook.Greybox) { grey.Add(r.name); continue; }
                if (m.shader == ChapelLook.Shader) { own++; continue; }
                if (r.name.StartsWith("Cue ", StringComparison.Ordinal)) { cues++; continue; }
                lit.Add(r.name + " (" + m.name + ")");
            }
            Check(grey.Count == 0, "E7 " + grey.Count + " part(s) still grey: " + string.Join(", ", grey.Distinct().Take(10)));
            Check(lit.Count == 0, "E7 " + lit.Count + " part(s) that read the light: " + string.Join(", ", lit.Distinct().Take(10)));
            int casting = content.GetComponentsInChildren<Renderer>(true).Count(r => r.shadowCastingMode != ShadowCastingMode.Off);
            Check(casting == 0, "E7 " + casting + " part(s) cast shadows");
            if (failures.Count == before) Pass("E7 " + own + " pictures in the chapel's own light-blind materials, " + cues + " cues; nothing grey, nothing casts a shadow; " + verts + " vertices");
        }

        // E7, the signs: no picture within NearSign before what one says (12-24: as the organ's wall moved back, its case swallowed the
        // keyboards' sign, and only the pictures showed it). A sign is read looking along its z, its letters at 0, its cloth behind them.
        const float NearSign = 1.2f;
        static void E7Signs()
        {
            const int across = 9, high = 5;
            int signs = 0, before = failures.Count;
            var pictures = content.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.sharedMesh != null && f.sharedMesh.isReadable && !f.name.StartsWith("Cue ", StringComparison.Ordinal)).ToArray();
            var shapes = new Dictionary<Mesh, (Vector3[] at, int[] corners)>();
            foreach (var sign in content.GetComponentsInChildren<Transform>(true))
            {
                if (!sign.name.StartsWith("RC sign ", StringComparison.Ordinal) || sign.GetComponentInChildren<TextMesh>(true) == null || sign.GetComponent<TextMesh>() != null) continue;
                signs++;
                var hung = pictures.FirstOrDefault(f => f.transform.IsChildOf(sign) && f.GetComponent<MeshRenderer>().sharedMaterial == ChapelLook.Banner);
                if (hung == null) { Check(false, "E7 " + sign.name + " has no cloth"); continue; }
                var cloth = Seen(hung, sign);
                var space = new Bounds(new Vector3(cloth.center.x, cloth.center.y, -(NearSign + .01f) * .5f), new Vector3(cloth.size.x - .3f, cloth.size.y - .3f, NearSign - .01f));
                var hidden = new bool[across * high];
                var by = new HashSet<string>();
                foreach (var f in pictures)
                {
                    if (f.transform.IsChildOf(sign) || !Seen(f, sign).Intersects(space)) continue;
                    if (!shapes.TryGetValue(f.sharedMesh, out var shape)) shapes[f.sharedMesh] = shape = (f.sharedMesh.vertices, f.sharedMesh.triangles);
                    var into = sign.worldToLocalMatrix * f.transform.localToWorldMatrix;
                    var at = Array.ConvertAll(shape.at, v => into.MultiplyPoint3x4(v));
                    for (int t = 0; t + 2 < shape.corners.Length; t += 3)
                    {
                        Vector3 a = at[shape.corners[t]], b = at[shape.corners[t + 1]], c = at[shape.corners[t + 2]];
                        if (Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > -.01f || Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < -NearSign) continue;
                        float twice = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                        if (Mathf.Abs(twice) < 1e-7f) continue;
                        for (int i = 0; i < hidden.Length; i++)
                        {
                            float x = space.min.x + space.size.x * (i % across) / (across - 1), y = space.min.y + space.size.y * (i / across) / (high - 1);
                            float u = ((x - a.x) * (c.y - a.y) - (c.x - a.x) * (y - a.y)) / twice, v = ((b.x - a.x) * (y - a.y) - (x - a.x) * (b.y - a.y)) / twice;
                            if (u < 0f || v < 0f || u + v > 1f) continue;
                            float z = a.z + u * (b.z - a.z) + v * (c.z - a.z);
                            if (z > -.01f || z < -NearSign) continue;
                            hidden[i] = true;
                            by.Add(f.name);
                        }
                    }
                }
                int covered = hidden.Count(h => h);
                Check(covered == 0, "E7 " + sign.name + " is hidden at " + covered + " of " + hidden.Length + " points by " + string.Join(", ", by.Take(4)));
            }
            Check(signs == 10, "E7 " + signs + " signs, not the name and the nine hints");
            if (failures.Count == before) Pass("E7 the " + signs + " signs: nothing within " + NearSign.ToString("0.0", CultureInfo.InvariantCulture) + " m before what they say");
        }

        // The box a picture fills in `sign`'s frame.
        static Bounds Seen(MeshFilter f, Transform sign)
        {
            var into = sign.worldToLocalMatrix * f.transform.localToWorldMatrix;
            var m = f.sharedMesh.bounds;
            var box = new Bounds(into.MultiplyPoint3x4(m.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                box.Encapsulate(into.MultiplyPoint3x4(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i >> 1) & 2) - 1))));
            return box;
        }

        // E5: the section checks every section passes.
        static void E5Sections()
        {
            var notes = new List<string>();
            var errs = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("  note: " + n);
            foreach (var e in errs) Check(false, "E5 " + e);
            if (errs.Count == 0) Pass("E5 SectionValidator: no error");
        }

        // A ray in the section frame: what it hits first (within `reach`), and where.
        static bool Ray(Vector3 from, Vector3 dir, float reach, out RaycastHit hit) =>
            Physics.Raycast(W(from), frame.TransformDirection(dir), out hit, reach, ~0, QueryTriggerInteraction.Ignore);

        // Straight down from `over` metres above a point: the first solid's height, NaN if none within `reach`.
        static float Down(double x, double y, double z, float over, float reach, out string name)
        {
            bool hit = Ray(V(x, y + over, z), Vector3.down, reach, out var h);
            name = hit ? h.collider.name : "nothing";
            return hit ? L(h.point).y : float.NaN;
        }

        static void E6Rays()
        {
            E6Font();
            E6Stair();
            E6Loft();
            E6Votives();
            E6Organ();
            E6Light();
            E6Bridge();
        }

        // The font: every dish's top, the water open round them, the rim over a jump from beside it, the landing; the angel's jet's
        // way up to the terrace clear.
        static void E6Font()
        {
            int before = failures.Count;
            for (int k = 0; k < RC.DishCount; k++)
            {
                RC.DishPoint(0, 0, k, out double x, out double z);
                float y = Down(x, RC.DishTop, z, 1.5f, 4f, out string n);      // (as built)
                Check(n == N.Dish(k) + " plate" && Mathf.Abs(y - F(RC.DishTop)) < .02f, "E6 dish " + k + "'s top: " + n + " at " + D(y));
            }
            // Between the balcony and the wide ring, between the rings and round the basin, where no dish is just then: the pool.
            foreach (double r in new[] { 15.2, 10.9, 6.5, 2.2 })
                for (int a = 0; a < 360; a += 15)
                {
                    if (r > 15 && RC.Cos(a) < -.9 || r < 3 && a % 60 != 0) continue;       // (the entry balcony)
                    RC.FontPoint(a, r, out double x, out double z);
                    if (Enumerable.Range(0, RC.DishCount).Any(k => { RC.DishPoint(0, 0, k, out double dx, out double dz); return (dx - x) * (dx - x) + (dz - z) * (dz - z) < 3; })) continue;
                    float y = Down(x, 0, z, 1f, 5f, out string n);
                    Check(n == N.Pool && Mathf.Abs(y - F(RC.PoolY)) < .02f, "E6 the pool at " + a + " degrees, " + D(F(r)) + " m out: " + n + " at " + D(y));
                }
            // The two walls of water: they kill along their whole length, from the pool's face up to the channel no jump reaches, and nowhere beside it; the
            // one is the other's mirror image; nothing hangs lower than the channel over a dish.
            for (int side = 0; side < RC.StairCount; side++)
            {
                string kills = N.Wall(side);
                bool Dies(double along, double off, double y)
                {
                    double sin = RC.Sin(RC.WallA), cos = RC.Cos(RC.WallA), x = along * sin + off * cos, z = along * cos - off * sin;
                    return Physics.OverlapSphere(W(V(RC.FontX + (side == 0 ? x : -x), y, RC.FontZ + z)), .03f, ~0, QueryTriggerInteraction.Collide).Any(c => c.name == kills && c.GetComponent<KillVolume>() != null);
                }
                for (double along = RC.WallIn + .1; along < RC.WaterR - .1; along += .4)
                    foreach (double y in new[] { RC.WaterY + .1, RC.DishTop + .1, RC.DishTop + RC.PawnTall, RC.DishTop + RC.PawnTall + RC.JumpRise, RC.ChannelY - .2 })
                    {
                        Check(Dies(along, 0, y) && Dies(along, .1, y) && Dies(along, -.1, y), "E6 the wall of water " + side + " lets through " + D(F(along)) + " m out, " + D(F(y)) + " m up");
                        Check(!Dies(along, RC.WallHalf + .1, y) && !Dies(along, -RC.WallHalf - .1, y), "E6 the wall of water " + side + " reaches too far aside " + D(F(along)) + " m out");
                    }
                Check(!Dies(RC.WallIn - RC.WallHalf - .1, 0, RC.DishTop + .5), "E6 the wall of water " + side + " reaches in over the inner ring");
                for (double along = RC.InnerR; along < RC.WideR + RC.DishR; along += .3)
                {
                    if (Math.Abs(along - 10.9) < .7) continue;      // (its pier, between the two outer rings)
                    RC.FontPoint(side == 0 ? RC.WallA : 360 - RC.WallA, along, out double wx, out double wz);
                    var over = Physics.SphereCastAll(W(V(wx, RC.DishTop + .45, wz)), .35f, frame.up, 3f, ~0, QueryTriggerInteraction.Ignore).FirstOrDefault(h => !h.collider.name.StartsWith("RC dish", StringComparison.Ordinal));
                    Check(over.collider == null, "E6 " + (over.collider != null ? over.collider.name : "") + " hangs over the rings " + D(F(along)) + " m out");
                }
            }
            // The water kills over the whole pool, from just under its face, and nothing one stands on lies in it.
            var water = content.GetComponentsInChildren<KillVolume>(true).FirstOrDefault(v => v.name == N.Water);
            var box = water != null ? water.GetComponent<BoxCollider>() : null;
            Check(box != null, "E6 no " + N.Water);
            if (box != null)
            {
                Vector3 mid = L(water.transform.position), half = box.size * .5f;
                Check(Mathf.Abs(mid.y + half.y - F(RC.DrownY)) < .01f && mid.y - half.y < F(RC.PoolY), "E6 the water kills from " + D(mid.y + half.y) + " down to " + D(mid.y - half.y));
                for (int a = 0; a < 360; a += 5)
                {
                    RC.FontPoint(a, RC.WaterR - .05, out double x, out double z);
                    if (z < RC.BalconyZ1) continue;
                    Check(Mathf.Abs(F(x) - mid.x) < half.x && Mathf.Abs(F(z) - mid.z) < half.z, "E6 the water at " + a + " degrees does not kill");
                }
                Check(F(RC.DishTop - RC.DishR * Math.Sin(RC.TiltMax / RC.Rad)) > mid.y + half.y + .3f && F(RC.LandingY) > mid.y + half.y + .3f && F(RC.BasinTop) > mid.y + half.y + .3f, "E6 whoever stands on a leaning dish's low edge, the landing or the basin is in the water");
            }
            for (int a = 2; a < 360; a += 10)   // not on the seams between its pieces
            {
                int off = Math.Min(a, 360 - a);
                if (off > 145 || off >= RC.LandingA0 - 1 && off <= RC.LandingA1 + 1 || off <= RC.StairA1) continue;   // the entry balcony, the landings, the terrace
                RC.FontPoint(a, RC.WaterR + .6, out double x, out double z);
                float y = Down(x, RC.RimY, z, .5f, 3f, out string n);
                Check(n.StartsWith(N.Rim, StringComparison.Ordinal) && Mathf.Abs(y - F(RC.RimY)) < .02f, "E6 the rim at " + a + " degrees: " + n + " at " + D(y));
            }
            for (int side = 0; side < RC.StairCount; side++)
            {
                RC.FontPoint(side == 0 ? 95 : -95, 17, out double lx, out double lz);
                float land = Down(lx, RC.LandingY, lz, 1f, 3f, out string ln);
                Check(ln == N.Landing(side) && Mathf.Abs(land - F(RC.LandingY)) < .02f, "E6 landing " + side + ": " + ln + " at " + D(land));
            }
            // The jet: a pawn's width clear from the basin to the terrace, from every side of the angel, off it and against it.
            for (int k = 0; k < 16; k++)
            {
                double out1 = k < 8 ? 1.2 : .62;
                double ax = RC.FontX + out1 * RC.Sin(45 * k), az = RC.FontZ + out1 * RC.Cos(45 * k), ay = RC.BasinTop + RC.PawnHips;
                double t = RC.JetRide(ax, ay, az, out double toX, out double toZ, out _);
                for (double u = .12; u < t - .12; u += .03)
                {
                    RC.JetAt(ax, ay, az, u, out double ux, out double uy, out double uz);
                    var at = V(ux, uy, uz);
                    var hit = Physics.OverlapSphere(W(at + Vector3.up * .25f), .42f, ~0, QueryTriggerInteraction.Ignore).FirstOrDefault();
                    if (hit == null) continue;
                    Check(false, "E6 the jet's way from " + 45 * k + " degrees meets " + hit.name + " at " + Fmt(at) + " after " + D(F(u)) + " s");
                    break;
                }
                float y = Down(toX, RC.LoftY, toZ, 1f, 2f, out string n);
                Check(n == N.Terrace && Mathf.Abs(y - F(RC.LoftY)) < .02f, "E6 the jet's landing from " + 45 * k + " degrees: " + n + " at " + D(y));
            }
            if (failures.Count == before)
                Pass("E6 the font: " + RC.DishCount + " dish tops, the pool open between the balcony, the rings and the basin and deadly from " + D(F(RC.DrownY)) + " m down, the rim " + D(F(RC.RimY)) + " m up all round, both landings; the two walls of water deadly along " + D(F(RC.WaterR - RC.WallIn)) + " m each, and clear of the inner ring; the angel's jet clear from 8 sides to the terrace, against the angel too");
        }

        // The two stairs: each one's slope from edge to edge; each shell's back and hollow where the Rules have them, as tall as they say; beside each
        // the way open, a pawn wide and a jump high; the balustrade (at the foot the rim) between it and the pool; nothing over it lower
        // than a jumping pawn's head.
        static void E6Stair()
        {
            for (int side = 0; side < RC.StairCount; side++) E6Stair(side);
        }

        static void E6Stair(int side)
        {
            int before = failures.Count, slope = 0, backs = 0;
            string of = side == 0 ? "the east stair" : "the west stair";
            Vector3 On(double s, double r, double up)
            {
                RC.StairPoint(side, s, r, out double x, out double z);
                return V(x, RC.StairY(RC.StairAngle(s)) + up, z);
            }
            for (double s = -.41; s < RC.StairLong + .4; s += .2)      // (not on a seam)
            {
                double wall = RC.WallAt(RC.StairAngle(s));
                foreach (double r in new[] { RC.StairIn + .15, RC.LaneR(s), wall - .25 })
                {
                    if (RC.WaveRoof(s, r) > 0) continue;      // under a shell
                    var at = On(s, r, 0);
                    float y = Down(at.x, at.y, at.z, .4f, 1f, out string n);
                    if (n.StartsWith("RC scallop", StringComparison.Ordinal)) continue;
                    slope++;
                    Check((n == N.Stair(side) || n == N.Landing(side) || n == N.Terrace) && Mathf.Abs(y - at.y) < .04f, "E6 " + of + " " + D(F(s)) + " m up, " + D(F(r)) + " out: " + n + " at " + D(y) + ", the Rules " + D(at.y));
                }
                double lane = RC.LaneR(s);
                if (s < .2 || s > RC.StairLong - .4) continue;
                var over = On(s, lane, 0);
                foreach (var c in Physics.OverlapCapsule(W(over + Vector3.up * .55f), W(over + Vector3.up * 1.6f), .3f, ~0, QueryTriggerInteraction.Ignore))
                    if (c.name != N.Stair(side)) Check(false, "E6 " + of + ": " + c.name + " stands in the way past the shells, " + D(F(s)) + " m up");
                // Towards the pool, a jump up and at the hips: the balustrade, or lower down the rim.
                Vector3 inward = (On(s, RC.StairIn - 1, 0) - over).normalized;
                foreach (double up in new[] { .3, 1.1 })
                {
                    bool shut = Ray(On(s, RC.StairIn + .4, up), inward, 1.2f, out var h);
                    Check(shut && (h.collider.name == N.StairRail(side) || h.collider.name.StartsWith(N.Rim, StringComparison.Ordinal) || h.collider.name.StartsWith("RC scallop", StringComparison.Ordinal)), "E6 between " + of + " and the pool, " + D(F(s)) + " m up, " + D(F(up)) + " over it: " + (shut ? h.collider.name : "nothing"));
                }
            }
            for (int k = 0; k < RC.ScallopCount; k++)
            {
                string name = N.Scallop(side, k) + " solid";
                Vector3 By(double c, double d, double up)
                {
                    RC.FromScallop(k, c, d, out double s, out double r);
                    var at = On(s, r, 0);
                    at.y = On(RC.ScallopS(k), RC.ScallopR(k), 0).y + F(up);
                    return at;
                }
                Vector3 down = (By(0, .5, 0) - By(0, -.5, 0)).normalized;
                foreach (double c in new[] { -.8, -.4, 0, .4, .8 })
                    foreach (double up in new[] { .5, 1.3 })
                    {
                        double back = RC.ScallopCup(c) - RC.ScallopThick / 2, front = RC.ScallopCup(c) + RC.ScallopThick / 2;
                        backs++;
                        bool hit = Ray(By(c, back - .8, up), down, 1.6f, out var h);
                        Check(hit && h.collider.name == name && Mathf.Abs(h.distance - .8f) < .13f, "E6 " + of + ", shell " + k + "'s back at " + D(F(c)) + ", " + D(F(up)) + " up: " + (hit ? h.collider.name + " after " + D(h.distance) : "nothing") + ", it should be after 0.80");
                        hit = Ray(By(c, front + .8, up), -down, 1.6f, out h);
                        Check(hit && h.collider.name == name && Mathf.Abs(h.distance - .8f) < .13f, "E6 " + of + ", shell " + k + "'s hollow at " + D(F(c)) + ", " + D(F(up)) + " up: " + (hit ? h.collider.name + " after " + D(h.distance) : "nothing") + ", it should be after 0.80");
                    }
                // Its highest point, over the slope under it.
                var top = By(0, RC.ScallopCup(0), 0);
                var foot = On(RC.ScallopS(k) - RC.ScallopCup(0) * RC.StairMid / RC.ScallopR(k), RC.ScallopR(k), 0);
                float tall = Down(top.x, foot.y + RC.ScallopTall, top.z, .5f, 1f, out string n) - foot.y;
                Check(n == name && Mathf.Abs(tall - F(RC.ScallopTall)) < .06f, "E6 " + of + ", shell " + k + " is " + D(tall) + " m tall (" + n + "), the Rules " + D(F(RC.ScallopTall)));
            }
            if (failures.Count == before)
                Pass("E6 " + of + ": " + slope + " points of its slope, " + backs + " of the " + RC.ScallopCount + " shells' backs and as many of their hollows, each " + D(F(RC.ScallopTall)) + " m tall; the way past them open a pawn wide and a jump high; the balustrade between it and the pool");
        }

        // The doors in the chapel's front, the screen between them, the chute's wax.
        static void E6Loft()
        {
            int before = failures.Count;
            float ground = F(RC.LoftY), screen = F(RC.ScreenZ);
            // The doors: from the terrace a pawn's width through each opening in the front to the drum's grid wall, beside it the front
            // itself; one just inside the drum's shell meets the shell short of the grid; beside the drums the screen.
            for (int k = 0; k < RC.DrumCount; k++)
            {
                float x = F(RC.DrumX[k]);
                bool hitGrid = Ray(V(x, ground + .6, screen - 5), Vector3.forward, 8f, out var h);
                Check(hitGrid && h.collider.name.EndsWith(" grid", StringComparison.Ordinal) && Mathf.Abs(L(h.point).z - (screen - F(RC.DrumGridThick) / 2)) < .05f,
                      "E6 a ray into drum " + k + "'s opening hits " + (hitGrid ? h.collider.name + " at " + Fmt(L(h.point)) : "nothing") + ", not its grid wall");
                foreach (double across in new[] { -1.5, 1.5 })
                    foreach (double up in new[] { .3, 1.6, 3.2 })
                        Check(!Ray(V(x + across, ground + up, RC.FacadeZ - 1), Vector3.forward, 1.2f, out h), "E6 in door " + k + "'s opening in the front there is " + (h.collider != null ? h.collider.name : ""));
                foreach (int hand in new[] { -1, 1 })
                    Check(Ray(V(x + hand * (RC.DoorHalf + .3), ground + 1, RC.FacadeZ - 1), Vector3.forward, 1.2f, out h) && h.collider.name.StartsWith("RC front pier", StringComparison.Ordinal), "E6 no front beside door " + k);
                bool hitShell = Ray(V(x + 1.62, ground + .6, RC.FacadeZ - .5), Vector3.forward, 4f, out h);
                Check(hitShell && h.collider.name.Contains(" shell ") && L(h.point).z < screen - .4f, "E6 a ray just inside drum " + k + "'s shell hits " + (hitShell ? h.collider.name + " at " + Fmt(L(h.point)) : "nothing"));
            }
            // Its housing beside it, from the loft's floor up to the drum's top (till 12-24 it hung a loft's height too high, unseen by
            // these checks: a drum a quarter round stood open to the side).
            for (int k = 0; k < RC.DrumCount; k++)
                foreach (int side in new[] { -1, 1 })
                    foreach (double up in new[] { .1, 1, RC.DrumTall })
                    {
                        var at = V(RC.DrumX[k] + side * (RC.HousingIn + RC.HousingOut) / 2, RC.LoftY + up, RC.ScreenZ);
                        Check(Physics.OverlapSphere(W(at), .05f, ~0, QueryTriggerInteraction.Ignore).Any(c => c.name.Contains(" housing ")),
                              "E6 no housing beside drum " + k + " at " + Fmt(at));
                    }
            bool hitScreen = Ray(V(RC.LoftHalf - .2, ground + 1, RC.FacadeZ + RC.WallThick + .05), Vector3.forward, 4f, out var s);
            Check(hitScreen && Mathf.Abs(L(s.point).z - (screen - F(RC.ScreenThick) / 2)) < .05f, "E6 beside the drums a ray hits " + (hitScreen ? s.collider.name : "nothing") + ", not the screen");
            // The porch before the chute and the court at its foot: a floor all the way (on the wax itself: E6Votives), and the wax running.
            for (double on = -4; on <= RC.ChuteRun + 3; on += .5)
                foreach (double right in new[] { -RC.ChuteHalf + .6, 0, RC.ChuteHalf - .6 })
                {
                    if (on > .1 && on < RC.ChuteRun - .1) continue;
                    if (on < -1 && right != 0 || on > RC.ChuteRun + .5 && right < 0) continue;   // past its foot the forecourt's west wall turns in
                    RC.ChuteFrame.To(right, on, out double x, out double z);
                    float y = Down(x, RC.ChuteY(on), z, 1f, 3f, out string n);
                    Check(Mathf.Abs(y - F(RC.ChuteY(on))) < .06f, "E6 the chute " + D(F(on)) + " m down, " + D(F(right)) + " across: " + n + " at " + D(y) + ", the Rules " + D(F(RC.ChuteY(on))));
                }
            var flow = content.GetComponentInChildren<ChapelWaxFlow>(true);
            double half = RC.ChuteRun / 2;
            RC.ChuteFrame.To(0, half, out double mx, out double mz);
            Vector3 v = flow != null ? frame.InverseTransformDirection(flow.PointVelocity(W(V(mx, RC.ChuteY(half) + .01, mz)))) : Vector3.zero;
            float down = v.x * F(RC.ChuteFrame.Fx) + v.z * F(RC.ChuteFrame.Fz);
            Check(Mathf.Abs(v.magnitude - F(RC.WaxFlow)) < .05f && down > 0f && v.y < 0f, "E6 the wax on the chute's middle runs at " + Fmt(v));
            Vector3 under = flow != null ? flow.PointVelocity(W(V(mx, RC.ChuteY(half) - 2, mz))) : Vector3.one;
            Check(under == Vector3.zero, "E6 under the chute's top the wax does not run");
            if (failures.Count == before)
                Pass("E6 the doors in the chapel's front open a pawn wide onto the drums, their openings lead to their grid walls and their shells close the rest, their housings beside them from the floor to the top, the screen; the porch and the chute's foot, its wax running " + D(F(RC.WaxFlow)) + " m/s down it");
        }

        // The slope of votive candles, in its own frame: every quarter metre of it the wax, a glass standing in it or - where this seed
        // leaves a socket empty - the socket's foot; the kill volume down in the sockets and not under a glass's foot or over
        // the wax; on either side the walls.
        static void E6Votives()
        {
            int before = failures.Count, wax = 0, glass = 0, open = 0;
            var stand = content.GetComponentInChildren<ChapelVotives>(true);
            if (stand == null) { Check(false, "E6 no votive stand"); return; }
            var slope = stand.transform;
            int seed = content.GetComponent<ChapelRound>().Seed;
            const float over = 2.4f;
            for (double w = .25; w < RC.ChuteLong - .2; w += .25)
                for (double u = -RC.ChuteHalf + .25; u < RC.ChuteHalf - .2; u += .25)
                {
                    int at = -1;
                    double off = 99;
                    for (int i = 0; i < RC.VotiveCount; i++)
                    {
                        double far = Math.Sqrt((u - RC.VotiveU[i]) * (u - RC.VotiveU[i]) + (w - RC.VotiveW[i]) * (w - RC.VotiveW[i]));
                        if (far < off) { off = far; at = i; }
                    }
                    bool gone = RC.VotiveEmpty(seed, at);
                    // (between a glass and its socket's edge the glass's dish: level with the wax, its own solid)
                    if (Math.Abs(off - RC.SocketRadius) < .12 || !gone && off > RC.VotiveRadius - .12 && off < RC.SocketRadius) continue;
                    bool within = off < RC.SocketRadius;
                    bool hit = Physics.Raycast(slope.TransformPoint(V(u, over, w)), -slope.up, out var h, 6f, ~0, QueryTriggerInteraction.Ignore);
                    float y = hit ? over - h.distance : float.NaN;
                    double want = !within ? 0 : gone ? -RC.SocketDeep : RC.VotiveTall;
                    string name = !within || gone ? N.Chute : N.Votive(at) + " solid";
                    Check(hit && h.collider.name == name && Mathf.Abs(y - F(want)) < .03f, "E6 the votive stand " + D(F(u)) + " right, " + D(F(w)) + " down: " + (hit ? h.collider.name : "nothing") + " at " + D(y) + ", it should be " + name + " at " + D(F(want)));
                    if (!within) wax++;
                    else if (gone) open++;
                    else glass++;
                }
            bool Dies(double u, double y, double w) => Physics.OverlapSphere(slope.TransformPoint(V(u, y, w)), .05f, ~0, QueryTriggerInteraction.Collide).Any(c => c.GetComponent<KillVolume>() != null);
            for (int i = 0; i < RC.VotiveCount; i++)
            {
                if (!RC.VotiveOpens(i)) continue;
                double wide = RC.SocketRadius - .15;
                foreach (var (du, dw) in new[] { (0.0, 0.0), (wide, 0.0), (-wide, 0.0), (0.0, wide), (0.0, -wide) })
                    Check(Dies(RC.VotiveU[i] + du, -RC.SocketKill - .2, RC.VotiveW[i] + dw) && Dies(RC.VotiveU[i] + du, -RC.SocketDeep + .1, RC.VotiveW[i] + dw), "E6 no kill volume down in socket " + i + ", " + D(F(du)) + " right and " + D(F(dw)) + " down of its middle");
                Check(!Dies(RC.VotiveU[i], -RC.SocketKill + .15, RC.VotiveW[i]), "E6 the kill volume of socket " + i + " reaches up to the wax");
            }
            foreach (int side in new[] { -1, 1 })
                for (double w = 1; w < RC.ChuteLong - .5; w += 1)
                {
                    bool wall = Physics.Raycast(slope.TransformPoint(V(side * (RC.ChuteHalf - .2), RC.ChuteSide - .2, w)), slope.right * side, out var h, .6f, ~0, QueryTriggerInteraction.Ignore);
                    Check(wall && h.collider.name.StartsWith("RC chute wall", StringComparison.Ordinal), "E6 no wall beside the votive stand " + D(F(w)) + " down, side " + side);
                }
            if (failures.Count == before)
                Pass("E6 the votive stand (pattern " + RC.VotivePattern(seed) + "): " + wax + " points of whole wax, " + glass + " on glasses " + D(F(RC.VotiveTall)) + " m tall, " + open + " down in " + RC.VotiveGone + " open sockets with the kill volume at their feet; walls both sides");
        }

        // The organ: from the forecourt every key's front and top where the Rules put them at rest, its black keys, the cheeks at both
        // ends, the ledge and the walk; each trumpet's deck, the pit's kill volume under them and the air between; the grille past the
        // last one.
        static void E6Organ()
        {
            int before = failures.Count;
            Vector3 At(double right, double y, double on)
            {
                RC.OrganFrame.To(right, on, out double x, out double z);
                return V(x, y, z);
            }
            Vector3 into = At(0, 0, 1) - At(0, 0, 0);
            foreach (var key in content.GetComponentsInChildren<ChapelKey>(true))
            {
                int board = RC.KeyBoard(key.Index), place = RC.KeyPlace(key.Index);
                double right = RC.KeyX(place), on = RC.KeyOn(board), rest = RC.KeyRestY(board);
                Check(Mathf.Abs(L(key.transform.position).y - F(rest)) < .001f, "E6 key " + key.Index + " is built at " + D(L(key.transform.position).y) + ", it rests at " + D(F(rest)));
                foreach (double dx in new[] { -RC.KeyWide / 2 + .1, 0, RC.KeyWide / 2 - .3 })
                    foreach (double dz in new[] { -RC.KeyLong / 2 + .1, -RC.KeyLong / 2 + .9, RC.KeyLong / 2 - .3 })
                    {
                        var from = At(right + dx, 0, on + dz);
                        bool black = RC.KeyBlack(place) && dx > RC.KeyWide / 2 - RC.BlackWide - .07 && dz > RC.KeyLong / 2 - RC.BlackDeep;
                        float y = Down(from.x, rest, from.z, .6f, 2f, out string n);
                        Check(n == N.Key(key.Index) + (black ? " black" : " body") && Mathf.Abs(y - F(rest + (black ? RC.BlackTall : 0))) < .02f, "E6 key " + key.Index + "'s top: " + n + " at " + D(y));
                    }
                bool face = Ray(At(right, rest - .4, board * RC.KeyDeep - 1.2), into, 3f, out var h) && h.collider.name == N.Key(key.Index) + " body" && Mathf.Abs(h.distance - 1.2f) < .06f;
                Check(face, "E6 key " + key.Index + "'s front");
            }
            // Behind the keys the strips that never move, level with them at rest, all along up to the next keyboard's front.
            for (int board = 0; board + 1 < RC.KeyboardCount; board++)
                for (double right = -RC.OrganHalf + .2; right < RC.OrganHalf; right += .8)
                    foreach (double on in new[] { RC.StripOn(board) + .05, RC.StripOn(board) + RC.KeySlip / 2, (board + 1) * RC.KeyDeep - .05 })
                    {
                        var at = At(right, 0, on);
                        float y = Down(at.x, RC.KeyRestY(board), at.z, .6f, 2f, out string n);
                        Check(n == N.OrganStrip + " " + board && Mathf.Abs(y - F(RC.KeyRestY(board))) < .02f, "E6 the strip behind keyboard " + board + " at " + D(F(right)) + ": " + n + " at " + D(y));
                    }
            // Its cheeks: nobody walks round the ends of the keyboards, or off them.
            foreach (double right in new[] { RC.OrganHalf + .3, -RC.OrganHalf - RC.LedgeWalk / 2 })
                for (double up = .3; up < RC.KeyLift + .6; up += .5)
                {
                    bool shut = Ray(At(right, RC.NaveY + up, -1), into, 2f, out var h);
                    Check(shut && h.collider.name.StartsWith("RC organ cheek", StringComparison.Ordinal), "E6 beside the lowest keyboard " + D(F(right)) + " right, " + D(F(up)) + " up: " + (shut ? h.collider.name : "nothing"));
                }
            for (int board = 0; board < RC.KeyboardCount; board++)
            {
                bool shut = Ray(At(RC.OrganHalf - .3, RC.KeyRestY(board) + .6, RC.KeyOn(board)), At(1, 0, 0) - At(0, 0, 0), 1f, out var h);
                Check(shut && h.collider.name.StartsWith("RC organ cheek N", StringComparison.Ordinal), "E6 north of keyboard " + board + ": " + (shut ? h.collider.name : "nothing"));
            }
            foreach (double right in new[] { -RC.OrganHalf + .3, 0, RC.OrganHalf - .3 })
            {
                var at = At(right, 0, RC.StripOn(RC.KeyboardCount - 1) + .4);
                float y = Down(at.x, RC.LedgeY, at.z, 1f, 3f, out string n);
                Check(n == N.OrganLedge && Mathf.Abs(y - F(RC.LedgeY)) < .02f, "E6 the ledge at " + D(F(right)) + ": " + n + " at " + D(y));
            }
            for (double x = RC.TrumpetX0 - 1; x < RC.OrganX - RC.WalkOn - .4; x += .8)
            {
                float y = Down(x, RC.LedgeY, RC.LedgeSouth + RC.LedgeWalk / 2, 1f, 3f, out string n);
                Check(n.StartsWith(N.OrganLedge, StringComparison.Ordinal) && Mathf.Abs(y - F(RC.LedgeY)) < .02f, "E6 the walk at x " + D(F(x)) + ": " + n + " at " + D(y));
            }
            for (int k = 0; k < RC.TrumpetCount; k++)
            {
                foreach (double x in new[] { RC.TrumpetX0 + .1, RC.TrumpetMid, RC.TrumpetEnd(k) - .1 })
                {
                    float y = Down(x, RC.TrumpetTop(k), RC.TrumpetZ(k), 1f, 3f, out string n);
                    Check(n == N.Trumpet(k) && Mathf.Abs(y - F(RC.TrumpetTop(k))) < .02f, "E6 trumpet " + k + " at x " + D(F(x)) + ": " + n + " at " + D(y));
                    double gap = RC.TrumpetZ(k) + RC.TrumpetWide / 2 + RC.TrumpetGap / 2;
                    float air = Down(x, RC.TrumpetTop(k), gap, 1f, 5f, out string na);
                    Check(float.IsNaN(air), "E6 before trumpet " + k + " there is " + na + " at " + D(air));
                    bool dies = Physics.OverlapSphere(W(V(x, RC.PitTop - .3, gap)), .05f, ~0, QueryTriggerInteraction.Collide).Any(c => c.GetComponent<KillVolume>() != null);
                    Check(dies, "E6 no kill volume in the pit under trumpet " + k);
                }
            }
            bool grille = Ray(V(RC.GalleryX1 + 1, RC.GalleryY + 1, RC.GalleryZ1 + 1), Vector3.back, 2f, out var g);
            Check(grille && g.collider.name == "RC organ grille", "E6 past the last trumpet a leap east of the gallery meets " + (grille ? g.collider.name : "nothing"));
            float edge = Down(-27, RC.GalleryY, RC.GalleryZ1 - .2, 1f, 3f, out string en);
            Check(en == N.WestGallery && Mathf.Abs(edge - F(RC.GalleryY)) < .02f, "E6 the west gallery's north end: " + en + " at " + D(edge));
            // The forecourt: a whole floor from the chute's foot to the keyboards, out to its east wall.
            for (double z = RC.OrganZ - RC.OrganHalf + .4; z < RC.NaveZ1; z += .8)
                foreach (double x in new[] { RC.OrganX + .5, (RC.OrganX + RC.CourtX1) / 2, RC.CourtX1 - .5 })
                {
                    float y = Down(x, RC.NaveY, z, 1f, 3f, out string n);
                    Check(Mathf.Abs(y - F(RC.NaveY)) < .02f, "E6 before the keyboards at x " + D(F(x)) + ", z " + D(F(z)) + ": " + n + " at " + D(y));
                }
            if (failures.Count == before) Pass("E6 the organ: every one of " + RC.AllKeys + " keys' tops and fronts, the still strips between the keyboards, the cheeks beside them, the ledge and the walk behind them, the court before them; " + RC.TrumpetCount + " trumpets with nothing between them but the pit and its kill volume, the grille past the last");
        }

        // The bridge of light: every pane that can ever be lit has its solid, flush with the galleries; under every other the
        // nave, more than FallRespawn down or a kill volume first; the galleries meet its ends; the kill volume clear of the
        // chute's pawns.
        static void E6Light()
        {
            int before = failures.Count, held = 0, dark = 0;
            for (int p = 0; p < RC.PaneCount; p++)
            {
                double s = RC.PaneS(p / RC.PaneRows), d = RC.PaneD(p % RC.PaneRows);
                RC.LightFrame.To(d, s, out double x, out double z);
                float y = Down(x, RC.GalleryY, z, 1f, 5f, out string n);
                bool floor = n.StartsWith(N.WestGallery, StringComparison.Ordinal) || n.StartsWith(N.EastGallery, StringComparison.Ordinal);
                if (RC.KindOf(p) == RC.PaneKind.Dark)
                {
                    dark++;
                    Check(float.IsNaN(y) || floor, "E6 the hole at pane " + p + " (" + D(F(s)) + " along, " + D(F(d)) + " right): " + n + " at " + D(y));
                    continue;
                }
                held++;
                Check((n == N.Pane(p) || floor) && Mathf.Abs(y - F(RC.GalleryY)) < .04f, "E6 pane " + p + " (" + D(F(s)) + " along, " + D(F(d)) + " right): " + n + " at " + D(y));
            }
            // Off either gallery onto the lattice: no gap at its two ends.
            for (double d = -RC.LightHalf + .3; d < RC.LightHalf; d += .5)
                foreach (double s in new[] { -.25, .05, RC.LightLong - .05, RC.LightLong + .25 })
                {
                    if (d < -1 && s < 1) continue;   // the lattice's left corner lies over the west gallery
                    RC.LightFrame.To(d, s, out double x, out double z);
                    int pane = RC.PaneAt(s, d);
                    if (pane >= 0 && RC.KindOf(pane) == RC.PaneKind.Dark) continue;
                    float y = Down(x, RC.GalleryY, z, 1f, 3f, out string n);
                    Check(Mathf.Abs(y - F(RC.GalleryY)) < .04f, "E6 the lattice's end at " + D(F(s)) + " along, " + D(F(d)) + " right: " + n + " at " + D(y));
                }
            // The chute's pawns pass under the kill volume, a jump off a glass's throw and all.
            for (double on = 0; on <= RC.ChuteRun + 4; on += .5)
                foreach (double right in new[] { -RC.ChuteHalf, 0, RC.ChuteHalf })
                {
                    RC.ChuteFrame.To(right, on, out double x, out double z);
                    var at = W(V(x, RC.ChuteY(on) + RC.PawnTall + RC.JumpRise + .2, z));
                    var kill = Physics.OverlapSphere(at, .05f, ~0, QueryTriggerInteraction.Collide).FirstOrDefault(c => c.GetComponent<KillVolume>() != null);
                    Check(kill == null, "E6 the chute " + D(F(on)) + " m down, " + D(F(right)) + " across: a jumping pawn's head is in " + (kill != null ? kill.name : ""));
                }
            // Under the holes the kill volume waits.
            for (int col = 0; col < RC.PaneCols; col++)
                foreach (double d in new[] { -RC.LightHalf - .3, 0, RC.LightHalf + .3 })
                {
                    RC.LightFrame.To(d, RC.PaneS(col), out double x, out double z);
                    bool under = Physics.OverlapSphere(W(V(x, (RC.LightKillY0 + RC.LightKillY1) / 2, z)), .05f, ~0, QueryTriggerInteraction.Collide).Any(c => c.GetComponent<KillVolume>() != null);
                    Check(under, "E6 no kill volume under the bridge of light at " + D(F(RC.PaneS(col))) + " along, " + D(F(d)) + " right");
                }
            if (failures.Count == before)
                Pass("E6 the bridge of light: " + held + " panes solid and flush with the galleries, " + dark + " holes open, its ends on both galleries, the kill volume under all of it and over the chute's pawns");
        }

        // The crossing: every censer's plate where the Rules put it, over nothing but the depth and its kill volume, no part of the
        // building in the way of its bowl, its foot, its chain or who stands on it over its whole swing; the gallery's edge and
        // the apron the leaps end on.
        static void E6Bridge()
        {
            int before = failures.Count;
            Vector3 At(double s, double d, double y)
            {
                RC.BridgeFrame.To(d, s, out double x, out double z);
                return V(x, y, z);
            }
            var moving = new HashSet<Collider>(content.GetComponentsInChildren<ChapelCenser>(true).SelectMany(c => c.GetComponentsInChildren<Collider>(true)));
            foreach (var censer in content.GetComponentsInChildren<ChapelCenser>(true))
            {
                var at = L(censer.transform.position);
                float y = Down(at.x, at.y, at.z, .8f, 2f, out string n);
                Check(n.StartsWith(N.Censer(censer.Place) + " plate", StringComparison.Ordinal) && Mathf.Abs(y - at.y) < .02f, "E6 censer " + censer.Place + ": " + n + " at " + D(y));
                for (int i = 0; i <= 40; i++)
                {
                    double t = RC.SwingPeriod * i / 40, s = RC.CenserMid(censer.Place);
                    RC.CenserAt(t, 1, censer.Place, out double d, out double top, out _);
                    Vector3 mid = W(At(s, d, top + .5)), pivot = W(At(s, 0, RC.PivotY(censer.Place))), up = (pivot - W(At(s, d, top))).normalized;
                    // A pawn standing anywhere on the plate, the bowl, its foot and the chain, clear of the building.
                    var hit = new[]
                    {
                        Physics.OverlapCapsule(mid, mid + Vector3.up * .5f, F(RC.PlateR) - .1f, ~0, QueryTriggerInteraction.Ignore), Physics.OverlapSphere(W(At(s, d, top - .6)), F(RC.CenserR), ~0, QueryTriggerInteraction.Ignore),
                        Physics.OverlapSphere(W(At(s, d, top - 1.95)), .75f, ~0, QueryTriggerInteraction.Ignore), Physics.OverlapCapsule(W(At(s, d, top)) + up * 2f, pivot, .25f, ~0, QueryTriggerInteraction.Ignore),
                    }.SelectMany(c => c).FirstOrDefault(c => !moving.Contains(c));
                    Check(hit == null, "E6 censer " + censer.Place + " at " + D(F(d)) + " to the right, " + D(F(top)) + " up meets " + (hit != null ? hit.name : ""));
                }
            }
            // The two ledges, as wide as the swing, a rail either side of each, nothing between them but the censers.
            for (int end = 0; end < 2; end++)
            {
                double floor = end == 0 ? RC.GalleryY : RC.AltarY, on = end == 0 ? RC.CenserLedge / 2 : RC.BridgeRun - RC.CenserLedge / 2, edge = end == 0 ? RC.CenserLedge : RC.BridgeRun - RC.CenserLedge;
                foreach (double d in new[] { RC.LedgeLeft + .15, 0, RC.LedgeRight - .15 })
                    foreach (double s in new[] { on, edge + (end == 0 ? -.1 : .1) })
                    {
                        var a = At(s, d, 0);
                        float y = Down(a.x, floor, a.z, 1f, 3f, out string n);
                        Check(n == N.CenserLedge(end) && Mathf.Abs(y - F(floor)) < .02f, "E6 the censers' ledge " + end + ", " + D(F(d)) + " right: " + n + " at " + D(y));
                    }
                foreach (int s in new[] { -1, 1 })
                {
                    var from = At(on, s < 0 ? RC.LedgeLeft + .5 : RC.LedgeRight - .5, floor + .6);
                    bool shut = Ray(from, At(0, s, 0) - At(0, 0, 0), 1.2f, out var h);
                    Check(shut && h.collider.name.StartsWith(N.CenserLedge(end) + " rail", StringComparison.Ordinal), "E6 beside the censers' ledge " + end + ": " + (shut ? h.collider.name : "nothing"));
                }
            }
            for (int i = 0; i + 1 < RC.CenserCount; i++)
            {
                var a = At((RC.CenserMid(i) + RC.CenserMid(i + 1)) / 2, 0, 0);
                float y = Down(a.x, RC.CenserLow(i), a.z, 1f, 5f, out string n);
                Check(float.IsNaN(y), "E6 between censers " + i + " and " + (i + 1) + " there is " + n);
            }
            foreach (double d in new[] { -RC.BridgeHalf + .4, 0, RC.BridgeHalf - .4 })
            {
                var a = At(-.2, d, 0);
                float y = Down(a.x, RC.GalleryY, a.z, 1f, 3f, out string n);
                Check(n == N.EastGallery && Mathf.Abs(y - F(RC.GalleryY)) < .02f, "E6 the edge the censers come to, " + D(F(d)) + " right: " + n + " at " + D(y));
                a = At(RC.BridgeRun + .2, d, 0);
                y = Down(a.x, RC.AltarY, a.z, 1f, 3f, out n);
                Check(n.StartsWith(N.AltarFoot, StringComparison.Ordinal) && Mathf.Abs(y - F(RC.AltarY)) < .02f, "E6 the apron's edge, " + D(F(d)) + " right: " + n + " at " + D(y));
            }
            // Whoever falls anywhere on the way over goes back before he is down: so does whoever is thrown off to the side.
            for (double s = .5; s < RC.BridgeRun - .5; s += 1)
                foreach (double d in new[] { -RC.CenserKillHalf + .3, -3, 0, 3, RC.CenserKillHalf - .3 })
                {
                    bool dies = Physics.OverlapSphere(W(At(s, d, (RC.CenserKillY0 + RC.CenserKillY1) / 2)), .05f, ~0, QueryTriggerInteraction.Collide).Any(c => c.GetComponent<KillVolume>() != null);
                    Check(dies, "E6 no kill volume under the censers " + D(F(s)) + " m along, " + D(F(d)) + " right");
                }
            for (double s = 7; s < RC.BridgeRun - 1; s += 1)
            {
                var a = At(s, 0, 0);
                bool dies = Physics.OverlapSphere(W(V(a.x, RC.KillTop - .3, a.z)), .05f, ~0, QueryTriggerInteraction.Collide).Any(c => c.GetComponent<KillVolume>() != null);
                Check(dies, "E6 no kill volume deep under the censers " + D(F(s)) + " m along");
            }
            if (failures.Count == before) Pass("E6 the crossing: all " + RC.CenserCount + " censers' plates, clear of the building over their whole swing, bowl, foot and chain, nothing between them, the depth under them, their two ledges, the gallery's edge and the apron");
        }

        // ------------------------------------------------------------------ Play

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Chapel (Play)", false, 214)]
        public static void RunPlayMenu() => RunPlayBatch();

        public static void RunPlayBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Header("Play", "the chapel alone in Play Mode at " + Fmt(PlayEntry) + ", seed " + PlaySeed + ": P1 every body kinematic, P6 the angel's jet set off by hand " +
                   "and watched through its phases, P2 to P5 the doors, the dishes, the panes, the keys and the censers against the clock, P10 the waves' shape, P7 the pictures' brightness with the scene's lights and without, P9 no error logged, and pictures.\nNot a play test with people and not online.");
            AssetDatabase.ImportAsset(SectionPrefab, ImportAssetOptions.ForceUpdate);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 0);
            requestedAt = idleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static double requestedAt, idleAt;

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - requestedAt > 120f)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Log("FAIL: Editor startup did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idleAt = now; return; }
            if (now - idleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            Log("Beginning Play Mode after Editor startup settled");
            EditorApplication.isPlaying = true;
        }

        static bool NoCapture => Array.IndexOf(Environment.GetCommandLineArgs(), "-chapelNoCapture") >= 0;

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                failures.Clear(); errors.Clear(); pictures.Clear();
                stage = 0; stopping = false; section = null; frame = null; content = null;
                beganAt = EditorApplication.timeSinceStartup;
                Application.logMessageReceived += OnLog;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
                RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1.15f;
                DynamicGI.UpdateEnvironment();
                var sun = new GameObject("Validation sun").AddComponent<Light>();
                sun.type = LightType.Directional; sun.intensity = 1.2f; sun.color = Color.white; sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(55f, -25f, 0f);
                RenderSettings.sun = sun;
                captureCamera = new GameObject("Validation camera").AddComponent<Camera>();
                captureCamera.clearFlags = CameraClearFlags.Skybox;
                captureCamera.nearClipPlane = .1f; captureCamera.farClipPlane = 800f;
                captureCamera.enabled = true;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        const int Looks = 8;
        const float LookPause = 1.7f;

        static ChapelDrum[] drums;
        static ChapelKey[] keys;
        static Renderer[] next, down;      // what each key tells
        static ChapelCenser[] censers;
        static ChapelFont font;
        static ChapelRose rose;
        static ChapelWave wave;               // the east stair's
        static ChapelWave[] waves;
        static ChapelCue[] doorLamps;
        static int looks, panesUp, panesDown;

        static void Next(int to)
        {
            stage = to;
            stageAt = Time.time;
        }

        static float Waited => Time.time - stageAt;

        static void Tick()
        {
            if (!EditorApplication.isPlaying || stopping) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            try
            {
                if (EditorApplication.timeSinceStartup - beganAt > RuntimeLimit)
                    throw new InvalidOperationException("the chapel check exceeded " + RuntimeLimit + " seconds");
                if (pictures.Count > 0) { pictures.Dequeue()(); return; }
                switch (stage)
                {
                    case 0:
                        Place();
                        Next(1);
                        return;
                    case 1:
                        if (Waited < Settle) return;
                        Physics.SyncTransforms();
                        Kinematic();
                        LitCube();
                        Overview();
                        Cost("the nave from the west gallery", V(RC.NaveX0 + 1.5, RC.GalleryY + 2.5, RC.NaveZ0 + 4.6), V(RC.NaveX1, RC.WindowY, RC.WindowZ), 60f);
                        Cost("the font from the entry", V(0, 2.5, 2), V(0, 1, RC.FontZ), 60f);
                        Cost("the stair from the landing", OnStair(97, 18.2, 3.4), OnStair(45, 18.5, 1.5), 60f);
                        Cost("the crossing from the east gallery", V(0, RC.GalleryY + 2.5, 87.7), V(-12, RC.AltarY, 122.7), 60f);
                        Next(2);
                        return;
                    case 2:
                        font.Pay(RC.JetSouls + 2);
                        Next(3);
                        return;
                    case 3:
                        // Mid-way: the jet rising.
                        if (Waited < MidwayAt) return;
                        Midway();
                        Next(4);
                        return;
                    case 4:
                        if (Waited < 7f) return;
                        AllBack();
                        Next(5);
                        return;
                    case 5:
                        // The clock's devices, looked at again and again as the ring and the wheel go round.
                        if (Waited < LookPause) return;
                        OnTheClock();
                        looks++;
                        Next(looks < Looks ? 5 : 6);
                        return;
                    case 6:
                        ClockDone();
                        Finish();
                        return;
                }
            }
            catch (Exception e)
            {
                Log("FAIL: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                failures.Add("the check stopped: " + e.GetType().Name + ": " + e.Message);
                ObstacleClock.Use(null);
                End("Play");
                StopPlay(1);
            }
        }

        static void Place()
        {
            new GameObject("Physics profile (chapel check)").AddComponent<PhysicsProfile>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (prefab == null) throw new InvalidOperationException("no section prefab at " + SectionPrefab);
            ObstacleClock.Use(() => T0 + Time.timeSinceLevelLoad);
            var holder = new GameObject("Royal chapel check");
            holder.SetActive(false);
            var go = Object.Instantiate(prefab, holder.transform);
            go.name = prefab.name;
            section = go.GetComponent<PawnRushSection>();
            section.PlaceEntryOn(new Pose(PlayEntry, Quaternion.identity));
            section.Configure(LateSlot, PlaySeed, 6, T0 - StartLead);
            holder.SetActive(true);
            frame = section.transform;
            content = frame.Find(RoyalChapelSection.ContentName);
            if (content == null) throw new InvalidOperationException("the chapel did not build its " + RoyalChapelSection.ContentName);
            drums = content.GetComponentsInChildren<ChapelDrum>();
            keys = content.GetComponentsInChildren<ChapelKey>().OrderBy(k => k.Index).ToArray();
            Renderer[] Told(string what) => keys.Select(k => k.GetComponentsInChildren<Renderer>(true).First(r => r.name.StartsWith("Cue key " + what + " " + k.Index + " ", StringComparison.Ordinal))).ToArray();
            next = Told("next");
            down = Told("down");
            censers = content.GetComponentsInChildren<ChapelCenser>();
            font = content.GetComponentInChildren<ChapelFont>();
            rose = content.GetComponentInChildren<ChapelRose>();
            waves = content.GetComponentsInChildren<ChapelWave>().OrderBy(w => w.Side).ToArray();
            wave = waves[0];
            doorLamps = Enumerable.Range(0, RC.DrumCount).Select(k => content.GetComponentsInChildren<ChapelCue>(true).First(c => c.name.StartsWith("Cue drum " + k, StringComparison.Ordinal))).ToArray();
            looks = panesUp = panesDown = 0;
            Log("Placed at " + Fmt(PlayEntry) + ", slot " + (LateSlot + 1) + ", seed " + PlaySeed);
        }

        // P1: every body kinematic, the round's seed through.
        static void Kinematic()
        {
            int bodies = 0, loose = 0;
            foreach (var body in content.GetComponentsInChildren<Rigidbody>(true))
            {
                bodies++;
                if (!body.isKinematic) loose++;
            }
            Check(loose == 0, "P1 " + loose + " of " + bodies + " bodies are not kinematic");
            var round = content.GetComponent<ChapelRound>();
            Check(round != null && round.Seed == PlaySeed, "P1 the chapel's seed is " + (round != null ? round.Seed : -1) + ", the round's " + PlaySeed);
            Check(drums.Length == RC.DrumCount && keys.Length == RC.AllKeys && censers.Length == RC.CenserCount && font != null && rose != null && waves.Length == RC.StairCount, "P1 the devices woke");
            // The candles this round leaves out: their glasses gone, solid and picture, and the red ring in the open socket.
            for (int i = 0; i < RC.VotiveCount; i++)
            {
                bool gone = RC.VotiveEmpty(PlaySeed, i), stands = content.GetComponentsInChildren<Collider>().Any(c => c.name == N.Votive(i) + " solid"), ring = content.GetComponentsInChildren<Renderer>().Any(r => r.name.StartsWith("Cue socket " + i + " ", StringComparison.Ordinal));
                Check(stands != gone && ring == gone, "P1 votive candle " + i + (gone ? " should be missing" : " should stand") + " with seed " + PlaySeed + (stands ? ", its glass stands" : ", no glass") + (ring ? ", a red ring" : ""));
            }
            if (failures.Count == 0) Pass("P1 all " + bodies + " bodies kinematic; the seed " + PlaySeed + " through");
        }

        const float MidwayAt = 1.45f;

        // P6 mid-way: MidwayAt after it was set off.
        static void Midway()
        {
            int before = failures.Count;
            Check(font.Phase == RC.JetRising && font.Blows == 0 && font.SoulCue(0) == RC.Cue.Warn, "P6 paid " + (RC.JetSouls + 2) + " lives the angel's jet is in phase " + font.Phase + ", blown " + font.Blows + " times");
            if (failures.Count == before) Pass("P6 mid-way (" + D(Waited) + " s after): the angel's jet rising");
            Picture("mid_font", V(0, 4.2, 4), V(0, .4, RC.FontZ), 70f);
        }

        // About 8.5 s after: back at rest.
        static void AllBack()
        {
            int before = failures.Count;
            Check(font.Phase == RC.JetRest && font.Blows == 1 && font.Souls == 2 && font.SoulCue(1) == RC.Cue.Go && font.SoulCue(2) == RC.Cue.Off,
                  "P6 the angel's jet: phase " + font.Phase + ", blown " + font.Blows + " times, " + font.Souls + " lives left");
            if (failures.Count == before)
                Pass("P6 " + D(Waited + MidwayAt) + " s after it was set off the angel's jet blew once for five lives of seven, two of its candles still lit");
        }

        // P2 to P5: every door, dish, key and censer where the clock has it, the doors' and the keys' lamps telling so, every pane solid
        // exactly while its light holds it.
        static void OnTheClock()
        {
            double now = ObstacleClock.Now;
            foreach (var door in drums)
            {
                var body = door.GetComponent<Rigidbody>();
                float off = Quaternion.Angle(Quaternion.Inverse(frame.rotation) * body.rotation, Quaternion.Euler(0f, F(RC.DrumAngle(now, PlaySeed, door.Door)), 0f));
                Check(off < 8f && (L(body.position) - V(RC.DrumX[door.Door], RC.LoftY, RC.ScreenZ)).magnitude < .02f, "P2 door " + door.Door + " is turned " + D(off) + " degrees from where the clock has it");     // (up to 170 degrees a second)
                RC.Cue told = RC.DrumCue(now - .04, PlaySeed, door.Door), telling = RC.DrumCue(now + .04, PlaySeed, door.Door);
                var lamp = doorLamps[door.Door].GetComponent<Renderer>();
                if (told == telling)
                    Check(lamp.enabled == (told != RC.Cue.Off) && (told == RC.Cue.Off || lamp.sharedMaterial == (told == RC.Cue.Go ? ChapelLook.CueGreen : ChapelLook.CueAmber)), "P2 door " + door.Door + "'s lamp is " + (lamp.enabled ? lamp.sharedMaterial.name : "out") + ", the Rules " + told);
            }
            for (int k = 0; k < RC.DishCount; k++)
            {
                RC.DishPoint(now, PlaySeed, k, out double x, out double z);
                var at = L(font.Dish(k).GetComponent<Rigidbody>().position);
                float off = (at - V(x, RC.DishTop, z)).magnitude;
                Check(off < .1f, "P3 dish " + k + " is " + D(off) + " m from where the clock has it");
                Check(font.Dish(k).Lean.magnitude < .01f, "P3 dish " + k + " leans with nobody on it");
                if (RC.DishTurns(now - .1, PlaySeed, k) == RC.DishTurns(now + .1, PlaySeed, k))
                    Check(font.Dish(k).Flares == RC.DishTurns(now, PlaySeed, k), "P3 dish " + k + "'s candles flare " + font.Dish(k).Flares + ", the timetable says " + RC.DishTurns(now, PlaySeed, k));
                if (RC.DishNearsWall(now - .1, PlaySeed, k) == RC.DishNearsWall(now + .1, PlaySeed, k))
                    Check(font.Dish(k).NearsWall == RC.DishNearsWall(now, PlaySeed, k), "P3 dish " + k + " says of the wall of water " + font.Dish(k).NearsWall + ", the Rules " + RC.DishNearsWall(now, PlaySeed, k));
            }
            foreach (var key in keys)
            {
                RC.OrganFrame.To(RC.KeyX(RC.KeyPlace(key.Index)), RC.KeyOn(RC.KeyBoard(key.Index)), out double x, out double z);
                float off = (L(key.GetComponent<Rigidbody>().position) - V(x, RC.KeyTop(now, PlaySeed, key.Index), z)).magnitude;
                Check(off < .2f, "P5 key " + key.Index + " is " + D(off) + " m from where the clock has it");     // (a key sinks at up to 13 m/s)
                RC.Cue then = RC.KeyCue(now - .06, PlaySeed, key.Index), soon = RC.KeyCue(now + .04, PlaySeed, key.Index);
                if (then == soon) Check(next[key.Index].enabled == (then == RC.Cue.Warn) && down[key.Index].enabled == (then == RC.Cue.Go), "P5 key " + key.Index + " tells " + (down[key.Index].enabled ? "green" : next[key.Index].enabled ? "amber" : "nothing") + ", the Rules " + then);
            }
            foreach (var censer in censers)
            {
                RC.CenserAt(now, PlaySeed, censer.Place, out double d, out double top, out _);
                RC.BridgeFrame.To(d, RC.CenserMid(censer.Place), out double x, out double z);
                float off = (L(censer.GetComponent<Rigidbody>().position) - V(x, top, z)).magnitude;
                Check(off < .15f, "P5 censer " + censer.Place + " is " + D(off) + " m from where the clock has it");
            }
            for (int i = 0; i < rose.PaneCount; i++)
            {
                int pane = rose.PaneOf(i);
                bool then = RC.PaneHolds(now - .05, PlaySeed, pane), soon = RC.PaneHolds(now + .05, PlaySeed, pane);
                if (rose.Holds(i)) panesUp++;
                else panesDown++;
                if (then != soon) continue;   // changing just now
                Check(rose.Holds(i) == then, "P4 pane " + pane + " is " + (rose.Holds(i) ? "solid" : "open") + ", the Rules say " + (then ? "solid" : "open"));
            }
            foreach (var w in waves) Water(w, now);
            LightPicture("light_" + looks);
            // The doors turning, the organ playing and the censers swinging, from where a player stands.
            Picture("doors_" + looks, V(-1.6, RC.LoftY + 3.6, RC.TerraceZ0 - 1.2), V(0, RC.LoftY + 2.6, RC.FacadeZ), 74f);
            if (looks % 2 == 0) Picture("keys_" + looks, In(RC.OrganFrame, 1.2, -6.5, RC.NaveY + 3), In(RC.OrganFrame, 0, 3, 1.6), 72f);
            else Picture("censers_" + looks, In(RC.BridgeFrame, 0, -4.6, RC.GalleryY + 3.1), In(RC.BridgeFrame, 0, 14, RC.GalleryY + .6), 72f);
            if (looks % 3 == 0) Picture("censers_side_" + looks, V(-15, 9.5, 100.7), V(-5, 7.6, 107.7), 80f);
        }

        // P10: the wave as it is drawn at a clock time: its front where the Rules have it, behind that just as high over the steps, but for
        // the little waves on its crest. The west one is the east one's mirror image, on its own beat.
        static void Water(ChapelWave wave, double now)
        {
            wave.Show(now);
            double since = RC.WaveSince(now, PlaySeed, wave.Side);
            var sheet = wave.GetComponentsInChildren<MeshFilter>(true).First(f => f.name.StartsWith("Cue water wave", StringComparison.Ordinal));
            bool runs = RC.WaveRuns(since);
            Check(sheet.GetComponent<Renderer>().enabled == runs, "P10 the wave is " + (runs ? "not " : "") + "drawn " + D(F(since)) + " s after the last came down");
            if (!runs) return;
            var at = sheet.sharedMesh.vertices;
            var uv = new List<Vector3>();
            sheet.sharedMesh.GetUVs(0, uv);
            Check(at.Length == wave.Shape.At.Length && uv.Count == at.Length, "P10 the wave's mesh is not its shape");
            int wet = 0;
            float apart = 0f, highest = 0f;
            for (int row = 0; row < ChapelWaveSheet.FaceRows; row++)
                for (int k = ChapelWaveSheet.Skirt; k < ChapelWaveSheet.FaceColumns; k++)
                {
                    int q = row * ChapelWaveSheet.FaceColumns + k;
                    var p = L(sheet.transform.TransformPoint(at[q]));
                    if (wave.Side == 1) p.x = 2f * F(RC.FontX) - p.x;
                    double dx = p.x - RC.FontX, dz = p.z - RC.FontZ, a = Math.Atan2(dx, dz) * RC.Rad, r = Math.Sqrt(dx * dx + dz * dz), s = RC.StairS(a);
                    float over = p.y - F(RC.StairY(a)), high = F(RC.WaveHeight(since, s, r));
                    if (row == 0)
                    {
                        // (beside the wall as it is a little further down or up; under the jar not where the water has not spread to)
                        double At(double off) => RC.WaveHeight(since, s + off, Math.Min(r, RC.WallAt(RC.StairAngle(s + off)) - .01));
                        if (s > RC.WaveS1 + .3 && s < RC.WaveS0 - .3 && RC.WaveCrest(s + .25, r - .1, RC.WallAt(RC.StairAngle(s + .25))) > .3) Check(At(-.04) < .06 && At(.25) > .05, "P10 the front is drawn " + D(F(s)) + " m up the stair, " + D(F(r)) + " out, not where the Rules have it");
                        continue;
                    }
                    if (row < ChapelWaveSheet.CurlRows || over < .03f || uv[q].z < 0f) continue;
                    wet++;
                    highest = Mathf.Max(highest, over);
                    apart = Mathf.Max(apart, Mathf.Abs(over - high) - .1f * high);
                }
            Check(apart < .06f, "P10 " + D(F(since)) + " s after it came down the wave is drawn up to " + D(apart) + " m from where the Rules have it");
            waveLooks.Add((wave.Side == 0 ? "east " : "west ") + D(F(since)) + " s: " + wet + " points up to " + D(highest) + " m");
        }

        static readonly List<string> waveLooks = new List<string>();

        // P10: all over the faces of the wave, through a whole one: none of it comes far into a shell's hollow (the shader ends it between
        // two points, a hand's width apart), and it goes over the rim of every shell.
        static void Hollows()
        {
            double now = ObstacleClock.Now, start = now - RC.WaveSince(now, PlaySeed) + RC.WavePeriod;
            const int parts = 6;
            float deepest = 0f, most = 0f;
            string where = "none";
            int looked = 0, times = 0;
            var over = new float[RC.ScallopCount];
            for (double since = .02; RC.WaveRuns(since); since += .025, times++)
            {
                wave.Show(start + since);
                Vector3[] at = wave.Shape.At, uv = wave.Shape.Uv;
                var faces = wave.Shape.Faces;
                float now1 = 0f;
                for (int i = 0; i < ChapelWaveSheet.FaceFaces * 3; i += 3)
                {
                    int A = faces[i], B = faces[i + 1], C = faces[i + 2];
                    if (uv[A].z < 0f && uv[B].z < 0f && uv[C].z < 0f) continue;
                    double s0 = RC.StairS(Math.Atan2(at[A].x - RC.FontX, at[A].z - RC.FontZ) * RC.Rad);
                    int k = Enumerable.Range(0, RC.ScallopCount).OrderBy(n => Math.Abs(RC.ScallopS(n) - s0)).First();
                    if (Math.Abs(RC.ScallopS(k) - s0) > 1.4) continue;
                    float size = Vector3.Cross(at[B] - at[A], at[C] - at[A]).magnitude * .5f / (parts * (parts + 1) * .5f);
                    for (int a = 0; a < parts; a++)
                        for (int b = 0; a + b < parts; b++)
                        {
                            float u = (a + 1f / 3f) / parts, v = (b + 1f / 3f) / parts, w = 1f - u - v;
                            looked++;
                            if (uv[A].z * w + uv[B].z * u + uv[C].z * v < 0f) continue;
                            var spot = at[A] * w + at[B] * u + at[C] * v;
                            double dx = spot.x - RC.FontX, dz = spot.z - RC.FontZ, angle = Math.Atan2(dx, dz) * RC.Rad, s = RC.StairS(angle), r = Math.Sqrt(dx * dx + dz * dz), high = spot.y - RC.StairY(angle);
                            RC.ByScallop(k, s, r, out double c, out double d);
                            if (Math.Abs(c) < .6 && Math.Abs(d - RC.ScallopCup(c)) < .15) over[k] = Mathf.Max(over[k], F(high));
                            if (Math.Abs(c) > .9) continue;
                            // How far in: off the shell's back, under the roof, short of where that comes down.
                            float inside = F(Math.Min(Math.Min((d - RC.ScallopBackAt(c, high)) / RC.ScallopSlant(c), RC.WaveRoof(s, r) - high), (RC.LeeFoot(c) - d) / RC.ScallopSlant(c)));
                            if (inside <= .03f) continue;
                            now1 += size;
                            if (inside <= deepest) continue;
                            deepest = inside;
                            where = "shell " + k + ", " + D(F(c)) + " from its middle, " + D(F(d)) + " down, " + D(F(high)) + " up, " + D(F(since)) + " s after it came down";
                        }
                }
                most = Mathf.Max(most, now1);
            }
            Check(times > 50 && looked > 100000, "P10 the hollows were looked into only " + times + " times, at " + looked + " points");
            Check(deepest < .22f && most < .08f, "P10 water drawn " + D(deepest) + " m deep in a hollow, " + D(most * 100f) + " dm2 at once: " + where);
            for (int k = 0; k < RC.ScallopCount; k++) Check(over[k] > RC.ScallopTall + .15, "P10 over shell " + k + " the water is drawn only " + D(over[k]) + " m high");
            waveLooks.Add("over the shells " + string.Join(" / ", over.Select(x => D(x))) + " m high; in the hollows at " + times + " times at most " + D(deepest) + " m deep and " + D(most * 100f) + " dm2 at once");
        }

        // The east stair with the wave as it is `since` seconds after coming down (below 0: before it does).
        static void WavePicture(string name, double since, Vector3 eye, Vector3 target, float fieldOfView) =>
            Picture(name, eye, target, fieldOfView, () =>
            {
                double now = ObstacleClock.Now;
                foreach (var w in waves) w.Show(now - RC.WaveSince(now, PlaySeed) + RC.WavePeriod + since);
            });

        // `a` degrees round the font, r out from its middle, y up.
        static Vector3 OnFont(double a, double r, double y)
        {
            RC.FontPoint(a, r, out double x, out double z);
            return V(x, y, z);
        }

        // A point of the stair, `up` over its slope.
        static Vector3 OnStair(double a, double r, double up)
        {
            RC.FontPoint(a, r, out double x, out double z);
            return V(x, RC.StairY(a) + up, z);
        }

        // A point of a frame of the Rules', `y` up in the section.
        static Vector3 In(RC.Turned f, double right, double on, double y)
        {
            f.To(right, on, out double px, out double pz);
            return V(px, y, pz);
        }

        static void ClockDone()
        {
            Hollows();
            if (!failures.Any(f => f.StartsWith("P10", StringComparison.Ordinal))) Pass("P10 the waves of water drawn where and as high as the Rules have them, over every shell and hardly in a hollow (" + string.Join(", ", waveLooks) + ")");
            int bad = failures.Count(f => f.StartsWith("P2", StringComparison.Ordinal) || f.StartsWith("P3", StringComparison.Ordinal) || f.StartsWith("P4", StringComparison.Ordinal) || f.StartsWith("P5", StringComparison.Ordinal));
            if (bad == 0)
                Pass("P2, P3, P4, P5 at " + Looks + " moments " + D(LookPause) + " s apart: the three doors and their lamps, all " + RC.DishCount + " dishes, " + keys.Length + " keys and " + censers.Length + " censers at the clock's places, the keys' amber and green as the Rules have them; all " + rose.PaneCount +
                     " panes solid exactly while their light holds them (" + panesUp + " solid, " + panesDown + " open; pattern " + RC.ShutterPattern(PlaySeed) + ", way " + RC.ShutterWay(PlaySeed) + ")");
        }

        // From the west gallery's edge, at a pawn's camera, up the bridge at the window.
        static void LightPicture(string name)
        {
            if (looks % 2 != 0) return;
            RC.LightFrame.To(1, -4.5, out double x, out double z);
            RC.LightFrame.To(0, 24, out double x2, out double z2);
            Picture(name, V(x, RC.GalleryY + 3.4, z), V(x2, RC.GalleryY + 2.6, z2), 70f);
        }

        // The pictures at rest: the chapel from above in three stretches and from its ways.
        static void Overview()
        {
            Top("top_court", 0f, 23f, 27f);
            Top("top_nave", F(RC.NaveX0 + RC.NaveX1) * .5f, F(RC.NaveZ0 + RC.NaveZ1) * .5f, 30f);
            Top("top_belfry", F(RC.AltarX) * .5f, 117.7f, 28f);
            Picture("view_entry", V(0, 3.4, .6), V(0, -1, RC.FontZ), 75f);
            Picture("view_font_high", V(-10, 9, 6), V(2, -1.5, RC.FontZ + 1), 70f);
            Picture("view_court", V(0, 4.2, 3.2), V(0, 5.6, RC.FacadeZ), 80f);
            Picture("view_court_high", V(12, 13, 5), V(-3, 2, 32), 82f);
            Picture("view_court_west", V(9, 3.2, 12), V(-16, 4.5, 34), 80f);
            Picture("view_front", V(0, 7.4, 22), V(0, 11.5, RC.FacadeZ), 84f);
            // The walls of water: from the balcony, from a dish that is about to go through, from the inner ring's way round its end, from the landing.
            Picture("font_entry", V(0, 2.4, 1.2), V(0, .6, 20), 74f);
            Picture("font_entry_east", V(-1.5, 2.2, 4.5), V(10, 1.4, 16.5), 70f);
            Picture("font_wall_near", OnFont(148, 13.1, 1.9), OnFont(118, 10.5, .8), 72f);
            Picture("font_wall_inner", OnFont(168, 5.2, 2.2), OnFont(108, 7.6, .7), 74f);
            Picture("font_wall_landing", OnFont(97, 18.4, 2.6), OnFont(130, 9, .6), 72f);
            Picture("font_wall_west", OnFont(-150, 12.4, 2.4), OnFont(-119, 11, 1), 72f);
            Picture("font_high", V(0, 15, 3), V(0, -1, 25), 74f);
            Picture("view_terrace", V(-5.5, RC.LoftY + 3, RC.TerraceZ0 + .6), V(1, RC.LoftY + 2.4, RC.FacadeZ), 80f);
            Picture("view_terrace_back", V(0, RC.LoftY + 3.2, RC.FacadeZ - .5), V(0, 0, 8), 78f);
            Picture("view_works", V(1.8, RC.LoftY + 4.6, RC.FacadeZ - 5), V(0, RC.LoftY + 5.4, RC.FacadeZ), 62f);
            Picture("view_door", V(RC.DrumX[2] - .4, RC.LoftY + 2.2, RC.TerraceZ0 + .4), V(RC.DrumX[2], RC.LoftY + 1.5, RC.FacadeZ), 70f);
            Picture("view_stair", OnStair(100, 19.4, 3.7), OnStair(50, 18.9, .6), 70f);
            // The east stair: the steps, the shells and the jar; then a wave's whole life, from the landing, from over the pool, from a shell's lee.
            var landing = OnStair(95, 18.6, 2.7);
            var middle = OnStair(52.5, 19.2, 1.2);
            var high = V(3, 9.5, 20);
            var jar = OnStair(RC.JarA, RC.JarR, 0);
            jar.y = F(RC.JarAxis);
            Picture("stair_down", OnStair(22.5, 19, 2.9), OnStair(61, 19, .3), 72f);
            Picture("stair_shell", OnStair(79.5, 18.8, 2.2), OnStair(67, 19.8, .7), 60f);
            Picture("stair_shell_back", OnStair(RC.StairAngle(RC.ScallopS(1) + 3.4), 19.6, 2.4), OnStair(RC.StairAngle(RC.ScallopS(1)), 18.6, .6), 58f);
            Picture("stair_jar", OnStair(53, 18.6, 2.4), jar + Vector3.down * .8f, 62f);
            Picture("stair_font", V(-2, 2.6, 15), V(15, 3.2, 35), 72f);
            int k = 0;
            foreach (double since in new[] { -1.0, -.5, -.12, .25, .7, 1.3, 1.9, 2.6 })
            {
                WavePicture("stair_wave" + k + "_landing", since, landing, middle, 68f);
                WavePicture("stair_wave" + k + "_high", since, high, OnStair(48, 19.4, 1), 66f);
                k++;
            }
            // Shell 2 as the wave comes to it, climbs its back, goes over and comes down before it: from down the stair, from the pool's side,
            // from up the stair; a wave seen from the balcony; what goes over the balustrade, from the pool.
            double there = (RC.WaveS0 - RC.ScallopS(2)) / RC.WaveSpeed;
            k = 0;
            foreach (double after in new[] { -.1, .02, .1, .18, .28, .45 })
            {
                WavePicture("stair_lee" + k + "_below", there + after, OnStair(RC.StairAngle(RC.ScallopS(2) - 4.4), 19, 2.6), OnStair(RC.StairAngle(RC.ScallopS(2)), 19.6, 1.2), 62f);
                WavePicture("stair_lee" + k + "_side", there + after, OnStair(RC.StairAngle(RC.ScallopS(2) - 2.9), 16.7, 3.4), OnStair(RC.StairAngle(RC.ScallopS(2) - .1), 19.8, 1.1), 58f);
                WavePicture("stair_lee" + k++ + "_above", there + after, OnStair(RC.StairAngle(RC.ScallopS(2) + 3.2), 18.6, 2.7), OnStair(RC.StairAngle(RC.ScallopS(2)), 19.6, .8), 62f);
            }
            WavePicture("stair_over_rail", 1.6, V(6, 3.4, 26), OnStair(55, 17.4, .6), 66f);
            WavePicture("stair_wave_down", .8, OnStair(22.5, 19, 2.9), OnStair(61, 19, .3), 72f);
            WavePicture("stair_pour", -.5, OnStair(53, 18.6, 2.4), jar + Vector3.down * .8f, 62f);
            WavePicture("court_waves", .9, V(0, 5, 6), V(0, 4, 40), 88f);
            Picture("view_porch", V(1.5, RC.LoftY + 3.2, RC.NaveZ0 - .6), V(0, RC.LoftY + 1.6, RC.ScreenZ), 80f);
            Picture("view_chute", In(RC.ChuteFrame, 0, -3, RC.LoftY + 3.4), In(RC.ChuteFrame, 0, 20, RC.NaveY + 1), 70f);
            Picture("view_chute_high", In(RC.ChuteFrame, 0, -1, RC.LoftY + 9), In(RC.ChuteFrame, 0, 13, 0), 75f);
            Picture("view_chute_on", In(RC.ChuteFrame, 1.8, 3.5, RC.ChuteY(3.5) + 1.7), In(RC.ChuteFrame, 0, 14, RC.ChuteY(14)), 70f);
            Picture("view_chute_side", V(1, 3, 77.7), In(RC.ChuteFrame, 0, 11, RC.ChuteY(11)), 75f);
            Picture("view_chute_foot", In(RC.ChuteFrame, 3, RC.ChuteRun - 6, 2.8), In(RC.OrganFrame, 0, 0, 1.5), 75f);
            Picture("view_organ", In(RC.OrganFrame, 1, -8, RC.NaveY + 3.2), In(RC.OrganFrame, 0, 3, 2.6), 75f);
            Picture("view_organ_front", In(RC.OrganFrame, 2, -19, 9), In(RC.OrganFrame, 0, 6, 11), 75f);
            Picture("view_organ_court", V(-8.5, .2, 79.7), In(RC.OrganFrame, .5, 3, 1.6), 75f);
            Picture("view_keys_on", In(RC.OrganFrame, -2.6, -.6, RC.KeyRestY(0) + 2.4), In(RC.OrganFrame, 1, 7, RC.KeyRestY(1) + .3), 72f);
            Picture("view_organ_ledge", V(-23.2, RC.LedgeY + 3.4, RC.LedgeSouth + 6.4), V(-25, RC.LedgeY - .2, 77.7), 75f);
            Picture("view_trumpets_side", V(-13, 9.5, 76.7), V(-26, 5.5, 79.2), 70f);
            Picture("view_west_gallery", V(-26.6, RC.GalleryY + 3.3, RC.GalleryZ1 + 1.2), V(-26, RC.GalleryY + .5, 57.7), 75f);
            Picture("view_light_side", V(1, 17, 55.7), V(-12, RC.GalleryY - 1, 72.7), 75f);
            Picture("view_light_back", In(RC.LightFrame, 0, RC.LightLong + 1.5, RC.GalleryY + 3.4), In(RC.LightFrame, 0, 14, RC.GalleryY), 75f);
            Picture("view_east_gallery", In(RC.LightFrame, 1, RC.LightLong - 5, RC.GalleryY + 3.4), In(RC.BridgeFrame, 0, 6, RC.GalleryY + 1), 75f);
            Picture("view_censers", In(RC.BridgeFrame, 0, -4.2, RC.GalleryY + 3.2), In(RC.BridgeFrame, 0, 14, RC.GalleryY + 1.2), 75f);
            Picture("view_censers_on", In(RC.BridgeFrame, 1.2, 8, RC.GalleryY + 3.4), In(RC.BridgeFrame, 0, 28, RC.AltarY + .6), 75f);
            Picture("view_censers_side", V(-20.5, 10, 102.7), V(0, 8, 108.7), 75f);
            Picture("view_censer_near", In(RC.BridgeFrame, -5.2, 12.5, RC.CenserLow0 + 2.6), In(RC.BridgeFrame, 0, 16, RC.CenserLow0 - .1), 62f);
            Picture("view_altar", In(RC.BridgeFrame, 0, RC.BridgeRun - 4, RC.AltarY + 3.2), V(RC.AltarX, RC.ExitY + 2, RC.ExitZ), 70f);
            Picture("view_sky", V(2, 2, 9), V(-1, 24, 26), 80f);
            Picture("view_loft_back", V(-2, 9, 61.7), V(0, 9, 50.7), 80f);
            Picture("long_nave_south", V(2.5, 15.5, 53.7), V(-14, 5, 77.7), 80f);
            Picture("long_nave_north", V(-19, 15.5, 95.7), V(-6, 5, 65.7), 80f);
            Picture("view_rose", In(RC.LightFrame, 0, 10, RC.GalleryY + 2.5), V(RC.NaveX1, RC.WindowY, RC.WindowZ), 70f);
            Picture("long_belfry", V(1.5, 15, 100.7), V(-12, 7, 127.7), 78f);
        }

        // ------------------------------------------------------------------ pictures

        // Only the views whose names begin so ("-chapelViews stair"): a quick look at one place.
        static readonly string Views = Argument("-chapelViews");

        static string Argument(string name)
        {
            var line = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(line, name);
            return at >= 0 && at + 1 < line.Length ? line[at + 1] : "";
        }

        static void Picture(string name, Vector3 eye, Vector3 target, float fieldOfView, Action ready = null)
        {
            if (NoCapture || !name.StartsWith(Views, StringComparison.Ordinal)) return;
            pictures.Enqueue(() =>
            {
                ready?.Invoke();
                CaptureView(name, eye, target, Vector3.up, fieldOfView, false, 1536, 1024, shot => Bright(name, eye, target, fieldOfView, shot));
            });
        }

        // P7: a picture's brightness (the screen's own values, 0 .. 1): its mean, the share of it darker than DarkBelow, and how far
        // it is from the same picture taken with every light of the scene out and its ambient light black.
        const float DarkBelow = .16f, DarkMost = .03f, MeanLeast = .42f, ApartMost = .035f;
        static int viewed;
        static float darkest = 1f, darkShare, apartMost;

        static void Bright(string name, Vector3 eye, Vector3 target, float fieldOfView, Texture2D shot)
        {
            var with = shot.GetPixels32();
            Measure(with, out float mean, out float dark);
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled).ToArray();
            var mode = RenderSettings.ambientMode;
            var ambient = RenderSettings.ambientLight;
            Color32[] without = null;
            foreach (var l in lights) l.enabled = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            // The moving parts stand still between the two: both are taken in one frame.
            CaptureView("unlit", eye, target, Vector3.up, fieldOfView, false, shot.width, shot.height, second => without = second.GetPixels32());
            foreach (var l in lights) l.enabled = true;
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientLight = ambient;
            double apart = 0;
            if (without != null)
                for (int i = 0; i < with.Length; i++) apart += Math.Abs(Grey(with[i]) - Grey(without[i]));
            float mid = without != null ? (float)(apart / with.Length) : 1f;
            viewed++;
            darkest = Mathf.Min(darkest, mean);
            darkShare = Mathf.Max(darkShare, dark);
            apartMost = Mathf.Max(apartMost, mid);
            Log("  " + name + ": mean brightness " + D(mean) + ", darker than " + D(DarkBelow) + ": " + (dark * 100f).ToString("0.0", CultureInfo.InvariantCulture) + " %, with the scene's lights out " + mid.ToString("0.000", CultureInfo.InvariantCulture) + " apart");
            Check(mean >= MeanLeast && dark <= DarkMost, "P7 " + name + " is dark: mean " + D(mean) + ", " + (dark * 100f).ToString("0.0", CultureInfo.InvariantCulture) + " % of it dark");
            Check(mid <= ApartMost, "P7 " + name + " changes with the scene's lights: " + mid.ToString("0.000", CultureInfo.InvariantCulture));
        }

        // Whether the comparison sees a light at all: the same with a plain lit cube before the camera must differ.
        static void LitCube()
        {
            if (NoCapture) return;
            pictures.Enqueue(() =>
            {
                Vector3 eye = V(0, RC.LoftY + 3.2, RC.TerraceZ0), target = V(0, RC.LoftY + 1, RC.FacadeZ + 8);
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.position = W(Vector3.Lerp(eye, target, .4f));
                float mean0 = 0f, mean1 = 0f;
                CaptureView("unlit", eye, target, Vector3.up, 70f, false, 768, 512, shot => Measure(shot.GetPixels32(), out mean0, out _));
                var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled).ToArray();
                var mode = RenderSettings.ambientMode;
                var ambient = RenderSettings.ambientLight;
                foreach (var l in lights) l.enabled = false;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.black;
                CaptureView("unlit", eye, target, Vector3.up, 70f, false, 768, 512, shot => Measure(shot.GetPixels32(), out mean1, out _));
                foreach (var l in lights) l.enabled = true;
                RenderSettings.ambientMode = mode;
                RenderSettings.ambientLight = ambient;
                Object.DestroyImmediate(cube);
                Check(mean0 - mean1 > .004f, "P7 with a lit cube before the camera the lights' going out changes only " + (mean0 - mean1).ToString("0.0000", CultureInfo.InvariantCulture) + ": the comparison sees nothing");
                Log("  (a lit cube before the camera makes the picture " + (mean0 - mean1).ToString("0.000", CultureInfo.InvariantCulture) + " darker as the lights go out: the comparison sees light)");
            });
        }

        static float Grey(Color32 c) => (.299f * c.r + .587f * c.g + .114f * c.b) / 255f;

        static void Measure(Color32[] pixels, out float mean, out float dark)
        {
            double sum = 0;
            int under = 0;
            foreach (var c in pixels)
            {
                float g = Grey(c);
                sum += g;
                if (g < DarkBelow) under++;
            }
            mean = (float)(sum / pixels.Length);
            dark = under / (float)pixels.Length;
        }

        static void Top(string name, float x, float z, float half)
        {
            if (NoCapture || !name.StartsWith(Views, StringComparison.Ordinal)) return;
            var middle = new Vector3(x, 0f, z);
            pictures.Enqueue(() =>
            {
                // Without the roofs, the vaults and what is built against them.
                var over = content.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && !r.name.StartsWith("RC dress stair", StringComparison.Ordinal) &&
                    (r.name.StartsWith("RC roof", StringComparison.Ordinal) || r.name.StartsWith("RC sky", StringComparison.Ordinal) || r.name.StartsWith("RC dress", StringComparison.Ordinal))).ToArray();
                foreach (var r in over) r.enabled = false;
                CaptureView(name, middle + Vector3.up * 150f, middle, Vector3.forward, half, true, 1280, 1280);
                foreach (var r in over) r.enabled = true;
            });
        }

        static void CaptureView(string name, Vector3 eye, Vector3 target, Vector3 up, float fieldOfView, bool flat, int width, int height, Action<Texture2D> judge = null)
        {
            if (frame == null || captureCamera == null) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Log("NOT RUN: capture " + name + " (null graphics device)"); return; }
            captureCamera.transform.position = W(eye);
            captureCamera.transform.rotation = Quaternion.LookRotation(W(target) - W(eye), frame.TransformDirection(up));
            captureCamera.orthographic = flat;
            if (flat) captureCamera.orthographicSize = fieldOfView;
            else captureCamera.fieldOfView = fieldOfView;
            captureCamera.aspect = (float)width / height;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    if (!RenderPipeline.SupportsRenderRequest(captureCamera, request)) { Log("NOT RUN: capture " + name + " (render request unsupported)"); return; }
                    RenderPipeline.SubmitRenderRequest(captureCamera, request);
                }
                else
                {
                    captureCamera.targetTexture = texture;
                    captureCamera.Render();
                    captureCamera.targetTexture = null;
                }
                RenderTexture.active = texture;
                picture = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
                picture.Apply();
                if (judge != null) judge(picture);
                string path = Path.Combine(Folder, name + ".png");
                File.WriteAllBytes(path, picture.EncodeToPNG());
                Log("Captured " + path);
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        // P8 What a picture of the chapel costs, its patterns being drawn by the shader: milliseconds each at 1920 x 1080 (the
        // machine's own card, the checks' camera, no shadows or effects of the game's). Told, not judged.
        static void Cost(string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            if (NoCapture) return;
            pictures.Enqueue(() =>
            {
                if (captureCamera == null || GraphicsSettings.currentRenderPipeline == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
                captureCamera.transform.position = W(eye);
                captureCamera.transform.rotation = Quaternion.LookRotation(W(target) - W(eye), frame.up);
                captureCamera.orthographic = false;
                captureCamera.fieldOfView = fieldOfView;
                captureCamera.aspect = 16f / 9f;
                var texture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
                var before = RenderTexture.active;
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                double Draw(int times)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < times; i++) RenderPipeline.SubmitRenderRequest(captureCamera, request);
                    RenderTexture.active = texture;
                    pixel.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);   // waits for the card
                    return watch.Elapsed.TotalMilliseconds;
                }
                Draw(5);
                double few = Draw(10), many = Draw(70);
                Log("  P8 " + name + ": " + ((many - few) / 60).ToString("0.00", CultureInfo.InvariantCulture) + " ms a picture at 1920 x 1080 (" + SystemInfo.graphicsDeviceName + ")");
                RenderTexture.active = before;
                Object.DestroyImmediate(pixel);
                texture.Release();
                Object.DestroyImmediate(texture);
            });
        }

        // ------------------------------------------------------------------ the end

        static void Finish()
        {
            if (viewed > 0 && !failures.Any(f => f.StartsWith("P7", StringComparison.Ordinal)))
                Pass("P7 " + viewed + " views: the darkest one's mean brightness " + D(darkest) + ", at most " + (darkShare * 100f).ToString("0.0", CultureInfo.InvariantCulture) + " % of any dark, at most " +
                     apartMost.ToString("0.000", CultureInfo.InvariantCulture) + " apart with the scene's lights out");
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check(errors.Count == 0, "P9 " + errors.Count + " error(s) logged in Play");
            if (errors.Count == 0) Pass("P9 no error was logged in Play");
            int bad = End("Play");
            StopPlay(bad == 0 ? 0 : 1);
        }

        static void StopPlay(int code)
        {
            stopping = true;
            ObstacleClock.Use(null);
            Application.logMessageReceived -= OnLog;
            EditorApplication.update -= Tick;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, code);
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
