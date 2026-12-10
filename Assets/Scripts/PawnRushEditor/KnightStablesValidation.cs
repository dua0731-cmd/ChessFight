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
using B = ChessFight.PawnRush.KnightStablesBuilder;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush.Editor
{
    // Checks for the knight stables' grey box (나이트 마구간, R1064), in Edit mode only: the prefab built by
    // KnightStablesBuilder in a scratch scene, the section checks (SectionValidator), what is there, which faces can be held
    // (a ray at each face the design climbs and at walls that must not be), where each climb's top-out lands
    // (RagdollPawn.TryStartTopOut's probe), floors that come and go with the clock, the clock's functions at their marked
    // times, and pictures with every device where the shared clock has it (IRampartPreview, IStablesPicture). Nobody runs the
    // course here: whether a pawn can ride a training knight, dive under a neck or pick a calm knight is for a person.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.KnightStablesValidation.RunBatch -logFile <file>
    //         (Tools/Run-KnightStables.ps1 does it on a copy of the project)
    // Results: Logs/KnightStablesValidation/stables.txt and *.png.
    public static class KnightStablesValidation
    {
        const string Folder = "Logs/KnightStablesValidation", Report = "stables.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Early_1-4_KnightStables.prefab";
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
            if (value.Length > 0) Debug.Log("[KnightStables] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name + ": " + detail);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Knight Stables (Edit)", false, 211)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1064 knight stables checks (" +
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
            var stables = go.GetComponent<KnightStablesSection>();
            var section = go.GetComponent<PawnRushSection>();
            if (stables == null || section == null) { Check("E0 prefab", false, "no KnightStablesSection or PawnRushSection"); return; }
            B.Build(stables);
            frame = go.transform;
            var content = frame.Find(KnightStablesSection.ContentName);
            Physics.SyncTransforms();

            Log("");
            Log("== The section checks (SectionValidator)");
            var notes = new List<string>();
            var errors = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("      " + n);
            foreach (var e in errors) Log("      error: " + e);
            Check("E1 section checks", errors.Count == 0, errors.Count + " errors");
            Check("E1 entry and exit", section.EntryLocal.position == Vector3.zero && section.ExitLocal.position == new Vector3(0f, B.TowerY, B.ExitZ),
                  Vs(section.EntryLocal.position) + " -> " + Vs(section.ExitLocal.position));

            Log("");
            Log("== What is there");
            void Count<TC>(string what, int expected) where TC : Component
            {
                int n = content.GetComponentsInChildren<TC>(true).Length;
                Check("E2 " + what, n == expected, n + " (expected " + expected + ")");
            }
            Count<StallNeck>("stretching knights", T.NeckX.Length);
            Count<HayPiles>("hay piles", 1);
            Count<HayHatches>("hay hatches", 1);
            Count<TrainingKnight>("training knights (the 5 v 5 set at every crowd size)", 3);
            Count<ForgeChimneys>("forge chimneys", 1);
            Count<TackWall>("tack wall", 1);
            Count<BuckingKnights>("bucking knights", 1);
            Count<CourseCheckpoint>("checkpoints", 6);
            Count<ProgressPath>("progress path", 1);
            var hay = content.GetComponentInChildren<HayPiles>();
            var hatches = content.GetComponentInChildren<HayHatches>();
            var chimneys = content.GetComponentInChildren<ForgeChimneys>();
            var tack = content.GetComponentInChildren<TackWall>();
            var bucking = content.GetComponentInChildren<BuckingKnights>();
            Check("E3 the devices' parts", hay.Piles == 2 && hatches.Count == 4 && chimneys.Count == 3 && tack.Count == 15 && bucking.Rows == 5,
                  hay.Piles + " piles, " + hatches.Count + " hatches, " + chimneys.Count + " chimneys, " + tack.Count + " straps, " + bucking.Rows + " rows");
            float hatchIn = .5f * T.HatchL;
            Check("E4 heights (the user's 12-10: a 4.5 m tack wall)", Mathf.Abs(B.TowerY - B.RoofY - 4.5f) < .01f && Mathf.Abs(B.RowH * T.TackRows - 4.5f) < .01f,
                  "roof " + F(B.RoofY) + ", tower " + F(B.TowerY) + ", " + T.TackRows + " rows of " + F(B.RowH) + " m");

            Log("");
            Log("== Faces: held or not (a ray at each, every device where the clock has it)");
            Pose(3.5);   // the necks in, the hatches shut, every strap hung but (1,4) and (0,2)
            float h1 = T.HatchZ[0] + hatchIn;
            Face("H1 a harness strap (middle column, row 2) from the catwalk", V(35f, 8.3f, 80.5f), Vector3.forward, true);
            Face("H2 a stall's ladder (under hatch 1) from its hole", V(-36.8f, 4f, h1 + .4f), Vector3.right, true);
            Face("H3 the hay stair's first column", V(-35f, .3f, B.Pile1Z - .6f), Vector3.forward, true);
            Face("H4 a sweep's ladder (chimney 1) from the gutter", V(31.5f, 5f, T.ChimneyZ[0]), Vector3.right, true);
            Face("N1 the tower's south face beside the tack", V(31.5f, 9f, 80f), Vector3.forward, false);
            Face("N2 a stall's wall (under hatch 1)", V(-35f, 3.5f, T.HatchZ[0]), Vector3.right, false);
            Face("N3 the loft's hay stack beside the walkway", V(-35f, 7.5f, 40f), Vector3.left, false);
            Face("N4 the east wing's west roof beside a ladder (60 degrees)", V(31.5f, 5f, T.ChimneyZ[0] + 2f), Vector3.right, false);
            Face("N5 the ditch's north side from the ditch", V(0f, -1.5f, 51f), Vector3.forward, false);
            Face("N6 a bucking row's barbed wire (the user, 12-10)", V(T.RowsX[1] + 1f, 12.8f, 97f), Vector3.right, false);
            Face("N7 a bucking knight's rump (its body fills the lane: the way is over its back)", V(T.RowsX[2] + B.KnBackX0 - .6f, 11.8f, 95.9f), Vector3.right, false);
            Face("N8 a stretching knight's neck (pulled in, body-high in its half-door's notch) from the aisle", V(-6f, .9f, 11f), Vector3.forward, false);
            Face("N9 the gatehouse's wall from the yard", V(0f, 4f, 87f), Vector3.forward, false);
            Face("N10 the east wing's yard wall", V(25f, 2f, 60f), Vector3.right, false);
            Face("N11 the south bar's north wall from the aisle", V(-20f, 3f, 11f), Vector3.forward, false);
            Face("N12 a stall's half-door from the aisle", V(-20f, .5f, 11f), Vector3.forward, false);
            Pose(1.0);
            Face("N13 a training knight's neck", V(-6f, 2f, 54f), Vector3.forward, false);
            Pose(7.0);   // strap (1,1) lifted away (5.95 .. 9.95 s)
            Face("N14 a lifted strap's place (middle column, row 2)", V(35f, 8.3f, 80.5f), Vector3.forward, false);
            // N15: the hands' broom handles (from the head on the walkway up to the hand on the west stack) pass nothing - the
            // stack's top edge is cut back for them (the user, 12-10), wherever the broom is in its sweep.
            {
                int crossed = 0;
                string through = "";
                for (int i = 0; i < T.HatchZ.Length; i++)
                    for (int e = 0; e < 2; e++)
                    {
                        float z1 = T.HatchZ[i] - T.HatchL * .5f, zHead = e == 0 ? z1 - T.SweepL - .3f : z1 - .2f;
                        Vector3 a0 = V(B.WalkX0 + 2f, B.LoftY + .24f, zHead), a1 = V(B.WalkX0 + 2f - 3.65f, B.WingTop + 1.14f, zHead - .9f);
                        Vector3 p0 = Vector3.Lerp(a0, a1, .06f), p1 = Vector3.Lerp(a0, a1, .9f);
                        if (Physics.Linecast(frame.TransformPoint(p0), frame.TransformPoint(p1), out var hitH, ~0, QueryTriggerInteraction.Ignore))
                        { crossed++; through += " " + hitH.collider.name + " at " + Vs(frame.InverseTransformPoint(hitH.point)); }
                    }
                Check("N15 the brooms' handles pass clear of the west hay stack (cut at 45 degrees)", crossed == 0, crossed + " of " + 2 * T.HatchZ.Length + " handles through something" + through);
            }

            Log("");
            Log("== Top-outs (where the climb over each face's top lands)");
            Pose(5.0);   // the top strap of the middle column hung again
            TopOut("T1 the tack wall onto the tower", V(35f, B.TowerY - .3f, 81.2f), Vector3.forward, B.TowerY, .2f);
            TopOut("T2 a stall's ladder onto the loft walkway", V(-36.8f, B.LoftY - .3f, h1 + .4f), Vector3.right, B.LoftY, .2f);
            TopOut("T3 a sweep's ladder onto the ridge catwalk", V(33.4f, B.RoofY - .3f, T.ChimneyZ[0]), Vector3.right, B.RoofY, .2f);
            TopOut("T4 the hay stair's fourth column (the three below taken)", V(-35f, 1.9f, 16.6f), Vector3.forward, 4f * T.BaleH, .2f);

            Log("");
            Log("== Floors that come and go (a ray down)");
            Pose(4.5);
            Under("F1 hatch 1 shut: its lid", V(-35f, B.LoftY + 2f, T.HatchZ[0]), B.LoftY);
            Pose(2.0);
            Under("F2 hatch 1 open: the stall's hay below", V(-35f, B.LoftY + 2f, T.HatchZ[0]), B.StallHay);
            Pose(10.0);
            Under("F3 the hay stair's second column taken: the aisle's floor", V(-35f, 3f, B.Pile1Z + 1.35f), 0f);
            Pose(3.5);
            Under("F4 the hay stair's second column there", V(-35f, 3f, B.Pile1Z + 1.35f), 2f * T.BaleH);
            Under("F5 the ditch's floor", V(0f, 2f, 50f), B.DitchY);
            Under("F6 a bucking knight's back (horse-high, the user 12-10)", V(T.RowsX[1] - .2f, 14.5f, 95.6f), B.TowerY + B.KnBackH);
            Under("F7 a bucking knight's mounting block, top step", V(T.RowsX[1] + B.KnBackX1 + .2f, 14.5f, 95.5f), B.TowerY + B.KnBackH * B.KnBlockSteps / (B.KnBlockSteps + 1f));
            Check("F8 no floor beside a bucking knight: the stall partitions leave " + F(B.KnLaneHalfZ - B.KnBackHalfZ) + " m at each side",
                  B.KnLaneHalfZ - B.KnBackHalfZ <= .2f, "lane " + F(2f * B.KnLaneHalfZ) + " m, horse " + F(2f * B.KnBackHalfZ) + " m");

            Log("");
            Log("== Moves (the clock's functions at their marked times)");
            Check("M1 neck 1: snorting at 0.2 s, out at 1.0 s, in at 3.5 s", T.Neck(0, .2) < 0f && Mathf.Abs(T.Neck(0, 1.0) - 1f) < .01f && T.Neck(0, 3.5) == 0f,
                  F(T.Neck(0, .2)) + " / " + F(T.Neck(0, 1.0)) + " / " + F(T.Neck(0, 3.5)));
            Check("M2 the lower pile: none taken at 5 s, three at 10 s, the third held up at 10.9 s",
                  T.HayMissing(0, 5.0) == 0 && T.HayMissing(0, 10.0) == 3 && T.HayColumn(0, 2, 10.9, out _) == 2,
                  T.HayMissing(0, 5.0) + " / " + T.HayMissing(0, 10.0) + " / state " + T.HayColumn(0, 2, 10.9, out _));
            Check("M3 hatch 1: creaking at 0.3 s, sweeping at 1.3 s, shut at 4 s",
                  T.Hatch(0, .3, out _) == 1 && T.Hatch(0, 1.3, out _) == 3 && T.Hatch(0, 4.0, out _) == 0,
                  T.Hatch(0, .3, out _) + " / " + T.Hatch(0, 1.3, out _) + " / " + T.Hatch(0, 4.0, out _));
            float landS = T.KnFlag + T.KnLeap;
            int phaseS = T.Ride(0, landS + .01, -1, out Vector3 onS, out _), phaseW = T.Ride(0, double.NegativeInfinity, -1, out Vector3 onN, out _);
            T.Ride(0, T.KnFlag + T.KnLeap * .5, -1, out Vector3 top, out _);
            Check("M4 training knight 1: waits on its north pad until ridden; on its south pad after the leap, 2.5 m up half way",
                  phaseW == 0 && (new Vector2(onN.x, onN.z) - T.PadNorth[0]).magnitude < .01f && phaseS == 3 && (new Vector2(onS.x, onS.z) - T.PadSouth[0]).magnitude < .01f
                  && Mathf.Abs(top.y - T.KnHop) < .01f, "waiting: phase " + phaseW + " at " + Vs(onN) + "; ridden: phase " + phaseS + " at " + Vs(onS) + ", half way " + Vs(top));
            Leap(out float side, out float down, out float up);
            // M11 - M14: the stray (the user, 12-10) - one knight of three a round (knight 1, 2 or 3 by the round's seed), a
            // different spot of the ten every ride.
            int[] wild = new int[3], spots = new int[T.Stray.Length];
            for (int sd = 1; sd <= 600; sd++) wild[T.WildKnight(sd)]++;
            int repeats = 0, minSpots = int.MaxValue;
            for (int sd = 1; sd <= 20; sd++)
                for (int ride = 1, last = -1; ride <= 100; ride++)
                {
                    int sp = T.WildSpot(sd, ride, last);
                    if (sp == last) repeats++;
                    spots[sp]++;
                    last = sp;
                }
            foreach (int c in spots) minSpots = Mathf.Min(minSpots, c);
            bool evenWild = true;
            foreach (int k in wild) evenWild &= k > 150 && k < 250;
            Check("M11 the stray: over 600 rounds each knight about a third; over 2000 rides every one of the " + T.Stray.Length + " spots, never the same twice running",
                  evenWild && minSpots > 120 && repeats == 0, "knights " + string.Join(", ", wild) + ", spots " + string.Join(", ", spots) + ", repeats " + repeats);
            bool northBank = true, clear = true;
            string where = "";
            foreach (var sp in T.Stray)
            {
                float r = (sp - new Vector2(0f, 50f)).magnitude, toPads = float.MaxValue;
                foreach (var pad in T.PadSouth) toPads = Mathf.Min(toPads, (sp - pad).magnitude);
                foreach (var pad in T.PadNorth) clear &= Mathf.Abs(sp.x - pad.x) > B.Pad * .5f + B.KnStepD * .5f || Mathf.Abs(sp.y - pad.y) > B.Pad * .5f + B.KnStepD * .5f;
                Vector3 cp3 = new Vector3(33f, B.RoofY, 45.5f);
                northBank &= sp.y > B.RingZ && r - B.KnStepD * .5f > B.RingR + 1f && Mathf.Abs(sp.x) + B.KnStepD * .5f < B.EastX0 - 1f
                             && sp.y + B.KnStepD * .5f < B.BridgeZ0 - 3f && toPads > 10f && (new Vector2(cp3.x, cp3.z) - sp).magnitude > 25f;
                bool sand = Physics.Raycast(frame.TransformPoint(new Vector3(sp.x, 3f, sp.y)), Vector3.down, out var hit, 4f) && Mathf.Abs(frame.InverseTransformPoint(hit.point).y) < .05f;
                clear &= sand && !Physics.CheckBox(frame.TransformPoint(new Vector3(sp.x, 1.6f, sp.y)), new Vector3(B.KnStepD * .5f, 1.5f, B.KnStepD * .5f), frame.rotation, ~0, QueryTriggerInteraction.Ignore);
                where += " (" + F(sp.x) + ", " + F(sp.y) + ") r " + F(r) + ", " + F(toPads) + " m from a south pad;";
            }
            Check("M12 the stray spots: in the north yard outside the ring (the user's picture), back the way the riders came - never over the ditch toward the next checkpoint", northBank, where);
            Check("M13 the stray spots: open ground, clear of the north pads, the hay, walls and fences", clear, where);
            // M15: rounds played out by the rules (the user, 12-10: the stray drawn again in the round, its odds worked out):
            // riders get on a free knight at random about every 4 s; the stray knight is drawn again whenever a stray comes
            // home - a knight drawn while out on an ordinary ride strays from its next.
            {
                var rng = new System.Random(7);
                int[] strayBy = new int[3];
                int rides = 0, strayN = 0, afterHome = 0, afterHomeStray = 0, drawsAll = 0, sameAgain = 0;
                for (int sd = 1; sd <= 300; sd++)
                {
                    double t = 0;
                    double[] free = new double[3], back = new double[3];
                    bool[] away = new bool[3], justHome = new bool[3];
                    int draws = 0, lastWild = T.WildKnight(sd, 0);
                    var freeNow = new List<int>();
                    for (int n = 0; n < 80; n++)
                    {
                        t += -4.0 * Math.Log(1.0 - rng.NextDouble());
                        while (true)
                        {
                            for (int k = 0; k < 3; k++)
                                if (away[k] && back[k] <= t)
                                {
                                    away[k] = false; justHome[k] = true; draws++; drawsAll++;
                                    int w = T.WildKnight(sd, draws);
                                    if (w == lastWild) sameAgain++;
                                    lastWild = w;
                                }
                            freeNow.Clear();
                            for (int k = 0; k < 3; k++) if (free[k] <= t) freeNow.Add(k);
                            if (freeNow.Count > 0) break;
                            t = Math.Min(free[0], Math.Min(free[1], free[2]));
                        }
                        int pick = freeNow[rng.Next(freeNow.Count)];
                        bool strays = T.WildKnight(sd, draws) == pick;
                        rides++;
                        if (justHome[pick]) { afterHome++; if (strays) afterHomeStray++; justHome[pick] = false; }
                        if (strays) { strayBy[pick]++; strayN++; away[pick] = true; back[pick] = t + T.KnRide; }
                        free[pick] = t + T.KnRide + T.KnRest;
                    }
                }
                bool evenBy = true;
                foreach (int c in strayBy) evenBy &= c > .27f * strayN && c < .40f * strayN;
                float pRide = (float)strayN / rides, pHome = (float)afterHomeStray / Mathf.Max(1, afterHome), pSame = (float)sameAgain / Mathf.Max(1, drawsAll);
                Check("M15 the stray in a round (300 rounds of 80 rides, riders at random): each knight strays about a third of the times; the one just home strays again about a third",
                      evenBy && pHome > .25f && pHome < .42f && pSame > .28f && pSame < .39f,
                      "stray rides by knight " + string.Join(", ", strayBy) + " of " + strayN + "; a ride strays " + F(100f * pRide) + "%; the knight just home strays on its next ride "
                      + F(100f * pHome) + "% (" + afterHomeStray + " of " + afterHome + "); a draw keeps the same knight " + F(100f * pSame) + "% of " + drawsAll + " draws");
            }
            T.Shake(T.KnStandS * .37f, out float shX, out float shZ, out float shHop);
            Check("M14 a straying knight rocks on its spot", Mathf.Abs(shX) + Mathf.Abs(shZ) > 4f, "tilt " + F(shX) + " / " + F(shZ) + " deg, hop " + F(shHop) + " m");

            Check("M5 the leap's pull on a rider (R1064: 3 s, 2.5 m)", side < .8f * 9.81f && down < 9.81f,
                  "sideways at most " + F(side / 9.81f) + " g, downwards " + F(down / 9.81f) + " g (riders lift off at 1 g), upwards " + F(up / 9.81f) + " g");
            Check("M6 chimney 1: glowing at 0.3 s, sparks at 0.8 s, quiet at 2 s", T.Chimney(0, .3) == 1 && T.Chimney(0, .8) == 2 && T.Chimney(0, 2.0) == 0,
                  T.Chimney(0, .3) + " / " + T.Chimney(0, .8) + " / " + T.Chimney(0, 2.0));
            var turns = new HashSet<int>();
            for (int c = 0; c < T.TackCols; c++)
                for (int r = 0; r < T.TackRows; r++) turns.Add(T.TackTurn(c, r));
            Check("M7 the tack: every hook its own turn, strap (2,5) hooked at 0.3 s and away at 2 s",
                  turns.Count == 15 && T.Tack(1, 4, .3) == 1 && T.Tack(1, 4, 2.0) == 2 && T.Tack(1, 4, 5.0) == 0,
                  turns.Count + " turns, " + T.Tack(1, 4, .3) + " / " + T.Tack(1, 4, 2.0) + " / " + T.Tack(1, 4, 5.0));
            int[] lane0 = new int[bucking.Rows];
            for (int seed = 1; seed <= 400; seed++)
            {
                bucking.Draw(seed);
                for (int r = 0; r < bucking.Rows; r++) if (bucking.CalmLane(r) == 0) lane0[r]++;
            }
            bool even = true;
            foreach (int k in lane0) even &= k > 160 && k < 240;
            Check("M8 the calm knights over 400 seeds: each lane about half", even, string.Join(", ", lane0) + " of 400 on the south lane");
            bucking.Draw(1);
            for (int l = 0; l < 2; l++)
            {
                var land = bucking.Landing(2, l);
                Check("M9 a thrown rider's landing (row 3, lane " + (l + 1) + "): on the deck, between the row behind's mounting block and the next row's rump",
                      land.x - (T.RowsX[1] + B.KnBlockX) > .45f && T.RowsX[0] + B.KnBackX0 - land.x > .45f && land.x < B.BridgeX1 - .5f && Physics.Raycast(frame.TransformPoint(land + Vector3.up * 2f), Vector3.down, out var deck, 3f)
                      && Mathf.Abs(frame.InverseTransformPoint(deck.point).y - B.TowerY) < .05f, Vs(land));
            }

            // M10: an upset knight half a buck after its throw lifts its rump - its body, the floor of its back with it.
            bucking.PretendForPicture(0, true, false, T.KickBuck * .5f, 20.0);
            bucking.PosePicture(20.0);
            var lifted = bucking.transform.GetChild(0 * 2 + (1 - bucking.CalmLane(0))).Find("KS bucking knight body").GetComponent<Collider>();
            Physics.SyncTransforms();
            float rumpTop = frame.InverseTransformPoint(lifted.bounds.max).y, rumpWant = B.TowerY + B.KnBackH + .8f;
            Check("M10 a bucking knight lifts its rump (half a buck after a throw)", rumpTop > rumpWant, "its body's top " + F(rumpTop) + " m (standing " + F(B.TowerY + B.KnBackH) + ")");
            bucking.PretendForPicture(0, false, false, 0f, 20.0);
            bucking.PosePicture(20.0);

            Pictures(content, bucking);
            Object.DestroyImmediate(go);
        }

        // The most a rider standing on a training knight is pulled through a leap: sideways, and the downward and upward
        // pulls (by the knight's acceleration; a rider lifts off at 1 g down).
        static void Leap(out float side, out float down, out float up)
        {
            side = down = up = 0f;
            const double dt = .01;
            double t0 = T.KnFlag;
            for (double t = t0; t <= t0 + T.KnLeap; t += dt)
            {
                T.Ride(0, t - dt, -1, out Vector3 a, out _);
                T.Ride(0, t, -1, out Vector3 b, out _);
                T.Ride(0, t + dt, -1, out Vector3 c, out _);
                Vector3 acc = (a - 2f * b + c) / (float)(dt * dt);
                side = Mathf.Max(side, new Vector2(acc.x, acc.z).magnitude);
                down = Mathf.Max(down, -acc.y);
                up = Mathf.Max(up, acc.y);
            }
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Every device (and its pictures) where the clock has it at `time`.
        static void Pose(double time)
        {
            foreach (var p in frame.GetComponentsInChildren<IRampartPreview>(true)) p.Preview(time);
            foreach (var p in frame.GetComponentsInChildren<IStablesPicture>(true)) p.PosePicture(time);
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

        static void Pictures(Transform content, BuckingKnights bucking)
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
            Shot("ks_01_overview", 6.5, V(72f, 78f, -48f), V(0f, 3f, 55f), 50f);
            Shot("ks_02_stall_aisle", 1.0, V(2f, 2.2f, 11f), V(-20f, 1.2f, 11f), 70f);
            Shot("ks_03_hay_stair", 11.0, V(-31.5f, 4.8f, 8.5f), V(-35f, 2f, 19f), 70f);
            Shot("ks_04_loft_hatches", 2.6, V(-35f, 9.2f, 30.5f), V(-35f, 6f, 45f), 65f);
            Shot("ks_17_broom_hands_over_the_cut_stack", 2.0, V(-33.2f, 9.8f, 32f), V(-38.5f, 9.6f, 48f), 60f);
            // The training knights as if knight 1 had been got on at 4 s and knight 2 at 1 s (knight 3 waits).
            var trainers = content.GetComponentsInChildren<TrainingKnight>();
            foreach (var tk in trainers) tk.UseSeed(2);
            trainers[0].PretendRide(4.0, -1);
            trainers[1].PretendRide(1.0, -1);
            Shot("ks_05_training_ring", 6.5, V(-24f, 14f, 76f), V(2f, 1f, 50f), 60f);
            Shot("ks_06_ring_from_above_stomp_shadow", 7.3, V(0f, 40f, 28f), V(0f, 0f, 52f), 55f);
            Shot("ks_07_forge_roof_sparks", .9, V(35f, 9.4f, 44.5f), V(35f, 7.5f, 62f), 65f);
            Shot("ks_08_tack_wall", 2.0, V(35f, 8.6f, 74f), V(35f, 9.5f, 82f), 60f);
            // The stray (the user, 12-10): under seed 2, its knight on its first ride, shaking 40% into its stand.
            foreach (var tk in trainers) tk.PretendRide(double.NegativeInfinity, -1);
            int wildK = T.WildKnight(2), firstSpot = T.WildSpot(2, 1, -1);
            trainers[wildK].PretendRide(0.0, firstSpot);
            Vector2 fs = T.Stray[firstSpot];
            Shot("ks_16_stray_knight_shaking", T.KnFlag + T.KnLeap + T.KnStandS * .4, V(fs.x - 10f, 9f, fs.y - 12f), V(fs.x, 1f, fs.y), 60f);
            trainers[wildK].PretendRide(double.NegativeInfinity, -1);
            // The ten stray spots (the user, 12-10: "다양하게 무작위로"), marked from above.
            var marks = new List<GameObject>();
            foreach (var sp in T.Stray)
            {
                var mark = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(mark.GetComponent<Collider>());
                mark.transform.SetParent(frame, false);
                mark.transform.localPosition = V(sp.x, .05f, sp.y);
                mark.transform.localScale = V(B.KnStepD, .05f, B.KnStepD);
                mark.GetComponent<Renderer>().sharedMaterial = trainers[0].GetComponentInChildren<Renderer>().sharedMaterial;
                marks.Add(mark);
            }
            Shot("ks_18_stray_spots_from_above", 1.0, V(0f, 62f, 50f), V(0f, 0f, 75f), 62f);
            foreach (var mark in marks) Object.DestroyImmediate(mark);
            // The bridge as if the first rows had been tried: row 1's bucking knight rearing just after a throw, its calm one
            // crossed; row 2's calm one crossed.
            bucking.PretendForPicture(0, true, true, .45f, 10.0);
            bucking.PretendForPicture(1, false, true, 0f, 10.0);
            Shot("ks_09_bridge_rows", 10.0, V(40.5f, 16.5f, 97f), V(14f, 12.5f, 97f), 60f);
            Shot("ks_10_bridge_from_above", 10.0, V(23f, 32f, 84f), V(22f, 11.5f, 97f), 55f);
            Shot("ks_13_bucking_knight_rump_up", 10.0, V(37f, 16f, 104f), V(32f, 12.5f, 96f), 55f);
            Shot("ks_15_horse_heads_along_the_row", 10.0, V(36.5f, 15.6f, 94.6f), V(14f, 13f, 95.6f), 60f);
            Shot("ks_14_horse_and_saddle_from_the_strip", 10.0, V(31.4f, 15.4f, 96.4f), V(26.6f, 13f, 95.5f), 65f);
            Shot("ks_11_gatehouse_exit", 10.0, V(12f, 16f, 92f), V(0f, 12f, 106f), 60f);
            Shot("ks_12_yard_from_the_gatehouse", 6.5, V(0f, 18f, 104f), V(0f, 0f, 40f), 70f);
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

    // The stables in Play Mode for 13.6 s, offline (the obstacle clock is the scene's time): every mover woken kinematic and
    // where the clock puts it, the hay columns', hatch lids' and straps' colliders switched on time, and stand-ins
    // (StandIn: a body that can be driven, hit and thrown) where each device should or should not reach them - in front of a
    // neck and on the aisle's far side, on a hay column's spot, before a hatch, on a training knight and on the pad it lands
    // on, on the catwalk before a chimney, on a strap the groom lifts, on a bucking knight's saddle and a calm one's. Still
    // nobody runs it.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.KnightStablesPlayCheck.RunPlayBatch -logFile <file>
    // Results: Logs/KnightStablesValidation/play.txt.
    [InitializeOnLoad]
    public static class KnightStablesPlayCheck
    {
        const string ActiveKey = "ChessFight.R1064.Stables.Play", ExitKey = "ChessFight.R1064.Stables.Exit", BadKey = "ChessFight.R1064.Stables.Bad";
        const string Folder = "Logs/KnightStablesValidation", Report = "play.txt";
        const double Watch = 13.6, Limit = 300.0;

        static readonly List<string> errors = new List<string>();
        static readonly List<string> failures = new List<string>();
        static GameObject placed;
        static double began, placedAt;
        static int steps, hayMismatch, lidMismatch, strapMismatch;
        static StandIn neck, farSide, hayspot, hatch, rider, onPad, chimney, strap, bucker, calmRider, strayRider;
        static int straySeed, straySpot;
        static double ridersAt;
        static Vector3 strayAt;
        static bool strayLanded;
        static readonly double[] firstRide = new double[3];
        static int firstSpot;
        static int buckRow, calmRow;
        static double buckerAt;

        // A stand-in for a pawn: the devices look for a character (ICharacterDriver) that can be hit (IHitReceiver) or thrown
        // (ILaunchable); this one only notes what it is given. Its feet are `feet` under its centre.
        sealed class StandIn : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable
        {
            public float feet;
            public readonly List<(double at, Vector3 push, float down, bool drop)> Hits = new List<(double, Vector3, float, bool)>();
            public readonly List<(double at, Vector3 from, Vector3 velocity)> Throws = new List<(double, Vector3, Vector3)>();
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation) { }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) =>
                Hits.Add((ObstacleClock.Now, push, knockdownSeconds, dropFromWallOrRide));
            public Vector3 LaunchFrom => transform.position + Vector3.down * feet;
            public void Launch(Vector3 velocity) => Throws.Add((ObstacleClock.Now, LaunchFrom, velocity));
        }

        static StandIn Place(string name, Transform parent, Vector3 localPosition, float height = 1.6f)
        {
            var go = new GameObject("R1064 stand-in " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            var s = go.AddComponent<StandIn>();
            s.feet = height * .5f;
            return s;
        }

        static KnightStablesPlayCheck()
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
            if (value.Length > 0) Debug.Log("[KnightStables] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Knight Stables (Play)", false, 212)]
        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1064 knight stables in Play (" +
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
                placed = null; steps = hayMismatch = lidMismatch = strapMismatch = 0;
                neck = farSide = hayspot = hatch = rider = onPad = chimney = strap = bucker = calmRider = strayRider = null;
                strayLanded = false;
                firstRide[0] = firstRide[1] = firstRide[2] = double.NaN;
                firstSpot = -2;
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
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KnightStablesValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    var at = placed.transform;
                    // Neck 1 (x -6, from the north stalls) strikes 0.5 s into each 4 s; out it reaches z 10.2, so z 9.5 is
                    // the aisle's far side.
                    // A body (0.2 - 1.4 m): the neck comes out at it, not over it (the user, 12-10).
                    neck = Place("in front of neck 1", at, V(-6f, .8f, 11.5f), 1.2f);
                    farSide = Place("on the aisle's far side from neck 1", at, V(-6f, .8f, 9.5f), 1.2f);
                    // The lower pile's third column comes back at 10.5 s (held 0.8 s, falls 0.6 s): on its spot, on the floor.
                    hayspot = Place("on the third hay column's spot", at, V(-35f, .8f, B.Pile1Z + 2.25f));
                    // In front of hatch 1 (the broom's 1.5 m): swept at 1.2 and 2.4 s of each 6 s.
                    hatch = Place("in front of hatch 1", at, V(-35f, B.LoftY + .8f, T.HatchZ[0] - T.HatchL * .5f - .7f));
                    // On training knight 1's south pad, 1.2 m from the middle (stomped as it lands; its rider gets on later).
                    onPad = Place("on training knight 1's south pad", at, V(T.PadSouth[0].x + 1.2f, .8f, T.PadSouth[0].y));
                    // On the catwalk before chimney 1 (sparks 0.6 .. 1.3 s of each 3.2 s).
                    chimney = Place("on the catwalk before chimney 1", at, V(35f, B.RoofY + .8f, T.ChimneyZ[0]));
                    // On strap (2,2) - the middle column's second - lifted at 5.95 s; no other strap's lift reaches it then
                    // (the third row's, lifted at 11.2 s, shakes off from 8.65 m up).
                    strap = Place("hanging on strap (2,2)", at, V(35f, B.RoofY + 1.5f * B.RowH, B.TowerZ0 - .4f), .5f);
                    return;
                }
                if (bucker == null)
                {
                    // After the section's Start (the seed's calm lanes): on row 1's bucking knight's saddle, on row 2's calm one.
                    var bucking = placed.GetComponentInChildren<BuckingKnights>();
                    buckRow = 0; calmRow = 1;
                    int buckLane = 1 - bucking.CalmLane(buckRow), calmLane = bucking.CalmLane(calmRow);
                    BuckingKnights.WalkZ(buckLane, out float b0, out float b1);
                    BuckingKnights.WalkZ(calmLane, out float c0, out float c1);
                    float top = B.TowerY + B.KnBackH + .82f;
                    bucker = Place("on row 1's bucking knight", placed.transform, V(T.RowsX[buckRow], top, (b0 + b1) * .5f), 1.6f);
                    calmRider = Place("on row 2's calm knight", placed.transform, V(T.RowsX[calmRow], top, (c0 + c1) * .5f), 1.6f);
                    buckerAt = ObstacleClock.Now;
                    // The training knights (the user, 12-10): a seed under which knight 3 is this round's stray; a stand-in
                    // gets on knight 1 (to be carried over the ditch, and its pad's stand-in stomped) and one on knight 3
                    // (to be shaken off on its first stray spot); knight 2 is left alone (it is to wait).
                    var trainers = placed.GetComponentsInChildren<TrainingKnight>();
                    for (straySeed = 1; straySeed < 1000; straySeed++) if (T.WildKnight(straySeed) == 2) break;
                    straySpot = T.WildSpot(straySeed, 1, -1);
                    foreach (var tk in trainers) tk.UseSeed(straySeed);
                    rider = Place("riding training knight 1", trainers[0].transform, V(1f, B.KnTop + .8f, 0f));
                    strayRider = Place("riding training knight 3 (straying)", trainers[2].transform, V(-1f, B.KnTop + .8f, 0f));
                    ridersAt = Time.timeAsDouble;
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

        // Each frame: the colliders that come and go against the clock (one step's grace).
        static void Sample()
        {
            steps++;
            double now = ObstacleClock.Now, before = now - .05;
            if (strayRider != null)
            {
                // The stand-ins never get off: each knight rides again after its rest - these are its first ride's.
                var trainers = placed.GetComponentsInChildren<TrainingKnight>();
                for (int k = 0; k < 3; k++) if (trainers[k].Rides == 1 && double.IsNaN(firstRide[k])) firstRide[k] = trainers[k].RideAt;
                var knight3 = trainers[2];
                if (knight3.Rides == 1)
                {
                    firstSpot = knight3.Spot;
                    if (knight3.Phase(now) == 3) { strayAt = placed.transform.InverseTransformPoint(knight3.transform.position); strayLanded = true; }
                }
            }
            var hay = placed.GetComponentInChildren<HayPiles>();
            var columns = hay.GetComponentsInChildren<Collider>(true);
            for (int k = 0; k < columns.Length && k < 2 * T.HayLoose; k++)
            {
                bool there = hay.State(k / T.HayLoose, k % T.HayLoose, now) == 0, thereBefore = hay.State(k / T.HayLoose, k % T.HayLoose, before) == 0;
                if (columns[k].enabled != there && columns[k].enabled != thereBefore) hayMismatch++;
            }
            var hatches = placed.GetComponentInChildren<HayHatches>();
            var lids = hatches.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < lids.Length && i < hatches.Count; i++)
            {
                bool shut = hatches.State(i, now) <= 1, shutBefore = hatches.State(i, before) <= 1;
                if (lids[i].enabled != shut && lids[i].enabled != shutBefore) lidMismatch++;
            }
            var tack = placed.GetComponentInChildren<TackWall>();
            var straps = tack.GetComponentsInChildren<Collider>(true);
            for (int k = 0; k < straps.Length && k < tack.Count; k++)
            {
                bool hung = tack.State(k, now) != 2, hungBefore = tack.State(k, before) != 2;
                if (straps[k].enabled != hung && straps[k].enabled != hungBefore) strapMismatch++;
            }
        }

        static void Judge()
        {
            double now = ObstacleClock.Now;
            var frame = placed.transform;
            Log("");
            Log("== After " + F(Time.timeAsDouble - placedAt) + " s in Play (clock " + F(now) + " s, " + steps + " frames)");
            var movers = placed.GetComponentsInChildren<RampartMover>();
            int loose = 0;
            foreach (var m in movers) if (!m.GetComponent<Rigidbody>().isKinematic) loose++;
            Check("P1 every mover woken kinematic (6 necks, 3 training knights)", movers.Length == 9 && loose == 0, movers.Length + " movers, " + loose + " not kinematic");
            var knight = placed.GetComponentsInChildren<TrainingKnight>()[0];
            Vector3 kp = frame.InverseTransformPoint(knight.transform.position), want = knight.Base(now);
            Check("P2 training knight 1 where its ride puts it", (kp - want).magnitude < .3f, kp.ToString("0.00") + " (ride " + want.ToString("0.00") + ")");
            var neck1 = placed.GetComponentsInChildren<StallNeck>()[0];
            float nz = frame.InverseTransformPoint(neck1.transform.position).z, nwant = B.AisleZ1 - T.NeckReach * neck1.Out(now);
            Check("P3 neck 1 where the clock puts it", Mathf.Abs(nz - nwant) < .3f, "z " + F(nz) + " (clock " + F(nwant) + ")");
            Check("P4 the hay columns on time", hayMismatch == 0, hayMismatch + " mismatches over " + steps + " frames");
            Check("P5 the hatch lids on time", lidMismatch == 0, lidMismatch + " mismatches over " + steps + " frames");
            Check("P6 the straps on time", strapMismatch == 0, strapMismatch + " mismatches over " + steps + " frames");

            Log("");
            Log("== The stand-ins");
            Check("P10 neck 1 knocks down whoever is in front of it, once a stretch",
                  Once(neck, T.NeckCycle, T.NeckAt[0], 3, h => h.down > 0f && h.push.z < 0f), Hits(neck));
            Check("P11 the aisle's far side is clear of neck 1", farSide.Hits.Count == 0, Hits(farSide));
            Check("P12 a bale thrown back knocks down whoever is on its spot (about 11.5 s)",
                  hayspot.Hits.Count == 1 && hayspot.Hits[0].down > 0f && hayspot.Hits[0].at > 11.2 && hayspot.Hits[0].at < 12.0, Hits(hayspot));
            Check("P13 the broom sweeps whoever is before hatch 1 towards it, once a stroke (no knockdown)",
                  hatch.Hits.Count >= 3 && hatch.Hits.TrueForAll(h => h.down == 0f && h.push.z > 0f) && Distinct(hatch, t => T.HatchStroke(0, t)), Hits(hatch));
            Check("P14 a rider on training knight 1 is not stomped", rider.Hits.Count == 0, Hits(rider));
            var trainersP = placed.GetComponentsInChildren<TrainingKnight>();
            double landK1 = firstRide[0] + T.KnFlag + T.KnLeap;
            Check("P15 whoever stands on the pad training knight 1 lands on is stomped outwards (" + F(landK1) + " s)",
                  onPad.Hits.Count == 1 && onPad.Hits[0].down > 0f && onPad.Hits[0].push.x > 0f && Math.Abs(onPad.Hits[0].at - landK1) < .2, Hits(onPad));
            Vector3 k2 = frame.InverseTransformPoint(trainersP[1].transform.position);
            double again = trainersP[0].Rides >= 2 ? trainersP[0].RideAt - firstRide[0] : double.PositiveInfinity;
            Check("P21 the training knights go only when got on: knights 1 and 3 set off once ridden " + F(T.KnMount) + " s (again only after the ride and "
                  + F(T.KnRest) + " s rest), knight 2 (no rider) waits on its north pad",
                  trainersP[0].Rides >= 1 && trainersP[2].Rides >= 1 && trainersP[1].Rides == 0 && firstRide[0] - ridersAt >= T.KnMount - .03
                  && again >= T.KnRide + T.KnRest - .03 && (new Vector2(k2.x, k2.z) - T.PadNorth[1]).magnitude < .05f,
                  "rides " + trainersP[0].Rides + " / " + trainersP[1].Rides + " / " + trainersP[2].Rides + ", knight 1 set off " + F(firstRide[0] - ridersAt)
                  + " s after its rider got on, again " + F(again) + " s after that; knight 2 at " + F(k2.x) + ", " + F(k2.z));
            Check("P16 chimney 1's sparks sweep the catwalk west, once a gust",
                  chimney.Hits.Count >= 3 && chimney.Hits.TrueForAll(h => h.down > 0f && h.push.x < 0f) && Distinct(chimney, t => T.ChimneyGust(0, t)), Hits(chimney));
            Check("P17 whoever hangs on strap (2,2) is let go when the groom lifts it (5.95 s), and only then",
                  strap.Hits.Count == 1 && strap.Hits[0].drop && Math.Abs(strap.Hits[0].at - 5.95) < .2, Hits(strap));
            var bucking = placed.GetComponentInChildren<BuckingKnights>();
            bool aimed = bucker.Throws.Count > 0;
            string landings = "";
            foreach (var t in bucker.Throws)
            {
                Vector3 land = Lands(frame.InverseTransformPoint(t.from), frame.InverseTransformDirection(t.velocity));
                Vector3 meant = bucking.Landing(buckRow, 1 - bucking.CalmLane(buckRow));
                aimed &= Mathf.Abs(land.x - meant.x) < .4f && Mathf.Abs(land.z - meant.z) < .4f;
                if (landings.Length < 200) landings += " " + land.ToString("0.0");
            }
            Check("P18 row 1's bucking knight throws its rider back onto the strip behind, and is upset",
                  aimed && bucking.Upset(buckRow) && bucker.Throws[0].at - buckerAt >= T.KickSettle - .03,
                  bucker.Throws.Count + " throws, the first " + F(aimed ? bucker.Throws[0].at - buckerAt : -1) + " s after getting on, landing" + landings);
            var knight3 = trainersP[2];
            double strayLand = firstRide[2] + T.KnFlag + T.KnLeap;
            bool onSpot = strayLanded && firstSpot == straySpot && (new Vector2(strayAt.x, strayAt.z) - T.Stray[straySpot]).magnitude < .3f, dropped = strayRider.Hits.Count > 0;
            foreach (var h in strayRider.Hits) dropped &= h.drop && h.down > 0f && h.at >= strayLand - .05 && h.at <= strayLand + T.KnStandS + .05;
            Check("P20 the straying knight (seed " + straySeed + ") lands on its stray spot " + (straySpot + 1) + " in the north yard and shakes its rider off, holds let go",
                  onSpot && dropped && knight3.Shakes > 0 && knight3.StrayReturns >= 1 && knight3.Draws >= 1,
                  "at " + F(strayAt.x) + ", " + F(strayAt.z) + "; " + strayRider.Hits.Count + " bucks on the rider (landing " + F(strayLand) + " s): " + Hits(strayRider) + "; home again, the stray drawn again " + knight3.Draws + " time(s): now knight " + (knight3.WildIndex + 1));
            Check("P19 row 2's calm knight carries its rider and is crossed", calmRider.Throws.Count == 0 && bucking.Proven(calmRow) && !bucking.Upset(calmRow),
                  calmRider.Throws.Count + " throws, crossed " + bucking.Proven(calmRow) + ", upset " + bucking.Upset(calmRow));
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check("P8 errors logged in Play", errors.Count == 0, errors.Count.ToString());
        }

        // Where a throw from `from` (section frame) with `velocity` comes down on the bridge's deck.
        static Vector3 Lands(Vector3 from, Vector3 velocity)
        {
            float g = -Physics.gravity.y, dy = from.y - B.TowerY;
            float t = (velocity.y + Mathf.Sqrt(velocity.y * velocity.y + 2f * g * dy)) / g;
            return new Vector3(from.x + velocity.x * t, B.TowerY, from.z + velocity.z * t);
        }

        // At least `least` hits, each as `ok` says, none two in the same cycle (`start` + k `cycle`).
        static bool Once(StandIn s, float cycle, float start, int least, Predicate<(double at, Vector3 push, float down, bool drop)> ok) =>
            s.Hits.Count >= least && s.Hits.TrueForAll(ok) && Distinct(s, t => (long)Math.Floor((t - start) / cycle));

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
