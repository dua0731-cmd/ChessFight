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
using B = ChessFight.PawnRush.RoyalKitchenBuilder;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush.Editor
{
    // Checks for the royal kitchen's grey box (왕궁 주방, R1069), in Edit mode only: the prefab built by RoyalKitchenBuilder
    // in a scratch scene, the section checks (SectionValidator), what is there, which faces can be held (a ray at each face
    // the design climbs and at walls that must not be), where the riser pipe's top-out lands (RagdollPawn.TryStartTopOut's
    // probe), floors that come and go with the clock, the clock's functions at their marked times (and the pulls on a
    // rider), and pictures with every device where the shared clock has it (IRampartPreview, IKitchenPicture). Nobody runs
    // the course here: whether a pawn keeps its feet in a turning drum, catches the pump's ring or rides a board is for a
    // person. Every position is in the kitchen's frame (the section's is 10 m higher).
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalKitchenValidation.RunBatch -logFile <file>
    //         (Tools/Run-RoyalKitchen.ps1 does it on a copy of the project)
    // Results: Logs/RoyalKitchenValidation/kitchen.txt and *.png.
    public static class RoyalKitchenValidation
    {
        const string Folder = "Logs/RoyalKitchenValidation", Report = "kitchen.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Mid_2-5_RoyalKitchen.prefab";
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
            if (value.Length > 0) Debug.Log("[RoyalKitchen] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name + ": " + detail);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Kitchen (Edit)", false, 213)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1069 royal kitchen checks (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "). Edit mode, not a play test: no pawn runs it.\n");
            failures.Clear();
            try { Run(); }
            catch (Exception e) { Check("E0 run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
            Log(failures.Count == 0 ? "ALL PASS" : failures.Count + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
        }

        static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (prefab == null) { Check("E0 prefab", false, "none at " + SectionPrefab); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var kitchen = go.GetComponent<RoyalKitchenSection>();
            var section = go.GetComponent<PawnRushSection>();
            if (kitchen == null || section == null) { Check("E0 prefab", false, "no RoyalKitchenSection or PawnRushSection"); return; }
            B.Build(kitchen);
            var content = go.transform.Find(RoyalKitchenSection.ContentName);
            frame = content.Find(B.KitchenName);
            Physics.SyncTransforms();

            Log("");
            Log("== The section checks (SectionValidator)");
            var notes = new List<string>();
            var errors = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("      " + n);
            foreach (var e in errors) Log("      error: " + e);
            Check("E1 section checks", errors.Count == 0, errors.Count + " errors");
            Check("E1 entry and exit", section.EntryLocal.position == Vector3.zero &&
                  (section.ExitLocal.position - new Vector3(B.ExitX, B.ServeY - B.GalleryY, B.ExitZ)).magnitude < .01f,
                  Vs(section.EntryLocal.position) + " -> " + Vs(section.ExitLocal.position));
            Check("E1 the kitchen's floor 10 m under the entry", Mathf.Abs(frame.localPosition.y + B.GalleryY) < .01f, "kitchen at " + Vs(frame.localPosition));

            Log("");
            Log("== What is there");
            void Count<TC>(string what, int expected) where TC : Component
            {
                int n = content.GetComponentsInChildren<TC>(true).Length;
                Check("E2 " + what, n == expected, n + " (expected " + expected + ")");
            }
            Count<PlateRacks>("plate racks", 1);
            Count<KitchenDrum>("pot drums", T.Drums);
            Count<CradleRoller>("cradle rollers (two a drum, R1097 12-17)", 2 * T.Drums);
            Count<DrumBrush>("brushes (one a gap)", T.Drums - 1);
            Count<PumpHandle>("pump handle", 1);
            Count<ChopperKnife>("choppers' knives", T.ChopX0.Length);
            Count<CarryBoard>("carried boards", T.BoardZ.Length);
            Count<FlipPan>("pans", T.PanZ.Length);
            Count<LooseRoasts>("loose roasts", 1);
            Count<CourseCheckpoint>("checkpoints", 10);
            Count<ProgressPath>("progress path", 1);
            var racks = content.GetComponentInChildren<PlateRacks>();
            var roasts = content.GetComponentInChildren<LooseRoasts>();
            Check("E3 the devices' parts", racks.Count == 6 && roasts.Gaps == 5, racks.Count + " handfuls, " + roasts.Gaps + " spit racks");
            var kills = new List<string>();
            float smoke = -1f, pit = -1f;
            foreach (var k in content.GetComponentsInChildren<KillVolume>(true))
            {
                kills.Add(k.name);
                if (k.name.Contains("smoke")) smoke = k.RespawnDelay;
                if (k.name.Contains("ash pit")) pit = k.RespawnDelay;
            }
            // R1097 12-17: and one box in front of each spit rack (2 s since 12-20) for whoever a loose roast throws off to the left.
            Check("E4 the floors that end a run (deep, pit, 2 pots, burners, 2 cooks' floor, smoke, 5 in front of the spit racks): the smoke 2 s (12-20 user '2초로 바꿔'; plan A 4 s, then 5 s, then 3 s), the pit 1.5 s",
                  kills.Count == 8 + T.RoastGapX0.Length && Mathf.Abs(smoke - T.SmokeDelay) < .01f && Mathf.Abs(T.SmokeDelay - 2f) < .01f && Mathf.Abs(pit - 1.5f) < .01f, kills.Count + " - smoke " + F(smoke) + " s, pit " + F(pit) + " s");
            // R1097 12-17: whoever a loose roast throws off to the left (hips 0.9 m over its top, T.RoastThrow, gravity, no drag
            // - a hand model, a ragdoll slows) clears the front roast (from the back lane) and is inside the box in front of
            // its rack before falling 8 m under the roast's top (the 8 m rule would bring him back at once).
            Physics.SyncTransforms();
            var caught = new List<string>();
            foreach (var k in content.GetComponentsInChildren<KillVolume>(true))
                if (k.name.StartsWith("RK in front of spit rack", StringComparison.Ordinal)) caught.Add(k.name);
            int throwsOk = 0;
            string throwWhy = "";
            for (int g = 0; g < T.RoastGapX0.Length; g++)
            {
                var box = Array.Find(content.GetComponentsInChildren<KillVolume>(true), k => k.name.StartsWith("RK in front of spit rack " + (g + 1) + " ", StringComparison.Ordinal));
                for (int lane = 0; lane < 2; lane++)
                {
                    Vector3 p = new Vector3(T.RoastX(g), T.RoastTop + .9f, T.RoastLaneZ[lane]), v = new Vector3(0f, T.RoastThrow[lane].x, -T.RoastThrow[lane].y);
                    string why = "never reached its box";
                    for (float t = 0f; t < 3f; t += .01f)
                    {
                        v += Physics.gravity * .01f;
                        p += v * .01f;
                        float feet = p.y - .9f;
                        if (lane == 1 && p.z > T.RoastLaneZ[0] - T.RoastD * .5f && p.z < T.RoastLaneZ[0] + T.RoastD * .5f && feet < T.RoastTop) { why = "lands on the front roast"; break; }
                        if (feet < T.RoastTop - 8f) { why = "fell 8 m first"; break; }
                        if (box != null && box.Bounds.Contains(roasts.transform.TransformPoint(p))) { why = null; break; }
                    }
                    if (why == null) throwsOk++;
                    else throwWhy += " rack " + (g + 1) + (lane == 0 ? " front" : " back") + ": " + why + ";";
                }
            }
            Check("E7 a loose roast's rider thrown off to the left clears the front roast and is caught in front of its rack (2 s) before the 8 m rule",
                  caught.Count == T.RoastGapX0.Length && throwsOk == 2 * T.RoastGapX0.Length, caught.Count + " boxes, " + throwsOk + " of 10 throws caught" + throwWhy);
            var ring = content.GetComponentInChildren<PumpHandle>().GetComponentsInChildren<GrabOnlySurface>(true);
            Check("E5 the pump's ring is held with the grab button only (GrabOnlySurface)", ring.Length == 1, ring.Length + " grab-only colliders on the handle");
            Check("E6 the dresser's drops under the 4.1 m that knocks a pawn down", TierDrops(out string drops), drops);

            Log("");
            Log("== Faces: held or not (a ray at each, every device where the clock has it)");
            Pose(1.0);   // the pump handle low, the boards on the table
            Face("H1 the riser pipe from the lane", V(-33.3f, 2f, 59.4f), Vector3.forward, true);
            Face("N1 the worktable's front from the lane", V(-30f, 2.6f, 59.4f), Vector3.forward, false);
            Face("N2 the scullery's tiled screen", V(-30f, 2f, 22f), Vector3.right, false);
            Face("N3 the stone sink", V(-32f, 2f, 22f), Vector3.left, false);
            Face("N4 the dresser's tier 1 from tier 2", V(-31f, B.TierY[1] + 1f, 13.5f), Vector3.back, false);
            Face("N5 a drum's inside", V(-31f, 1.5f, 26.5f), Vector3.right, false);
            Face("N6 the spice shelf from the board lane", V(-10f, B.TableY + 1.1f, 63f), Vector3.back, false);
            Face("N7 the leek bowls from the board lane", V(-13f, B.TableY + .8f, 63f), Vector3.forward, false);
            Face("N8 the range's front from the ash pit", V(31f, -2.5f, 70f), Vector3.right, false);
            Face("N9 the burners' guard from the front strip", V(36f, B.HobY + .5f, 62f), Vector3.right, false);
            Face("N10 a stock pot from over the hob", V(39.4f, B.HobY + 2.5f, T.Pots[0].y), Vector3.right, false);
            Face("N11 the chimney breast from a mantel piece", V(23f, B.MantleY + 1f, 101f), Vector3.forward, false);
            Face("N12 a roast's side", V(25.5f, B.MantleY - .2f, 98f), Vector3.forward, false);
            Face("N13 the pot stair's second step from the mantel's west end", V(-10f, B.MantleY + .8f, 102f), Vector3.left, false);
            Face("N14 the worktable's south rail by the boards", V(24f, B.TableY + .6f, 62f), Vector3.back, false);

            Log("");
            Log("== Top-outs (where the climb over the face's top lands)");
            TopOut("T1 the riser pipe onto the worktable", V(-33.3f, B.TableY - .3f, 59.9f), Vector3.forward, B.TableY, .2f);

            Log("");
            Log("== Floors (a ray down; some come and go)");
            Pose(1.0);   // row 1: gap 1 open, gap 2 shut
            Under("F1 row 1's gap 1 open: tier 1 under it", V(T.GapX[0], 15f, T.RackZ[0] - .6f), B.TierY[0]);
            Under("F2 row 1's gap 2 shut: the plates", V(T.GapX[1], 15f, T.RackZ[0] - .6f), B.TierY[0] + T.RackH);
            // R1076: the racks over a pawn's jump and dive (1.75 m tall, jumps 0.87 m): through the gaps only.
            Under("F2b row 2's plates that stay, two rows high", V(B.LaneX0 + .5f, 12f, T.RackZ[1] - .6f), B.TierY[1] + T.RackH);
            Check("F2c a rack stands over a pawn's jump (1.75 m + 0.87 m)", T.RackH > 1.75f + .87f + .1f, F(T.RackH) + " m");
            // R1077: a dive out of a gap's top, falling gently forward, stops at the next row (its rack or the cubby front over it).
            for (int row = 0; row < 2; row++)
            {
                Vector3 from = frame.TransformPoint(V(T.GapX[0], B.TierY[row] + T.RackH - .15f, T.RackZ[row])), dir = frame.TransformDirection(new Vector3(0f, -.25f, 1f).normalized);
                bool hit = Physics.Raycast(from, dir, out var stop, 30f, ~0, QueryTriggerInteraction.Ignore);
                float z = hit ? frame.InverseTransformPoint(stop.point).z : float.NaN;
                Check("F2d a dive out of row " + (row + 1) + "'s gap stops at row " + (row + 2), hit && z <= T.RackZ[row + 1] + .05f,
                      hit ? stop.collider.name + " at z " + F(z) : "nothing");
            }
            Under("F3 a drum's inside bottom", V(T.DrumX, 2f, 26.5f), T.DrumFloor);
            Under("F4 the board lane on the worktable", V(-13f, 6f, 63f), B.TableY);
            Under("F5 board 1 on the table", V(T.BoardX, 6f, T.BoardZ[0]), B.TableY + T.BoardThick);
            Pose(2.0);
            Under("F6 the front strip", V(36f, 9f, 62f), B.HobY);
            Under("F7 a pan's bottom", V(T.PanX, 9f, T.PanZ[0]), B.HobY + .1f);
            Under("F8 the ash pit", V(31f, 0f, 70f), B.PitY);
            Under("F9 a roast's back", V(T.RoastX(0), 13f, T.RoastLaneZ[0]), T.RoastTop);
            Under("F10 a mantel piece", V(23f, 13f, 102f), B.MantleY);
            Under("F11 the pot stair's top step", V(-21.4f, 18f, 102f), B.ServeY);
            Under("F12 the serving gallery", V(B.ExitX, 18f, 106f), B.ServeY);
            Under("F13 the servants' gallery", V(-20f, 12f, 4f), B.GalleryY);

            Log("");
            Log("== Moves (the clock's functions at their marked times)");
            Check("M1 row 1's gap 1: open at 1 s, the wet plates held at 2.7 s, coming down at 3.1 s, shut at 3.5 s",
                  T.RackGap(0, 0, 1.0) == 1 && T.RackGap(0, 0, 2.7) == 2 && T.RackGap(0, 0, 3.1) == 3 && T.RackGap(0, 0, 3.5) == 0,
                  T.RackGap(0, 0, 1.0) + " / " + T.RackGap(0, 0, 2.7) + " / " + T.RackGap(0, 0, 3.1) + " / " + T.RackGap(0, 0, 3.5));
            Check("M2 the drums: east at 1 s, the crank warning at 6 s, stopped at 6.6 s, west at 8 s",
                  T.DrumSpin(1.0) == 1f && T.DrumWarn(6.0) && T.DrumSpin(6.6) == 0f && T.DrumSpin(8.0) == -1f,
                  F(T.DrumSpin(1.0)) + " / " + T.DrumWarn(6.0) + " / " + F(T.DrumSpin(6.6)) + " / " + F(T.DrumSpin(8.0)));
            int b1 = T.Brush(1, .4, out float d1, out _), b1Parked = T.Brush(1, 3.0, out _, out float away);
            Check("M3 brush 2 (first in the order): swung its reach south at 0.4 s, parked away at 3 s", b1 == 2 && Mathf.Abs(d1 - T.BrushReach) < .01f && b1Parked == 0 && Mathf.Abs(away - T.BrushAway) < .01f,
                  "state " + b1 + " depth " + F(d1) + " / state " + b1Parked + " aside " + F(away));
            Vector3 low = T.HandleEnd(T.PumpCycle - .1), high = T.HandleEnd(T.PumpLift + .1);
            Check("M4 the pump: the ring 2.1 m over the lane when low, short of the worktable's front at the top",
                  Mathf.Abs(low.y - 2.1f) < .1f && high.z < B.TableZ0 - .5f && Mathf.Abs(high.y - T.PumpPivot.y) < .01f, "low " + Vs(low) + ", top " + Vs(high));
            Pull(t => T.HandleEnd(t), 0.0, T.PumpLift, out float side, out float down, out float up);   // ridden only on the way up
            Check("M5 the pump's pull on a rider's hands (R1069: up in 2 s)", Mathf.Max(side, up) < 1.2f * 9.81f,
                  "sideways at most " + F(side / 9.81f) + " g, up " + F(up / 9.81f) + " g, down " + F(down / 9.81f) + " g");
            Vector3 thrown = Thrown(out float flight);
            Check("M6 the pump's throw lands on the board lane (a rider's feet 1.7 m under the ring)",
                  thrown.z > B.TableZ0 + .3f && thrown.z < B.BowlZ0 - .2f, "lands at z " + F(thrown.z) + " after " + F(flight) + " s");
            T.Knife(0, .1, out float x0, out _);
            T.Knife(0, .55, out float x1, out _);
            Check("M7 knife 1: a stroke at 0.05 s, up at 0.3 s, the pause at 2.5 s; the strokes march west",
                  T.Knife(0, .05, out _, out _) == 1 && T.Knife(0, .3, out _, out _) == 2 && T.Knife(0, 2.5, out _, out _) == 0 && Mathf.Abs(x0 + 20f) < .01f && x1 < x0 - .5f,
                  "x " + F(x0) + " then " + F(x1));
            int p0 = T.Board(0, 1.0, out _, out _), p3 = T.Board(0, 6.5, out Vector3 over, out _), p5 = T.Board(0, 8.5, out _, out float tip);
            Check("M8 board 1: on the table at 1 s, over the strip at 6.5 s (1.3 m up), tipping at 8.5 s",
                  p0 == 0 && p3 == 3 && Mathf.Abs(over.y - (B.HobY + 1.3f)) < .01f && p5 == 5 && tip > 5f, p0 + " / " + p3 + " at " + Vs(over) + " / " + p5 + " tilt " + F(tip));
            float carried = T.BoardSpans[0] + T.BoardSpans[1] + T.BoardSpans[2] + T.BoardSpans[3];
            Pull(t => { T.Board(0, t, out Vector3 a, out _); return a; }, T.BoardSpans[0], carried, out side, out down, out up);
            Check("M9 the board's pull on its riders while carried (R1069: 1 m in 1 s, carried in 3.2 s; riders lift off at 1 g down)",
                  side < 1f * 9.81f && down < 9.81f, "sideways at most " + F(side / 9.81f) + " g, down " + F(down / 9.81f) + " g, up " + F(up / 9.81f) + " g");
            Check("M10 the boards clear the strip's rail and guard all round", BoardsClear(out string clash), clash);
            Check("M11 the pans: pan 1 warns at 0.2 s and tosses at 0.8 s, still at 2 s; pan 3 next (1.8 s)",
                  T.Pan(0, .2, out _) == 1 && T.Pan(0, .8, out _) == 2 && T.Pan(0, 2.0, out _) == 0 && T.Pan(2, 1.8, out _) == 1,
                  T.Pan(0, .2, out _) + " / " + T.Pan(0, .8, out _) + " / " + T.Pan(0, 2.0, out _) + " / " + T.Pan(2, 1.8, out _));
            int[] front = new int[roasts.Gaps];
            for (int seed = 1; seed <= 400; seed++)
            {
                roasts.Draw(seed);
                for (int g = 0; g < roasts.Gaps; g++) if (roasts.LooseLane(g) == 0) front[g]++;
            }
            bool even = true;
            foreach (int k in front) even &= k > 160 && k < 240;
            Check("M12 the loose roasts over 400 seeds: each rack about half front", even, string.Join(", ", front) + " of 400 front");
            roasts.Draw(1);
            string seed1 = "";
            for (int g = 0; g < roasts.Gaps; g++) seed1 += (g > 0 ? ", " : "") + (roasts.LooseLane(g) == 0 ? "front" : "back");
            Log("      seed 1's loose roasts (east to west): " + seed1);

            Pictures(roasts);
            Object.DestroyImmediate(go);
        }

        // Each tier lower than the last by less than 4.1 m, and the last onto the lane's floor.
        static bool TierDrops(out string detail)
        {
            bool ok = true;
            detail = "";
            for (int r = 0; r + 1 < B.TierY.Length; r++)
            {
                float d = B.TierY[r] - B.TierY[r + 1];
                ok &= d < 4.1f;
                detail += (r > 0 ? ", " : "") + F(d) + " m";
            }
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

        // Where a rider thrown from the pump's top comes down on the worktable: feet 1.7 m under the ring, the throw
        // (ThrowNorth, ThrowUp) on top of the handle's own speed there (none: it eases to a stop).
        static Vector3 Thrown(out float flight)
        {
            Vector3 feet = T.HandleEnd(T.PumpLift + .05) + new Vector3(0f, -1.7f, 0f);
            float g = -Physics.gravity.y, vy = T.ThrowUp, dy = feet.y - B.TableY;
            flight = (vy + Mathf.Sqrt(vy * vy + 2f * g * dy)) / g;
            return new Vector3(feet.x, B.TableY, feet.z + T.ThrowNorth * flight);
        }

        // Whenever a board's footprint is over the strip's rail (x 34 .. 34.3) or the burners' guard (38 .. 38.3) along the
        // strip, its bottom is over their top.
        static bool BoardsClear(out string detail)
        {
            float top = B.HobY + B.Guard, worst = float.PositiveInfinity;
            for (int b = 0; b < T.BoardZ.Length; b++)
                for (double t = 0; t < T.BoardCycle; t += .01)
                {
                    T.Board(b, t, out Vector3 at, out _);
                    float x0 = at.x - T.BoardW * .5f, x1 = at.x + T.BoardW * .5f;
                    bool overRail = x1 > B.PitX1 && x0 < B.RailX1, overGuard = x1 > B.StripX1 && x0 < B.StripX1 + .3f;
                    if ((overRail || overGuard) && at.z < B.WoodZ0) worst = Mathf.Min(worst, at.y - top);
                }
            detail = "the lowest a board goes over them: " + F(worst) + " m clear";
            return worst > .05f;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Every device (and its pictures) where the clock has it at `time`.
        static void Pose(double time)
        {
            foreach (var p in frame.GetComponentsInChildren<IRampartPreview>(true)) p.Preview(time);
            foreach (var p in frame.GetComponentsInChildren<IKitchenPicture>(true)) p.PosePicture(time);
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

        static void Pictures(LooseRoasts roasts)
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
            camera.nearClipPlane = .1f; camera.farClipPlane = 800f;
            Log("");
            Log("== Pictures (each at a clock time: where the shared clock puts every device)");
            Shot("rk_01_overview", 6.5, V(96f, 74f, -42f), V(6f, 3f, 58f), 52f);
            Shot("rk_02_gallery_to_the_dresser", 1.0, V(-8f, 13.2f, 3f), V(-31f, 8f, 14f), 62f);
            Shot("rk_03_plate_racks_wet_plates", 2.7, V(-24.5f, 15.5f, 7.5f), V(-31f, 6f, 16f), 64f);
            Shot("rk_04_drum_tunnel", .6, V(-31f, 1.9f, 20.5f), V(-31f, 1.4f, 40f), 72f);
            Shot("rk_05_drums_crank_warning", 6.1, V(-17f, 10f, 30f), V(-31f, 2f, 42f), 60f);
            Shot("rk_06_pump_low", T.PumpCycle - .3, V(-26.6f, 9.8f, 50.5f), V(-31f, 2.6f, 58f), 64f);
            Shot("rk_07_pump_top", T.PumpLift + .2, V(-26.6f, 9.8f, 50.5f), V(-31f, 4.5f, 59f), 64f);
            Shot("rk_08_worktable_choppers", .5, V(-33f, 7.4f, 63f), V(8f, 4.4f, 63.1f), 60f);
            Shot("rk_09_board_over_the_pit", 6.5, V(19f, 13.5f, 50f), V(33f, 7f, 65f), 60f);
            Shot("rk_10_range_pans", .3, V(36f, 11.8f, 69f), V(36f, 7.4f, 85f), 66f);
            // The mantel as if the first racks had been tried: rack 1's loose roast swinging just now, its good one crossed;
            // rack 2's loose one swung a while ago (pale side up).
            roasts.PretendForPicture(0, true, true, .2f, 10.0);
            roasts.PretendForPicture(1, true, false, 2f, 10.0);
            Shot("rk_11_mantel_roasts", 10.0, V(37f, 15.5f, 102f), V(10f, 11.5f, 102f), 60f);
            Shot("rk_12_mantel_from_above", 10.0, V(12f, 26f, 90f), V(10f, 11f, 102f), 56f);
            Shot("rk_13_pot_stair_serving", 10.0, V(-3f, 16.5f, 97.5f), V(-28f, 15f, 106f), 62f);
            Shot("rk_14_room_from_the_serving_gallery", 6.5, V(-31f, 23f, 110f), V(5f, 3f, 52f), 72f);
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

    // The kitchen in Play Mode for 12 s, offline (the obstacle clock is the scene's time): every mover woken kinematic and
    // where the clock puts it, the plate handfuls' colliders switched on time, the drums saying their inside runs as the
    // clock has it, and stand-ins (StandIn: a body that can be driven, hit and thrown) where each device should or should not
    // reach them - in a rack's gap, in a drum before a brush and at a drum's south mouth, hanging on the pump's ring, under a
    // knife's stroke and between two knives, on a board, in a pan and between pans, on a loose roast's middle, on a good
    // roast's west end and on another good roast's middle. Still nobody runs it.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalKitchenPlayCheck.RunPlayBatch -logFile <file>
    // Results: Logs/RoyalKitchenValidation/play.txt.
    [InitializeOnLoad]
    public static class RoyalKitchenPlayCheck
    {
        const string ActiveKey = "ChessFight.R1069.Kitchen.Play", ExitKey = "ChessFight.R1069.Kitchen.Exit", BadKey = "ChessFight.R1069.Kitchen.Bad";
        const string Folder = "Logs/RoyalKitchenValidation", Report = "play.txt";
        const double Watch = 12.0, Limit = 300.0;

        static readonly List<string> errors = new List<string>();
        static readonly List<string> failures = new List<string>();
        static GameObject placed;
        static Transform kitchen;
        static double began, placedAt, roastAt;
        static int steps, handfulMismatch, beltMismatch, gripped;
        static double firstSwing = -1, meatOff = -1;
        static StandIn gap, rolledOver, brushed, mouth, pumpRider, chopped, wedged, betweenKnives, boardRider, inPan, betweenPans, onLoose, onGoodEnd, onGoodMiddle, onLooseOff, onLooseEnd;
        // R1097 12-17 (plan A): rack 4's loose roast 1.6 m east of its middle (out of the old middle 2 m, in the new 4 m) and
        // rack 5's loose roast 0.3 m in from its west end (the safe 0.5 m end).
        static int looseGap = 0, goodGap = 1, middleGap = 2, offGap = 3, endGap = 4;
        // R1073: knife 2's wedged stand-in - frames on the knife, of them frames DeviceHold owned it, its height before and highest.
        static int wedgedFrames, heldFrames;
        static float wedgedFrom, wedgedTop, offMin = 99f, offMax = -99f;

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
            var go = new GameObject("R1069 stand-in " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            var s = go.AddComponent<StandIn>();
            s.feet = height * .5f;
            return s;
        }

        static RoyalKitchenPlayCheck()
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
            if (value.Length > 0) Debug.Log("[RoyalKitchen] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Kitchen (Play)", false, 214)]
        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1069 royal kitchen in Play (" +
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
                placed = null; kitchen = null;
                steps = handfulMismatch = beltMismatch = gripped = 0;
                wedgedFrames = heldFrames = 0; wedgedFrom = 0f; wedgedTop = float.MinValue; offMin = 99f; offMax = -99f;
                firstSwing = meatOff = -1;
                gap = rolledOver = brushed = mouth = pumpRider = chopped = wedged = betweenKnives = boardRider = inPan = betweenPans = onLoose = onGoodEnd = onGoodMiddle = onLooseOff = onLooseEnd = null;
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
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalKitchenValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    kitchen = placed.transform.Find(RoyalKitchenSection.ContentName + "/" + B.KitchenName);
                    var at = kitchen;
                    // Row 1's first gap (comes down at 3 s and 9 s of each 6 s): standing in it on tier 1.
                    gap = Place("in row 1's first gap", at, V(T.GapX[0], B.TierY[0] + .8f, T.RackZ[0] - T.Plate * .5f));
                    // R1079: on tier 2 right under row 1's first gap, in the dry handful's roll.
                    rolledOver = Place("on tier 2 under row 1's first gap", at, V(T.GapX[0], B.TierY[1] + .8f, T.RackZ[0] + 1.2f));
                    // In drum 2's north mouth, 1.2 m south of gap 2: brush 2 scrubs across it at 0 s and 9.6 s.
                    brushed = Place("in drum 2 before brush 2", at, V(T.DrumX, T.DrumFloor + .6f, T.GapZ(1) - 1.2f), 1.2f);
                    // At drum 1's south mouth: brush 1 reaches 1.6 m south of gap 1, far short of it.
                    mouth = Place("at drum 1's south mouth", at, V(T.DrumX, T.DrumFloor + .6f, T.DrumZ0 + .3f), 1.2f);
                    // Hanging on the pump's ring (a body on a joint, as a pawn's hand is): thrown at 2, 6.4 and 10.8 s.
                    var pump = placed.GetComponentInChildren<PumpHandle>();
                    var ring = pump.transform.Find("RK pump ring (held)");
                    pumpRider = Place("hanging on the pump's ring", at, kitchen.InverseTransformPoint(ring.position) + V(0f, -1f, 0f), 1.2f);
                    var body = pumpRider.gameObject.AddComponent<Rigidbody>();
                    body.mass = 60f;
                    var joint = pumpRider.gameObject.AddComponent<FixedJoint>();
                    joint.connectedBody = pump.Body;
                    // R1073: grazed by knife 1's second stroke (x -20.6; 0.3 m east of the blade, off the 0.25 m that wedges), and
                    // right under knife 2's second stroke (x -8.6, a body on a joint can be wedged: a pawn's hips), and between
                    // knives 1 and 2.
                    chopped = Place("grazed by knife 1's second stroke", at, V(T.ChopX0[0] - T.ChopStep + .3f, B.TableY + .8f, B.LaneZ));
                    // 1 m tall (a pawn low on the board), under the blade's 1.1 m as it moves on between strokes.
                    wedged = Place("right under knife 2's second stroke", at, V(T.ChopX0[1] - T.ChopStep, B.TableY + .5f, B.LaneZ), 1f);
                    var wedgedBody = wedged.gameObject.AddComponent<Rigidbody>();
                    wedgedBody.mass = 60f;
                    wedgedBody.constraints = RigidbodyConstraints.FreezeRotation;
                    wedgedFrom = wedged.transform.position.y;
                    betweenKnives = Place("between knives 1 and 2", at, V(-14f, B.TableY + .8f, B.LaneZ));
                    // On board 1 (tipped into its pot at 8 s).
                    var board = placed.GetComponentsInChildren<CarryBoard>()[0];
                    boardRider = Place("riding board 1", board.transform, V(0f, T.BoardThick + .8f, 0f));
                    // In pan 1, 1 m east of its middle (tossed at 0.5, 5.3 and 10.1 s), and on the strip between pans 1 and 2.
                    inPan = Place("in pan 1", at, V(T.PanX + 1f, B.HobY + .1f + .8f, T.PanZ[0]));
                    betweenPans = Place("between pans 1 and 2", at, V(T.PanX, B.HobY + .8f, (T.PanZ[0] + T.PanZ[1]) * .5f));
                    return;
                }
                if (onLoose == null)
                {
                    // After the section's Start (the seed's loose roasts): on rack 1's loose roast's middle, on rack 2's good
                    // roast's west end, on rack 3's good roast's middle.
                    var roasts = placed.GetComponentInChildren<LooseRoasts>();
                    float top = T.RoastTop + .8f;
                    int bad = roasts.LooseLane(looseGap), good1 = 1 - roasts.LooseLane(goodGap), good2 = 1 - roasts.LooseLane(middleGap);
                    onLoose = Place("on rack 1's loose roast's middle", kitchen, V(T.RoastX(looseGap), top, T.RoastLaneZ[bad]));
                    onGoodEnd = Place("on rack 2's good roast's west end", kitchen, V(T.RoastX(goodGap) - T.RoastL * .5f + .75f, top, T.RoastLaneZ[good1]));
                    onGoodMiddle = Place("on rack 3's good roast's middle", kitchen, V(T.RoastX(middleGap), top, T.RoastLaneZ[good2]));
                    onLooseOff = Place("on rack 4's loose roast 1.6 m east of its middle", kitchen, V(T.RoastX(offGap) + 1.6f, top, T.RoastLaneZ[roasts.LooseLane(offGap)]));
                    onLooseEnd = Place("on rack 5's loose roast 0.3 m in from its west end", kitchen, V(T.RoastX(endGap) - T.RoastL * .5f + .3f, top, T.RoastLaneZ[roasts.LooseLane(endGap)]));
                    roastAt = Time.timeAsDouble;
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

        // Each frame: the handfuls' colliders and the drums' belt against the clock (one step's grace); the pump's grip; the
        // loose roast's first swing.
        static void Sample()
        {
            steps++;
            double now = ObstacleClock.Now, before = now - .05;
            var racks = placed.GetComponentInChildren<PlateRacks>();
            var handfuls = new List<Collider>();
            foreach (var c in racks.GetComponentsInChildren<Collider>(true)) if (c.name.Contains("handful") && !c.name.Contains("plates")) handfuls.Add(c);
            for (int k = 0; k < handfuls.Count && k < racks.Count; k++)
            {
                bool there = racks.State(k, now) == 0, thereBefore = racks.State(k, before) == 0;
                if (handfuls[k].enabled != there && handfuls[k].enabled != thereBefore) handfulMismatch++;
            }
            foreach (var drum in placed.GetComponentsInChildren<KitchenDrum>())
            {
                Vector3 bottom = drum.transform.TransformPoint(new Vector3(0f, -T.DrumD * .5f + .02f, 0f));
                float v = drum.transform.InverseTransformDirection(drum.PointVelocity(bottom)).x;
                float want = T.DrumSpin(now) * T.RollV, wantBefore = T.DrumSpin(before) * T.RollV;
                if (Mathf.Abs(v - want) > .05f && Mathf.Abs(v - wantBefore) > .05f) beltMismatch++;
            }
            var pump = placed.GetComponentInChildren<PumpHandle>();
            if (pump.Riders > 0) gripped++;
            var knife2 = Knife(1);
            if (knife2.Holding)
            {
                wedgedFrames++;
                wedgedTop = Mathf.Max(wedgedTop, wedged.transform.position.y);
                // Physics positions (the knife's transform is interpolated, the stand-in's is not).
                float off = wedged.GetComponent<Rigidbody>().position.y - knife2.GetComponent<Rigidbody>().position.y;
                offMin = Mathf.Min(offMin, off); offMax = Mathf.Max(offMax, off);
                if (DeviceHold.Holds(wedged.transform.position)) heldFrames++;
            }
            var roasts = placed.GetComponentInChildren<LooseRoasts>();
            int bad = roasts.LooseLane(looseGap);
            if (firstSwing < 0 && roasts.Swung(looseGap, bad)) firstSwing = Time.timeAsDouble - roastAt;
            if (meatOff < 0 && firstSwing >= 0)
            {
                var meat = roasts.transform.Find("RK roast " + (looseGap + 1) + (bad == 0 ? " front" : " back") + "/RK roast").GetComponent<Collider>();
                if (!meat.enabled) meatOff = Time.timeAsDouble - roastAt;
            }
        }

        static void Judge()
        {
            double now = ObstacleClock.Now;
            Log("");
            Log("== After " + F(Time.timeAsDouble - placedAt) + " s in Play (clock " + F(now) + " s, " + steps + " frames)");
            var movers = placed.GetComponentsInChildren<RampartMover>();
            int loose = 0;
            foreach (var m in movers) if (!m.GetComponent<Rigidbody>().isKinematic) loose++;
            Check("P1 every mover woken kinematic (4 brushes, the pump, 4 knives, 2 boards, 3 pans)", movers.Length == 14 && loose == 0,
                  movers.Length + " movers, " + loose + " not kinematic");
            var pump = placed.GetComponentInChildren<PumpHandle>();
            float angle = Vector3.SignedAngle(kitchen.forward, pump.transform.forward, kitchen.right), wantAngle = T.PumpAngle(now);
            Check("P2 the pump handle where the clock puts it", Mathf.Abs(-angle - wantAngle) < 4f, "pitch " + F(-angle) + " (clock " + F(wantAngle) + ")");
            var board = placed.GetComponentsInChildren<CarryBoard>()[0];
            Vector3 bp = kitchen.InverseTransformPoint(board.transform.position), bwant = board.At(now);
            Check("P3 board 1 where the clock puts it", (bp - bwant).magnitude < .3f, bp.ToString("0.00") + " (clock " + bwant.ToString("0.00") + ")");
            Check("P4 the plate handfuls on time", handfulMismatch == 0, handfulMismatch + " mismatches over " + steps + " frames");
            Check("P5 the drums' inside runs as the clock has it (1.5 m/s east, stopped, west)", beltMismatch == 0, beltMismatch + " mismatches over " + steps * T.Drums + " samples");

            Log("");
            Log("== The stand-ins");
            Check("P10 the wet plates push whoever is in row 1's first gap back south, once each time they come down (3 s, 9 s)",
                  gap.Hits.Count >= 1 && gap.Hits.Count <= 2 && gap.Hits.TrueForAll(h => h.down == 0f && h.push.z < 0f) && Distinct(gap, t => T.RackHalf(0, t)), Hits(gap));
            var racks = placed.GetComponentInChildren<PlateRacks>();
            Check("P24 row 1's dry handful falls and rolls over whoever is on tier 2 under its gap (R1079): knocked down north, once a trip, 0.3 - 0.9 s after it opens",
                  rolledOver.Hits.Count >= 2 && rolledOver.Hits.TrueForAll(h => h.down > 0f && h.push.z > 0f && T.Mod(h.at, T.RackCycle) > .3 && T.Mod(h.at, T.RackCycle) < .95)
                  && Distinct(rolledOver, t => T.RackHalf(0, t)), Hits(rolledOver) + "; " + racks.Rolls + " roll hits in all");
            bool chain = true;
            for (double t = 0; t < 12; t += .05)
                for (int row = 1; row < 3; row++)
                    for (int g = 0; g < 2; g++)
                        if ((T.RackGap(row, g, t + T.ChainStep) == 1) != (T.RackGap(row - 1, g, t) == 1)) chain = false;
            Check("P25 each row below opens its place 1.5 s after the row above (the chain)", chain, chain ? "every 0.05 s over 12 s" : "out of step");
            Check("P11 brush 2 knocks down whoever is in drum 2 before it, once a stroke (0 s, 9.6 s)",
                  brushed.Hits.Count >= 1 && brushed.Hits.TrueForAll(h => h.down > 0f && h.push.z < 0f) && Distinct(brushed, t => T.BrushStroke(1, t)), Hits(brushed));
            Check("P12 drum 1's south mouth is out of the brushes' reach", mouth.Hits.Count == 0, Hits(mouth));
            Check("P13 the pump's ring carries whoever hangs on it and throws him north at the top, once a stroke (2, 6.4, 10.8 s)",
                  gripped > 0 && pumpRider.Hits.Count >= 2 && pumpRider.Hits.TrueForAll(h => h.drop && h.push.z > 3f && h.push.y > 1f) &&
                  Distinct(pumpRider, t => T.PumpStroke(t)) && pumpRider.Hits.TrueForAll(h => T.PumpAtTop(h.at)),
                  "held " + gripped + " frames; " + Hits(pumpRider));
            Check("P14 knife 1 grazes whoever is 0.3 m off its blade: knocked down west, once a stroke, never wedged",
                  chopped.Hits.Count >= 3 && chopped.Hits.TrueForAll(h => h.down > 0f && h.push.x < 0f && h.push.y > 1f) && Distinct(chopped, t => T.KnifeStroke(0, t))
                  && Knife(0).Wedged == 0, Hits(chopped) + "; knife 1 wedged " + Knife(0).Wedged);
            var k2 = Knife(1);
            Check("P22 knife 2 wedges whoever is right under its edge (R1073): limp on the knife, carried up, shaken off west at the pause's top",
                  k2.Wedged >= 2 && k2.ShakenOff >= 1 && wedgedTop - wedgedFrom > 1.5f && wedged.Hits.Exists(h => h.push.sqrMagnitude < .01f && h.down > 1.2f)
                  && wedged.Hits.Exists(h => h.push.x < -2f && Mathf.Abs(h.push.y) < .01f) && wedged.Hits[0].push.sqrMagnitude < .01f
                  && offMax - offMin < .8f,   // the joint gives a little on the 18 m/s strokes
                  "wedged " + k2.Wedged + ", shaken off " + k2.ShakenOff + ", rose " + F(wedgedTop - wedgedFrom) + " m over " + wedgedFrames + " frames, held "
                  + F(offMin) + " .. " + F(offMax) + " m over the knife's root (stays on it); " + Hits(wedged));
            Check("P23 a wedged pawn is not stuck for the R key (DeviceHold) all the time it is on the knife",
                  wedgedFrames > 0 && heldFrames == wedgedFrames, heldFrames + " of " + wedgedFrames + " frames");
            Check("P15 between knives 1 and 2 nothing reaches", betweenKnives.Hits.Count == 0, Hits(betweenKnives));
            Check("P16 board 1 tips its rider into the pot (about 8 s), once", boardRider.Hits.Count == 1 && boardRider.Hits[0].down > 0f && boardRider.Hits[0].push.x > 0f &&
                  Math.Abs(boardRider.Hits[0].at - 8.0) < .4, Hits(boardRider));
            Check("P17 pan 1 tosses whoever is in it up and outwards, once a toss (0.5, 5.3, 10.1 s)",
                  inPan.Hits.Count >= 2 && inPan.Hits.TrueForAll(h => h.down > 0f && h.push.y > 7f && h.push.x > 0f) && Distinct(inPan, t => T.PanToss(0, t)), Hits(inPan));
            Check("P18 the strip between pans 1 and 2 is out of the tosses", betweenPans.Hits.Count == 0, Hits(betweenPans));
            var roasts = placed.GetComponentInChildren<LooseRoasts>();
            int bad = roasts.LooseLane(looseGap);
            // R1097 12-17 (plan A): 0.05 s after its feet are on it (was 0.25 s); the stand-in drops 0.8 m onto it first (about
            // 0.28 s), so it shows 0.33 s (was within 0.2 - 0.45 with 0.25 s).
            Check("P19 rack 1's loose roast swings 0.05 s after someone stands on its middle, and its collider goes",
                  firstSwing >= T.RoastSettle && firstSwing < .4 && meatOff >= 0 && meatOff - firstSwing < .1,
                  "swung " + F(firstSwing) + " s after, collider off " + F(meatOff) + " s after; " + roasts.Swings + " swings in all");
            Check("P20 rack 2's good roast is crossed and does not swing", roasts.Crossed(goodGap, 1 - roasts.LooseLane(goodGap)) && !roasts.Swung(goodGap, 0) && !roasts.Swung(goodGap, 1),
                  "crossed " + roasts.Crossed(goodGap, 1 - roasts.LooseLane(goodGap)));
            Check("P21 rack 3's good roast's middle does not swing", !roasts.Swung(middleGap, 0) && !roasts.Swung(middleGap, 1), "swung " + roasts.Swung(middleGap, 1 - roasts.LooseLane(middleGap)));
            Check("P26 rack 4's loose roast swings with someone 1.6 m from its middle (R1097 plan A: the middle 4 m, no jumping over it)",
                  roasts.Swung(offGap, roasts.LooseLane(offGap)), "swung " + roasts.Swung(offGap, roasts.LooseLane(offGap)));
            Check("P27 rack 5's loose roast does not swing with someone 0.3 m in from its end (the safe 0.5 m)",
                  !roasts.Swung(endGap, 0) && !roasts.Swung(endGap, 1), "swung " + roasts.Swung(endGap, roasts.LooseLane(endGap)));
            // R1097 12-17: the turning roast throws its rider off to the left (south, -z in the kitchen), up a little, knocked down,
            // let go - the lane's own throw (the back lane's harder, over the front roast). Stand-ins only record the hit.
            bool ThrownLeft(StandIn s, int lane)
            {
                if (s == null || s.Hits.Count == 0) return false;
                var h = s.Hits[0];
                Vector3 local = roasts.transform.InverseTransformDirection(h.push);
                return h.drop && h.down >= T.RoastThrowDown - .01f && Mathf.Abs(local.z + T.RoastThrow[lane].y) < .05f && Mathf.Abs(local.y - T.RoastThrow[lane].x) < .05f;
            }
            Check("P28 a turning loose roast throws its rider off to the left (south) onto the cooks' floor, not down into the smoke",
                  ThrownLeft(onLoose, roasts.LooseLane(looseGap)) && ThrownLeft(onLooseOff, roasts.LooseLane(offGap)) && roasts.Thrown >= 2,
                  Hits(onLoose) + " | " + Hits(onLooseOff) + "; " + roasts.Thrown + " thrown in all");
            Light26();
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check("P8 errors logged in Play", errors.Count == 0, errors.Count.ToString());
        }

        // R1097 kitchen light (12-17): with the models hung, the kitchen lights itself - RoyalKitchenLighting on the dressing,
        // its shader (Resources, so a build keeps it) supported on this device, the models' URP Lit materials drawn with it
        // (twins on the renderers, never the assets), and course 2's plain bright interior kept off (its map in
        // GfxMapLights.Maps with OwnLook). How it looks is for the pictures (-Shots) and the user's eyes, not judged here.
        static void Light26()
        {
            const string name = "P26 the kitchen's own light (R1097): its shader runs here, the models' materials are drawn with it, course 2's look stays off";
            var dressing = placed.GetComponentInChildren<RoyalKitchenDressing>(true);
            if (dressing == null || !RoyalKitchenDressing.Enabled || !RoyalKitchenLighting.Enabled)
            {
                Check(name, true, "not run: no dressing or the light switched off (grey box only)");
                return;
            }
            var light = placed.GetComponentInChildren<RoyalKitchenLighting>(true);
            var shader = Resources.Load<Shader>(RoyalKitchenLighting.ShaderPath);
            int drawn = 0, urp = 0;
            foreach (var r in placed.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    if (shader != null && m.shader == shader) drawn++;
                    else if (m.shader != null && m.shader.name == "Universal Render Pipeline/Lit") urp++;
                }
            var map = GfxMapLights.For(placed.name, 2);
            bool ok = light != null && shader != null && shader.isSupported && light.Twinned > 0 && drawn > 0
                      && map != null && map.Key == "2-5_RoyalKitchen" && map.OwnLook;
            Check(name, ok, light == null ? "no RoyalKitchenLighting on the dressing"
                : "shader " + (shader == null ? "missing" : shader.isSupported ? "supported" : "NOT supported") + ", " + light.Twinned + " twins on " +
                  light.ModelRenderers + " model renderers, " + drawn + " material slots drawn with it (" + urp + " still URP Lit: grey box, people, FX), map '" +
                  (map != null ? map.Key : "none") + "'" + (map != null && map.OwnLook ? " own look" : ""));
        }

        static ChopperKnife Knife(int index)
        {
            foreach (var k in placed.GetComponentsInChildren<ChopperKnife>()) if (k.Index == index) return k;
            return null;
        }

        static bool Distinct(StandIn s, Func<double, double> which)
        {
            var seen = new HashSet<double>();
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
