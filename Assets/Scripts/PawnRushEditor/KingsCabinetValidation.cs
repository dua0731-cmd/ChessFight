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
using B = ChessFight.PawnRush.KingsCabinetBuilder;
using T = ChessFight.PawnRush.KingsCabinetTimes;

namespace ChessFight.PawnRush.Editor
{
    // Checks for the King's cabinet's grey box (국왕 집무실, R1111), in Edit mode only: the prefab built by
    // KingsCabinetBuilder in a scratch scene, the section checks (SectionValidator), what is there, which faces can be held
    // (a ray at each face the design climbs and at walls that must not be), where the climbs top out (RagdollPawn's
    // probe), floors that come and go with the clock, the clock's functions at their marked times, the flings' and throws'
    // arcs over what is in their way, the pulls on a rider, the baskets' draw, and pictures with every device where the
    // shared clock has it (IRampartPreview, ICabinetPicture). Nobody runs the course here: whether a pawn keeps its feet
    // on fresh ink, catches a scroll's rod or rides a basket is for a person.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.KingsCabinetValidation.RunBatch -logFile <file>
    //         (Tools/Run-KingsCabinet.ps1 does it on a copy of the project)
    // Results: Logs/KingsCabinetValidation/cabinet.txt and *.png.
    public static class KingsCabinetValidation
    {
        const string Folder = "Logs/KingsCabinetValidation", Report = "cabinet.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Late_3-5_KingsCabinet.prefab";
        const float Hug = .23f;   // RagdollTuning climbHug
        const float G = 9.81f;

