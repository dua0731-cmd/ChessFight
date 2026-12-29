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
using B = ChessFight.PawnRush.RoyalAlchemyLabBuilder;
using T = ChessFight.PawnRush.RoyalAlchemyLabTimes;

namespace ChessFight.PawnRush.Editor
{
    // Checks for the Royal Alchemy Lab's grey box (왕실 연금술실, R1122), in Edit mode only: the prefab built by
    // RoyalAlchemyLabBuilder in a scratch scene, the section checks (SectionValidator), what is there, which faces can be
    // held (a ray at the cooling worm and at the faces that must not be), where the worm's climb tops out, the floors the
    // way walks on, where the steam jumps throw the pawns, the clock's functions (the bellows, the joints' wave, the beats,
    // the worm's window, the pots, the steam ring), the steam jumps' arcs (clear of everything, down on the floor they are
    // for), the pressure fork's draw and throws (grey box v0.3: a strong one's arc onto its gold ring and under the beak
    // pipe, a weak one's as high but short, past its floor's edge and down into the store), the visible way measured with the game's camera
    // (OrbitCamera as GfxShots places it: 6 m behind, 15 degrees down, 60 degrees wide; every 2 m along the way, the next
    // 40 m), and pictures with every device where the shared clock has it (IAlchemyPicture). Nobody runs the course here.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalAlchemyLabValidation.RunBatch -logFile <file>
    //         (Tools/Run-RoyalAlchemyLab.ps1 does it on a copy of the project)
    // Results: Logs/RoyalAlchemyLabValidation/lab.txt, view.csv and *.png.
    public static class RoyalAlchemyLabValidation
    {
        const string Folder = "Logs/RoyalAlchemyLabValidation", Report = "lab.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Mid_2-7_RoyalAlchemyLab.prefab";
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
            if (value.Length > 0) Debug.Log("[RoyalAlchemyLab] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name + ": " + detail);
        }

