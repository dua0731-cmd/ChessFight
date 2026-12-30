using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;
using Claws = ChessFight.Network.JewelClawRules;

namespace ChessFight.PawnRush.Editor
{
    // Checks for the royal jewel workshop's grey box (왕실 세공실, R1123), in Edit mode only: the prefab built by
    // RoyalJewelWorkshopBuilder in a scratch scene, the section checks (SectionValidator), what is there, the floors, which
    // faces can be held (a ray at walls that must not be), that whoever falls anywhere in the hall is put back or can walk
    // back (12-25), the checkpoints along the path, the clocks' functions (the sieves, the claws, the carts), where the lights end, the ways ridden along them and
    // that nothing solid is in those ways, the prisms' draw and frames, the grindstones' tops, then the path seen through
    // the game camera (the 12-18 method: Docs/PawnRush/PAWN_RUSH_PATH_VISIBILITY_2026-12-18.md) and pictures with every
    // device where the shared clock has it (and what a rider sees from a light). Nobody runs the course here: whether a pawn
    // keeps its feet on a swinging sieve or a grindstone, or how a ride feels, is for a person.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalJewelWorkshopValidation.RunBatch -logFile <file>
    //         (Tools/Run-RoyalJewelWorkshop.ps1 does it on a copy of the project)
    // Results: Logs/RoyalJewelWorkshopValidation/jewel.txt and *.png.
    public static class RoyalJewelWorkshopValidation
    {
        const string Folder = "Logs/RoyalJewelWorkshopValidation", Report = "jewel.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Mid_2-8_RoyalJewelWorkshop.prefab";
        // The game camera (OrbitCamera, Pawn Rush): 6 m back, 15 degrees down, 60 degrees, the hips 0.26 m over the feet
        // (RagdollPawn.standHeight), the aim 0.6 m over them, 0.45 m over the right shoulder, a 0.2 m sphere pulled in.
        const float CamBack = 6f, CamPitch = 15f, CamFov = 60f, Hips = .256f, LookHeight = .6f, Shoulder = .45f, CamRadius = .2f;
        const float ViewAhead = 40f, ViewStep = 2f, ViewSample = 1f, ShortView = 10f;

        static readonly List<string> failures = new List<string>();
        static readonly RaycastHit[] hits = new RaycastHit[64];
        static Transform frame;
        static Camera camera;

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string P(double share) => (share * 100.0).ToString("0", CultureInfo.InvariantCulture) + " %";
        static string Vs(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[RoyalJewelWorkshop] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name + ": " + detail);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Jewel Workshop (Edit)", false, 217)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1123 royal jewel workshop checks (" +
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

        // The share of [0, period) in which `when` holds.
        static double Share(Func<double, bool> when, double period)
        {
            int n = 0, on = 0;
            for (double t = 0; t < period; t += .005, n++) if (when(t)) on++;
            return (double)on / n;
        }

        static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (prefab == null) { Check("E0 prefab", false, "none at " + SectionPrefab); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var workshop = go.GetComponent<RoyalJewelWorkshopSection>();
            var section = go.GetComponent<PawnRushSection>();
            if (workshop == null || section == null) { Check("E0 prefab", false, "no RoyalJewelWorkshopSection or PawnRushSection"); return; }
            B.Build(workshop);
            var content = go.transform.Find(RoyalJewelWorkshopSection.ContentName);
            frame = content.Find(B.FrameName);
            Pose(1.0);

            Log("");
            Log("== The section checks (SectionValidator)");
            var notes = new List<string>();
            var errors = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("      " + n);
            foreach (var e in errors) Log("      error: " + e);
            Check("E1 section checks", errors.Count == 0, errors.Count + " errors");
            Check("E1 entry and exit", section.EntryLocal.position == Vector3.zero &&
                  (section.ExitLocal.position - V(B.ExitX, B.StandY, B.HallZ1)).magnitude < .01f,
                  Vs(section.EntryLocal.position) + " -> " + Vs(section.ExitLocal.position));

            Log("");
            Log("== What is there");
            void Count<TC>(string what, int expected) where TC : Component
            {
                int n = content.GetComponentsInChildren<TC>(true).Length;
                Check("E2 " + what, n == expected, n + " (expected " + expected + ")");
            }
            int sieves = 0;
            foreach (int n in T.LineSieves) sieves += n;
            Count<SwingingSieve>("swinging sieves", sieves);
            Count<RawStoneClaw>("raw-stone claws (the west row)", T.ClawZ.Length);
            Count<JewelBeam>("the jewels' lights", 3);
            Count<LightRides>("the light rides", 1);
            Count<SawCart>("stone-saw carts", T.CartZ.Length);
            Count<GrindstoneTop>("grindstones", T.StoneN);
            Count<PrismFrames>("the prisms' frames", 1);
            Count<PolishArm>("polishing arms (one over light 2, two over light 3)", T.ArmLight.Length);
            Count<RampartMover>("movers on the clock (sieves, carts)", sieves + T.CartZ.Length);
            Count<CourseCheckpoint>("checkpoints", 12);
            Count<ProgressPath>("progress path", 1);
            Count<IntendedGap>("gaps meant (3 lights, 2 prism branches ridden; the sieve line jumped)", 6);
            Count<KillVolume>("floors that end a run (the vats, the two troughs, the two dust pits' dead zones, deep)", 6);
            kills = content.GetComponentsInChildren<KillVolume>(true);

            Floors();
            Faces();
            Falls(content.GetComponentInChildren<ProgressPath>(true), content.GetComponentsInChildren<CourseCheckpoint>(true));
            Clocks();
            var beams = content.GetComponentsInChildren<JewelBeam>(true);
            Lights(beams);
            Arms(content.GetComponentsInChildren<PolishArm>(true));
            var prisms = content.GetComponentInChildren<PrismFrames>(true);
            Prisms(prisms, content.GetComponentsInChildren<CourseCheckpoint>(true));
            RespawnSpots(content.GetComponentsInChildren<CourseCheckpoint>(true), beams, prisms);
            WallProps(content.GetComponentsInChildren<CourseCheckpoint>(true), beams, prisms);
            Stones(content.GetComponentsInChildren<GrindstoneTop>(true));
            PathView(content.GetComponentInChildren<ProgressPath>(true));
            Pictures(prisms, beams);
        }

        // ------------------------------------------------------------------ floors and faces

        static void Floors()
        {
            Log("");
            Log("== Floors (a ray straight down)");
            Vector2 s0 = T.SieveAt(0, 0), c1 = T.StoneAt(1);
            Under("E3 the entry", V(0f, 2f, .5f), B.YardY);
            Under("E3 the entry's pocket", V(1f, 2f, 5f), B.YardY);
            Under("E3 the apron by the entry", V(-4.5f, 2f, 1f), B.YardY);
            Under("E3 sieve 1-1", V(s0.x, 2f, s0.y), B.YardY);
            Pit("E3 pit 1 beside the sieves", V(-15f, 2f, 9f));
            Pit("E3 pit 1 under sieve 1-1", V(s0.x, -.5f, s0.y));
            Pit("E3 pit 1 by the corner", V(-25.5f, 2f, 1.2f));
            Under("E3 the claws' causeway", V(T.ClawX, 2f, 20f), B.YardY);
            Pit("E3 pit 2 west of the causeway", V(-28f, 2f, 20f));
            Pit("E3 pit 2 where its ramp was", V(-31f, 2f, 13f));
            for (int k = 0; k < T.ClawZ.Length; k++)
                Pit("E3 where claw " + (k + 1) + " lets go: pit 2", V(T.ClawDropX, 5f, T.ClawZ[k]));
            Under("E3 the south-west corner between the lines", V(-29f, 2f, 8f), B.YardY);
            Under("E3 line 2's far lip", V(-27.5f, 2f, 32f), B.YardY);
            Under("E3 the vat beyond the yard's parapet", V(13f, 2f, 37f), B.VatFloor);
            Under("E3 the cutting loft at light 1's landing", B.Land1 + Vector3.up * 1.5f, B.SawY);
            Under("E3 the cutting loft's wing at the second jewel", V(14f, B.SawY + 1.5f, 63f), B.SawY);
            Under("E3 the grinding apron at light 2's landing", B.Land2 + Vector3.up * 1.5f, B.GrindY);
            Under("E3 grindstone 2's top", V(B.RowX, B.GrindY + 1.5f, c1.y), B.GrindY + T.StoneOver);
            Under("E3 the step between stones 1 and 2", V(B.RowX, B.GrindY + 1.5f, B.Row1Z0 + T.StonePitch), B.GrindY + T.StepOver);
            Under("E3 trough 1 (in the water)", V(25f, B.GrindY + 1.5f, 85f), B.GrindY - T.TroughD);
            Under("E3 trough 2 (in the water)", V(12f, B.GrindY + 1.5f, 96f), B.GrindY - T.TroughD);
            Water("E3 trough 1, west of its stones", 24f, 80f, B.TroughY);
            Water("E3 trough 1, east of its stones", 31.5f, 96f, B.TroughY);
            Water("E3 trough 2, south of its stones", 22f, 95.6f, B.TroughY);
            Water("E3 trough 2, north of its stones", 5f, 100.4f, B.TroughY);
            Water("E3 the vat by the yard", -31f, 34.6f, B.VatY);
            Water("E3 the vat under the lofts", 27f, 90f, B.VatY);
            Water("E3 the vat by the north wall", -20f, 136f, B.VatY);
            Under("E3 the grinding corner", V(30f, B.GrindY + 1.5f, 99f), B.GrindY);
            Under("E3 the third jewel's floor", V(-2f, B.GrindY + 1.5f, 96f), B.GrindY);
            Under("E3 the polishing loft at light 3's landing", B.Land3 + Vector3.up * 1.5f, B.PolishY);
            Under("E3 the polishing wing (its stub under prism 1's west ring)", V(21f, B.PolishY + 1.5f, 116f), B.PolishY);
            Under("E3 between prism 1's crystal and its rings", V(B.Prism1.x, B.PolishY + 1.5f, B.Prism1.z + 2f), B.PolishY);
            Under("E3 nothing west of the wing's stub (the vat)", V(B.PolishWingX0 - 1.5f, B.PolishY + 1.5f, 116f), B.VatFloor);
            Under("E3 the north shelf", V(24f, B.ShelfY + 1.5f, 128f), B.ShelfY);
            Under("E3 prism 2's rings stand on the shelf", V(B.Rings2X, B.ShelfY + 1.5f, B.StandFrameZ[0]), B.ShelfY);
            Under("E3 nothing between the shelf's frames", V(24.5f, B.ShelfY + 1.5f, B.ShelfZ0 - .6f), B.VatFloor);
            Under("E3 the crown stand", V(0f, B.StandY + 1.5f, 135f), B.StandY);
            Under("E3 the exit's landing", V(-9f, B.StandY + 1.5f, 134f), B.StandY);
        }

