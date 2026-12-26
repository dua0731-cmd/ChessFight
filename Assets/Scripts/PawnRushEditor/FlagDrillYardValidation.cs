using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using B = ChessFight.PawnRush.FlagDrillYardBuilder;
using T = ChessFight.PawnRush.FlagDrillYardTimes;

namespace ChessFight.PawnRush.Editor
{
    // Checks for the flag drill yard's grey box (깃발 연무뜰, R1070), in Edit mode only: the prefab built by
    // FlagDrillYardBuilder in a scratch scene, the section checks (SectionValidator), what is there, which faces can be held
    // (a ray at each face the design climbs and at walls that must not be), where each climb's top-out lands
    // (RagdollPawn.TryStartTopOut's probe), floors that come and go or tilt with the clock, the clock's functions at their
    // marked times, and pictures with every device where the shared clock has it (IRampartPreview, IDrillYardPicture). Nobody
    // runs the course here: whether a pawn can cross between the drill blocks, jump a halyard's low third, follow the
    // colours or hold on a canted bar is for a person.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.FlagDrillYardValidation.RunBatch -logFile <file>
    //         (Tools/Run-FlagDrillYard.ps1 does it on a copy of the project)
    // Results: Logs/FlagDrillYardValidation/drillyard.txt and *.png.
    public static class FlagDrillYardValidation
    {
        const string Folder = "Logs/FlagDrillYardValidation", Report = "drillyard.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Early_1-3_FlagDrillYard.prefab";
        const float Hug = .23f;   // RagdollTuning climbHug

        static readonly List<string> failures = new List<string>();
        static Transform frame;
        static Camera camera;

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string Vs(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[FlagDrillYard] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name + ": " + detail);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Flag Drill Yard (Edit)", false, 213)]
        public static void RunMenu() => RunBatch();

        // 12-12: the same checks with the models laid over the grey box (FlagDrillYardDressing, normally Play only), the
        // pictures named dressed_*.png. The models stand still in Edit mode: each person in one pose of its clip.
        [MenuItem("ChessFight/Pawn Rush/Validate/Flag Drill Yard (Edit, dressed)", false, 215)]
        public static void RunDressedBatch()
        {
            dressed = true;
            try { RunBatch(); }
            finally { dressed = false; }
        }