        // A number that is measured and reported, not passed or failed by itself.
        static void Note(string name, string detail) => Log("NOTE  " + name + ": " + detail);

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Alchemy Lab (Edit)", false, 217)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1122 Royal Alchemy Lab checks (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "). Edit mode, not a play test: no pawn runs it.\n");
            failures.Clear();
            try { Run(); }
            catch (Exception e) { Check("E0 run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
            Log(failures.Count == 0 ? "ALL PASS" : failures.Count + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 Out(float deg) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), 0f, Mathf.Sin(deg * Mathf.Deg2Rad));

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
            var lab = go.GetComponent<RoyalAlchemyLabSection>();
            var section = go.GetComponent<PawnRushSection>();
            if (lab == null || section == null) { Check("E0 prefab", false, "no RoyalAlchemyLabSection or PawnRushSection"); return; }
            B.Build(lab);
            var content = go.transform.Find(RoyalAlchemyLabSection.ContentName);
            frame = content.Find(B.FrameName);
            var forks = content.GetComponentInChildren<ForkPipes>(true);
            forks.Draw(1);
            Pose(.3);

            Log("");
            Log("== The section checks (SectionValidator)");
            var notes = new List<string>();
            var errors = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("      " + n);
            foreach (var e in errors) Log("      error: " + e);
            Check("E1 section checks", errors.Count == 0, errors.Count + " errors");
            Check("E1 entry and exit", section.EntryLocal.position == Vector3.zero &&
                  (section.ExitLocal.position - V(0f, B.L4, B.ExitZ)).magnitude < .01f,
                  Vs(section.EntryLocal.position) + " -> " + Vs(section.ExitLocal.position));

            Log("");
            Log("== What is there");
            void Count<TC>(string what, int expected) where TC : Component
            {
                int n = content.GetComponentsInChildren<TC>(true).Length;
                Check("E2 " + what, n == expected, n + " (expected " + expected + ")");
            }
            Count<BellowsWind>("bellows", 2);
            Count<PipeJoint>("pipe joints", T.Joints);
            Count<SteamJump>("steam jumps (2 west, 2 east, and the pressure fork's 4 + 3)", 11);
            Count<ValveGauge>("valve gauges (two faces on each board)", 4);
            Count<CoolingWorm>("cooling worm", 1);
            Count<PotStill>("pot stills", 3);
            Count<HelmetLid>("helmet lid", 1);
            Count<ForkPipes>("the pressure fork's draw", 1);
            Count<ThrowGuide>("throw guides (the balls along the arcs: 2 west, 2 east, on to the lid, on to the flask)", 6);
            Check("E8 the 8 m rule covers the lab from the store to the ceiling", RoyalAlchemyLabSection.FallRuleArea.Contains(V(0f, B.L4, B.ExitZ))
                  && RoyalAlchemyLabSection.FallRuleArea.Contains(V(0f, 0f, 0f)) && RoyalAlchemyLabSection.FallRuleArea.Contains(V(0f, B.Cellar, B.HallC.y)),
                  Vs(RoyalAlchemyLabSection.FallRuleArea.min) + " - " + Vs(RoyalAlchemyLabSection.FallRuleArea.max));
            Count<CourseCheckpoint>("checkpoints", 12);
            Count<ProgressPath>("progress path", 1);
            Count<IntendedGap>("crossings in the air (the two steam jumps' throws, the pressure fork's two rows)", 4);
            var kills = new List<string>();
            int slow = 0;
            foreach (var k in content.GetComponentsInChildren<KillVolume>(true))
            {
                kills.Add(k.name + " " + F(k.RespawnDelay) + " s");
                if (Mathf.Abs(k.RespawnDelay - 1.5f) < .01f) slow++;
            }
            Check("E4 the floors that end a run (deep; the store, the cauldron's dome and its rim at 1.5 s)", kills.Count == 4 && slow >= 3,
                  string.Join(", ", kills));
            int grabOnly = content.GetComponentsInChildren<GrabOnlySurface>(true).Length;
            Check("E5 nothing is grab-only (the worm is climbed: a GrabOnlySurface is held, never climbed)", grabOnly == 0, grabOnly + " grab-only");
            Check("E6 the one climb inside a rook's stamina (6.7 m; under 80 %)", T.Worm < 6.7f * .8f, "the worm " + F(T.Worm) + " m");
            Check("E7 the way: 63 points, hops at 21, 45, 58, 60, the climb at 25", B.Way.Length == 63 && B.IsHop(21) && B.IsHop(45) && B.IsHop(58) && B.IsHop(60) && B.ClimbAt == 25,
                  B.Way.Length + " points, " + F(WalkLength()) + " m walked (hops not counted)");

            Log("");
            Log("== Faces: held or not (a ray at each)");
            var worm = Out(B.WormDeg);
            Face("H1 the cooling worm, from its landing", B.Polar(B.EastT, B.TowerR + B.WormDepth + 1f, B.WormDeg, B.L2 + 2f), -worm, true);
            Face("N1 the east athanor's bricks away from the worm", B.Polar(B.EastT, B.TowerR + 2f, 180f, 6f), Out(0f), false);
            Face("N2 the east athanor's bricks beside the worm (20 degrees round)", B.Polar(B.EastT, B.TowerR + 2f, B.WormDeg + 20f, B.L2 + 2f), -Out(B.WormDeg + 20f), false);
            Face("N3 the west athanor's bricks", B.Polar(B.WestT, B.TowerR + 2f, 0f, 2f), -Out(0f), false);
            Face("N4 the still's neck, from the neck ring", B.Polar(B.StillC, 9f, 80f, B.L2 + 1.5f), -Out(80f), false);
            Face("N5 the cauldron, from under the front plate", B.Polar(B.StillC, 12f, 250f, 0f), -Out(250f), false);
            Face("N6 the cooling tank's side", B.OnAxis(B.TankR + 3f, 0f, B.L4 - 1.5f), B.OnAxis(0f, 0f, 0f) - B.OnAxis(1f, 0f, 0f), false);
            Face("N7 a bellows' board, from the stem", V(2.5f, B.StemY(14.5f) + 1.5f, 14.5f), Vector3.right, false);
            Face("N8 a wind shield, from its lee", V(1f, B.StemY(16.5f) + 1f, 16.5f), Vector3.right, false);
            Face("N9 an iron post, from the bellows' side", V(3.5f, B.StemY(16.5f) + 1f, 16.5f), Vector3.left, false);
            Face("N10 the hall wall", V(-36f, 5f, 40f), Vector3.left, false);
            Face("N11 the west athanor's flue, from its top", B.Polar(B.WestT, 5f, 0f, B.L1 + 1.5f), -Out(0f), false);
            Face("N12 a pot still, from the walk", B.Polar(B.EastT, 6f, 40f, B.L3 + 1f), -Out(40f), false);
            Face("N13 the valve board, from the west pier", V(-24f, B.L1 + B.BoardUp + 1.2f, 56.32f), Vector3.right, false);
            Face("N14 the helmet (the head over the deck)", B.Polar(B.StillC, 7f, 200f, B.NeckTop + 2f), -Out(200f), false);
            {
                // From the worm's top, anticlockwise (the short way to the pier, without the pots): the fire wall, not held.
                float a = 114f * Mathf.Deg2Rad;
                Face("N15 the east athanor's fire wall, anticlockwise from the worm's top", B.Polar(B.EastT, 6f, 114f, B.L3 + .6f),
                     new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)), false);
            }

            Log("");
            Log("== The worm's top-out (where the climb over the face's top lands)");
            TopOut("T1 the worm onto the east athanor's top", B.Polar(B.EastT, B.TowerR + B.WormDepth + .3f, B.WormDeg, B.L3 - .2f), -worm, B.L3, .2f);

            Log("");
            Log("== Floors (a ray down)");
            var bridge = (B.BridgeB - B.BridgeA).normalized;
            Under("F1 the entry plate", V(0f, 3f, 3f), B.L0);
            Under("F2 the stem's slope", V(0f, 8f, 20f), B.StemY(20f));
            Under("F3 the stem's flat end over the plate's edge", V(0f, 8f, 30.15f), B.L1);
            Under("F4 the front plate", V(-3f, 8f, 32.6f), B.L1);
            Under("F5 the west bridge between joints 2 and 3", B.BridgeA + bridge * 10f + Vector3.up * 3f, B.L1);
            for (int k = 0; k < T.Joints; k++)
            {
                int j = k;
                double shut = First(t => !T.JointOpenAt(j, t) && !T.JointTelling(j, t)), open = First(t => T.JointPhase(j, t) > .2 && T.JointOpenAt(j, t));
                Vector3 at = B.BridgeA + bridge * B.JointsAt[k] + Vector3.up * 3f;
                Pose(shut);
                Under("F6 joint " + (k + 1) + " shut (" + F(shut) + " s)", at, B.L1);
                Pose(open);
                Under("F7 joint " + (k + 1) + " open (" + F(open) + " s): through to the store", at, B.Cellar);
            }
            Pose(.3);
            Under("F8 the west athanor's top", B.Polar(B.WestT, 6f, 90f, B.L1 + 3f), B.L1);
            Under("F9 the west pier's head", B.WestPierB + Vector3.up * 3f, B.L1);
            var jumps = Jumps(content);
            foreach (var j in jumps)
                if (j.Landing.y < B.L3)
                    foreach (var off in From(j))
                        Under("F10 where " + j.name + " throws whoever stands " + Vs(off) + " from its middle (the neck ring)", j.LandingFor(j.FloorAt + off) + Vector3.up * 3f, B.L2);
            Under("F11 the east bridge", (B.EastA + B.WormFoot) * .5f + Vector3.up * 3f, B.L2);
            Under("F12 the worm's landing", B.Polar(B.EastT, B.TowerR + B.WormDepth + 1f, B.WormDeg, B.L2 + 3f), B.L2);
            Under("F13 the east athanor's top", B.Polar(B.EastT, 6f, 0f, B.L3 + 3f), B.L3);
            Under("F14 the east pier's head", B.EastPierB + Vector3.up * 3f, B.L3);
            foreach (var j in jumps)
                if (j.Landing.y > B.L3)
                    foreach (var off in From(j))
                        Under("F15 where " + j.name + " throws whoever stands " + Vs(off) + " from its middle (the top deck)", j.LandingFor(j.FloorAt + off) + Vector3.up * 3f, B.L4);
            Under("F16 the top deck on the vent-free side (125 degrees)", B.Polar(B.StillC, 6f, 125f, B.L4 + 3f), B.L4);
            foreach (var p in B.Row1) Under("F17 a pressure-fork circle on the landing", p + Vector3.up * 3f, B.L4);
            Under("F18 the cooling tank's lid (its gold ring: where the landing's strong circle throws)", B.TankLanding + Vector3.up * 3f, B.L4);
            Under("F19 the receiving flask's landing (its gold ring: where the tank's strong circle throws)", B.FlaskLanding + Vector3.up * 3f, B.L4);
            Under("F20 the exit's threshold", V(0f, B.L4 + 3f, B.ExitZ - .3f), B.L4);
            Under("F21 the store", V(-20f, 2f, 40f), B.Cellar);
            for (int k = 0; k < forks.Count; k++)
                foreach (var off in From(forks[k]))
                    Under("F22 where fork circle " + (k + 1) + " throws whoever stands " + Vs(off) + " from its middle when strong (" + (k < 4 ? "the tank's lid" : "the flask's landing") + ")",
                          forks[k].TargetFor(forks[k].FloorAt + off, false) + Vector3.up * 3f, B.L4);
            for (int k = 0; k < forks.Count; k++)
                foreach (var off in From(forks[k]))
                    Under("F23 where fork circle " + (k + 1) + " throws whoever stands " + Vs(off) + " from its middle when weak, back at 17.6 m in the air: under it the store",
                          forks[k].TargetFor(forks[k].FloorAt + off, true), B.Cellar);

            Log("");
            Log("== Moves (the clock's functions)");
            bool together = false;
            for (double t = 0; t < 8.0; t += .01) together |= T.GustOn(0, t) && T.GustOn(1, t);
            // 12-20 (the user: "풀무 바람 난이도를 낮춰"): a gust carries a pawn standing still half the walk, a sprint holds.
            Check("M1 the two bellows never blow at once; a gust carries a pawn standing still half the walk, a sprinter (3.6 m/s) holds",
                  !together && T.GustDrift * T.Gust <= (B.StemX1 - B.StemX0) * .5f + .01f && T.GustDrift < 3.6f,
                  "drift " + F(T.GustDrift) + " m/s, " + F(T.GustDrift * T.Gust) + " m over a " + F(T.Gust) + " s gust every " + F(T.GustCycle) + " s, walk " + F(B.StemX1 - B.StemX0) + " m");
            Check("M2 the shields: one every 4 m along the stem (a run of 1.6 s at most between lees)", B.PostsZ.Length == 7 && B.PostsZ[1] - B.PostsZ[0] == 4f,
                  B.PostsZ.Length + " posts");
            // Each joint's opening (shut 0.05 s before, open now) after the last joint's (the athanor's end) opening.
            var after = new List<string>();
            bool wave = true;
            double last = First(t => T.JointOpenAt(T.Joints - 1, t) && !T.JointOpenAt(T.Joints - 1, t - .05), .05);
            for (int k = T.Joints - 1; k >= 0; k--)
            {
                int j = k;
                double opens = First(t => T.JointOpenAt(j, t) && !T.JointOpenAt(j, t - .05), last);
                double lag = opens - last;
                wave &= Math.Abs(lag - (T.Joints - 1 - k) * T.JointStep) < .06;
                after.Add((k + 1) + " +" + F(lag) + " s");
            }
            Check("M3 the joints open as a wave from the athanor's end towards the walker (" + F(T.JointStep) + " s apart)", wave,
                  string.Join(", ", after) + "; each open " + F(T.JointOpen / T.JointCycle * 100.0) + " % of the time");
            Check("M4 the steam jumps: the west ones throw at 0, 10, 20 s, the east ones at 5, 15 s; a gauge's needle reaches the red mark at the throw",
                  T.Fires(T.Beat, T.BeatPhase3, 9.99) == 0 && T.Fires(T.Beat, T.BeatPhase3, 10.01) == 1 && T.Fires(T.Beat, T.BeatPhase5, 4.99) == -1 && T.Fires(T.Beat, T.BeatPhase5, 5.01) == 0
                  && Mathf.Abs((float)(135.0 - 270.0 * T.SinceFire(T.Beat, 0, 9.999) / T.Beat) + 135f) < .2f, "ok");
            Check("M5 the worm's window: a climber whose hands start 2 m up gets over the top without a slug at the hands",
                  WormWindow(out string window), window);
            int foaming = int.MaxValue, most = 0;
            for (double t = 0; t < T.PotCycle; t += .01)
            {
                int n = 0;
                for (int k = 0; k < 3; k++) if (T.Foaming(k, t)) n++;
                foaming = Math.Min(foaming, n);
                most = Math.Max(most, n);
            }
            Check("M6 the pots boil over in turn (40, -25, -75 degrees), one at a time", foaming == 1 && most == 1, foaming + " - " + most + " foaming");
            Check("M7 every checkpoint's respawn spots lie a metre and more beyond every pot's foam", FoamOffCheckpoints(out string foam), foam);
            float r0 = T.Ring(0.01), r1 = T.Ring(.8);
            Check("M8 the steam ring leaves the neck and passes the deck's edge in under a second, every " + F(T.LidCycle) + " s, " + F(T.RingLow) + " - " + F(T.RingHigh) + " m up (a dive goes under)",
                  Mathf.Abs(r0 - B.NeckR) < .1f && r1 > B.DeckR1 && float.IsNaN(T.Ring(1.2)) && T.RingLow >= .9f,
                  "r " + F(r0) + " at 0 s, " + F(r1) + " at 0.8 s");
            Check("M9 the pressure fork's draw over 400 seeds: each of the landing's circles about as often the strong one; the lid's pressure goes round all three, never twice running to one",
                  Draws(forks, out string draws), draws);
            Note("M10 the strong circles for seeds 1 - 5 (C#; landing circles 1 - 4 west to east; the lid's 1 - 3 west to east at its first nine throws)", Seeds(forks));
            forks.Draw(1);
            Check("M11 the pressure fork's circles: the landing's strong one throws onto the lid's gold ring, the lid's of the moment (it shows itself " + F(T.TankTell) + " s before) onto the flask's, the others are weak; a row every " + F(T.Pulse) + " s, the lid's " + F(T.RowPhase2 - T.RowPhase1) + " s after the landing's",
                  Aims(forks, out string aims), aims);
            foreach (var j in jumps)
                Check("M12 " + j.name + ": the throw from its middle and from 1.6 m out each way flies clear of everything and comes down on its floor",
                      Arc(j, out string arc), arc);
            for (int k = 0; k < forks.Count; k++)
                Check("M13 fork circle " + (k + 1) + " when strong: the throw from its middle and from its edge each way flies clear of everything and comes down on its gold ring's floor",
                      Arc(forks[k], out string arc), arc);
            Check("M14 the pressure fork's strong throws pass the beak pipe (a picture: nothing stops them) 0.3 m off or more, the whole body",
                  BeakClear(forks, out string beak), beak);
            for (int k = 0; k < forks.Count; k++)
                Check("M15 fork circle " + (k + 1) + " when weak: as high as the strong throw, back at 17.6 m at least 0.5 m past its floor's edge, then nothing but the tank's side or the hall wall down to the store",
                      Short(forks[k], k, out string weak), weak);
            // 12-21 (the user: "여기 리스폰 구간 오른쪽으로 나가면 리스폰 터치를 안하고 나갈거 같아"): no way past a checkpoint on a
            // round floor without its trigger.
            Check("M16 checkpoint 4 covers the whole west athanor top (both ways round the flue)",
                  CoversRing(4, B.WestT, B.FlueR, B.TowerR, 0f, 360f, out string cp4), cp4);
            Check("M17 checkpoint 8 covers the east pier and the whole of its head (nobody gets on to a steam jump past it)", CoversPier(out string cp8), cp8);
            Check("M18 checkpoint 5 spans the neck ring", CoversRing(5, B.StillC, B.RingR0, B.RingR1, Bearing(B.StillC, B.CheckpointAt[5]), 0f, out string cp5), cp5);
            Check("M19 checkpoint 9 spans the top deck", CoversRing(9, B.StillC, B.DeckR0, B.DeckR1, Bearing(B.StillC, B.CheckpointAt[9]), 0f, out string cp9), cp9);

            Check("M20 checkpoint 10 covers the forked landing, 11 the tank's lid", CoversFork(out string cp10), cp10);
            Check("M21 the gaps of the pressure fork: over 6 m from the landing to the lid and from the lid to the flask's landing (a running dive goes 5)", Gaps(out string gaps), gaps);

            Log("");
            Log("== The way on screen (the game's camera)");
            ViewOfTheWay();

            Pictures(forks);
            Object.DestroyImmediate(go);
        }

        // ------------------------------------------------------------------ the clock's checks

        // Over a pump cycle, the start times (every 0.01 s) from which a climber - hands 2 m over the worm's foot, up at
        // 1.2 m/s, over when the hands are 0.3 m over the top - meets no slug at the hands.
        static bool WormWindow(out string detail)
        {
            const float start = 2f, climb = 1.2f;
            float over = T.Worm + .3f;
            double span = (over - start) / climb;
            int ok = 0, all = 0;
            double firstOk = double.NaN, lastOk = double.NaN;
            for (double t0 = 0; t0 < T.PumpCycle; t0 += .01)
            {
                all++;
                bool hit = false;
                for (double t = t0; t <= t0 + span && !hit; t += .01)
                {
                    float s = T.Slug(t);
                    float hands = start + climb * (float)(t - t0);
                    hit = !float.IsNaN(s) && Mathf.Abs(hands - s) <= CoolingWorm.AtHands;
                }
                if (!hit)
                {
                    ok++;
                    if (double.IsNaN(firstOk)) firstOk = t0;
                    lastOk = t0;
                }
            }
            double seconds = ok * .01;
            detail = F(seconds) + " s of every " + F(T.PumpCycle) + " s (" + F(seconds / T.PumpCycle * 100.0) + " %), from " + F(firstOk) + " to " + F(lastOk) +
                     " s after a slug leaves the foot; the climb takes " + F(span) + " s";
            return seconds >= .8 && seconds < T.PumpCycle;
        }

        // ③ ⑤ ⑦ Where on a steam jump's circle a pawn may stand when it throws: the middle and 1.6 m out each way (0.1 m in
        // from the edge on a smaller circle: the tank's lid's).
        static readonly Vector3[] JumpFrom = { Vector3.zero, new Vector3(1.6f, 0f, 0f), new Vector3(-1.6f, 0f, 0f), new Vector3(0f, 0f, 1.6f), new Vector3(0f, 0f, -1.6f) };

        static IEnumerable<Vector3> From(SteamJump j)
        {
            float scale = Mathf.Min(1f, (j.Radius - .1f) / 1.6f);
            foreach (var off in JumpFrom) yield return off * scale;
        }

        // ③ ⑤'s steam jumps (not the pressure fork's), by name.
        static List<SteamJump> Jumps(Component root)
        {
            var all = new List<SteamJump>(root.GetComponentsInChildren<SteamJump>(true));
            all.RemoveAll(j => j.GetComponentInParent<ForkPipes>(true) != null);
            all.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return all;
        }

        // A steam jump's strong throws (SteamJump.ThrowFor, under Physics.gravity) from From: a 0.3 m ball 1 m over the feet
        // touches nothing the whole flight, a 0.25 m ball 0.3 m over them nothing until the last tenth (a lip it skims), and
        // a ray down from where it comes down meets the floor it is for.
        static bool Arc(SteamJump j, out string detail)
        {
            float g = -Physics.gravity.y;
            bool ok = true;
            string what = null;
            float seconds = 0f, top = 0f, across = 0f;
            foreach (var off in From(j))
            {
                Vector3 from = j.FloorAt + off, v = j.ThrowFor(from, false), to = j.TargetFor(from, false);
                float flight = LaunchPad.ArcSeconds(to.y - from.y, j.Clearance, g);
                seconds = flight;
                top = Mathf.Max(top, from.y + v.y * v.y / (2f * g));
                across = new Vector2(v.x, v.z).magnitude;
                Vector3 last = from;
                const int steps = 60;
                for (int i = 1; i <= steps && ok; i++)
                {
                    float t = flight * i / steps;
                    Vector3 p = from + v * t + Vector3.down * (.5f * g * t * t);
                    if (Cast(last + Vector3.up * 1f, p + Vector3.up * 1f, .3f, out string hit)
                        || (i <= steps * 9 / 10 && Cast(last + Vector3.up * .3f, p + Vector3.up * .3f, .25f, out hit)))
                    {
                        ok = false;
                        what = "from " + Vs(off) + ": " + hit + " at " + F(t / flight * 100f) + " % of the flight";
                    }
                    last = p;
                }
                if (!ok) break;
                Vector3 o = frame.TransformPoint(to + Vector3.up * 2f);
                bool floor = Physics.Raycast(o, Vector3.down, out var under, 6f, ~0, QueryTriggerInteraction.Ignore);
                float y = floor ? frame.InverseTransformPoint(under.point).y : float.NaN;
                if (!floor || Mathf.Abs(y - to.y) > .1f)
                {
                    ok = false;
                    what = "from " + Vs(off) + " it comes down at " + Vs(to) + " over " + (floor ? under.collider.name + " at y " + F(y) : "nothing");
                }
                if (!ok) break;
            }
            detail = (ok ? "clear" : what) + "; " + F(seconds) + " s in the air, " + F(top) + " m at the top, " + F(across) + " m/s across, onto " + Vs(j.Landing);
            return ok;
        }

        // ⑦ The strong throws against the beak pipe (a picture with no collider, so Cast cannot see it): the body - a 0.35 m
        // capsule from 0.2 to 1.8 m over the feet - keeps 0.3 m off it the whole flight.
        static bool BeakClear(ForkPipes forks, out string detail)
        {
            float g = -Physics.gravity.y, least = float.MaxValue;
            string where = "";
            for (int k = 0; k < forks.Count; k++)
            {
                var j = forks[k];
                foreach (var off in From(j))
                {
                    Vector3 from = j.FloorAt + off, v = j.ThrowFor(from, false), to = j.TargetFor(from, false);
                    float flight = LaunchPad.ArcSeconds(to.y - from.y, j.Clearance, g);
                    for (int i = 0; i <= 60; i++)
                    {
                        float t = flight * i / 60f;
                        Vector3 p = from + v * t + Vector3.down * (.5f * g * t * t);
                        foreach (var (a, b, diameter) in B.BeakPipe)
                            for (float h = .2f; h <= 1.81f; h += .4f)
                            {
                                float gap = ToSegment(p + Vector3.up * h, a, b) - diameter * .5f - .35f;
                                if (gap < least) { least = gap; where = "circle " + (k + 1) + " from " + Vs(off) + " at " + F(t / flight * 100f) + " % of the flight"; }
                            }
                    }
                }
            }
            detail = "nearest " + F(least) + " m (" + where + ")";
            return least >= .3f;
        }

        static float ToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        // ⑦ A weak circle's throws from From: as high as its strong throw; back at its floor's height at least 0.5 m past the
        // floor's edge (the landing's, the lid's rim); then on the way down nothing touched but the cooling tank's side or
        // the hall wall under 16.6 m (it slides down them) - never a floor - until it is over the store's floor (its kill
        // volume, 1.7 m up).
        static bool Short(SteamJump j, int k, out string detail)
        {
            float g = -Physics.gravity.y, past = float.MaxValue, seconds = 0f;
            bool ok = true;
            string what = null, touched = "nothing";
            foreach (var off in From(j))
            {
                Vector3 from = j.FloorAt + off, v = j.ThrowFor(from, true), strong = j.ThrowFor(from, false);
                if (Mathf.Abs(v.y - strong.y) > .01f)
                {
                    ok = false; what = "from " + Vs(off) + ": not as high (" + F(v.y) + " against " + F(strong.y) + " m/s up)"; break;
                }
                float back = 2f * v.y / g;
                Vector3 there = from + new Vector3(v.x, 0f, v.z) * back;
                float edge = k < 4 ? OutOfFork(there)
                                   : new Vector2(there.x - B.TankC.x, there.z - B.TankC.y).magnitude - B.TankR;
                past = Mathf.Min(past, edge);
                if (edge < .5f) { ok = false; what = "from " + Vs(off) + ": back at " + F(from.y) + " m only " + F(edge) + " m past its floor's edge"; break; }
                Vector3 last = from;
                for (float t = .02f; t < 8f; t += .02f)
                {
                    Vector3 p = from + v * t + Vector3.down * (.5f * g * t * t);
                    if (p.y < B.Cellar + 1.7f) { seconds = Mathf.Max(seconds, t); break; }
                    if (Cast(last + Vector3.up * 1f, p + Vector3.up * 1f, .3f, out string hit) || Cast(last + Vector3.up * .3f, p + Vector3.up * .3f, .25f, out hit))
                    {
                        if ((hit.Contains("cooling tank") || hit.Contains("hall wall")) && p.y < B.L4 - 1f) { touched = hit + " at " + F(p.y) + " m"; seconds = Mathf.Max(seconds, t); }
                        else { ok = false; what = "from " + Vs(off) + ": " + hit + " at " + Vs(p); }
                        break;
                    }
                    last = p;
                }
                if (!ok) break;
            }
            detail = (ok ? "clear" : what) + "; past its floor's edge by " + F(past) + " m at the least; the store (or the side it slides down) in " + F(seconds) +
                     " s; last touched: " + touched;
            return ok;
        }

        // How far `p` is outside the forked landing (negative inside), to 5 cm.
        public static float OutOfFork(Vector3 p)
        {
            for (float s = -4f; s < 12f; s += .05f) if (B.OnForkLanding(p, s)) return s;
            return 12f;
        }

        // A ball of `radius` swept from `a` to `b` (the section's frame) hits a solid collider: its name.
        static bool Cast(Vector3 a, Vector3 b, float radius, out string hit)
        {
            Vector3 o = frame.TransformPoint(a), d = frame.TransformDirection(b - a);
            hit = null;
            if (d.sqrMagnitude < 1e-8f) return false;
            if (!Physics.SphereCast(o, radius, d.normalized, out var h, d.magnitude, ~0, QueryTriggerInteraction.Ignore)) return false;
            hit = h.collider.name;
            return true;
        }

        static float Bearing(Vector2 c, Vector3 p) => Mathf.Atan2(p.z - c.y, p.x - c.x) * Mathf.Rad2Deg;

        // Points every 0.25 m from 0.3 m off `r0` to 0.3 m in from `r1` round `c` (at the checkpoint's floor), at `from`
        // degrees and on every 2 degrees for `span` more: each inside checkpoint `number`'s trigger.
        static bool CoversRing(int number, Vector2 c, float r0, float r1, float from, float span, out string detail)
        {
            CourseCheckpoint cp = null;
            foreach (var each in frame.root.GetComponentsInChildren<CourseCheckpoint>(true)) if (each.Number == number) cp = each;
            if (cp == null) { detail = "no checkpoint " + number; return false; }
            var box = cp.GetComponent<BoxCollider>();
            float y = B.CheckpointAt[number].y + 1f;
            int points = 0, outside = 0;
            string first = null;
            for (float d = from; d <= from + span + .01f; d += 2f)
                for (float r = r0 + .3f; r <= r1 - .3f + .01f; r += .25f)
                {
                    Vector3 local = B.Polar(c, r, d, y);
                    Vector3 p = cp.transform.InverseTransformPoint(frame.TransformPoint(local)) - box.center;
                    points++;
                    if (Mathf.Abs(p.x) <= box.size.x * .5f && Mathf.Abs(p.y) <= box.size.y * .5f && Mathf.Abs(p.z) <= box.size.z * .5f) continue;
                    outside++;
                    first ??= Vs(local);
                }
            detail = outside + " of " + points + " points outside" + (first != null ? " (first " + first + ")" : "");
            return outside == 0;
        }

        static CourseCheckpoint Checkpoint(int number)
        {
            foreach (var each in frame.root.GetComponentsInChildren<CourseCheckpoint>(true)) if (each.Number == number) return each;
            return null;
        }

        static bool InBox(CourseCheckpoint cp, Vector3 local)
        {
            var box = cp.GetComponent<BoxCollider>();
            Vector3 p = cp.transform.InverseTransformPoint(frame.TransformPoint(local)) - box.center;
            return Mathf.Abs(p.x) <= box.size.x * .5f && Mathf.Abs(p.y) <= box.size.y * .5f && Mathf.Abs(p.z) <= box.size.z * .5f;
        }

        // 12-28 (the user: "사진에서 죽으면 증류 단지 때문에 리스폰 되자마자 바로 죽어"): 8's spots were 13 cm out of the foam and this check
        // was content with that. Now a metre, and every checkpoint on the pots' floor.
        static bool FoamOffCheckpoints(out string detail)
        {
            float nearest = float.PositiveInfinity;
            int at = -1, spots = 0;
            foreach (var cp in frame.root.GetComponentsInChildren<CourseCheckpoint>(true))
                for (int i = 0; i < cp.SpotCount; i++)
                {
                    Vector3 spot = frame.InverseTransformPoint(cp.SpotWorld(i));
                    if (Mathf.Abs(spot.y - B.L3) > 2f) continue;
                    spots++;
                    for (int k = 0; k < B.PotsDeg.Length; k++)
                    {
                        Vector3 pot = B.Polar(B.EastT, B.PotR, B.PotsDeg[k], B.L3);
                        float d = new Vector2(spot.x - pot.x, spot.z - pot.z).magnitude;
                        if (d < nearest) { nearest = d; at = cp.Number; }
                    }
                }
            detail = "nearest of " + spots + " spots " + F(nearest) + " m from a pot's middle (checkpoint " + at + "; foam reach " + F(T.FoamReach) + " m)";
            return spots >= 12 && nearest > T.FoamReach + 1f;
        }

        // Every 0.4 m of the pier's walk (2 m wide or as laid: its middle line and 0.8 m either side) and of its head.
        static bool CoversPier(out string detail)
        {
            var cp = Checkpoint(8);
            Vector3 way = Quaternion.Euler(0f, B.CheckpointYaw[8], 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, way);
            int points = 0, outside = 0;
            string first = null;
            for (float a = -14f; a < 14f; a += .4f)
                for (float s = -6f; s <= 6f; s += .4f)
                {
                    Vector3 p = B.EastPierB + way * a + side * s;
                    if (!Physics.Raycast(frame.TransformPoint(p + Vector3.up), Vector3.down, out var under, 2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!under.collider.name.Contains("pier")) continue;
                    if (new Vector2(p.x - B.EastT.x, p.z - B.EastT.y).magnitude < B.TowerR) continue;
                    points++;
                    if (InBox(cp, p + Vector3.up)) continue;
                    outside++;
                    first ??= Vs(p) + " on " + under.collider.name;
                }
            detail = outside + " of " + points + " points outside" + (first != null ? " (first " + first + ")" : "");
            return points > 20 && outside == 0;
        }

        static bool CoversFork(out string detail)
        {
            int landing = 0, lid = 0, outside = 0;
            string first = null;
            for (float x = -20f; x <= 6f; x += .4f)
                for (float z = 48f; z <= 72f; z += .4f)
                {
                    Vector3 p = V(x, B.L4, z);
                    // (the neck back to the deck is before the checkpoint: whoever goes on goes through it)
                    bool onLanding = B.OnForkLanding(p, -.2f) && B.AxisOf(p).magnitude < B.ForkR1, onLid = B.AxisOf(p).magnitude < B.TankR - .2f;
                    if (onLanding) landing++;
                    if (onLid) lid++;
                    if (!onLanding && !onLid || InBox(Checkpoint(onLid ? 11 : 10), p + Vector3.up)) continue;
                    outside++;
                    first ??= Vs(p);
                }
            detail = outside + " of " + landing + " + " + lid + " points outside" + (first != null ? " (first " + first + ")" : "");
            return landing > 50 && lid > 50 && outside == 0;
        }

        static bool Gaps(out string detail)
        {
            float toFlask = float.MaxValue;
            for (float a = 0f; a < 360f; a += 1f)
            {
                Vector3 rim = B.Polar(B.TankC, B.TankR, a, B.L4);
                float dx = Mathf.Max(0f, Mathf.Max(B.FlaskX0 - rim.x, rim.x - B.FlaskX1)), dz = B.FlaskZ0 - rim.z;
                toFlask = Mathf.Min(toFlask, new Vector2(dx, dz).magnitude);
            }
            float toLid = B.ForkR0 - B.TankR;
            detail = F(toLid) + " m and " + F(toFlask) + " m";
            return toLid >= 6f && toFlask >= 6f;
        }

        static bool Draws(ForkPipes forks, out string detail)
        {
            var counts = new int[7];
            int again = 0, throws = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                forks.Draw(seed);
                counts[forks.Strong]++;
                int before = -1;
                for (long fire = -3 + seed * 100000L; fire < seed * 100000L + 9; fire++)
                {
                    int k = forks.LidStrong(fire);
                    counts[4 + k]++;
                    throws++;
                    if (k == before) again++;
                    before = k;
                }
            }
            bool ok = again == 0;
            for (int k = 0; k < 7; k++)
            {
                float expect = k < 4 ? 100f : throws / 3f;
                ok &= Mathf.Abs(counts[k] - expect) < expect * .3f;
            }
            detail = "landing " + string.Join(" / ", new[] { counts[0], counts[1], counts[2], counts[3] }) + ", lid " + string.Join(" / ", new[] { counts[4], counts[5], counts[6] })
                     + " of " + throws + " throws, " + again + " twice running";
            return ok;
        }

        static string Seeds(ForkPipes forks)
        {
            var parts = new List<string>();
            for (int seed = 1; seed <= 5; seed++)
            {
                forks.Draw(seed);
                var lid = new List<string>();
                for (long fire = 0; fire < 9; fire++) lid.Add((forks.LidStrong(fire) + 1).ToString());
                parts.Add("seed " + seed + ": landing " + (forks.Strong + 1) + ", lid " + string.Join(" ", lid));
            }
            return string.Join("; ", parts);
        }

        static bool Aims(ForkPipes forks, out string detail)
        {
            bool ok = true;
            var parts = new List<string>();
            for (int k = 0; k < forks.Count; k++)
            {
                var c = forks[k];
                int place = ForkPipes.PlaceOf(k);
                bool strong = place == 0 && forks.Strong == k;
                Vector3 ring = place == 0 ? B.TankLanding : B.FlaskLanding;
                float clearance = place == 0 ? T.ForkClearance : T.TankClearance;
                double phase = place == 0 ? T.RowPhase1 : T.RowPhase2;
                bool turns = place == 0 ? c.WeakAt == null : c.Tell == (float)T.TankTell;
                for (long fire = 0; fire < 9; fire++) turns &= c.WeakOn(fire) == (place == 0 ? !strong : forks.LidStrong(fire) != k - 4);
                bool fits = turns && c.Weak == !strong && (c.Landing - ring).magnitude < .01f && (c.WeakTo - B.ShortTo(k)).magnitude < .01f
                            && Mathf.Abs(c.Clearance - clearance) < .001f && Math.Abs(c.Period - T.Pulse) < .001 && Math.Abs(c.Phase - phase) < .001;
                ok &= fits;
                parts.Add((k + 1) + (place == 1 ? " in turn onto " + Vs(c.Landing) + " or " + Vs(c.WeakTo) : strong ? " strong onto " + Vs(c.Landing) : " weak onto " + Vs(c.WeakTo)) + (fits ? "" : " BAD"));
            }
            detail = string.Join(", ", parts);
            return ok;
        }

        // ------------------------------------------------------------------ the way on screen

        // The way as walked: the hops have no length (the next stretch starts where the circle puts the pawn), the climb is
        // its 4.4 m. Each piece: from, to, the walked distance at its start, and the way's index.
        struct Piece { public Vector3 a, b; public float s; public int i; }

        static List<Piece> Walk(out float length)
        {
            var list = new List<Piece>();
            length = 0f;
            for (int i = 0; i + 1 < B.Way.Length; i++)
            {
                if (B.IsHop(i)) continue;
                list.Add(new Piece { a = B.Way[i], b = B.Way[i + 1], s = length, i = i });
                length += (B.Way[i + 1] - B.Way[i]).magnitude;
            }
            return list;
        }

        static float WalkLength() { Walk(out float length); return length; }

        static Vector3 PointAt(List<Piece> walk, float s, out Piece on)
        {
            on = walk[walk.Count - 1];
            foreach (var p in walk)
            {
                float l = (p.b - p.a).magnitude;
                if (s <= p.s + l) { on = p; return Vector3.Lerp(p.a, p.b, l > 1e-4f ? (s - p.s) / l : 0f); }
            }
            return on.b;
        }

        static float DistanceOf(List<Piece> walk, int index)
        {
            foreach (var p in walk) if (p.i >= index) return p.s;
            return walk[walk.Count - 1].s;
        }

        // The game's camera for a pawn whose feet are at `feet` (frame) going `way` (frame, level).
        static void GameCamera(Vector3 feet, Vector3 way, out Vector3 eye, out Quaternion look)
        {
            Vector3 p = frame.TransformPoint(feet), w = frame.TransformDirection(way);
            look = Quaternion.LookRotation(w, Vector3.up) * Quaternion.Euler(15f, 0f, 0f);
            var pivot = p + Vector3.up * .6f + Vector3.Cross(Vector3.up, w).normalized * .45f;
            float back = 6f;
            if (Physics.SphereCast(pivot, .2f, -(look * Vector3.forward), out var hit, back, ~0, QueryTriggerInteraction.Ignore))
                back = Mathf.Max(1.5f, hit.distance - .05f);
            eye = pivot - look * Vector3.forward * back;
        }

        static Vector3 WayAt(Piece on)
        {
            Vector3 d = on.b - on.a;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-4f) d = V(B.EastT.x, 0f, B.EastT.y) - V(on.a.x, 0f, on.a.z);   // the climb: facing the worm
            return d.normalized;
        }

        // A point of the way `lift` over its floor: on screen, and nothing between the eye and it. `why` says what hid it
        // ("off screen", or the collider's name without its number).
        static bool Seen(Camera eye, Vector3 frameLocal, float lift, out string why)
        {
            why = null;
            Vector3 q = frame.TransformPoint(frameLocal) + Vector3.up * lift;
            Vector3 vp = eye.WorldToViewportPoint(q);
            if (vp.z < .1f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) { why = "off screen"; return false; }
            Vector3 from = eye.transform.position, d = q - from;
            if (!Physics.Raycast(from, d.normalized, out var hit, d.magnitude - .3f, ~0, QueryTriggerInteraction.Ignore)) return true;
            why = hit.collider.name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ');
            return false;
        }

        static string Top(Dictionary<string, int> counts, int all, int n)
        {
            var list = new List<KeyValuePair<string, int>>(counts);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            var parts = new List<string>();
            for (int i = 0; i < list.Count && i < n; i++) parts.Add(list[i].Key + " " + F(100.0 * list[i].Value / Math.Max(1, all)) + " %");
            return string.Join(", ", parts);
        }

        static void PlaceCamera(Camera eye, Vector3 feet, Vector3 way)
        {
            GameCamera(feet, way, out var at, out var look);
            eye.transform.SetPositionAndRotation(at, look);
            eye.fieldOfView = 60f;
            eye.aspect = 16f / 9f;
            eye.nearClipPlane = .1f;
            eye.farClipPlane = 900f;
        }

        // Every 2 m along the way: how much of the next 40 m (every 1 m, 0.3 m over the floor) is on screen and not hidden,
        // and how far it is seen without a break. The skill's bar: 70 % or more on average, 15 % or fewer spots under 10 m.
        static void ViewOfTheWay()
        {
            var walk = Walk(out float length);
            var eye = new GameObject("Validation game camera").AddComponent<Camera>();
            eye.enabled = false;
            Pose(.3);
            var csv = new List<string> { "s,way_index,x,y,z,seen_pct,unbroken_m" };
            float sum = 0f;
            int spots = 0, blind = 0;
            var perBeat = new float[B.BeatStarts.Length];
            var perBeatN = new int[B.BeatStarts.Length];
            var why = new Dictionary<string, int>();
            var whyBeat = new Dictionary<string, int>[B.BeatStarts.Length];
            var allBeat = new int[B.BeatStarts.Length];
            for (int k = 0; k < whyBeat.Length; k++) whyBeat[k] = new Dictionary<string, int>();
            int points = 0;
            float chestSum = 0f;
            for (float s = 0f; s + 10f <= length; s += 2f)
            {
                Vector3 p = PointAt(walk, s, out var on);
                PlaceCamera(eye, p, WayAt(on));
                int beat = 0;
                for (int k = 0; k < B.BeatStarts.Length; k++) if (on.i >= B.BeatStarts[k]) beat = k;
                int seen = 0, all = 0, chest = 0;
                float unbroken = 0f;
                bool broken = false;
                for (float a = 1f; a <= 40f && s + a <= length; a += 1f)
                {
                    all++;
                    Vector3 ahead = PointAt(walk, s + a, out _);
                    bool v = Seen(eye, ahead, .3f, out string hidden);
                    if (v) seen++;
                    else
                    {
                        why[hidden] = why.TryGetValue(hidden, out int n) ? n + 1 : 1;
                        whyBeat[beat][hidden] = whyBeat[beat].TryGetValue(hidden, out int m) ? m + 1 : 1;
                    }
                    if (Seen(eye, ahead, 1.2f, out _)) chest++;
                    if (!v) broken = true;
                    else if (!broken) unbroken = a;
                }
                points += all;
                allBeat[beat] += all;
                float pct = all > 0 ? 100f * seen / all : 0f;
                chestSum += all > 0 ? 100f * chest / all : 0f;
                sum += pct;
                spots++;
                if (unbroken < 10f) blind++;
                perBeat[beat] += pct;
                perBeatN[beat]++;
                csv.Add(string.Join(",", F(s), on.i.ToString(), F(p.x), F(p.y), F(p.z), F(pct), F(unbroken)));
            }
            File.WriteAllLines(Path.Combine(Folder, "view.csv"), csv);
            float average = spots > 0 ? sum / spots : 0f, blindPct = spots > 0 ? 100f * blind / spots : 100f;
            Note("V0 the way walked", F(length) + " m (hops not counted), measured at " + spots + " spots");
            Check("V1 the next 40 m on screen, on average (70 % or more)", average >= 70f, F(average) + " %");
            Check("V2 spots that see less than 10 m ahead (15 % or fewer)", blindPct <= 15f, F(blindPct) + " % (" + blind + " of " + spots + ")");
            var beats = new List<string>();
            for (int k = 0; k < perBeat.Length; k++)
                beats.Add(B.BeatNames[k] + " " + (perBeatN[k] > 0 ? F(perBeat[k] / perBeatN[k]) : "-") + " %");
            Note("V3 on screen, by beat", string.Join(", ", beats));
            Note("V3 what hides the way (share of all " + points + " points ahead)", Top(why, points, 10));
            for (int k = 0; k < whyBeat.Length; k++)
                if (allBeat[k] > 0) Note("V3 what hides it in " + B.BeatNames[k], Top(whyBeat[k], allBeat[k], 4));
            Note("V6 the same with the points 1.2 m over the floor (a pawn's chest: who is on the way, not its floor)",
                 F(spots > 0 ? chestSum / spots : 0f) + " % on average");

            // At each beat's start: where that beat goes (its landmark) on screen, and whether something hides it.
            var marks = new[]
            {
                ("the still's neck", V(0f, 12f, 42f)), ("the west athanor", V(-29f, 8f, 50f)), ("the west valve board and its circles", V(-21.67f, B.L1 + B.BoardUp + 1.2f, 56.32f)),
                ("the cooling worm", V(26.5f, 11f, 49f)), ("the east valve board and its circles", V(20.25f, B.L3 + B.BoardUp + 1.2f, 37.4f)), ("the pressure fork's circles", B.OnAxis(0f, -B.ForkRow, B.L4 + .9f)),
                ("the cooling tank's lid", B.OnAxis(0f, 0f, B.L4 + .9f)),
            };
            for (int k = 0; k < B.BeatStarts.Length; k++)
            {
                float s = DistanceOf(walk, B.BeatStarts[k]) + .5f;
                Vector3 p = PointAt(walk, s, out var on);
                PlaceCamera(eye, p, WayAt(on));
                Vector3 m = frame.TransformPoint(marks[k].Item2);
                Vector3 vp = eye.WorldToViewportPoint(m);
                bool onScreen = vp.z > .1f && vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f;
                Vector3 d = m - eye.transform.position;
                bool clear = !Physics.Raycast(eye.transform.position, d.normalized, out var hit, d.magnitude - 1.5f, ~0, QueryTriggerInteraction.Ignore);
                Check("V4 at the start of " + B.BeatNames[k] + ": " + marks[k].Item1 + " on screen", onScreen,
                      "viewport " + F(vp.x) + ", " + F(vp.y) + (clear ? ", not hidden" : ", hidden by " + hit.collider.name));
            }
            {
                // From the entry: the end (the receiving flask over the north door) on screen too.
                PlaceCamera(eye, V(0f, 0f, .5f), Vector3.forward);
                Vector3 vp = eye.WorldToViewportPoint(frame.TransformPoint(V(0f, B.L4 + 1f, 78f)));
                Note("V5 from the entry: the receiving flask's landing (the end)", "viewport " + F(vp.x) + ", " + F(vp.y) + (vp.z > .1f && vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f ? " - on screen" : " - off screen"));
            }
            // ⑦ (12-28, the user: "냉각 통으로 가야 할 지 출구 쪽으로 가는 건지 명확하지 않아"): from where the deck goes over into the landing,
            // from between its circles and from the lid - the camera along the fork's line - the lid's ring, the flask's and the exit's
            // door are on screen one behind the other, about the middle, and nothing hides them.
            {
                Vector3 way = B.OnAxis(0f, 1f, 0f) - B.OnAxis(0f, 0f, 0f);
                var goals = new[] { ("the lid's gold ring", B.TankLanding + Vector3.up * 1.2f), ("the flask's gold ring", B.FlaskLanding + Vector3.up * 1.2f), ("the exit's door", V(0f, B.L4 + 1.8f, B.ExitZ - .1f)) };
                foreach (var (name, from, first) in new[] { ("over the neck", B.OnAxis(0f, -15.3f, B.L4), 0), ("between the landing's circles", B.OnAxis(0f, -B.ForkRow, B.L4), 0), ("on the lid", B.OnAxis(0f, .3f, B.L4), 1) })
                {
                    PlaceCamera(eye, from, way);
                    bool ok = true;
                    var parts = new List<string>();
                    for (int g = first; g < goals.Length; g++)
                    {
                        Vector3 at = frame.TransformPoint(goals[g].Item2), vp = eye.WorldToViewportPoint(at), d = at - eye.transform.position;
                        bool seen = vp.z > .1f && vp.x > .3f && vp.x < .7f && vp.y > .05f && vp.y < .97f;
                        bool clear = !Physics.Raycast(eye.transform.position, d.normalized, out var hit, d.magnitude - .4f, ~0, QueryTriggerInteraction.Ignore);
                        ok &= seen && clear;
                        parts.Add(goals[g].Item1 + " at " + F(vp.x) + ", " + F(vp.y) + (clear ? "" : " hidden by " + hit.collider.name));
                    }
                    Check("V7 the pressure fork from " + name + ": where to go, in one line", ok, string.Join("; ", parts));
                }
            }
            Object.DestroyImmediate(eye.gameObject);
        }

        // ------------------------------------------------------------------ rays

        // Every device (and its pictures) where the clock has it at `time`.
        static void Pose(double time)
        {
            foreach (var p in frame.GetComponentsInChildren<IAlchemyPicture>(true)) p.PosePicture(time);
            Physics.SyncTransforms();
        }

        static void Under(string name, Vector3 from, float expect)
        {
            Vector3 o = frame.TransformPoint(from);
            bool hit = Physics.Raycast(o, Vector3.down, out var floor, 40f, ~0, QueryTriggerInteraction.Ignore);
            float at = hit ? frame.InverseTransformPoint(floor.point).y : float.NaN;
            Check(name, hit && Mathf.Abs(at - expect) < .1f, hit ? floor.collider.name + " at y " + F(at) : "nothing under " + Vs(from));
        }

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
            if (rb != null && !rb.isKinematic) return false;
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

        static void Pictures(ForkPipes forks)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Log("NOT RUN: pictures (no graphics device)"); return; }
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            var sun = new GameObject("Validation sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(58f, -30f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Validation camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .1f; camera.farClipPlane = 900f;
            Log("");
            Log("== Pictures (each at a clock time: where the shared clock puts every device)");
            Shot("al_01_overview", .3, V(0f, 120f, 10f), V(0f, 0f, 42f), 52f);
            Shot("al_02_overview_from_the_southwest", .3, V(-62f, 62f, -18f), V(0f, 9f, 46f), 56f);
            Shot("al_03_under_the_ceiling_from_the_door", .3, V(0f, 1.6f, 1f), V(0f, 14f, 46f), 64f, true);
            Shot("al_04_stem_bellows_blowing", .6, V(-7f, 9f, 3f), V(2f, 2f, 18f), 62f);
            double wave = First(t => T.JointOpenAt(2, t) && T.JointOpenAt(3, t));
            Shot("al_05_west_bridge_joints", wave, V(0f, 10f, 29f), V(-19f, 4f, 40f), 62f);
            Shot("al_06_west_athanor_steam_jumps", T.Beat - .3, V(-33f, 9f, 61f), V(-19f, 5f, 56f), 62f);
            Shot("al_06b_west_steam_jump_throwing", T.Beat + .15, V(-33f, 9f, 61f), V(-19f, 5f, 56f), 62f);
            // The two jumps' arcs as a line of beads from each circle's middle (pictures made for these shots only).
            var beads = new GameObject("Validation jump arcs");
            beads.transform.SetParent(frame, false);
            foreach (var j in Jumps(frame))
            {
                float g = -Physics.gravity.y;
                Vector3 v = j.ThrowFor(j.FloorAt, false);
                float flight = LaunchPad.ArcSeconds(j.Landing.y - j.FloorAt.y, j.Clearance, g);
                for (int i = 0; i <= 24; i++)
                {
                    float t = flight * i / 24f;
                    YardKit.Ball(beads.transform, "Validation arc bead", j.FloorAt + v * t + Vector3.down * (.5f * g * t * t) + Vector3.up * .9f, .45f, YardKit.Gold, YardKit.Solid.None);
                }
            }
            Shot("al_14_super_jump_arcs_west", .3, V(-18f, 21f, 30f), V(-9f, 7f, 56f), 64f);
            Shot("al_15_super_jump_arcs_east", .3, V(18f, 27f, 18f), V(8f, 15f, 39f), 64f);
            Object.DestroyImmediate(beads);
            Shot("al_07_neck_ring_and_east_bridge", .3, V(-5f, 13f, 61f), V(20f, 9f, 50f), 64f);
            // The worm face on (its outward normal), the beam pump and the bridge's end in front of it.
            Shot("al_08_cooling_worm_slug", (2f + .3f) / T.SlugV, B.Polar(B.EastT, B.TowerR + 11f, B.WormDeg - 8f, 12.5f),
                 B.Polar(B.EastT, B.TowerR, B.WormDeg, 10.8f), 52f);
            Shot("al_09_east_athanor_pots_foaming", .5, B.Polar(B.EastT, 9.5f, -15f, 23f), B.Polar(B.EastT, 2f, 10f, B.L3), 70f);
            Shot("al_10_top_deck_steam_ring", .35, V(-13f, 23f, 34f), V(-3f, 17.6f, 46f), 62f);
            // ⑦ The pressure fork throwing (row 1 at 5 s: every column as tall until a weak one has burst), then
            // every circle's throw as beads: gold the strong ones, slate the weak ones (pictures made for these shots only).
            Shot("al_16_pressure_fork_throwing", T.Pulse + .15, B.OnAxis(-13f, -17f, B.L4 + 8f), B.OnAxis(1f, -4f, B.L4), 62f);
            var forkBeads = new GameObject("Validation fork arcs");
            forkBeads.transform.SetParent(frame, false);
            for (int k = 0; k < forks.Count; k++)
            {
                var j = forks[k];
                float g = -Physics.gravity.y;
                bool weak = j.WeakOn(j.NextFire(2.5));
                Vector3 v = j.ThrowFor(j.FloorAt, weak);
                float flight = weak ? 2f * v.y / g + .9f : LaunchPad.ArcSeconds(0f, j.Clearance, g);
                for (int i = 0; i <= 30; i++)
                {
                    float t = flight * i / 30f;
                    YardKit.Ball(forkBeads.transform, "Validation arc bead", j.FloorAt + v * t + Vector3.down * (.5f * g * t * t) + Vector3.up * .9f, .45f,
                                 weak ? RoyalClockTowerLook.NoClimb : YardKit.Gold, YardKit.Solid.None);
                }
            }
            // (At 2.5 s no circle's column is up: the lid's show themselves 1.4 s before 4.5 s.)
            Shot("al_17_pressure_fork_arcs", 2.5, B.OnAxis(-22f, -14f, B.L4 + 11f), B.OnAxis(2f, -2f, B.L4 - 3f), 62f);
            Shot("al_18_tank_lid_arcs", 2.5, B.OnAxis(18f, -5f, B.L4 + 10f), B.OnAxis(0f, 5f, B.L4 - 2f), 62f);
            Shot("al_19_pressure_fork_top", 2.5, V(-3f, 62f, 62f), V(-3f, 0f, 64f), 46f);
            Object.DestroyImmediate(forkBeads);
            // The pressure fork as if a round had gone on: weak circles that threw someone burst (scorched, leaking steam),
            // the strong ones gilded.
            for (int k = 0; k < 4; k++) forks.PretendForPicture(k, forks[k].Weak && k % 2 == 0, !forks[k].Weak);
            Shot("al_11_pressure_fork_traces", 2.5, B.OnAxis(3f, -20f, B.L4 + 5f), B.OnAxis(0f, -9f, B.L4), 62f);
            Shot("al_12_tank_and_flask", 4.0, B.OnAxis(12f, -8f, B.L4 + 7f), B.OnAxis(-1f, 5f, B.L4), 62f);
            Shot("al_13_flask_to_the_exit", .3, V(8f, 21.5f, 69f), V(-1f, 18f, 80f), 62f);
            for (int k = 0; k < forks.Count; k++) forks.PretendForPicture(k, false, false);
            // The game's camera at each beat's start.
            var walk = Walk(out _);
            for (int k = 0; k < B.BeatStarts.Length; k++)
            {
                Vector3 p = PointAt(walk, DistanceOf(walk, B.BeatStarts[k]) + .5f, out var on);
                GameCamera(p, WayAt(on), out var eye, out var look);
                ShotWorld("al_gc_" + (k + 1), .3, eye, look, 60f);
            }
            // The game's camera where the user stood (12-28): on the west jump's circles, over the fork's neck with every column
            // up, between its circles, and on the lid while a circle shows itself, as it throws.
            void Game(string name, double time, Vector3 feet, Vector3 toward)
            {
                Vector3 way = toward - feet;
                way.y = 0f;
                GameCamera(feet, way.normalized, out var eye, out var look);
                ShotWorld(name, time, eye, look, 60f);
            }
            Game("al_20_game_west_jumps", .3, B.Hop3From[0] + V(-2.6f, 0f, 0f), B.Hop3To[0]);
            Game("al_21_game_east_jumps", .3, B.Hop5From[0] + V(2.6f, 0f, 0f), B.Hop5To[0]);
            Game("al_22_game_fork_start", .5, B.CheckpointAt[10], B.TankLanding);
            Game("al_23_game_fork_throwing", T.Pulse + .1, B.CheckpointAt[10], B.TankLanding);
            Game("al_24_game_fork_circles", 2.5, B.OnAxis(0f, -B.ForkRow, B.L4), B.TankLanding);
            Game("al_25_game_lid_waiting", 2.5, B.TankLanding, B.FlaskLanding);
            Game("al_26_game_lid_telling", T.RowPhase2 - .5, B.TankLanding, B.FlaskLanding);
            Game("al_27_game_lid_throwing", T.RowPhase2 + .1, B.TankLanding, B.FlaskLanding);
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(sun.gameObject);
        }

        static void Shot(string name, double time, Vector3 eye, Vector3 target, float fieldOfView, bool roof = false)
        {
            Vector3 e = frame.TransformPoint(eye);
            ShotWorld(name, time, e, Quaternion.LookRotation(frame.TransformPoint(target) - e, Vector3.up), fieldOfView, roof);
        }

        static void ShotWorld(string name, double time, Vector3 eye, Quaternion look, float fieldOfView, bool roof = false)
        {
            var roofGroup = frame.Find(B.RoofName);
            if (roofGroup != null) roofGroup.gameObject.SetActive(roof);
            try { ShotTaken(name, time, eye, look, fieldOfView); }
            finally { if (roofGroup != null) roofGroup.gameObject.SetActive(true); }
        }

        static void ShotTaken(string name, double time, Vector3 eye, Quaternion look, float fieldOfView)
        {
            Pose(time);
            foreach (var light in frame.GetComponentsInChildren<LandingLight>(true)) light.SeenFrom(eye);
            const int width = 1600, height = 900;
            camera.transform.SetPositionAndRotation(eye, look);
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

    // The lab in Play Mode for 16 s, offline (the obstacle clock is the scene's time), with stand-ins (StandIn: a body that
    // can be driven, hit, thrown, blown and teleported) where each device should or should not reach them: on the stem in
    // the wind and in a shield's lee, on the west steam jumps (one, then four at once), on an east steam jump, hanging on the worm and standing at its foot, by a pot and on checkpoint 8, on the top deck
    // standing, lying (a dive) and on the vent-free side, on the pressure fork's strong and a weak circle of the landing and
    // of the tank's lid. Also: the joints' floors against the clock. Then (12-28) the real pawn on every super jump: where it
    // comes down and how far it slides. Still nobody runs it.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalAlchemyLabPlayCheck.RunPlayBatch -logFile <file>
    // Results: Logs/RoyalAlchemyLabValidation/play.txt.
    [InitializeOnLoad]
    public static class RoyalAlchemyLabPlayCheck
    {
        const string ActiveKey = "ChessFight.R1122.Lab.Play", ExitKey = "ChessFight.R1122.Lab.Exit", BadKey = "ChessFight.R1122.Lab.Bad";
        const string Folder = "Logs/RoyalAlchemyLabValidation", Report = "play.txt";
        const double Watch = 16.0, Limit = 420.0;

        static readonly List<string> errors = new List<string>();
        static readonly List<string> failures = new List<string>();
        static GameObject placed;
        static Transform lab;
        static double began, placedAt;
        static int steps, jointMismatch;
        static StandIn windIn, windLee, westOne, eastOne, climber, atFoot, byPot, onCp8, lidStand, lidDive, lidFree, forkStrong, forkWeak, tankStrong, tankWeak;
        static readonly List<StandIn> crowd = new List<StandIn>();
        static readonly List<(int checkpoint, StandIn s)> respawned = new List<(int, StandIn)>();
        static int forkStrongCircle, forkWeakCircle, tankStrongCircle, tankWeakCircle;

        // The second part (12-28, the user: "슈퍼 점프를 한 후 착지를 해야 하는데 미끄러져서 낙하 되는 경우가 많아 딱 착지 하게 해줘"): the real pawn
        // (the RagdollPawn prefab) on every super jump, standing or running at the ring all the way.
        const string PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const double RealWatch = 28.0;

        sealed class Real
        {
            public string name;
            public SteamJump jump;
            public Vector3 off, start, to, landed, after;
            public long fire;
            public double at;
            public bool runs, placed, flew, down;
            public int together = 3;   // how many the throw takes
            public float free = .35f;  // m off its place it may come down and slide (a pack jostles)
            public GameObject go;
            public ICharacterDriver driver;
            public IMiniGamePawn pawn;
            public double downAt;
            public float speedAfter = -1f, slid = -1f, high, low = float.MaxValue, top, tip;
            public bool fell, beside;   // knocked down by the landing; another landed next to it (0.9 m); the hips over the floor and off upright, .6 s from the touch on
            public Vector3 Feet => lab.InverseTransformPoint(((ILaunchable)driver).LaunchFrom);
        }

        static readonly List<Real> reals = new List<Real>();
        static readonly List<GameObject> standIns = new List<GameObject>();
        static bool judged;
        static double realFrom;

        sealed class StandIn : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable, IWindReceiver
        {
            public float feet;
            public readonly List<(double at, Vector3 push, float down, bool drop)> Hits = new List<(double, Vector3, float, bool)>();
            public readonly List<(double at, Vector3 to)> Teleports = new List<(double, Vector3)>();
            public readonly List<double> Blows = new List<double>();
            public readonly List<(double at, Vector3 from, Vector3 velocity)> Launches = new List<(double, Vector3, Vector3)>();
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation)
            {
                Teleports.Add((ObstacleClock.Now, position));
                transform.SetPositionAndRotation(position + Vector3.up * feet, rotation);
            }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) =>
                Hits.Add((ObstacleClock.Now, push, knockdownSeconds, dropFromWallOrRide));
            public Vector3 LaunchFrom => transform.position + Vector3.down * feet;
            public void Launch(Vector3 velocity) => Launches.Add((ObstacleClock.Now, LaunchFrom, velocity));
            public bool Blow(Vector3 velocity) { Blows.Add(ObstacleClock.Now); return true; }
        }

        static StandIn Place(string name, Vector3 feetLocal, float height = 1.6f)
        {
            var go = new GameObject("R1122 stand-in " + name);
            go.transform.SetParent(lab, false);
            go.transform.localPosition = feetLocal + Vector3.up * (height * .5f);
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            var s = go.AddComponent<StandIn>();
            s.feet = height * .5f;
            standIns.Add(go);
            return s;
        }

        static RoyalAlchemyLabPlayCheck()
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
            if (value.Length > 0) Debug.Log("[RoyalAlchemyLab] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Alchemy Lab (Play)", false, 218)]
        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1122 Royal Alchemy Lab in Play (" +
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
                errors.Clear(); failures.Clear(); crowd.Clear(); respawned.Clear(); reals.Clear(); standIns.Clear();
                judged = false;
                editorSearch = 0;
                placed = null; lab = null;
                steps = jointMismatch = 0;
                windIn = windLee = westOne = eastOne = climber = atFoot = byPot = onCp8 = lidStand = lidDive = lidFree = forkStrong = forkWeak = tankStrong = tankWeak = null;
                began = EditorApplication.timeSinceStartup;
                Application.logMessageReceived += OnLog;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
        }

        static int editorSearch;

        static void OnLog(string condition, string stack, LogType type)
        {
            if (condition != null && condition.StartsWith("Host type is not matching any asset type") && condition.Contains(".urtshader")) return;
            // Unity's own search index starting up in a batch run (UnityEditor.Search.SearchInit, PITFALLS R312), not the lab.
            if (stack != null && stack.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup")) { editorSearch++; return; }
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
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalAlchemyLabValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    lab = placed.transform.Find(RoyalAlchemyLabSection.ContentName + "/" + B.FrameName);
                    // ① On the stem in bellows 1's wind (gusts at 0, 5, 10, 15 s), and in the lee of the shield at z 16.5.
                    windIn = Place("on the stem in the wind", V(-1f, B.StemY(14.5f), 14.5f));
                    windLee = Place("in a shield's lee", V(1.2f, B.StemY(16.5f), 16.5f));
                    // ③ On west steam jump 1 (throws at 10 s), four on west steam jump 2. A stand-in is not thrown: it stays and
                    // records the throw (StandIn.Launch).
                    westOne = Place("on west steam jump 1", B.Hop3From[0]);
                    for (int i = 0; i < 4; i++) crowd.Add(Place("on west steam jump 2 (" + (i + 1) + ")", B.Hop3From[1] + V(-.9f + .6f * i, 0f, .5f * (i % 2) - .25f)));
                    // ⑤ On east steam jump 2 (throws at 5, 15 s).
                    eastOne = Place("on east steam jump 2", B.Hop5From[1]);
                    // ④ Hanging on the worm (hands 3.3 m over its foot: the slug there at 1.53 s of each 3) and standing at its foot.
                    Vector3 worm = new Vector3(Mathf.Cos(B.WormDeg * Mathf.Deg2Rad), 0f, Mathf.Sin(B.WormDeg * Mathf.Deg2Rad));
                    Vector3 foot = B.Polar(B.EastT, B.TowerR + B.WormDepth, B.WormDeg, B.L2);
                    // (The one standing is 0.9 m round from the climber: under its feet it would be the climber's ground.)
                    Vector3 round = new Vector3(-worm.z, 0f, worm.x);
                    climber = Place("hanging on the worm", foot + worm * .35f + Vector3.up * 1.7f);
                    atFoot = Place("standing at the worm's foot", foot + worm * .6f + round * .9f);
                    // ⑤ By pot 3 on the walk (it boils over at 4 - 6 s, 10 - 12 s), and on checkpoint 8, past them.
                    byPot = Place("by pot 3 on the walk", B.Polar(B.EastT, 6f, -75f, B.L3));
                    onCp8 = Place("on checkpoint 8 (the pier past the pots)", B.CheckpointAt[8]);
                    // ⑥ On the top deck: standing at 200 degrees (the ring passes 6 m at 0.33 s of each 2.5), lying there, and
                    // standing at 125 degrees (no vents).
                    lidStand = Place("standing on the deck in the steam", B.Polar(B.StillC, 6f, 200f, B.L4));
                    lidDive = Place("lying on the deck in the steam (a dive)", B.Polar(B.StillC, 6f, 196f, B.L4), .5f);
                    lidFree = Place("standing on the deck's vent-free side", B.Polar(B.StillC, 6f, 125f, B.L4));
                    return;
                }
                if (!judged && forkStrong == null)
                {
                    // After the section's Start (the seed's strong circle, the lid's at each throw): ⑦ on the landing's strong circle
                    // and a weak one (throws at 5, 10, 15 s), on two of the tank lid's (4.5, 9.5, 14.5 s: strong in turn).
                    var forks = placed.GetComponentInChildren<ForkPipes>();
                    forkStrongCircle = ForkPipes.CircleOf(0, forks.Strong);
                    forkWeakCircle = ForkPipes.CircleOf(0, (forks.Strong + 1) % 4);
                    tankStrongCircle = ForkPipes.CircleOf(1, forks.LidStrong(0));
                    tankWeakCircle = ForkPipes.CircleOf(1, (forks.LidStrong(0) + 1) % 3);
                    forkStrong = Place("on the landing's strong circle", forks[forkStrongCircle].FloorAt);
                    forkWeak = Place("on a weak landing circle", forks[forkWeakCircle].FloorAt);
                    tankStrong = Place("on the tank lid's first strong circle", forks[tankStrongCircle].FloorAt);
                    tankWeak = Place("on another of the lid's", forks[tankWeakCircle].FloorAt);
                    // Whoever comes back: one on every respawn spot of every checkpoint (12-20: checkpoint 9 stood in the
                    // steam ring, and the user died there again at once).
                    foreach (var cp in placed.GetComponentsInChildren<CourseCheckpoint>())
                        for (int i = 0; i < cp.SpotCount; i++)
                            respawned.Add((cp.Number, Place("back at checkpoint " + cp.Number + " (" + (i + 1) + ")", Local(cp.SpotWorld(i)))));
                    return;
                }
                if (!judged)
                {
                    Sample();
                    if (Time.timeAsDouble - placedAt < Watch) return;
                    Judge();
                    judged = true;
                    // (they are solid and stand on the lab, not under the prefab: one left on a circle stops the real pawns' take-off)
                    foreach (var go in standIns) Object.Destroy(go);
                    standIns.Clear();
                    realFrom = ObstacleClock.Now;
                    PlanReals();
                    return;
                }
                RunReals();
                if (ObstacleClock.Now - realFrom < RealWatch) return;
                JudgeReals();
            }
            catch (Exception e)
            {
                Log("FAIL  P0 run: " + e.GetType().Name + ": " + e.Message);
                failures.Add("P0");
            }
            Stop();
        }

        // Each frame: the joints' floors against the clock (a step's grace).
        static void Sample()
        {
            steps++;
            double now = ObstacleClock.Now, before = now - .05;
            foreach (var j in placed.GetComponentsInChildren<PipeJoint>())
                if (j.Open != T.JointOpenAt(j.Index, now) && j.Open != T.JointOpenAt(j.Index, before)) jointMismatch++;
        }

        static void Judge()
        {
            double now = ObstacleClock.Now;
            Log("");
            Log("== After " + F(Time.timeAsDouble - placedAt) + " s in Play (clock " + F(now) + " s, " + steps + " frames)");
            Check("P1 the joints' floors open and shut on time", jointMismatch == 0, jointMismatch + " mismatches over " + steps + " frames");

            Log("");
            Log("== The stand-ins");
            Check("P10 bellows 1 blows whoever is on the stem in its wind, only while it blows (0 - 1, 5 - 6, 10 - 11, 15 - 16 s)",
                  windIn.Blows.Count > 20 && windIn.Blows.TrueForAll(t => T.GustOn(0, t) || T.GustOn(0, t - .05)), Blows(windIn));
            Check("P11 behind a shield nobody is blown", windLee.Blows.Count == 0, Blows(windLee));
            Check("P12 west steam jump 1 throws whoever stands on it at 10 s, once, onto the neck ring's spot",
                  westOne.Launches.Count == 1 && Math.Abs(westOne.Launches[0].at - 10.0) < .2 && (Lands(westOne, 0, B.L2) - B.Hop3To[0]).magnitude < .15f, Launches(westOne, B.L2));
            int went = 0;
            var down = new List<Vector3>();
            foreach (var c in crowd)
                if (c.Launches.Count == 1 && Math.Abs(c.Launches[0].at - 10.0) < .2) { went++; down.Add(Lands(c, 0, B.L2)); }
            Check("P13 four on west steam jump 2: all four thrown at 10 s", went == 4, went + " thrown");
            bool spread = down.Count == 4;
            float far = 0f, near = float.MaxValue;
            for (int a = 0; a < down.Count; a++)
            {
                far = Mathf.Max(far, (down[a] - B.Hop3To[1]).magnitude);
                for (int c = a + 1; c < down.Count; c++) near = Mathf.Min(near, (down[a] - down[c]).magnitude);
            }
            spread &= far <= T.JumpSpread * B.CircleD * .5f + .05f && near > .1f;
            Check("P14 the four come down round its spot on the neck ring, as far apart as they stood x " + F(T.JumpSpread) + " (not on one point)",
                  spread, "farthest " + F(far) + " m from the spot, nearest two " + F(near) + " m apart");
            Check("P15 east steam jump 2 throws whoever stands on it at 5 s (and 15 s: a stand-in stays), onto the top deck's spot",
                  eastOne.Launches.Count >= 1 && Math.Abs(eastOne.Launches[0].at - 5.0) < .2 && (Lands(eastOne, 0, B.L4) - B.Hop5To[1]).magnitude < .15f, Launches(eastOne, B.L4));
            Check("P16 the slug lets go whoever hangs on the worm with their hands at it (1.53 s of each 3), once a slug",
                  climber.Hits.Count >= 4 && climber.Hits.TrueForAll(h => h.drop && Math.Abs(T.Mod(h.at, T.PumpCycle) - 1.55) < .25) && Distinct(climber, t => (long)Math.Floor(t / T.PumpCycle)),
                  Hits(climber));
            Check("P17 standing at the worm's foot: nothing", atFoot.Hits.Count == 0, Hits(atFoot));
            Check("P18 pot 3's foam throws whoever is by it off the athanor (4 s, 10 s), once a foam",
                  byPot.Hits.Count == 2 && byPot.Hits.TrueForAll(h => h.down > 0f && h.push.y > 1f) && Math.Abs(byPot.Hits[0].at - 4.0) < .2 && Math.Abs(byPot.Hits[1].at - 10.0) < .2,
                  Hits(byPot));
            Check("P19 on checkpoint 8 no foam reaches", onCp8.Hits.Count == 0, Hits(onCp8));
            Check("P20 the steam ring knocks whoever stands on the deck in the steam (6 m: 0.33 s of each 2.5), once a ring",
                  lidStand.Hits.Count >= 5 && lidStand.Hits.TrueForAll(h => h.down > 0f) && Distinct(lidStand, t => T.RingIndex(t)), Hits(lidStand));
            Check("P21 lying down (a dive) the ring passes over", lidDive.Hits.Count == 0, Hits(lidDive));
            Check("P22 on the deck's vent-free side: nothing", lidFree.Hits.Count == 0, Hits(lidFree));
            var forks = placed.GetComponentInChildren<ForkPipes>();
            // (A stand-in is not thrown, so it stays on its circle and is thrown at every pulse: 5, 10, 15 s and 4.5, 9.5, 14.5 s.)
            Check("P23 the landing's strong circle throws whoever stands on it at 5 s onto the tank lid's gold ring; its rim turns gold, nothing bursts",
                  forkStrong.Launches.Count >= 1 && Math.Abs(forkStrong.Launches[0].at - 5.0) < .2 && (Lands(forkStrong, 0, B.L4) - B.TankLanding).magnitude < .15f
                  && forks.Gold(forkStrongCircle) && !forks.Burst(forkStrongCircle), Launches(forkStrong, B.L4) + ", gold " + forks.Gold(forkStrongCircle));
            bool weakPast = forkWeak.Launches.Count >= 1 && RoyalAlchemyLabValidation.OutOfFork(Lands(forkWeak, 0, B.L4)) > .5f;
            Check("P24 a weak landing circle throws whoever stands on it at 5 s as high but short: back at 17.6 m in the air past the landing's edge, where it aims; it bursts (scorched, leaking)",
                  forkWeak.Launches.Count >= 1 && Math.Abs(forkWeak.Launches[0].at - 5.0) < .2 && (Lands(forkWeak, 0, B.L4) - B.ShortTo(forkWeakCircle)).magnitude < .15f && weakPast
                  && forkStrong.Launches.Count >= 1 && Mathf.Abs(forkWeak.Launches[0].velocity.y - forkStrong.Launches[0].velocity.y) < .05f
                  && forks.Burst(forkWeakCircle) && !forks.Gold(forkWeakCircle), Launches(forkWeak, B.L4) + ", burst " + forks.Burst(forkWeakCircle));
            bool Turns(StandIn s, int circle, out string how)
            {
                var parts = new List<string>();
                bool ok = s.Launches.Count == 3;
                int over = 0;
                for (int i = 0; i < s.Launches.Count; i++)
                {
                    long fire = T.Fires(T.Pulse, T.RowPhase2, s.Launches[i].at + .02);
                    bool strong = forks.LidStrong(fire) == circle - 4;
                    Vector3 down = Lands(s, i, B.L4);
                    ok &= Math.Abs(s.Launches[i].at - (T.RowPhase2 + i * T.Pulse)) < .2 && (down - (strong ? B.FlaskLanding : B.ShortTo(circle))).magnitude < .15f
                          && (strong || new Vector2(down.x - B.TankC.x, down.z - B.TankC.y).magnitude > B.TankR + .5f);
                    if (strong) over++;
                    parts.Add(F(s.Launches[i].at) + " s " + (strong ? "over" : "short") + " at " + down.ToString("0.00"));
                }
                how = string.Join(", ", parts);
                return ok && over < 3;
            }
            Check("P25 a tank-lid circle throws at 4.5, 9.5, 14.5 s: onto the flask's gold ring when the pressure is on it, else off the lid", Turns(tankStrong, tankStrongCircle, out string turnsA), turnsA);
            Check("P26 so does another; nothing on the lid bursts or stays gold", Turns(tankWeak, tankWeakCircle, out string turnsB)
                  && !forks.Burst(tankStrongCircle) && !forks.Burst(tankWeakCircle) && !forks.Gold(tankStrongCircle) && !forks.Gold(tankWeakCircle), turnsB);
            var stillAt = new SortedDictionary<int, (int spots, int hit, int thrown, int blown)>();
            foreach (var (number, s) in respawned)
            {
                stillAt.TryGetValue(number, out var c);
                stillAt[number] = (c.spots + 1, c.hit + s.Hits.Count, c.thrown + s.Launches.Count, c.blown + s.Blows.Count);
            }
            foreach (var pair in stillAt)
                Check("P27 back at checkpoint " + pair.Key + ": nothing hits, throws or blows whoever stands on its " + pair.Value.spots + " respawn spots for 16 s",
                      pair.Value.spots > 0 && pair.Value.hit == 0 && pair.Value.thrown == 0 && pair.Value.blown == 0,
                      pair.Value.hit + " hit(s), " + pair.Value.thrown + " throw(s), " + pair.Value.blown + " step(s) in the bellows' wind");
            if (editorSearch > 0) Log("NOTE  not counted: " + editorSearch + " error(s) from Unity's own search index starting up (UnityEditor.Search.SearchInit)");
        }

        static Vector3 Local(Vector3 world) => lab.InverseTransformPoint(world);

        // ------------------------------------------------------------------ the real pawn

        // On every strong circle, each at its next throw but the one it takes to be put there: in its middle, and on its edges
        // nearest and farthest from the ring, half of them with the stick held at the ring from before the throw until they are down.
        static void PlanReals()
        {
            var forks = placed.GetComponentInChildren<ForkPipes>();
            var all = new List<(string name, SteamJump jump)>();
            foreach (var j in placed.GetComponentsInChildren<SteamJump>())
                if (j.GetComponentInParent<ForkPipes>() == null) all.Add((j.name, j));
            all.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            all.Add(("the landing's strong circle", forks[forks.Strong]));
            double now = ObstacleClock.Now + 2.0;
            void Plan(string name, SteamJump j, long fire)
            {
                Vector3 way = j.Landing - j.FloorAt;
                way.y = 0f;
                way = way.normalized;
                Vector3 side = new Vector3(-way.z, 0f, way.x);
                float r = j.Radius - .35f;
                foreach (var (off, runs) in new[] { (way * r, true), (-way * r * .8f, false), (side * r, true) })
                    reals.Add(new Real { name = name + (off.sqrMagnitude < .01f ? "" : " " + F(Vector3.Dot(off, way)) + " m on, " + F(Vector3.Dot(off, side)) + " m aside") + (runs ? ", running at the ring" : ", standing"),
                                         jump = j, off = off, runs = runs, fire = fire, at = j.Phase + fire * (double)j.Period });
            }
            foreach (var (name, j) in all) Plan(name, j, j.NextFire(now));
            // A team and a half on one circle: six in a ring, shoulder to shoulder, the throw after. (East 2: the least floor ahead.)
            foreach (var j in new[] { all[1].jump, all[2].jump })
                for (int i = 0; i < 6; i++)
                    reals.Add(new Real { name = j.name + ", one of six at once (" + (i + 1) + ")", jump = j, off = Quaternion.Euler(0f, 60f * i, 0f) * new Vector3(0f, 0f, .9f), fire = j.NextFire(now) + 1,
                                         at = j.Phase + (j.NextFire(now) + 1) * (double)j.Period, together = 6, free = .7f });
            long first = forks[4].NextFire(now);
            for (long f = first; f < first + 3; f++) Plan("the lid's circle " + (forks.LidStrong(f) + 1), forks[4 + forks.LidStrong(f)], f);
        }

        // m of floor from a landing on the way it flew, up to 6.
        static float FloorAhead(Vector3 at, Vector3 way)
        {
            for (float d = 0f; d < 6f; d += .1f)
                if (!Physics.Raycast(lab.TransformPoint(at + way * d + Vector3.up * .4f), -lab.up, .9f, ~0, QueryTriggerInteraction.Ignore)) return d;
            return 6f;
        }

        static void RunReals()
        {
            double now = ObstacleClock.Now;
            foreach (var r in reals)
            {
                if (!r.placed)
                {
                    if (now < r.at - 1.2) continue;
                    r.placed = true;
                    Vector3 way = r.jump.Landing - r.jump.FloorAt;
                    way.y = 0f;
                    r.go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), lab.TransformPoint(r.jump.FloorAt + r.off + Vector3.up * .05f), Quaternion.LookRotation(lab.TransformDirection(way)));
                    r.driver = r.go.GetComponentInChildren<ICharacterDriver>();
                    r.pawn = r.go.GetComponentInChildren<IMiniGamePawn>();
                    r.driver.SetCommand(default);
                    continue;
                }
                if (r.go == null) continue;
                Vector3 feet = r.Feet;
                if (!r.flew && now < r.at) { r.start = feet; r.to = r.jump.TargetFor(feet, false); }
                if (!r.flew && now >= r.at && r.jump.Riding == r.together) r.flew = true;
                if (r.flew && !r.down)
                {
                    r.high = Mathf.Max(r.high, feet.y);
                    if (r.jump.Riding == 0) { r.down = true; r.downAt = now; r.landed = feet; }
                }
                // (the stick at the ring from just before the throw: on the circle itself it would walk off it)
                Vector3 to = r.to - feet;
                to.y = 0f;
                bool push = r.runs && now > r.at - .03 && !r.down;
                r.driver.SetCommand(push && to.sqrMagnitude > .01f ? new CharacterCommand { Move = lab.TransformDirection(to.normalized), Sprint = true } : default);
                if (!r.down) continue;
                if (now < r.downAt + .6)
                {
                    var hips = r.driver.FollowTarget;
                    float over = lab.InverseTransformPoint(hips.position).y - r.to.y;
                    r.fell |= r.pawn.Down;
                    foreach (var o in reals)
                        if (o != r && o.driver is MonoBehaviour live && live != null && o.driver.FollowTarget != null && Vector3.ProjectOnPlane(o.driver.FollowTarget.position - hips.position, Vector3.up).magnitude < .9f
                            && Mathf.Abs(o.driver.FollowTarget.position.y - hips.position.y) < 1f) r.beside = true;
                    r.low = Mathf.Min(r.low, over);
                    if (now > r.downAt + .05) r.top = Mathf.Max(r.top, over);
                    r.tip = Mathf.Max(r.tip, Vector3.Angle(hips.up, Vector3.up));
                }
                if (r.speedAfter < 0f && now > r.downAt + .5) r.speedAfter = new Vector2(r.pawn.HipsVelocity.x, r.pawn.HipsVelocity.z).magnitude;
                if (r.slid < 0f && now > r.downAt + 1.5)
                {
                    r.after = feet;
                    r.slid = new Vector2(feet.x - r.landed.x, feet.z - r.landed.z).magnitude;
                    Object.Destroy(r.go);
                }
            }
        }

        static void JudgeReals()
        {
            Log("");
            Log("== The real pawn on every super jump (the stick held at the ring from the throw to the landing where it says so)");
            int bad = 0, stiff = 0, alone = 0;
            foreach (var r in reals)
            {
                float off = new Vector2(r.landed.x - r.to.x, r.landed.z - r.to.z).magnitude;
                Vector3 way = Vector3.ProjectOnPlane(r.jump.Landing - r.jump.FloorAt, Vector3.up).normalized;
                float skid = Vector3.Dot(r.after - r.landed, way), left = FloorAhead(r.after, way);
                bool ok = r.flew && r.down && r.slid >= 0f && off < r.free && skid > (r.together == 6 ? .3f : .5f) && r.slid < 1.3f && left > .3f && Mathf.Abs(r.after.y - r.to.y) < .3f;
                if (!ok) bad++;
                Log((ok ? "      ok    " : "      BAD   ") + r.name + ": " + (!r.flew ? "never carried" : !r.down ? "never down" : "down " + F(off) + " m from its place at y " + F(r.landed.y) + ", slid " + F(r.slid) + " (" + F(skid) + " on, " + F(left) + " m of floor left)"
                    + " m in 1.5 s, " + F(r.speedAfter) + " m/s 0.5 s after, then at " + r.after.ToString("0.00") + ", " + F(r.high - r.to.y) + " m over the ring at the most; hips " + F(r.low) + " .. " + F(r.top) + " m over the floor, " + F(r.tip) + " degrees off upright" + (r.beside ? ", somebody beside it" : "") + (r.fell ? ", KNOCKED DOWN" : "")));
                if (!r.beside) alone++;
                if (r.fell || !(r.low < .22f && r.top > (r.beside ? .225f : .24f) && r.top < .36f && r.tip < 25f)) stiff++;
            }
            Check("P30 the real pawn thrown by a super jump comes down on its feet where it is meant to (0.35 m; one of six on a circle 0.7), skids on the way it flew (0.5 m or more, one of six 0.3; 1.3 at the most) and stops with 0.3 m of floor or more before it", bad == 0 && reals.Count >= 36, bad + " of " + reals.Count + " do not");
            // (Whoever lands against another is held down by it, so it only has to stand up again. 12-28, the user: "살짝만 작용 반작용 물리 작용 넣어줘 지금 너무 딱 착지 하는 느낌이야"; standing, the hips are .23 m over the floor)
            Check("P31 its knees give and the floor pushes it back up a little: the hips under .22 m, then over .24 (up to standing with somebody beside it) and under .36, it never tips past 25 degrees and is not knocked down", stiff == 0 && alone >= 10, stiff + " of " + reals.Count + " do not; " + alone + " landed with nobody beside them");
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

        // Where a recorded throw comes down at height `y` (the section's frame), under Physics.gravity: its later crossing.
        static Vector3 Lands(StandIn s, int k, float y)
        {
            var (_, fromWorld, v) = s.Launches[k];
            Vector3 from = Local(fromWorld), vl = lab.InverseTransformDirection(v);
            float g = -Physics.gravity.y, rise = y - from.y;
            float disc = vl.y * vl.y - 2f * g * rise;
            if (disc < 0f) return new Vector3(float.NaN, float.NaN, float.NaN);
            float t = (vl.y + Mathf.Sqrt(disc)) / g;
            return new Vector3(from.x + vl.x * t, y, from.z + vl.z * t);
        }

        static string Launches(StandIn s, float y)
        {
            var parts = new List<string>();
            for (int k = 0; k < s.Launches.Count; k++)
                parts.Add("clock " + F(s.Launches[k].at) + " s at " + s.Launches[k].velocity.magnitude.ToString("0.0") + " m/s, down at " + Lands(s, k, y).ToString("0.00"));
            return s.Launches.Count + " thrown" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "");
        }

        static string Blows(StandIn s)
        {
            if (s.Blows.Count == 0) return "0 blows";
            return s.Blows.Count + " blows, from " + F(s.Blows[0]) + " to " + F(s.Blows[s.Blows.Count - 1]) + " s";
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