        static void Faces()
        {
            Log("");
            Log("== Faces (held or not, by the climb's own rule)");
            Vector2 s0 = T.SieveAt(0, 0), c1 = T.StoneAt(1);
            Face("E4 pit 1's north wall", V(-12f, -1f, 8.5f), Vector3.forward, false);
            Face("E4 pit 1's south wall", V(-15f, -1f, 1f), Vector3.back, false);
            Face("E4 a sieve's side", V(s0.x, -.15f, 9.5f), Vector3.back, false);
            Face("E4 the raw-stone heap north of the entry", V(2f, 1f, 5f), Vector3.forward, false);
            Face("E4 the heap east of the entry", V(3f, 1f, 5f), Vector3.right, false);
            Face("E4 heap 1 beside the claws' causeway", V(T.ClawX, 1f, 20f), Vector3.right, false);
            Face("E4 pit 2's east wall (the causeway's side)", V(-26f, -1f, 20f), Vector3.right, false);
            Face("E4 the yard's parapet", V(5f, .8f, 32f), Vector3.forward, false);
            Face("E4 the cutting loft's lip", V(20f, B.SawY - .3f, 50f), Vector3.right, false);
            Face("E4 a cart's post", V(31f, B.SawY + 1f, T.CartZ[0] - (T.CartDepth * .5f - .15f)), Vector3.left, false);
            Face("E4 a grindstone's side", V(25f, 8.3f, c1.y), Vector3.right, false);
            Face("E4 trough 1's west wall", V(25f, 8f, 90f), Vector3.left, false);
            Face("E4 trough 2's north railing (its lower bar)", V(12f, B.GrindY + .46f, 99.5f), Vector3.forward, false);
            Face("E4 trough 1's south wall (its ladder gone, 12-25)", V(24.8f, 7.8f, 82f), Vector3.back, false);
            Face("E4 trough 2's east wall (its ladder gone, 12-25)", V(20f, 7.8f, 99.8f), Vector3.right, false);
            Face("E4 prism 1's crystal stand", V(B.Prism1.x, B.PolishY + .4f, B.Prism1.z - 1.5f), Vector3.forward, false);
            Face("E4 prism 2's crystal stand", V(B.Prism2.x + 1.5f, B.ShelfY + .4f, B.Prism2.z), Vector3.left, false);
            Face("E4 a catching frame's wall", V(B.ShelfFrameX[0], B.ShelfY + .7f, B.ShelfZ0 - .6f), Vector3.forward, false);
            Face("E4 the crown stand's column", V(0f, 10f, 120f), Vector3.forward, false);
            Face("E4 the north shelf's lip", V(24.5f, B.ShelfY - .3f, 121f), Vector3.forward, false);
        }

        // ------------------------------------------------------------------ the clocks

        static void Clocks()
        {
            Log("");
            Log("== The clocks");
            // ① the sieves' gaps over a swing
            for (int l = 0; l < T.LineStart.Length; l++)
            {
                var parts = new List<string>();
                float low = float.MaxValue, high = float.MinValue;
                for (int j = 0; j <= T.LineSieves[l]; j++)
                {
                    float lo = float.MaxValue, hi = float.MinValue;
                    for (double t = 0; t < T.SieveT; t += .01)
                    {
                        float g = T.SieveGapAt(l, j, t);
                        lo = Mathf.Min(lo, g);
                        hi = Mathf.Max(hi, g);
                    }
                    parts.Add(F(lo) + "-" + F(hi));
                    low = Mathf.Min(low, lo);
                    high = Mathf.Max(high, hi);
                }
                Check("E5 line " + (l + 1) + "'s gaps open and close between 0.7 and 2.5 m (lip, gaps, lip)", low >= .65f && high <= 2.55f, string.Join(" · ", parts) + " m");
            }
            // ① the claws (12-22: they follow players instead of picking the piles by the clock - RoyalJewelWorkshopFxCheck runs them at
            // a real pawn, NetworkCoreTests their rules): each minds its own stretch, reaches the whole width and lets go over the pit.
            for (int k = 0; k < T.ClawZ.Length; k++)
            {
                float z0 = T.ClawZ[k] - (float)(Claws.Travel + Claws.GrabR), z1 = T.ClawZ[k] + (float)(Claws.Travel + Claws.GrabR);
                bool alone = k == 0 || T.ClawZ[k - 1] + (float)Claws.Travel < T.ClawZ[k] - (float)Claws.Travel;
                bool wide = Claws.ReachX0 - Claws.GrabR <= Claws.CauseX0 && Claws.ReachX1 + Claws.GrabR >= Claws.CauseX1;
                Check("E5 claw " + (k + 1) + " minds its own stretch, reaches the causeway's whole width, lets go west of it", alone && wide && T.ClawDropX < T.CauseX0 - 1f,
                      "jaws over z " + F(z0) + " - " + F(z1) + ", x " + F(Claws.ReachX0 - Claws.GrabR) + " - " + F(Claws.ReachX1 + Claws.GrabR) + "; let go at x " + F(T.ClawDropX));
            }
            Log("      from the moment it stops over somebody to its jaws: " + F(Claws.Warning) + " s, " + F(Claws.GrabR) + " m to get clear");
            float load = T.CartX(0, .5), saw = T.CartX(0, T.CartLoad + T.CartGo + .5);
            Check("E5 a cart loads at the strip's west lip and stops at the saw", Mathf.Abs(load - T.CartLen * .5f - B.StripX0) < .01f && Mathf.Abs(saw + T.CartLen * .5f - B.HallX1) < .01f,
                  "west face " + F(load - T.CartLen * .5f) + " at the lip " + F(B.StripX0) + ", east face " + F(saw + T.CartLen * .5f) + " at the wall");
            var with = new List<string>();
            for (int k = 0; k < T.StoneN; k++) if (T.TopAlong(k) > 0f) with.Add((k + 1).ToString());
            Check("E5 two grindstones (3 and 8) run with the pawn, the rest against", with.Count == 2 && with.Contains("3") && with.Contains("8"), "with: " + string.Join(", ", with));
        }

        // ------------------------------------------------------------------ the lights

        static void Lights(JewelBeam[] beams)
        {
            Log("");
            Log("== The lights");
            foreach (var beam in beams)
            {
                string name = "light " + (beam.Index + 1);
                double on = First(beam.On) + .3, off = First(t => !beam.On(t), on) + .3;
                Vector3 end = beam.End(on);
                beam.Mouth(on, out Vector3 centre, out _, out _);
                float fromPlate = new Vector2(centre.x - beam.Plate.x, centre.z - beam.Plate.z).magnitude;
                Check("E6 " + name + "'s mouth (the stretch over its plate) is over the plate", fromPlate < B.PlateR - .3f, F(fromPlate) + " m from the plate's middle");
                Under("E6 " + name + " puts one on a floor", beam.Landing + Vector3.up * 1.5f, beam.Landing.y);
                // It stays put (LightsFixed: the user's 12-20 "빛은 고정"): always on, always ending in its frame.
                bool still = true;
                for (double t = 0; t < 40.0; t += .1) still &= beam.On(t) && (beam.End(t) - beam.FrameEnd).magnitude < .01f;
                Check("E6 " + name + " stays put: on and ending in its frame all round (no device, the user 12-20)", still, still ? "40 s looked at" : "moves");
                var way = beam.Way;
                RideWay("E6 " + name, way);
                // Out of the light half way along (SideOut aside, either side): down into the vat.
                Vector3 mid = way.Point(way.Length * .5f, out Vector3 dir), right = Vector3.Cross(Vector3.up, dir).normalized;
                Under("E6 " + name + ": pushed out of it half way (right), one falls into the vat", mid + right * (T.SideOut + .3f), B.VatFloor);
                Under("E6 " + name + ": pushed out of it half way (left), one falls into the vat", mid - right * (T.SideOut + .3f), B.VatFloor);
                // Pushed out a quarter, half and three quarters along, either way (thrown at a shove's sideways speed, its speed
                // along the light left behind - FallKeep): never onto the level the light leads to.
                foreach (float along in new[] { .25f, .5f, .75f })
                    foreach (float away in new[] { 1f, -1f })
                    {
                        Vector3 at = way.Point(way.Length * along, out Vector3 d), side = Vector3.Cross(Vector3.up, d).normalized * away;
                        float y = Thrown(at + side * T.SideOut, d * (T.RideV * T.FallKeep) + side * T.ShoveV, out string landed);
                        Check("E6 " + name + ": pushed out " + F(along * 100f) + " % along (" + (away > 0f ? "right" : "left") + "), one falls short of the level it leads to",
                              y < beam.Landing.y - 1f, landed);
                    }
            }
        }

        // Where a body thrown from `from` at `velocity` (the frame's) first lands: gravity only, no drag, 8 s at most.
        static float Thrown(Vector3 from, Vector3 velocity, out string landed)
        {
            Vector3 p = from, v = velocity;
            for (int i = 0; i < 400; i++)
            {
                Vector3 q = p + v * .02f;
                v += Vector3.down * 9.81f * .02f;
                if (Physics.Linecast(frame.TransformPoint(p), frame.TransformPoint(q), out var h, ~0, QueryTriggerInteraction.Ignore))
                {
                    Vector3 at = frame.InverseTransformPoint(h.point);
                    landed = h.collider.name + " at " + Vs(at);
                    return at.y;
                }
                p = q;
            }
            landed = "nothing in 8 s";
            return float.NaN;
        }

        // A way ridden along a light: its length and time (eased, at the ride's speed and sprinting), and nothing solid on
        // the rider's line (the hips and RideFeet under them: the hips stand 0.26 m over the feet, RagdollPawn.standHeight,
        // and hang a little lower in flight) past its first 1.5 m.
        const float RideFeet = .45f;
        static void RideWay(string name, LightRides.Way way)
        {
            bool clear = true;
            string what = "nothing in the way";
            for (int i = 1; i < way.points.Length; i++)
            {
                Vector3 a = way.points[i - 1], z = way.points[i], d = (z - a).normalized;
                float from = Mathf.Max(.2f, 1.5f - way.at[i - 1]), length = (z - a).magnitude;
                if (from >= length - .2f) continue;
                foreach (float down in new[] { 0f, RideFeet })
                {
                    Vector3 wa = frame.TransformPoint(a + d * from + Vector3.down * down), wz = frame.TransformPoint(z - d * .2f + Vector3.down * down);
                    if (Physics.Linecast(wa, wz, out var h, ~0, QueryTriggerInteraction.Ignore)) { clear = false; what = h.collider.name + " at " + Vs(frame.InverseTransformPoint(h.point)); }
                }
            }
            Check(name + "'s ridden way is clear (hips and feet)", clear, what);
            Log("      " + name + " ridden: " + F(way.Length) + " m, " + F(T.RideSeconds(way.Length)) + " s at " + F(T.RideV) + " m/s, " +
                F(T.RideSeconds(way.Length, T.SprintV)) + " s sprinting all the way");
        }

        // ------------------------------------------------------------------ the polishing arms