        static bool dressed;

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1070 flag drill yard checks (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "). Edit mode, not a play test: no pawn runs it.\n");
            failures.Clear();
            try { Run(); }
            catch (Exception e) { Check("E0 run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
            Log(failures.Count == 0 ? "ALL PASS" : failures.Count + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
        }

        // How many drill blocks the builder keeps (those that ever come within the parade's ends).
        public static int DrillBlockCount()
        {
            int n = 0;
            for (int l = 0; l < T.LanesZ.Length; l++)
            {
                float lo = T.LaneAt[l] + Mathf.Min(0f, T.LaneDir[l] * T.Reach), hi = T.LaneAt[l] + Mathf.Max(0f, T.LaneDir[l] * T.Reach);
                for (int k = -8; k <= 8; k++)
                {
                    float x = k * T.BlockGap;
                    if (x + hi + T.Block * .5f < -B.RoomX - 2f || x + lo - T.Block * .5f > B.RoomX + 2f) continue;
                    n++;
                }
            }
            return n;
        }

        static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (prefab == null) { Check("E0 prefab", false, "none at " + SectionPrefab); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var yard = go.GetComponent<FlagDrillYardSection>();
            var section = go.GetComponent<PawnRushSection>();
            if (yard == null || section == null) { Check("E0 prefab", false, "no FlagDrillYardSection or PawnRushSection"); return; }
            B.Build(yard);
            frame = go.transform;
            var content = frame.Find(FlagDrillYardSection.ContentName);
            if (dressed)
            {
                Log("Dressed: the models laid over the grey box (FlagDrillYardDressing), as in Play.");
                content.gameObject.AddComponent<FlagDrillYardDressing>().DressNow();
            }
            Physics.SyncTransforms();

            Log("");
            Log("== The section checks (SectionValidator)");
            var notes = new List<string>();
            var errors = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("      " + n);
            foreach (var e in errors) Log("      error: " + e);
            Check("E1 section checks", errors.Count == 0, errors.Count + " errors");
            Check("E1 entry and exit", section.EntryLocal.position == Vector3.zero && section.ExitLocal.position == new Vector3(0f, B.StandY, B.ExitZ),
                  Vs(section.EntryLocal.position) + " -> " + Vs(section.ExitLocal.position));

            Log("");
            Log("== What is there");
            void Count<TC>(string what, int expected) where TC : Component
            {
                int n = content.GetComponentsInChildren<TC>(true).Length;
                Check("E2 " + what, n == expected, n + " (expected " + expected + ")");
            }
            Count<DrillBlock>("drill blocks (three lanes, those that come on the parade)", DrillBlockCount());
            Count<DrillInstructor>("drill instructor", 1);
            Count<Halyards>("halyards", 1);
            Count<RowGuard>("stepping guards (two a row)", 2 * T.GuardRowsZ.Length);
            Count<ColourParties>("colour parties", 1);
            Count<CantingBar>("canting crossbars", T.BarX0.Length);
            Count<SabreArches>("sabre arches", 1);
            Count<CourseCheckpoint>("checkpoints", 6);
            Count<ProgressPath>("progress path", 1);
            var halyards = content.GetComponentInChildren<Halyards>();
            var arches = content.GetComponentInChildren<SabreArches>();
            Check("E3 the devices' parts", halyards.Count == 18 && arches.Rows == 6, halyards.Count + " halyards, " + arches.Rows + " arch rows");
            Check("E4 heights (design v0.1: nets 4.2 + 4.2, gallery 9 -> 10, bridge 10.5 over the safety net 3.5 m down, stand 12)",
                  Mathf.Abs(B.NetY1 - T.NetH) < .01f && Mathf.Abs(B.NetY2 - 2f * T.NetH) < .01f && Mathf.Abs(B.BridgeY - B.SafetyY - 3.5f) < .01f
                  && Mathf.Abs(B.GalY(T.GalleryIn) - 9f) < .01f && Mathf.Abs(B.GalY(50f) - 10f) < .01f && B.StandY == 12f,
                  "nets " + F(B.NetY1) + " / " + F(B.NetY2) + ", gallery " + F(B.GalY(T.GalleryIn)) + " -> " + F(B.GalY(50f)) + ", bridge " + F(B.BridgeY) +
                  ", net " + F(B.SafetyY) + ", stand " + F(B.StandY));

            Log("");
            Log("== Faces: held or not (a ray at each, every device where the clock has it)");
            Pose(1.5);   // halyard (row 1, west aisle) taut, the bars' first call
            arches.PretendForPicture(0, false, false, 0f, 1.5);   // the stand's gates as a new round has them
            Face("H1 net 1 (column 1) from the tower yard", V(-13.5f, 2f, 96f), Vector3.left, true);
            Face("H2 net 2 (column 2) from the lower landing", V(-16f, 6f, 99f), Vector3.left, true);
            Face("H3 a crossbar's ladder from the south safety net", V(B.LadderX[0], 8.5f, 45f), Vector3.forward, true);
            Face("N1 a mast from the forest's aisle", V(-3f, 3f, 60f), Vector3.left, false);
            Face("N2 a flag locker rail from the forest", V(-9f, 1f, 65f), Vector3.left, false);
            Face("N3 the west gallery's wall over the crew lane", V(-15f, 5f, 70f), Vector3.left, false);
            Face("N4 the net tower's planks beside net 1", V(-13.5f, 2f, 94.5f), Vector3.left, false);
            Face("N5 a drill block (lane 1, 2.1 m east of its start) from the gate", V(2f, 1f, 7f), Vector3.forward, false);
            Face("N6 the colour guards' line (row 1, west end)", V(-25.2f, B.GalY(92f) + 1f, 92f), Vector3.back, false);
            Face("N7 the gallery's parapet from the walk", V(-20f, B.GalY(70f) + .8f, 70f), Vector3.right, false);
            Face("N10 the stand guards' line (row 1, west)", V(-5.5f, 13f, 107.6f), Vector3.forward, false);
            Face("N11 the officers' seats' balustrade from the aisle", V(0f, 13f, 112f), Vector3.right, false);
            Face("N12 an arch's crossed back sabres (row 1, west) from inside", V(-3f, 12.8f, 109f), Vector3.forward, false);
            Face("N13 a taut halyard (row 1, west aisle)", V(-9f, .5f, 38f), Vector3.forward, false);
            Pose(5.0);   // that halyard slack again
            Clear("N14 a slack halyard: nothing across the aisle", V(-9f, .5f, 38f), Vector3.forward, 3f);
            Pose(6.0);   // crossbar 1 level
            Face("N8 a crossbar's edge from the south safety net", V(-12f, 10.3f, 45f), Vector3.forward, false);
            Face("N9 the bridge's fixed deck beside its ladder", V(-17.2f, 10.2f, 45f), Vector3.forward, false);

            Log("");
            Log("== Top-outs (where the climb over each face's top lands)");
            Pose(5.0);
            TopOut("T1 net 1 onto the lower landing", V(-14.6f, B.NetY1 - .3f, 96f), Vector3.left, B.NetY1, .2f);
            TopOut("T2 net 2 onto the upper landing", V(-18.6f, B.NetY2 - .3f, 99f), Vector3.left, B.NetY2, .2f);
            TopOut("T3 a crossbar's ladder onto the fixed deck", V(B.LadderX[0], B.BridgeY - .3f, 47.6f), Vector3.forward, B.BridgeY, .2f);
            TopOut("T4 a crossbar's ladder (north side) onto the fixed deck", V(B.LadderX[2], B.BridgeY - .3f, 52.4f), Vector3.back, B.BridgeY, .2f);

            Log("");
            Log("== Floors that come and go or tilt (a ray down)");
            Pose(6.0);   // bar 1 level
            Under("F1 crossbar 1 level", V(-12f, 13f, 51.5f), B.BridgeY);
            Pose(2.5);   // bar 1 canted 12 degrees, north low
            Under("F2 crossbar 1 canted north: 1.5 m north of its mast", V(-12f, 13f, 51.5f), B.BridgeY - 1.5f * Mathf.Tan(T.Cant * Mathf.Deg2Rad));
            Under("F3 crossbar 1 canted north: 1.5 m south of its mast", V(-12f, 13f, 48.5f), B.BridgeY + 1.5f * Mathf.Tan(T.Cant * Mathf.Deg2Rad));
            Under("F4 the safety net", V(0f, 9f, 46f), B.SafetyY);
            Under("F5 the west gallery's walk half way", V(-22f, 12f, 72f), B.GalY(72f));
            Under("F6 the ramp up from the upper landing", V(-23f, 11f, 95.25f), (B.NetY2 + B.GalNY) * .5f);
            Under("F7 the band's gallery's ramp to the stand", V(22f, 14f, 103.25f), (B.EastY + B.StandY) * .5f);
            Pose(1.5);   // halyard (row 1, west aisle) taut: its top by the block and by the hands
            float lowX = T.RopeLowX(0, 0), highX = T.RopeHighX(0, 0), dir = Mathf.Sign(highX - lowX), len = Mathf.Abs(highX - lowX) - 2f * B.MastR;
            Under("F8 a taut halyard 0.5 m from its block (jumped here)", V(lowX + dir * (B.MastR + .5f), 3f, B.MastZ[0]), T.RopeLow + .5f / len * (T.RopeHigh - T.RopeLow));
            Under("F9 a taut halyard 0.5 m from the hands (not jumped here)", V(highX - dir * (B.MastR + .5f), 3f, B.MastZ[0]), T.RopeHigh - .5f / len * (T.RopeHigh - T.RopeLow));

            Log("");
            Log("== The colour guards' gaps (a ray along the walk)");
            Pose(1.0);   // row 1 closed
            Stop("G1 row 1 closed at 1 s: stops at row 1", V(T.ColourX - .5f, B.GalY(91f) + 1f, 91f), Vector3.back, T.GuardRowsZ[0] + .3f);
            Pose(3.0);   // row 1 open for the colours, row 2 not yet
            Stop("G2 row 1 open at 3 s: through it, stops at row 2", V(T.ColourX - .5f, B.GalY(91f) + 1f, 91f), Vector3.back, T.GuardRowsZ[1] + .3f);

            Log("");
            Log("== Moves (the clock's functions at their marked times)");
            Check("M1 drill lane 1: at 0 m at 0 s, 20.16 m at the leg's end, red flag 0.5 s before it, turning 0.3 s after, back west a second into the next leg",
                  Mathf.Abs(T.BlockOffset(0, 0.0)) < .01f && Mathf.Abs(T.BlockOffset(0, T.Leg) - T.Reach) < .01f && T.Instructor(T.Leg - .5f) == 1
                  && T.Instructor(T.Leg + .3f) == 2 && Mathf.Abs(T.BlockOffset(0, T.About + 1.0) - (T.Reach - T.March)) < .01f,
                  F(T.BlockOffset(0, 0.0)) + " / " + F(T.BlockOffset(0, T.Leg)) + " / flag " + T.Instructor(T.Leg - .5f) + " / " + T.Instructor(T.Leg + .3f) + " / " + F(T.BlockOffset(0, T.About + 1.0)));
            T.Rope(0, 0, 1.7, out float haul);
            Check("M2 halyard row 1: west aisle heave at 0.3 s, taut half way at 1.7 s, slack at 3 s while the middle heaves",
                  T.Rope(0, 0, .3, out _) == 1 && T.Rope(0, 0, 1.7, out _) == 2 && Mathf.Abs(haul - .5f) < .01f && T.Rope(0, 0, 3.0, out _) == 0 && T.Rope(0, 1, 3.0, out _) == 1,
                  T.Rope(0, 0, .3, out _) + " / " + T.Rope(0, 0, 1.7, out _) + " (" + F(haul) + ") / " + T.Rope(0, 0, 3.0, out _) + " / " + T.Rope(0, 1, 3.0, out _));
            bool through = true;
            string rows = "";
            for (int r = 0; r < T.GuardRowsZ.Length; r++)
            {
                double frontIn = (T.ColourStartZ - (T.GuardRowsZ[r] + .5f)) / T.ColourPace, backOut = (T.ColourStartZ - (T.GuardRowsZ[r] - .5f - T.ColourLen)) / T.ColourPace;
                float a = T.GuardOpen(r, frontIn, out _), c = T.GuardOpen(r, backOut, out _);
                through &= a == 1f && c == 1f && T.GuardOpen(r, frontIn - 1.5, out _) == 0f;
                rows += " " + F(a) + "/" + F(c);
            }
            Check("M4 the colours pass every guard row while its gap is wide open, and it is shut 1.5 s before", through, "open at the colours' front / back:" + rows);
            T.Bar(0, 2.5, out int side0, out float angle0, out _);
            T.Bar(0, 10.5, out int side1, out float angle1, out _);
            Check("M5 crossbar 1: the call at 0.5 s, canting at 1 s, canted north 12 degrees at 2.5 s, coming back at 4.5 s, level at 6 s, south next time",
                  T.Bar(0, .5, out _, out _, out _) == 1 && T.Bar(0, 1.0, out _, out _, out _) == 2 && side0 == 1 && Mathf.Abs(angle0 - T.Cant) < .01f
                  && T.Bar(0, 4.5, out _, out _, out _) == 4 && T.Bar(0, 6.0, out _, out _, out _) == 0 && side1 == -1 && Mathf.Abs(angle1 + T.Cant) < .01f,
                  T.Bar(0, .5, out _, out _, out _) + " / " + T.Bar(0, 1.0, out _, out _, out _) + " / " + side0 + " " + F(angle0) + " / " +
                  T.Bar(0, 4.5, out _, out _, out _) + " / " + T.Bar(0, 6.0, out _, out _, out _) + " / " + side1 + " " + F(angle1));
            int[] lane0 = new int[arches.Rows];
            for (int seed = 1; seed <= 400; seed++)
            {
                arches.Draw(seed);
                for (int r = 0; r < arches.Rows; r++) if (arches.HonourLane(r) == 0) lane0[r]++;
            }
            bool even = true;
            foreach (int k in lane0) even &= k > 160 && k < 240;
            Check("M6 the honour arches over 400 seeds: each lane about half", even, string.Join(", ", lane0) + " of 400 on the west lane");
            arches.Draw(1);
            var answer = "";
            for (int r = 0; r < arches.Rows; r++) answer += arches.HonourLane(r) == 0 ? "W" : "E";
            Log("      seed 1's honour arches (row 1 .. 6): " + answer + " (SeededRandom; the plan's example came from Python's random)");

            Pictures(arches);
            if (dressed) Leftovers(content);
            Signs(content);
            Object.DestroyImmediate(go);
        }

        // R1080 12-13 (Z1): every word in the yard (TextMesh), where it stands, which way it reads (the side it faces:
        // TextMesh reads from its -z) and its shader. FlagDrillYardText makes them one-sided in Play (the dressing): from
        // behind nothing shows, never mirrored words, and no word through stone.
        static void Signs(Transform content)
        {
            Log("");
            Log("== Words in the yard (TextMesh)");
            int n = 0;
            foreach (var t in content.GetComponentsInChildren<TextMesh>(true))
            {
                var r = t.GetComponent<MeshRenderer>();
                Vector3 p = content.InverseTransformPoint(t.transform.position), read = content.InverseTransformDirection(-t.transform.forward);
                Log("      " + t.text.Replace("\n", " ") + "  at (" + F(p.x) + ", " + F(p.y) + ", " + F(p.z) + "), read from (" + F(read.x) + ", " + F(read.z) + "), "
                    + (r != null && r.sharedMaterial != null ? r.sharedMaterial.shader.name : "no material"));
                n++;
            }
            Log("      " + n + " words");
        }

        // 12-12, the user: "모델링으로 교체 된 부분 게임 코드가 만든 상자 아직 남아 있는지 점검" - every grey-box piece still
        // drawn (renderer on, mesh kept, not part of a model) that lies mostly inside a placed model's bounds: a box the model
        // was meant to replace and that still shows through it (or fights its faces). Floors walked on (CourseFloor) and the
        // sheet-wall boxes are left out: they are meant to stay. Bounds are world boxes (a turned piece is judged by its
        // enclosing box), so a hit is a place to look at, listed by model and piece with how much of the piece is inside.
        static void Leftovers(Transform content)
        {
            Log("");
            Log("== Leftover grey boxes under the models (dressed)");
            var models = new List<(string name, Bounds b)>();
            var inModel = new HashSet<Renderer>();
            foreach (var t in content.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.EndsWith(" (model)", StringComparison.Ordinal)) continue;
                bool any = false;
                var b = new Bounds();
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                {
                    inModel.Add(r);
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                if (any) models.Add((t.name.Replace(" (model)", ""), b));
            }
            var found = new SortedDictionary<string, (int n, float worst, string where)>(StringComparer.Ordinal);
            int pieces = 0;
            foreach (var r in content.GetComponentsInChildren<MeshRenderer>(true))
            {
                // R1080 12-18: pieces the dressing only stopped drawing (forceRenderingOff - the bar arrows under the way
                // decals, the inspection cord's box) draw nothing, so they are not left over
                if (inModel.Contains(r) || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                if (!r.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh == null) continue;
                if (r.GetComponent<CourseFloor>() != null) continue;
                if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("FDY_Wall", StringComparison.Ordinal)) continue;
                pieces++;
                var pb = r.bounds;
                Vector3 ps = Vector3.Max(pb.size, Vector3.one * .05f);
                float pv = ps.x * ps.y * ps.z;
                foreach (var (name, mb) in models)
                {
                    if (!mb.Intersects(pb)) continue;
                    Vector3 lo = Vector3.Max(mb.min, pb.center - ps * .5f), hi = Vector3.Min(mb.max, pb.center + ps * .5f);
                    Vector3 d = Vector3.Max(hi - lo, Vector3.zero);
                    float inside = d.x * d.y * d.z / pv;
                    string face = inside < .6f ? SharedFace(mb, pb) : null;
                    if (inside < .6f && face == null) continue;
                    string key = name + "  <-  " + Strip(r.name) + (face != null ? "  [face " + face + " within " + F(Near) + " m: z-fighting]" : "");
                    found.TryGetValue(key, out var e);
                    found[key] = (e.n + 1, Mathf.Max(e.worst, inside), e.where ?? Vs(frame.InverseTransformPoint(pb.center)));
                    break;
                }
            }
            foreach (var kv in found)
                Log("      " + kv.Key + ": " + kv.Value.n + " piece(s), up to " + Mathf.RoundToInt(kv.Value.worst * 100f) + "% inside, e.g. at " + kv.Value.where);
            Log("      " + models.Count + " models, " + pieces + " grey-box pieces still drawn looked at");
            GreyCensus(content, inModel);
            Check("D1 no grey box left inside a model", found.Count == 0, found.Count + " model / piece pairs (listed above)");
        }

        const float Near = .08f;

        // The side ("+x", "-y", ...) where the piece's face lies within Near of the model's face on the same side while
        // the two overlap over at least half the piece's face: the store block under the store house's walls (12-12).
        static string SharedFace(Bounds m, Bounds p)
        {
            for (int a = 0; a < 3; a++)
            {
                int u = (a + 1) % 3, v = (a + 2) % 3;
                float ou = Mathf.Min(m.max[u], p.max[u]) - Mathf.Max(m.min[u], p.min[u]);
                float ov = Mathf.Min(m.max[v], p.max[v]) - Mathf.Max(m.min[v], p.min[v]);
                float pu = Mathf.Max(p.size[u], .05f), pv = Mathf.Max(p.size[v], .05f);
                if (ou <= 0f || ov <= 0f || ou * ov < .5f * pu * pv) continue;
                string axis = a == 0 ? "x" : a == 1 ? "y" : "z";
                if (Mathf.Abs(m.max[a] - p.max[a]) < Near && p.size[a] > .05f) return "+" + axis;
                if (Mathf.Abs(m.min[a] - p.min[a]) < Near && p.size[a] > .05f) return "-" + axis;
            }
            return null;
        }

        // "FDY recruit 12 body" -> "FDY recruit # body": numbers out, so the same piece of many copies groups together.
        // R1080 12-13 (user: "구조적 모델링 할 거"): every grey-box piece the dressing still leaves drawn, by name (digits as
        // #), with its count, its extent in the yard's frame and its material - what is left to model. Floors walked on and
        // the sheet-wall boxes are listed too, marked, since they are meant to stay. Written beside the report as
        // dressed_greybox_left.txt.
        static void GreyCensus(Transform content, HashSet<Renderer> inModel)
        {
            var rows = new SortedDictionary<string, (int n, Vector3 lo, Vector3 hi, string mat)>(StringComparer.Ordinal);
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
            {
                if (inModel.Contains(r) || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                if (r is MeshRenderer && (!r.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh == null)) continue;
                string tag = r.GetComponent<CourseFloor>() != null ? " [floor]"
                    : r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("FDY_Wall", StringComparison.Ordinal) ? " [sheet wall]" : "";
                string key = Strip(r.name) + tag;
                var b = r.bounds;
                Vector3 a = frame.InverseTransformPoint(b.min), c = frame.InverseTransformPoint(b.max);
                Vector3 lo = Vector3.Min(a, c), hi = Vector3.Max(a, c);
                if (rows.TryGetValue(key, out var e)) { lo = Vector3.Min(lo, e.lo); hi = Vector3.Max(hi, e.hi); }
                rows[key] = (e.n + 1, lo, hi, e.mat ?? (r.sharedMaterial != null ? r.sharedMaterial.name : "-"));
            }
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Grey-box pieces still drawn with the models on (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "): name | count | x range | y range | z range | material");
            foreach (var kv in rows)
                sb.AppendLine(kv.Key + " | " + kv.Value.n + " | " + F(kv.Value.lo.x) + " .. " + F(kv.Value.hi.x) + " | " + F(kv.Value.lo.y) + " .. " +
                              F(kv.Value.hi.y) + " | " + F(kv.Value.lo.z) + " .. " + F(kv.Value.hi.z) + " | " + kv.Value.mat);
            System.IO.File.WriteAllText(System.IO.Path.Combine(Folder, "dressed_greybox_left.txt"), sb.ToString());
            Log("      " + rows.Count + " kinds of grey-box piece still drawn: " + Folder + "/dressed_greybox_left.txt");
        }

        static string Strip(string name) =>System.Text.RegularExpressions.Regex.Replace(name, @"\d+", "#");

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Every device (and its pictures) where the clock has it at `time`.
        static void Pose(double time)
        {
            foreach (var p in frame.GetComponentsInChildren<IRampartPreview>(true)) p.Preview(time);
            foreach (var p in frame.GetComponentsInChildren<IDrillYardPicture>(true)) p.PosePicture(time);
            Physics.SyncTransforms();
        }

        // What a ray straight down from `from` lands on: the floor at `expect`.
        static void Under(string name, Vector3 from, float expect)
        {
            Vector3 o = frame.TransformPoint(from);
            bool hit = Physics.Raycast(o, Vector3.down, out var floor, 40f, ~0, QueryTriggerInteraction.Ignore);
            float at = hit ? frame.InverseTransformPoint(floor.point).y : float.NaN;
            Check(name, hit && Mathf.Abs(at - expect) < .1f, (hit ? floor.collider.name + " at y " + F(at) : "nothing under " + Vs(from)) + " (expected " + F(expect) + ")");
        }

        // Where a ray from `from` along an axis `dir` stops: at `expectAt` on that axis.
        static void Stop(string name, Vector3 from, Vector3 dir, float expectAt)
        {
            Vector3 o = frame.TransformPoint(from), d = frame.TransformDirection(dir);
            if (!Physics.Raycast(o, d, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)) { Check(name, false, "nothing hit from " + Vs(from)); return; }
            Vector3 p = frame.InverseTransformPoint(hit.point), axis = new Vector3(Mathf.Abs(dir.x), Mathf.Abs(dir.y), Mathf.Abs(dir.z));
            float got = Vector3.Dot(p, axis);
            Check(name, Mathf.Abs(got - expectAt) < .15f, hit.collider.name + " at " + Vs(p) + " (expected " + F(expectAt) + ")");
        }

        // Nothing within `distance` of `from` along `dir`.
        static void Clear(string name, Vector3 from, Vector3 dir, float distance)
        {
            Vector3 o = frame.TransformPoint(from), d = frame.TransformDirection(dir);
            bool hit = Physics.Raycast(o, d, out var what, distance, ~0, QueryTriggerInteraction.Ignore);
            Check(name, !hit, hit ? what.collider.name + " at " + Vs(frame.InverseTransformPoint(what.point)) : "clear for " + F(distance) + " m");
        }

        // A face in front of `from` along `dir`: held (orange) or not, by the climb's own rule (RagdollPawn.ClimbableHit).
        static void Face(string name, Vector3 from, Vector3 dir, bool held)
        {
            Vector3 o = frame.TransformPoint(from), d = frame.TransformDirection(dir);
            if (!Physics.Raycast(o, d, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) { Check(name, false, "nothing hit from " + Vs(from)); return; }
            bool climbable = Holdable(hit);
            Check(name, climbable == held, hit.collider.name + " at " + Vs(frame.InverseTransformPoint(hit.point)) + ", normal y " + F(hit.normal.y) +
                  (climbable ? " - held" : " - not held"));
        }

        static bool Holdable(RaycastHit hit)
        {
            var mark = hit.collider.GetComponent<NoClimbSurface>();
            if (mark != null && mark.enabled) return false;
            if (hit.collider.GetComponent<GrabOnlySurface>() != null) return false;
            var rb = hit.collider.attachedRigidbody;
            // A mover's body turns kinematic when it wakes (Obstacle.Awake); in Edit mode it has not woken.
            if (rb != null && !rb.isKinematic && rb.GetComponent<Obstacle>() == null) return false;
            return Mathf.Abs(hit.normal.y) <= Mathf.Cos(55f * Mathf.Deg2Rad);
        }

        // TryStartTopOut's probe from a climber whose chest has just passed the top of the face ahead of `from` along `dir`.
        static void TopOut(string name, Vector3 from, Vector3 dir, float expectTop, float tolerance)
        {
            Vector3 o = frame.TransformPoint(from), d = frame.TransformDirection(dir);
            if (!Physics.Raycast(o, d, out var face, 6f, ~0, QueryTriggerInteraction.Ignore)) { Check(name, false, "no face ahead of " + Vs(from)); return; }
            Vector3 anchor = face.point + face.normal * Hug;
            Vector3 over = anchor + Vector3.up * .9f - face.normal * (Hug + .4f);
            bool inside = Physics.CheckSphere(over, .05f, ~0, QueryTriggerInteraction.Ignore);
            bool floor = Physics.Raycast(over, Vector3.down, out var top, 1.5f, ~0, QueryTriggerInteraction.Ignore) && top.normal.y >= .6f;
            float at = floor ? frame.InverseTransformPoint(top.point).y : float.NaN;
            bool ok = !inside && floor && Mathf.Abs(at - expectTop) <= tolerance;
            Check(name, ok, (inside ? "the probe starts inside " : "") + (floor ? "lands on " + top.collider.name + " at y " + F(at) : "no floor under the probe") +
                  " (face " + face.collider.name + ")");
        }

        // ------------------------------------------------------------------ pictures

        static void Pictures(SabreArches arches)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Log("NOT RUN: pictures (no graphics device)"); return; }
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            var sun = new GameObject("Validation sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -40f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Validation camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .1f; camera.farClipPlane = 800f;
            Log("");
            Log("== Pictures (each at a clock time: where the shared clock puts every device)");
            for (int r = 0; r < arches.Rows; r++) arches.PretendForPicture(r, false, false, 0f, 3.6);
            Shot("fdy_01_overview", 3.6, V(78f, 84f, -42f), V(0f, 4f, 66f), 50f);
            Shot("fdy_02_parade_red_flag", T.Leg - .6, V(8f, 6.5f, 10f), V(-35f, 4.5f, 18f), 50f);   // the lanes and the instructor on the west balcony
            Shot("fdy_03_parade_about_turn_from_above", T.Leg + .3, V(0f, 32f, 2f), V(0f, 0f, 19f), 70f);
            Shot("fdy_04_mast_forest_halyards", 1.7, V(-3f, 2.2f, 35f), V(-3f, 1.2f, 62f), 70f);
            Shot("fdy_05_halyard_heave_close", .3, V(-9f, 1.7f, 36.2f), V(-9f, .5f, 40f), 60f);
            Shot("fdy_06_net_tower_squads", 2.0, V(-3.5f, 5.5f, 99f), V(-18f, 4f, 99f), 65f);
            // R1080 12-13 (Z2): the follow camera (OrbitCamera: 5 m behind, 0.6 m over the pawn, fov 60) of someone near net 2's
            // top (20 degrees down) and walking from its top to the ramp (30 degrees down), under the gantry's beam.
            Shot("fdy_06b_net2_top_follow_camera", 2.0, V(-14.0f, 9.7f, 99f), V(-18.7f, 8.0f, 99f), 60f);
            Shot("fdy_06c_net2_to_ramp_follow_camera", 2.0, V(-18.18f, 11.5f, 100.19f), V(-21.3f, 9.0f, 97.2f), 60f);
            // The west gallery's north end over the lower landing, and its west face from the upper landing's corner.
            Shot("fdy_06d_gallery_north_end", 2.0, V(-15.6f, 6.2f, 100.5f), V(-18.6f, 6.4f, 94f), 60f);
            Shot("fdy_07b_gallery_west_face", 3.0, V(-29.5f, 12.5f, 97f), V(-25.5f, 4f, 74f), 60f);
            Shot("fdy_07_colour_march_on_the_walk", 3.0, V(-22f, 13.6f, 97.5f), V(-22f, 9.5f, 80f), 60f);
            Shot("fdy_08_gallery_from_the_forest", 3.0, V(-6f, 15f, 78f), V(-22f, 9f, 74f), 65f);
            Shot("fdy_09_crossbars_canting", 3.6, V(-23f, 13.5f, 49f), V(4f, 10f, 50f), 60f);
            Shot("fdy_10_bridge_from_above", 3.6, V(0f, 30f, 30f), V(0f, 9f, 50f), 55f);
            // R1080 12-18 (FlagDrillYardFx): crossbar 1's hemp lines and hoisters from the forest floor - the call (heave,
            // the lines drawing taut), held canted north-low (haul), and level again (slack, the lines' belly)
            Shot("fdy_20a_crossbar_lines_call", .5, V(-4f, 2f, 43.5f), V(-12f, 5.5f, 50f), 60f);
            Shot("fdy_20b_crossbar_lines_held", 2.5, V(-4f, 2f, 43.5f), V(-12f, 5.5f, 50f), 60f);
            Shot("fdy_20c_crossbar_lines_slack", 6.5, V(-4f, 2f, 43.5f), V(-12f, 5.5f, 50f), 60f);
            // R1080 12-13 (Z1, the flag cloth: FlagDrillYardFlags; before the stand's pictures so D1 still looks at 10.0 s): the king's standard at two moments 0.35 s apart, row 1's
            // first aisle's flags two thirds up their masts mid-haul, the gate's banners and the near blocks' pennants.
            Shot("fdy_13_flags_kings_standard_a", 10.0, V(2f, 30f, 118f), V(-6.8f, 33f, 132f), 40f);
            Shot("fdy_13_flags_kings_standard_b", 10.35, V(2f, 30f, 118f), V(-6.8f, 33f, 132f), 40f);
            Shot("fdy_14_flags_hoisted", 2.0, V(-3f, 6f, 30f), V(-9f, 9.5f, 40f), 40f);
            Shot("fdy_15_flags_gate_banners_pennants", 3.6, V(6f, 3.5f, 13f), V(0f, 3.5f, 6f), 60f);
            // R1060/R1080 12-13 (Z1): row 2's east aisle's flags (z 50, on the crossbars' masts) at the end of their haul, from
            // the south under the bridge: they stop under its deck.
            Shot("fdy_16_flags_under_the_bridge", 4.25, V(9f, 7.6f, 42.5f), V(9f, 9.6f, 50f), 60f);
            // R1080 12-18 (Z1, FlagDrillYardHoist): row 1's first aisle's crew close - the heave, hand over hand in the haul -
            // its flags climbing as the rope comes in, and running back down after the crew lets go.
            Shot("fdy_19a_halyard_hands_heave", .45, V(-5.4f, 1.7f, 37.3f), V(-7.6f, 1.05f, 39.9f), 50f);
            Shot("fdy_19b_halyard_hands_haul", 1.5, V(-5.4f, 1.7f, 37.3f), V(-7.6f, 1.05f, 39.9f), 50f);
            Shot("fdy_19c_halyard_flags_climbing", 2.4, V(-9f, 2f, 31f), V(-9f, 4.6f, 40f), 60f);
            Shot("fdy_19d_halyard_flags_running_down", 3.3, V(-9f, 2f, 31f), V(-9f, 4.6f, 40f), 60f);
            // the halyard's foot blocks (12-18, "줄이 끊어져 보여"): the rope round the block's mast's sheave and its downhaul on
            // the cleat, then the far mast's sheave by the hands
            Shot("fdy_19e_halyard_foot_block", 1.5, V(-10.35f, 1.35f, 38.35f), V(-11.5f, .95f, 39.95f), 45f);
            Shot("fdy_19f_halyard_far_foot_block", 1.5, V(-7.55f, 1.75f, 38.45f), V(-6.45f, 1.25f, 40f), 45f);
            // that sheave face on from the south (the rope down its mast side, round under it, off to the hands), and the
            // truck under the block's mast's finial
            Shot("fdy_19g_halyard_sheave_face_on", 1.5, V(-6.62f, 1.2f, 39.25f), V(-6.58f, 1.12f, 40f), 35f);
            Shot("fdy_19h_halyard_truck", 1.5, V(-10.6f, 13.8f, 38.5f), V(-11.62f, 14.85f, 40f), 40f);
            // R1080 12-13 (Z1, the signs: FlagDrillYardText): the barracks gate's signs from the south, where they are read,
            // and from behind on the parade ground, where they must not read mirrored or show through the stone.
            Shot("fdy_17_gate_signs_from_the_south", 3.6, V(0f, 2.2f, -9f), V(0f, 5.5f, 6f), 60f);
            Shot("fdy_17b_gate_signs_from_behind", 3.6, V(2f, 3f, 17f), V(0f, 5.5f, 4f), 60f);
            Shot("fdy_17c_exit_sign_from_behind", 10.0, V(0f, 15.5f, 136f), V(0f, 14.5f, 126f), 60f);
            // Every word from where it is read: 7 m in front of it, 1.5 m lower (nothing in front of it may hide it).
            int w = 0;
            foreach (var t in frame.GetComponentsInChildren<TextMesh>(true))
            {
                Vector3 p = frame.InverseTransformPoint(t.transform.position), read = frame.InverseTransformDirection(-t.transform.forward);
                Shot("fdy_18_word_" + (++w), 3.6, p + read * 7f + Vector3.down * 1.5f, p, 50f);
            }
            // The stand as if its first rows had been tried: row 1's inspection holding someone (1 s ago), its honour arch
            // presented; row 2's inspection let out and closed with its cord, its honour arch presented.
            arches.PretendForPicture(0, true, true, 1f, 10.0);
            arches.PretendForPicture(1, true, true, 5f, 10.0);
            Shot("fdy_11_sabre_arches", 10.0, V(0f, 15.6f, 104.5f), V(0f, 12.6f, 117f), 60f);
            Shot("fdy_12_stand_and_exit_from_above", 10.0, V(16f, 27f, 100f), V(0f, 12f, 122f), 55f);
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(sun.gameObject);
        }

        static void Shot(string name, double time, Vector3 eye, Vector3 target, float fieldOfView)
        {
            Pose(time);
            const int width = 1600, height = 900;
            camera.transform.position = frame.TransformPoint(eye);
            camera.transform.rotation = Quaternion.LookRotation(frame.TransformPoint(target) - frame.TransformPoint(eye), Vector3.up);
            camera.fieldOfView = fieldOfView;
            camera.aspect = (float)width / height;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(camera, request))
                    RenderPipeline.SubmitRenderRequest(camera, request);
                else { camera.targetTexture = texture; camera.Render(); camera.targetTexture = null; }
                RenderTexture.active = texture;
                picture = new Texture2D(width, height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                picture.Apply();
                if (dressed) name = "dressed_" + name;
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
                Log("      picture " + name + ".png (clock " + F(time) + " s)");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }
    }

    // The drill yard in Play Mode for 16.4 s, offline (the obstacle clock is the scene's time): every mover woken kinematic
    // and where the clock puts it, the halyards' fences and the arches' gates switched on time, and stand-ins (StandIn: a
    // body that can be driven, hit and thrown) where each device should or should not reach them - in a drill lane and on
    // the strip between two lanes, on a halyard's line and a metre beside it, in a colour guards' gap, on
    // a crossbar's north half and south half, wholly in a row's honour arch and in another row's inspection. Still nobody
    // runs it.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.FlagDrillYardPlayCheck.RunPlayBatch -logFile <file>
    // Results: Logs/FlagDrillYardValidation/play.txt.
    [InitializeOnLoad]
    public static class FlagDrillYardPlayCheck
    {
        const string ActiveKey = "ChessFight.R1070.DrillYard.Play", ExitKey = "ChessFight.R1070.DrillYard.Exit", BadKey = "ChessFight.R1070.DrillYard.Bad";
        const string Folder = "Logs/FlagDrillYardValidation", Report = "play.txt";
        const double Watch = 16.4, Limit = 300.0;

        static readonly List<string> errors = new List<string>();
        static readonly List<string> failures = new List<string>();
        static GameObject placed;
        static double began, placedAt, archesAt;
        static int steps, fenceMismatch, gateMismatch;
        static StandIn lane, between, rope, beside, gap, barNorth, barSouth, honourIn, trapIn;
        static int honourRow, trapRow;
        // R1080 (12-17): the yard's own light (FlagDrillYardLighting) - a sun and a camera in the yard once it is built, so
        // its weight comes in and its shader is drawn (compiled) for the pictures light_*.png.
        static Camera lightCamera;
        static Light lightSun;
        static double litAt;

        // A stand-in for a pawn: the devices look for a character (ICharacterDriver) that can be hit (IHitReceiver) or thrown
        // (ILaunchable); this one only notes what it is given. Its feet are `feet` under its centre.
        sealed class StandIn : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable
        {
            public float feet;
            public readonly List<(double at, Vector3 push, float down, bool drop)> Hits = new List<(double, Vector3, float, bool)>();
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation) { }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) =>
                Hits.Add((ObstacleClock.Now, push, knockdownSeconds, dropFromWallOrRide));
            public Vector3 LaunchFrom => transform.position + Vector3.down * feet;
            public void Launch(Vector3 velocity) { }
        }

        static StandIn Place(string name, Transform parent, Vector3 localPosition, float height = 1.6f)
        {
            var go = new GameObject("R1070 stand-in " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            var s = go.AddComponent<StandIn>();
            s.feet = height * .5f;
            return s;
        }

        static FlagDrillYardPlayCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += Finish;
        }

        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[FlagDrillYard] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Flag Drill Yard (Play)", false, 214)]
        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1070 flag drill yard in Play (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), offline, no pawn.\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(BadKey, 0);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                errors.Clear(); failures.Clear();
                placed = null; steps = fenceMismatch = gateMismatch = 0;
                lightCamera = null; lightSun = null; litAt = -1.0;
                lane = between = rope = beside = gap = barNorth = barSouth = honourIn = trapIn = null;
                began = EditorApplication.timeSinceStartup;
                Application.logMessageReceived += OnLog;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            if (condition != null && condition.StartsWith("Host type is not matching any asset type") && condition.Contains(".urtshader")) return;
            if (type == LogType.Exception && stack != null && stack.Contains("UnityEditor.Search.SearchDatabase")) return;   // the Editor's own search index, as it starts
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) errors.Add(condition + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (placed == null)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FlagDrillYardValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    var at = placed.transform;
                    // Lane 1 (z 12) marches east on the first leg: its block from x 0 reaches x 3.5 at about 0.7 s, the one
                    // from x -12 at about 9.3 s.
                    lane = Place("in drill lane 1", at, V(3.5f, .8f, T.LanesZ[0]));
                    // Between lanes 1 and 2 (their blocks' sides at z 13.8 and 16.2).
                    between = Place("between drill lanes 1 and 2", at, V(3.5f, .8f, (T.LanesZ[0] + T.LanesZ[1]) * .5f));
                    // On halyard (row 1, west aisle)'s line: it snaps taut at 0.6 s and 11.2 s; a metre north of it, never.
                    rope = Place("on halyard row 1, west aisle", at, V(-9f, .8f, B.MastZ[0]));
                    beside = Place("a metre beside that halyard", at, V(-9f, .8f, B.MastZ[0] + 1f));
                    // In guard row 1's gap (z 89): it closes 5.83 s and 13.83 s in, pushing north.
                    gap = Place("in guard row 1's gap", at, V(T.ColourX, B.GalY(T.GuardRowsZ[0]) + .8f, T.GuardRowsZ[0]));
                    // On crossbar 1's north and south halves (carried): it cants north at 0.8 s, south at 8.8 s.
                    var bar = placed.GetComponentsInChildren<CantingBar>()[0];
                    barNorth = Place("on crossbar 1's north half", bar.transform, V(1f, .8f, 1.2f));
                    barSouth = Place("on crossbar 1's south half", bar.transform, V(1f, .8f, -1.2f));
                    return;
                }
                if (honourIn == null)
                {
                    // After the section's Start (the seed's honour arches): wholly in row 1's honour arch and row 2's inspection.
                    var arches = placed.GetComponentInChildren<SabreArches>();
                    honourRow = 0; trapRow = 1;
                    int h = arches.HonourLane(honourRow), t = 1 - arches.HonourLane(trapRow);
                    honourIn = Place("wholly in row 1's honour arch", placed.transform, V(T.ArchX[h], B.StandY + .8f, T.ArchRowsZ[honourRow]));
                    trapIn = Place("wholly in row 2's inspection", placed.transform, V(T.ArchX[t], B.StandY + .8f, T.ArchRowsZ[trapRow]));
                    archesAt = Time.timeAsDouble;
                    return;
                }
                Sample();
                LightIn();
                if (Time.timeAsDouble - placedAt < Watch) return;
                Judge();
            }
            catch (Exception e)
            {
                Log("FAIL  P0 run: " + e.GetType().Name + ": " + e.Message);
                failures.Add("P0");
            }
            Stop();
        }

        // Each frame: the colliders that come and go against the clock (one step's grace).
        static void Sample()
        {
            steps++;
            double now = ObstacleClock.Now, before = now - .05;
            var halyards = placed.GetComponentInChildren<Halyards>();
            var fences = halyards.GetComponentsInChildren<Collider>(true);
            for (int k = 0; k < fences.Length && k < halyards.Count; k++)
            {
                bool up = halyards.State(k, now) == 2, upBefore = halyards.State(k, before) == 2;
                if (fences[k].enabled != up && fences[k].enabled != upBefore) fenceMismatch++;
            }
            var arches = placed.GetComponentInChildren<SabreArches>();
            var gates = arches.GetComponentsInChildren<Collider>(true);
            foreach (var g in gates)
            {
                if (!g.name.StartsWith("FDY arch ")) continue;
                string[] rl = g.name.Substring(g.name.LastIndexOf(' ') + 1).Split('.');
                int row = int.Parse(rl[0], CultureInfo.InvariantCulture) - 1, l = int.Parse(rl[1], CultureInfo.InvariantCulture) - 1;
                bool isFront = g.name.StartsWith("FDY arch front");
                arches.Pairs(row, l, Time.time, out bool front, out bool back);
                arches.Pairs(row, l, Time.time - .05f, out bool frontBefore, out bool backBefore);
                bool want = isFront ? front : back, wantBefore = isFront ? frontBefore : backBefore;
                if (g.enabled != want && g.enabled != wantBefore) gateMismatch++;
            }
        }

        static void Judge()
        {
            double now = ObstacleClock.Now;
            var frame = placed.transform;
            Log("");
            Log("== After " + F(Time.timeAsDouble - placedAt) + " s in Play (clock " + F(now) + " s, " + steps + " frames)");
            var movers = placed.GetComponentsInChildren<RampartMover>();
            int loose = 0, expected = FlagDrillYardValidation.DrillBlockCount() + 2 * T.GuardRowsZ.Length + T.BarX0.Length;
            foreach (var m in movers) if (!m.GetComponent<Rigidbody>().isKinematic) loose++;
            Check("P1 every mover woken kinematic (drill blocks, stepping guards, crossbars)", movers.Length == expected && loose == 0,
                  movers.Length + " movers (expected " + expected + "), " + loose + " not kinematic");
            var block = placed.GetComponentsInChildren<DrillBlock>()[0];
            float bx = frame.InverseTransformPoint(block.transform.position).x, bwant = block.X(now);
            Check("P2 a drill block where the clock puts it", Mathf.Abs(bx - bwant) < .3f, "x " + F(bx) + " (clock " + F(bwant) + ")");
            var bar = placed.GetComponentsInChildren<CantingBar>()[0];
            T.Bar(0, now, out _, out float angle, out _);
            float tilt = Quaternion.Angle(bar.transform.rotation, frame.rotation * Quaternion.Euler(angle, 0f, 0f));
            Check("P3 crossbar 1 tilted as the clock has it", tilt < 1.5f, F(tilt) + " degrees off (clock " + F(angle) + ")");
            var guard = placed.GetComponentsInChildren<RowGuard>()[0];
            Check("P4 the halyards' fences on time", fenceMismatch == 0, fenceMismatch + " mismatches over " + steps + " frames");
            Check("P5 the arches' gates as their rows stand", gateMismatch == 0, gateMismatch + " mismatches over " + steps + " frames");

            Log("");
            Log("== The stand-ins");
            Check("P10 the drill blocks knock down whoever is in their lane, pushing the way they march (east on the first leg)",
                  lane.Hits.Count >= 2 && lane.Hits.TrueForAll(h => h.down > 0f && (T.AboutLeg(h.at) % 2 == 0 ? h.push.x > 0f : h.push.x < 0f))
                  && lane.Hits[0].at < 1.2, Hits(lane));
            Check("P11 the strip between two lanes is clear", between.Hits.Count == 0, Hits(between));
            Check("P12 a halyard trips whoever stands on its line as it snaps taut (0.6 s, 11.2 s), once a haul",
                  rope.Hits.Count >= 2 && rope.Hits.TrueForAll(h => h.down > 0f && h.push.y > 0f) && Math.Abs(rope.Hits[0].at - .6) < .15
                  && Distinct(rope, t => T.RopeRound(0, t)), Hits(rope));
            Check("P13 a metre beside the halyard is clear", beside.Hits.Count == 0, Hits(beside));
            Check("P15 the guards closing row 1's gap push whoever is in it back north (5.83 s, 13.83 s), no knockdown",
                  gap.Hits.Count >= 2 && gap.Hits.TrueForAll(h => h.down == 0f && h.push.z > 0f) && Math.Abs(gap.Hits[0].at - 5.83) < .15
                  && Distinct(gap, t => (long)Math.Floor(t / T.ColourEvery)), Hits(gap));
            Check("P16 crossbar 1 throws whoever is on its north half off north as it cants north (0.8 s), and not as it cants south",
                  barNorth.Hits.Count == 1 && barNorth.Hits[0].push.z > 0f && barNorth.Hits[0].down > 0f && barNorth.Hits[0].at > .7 && barNorth.Hits[0].at < 1.3, Hits(barNorth));
            Check("P17 and whoever is on its south half off south as it cants south (8.8 s)",
                  barSouth.Hits.Count == 1 && barSouth.Hits[0].push.z < 0f && barSouth.Hits[0].at > 8.7 && barSouth.Hits[0].at < 9.3, Hits(barSouth));
            var arches = placed.GetComponentInChildren<SabreArches>();
            double since = archesAt;
            Check("P18 row 1's honour arch presents for whoever is wholly in it, then pushes a loiterer on north every 2 s",
                  arches.HonourShown(honourRow) && honourIn.Hits.Count >= 3 && honourIn.Hits.TrueForAll(h => h.down == 0f && h.push.z > 0f),
                  "presented " + arches.HonourShown(honourRow) + ", " + Hits(honourIn));
            var first = trapIn.Hits.Count > 0 ? trapIn.Hits[0].at : -1.0;
            Check("P19 row 2's inspection holds whoever is wholly in it 3.5 s, then pushes them back south (and on while they stay)",
                  arches.TrapShown(trapRow) && arches.Held >= 1 && trapIn.Hits.Count >= 2 && trapIn.Hits.TrueForAll(h => h.down == 0f && h.push.z < 0f),
                  "shown " + arches.TrapShown(trapRow) + ", held " + arches.Held + ", " + Hits(trapIn));
            Check("P20 the untouched rows still closed (honour's back crossed, neither shown)",
                  !arches.HonourShown(2) && !arches.TrapShown(2) && !arches.HonourShown(5), "row 3 " + arches.HonourShown(2) + "/" + arches.TrapShown(2) + ", row 6 " + arches.HonourShown(5));
            Log("      guard row 1 west at " + frame.InverseTransformPoint(guard.transform.position).ToString("0.00") + " (open " + F(guard.Open(now)) + ")"
                + "; the arches' stand-ins placed at clock " + F(since) + ", the inspection's first push " + F(first));
            YardLight();
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check("P8 errors logged in Play", errors.Count == 0, errors.Count.ToString());
        }

        // ------------------------------------------------------------------ R1080: the yard's own light

        // Once the light is built: a sun (the validation pictures' own) and a game camera inside the yard's box, so
        // ZoneLight.Inside finds it and the yard's weight comes to 1.
        static void LightIn()
        {
            if (lightCamera != null) return;
            var light = placed.GetComponentInChildren<FlagDrillYardLighting>();
            if (light == null || !light.Built) return;
            if (RenderSettings.sun == null)
            {
                lightSun = new GameObject("R1080 validation sun").AddComponent<Light>();
                lightSun.type = LightType.Directional; lightSun.intensity = 1.25f; lightSun.shadows = LightShadows.Soft;
                lightSun.transform.rotation = Quaternion.Euler(55f, 45f, 0f);   // high, from the south-west (behind the left shoulder looking north)
                RenderSettings.sun = lightSun;
            }
            lightCamera = new GameObject("R1080 validation camera").AddComponent<Camera>();
            lightCamera.tag = "MainCamera";
            lightCamera.clearFlags = CameraClearFlags.Skybox;
            lightCamera.nearClipPlane = .1f; lightCamera.farClipPlane = 800f;
            Aim(V(30f, 20f, 2f), V(-5f, 4f, 70f), 55f);
            litAt = Time.timeAsDouble;
        }

        static void Aim(Vector3 eye, Vector3 target, float fieldOfView)
        {
            var frame = placed.transform;
            lightCamera.transform.position = frame.TransformPoint(eye);
            lightCamera.transform.rotation = Quaternion.LookRotation(frame.TransformPoint(target) - frame.TransformPoint(eye), Vector3.up);
            lightCamera.fieldOfView = fieldOfView;
        }

        static void YardLight()
        {
            Log("");
            Log("== The yard's own light (R1080)");
            var light = placed.GetComponentInChildren<FlagDrillYardLighting>();
            Check("P21 the yard's light built (FlagDrillYardLighting, after the dressing)", light != null && light.Built,
                  light == null ? "no FlagDrillYardLighting under the section" : "built " + light.Built);
            if (light == null || !light.Built) return;
            int made = 0;
            foreach (var t in light.Twins.Values) if (t != null) made++;
            Check("P22 its shader loaded and every URP Lit / WorldTiled material given a twin on it", light.ShaderReady && made > 0 && light.TwinnedRenderers > 0,
                  "shader " + (light.ShaderReady ? "ready" : "NOT ready") + ", " + made + " twins, " + light.TwinnedRenderers + " renderers");
            // Left on URP Lit / WorldTiled (opaque, the kinds the swap takes): renderers made after the swap would show here.
            int left = 0; string first = null;
            foreach (var r in light.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                foreach (var m in r.sharedMaterials)
                    if (m != null && FlagDrillYardLighting.Twin(m, FlagDrillYardLighting.YardShader) is Material t)
                    {
                        Object.DestroyImmediate(t);
                        left++; first = first ?? r.name + " (" + m.name + ")";
                    }
            }
            Check("P23 nothing the swap takes left on the URP look", left == 0, left + " material slots" + (first != null ? ", first " + first : ""));
            float weight = light.Weight;
            Check("P24 the yard's weight in with the camera inside it", lightCamera != null && weight > .95f,
                  "weight " + F(weight) + (lightCamera != null ? " (camera in " + F(Time.timeAsDouble - litAt) + " s)" : " (no camera)"));
            if (lightCamera == null) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Log("NOT RUN: light pictures and shader compile (no graphics device)"); }
            else
            {
                Shoot("light_01_overview", V(30f, 20f, 2f), V(-5f, 4f, 70f), 55f);
                Shoot("light_02_parade_to_the_masts", V(8f, 2.2f, 22f), V(-4f, 5f, 62f), 60f);
                Shoot("light_03_bridge_to_the_stand", V(-12f, 13f, 70f), V(6f, 10f, 120f), 60f);
            }
            var shader = FlagDrillYardLighting.YardShader;
            int messages = 0;
            if (shader != null) foreach (var m in ShaderUtil.GetShaderMessages(shader)) if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) { messages++; Log("      shader error: " + m.message + " (line " + m.line + ")"); }
            Check("P25 the yard's shader compiles (" + FlagDrillYardLighting.ShaderPath + ")", shader != null && !ShaderUtil.ShaderHasError(shader) && messages == 0,
                  shader == null ? "not found" : messages + " errors");
            Object.Destroy(lightCamera.gameObject);
            if (lightSun != null) Object.Destroy(lightSun.gameObject);
        }

        static void Shoot(string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            const int width = 1600, height = 900;
            Aim(eye, target, fieldOfView);
            lightCamera.aspect = (float)width / height;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(lightCamera, request))
                    RenderPipeline.SubmitRenderRequest(lightCamera, request);
                else { lightCamera.targetTexture = texture; lightCamera.Render(); lightCamera.targetTexture = null; }
                RenderTexture.active = texture;
                picture = new Texture2D(width, height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
                Log("      picture " + name + ".png");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        static bool Distinct(StandIn s, Func<double, long> which)
        {
            var seen = new HashSet<long>();
            foreach (var h in s.Hits) if (!seen.Add(which(h.at))) return false;
            return true;
        }

        static string Hits(StandIn s)
        {
            var parts = new List<string>();
            foreach (var h in s.Hits) parts.Add("clock " + F(h.at) + " s push " + h.push.ToString("0.0") + (h.down > 0f ? " down " + F(h.down) + " s" : "") + (h.drop ? " let go" : ""));
            return s.Hits.Count + " hits" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "");
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            SessionState.SetInt(BadKey, failures.Count);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(ExitKey, false);
            int bad = SessionState.GetInt(BadKey, 1);
            Log(bad == 0 ? "ALL PASS" : bad + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(bad == 0 ? 0 : 1);
        }
    }
}