        static readonly List<string> failures = new List<string>();
        static Transform frame;
        static Camera camera;

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string Vs(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[KingsCabinet] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name + ": " + detail);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/King's Cabinet (Edit)", false, 215)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1111 King's cabinet checks (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "). Edit mode, not a play test: no pawn runs it.\n");
            failures.Clear();
            try { Run(); }
            catch (Exception e) { Check("E0 run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
            Log(failures.Count == 0 ? "ALL PASS" : failures.Count + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // The first clock time from `from` (every 0.05 s, up to two minutes) at which `when` holds.
        static double First(Func<double, bool> when, double from = 0.0)
        {
            for (double t = from; t < from + 120.0; t += .05) if (when(t)) return t;
            return double.NaN;
        }

        static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (prefab == null) { Check("E0 prefab", false, "none at " + SectionPrefab); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var cabinet = go.GetComponent<KingsCabinetSection>();
            var section = go.GetComponent<PawnRushSection>();
            if (cabinet == null || section == null) { Check("E0 prefab", false, "no KingsCabinetSection or PawnRushSection"); return; }
            B.Build(cabinet);
            var content = go.transform.Find(KingsCabinetSection.ContentName);
            frame = content.Find(B.FrameName);
            Physics.SyncTransforms();

            Log("");
            Log("== The section checks (SectionValidator)");
            var notes = new List<string>();
            var errors = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("      " + n);
            foreach (var e in errors) Log("      error: " + e);
            Check("E1 section checks", errors.Count == 0, errors.Count + " errors");
            Check("E1 entry and exit", section.EntryLocal.position == Vector3.zero &&
                  (section.ExitLocal.position - V(B.ExitX, B.KingY, B.RoomZ1)).magnitude < .01f,
                  Vs(section.EntryLocal.position) + " -> " + Vs(section.ExitLocal.position));

            Log("");
            Log("== What is there");
            void Count<TC>(string what, int expected) where TC : Component
            {
                int n = content.GetComponentsInChildren<TC>(true).Length;
                Check("E2 " + what, n == expected, n + " (expected " + expected + ")");
            }
            Count<BeltLine>("belt lines", T.LinesZ.Length);
            Count<NumberBoard>("number board", 1);
            Count<CounterHatch>("counter hatches", T.Hatches);
            Count<FlipBoard>("flip boards", T.BoardAt.Length);
            Count<InkCart>("ink cart", 1);
            Count<LoftWall>("loft wall", 1);
            Count<NoticeReel>("notice reels", T.ReelX.Length);
            Count<DepartmentBasket>("department baskets", 7);
            Count<DepartmentBaskets>("the baskets' draw", 1);
            Count<CourseCheckpoint>("checkpoints", 7);
            Count<ProgressPath>("progress path", 1);
            Count<IntendedGap>("crossings in the air (the loft board's throw, the baskets' two)", 3);
            int gates = 0, wantGates = 0;
            foreach (var line in content.GetComponentsInChildren<BeltLine>(true)) gates += line.Gates;
            for (int l = 0; l < T.LinesZ.Length; l++) wantGates += T.GatesX(l).Length;
            Check("E3 the belt gates", gates == wantGates, gates + " (expected " + wantGates + ")");
            var kills = new List<string>();
            float council = -1f, well = -1f;
            foreach (var k in content.GetComponentsInChildren<KillVolume>(true))
            {
                kills.Add(k.name);
                if (k.name.Contains("council")) council = k.RespawnDelay;
                if (k.name.Contains("well")) well = k.RespawnDelay;
            }
            Check("E4 the floors that end a run (deep, the council chamber 1.5 s, the document well 1.5 s)",
                  kills.Count == 3 && Mathf.Abs(council - 1.5f) < .01f && Mathf.Abs(well - 1.5f) < .01f, kills.Count + " - council " + F(council) + " s, well " + F(well) + " s");
            int grabOnly = 0;
            foreach (var reel in content.GetComponentsInChildren<NoticeReel>(true)) grabOnly += reel.GetComponentsInChildren<GrabOnlySurface>(true).Length;
            Check("E5 the scrolls' rods are held with the grab button only (GrabOnlySurface)", grabOnly == T.ReelX.Length, grabOnly + " grab-only rods");
            var wall = content.GetComponentInChildren<LoftWall>(true);
            var cart = content.GetComponentInChildren<InkCart>(true);
            Check("E6 the loft wall's columns and the fresh ink's patches", wall.Columns == T.WallCols && cart.Patches == Mathf.CeilToInt(T.InkLen),
                  wall.Columns + " columns, " + cart.Patches + " ink patches");
            Check("E7 the climbs inside a rook's stamina (6.7 m; the design keeps them under 80 %)",
                  B.UpperY - B.LoftY < 6.7f * .8f && T.BinH < 6.7f * .8f, "the loft wall " + F(B.UpperY - B.LoftY) + " m, a re-sort bin " + F(T.BinH) + " m");

            Log("");
            Log("== Faces: held or not (a ray at each, every device where the clock has it)");
            double clean = First(t => !T.Inked(2, t)), inked = First(t => T.Inked(2, t));
            Pose(clean);
            Face("H1 the loft wall's column 3, clean, from the scriptorium", V(9f, B.LoftY + 2f, 80.6f), Vector3.forward, true);
            Pose(inked);
            Face("N1 the same column, inked (" + F(inked) + " s)", V(9f, B.LoftY + 2f, 80.6f), Vector3.forward, false);
            Pose(1.0);
            Vector3 bin1 = T.BoardAt[0] + V(0f, 0f, -(T.BinNear + T.BinFar) * .5f);
            Vector3 bin3 = T.BoardAt[2] + Quaternion.Euler(0f, T.BoardYaw[2], 0f) * V(0f, 0f, -(T.BinNear + T.BinFar) * .5f);
            Face("H2 a re-sort bin's west side from inside", bin1 + V(0f, 1f, 0f), Vector3.left, true);
            Face("H3 a re-sort bin's east side from inside", bin1 + V(0f, 1f, 0f), Vector3.right, true);
            Face("N16 a re-sort bin's back from inside (thin: nothing to top out on)", bin1 + V(0f, 1f, 0f), Vector3.back, false);
            Face("N17 a re-sort bin's front from inside (thin, by the turntable)", bin1 + V(0f, 1f, 0f), Vector3.forward, false);
            Face("N2 the counter wall over the hatches, from the yard", V(0f, 4f, 28.5f), Vector3.forward, false);
            Face("N3 a counter pier, from the yard", V(0f, .8f, 28.5f), Vector3.forward, false);
            Face("N4 a pigeonhole rack, from the aisle before it", V(0f, 2f, 36f), Vector3.forward, false);
            Face("N5 the registry loft's face, from the hall", V(22f, 2f, 55f), Vector3.right, false);
            Face("N6 the scribes' desks, from the east aisle", V(35f, B.LoftY + 1.2f, 70f), Vector3.left, false);
            Face("N7 the press, from the scriptorium loft", V(12f, B.UpperY + 1.5f, 85f), Vector3.right, false);
            Face("N8 the partition, from the gallery", V(-2f, B.UpperY + 2f, 93f), Vector3.right, false);
            Face("N9 the bench's face, from under the scrolls", V(-1.35f, B.UpperY + 2f, 96f), Vector3.forward, false);
            Face("N10 the well's south wall, from the ledge", V(6f, B.BenchY + 1f, 93f), Vector3.back, false);
            Face("N11 the sill's face, from over the well", V(18f, B.SillY - 1f, 95.5f), Vector3.right, false);
            Face("N12 the King's room's face, from the sill", V(25f, B.SillY + 2.2f, 98f), Vector3.forward, false);
            Face("N13 the secretary's office, from the sill", V(28f, B.SillY + 2f, 95f), Vector3.right, false);
            Face("N14 a fixed belt, from the yard", V(-23f, .8f, 4f), Vector3.forward, false);
            Face("N15 a garden railing, from the yard", V(-22f, .7f, 10f), Vector3.left, false);

            Log("");
            Log("== Top-outs (where the climb over the face's top lands)");
            TopOut("T1 the loft wall onto the scriptorium loft", V(9f, B.UpperY - .2f, 81.4f), Vector3.forward, B.UpperY, .2f);
            TopOut("T2 out of board 1's re-sort bin over its west side", bin1 + V(-.5f, T.BinH - .2f, 0f), Vector3.left, T.BinH, .2f);
            TopOut("T3 out of board 1's re-sort bin over its east side", bin1 + V(.5f, T.BinH - .2f, 0f), Vector3.right, T.BinH, .2f);
            TopOut("T4 out of the loft board's re-sort bin (turned east) over its north side", bin3 + V(0f, T.BinH - .2f, .5f), Vector3.forward, T.BinH, .2f);

            Log("");
            Log("== Floors (a ray down; some come and go)");
            Pose(1.0);
            Under("F1 the petition yard", V(0f, 3f, 2f), B.YardY);
            Under("F2 the sorting hall inside the hatches", V(0f, 3f, 33f), 0f);
            Under("F3 the first board's landing", V(T.LandAt[0].x, 3f, T.LandAt[0].z), 0f);
            Under("F4 the registry loft where the loft board lands", V(T.LandAt[2].x, 8f, T.LandAt[2].z), B.LoftY);
            Under("F5 the scriptorium's east aisle", V(36.5f, 8f, 66f), B.LoftY);
            Under("F6 the scriptorium loft", V(9f, 12f, 85f), B.UpperY);
            Under("F7 the door's threshold", V(2f, 11f, 85.5f), B.UpperY);
            Under("F8 the ministers' gallery", V(-2f, 11f, 90f), B.UpperY);
            Under("F9 the bench where the scrolls land", V(-2f, 16f, T.BenchLandZ), B.BenchY);
            Under("F10 the partition's top", V(2f, 16f, 97f), B.BenchY);
            Under("F11 the ledge", V(6f, 16f, 97f), B.BenchY);
            Under("F12 a ledge plank", V(11f, 16f, 96f), B.BenchY);
            Under("F13 a ledge basket's floor at its plank", V(12.85f, 16f, 96f), B.BenchY);
            Under("F14 the sill", V(24f, 20f, 95.5f), B.SillY);
            Under("F15 a sill plank", V(25f, 20f, 100f), B.SillY);
            Under("F16 a sill basket's floor at its plank", V(25f, 20f, 101.85f), B.SillY);
            Under("F17 the King's room", V(20f, 25f, 106.5f), B.KingY);
            Under("F18 the exit's threshold", V(B.ExitX, 25f, B.RoomZ1 - .3f), B.KingY);
            Under("F19 the document well's floor (dark)", V(17f, 12f, 96f), 0f);
            Under("F20 the council chamber's floor under the gallery", V(-10f, 8f, 90f), 0f);
            float gx = T.GatesX(0)[0];
            double shut = First(t => !T.GateOpen(0, 0, t) && t - (T.LastShut(0, 0, t) + 1) * T.Step > .5), open = First(t => T.GateOpen(0, 0, t) && T.Belt(0, 0, t) < .01f);
            Pose(shut);
            Under("F21 line 1's gate 1 shut (" + F(shut) + " s): its belts", V(gx, 3f, T.LinesZ[0]), T.PostH);
            Pose(open);
            Under("F22 line 1's gate 1 open (" + F(open) + " s): the yard", V(gx, 3f, T.LinesZ[0]), 0f);
            double up = First(t => T.HatchUp(6, t)), down = First(t => T.HatchLift(6, t) <= 0f);
            Pose(up);
            Ahead("F23 hatch 7 up (" + F(up) + " s): through its hole", V(T.HatchX(6), T.HatchSill + .55f, 28.5f), Vector3.forward, 3f, false);
            Pose(down);
            Ahead("F24 hatch 7 down (" + F(down) + " s): its shutter", V(T.HatchX(6), T.HatchSill + .55f, 28.5f), Vector3.forward, 3f, true);

            Log("");
            Log("== The roof (Roof.cs): the ceiling over the rooms, the well open into the crown tower");
            Ahead("R1 the ceiling over the sorting hall (26 m)", V(0f, 20f, 45f), Vector3.up, 6.2f, true);
            Ahead("R2 the ceiling over the council chamber (26 m)", V(-10f, 20f, 90f), Vector3.up, 6.2f, true);
            Ahead("R3 the well open past the eave (to 46 m)", V(17f, 24f, 96f), Vector3.up, 22f, false);
            Ahead("R4 the crown tower's lid (47.3 m)", V(17f, 24f, 96f), Vector3.up, B.TowerTop - 24f + .3f, true);
            Ahead("R5 a clerestory open over the counter", V(-20f, 18f, 32f), Vector3.back, 4f, false);
            Ahead("R6 the front wall beside it", V(-16f, 18f, 32f), Vector3.back, 4f, true);

            Log("");
            Log("== Moves (the clock's functions at their marked times)");
            Check("M1 the belt queue: in every line two gates open at every moment, 8 m apart or more", Queue(out string queue), queue);
            long g2 = T.GateOf(0, 2), g0 = T.GateOf(0, 0);
            Check("M2 the flags: 0.5 s before a click the gate about to open is green and the gate about to shut red; 1 s before, none",
                  T.Flag(0, (int)g2, T.Step - .5) == 1 && T.Flag(0, (int)g0, T.Step - .5) == 2 && T.Flag(0, (int)g2, T.Step - 1.0) == 0 && T.Flag(0, (int)g0, T.Step - 1.0) == 0,
                  "gate " + (g2 + 1) + ": " + T.Flag(0, (int)g2, T.Step - .5) + ", gate " + (g0 + 1) + ": " + T.Flag(0, (int)g0, T.Step - .5));
            Check("M3 the hatches rise in the order 1, 6, 11, 4, 9, ...; at every moment two or more are up", Hatches(out string hatches), hatches);
            Check("M4 board 1 faces forward at 0.7 s and back at 2.5 s; it snaps forward at 1.8 s and back at 4.2 s",
                  Mathf.Abs(T.FlipYaw(0, .7)) < .01f && Mathf.Abs(T.FlipYaw(0, 2.5) - 180f) < .01f && Snap(0, 1.85, true, 1.8) && Snap(0, 4.25, false, 4.2),
                  F(T.FlipYaw(0, .7)) + " / " + F(T.FlipYaw(0, 2.5)) + " degrees");
            Check("M5 the forward flings clear the racks and the loft's edge from anywhere on a board, land in the next aisle (the loft), their arcs under the 4.1 m fall",
                  Flings(out string flings), flings);
            Check("M5b the back flings clear the re-sort bin's front wall from anywhere on a board and land inside the bin", BackFlings(out string backs), backs);
            float c0 = T.Cart(0.0, out _), c1 = T.Cart(T.InkRun, out _), c2 = T.Cart(T.InkCycle - .01, out _);
            T.Cart(T.InkRun + T.InkPause * .5, out float tip);
            Check("M6 the ink cart: at the tank at 0 s, at the wall at " + F(T.InkRun) + " s, tipped in the pause's middle, back at the tank at " + F(T.InkCycle) + " s",
                  c0 < .01f && Mathf.Abs(c1 - T.InkLen) < .01f && tip > .99f && c2 < .1f, F(c0) + " / " + F(c1) + " / tip " + F(tip) + " / " + F(c2) + " m");
            double passed = 20f / T.InkV;
            Check("M7 the fresh ink 20 m along: wet just after the cart, dry " + F(T.InkDry) + " s later",
                  !T.Wet(20f, passed - .2) && T.Wet(20f, passed + .2) && T.Wet(20f, passed + T.InkDry - .2) && !T.Wet(20f, passed + T.InkDry + .2),
                  T.Wet(20f, passed - .2) + " / " + T.Wet(20f, passed + .2) + " / " + T.Wet(20f, passed + T.InkDry + .2));
            Check("M8 the splash: four columns inked just after it, one fewer every blot, none after four; two always clean", Splash(out string splash), splash);
            Check("M9 one scroll's rod always within a jump's reach (2 m)", Reach(out string reach), reach);
            Check("M10 a scroll's throw clears the bench's face from any hang (1.3 - 2.1 m under the rod) and lands on the bench", Throws(out string throws), throws);
            Pull(t => V(0f, T.Rod(0, t), 0f), T.ReelDown + T.ReelDwell, T.ReelDown + T.ReelDwell + T.ReelUp, out float side, out float drop, out float lift);
            Check("M11 a reel's pull on its rider's hands", Mathf.Max(lift, drop) < .5f * G, "up " + F(lift / G) + " g, down " + F(drop / G) + " g");
            var baskets = content.GetComponentInChildren<DepartmentBaskets>(true);
            baskets.Draw(1);
            Check("M12 the baskets' pull on their riders over each trip (sideways under 0.8 g, down under 1 g)", Rides(baskets, out string rides), rides);
            Check("M13 the baskets' draw over 400 seeds: each basket of a place about as often the right one", Draws(baskets, out string draws), draws);
            baskets.Draw(1);
            Check("M14 the baskets' trips: the right ones to the sill and the King's room's hatch, the others to the offices' windows, floors level",
                  Trips(baskets, out string trips), trips);

            Pictures(baskets);
            Object.DestroyImmediate(go);
        }

        static bool Snap(int k, double t, bool forward, double expect)
        {
            double at = T.LastSnap(k, t, out _, out bool f);
            return f == forward && Math.Abs(at - expect) < .01;
        }

        static bool Queue(out string detail)
        {
            int bad = 0;
            float closest = float.PositiveInfinity;
            for (int l = 0; l < T.LinesZ.Length; l++)
            {
                var xs = T.GatesX(l);
                for (double t = 0; t < 60.0; t += .05)
                {
                    var open = new List<float>();
                    for (int g = 0; g < xs.Length; g++) if (T.GateOpen(l, g, t)) open.Add(xs[g]);
                    if (open.Count != 2) { bad++; continue; }
                    closest = Mathf.Min(closest, Mathf.Abs(open[0] - open[1]));
                }
            }
            detail = bad + " moments without two open gates; the open gates at least " + F(closest) + " m apart";
            return bad == 0 && closest >= 8f;
        }

        static bool Hatches(out string detail)
        {
            var order = new List<int>();
            for (int i = 0; i < T.Hatches; i++) order.Add(i);
            order.Sort((a, b) => T.HatchPhase(a).CompareTo(T.HatchPhase(b)));
            int fewest = int.MaxValue, most = 0;
            for (double t = 0; t < T.CamCycle; t += .01)
            {
                int n = 0;
                for (int i = 0; i < T.Hatches; i++) if (T.HatchUp(i, t)) n++;
                fewest = Math.Min(fewest, n);
                most = Math.Max(most, n);
            }
            var names = new List<string>();
            for (int k = 0; k < 5; k++) names.Add((order[k] + 1).ToString());
            detail = "order " + string.Join(", ", names) + ", ...; " + fewest + " - " + most + " up";
            return order[0] == 0 && order[1] == 5 && order[2] == 10 && order[3] == 3 && order[4] == 8 && fewest >= 2;
        }

        // Each board's forward fling from 15 spots on it (across and along), as FlipBoard throws: the feet's flight against
        // what is in its way (the sorting row's rack and table; the registry loft's edge), where it lands, how high it goes.
        static bool Flings(out string detail)
        {
            bool ok = true;
            var parts = new List<string>();
            for (int k = 0; k < T.BoardAt.Length; k++)
            {
                var turn = Quaternion.Euler(0f, T.BoardYaw[k], 0f);
                float worst = float.PositiveInfinity, fall = 0f;
                bool landed = true;
                for (int i = -2; i <= 2; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        Vector3 local = V(j * (T.BoardW * .5f - .2f), T.BoardTop, i * (T.BoardD * .5f - .1f) * .5f);
                        Vector3 from = T.BoardAt[k] + turn * local, to = T.LandAt[k] + turn * V(local.x, 0f, 0f);
                        float rise = to.y - from.y, clear = Mathf.Max(.2f, T.FlingTop[k] - from.y - Mathf.Max(rise, 0f));
                        Vector3 v = LaunchPad.ArcVelocity(from, to, clear, G);
                        float apex = from.y + v.y * v.y / (2f * G);
                        fall = Mathf.Max(fall, apex - to.y);
                        for (float t = 0f; t < 3f; t += .005f)
                        {
                            Vector3 p = from + v * t + .5f * t * t * V(0f, -G, 0f);
                            if (t > .05f && p.y <= to.y && v.y - G * t < 0f) break;
                            float over = Over(k, p);
                            if (!float.IsNaN(over)) worst = Mathf.Min(worst, over);
                        }
                        landed &= Landed(k, to);
                    }
                ok &= worst >= .2f && landed && fall < 4.1f;
                parts.Add("board " + (k + 1) + ": feet " + F(worst) + " m over, " + (landed ? "lands in place" : "lands OUTSIDE") + ", top " + F(fall) + " m over the landing");
            }
            detail = string.Join("; ", parts);
            return ok;
        }

        // How high the feet at p are over what is under them in board k's way (NaN: nothing in the way there).
        static float Over(int k, Vector3 p)
        {
            if (k < 2)
            {
                float z0 = B.RowZ0[k], mid = z0 + B.RowD * .5f;
                if (p.z >= mid - B.RackD * .5f && p.z <= mid + B.RackD * .5f) return p.y - B.RackTop;
                if (p.z >= z0 && p.z <= z0 + B.RowD) return p.y - B.TableH;
                return float.NaN;
            }
            // The loft board: over the loft's edge (its face at x LoftX0) on the way up.
            if (p.x >= B.LoftX0 - .3f && p.x <= B.LoftX0 + .3f) return p.y - B.LoftY;
            return float.NaN;
        }

        // Each board's back fling from the same spots, as FlipBoard throws it (into the bin's middle, keeping 0.6 of its
        // side): the feet over the bin's thin front wall, and where it lands against the bin's inside.
        static bool BackFlings(out string detail)
        {
            bool ok = true;
            var parts = new List<string>();
            float middle = (T.BinNear + T.BinFar) * .5f, inZ = (T.BinFar - T.BinNear) * .5f - T.BinWall * .5f, inX = T.BinHalf - T.BinWall * .5f;
            float wallNear = middle - inZ - T.BinWall, wallFar = middle - inZ;
            for (int k = 0; k < T.BoardAt.Length; k++)
            {
                var back = Quaternion.Euler(0f, T.BoardYaw[k] + 180f, 0f);
                Vector3 dir = back * Vector3.forward, bin = T.BoardAt[k] + dir * middle;
                float worst = float.PositiveInfinity;
                bool inside = true;
                for (int i = -2; i <= 2; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        Vector3 local = V(j * (T.BoardW * .5f - .2f), T.BoardTop, i * (T.BoardD * .5f - .1f) * .5f);
                        Vector3 from = T.BoardAt[k] + back * local, to = bin + back * V(local.x * .6f, 0f, 0f);
                        Vector3 v = LaunchPad.ArcVelocity(from, to, Mathf.Max(.2f, T.BackTop - from.y), G);
                        for (float t = 0f; t < 3f; t += .005f)
                        {
                            Vector3 p = from + v * t + .5f * t * t * V(0f, -G, 0f);
                            if (t > .05f && p.y <= 0f) break;
                            float d = Vector3.Dot(p - T.BoardAt[k], dir);
                            if (d >= wallNear - .2f && d <= wallFar + .2f) worst = Mathf.Min(worst, p.y - T.BinH);
                        }
                        float along = Vector3.Dot(to - T.BoardAt[k], dir) - middle, across = Mathf.Abs(local.x * .6f);
                        inside &= Mathf.Abs(along) < inZ - .3f && across < inX - .3f;
                    }
                ok &= worst >= .2f && inside;
                parts.Add("board " + (k + 1) + ": feet " + F(worst) + " m over the front wall, " + (inside ? "lands inside" : "lands AGAINST a wall"));
            }
            detail = string.Join("; ", parts);
            return ok;
        }

        static bool Landed(int k, Vector3 at)
        {
            if (k == 0) return at.z > B.RowZ0[0] + B.RowD + .3f && at.z < B.RowZ0[1] - .3f;
            if (k == 1) return at.z > B.RowZ0[1] + B.RowD + .3f && at.z < B.HallZ1 - .3f;
            return at.x > B.LoftX0 + .5f && at.x < B.LoftX1 - .5f && at.z > B.RegistryZ1 + .3f && at.z < B.LoftZ1 - .3f;
        }

        static bool Splash(out string detail)
        {
            double at = T.SplashAt(0);
            int Inked(double t) { int n = 0; for (int c = 0; c < T.WallCols; c++) if (T.Inked(c, t)) n++; return n; }
            int[] after = new int[T.SplashCols + 1];
            for (int j = 0; j <= T.SplashCols; j++) after[j] = Inked(at + j * T.BlotCol + .1);
            int most = 0;
            for (double t = 0; t < 3 * T.InkCycle; t += .05) most = Math.Max(most, Inked(t));
            bool moved = T.Inked(0, T.SplashAt(0) + .1) != T.Inked(0, T.SplashAt(1) + .1) || T.Inked(4, T.SplashAt(0) + .1) != T.Inked(4, T.SplashAt(1) + .1);
            detail = "inked after 0 - 4 blots: " + string.Join(", ", after) + "; at most " + most + " of " + T.WallCols + "; the clean pair moves: " + moved;
            return after[0] == T.SplashCols && after[T.SplashCols] == 0 && most <= T.WallCols - 2 && moved;
        }

        static bool Reach(out string detail)
        {
            float worst = 0f;
            for (double t = 0; t < T.ReelCycle; t += .02)
            {
                float lowest = float.PositiveInfinity;
                for (int i = 0; i < T.ReelX.Length; i++) lowest = Mathf.Min(lowest, T.Rod(i, t));
                worst = Mathf.Max(worst, lowest);
            }
            detail = "the lowest rod is at most " + F(worst) + " m over the gallery floor";
            return worst <= 2f;
        }

        static bool Throws(out string detail)
        {
            bool ok = true;
            float worst = float.PositiveInfinity, farthest = 0f;
            float rod = B.UpperY + T.ReelTop;
            foreach (float hang in new[] { 1.3f, 1.6f, 1.9f, 2.1f })
            {
                Vector3 from = V(0f, rod - hang, T.ReelZ), to = V(0f, B.BenchY, T.BenchLandZ);
                Vector3 v = LaunchPad.ArcVelocity(from, to, T.ThrowClear, G);
                float t = (B.BenchZ0 - T.ReelZ) / v.z, y = from.y + v.y * t - .5f * G * t * t;
                worst = Mathf.Min(worst, y - B.BenchY);
                float apex = from.y + v.y * v.y / (2f * G);
                farthest = Mathf.Max(farthest, apex - B.BenchY);
                ok &= y - B.BenchY > .3f && apex - B.BenchY < 4.1f;
            }
            detail = "the feet " + F(worst) + " m over the bench's top at its face at worst; the arc's top " + F(farthest) + " m over the bench at most";
            return ok;
        }

        static bool Rides(DepartmentBaskets baskets, out string detail)
        {
            float worstSide = 0f, worstDown = 0f;
            for (int k = 0; k < baskets.Count; k++)
            {
                var basket = baskets[k];
                Pull(t => basket.Path((float)t), DepartmentBasket.BoardS, DepartmentBasket.BoardS + DepartmentBasket.RideS, out float side, out float down, out _);
                worstSide = Mathf.Max(worstSide, side);
                worstDown = Mathf.Max(worstDown, down);
            }
            detail = "at most " + F(worstSide / G) + " g sideways, " + F(worstDown / G) + " g down (seed 1's trips)";
            return worstSide < .8f * G && worstDown < G;
        }

        static bool Draws(DepartmentBaskets baskets, out string detail)
        {
            int[] ledge = new int[4], sill = new int[3];
            for (int seed = 1; seed <= 400; seed++)
            {
                baskets.Draw(seed);
                ledge[baskets.RightOf(0)]++;
                sill[baskets.RightOf(1)]++;
            }
            bool even = true;
            foreach (int n in ledge) even &= n > 60 && n < 140;
            foreach (int n in sill) even &= n > 90 && n < 177;
            detail = "the ledge's right basket " + string.Join(", ", ledge) + " of 400; the sill's " + string.Join(", ", sill);
            return even;
        }

        static bool Trips(DepartmentBaskets baskets, out string detail)
        {
            bool ok = true;
            var parts = new List<string>();
            for (int k = 0; k < baskets.Count; k++)
            {
                var b = baskets[k];
                Vector3 to = b.Destination;
                bool fits;
                if (b.Right)
                    fits = b.Place == 0 ? (to - B.RightWindows[0]).magnitude < .01f && to.x + DepartmentBasket.Size * .5f < B.SillX0
                                        : (to - B.RightWindows[1]).magnitude < .01f && to.x - DepartmentBasket.Size * .5f > B.LandingX0 && to.x + DepartmentBasket.Size * .5f < B.LandingX1
                                          && to.z + DepartmentBasket.Size * .5f < B.KingZ0;
                else
                {
                    var wrong = b.Place == 0 ? B.WrongFromLedge : B.WrongFromSill;
                    fits = Array.Exists(wrong, w => (w - to).magnitude < .01f);
                }
                fits &= Mathf.Abs(to.y - (b.Place == 0 ? B.SillY : B.KingY)) < .01f;
                ok &= fits;
                parts.Add((k + 1) + (b.Right ? " right " : " wrong ") + Vs(to) + (fits ? "" : " BAD"));
            }
            var seen = new HashSet<Vector3>();
            for (int k = 0; k < baskets.Count; k++) if (!baskets[k].Right) ok &= seen.Add(baskets[k].Destination);
            detail = string.Join(", ", parts);
            return ok;
        }

        // The most a point moving as `at(t)` is pulled over t0 .. t1: sideways, down and up (its acceleration).
        static void Pull(Func<double, Vector3> at, double t0, double t1, out float side, out float down, out float up)
        {
            side = down = up = 0f;
            const double dt = .01;
            for (double t = t0 + dt; t <= t1 - dt; t += dt)
            {
                Vector3 acc = (at(t - dt) - 2f * at(t) + at(t + dt)) / (float)(dt * dt);
                side = Mathf.Max(side, new Vector2(acc.x, acc.z).magnitude);
                down = Mathf.Max(down, -acc.y);
                up = Mathf.Max(up, acc.y);
            }
        }

        // Every device (and its pictures) where the clock has it at `time`.
        static void Pose(double time)
        {
            foreach (var p in frame.GetComponentsInChildren<IRampartPreview>(true)) p.Preview(time);
            foreach (var p in frame.GetComponentsInChildren<ICabinetPicture>(true)) p.PosePicture(time);
            Physics.SyncTransforms();
        }

        // What a ray straight down from `from` lands on: the floor at `expect`.
        static void Under(string name, Vector3 from, float expect)
        {
            Vector3 o = frame.TransformPoint(from);
            bool hit = Physics.Raycast(o, Vector3.down, out var floor, 40f, ~0, QueryTriggerInteraction.Ignore);
            float at = hit ? frame.InverseTransformPoint(floor.point).y : float.NaN;
            Check(name, hit && Mathf.Abs(at - expect) < .1f, hit ? floor.collider.name + " at y " + F(at) : "nothing under " + Vs(from));
        }

        // Whether a ray from `from` along `dir` meets anything within `distance`.
        static void Ahead(string name, Vector3 from, Vector3 dir, float distance, bool expectHit)
        {
            Vector3 o = frame.TransformPoint(from), d = frame.TransformDirection(dir);
            bool hit = Physics.Raycast(o, d, out var h, distance, ~0, QueryTriggerInteraction.Ignore);
            Check(name, hit == expectHit, hit ? h.collider.name + " at " + Vs(frame.InverseTransformPoint(h.point)) : "nothing within " + F(distance) + " m");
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

        static void Pictures(DepartmentBaskets baskets)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Log("NOT RUN: pictures (no graphics device)"); return; }
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            var sun = new GameObject("Validation sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Validation camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .1f; camera.farClipPlane = 900f;
            Log("");
            Log("== Pictures (each at a clock time: where the shared clock puts every device)");
            double flags = T.Step * 2 - .4;   // the flags up before the second click
            double hatches = First(t => T.HatchUp(6, t)) + .3;    // hatch 7 up, the rest where the cams have them
            double snap = T.LastSnap(0, 6.5, out _, out _) + .1;   // board 1's forward snap, the plank kicking
            double ink = T.InkRun * .6;                             // the cart on its way out, fresh ink behind it
            double splash = T.SplashAt(0) + 1.0;
            double scrolls = First(t => T.Rod(1, t) < 1f);
            Shot("kc_01_overview", 1.0, V(2f, 185f, 10f), V(2f, 0f, 62f), 46f, false);   // the plan: under the roof
            Shot("kc_01b_overview_from_the_southwest", 1.0, V(-70f, 95f, -20f), V(4f, 6f, 62f), 52f);
            Shot("kc_02_yard_belt_queue", flags, V(0f, 9.5f, -7f), V(0f, 0f, 17f), 64f);
            Shot("kc_03_counter_hatches", hatches, V(9f, 3.8f, 21f), V(0f, 1.2f, 30.2f), 62f);
            Shot("kc_04_sorting_hall", 1.0, V(-21f, 9.5f, 32f), V(4f, 1f, 47f), 64f);
            Shot("kc_05_board_snaps", snap, V(14.5f, 4.6f, 36.5f), V(8f, 1f, 37.5f), 62f);
            Shot("kc_06_loft_board", 1.0, V(11f, 7.5f, 49f), V(23.5f, 3f, 56f), 62f);
            Shot("kc_07_scriptorium_ink_cart", ink, V(40.5f, 11.5f, 57f), V(20f, 4.5f, 76f), 66f);
            Shot("kc_08_loft_wall_inked", splash, V(10f, 8.6f, 73.5f), V(10f, 6.6f, 82f), 64f);
            Shot("kc_09_gallery_scrolls", scrolls, V(-2.4f, 13.4f, 88.6f), V(-2f, 11.2f, 97f), 66f);
            Shot("kc_10_bench_to_the_ledge", 1.0, V(-9f, 17.5f, 105f), V(8f, 13f, 96f), 64f);
            // The well as if a round were on: the ledge's right basket half way over, a wrong one tipping at its window, the
            // sill's right basket back with its gold plate, and a wrong one's red flag up.
            int ledgeRight = baskets.RightOf(0), sillRight = 4 + baskets.RightOf(1);
            int ledgeWrong = (ledgeRight + 1) % 4, sillWrong = 4 + (baskets.RightOf(1) + 1) % 3;
            double when = 50.0;
            baskets[ledgeRight].PretendForPicture(DepartmentBasket.BoardS + DepartmentBasket.RideS * .5f, when, false, false);
            baskets[ledgeWrong].PretendForPicture(DepartmentBasket.BoardS + DepartmentBasket.RideS + DepartmentBasket.TipAt + .3f, when, false, true);
            baskets[sillRight].PretendForPicture(-1f, when, true, false);
            baskets[sillWrong].PretendForPicture(-1f, when, false, true);
            Shot("kc_11_well_baskets", when, V(2.5f, 22f, 89f), V(18f, 15f, 97.5f), 66f);
            Shot("kc_12_sill_to_the_kings_room", when, V(19.5f, 25.5f, 90.5f), V(25f, 19.5f, 102f), 62f);
            Shot("kc_13_kings_room_to_the_exit", when, V(31f, 26.5f, 105.5f), V(12f, 22f, 111f), 66f);
            Shot("kc_14_well_from_above", when, V(17f, 42f, 78f), V(17f, 10f, 98f), 60f, false);
            // The roof (Roof.cs): from the yard's gate looking up, and from the two far corners.
            Shot("kc_15_roof_from_the_yard", 1.0, V(0f, 1.8f, -26f), V(4f, 30f, 70f), 64f);
            Shot("kc_16_roof_from_the_southwest", 1.0, V(-95f, 62f, -45f), V(2f, 32f, 72f), 48f);
            Shot("kc_17_roof_from_the_northeast", 1.0, V(95f, 58f, 175f), V(4f, 32f, 70f), 48f);
            for (int k = 0; k < baskets.Count; k++) baskets[k].PretendForPicture(-1f, when, false, false);
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(sun.gameObject);
        }

        static void Shot(string name, double time, Vector3 eye, Vector3 target, float fieldOfView, bool roof = true)
        {
            var roofGroup = frame.Find(B.RoofName);
            if (roofGroup != null) roofGroup.gameObject.SetActive(roof);
            try { ShotTaken(name, time, eye, target, fieldOfView); }
            finally { if (roofGroup != null) roofGroup.gameObject.SetActive(true); }
        }

        static void ShotTaken(string name, double time, Vector3 eye, Vector3 target, float fieldOfView)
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

    // The cabinet in Play Mode for 15 s, offline (the obstacle clock is the scene's time): every mover woken kinematic and
    // where the clock puts it, the belt gates' colliders and the loft wall's marks switched on time, and stand-ins
    // (StandIn: a body that can be driven, hit, thrown and made slippery) where each device should or should not reach
    // them - in two belt gates as they shut, in a hatch's hole, on flip board 1 and beside it, on the ink line and off it,
    // on an inked and a clean loft wall column, hanging on a scroll's rod, in the ledge's right basket, in a wrong one, in
    // the sill's right basket. Still nobody runs it.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.KingsCabinetPlayCheck.RunPlayBatch -logFile <file>
    // Results: Logs/KingsCabinetValidation/play.txt.
    [InitializeOnLoad]
    public static class KingsCabinetPlayCheck
    {
        const string ActiveKey = "ChessFight.R1111.Cabinet.Play", ExitKey = "ChessFight.R1111.Cabinet.Exit", BadKey = "ChessFight.R1111.Cabinet.Bad";
        const string Folder = "Logs/KingsCabinetValidation", Report = "play.txt";
        const double Watch = 15.0, Limit = 300.0;

        static readonly List<string> errors = new List<string>();
        static readonly List<string> failures = new List<string>();
        static GameObject placed;
        static Transform cabinet;
        static double began, placedAt;
        static int steps, gateMismatch, markMismatch, ridden, floorGone;
        static StandIn gateSouth, gateNorth, inHatch, onBoard, besideBoard, onInk, onInkLate, offInk, onInked, onClean, onRod, rightLedge, wrongLedge, rightSill;
        static DepartmentBasket rightLedgeBasket, wrongLedgeBasket, rightSillBasket, idleBasket;
        static float rightLedgeOff = -1f, rightSillOff = -1f;

        sealed class StandIn : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable, ISlipReceiver
        {
            public float feet;
            public readonly List<(double at, Vector3 push, float down, bool drop)> Hits = new List<(double, Vector3, float, bool)>();
            public readonly List<(double at, Vector3 velocity)> Launches = new List<(double, Vector3)>();
            public readonly List<double> Slips = new List<double>();
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation) { }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) =>
                Hits.Add((ObstacleClock.Now, push, knockdownSeconds, dropFromWallOrRide));
            public Vector3 LaunchFrom => transform.position + Vector3.down * feet;
            public void Launch(Vector3 velocity) => Launches.Add((ObstacleClock.Now, velocity));
            public bool Slip(float seconds) { Slips.Add(ObstacleClock.Now); return true; }
        }

        static StandIn Place(string name, Transform parent, Vector3 localPosition, float height = 1.6f)
        {
            var go = new GameObject("R1111 stand-in " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            var s = go.AddComponent<StandIn>();
            s.feet = height * .5f;
            return s;
        }

        static KingsCabinetPlayCheck()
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
            if (value.Length > 0) Debug.Log("[KingsCabinet] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/King's Cabinet (Play)", false, 216)]
        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1111 King's cabinet in Play (" +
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
                placed = null; cabinet = null;
                steps = gateMismatch = markMismatch = ridden = floorGone = 0;
                rightLedgeOff = rightSillOff = -1f;
                gateSouth = gateNorth = inHatch = onBoard = besideBoard = onInk = onInkLate = offInk = onInked = onClean = onRod = rightLedge = wrongLedge = rightSill = null;
                rightLedgeBasket = wrongLedgeBasket = rightSillBasket = idleBasket = null;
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
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KingsCabinetValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    cabinet = placed.transform.Find(KingsCabinetSection.ContentName + "/" + B.FrameName);
                    var at = cabinet;
                    // Line 1's gate 1 (x -20) shuts at 3 s: standing in its south half. Gate 6 (x 20) shuts at 6 s: its north half.
                    gateSouth = Place("in line 1's gate 1, its south half", at, V(T.GatesX(0)[0], .8f, T.LinesZ[0] - .3f));
                    gateNorth = Place("in line 1's gate 6, its north half", at, V(T.GatesX(0)[5], .8f, T.LinesZ[0] + .3f));
                    // In hatch 1's hole (it drops at 1.3 s, 6.3 s and 11.3 s).
                    inHatch = Place("in hatch 1's hole", at, V(T.HatchX(0), T.HatchSill + .55f, (B.CounterZ0 + B.CounterZ1) * .5f), 1f);
                    // On flip board 1 (forward snaps at 1.8, 6, 10.2 s; back at 4.2, 8.4, 12.6 s) and on the floor beside its turntable.
                    onBoard = Place("on flip board 1", at, T.BoardAt[0] + V(.3f, T.BoardTop + .8f, .2f));
                    besideBoard = Place("beside flip board 1's turntable", at, T.BoardAt[0] + V(T.TableD * .5f + .6f, .8f, 0f));
                    // On the ink line 6 m from the tank (wet from the start: the cart's way back passed 3 s before the clock's 0;
                    // its way out at 1.5 s keeps it wet until 11.5 s), 36 m along it (dry until the cart's way out at 9 s) and 2.1 m
                    // off it.
                    onInk = Place("on the ink line", at, V(36.5f, B.LoftY + .8f, 66f));
                    Vector2 late = T.RailPoint(36f, out _);
                    onInkLate = Place("on the ink line 36 m along", at, V(late.x, B.LoftY + .8f, late.y));
                    offInk = Place("2.1 m off the ink line", at, V(38.6f, B.LoftY + .8f, 66f));
                    // Up the loft wall on column 2 (inked by the first splash, 12.9 s) and column 6 (left clean).
                    onInked = Place("on the loft wall's column 2", at, V(B.LoftWallX0 + 1.5f * T.ColW, B.LoftY + 2f, B.LoftWallZ - .55f));
                    onClean = Place("on the loft wall's column 6", at, V(B.LoftWallX0 + 5.5f * T.ColW, B.LoftY + 2f, B.LoftWallZ - .55f));
                    // Hanging on scroll 1's rod (a body on a joint, as a pawn's hand is): at the top and thrown at 6.8 s.
                    var reel = placed.GetComponentsInChildren<NoticeReel>()[0];
                    onRod = Place("hanging on scroll 1's rod", at, cabinet.InverseTransformPoint(reel.transform.position) + V(0f, -.45f, 0f), .6f);
                    var body = onRod.gameObject.AddComponent<Rigidbody>();
                    body.mass = 60f;
                    onRod.gameObject.AddComponent<FixedJoint>().connectedBody = reel.Body;
                    return;
                }
                if (rightLedge == null)
                {
                    // After the section's Start (the seed's right baskets): in the ledge's right basket, in a wrong one, in the
                    // sill's right one (riding: children of the basket).
                    var baskets = placed.GetComponentInChildren<DepartmentBaskets>();
                    rightLedgeBasket = baskets[baskets.RightOf(0)];
                    wrongLedgeBasket = baskets[(baskets.RightOf(0) + 1) % 4];
                    idleBasket = baskets[(baskets.RightOf(0) + 2) % 4];
                    rightSillBasket = baskets[4 + baskets.RightOf(1)];
                    rightLedge = Place("in the ledge's right basket", rightLedgeBasket.transform, V(0f, .7f, 0f), 1.2f);
                    wrongLedge = Place("in a wrong ledge basket", wrongLedgeBasket.transform, V(0f, .7f, 0f), 1.2f);
                    rightSill = Place("in the sill's right basket", rightSillBasket.transform, V(0f, .7f, 0f), 1.2f);
                    return;
                }
                Sample();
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

        // Each frame: the belt gates' colliders and the loft wall's marks against the clock (a step's grace); the rod's grip;
        // the wrong basket's floor; how close the right baskets come to their windows.
        static void Sample()
        {
            steps++;
            double now = ObstacleClock.Now, before = now - .05;
            foreach (var line in placed.GetComponentsInChildren<BeltLine>())
                for (int g = 0; g < line.Gates; g++)
                {
                    bool Shut(double t) => !T.GateOpen(line.Line, g, t) && t - (T.LastShut(line.Line, g, t) + 1) * T.Step >= T.BeltSettle;
                    if (line.Shut(g) != Shut(now) && line.Shut(g) != Shut(before)) gateMismatch++;
                }
            var wall = placed.GetComponentInChildren<LoftWall>();
            for (int c = 0; c < wall.Columns; c++)
                if (wall.Held(c) == T.Inked(c, now) && wall.Held(c) == T.Inked(c, before)) markMismatch++;
            var reel = placed.GetComponentsInChildren<NoticeReel>()[0];
            if (reel.Riders > 0) ridden++;
            var floor = wrongLedgeBasket.transform.Find("KC basket floor").GetComponent<Collider>();
            if (!floor.enabled) floorGone++;
            float Off(DepartmentBasket b) => (cabinet.InverseTransformPoint(b.transform.position) - b.Destination).magnitude;
            rightLedgeOff = rightLedgeOff < 0f ? Off(rightLedgeBasket) : Mathf.Min(rightLedgeOff, Off(rightLedgeBasket));
            rightSillOff = rightSillOff < 0f ? Off(rightSillBasket) : Mathf.Min(rightSillOff, Off(rightSillBasket));
        }

        static void Judge()
        {
            double now = ObstacleClock.Now;
            Log("");
            Log("== After " + F(Time.timeAsDouble - placedAt) + " s in Play (clock " + F(now) + " s, " + steps + " frames)");
            var movers = placed.GetComponentsInChildren<RampartMover>();
            int loose = 0;
            foreach (var m in movers) if (!m.GetComponent<Rigidbody>().isKinematic) loose++;
            Check("P1 every mover woken kinematic (12 hatches, 3 boards, 3 reels, 7 baskets)", movers.Length == 25 && loose == 0,
                  movers.Length + " movers, " + loose + " not kinematic");
            var hatch = placed.GetComponentsInChildren<CounterHatch>()[6];
            // (The movers step in FixedUpdate: compare with the clock up to 0.06 s back.)
            float lift = (cabinet.InverseTransformPoint(hatch.transform.position).y - (T.HatchSill + T.HatchH * .5f)) / T.HatchH, liftOff = float.PositiveInfinity;
            for (double d = 0; d <= .06; d += .005) liftOff = Mathf.Min(liftOff, Mathf.Abs(lift - T.HatchLift(6, now - d)));
            Check("P2 hatch 7 where the clock puts it", liftOff < .05f, "lifted " + F(lift) + " (clock " + F(T.HatchLift(6, now)) + ")");
            var board = placed.GetComponentsInChildren<FlipBoard>()[0];
            float yaw = (Quaternion.Inverse(cabinet.rotation) * board.transform.rotation).eulerAngles.y, yawOff = float.PositiveInfinity;
            for (double d = 0; d <= .06; d += .005) yawOff = Mathf.Min(yawOff, Mathf.Abs(Mathf.DeltaAngle(yaw, T.FlipYaw(0, now - d))));
            Check("P3 board 1's turntable where the clock puts it", yawOff < 2f, "yaw " + F(yaw) + " (clock " + F(T.FlipYaw(0, now)) + ")");
            Check("P4 the belt gates' colliders on time", gateMismatch == 0, gateMismatch + " mismatches over " + steps + " frames");
            Check("P5 the loft wall's columns held only while clean", markMismatch == 0, markMismatch + " mismatches over " + steps + " frames");

            Log("");
            Log("== The stand-ins");
            Check("P10 line 1's gate 1 shuts at 3 s and throws whoever is in its south half back south, once",
                  gateSouth.Hits.Count == 1 && gateSouth.Hits[0].push.z < -1f && Math.Abs(gateSouth.Hits[0].at - 3.0) < .4, Hits(gateSouth));
            Check("P11 gate 6 shuts at 6 s and throws whoever is in its north half on north, once",
                  gateNorth.Hits.Count == 1 && gateNorth.Hits[0].push.z > 1f && Math.Abs(gateNorth.Hits[0].at - 6.0) < .4, Hits(gateNorth));
            Check("P12 hatch 1 knocks whoever is in its hole back into the yard as it drops, once a drop (1.3, 6.3, 11.3 s)",
                  inHatch.Hits.Count >= 2 && inHatch.Hits.TrueForAll(h => h.push.z < -1f && h.down > 0f) && Distinct(inHatch, t => T.HatchRound(0, t)), Hits(inHatch));
            int forward = 0, back = 0;
            foreach (var l in onBoard.Launches) { if (l.velocity.z > .5f) forward++; else if (l.velocity.z < -.5f) back++; }
            Check("P13 flip board 1 flings whoever is on it forward at its forward snaps and back at its back snaps",
                  forward >= 3 && back >= 2 && onBoard.Launches.Count == forward + back && onBoard.Launches.TrueForAll(l => l.velocity.y > 3f), Launches(onBoard));
            Check("P14 beside the turntable nothing is flung", besideBoard.Launches.Count == 0 && besideBoard.Hits.Count == 0, Launches(besideBoard));
            Check("P15 the fresh ink 6 m along (the cart's way back 3 s before the clock's 0, its way out at 1.5 s) makes whoever is on it slippery until it dries (11.5 s), then nothing",
                  onInk.Slips.Count > 80 && onInk.Slips[0] < .2 && Math.Abs(onInk.Slips[onInk.Slips.Count - 1] - 11.5) < .2 && MaxGap(onInk.Slips) < .3,
                  SlipSpan(onInk));
            Check("P15b 36 m along the ink line nothing until the cart passes (9 s), slippery from then on",
                  onInkLate.Slips.Count > 40 && Math.Abs(onInkLate.Slips[0] - 9.0) < .2 && onInkLate.Slips[onInkLate.Slips.Count - 1] > Watch - .3 && MaxGap(onInkLate.Slips) < .3,
                  SlipSpan(onInkLate));
            Check("P16 2.1 m off the ink line nobody slips", offInk.Slips.Count == 0, offInk.Slips.Count + " slips");
            Check("P17 the splash knocks whoever is on an inked column off the wall (12.9 s), once",
                  onInked.Hits.Count == 1 && onInked.Hits[0].drop && onInked.Hits[0].push.z < -1f && Math.Abs(onInked.Hits[0].at - T.SplashAt(0)) < .4, Hits(onInked));
            Check("P18 a column the splash leaves clean: nothing", onClean.Hits.Count == 0, Hits(onClean));
            // (A stand-in never lets go, so it is thrown again at the next top, 14.6 s, if the watch reaches it.)
            Check("P19 scroll 1's rod carries whoever hangs on it up and throws them onto the bench at the top (6.8 s), once a turn",
                  ridden > 0 && onRod.Launches.Count >= 1 && Math.Abs(onRod.Launches[0].at - 6.8) < .4 && onRod.Launches.TrueForAll(l => l.velocity.z > 1f && l.velocity.y > 1f)
                  && (onRod.Launches.Count == 1 || onRod.Launches[1].at - onRod.Launches[0].at > T.ReelCycle - .5),
                  "held " + ridden + " frames; " + Launches(onRod));
            Check("P20 the ledge's right basket takes its rider to the sill's west end: approved, no hit",
                  rightLedgeBasket.Trips >= 1 && rightLedgeBasket.Approved && !rightLedgeBasket.Rejected && rightLedge.Hits.Count == 0 && rightLedgeOff < .3f,
                  rightLedgeBasket.Trips + " trips, came within " + F(rightLedgeOff) + " m of " + rightLedgeBasket.Destination + "; " + Hits(rightLedge));
            Check("P21 a wrong ledge basket throws its rider out on arriving at its window (6.5 s after it set off) and tips: rejected, a hit out of it, its floor gone a while",
                  wrongLedgeBasket.Rejected && !wrongLedgeBasket.Approved && wrongLedge.Hits.Count >= 1 && wrongLedge.Hits.TrueForAll(h => h.drop && h.push.y < 0f) && floorGone > 0,
                  Hits(wrongLedge) + "; floor off " + floorGone + " frames");
            Check("P22 the sill's right basket takes its rider to the King's room's hatch: approved",
                  rightSillBasket.Approved && rightSill.Hits.Count == 0 && rightSillOff < .3f, "came within " + F(rightSillOff) + " m; " + Hits(rightSill));
            Check("P23 a basket nobody rides stays at its plank", idleBasket.Trips == 0 && !idleBasket.Moving, idleBasket.Trips + " trips");
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check("P8 errors logged in Play", errors.Count == 0, errors.Count.ToString());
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

        // The longest wait between two slips in a row (the cart's check comes every 0.1 s while the floor is wet).
        static double MaxGap(List<double> at)
        {
            double gap = 0;
            for (int i = 1; i < at.Count; i++) gap = Math.Max(gap, at[i] - at[i - 1]);
            return gap;
        }

        static string SlipSpan(StandIn s)
        {
            if (s.Slips.Count == 0) return "0 slips";
            return s.Slips.Count + " slips, from " + F(s.Slips[0]) + " to " + F(s.Slips[s.Slips.Count - 1]) + " s, longest gap " + F(MaxGap(s.Slips)) + " s";
        }

        static string Launches(StandIn s)
        {
            var parts = new List<string>();
            foreach (var l in s.Launches) parts.Add("clock " + F(l.at) + " s " + l.velocity.ToString("0.0"));
            return s.Launches.Count + " throws" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "");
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