        // Each arm's pad: in the light's middle as it swings through, ArmAmp to the right at its end; whom it knocks out;
        // pictures only; and where one it knocks out lands either way (thrown from the light at the ride's speed: gravity
        // only, no drag) - in the vat, not on along the light.
        static void Arms(PolishArm[] arms)
        {
            Log("");
            Log("== The polishing arms");
            foreach (var arm in arms)
            {
                string name = "arm " + (arm.Index + 1) + " (light " + (arm.Beam.Index + 1) + ")";
                var way = arm.Way;
                float s = arm.S;
                Vector3 on = way.Point(s, out Vector3 dir), right = Vector3.Cross(Vector3.up, dir).normalized;
                Transform pad = null;
                foreach (var t in arm.GetComponentsInChildren<Transform>(true)) if (t.name == "JW polishing pad") pad = t;
                double mid = T.ArmT * T.Mod(-T.ArmPhase[arm.Index], 1.0), end = T.ArmT * T.Mod(.25 - T.ArmPhase[arm.Index], 1.0);
                Pose(mid);
                Vector3 offMid = frame.InverseTransformPoint(pad.position) - on;
                Pose(end);
                Vector3 offEnd = frame.InverseTransformPoint(pad.position) - on;
                Check("E9 " + name + "'s pad hangs in the light's middle as it swings through", new Vector2(offMid.x, offMid.z).magnitude < .05f && Mathf.Abs(offMid.y) < .05f, Vs(offMid));
                Check("E9 " + name + "'s pad swings " + F(T.ArmAmp) + " m to the light's right (past its edge, " + F(T.SideOut) + " m)",
                      Mathf.Abs(Vector3.Dot(offEnd, right) - T.ArmAmp) < .05f, F(Vector3.Dot(offEnd, right)) + " m across, " + F(offEnd.y) + " m up");
                bool judged = arm.Hits(s - .1f, s + .1f, 0f, mid) && !arm.Hits(s - .1f, s + .1f, 1.2f, mid) && !arm.Hits(s - .1f, s + .1f, 0f, end)
                              && arm.Hits(s - .1f, s + .1f, T.ArmAmp, end) && !arm.Hits(s - 2f, s - 1f, 0f, mid) && arm.Hits(s - 1f, s + 1f, 0f, mid);
                Check("E9 " + name + " knocks out the rider its pad meets, not one 1.2 m aside, not one in the middle while it is at its end, not one before it", judged, judged ? "as meant" : "wrong");
                int solid = arm.GetComponentsInChildren<Collider>(true).Length;
                Check("E9 " + name + " is pictures only (nothing solid)", solid == 0, solid + " colliders");
                int open = 0;
                for (int i = 0; i < 400; i++) if (Mathf.Abs(T.ArmSide(arm.Index, i * T.ArmT / 400.0)) >= T.ArmHit) open++;
                Log("      " + name + ": " + F(s) + " m along its light (" + F(T.ArmAt[arm.Index] * 100f) + " % of the second leg), " + F(on.y - B.VatFloor) +
                    " m over the vat; the middle is clear " + F(open / 4f) + " % of a swing");
                foreach (float away in new[] { 1f, -1f })
                {
                    float y = Thrown(on, LightRides.ArmKnock(dir * T.RideV, Vector3.zero, right * away), out string landed);
                    Check("E9 " + name + " knocks one " + (away > 0f ? "right" : "left") + " into the vat (thrown: where it lands)", Mathf.Abs(y - B.VatFloor) < .4f, landed);
                }
            }
        }

        // ------------------------------------------------------------------ the prisms and the grindstones

        static void Prisms(PrismFrames frames, CourseCheckpoint[] checkpoints)
        {
            Log("");
            Log("== The prisms");
            var seen = new HashSet<int>[] { new HashSet<int>(), new HashSet<int>() };
            for (int seed = 1; seed <= 40; seed++)
            {
                frames.Draw(seed);
                for (int p = 0; p < 2; p++) seen[p].Add(frames.RightOf(p));
            }
            frames.Draw(1);
            Check("E7 the right frame of each prism comes from the seed, each of the three in 40 seeds", seen[0].Count == 3 && seen[1].Count == 3,
                  seen[0].Count + " and " + seen[1].Count + " of 3");
            for (int k = 0; k < frames.Count; k++)
            {
                string name = "prism " + (k / PrismFrames.PerPrism + 1) + " branch " + (k % PrismFrames.PerPrism + 1);
                Under("E7 " + name + "'s frame floor", frames.FrameFloor(k) + Vector3.up * 1.5f, frames.FrameFloor(k).y);
                Under("E7 " + name + " put right: a floor", frames.Landing(k) + Vector3.up * 1.5f, frames.Landing(k).y);
                Under("E7 " + name + "'s frame tips one into the vat", frames.FrameFloor(k) + frames.Outward(k) * 1.6f + Vector3.up * 1.5f, B.VatFloor);
                frames.Mouth(k, out Vector3 centre, out Vector3 half, out Quaternion turn);
                int n = Physics.OverlapBoxNonAlloc(frame.TransformPoint(centre), half, new Collider[8], frame.rotation * turn, ~0, QueryTriggerInteraction.Ignore);
                Check("E7 " + name + "'s ring is open (nothing solid in it)", n == 0, n + " colliders");
                RideWay("E7 " + name + " (the right frame's way)", new LightRides.Way(frames.Corners(k, true)));
                RideWay("E7 " + name + " (a wrong frame's way)", new LightRides.Way(frames.Corners(k, false)));
                NextCheckpoint(name, frames, k, checkpoints);
            }
        }

        // R1123 (12-21, the user came back on the crown stand after a wrong frame): the checkpoint past a prism (10, 11) is
        // reached by any limb in its trigger. From a frame's side of its wall (up to 2.4 m, across the frame) it keeps a metre
        // off - an arm over the wall does not reach it; the right branch's landing is in it, half a metre from its edge.
        static void NextCheckpoint(string name, PrismFrames frames, int k, CourseCheckpoint[] checkpoints)
        {
            int number = k / PrismFrames.PerPrism == 0 ? 10 : 11;
            CourseCheckpoint cp = null;
            foreach (var c in checkpoints) if (c.Number == number) cp = c;
            if (cp == null) { Check("E7 " + name + ": checkpoint " + number, false, "none"); return; }
            // Every box of it (12-21: the own box is the respawn marker, a second covers the floor).
            Vector3 o = frames.Outward(k), side = Vector3.Cross(Vector3.up, o), lip = frames.FrameFloor(k) - o * (B.CatchOut * .5f);
            var landing = frames.Landing(k) + Vector3.up * T.HipsUp;
            float near = float.MaxValue;
            bool inside = false;
            Bounds widest = default;
            foreach (var box in cp.GetComponents<BoxCollider>())
            {
                Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
                for (int i = 0; i < 8; i++)
                {
                    var corner = box.center + Vector3.Scale(box.size * .5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = frame.InverseTransformPoint(cp.transform.TransformPoint(corner));
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                var bounds = new Bounds((min + max) * .5f, max - min);
                if (bounds.size.x * bounds.size.z > widest.size.x * widest.size.z) widest = bounds;
                foreach (float s in new[] { -B.CatchW * .5f, 0f, B.CatchW * .5f })
                    foreach (float h in new[] { .3f, 1.4f, 2.4f })
                    {
                        var p = lip + side * s + Vector3.up * h;
                        near = Mathf.Min(near, Vector3.Distance(p, bounds.ClosestPoint(p)));
                    }
                if (new Bounds(bounds.center, bounds.size - new Vector3(1f, 0f, 1f)).Contains(landing)) inside = true;
            }
            Check("E7 " + name + ": checkpoint " + number + "'s trigger keeps 1 m off the frame's side of its wall", near >= 1f, F(near) + " m");
            Check("E7 " + name + ": the right landing is in checkpoint " + number + "'s trigger, 0.5 m from its edge", inside,
                  Vs(landing) + " in " + Vs(widest.min) + " .. " + Vs(widest.max));
        }

        // R1123 (12-21, the user came back from a fall off light 3 straight into light 3): no checkpoint's respawn spot within
        // RespawnKeep (flat) of a light's mouth or a prism ring's on its floor - a respawned body (arms out, a stumble) must
        // not step into a ride.
        const float RespawnKeep = 2f;

        static void RespawnSpots(CourseCheckpoint[] checkpoints, JewelBeam[] beams, PrismFrames frames)
        {
            Log("");
            Log("== Respawn spots and the mouths");
            var mouths = new List<(string name, Vector3 centre, Vector3 half, Quaternion turn)>();
            foreach (var beam in beams)
            {
                beam.Mouth(0.0, out Vector3 c, out Vector3 h, out Quaternion q);
                mouths.Add(("light " + (beam.Index + 1) + "'s mouth", c, h, q));
            }
            for (int k = 0; k < frames.Count; k++)
            {
                frames.Mouth(k, out Vector3 c, out Vector3 h, out Quaternion q);
                mouths.Add(("prism " + (k / PrismFrames.PerPrism + 1) + " ring " + (k % PrismFrames.PerPrism + 1), c, h, q));
            }
            foreach (var cp in checkpoints)
            {
                float near = float.MaxValue;
                string which = "none on its floor";
                // 12-21 again: the offline playtest respawns at Checkpoint.RespawnPosition (the own box's floor), not the spots.
                var marker = cp.GetComponent<Checkpoint>();
                Vector3 middle = Vector3.zero;
                for (int i = 0; i < cp.SpotCount; i++) middle += cp.SpotWorld(i) / cp.SpotCount;
                Check("E7 checkpoint " + cp.Number + ": the offline respawn point is the middle of its spots",
                      marker != null && Vector3.Distance(marker.RespawnPosition, middle) < .3f,
                      marker != null ? Vs(frame.InverseTransformPoint(marker.RespawnPosition)) + " / " + Vs(frame.InverseTransformPoint(middle)) : "no Checkpoint");
                for (int i = 0; i <= cp.SpotCount; i++)
                {
                    Vector3 p = frame.InverseTransformPoint(i < cp.SpotCount ? cp.SpotWorld(i) : marker != null ? marker.RespawnPosition : middle);
                    foreach (var m in mouths)
                    {
                        if (Mathf.Abs(p.y - (m.centre.y - m.half.y)) > 2.5f) continue;
                        Vector3 l = Quaternion.Inverse(m.turn) * (p - m.centre);
                        float dx = Mathf.Max(Mathf.Abs(l.x) - m.half.x, 0f), dz = Mathf.Max(Mathf.Abs(l.z) - m.half.z, 0f);
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d < near) { near = d; which = m.name + " from spot " + (i + 1) + " " + Vs(p); }
                    }
                }
                Check("E7 checkpoint " + cp.Number + "'s respawn spots keep " + F(RespawnKeep) + " m off every light's mouth and prism ring",
                      near >= RespawnKeep, (near < float.MaxValue ? F(near) + " m, " : "") + which);
            }
        }

        // 12-22: the benches and cases along the walls are solid now. Each box is there, stands on its floor and cannot be
        // held; none reaches into a light's mouth or a ring, the carts' lanes, or within PropKeep of where one respawns or a
        // ride sets one down.
        const float PropKeep = .9f;

        static void WallProps(CourseCheckpoint[] checkpoints, JewelBeam[] beams, PrismFrames frames)
        {
            Log("");
            Log("== The benches and cases along the walls");
            var keep = new List<(string name, Vector3 at)>();
            foreach (var cp in checkpoints)
                for (int i = 0; i < cp.SpotCount; i++) keep.Add(("checkpoint " + cp.Number + "'s spot " + (i + 1), frame.InverseTransformPoint(cp.SpotWorld(i))));
            foreach (var beam in beams) keep.Add(("light " + (beam.Index + 1) + "'s landing", beam.Landing));
            for (int k = 0; k < frames.Count; k++) keep.Add(("prism frame " + (k + 1) + "'s landing", frames.Landing(k)));
            var mouths = new List<(string name, Vector3 centre, Vector3 half, Quaternion turn)>();
            foreach (var beam in beams)
            {
                beam.Mouth(0.0, out Vector3 c, out Vector3 h, out Quaternion q);
                mouths.Add(("light " + (beam.Index + 1) + "'s mouth", c, h, q));
            }
            for (int k = 0; k < frames.Count; k++)
            {
                frames.Mouth(k, out Vector3 c, out Vector3 h, out Quaternion q);
                mouths.Add(("prism ring " + (k + 1), c, h, q));
            }
            foreach (var p in B.WallProps)
            {
                Transform box = null;
                foreach (var t in frame.GetComponentsInChildren<Transform>(true)) if (t.name == B.PropName + p.name) box = t;
                var solid = box != null ? box.GetComponent<Collider>() : null;
                if (solid == null) { Check("E10 " + p.name, false, "no box"); continue; }
                Vector3 mid = V((p.x0 + p.x1) * .5f, p.floor + p.height * .5f, (p.z0 + p.z1) * .5f);
                Under("E10 " + p.name + " is stood on, not walked through", V(mid.x, p.floor + p.height + 1f, mid.z), p.floor + p.height);
                float near = float.MaxValue;
                string which = "nothing on its floor";
                foreach (var k in keep)
                {
                    if (Mathf.Abs(k.at.y - p.floor) > 1.6f) continue;
                    float dx = Mathf.Max(p.x0 - k.at.x, k.at.x - p.x1, 0f), dz = Mathf.Max(p.z0 - k.at.z, k.at.z - p.z1, 0f);
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d < near) { near = d; which = k.name; }
                }
                string inside = "";
                foreach (var m in mouths)
                    foreach (var c in Physics.OverlapBox(frame.TransformPoint(m.centre), m.half, frame.rotation * m.turn, ~0, QueryTriggerInteraction.Ignore))
                        if (c == solid) inside += " in " + m.name;
                if (Mathf.Abs(p.floor - B.SawY) < .1f)
                    foreach (float z in T.CartZ)
                        if (p.z1 > z - T.CartDepth * .5f - .5f && p.z0 < z + T.CartDepth * .5f + .5f) inside += " by the cart at z " + F(z);
                Check("E10 " + p.name + " keeps " + F(PropKeep) + " m off every respawn spot and landing, and out of the mouths and the carts' lanes; not held",
                      near >= PropKeep && inside == "" && solid.GetComponent<NoClimbSurface>() != null,
                      (near < float.MaxValue ? F(near) + " m, " : "") + which + inside);
            }
        }

