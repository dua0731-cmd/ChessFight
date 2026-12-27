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
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush.Editor
{
    // Checks for the royal clock tower's grey box (왕실 시계탑, R1078 design v0.2, R1082), in Edit mode only: the prefab built
    // by RoyalClockTowerBuilder in a scratch scene, the section checks (SectionValidator), what is there, which faces can
    // be held (a ray at each face the design climbs or hangs from and at faces that must not be), where the climbs' top-outs
    // land (RagdollPawn.TryStartTopOut's probe: the oil store's roof, the louvres' sill, the 1.2 m beams), the floors under
    // the way, the clock's functions at their marked times, and pictures with every device where the shared clock has it
    // (IRampartPreview, ITowerPicture). Nobody runs the course here: whether a pawn keeps its feet on a winding drum, hangs
    // through the bell's ring or reads the pendulum's beat is for a person.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalClockTowerValidation.RunBatch -logFile <file>
    //         (Tools/Run-RoyalClockTower.ps1 does it on a copy of the project)
    // Results: Logs/RoyalClockTowerValidation/tower.txt and *.png.
    public static class RoyalClockTowerValidation
    {
        const string Folder = "Logs/RoyalClockTowerValidation", Report = "tower.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Mid_2-2_RoyalClockTower.prefab";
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
            if (value.Length > 0) Debug.Log("[RoyalClockTower] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name + ": " + detail);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Clock Tower (Edit)", false, 215)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1082 royal clock tower checks (" +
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
            var tower = go.GetComponent<RoyalClockTowerSection>();
            var section = go.GetComponent<PawnRushSection>();
            if (tower == null || section == null) { Check("E0 prefab", false, "no RoyalClockTowerSection or PawnRushSection"); return; }
            Vector3 saved = section.ExitLocal.position;
            B.Build(tower);
            frame = go.transform.Find(RoyalClockTowerSection.ContentName);
            Physics.SyncTransforms();

            Log("");
            Log("== The section checks (SectionValidator)");
            var notes = new List<string>();
            var errors = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("      " + n);
            foreach (var e in errors) Log("      error: " + e);
            Check("E1 section checks", errors.Count == 0, errors.Count + " errors");
            Vector3 exit = new Vector3(0f, B.ExitY, B.ExitZ);
            Check("E1 entry and exit", section.EntryLocal.position == Vector3.zero && (section.ExitLocal.position - exit).magnitude < .01f,
                  Vs(section.EntryLocal.position) + " -> " + Vs(section.ExitLocal.position));
            Check("E1 the prefab's saved exit is the builder's", (saved - exit).magnitude < .01f, "saved " + Vs(saved));

            Log("");
            Log("== What is there");
            void Count<TC>(string what, int expected) where TC : Component
            {
                int n = frame.GetComponentsInChildren<TC>(true).Length;
                Check("E2 " + what, n == expected, n + " (expected " + expected + ")");
            }
            Count<TowerPendulum>("pendulum", 1);
            Count<WindingDrum>("winding drums", T.Drums);
            Count<TowerOiler>("oiler (taken out 12-20)", 0);
            Count<BellRing>("bell ring", 1);
            Count<LouvreWindow>("louvres", 1);
            Count<ChimeHammers>("noon chime hammers", 1);
            Count<MinuteHand>("minute hand", 1);
            Count<CourseCheckpoint>("checkpoints", 18);
            Count<ProgressPath>("progress path", 1);
            var ring = frame.GetComponentInChildren<BellRing>();
            var hammers = frame.GetComponentInChildren<ChimeHammers>();
            int levers = 0;
            foreach (var c in hammers.GetComponentsInChildren<Collider>(true)) if (c.name == "CT chime lever") levers++;
            Check("E3 the devices' parts", ring.Beams == 7 && hammers.Rows == 5 && levers == 10, ring.Beams + " walked beams, " + hammers.Rows + " rows, " + levers + " levers");
            var kills = new List<string>();
            float sand = -1f, net = -1f, floor = -1f;
            foreach (var k in frame.GetComponentsInChildren<KillVolume>(true))
            {
                kills.Add(k.name);
                if (k.name.Contains("sand")) sand = k.RespawnDelay;
                if (k.name.Contains("net")) net = k.RespawnDelay;
                if (k.name.Contains("clockmakers")) floor = k.RespawnDelay;
            }
            Check("E4 the floors that end a run (deep, the sand 2 s, the net 3.5 s, the clockmakers' floor 1.5 s)",
                  kills.Count == 4 && Mathf.Abs(sand - 2f) < .01f && Mathf.Abs(net - 3.5f) < .01f && Mathf.Abs(floor - 1.5f) < .01f,
                  kills.Count + " - sand " + F(sand) + " s, net " + F(net) + " s, floor " + F(floor) + " s");
            Check("E5 the stair's flights are walked (19.5 degrees at most)", Flights(out string slopes), slopes);
            Check("E6 the dial's drops under the 4.1 m that knocks a pawn down", LedgeDrops(out string drops), drops);
            float jump = .87f, lowestWall = Mathf.Min(B.PorchEave - T.Numeral(4).y + 1.2f, B.GateTop - T.Numeral(3).y);
            Check("E7 the gate tower's walls over a jump from III (14 m + 0.87 m)", B.GateTop > T.Numeral(3).y + jump + .5f && B.GateTop < T.Numeral(2).y + 4.1f,
                  "walls to " + F(B.GateTop) + " m, III at " + F(T.Numeral(3).y) + " m (" + F(lowestWall) + " m over)");

            Log("");
            Log("== Faces: held or not (a ray at each, every device where the clock has it)");
            Pose(1.0);   // the louvres open
            Face("H1 the oiler's ladder 1 from the north platform", V(-8.5f, 11.5f, T.LadderZ[0]), Vector3.left, true);
            Face("H2 the oiler's ladder 2", V(-8.5f, 12.5f, T.LadderZ[1]), Vector3.left, true);
            Face("H3 the west beam's side (hung from through the ring)", V(-12f, B.BeamY - .4f, 30.5f), Vector3.left, true);
            Face("H4 the south beam's side", V(-11f, B.BeamY - .4f, 24.5f), Vector3.back, true);
            Face("H5 the tie beam's side", V(0f, B.BeamY - .4f, 24.5f), Vector3.back, true);
            Face("H6 the louvres while open (clock 1 s)", V(6f, 20f, 20.5f), Vector3.back, true);
            // (12-19) the bearing blocks held from the drums' gaps and their sides ("여기 메시 넣어서 잡기 판정 가능 하게 해")
            Face("H7 bearing block 1 from drum 1's gap", V(T.DrumX, 9f, T.BearingStart(0) - .4f), Vector3.forward, true);
            Face("H8 bearing block 1's east side", V(T.DrumX + 2f, 9f, T.BearingStart(0) + .6f), Vector3.left, true);
            Face("H9 bearing block 2 from drum 3's gap", V(T.DrumX, 9f, T.BearingStart(1) + T.Bearing + .4f), Vector3.back, true);
            Pose(6.0);   // shut
            Face("N1 the louvres while shut (clock 6 s)", V(6f, 20f, 20.5f), Vector3.back, false);
            Pose(1.0);
            Face("N2 the oil store's face between the ladders", V(-8.5f, 11.5f, 52.7f), Vector3.left, false);
            Face("N3 the weight wall from the door's side", V(3f, 2f, 21f), Vector3.left, false);
            Face("N4 a causeway's side from the sand", V(1.3f, -1f, 30f), Vector3.right, false);
            Face("N5 a winding drum's side", V(-3f, T.DrumY, 25f), Vector3.left, false);
            Face("N6 the north platform's face from drum 3", V(-6f, 9.2f, 51f), Vector3.forward, false);
            Face("N7 the north beam's iron housing from the west beam", V(-14f, B.BeamY + .8f, 40f), Vector3.right, false);
            Face("N8 the great bell", V(-12.5f, 16.6f, B.BellZ), Vector3.right, false);
            Face("N9 the dial's wall from XII's ledge", V(0f, 21.5f, 56f), Vector3.back, false);
            Face("N10 numeral I's ledge from the north", V(T.Numeral(1).x, T.Numeral(1).y - .3f, 57.5f), Vector3.back, false);
            Face("N11 the gate tower's south wall from III's height", V(-1f, 14.5f, 57f), Vector3.forward, false);
            Face("N12 the porch's eave from IV's height", V(-5.6f, 11f, 57.2f), Vector3.right, false);
            Face("N13 a chime lever's side", V(0f, B.TopY - .2f, 25.5f), Vector3.right, false);
            Face("N14 a row beam's face from the well", V(0f, B.TopY - .3f, 26.5f), Vector3.forward, false);
            Face("N15 stair flight 1's side", V(-10f, .6f, 21f), Vector3.back, false);
            Face("N16 the clockmakers' rail from the shaft", V(-3.5f, 8.2f, 30f), Vector3.right, false);
            Face("N17 the pendulum's lens", V(0f, T.PivotY - T.Rod, 34f), Vector3.forward, false);
            Face("N18 the bell well's kerb from a lever", V(1f, B.TopY + .6f, 25.5f), Vector3.right, false);
            // 12-20 ("시계탑 앞에 구조물이 통과돼 판정 넣어"): the gate tower's dressed top is solid, not held
            Face("N19 the gate tower's parapet from II's height", V(-1f, 17.8f, 56.6f), Vector3.forward, false);
            Face("N20 a gate tower corner finial", V(-6.5f, 19.4f, B.PorchZ1 + .2f), Vector3.right, false);
            Face("N21 the gate tower's pyramid from above", V(1f, 24f, 59.5f), Vector3.down, false);

            Log("");
            Log("== Top-outs (where the climb over the face's top lands)");
            TopOut("T1 ladder 1 onto the oil store's roof", V(-8.5f, B.LoftY - .3f, T.LadderZ[0]), Vector3.left, B.LoftY, .2f);
            TopOut("T2 ladder 2 onto the oil store's roof", V(-8.5f, B.LoftY - .3f, T.LadderZ[1]), Vector3.left, B.LoftY, .2f);
            TopOut("T3 the louvres onto the window's sill (climbed facing south)", V(6f, B.TopY - .3f, 20.5f), Vector3.back, B.TopY, .2f);
            TopOut("T4 bearing block 1 from the gap", V(T.DrumX, B.DeckY - .3f, T.BearingStart(0) - .4f), Vector3.forward, B.DeckY, .2f);
            TopOut("T4 the west beam's side back onto the 1.2 m beam", V(-12f, B.BeamY - .3f, 30.5f), Vector3.left, B.BeamY, .2f);
            TopOut("T5 the south beam's side back onto the beam", V(-11f, B.BeamY - .3f, 24.5f), Vector3.back, B.BeamY, .2f);

            Log("");
            Log("== Floors under the way (a ray down)");
            Under("F1 the east causeway", V(B.CausewayX, 2f, 30f), 0f);
            Under("F2 the sand between the wall and a causeway", V(1.3f, 2f, 30f), B.SandY);
            Under("F3 stair flight 1, half way", V(-8.375f, 4f, 19f), 1.875f);
            Under("F4 landing A", V(-1.6f, 5f, 20f), B.LandingAY);
            Under("F5 stair flight 2, half way", V(-8.375f, 7.2f, 21.2f), 5.625f);
            Under("F6 the machine room's landing", V(-15f, 9f, 20f), B.MachineY);
            Under("F7 stair flight 3, half way", V(-10.25f, 11f, 19.1f), 8.75f);
            Under("F8 the drums' south platform", V(-5f, 12f, 19f), B.DeckY);
            Under("F9 drum 1's back", V(T.DrumX, 12f, 25f), B.DeckY);
            Under("F10 a bearing block", V(T.DrumX, 12f, T.BearingStart(0) + .6f), B.DeckY);
            Under("F11 the drums' north platform", V(-6f, 12f, 52.7f), B.DeckY);
            Under("F12 the oil store's roof", V(-12f, 15f, 48f), B.LoftY);
            Under("F13 the loft stair, half way", V(-15.3f, 18.5f, 46.5f), 16f);
            Under("F14 the loft stair's head", V(-15.3f, 20f, 38.3f), B.BeamY);
            Under("F15 the west beam", V(-14f, 20f, 30f), B.BeamY);
            Nothing("F16 a scarf gap in the west beam (1.2 m, open to the shaft)", V(-14f, 20f, 27.6f), 8f);
            Under("F17 the louvres' bracket", V(6f, 20f, 20f), B.BeamY);
            Under("F18 the window's sill", V(6f, 23.5f, 17.3f), B.TopY);
            Under("F19 the gap in the top's floor over the louvres: the bracket under it", V(6f, 23f, 18.6f), B.BeamY);
            Under("F20 the top's south walk", V(0f, 23f, 21f), B.TopY);
            Under("F21 a chime lever", V(T.LeverX[0], 23f, 25.5f), B.TopY);
            Under("F22 between a row's levers: the net", V(0f, 23f, 25.5f), B.NetY);
            Under("F23 a row beam", V(0f, 23f, 28.5f), B.TopY);
            Under("F24 the top's north walk", V(0f, 23f, 52.7f), B.TopY);
            Under("F25 the north wall's top over XII", V(0f, 23f, B.Z1 + .25f), B.TopY);
            string[] names = { "XII", "I", "II", "III", "IV", "V" };
            for (int k = 0; k < T.Ledges; k++)
                Under("F26 numeral " + names[k] + "'s ledge", V(T.Numeral(k).x, T.Numeral(k).y + 1.5f, 55.5f), T.Numeral(k).y);
            Under("F27 the bridge's porch", V(-3.4f, 9.5f, 57.2f), B.BridgeY);
            Under("F28 the bridge", V(0f, 9.5f, 68f), B.BridgeY);

            Log("");
            Log("== Moves (the clock's functions at their marked times)");
            Check("M1 the pendulum: 45 degrees east at 1.25 s, through the middle at 2.5 s, 45 west at 3.75 s",
                  Mathf.Abs(T.PendulumAngle(1.25) - 45f) < .01f && Mathf.Abs(T.PendulumAngle(2.5)) < .01f && Mathf.Abs(T.PendulumAngle(3.75) + 45f) < .01f,
                  F(T.PendulumAngle(1.25)) + " / " + F(T.PendulumAngle(2.5)) + " / " + F(T.PendulumAngle(3.75)));
            float over = float.PositiveInfinity, lowest = float.PositiveInfinity;
            for (double t = 0; t < 5.0; t += .002)
            {
                Vector3 bob = T.Bob(t);
                lowest = Mathf.Min(lowest, bob.y - T.BobR);
                // The lens's rim over each point of the causeways' tops.
                for (float x = B.CausewayX - B.CausewayHalf; x <= B.CausewayX + B.CausewayHalf + .001f; x += .05f)
                {
                    float dx = Mathf.Abs(Mathf.Abs(bob.x) - x);
                    if (dx < T.BobR) over = Mathf.Min(over, bob.y - Mathf.Sqrt(T.BobR * T.BobR - dx * dx));
                }
            }
            Check("M2 the lens clears the causeways' tops (it sweeps a pawn, not the stone) and the sand",
                  over > .05f && over < .9f && lowest > B.SandY + .3f, "lowest over a causeway " + F(over) + " m, lowest of all " + F(lowest) + " m (sand " + F(B.SandY) + ")");
            Check("M3 drum 1: winding east at 1 s (1.8 m/s), resting at 4.5 s, jolted west at 5.1 s, the crank's warning at 5.5 s; drum 2 starts 2 s later",
                  T.DrumSide(0, 1.0) == T.RollV && T.DrumSide(0, 4.5) == 0f && T.DrumSide(0, 5.1) == -T.JoltV && T.DrumWarn(0, 5.5) && !T.DrumWinding(1, 1.0) && T.DrumWinding(1, 2.1),
                  F(T.DrumSide(0, 1.0)) + " / " + F(T.DrumSide(0, 4.5)) + " / " + F(T.DrumSide(0, 5.1)) + " / " + T.DrumWarn(0, 5.5) + " / " + T.DrumWinding(1, 1.0) + " " + T.DrumWinding(1, 2.1));
            int o0 = T.Oiler(1.1, out Vector3 down), o1 = T.Oiler(3.0, out _), o2 = T.Oiler(5.0, out Vector3 up), o3 = T.Oiler(7.0, out _), o4 = T.Oiler(9.0, out _);
            Check("M4 the oiler: half way down ladder 1 at 1.1 s, across at 3 s, up ladder 2 at 5 s, on the roof at 7 s, waiting at 9 s (10.1 s a round)",
                  o0 == 0 && Mathf.Abs(down.y - 11.75f) < .01f && down.z == T.LadderZ[0] && o1 == 1 && o2 == 2 && up.z == T.LadderZ[1] && o3 == 3 && o4 == 4,
                  o0 + " at " + Vs(down) + " / " + o1 + " / " + o2 + " at " + Vs(up) + " / " + o3 + " / " + o4);
            bool r0 = T.Ringing(5.3, out _), r1 = T.Ringing(5.5, out long s1), r2 = T.Ringing(6.5, out _), r3 = T.Ringing(6.7, out _), r4 = T.Ringing(13.0, out long s4);
            Check("M5 the great bell: the hammer a notch up at 1 s, two at 3 s, falling at 6 s; the frame rings 5.4 .. 6.6 s and again from 12.9 s",
                  T.HammerNotch(1.0) == 1 && T.HammerNotch(3.0) == 2 && T.HammerNotch(6.0) == 0 && !r0 && r1 && s1 == 0 && r2 && !r3 && r4 && s4 == 1
                  && Math.Abs(T.StrikeTime(1) - 12.9) < 1e-6,
                  T.HammerNotch(1.0) + " / " + T.HammerNotch(3.0) + " / " + T.HammerNotch(6.0) + "; ringing " + r0 + " " + r1 + " " + r2 + " " + r3 + " " + r4);
            Check("M6 the ring outlasts a jump (0.69 s in the air)", T.RingShake > .69f + .3f, F(T.RingShake) + " s");
            Check("M7 the louvres: open at 1 s, the warning at 4.5 s, shut at 6 s, open again at 8.5 s",
                  T.LouvresOpen(1.0) && T.LouvresWarn(4.5) && !T.LouvresOpen(6.0) && T.LouvresOpen(8.5),
                  T.LouvresOpen(1.0) + " / " + T.LouvresWarn(4.5) + " / " + T.LouvresOpen(6.0) + " / " + T.LouvresOpen(8.5));
            Check("M8 the minute hand: XII at 1 s, I at 3 s, V at 13 s, off the ledges at 16 s, XII again at 31 s; 30 degrees a tick",
                  T.HandAt(1.0) == 0 && T.HandAt(3.0) == 1 && T.HandAt(13.0) == 5 && T.HandAt(16.0) == 6 && T.HandAt(31.0) == 0
                  && Mathf.Abs(T.HandAngle(2.0)) < .01f && Mathf.Abs(T.HandAngle(4.0) - 30f) < .01f,
                  T.HandAt(1.0) + " / " + T.HandAt(3.0) + " / " + T.HandAt(13.0) + " / " + T.HandAt(16.0) + " / " + T.HandAt(31.0) + "; " + F(T.HandAngle(2.0)) + " then " + F(T.HandAngle(4.0)));
            int[] west = new int[hammers.Rows];
            for (int seed = 1; seed <= 400; seed++)
            {
                hammers.Draw(seed);
                for (int row = 0; row < hammers.Rows; row++) if (hammers.LooseSide(row) == 0) west[row]++;
            }
            bool even = true;
            foreach (int k in west) even &= k > 160 && k < 240;
            Check("M9 the loose levers over 400 seeds: each row about half west", even, string.Join(", ", west) + " of 400 west");
            hammers.Draw(1);
            string seed1 = "";
            for (int row = 0; row < hammers.Rows; row++) seed1 += (row > 0 ? ", " : "") + (hammers.LooseSide(row) == 0 ? "west" : "east");
            Log("      seed 1's loose levers (south to north): " + seed1);
            Check("M10 a lever trips past its middle only (2.2 m of 4 m), and its last 1.5 m counts as crossed", T.LeverTrip > T.LeverL * .5f && T.LeverTrip + T.LeverEnd < T.LeverL,
                  "trip from " + F(T.LeverTrip) + " m, crossed from " + F(T.LeverL - T.LeverEnd) + " m");

            Pictures(hammers);
            Object.DestroyImmediate(go);
        }

        // The three flights and the loft stair: rise over run.
        static bool Flights(out string detail)
        {
            float[] rise = { B.LandingAY, B.MachineY - B.LandingAY, B.DeckY - B.MachineY, B.BeamY - B.LoftY };
            float[] run = { B.LandingAX0 - B.FlightFootX, B.LandingAX0 - B.FlightFootX, B.P0X0 - B.FlightFootX, B.LoftStairFootZ - B.LoftStairHeadZ };
            bool ok = true;
            detail = "";
            for (int i = 0; i < rise.Length; i++)
            {
                float a = Mathf.Atan2(rise[i], run[i]) * Mathf.Rad2Deg;
                ok &= a <= 19.5f;
                detail += (i > 0 ? ", " : "") + F(a);
            }
            detail += " degrees";
            return ok;
        }

        // The top onto XII, each numeral onto the next, V onto the porch.
        static bool LedgeDrops(out string detail)
        {
            bool ok = true;
            detail = "";
            float from = B.TopY;
            for (int k = 0; k <= T.Ledges; k++)
            {
                float to = k < T.Ledges ? T.Numeral(k).y : B.BridgeY, d = from - to;
                ok &= d < 4.1f && d > -.3f;
                detail += (k > 0 ? ", " : "") + F(d);
                from = to;
            }
            detail += " m";
            return ok;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Every device (and its pictures) where the clock has it at `time`.
        static void Pose(double time)
        {
            foreach (var p in frame.GetComponentsInChildren<IRampartPreview>(true)) p.Preview(time);
            foreach (var p in frame.GetComponentsInChildren<ITowerPicture>(true)) p.PosePicture(time);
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

        // Nothing under `from` within `depth`.
        static void Nothing(string name, Vector3 from, float depth)
        {
            bool hit = Physics.Raycast(frame.TransformPoint(from), Vector3.down, out var floor, depth, ~0, QueryTriggerInteraction.Ignore);
            Check(name, !hit, hit ? floor.collider.name + " at y " + F(frame.InverseTransformPoint(floor.point).y) : "nothing within " + F(depth) + " m");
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
            // Room to stand there, and the far edge is more than a step away (the landing does not carry it off the other side).
            bool room = floor && !Physics.Raycast(top.point + Vector3.up * .05f, Vector3.up, .9f, ~0, QueryTriggerInteraction.Ignore);
            bool beyond = floor && Physics.Raycast(top.point - face.normal * .3f + Vector3.up * .5f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore);
            bool ok = !inside && floor && room && beyond && Mathf.Abs(at - expectTop) <= tolerance;
            Check(name, ok, (inside ? "the probe starts inside " : "") + (floor ? "lands on " + top.collider.name + " at y " + F(at) + " " + Vs(frame.InverseTransformPoint(top.point)) : "no floor under the probe") +
                  (floor && !room ? ", no room to stand" : "") + (floor && !beyond ? ", no floor 0.3 m further in" : "") + " (face " + face.collider.name + ")");
        }

        // ------------------------------------------------------------------ pictures

        static void Pictures(ChimeHammers hammers)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Log("NOT RUN: pictures (no graphics device)"); return; }
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.2f;
            var sun = new GameObject("Validation sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Validation camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .1f; camera.farClipPlane = 800f;
            // The tower is shut in by its walls and roofs: a lamp where the camera is, for the pictures inside.
            var lamp = new GameObject("Validation lamp").AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 60f; lamp.intensity = 2.2f; lamp.shadows = LightShadows.None;
            lamp.transform.SetParent(camera.transform, false);
            Log("");
            Log("== Pictures (each at a clock time: where the shared clock puts every device; some with walls taken off)");
            string[] east = { "CT tower east wall", "CT bell roof (east)", "CT bell roof's outer wall (east)", "CT south walk's rail", "CT north walk's rail" };
            string[] west = { "CT tower west wall", "CT bell roof (west)", "CT bell roof's outer wall (west)" };
            string[] roofs = { "CT bell roof" };
            Shot("ct_01_tower_from_the_south_east", 1.0, V(58f, 44f, -34f), V(0f, 10f, 40f), 50f);
            Shot("ct_02_cutaway_from_the_east", 1.25, V(74f, 20f, 36f), V(0f, 10.5f, 36f), 44f, east);
            Shot("ct_03_cutaway_from_the_west", 3.0, V(-74f, 22f, 36f), V(0f, 10.5f, 36f), 44f, west);
            Shot("ct_04_clock_yard_to_the_door", 1.0, V(-3f, 1.7f, 1.5f), V(4f, 4f, 18f), 68f);
            Shot("ct_05_pendulum_over_the_east_causeway", .9, V(4.6f, 1.7f, 19f), V(2.6f, 1.6f, 36f), 66f);
            Shot("ct_06_pendulum_pit_from_above", 1.25, V(13f, 6.6f, 20f), V(0f, .5f, 36f), 70f);
            Shot("ct_07_west_causeway_pawn_eye", 3.4, V(-3f, 1.7f, 47.5f), V(-3f, 1.8f, 30f), 66f);
            Shot("ct_08_stair_flights", 1.0, V(-5f, 6.5f, 30f), V(-9f, 5f, 20f), 68f);
            Shot("ct_09_drums_from_the_south_platform", 1.0, V(-5f, 11.75f, 18.5f), V(-6f, 9.6f, 36f), 66f);
            Shot("ct_10_drums_crank_warning", 5.6, V(7f, 12.5f, 28f), V(-6f, 8.5f, 34f), 62f);
            Shot("ct_11_oilers_ladders", 1.1, V(-4.5f, 12f, 49.8f), V(-10f, 12f, 52.7f), 66f);
            Shot("ct_12_store_roof_and_the_loft_stair", 7.0, V(-9.2f, 16.8f, 51f), V(-15.3f, 16.2f, 44f), 68f);
            Shot("ct_13_bell_frame_two_notches", 3.0, V(-15.3f, 20.2f, 39.6f), V(-9f, 17.8f, 28f), 74f);
            Shot("ct_14_bell_frame_ringing", 5.6, V(-5f, 21f, 37f), V(-12f, 17.8f, 25f), 72f);
            Shot("ct_15_bell_frame_from_above", 5.6, V(-8f, 38f, 12f), V(-8f, 18f, 31f), 56f, roofs);
            Shot("ct_16_louvres_open", 1.0, V(5.2f, 20.2f, 23.4f), V(6f, 20.4f, 18f), 70f);
            Shot("ct_17_louvres_about_to_shut", 4.5, V(5.2f, 20.2f, 23.4f), V(6f, 20.4f, 18f), 70f);
            Shot("ct_18_louvres_shut", 6.0, V(5.2f, 20.2f, 23.4f), V(6f, 20.4f, 18f), 70f);
            // The top as if the first rows had been tried: row 1's loose lever struck a while ago and its good one crossed,
            // row 2's loose lever swinging down just now.
            hammers.PretendForPicture(0, true, true, 3f, 10.0);
            hammers.PretendForPicture(1, true, false, .2f, 10.0);
            Shot("ct_19_noon_chime_hammers", 10.0, V(0f, 24.6f, 19.6f), V(0f, 21.2f, 34f), 68f);
            Shot("ct_20_top_from_above", 10.0, V(14f, 40f, 12f), V(0f, 22f, 37f), 58f);
            Shot("ct_21_sill_and_the_hop_onto_the_top", 10.0, V(10.5f, 24.2f, 21.5f), V(6f, 22f, 18f), 66f);
            Shot("ct_22_dial_from_the_bridge_hand_on_III", 8.0, V(1f, 11f, 73f), V(-1.5f, 14.5f, 54.5f), 62f);
            Shot("ct_23_dial_hand_stepping_to_IV", 10.15, V(-14f, 17f, 64f), V(-4f, 13f, 55.5f), 58f);
            Shot("ct_24_down_the_dial_from_XII", 3.0, V(.8f, 23.7f, 53.4f), V(-5f, 12f, 56.5f), 78f);
            Shot("ct_25_porch_gate_tower_and_bridge", 13.0, V(11f, 13f, 72f), V(-2f, 10f, 57f), 60f);
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(sun.gameObject);
        }

        static void Shot(string name, double time, Vector3 eye, Vector3 target, float fieldOfView, string[] without = null)
        {
            Pose(time);
            var hidden = new List<Renderer>();
            if (without != null)
                foreach (var r in frame.GetComponentsInChildren<Renderer>(true))
                    foreach (string w in without)
                        if (r.enabled && r.name.StartsWith(w)) { r.enabled = false; hidden.Add(r); break; }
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
                Log("      picture " + name + ".png (clock " + F(time) + " s" + (without != null ? ", without " + string.Join(" / ", without) : "") + ")");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
                foreach (var r in hidden) r.enabled = true;
            }
        }
    }

    // The tower in Play Mode for 14 s, offline (the obstacle clock is the scene's time): the pendulum woken kinematic and
    // where the clock puts it, the drums saying their top runs as the clock has it, the louvres' face switched on time, and
    // stand-ins (StandIn: a body that can be driven, hit and thrown) where each device should or should not reach them - on
    // both causeways under the lens and on one out of its reach, on each ladder and at a ladder's foot, standing on a beam
    // and hanging from its side through the ring, on the louvres and on their bracket, on three numeral ledges and in the
    // porch, on a loose lever past its middle, on a loose lever's root and on a good lever's end. Still nobody runs it.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalClockTowerPlayCheck.RunPlayBatch -logFile <file>
    // Results: Logs/RoyalClockTowerValidation/play.txt.
    [InitializeOnLoad]
    public static class RoyalClockTowerPlayCheck
    {
        const string ActiveKey = "ChessFight.R1082.ClockTower.Play", ExitKey = "ChessFight.R1082.ClockTower.Exit", BadKey = "ChessFight.R1082.ClockTower.Bad";
        const string Folder = "Logs/RoyalClockTowerValidation", Report = "play.txt";
        const double Watch = 14.0, Limit = 300.0;

        static readonly List<string> errors = new List<string>();
        static readonly List<string> failures = new List<string>();
        static GameObject placed;
        static Transform tower;
        static double began, placedAt, leverAt;
        static int steps, beltMismatch, louvreMismatch, pendulumOff;
        static double firstStrike = -1, leverOff = -1;
        static StandIn pendEast, pendWest, pendFar, onLadder1, atLadderFoot, onLadder2, beamStand, beamHang, tieStand, onLouvres, onBracket,
                       onXII, onIII, onV, inPorch, onLoose, onLooseRoot, onGoodEnd;
        const int LooseRow = 0, RootRow = 2, GoodRow = 1;
        // (12-19) The rope net (RopeNet): a 50 kg body (a pawn lying in it, 0.8 x 1.2 m) dropped 2.5 m into it, a puppet (kinematic,
        // as an online PC draws someone the host simulates) pressed 0.35 m into it elsewhere.
        const float NetDropMass = 50f, NetDropFrom = 2.5f, NetPuppetIn = .35f;
        static Rigidbody netFaller;
        static Transform netPuppet;
        static Vector3 netPuppetAt;
        static float netLowest = float.MinValue, netBackUp = float.MaxValue, netPuppetSag;
        static int netContactsMost;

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

        // A stand-in whose feet are at `feetAt` (the tower's frame).
        static void DropIntoTheNet()
        {
            netLowest = float.MinValue; netBackUp = float.MaxValue; netPuppetSag = 0f; netContactsMost = 0;
            var faller = new GameObject("R1098 stand-in dropped into the net");
            faller.transform.SetParent(tower, false);
            faller.transform.localPosition = V(.5f, ChessFight.PawnRush.RopeNet.Top + NetDropFrom + .25f, 30f);
            faller.AddComponent<BoxCollider>().size = new Vector3(.8f, .5f, 1.2f);
            faller.AddComponent<StandIn>().feet = .25f;
            netFaller = faller.AddComponent<Rigidbody>();
            netFaller.mass = NetDropMass;
            netFaller.constraints = RigidbodyConstraints.FreezeRotation;
            netFaller.interpolation = RigidbodyInterpolation.Interpolate;
            var puppet = new GameObject("R1098 stand-in puppet pressed into the net");
            puppet.transform.SetParent(tower, false);
            netPuppetAt = V(-1f + .5f, ChessFight.PawnRush.RopeNet.Top - NetPuppetIn + .25f, 44.5f);
            puppet.transform.localPosition = netPuppetAt;
            puppet.AddComponent<BoxCollider>().size = new Vector3(.8f, .5f, 1.2f);
            puppet.AddComponent<StandIn>().feet = .25f;
            puppet.AddComponent<Rigidbody>().isKinematic = true;
            netPuppet = puppet.transform;
        }

        // The dropped body's bottom under the net's rest (m, down positive): its deepest, then the highest it comes back to.
        static void SampleNet()
        {
            if (netFaller == null) return;
            var net = placed.GetComponentInChildren<ChessFight.PawnRush.RopeNet>();
            if (net != null) netContactsMost = Mathf.Max(netContactsMost, net.Contacts);
            float under = ChessFight.PawnRush.RopeNet.Top - (tower.InverseTransformPoint(netFaller.position).y - .25f);
            if (under >= netLowest) { netLowest = under; netBackUp = under; }
            else netBackUp = Mathf.Min(netBackUp, under);
            if (net != null && netPuppet != null) netPuppetSag = net.DepthUnder(netPuppet.position);
        }

        static StandIn Place(string name, Vector3 feetAt, float height = 1.6f)
        {
            var go = new GameObject("R1082 stand-in " + name);
            go.transform.SetParent(tower, false);
            go.transform.localPosition = feetAt + Vector3.up * (height * .5f);
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            var s = go.AddComponent<StandIn>();
            s.feet = height * .5f;
            return s;
        }

        static RoyalClockTowerPlayCheck()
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
            if (value.Length > 0) Debug.Log("[RoyalClockTower] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Clock Tower (Play)", false, 216)]
        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1082 royal clock tower in Play (" +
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
                placed = null; tower = null;
                steps = beltMismatch = louvreMismatch = pendulumOff = 0;
                firstStrike = leverOff = -1;
                pendEast = pendWest = pendFar = onLadder1 = atLadderFoot = onLadder2 = beamStand = beamHang = tieStand = onLouvres = onBracket = null;
                onXII = onIII = onV = inPorch = onLoose = onLooseRoot = onGoodEnd = null;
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
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalClockTowerValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    tower = placed.transform.Find(RoyalClockTowerSection.ContentName);
                    // Under the lens's sweep on each causeway, and 6 m south of it on the east one.
                    pendEast = Place("on the east causeway under the lens", V(B.CausewayX, 0f, T.PivotZ));
                    pendWest = Place("on the west causeway under the lens", V(-B.CausewayX, 0f, T.PivotZ));
                    pendFar = Place("on the east causeway 6 m south of the lens", V(B.CausewayX, 0f, T.PivotZ - 6f));
                    // Half way up each ladder, and standing at ladder 1's foot.
                    onLadder1 = Place("half way up ladder 1", V(T.OilerOnLadderX, B.DeckY + 1.2f, T.LadderZ[0]), 1.2f);
                    atLadderFoot = Place("standing at ladder 1's foot", V(T.OilerOnLadderX + .9f, B.DeckY, T.LadderZ[0]));
                    onLadder2 = Place("half way up ladder 2", V(T.OilerOnLadderX, B.DeckY + 1.2f, T.LadderZ[1]), 1.2f);
                    // Standing on the west beam, hanging from its east side (feet 1.7 m under its top), standing on the tie beam.
                    beamStand = Place("standing on the west beam", V(-14f, B.BeamY, 30.5f));
                    beamHang = Place("hanging from the west beam's side", V(-13.15f, B.BeamY - 1.7f, 31.5f));
                    tieStand = Place("standing on the tie beam", V(0f, B.BeamY, B.FrameZ0 + B.BeamW * .5f));
                    // On the louvres (feet 1.2 m over the bracket) and waiting on the bracket by them.
                    onLouvres = Place("climbing the louvres", V(6f, B.BeamY + 1.2f, B.LouvreZ1 + .35f), 1.2f);
                    onBracket = Place("waiting on the bracket by the louvres", V(5f, B.BeamY, B.LouvreZ1 + .4f));
                    // On XII's, III's and V's ledges, and in the porch.
                    onXII = Place("on XII's ledge", V(T.Numeral(0).x, T.Numeral(0).y, 55.5f));
                    onIII = Place("on III's ledge", V(T.Numeral(3).x, T.Numeral(3).y, 55.5f));
                    onV = Place("on V's ledge", V(T.Numeral(5).x, T.Numeral(5).y, 55.5f));
                    inPorch = Place("in the bridge's porch", V(-3.4f, B.BridgeY, 57.3f));
                    return;
                }
                if (onLoose == null)
                {
                    // After the section's Start (the seed's loose levers): on row 1's loose lever 3 m along, on row 3's loose
                    // lever 1 m along (its root), on row 2's good lever's north end.
                    var hammers = placed.GetComponentInChildren<ChimeHammers>();
                    onLoose = Place("3 m along row 1's loose lever", V(T.LeverX[hammers.LooseSide(LooseRow)], B.TopY, T.RowStart(LooseRow) + 3f));
                    onLooseRoot = Place("1 m along row 3's loose lever (its root)", V(T.LeverX[hammers.LooseSide(RootRow)], B.TopY, T.RowStart(RootRow) + 1f));
                    onGoodEnd = Place("on row 2's good lever's north end", V(T.LeverX[1 - hammers.LooseSide(GoodRow)], B.TopY, T.RowStart(GoodRow) + T.LeverL - .75f));
                    DropIntoTheNet();
                    leverAt = Time.timeAsDouble;
                    return;
                }
                Sample();
                SampleNet();
                if (Time.timeAsDouble - placedAt < Watch) return;
                Judge();
            }
            catch (Exception e)
            {
                Log("FAIL  P0 run: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                failures.Add("P0");
            }
            Stop();
        }

        // Each frame: the drums' top and the louvres' face against the clock (one step's grace), the pendulum's angle, the
        // loose lever's strike.
        static void Sample()
        {
            steps++;
            double now = ObstacleClock.Now, before = now - .05;
            foreach (var drum in placed.GetComponentsInChildren<WindingDrum>())
            {
                Vector3 top = drum.transform.TransformPoint(new Vector3(0f, T.DrumD * .5f + .02f, 0f));
                float v = drum.transform.InverseTransformDirection(drum.PointVelocity(top)).x;
                float want = T.DrumSide(drum.Index, now), wantBefore = T.DrumSide(drum.Index, before);
                if (Mathf.Abs(v - want) > .05f && Mathf.Abs(v - wantBefore) > .05f) beltMismatch++;
            }
            var louvres = placed.GetComponentInChildren<LouvreWindow>();
            if (louvres.Shut == T.LouvresOpen(now) && louvres.Shut == T.LouvresOpen(before)) louvreMismatch++;
            var pendulum = placed.GetComponentInChildren<TowerPendulum>();
            float angle = Vector3.SignedAngle(tower.up, pendulum.transform.up, tower.forward);
            if (Mathf.Abs(angle - T.PendulumAngle(now)) > 6f && Mathf.Abs(angle - T.PendulumAngle(before)) > 6f) pendulumOff++;
            var hammers = placed.GetComponentInChildren<ChimeHammers>();
            int bad = hammers.LooseSide(LooseRow);
            if (firstStrike < 0 && hammers.Struck(LooseRow, bad)) firstStrike = Time.timeAsDouble - leverAt;
            if (leverOff < 0 && firstStrike >= 0)
            {
                var lever = hammers.transform.Find("CT chime lever " + (LooseRow + 1) + (bad == 0 ? " west" : " east") + "/CT chime lever").GetComponent<Collider>();
                if (!lever.enabled) leverOff = Time.timeAsDouble - leverAt;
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
            Check("P1 the pendulum woken kinematic", movers.Length == 1 && loose == 0, movers.Length + " movers, " + loose + " not kinematic");
            Check("P2 the pendulum where the clock puts it", pendulumOff == 0, pendulumOff + " frames off over " + steps);
            Check("P3 the drums' top runs as the clock has it (1.8 m/s east, still, 0.9 m/s west on a tick)", beltMismatch == 0, beltMismatch + " mismatches over " + steps * T.Drums + " samples");
            Check("P4 the louvres' face held and not held on time", louvreMismatch == 0, louvreMismatch + " mismatches over " + steps + " frames");
            var hand = placed.GetComponentInChildren<MinuteHand>().transform.Find("CT minute hand's arbor");
            float turned = Vector3.SignedAngle(tower.up, hand.up, tower.forward), wantTurn = Mathf.DeltaAngle(0f, T.HandAngle(now));
            Check("P5 the minute hand where the clock puts it", Mathf.Abs(Mathf.DeltaAngle(turned, wantTurn)) < 4f, F(turned) + " degrees (clock " + F(wantTurn) + ")");

            Log("");
            Log("== The stand-ins");
            Check("P10 the lens knocks whoever is on the east causeway under it the way it goes, once a sweep",
                  pendEast.Hits.Count >= 4 && pendEast.Hits.TrueForAll(h => h.down > 0f && h.push.y > 1f && Mathf.Sign(h.push.x) == T.PendulumGoing(h.at) && Mathf.Abs(h.push.x) > 4f)
                  && Distinct(pendEast, t => T.PendulumSweep(t)), Hits(pendEast));
            Check("P11 and on the west causeway", pendWest.Hits.Count >= 4 && pendWest.Hits.TrueForAll(h => h.down > 0f) && Distinct(pendWest, t => T.PendulumSweep(t)), Hits(pendWest));
            Check("P12 6 m along the causeway the lens does not reach", pendFar.Hits.Count == 0, Hits(pendFar));
            // (12-20, the user: "기물 연출은 안할거야 있는 거 다 빼" -> "장애물째 빼기") nothing knocks anyone off the oil store's ladders any more
            Check("P13 whoever is half way up ladder 1 is left alone (no oiler)", onLadder1.Hits.Count == 0, Hits(onLadder1));
            Check("P14 whoever stands at the ladder's foot is left alone", atLadderFoot.Hits.Count == 0, Hits(atLadderFoot));
            Check("P15 and on ladder 2", onLadder2.Hits.Count == 0, Hits(onLadder2));
            Check("P16 the ring shakes whoever stands on the west beam off across it, once a strike (5.4 s, 12.9 s)",
                  beamStand.Hits.Count == 2 && beamStand.Hits.TrueForAll(h => h.down > 0f && Mathf.Abs(h.push.x) > 2.5f && Mathf.Abs(h.push.z) < .01f && T.Ringing(h.at, out _))
                  && Distinct(beamStand, t => { T.Ringing(t, out long k); return k; }), Hits(beamStand));
            Check("P17 whoever hangs from the beam's side holds on through the ring", beamHang.Hits.Count == 0, Hits(beamHang));
            Check("P18 on the tie beam the shake is north or south (across it)",
                  tieStand.Hits.Count == 2 && tieStand.Hits.TrueForAll(h => Mathf.Abs(h.push.z) > 2.5f && Mathf.Abs(h.push.x) < .01f), Hits(tieStand));
            Check("P19 the louvres let go of whoever is on them as they shut, once a round (5 s, 13 s)",
                  onLouvres.Hits.Count >= 1 && onLouvres.Hits.Count <= 2 && onLouvres.Hits.TrueForAll(h => h.drop && h.push.z > 0f && !T.LouvresOpen(h.at))
                  && Distinct(onLouvres, t => T.LouvreRound(t)), Hits(onLouvres));
            Check("P20 whoever waits on the bracket is left alone", onBracket.Hits.Count == 0, Hits(onBracket));
            Check("P21 the minute hand sweeps XII's ledge on its tick (0.2 - 2.5 s): knocked out north, once",
                  onXII.Hits.Count == 1 && onXII.Hits[0].down > 0f && onXII.Hits[0].push.z > 3f && T.TickOf(onXII.Hits[0].at) == 0, Hits(onXII));
            Check("P22 and III's on tick 3 (7.7 - 10 s)", onIII.Hits.Count == 1 && onIII.Hits[0].push.z > 3f && T.TickOf(onIII.Hits[0].at) == 3, Hits(onIII));
            Check("P23 and V's on tick 5 (12.7 - 15 s)", onV.Hits.Count == 1 && T.TickOf(onV.Hits[0].at) == 5, Hits(onV));
            Check("P24 the porch is out of the hand's reach", inPorch.Hits.Count == 0, Hits(inPorch));
            var hammers = placed.GetComponentInChildren<ChimeHammers>();
            Check("P25 row 1's loose lever strikes 0.25 s after someone is past its middle, and its collider goes",
                  firstStrike >= .2 && firstStrike < .45 && leverOff >= 0 && leverOff - firstStrike < .1,
                  "struck " + F(firstStrike) + " s after, collider off " + F(leverOff) + " s after; " + hammers.Strikes + " strikes in all");
            Check("P26 row 3's loose lever does not strike for someone on its root (1 m along)", !hammers.Struck(RootRow, 0) && !hammers.Struck(RootRow, 1), "struck " + hammers.Struck(RootRow, hammers.LooseSide(RootRow)));
            Check("P27 row 2's good lever is crossed and does not strike", hammers.Crossed(GoodRow, 1 - hammers.LooseSide(GoodRow)) && !hammers.Struck(GoodRow, 0) && !hammers.Struck(GoodRow, 1),
                  "crossed " + hammers.Crossed(GoodRow, 1 - hammers.LooseSide(GoodRow)));
            Log("");
            Log("== The rope net (RopeNet)");
            var ropes = placed.GetComponentInChildren<ChessFight.PawnRush.RopeNet>();
            var flat = Array.Find(placed.GetComponentsInChildren<Collider>(true), c => c.name == ChessFight.PawnRush.RopeNet.ColliderName && !c.isTrigger);
            int drawn = ropes == null ? 0 : ropes.GetComponentsInChildren<MeshRenderer>().Length;
            Check("P28 the net is worked out as ropes (7 meshes of 4 m) and the flat net is no floor", ropes != null && drawn == 7 && flat != null && !flat.enabled,
                  drawn + " rope meshes, flat net " + (flat == null ? "missing" : flat.enabled ? "on" : "off"));
            float settled = netFaller == null ? 0f : ChessFight.PawnRush.RopeNet.Top - (tower.InverseTransformPoint(netFaller.position).y - .25f);
            Check("P29 a 50 kg body dropped 2.5 m sinks a little into the net (0.1 - 0.45 m), is not thrown back (never over the net's top) and rests 0.03 - 0.3 m in",
                  netLowest > .1f && netLowest < .45f && netBackUp > 0f && settled > .03f && settled < .3f,
                  "deepest " + F(netLowest) + " m, back up to " + F(netBackUp) + " m, settled " + F(settled) + " m (net's deepest now " + F(ropes != null ? ropes.DeepestNow : 0f) + " m, " + netContactsMost + " bodies in it at most)");
            float puppetMoved = netPuppet == null ? 99f : (netPuppet.localPosition - netPuppetAt).magnitude;
            Check("P30 a puppet (kinematic, as online) presses the net to where it is and is not pushed", Mathf.Abs(netPuppetSag - NetPuppetIn) < .08f && puppetMoved < .001f,
                  "net under it " + F(netPuppetSag) + " m (pressed " + F(NetPuppetIn) + "), moved " + F(puppetMoved) + " m");
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check("P8 errors logged in Play", errors.Count == 0, errors.Count.ToString());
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