        static void Stones(GrindstoneTop[] stones)
        {
            Log("");
            Log("== The grindstones' tops");
            int bad = 0;
            var parts = new List<string>();
            foreach (var s in stones)
            {
                Vector3 top = s.transform.position + frame.up * (T.StoneD * .5f), side = s.transform.position + frame.up * .2f + Vector3.Cross(frame.up, frame.TransformDirection(s.Way)) * (T.StoneW * .5f);
                Vector3 want = frame.TransformDirection(s.Way * T.TopAlong(s.Index));
                Vector3 got = s.PointVelocity(top), still = s.PointVelocity(side);
                if ((got - want).magnitude > .01f || still.sqrMagnitude > 1e-6f) bad++;
                parts.Add((s.Index + 1) + ": " + F(Vector3.Dot(got, frame.TransformDirection(s.Way))));
            }
            Check("E8 each grindstone's top carries a pawn along or against the way at 1.2 m/s, its side nothing", bad == 0, string.Join(" · ", parts));
        }

        // ------------------------------------------------------------------ probes

        // Every device (and its pictures) where the clock has it at `time`.
        static void Pose(double time)
        {
            foreach (var p in frame.GetComponentsInChildren<IRampartPreview>(true)) p.Preview(time);
            foreach (var p in frame.GetComponentsInChildren<IWorkshopPicture>(true)) p.PosePicture(time);
            Physics.SyncTransforms();
        }

        // What a ray straight down from `from` lands on: the floor at `expect`.
        // R1123 (12-21, "떨어지는 와중에 돌아가게끔"): a dust pit at (x, z) - its ground a mesh deep down (never within a metre of
        // the dead zone, so nobody lands before it takes them) and over it a dead zone with no delay whose top is PitKill
        // under the yard.
        static KillVolume[] kills = new KillVolume[0];

        static void Pit(string name, Vector3 from)
        {
            Vector3 o = frame.TransformPoint(from);
            bool hit = Physics.Raycast(o, Vector3.down, out var floor, 40f, ~0, QueryTriggerInteraction.Ignore);
            float at = hit ? frame.InverseTransformPoint(floor.point).y : float.NaN;
            bool ground = hit && floor.collider is MeshCollider && at <= -T.PitKill - .99f && at >= -T.PitD - T.PitBump - .1f;
            KillVolume zone = null;
            Vector3 min = Vector3.zero, max = Vector3.zero;
            foreach (var k in kills)
            {
                var box = k.GetComponent<BoxCollider>();
                Vector3 c = frame.InverseTransformPoint(k.transform.TransformPoint(box.center)), half = Vector3.Scale(box.size, k.transform.lossyScale) * .5f;
                if (Mathf.Abs(c.x - from.x) <= half.x && Mathf.Abs(c.z - from.z) <= half.z && c.y + half.y < B.YardY - .5f && c.y + half.y > at && c.y - half.y < at)
                {
                    zone = k;
                    min = c - half;
                    max = c + half;
                }
            }
            bool zoned = zone != null && zone.RespawnDelay == T.Respawn && Mathf.Abs(max.y + T.PitKill) < .05f && min.y < at - .5f;
            Check(name + ": deep ground under a dead zone", ground && zoned,
                  (hit ? floor.collider.name + " at y " + F(at) : "nothing under " + Vs(from)) + "; " +
                  (zone != null ? zone.name + " y " + F(min.y) + " .. " + F(max.y) + ", delay " + F(zone.RespawnDelay) + " s" : "no dead zone"));
        }

        // R1123 (12-25, "물에 떨어지면 뚫고 들어가고"): water at (x, z) whose face is at `face` takes one just under it, down to its bed,
        // and (R1234) holds one up at its face for the while before the way back.
        static void Water(string name, float x, float z, float face)
        {
            bool hit = Physics.Raycast(frame.TransformPoint(V(x, face, z)), Vector3.down, out var floor, 10f, ~0, QueryTriggerInteraction.Ignore);
            float bed = hit ? frame.InverseTransformPoint(floor.point).y : float.NaN;
            string found = "no dead zone";
            bool ok = false;
            foreach (var k in kills)
            {
                Zone(k, out var min, out var max);
                if (x < min.x || x > max.x || z < min.z || z > max.z || max.y < bed || max.y > face + 1f) continue;
                ok = hit && k.RespawnDelay == T.Respawn && Mathf.Abs(face - T.WaterKill - max.y) < .02f && min.y < bed;
                found = k.name + " y " + F(min.y) + " .. " + F(max.y) + ", delay " + F(k.RespawnDelay) + " s";
            }
            bool floats = false;
            foreach (var w in frame.GetComponentsInChildren<WaterZone>(true))
            {
                var box = w.GetComponent<BoxCollider>();
                Vector3 c = frame.InverseTransformPoint(w.transform.TransformPoint(box.center)), half = Vector3.Scale(box.size, w.transform.lossyScale) * .5f;
                if (Mathf.Abs(c.x - x) <= half.x && Mathf.Abs(c.z - z) <= half.z && Mathf.Abs(c.y + half.y - face) < .02f && c.y - half.y < bed + .02f && !w.Report) floats = true;
            }
            Check(name + ": taken as one goes under, afloat meanwhile", ok && floats, (floats ? "" : "nothing holds one up; ") + "the water's face " + F(face) + ", its bed " + F(bed) + "; " + found);
        }

        static void Zone(KillVolume k, out Vector3 min, out Vector3 max)
        {
            var box = k.GetComponent<BoxCollider>();
            Vector3 c = frame.InverseTransformPoint(k.transform.TransformPoint(box.center)), half = Vector3.Scale(box.size, k.transform.lossyScale) * .5f;
            min = c - half;
            max = c + half;
        }

        // R1123 (the user, 12-25: "체크포인트 데드존 누락된 부분 확인 해"): the whole hall, every half metre, every surface one can stand
        // on: it lies in a dead zone, or one gets from it (walking, dropping, jumping JumpTop up, a gap of GapWide) to the
        // path or into a dead zone. What is left would hold a fallen pawn for good. Then the path itself: every checkpoint
        // met in its order, and no more than CheckpointFar walked between two (the longest is one device: the sieve line, the
        // claws' causeway). The saw carts are left out: they drive off whoever is between or under them every 8 s.
        const float JumpTop = .8f, GapWide = 1f, GridStep = .5f, CheckpointFar = 32f;

        static void Falls(ProgressPath path, CourseCheckpoint[] checkpoints)
        {
            Log("");
            Log("== Falls: is there anywhere one cannot come back from");
            int nx = Mathf.RoundToInt((B.HallX1 - B.HallX0) / GridStep), nz = Mathf.RoundToInt(B.HallZ1 / GridStep);
            var zones = new List<(Vector3 min, Vector3 max)>();
            foreach (var k in kills) { Zone(k, out var a, out var z); zones.Add((a, z)); }
            var carts = new List<Collider>();
            foreach (var cart in frame.GetComponentsInChildren<SawCart>(true))
                foreach (var c in cart.GetComponentsInChildren<Collider>(true)) if (c.enabled) { carts.Add(c); c.enabled = false; }
            Physics.SyncTransforms();
            var stand = new List<(Vector3 at, string on)>[nx, nz];
            var rays = new RaycastHit[96];
            int spots = 0, taken = 0, bare = 0;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var here = stand[i, j] = new List<(Vector3, string)>();
                    Vector3 top = V(B.HallX0 + (i + .5f) * GridStep, B.Ceiling - 1f, (j + .5f) * GridStep);
                    int n = Physics.RaycastNonAlloc(frame.TransformPoint(top), Vector3.down, rays, 60f, ~0, QueryTriggerInteraction.Ignore);
                    if (n == 0) bare++;
                    for (int r = 0; r < n; r++)
                    {
                        if (rays[r].normal.y < .6f || Physics.CheckSphere(rays[r].point + Vector3.up * .4f, .15f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        here.Add((frame.InverseTransformPoint(rays[r].point), rays[r].collider.name));
                        spots++;
                    }
                }
            var points = new List<Vector3>();
            for (int i = 0; i < path.Count; i++) points.Add(frame.InverseTransformPoint(path.Point(i, Teams.White)));
            bool OnPath(Vector3 p)
            {
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    Vector3 a = points[i], d = points[i + 1] - a;
                    if (Mathf.Abs(d.y) > .5f || Mathf.Abs(p.y - a.y) > .35f) continue;
                    d.y = 0f;
                    Vector3 to = V(p.x - a.x, 0f, p.z - a.z);
                    float s = d.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(to, d) / d.sqrMagnitude) : 0f;
                    if ((to - d * s).magnitude < .75f) return true;
                }
                return false;
            }
            var back = new HashSet<(int, int, int)>();
            var open = new Queue<(int i, int j, int k)>();
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    for (int k = 0; k < stand[i, j].Count; k++)
                    {
                        Vector3 p = stand[i, j][k].at;
                        bool dead = false;
                        foreach (var (min, max) in zones) dead |= p.x >= min.x && p.x <= max.x && p.z >= min.z && p.z <= max.z && p.y + .2f <= max.y;
                        if (dead) taken++;
                        if (dead || OnPath(p)) { back.Add((i, j, k)); open.Enqueue((i, j, k)); }
                    }
            int far = Mathf.RoundToInt((GapWide + GridStep) / GridStep);
            while (open.Count > 0)
            {
                var (i, j, k) = open.Dequeue();
                Vector3 to = stand[i, j][k].at;
                for (int di = -far; di <= far; di++)
                    for (int dj = -far; dj <= far; dj++)
                    {
                        int a = i + di, b = j + dj;
                        if (a < 0 || b < 0 || a >= nx || b >= nz || di * di + dj * dj > far * far) continue;
                        for (int l = 0; l < stand[a, b].Count; l++)
                        {
                            if (back.Contains((a, b, l))) continue;
                            Vector3 from = stand[a, b][l].at;
                            if (to.y > from.y + JumpTop) continue;
                            // over whatever is between at the top of a jump, then down onto it
                            Vector3 up = from + Vector3.up * (JumpTop + .1f), over = V(to.x, up.y, to.z);
                            if (Physics.Linecast(frame.TransformPoint(from + Vector3.up * .1f), frame.TransformPoint(up), ~0, QueryTriggerInteraction.Ignore) ||
                                Physics.Linecast(frame.TransformPoint(up), frame.TransformPoint(over), ~0, QueryTriggerInteraction.Ignore) ||
                                Physics.Linecast(frame.TransformPoint(over), frame.TransformPoint(to + Vector3.up * .05f), ~0, QueryTriggerInteraction.Ignore)) continue;
                            back.Add((a, b, l));
                            open.Enqueue((a, b, l));
                        }
                    }
            }
            foreach (var c in carts) c.enabled = true;
            Physics.SyncTransforms();
            var held = new Dictionary<string, (int n, Vector3 at)>();
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    for (int k = 0; k < stand[i, j].Count; k++)
                        if (!back.Contains((i, j, k)))
                            held[stand[i, j][k].on] = held.TryGetValue(stand[i, j][k].on, out var had) ? (had.n + 1, had.at) : (1, stand[i, j][k].at);
            var kept = new List<string>();
            foreach (var h in held) kept.Add(h.Key + ": " + h.Value.n + " spots, e.g. " + Vs(h.Value.at));
            Check("E11 nowhere in the hall holds one who fell there", held.Count == 0 && bare == 0,
                  spots + " spots looked at (" + carts.Count + " colliders of the carts left out), " + taken + " of them in a dead zone, " + bare + " columns with nothing under them" + (kept.Count > 0 ? "; held: " + string.Join("; ", kept) : ""));

            var met = new List<int>();
            var parts = new List<string>();
            float walked = 0f, since = 0f, most = 0f;
            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vector3 d = points[i + 1] - points[i];
                bool ride = Mathf.Abs(d.y) > .5f;
                int n = Mathf.Max(1, Mathf.CeilToInt(d.magnitude / .1f));
                for (int s = 1; s <= n; s++)
                {
                    if (!ride) { walked += d.magnitude / n; since += d.magnitude / n; }
                    most = Mathf.Max(most, since);
                    Vector3 at = frame.TransformPoint(points[i] + d * ((float)s / n) + Vector3.up * .3f);
                    foreach (var cp in checkpoints)
                    {
                        if (met.Contains(cp.Number)) continue;
                        foreach (var box in cp.GetComponents<BoxCollider>())
                        {
                            Vector3 q = cp.transform.InverseTransformPoint(at) - box.center;
                            if (Mathf.Abs(q.x) > box.size.x * .5f || Mathf.Abs(q.y) > box.size.y * .5f || Mathf.Abs(q.z) > box.size.z * .5f) continue;
                            parts.Add(cp.Number + " after " + F(since) + " m");
                            met.Add(cp.Number);
                            since = 0f;
                            break;
                        }
                    }
                }
            }
            bool ordered = met.Count == checkpoints.Length;
            for (int i = 0; i < met.Count; i++) ordered &= met[i] == i;
            Check("E11 every checkpoint is met on the path, in order", ordered, string.Join(" · ", parts));
            Check("E11 no more than " + F(CheckpointFar) + " m is walked between two checkpoints", most <= CheckpointFar, F(most) + " m the most, " + F(walked) + " m walked in all");
        }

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
            if (rb != null && !rb.isKinematic && rb.GetComponent<Obstacle>() == null) return false;
            return Mathf.Abs(hit.normal.y) <= Mathf.Cos(55f * Mathf.Deg2Rad);
        }

        // ------------------------------------------------------------------ the path through the game camera (12-18)

        struct Spot
        {
            public Vector3 feet, heading, ahead;
            public string beat;
            public float along;
        }

        sealed class Tally
        {
            public double seen, run, crown;
            public int shortRuns, shortSeen, n, samples, offScreen;
            public readonly Dictionary<string, int> blockers = new Dictionary<string, int>();
        }

        static readonly double[] ViewTimes = { 1.0, 3.0, 5.0, 7.0 };

        // Every 2 m along the walked legs (a leg that climbs or drops is a ride on a light or through a prism and is not stood
        // on), the game camera behind the pawn: of the next 40 m of the path (walked and ridden) how much is on screen and not
        // behind something, how far it is seen without a break, and the share of spots that see less than 10 m ahead. Every
        // picture (no collider) blocks the view too, except the lights themselves and the signs. Two ways of facing: (a) along
        // the leg the pawn is on (the 12-18 method), (b) toward the path 6 m ahead (a player turning to a light before stepping
        // in), and (c) as (b) without raw-stone heap 1 (a what-if: the yard's middle as a dust pit instead, the 12-18 way of
        // closing a shortcut with a void). The devices at 1, 3, 5 and 7 s of the clock, averaged. Also: what hides the path,
        // and whether the crown is seen.
        static void PathView(ProgressPath path)
        {
            Log("");
            Log("== The path through the game camera (12-18 method: 6 m back, 15 degrees down, 60 degrees; every 2 m; the next 40 m; clock 1, 3, 5, 7 s)");
            var points = new List<Vector3>();
            for (int i = 0; i < path.Count; i++) points.Add(frame.InverseTransformPoint(path.Point(i, Teams.White)));
            var spots = new List<Spot>();
            var samples = new List<(float along, Vector3 at)>();
            float walked = 0f, nextSpot = 0f;
            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vector3 a = points[i], z = points[i + 1], d = z - a;
                float len = d.magnitude;
                if (len < 1e-3f) continue;
                bool ride = Mathf.Abs(d.y) > .5f;
                Vector3 flat = new Vector3(d.x, 0f, d.z);
                for (float s = 0f; s < len; s += .25f)
                {
                    samples.Add((walked + s, a + d * (s / len)));
                    if (!ride && walked + s >= nextSpot && flat.sqrMagnitude > 1e-4f)
                    {
                        spots.Add(new Spot { feet = a + d * (s / len), heading = flat.normalized, beat = path.Section(i), along = walked + s });
                        nextSpot = walked + s + ViewStep;
                    }
                }
                walked += len;
            }
            samples.Add((walked, points[points.Count - 1]));
            float total = walked;
            Vector3 At(float along)
            {
                for (int k = 1; k < samples.Count; k++) if (samples[k].along >= along) return samples[k].at;
                return samples[samples.Count - 1].at;
            }
            for (int k = 0; k < spots.Count; k++)
            {
                var spot = spots[k];
                Vector3 to = At(spot.along + 6f) - spot.feet;
                to.y = 0f;
                spot.ahead = to.magnitude > 1f ? to.normalized : spot.heading;
                spots[k] = spot;
            }

            // Pictures block the view: a temporary mesh collider on each (not the lights, not the signs, not the movers' own),
            // off while the camera is placed (the game's camera only meets colliders).
            var temporary = new List<Collider>();
            foreach (var r in frame.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<Collider>() != null || r.GetComponent<TextMesh>() != null || r.GetComponentInParent<Rigidbody>() != null) continue;
                var m = r.sharedMaterial;
                if (m != null && m.name.StartsWith("M_Gold")) continue;   // the lights' shafts and ends, the lit lamps (Arena.Emissive)
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mc = r.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.enabled = false;
                temporary.Add(mc);
            }
            var cam = new GameObject("Path view camera").AddComponent<Camera>();
            cam.fieldOfView = CamFov;
            cam.aspect = 16f / 9f;
            cam.nearClipPlane = .1f;
            cam.farClipPlane = 900f;
            Vector3 crown = frame.TransformPoint(B.Crown + Vector3.up * .7f);   // just over the crown's jewel (its tip)
            pathShots.Clear();
            try
            {
                Collider heap = null;
                foreach (var c in frame.GetComponentsInChildren<Collider>(true)) if (c.name == "JW raw-stone heap 1") heap = c;
                foreach (int way in new[] { 0, 1, 2 })
                {
                    bool toward = way > 0;
                    string variant = way == 0 ? "(a) facing along the leg" : way == 1 ? "(b) facing the path 6 m ahead" : "(c) as (b), raw-stone heap 1 gone (what-if)";
                    if (heap != null) heap.enabled = way != 2;
                    var all = new Tally();
                    var byBeat = new Dictionary<string, Tally>();
                    var beatOrder = new List<string>();
                    var worst = new List<(float run, Vector3 feet, double time)>();
                    foreach (double time in ViewTimes)
                    {
                        foreach (var c in temporary) c.enabled = false;
                        Pose(time);
                        var eyes = new List<(Vector3 eye, Quaternion turn)>();
                        foreach (var spot in spots)
                        {
                            Vector3 h = toward ? spot.ahead : spot.heading;
                            var turn = frame.rotation * Quaternion.Euler(CamPitch, Mathf.Atan2(h.x, h.z) * Mathf.Rad2Deg, 0f);
                            Vector3 body = frame.TransformPoint(spot.feet + Vector3.up * Hips);
                            Vector3 pivot = OrbitCamera.Pivot(body, body + frame.up * LookHeight, turn * Vector3.right * Shoulder, CamRadius, null, hits);
                            Vector3 back = turn * Vector3.back;
                            float allowed = OrbitCamera.Free(pivot, back, CamBack, CamRadius, null, hits);
                            eyes.Add((pivot + back * Mathf.Max(.3f, allowed), turn));
                        }
                        if (!toward && time == ViewTimes[0])
                        {
                            var done = new HashSet<string>();
                            for (int s = 0; s < spots.Count; s++)
                                if (done.Add(spots[s].beat)) pathShots.Add((spots[s].beat, eyes[s].eye, eyes[s].turn));
                        }
                        foreach (var c in temporary) c.enabled = true;
                        Physics.SyncTransforms();
                        for (int s = 0; s < spots.Count; s++)
                        {
                            var spot = spots[s];
                            float left = total - spot.along;
                            if (left < ShortView) continue;
                            float reach = Mathf.Min(ViewAhead, left);
                            cam.transform.SetPositionAndRotation(eyes[s].eye, eyes[s].turn);
                            if (!byBeat.TryGetValue(spot.beat, out var beat)) { beat = byBeat[spot.beat] = new Tally(); beatOrder.Add(spot.beat); }
                            int n = 0, visible = 0;
                            float run = -1f;
                            foreach (var (along, at) in samples)
                            {
                                float ahead = along - spot.along;
                                if (ahead < ViewSample * .5f || ahead > reach) continue;
                                if (Mathf.Abs(ahead - Mathf.Round(ahead / ViewSample) * ViewSample) > .13f) continue;
                                n++;
                                string why = Hidden(cam, frame.TransformPoint(at + Vector3.up * .3f));
                                if (why == null) { visible++; continue; }
                                if (run < 0f) run = ahead - ViewSample;
                                foreach (var t in new[] { all, beat })
                                {
                                    t.samples++;
                                    if (why.StartsWith("off screen")) t.offScreen++;
                                    t.blockers.TryGetValue(why, out int c0);
                                    t.blockers[why] = c0 + 1;
                                }
                            }
                            if (n == 0) continue;
                            if (run < 0f) run = reach;
                            double share = (double)visible / n;
                            bool sawCrown = Hidden(cam, crown) == null;
                            foreach (var t in new[] { all, beat })
                            {
                                t.n++;
                                t.seen += share;
                                t.run += run;
                                if (run < ShortView) t.shortRuns++;
                                if (share * reach < ShortView) t.shortSeen++;
                                if (sawCrown) t.crown++;
                            }
                            worst.Add((run, spot.feet, time));
                        }
                    }
                    foreach (var c in temporary) c.enabled = false;
                    if (all.n == 0) { Check("V0 the path view " + variant, false, "no spots"); continue; }
                    Log("MEASURE  " + variant + ":");
                    Log("MEASURE  V1 on screen and not hidden, of the next 40 m: " + P(all.seen / all.n) + " (goal 70 % or more)");
                    Log("MEASURE  V2 seen without a break: " + F(all.run / all.n) + " m on average");
                    Log("MEASURE  V3 spots seeing less than 10 m ahead without a break: " + P((double)all.shortRuns / all.n) + " (goal 15 % or less)");
                    Log("MEASURE  V3b spots seeing less than 10 m of the next 40 m at all: " + P((double)all.shortSeen / all.n));
                    Log("MEASURE  V4 the crown on screen and not hidden: " + P(all.crown / all.n));
                    Log("MEASURE  " + all.n / ViewTimes.Length + " spots x " + ViewTimes.Length + " clock times over " + F(total) + " m of path (the last 10 m left out)");
                    Log("MEASURE  what hides the path: " + Top(all, 6));
                    foreach (var name in beatOrder)
                    {
                        var t = byBeat[name];
                        Log("MEASURE    " + name + ": " + P(t.seen / t.n) + " seen, " + F(t.run / t.n) + " m unbroken, " + P((double)t.shortRuns / t.n) + " short, crown " +
                            P(t.crown / t.n) + " (" + t.n / ViewTimes.Length + " spots) - hidden by " + Top(t, 3));
                    }
                    worst.Sort((x, y) => x.run.CompareTo(y.run));
                    var w = new List<string>();
                    for (int i = 0; i < Mathf.Min(8, worst.Count); i++) w.Add(Vs(worst[i].feet) + " clock " + F(worst[i].time) + " s: " + F(worst[i].run) + " m");
                    Log("MEASURE    shortest unbroken views: " + string.Join(" · ", w));
                    Check("V0 the path view " + variant + " was measured", all.n > 20 * ViewTimes.Length, all.n / ViewTimes.Length + " spots");
                }
            }
            finally
            {
                foreach (var c in frame.GetComponentsInChildren<Collider>(true)) if (c.name == "JW raw-stone heap 1") c.enabled = true;
                Object.DestroyImmediate(cam.gameObject);
                foreach (var c in temporary) Object.DestroyImmediate(c);
                Physics.SyncTransforms();
                Pose(1.0);
            }
        }

        static string Top(Tally t, int count)
        {
            if (t.samples == 0) return "nothing";
            var list = new List<KeyValuePair<string, int>>(t.blockers);
            list.Sort((x, y) => y.Value.CompareTo(x.Value));
            var parts = new List<string>();
            for (int i = 0; i < Mathf.Min(count, list.Count); i++) parts.Add(list[i].Key + " " + P((double)list[i].Value / t.samples));
            return string.Join(" · ", parts);
        }

        static readonly List<(string beat, Vector3 eye, Quaternion turn)> pathShots = new List<(string, Vector3, Quaternion)>();

        // Null when on screen (inside the frustum) and nothing in front of it; else what hides it.
        static string Hidden(Camera cam, Vector3 p)
        {
            Vector3 v = cam.WorldToViewportPoint(p);
            if (v.z <= cam.nearClipPlane) return "off screen (behind)";
            if (v.y > 1f) return "off screen (above)";
            if (v.y < 0f) return "off screen (below)";
            if (v.x < 0f || v.x > 1f) return "off screen (beside)";
            Vector3 from = cam.transform.position, d = p - from;
            float length = d.magnitude;
            return Physics.Raycast(from, d / length, out var hit, length - .35f, ~0, QueryTriggerInteraction.Ignore) ? hit.collider.name : null;
        }

        // ------------------------------------------------------------------ pictures

        static void Pictures(PrismFrames prisms, JewelBeam[] beams)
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
            double on1 = First(T.Beam1On) + .5, on2 = First(T.Beam2On, 2.0) + .4, on3 = First(T.Beam3On, 3.0) + 1.0;
            double backing = T.CartLoad + T.CartGo + T.CartSaw + .8;
            Shot("jw_01_overview", 1.0, V(0f, 175f, 66f), V(0f, 0f, 68f), 50f, false);
            Shot("jw_01b_overview_from_the_southwest", on1, V(-62f, 70f, -28f), V(4f, 8f, 64f), 55f, false);
            Shot("jw_01c_overview_from_the_northwest", on3, V(-60f, 62f, 168f), V(10f, 6f, 70f), 55f, false);
            Shot("jw_02_sieves_from_the_entry", 1.5, V(4f, 5.5f, -4f), V(-16f, -1f, 14f), 66f);
            Shot("jw_03_claws_and_the_north_way", 1.0, V(-15f, 7f, 7f), V(-25f, 1f, 24f), 66f);
            Shot("jw_03b_claw_1_watching", 1.0, V(-19f, 3.5f, 11f), V(-24.5f, 1.5f, 16f), 66f);
            Shot("jw_04_light_1_on", on1, V(4f, 4.5f, 27f), V(24f, 3f, 42f), 66f);
            Shot("jw_05_carts", backing, V(22f, 9.5f, 41f), V(28f, 4.4f, 56f), 66f);
            Shot("jw_06_light_2_on", on2, V(18f, 9f, 57f), V(14f, 8f, 72f), 70f);
            Shot("jw_07_grindstones", 1.0, V(31f, 13.5f, 72f), V(18f, 8f, 96f), 66f);
            Shot("jw_08_light_3_on", on3, V(-4f, 13f, 92f), V(16f, 13f, 106f), 70f);
            // Prism 1's round as if under way: a wrong frame tipped, the right one's lamp lit; prism 2 untouched.
            var tipped = new bool[PrismFrames.Frames];
            tipped[(prisms.RightOf(0) + 1) % PrismFrames.PerPrism] = true;
            prisms.PretendForPicture(tipped, new[] { true, false });
            Shot("jw_09_prism_1_from_light_3s_landing", 1.0, V(B.Land3.x, B.PolishY + 3.2f, B.Land3.z - 3f), V(B.Prism1.x, B.ShelfY - .5f, B.ShelfZ0 - 1f), 66f);
            Shot("jw_09b_prism_1_from_above", 1.0, V(12f, 26f, 104f), V(26f, 15f, 119f), 60f);
            Shot("jw_10_prism_2_from_the_shelf", 1.0, V(29.5f, B.ShelfY + 3.2f, 127.5f), V(10f, B.StandY, 131f), 66f);
            Shot("jw_10b_prism_2_and_the_crown", 1.0, V(27f, 28f, 119f), V(10f, 19f, 131f), 60f);
            prisms.PretendForPicture(null, null);
            Shot("jw_11_pawn_eye_at_the_entry", 1.5, V(.5f, 1.1f, .5f), V(-6f, .5f, 10f), 70f);
            // What a rider's camera sees from a light: 6 m back along it from 8 m in, 1.2 m up, looking 10 m on.
            foreach (var beam in beams)
            {
                var way = beam.Way;
                Vector3 at = way.Point(Mathf.Min(8f, way.Length * .4f), out Vector3 dir), on = way.Point(Mathf.Min(way.Length, Mathf.Min(8f, way.Length * .4f) + 10f), out _);
                Shot("jw_12_riding_light_" + (beam.Index + 1), 1.0, at - dir * 6f + Vector3.up * 1.2f, on, CamFov + T.WidenFov);
                // 12-21: where it ends, the standing hoop, from before it and aside.
                Vector3 end = way.Point(Mathf.Max(0f, way.Length - 2f), out Vector3 last);
                Vector3 flat = new Vector3(last.x, 0f, last.z).normalized, aside = Vector3.Cross(Vector3.up, flat);
                Shot("jw_15_light_" + (beam.Index + 1) + "_ends_in_its_hoop", 1.0, end - flat * 4.5f + aside * 2.5f + Vector3.up * 1.2f, end + flat * 1f, 62f);
            }
            // 12-21: the dust pits' ground (a mesh, deep) under the sieves and beside the claws' causeway.
            Shot("jw_16_pit_1_under_the_sieves", 1.5, V(-4f, 7f, .8f), V(-17f, -7f, 7f), 66f);
            Shot("jw_16b_pit_2_beside_the_causeway", 1.5, V(-22f, 7f, 10f), V(-29f, -7f, 22f), 66f);
            // The polishing arms: from a rider's camera 8 m before each (its pad coming back to the middle), and from the side.
            foreach (var arm in frame.GetComponentsInChildren<PolishArm>(true))
            {
                var way = arm.Way;
                float s = arm.S;
                Vector3 at = way.Point(Mathf.Max(0f, s - 8f), out Vector3 dir), on = way.Point(s, out Vector3 dirOn);
                Vector3 side = Vector3.Cross(Vector3.up, dirOn).normalized;
                double t = T.ArmT * T.Mod(.4 - T.ArmPhase[arm.Index], 1.0);
                Shot("jw_13_arm_" + (arm.Index + 1) + "_from_the_light", t, at - dir * 6f + Vector3.up * 1.2f, on, CamFov + T.WidenFov);
                Shot("jw_14_arm_" + (arm.Index + 1) + "_from_the_side", t, on + side * 9f + Vector3.up * 2.5f, on + Vector3.up * .8f, 60f);
            }
            for (int i = 0; i < pathShots.Count; i++)
                ShotFrom("jw_cam_" + (i + 1).ToString("00") + "_" + Ascii(pathShots[i].beat), 1.0, pathShots[i].eye, pathShots[i].turn, CamFov);
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(sun.gameObject);
        }

        static string Ascii(string beat)
        {
            switch (beat)
            {
                case B.BeatSieves: return "sieves";
                case B.BeatClaws: return "claws";
                case B.BeatPedestal: return "pedestal";
                case B.BeatCarts: return "carts";
                case B.BeatMirror: return "mirror";
                case B.BeatStones: return "grindstones";
                case B.BeatLoop: return "chain_loop";
                case B.BeatPrism1: return "prism_1";
                case B.BeatPrism2: return "prism_2";
                case B.BeatCrown: return "crown_stand";
                default: return "beat";
            }
        }

        static void Shot(string name, double time, Vector3 eye, Vector3 target, float fieldOfView, bool roof = true)
        {
            Vector3 e = frame.TransformPoint(eye);
            ShotFrom(name, time, e, Quaternion.LookRotation(frame.TransformPoint(target) - e, Vector3.up), fieldOfView, roof);
        }

        static void ShotFrom(string name, double time, Vector3 eye, Quaternion turn, float fieldOfView, bool roof = true)
        {
            var roofGroup = frame.Find(B.RoofName);
            if (roofGroup != null) roofGroup.gameObject.SetActive(roof);
            try { ShotTaken(name, time, eye, turn, fieldOfView); }
            finally { if (roofGroup != null) roofGroup.gameObject.SetActive(true); }
        }

        static void ShotTaken(string name, double time, Vector3 eye, Quaternion turn, float fieldOfView)
        {
            // The lines of light leave out their stretch near this camera, as near the game's (LightLine).
            LightLine.Eye = eye;
            try
            {
                Pose(time);
                foreach (var line in frame.GetComponentsInChildren<LightLine>(true)) line.PoseNow();
            }
            finally { LightLine.Eye = null; }
            const int width = 1600, height = 900;
            camera.transform.SetPositionAndRotation(eye, turn);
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

    // The workshop in Play Mode for 15 s, offline (the obstacle clock is the scene's time): every mover woken kinematic and
    // where the clock puts it, and stand-ins (StandIn: a body that can be driven, hit, thrown, put elsewhere and carried
    // through the air - IMachineCarry, following where it is carried) where each device should or should not reach them:
    // in light 1 over its plate (carried along the light to the landing, no teleport), in light 2 holding Shift (faster),
    // two in light 3 - one clicking, one beside it (shoved out of the light, into the vat), on claw 1's pile (caught when it
    // shuts, carried over the pit and let go there) and just beside claw 2's (left alone), just west of cart 1's loading
    // place (pushed off the lip on each way back), in prism 1's right ring (carried to the shelf) and in a wrong one
    // (carried into its frame, which tips 0.6 s later and pours them out), and two more in light 2 put in when its
    // polishing arm will be in the middle as they pass it: one rides the middle (knocked out into the vat), one goes to
    // the other side of the pad with A / D like a player (rides on). The ones in lights 2 and 3 are put in at the clock
    // times (PlaceAt) when the arms are where each check needs them. No pawn: how a ride feels is for a person.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalJewelWorkshopPlayCheck.RunPlayBatch -logFile <file>
    // Results: Logs/RoyalJewelWorkshopValidation/play.txt.
    [InitializeOnLoad]
    public static class RoyalJewelWorkshopPlayCheck
    {
        const string ActiveKey = "ChessFight.R1123.Jewel.Play", ExitKey = "ChessFight.R1123.Jewel.Exit", BadKey = "ChessFight.R1123.Jewel.Bad";
        const string Folder = "Logs/RoyalJewelWorkshopValidation", Report = "play.txt";
        const double Watch = 15.0, Limit = 300.0;

        static readonly List<string> errors = new List<string>();
        static readonly List<string> failures = new List<string>();
        static GameObject placed;
        static Transform workshop;
        static double began, placedAt;
        static int steps, sieveOff;
        static StandIn rider1, sprinter2, shover3, shoved3, underClaw, besideWay, byCart, underStone, rightDoor, wrongDoor, armHit2, dodger2;
        static JewelBeam beam2, beam3;
        static PolishArm[] arms;
        static double atSprint, atShove, atHit, atDodge;
        static float dodgeTo, padAtCross, sideAtCross;
        static bool dodgeCrossed;
        static PrismFrames prisms;
        static LightRides rides;
        static int wrongFrame;
        static bool wrongFloorGone;

        sealed class StandIn : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable, IMachineCarry
        {
            public float feet;
            public bool moves, sprint, shove;
            public Vector3 steer;
            public int Carries;
            public double FirstCarry = double.NaN, LastCarry = double.NaN;
            public Vector3 LastHips;
            public readonly List<(double at, Vector3 push, float down, bool drop)> Hits = new List<(double, Vector3, float, bool)>();
            public readonly List<(double at, Vector3 velocity)> Launches = new List<(double, Vector3)>();
            public readonly List<(double at, Vector3 to)> Teleports = new List<(double, Vector3)>();
            public readonly List<(double at, Vector3 velocity, Vector3 at3)> Drops = new List<(double, Vector3, Vector3)>();
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation)
            {
                Teleports.Add((ObstacleClock.Now, position));
                if (moves) transform.position = position + Vector3.up * feet;
                Physics.SyncTransforms();
            }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) =>
                Hits.Add((ObstacleClock.Now, push, knockdownSeconds, dropFromWallOrRide));
            public Vector3 LaunchFrom => transform.position + Vector3.down * feet;
            public void Launch(Vector3 velocity) => Launches.Add((ObstacleClock.Now, velocity));
            public bool Carry(Vector3 hips, Vector3 velocity, Vector3 facing, float lean)
            {
                if (Carries == 0) FirstCarry = ObstacleClock.Now;
                Carries++;
                LastCarry = ObstacleClock.Now;
                LastHips = hips;
                if (moves) { transform.position = hips; Physics.SyncTransforms(); }
                return true;
            }
            public void Drop(Vector3 velocity) => Drops.Add((ObstacleClock.Now, velocity, transform.position));
            public Vector3 CarryMove => steer;
            public bool CarrySprint(float dt) => sprint;
            public bool CarryShove => shove;
            public double Ridden => Drops.Count > 0 && !double.IsNaN(FirstCarry) ? Drops[0].at - FirstCarry : double.NaN;
        }

        static StandIn Place(string name, Transform parent, Vector3 localPosition, float height = 1.2f, bool moves = false)
        {
            var go = new GameObject("R1123 stand-in " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition + Vector3.up * (height * .5f + .05f);
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            var s = go.AddComponent<StandIn>();
            s.feet = height * .5f + .05f;
            s.moves = moves;
            return s;
        }

        static RoyalJewelWorkshopPlayCheck()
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
            if (value.Length > 0) Debug.Log("[RoyalJewelWorkshop] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Jewel Workshop (Play)", false, 218)]
        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1123 royal jewel workshop in Play (" +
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
                placed = null; workshop = null; prisms = null; rides = null;
                steps = sieveOff = 0;
                rider1 = sprinter2 = shover3 = shoved3 = underClaw = besideWay = byCart = underStone = rightDoor = wrongDoor = armHit2 = dodger2 = null;
                beam2 = beam3 = null;
                arms = null;
                atSprint = atShove = atHit = atDodge = double.PositiveInfinity;
                dodgeTo = 0f;
                padAtCross = sideAtCross = float.NaN;
                dodgeCrossed = false;
                wrongFrame = -1; wrongFloorGone = false;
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
            // Unity's own search index at the start of a batch run (UnityEditor.Search.SearchInit), not the workshop.
            if (stack != null && stack.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup")) return;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) errors.Add(condition + "\n" + stack);
        }

        // A stand-in in a jewel's light over its plate: `along` m out from the jewel, `side` m to the light's right.
        static StandIn InLight(JewelBeam beam, string name, float along, float side)
        {
            Vector3 way = beam.MouthWay(0.0), right = Vector3.Cross(Vector3.up, way).normalized;
            Vector3 at = new Vector3(beam.Jewel.x, beam.Plate.y, beam.Jewel.z) + way * along + right * side;
            return Place(name, workshop, at, 1.2f, true);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (placed == null)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalJewelWorkshopValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    workshop = placed.transform.Find(RoyalJewelWorkshopSection.ContentName + "/" + B.FrameName);
                    rides = workshop.GetComponent<LightRides>();
                    var beams = placed.GetComponentsInChildren<JewelBeam>();
                    arms = placed.GetComponentsInChildren<PolishArm>();
                    foreach (var beam in beams)
                    {
                        if (beam.Index == JewelBeam.Pedestal) rider1 = InLight(beam, "riding light 1", 1.9f, 0f);
                        if (beam.Index == JewelBeam.Swinging) beam2 = beam;
                        if (beam.Index == JewelBeam.Loop) beam3 = beam;
                    }
                    // When to put the others in (the arms' clock): the sprinter clear of light 2's pad; the clicker (bumped to
                    // about 0.45 m left by the one beside it) clear of both of light 3's; then, one after the other, two who
                    // meet light 2's pad in the middle - one stays there, one dodges.
                    double now0 = ObstacleClock.Now + .1;
                    atSprint = PlaceAt(beam2, JoinS(beam2, 1.9f, 0f), T.SprintV, 0f, false, now0);
                    atShove = PlaceAt(beam3, JoinS(beam3, 1.5f, -.3f), T.RideV, -.45f, false, now0);
                    atHit = PlaceAt(beam2, JoinS(beam2, 1.9f, 0f), T.RideV, 0f, true, atSprint + 1.2);
                    atDodge = PlaceAt(beam2, JoinS(beam2, 1.9f, 0f), T.RideV, 0f, true, atHit + 1.2);
                    Log("      put in at clock " + F(atSprint) + " s (sprinter, light 2), " + F(atShove) + " s (clicker and the one beside it, light 3), " +
                        F(atHit) + " s (middle of light 2), " + F(atDodge) + " s (dodger, light 2)");
                    underClaw = Place("standing still under claw 1", workshop, V(T.ClawX, B.YardY, T.ClawZ[0]), 1.2f, true);
                    besideWay = Place("0.8 m beside the causeway, by claw 2", workshop, V(T.CauseX1 + .8f, B.YardY, T.ClawZ[1]), 1.2f, true);
                    // Just west of cart 1's west face at its loading place (the lip is 0.6 m behind): in the way of its south post,
                    // and one between the posts who is lower than the stone hangs (12-25: it pushes what it touches).
                    byCart = Place("by cart 1's loading place", workshop, V(B.StripX0 + .6f, B.SawY, T.CartZ[0] - T.CartDepth * .5f + .15f));
                    underStone = Place("between cart 1's posts", workshop, V(B.StripX0 + .6f, B.SawY, T.CartZ[0]), T.CartClear - .2f);
                    return;
                }
                if (rightDoor == null)
                {
                    // After the section's Start (the seed's right frames): in prism 1's right ring and a wrong one.
                    prisms = placed.GetComponentInChildren<PrismFrames>();
                    int right = prisms.RightOf(0);
                    wrongFrame = (right + 1) % PrismFrames.PerPrism;
                    rightDoor = Place("in prism 1's right ring", workshop, V(B.ShelfFrameX[right], B.PolishY, B.Rings1Z), 1.2f, true);
                    wrongDoor = Place("in prism 1's wrong ring", workshop, V(B.ShelfFrameX[wrongFrame], B.PolishY, B.Rings1Z), 1.2f, true);
                    return;
                }
                PutIn();
                Sample();
                if (Time.timeAsDouble - placedAt < Watch || ObstacleClock.Now < atDodge + 4.0) return;
                Judge();
            }
            catch (Exception e)
            {
                Log("FAIL  P0 run: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                failures.Add("P0");
            }
            Stop();
        }

        // Where along `beam`'s way one put in by InLight (`along`, `side`) joins it (LightRides.Begin).
        static float JoinS(JewelBeam beam, float along, float side)
        {
            Vector3 way = beam.MouthWay(0.0), right = Vector3.Cross(Vector3.up, way).normalized;
            Vector3 hips = new Vector3(beam.Jewel.x, beam.Plate.y, beam.Jewel.z) + way * along + right * side + Vector3.up * (1.2f * .5f + .05f);
            return Mathf.Min(beam.Way.Nearest(hips, out _), Mathf.Min(T.JoinMax, beam.Way.Length * .5f));
        }

        // The clock time from `after` to put one in `beam`'s light so that, riding from `s0` at `speed`, `side` m across, it
        // passes the arms over that light in the middle of the clock's best stretch for it: every pad as far from it as can
        // be (miss), or the first pad on it (hit) - over a quarter second either way (when it is put in, when it joins).
        const double JoinDelay = .02;
        static double PlaceAt(JewelBeam beam, float s0, float speed, float side, bool hit, double after)
        {
            var reach = new List<(int k, float t)>();
            foreach (var a in arms)
                if (a.Beam == beam) reach.Add((a.Index, T.RideReach(s0, a.S, speed)));
            reach.Sort((x, y) => x.t.CompareTo(y.t));
            if (reach.Count == 0) return after;
            double best = after;
            float bestScore = float.NegativeInfinity;
            for (double t = after; t < after + T.ArmT; t += .02)
            {
                float worst = float.PositiveInfinity;
                for (double d = -.25; d <= .2501; d += .05)
                    for (int i = 0; i < (hit ? 1 : reach.Count); i++)
                    {
                        float m = Mathf.Abs(side - T.ArmSide(reach[i].k, t + JoinDelay + reach[i].t + d)) - T.ArmHit;
                        worst = Mathf.Min(worst, hit ? -m : m);
                    }
                if (worst > bestScore + 1e-4f) { bestScore = worst; best = t; }
            }
            return best;
        }

        static void PutIn()
        {
            double now = ObstacleClock.Now;
            if (sprinter2 == null && now >= atSprint) { sprinter2 = InLight(beam2, "sprinting in light 2", 1.9f, 0f); sprinter2.sprint = true; }
            if (shover3 == null && now >= atShove)
            {
                shover3 = InLight(beam3, "clicking in light 3", 1.5f, -.3f);
                shover3.shove = true;
                shoved3 = InLight(beam3, "beside the clicker in light 3", 2.1f, .4f);
            }
            if (armHit2 == null && now >= atHit) armHit2 = InLight(beam2, "riding light 2's middle as its pad swings through", 1.9f, 0f);
            if (dodger2 == null && now >= atDodge) dodger2 = InLight(beam2, "dodging light 2's pad with A / D", 1.9f, 0f);
        }

        // The dodger, like a player: about 0.75 s before the arm it looks where the pad will be as it passes and steers to the
        // other side, 1.1 m out (A / D: CarryMove); where the pad and the dodger were as it passed are kept for P20.
        static void Dodge(double now)
        {
            if (dodger2 == null || dodger2.Carries == 0 || dodger2.Drops.Count > 0) return;
            PolishArm arm = null;
            foreach (var a in arms) if (a.Beam == beam2) arm = a;
            var way = beam2.Way;
            Vector3 hips = workshop.InverseTransformPoint(dodger2.transform.position);
            float s = way.Nearest(hips, out _);
            Vector3 on = way.Point(s, out Vector3 dir), right = Vector3.Cross(Vector3.up, dir).normalized;
            float side = Vector3.Dot(hips - on, right);
            if (dodgeTo == 0f && arm.S - s < 9f) dodgeTo = T.ArmSide(arm.Index, now + (arm.S - s) / T.RideV) >= 0f ? -1.1f : 1.1f;
            dodger2.steer = dodgeTo != 0f && Mathf.Abs(dodgeTo - side) > .1f ? workshop.TransformDirection(right * Mathf.Sign(dodgeTo - side)) : Vector3.zero;
            if (!dodgeCrossed && s >= arm.S)
            {
                dodgeCrossed = true;
                padAtCross = T.ArmSide(arm.Index, now);
                sideAtCross = side;
            }
        }

        static void Sample()
        {
            steps++;
            double now = ObstacleClock.Now;
            Dodge(now);
            var sieve = placed.GetComponentsInChildren<SwingingSieve>()[0];
            Vector2 rest = T.SieveAt(sieve.Line, sieve.Index);
            float x = workshop.InverseTransformPoint(sieve.transform.position).x - rest.x, best = float.PositiveInfinity;
            // (The movers step in FixedUpdate: compare with the clock up to 0.06 s back; line 1 swings along -x.)
            for (double d = 0; d <= .06; d += .005) best = Mathf.Min(best, Mathf.Abs(x + T.SieveShift(sieve.Index, now - d)));
            if (best > .03f) sieveOff++;
            if (wrongFrame >= 0 && !prisms.FloorCollider(wrongFrame).enabled) wrongFloorGone = true;
        }

        // Where a stand-in was set down, in the workshop's frame.
        static Vector3 Down(StandIn s) => s.Drops.Count > 0 ? workshop.InverseTransformPoint(s.Drops[0].at3) : V(float.NaN, float.NaN, float.NaN);

        static void Judge()
        {
            double now = ObstacleClock.Now;
            Log("");
            Log("== After " + F(Time.timeAsDouble - placedAt) + " s in Play (clock " + F(now) + " s, " + steps + " frames)");
            var movers = placed.GetComponentsInChildren<RampartMover>();
            int loose = 0;
            foreach (var m in movers) if (!m.GetComponent<Rigidbody>().isKinematic) loose++;
            Check("P1 every mover woken kinematic (5 sieves, 3 carts)", movers.Length == 8 && loose == 0, movers.Length + " movers, " + loose + " not kinematic");
            Check("P2 sieve 1-1 where the clock puts it", sieveOff == 0, sieveOff + " frames off over " + steps);

            Log("");
            Log("== Riding the lights (no teleport)");
            var beams = placed.GetComponentsInChildren<JewelBeam>();
            JewelBeam Beam(int index) { foreach (var b in beams) if (b.Index == index) return b; return null; }
            var b1 = Beam(JewelBeam.Pedestal);
            float plain = T.RideSeconds(b1.Way.Length);
            bool landed1 = rider1.Drops.Count == 1 && (Down(rider1) - (b1.Landing + Vector3.up * T.HipsUp)).magnitude < 1.2f && rider1.Teleports.Count == 0;
            Check("P11 light 1 carries whoever steps in along it to the landing (" + F(plain) + " s by the numbers from the jewel)",
                  landed1 && rider1.Carries > 20 && rider1.Ridden > .5 * plain && rider1.Ridden < 1.3 * plain,
                  Rides(rider1) + "; set down at " + Down(rider1).ToString("0.0") + ", the landing " + b1.Landing.ToString("0.0"));
            var b2 = Beam(JewelBeam.Swinging);
            float at12 = T.RideSeconds(b2.Way.Length);
            bool landed2 = sprinter2.Drops.Count == 1 && (Down(sprinter2) - (b2.Landing + Vector3.up * T.HipsUp)).magnitude < 1.2f;
            Check("P12 Shift in light 2 is faster than riding it (" + F(at12) + " s at 12 m/s from the jewel)",
                  landed2 && sprinter2.Ridden < at12 - .3 && rides.SprintSeconds > .5f, Rides(sprinter2) + "; sprinted " + F(rides.SprintSeconds) + " s in all");
            var b3 = Beam(JewelBeam.Loop);
            bool shoverLanded = shover3.Drops.Count == 1 && (Down(shover3) - (b3.Landing + Vector3.up * T.HipsUp)).magnitude < 1.5f;
            bool shovedOut = shoved3.Drops.Count == 1 && (Down(shoved3) - (b3.Landing + Vector3.up * T.HipsUp)).magnitude > 5f && b3.FellOut >= 1;
            Check("P13 a click in light 3 shoves the rider beside it out of the light; the clicker rides on to the landing",
                  shoverLanded && shovedOut && rides.Shoves >= 1, "clicker: " + Rides(shover3) + "; beside it: " + Rides(shoved3) + "; shoves " + rides.Shoves + ", bumps " + rides.Bumps);

            Log("");
            Log("== The polishing arms");
            PolishArm arm2 = null;
            foreach (var a in arms) if (a.Beam == b2) arm2 = a;
            var way2 = b2.Way;
            bool knocked = false;
            string how = Rides(armHit2);
            if (armHit2.Drops.Count == 1)
            {
                Vector3 at = Down(armHit2), local = workshop.InverseTransformDirection(armHit2.Drops[0].velocity);
                float s = way2.Nearest(at, out _);
                way2.Point(s, out Vector3 dir);
                Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
                float along = Vector3.Dot(local, dir), aside = Vector3.Dot(local, side);
                knocked = Mathf.Abs(s - arm2.S) < 1f && along < T.RideV * T.FallKeep + .5f && Mathf.Abs(aside) > T.ArmKnockV - 1f && armHit2.Teleports.Count == 0;
                how += "; let go " + F(s) + " m along (the arm at " + F(arm2.S) + "), " + F(along) + " m/s on along it, " + F(aside) + " m/s aside";
            }
            Check("P19 light 2's polishing arm knocks the rider it meets in the middle out of the light (its speed along it gone, aside into the vat)",
                  knocked && rides.ArmKnocks >= 1, how + "; arm knocks " + rides.ArmKnocks);
            bool dodged = dodger2.Drops.Count == 1 && (Down(dodger2) - (b2.Landing + Vector3.up * T.HipsUp)).magnitude < 1.6f && dodgeCrossed
                          && Mathf.Abs(padAtCross) < T.ArmHit && Mathf.Abs(sideAtCross - padAtCross) >= T.ArmHit;
            Check("P20 A / D past the pad: one who steers to its other side rides on to the landing, where one in the middle was knocked out",
                  dodged, Rides(dodger2) + "; passed the arm " + F(sideAtCross) + " m across, the pad " + F(padAtCross) + " m");

            Log("");
            Log("== The claws and the cart");
            Vector3 let = V(T.ClawDropX, (float)Claws.HighY - T.ClawHang, T.ClawZ[0]);
            bool caught = underClaw.Carries > 10 && underClaw.Drops.Count == 1 && (Down(underClaw) - let).magnitude < .8f && underClaw.Drops[0].velocity.magnitude < .5f;
            Check("P14 claw 1 comes over whoever stands still on the causeway, catches them, carries them over pit 2 and lets go there",
                  caught, Rides(underClaw) + "; let go at " + Down(underClaw).ToString("0.0") + " (over the pit " + let.ToString("0.0") + ")");
            Check("P15 claw 2 leaves one beside the causeway alone", besideWay.Carries == 0 && besideWay.Drops.Count == 0, Rides(besideWay));
            int pushes = byCart.Hits.Count;
            bool west = byCart.Hits.TrueForAll(h => h.push.x < -1f && h.down > 0f);
            var rounds = new HashSet<long>();
            foreach (var h in byCart.Hits) rounds.Add(T.CartRound(0, h.at));
            Check("P16 cart 1 pushes whoever is in its post's way west off the lip on its way back (from 6 s), once a pass",
                  pushes >= 1 && west && rounds.Count == pushes, Hits(byCart));
            Check("P16b and passes over one between its posts, under the stone", underStone.Hits.Count == 0, Hits(underStone));

            Log("");
            Log("== Prism 1's branches");
            int right = prisms.RightOf(0);
            bool putRight = rightDoor.Drops.Count == 1 && rightDoor.Teleports.Count == 0 && (Down(rightDoor) - (prisms.Landing(right) + Vector3.up * T.HipsUp)).magnitude < 1.5f;
            Check("P17 prism 1's right ring carries its rider along the branch to the north shelf and lights its frame's lamp", putRight && prisms.Lit(0) && rightDoor.Hits.Count == 0,
                  Rides(rightDoor) + "; set down at " + Down(rightDoor).ToString("0.0") + "; lit " + prisms.Lit(0));
            bool inFrame = wrongDoor.Drops.Count == 1 && (Down(wrongDoor) - (prisms.FrameFloor(wrongFrame) + Vector3.up * T.HipsUp)).magnitude < .6f;
            bool poured = inFrame && wrongDoor.Hits.Count >= 1 && wrongDoor.Hits[0].at - wrongDoor.Drops[0].at > T.TipS - .1 && wrongDoor.Hits[0].push.z < -1f;
            Check("P18 a wrong ring carries its rider into its frame, which tips 0.6 s later and pours them out over the gap; the frame stays tipped",
                  inFrame && poured && wrongFloorGone && prisms.Tipped(wrongFrame), Rides(wrongDoor) + "; " + Hits(wrongDoor) + "; floor gone " + wrongFloorGone);
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check("P8 errors logged in Play", errors.Count == 0, errors.Count.ToString());
        }

        static string Hits(StandIn s)
        {
            var parts = new List<string>();
            foreach (var h in s.Hits) parts.Add("clock " + F(h.at) + " s push " + h.push.ToString("0.0") + (h.down > 0f ? " down " + F(h.down) + " s" : ""));
            return s.Hits.Count + " hits" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "");
        }

        static string Rides(StandIn s)
        {
            var parts = new List<string>();
            if (s.Carries > 0) parts.Add("carried " + s.Carries + " steps from clock " + F(s.FirstCarry) + " s");
            foreach (var d in s.Drops) parts.Add("set down at clock " + F(d.at) + " s (" + F(s.Ridden) + " s carried) moving " + d.velocity.ToString("0.0"));
            foreach (var t in s.Teleports) parts.Add("put at clock " + F(t.at) + " s to " + t.to.ToString("0.0"));
            foreach (var l in s.Launches) parts.Add("thrown at clock " + F(l.at) + " s " + l.velocity.ToString("0.0"));
            return parts.Count > 0 ? string.Join(", ", parts) : "nothing";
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
