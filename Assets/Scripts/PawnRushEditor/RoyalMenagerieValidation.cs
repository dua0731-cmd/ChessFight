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
using B = ChessFight.PawnRush.RoyalMenagerieBuilder;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush.Editor
{
    // Checks for the royal menagerie's grey box (왕실 동물원, R1121), in Edit mode only: the prefab built by
    // RoyalMenagerieBuilder in a scratch scene, the section checks (SectionValidator), what is there, the animals' clock
    // (no leaps, the elephants' homes, sight over the way and where a caught pawn is set down, a pouch always open, the
    // crab file's ends, the crocodiles apart and their throws into the water), floors under the way and the drops,
    // which faces can be held, the net's top-out, the way seen from the game camera (the skill's 70 % / 15 % rule and the
    // landmark at each beat's start) and pictures with every animal where the shared clock has it. Nobody runs the course
    // here: whether a pawn dives into a pouch, keeps its feet on a neck or picks the right hand is for a person.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalMenagerieValidation.RunBatch -logFile <file>
    //         (Tools/Run-RoyalMenagerie.ps1 does it on a copy of the project)
    // Results: Logs/RoyalMenagerieValidation/menagerie.txt, sight.txt and *.png.
    public static class RoyalMenagerieValidation
    {
        public const string Folder = "Logs/RoyalMenagerieValidation";
        const string Report = "menagerie.txt", SightReport = "sight.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Early_1-7_RoyalMenagerie.prefab";
        const float Hug = .23f;   // RagdollTuning climbHug
        const float Jump = .87f;  // the pawn's jump (Docs: numbers.md)

        static readonly List<string> failures = new List<string>();
        static Transform frame;
        static Camera camera;

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string Vs(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[RoyalMenagerie] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name + ": " + detail);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Menagerie (Edit)", false, 217)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1121 royal menagerie checks (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "). Edit mode, not a play test: no pawn runs it.\n");
            failures.Clear();
            try { Run(); }
            catch (Exception e) { Check("E0 run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
            Log(failures.Count == 0 ? "ALL PASS" : failures.Count + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (prefab == null) { Check("E0 prefab", false, "none at " + SectionPrefab); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var menagerie = go.GetComponent<RoyalMenagerieSection>();
            var section = go.GetComponent<PawnRushSection>();
            if (menagerie == null || section == null) { Check("E0 prefab", false, "no RoyalMenagerieSection or PawnRushSection"); return; }
            B.Build(menagerie);
            var content = go.transform.Find(RoyalMenagerieSection.ContentName);
            frame = content.Find(B.FrameName);
            Physics.SyncTransforms();

            Log("");
            Log("== The section checks (SectionValidator)");
            var notes = new List<string>();
            var errors = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("      " + n);
            foreach (var e in errors) Log("      error: " + e);
            Check("E1 section checks", errors.Count == 0, errors.Count + " errors");
            Check("E1 entry and exit", section.EntryLocal.position == Vector3.zero && (section.ExitLocal.position - T.Exit).magnitude < .01f,
                  Vs(section.EntryLocal.position) + " -> " + Vs(section.ExitLocal.position));

            Log("");
            Log("== What is there");
            void Count<TC>(string what, int expected) where TC : Component
            {
                int n = content.GetComponentsInChildren<TC>(true).Length;
                Check("E2 " + what, n == expected, n + " (expected " + expected + ")");
            }
            Count<MeatLineTiger>("tigers", T.LineB.Length);
            Count<HuntingElephant>("hunting elephants", T.Elephants);
            Count<PouchKangaroo>("kangaroos", T.RooR.Length);
            Count<GiraffeNeck>("giraffes' necks", T.NeckR.Length);
            Count<BeachCrab>("crabs", 4);
            Count<BridgeCrocodile>("crocodiles beside the bridge", T.Crocs);
            Count<OrangutanHand>("orangutans' hands", T.Orangs * 2);
            Count<OrangutanHands>("the hands' draw", 1);
            Count<CourseCheckpoint>("checkpoints", 7);
            Count<ProgressPath>("progress path", 1);
            Count<IntendedGap>("crossings in the air (the kangaroos' hop, the necks)", 2);
            var kills = new HashSet<string>();
            foreach (var k in content.GetComponentsInChildren<KillVolume>(true)) kills.Add(k.name + " " + F(k.RespawnDelay) + " s");
            Check("E2 what ends a run (deep, ha-ha, giraffe pen, the pond, the waterfall pool)", kills.Count == 5, string.Join(" | ", kills));
            var way = B.Way();
            float length = 0f;
            for (int i = 1; i < way.Count; i++) length += (way[i].at - way[i - 1].at).magnitude;
            Log("      the way: " + way.Count + " points, " + F(length) + " m");

            Log("");
            Log("== The animals' clock");
            Clock();

            Log("");
            Log("== Floors, faces and holds");
            Geometry();

            var hands = content.GetComponentInChildren<OrangutanHands>(true);
            hands.Draw(1);
            Sight();
            Pictures(hands);
        }

        // ------------------------------------------------------------------ the clock

        // 12-22, the user having seen the tigers in Unity ("내려올 때 속도를 약간만 빠르게 ... 올라갈 때는 너무 느려 ... 꼭 지정된
        // 경로로만 갈 필요는 없어 ... 먹잇감에 다가가면 속도를 약간 감속하면서"): the runs' speeds as they move over five minutes, the
        // speed as it bites, how far the runs stray off their lines (their own each turn, none near another tiger), the
        // body never turning fast but on the spot, the wiggle's length each turn, and the gallop's phase running with the
        // ground covered (the paws never slide).
        static void TigerRuns()
        {
            float down = 0f, lane = 0f, bank = 0f, into = 0f, bite = 0f, turnRun = 0f, slide = 0f, stray = 0f, strayLane = 0f, least = float.MaxValue;
            float shortest = float.MaxValue, longest = 0f, close = float.MaxValue;
            string turnWhat = "-", slideWhat = "-";
            int runs = 0, alike = 0;
            const double dt = .01;
            for (int k = 0; k < T.LineB.Length; k++)
            {
                float most = 0f, before = float.NaN;
                bool begun = false;            // the run now seen from its start
                T.TigerDoes last = T.TigerDoes.Wiggle;
                Vector3 at = Vector3.zero;
                float yaw = 0f, track = 0f;
                for (double t = 0.0; t < 300.0; t += dt)
                {
                    var does = T.Tiger(k, t, out float r, out float y, out _, out _, out _, out float side, out float age, out float length);
                    Vector3 p = T.TigerAt(k, r, side);
                    long turn = T.TigerTurn(k, t);
                    bool up = does == T.TigerDoes.Up;
                    float d = does == T.TigerDoes.Down || up ? T.TigerTrack(k, turn, up, r) : 0f;
                    if (does == T.TigerDoes.Wiggle) { shortest = Mathf.Min(shortest, length); longest = Mathf.Max(longest, length); }
                    if (does == last && t > 0.0)
                    {
                        float v = (p - at).magnitude / (float)dt;
                        if (does == T.TigerDoes.Down) down = Mathf.Max(down, v);
                        if (up) { if (r < T.BankFoot - 1f) lane = Mathf.Max(lane, v); else if (r > T.BankFoot + 2f) bank = Mathf.Max(bank, v); }
                        if (does == T.TigerDoes.Catch)
                        {
                            into = Mathf.Max(into, v);
                            if (Mathf.Abs(age - .27f) < .006f) bite = Mathf.Max(bite, v);
                        }
                        if (does == T.TigerDoes.Down || up)
                        {
                            float w = Mathf.Abs(Mathf.DeltaAngle(yaw, y)) / (float)dt, off = Mathf.Abs((d - track) / Mathf.Max(1e-4f, (p - at).magnitude) - 1f);
                            if (w > turnRun) { turnRun = w; turnWhat = "tiger " + k + " " + does + " at " + F((float)t) + " s"; }
                            if (off > slide) { slide = off; slideWhat = "tiger " + k + " " + does + " at " + F(r) + " m"; }
                            most = Mathf.Abs(side) > Mathf.Abs(most) ? side : most;
                            if (r < T.BankFoot) strayLane = Mathf.Max(strayLane, Mathf.Abs(side));
                            // the tigers next to it now, both running
                            for (int o = 0; o < T.LineB.Length; o++)
                            {
                                if (o == k) continue;
                                T.Tiger(o, t, out float or, out _, out _, out _, out _, out float oside);
                                close = Mathf.Min(close, (T.TigerAt(o, or, oside) - p).magnitude);
                            }
                        }
                    }
                    if (does != last && begun)
                    {
                        runs++;
                        stray = Mathf.Max(stray, Mathf.Abs(most));
                        least = Mathf.Min(least, Mathf.Abs(most));
                        if (Mathf.Abs(most - before) < .02f) alike++;
                        before = most;
                        most = 0f;
                    }
                    if (does != last && t > 0.0) { begun = does == T.TigerDoes.Down || up; most = 0f; }
                    last = does; at = p; yaw = y; track = d;
                }
            }
            Check("E3 the tigers' runs (12-22): down about 9 m/s and up over 7, slowing to a walk as they bite", down > 8.5f && down < 10.5f && lane > 7.5f && bank > 6.5f && into <= 4.6f && bite < 2f,
                  "down at most " + F(down) + " m/s, up the lane " + F(lane) + ", up the bank " + F(bank) + " (along the slope); into the catch " + F(into) + ", at the bite "
                  + F(bite) + " m/s; tiger 1 down " + F(T.TigRunDown) + " s, up " + F(T.TigRunUp) + " s, " + F(T.TigCycle) + " s a turn");
            Check("E3 each run strays its own way off its line, never near another tiger", stray <= T.TigSwayMost * 1.02f && least > .15f && alike <= runs / 10 && close > 2.4f && longest - shortest > .3f,
                  runs + " runs over 5 minutes, off their lines at most " + F(least) + " .. " + F(stray) + " m (in the lane " + F(strayLane) + "), " + alike
                  + " within 2 cm of the one before's; two tigers' middles at least " + F(close) + " m apart; the wiggle " + F(shortest) + " .. " + F(longest) + " s");
            Check("E3 the gallop runs with the ground (the paws do not slide) and never spins", slide < .03f && turnRun < 200f,
                  "its stride off the ground covered at most " + F(slide * 100f) + " % (" + slideWhat + "); turning at most " + F(turnRun) + " deg/s (" + turnWhat + ")");
        }

        static void Clock()
        {
            Check("E3 the tigers' turn (straight lines 10 .. 12 s, the two bent ones at most 17 s)", T.TigCycle >= 10f && T.TigCycle <= 12f && T.TigCycleOf[4] <= 17f && T.TigCycleOf[5] <= 17f, F(T.TigCycle) + " s (bent lines " + F(T.TigCycleOf[4]) + " and " + F(T.TigCycleOf[5]) + " s, running down " + F(T.LineDistance(4, T.TigStop)) + " and " + F(T.LineDistance(5, T.TigStop)) + " m); run down " + F(T.TigRunDown) + " s, up " + F(T.TigRunUp) + " s; bank " + F(T.HillR - T.BankFoot) + " m across, its middle at " + F(T.BankDeg) + " degrees, rounded " + F(T.BankRound) + " m at foot and crest, hummocks up to " + F(T.BumpMost()) + " m");
            Check("E3 a tiger's nose stops at the rail", T.TigStop - T.TigL * .5f >= T.RailR,
                  "middle " + F(T.TigStop) + " m when it stops, its nose " + F(T.TigStop - T.TigL * .5f - T.RailR) + " m from the rail");
            TigerRuns();
            // 12-22 (the user: "장치 판정 변경하고 남은 점 보완"): the meat lump never runs through its tiger - drawn (not eaten,
            // not settling on the top where the mouth takes it), its middle is never inside the body, from the rump to 0.6 m
            // short of the mouth and its width, over two minutes of every line (it stops short of the lump, the lump runs
            // ahead of its mouth: RoyalMenagerieTimes.TigMeatRail, LumpUp)
            float lumpIn = float.NegativeInfinity;
            string lumpInWhat = "-";
            for (int k = 0; k < T.LineB.Length; k++)
                for (double t = 0.0; t < 120.0; t += .01)
                {
                    var does = T.Tiger(k, t, out float r, out float yaw, out _, out _, out float meat, out float side);
                    if (float.IsNaN(meat) || meat > T.LumpTop - T.MeatSettle) continue;
                    Vector3 rel = Quaternion.Euler(0f, -yaw, 0f) * (T.LinePoint(k, meat) - T.TigerAt(k, r, side));
                    float inside = Mathf.Min(Mathf.Min(rel.z + T.TigL * .5f, T.TigNose - .6f - rel.z), T.TigW * .5f - Mathf.Abs(rel.x));
                    if (inside > lumpIn) { lumpIn = inside; lumpInWhat = "tiger " + k + " " + does + " at " + F((float)t) + " s"; }
                }
            Check("E3 the meat lump never runs through its tiger (drawn: from its rump to 0.6 m short of its mouth)", lumpIn <= 0f,
                  "deepest " + F(lumpIn) + " m (" + lumpInWhat + "; below 0: clear by that much); the top " + F(T.TigTop)
                  + " m, the lump " + F(T.TigStop - T.LumpRail) + " m ahead of its middle at the rail, " + F(T.LumpTop - T.TigTop) + " m on the top");
            // Every animal's pose moves less than 5 m and 90 degrees in 0.02 s (the R1118 leap guard), over two minutes.
            float worst = 0f, worstTurn = 0f;
            string worstWhat = "", worstTurnWhat = "";
            void Track(string what, Func<double, Vector3> at)
            {
                Vector3 last = at(0.0);
                for (double t = .02; t < 120.0; t += .02)
                {
                    Vector3 now = at(t);
                    float d = (now - last).magnitude;
                    if (d > worst) { worst = d; worstWhat = what + " at " + F(t) + " s"; }
                    last = now;
                }
            }
            void Turn(string what, Func<double, float> yaw)
            {
                float last = yaw(0.0);
                for (double t = .02; t < 120.0; t += .02)
                {
                    float now = yaw(t), d = Mathf.Abs(Mathf.DeltaAngle(last, now));
                    if (d > worstTurn) { worstTurn = d; worstTurnWhat = what + " at " + F(t) + " s"; }
                    last = now;
                }
            }
            for (int k = 0; k < T.LineB.Length; k++) { int kk = k; Track("tiger " + k, t => MeatLineTiger.Middle(kk, t, out _, out _)); }
            for (int i = 0; i < T.RooR.Length; i++) { int ii = i; Track("kangaroo " + i, t => T.Roo(ii, t, out _, out _)); }
            for (int k = 0; k < T.Crocs; k++)
            {
                int kk = k;
                Track("crocodile " + k, t => T.Croc(kk, t, out _));
                Turn("crocodile " + k, t => { T.Croc(kk, t, out float yaw); return yaw; });
            }
            Track("crab file", t => V(0f, 0f, T.CrabShift(t)));
            Check("E3 no animal leaps (most in 0.02 s)", worst < .5f && worstTurn < 10f, F(worst) + " m, " + worstWhat + "; turns at most " + F(worstTurn) + " degrees (" + worstTurnWhat + ")");

            // The elephants (12-22, four that follow and wind - the user "코끼리는 4마리로 줄이고 플레이어를 따라가는 추적"): each
            // home where it may stand (its leash, the fences, the gates) and the homes ApartR apart; the way's line across the
            // board in some elephant's sight everywhere (nobody crosses unhunted); where a caught pawn is set down from
            // anywhere an elephant can stand and catch: on the board, clear of the fences, of the other elephants' homes and of
            // the elephant itself.
            {
                bool homes = true;
                float homeGap = float.MaxValue;
                for (int e = 0; e < T.Elephants; e++)
                {
                    homes &= T.ElephantMayStand(e, T.ElephantSpot(e));
                    for (int f = e + 1; f < T.Elephants; f++) homeGap = Mathf.Min(homeGap, (T.ElephantSpot(e) - T.ElephantSpot(f)).magnitude);
                }
                Check("E3 the elephants: four homes where each may stand (leash, fences, gates), ApartR apart", homes && homeGap >= T.ApartR && T.Elephants == 4,
                      T.Elephants + " elephants, the nearest two homes " + F(homeGap) + " m apart (ApartR " + F(T.ApartR) + ", leash " + F(T.LeashR) + ")");
                var wayAll = B.Way();
                // (the first metres in from each gate are out of sight: the elephants keep GateClear from the gates)
                float unseen = 0f, watched = 0f, byGate = 0f;
                for (int i = 1; i < wayAll.Count; i++)
                {
                    if (wayAll[i].beat != B.BeatBoard) continue;
                    Vector3 a = wayAll[i - 1].at, b = wayAll[i].at;
                    for (float s = 0f; s <= 1f; s += .02f)
                    {
                        Vector3 p = Vector3.Lerp(a, b, s);
                        if (!T.OnBoard(p, 0f)) continue;
                        float near = float.MaxValue;
                        for (int e = 0; e < T.Elephants; e++) near = Mathf.Min(near, (V(p.x, 0f, p.z) - T.ElephantSpot(e)).magnitude);
                        bool gate = Mathf.Min((V(p.x, 0f, p.z) - T.GateWest).magnitude, (V(p.x, 0f, p.z) - T.GateEast).magnitude) < 3f;
                        if (gate) { if (near > T.SightR) byGate += (b - a).magnitude * .02f; continue; }
                        watched = Mathf.Max(watched, near);
                        if (near > T.SightR) unseen += (b - a).magnitude * .02f;
                    }
                }
                Check("E3 the way across the board is in an elephant's sight everywhere past the gates' first 3 m", unseen < .01f,
                      F(unseen) + " m of it out of every sight (SightR " + F(T.SightR) + "); the farthest from a home " + F(watched) + " m; within 3 m of a gate "
                      + F(byGate) + " m out of sight");
                int bad = 0, tried = 0;
                string firstBad = "";
                float nearest = float.MaxValue, fence = float.MaxValue, self = float.MaxValue;
                var others = new List<Vector3>();
                for (int e = 0; e < T.Elephants; e++)
                {
                    others.Clear();
                    for (int f = 0; f < T.Elephants; f++) if (f != e) others.Add(T.ElephantSpot(f));
                    // the elephant anywhere it may stand (a 0.5 m grid), the one caught anywhere it can be caught (every 15 deg)
                    for (float dx = -T.LeashR; dx <= T.LeashR + .01f; dx += .5f)
                        for (float dz = -T.LeashR; dz <= T.LeashR + .01f; dz += .5f)
                        {
                            Vector3 mid = T.ElephantSpot(e) + V(dx, 0f, dz);
                            if (!T.ElephantMayStand(e, mid)) continue;
                            for (float yaw = -180f; yaw < 180f; yaw += 15f)
                                for (float r = T.ReachMin - .6f; r <= T.ReachMax + T.GrabR + .01f; r += .8f)
                                {
                                    Vector3 grab = mid + T.Ahead(yaw) * r;
                                    if (!T.OnBoard(grab, 0f)) continue;
                                    tried++;
                                    Vector3 down = T.SetDown(T.HoldFeet(mid, grab), others);
                                    float near = float.MaxValue;
                                    foreach (var o in others) near = Mathf.Min(near, (down - o).magnitude);
                                    float toFence = Mathf.Min(Mathf.Min(down.x - T.BoardX0, T.BoardX1 - down.x), Mathf.Min(down.z - T.BoardZ0, T.BoardZ1 - down.z));
                                    float own = (down - mid).magnitude;
                                    nearest = Mathf.Min(nearest, near);
                                    fence = Mathf.Min(fence, toFence);
                                    self = Mathf.Min(self, own);
                                    // clear of its own hidden body (its front 1.8 m ahead of its middle) by a pawn's width
                                    if (near < T.ClearOf - .01f || toFence < 1.19f || own < 2.5f)
                                    {
                                        if (bad == 0) firstBad = "elephant " + (e + 1) + " at " + Vs(mid) + " catching at " + Vs(grab) + " -> " + Vs(down);
                                        bad++;
                                    }
                                }
                        }
                }
                Check("E3 a caught pawn is set down on the board, clear of the fences, the other elephants and the one that caught it", bad == 0 && tried > 1000,
                      bad + " bad of " + tried + (bad > 0 ? " (first " + firstBad + ")" : "") + "; at least " + F(nearest) + " m from another elephant's home (ClearOf "
                      + F(T.ClearOf) + "), " + F(fence) + " m from a fence, " + F(self) + " m from the elephant's own middle");
            }

            // The kangaroos: one pouch open at every moment (ROO_GAP < the time a pouch is there).
            double shut = 0;
            for (double t = 0; t < T.RooCycle * 3; t += .01)
            {
                bool any = false;
                for (int i = 0; i < T.RooR.Length; i++) any |= T.PouchThere(i, t);
                if (!any) shut += .01;
            }
            Check("E3 a pouch open at every moment", shut < .02, F(shut) + " s with none open in " + F(T.RooCycle * 3) + " s");
            double neck = 0;
            for (double t = 0; t < T.GirCycle; t += .01) if (T.NeckDown(0, t) || T.NeckDown(1, t)) neck += .01;
            Log("      a giraffe's neck down " + F(neck / T.GirCycle * 100) + " % of the time (two necks, " + F(T.GirDown) + " s of " + F(T.GirCycle) + " each); necks " +
                F(T.NeckLength(0)) + " and " + F(T.NeckLength(1)) + " m");
            // The crab file: its ends behind the rock piles.
            float inner0 = T.CrabMiddleR(0) - T.CrabW * .5f, outer0 = T.CrabMiddleR(3) + T.CrabW * .5f;
            float innerOpen = inner0 + T.CrabSwing - T.RockIn, outerOpen = T.RockOut - outer0;
            Check("E3 the crab file: its inner end always in the inner rock pile, its outer end opens at most 1.5 m",
                  innerOpen <= 0f && outerOpen <= 1.5f && outer0 + T.CrabSwing <= T.TierR1 + .25f,
                  "inner end " + F(inner0) + " .. " + F(inner0 + T.CrabSwing) + " m (pile to " + F(T.RockIn) + "), outer end " + F(outer0) + " .. " +
                  F(outer0 + T.CrabSwing) + " m (pile from " + F(T.RockOut) + ", opening " + F(Mathf.Max(0f, outerOpen)) + " m)");
            // The bridge: water on both sides of it all along (the user: "왼쪽에 물 공간이 너무 없어"), its ends on the shores.
            float waterIn = float.MaxValue, waterOut = float.MaxValue;
            for (float a = 1f; a <= T.BridgeLen - 1f; a += .25f)
            {
                waterIn = Mathf.Min(waterIn, T.Radius(T.BridgeAt(a, T.BridgeW * .5f)) - T.TierR0);
                waterOut = Mathf.Min(waterOut, T.TierR1 - T.Radius(T.BridgeAt(a, -T.BridgeW * .5f)));
            }
            float endA = T.Bearing(T.BridgeAt(0f)), endB = T.Bearing(T.BridgeAt(T.BridgeLen));
            Check("E3 the bridge: a gentle arc with open water on both sides, its ends on the shores",
                  waterIn >= 4.5f && waterOut >= 4.5f && endA > T.PoolB1 && endB < T.PoolB0,
                  F(T.BridgeLen) + " m long, bowed " + F(T.BridgeSag) + " m in (arc radius " + F(T.BridgeR) + " m); water at least " + F(waterIn) +
                  " m on its left (in) and " + F(waterOut) + " m on its right (out); its ends at bearings " + F(endA) + " and " + F(endB));
            // The crocodiles: always in the water beside the deck (never on the path), never near each other.
            float apart = float.MaxValue, offDeck = float.MaxValue;
            int dryCroc = 0;
            for (double t = 0; t < 60.0; t += .05)
                for (int a = 0; a < T.Crocs; a++)
                {
                    var ca = T.Croc(a, t, out _);
                    offDeck = Mathf.Min(offDeck, Mathf.Abs(T.BridgeLocal(ca).y) - T.BridgeW * .5f);
                    float cb = T.Bearing(ca), cr = T.Radius(ca);
                    if (cb < T.PoolB0 + .6f || cb > T.PoolB1 - .6f || cr < T.TierR0 + .6f || cr > T.TierR1 - .6f) dryCroc++;
                    for (int c = a + 1; c < T.Crocs; c++)
                        apart = Mathf.Min(apart, (ca - T.Croc(c, t, out _)).magnitude);
                }
            Check("E3 the crocodiles swim in the water beside the bridge, never on it, never near each other",
                  apart >= 4f && offDeck >= .5f && dryCroc == 0,
                  "at least " + F(apart) + " m apart, " + F(offDeck) + " m off the deck's edge, " + dryCroc + " times out of the water; loops " +
                  F(T.CrocLoopLength(0)) + " m at " + F(T.CrocV) + " m/s");
            // A bite: its ring on its own half of the deck; whoever it drags lands in open water on its side.
            int dry = 0;
            float off = float.MaxValue;
            for (float a = 0f; a <= T.BridgeLen + .001f; a += .25f)
                for (int side = -1; side <= 1; side += 2)
                {
                    var ringAt = T.CrocRing(T.BridgeAt(a), side);
                    var to = T.CrocDrop(ringAt, side);
                    float b = T.Bearing(to), r = T.Radius(to), fromDeck = Mathf.Abs(T.BridgeLocal(to).y);
                    off = Mathf.Min(off, fromDeck);
                    if (b < T.PoolB0 + .5f || b > T.PoolB1 - .5f || r < T.TierR0 + .5f || r > T.TierR1 - .5f || fromDeck < T.BridgeW * .5f + 1.5f || T.BridgeLocal(to).y * side < 0f) dry++;
                }
            Check("E3 a crocodile drags whoever it bites into the pond's water on its own side", dry == 0, dry + " landings off the water; at least " + F(off) + " m from the deck's middle line");
            // Risers a pawn cannot jump: the chess table's steps and the observatory's base.
            Check("E3 the chess table's risers over a jump", T.StepY[1] - T.StepY[0] > Jump + .1f && T.L3 - T.StepY[3] > Jump + .1f,
                  "steps " + F(T.StepY[1] - T.StepY[0]) + " m, the observatory " + F(T.L3 - T.StepY[3]) + " m, jump " + F(Jump) + " m");
        }

        // ------------------------------------------------------------------ floors and faces

        static void Pose(double time)
        {
            foreach (var p in frame.GetComponentsInChildren<IRampartPreview>(true)) p.Preview(time);
            foreach (var p in frame.GetComponentsInChildren<IMenageriePicture>(true)) p.PosePicture(time);
            Physics.SyncTransforms();
        }

        // Something that moves near a way point at the pose's time (its floor is checked elsewhere, or not a floor).
        static bool Busy(Vector3 p)
        {
            foreach (var m in frame.GetComponentsInChildren<RampartMover>(true))
            {
                if (m is GiraffeNeck || m is OrangutanHand) continue;
                Vector3 q = frame.InverseTransformPoint(m.transform.position) - p;
                if (Mathf.Abs(q.y) > 4f) continue;
                q.y = 0f;
                if (q.magnitude < 3.5f) return true;
            }
            return false;
        }

        static void Geometry()
        {
            Pose(1.0);   // giraffe 1's neck down; the crocodiles on the bridge's middle and its beach end
            var way = B.Way();
            // Floors under the way's points: every one but those on the net and those by an animal at the pose's time.
            var skipped = new List<int>();
            for (int i = 0; i < way.Count; i++)
            {
                Vector3 at = way[i].at;
                if (Mathf.Abs(at.x - 31.2f) < .05f || Busy(at)) { skipped.Add(i); continue; }
                Under("E4 floor under the way's point " + i + " (" + way[i].beat + ")", at + Vector3.up * .5f, at.y);
            }
            Log("      (way points not checked: on the net or by an animal at the pose's time: " + string.Join(", ", skipped) + ")");
            Under("E4 floor under the exit's last step", T.Exit + V(0f, .5f, -.5f), T.L3);
            for (int o = 0; o < T.Orangs; o++)
            {
                Under("E4 floor where orangutan " + (o + 1) + "'s right hand sets down", T.RightDrop(o) + Vector3.up * .5f, T.RightDrop(o).y);
                Under("E4 floor where orangutan " + (o + 1) + "'s wrong hand sets down", T.WrongDrop(o) + Vector3.up * .5f, T.WrongDrop(o).y);
                for (int h = 0; h < 2; h++)
                    Under("E4 orangutan " + (o + 1) + "'s palm " + h + " flush with its step", T.PalmHome(o, h) + Vector3.up * .5f, T.StepY[o]);
            }
            for (int i = 0; i < T.RooR.Length; i++)
                Under("E4 floor where kangaroo " + (i + 1) + " tips its rider", T.RooDrop(i) + Vector3.up * .5f, T.L2);
            Under("E4 the wall elephant's saddle (4.4)", V(33.7f, 5f, 58.6f), T.L1);
            for (int i = 0; i < T.NeckR.Length; i++)
            {
                Vector3 back = T.GirTopAt(i, -T.GirBack * .5f);            // 12-22: on the model's back line
                Under("E4 giraffe " + (i + 1) + "'s back, half way to its withers", back + Vector3.up * .5f, back.y);
            }
            Vector3 neckMiddle = T.GirTopAt(0, T.GirNeckLine[0][T.GirNeckLine[0].Length - 1].z * .5f);
            Under("E4 giraffe 1's neck, down, half way to its end", neckMiddle + Vector3.up * .5f, neckMiddle.y);
            Under("E4 the giraffes' pen floor (3.2) between the two", T.P(34.5f, 42f, 6f), T.PenFloor);
            // The hill's mesh: every normal and tangent a real unit vector (a NaN one lit the hill in a white glare).
            {
                int bad = 0, n = 0;
                foreach (var mf in frame.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.name != "RM tigers' hill" || mf.sharedMesh == null) continue;
                    var normals = mf.sharedMesh.normals;
                    var tangents = mf.sharedMesh.tangents;
                    n += normals.Length;
                    for (int i = 0; i < normals.Length; i++)
                    {
                        Vector3 v = normals[i];
                        Vector4 t = i < tangents.Length ? tangents[i] : Vector4.zero;
                        bool ok = !float.IsNaN(v.x + v.y + v.z) && Mathf.Abs(v.magnitude - 1f) < .01f && !float.IsNaN(t.x + t.y + t.z + t.w) && Mathf.Abs(new Vector3(t.x, t.y, t.z).magnitude - 1f) < .01f;
                        if (!ok) bad++;
                    }
                }
                Check("E4 the tigers' hill mesh: no broken normal or tangent (the white glare)", n > 0 && bad == 0, bad + " broken of " + n);
            }
            Under("E4 the bridge's deck a quarter along", T.BridgeAt(T.BridgeLen * .25f) + Vector3.up * .5f, T.L2);
            // 12-21: the waterfall pool sunk a step under the pit's floor behind its coping; the pit's floor stops at the coping but
            // goes on under the ha-ha
            Under("E4 the waterfall pool's floor under its water (a step under the pit's)", V(0f, 1f, 80f), B.NorthPoolFloor);
            Under("E4 the waterfall pool's coping beyond the board's frame", V(0f, 1f, (B.PoolCopingZ + B.PoolFaceZ) * .5f), B.PoolCopingTop);
            Under("E4 the board's frame by the pool (the pit's floor)", V(0f, 1f, B.PoolCopingZ - .2f), 0f);
            Under("E4 the ha-ha's floor by its mouth", T.P(57f, 40f, 1f), 0f);

            // Faces: the net held; the elephant's flank, the tiers' walls, the bank, the steps' risers and the observatory not.
            Face("E5 the saddle net is held", V(30.6f, 2f, 58.6f), Vector3.right, true);
            Face("E5 the wall elephant's flank beside the net is not", V(30.6f, 2f, 56.3f), Vector3.right, false);
            TopOut("E5 the net tops out on the saddle (4.4)", V(31.1f, T.L1 - .5f, 58.6f), Vector3.right, T.L1, .1f);
            Face("E5 the east tier's wall is not held", T.P(100f, 33f, 2f), T.Ahead(100f), false);
            Face("E5 the north-east tier's wall over the ha-ha is not held", T.P(56f, 44f, T.L1 + 2f), T.Ahead(T.YawDown(56f)), false);
            Face("E5 the tigers' bank is not held", T.P(240f, T.BankFoot + .3f, 1f), T.Ahead(240f), false);
            Face("E5 a chess table step's riser is not held", T.P(-11f, 42f, T.StepY[0] + .5f), T.Ahead(T.YawDown(-11f)), false);
            Face("E5 the observatory's base is not held", T.P(-24f, 42f, T.StepY[3] + .5f), T.Ahead(T.YawDown(-24f)), false);
            Face("E5 the pond's lip (under the water) is not held", T.P(9f, 37.5f, T.PoolWater - .8f), T.Ahead(T.YawIn(9f)), false);
            Face("E5 the giraffes' pen wall is not held", T.P(35f, 33f, 2f), T.Ahead(35f), false);
            // Bars stop a walker: the pit's rail from the lane, the komodo's pen from the forecourt, the ha-ha's mouth, the
            // paddock's fences; its two gates are open.
            Ahead("E6 the pit's rail stops whoever leaves the lane inward", T.P(240f, T.LaneR, .6f), T.Ahead(T.YawIn(240f)), 5f, true);
            Ahead("E6 the pit's gate is open", T.P(T.GateB, T.LaneR, .6f), T.Ahead(T.YawIn(T.GateB)), 6f, false);
            Ahead("E6 the komodo's pen is barred from the forecourt", T.P(204f, 32f, 1f), T.Ahead(204f), 3f, true);
            Ahead("E6 the ha-ha's mouth is barred from the pit", T.P(57f, 33f, .6f), T.Ahead(57f), 4f, true);
            Ahead("E6 the giraffes' pen wall stops a walker in the pit", T.P(35f, 33f, .6f), T.Ahead(35f), 4f, true);
            Ahead("E6 the paddock's north fence stops a walker on the board", V(5.6f, .6f, T.BoardZ1 - 2f), Vector3.forward, 3f, true);
            Ahead("E6 the paddock's south fence stops a walker on the board", V(5.6f, .6f, T.BoardZ0 + 2f), Vector3.back, 3f, true);
            Ahead("E6 the paddock's west gate is open", V(-20.5f, .6f, T.CZ), Vector3.right, 5f, false);
            Ahead("E6 the paddock's east gate is open", V(21.5f, .6f, T.CZ), Vector3.left, 5f, false);
            Ahead("E6 the paddock's west fence beside its gate stops a walker", V(-20.5f, .6f, T.CZ - 5f), Vector3.right, 5f, true);
        }

        static void Under(string name, Vector3 from, float expect)
        {
            Vector3 o = frame.TransformPoint(from);
            bool hit = Physics.Raycast(o, Vector3.down, out var floor, 40f, ~0, QueryTriggerInteraction.Ignore);
            float at = hit ? frame.InverseTransformPoint(floor.point).y : float.NaN;
            Check(name, hit && Mathf.Abs(at - expect) < .1f, hit ? floor.collider.name + " at y " + F(at) : "nothing under " + Vs(from));
        }

        static void Ahead(string name, Vector3 from, Vector3 dir, float distance, bool expectHit)
        {
            Vector3 o = frame.TransformPoint(from), d = frame.TransformDirection(dir);
            bool hit = Physics.Raycast(o, d, out var h, distance, ~0, QueryTriggerInteraction.Ignore);
            Check(name, hit == expectHit, hit ? h.collider.name + " at " + Vs(frame.InverseTransformPoint(h.point)) : "nothing within " + F(distance) + " m");
        }

        static void Face(string name, Vector3 from, Vector3 dir, bool held)
        {
            Vector3 o = frame.TransformPoint(from), d = frame.TransformDirection(dir);
            if (!Physics.Raycast(o, d, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) { Check(name, false, "nothing hit from " + Vs(from)); return; }
            bool climbable = Holdable(hit);
            Check(name, climbable == held, hit.collider.name + (climbable ? " (held)" : " (not held)"));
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

        // ------------------------------------------------------------------ the way seen from the game camera

        // The skill's measure (Docs/PawnRush/PAWN_RUSH_PATH_VISIBILITY_2026-12-18.md): a camera 5.8 m behind and 3.1 m over
        // the pawn's feet, pitched 15 degrees down, 60 degrees tall, 16:9 (OrbitCamera), pulled in where something solid is
        // between it and the pawn; every 2 m along the way it counts which of the next 40 m (a point every metre, 0.9 m over
        // the floor) is on screen and not behind something solid. See-through bars and the animals do not hide the way.
        // Needs: 70 % on average, at most 15 % of the places with less than 10 m in sight, the next landmark on screen at each
        // beat's start.
        const float CamBack = 5.8f, CamUp = 3.1f, CamPitch = 15f, CamFov = 60f, CamAspect = 16f / 9f, LookAhead = 40f;

        struct Eye { public Vector3 at; public Quaternion turn; }

        static readonly List<string> sightLines = new List<string>();

        static void SightLog(string value)
        {
            sightLines.Add(value);
            Log(value);
        }

        static bool Hides(Collider c)
        {
            if (c == null || c.isTrigger) return false;
            if (c.name.Contains(B.SeeThrough)) return false;
            return c.GetComponentInParent<Obstacle>() == null;
        }

        static bool Blocked(Vector3 a, Vector3 c)
        {
            Vector3 d = c - a;
            float length = d.magnitude;
            if (length < .01f) return false;
            foreach (var h in Physics.RaycastAll(a, d / length, length - .05f, ~0, QueryTriggerInteraction.Ignore))
                if (Hides(h.collider)) return true;
            return false;
        }

        static Eye CameraAt(Vector3 feet, Vector3 ahead)
        {
            Vector3 forward = ahead - feet;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 target = feet + Vector3.up * 1.55f, eye = feet + Vector3.up * CamUp - forward * CamBack;
            // Pulled in toward the pawn when something solid is in between (as the orbit camera's collision does).
            Vector3 wt = frame.TransformPoint(target), we = frame.TransformPoint(eye), d = we - wt;
            float best = d.magnitude;
            foreach (var h in Physics.RaycastAll(wt, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (Hides(h.collider) && h.distance < best) best = Mathf.Max(.3f, h.distance - .25f);
            eye = target + (eye - target).normalized * best;
            return new Eye { at = eye, turn = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(CamPitch, 0f, 0f) };
        }

        static bool OnScreen(Eye eye, Vector3 p)
        {
            Vector3 v = Quaternion.Inverse(eye.turn) * (p - eye.at);
            if (v.z < .2f) return false;
            float ty = Mathf.Tan(CamFov * .5f * Mathf.Deg2Rad), tx = ty * CamAspect;
            return Mathf.Abs(v.x / v.z) <= tx && Mathf.Abs(v.y / v.z) <= ty;
        }

        static bool Seen(Eye eye, Vector3 p) => OnScreen(eye, p) && !Blocked(frame.TransformPoint(eye.at), frame.TransformPoint(p));

        // The way resampled every metre: points and the distance along to each.
        static List<(Vector3 at, float s, string beat)> Resampled(out float total)
        {
            var way = B.Way();
            var list = new List<(Vector3, float, string)>();
            total = 0f;
            for (int i = 0; i + 1 < way.Count; i++)
            {
                Vector3 a = way[i].at, c = way[i + 1].at;
                float leg = (c - a).magnitude;
                int n = Mathf.Max(1, Mathf.CeilToInt(leg));
                for (int k = 0; k < n; k++) list.Add((Vector3.Lerp(a, c, k / (float)n), total + leg * k / n, way[i].beat));
                total += leg;
            }
            list.Add((way[way.Count - 1].at, total, way[way.Count - 1].beat));
            return list;
        }

        static Vector3 AtAlong(List<(Vector3 at, float s, string beat)> path, float s)
        {
            for (int i = 1; i < path.Count; i++)
                if (path[i].s >= s) return Vector3.Lerp(path[i - 1].at, path[i].at, Mathf.InverseLerp(path[i - 1].s, path[i].s, s));
            return path[path.Count - 1].at;
        }

        // The game camera where the pawn stands on way point `point`, facing the way 6 m on (where it is running to).
        static Eye CameraAtPoint(int point)
        {
            var path = Resampled(out float total);
            var way = B.Way();
            float s = 0f;
            for (int i = 1; i <= point; i++) s += (way[i].at - way[i - 1].at).magnitude;
            return CameraAt(way[point].at, AtAlong(path, Mathf.Min(total, s + 6f)));
        }

        static void Sight()
        {
            Pose(0.0);
            sightLines.Clear();
            Log("");
            Log("== The way from the game camera");
            var path = Resampled(out float total);
            Vector3 At(float s) => AtAlong(path, s);
            string BeatAt(float s)
            {
                string beat = path[0].beat;
                foreach (var p in path) { if (p.s > s) break; beat = p.beat; }
                return beat;
            }
            int places = 0, shortSight = 0;
            float sum = 0f;
            var byBeat = new Dictionary<string, (float sum, int n, int shorts)>();
            var worst = new List<(float frac, float s)>();
            for (float s = 0f; s < total - 1f; s += 2f)
            {
                var eye = CameraAt(At(s), At(Mathf.Min(total, s + 4f)));
                int count = 0, seen = 0;
                float run = 0f;
                bool broken = false;
                for (float q = s + 1f; q <= Mathf.Min(total, s + LookAhead); q += 1f)
                {
                    count++;
                    bool ok = Seen(eye, At(q) + Vector3.up * .9f);
                    if (ok) seen++;
                    if (!ok) broken = true;
                    if (!broken) run = q - s;
                }
                if (count == 0) continue;
                float frac = seen / (float)count;
                places++;
                sum += frac;
                bool shortOne = run < 10f && count >= 10;
                if (shortOne) shortSight++;
                string beat = BeatAt(s);
                byBeat.TryGetValue(beat, out var acc);
                byBeat[beat] = (acc.sum + frac, acc.n + 1, acc.shorts + (shortOne ? 1 : 0));
                worst.Add((frac, s));
            }
            float mean = places > 0 ? sum / places : 0f, shortShare = places > 0 ? shortSight / (float)places : 1f;
            SightLog("the way " + F(total) + " m, a camera every 2 m: " + places + " places");
            Check("E7 the way in sight: on average at least 70 % of the next 40 m", mean >= .7f, F(mean * 100) + " %");
            Check("E7 places with less than 10 m in sight: at most 15 %", shortShare <= .15f, F(shortShare * 100) + " % (" + shortSight + " of " + places + ")");
            foreach (var kv in byBeat)
                SightLog("      " + kv.Key + ": " + F(kv.Value.sum / kv.Value.n * 100) + " % on average, " + kv.Value.shorts + " of " + kv.Value.n + " places under 10 m");
            worst.Sort((a, c) => a.frac.CompareTo(c.frac));
            for (int i = 0; i < Mathf.Min(6, worst.Count); i++)
                SightLog("      least seen: " + F(worst[i].frac * 100) + " % at " + F(worst[i].s) + " m (" + BeatAt(worst[i].s) + ", " + Vs(At(worst[i].s)) + ")");

            // The landmark ahead at each beat's start (and at the lane's start: the pit's gate).
            var way = B.Way();
            var marks = new List<(string where, int point, string what, Vector3 mark)>
            {
                ("1 입구", 0, "전망대 금빛 지붕", T.Observatory + V(0f, 8f, 0f)),
                ("1 호랑이 길 시작", 3, "구덩이 문", T.P(T.GateB, T.RailR, 1.6f)),
                ("2 구덩이 문", way.FindIndex(p => p.beat == B.BeatBoard), "안장 그물", V(31.5f, 2.2f, 58.6f)),
                ("3 동쪽 단", way.FindIndex(p => p.beat == B.BeatRoos), "캥거루", T.RooHome(1) + V(0f, 2f, 0f)),
                ("4 북동 단", way.FindIndex(p => p.beat == B.BeatNecks), "기린 여물통", T.P(T.PenB0 - .9f, 42f, T.L2 + .5f)),
                ("5 모래톱", way.FindIndex(p => p.beat == B.BeatPool), "악어 다리 들머리", T.BridgeA + V(0f, .6f, 0f)),
                ("6 오랑우탄 판", way.FindIndex(p => p.beat == B.BeatHands), "전망대(기둥과 난간)", T.Observatory + V(0f, 3.5f, 0f)),
                ("7 전망대", way.FindIndex(p => p.beat == B.BeatObservatory), "출구 다리 문", T.Exit + V(0f, 2f, 0f)),
            };
            foreach (var m in marks)
            {
                // From where the pawn stands at the beat's start, facing the way 6 m on.
                var eye = CameraAtPoint(m.point);
                bool screen = OnScreen(eye, m.mark), clear = screen && !Blocked(frame.TransformPoint(eye.at), frame.TransformPoint(m.mark));
                Check("E7 landmark at " + m.where + ": " + m.what, screen && clear, screen ? (clear ? "on screen" : "on screen but hidden") : "off screen");
            }
            {
                // The observatory's golden roof from the orangutans' plate: near it, the roof may be over the top of the screen.
                var eye = CameraAtPoint(way.FindIndex(p => p.beat == B.BeatHands));
                Vector3 roof = T.Observatory + V(0f, 8f, 0f);
                SightLog("      the observatory's golden roof from the orangutans' plate: " + (OnScreen(eye, roof) ? "on screen" : "over the top of the screen (the observatory's pillars are the landmark there)"));
            }
            File.WriteAllLines(Path.Combine(Folder, SightReport), sightLines);
        }

        // ------------------------------------------------------------------ pictures

        static void Pictures(OrangutanHands hands)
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
            Log("== Pictures (each at a clock time: where the shared clock puts every animal)");
            double run = T.TigWiggle + T.TigerBeat(0, 0) + T.TigRunDown * .7;   // tiger 1 in its sprint down
            double hop = T.RooCrouch + T.RooThump + T.RooHop * .45; // kangaroo 1 in the air
            double necks = 1.0;                                     // giraffe 1's neck down, giraffe 2's up
            double crocs = 1.0;                                     // crocodile 2 at the bridge's middle, 3 at its beach end
            var elephants = frame.GetComponentsInChildren<HuntingElephant>(true);
            var crocodiles = frame.GetComponentsInChildren<BridgeCrocodile>(true);
            HuntingElephant Elephant(int e) => Array.Find(elephants, x => x.Index == e);
            BridgeCrocodile Crocodile(int k) => Array.Find(crocodiles, x => x.Index == k);
            // Every hand open (their fingers down) as in Play when nobody is in them.
            for (int k = 0; k < hands.Count; k++) hands[k].PretendForPicture(-1f, 1.0, false);
            Shot("rm_00_overview", 1.0, V(0f, 160f, 53.9f), V(0f, 0f, 54f), 50f);   // north up
            Shot("rm_01_from_the_south", 1.0, V(30f, 70f, -45f), V(0f, 4f, 56f), 55f);
            // The game camera at each beat's start (the camera the sight measure uses).
            var way = B.Way();
            var starts = new List<int> { 0, 3 };
            foreach (var beat in new[] { B.BeatBoard, B.BeatRoos, B.BeatNecks, B.BeatPool, B.BeatHands, B.BeatObservatory })
                starts.Add(way.FindIndex(p => p.beat == beat));
            string[] names = { "entry", "lane", "pit_gate", "east_tier", "northeast_tier", "beach", "plate", "observatory" };
            for (int i = 0; i < starts.Count; i++)
            {
                var eye = CameraAtPoint(starts[i]);
                Shot("rm_g" + (i + 1) + "_game_camera_" + names[i], 1.0, eye.at, eye.at + eye.turn * Vector3.forward * 10f, CamFov);
            }
            Shot("rm_10b_tigers_bent_lines", run, T.P(238f, T.LaneR - 1f, 6.5f), T.P(268f, 44f, 3f), 64f);
            Shot("rm_10_tigers_lane", run, T.P(200f, T.LaneR - 1f, 7f), T.P(232f, T.BankFoot + 1f, 1.5f), 62f);
            // The herd (12-22, four that follow and wind): elephant 2 (south-west) stopped and reaching for someone west of
            // it, 1 (north-west) walking after someone, 3 (north-east) holding someone up before its eyes, 4 (south-east)
            // winding round the air.
            const double hunt = 1.0;
            Vector3 sw = T.ElephantSpot(1) + V(-2f, 0f, 0f), nw = T.ElephantSpot(0) + V(-1.5f, 0f, -1f);
            Elephant(1)?.PretendForPicture(HuntingElephant.Does.Lock, sw, -90f, sw + V(-4.5f, 0f, 0f), T.LockT - .2f, hunt);
            Elephant(0)?.PretendForPicture(HuntingElephant.Does.Track, nw, -120f, nw + T.Ahead(-120f) * 6f, .5f, hunt);
            Elephant(2)?.PretendForPicture(HuntingElephant.Does.Hold, T.ElephantSpot(2), -90f, T.ElephantSpot(2) + V(-4.5f, 0f, 0f), T.LiftT * .9f, hunt);
            Elephant(3)?.PretendForPicture(HuntingElephant.Does.Empty, T.ElephantSpot(3), -90f, T.ElephantSpot(3) + V(-4.2f, 0f, .5f), 1f, hunt);
            Shot("rm_11_board_elephants", hunt, V(-28f, 14f, 44f), V(2f, 0f, 56f), 62f);
            Shot("rm_21_elephant_close", hunt, V(-13f, 4.5f, 38.5f), V(-8f, 1.8f, 46.6f), 50f);
            foreach (var e in elephants) e.PretendForPicture(HuntingElephant.Does.Idle, T.ElephantSpot(e.Index), T.RestYaw(e.Index), T.ElephantSpot(e.Index), 0f, hunt);
            Shot("rm_12_wall_elephant_net", 1.0, V(20f, 5f, 54f), V(33f, 2.5f, 59f), 60f);
            Shot("rm_13_kangaroos_haha", hop, T.P(78f, 34f, T.L1 + 4f), T.P(56f, 44f, T.L1 + 2f), 64f);
            Shot("rm_18_kangaroo_close", T.RooGap + .5, T.P(70f, 39f, T.L1 + 2.2f), T.RooHome(1) + V(0f, 1.4f, 0f), 45f);
            Shot("rm_14_giraffes", necks, T.P(52f, 38f, T.L2 + 5f), T.P(33f, 43f, 6.5f), 64f);
            Shot("rm_14b_giraffes_side", necks, T.P(34.5f, 21f, 10f), T.P(34.5f, 42f, 6f), 60f);
            // Crocodile 2 aiming at someone on the bridge ahead of it.
            // Crocodile 1 (left of the bridge) up on the planks biting someone, crocodile 3 (right) rearing at someone.
            float bite = T.BridgeLocal(T.Croc(0, crocs, out _)).x, rear = T.BridgeLocal(T.Croc(2, crocs, out _)).x;
            Crocodile(0)?.PretendForPicture(BridgeCrocodile.Does.Bite, T.BridgeAt(bite, .3f), T.LungeT, crocs);
            Crocodile(2)?.PretendForPicture(BridgeCrocodile.Does.Lock, T.BridgeAt(rear, -.3f), T.SnapLock, crocs);
            Shot("rm_15_crabs_and_crocodiles", crocs, T.P(30f, 34f, T.L2 + 9f), T.P(8f, 46f, T.L2), 64f);
            Vector3 biteRing = T.CrocRing(T.BridgeAt(bite, .3f), 1f);
            Shot("rm_22_crocodile_close", crocs, T.BridgeAt(Mathf.Max(0f, bite - 6f), -.6f) + V(0f, 2.6f, 0f), biteRing + V(0f, .2f, 0f), 50f);
            Shot("rm_22b_bridge_from_beach", crocs, T.P(23.5f, 45.5f, T.L2 + 2.4f), T.BridgeAt(T.BridgeLen * .6f), 66f);
            foreach (var c in crocodiles) c.PretendForPicture(BridgeCrocodile.Does.Idle, Vector3.zero, 99f, crocs);
            double crabAt = 2.0;
            Vector3 crab = T.P(T.CrabB, T.CrabMiddleR(1), T.L2) + Quaternion.Euler(0f, T.CrabB, 0f) * V(0f, 0f, T.CrabShift(crabAt));
            Shot("rm_20_crab_close", crabAt, T.P(T.CrabB + 8f, T.Radius(crab) - 1f, T.L2 + 2.4f), crab + V(0f, .6f, 0f), 45f);
            // The chess table as if a round were on: orangutan 1's right hand half way up with its rider, orangutan 2 having
            // shown its answer (its wrong hand at its head).
            double when = 50.0;
            int right0 = hands.RightOf(0);
            hands[right0].PretendForPicture(T.HandJoin + T.HandPass * .5f, when, false);
            hands.PretendShown(1, when);
            Shot("rm_16_orangutans_hands", when, T.P(2f, 40f, T.L2 + 5f), T.P(-16f, 45f, T.StepY[1]), 64f);
            Shot("rm_19_orangutan_close", when, T.P(-9f, 41.5f, T.L2 + 3.5f), T.P(-8f, T.OrangR, T.L2 + 2.6f), 50f);
            Shot("rm_17_observatory_exit", when, T.P(-8f, 40f, T.L3 + 6f), T.Exit + V(0f, 2f, 0f), 62f);
            hands.PretendClear();
            for (int k = 0; k < hands.Count; k++) hands[k].PretendForPicture(-1f, when, false);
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

    // The menagerie in Play Mode for 15 s, offline (the obstacle clock is the scene's time): every animal woken kinematic and
    // where the clock puts it, and stand-ins (StandIn: a body that can be driven, hit and thrown) where each animal should or
    // should not reach them - on tiger 1's line in the lane and between two lines, walkers before two elephants on the board
    // (one caught, one sprinting out of the red ring), a corner out of every elephant's sight and just out of the east gate, two in kangaroo 1's pouch, on the crab file's line and beside
    // it, on the bridge's deck by a crocodile and on the beach beside the bridge's end, in orangutan 1's two palms. Still
    // nobody runs it.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalMenageriePlayCheck.RunPlayBatch -logFile <file>
    // Results: Logs/RoyalMenagerieValidation/play.txt.
    [InitializeOnLoad]
    public static class RoyalMenageriePlayCheck
    {
        const string ActiveKey = "ChessFight.R1121.Menagerie.Play", ExitKey = "ChessFight.R1121.Menagerie.Exit", BadKey = "ChessFight.R1121.Menagerie.Bad";
        // 12-22 -rmOnline: the same run on the prefab tests' online clock (F12, ObstacleClock.UseOnlineSize: a match's Unix seconds)
        static string Report => HasArg("-rmOnline") ? "play_online.txt" : "play.txt";
        const double Watch = 15.0, Limit = 300.0;

        static readonly List<string> errors = new List<string>();
        static readonly List<string> failures = new List<string>();
        static GameObject placed;
        static Transform zoo;
        static double began, placedAt, placedClock;   // placed: scene time and the obstacle clock (12-22: they differ by a match's size on -rmOnline)
        static int steps;
        static StandIn onLine, betweenLines, inHole, outEast, pouchA, pouchB, onFile, offFile, onBridge, byBridge, inRight, inWrong;
        static int crocAimed = -1;
        static CrocDodger crocDodger;
        static OrangutanHand rightHand, wrongHand, idleHand;
        static float rightOff = -1f, wrongOff = -1f;

        sealed class StandIn : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable
        {
            public float feet;
            public readonly List<(double at, Vector3 push, float down, bool drop)> Hits = new List<(double, Vector3, float, bool)>();
            public readonly List<(double at, Vector3 velocity)> Launches = new List<(double, Vector3)>();
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation) { }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) =>
                Hits.Add((ObstacleClock.Now, push, knockdownSeconds, dropFromWallOrRide));
            public Vector3 LaunchFrom => transform.position + Vector3.down * feet;
            public void Launch(Vector3 velocity) => Launches.Add((ObstacleClock.Now, velocity));
        }

        static StandIn Place(string name, Transform parent, Vector3 feetAt, float height = 1.6f)
        {
            var go = new GameObject("R1121 stand-in " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = feetAt + Vector3.up * (height * .5f);
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            var s = go.AddComponent<StandIn>();
            s.feet = height * .5f;
            return s;
        }

        // 12-22 (the crocodiles: the user's video review): a stand-in on the bridge's deck that steps along it (3.6 m/s)
        // to its other spot whenever a crocodile rears (Lock) with its ring on it - out of the ring before the bite.
        sealed class CrocDodger : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable
        {
            public float feet, off, spotA, spotB, goal;
            public int Dodges;
            public readonly List<(double at, Vector3 velocity)> Launches = new List<(double, Vector3)>();
            readonly Dictionary<int, double> seen = new Dictionary<int, double>();
            Transform Frame => transform.parent;
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation) { }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) { }
            public Vector3 LaunchFrom => transform.position + Vector3.down * feet;
            public void Launch(Vector3 velocity) => Launches.Add((ObstacleClock.Now, velocity));

            void FixedUpdate()
            {
                Vector3 me = Frame.InverseTransformPoint(LaunchFrom);
                float along = T.BridgeLocal(me).x;
                foreach (var c in Frame.GetComponentsInChildren<BridgeCrocodile>())
                {
                    if (c.Doing != BridgeCrocodile.Does.Lock || c.Clock - c.Since < .05 || seen.TryGetValue(c.Index, out double at) && at == c.Since) continue;
                    Vector3 d = c.RingAt - me;
                    d.y = 0f;
                    if (d.magnitude > T.CrocGripR + 1f) continue;
                    seen[c.Index] = c.Since;
                    goal = Mathf.Abs(along - spotA) < Mathf.Abs(along - spotB) ? spotB : spotA;
                    Dodges++;
                }
                float step = 3.6f * Time.fixedDeltaTime;
                if (Mathf.Abs(goal - along) < 1e-4f) return;
                along = Mathf.Abs(goal - along) <= step ? goal : along + Mathf.Sign(goal - along) * step;
                transform.position = Frame.TransformPoint(T.BridgeAt(along, off) + Vector3.up * feet);
            }
        }

        static CrocDodger Dodger(string name, Transform parent, float from, float other, float off, float height = 1.6f)
        {
            var go = new GameObject("R1121 stand-in " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = T.BridgeAt(from, off) + Vector3.up * (height * .5f);
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            var s = go.AddComponent<CrocDodger>();
            s.feet = height * .5f;
            s.off = off;
            s.spotA = s.goal = from;
            s.spotB = other;
            return s;
        }

        // 12-22 (the elephants: four that follow and wind): a stand-in that walks on the board's floor (the frame's y 0), can
        // be carried by a machine (IMachineCarry: the trunk) and staggered (IStatusReceiver), and records each. `dodgeFrom`:
        // the elephant whose red ring it sprints out of once (3.6 m/s, sideways, as the ring stops).
        sealed class Walker : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable, IMachineCarry, IStatusReceiver
        {
            public float feet;
            public Vector3 goal;
            public float speed;
            public bool held, dodged;
            public HuntingElephant dodgeFrom;
            public double dodgedAt = double.NaN, dizzyUntil = double.NegativeInfinity;
            public readonly List<(double at, Vector3 hips, Vector3 facing)> Carries = new List<(double, Vector3, Vector3)>();
            public readonly List<(double at, Vector3 feetAt)> Drops = new List<(double, Vector3)>();
            public readonly List<(double at, float seconds)> Staggers = new List<(double, float)>();
            public readonly List<(double at, Vector3 velocity)> Launches = new List<(double, Vector3)>();
            public int HitCount;
            Transform Frame => transform.parent;
            public Vector3 Feet => Frame.InverseTransformPoint(transform.position) - Vector3.up * feet;
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation) { }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) => HitCount++;
            public Vector3 LaunchFrom => transform.position + Vector3.down * feet;
            public void Launch(Vector3 velocity) => Launches.Add((ObstacleClock.Now, velocity));
            public bool Carry(Vector3 hips, Vector3 velocity, Vector3 facing, float lean)
            {
                held = true;
                transform.position = hips;
                Vector3 flat = new Vector3(facing.x, 0f, facing.z);
                if (flat.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(flat, Vector3.up);
                Carries.Add((ObstacleClock.Now, Frame.InverseTransformPoint(hips), Frame.InverseTransformDirection(flat)));
                return true;
            }
            public void Drop(Vector3 velocity)
            {
                held = false;
                Vector3 p = Feet;
                p.y = 0f;
                transform.position = Frame.TransformPoint(p + Vector3.up * feet);
                Drops.Add((ObstacleClock.Now, p));
            }
            public Vector3 CarryMove => Vector3.zero;
            public bool CarrySprint(float dt) => false;
            public bool CarryShove => false;
            public bool Squash(float seconds, float immunity) => false;
            public bool Stagger(float seconds)
            {
                Staggers.Add((ObstacleClock.Now, seconds));
                dizzyUntil = ObstacleClock.Now + seconds;
                return true;
            }

            void FixedUpdate()
            {
                if (held || ObstacleClock.Now < dizzyUntil) return;
                if (dodgeFrom != null && !dodged && dodgeFrom.Doing == HuntingElephant.Does.Lock && dodgeFrom.Clock - dodgeFrom.Since >= .05)
                {
                    Vector3 me = Feet, from = me - Frame.InverseTransformPoint(dodgeFrom.transform.position);
                    from.y = 0f;
                    Vector3 side = Vector3.Cross(Vector3.up, from.normalized);
                    goal = me + side * 4.4f;
                    if (!T.OnBoard(goal, -1.2f)) goal = me - side * 4.4f;
                    speed = 3.6f;
                    dodged = true;
                    dodgedAt = ObstacleClock.Now;
                }
                if (speed <= 0f) return;
                Vector3 p = Feet, d = goal - p;
                d.y = 0f;
                float step = speed * Time.fixedDeltaTime;
                if (d.magnitude <= step) { p = new Vector3(goal.x, p.y, goal.z); speed = 0f; }
                else p += d.normalized * step;
                transform.position = Frame.TransformPoint(p + Vector3.up * feet);
            }
        }

        static Walker Walk(string name, Transform parent, Vector3 feetAt, float height = 1.6f)
        {
            var go = new GameObject("R1121 walker " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = feetAt + Vector3.up * (height * .5f);
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            var w = go.AddComponent<Walker>();
            w.feet = height * .5f;
            // seen in the pictures (a pawn-sized capsule, no collider of its own)
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.Destroy(body.GetComponent<Collider>());
            body.name = "R1121 walker body (picture)";
            body.transform.SetParent(go.transform, false);
            body.transform.localScale = new Vector3(.45f, height * .5f, .45f);
            return w;
        }

        static RoyalMenageriePlayCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += Finish;
        }

        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static void Log(string value)
        {
            Directory.CreateDirectory(RoyalMenagerieValidation.Folder);
            File.AppendAllText(Path.Combine(RoyalMenagerieValidation.Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[RoyalMenagerie] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Menagerie (Play)", false, 218)]
        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(RoyalMenagerieValidation.Folder);
            File.WriteAllText(Path.Combine(RoyalMenagerieValidation.Folder, Report), "R1121 royal menagerie in Play (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), offline, no pawn" + (HasArg("-rmOnline") ? ", on the online clock (F12: the clock at today's Unix seconds)" : "") + ".\n");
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
                placed = null; zoo = null;
                // 12-21 z-fighting: -rmZFix scans without the pushes (to make them), -rmZFight as drawn
                RoyalMenagerieDressing.ZFixOn = !HasArg("-rmZFix");
                ObstacleClock.UseOnlineSize(HasArg("-rmOnline"));
                still.Clear();
                stillClock = double.NaN;
                stillShift = 0.0;
                stillShiftAt = double.NegativeInfinity;
                steps = 0;
                rightOff = wrongOff = -1f;
                onLine = betweenLines = inHole = outEast = pouchA = pouchB = onFile = offFile = onBridge = byBridge = inRight = inWrong = null;
                crocAimed = -1;
                crocDodger = null;
                crocShots.Clear();
                crocWas.Clear();
                crocHow.Clear();
                crocLater.Clear();
                tigerShots.Clear();
                eleShots.Clear();
                eleWas.Clear();
                eleCloseWas.Clear();
                eleCloses = 0;
                eleCloseAcross = eleCloseAlong = eleCloseDevice = 0f;
                eleCloseWhat = "";
                eleIdleAt.Clear();
                eleGrazeT = eleStrollM = eleGrazeBeat = eleStrollBeat = 0f;
                eleRestSet = false;
                HuntingElephant.CheckRestBeats = 0;
                RealPawnGone();
                CrocRealGone();
                caughtOne = dodger = null;
                dropsSeen = 0;
                dropClear = float.MaxValue;
                earGap = float.MaxValue;
                idleTrunk = 0f;
                crabStage = 0;
                CrabMotion.CheckShift = 0.0;
                CrabMotion.CheckQuiet = false;
                crabPawn = null;
                GripTimeBack();
                gripArmed = false;
                gripStrips.Clear();
                gripShuts.Clear();
                gripCaught.Clear();
                gripBoneSamples = 0;
                gripBoneOff = gripBoneRaise = 0f;
                gripBoneWorst = "";
                CrabRealGone();
                CrabRunGone();
                CrabPhysicsBack();
                rightHand = wrongHand = idleHand = null;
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
            // The editor's own search index starting up in batch mode (UnityEditor.Search.SearchInit), not the game's.
            if (stack != null && stack.Contains("UnityEditor.Search.")) return;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) errors.Add(condition + "\n" + stack);
            if (type == LogType.Warning && condition != null && condition.StartsWith("[Obstacle]")) errors.Add(condition);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (placed == null)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalMenagerieValidation.SectionPrefab);
                    RoyalMenagerieWater.RunUnseen = true;     // the water solves whether or not this test's cameras see it
                    CrabMotion.PoseUnseen = true;             // and the crabs keep sampling their clips
                    CrabPhysicsRate();                        // 12-22 3rd: RM_CRAB_HZ=120, a run at the game's physics rate
                    KangarooMotion.PoseUnseen = true;         // the kangaroos and the orangutans too
                    OrangutanMotion.PoseUnseen = true;
                    TigerMotion.PoseUnseen = true;            // the tigers and the crocodiles too
                    CrocodileMotion.PoseUnseen = true;
                    CrocodileMotion.Measure = true;           // and measured frame to frame (12-22, the user's video review)
                    ElephantMotion.PoseUnseen = true;         // the elephants and the giraffes too
                    GiraffeMotion.PoseUnseen = true;
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    placedClock = ObstacleClock.Now;
                    zoo = placed.transform.Find(RoyalMenagerieSection.ContentName + "/" + RoyalMenagerieBuilder.FrameName);
                    var at = zoo;
                    double now = ObstacleClock.Now;
                    // On tiger 1's line in the lane (its sprint down crosses it, its run back up too), and between lines 1 and 2.
                    onLine = Place("on tiger 1's line in the lane", at, T.P(T.LineB[0], 31f));
                    betweenLines = Place("between tiger lines 1 and 2, by the bank", at, T.P((T.LineB[0] + T.LineB[1]) * .5f, 33.3f));
                    // 12-22 the elephants (four that follow and wind): one standing 7 m west of the south-west elephant
                    // (followed, caught, carried, set down and staggered; caught again once it is spared no more), one 7.6 m
                    // north-east of the north-east elephant that sprints out of its red ring once (a miss); a corner out of
                    // every elephant's sight, and just out of the east gate.
                    caughtOne = Walk("west of the south-west elephant", at, T.ElephantSpot(1) + V(-7f, 0f, 0f));
                    dodger = Walk("north-east of the north-east elephant", at, T.ElephantSpot(2) + V(6f, 0f, 4.65f));
                    inHole = Place("in the board's south-west corner, out of every elephant's sight", at, V(T.BoardX0 + 1.3f, 0f, T.BoardZ0 + 1.3f));
                    dodger.dodgeFrom = Array.Find(placed.GetComponentsInChildren<HuntingElephant>(), x => x.Index == 2);
                    outEast = Place("just out of the paddock's east gate", at, V(T.BoardX1 + .8f, 0f, T.CZ));
                    if (Environment.GetEnvironmentVariable("RM_ELE_REALPAWN") == "1") RealPawnPlace(at);
                    // On the deck in the middle of crocodile 1's stretch (its left half, crocodile 3 swims across the deck
                    // from it), and on the beach beside the bridge's beach end.
                    crocAimed = 0;
                    T.CrocStretch(0, out float a0, out float a1);
                    onBridge = Place("on the bridge's deck by crocodile 1's stretch", at, T.BridgeAt((a0 + a1) * .5f, .3f));
                    // 12-22 (the crocodiles' review): one on the deck's outer half between the beach end and crocodile 1's
                    // stand-in that steps 3 m along the deck out of the red ring whenever a crocodile rears at it (the
                    // bite shuts on nothing: the miss), more than 4.8 m from crocodile 2's loop. (12-22, third pass: 0.8 m
                    // in from the left edge, in the left crocodiles' jaws' reach - 0.5 m was in nobody's)
                    crocDodger = Dodger("on the deck's outer half, stepping out of the red ring", at, 5f, 2f, -.6f);
                    byBridge = Place("on the beach just off the bridge's end", at, T.P(21.4f, 50.5f, T.L2));
                    if (Environment.GetEnvironmentVariable("RM_CROC_REALPAWN") is "1" or "run") CrocRealPlace(at);
                    // Two in kangaroo 1's pouch (they ride along: children of it): one seat, so one is thrown and one bounced.
                    var roo = placed.GetComponentsInChildren<PouchKangaroo>()[0].transform;
                    pouchA = Place("in kangaroo 1's pouch (left)", roo, V(-.3f, .15f, .95f), 1.2f);
                    pouchB = Place("in kangaroo 1's pouch (right)", roo, V(.3f, .15f, .95f), 1.2f);
                    // 12-22 '집게 판정': one 1.2 m before the crab file's line where crab 1's claws reach as it walks by (a
                    // pawn-sized stand-in a claw can hang from), one 0.85 m behind the line (inside the old pinch box, out of
                    // every claw's reach) and one 2.4 m before the file at r 45 (beside it, out of reach). 12-22 2nd: a real
                    // pawn 4.5 m out from the first, where crab 2's claws pass as crab 1's pass it; the grip's pictures of both.
                    var fileTurn = Quaternion.Euler(0f, T.CrabB, 0f);
                    crabPawn = PlaceCrabPawn("before the crab file's line", at, T.P(T.CrabB, 41.5f, T.L2) + fileTurn * V(1.2f, 0f, 0f));
                    onFile = Place("behind the crab file's line", at, T.P(T.CrabB, 41.5f, T.L2) + fileTurn * V(-.85f, 0f, 0f));
                    offFile = Place("beside the crab file", at, T.P(T.CrabB + 3f, 45f, T.L2));
                    CrabRealPlace(at, T.P(T.CrabB, 41.5f + 4.5f, T.L2) + fileTurn * V(1.2f, 0f, 0f), Quaternion.LookRotation(fileTurn * Vector3.left));
                    CrabRunPlan();
                    gripStrips.Add(new GripStrip { Prefix = "rm_play_crab_grip", Who = "the stand-in before its file", One = () => crabPawn, Throws = () => crabPawn != null ? crabPawn.Launches.Count : 0 });
                    if (crabRealOne != null)
                        gripStrips.Add(new GripStrip { Prefix = "rm_play_crab_real", Who = "the real pawn before its file", One = () => crabRealOne, Throws = () => crabRealThrows, Extra = CrabRealNow });
                    return;
                }
                if (rightHand == null)
                {
                    // After the hands' draw: one in each of orangutan 1's palms (they ride along: children of the palm).
                    var hands = placed.GetComponentInChildren<OrangutanHands>();
                    rightHand = hands[hands.RightOf(0)];
                    wrongHand = hands[1 - hands.RightOf(0)];
                    idleHand = hands[2 * 2];
                    inRight = Place("in orangutan 1's right palm", rightHand.transform.Find("RM palm"), Vector3.zero, 1.2f);
                    inWrong = Place("in orangutan 1's wrong palm", wrongHand.transform.Find("RM palm"), Vector3.zero, 1.2f);
                    return;
                }
                Sample();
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

        // 12-22, the user's video review ("중간에 튀는 부분 전부 자연스럽게 다듬어 프레임별로"): every change of a
        // crocodile's stage pictured as it happens and 0.2 s later (once each kind: the hunt up to the bite, then the catch
        // or the miss, or a track given up), and on the test's path at its moments - rearing, the bite, the carry or the
        // push back, the roll or the turn - from its outer side a little ahead.
        static readonly (float at, string name)[] CrocMoments = { (.95f, "rear"), (1.2f, "bite"), (1.7f, "after"), (2.6f, "later") };
        static readonly HashSet<string> crocShots = new HashSet<string>();
        static readonly Dictionary<int, BridgeCrocodile.Does> crocWas = new Dictionary<int, BridgeCrocodile.Does>();
        static readonly Dictionary<int, string> crocHow = new Dictionary<int, string>();
        static readonly List<(double at, int index, string name)> crocLater = new List<(double, int, string)>();

        static void CrocHuntShots()
        {
            foreach (var cm in placed.GetComponentsInChildren<CrocodileMotion>())
            {
                var c = cm.Device;
                if (c == null || cm.Pivot == null) continue;
                double now = c.Clock;
                var does = c.Doing;
                if (crocWas.TryGetValue(c.Index, out var was) && was != does)
                {
                    // what this stage belongs to: the hunt up to the bite; after it the catch or the miss; a track given up
                    string how = does == BridgeCrocodile.Does.Track || does == BridgeCrocodile.Does.Lock || does == BridgeCrocodile.Does.Bite ? "hunt"
                               : was == BridgeCrocodile.Does.Track ? "gaveup"
                               : does == BridgeCrocodile.Does.Idle && crocHow.TryGetValue(c.Index, out var back) ? back
                               : c.Judged && !c.Caught ? "miss" : "catch";
                    if (does == BridgeCrocodile.Does.Return) crocHow[c.Index] = how;
                    string name = how + "_" + was + "_to_" + does;
                    if (crocShots.Add(name))
                    {
                        CrocShot(cm, name + "_0s", "the change of stage");
                        crocLater.Add((now + .2, c.Index, name + "_02s"));
                    }
                }
                crocWas[c.Index] = does;
                for (int i = crocLater.Count - 1; i >= 0; i--)
                    if (crocLater[i].index == c.Index && now >= crocLater[i].at)
                    {
                        CrocShot(cm, crocLater[i].name, "0.2 s after the change");
                        crocLater.RemoveAt(i);
                    }
                float h = cm.HuntAge;
                if (h < 0f) continue;
                foreach (var (at, moment) in CrocMoments)
                {
                    string name = (h < T.CrocLockH + T.SnapLock + T.LungeT ? "hunt" : c.Caught ? "catch" : "miss") + "_path_" + moment;
                    if (h >= at && h <= at + .25f && crocShots.Add(name)) CrocShot(cm, name, F(h) + " s into the test's hunt");
                }
            }
            CrocRealShots();
        }

        // 12-22, third pass (the coordinator: look at it with a real pawn): RagdollPawns (a run with RM_CROC_REALPAWN=1)
        // standing on the deck along crocodile 4's stretch (the far half), facing the bridge's way. 4th order (the bite
        // between the jaws, "진짜 폰으로 얕은 자리와 깊은 자리에서 각각"): one ReachNear in from crocodile 4's edge (its
        // shallow bite; 1.8 m from crocodile 2's across, its deep one), one ReachFar in (its deep bite; 1.2 m from
        // crocodile 2's). Each bite on one: the jaws' grip point against its chest body as they shut (across and up), the
        // crocodile's ring against the grip point; while carried how far its hips are off where the jaws hang them and how
        // far they went; where it is let go. Five pictures: the lunge, the jaws shut from the side and from above, carried,
        // in the water. RM_CROC_REALPAWN=run instead: one running (the crab's work, 12-22: a running pawn's body leads its
        // feet by 0.11 .. 0.14 m) along the deck ReachNear .. ReachFar in, to and fro over crocodile 4's stretch until a
        // bite: the chest body against the grip point as the jaws shut, its speed then.
        const string CrocRealPath = "Assets/Prefabs/RagdollPawn.prefab";
        static readonly (float at, string name)[] CrocRealMoments = { (-.1f, "1_lunge"), (0f, "2_shut_side"), (0f, "3_shut_top"), (.35f, "4_carried"), (1.07f, "5_water") };
        sealed class CrocRealPawn
        {
            public string spot;
            public GameObject go;
            public ICharacterDriver driver;
            public ILaunchable one;
            public Vector3 home;
            public readonly HashSet<string> shots = new HashSet<string>();
            public BridgeCrocodile by;
            public double bitAt = double.NaN;
            public float carryOff, carryWent, followOff;
            public int carrySteps;
            public Vector3 carryWas;
            public int letGoSeen;
            public bool run, taken;
            public float lane, lo, hi, way = 1f;
            public int turns;
            public readonly HashSet<BridgeCrocodile> hunters = new HashSet<BridgeCrocodile>();
            public readonly Dictionary<BridgeCrocodile, double> huntFrom = new Dictionary<BridgeCrocodile, double>();
            public readonly Dictionary<BridgeCrocodile, BridgeCrocodile.Does> was = new Dictionary<BridgeCrocodile, BridgeCrocodile.Does>();
        }
        static readonly List<CrocRealPawn> crocReals = new List<CrocRealPawn>();
        static float crocRealMaxDelta = -1f;   // the frames' longest step before a hunt on a real pawn held them to 1/60 s

        static void CrocRealPlace(Transform frame)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrocRealPath);
            if (prefab == null) { Log("      no real pawn for the crocodiles: nothing at " + CrocRealPath); return; }
            T.CrocReach(3, out float lo, out float hi);
            float side = T.CrocSide(3);
            bool running = Environment.GetEnvironmentVariable("RM_CROC_REALPAWN") == "run";
            var spots = running ? new[] { ("run", -1f / (hi - lo), T.ReachNear) } : new[] { ("shallow", 1f / 3f, T.ReachNear), ("deep", 2f / 3f, T.ReachFar) };
            foreach (var (spot, k, depth) in spots)
            {
                float along = Mathf.LerpUnclamped(lo, hi, k);
                var r = new CrocRealPawn { spot = spot, home = T.BridgeAt(along, side * (T.BridgeW * .5f - depth)), run = running, lane = side * (T.BridgeW * .5f - depth), lo = lo, hi = hi };
                r.go = Object.Instantiate(prefab, frame.TransformPoint(r.home), frame.rotation * Quaternion.LookRotation(T.BridgeHeading(along)));
                r.go.name = "R1121 real pawn on the bridge by crocodile 4 (" + spot + ")";
                r.driver = r.go.GetComponentInChildren<ICharacterDriver>();
                r.one = r.go.GetComponentInChildren<ILaunchable>();
                if (r.driver is ITeamAssignable member) member.AssignTeam(0);
                r.driver?.SetCommand(default);
                crocReals.Add(r);
                Log("      a real pawn (" + CrocRealPath + ", " + spot + ") " + (running ? "runs to and fro from " : "stands on the deck ") + F(along) + " m along, " + F(depth) + " m in from crocodile 4's edge ("
                    + F(T.BridgeW - depth) + " m from crocodile 2's)" + (r.driver == null ? " - no ICharacterDriver on it" : ""));
            }
        }

        static void CrocRealGone()
        {
            CrocRealTimeBack();
            foreach (var r in crocReals)
                if (r.go != null) Object.Destroy(r.go);
            crocReals.Clear();
        }

        static Vector3 CrocRealChest(CrocRealPawn r)
        {
            Transform hips = r.driver.FollowTarget, chest = hips.parent != null ? hips.parent.Find("Chest") : null;
            return chest != null ? chest.position : hips.position;
        }

        // The running one's command: along the deck on its lane, turning past crocodile 4's stretch (four lengths at most);
        // none once a crocodile has it.
        static void CrocRealRun(CrocRealPawn r, CrocodileMotion[] crocs)
        {
            if (r.taken) return;
            foreach (var cm in crocs)
                if (cm.Device != null && ReferenceEquals(cm.Device.Held, r.one)) r.taken = true;
            if (r.taken || r.carrySteps > 0) { r.taken = true; r.driver.SetCommand(default); return; }
            Vector3 feet = zoo.InverseTransformPoint(r.one.LaunchFrom);
            Vector2 b = T.BridgeLocal(feet);
            r.home = feet;
            if (r.way > 0f && b.x > r.hi + 1f || r.way < 0f && b.x < r.lo - 1f) { r.way = -r.way; r.turns++; }
            Vector3 move = T.BridgeHeading(b.x) * r.way + T.BridgeSide(b.x) * Mathf.Clamp((r.lane - b.y) * 2f, -.5f, .5f);
            move = zoo.TransformDirection(move);
            move.y = 0f;
            r.driver.SetCommand(new CharacterCommand { Move = r.turns >= 4 ? Vector3.zero : move.normalized });
        }

        static void CrocRealShots()
        {
            bool hold = false;
            var crocs = crocReals.Count > 0 ? placed.GetComponentsInChildren<CrocodileMotion>() : null;
            foreach (var r in crocReals)
            {
                if (r.driver == null || r.driver.FollowTarget == null) continue;
                if (r.run) CrocRealRun(r, crocs);
                Transform hipsT = r.driver.FollowTarget;
                Vector3 hips = zoo.InverseTransformPoint(hipsT.position);
                foreach (var cm in crocs)
                {
                    var c = cm.Device;
                    if (c == null || cm.Pivot == null) continue;
                    // the running one: only the crocodiles that hunt it (from their Track to their Return)
                    if (ReferenceEquals(c.Target, r.one)) { if (r.hunters.Add(c)) r.huntFrom[c] = c.Clock; }
                    else if (c.Doing == BridgeCrocodile.Does.Idle || c.Doing == BridgeCrocodile.Does.Return)
                    {
                        // given up on the running one (Track straight to Return): where its ring and the pawn were
                        if (r.hunters.Remove(c) && r.run && r.was.TryGetValue(c, out var before) && before == BridgeCrocodile.Does.Track)
                            Log("      the real pawn (run): crocodile " + (c.Index + 1) + " gave it up " + F((float)(c.Clock - r.huntFrom[c])) + " s into its hunt - its ring "
                                + F(T.BridgeLocal(c.RingAt).x) + " m along, the pawn " + F(T.BridgeLocal(zoo.InverseTransformPoint(r.one.LaunchFrom)).x) + " m along, its swim "
                                + F(c.Left) + " m short" + CrocRealRunning(r, CrocRealChest(r)));
                    }
                    r.was[c] = c.Doing;
                    if (c.PathTime(c.Clock) < 0f) continue;
                    if (r.run ? !r.hunters.Contains(c) && !ReferenceEquals(c.Held, r.one)
                              : Vector3.ProjectOnPlane(c.RingAt - r.home, Vector3.up).magnitude > T.CrocGripR + .6f && !ReferenceEquals(c.Held, r.one)) continue;
                    float h = c.PathTime(c.Clock), since = h - T.CrocBiteH;
                    if (h < T.CrocLetGoH + .3f) hold = true;
                    double bite = c.Clock - since;
                    // the bite: once, as its Recover begins
                    if (c.Judged && (r.by != c || double.IsNaN(r.bitAt) || Math.Abs(r.bitAt - bite) > .5))
                    {
                        r.by = c;
                        r.bitAt = bite;
                        r.carryOff = r.carryWent = r.followOff = 0f;
                        r.carrySteps = 0;
                        r.letGoSeen = c.LetGo;
                        Vector3 g = zoo.TransformPoint(c.GripAt(bite)), chest = CrocRealChest(r);
                        Vector3 gap = chest - g;
                        Log("      the real pawn (" + r.spot + "): crocodile " + (c.Index + 1) + " bit " + F(since) + " s after its jaws shut, " + (c.Caught && ReferenceEquals(c.Held, r.one) ? "caught it" : c.Caught ? "caught someone else" : "missed")
                            + " - its bite " + F(c.Deep) + " deep (0 shallow, 1 deep), the ring " + F(Vector3.ProjectOnPlane(zoo.TransformPoint(c.RingAt) - g, Vector3.up).magnitude) + " m off the grip point across"
                            + "; the chest body " + F(Vector3.ProjectOnPlane(gap, Vector3.up).magnitude) + " m off the grip point across, " + F(gap.y) + " m over it (the device judged "
                            + F(c.LastGripOff) + " m across, feet " + F(c.LastGripUnder) + " m under; caught within " + F(T.CrocGripR) + ")"
                            + (r.run ? CrocRealRunning(r, chest) : ""));
                    }
                    // carried: its hips against where the jaws hang them (after the first CrocAlignT)
                    if (ReferenceEquals(c.Held, r.one))
                    {
                        Vector3 want0 = zoo.TransformPoint(c.HangAt(c.Clock)), want1 = zoo.TransformPoint(c.HangAt(c.Clock + Time.fixedDeltaTime));
                        float off = Mathf.Min((hipsT.position - want0).magnitude, (hipsT.position - want1).magnitude);
                        if (c.Clock - r.bitAt > T.CrocAlignT) r.carryOff = Mathf.Max(r.carryOff, off);
                        r.followOff = Mathf.Max(r.followOff, (CrocRealChest(r) - zoo.TransformPoint(c.GripAt(c.Clock))).magnitude);
                        if (r.carrySteps > 0) r.carryWent += (hipsT.position - r.carryWas).magnitude;
                        r.carryWas = hipsT.position;
                        r.carrySteps++;
                    }
                    if (c.LetGo > r.letGoSeen && r.by == c && r.carrySteps > 0)
                    {
                        r.letGoSeen = c.LetGo;
                        Vector3 let = c.LastLetGo;
                        Log("      the real pawn (" + r.spot + "): let go " + F(since) + " s after the bite, " + F(Mathf.Abs(T.BridgeLocal(let).y) - T.BridgeW * .5f) + " m off the deck's edge, its feet "
                            + F(let.y - T.PoolWater) + " m over the water; carried " + r.carrySteps + " frames, " + F(r.carryWent) + " m, its hips at most " + F(r.carryOff)
                            + " m off where the jaws hang them (after " + F(T.CrocAlignT) + " s), its chest at most " + F(r.followOff) + " m from the grip point");
                    }
                    foreach (var (at, name) in CrocRealMoments)
                    {
                        bool now = at < 0f ? c.Doing == BridgeCrocodile.Does.Bite && since >= at
                                           : c.Judged && since >= at && (at < .2f || c.Caught);
                        if (!now || !r.shots.Add(name)) continue;
                        float along = T.BridgeLocal(hips).x;
                        Vector3 outward = T.BridgeSide(along) * T.CrocSide(c.Index), heading = T.BridgeHeading(along);
                        Vector3 g = c.GripAt(c.Clock), look = name.StartsWith("2_") || name.StartsWith("3_") ? g : hips + Vector3.up * .1f;
                        Vector3 eye = name == "1_lunge" ? hips + heading * 3.4f + outward * .3f + Vector3.up * 1.2f
                                    : name == "2_shut_side" ? g + heading * 2.6f + Vector3.up * .5f
                                    : name == "3_shut_top" ? g + Vector3.up * 3.2f + heading * .4f - outward * .3f
                                    : name == "5_water" ? hips - outward * 3.2f + heading * 1.2f + Vector3.up * 2.6f
                                    : hips + heading * 3.2f + outward * 3.4f + Vector3.up * 1.6f;
                        var cam = new GameObject("Croc real pawn camera").AddComponent<Camera>();
                        try { PlayShot(cam, "rm_play_croc_real_" + r.spot + "_" + name, eye, look, 50f); }
                        finally { Object.Destroy(cam.gameObject); }
                        Vector3 chest = zoo.InverseTransformPoint(CrocRealChest(r));
                        Log("      the real pawn (" + r.spot + "), crocodile " + (c.Index + 1) + " " + c.Doing + " " + F(since) + " s from the bite: rm_play_croc_real_" + r.spot + "_" + name + ".png, hips "
                            + F(hips.y - T.L2) + " m over the deck, " + F(Vector3.ProjectOnPlane(hips - r.home, Vector3.up).magnitude) + " m from where it stood, leaning "
                            + F(Vector3.Angle(hipsT.up, zoo.up)) + " deg; its chest " + F((chest - g).magnitude) + " m from the grip point");
                    }
                }
            }
            // from a rearing on such a pawn to its let-go, no frame moves the scene on more than 1/60 s (a picture takes a
            // few tenths of a second, which would leave the moments behind); the crab strips' hold (GripTimeBack) is told
            if (hold && crocRealMaxDelta < 0f)
            {
                crocRealMaxDelta = gripMaxDelta >= 0f ? gripMaxDelta : Time.maximumDeltaTime;
                Time.maximumDeltaTime = 1f / 60f;
                Log("      a real pawn's crocodile rears (clock " + F((float)ObstacleClock.Now) + " s): frames held to 1/60 s until it lets go");
            }
            else if (!hold) CrocRealTimeBack();
        }

        static string CrocRealRunning(CrocRealPawn r, Vector3 chest)
        {
            var body = r.driver.FollowTarget.GetComponent<Rigidbody>();
            Vector3 v = body != null ? body.linearVelocity : Vector3.zero, d = chest - r.one.LaunchFrom;
            v.y = d.y = 0f;
            return "; running " + F(v.magnitude) + " m/s (pass " + (r.turns + 1) + "), its chest " + F(v.sqrMagnitude > .01f ? Vector3.Dot(d, v.normalized) : 0f) + " m ahead of its feet";
        }

        static void CrocRealTimeBack()
        {
            if (crocRealMaxDelta < 0f) return;
            if (gripMaxDelta >= 0f) gripMaxDelta = crocRealMaxDelta;   // the crab strips still hold: they put it back
            else Time.maximumDeltaTime = crocRealMaxDelta;
            crocRealMaxDelta = -1f;
        }

        static void CrocShot(CrocodileMotion cm, string name, string what)
        {
            Vector3 q = zoo.InverseTransformPoint(cm.Pivot.position);
            float along = T.BridgeLocal(q).x;
            Vector3 outward = T.BridgeSide(along) * T.CrocSide(cm.Index);
            Vector3 eye = q + T.BridgeHeading(along) * 6.5f + outward * 4f + Vector3.up * 3f;
            var cam = new GameObject("Croc hunt camera").AddComponent<Camera>();
            try { PlayShot(cam, "rm_play_croc_" + name, eye, q + Vector3.up * .6f, 50f); }
            finally { Object.Destroy(cam.gameObject); }
            Log("      crocodile " + (cm.Index + 1) + " (" + what + ", " + cm.Device.Doing + "): rm_play_croc_" + name + ".png, its root "
                + F(q.y - T.PoolWater) + " m over the water, swimming " + F(cm.Device.Speed) + " m/s, turning " + F(cm.Device.TurnRate) + " deg/s");
        }

        // 12-22, the tigers' open points and the user's look: each stage out of the runs pictured at its moments (once each,
        // the first tiger that reaches it), from its left and a little ahead, and from above where the name says so - slowing
        // onto the meat at the rail, the bite, down on it; eating; up and round with it in its mouth; the winch pulling it
        // out; the bite on the top, the meat laid between its paws clear of the winch, the turn, the drop (a time below 0:
        // that long before the stage's end)
        static readonly (T.TigerDoes does, float at, string name)[] TigerMoments =
        {
            (T.TigerDoes.Down, -.12f, "catch_1_slowing"), (T.TigerDoes.Down, -.12f, "catch_1_slowing_above"),
            (T.TigerDoes.Catch, .1f, "catch_2_reaching"), (T.TigerDoes.Catch, .1f, "catch_2_reaching_above"),
            (T.TigerDoes.Catch, .24f, "catch_3_bite"), (T.TigerDoes.Catch, .24f, "catch_3_bite_above"),
            (T.TigerDoes.Catch, .38f, "catch_4_down"), (T.TigerDoes.Catch, .38f, "catch_4_down_above"),
            (T.TigerDoes.EatRail, .6f, "rail_eat"), (T.TigerDoes.TurnRail, .24f, "turn_1_up"), (T.TigerDoes.TurnRail, .46f, "turn_2_round"),
            (T.TigerDoes.TurnRail, .46f, "turn_2_round_above"), (T.TigerDoes.TurnRail, .66f, "turn_3_round"), (T.TigerDoes.TurnRail, .9f, "turn_4_off"),
            (T.TigerDoes.Up, .04f, "up_1_pulled"), (T.TigerDoes.Up, .5f, "up_2_lane"), (T.TigerDoes.Up, -.1f, "top_1_slowing"),
            (T.TigerDoes.CatchTop, .1f, "top_2_reaching"), (T.TigerDoes.CatchTop, .22f, "top_3_bite"), (T.TigerDoes.EatTop, .12f, "top_lay"),
            (T.TigerDoes.EatTop, .5f, "top_eat"), (T.TigerDoes.EatTop, .62f, "top_above"), (T.TigerDoes.EatTop, 1.15f, "top_turn"), (T.TigerDoes.EatTop, 1.34f, "top_drop"),
            (T.TigerDoes.Wiggle, .5f, "wiggle"),
        };
        static readonly HashSet<string> tigerShots = new HashSet<string>();

        static void TigerShots()
        {
            foreach (var tm in placed.GetComponentsInChildren<TigerMotion>())
            {
                if (!tm.Live) continue;
                foreach (var (does, at, name) in TigerMoments)
                {
                    if (tm.Does != does || tigerShots.Contains(name)) continue;
                    if (at >= 0f ? tm.StageAge < at || tm.StageAge > at + .07f : tm.StageLeft > -at) continue;
                    tigerShots.Add(name);
                    var mover = tm.GetComponentInParent<MeatLineTiger>();
                    var tt = mover != null ? mover.transform : tm.transform;
                    Vector3 tAt = tm.transform.position + Vector3.up * .6f;
                    Vector3 left = Vector3.ProjectOnPlane(-tt.right, Vector3.up).normalized, ahead = Vector3.ProjectOnPlane(tt.forward, Vector3.up).normalized;
                    var cam = new GameObject("Tiger moment camera").AddComponent<Camera>();
                    try
                    {
                        // from above, its line along the picture: the meat ahead of it, against the winch stand on the top
                        bool above = name.EndsWith("_above", StringComparison.Ordinal);
                        Vector3 eye = above ? tAt + Vector3.up * 6.5f - ahead * .4f : tAt + left * 5.6f + ahead * 2.2f + Vector3.up * 1.8f;
                        PlayShot(cam, "rm_play_tiger_" + tigerShots.Count.ToString("00") + "_" + name,
                                 zoo.InverseTransformPoint(eye), zoo.InverseTransformPoint(tAt + ahead * (above ? 1.8f : .6f)), 48f);
                    }
                    finally { Object.Destroy(cam.gameObject); }
                    Log("      tiger " + (mover != null ? mover.Index : -1) + " " + does + " at " + F(tm.StageAge) + " s (" + name + "): " + tm.Now);
                }
            }
        }

        // 12-22, the crabs' open points: a chorus and a spar seen (their gesture clock moved on to the next of each, the
        // walk by the same amount); and (12-22, '집게 판정') a crab's grip on the stand-in before its file, frame by frame:
        // its claw winding up, lunging, shut round it, lifting it, holding it up, letting go in the swing, the throw, after
        static int crabStage, sparA;
        static double crabNext;
        const double CrabSettle = .35;   // s from moving the gesture clock on to its picture (the blends done)

        // a pawn-sized stand-in (1 m, a pawn's shape drawn) before the file that a crab's claw can hang from (IMachineCarry)
        // and throw; and the grip's pictures and the claws' bones against the grip table
        static CrabStandIn crabPawn;
        static bool gripArmed;
        static double gripArmedAt;
        static float gripMaxDelta = -1f;
        const double GripArm = 8.0;   // s in Play
        // s after the strike began: the claw wound up (its peak, frame 5), lunging open (10), just shut (13), lifting, held up,
        // just let go in the swing, thrown, after
        static readonly (double at, string name)[] GripMoments =
        {
            (.17, "wind"), (.33, "lunge"), (.45, "shut"), (.70, "lift"), (.88, "held"), (1.04, "let_go"), (1.25, "thrown"), (1.70, "after"),
        };
        // the camera's places from the pawn: (across the claw's way, + on its front side, along the claw's way from the
        // crab, up) m, so that the claw shutting on it is seen from the side; first from the file's back side (the giraffes'
        // trough box stands on the front side)
        static readonly Vector3[] GripEyes = { new Vector3(-2.9f, 0f, 2.1f), new Vector3(-2.4f, -.3f, 2f), new Vector3(2.3f, .3f, 1.5f), new Vector3(2.6f, 1f, 1.8f) };
        static float gripBoneOff, gripBoneRaise;
        static int gripBoneSamples;
        static string gripBoneWorst = "";
        // 12-22 2nd: every shut on someone as it happened (crab, whom, m from their middle, m over their feet, clock)
        static readonly List<(int crab, ILaunchable one, float off, float above, double at)> gripShuts = new List<(int, ILaunchable, float, float, double)>();
        static readonly Dictionary<BeachCrab, int> gripCaught = new Dictionary<BeachCrab, int>();
        // a standing pawn's middle within this of the grip point as the jaws close (12-22 2nd, the coordinator's measure)
        const float GripStandR = .05f;

        // One pawn's strip of pictures (the stand-in's and the real pawn's): the first strike at it from GripArm on, from a
        // camera fixed beside it, at the GripMoments; the shut also from above.
        sealed class GripStrip
        {
            public string Prefix, Who;
            public Func<ILaunchable> One;
            public Func<int> Throws;
            public Func<BeachCrab, string> Extra;
            public int Stage, Shot, Runs;
            public BeachCrab Crab;
            public double At;
            public Vector3 Eye, Look, Top;
            public double From = double.NaN;   // strikes from this clock on (NaN: from when the frames are held at GripArm)
            public bool Done => Runs >= 2;
        }
        static readonly List<GripStrip> gripStrips = new List<GripStrip>();

        sealed class CrabStandIn : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable, IMachineCarry
        {
            public float feet;
            public Vector3 home;
            public readonly List<(double at, Vector3 hips)> Carries = new List<(double, Vector3)>();
            public readonly List<(double at, Vector3 velocity)> Drops = new List<(double, Vector3)>();
            public readonly List<(double at, Vector3 velocity)> Launches = new List<(double, Vector3)>();
            Vector3 flying;
            float flyUntil;
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation) { }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) { }
            public Vector3 LaunchFrom => transform.position + Vector3.down * feet;
            // thrown: flies its arc (no physics) a moment, then stands back at home
            public void Launch(Vector3 velocity)
            {
                Launches.Add((ObstacleClock.Now, velocity));
                flying = velocity;
                flyUntil = Time.time + .9f;
            }
            public bool Carry(Vector3 hips, Vector3 velocity, Vector3 facing, float lean)
            {
                Carries.Add((ObstacleClock.Now, hips));
                transform.position = hips;
                return true;
            }
            public void Drop(Vector3 velocity) => Drops.Add((ObstacleClock.Now, velocity));
            public Vector3 CarryMove => Vector3.zero;
            public bool CarrySprint(float dt) => false;
            public bool CarryShove => false;
            void FixedUpdate()
            {
                if (flyUntil <= 0f) return;
                if (Time.time < flyUntil)
                {
                    transform.position += flying * Time.fixedDeltaTime;
                    flying += Physics.gravity * Time.fixedDeltaTime;
                    return;
                }
                flyUntil = 0f;
                transform.localPosition = home;
            }
        }

        static CrabStandIn PlaceCrabPawn(string name, Transform parent, Vector3 feetAt)
        {
            const float height = 1f;
            var go = new GameObject("R1121 stand-in " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = feetAt + Vector3.up * (height * .5f);
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            // drawn as a pawn: its base, body, collar and head (no colliders)
            void Part(PrimitiveType type, float y, Vector3 size)
            {
                var p = GameObject.CreatePrimitive(type);
                Object.Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(go.transform, false);
                p.transform.localPosition = new Vector3(0f, y - height * .5f, 0f);
                p.transform.localScale = size;
            }
            Part(PrimitiveType.Cylinder, .05f, new Vector3(.6f, .05f, .6f));
            Part(PrimitiveType.Cylinder, .38f, new Vector3(.3f, .22f, .3f));
            Part(PrimitiveType.Cylinder, .61f, new Vector3(.4f, .025f, .4f));
            Part(PrimitiveType.Sphere, .78f, new Vector3(.34f, .34f, .34f));
            var s = go.AddComponent<CrabStandIn>();
            s.feet = height * .5f;
            s.home = go.transform.localPosition;
            return s;
        }

        // 12-22 2nd (the coordinator: the user looks at the real pawn): a RagdollPawn (Assets/Prefabs/RagdollPawn.prefab, the
        // elephant check's way: no physics profile, the scene's 50 Hz) 1.2 m before the file 4.5 m out from the stand-in,
        // where crab 2's claws pass as crab 1's pass the stand-in. Each shut on it, where its hips hang against where the claw
        // hangs them, how far it leans, whether it digs into the crab, where it comes down (the pond's water: put back home
        // at once, before a crocodile minds it); its shape round the grip point's heights.
        const string CrabRealPath = "Assets/Prefabs/RagdollPawn.prefab";
        // its hips from where the claw hangs them: held up (the lift, after AlignT) and in the swing before the claw lets go
        // (the claw then moves about 5 m/s: at the scene's 50 Hz a physics step is 0.1 m of it)
        const float RealFollowMost = .06f, RealSwingMost = .15f, RealLeanMost = 30f, RealDigMost = .05f;
        // where the jaws shut on it, its skin at most this far out from its middle (the shut fingers' round 0.155 and 2 cm squeezed)
        const float RealGirthMost = .175f;
        // 12-22 3rd: at the check scene's 50 Hz a thrown pawn comes down 0.8 .. 1.3 m short of the aim (one on the pond's
        // edge); at the game's 120 Hz (RM_CRAB_HZ=120) every throw lands 0.12 .. 0.37 m from it, in the water. Below 100 Hz
        // a dry landing this near the aim is written down as short, not failed.
        const float RealShortMost = 1.5f;
        static GameObject crabReal;
        static ICharacterDriver crabRealDriver;
        static ILaunchable crabRealOne;
        static Transform crabRealHead;
        static Vector3 crabRealHome;            // its feet, the zoo's frame
        static Quaternion crabRealFacing = Quaternion.identity;
        static BeachCrab crabRealBy;            // the crab holding it now
        static double crabRealHeldAt, crabRealLetAt = double.NaN, crabRealWetAt = double.NaN;
        static Vector3 crabRealWetPos;
        static bool crabRealProfiled, crabRealSplashShot;
        static int crabRealCatches, crabRealThrows, crabRealInPond, crabRealDry, crabRealShort, crabRealHeld;
        static float crabRealFollow, crabRealFollowIn, crabRealSwing, crabRealLean, crabRealDig, crabRealSink = float.NaN, gripStandFollow, crabRealShutGirth = float.NaN;
        static string crabRealDigBy = "", crabRealFollowWhen = "", crabRealSwingWhen = "";
        static readonly List<string> crabRealNotes = new List<string>();

        static void CrabRealPlace(Transform frame, Vector3 feet, Quaternion facing)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrabRealPath);
            if (prefab == null) { Log("      no real pawn for the crab: nothing at " + CrabRealPath); return; }
            crabRealHome = feet;
            crabRealFacing = facing;
            crabReal = Object.Instantiate(prefab, frame.TransformPoint(feet), frame.rotation * facing);
            crabReal.name = "R1121 real pawn before the crab file";
            crabRealDriver = crabReal.GetComponentInChildren<ICharacterDriver>();
            crabRealOne = crabRealDriver as ILaunchable;
            if (crabRealOne == null) crabRealOne = crabReal.GetComponentInChildren<ILaunchable>();
            if (crabRealDriver is ITeamAssignable member) member.AssignTeam(0);
            crabRealDriver?.SetCommand(default);
            foreach (var t in crabReal.GetComponentsInChildren<Transform>(true))
                if (t.name == "P_Head") { crabRealHead = t; break; }
            WaterZone.Touched -= CrabRealDips;
            WaterZone.Touched += CrabRealDips;
            Log("      a real pawn (" + CrabRealPath + ") stands 1.2 m before the crab file, 4.5 m out from the stand-in" + (crabRealDriver == null ? " - no ICharacterDriver on it" : ""));
        }

        static void CrabRealGone()
        {
            WaterZone.Touched -= CrabRealDips;
            if (crabReal != null) Object.Destroy(crabReal);
            crabReal = null;
            crabRealDriver = null;
            crabRealOne = null;
            crabRealHead = null;
            crabRealBy = null;
            crabRealHeldAt = 0.0;
            crabRealLetAt = crabRealWetAt = double.NaN;
            crabRealProfiled = crabRealSplashShot = false;
            crabRealCatches = crabRealThrows = crabRealInPond = crabRealDry = crabRealShort = crabRealHeld = 0;
            crabRealFollow = crabRealFollowIn = crabRealSwing = crabRealLean = crabRealDig = gripStandFollow = 0f;
            crabRealSink = crabRealShutGirth = float.NaN;
            crabRealDigBy = crabRealFollowWhen = crabRealSwingWhen = "";
            crabRealNotes.Clear();
        }

        static void CrabRealDips(ICharacterDriver driver, WaterZone zone, Collider first)
        {
            if (crabRealDriver == null || !ReferenceEquals(driver, crabRealDriver) || zone == null || !zone.name.StartsWith("RM pond", StringComparison.Ordinal)) return;
            if (!double.IsNaN(crabRealWetAt)) return;
            crabRealWetAt = ObstacleClock.Now;
            crabRealWetPos = first != null ? first.transform.position : crabRealOne.LaunchFrom;
        }

        // The body's line at a height (world): from its hips up toward its head body, level there.
        static Vector3 CrabRealAxis(float y)
        {
            Vector3 hips = crabRealDriver.FollowTarget.position;
            if (crabRealHead == null || Mathf.Abs(crabRealHead.position.y - hips.y) < .05f) return new Vector3(hips.x, y, hips.z);
            Vector3 p = Vector3.LerpUnclamped(hips, crabRealHead.position, (y - hips.y) / (crabRealHead.position.y - hips.y));
            p.y = y;
            return p;
        }

        // Its skin as drawn (every part it draws, skinned ones baked; world): the most it reaches out level from its body's
        // line within 2 cm of each height, and which part reaches that far.
        static float[] CrabRealGirth(float[] heights) => CrabRealGirth(heights, null);

        static float[] CrabRealGirth(float[] heights, string[] by)
        {
            var girth = new float[heights.Length];
            var axis = new Vector3[heights.Length];
            for (int k = 0; k < heights.Length; k++) axis[k] = CrabRealAxis(heights[k]);
            foreach (var r in crabReal.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                Vector3[] vs = null;
                Matrix4x4 at = r.transform.localToWorldMatrix;
                if (r is SkinnedMeshRenderer skin)
                {
                    if (skin.sharedMesh == null) continue;
                    var baked = new Mesh();
                    skin.BakeMesh(baked, true);
                    vs = baked.vertices;
                    Object.Destroy(baked);
                    if (vs.Length == 0) continue;
                    // BakeMesh's space (with or without the renderer's scale) differs between Unity versions: the frame
                    // whose box matches the drawn one (the giraffe floor check's way)
                    var noScale = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                    float bestOff = float.PositiveInfinity;
                    foreach (var cand in new[] { noScale, skin.transform.localToWorldMatrix })
                    {
                        var box = new Bounds(cand.MultiplyPoint3x4(vs[0]), Vector3.zero);
                        for (int i = 1; i < vs.Length; i += 7) box.Encapsulate(cand.MultiplyPoint3x4(vs[i]));
                        float off = (box.center - skin.bounds.center).magnitude + (box.size - skin.bounds.size).magnitude;
                        if (off < bestOff) { bestOff = off; at = cand; }
                    }
                }
                else if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    vs = mf.sharedMesh.vertices;
                }
                if (vs == null) continue;
                foreach (var v in vs)
                {
                    Vector3 w = at.MultiplyPoint3x4(v);
                    for (int k = 0; k < heights.Length; k++)
                        if (Mathf.Abs(w.y - heights[k]) <= .02f)
                        {
                            float d = new Vector2(w.x - axis[k].x, w.z - axis[k].z).magnitude;
                            if (d > girth[k]) { girth[k] = d; if (by != null) by[k] = r.name; }
                        }
                }
            }
            return girth;
        }

        // Each frame: the real pawn against the crab holding it.
        static void CrabRealSample(BeachCrab[] crabs)
        {
            if (crabReal == null || crabRealDriver == null || crabRealDriver.FollowTarget == null) return;
            double inPlay = Time.timeAsDouble - placedAt;
            Transform hipsT = crabRealDriver.FollowTarget;
            float ground = zoo.TransformPoint(crabRealHome).y;
            if (!crabRealProfiled && inPlay >= .8 && crabRealCatches == 0 && crabRealBy == null)
            {
                crabRealProfiled = true;
                // over its feet (LaunchFrom), every 4 cm
                float feetY = crabRealOne.LaunchFrom.y;
                var hs = new float[24];
                for (int i = 0; i < hs.Length; i++) hs[i] = .06f + .04f * i;
                var world = new float[hs.Length];
                for (int i = 0; i < hs.Length; i++) world[i] = feetY + hs[i];
                var who = new string[hs.Length];
                float[] girth = CrabRealGirth(world, who);
                var parts = new List<string>();
                for (int i = 0; i < hs.Length; i++) parts.Add(F(hs[i]) + " " + F(girth[i]) + (who[i] != null && (i == 0 || who[i] != who[i - 1]) ? " (" + who[i] + ")" : ""));
                float top = float.NegativeInfinity;
                foreach (var r in crabReal.GetComponentsInChildren<Renderer>()) if (r.enabled) top = Mathf.Max(top, r.bounds.max.y);
                crabRealNotes.Add("standing: its hips " + F(hipsT.position.y - ground) + " m over the beach, its feet (LaunchFrom) " + F(crabRealOne.LaunchFrom.y - ground)
                    + " m, its top " + F(top - ground) + " m; its girth (m out from its body's line) at heights over its feet: " + string.Join(", ", parts));
                Log("      the real pawn " + crabRealNotes[crabRealNotes.Count - 1]);
            }
            BeachCrab by = null;
            foreach (var bc in crabs) if (ReferenceEquals(bc.Held, crabRealOne)) { by = bc; break; }
            // the physics' last step (the hips' body, not its drawn place): where the crab's clock was as it stepped
            var hipsBody = hipsT.GetComponent<Rigidbody>();
            Vector3 hipsAt = hipsBody != null ? hipsBody.position : hipsT.position;
            double stepped = Time.timeAsDouble - Time.fixedTimeAsDouble - Time.fixedDeltaTime;
            if (by != null && crabRealBy == null)
            {
                crabRealCatches++;
                double since = by.Does == BeachCrab.Act.Lift ? by.Clock - by.DoesAt : double.PositiveInfinity;
                crabRealHeldAt = by.Clock - (double.IsInfinity(since) ? 0.0 : since);
                string shut = "crab " + by.Index + " shut at clock " + F((float)crabRealHeldAt) + " s: " + F(by.LastGripOff) + " m from its middle (its hips' line), " + F(by.LastGripAbove) + " m over its feet (LaunchFrom)";
                if (since <= .05)
                {
                    // the shape there, while it still stands (seen within 0.05 s of the shut)
                    Vector3 g = by.transform.position + by.transform.rotation * by.ClawLocal(by.DoesAt, CrabGrip.Part.G);
                    Vector3 feet = crabRealOne.LaunchFrom, axis = CrabRealAxis(g.y);
                    float sink = ground - feet.y;
                    crabRealSink = float.IsNaN(crabRealSink) ? sink : Mathf.Max(crabRealSink, sink);
                    float girth = CrabRealGirth(new[] { g.y })[0];
                    crabRealShutGirth = float.IsNaN(crabRealShutGirth) ? girth : Mathf.Max(crabRealShutGirth, girth);
                    shut += ", " + F(g.y - ground) + " m over the beach (its feet " + F(sink) + " m under it); the grip point " + F(new Vector2(g.x - axis.x, g.z - axis.z).magnitude)
                        + " m from its body's line there, its girth there " + F(girth) + " m (the shut fingers' round 0.155 m), leaning " + F(Vector3.Angle(hipsT.up, Vector3.up)) + " deg";
                }
                else shut += " (seen " + (double.IsInfinity(since) ? "after the lift" : F((float)since) + " s after it") + ": its shape there not measured)";
                crabRealNotes.Add(shut);
                Log("      the real pawn: " + shut);
            }
            if (by != null)
            {
                crabRealHeld++;
                double c = by.Clock - stepped;
                float d = (hipsAt - by.HangAt(c)).magnitude;
                string when = by.Does + " " + F((float)(c - by.DoesAt)) + " s in, the claw at " + F((by.HangAt(c + .01) - by.HangAt(c - .01)).magnitude / .02f) + " m/s";
                if (by.Does == BeachCrab.Act.Toss) { if (d > crabRealSwing) { crabRealSwing = d; crabRealSwingWhen = when; } }
                else if (c - crabRealHeldAt >= CrabGrip.AlignT) { if (d > crabRealFollow) { crabRealFollow = d; crabRealFollowWhen = when; } }
                else crabRealFollowIn = Mathf.Max(crabRealFollowIn, d);
                crabRealLean = Mathf.Max(crabRealLean, Vector3.Angle(hipsT.up, Vector3.up));
                var own = by.GetComponentsInChildren<Collider>();
                foreach (var a in crabReal.GetComponentsInChildren<Collider>())
                {
                    if (!a.enabled || a.isTrigger) continue;
                    foreach (var b in own)
                    {
                        if (b == null || !b.enabled || b.isTrigger) continue;
                        if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out float depth) && depth > crabRealDig)
                        {
                            crabRealDig = depth;
                            crabRealDigBy = a.name + " in " + b.name;
                        }
                    }
                }
            }
            if (by == null && crabRealBy != null)
            {
                crabRealThrows++;
                crabRealLetAt = ObstacleClock.Now;
                crabRealWetAt = double.NaN;
                crabRealSplashShot = false;
            }
            crabRealBy = by;
            if (double.IsNaN(crabRealLetAt)) return;
            bool wet = !double.IsNaN(crabRealWetAt);
            if (!wet && ObstacleClock.Now - crabRealLetAt < 3.0) return;
            Vector3 to = crabs.Length > 0 ? zoo.InverseTransformPoint(crabs[0].ThrowTo) : Vector3.zero;
            Vector3 at = zoo.InverseTransformPoint(wet ? crabRealWetPos : hipsT.position);
            var strip = gripStrips.Find(s => s.Prefix == "rm_play_crab_real");
            if (wet)
            {
                // the splash, once, after the strip's throw; put back once the strip's pictures are taken
                if (strip != null && strip.Crab != null && !crabRealSplashShot && ObstacleClock.Now - strip.At < 5.0)
                {
                    crabRealSplashShot = true;
                    Vector3 c = zoo.InverseTransformPoint(strip.Crab.transform.position), away = at - c;
                    away.y = 0f;
                    away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
                    var cam = new GameObject("Crab real pawn camera").AddComponent<Camera>();
                    try { PlayShot(cam, "rm_play_crab_real_9_splash", at - away * 2.5f + Vector3.up * 3.5f, at, 50f); }
                    finally { Object.Destroy(cam.gameObject); }
                }
                if (strip != null && strip.Stage == 1) return;
                crabRealInPond++;
            }
            else if (Time.fixedDeltaTime > 1f / 100f && new Vector2(at.x - to.x, at.z - to.z).magnitude <= RealShortMost) crabRealShort++;
            else crabRealDry++;
            crabRealNotes.Add((wet ? "into the pond's water " + F((float)(crabRealWetAt - crabRealLetAt)) + " s after the throw" : "not in the pond 3 s after the throw")
                + " at " + at.ToString("0.0") + " (aimed " + to.ToString("0.0") + ", " + F(new Vector2(at.x - to.x, at.z - to.z).magnitude) + " m off level)");
            Log("      the real pawn: " + crabRealNotes[crabRealNotes.Count - 1] + "; put back before the file");
            crabRealDriver.Teleport(zoo.TransformPoint(crabRealHome), zoo.rotation * crabRealFacing);
            crabRealDriver.SetCommand(default);
            crabRealLetAt = crabRealWetAt = double.NaN;
        }

        // the real pawn now, for the strip's lines: its hips in the crab's frame, its lean, and how far from where the claw
        // hangs them (while held)
        static string CrabRealNow(BeachCrab crab)
        {
            if (crabRealDriver == null || crabRealDriver.FollowTarget == null) return "";
            Transform hipsT = crabRealDriver.FollowTarget;
            var hipsBody = hipsT.GetComponent<Rigidbody>();
            Vector3 hipsAt = hipsBody != null ? hipsBody.position : hipsT.position;
            double stepped = Time.timeAsDouble - Time.fixedTimeAsDouble - Time.fixedDeltaTime;
            Vector3 hips = Quaternion.Inverse(crab.transform.rotation) * (hipsAt - crab.transform.position);
            string s = "its hips " + hips.ToString("0.00") + ", leaning " + F(Vector3.Angle(hipsT.up, Vector3.up)) + " deg";
            if (ReferenceEquals(crab.Held, crabRealOne)) s += ", " + F((hipsAt - crab.HangAt(crab.Clock - stepped)).magnitude) + " m from where the claw hangs them";
            return s;
        }

        // 12-22 3rd (the coordinator: most players run past): real pawns (the same prefab, put down and taken away here)
        // that run at the file straight across crab 3's reach from the giraffes' side (-x in the file's frame, a run: 2.5
        // m/s), on its right claw's lane (RunLane inward of its middle as the jaws should close): "jump" jumps 0.15 s into
        // crab 3's strike at it (clock about 1.5), "dodge" turns back 0.2 s into it (both misses), "run" runs on (the catch);
        // the strips' pictures of each. While they run on, their neck against their feet's line (LaunchFrom: the line under
        // their hips): how far ahead of it, how high. The frames are held to 1/60 s while one is out.
        sealed class CrabRunner
        {
            public string Mode;
            public double Shut, Start, StruckAt = double.NaN, ShutAt = double.NaN, LetAt = double.NaN, EndAt = double.NaN;
            public float Lane, Beach;
            public Vector3 Way;
            public GameObject Go;
            public ICharacterDriver Driver;
            public ILaunchable One;
            public Rigidbody Hips, Head;
            public GripStrip Strip;
            public bool Jumped, Caught, Wet, Shifted, Done, Stood, Shot;
            public int Throws;
            public double TrailAt;
            public readonly List<string> Trail = new List<string>();
        }
        static readonly List<CrabRunner> crabRunners = new List<CrabRunner>();
        static readonly List<string> crabRunNotes = new List<string>();
        static int crabRunSamples;
        static float crabRunAheadSum, crabRunAheadMost, crabRunOutMost, crabRunFeetLow, crabRunFeetHigh, crabRunFeetSum, crabRunBeachLow, crabRunBeachHigh, crabRunBeachSum, crabRunLeanMost, crabRunSpeedSum;
        static string crabRunStanding = "";
        static bool crabRunHeld;
        const float RunLane = -.55f, RunFrom = 3.2f, RunPast = -1.2f, RunLead = 1.15f;
        // 12-22 3rd (the coordinator): a run with RM_CRAB_HZ=120 steps the physics at the game's rate (PhysicsProfile in the
        // course scenes: 120 Hz, 24 solver iterations) instead of the scene's 50 Hz, for the crab's numbers; put back at the end.
        static float crabHzStep = -1f;
        static int crabHzIterations, crabHzVelocityIterations;

        static void CrabPhysicsRate()
        {
            CrabPhysicsBack();
            if (!int.TryParse(Environment.GetEnvironmentVariable("RM_CRAB_HZ"), out int hz) || hz <= 0) return;
            crabHzStep = Time.fixedDeltaTime;
            crabHzIterations = Physics.defaultSolverIterations;
            crabHzVelocityIterations = Physics.defaultSolverVelocityIterations;
            Time.fixedDeltaTime = 1f / hz;
            Physics.defaultSolverIterations = 24;
            Physics.defaultSolverVelocityIterations = 6;
            Log("      the physics at " + hz + " Hz for this run (RM_CRAB_HZ, 24 solver iterations; the scene's " + F(1f / crabHzStep) + " Hz put back at the end)");
        }

        static void CrabPhysicsBack()
        {
            if (crabHzStep <= 0f) return;
            Time.fixedDeltaTime = crabHzStep;
            Physics.defaultSolverIterations = crabHzIterations;
            Physics.defaultSolverVelocityIterations = crabHzVelocityIterations;
            crabHzStep = -1f;
        }

        static void CrabRunPlan()
        {
            CrabRunGone();
            var three = Array.Find(placed.GetComponentsInChildren<BeachCrab>(), x => x.Index == 3);
            if (three == null) { crabRunNotes.Add("no crab 3"); return; }
            double now = three.Clock, cycle = Math.Floor(now / T.CrabCycle) * T.CrabCycle;
            void Plan(string mode, double shut)
            {
                float middle = T.CrabMiddleR(3) + T.CrabShift(shut);
                var r = new CrabRunner { Mode = mode, Shut = shut, Start = shut - RunLead, Lane = middle + RunLane };
                r.Strip = new GripStrip { Prefix = "rm_play_crab_" + mode, Who = "the pawn running at the file (" + mode + ")", One = () => r.One, Throws = () => r.Throws, Extra = b => CrabRunNow(r, b), From = r.Start - .5 };
                crabRunners.Add(r);
                Log("      a real pawn to run at crab 3 (" + mode + "): its lane r " + F(r.Lane) + ", off at clock " + F((float)r.Start) + " s for the jaws to close about " + F((float)shut) + " s (crab 3's middle then at r " + F(middle) + ")");
            }
            // crab 3 going out (its middle r 48.25 + the file's shift), then coming back, then going out again (the frames held)
            Plan("jump", now + 1.9);
            Plan("dodge", cycle + 9.0);
            Plan("run", cycle + 11.2);
            WaterZone.Touched -= CrabRunDips;
            WaterZone.Touched += CrabRunDips;
        }

        static void CrabRunGone()
        {
            WaterZone.Touched -= CrabRunDips;
            foreach (var r in crabRunners) if (r.Go != null) Object.Destroy(r.Go);
            crabRunners.Clear();
            crabRunNotes.Clear();
            crabRunSamples = 0;
            crabRunAheadSum = crabRunAheadMost = crabRunOutMost = crabRunFeetSum = crabRunBeachSum = crabRunLeanMost = crabRunSpeedSum = 0f;
            crabRunFeetLow = crabRunBeachLow = float.MaxValue;
            crabRunFeetHigh = crabRunBeachHigh = float.MinValue;
            crabRunStanding = "";
            if (crabRunHeld) { crabRunHeld = false; GripTimeBack(); }
        }

        static void CrabRunDips(ICharacterDriver driver, WaterZone zone, Collider first)
        {
            if (driver == null || zone == null || !zone.name.StartsWith("RM pond", StringComparison.Ordinal)) return;
            foreach (var r in crabRunners)
            {
                if (r.Wet || double.IsNaN(r.LetAt) || !ReferenceEquals(driver, r.Driver)) continue;
                r.Wet = true;
                var crab = placed != null ? placed.GetComponentInChildren<BeachCrab>() : null;
                Vector3 at = zoo.InverseTransformPoint(first != null ? first.transform.position : r.One.LaunchFrom), to = crab != null ? zoo.InverseTransformPoint(crab.ThrowTo) : at;
                crabRunNotes.Add(r.Mode + ": into the pond's water " + F((float)(ObstacleClock.Now - r.LetAt)) + " s after the throw, " + F(new Vector2(at.x - to.x, at.z - to.z).magnitude) + " m off level from where it was aimed");
                Log("      the running pawn " + crabRunNotes[crabRunNotes.Count - 1]);
            }
        }

        static void CrabRunPut(CrabRunner r, Quaternion fileTurn)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrabRealPath);
            if (prefab == null) { crabRunNotes.Add(r.Mode + ": no real pawn at " + CrabRealPath); return; }
            Vector3 feet = T.P(T.CrabB, r.Lane, T.L2) + fileTurn * V(RunFrom, 0f, 0f);
            r.Way = zoo.TransformDirection(fileTurn * Vector3.left);
            r.Way.y = 0f;
            r.Way.Normalize();
            r.Beach = zoo.TransformPoint(feet).y;
            r.Go = Object.Instantiate(prefab, zoo.TransformPoint(feet), Quaternion.LookRotation(r.Way));
            r.Go.name = "R1121 real pawn running at the crab file (" + r.Mode + ")";
            r.Driver = r.Go.GetComponentInChildren<ICharacterDriver>();
            r.One = r.Driver as ILaunchable;
            if (r.One == null) r.One = r.Go.GetComponentInChildren<ILaunchable>();
            if (r.Driver == null || r.One == null || r.Driver.FollowTarget == null)
            {
                crabRunNotes.Add(r.Mode + ": no driver on the real pawn");
                Object.Destroy(r.Go);
                r.Go = null;
                return;
            }
            if (r.Driver is ITeamAssignable member) member.AssignTeam(0);
            r.Driver.SetCommand(default);
            Transform hips = r.Driver.FollowTarget, head = hips.parent != null ? hips.parent.Find("Head") : null;
            r.Hips = hips.GetComponent<Rigidbody>();
            r.Head = head != null ? head.GetComponent<Rigidbody>() : null;
        }

        // Each frame: the running pawns put down, sent off, their neck while they run, the shut on them, their pictures.
        static void CrabRunSample(BeachCrab[] crabs, bool drawn)
        {
            if (crabRunners.Count == 0 || zoo == null) return;
            double inPlay = Time.timeAsDouble - placedAt;
            var fileTurn = Quaternion.Euler(0f, T.CrabB, 0f);
            var three = Array.Find(crabs, x => x.Index == 3);
            double now = three != null ? three.Clock : ObstacleClock.Now;
            double stepped = Time.timeAsDouble - Time.fixedTimeAsDouble - Time.fixedDeltaTime;
            bool live = false;
            foreach (var r in crabRunners)
            {
                if (r.Done) continue;
                if (r.Go == null)
                {
                    if (!double.IsNaN(r.EndAt)) { r.Done = true; continue; }
                    if (now < r.Start - .8) continue;
                    if (inPlay > Watch - 1.5) { r.Done = true; crabRunNotes.Add(r.Mode + ": not run (too late)"); continue; }
                    CrabRunPut(r, fileTurn);
                    if (r.Go == null) { r.Done = true; continue; }
                }
                live = true;
                BeachCrab by = null;
                foreach (var bc in crabs) if (bc.Does != BeachCrab.Act.Walk && ReferenceEquals(bc.Aimed, r.One)) { by = bc; break; }
                if (by != null && by.Does == BeachCrab.Act.Strike && double.IsNaN(r.StruckAt)) r.StruckAt = by.DoesAt;
                bool held = by != null && ReferenceEquals(by.Held, r.One);
                if (by != null && double.IsNaN(r.ShutAt) && (by.Does == BeachCrab.Act.Lift || by.Does == BeachCrab.Act.Miss))
                {
                    r.ShutAt = by.DoesAt;
                    r.Caught = held;
                    CrabRunShut(r, by, stepped);
                }
                if (r.Caught && !held && double.IsNaN(r.LetAt))
                {
                    r.LetAt = ObstacleClock.Now;
                    r.Throws++;
                    r.TrailAt = r.LetAt - .25;
                }
                // its flight after the throw: its hips every 0.25 s (the file's frame of its lane: x before the file, z out)
                if (!double.IsNaN(r.LetAt) && !r.Wet && ObstacleClock.Now - r.TrailAt >= .25 && r.Hips != null)
                {
                    r.TrailAt = ObstacleClock.Now;
                    Vector3 q = Quaternion.Inverse(fileTurn) * (zoo.InverseTransformPoint(r.Hips.position) - T.P(T.CrabB, r.Lane, T.L2));
                    r.Trail.Add(F((float)(r.TrailAt - r.LetAt)) + " s " + q.ToString("0.0"));
                }
                // its command: stands until it is off, runs on its lane, stops past the file; the dodge turns back
                Vector3 feet = r.One.LaunchFrom;
                float x = (Quaternion.Inverse(fileTurn) * (zoo.InverseTransformPoint(feet) - T.P(T.CrabB, r.Lane, T.L2))).x;
                double since = now - r.StruckAt;
                Vector3 move = Vector3.zero;
                bool jump = false;
                if (!held && double.IsNaN(r.LetAt) && now >= r.Start)
                {
                    move = r.Way;
                    if (r.Mode == "dodge" && since >= .2) move = since < 1.0 ? -r.Way : Vector3.zero;
                    if (r.Mode == "jump" && since >= .15 && !r.Jumped) { jump = true; r.Jumped = true; }
                    if (x < RunPast) move = Vector3.zero;
                }
                if (!held) r.Driver.SetCommand(new CharacterCommand { Move = move, Jump = jump });
                // its neck from its feet's line: standing just before it is off, and while it runs on before a strike at it
                Vector3 v = r.Hips != null ? r.Hips.linearVelocity : Vector3.zero;
                v.y = 0f;
                // (running on until the jaws close: the run's and the jump's before it jumps; the dodge's until it turns)
                if (!held && double.IsNaN(r.ShutAt) && !r.Jumped && !(r.Mode == "dodge" && since >= .2) && r.Hips != null)
                {
                    Vector3 neck = CrabGrip.Neck(r.One, out Vector3 up), d = neck - feet;
                    float ahead = Vector3.Dot(new Vector3(d.x, 0f, d.z), r.Way), off = new Vector2(d.x, d.z).magnitude, lean = Vector3.Angle(up, Vector3.up);
                    if (!r.Stood && now < r.Start && now >= r.Start - .15 && crabRunStanding.Length == 0)
                    {
                        r.Stood = true;
                        crabRunStanding = "standing: its neck " + F(d.y) + " m over its feet, " + F(neck.y - r.Beach) + " m over the beach, " + F(off) + " m off its feet's line, its body leaning " + F(lean) + " deg";
                    }
                    if (now >= r.Start && v.magnitude >= 2f)
                    {
                        crabRunSamples++;
                        crabRunSpeedSum += v.magnitude;
                        crabRunAheadSum += ahead;
                        crabRunAheadMost = Mathf.Max(crabRunAheadMost, ahead);
                        crabRunOutMost = Mathf.Max(crabRunOutMost, off);
                        crabRunFeetLow = Mathf.Min(crabRunFeetLow, d.y);
                        crabRunFeetHigh = Mathf.Max(crabRunFeetHigh, d.y);
                        crabRunFeetSum += d.y;
                        crabRunBeachLow = Mathf.Min(crabRunBeachLow, neck.y - r.Beach);
                        crabRunBeachHigh = Mathf.Max(crabRunBeachHigh, neck.y - r.Beach);
                        crabRunBeachSum += neck.y - r.Beach;
                        crabRunLeanMost = Mathf.Max(crabRunLeanMost, lean);
                    }
                }
                // its pictures (the frames held; not while the crabs' gestures are held for the chorus / spar)
                if (drawn && r.Strip != null && !r.Strip.Done)
                {
                    GripStripStep(r.Strip, crabs);
                    if (r.Strip.Stage == 1 && !r.Shifted && r.Strip.Crab != null)
                    {
                        // the camera on where the jaws will close: on by its run's lead
                        r.Shifted = true;
                        float left = Mathf.Max(0f, (float)(r.Strip.At + CrabGrip.StrikeT - r.Strip.Crab.Clock));
                        Vector3 lead = zoo.InverseTransformVector(Vector3.ClampMagnitude(v * left, CrabGrip.LeadMost));
                        if (r.Mode == "dodge") lead *= .5f;
                        r.Strip.Eye += lead;
                        r.Strip.Look += lead;
                        r.Strip.Top += lead;
                    }
                }
                // taken away: once in the pond (or 3 s after the throw), 1.6 s after a miss, 2.5 s after it should have been struck
                if (double.IsNaN(r.EndAt))
                {
                    bool late = !double.IsNaN(r.LetAt) && ObstacleClock.Now - r.LetAt > 3.0;
                    if ((r.Wet || late) && !r.Shot && r.Strip != null && r.Hips != null && drawn)
                    {
                        // where it came down, from over it on the crab's side
                        r.Shot = true;
                        Vector3 at = zoo.InverseTransformPoint(r.Hips.position), c = r.Strip.Crab != null ? zoo.InverseTransformPoint(r.Strip.Crab.transform.position) : at + Vector3.forward, away = at - c;
                        away.y = 0f;
                        away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
                        var cam = new GameObject("Crab running pawn camera").AddComponent<Camera>();
                        try { PlayShot(cam, "rm_play_crab_" + r.Mode + "_9_landed", at - away * 2.5f + Vector3.up * 3.5f, at, 50f); }
                        finally { Object.Destroy(cam.gameObject); }
                    }
                    if (r.Wet) r.EndAt = now;
                    else if (late)
                    {
                        r.EndAt = now;
                        var crab = placed.GetComponentInChildren<BeachCrab>();
                        Vector3 to = crab != null ? Quaternion.Inverse(fileTurn) * (zoo.InverseTransformPoint(crab.ThrowTo) - T.P(T.CrabB, r.Lane, T.L2)) : Vector3.zero;
                        crabRunNotes.Add(r.Mode + ": not in the pond 3 s after the throw (aimed " + to.ToString("0.0") + " in its lane's frame; its hips " + string.Join(", ", r.Trail) + ")");
                    }
                    else if (!double.IsNaN(r.ShutAt) && !r.Caught) r.EndAt = r.ShutAt + 1.6;
                    else if (double.IsNaN(r.StruckAt) && now > r.Shut + 2.5) { r.EndAt = now; crabRunNotes.Add(r.Mode + ": no strike at it (passed the file at x " + F(x) + ")"); }
                }
                if (!double.IsNaN(r.EndAt) && now >= r.EndAt && !held && (r.Strip == null || r.Strip.Stage == 0))
                {
                    Object.Destroy(r.Go);
                    r.Go = null;
                    r.Done = true;
                }
            }
            if (live && inPlay < Watch - .3)
            {
                if (gripMaxDelta < 0f)
                {
                    gripMaxDelta = Time.maximumDeltaTime;
                    Time.maximumDeltaTime = 1f / 60f;
                }
                crabRunHeld = true;
            }
            else if (crabRunHeld)
            {
                crabRunHeld = false;
                if (!gripArmed || inPlay > Watch - .3) GripTimeBack();
            }
        }

        // The shut on a running pawn: where its neck was (its bodies' last step, put back to the shut by their speed) against
        // the grip point; and what the old rule (the line up from its feet, the grip point 0.52 - 0.64 m over them) said.
        static void CrabRunShut(CrabRunner r, BeachCrab by, double stepped)
        {
            float back = (float)(by.Clock - stepped - by.DoesAt);
            Vector3 g = by.GripAt(by.DoesAt), neck = CrabGrip.Neck(r.One, out Vector3 up), feet = r.One.LaunchFrom;
            Vector3 hips = r.Hips != null ? r.Hips.position : r.Driver.FollowTarget.position;
            if (back > 0f && back < .1f)
            {
                Vector3 vNeck = r.Head != null ? r.Head.linearVelocity : Vector3.zero, vHips = r.Hips != null ? r.Hips.linearVelocity : Vector3.zero;
                neck -= vNeck * back;
                feet -= vHips * back;
                hips -= vHips * back;
            }
            Vector3 d = g - neck, lvl = neck - feet;
            float along = Vector3.Dot(d, up), across = (d - up * along).magnitude;
            if (r.Caught) { across = by.LastGripOff; along = by.LastGripAlong; }
            float oldOff = new Vector2(g.x - feet.x, g.z - feet.z).magnitude, oldUp = g.y - feet.y;
            bool oldCaught = oldOff <= CrabGrip.GripR && oldUp >= .52f && oldUp <= .64f;
            string s = r.Mode + ": crab " + by.Index + " " + by.Clip + " shut at clock " + F((float)by.DoesAt) + " s (seen " + F(back) + " s on, put back by their speed): " + (r.Caught ? "caught" : "missed")
                + "; the grip point " + F(across) + " m from its neck across its body, " + F(along) + " m along it, " + F(g.y - r.Beach) + " m over the beach (the arm raised " + F(by.RaiseAt(by.DoesAt)) + " deg); its neck " + F(neck.y - r.Beach) + " m over the beach, "
                + F(Vector3.Dot(new Vector3(lvl.x, 0f, lvl.z), r.Way)) + " m ahead of its feet's line (" + F(new Vector2(lvl.x, lvl.z).magnitude) + " m off it), its body leaning " + F(Vector3.Angle(up, Vector3.up)) + " deg"
                + "; its hips " + F(hips.y - r.Beach) + " m over the beach (standing 0.232), its feet (LaunchFrom) " + F(feet.y - r.Beach) + " m (standing -0.024)"
                + "; the old rule (its feet's line): " + F(oldOff) + " m off, " + F(oldUp) + " m up - " + (oldCaught ? "caught" : "missed") + (oldCaught != r.Caught ? " (differs)" : "")
                + (r.Mode == "jump" ? (r.Jumped ? "; it jumped " + F((float)(by.DoesAt - r.StruckAt - .15)) + " s before" : "; it had not jumped") : "")
                + "; its run " + F((r.Hips != null ? Vector3.ProjectOnPlane(r.Hips.linearVelocity, Vector3.up).magnitude : 0f)) + " m/s";
            crabRunNotes.Add(s);
            Log("      the running pawn " + s);
        }

        // a running pawn now, for its strip's lines: its neck against its feet's line and the grip point
        static string CrabRunNow(CrabRunner r, BeachCrab crab)
        {
            if (r.One == null || r.One is Object o && o == null) return "";
            Vector3 neck = CrabGrip.Neck(r.One, out Vector3 up), feet = r.One.LaunchFrom, lvl = neck - feet;
            string s = "its neck " + F(neck.y - r.Beach) + " m over the beach, " + F(Vector3.Dot(new Vector3(lvl.x, 0f, lvl.z), r.Way)) + " m ahead of its feet's line";
            if (crab.Does != BeachCrab.Act.Walk)
            {
                Vector3 d = crab.GripAt(crab.Clock) - neck;
                float along = Vector3.Dot(d, up);
                s += "; the grip point " + F((d - up * along).magnitude) + " m from it across, " + F(along) + " m along";
            }
            return s;
        }

        static string CrabRunSummary()
        {
            if (crabRunSamples == 0) return "no running samples" + (crabRunStanding.Length > 0 ? "; " + crabRunStanding : "");
            float n = crabRunSamples;
            return crabRunSamples + " frames running (" + F(crabRunSpeedSum / n) + " m/s on average): its neck ahead of its feet's line " + F(crabRunAheadSum / n) + " m on average, at most " + F(crabRunAheadMost)
                + " m (off it at most " + F(crabRunOutMost) + " m), " + F(crabRunFeetLow) + " .. " + F(crabRunFeetHigh) + " m over its feet (" + F(crabRunFeetSum / n) + " on average), " + F(crabRunBeachLow) + " .. " + F(crabRunBeachHigh)
                + " m over the beach (" + F(crabRunBeachSum / n) + " on average), its body leaning at most " + F(crabRunLeanMost) + " deg; " + crabRunStanding;
        }

        // Each frame: the claws' bones against the grip table where a grip clip is drawn without a blend (dactyl head J,
        // propodus head E, in the crab's frame), every shut, the real pawn, and the grip's pictures.
        static void CrabGripSample()
        {
            if (zoo == null) return;
            // while the chorus / spar pictures hold the crabs' drawn gestures (CheckQuiet) no grip is drawn: the bones and the
            // strips wait, but the device still grips, so its shuts and the real pawn are followed all the same
            bool drawn = !CrabMotion.CheckQuiet;
            if (drawn) foreach (var cm in zoo.GetComponentsInChildren<CrabMotion>())
            {
                var beach = cm.GetComponentInParent<BeachCrab>();
                string clip = cm.PosedGrip;
                if (beach == null || clip == null) continue;
                string side = clip.Contains("_L_") ? "l" : "r";
                double u = cm.PosedAt - cm.PosedGripAt;
                foreach (var (bone, part) in new[] { ("claw_dactyl_", CrabGrip.Part.J), ("claw_propodus_", CrabGrip.Part.E) })
                {
                    var b = cm.Bone(bone + side);
                    if (b == null) continue;
                    Vector3 raised = CrabGrip.Raised(CrabGrip.Table(clip, u, part), side == "l" ? 0 : 1, beach.Reach, cm.PosedRaise);
                    Vector3 want = CrabGrip.Turned(CrabGrip.Swayed(beach.Index, cm.PosedAt, raised), cm.PosedYaw) + cm.PosedLunge;
                    float off = (cm.InCrab(b.position) - want).magnitude;
                    gripBoneSamples++;
                    if (Mathf.Abs(cm.PosedRaise) > gripBoneRaise) gripBoneRaise = Mathf.Abs(cm.PosedRaise);
                    if (off > gripBoneOff)
                    {
                        gripBoneOff = off;
                        gripBoneWorst = "crab " + beach.Index + " " + clip + " " + F((float)u) + " s, " + bone + side;
                    }
                }
            }
            var crabs = zoo.GetComponentsInChildren<BeachCrab>();
            double stepBack = Time.timeAsDouble - Time.fixedTimeAsDouble - Time.fixedDeltaTime;
            foreach (var bc in crabs)
            {
                // the stand-in hangs where the claw puts it, by the same reading of the physics' last step as the real pawn's
                if (crabPawn != null && ReferenceEquals(bc.Held, crabPawn))
                    gripStandFollow = Mathf.Max(gripStandFollow, (crabPawn.transform.position - bc.HangAt(bc.Clock - stepBack)).magnitude);
                gripCaught.TryGetValue(bc, out int had);
                if (bc.Catches > had && bc.Held != null) gripShuts.Add((bc.Index, bc.Held, bc.LastGripOff, bc.LastGripAbove, bc.Clock));
                gripCaught[bc] = bc.Catches;
            }
            CrabRealSample(crabs);
            CrabRunSample(crabs, drawn);
            if (!drawn || gripStrips.Count == 0) return;
            double inPlay = Time.timeAsDouble - placedAt;
            if (inPlay > Watch - .3 || gripStrips.TrueForAll(s => s.Done) && !crabRunHeld)
            {
                GripTimeBack();
                return;
            }
            // The strips wait for crab 1's (and crab 2's) third strike (clock about 10.5 s: the same pass as their first, at
            // the Play's start), and meanwhile no frame moves the scene on more than 1/60 s (a picture takes a few tenths of a
            // second, which would leave the strip's moments behind): armed from 8 s in.
            if (inPlay < GripArm) return;
            if (!gripArmed)
            {
                gripArmed = true;
                if (gripMaxDelta < 0f) gripMaxDelta = Time.maximumDeltaTime;
                Time.maximumDeltaTime = 1f / 60f;
                gripArmedAt = ObstacleClock.Now;
            }
            foreach (var s in gripStrips) GripStripStep(s, crabs);
        }

        static void GripStripStep(GripStrip s, BeachCrab[] crabs)
        {
            if (s.Done) return;
            var one = s.One();
            if (one == null || one is Object o && o == null)
            {
                s.Runs = 2;
                return;
            }
            if (s.Stage == 0)
            {
                foreach (var beach in crabs)
                {
                    if (beach.Does != BeachCrab.Act.Strike || !ReferenceEquals(beach.Aimed, one) || beach.DoesAt < (double.IsNaN(s.From) ? gripArmedAt : s.From)) continue;
                    s.Crab = beach;
                    s.At = beach.DoesAt;
                    s.Stage = 1;
                    s.Shot = 0;
                    // a fixed camera for the strip, low before the crab and to the pawn's side, from the first of a few
                    // places with a clear line (no other animal's bone within 0.45 m of it, no small thing's box on it); and
                    // one over the pawn, a little toward the crab, for the shut from above
                    Vector3 c = zoo.InverseTransformPoint(beach.transform.position), feet = zoo.InverseTransformPoint(one.LaunchFrom);
                    Vector3 claws = zoo.InverseTransformDirection(beach.transform.right);
                    Vector3 way = feet - c;
                    way.y = 0f;
                    way.Normalize();
                    Vector3 across = Vector3.Cross(Vector3.up, way);
                    if (Vector3.Dot(across, claws) < 0f) across = -across;
                    s.Look = feet + Vector3.up * .6f - way * .25f;
                    s.Top = feet + Vector3.up * 2.8f - way * .5f;
                    var blocked = new List<string>();
                    s.Eye = Vector3.zero;
                    var skip = (one as Component) != null ? ((Component)one).transform : null;
                    foreach (var t in GripEyes)
                    {
                        Vector3 eye = feet + across * t.x + way * t.y + Vector3.up * t.z;
                        string by = GripBlocked(zoo.TransformPoint(eye), zoo.TransformPoint(s.Look), beach, skip);
                        if (by == null) { s.Eye = eye; break; }
                        blocked.Add(t.ToString("0.0") + " by " + by);
                    }
                    if (s.Eye == Vector3.zero) s.Eye = feet + across * GripEyes[0].x + way * GripEyes[0].y + Vector3.up * GripEyes[0].z;
                    Log("      crab " + beach.Index + " strikes at " + s.Who + " (clock " + F((float)s.At) + " s): " + beach.Clip + ", turned " + F(beach.YawAt(s.At + CrabGrip.StrikeT))
                        + " deg, stepping " + F(beach.LungeAt(s.At + CrabGrip.StrikeT).magnitude) + " m; the camera " + (blocked.Count > 0 ? "after " + string.Join(", ", blocked) : "at its first place")
                        + " (frames held to 1/60 s from clock " + F((float)gripArmedAt) + " s)");
                    break;
                }
                return;
            }
            if (s.Crab == null || s.Shot >= GripMoments.Length)
            {
                s.Stage = 0;
                s.Runs += s.Throws() > 0 ? 2 : 1;   // a second strip only after a miss
                return;
            }
            var (at, name) = GripMoments[s.Shot];
            if (s.Crab.Clock < s.At + at) return;
            string shot = s.Prefix + (s.Runs > 0 ? "2" : "") + "_" + (s.Shot + 1) + "_" + name;
            var cam = new GameObject("Crab grip camera").AddComponent<Camera>();
            try
            {
                PlayShot(cam, shot, s.Eye, s.Look, 50f);
                if (name == "shut") PlayShot(cam, s.Prefix + (s.Runs > 0 ? "2" : "") + "_" + (s.Shot + 1) + "t_shut_top", s.Top, s.Look, 40f);
            }
            finally { Object.Destroy(cam.gameObject); }
            Vector3 g = s.Crab.Does != BeachCrab.Act.Walk ? s.Crab.ClawLocal(s.Crab.Clock, CrabGrip.Part.G) : Vector3.zero;
            Vector3 mid = Quaternion.Inverse(s.Crab.transform.rotation) * (one.LaunchFrom - s.Crab.transform.position);
            string extra = s.Extra != null ? s.Extra(s.Crab) : "";
            Log("      " + shot + ": " + F((float)(s.Crab.Clock - s.At)) + " s after the strike began, crab " + s.Crab.Index + " " + s.Crab.Does + " " + (s.Crab.Clip ?? "walk") + " "
                + F((float)(s.Crab.Clock - s.Crab.DoesAt)) + " s in, turned " + F(s.Crab.YawAt(s.Crab.Clock)) + " deg, stepped " + F(s.Crab.LungeAt(s.Crab.Clock).magnitude) + " m; grip point " + g.ToString("0.00")
                + ", " + s.Who + ": feet " + mid.ToString("0.00") + " (its frame), held " + (ReferenceEquals(s.Crab.Held, one) ? "yes" : "no") + ", throws " + s.Throws() + (extra.Length > 0 ? "; " + extra : ""));
            s.Shot++;
        }

        // the frames' longest step back as it was
        static void GripTimeBack()
        {
            if (gripMaxDelta < 0f) return;
            Time.maximumDeltaTime = gripMaxDelta;
            gripMaxDelta = -1f;
        }

        // what is on the line from the eye to 0.5 m short of the look point: another animal's bone within 0.45 m of it, or a
        // small thing's (under 4 m) box; null if nothing
        static string GripBlocked(Vector3 eye, Vector3 look, BeachCrab beach, Transform skip)
        {
            Vector3 to = look - (look - eye).normalized * .5f;
            foreach (var r in placed.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.transform.IsChildOf(beach.transform) || skip != null && r.transform.IsChildOf(skip)) continue;
                if (r is SkinnedMeshRenderer skin)
                {
                    foreach (var bone in skin.bones)
                    {
                        if (bone == null) continue;
                        Vector3 ab = to - eye;
                        float s = Mathf.Clamp01(Vector3.Dot(bone.position - eye, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                        if (Vector3.Distance(eye + ab * s, bone.position) < .45f) return r.name + " " + bone.name;
                    }
                    continue;
                }
                var box = r.bounds;
                if (box.size.x > 4f || box.size.y > 4f || box.size.z > 4f) continue;
                for (int i = 0; i <= 12; i++)
                    if (box.Contains(Vector3.Lerp(eye, to, i / 12f))) return r.name;
            }
            return null;
        }

        static void CrabShots()
        {
            CrabGripSample();
            double real = Time.timeAsDouble;
            if (real < crabNext || crabStage > 3) return;
            var crabs = new List<CrabMotion>(placed.GetComponentsInChildren<CrabMotion>());
            crabs.Sort((a, b) => a.Index.CompareTo(b.Index));
            if (crabs.Count != 4) { crabStage = 7; return; }
            double clock = ObstacleClock.Now;
            switch (crabStage)
            {
                case 0:
                case 2:
                    if (real - placedAt < 6.0 || gripStrips.Exists(s => s.Stage == 1)) return;   // after the grip's pictures (they draw its acts)
                    bool chorus = crabStage == 0;
                    CrabMotion.CheckShift = 0.0;
                    if (FindCrabMoment(chorus, clock, out double when, out string what))
                    {
                        CrabMotion.CheckShift = when - clock - CrabSettle;   // the picture is taken CrabSettle on
                        CrabMotion.CheckQuiet = true;
                        Log("      crabs: the next " + (chorus ? "chorus" : "spar") + " " + F((float)(when - clock)) + " s on (" + what + ")");
                        crabStage++;
                    }
                    else
                    {
                        Log("      crabs: no " + (chorus ? "chorus" : "spar") + " in the next 4000 cycles");
                        crabStage += 2;
                        if (crabStage > 3) CrabMotion.CheckQuiet = false;
                    }
                    crabNext = real + CrabSettle;
                    return;
                default:
                {
                    string name = crabStage == 1 ? "chorus" : "spar";
                    Vector3 mid = Vector3.zero;
                    foreach (var cm in crabs) mid += zoo.InverseTransformPoint(cm.transform.position);
                    mid /= crabs.Count;
                    Vector3 file = zoo.InverseTransformPoint(crabs[3].transform.position) - zoo.InverseTransformPoint(crabs[0].transform.position);
                    file.y = 0f;
                    // from before them (their claws' way), off crab 0's end, looking down the file
                    var body0 = crabs[0].GetComponentInParent<BeachCrab>();
                    Vector3 claws = body0 != null ? zoo.InverseTransformDirection(body0.transform.right) : Vector3.right;
                    claws.y = 0f;
                    claws.Normalize();
                    Vector3 end0 = zoo.InverseTransformPoint(crabs[0].transform.position);
                    var cam = new GameObject("Crab camera").AddComponent<Camera>();
                    if (name == "spar")
                    {
                        // the pair close, from before them
                        Vector3 a2 = zoo.InverseTransformPoint(crabs[sparA].transform.position), b2 = zoo.InverseTransformPoint(crabs[sparA + 1].transform.position);
                        Vector3 pair = (a2 + b2) * .5f;
                        try { PlayShot(cam, "rm_play_crab_spar", pair + claws * 4.2f + Vector3.up * 1.8f, pair + Vector3.up * .4f, 60f); }
                        finally { Object.Destroy(cam.gameObject); }
                    }
                    else
                    try { PlayShot(cam, "rm_play_crab_" + name, end0 - file.normalized * 3f + claws * 3.2f + Vector3.up * 2.6f, mid + Vector3.up * .3f, 60f); }
                    finally { Object.Destroy(cam.gameObject); }
                    var now = new List<string>();
                    foreach (var cm in crabs) now.Add("crab " + cm.Index + " " + cm.Now);
                    Log("      " + name + ": " + string.Join(", ", now));
                    crabStage++;
                    if (crabStage > 3)
                    {
                        CrabMotion.CheckShift = 0.0;
                        CrabMotion.CheckQuiet = false;
                    }
                    crabNext = real + .1;
                    return;
                }
            }
        }

        // the next chorus (all four in one slot, all still playing) or spar (two neighbours together): when (clock), what
        static bool FindCrabMoment(bool chorus, double clock, out double when, out string what)
        {
            when = 0.0;
            what = null;
            var probe = placed.GetComponentInChildren<CrabMotion>();
            int n0 = (int)Math.Floor(clock / T.CrabCycle);
            var names = new string[4];
            var starts = new double[4];
            for (int n = n0 + 1; n < n0 + 4000; n++)
                for (int slot = 0; slot < 2; slot++)
                {
                    int got = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        names[k] = CrabMotion.GestureOf(k, n, slot, out starts[k]);
                        if (names[k] != null) got++;
                    }
                    if (chorus)
                    {
                        if (got < 4) continue;
                        double from = double.MinValue, to = double.MaxValue;
                        for (int k = 0; k < 4; k++)
                        {
                            from = Math.Max(from, starts[k]);
                            to = Math.Min(to, starts[k] + probe.ClipLength(names[k]));
                        }
                        if (to - from < .5) continue;
                        when = n * (double)T.CrabCycle + (from + to) * .5;
                        what = string.Join(", ", names);
                        return true;
                    }
                    for (int k = 0; k < 3; k++)
                        if (names[k] != null && names[k + 1] != null && names[k].StartsWith("AN_Crab_Spar") && names[k + 1].StartsWith("AN_Crab_Spar")
                            && Math.Abs(starts[k] - starts[k + 1]) < 1e-9)
                        {
                            when = n * (double)T.CrabCycle + starts[k] + probe.ClipLength(names[k]) * .45;
                            what = "crabs " + k + " and " + (k + 1) + ": " + names[k] + ", " + names[k + 1];
                            sparA = k;
                            return true;
                        }
                }
            return false;
        }

        // 12-22 (R1121, the elephants changed - the user "코끼리는 4마리로 줄이고 플레이어를 따라가는 추적을 넣은 뒤, 휘두르는게
        // 아니라 코로 잡고 코로 감싸면서 돌릴거야"): the south-west elephant walking after its stand-in, turning, and its catch
        // pictured at its moments (the coil, held before its eyes, the unwind, spun down); the north-east one's empty coil;
        // where the caught one is set down; the ears' gap between elephants; the giraffe's eating pictured at its moments.
        // frame by frame (P38): the fastest a bone may move (m/s) or turn (deg/s) between two poses by its clock, the body's
        // fastest walk, turn and change of speed (the device's own: 1.2 m/s, 50 deg/s, 1.7 m/s2 - room for the frames' spread)
        // (the unwind whips the trunk's tip round: 260 deg in 0.35 s, 1,139 deg/s at its fastest - a turn, not a pop)
        // a bone faster than the trunk's strike (4.5 m out in 0.45 s, 16 m/s at its fastest), or its speed changing more than
        // EleKickMost between two frames (a jump, not a swing), fails
        const float EleKickMost = 400f;
        const float EleBoneMost = 20f, EleSpinMost = 1440f, EleRootMost = 1.4f, EleRootTurnMost = 60f, EleRootAccelMost = 6f;
        static readonly (float at, string name)[] EleMoments =
            { (T.LockT + .35f, "coil"), (T.LockT + T.LiftT + .12f, "held_stare"), (T.LockT + T.LiftT + T.StareT + .17f, "unwind"), (T.LockT + T.LiftT + T.StareT + T.PullT + .3f, "spun_down") };
        // the empty loop whole before its eyes, the head tilted one way, then the other (12-22: shot from its side, slanted)
        static readonly (float at, string name)[] EleMissMoments = { (T.LockT + .85f, "empty_coil"), (T.LockT + 1.4f, "empty_tilt") };
        // 12-22 판정 맞춤 (R1121, the user "장치 판정 변경하고 남은 점 보완"): each giraffe once, held down between its bites
        // (1.6 - 2.4 s of its cycle): its skin baked (BakeMesh) into a collider of its own, rays straight down along its walk
        // line (the back and the lowered neck, every 0.1 m; the skin's highest across +-0.3 m, as rm_fit_giraffe_floor.py
        // reads it) against the judged floor's top there (its back's and neck's pieces); its mouth's tip against the trough
        // (the grey trough's footprint, the greens 9.3 - 9.8 m up); stand-in pawns on the walk line pictured from the side.
        static readonly float[] girSkinAbove = new float[2], girSkinBelow = new float[2], girMouthOut = new float[2], girMouthY = new float[2];
        static readonly int[] girRays = new int[2];
        static readonly bool[] girFloorDone = new bool[2];

        // The highest point of the given triangles straight over p (x, z), or -infinity.
        static float SkinTopOver(Vector3[] vs, int[] tris, List<int> which, Vector3 p)
        {
            float best = float.NegativeInfinity;
            foreach (int t in which)
            {
                Vector3 a = vs[tris[t]], b = vs[tris[t + 1]], c = vs[tris[t + 2]];
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-9f) continue;
                float u = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / d;
                float w = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / d;
                if (u < 0f || w < 0f || u + w > 1f) continue;
                best = Mathf.Max(best, u * a.y + w * b.y + (1f - u - w) * c.y);
            }
            return best;
        }

        static void GiraffeFloorSample()
        {
            if (steps <= 1)
                for (int i = 0; i < 2; i++) { girFloorDone[i] = false; girRays[i] = 0; girSkinAbove[i] = girSkinBelow[i] = 0f; girMouthOut[i] = girMouthY[i] = float.NaN; }
            if (placed == null || zoo == null) return;
            foreach (var gm in placed.GetComponentsInChildren<GiraffeMotion>())
            {
                int i = gm.Index;
                if (i < 0 || i > 1 || girFloorDone[i] || !gm.Live || gm.Phase < 1.6f || gm.Phase > 2.4f) continue;
                girFloorDone[i] = true;
                SkinnedMeshRenderer skin = null;
                foreach (var r in gm.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (!r.name.Contains("LOD1") && (skin == null || r.sharedMesh != null && skin.sharedMesh != null && r.sharedMesh.vertexCount > skin.sharedMesh.vertexCount)) skin = r;
                if (skin == null) continue;
                // the skin as it is drawn now (BakeMesh), in the zoo's frame; a MeshCollider made from it in Play was never hit,
                // so the skin's top over a point is found from its triangles (straight down)
                var baked = new Mesh();
                skin.BakeMesh(baked, true);
                var vs = baked.vertices;
                var tris = baked.triangles;
                Object.Destroy(baked);
                // BakeMesh's space (with or without the renderer's scale) differs between Unity versions: take the frame whose
                // box matches the drawn one
                var noScale = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                var bakedAt = noScale;
                float bestOff = float.PositiveInfinity;
                foreach (var cand in new[] { noScale, skin.transform.localToWorldMatrix })
                {
                    var box = new Bounds(cand.MultiplyPoint3x4(vs[0]), Vector3.zero);
                    foreach (var v in vs) box.Encapsulate(cand.MultiplyPoint3x4(v));
                    float off = (box.size - skin.bounds.size).magnitude + (box.center - skin.bounds.center).magnitude;
                    if (off < bestOff) { bestOff = off; bakedAt = cand; }
                }
                for (int v = 0; v < vs.Length; v++) vs[v] = zoo.InverseTransformPoint(bakedAt.MultiplyPoint3x4(vs[v]));
                int topCount = 0;
                var topTris = new List<int>();     // the triangles high enough to be the back or the neck
                for (int t = 0; t < tris.Length; t += 3)
                    if (Mathf.Max(vs[tris[t]].y, vs[tris[t + 1]].y, vs[tris[t + 2]].y) > T.L2 - .2f) topTris.Add(t);
                topCount = topTris.Count;
                var line = T.GirNeckLine[i];
                float end = line[line.Length - 1].z;
                for (float a = -T.GirBack + .1f; a <= end - .05f; a += .1f)
                {
                    Vector3 top = T.GirTopAt(i, a);
                    Vector3 across = (a < 0f ? T.GirBodyTurn(i) : T.GirNeckFrame(i)) * Vector3.right;
                    float floorY = float.NegativeInfinity;
                    foreach (var h in Physics.RaycastAll(zoo.TransformPoint(top + Vector3.up * 3f), Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
                        if (h.collider.name == "RM giraffe's back" || h.collider.name == "RM giraffe's neck")
                            floorY = Mathf.Max(floorY, zoo.InverseTransformPoint(h.point).y);
                    float skinY = float.NegativeInfinity;
                    for (int k = -3; k <= 3; k++)
                        skinY = Mathf.Max(skinY, SkinTopOver(vs, tris, topTris, top + across * (k * .1f)));
                    if (float.IsNegativeInfinity(floorY) || float.IsNegativeInfinity(skinY)) continue;
                    girRays[i]++;
                    girSkinAbove[i] = Mathf.Max(girSkinAbove[i], skinY - floorY);
                    girSkinBelow[i] = Mathf.Max(girSkinBelow[i], floorY - skinY);
                }
                // the mouth: in the trough's footprint (the grey trough: 1.2 x 2.2 m, turned PenB0), at its greens
                Vector3 m = zoo.InverseTransformPoint(gm.MouthTip);
                Vector3 d = Quaternion.Inverse(Quaternion.Euler(0f, T.PenB0, 0f)) * (m - T.P(T.PenB0 - .9f, T.NeckR[i], m.y));
                girMouthOut[i] = Mathf.Max(0f, Mathf.Abs(d.x) - .6f) + Mathf.Max(0f, Mathf.Abs(d.z) - 1.1f);
                girMouthY[i] = m.y;
                // the pictures: stand-in pawns (0.8 m, their feet on the judged top) along the walk line, from the side; the mouth
                var marks = new List<GameObject>();
                try
                {
                    var white = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color")) { color = new Color(.95f, .95f, 1f) };
                    if (white.HasProperty("_BaseColor")) white.SetColor("_BaseColor", new Color(.95f, .95f, 1f));
                    for (float a = -3.6f; a <= end - .2f; a += 1.2f)
                    {
                        Vector3 feet = zoo.TransformPoint(T.GirTopAt(i, a));
                        var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        body.transform.position = feet + Vector3.up * .3f;
                        body.transform.localScale = new Vector3(.4f, .3f, .4f);
                        var headBall = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        headBall.transform.position = feet + Vector3.up * .7f;
                        headBall.transform.localScale = Vector3.one * .3f;
                        foreach (var go in new[] { body, headBall })
                        {
                            Object.DestroyImmediate(go.GetComponent<Collider>());
                            go.GetComponent<Renderer>().sharedMaterial = white;
                            marks.Add(go);
                        }
                    }
                    Vector3 mid = T.GirTopAt(i, end * .5f - 1f);
                    Vector3 side = T.GirBodyTurn(i) * (i == 0 ? Vector3.left : Vector3.right);
                    var cam = new GameObject("Giraffe floor camera").AddComponent<Camera>();
                    try
                    {
                        PlayShot(cam, "rm_play_gir_floor_side_" + i, mid + side * 6f + Vector3.up * .6f, mid + Vector3.up * .2f, 55f);
                        Vector3 fwd = T.GirNeckFrame(i) * Vector3.forward;
                        PlayShot(cam, "rm_play_gir_mouth_" + i, m + fwd * 2.2f + side * 1.4f + Vector3.up * 1.1f, m, 50f);
                    }
                    finally { Object.Destroy(cam.gameObject); }
                }
                finally { foreach (var go in marks) Object.Destroy(go); }
                Log("      giraffe " + i + " held down (" + gm.Now + "): skin over the judged floor up to " + F(girSkinAbove[i]) + " m, under it up to " + F(girSkinBelow[i])
                    + " m (" + girRays[i] + " rays, every 0.1 m from the rump to the neck's end; the skin " + vs.Length + " points, " + topCount + " high triangles); its mouth's tip " + F(girMouthY[i]) + " m up, " + F(girMouthOut[i]) + " m outside the trough");
            }
        }

        static readonly (float at, string name, bool far)[] GirMoments =
            { (.6f, "bite", false), (4.6f, "pull", false), (6.3f, "chew", false), (6.4f, "chew_course", true), (9.2f, "stub", false) };
        static readonly HashSet<string> eleShots = new HashSet<string>();
        // 12-22 (the user: "코끼리는 계속 자연스럽게 움직이다가 타겟을 포작하면 자연스럽게 타겟쪽으로 가게 그리고 끝난 후도
        // 자연스럽게 … 프레임별로"): what each followed elephant did the frame before (each change pictured the frame after and,
        // where it can be seen coming, just before); seconds grazed and metres strolled at rest by all of them
        static readonly Dictionary<int, HuntingElephant.Does> eleWas = new Dictionary<int, HuntingElephant.Does>();
        static readonly Dictionary<int, Vector3> eleIdleAt = new Dictionary<int, Vector3>();
        static float eleGrazeT, eleStrollM, eleGrazeBeat, eleStrollBeat;
        static bool eleRestSet;
        static Walker caughtOne, dodger;
        static int dropsSeen;
        // 12-22 a real pawn (a run with RM_ELE_REALPAWN=1; the stand-ins are boxes): a RagdollPawn standing 5 m west of the
        // south-east elephant, caught, wound, lifted, spun and set down by it - is its body inside the coil, untwisted, and
        // on its feet or staggering after (pictures and its hips logged at the catch's moments and after the set-down)
        const string RealPawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        static GameObject realPawn;
        static ICharacterDriver realDriver;
        static double realBackAt = double.NaN, realPlacedAt = double.NaN;
        static bool realHeld;
        static readonly HashSet<string> realShots = new HashSet<string>();
        // 12-22 (the coordinator: "고리 가장자리에 선 폰과 달리는 폰으로 정말 그런지 재 보세요"): RM_ELE_REALMODE picks what the
        // real pawn does as the south-east elephant reaches for it - "centre" stands (the ring's middle), "edge" steps sideways
        // for 0.5 s from the lock (near the ring's edge as it closes), "run" runs sideways from just before the lock on through
        // the close. At the close (the first frame it is Hold or Empty): its neck from the drawn coil's middle (across the
        // coil's axis, along it) and from the ring's middle, caught or not, the trunk's tip fastest through the reach, and
        // pictures from the side and from above.
        static string realMode = "centre";
        static ILaunchable realOne;
        static double realMoveFrom = double.NaN, realMoveTo = double.NaN, realTipWasAt = double.NaN;
        static Vector3 realMoveWay, realTipWas;
        static HuntingElephant.Does realDoingWas = HuntingElephant.Does.Idle;
        static Transform realTrunkTip;
        static float realTipMost;
        static int realCloses;

        static void RealPawnPlace(Transform frame)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RealPawnPath);
            if (prefab == null) { Log("      no real pawn: nothing at " + RealPawnPath); return; }
            realPawn = Object.Instantiate(prefab, frame.TransformPoint(T.ElephantSpot(3) + V(-5f, 0f, 1.5f)), frame.rotation * Quaternion.Euler(0f, 90f, 0f));
            realPawn.name = "R1121 real pawn west of the south-east elephant";
            realPlacedAt = Time.timeAsDouble;
            realDriver = realPawn.GetComponentInChildren<ICharacterDriver>();
            realOne = realDriver as ILaunchable;
            if (realOne == null) realOne = realPawn.GetComponentInChildren<ILaunchable>();
            if (realDriver is ITeamAssignable member) member.AssignTeam(0);
            realDriver?.SetCommand(default);
            string mode = Environment.GetEnvironmentVariable("RM_ELE_REALMODE");
            realMode = mode == "edge" || mode == "run" ? mode : "centre";
            Log("      a real pawn (" + RealPawnPath + ") stands 5 m west of the south-east elephant" + (realDriver == null ? " - no ICharacterDriver on it" : "")
                + "; as it reaches: " + (realMode == "edge" ? "steps sideways 0.5 s from the lock" : realMode == "run" ? "runs sideways from just before the lock on" : "stands"));
        }

        static void RealPawnGone()
        {
            if (realPawn != null) Object.Destroy(realPawn);
            realPawn = null;
            realDriver = null;
            realBackAt = realPlacedAt = double.NaN;
            realHeld = false;
            realShots.Clear();
            realOne = null;
            realMoveFrom = realMoveTo = realTipWasAt = double.NaN;
            realDoingWas = HuntingElephant.Does.Idle;
            realTrunkTip = null;
            realTipMost = 0f;
            realCloses = 0;
        }

        // The real pawn by the south-east elephant: standing 1 s after it is placed; at the catch's moments (the coil, held
        // up, the unwind, spun down) where its hips are against the coil (off its middle across the coil's axis, along it),
        // how far it leans, how high, and a picture from the coil's side; 0.6 s and 1.6 s after the hold ends (let go) the
        // same from its side.
        static void RealPawnSample(HuntingElephant he, ElephantMotion em, float h)
        {
            if (realDriver == null || realDriver.FollowTarget == null || he.Index != 3) return;
            Transform hipsT = realDriver.FollowTarget;
            Vector3 hips = zoo.InverseTransformPoint(hipsT.position);
            float lean = Vector3.Angle(hipsT.up, zoo.up);
            string state = "hips " + F(hips.y) + " m up, leaning " + F(lean) + " deg, facing " + F(Mathf.Atan2(hipsT.forward.x, hipsT.forward.z) * Mathf.Rad2Deg) + " deg";
            Vector3 q = zoo.InverseTransformPoint(he.transform.position), fwd = T.Ahead(he.Yaw), side = Vector3.Cross(Vector3.up, fwd);
            RealPawnClose(he, em);
            if (Time.timeAsDouble - realPlacedAt > 1.0 && realShots.Add("standing"))
            {
                var cam0 = new GameObject("Real pawn camera").AddComponent<Camera>();
                try { PlayShot(cam0, "rm_play_ele_4_real_standing", hips + V(0f, .6f, 0f) + Vector3.Cross(Vector3.up, T.Ahead(he.Yaw)) * 4f, hips + V(0f, .3f, 0f), 45f); }
                finally { Object.Destroy(cam0.gameObject); }
                Log("      the real pawn standing (1 s after it is placed): " + state);
            }
            if (he.Doing == HuntingElephant.Does.Lock && realShots.Add("lock" + he.Locks))
            {
                Vector3 to = he.RingAt - he.At;
                to.y = 0f;
                Log("      the south-east elephant locks on the real pawn " + F(to.magnitude) + " m from its middle, " + F(Mathf.DeltaAngle(he.Yaw, T.YawOf(to))) + " deg off its face");
            }
            if (h >= 0f && !em.Missed && (he.Doing == HuntingElephant.Does.Lock || he.Doing == HuntingElephant.Does.Hold))
            {
                if (he.Doing == HuntingElephant.Does.Hold) realHeld = true;
                foreach (var (at, name) in EleMoments)
                {
                    if (h < at || h > at + .25f || !realShots.Add(name)) continue;
                    Vector3 mid = zoo.InverseTransformPoint(he.transform.parent.TransformPoint(he.CoilCentre(he.Clock)));
                    Vector3 ax = zoo.InverseTransformDirection(em.CoilAxis).normalized, r = hips - mid;
                    float along = Vector3.Dot(r, ax);
                    var cam = new GameObject("Real pawn camera").AddComponent<Camera>();
                    try { PlayShot(cam, "rm_play_ele_4_real_" + name, mid + fwd * 4.5f + side * 4f + Vector3.up * 1.4f, Vector3.Lerp(mid, q + Vector3.up * 2.5f, .3f), 45f); }
                    finally { Object.Destroy(cam.gameObject); }
                    Log("      the real pawn at the catch's " + name + " (" + F(h) + " s): its hips " + F((r - along * ax).magnitude) + " m off the coil's middle across its axis, "
                        + F(along) + " m along it (the axis " + ax.ToString("0.00") + "); " + state + "; the trunk short of the coil by up to " + F(em.Miss) + " m");
                }
            }
            else if (realHeld && double.IsNaN(realBackAt)) realBackAt = Time.timeAsDouble;
            if (double.IsNaN(realBackAt)) return;
            foreach (float after in new[] { .6f, 1.6f })
            {
                string name = "real_set_down_" + (after < 1f ? "a" : "b");
                if (Time.timeAsDouble - realBackAt < after || !realShots.Add(name)) continue;
                var cam = new GameObject("Real pawn camera").AddComponent<Camera>();
                try { PlayShot(cam, "rm_play_ele_4_" + name, hips + side * 4.5f - fwd * 1.5f + Vector3.up * 1.2f, hips, 45f); }
                finally { Object.Destroy(cam.gameObject); }
                Log("      the real pawn " + F(after) + " s after the hold ended (" + he.Doing + "): " + state);
            }
        }
        // The real pawn's run (RM_ELE_REALMODE) and the coil's close on it (see realMode).
        static void RealPawnClose(HuntingElephant he, ElephantMotion em)
        {
            double clock = he.Clock;
            var doing = he.Doing;
            // off sideways (across the elephant's reach, toward the board's middle line): the edge from the lock, the run from
            // just before it
            if (realMode != "centre" && double.IsNaN(realMoveFrom) && realOne != null)
            {
                Vector3 to = he.RingAt - he.At;
                to.y = 0f;
                bool go = doing == HuntingElephant.Does.Lock || realMode == "run" && doing == HuntingElephant.Does.Track && to.magnitude < T.ReachMax + .3f;
                if (go && to.sqrMagnitude > 1e-4f)
                {
                    Vector3 across = Vector3.Cross(Vector3.up, to.normalized), feet = zoo.InverseTransformPoint(realOne.LaunchFrom);
                    if (across.z * (T.CZ - feet.z) < 0f) across = -across;
                    realMoveWay = across;
                    realMoveFrom = clock;
                    realMoveTo = clock + (realMode == "edge" ? .5 : 2.5);
                    Log("      the real pawn (" + realMode + ") off sideways at " + doing + ", " + F(to.magnitude) + " m from the elephant's middle");
                }
            }
            if (!double.IsNaN(realMoveFrom) && realDriver != null)
            {
                bool moving = clock < realMoveTo && doing != HuntingElephant.Does.Hold;
                realDriver.SetCommand(new CharacterCommand { Move = moving ? zoo.TransformDirection(realMoveWay) : Vector3.zero });
            }
            // the trunk's tip through the reach: its fastest between two close frames
            if (realTrunkTip == null && em.Model != null)
                foreach (var t in em.Model.GetComponentsInChildren<Transform>())
                    if (t.name == "trunk_tip") { realTrunkTip = t; break; }
            if (doing == HuntingElephant.Does.Lock && realTrunkTip != null)
            {
                if (realDoingWas != HuntingElephant.Does.Lock) { realTipMost = 0f; realTipWasAt = double.NaN; }
                if (!double.IsNaN(realTipWasAt) && clock - realTipWasAt > 1e-4 && clock - realTipWasAt <= .05)
                    realTipMost = Mathf.Max(realTipMost, (realTrunkTip.position - realTipWas).magnitude / (float)(clock - realTipWasAt));
                realTipWas = realTrunkTip.position;
                realTipWasAt = clock;
            }
            // the close: its neck against the drawn coil's middle, the ring's; pictures from the side and from above
            if (realDoingWas == HuntingElephant.Does.Lock && (doing == HuntingElephant.Does.Hold || doing == HuntingElephant.Does.Empty) && realOne != null)
            {
                realCloses++;
                Vector3 neck = zoo.InverseTransformPoint(CrabGrip.Neck(realOne, out _)), mid = zoo.InverseTransformPoint(em.CoilMiddle);
                Vector3 ax = zoo.InverseTransformDirection(em.CoilAxis).normalized, r = neck - mid;
                float along = Vector3.Dot(r, ax), across = (r - along * ax).magnitude;
                Vector3 ring = zoo.InverseTransformPoint(he.transform.parent.TransformPoint(he.RingAt));
                var hipsBody = realDriver != null && realDriver.FollowTarget != null ? realDriver.FollowTarget.GetComponent<Rigidbody>() : null;
                Vector3 v = hipsBody != null ? hipsBody.linearVelocity : Vector3.zero;
                v.y = 0f;
                Log("      the real pawn (" + realMode + ") as the coil closed (" + realCloses + "): its neck " + F(across) + " m from the drawn coil's middle across its axis, "
                    + F(along) + " m along it; " + F(new Vector2(neck.x - ring.x, neck.z - ring.z).magnitude) + " m from the ring's middle; "
                    + (doing == HuntingElephant.Does.Hold ? "caught" : "not caught (the coil closed on air)") + "; the trunk's tip at most " + F(realTipMost)
                    + " m/s through the reach; the pawn " + F(v.magnitude) + " m/s");
                if (realCloses <= 2)
                {
                    Vector3 toMid = mid - zoo.InverseTransformPoint(he.transform.position);
                    toMid.y = 0f;
                    Vector3 f = toMid.sqrMagnitude > 1e-4f ? toMid.normalized : Vector3.forward, s = Vector3.Cross(Vector3.up, f);
                    string name = "rm_play_ele_4_real_" + realMode + "_close" + (realCloses > 1 ? "2" : "");
                    var cam = new GameObject("Real pawn close camera").AddComponent<Camera>();
                    try
                    {
                        PlayShot(cam, name + "_side", mid + s * 2.6f + f * .4f + Vector3.up * .25f, mid - Vector3.up * .1f, 45f);
                        PlayShot(cam, name + "_top", mid + Vector3.up * 2.8f - f * .35f, mid, 45f);
                    }
                    finally { Object.Destroy(cam.gameObject); }
                }
            }
            realDoingWas = doing;
        }

        // 12-22 (P38b): every catch, the first frame it holds them: the caught one's neck (CrabGrip.Neck, as this PC draws
        // them) from the drawn coil's middle across its axis and along it, and from the device's (its judged gap)
        static readonly Dictionary<int, HuntingElephant.Does> eleCloseWas = new Dictionary<int, HuntingElephant.Does>();
        static int eleCloses;
        static float eleCloseAcross, eleCloseAlong, eleCloseDevice;
        static string eleCloseWhat = "";

        static void EleCloseSample(HuntingElephant he, ElephantMotion em)
        {
            int e = he.Index;
            if (eleCloseWas.TryGetValue(e, out var was) && was == HuntingElephant.Does.Lock && he.Doing == HuntingElephant.Does.Hold && he.Caught != null)
            {
                eleCloses++;
                Vector3 neck = CrabGrip.Neck(he.Caught, out _), r = neck - em.CoilMiddle, ax = em.CoilAxis.normalized;
                float along = Vector3.Dot(r, ax), across = (r - along * ax).magnitude;
                string who = he.Caught is Component c && c != null ? c.name : "?";
                Log("      elephant " + (e + 1) + " closed on " + who + ": its neck " + F(across) + " m from the drawn coil's middle across its axis, " + F(along)
                    + " m along it; the device's gap " + F(he.CloseGap) + " m across, " + F(he.CloseGapUp) + " m up; the coil's middle at most " + F(he.ReachMost) + " m/s in its reaches");
                if (across > eleCloseAcross) { eleCloseAcross = across; eleCloseWhat = "elephant " + (e + 1) + " on " + who; }
                eleCloseAlong = Mathf.Max(eleCloseAlong, Mathf.Abs(along));
                eleCloseDevice = Mathf.Max(eleCloseDevice, he.CloseGap);
            }
            eleCloseWas[e] = he.Doing;
        }

        static float dropClear = float.MaxValue, earGap = float.MaxValue, idleTrunk;

        // An elephant from its side, a little ahead and above (the walk's camera), with what it does and plays.
        static void EleShot(HuntingElephant he, ElephantMotion em, string name, Vector3 q, Vector3 fwd, Vector3 side)
        {
            var cam = new GameObject("Elephant change camera").AddComponent<Camera>();
            try { PlayShot(cam, "rm_play_ele_" + (he.Index + 1) + "_" + name, q + side * 10f + fwd * 3f + Vector3.up * 3.5f, q + fwd * 1.5f + Vector3.up * 1.8f, 45f); }
            finally { Object.Destroy(cam.gameObject); }
            Log("      elephant " + (he.Index + 1) + " " + name + ": " + he.Doing + (he.Doing == HuntingElephant.Does.Idle ? " (" + he.Resting + ")" : "") + ", " + F(he.Speed) + " m/s, turning " + F(he.TurnRate)
                + " deg/s, head up " + F(em.AlertWeight) + ", grazing " + F(em.GrazeWeight) + ", " + F((q - T.ElephantSpot(he.Index)).magnitude) + " m from its home; " + em.Now);
        }

        static void ElephantGiraffeSample()
        {
            var ems = placed.GetComponentsInChildren<ElephantMotion>();
            var ears = new List<(int e, Vector3 at)>();
            // a new set-down: how far from every elephant's middle (as they stand now)
            if (caughtOne != null && caughtOne.Drops.Count > dropsSeen)
            {
                dropsSeen = caughtOne.Drops.Count;
                Vector3 down = caughtOne.Drops[dropsSeen - 1].feetAt;
                foreach (var he in placed.GetComponentsInChildren<HuntingElephant>())
                {
                    Vector3 m = zoo.InverseTransformPoint(he.transform.position);
                    dropClear = Mathf.Min(dropClear, new Vector2(down.x - m.x, down.z - m.z).magnitude);
                }
                Log("      the caught stand-in set down at " + down.ToString("0.0") + ", " + F(dropClear) + " m from the nearest elephant's middle");
            }
            foreach (var em in ems)
            {
                if (em.Device == null || em.Model == null) continue;
                var he = em.Device;
                int e = he.Index;
                float h = em.ActionAge, idleLength = 0f;
                RealPawnSample(he, em, h);
                EleCloseSample(he, em);
                Vector3 idlePrev = Vector3.zero;
                bool idleFirst = true;
                foreach (var t in em.Model.GetComponentsInChildren<Transform>())
                {
                    if (t.name.StartsWith("ear_", StringComparison.Ordinal)) ears.Add((e, t.position));
                    if (h < 0f && t.name.StartsWith("trunk_", StringComparison.Ordinal))
                    {
                        if (!idleFirst) idleLength += (t.position - idlePrev).magnitude;
                        idlePrev = t.position;
                        idleFirst = false;
                    }
                }
                // the trunk before any reach at its own length (2.358 m, the zoo at scale 1): no stretch left on
                idleTrunk = Mathf.Max(idleTrunk, idleLength);
                Vector3 q = zoo.InverseTransformPoint(he.transform.position), fwd = T.Ahead(he.Yaw), side = Vector3.Cross(Vector3.up, fwd);
                // the north-west one (nobody comes near it) grazes from the start: the rest plans moved on to its next
                // graze beat (a 15 s check sees two or three beats of the four's shuffled order; the check's only). A run
                // may ask for another start (RM_ELE_FIRST graze | stroll | look | stand, RM_ELE_SKIP n of those beats
                // passed over first): every elephant's rest then differs as the walkers come
                if (e == 0 && !eleRestSet)
                {
                    eleRestSet = true;
                    string first = System.Environment.GetEnvironmentVariable("RM_ELE_FIRST");
                    var want = first == "stroll" ? T.ElephantRest.Stroll : first == "look" ? T.ElephantRest.Look : first == "stand" ? T.ElephantRest.Stand : T.ElephantRest.Graze;
                    int skip = int.TryParse(System.Environment.GetEnvironmentVariable("RM_ELE_SKIP"), out int sk) ? Mathf.Max(0, sk) : 0;
                    long b0 = (long)Math.Floor(he.Clock / T.IdleBeat);
                    for (int n = 0; n < 256; n++)
                        if (T.RestPlan(0, b0 + n, out _, out _) == want && skip-- == 0) { HuntingElephant.CheckRestBeats = n; break; }
                    Log("      the rest plans moved on " + HuntingElephant.CheckRestBeats + " beats (the north-west elephant " + want + " first)");
                }
                // at rest: seconds grazed, metres strolled; once each a graze, a stroll and a look round pictured
                if (he.Doing == HuntingElephant.Does.Idle)
                {
                    if (em.GrazeWeight > .9f) eleGrazeT += Time.deltaTime;
                    if (he.Resting == T.ElephantRest.Graze) eleGrazeBeat += Time.deltaTime;
                    if (he.Resting == T.ElephantRest.Stroll) eleStrollBeat += Time.deltaTime;
                    if (eleIdleAt.TryGetValue(e, out var was)) eleStrollM += new Vector2(q.x - was.x, q.z - was.z).magnitude;
                    eleIdleAt[e] = q;
                    string rest = em.GrazeWeight > .95f ? "rest_graze"
                        : he.Resting == T.ElephantRest.Stroll && he.Speed > .3f ? "rest_stroll"
                        : he.Resting == T.ElephantRest.Look && Mathf.Abs(he.TurnRate) > 12f ? "rest_look" : null;
                    if (rest != null && eleShots.Add(rest)) EleShot(he, em, rest, q, fwd, side);
                }
                else eleIdleAt.Remove(e);
                if (e != 1 && e != 2) continue;
                // each change of what it does, the frame after; and the frame before where it can be seen coming (someone just
                // outside its sight, just outside its reach, the coil's close, the let-go, home in sight)
                var whom = e == 1 ? caughtOne : dodger;
                float h0 = em.ActionAge;
                string before = null;
                if ((he.Doing == HuntingElephant.Does.Idle || he.Doing == HuntingElephant.Does.Back) && whom != null)
                {
                    Vector3 w = zoo.InverseTransformPoint(whom.transform.position);
                    float d = new Vector2(w.x - q.x, w.z - q.z).magnitude;
                    if (d > T.SightR && d < T.SightR + .7f) before = "before_track";
                }
                if (he.Doing == HuntingElephant.Does.Track && new Vector2(he.RingAt.x - he.At.x, he.RingAt.z - he.At.z).magnitude < T.ReachMax + .4f) before = "before_lock";
                if (he.Doing == HuntingElephant.Does.Lock && h0 > T.LockT - .08f) before = "before_close";
                if ((he.Doing == HuntingElephant.Does.Hold && h0 > T.LockT + T.HoldT - .1f) || (he.Doing == HuntingElephant.Does.Empty && h0 > T.LockT + T.EmptyT - .1f)) before = "before_back";
                if (he.Doing == HuntingElephant.Does.Back && new Vector2(he.At.x - T.ElephantSpot(e).x, he.At.z - T.ElephantSpot(e).z).magnitude < T.BackNear + .25f) before = "before_idle";
                if (he.Doing == HuntingElephant.Does.Track && em.AlertWeight > .97f) before = before ?? "track_alert";
                if (before != null && eleShots.Add(e + before)) EleShot(he, em, before, q, fwd, side);
                if (eleWas.TryGetValue(e, out var wasDoing) && wasDoing != he.Doing && eleShots.Add(e + "to" + he.Doing + wasDoing))
                    EleShot(he, em, "to_" + he.Doing + "_from_" + wasDoing, q, fwd, side);
                eleWas[e] = he.Doing;
                // walking after someone (the south-west one) and turning where it stands (the north-east one)
                string pose = null;
                if (e == 1 && he.Doing == HuntingElephant.Does.Track && he.Speed > .9f) pose = "follow_walk";
                if (e == 2 && he.Doing == HuntingElephant.Does.Track && Mathf.Abs(he.TurnRate) > 20f && he.Speed < .3f) pose = "turn";
                if (pose != null && eleShots.Add(e + pose))
                {
                    var cam = new GameObject("Elephant walk camera").AddComponent<Camera>();
                    try { PlayShot(cam, "rm_play_ele_" + (e + 1) + "_" + pose, q + side * 10f + fwd * 3f + Vector3.up * 3.5f, q + fwd * 1.5f + Vector3.up * 1.8f, 45f); }
                    finally { Object.Destroy(cam.gameObject); }
                    Log("      elephant " + (e + 1) + " " + pose + ": " + F(he.Speed) + " m/s, turning " + F(he.TurnRate) + " deg/s, " + F((q - T.ElephantSpot(e)).magnitude) + " m from its home; " + em.Now);
                }
                if (h < 0f) continue;
                string kind = em.Missed ? "miss" : "catch";
                foreach (var (at, name) in em.Missed ? EleMissMoments : EleMoments)
                {
                    if (h < at || h > at + .25f || !eleShots.Add(e + kind + name)) continue;
                    Vector3 ring = zoo.InverseTransformPoint(he.transform.parent.TransformPoint(he.RingAt)), mid = Vector3.Lerp(q, ring, .55f);
                    var cam = new GameObject("Elephant catch camera").AddComponent<Camera>();
                    // from in front and to the side, a little above, on the coil (the held one); the empty loop from its side,
                    // slanted a little forward (the loop stands upright across its side, its face and head in the picture)
                    Vector3 coil = zoo.InverseTransformPoint(he.transform.parent.TransformPoint(he.CoilCentre(he.Clock)));
                    Vector3 eye = coil + fwd * 5.5f + side * 4.5f + Vector3.up * 1.8f;
                    Vector3 aim = Vector3.Lerp(coil, q + Vector3.up * 2.5f, .3f);
                    if (em.Missed && em.TrunkRoot != null)
                    {
                        coil = zoo.InverseTransformPoint(em.TrunkRoot.position) + fwd * .8f - Vector3.up * .45f;
                        eye = coil + side * 6f + fwd * 1f + Vector3.up * .5f;
                        aim = coil - fwd * .9f + Vector3.up * .3f;
                    }
                    try { PlayShot(cam, "rm_play_ele_" + (e + 1) + "_" + kind + "_" + name, eye, aim, 45f); }
                    finally { Object.Destroy(cam.gameObject); }
                    if (em.Missed)
                    {
                        // the empty loop from straight across its plane, farther off (the whole head), and where its bones lie
                        // round its middle (distance from the middle, the angle round it)
                        Vector3 loopMid = zoo.InverseTransformPoint(em.CoilMiddle), ax = zoo.InverseTransformDirection(em.CoilAxis).normalized;
                        var cam2 = new GameObject("Elephant loop camera").AddComponent<Camera>();
                        try { PlayShot(cam2, "rm_play_ele_" + (e + 1) + "_" + kind + "_" + name + "_across", loopMid + ax * 7f * Mathf.Sign(Vector3.Dot(ax, side)) + Vector3.up * .3f, loopMid, 35f); }
                        finally { Object.Destroy(cam2.gameObject); }
                        var round = new List<string>();
                        Vector3 r0 = Vector3.zero;
                        foreach (var t in em.Model.GetComponentsInChildren<Transform>())
                        {
                            if (!t.name.StartsWith("trunk_", StringComparison.Ordinal)) continue;
                            Vector3 r = zoo.InverseTransformPoint(t.position) - loopMid;
                            r -= Vector3.Dot(r, ax) * ax;
                            if (r0 == Vector3.zero) r0 = r;
                            round.Add(t.name.Replace("trunk_", "") + " " + F(r.magnitude) + " m " + F(Vector3.SignedAngle(r0, r, ax)) + " deg");
                        }
                        Log("      elephant " + (e + 1) + " the empty loop round its middle: " + string.Join(", ", round));
                    }
                    string held = "";
                    var who = e == 1 ? caughtOne : dodger;
                    if (!em.Missed && who != null && who.Carries.Count > 0)
                    {
                        var c = who.Carries[who.Carries.Count - 1];
                        held = "; the caught one's hips " + F(c.hips.y) + " m up, facing " + F(Mathf.Atan2(c.facing.x, c.facing.z) * Mathf.Rad2Deg) + " deg" + (who.held ? "" : " (let go)");
                    }
                    Log("      elephant " + (e + 1) + " " + F(h) + " s into its reach (" + kind + ", " + name + "): the ring " + F((ring - q).magnitude)
                        + " m out, wound up to " + F(em.Missed ? em.EmptyCoil : em.Coil) + " deg, stretched x" + F(em.Stretched) + held + "; " + em.Now);
                }
            }
            for (int i = 0; i < ears.Count; i++)
                for (int j = i + 1; j < ears.Count; j++)
                    if (ears[i].e != ears[j].e) earGap = Mathf.Min(earGap, (ears[i].at - ears[j].at).magnitude);
            foreach (var gm in placed.GetComponentsInChildren<GiraffeMotion>())
            {
                if (gm.Index != 0 || gm.Head == null || !gm.Live) continue;
                foreach (var (at, name, far) in GirMoments)
                {
                    if (gm.Phase < at || gm.Phase > at + .2f || !eleShots.Add("giraffe" + name)) continue;
                    // the face from in front and to its left (the sprig's side), along its muzzle (head to jaw)
                    Vector3 hp = zoo.InverseTransformPoint(gm.Jaw != null ? gm.Jaw.position : gm.Head.position);
                    Vector3 fwd = hp - zoo.InverseTransformPoint(gm.Head.position);
                    fwd.y = 0f;
                    fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
                    Vector3 left = Vector3.Cross(fwd, Vector3.up);
                    Vector3 eye = far ? hp + left * 26f + fwd * 18f + Vector3.up * 3f : hp + left * 5f + fwd * 2.5f + Vector3.up * 1f;
                    var cam = new GameObject("Giraffe camera").AddComponent<Camera>();
                    try { PlayShot(cam, "rm_play_gir_" + name, eye, hp + fwd * .4f, far ? 30f : 45f); }
                    finally { Object.Destroy(cam.gameObject); }
                    Log("      giraffe 0 at " + F(gm.Phase) + " s of its cycle (" + name + "): the sprig " + (gm.Sprig != null && gm.Sprig.gameObject.activeSelf ? "shown" : "hidden"));
                }
            }
        }

        // 12-22 (online, PITFALLS 158): every animal model keeps moving - the longest its bones (any of them) stood still. On the
        // online clock a time cast to float steps every 128 s: a model sampled that way freezes for seconds, then jumps.
        sealed class Still
        {
            public string name;
            public Transform[] bones;
            public Quaternion[] rot;
            public Vector3[] pos;
            public double since, longest, jumpAt;
            public string jumpBone;
            public float jump;   // the fastest a bone moved over the obstacle clock (m/s; a batch frame can be long, so speed, not metres)
        }
        static readonly List<Still> still = new List<Still>();
        const double StillMost = 2.0;
        const float JumpMost = 40f;
        static double stillClock = double.NaN, stillShift, stillShiftAt = double.NegativeInfinity;

        static void StillSample()
        {
            double now = Time.timeAsDouble, clock = ObstacleClock.Now, dt = double.IsNaN(stillClock) ? 0.0 : clock - stillClock;
            stillClock = clock;
            // the crabs' check-only gesture clock moved on (the chorus and spar pictures): their claws snap, not a game's jump
            // (and their gestures settle into the shifted clock: left out for a third of a second after it moves)
            if (CrabMotion.CheckShift != stillShift) stillShiftAt = clock;
            stillShift = CrabMotion.CheckShift;
            bool shifted = clock - stillShiftAt < .35;
            if (still.Count == 0)
            {
                foreach (var smr in placed.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.bones == null || smr.bones.Length == 0 || smr.name.Contains("LOD1")) continue;
                    var bones = Array.FindAll(smr.bones, b => b != null);
                    var one = new Still { name = smr.transform.parent != null ? smr.transform.parent.name + "/" + smr.name : smr.name, bones = bones, rot = new Quaternion[bones.Length], pos = new Vector3[bones.Length], since = now };
                    for (int i = 0; i < bones.Length; i++) { one.rot[i] = bones[i].localRotation; one.pos[i] = bones[i].position; }
                    still.Add(one);
                }
                return;
            }
            foreach (var one in still)
            {
                bool moved = false;
                for (int i = 0; i < one.bones.Length; i++)
                {
                    var b = one.bones[i];
                    if (b == null) continue;
                    if (Quaternion.Angle(b.localRotation, one.rot[i]) > .01f) moved = true;
                    float step = (b.position - one.pos[i]).magnitude;
                    if (step > .0001f) moved = true;
                    if (dt > 1e-3 && !shifted && step / dt > one.jump) { one.jump = (float)(step / dt); one.jumpAt = clock; one.jumpBone = b.name; }
                    one.rot[i] = b.localRotation;
                    one.pos[i] = b.position;
                }
                if (moved) one.since = now;
                one.longest = Math.Max(one.longest, now - one.since);
            }
        }

        static void StillJudge()
        {
            int frozen = 0, jumped = 0;
            double worst = 0.0;
            float worstJump = 0f;
            string who = "", whoJump = "";
            foreach (var one in still)
            {
                if (one.longest > StillMost) { frozen++; Log("      still " + F(one.longest) + " s: " + one.name); }
                if (one.jump > JumpMost) { jumped++; Log("      moved " + F(one.jump) + " m/s: " + one.name + " (" + one.jumpBone + ", clock " + F(one.jumpAt) + " s)"); }
                if (one.longest > worst) { worst = one.longest; who = one.name; }
                if (one.jump > worstJump) { worstJump = one.jump; whoJump = one.name; }
            }
            Check("P40 every animal model keeps moving on " + (HasArg("-rmOnline") ? "the online clock (F12 size, " + F(ObstacleClock.SceneOffset) + " s added)" : "scene time") + ": none of its bones all still over " + F(StillMost) + " s, no bone faster than " + F(JumpMost) + " m/s (a jump)",
                still.Count > 0 && frozen == 0 && jumped == 0,
                still.Count + " models, longest all still " + F(worst) + " s (" + who + "), fastest bone " + F(worstJump) + " m/s (" + whoJump + ")");
        }

        static void Sample()
        {
            steps++;
            CrocHuntShots();
            ElephantGiraffeSample();
            GiraffeFloorSample();
            CrabShots();
            TigerShots();
            StillSample();
            float Off(OrangutanHand h, Vector3 to) => (zoo.InverseTransformPoint(h.transform.position) - to).magnitude;
            float r = Off(rightHand, rightHand.Drop), w = Off(wrongHand, T.WrongDrop(0));
            rightOff = rightOff < 0f ? r : Mathf.Min(rightOff, r);
            wrongOff = wrongOff < 0f ? w : Mathf.Min(wrongOff, w);
        }

        static void Judge()
        {
            double now = ObstacleClock.Now;
            Log("");
            Log("== After " + F(Time.timeAsDouble - placedAt) + " s in Play (clock " + F(now) + " s, " + steps + " frames)");
            StillJudge();
            var movers = placed.GetComponentsInChildren<RampartMover>();
            int loose = 0;
            foreach (var m in movers) if (!m.GetComponent<Rigidbody>().isKinematic) loose++;
            int want = T.LineB.Length + T.Elephants + T.RooR.Length + T.NeckR.Length + 4 + T.Crocs + T.Orangs * 2;
            Check("P1 every animal woken kinematic (6 tigers, 4 elephants, 3 kangaroos, 2 necks, 4 crabs, 4 crocodiles, 8 hands)",
                  movers.Length == want && loose == 0, movers.Length + " movers, " + loose + " not kinematic");
            // (The movers step in FixedUpdate: compare with the clock up to 0.06 s back.)
            var tiger = placed.GetComponentsInChildren<MeatLineTiger>()[0];
            Vector3 tAt = zoo.InverseTransformPoint(tiger.transform.position);
            float tOff = float.PositiveInfinity;
            for (double d = 0; d <= .06; d += .005) tOff = Mathf.Min(tOff, (tAt - MeatLineTiger.Middle(0, now - d, out _, out _)).magnitude);
            Check("P2 tiger 1 where the clock puts it", tOff < .2f, F(tOff) + " m off");
            var elephants = placed.GetComponentsInChildren<HuntingElephant>();
            var quiet = Array.Find(elephants, x => x.Index == 0);
            float eOff = (zoo.InverseTransformPoint(quiet.transform.position) - T.ElephantSpot(0)).magnitude;
            // (12-22: at rest it strolls up to StrollR from its home)
            Check("P2 the north-west elephant (nobody in its sight) at rest by its home", eOff < T.StrollR + .3f && quiet.Hunts == 0 && quiet.Doing == HuntingElephant.Does.Idle,
                  F(eOff) + " m off, " + quiet.Hunts + " hunts, " + quiet.Doing + " (" + quiet.Resting + ")");
            var neck = placed.GetComponentsInChildren<GiraffeNeck>()[0];
            float pitch = -Mathf.DeltaAngle(0f, (Quaternion.Inverse(zoo.rotation * T.GirNeckFrame(0)) * neck.transform.rotation).eulerAngles.x), nOff = float.PositiveInfinity;
            for (double d = 0; d <= .06; d += .005) nOff = Mathf.Min(nOff, Mathf.Abs(pitch - T.NeckAngle(0, now - d)));
            Check("P2 giraffe 1's neck where the clock puts it", nOff < 2f, "raised " + F(pitch) + " degrees (clock " + F(T.NeckAngle(0, now)) + ")");
            var crocodiles = placed.GetComponentsInChildren<BridgeCrocodile>();
            // Crocodile 2 (left, the bridge's far half: nobody near it) swims its loop where the clock puts it. 12-22, third
            // pass: the crocodiles watch whoever comes along the deck (the dodger's 3 m steps toward crocodile 2's reach
            // may set it off), so the first of crocodiles 2, 4, 1, 3 that never hunted.
            var croc = Array.Find(crocodiles, x => x.Index == 1);
            bool calmFound = false;
            foreach (int crocK in new[] { 1, 3, 0, 2 })
            {
                var calm = Array.Find(crocodiles, x => x.Index == crocK);
                if (calm == null || calm.Snaps > 0) continue;
                croc = calm;
                calmFound = true;
                break;
            }
            // A run with a real pawn on the far half (RM_CROC_REALPAWN=1) may set every crocodile off: then the first one
            // back on its loop (a hunt ends by joining the loop where the clock puts it).
            bool backInstead = !calmFound && crocReals.Count > 0;
            if (backInstead)
                foreach (int crocK in new[] { 1, 3, 0, 2 })
                {
                    var back = Array.Find(crocodiles, x => x.Index == crocK);
                    if (back == null || !back.OnItsLoop) continue;
                    croc = back;
                    break;
                }
            Vector3 cAt = zoo.InverseTransformPoint(croc.transform.position);
            float cOff = float.PositiveInfinity;
            for (double d = 0; d <= .06; d += .005) cOff = Mathf.Min(cOff, (cAt - T.Croc(croc.Index, now - d, out _)).magnitude);
            Check("P2 a crocodile nobody came near where the clock puts it (never hunted)", cOff < .2f && (croc.Snaps == 0 || backInstead) && croc.OnItsLoop,
                  "crocodile " + (croc.Index + 1) + ": " + F(cOff) + " m off, hunted " + croc.Snaps + " times"
                  + (backInstead ? " (every crocodile hunted, a real pawn on the deck: the first back on its loop)" : ""));

            Log("");
            Log("== The stand-ins");
            Vector3 inward = zoo.TransformDirection(T.Ahead(T.YawIn(T.LineB[0])));
            int down = onLine.Hits.FindAll(h => Vector3.Dot(h.push, inward) > 3f).Count, up = onLine.Hits.FindAll(h => Vector3.Dot(h.push, inward) < -3f).Count;
            Check("P10 tiger 1 bowls over whoever is on its line in the lane, once a run: down toward the rail, up toward the bank",
                  down >= 1 && up >= 1 && onLine.Hits.TrueForAll(h => h.down > 1f && h.push.y > 1f) && MinHitGap(onLine) > 1.0,
                  Hits(onLine));
            Check("P11 between two lines by the bank no tiger reaches", betweenLines.Hits.Count == 0, Hits(betweenLines));
            // 12-22 the elephants (four that follow and wind; RoyalMenagerieTimes ②)
            var sw = Array.Find(elephants, x => x.Index == 1);
            var ne = Array.Find(elephants, x => x.Index == 2);
            float turnMost = 0f, apartLeast = float.MaxValue, leashMost = 0f;
            foreach (var he in elephants)
            {
                turnMost = Mathf.Max(turnMost, he.TurnMost);
                apartLeast = Mathf.Min(apartLeast, he.Nearest);
                leashMost = Mathf.Max(leashMost, he.Farthest);
            }
            Check("P12 the south-west elephant walks after whoever stands in its sight (no faster than WalkV); every elephant turns by its steps, keeps its leash and its distance from the others",
                  sw.Hunts >= 1 && sw.WalkMost > .6f && sw.WalkMost <= T.WalkV + .01f && sw.Farthest > 1f && leashMost <= T.LeashR + .05f && turnMost <= T.TurnStand + .5f && apartLeast >= T.ApartR - .05f,
                  "the south-west one followed " + sw.Hunts + " times, walked up to " + F(sw.WalkMost) + " m/s (WalkV " + F(T.WalkV) + "), " + F(sw.Farthest) + " m from its home; any elephant at most "
                      + F(leashMost) + " m from its home (leash " + F(T.LeashR) + "), turned at most " + F(turnMost) + " deg/s (TurnStand " + F(T.TurnStand) + "), two at least " + F(apartLeast) + " m apart (ApartR " + F(T.ApartR) + ")");
            // the first catch: carried from the grab to the let-go (wound and lifted LiftH in LiftT, held, unwound down
            // spinning), set down on the board clear of the elephants, staggered DizzyT
            var c = caughtOne;
            bool carried = c.Carries.Count > 0;
            double c0 = carried ? c.Carries[0].at : 0.0;
            var first = carried ? c.Carries.FindAll(k => k.at - c0 <= T.CarryT + .05) : new List<(double at, Vector3 hips, Vector3 facing)>();
            float y0 = carried ? first[0].hips.y : 0f, top = 0f, topAt = 0f, spun = 0f, spinWant = 0f;
            for (int i = 0; i < first.Count; i++)
            {
                float rise = first[i].hips.y - y0;
                if (rise > top + .002f) { top = rise; topAt = (float)(first[i].at - c0); }
                if (i > 0) spun += Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(first[i - 1].facing.x, first[i - 1].facing.z) * Mathf.Rad2Deg, Mathf.Atan2(first[i].facing.x, first[i].facing.z) * Mathf.Rad2Deg));
            }
            for (float u = 0f; u < T.CarryT; u += .005f) spinWant += Mathf.Abs(T.PawnSpin(u + .005f) - T.PawnSpin(u));
            bool dropped = c.Drops.Count > 0, staggered = c.Staggers.Count > 0;
            double dropAt = dropped ? c.Drops[0].at - c0 : 0.0;
            Vector3 downAt = dropped ? c.Drops[0].feetAt : Vector3.zero;
            float lost = staggered ? (float)(c.Staggers[0].at + c.Staggers[0].seconds - c0) : 0f;
            int catches = 0;
            for (int i = 0; i < c.Carries.Count; i++) if (i == 0 || c.Carries[i].at - c.Carries[i - 1].at > .5) catches++;
            Check("P12 the south-west elephant catches its stand-in: wound and lifted LiftH, held, unwound down spinning with the coil, set down on the board clear of the elephants, staggered",
                  carried && first.Count >= .8f * T.CarryT / Time.fixedDeltaTime && Mathf.Abs(top - T.LiftH) < .12f && topAt > T.LiftT - .25f && topAt < T.LiftT + T.StareT + .05f
                      && spun > .75f * spinWant && spun < 1.25f * spinWant && dropped && Math.Abs(dropAt - T.CarryT) < .1 && staggered && Mathf.Approximately(c.Staggers[0].seconds, T.DizzyT)
                      && T.OnBoard(downAt, -1.1f) && dropClear >= T.ClearOf - .3f && c.Launches.Count == 0 && sw.Carried >= 1,
                  catches + " catches (" + sw.Catches + " grabs, " + sw.Carried + " carried, " + sw.SetDownCount + " set down, " + sw.Staggered + " staggered); the first carried " + first.Count + " steps, lifted "
                      + F(top) + " m (LiftH " + F(T.LiftH) + ") at its top " + F(topAt) + " s in, spun " + F(spun) + " deg in all (the coil's " + F(spinWant) + "), let go " + F(dropAt) + " s in (CarryT "
                      + F(T.CarryT) + "), staggered " + (staggered ? F(c.Staggers[0].seconds) : "-") + " s; set down at " + downAt.ToString("0.0") + ", " + F(dropClear) + " m from the nearest elephant's middle; time lost in all "
                      + F(lost) + " s; " + c.Launches.Count + " throws");
            if (catches >= 2)
            {
                double again = double.NaN;
                for (int i = 1; i < c.Carries.Count; i++) if (c.Carries[i].at - c.Carries[i - 1].at > .5) { again = c.Carries[i].at - c0; break; }
                Check("P12 caught again only once it is spared no more (CarryT + DizzyT + SpareT after the grab)", again >= T.CarryT + T.DizzyT + T.SpareT - .1,
                      "the second catch " + F(again) + " s after the first (" + F(T.CarryT + T.DizzyT + T.SpareT) + ")");
            }
            else Log("      (the south-west elephant caught its stand-in once in the watch: the second catch after it is spared, " + F(T.CarryT + T.DizzyT + T.SpareT) + " s on, not reached)");
            Check("P12 the north-east elephant's red ring: its stand-in sprints out of it (3.6 m/s, 0.05 s after it stops) and the trunk winds round the air",
                  dodger.dodged && ne.Misses >= 1 && (dodger.Carries.Count == 0 || dodger.Carries[0].at > dodger.dodgedAt + T.EmptyT),
                  (dodger.dodged ? "sprinted out at clock " + F(dodger.dodgedAt) : "never sprinted") + "; the north-east elephant reached " + ne.Locks + " times, caught " + ne.Catches + ", missed " + ne.Misses
                      + "; its stand-in carried " + (dodger.Carries.Count > 0 ? "from clock " + F(dodger.Carries[0].at) : "never"));
            Check("P13 a corner of the board out of every elephant's sight: never caught", inHole.Launches.Count == 0 && inHole.Hits.Count == 0, Launches(inHole));
            Check("P13 just out of the paddock's east gate: never caught", outEast.Launches.Count == 0, Launches(outEast));
            var roo = placed.GetComponentsInChildren<PouchKangaroo>()[0];
            Vector3 toTier = zoo.TransformDirection(T.RooDrop(0) - T.RooHome(0));
            toTier.y = 0f;
            var thrown = new List<(double at, Vector3 velocity)>();
            thrown.AddRange(pouchA.Launches);
            thrown.AddRange(pouchB.Launches);
            int hops = 0;
            for (double t = placedClock; t < now; t += .01)
                if (T.RooPhase(0, t) < T.RooCrouch + T.RooThump && T.RooPhase(0, t + .01) >= T.RooCrouch + T.RooThump) hops++;
            Check("P14 kangaroo 1 throws one rider at each hop, over the ha-ha toward the north-east tier",
                  thrown.Count >= hops - 1 && thrown.Count <= hops && hops >= 2 && thrown.TrueForAll(l => Vector3.Dot(new Vector3(l.velocity.x, 0f, l.velocity.z), toTier) > 0f && l.velocity.y > 3f),
                  hops + " hops; " + Launches(pouchA) + " / " + Launches(pouchB) + "; carried " + roo.Carried);
            int bounced = pouchA.Hits.Count + pouchB.Hits.Count;
            Check("P15 a full pouch bounces the second one off (dropped, pushed back toward the east tier), at most once a second",
                  bounced >= 1 && roo.Bounced >= 1 && MinHitGap(pouchA) >= .95 && MinHitGap(pouchB) >= .95, bounced + " hits, " + roo.Bounced + " bounces");
            Vector3 pool = zoo.TransformPoint(T.P(T.PinchB, T.PinchR, T.PoolWater)) - zoo.TransformPoint(T.P(T.CrabB, 41.5f, T.L2));
            pool.y = 0f;
            // 12-22 '집게 판정': gripped only by a claw shut round its middle, hung from it, thrown as the claw swings
            int crabStrikes = 0, crabCatches = 0, crabMisses = 0, crabCarried = 0, crabThrown = 0;
            var gripNotes = new List<string>();
            foreach (var bc in placed.GetComponentsInChildren<BeachCrab>())
            {
                crabStrikes += bc.Strikes;
                crabCatches += bc.Catches;
                crabMisses += bc.Misses;
                crabCarried += bc.Carried;
                crabThrown += bc.Pinched;
                if (bc.Catches > 0) gripNotes.Add("crab " + bc.Index + " last shut " + F(bc.LastGripOff) + " m from the middle, " + F(bc.LastGripAbove) + " m over the feet");
            }
            double pawnGap = double.PositiveInfinity;
            if (crabPawn != null)
                for (int i = 1; i < crabPawn.Launches.Count; i++) pawnGap = Math.Min(pawnGap, crabPawn.Launches[i].at - crabPawn.Launches[i - 1].at);
            var pawnThrows = new List<string>();
            if (crabPawn != null) foreach (var l in crabPawn.Launches) pawnThrows.Add("clock " + F((float)l.at) + " s " + l.velocity.ToString("0.0"));
            string Shuts(List<(int crab, ILaunchable one, float off, float above, double at)> list) =>
                string.Join(", ", list.ConvertAll(x => "crab " + x.crab + " clock " + F((float)x.at) + " s " + F(x.off) + " m off, " + F(x.above) + " m up"));
            var standShuts = gripShuts.FindAll(x => crabPawn != null && ReferenceEquals(x.one, crabPawn));
            Check("P16 a crab grips the stand-in before its file only with a claw: shut round its middle (caught within " + F(CrabGrip.GripR) + " m of the grip point; standing, every shut within " + F(GripStandR) + " m), hung from the claw as it lifts, let go in the swing and thrown into the pond, once in 2 s at most",
                  crabPawn != null && crabPawn.Launches.Count >= 1 && crabPawn.Carries.Count >= 10 && crabPawn.Drops.Count == crabPawn.Launches.Count
                      && crabPawn.Launches.TrueForAll(l => Vector3.Dot(new Vector3(l.velocity.x, 0f, l.velocity.z), pool) > 0f) && pawnGap >= T.PinchAgain - .05
                      && standShuts.Count >= 1 && standShuts.TrueForAll(x => x.off <= GripStandR),
                  (crabPawn == null ? "no stand-in" : crabPawn.Carries.Count + " steps hung, " + crabPawn.Drops.Count + " let go, " + crabPawn.Launches.Count + " throws" + (pawnThrows.Count > 0 ? ": " + string.Join(", ", pawnThrows) : ""))
                      + "; shut on it: " + Shuts(standShuts) + "; it hung at most " + F(gripStandFollow) + " m from where the claw hangs it (read at the physics' last step)"
                      + "; all crabs: " + crabStrikes + " strikes, " + crabCatches + " caught, " + crabMisses + " missed, " + crabCarried + " steps carried, " + crabThrown + " thrown; " + string.Join("; ", gripNotes));
            var realShuts = gripShuts.FindAll(x => crabRealOne != null && ReferenceEquals(x.one, crabRealOne));
            Check("P16c the same with a real pawn (RagdollPawn, 4.5 m out, crab 2): every shut within " + F(GripStandR) + " m of its middle, its hips on the claw while it hangs (held up at most " + F(RealFollowMost)
                  + " m from where the claw hangs them from " + F(CrabGrip.AlignT) + " s after the shut, in the swing before the claw lets go at most " + F(RealSwingMost) + " m), not dug into the crab (at most " + F(RealDigMost) + " m) nor bent over (at most " + F(RealLeanMost)
                  + " deg), every throw into the pond's water (below 100 Hz one short of it by at most " + F(RealShortMost) + " m written down, not failed); where the jaws shut (seen as they shut) its skin at most " + F(RealGirthMost) + " m out from its middle (the shut fingers' round 0.155 m)",
                  crabReal != null && realShuts.Count >= 1 && realShuts.TrueForAll(x => x.off <= GripStandR) && crabRealThrows >= 1 && crabRealInPond >= 1 && crabRealDry == 0
                      && !float.IsNaN(crabRealShutGirth) && crabRealShutGirth <= RealGirthMost
                      && crabRealFollow <= RealFollowMost && crabRealSwing <= RealSwingMost && crabRealDig <= RealDigMost && crabRealLean <= RealLeanMost,
                  crabReal == null ? "no real pawn" : realShuts.Count + " shut: " + Shuts(realShuts) + "; " + crabRealThrows + " throws, " + crabRealInPond + " into the pond, " + crabRealShort + " short of it (" + F(1f / Time.fixedDeltaTime) + " Hz), " + crabRealDry + " not; hung "
                      + crabRealHeld + " frames, its hips held up at most " + F(crabRealFollow) + " m from where the claw hangs them (" + crabRealFollowWhen + "), in the swing " + F(crabRealSwing) + " m (" + crabRealSwingWhen
                      + "), " + F(crabRealFollowIn) + " m while brought on; its skin where the jaws shut at most " + (float.IsNaN(crabRealShutGirth) ? "(not seen)" : F(crabRealShutGirth) + " m") + " out; leaning at most " + F(crabRealLean)
                      + " deg, dug in at most " + F(crabRealDig) + " m" + (crabRealDigBy.Length > 0 ? " (" + crabRealDigBy + ")" : "") + "; " + string.Join("; ", crabRealNotes));
            // 12-22 3rd: pawns running at the file (crab 3)
            var runOn = crabRunners.Find(x => x.Mode == "run");
            var runBack = crabRunners.Find(x => x.Mode == "dodge");
            // (where crab 3's throw comes down is written, not checked: from the file's far end it falls short, 12-22 3rd)
            Check("P16d real pawns running at the file (crab 3's right claw's lane, a run): judged at their neck (their chest and head bodies): the one running on caught and thrown, the one turning back 0.2 s into the strike missed (physics " + F(1f / Time.fixedDeltaTime) + " Hz)",
                  crabRunSamples >= 20 && runOn != null && runOn.Caught && runOn.Throws >= 1 && runBack != null && !double.IsNaN(runBack.ShutAt) && !runBack.Caught,
                  CrabRunSummary() + "; " + string.Join("; ", crabRunNotes));
            var placedNotes = new List<string>();
            foreach (var cm in placed.GetComponentsInChildren<CrabMotion>()) placedNotes.Add("crab " + cm.Index + " set " + F(cm.SetTurn) + " deg, " + F(cm.SetOff) + " m");
            Check("P16b the claws' bones are where the grip table has them (dactyl and propodus heads, every grip clip drawn without a blend; the arm's raise at its shoulder counted), within 5 cm",
                  gripBoneSamples >= 20 && gripBoneOff <= .05f,
                  gripBoneSamples + " samples, the most " + F(gripBoneOff) + " m (" + gripBoneWorst + "), the arm raised at most " + F(gripBoneRaise) + " deg; the models onto the table's frame: " + string.Join(", ", placedNotes));
            Check("P17 nobody is gripped where no claw shuts: 0.85 m behind the file's line (inside the old pinch box) and beside the file",
                  onFile.Launches.Count == 0 && offFile.Launches.Count == 0, "behind: " + Launches(onFile) + "; beside: " + Launches(offFile));
            if (onBridge != null)
            {
                var aimer = Array.Find(crocodiles, x => x.Index == crocAimed);
                var across = Array.Find(crocodiles, x => x.Index == 2);
                Vector3 feet = zoo.InverseTransformPoint(onBridge.LaunchFrom), sideways = zoo.TransformDirection(T.BridgeSide(T.BridgeLocal(feet).x));
                // Every bite drags them sideways off the deck (into the water on the biter's side), low.
                Check("P22 a crocodile beside the bridge comes up onto the planks, bites whoever is on the deck by it and drags them into the water",
                      onBridge.Launches.Count >= 1 && aimer.Thrown >= 1 && onBridge.Launches.TrueForAll(l =>
                      {
                          Vector3 flat = new Vector3(l.velocity.x, 0f, l.velocity.z);
                          return flat.magnitude > 1f && Mathf.Abs(Vector3.Dot(flat.normalized, sideways)) > .6f && l.velocity.y < 5f;
                      }),
                      Launches(onBridge) + "; crocodile 1 hunted " + aimer.Snaps + " times, bit " + aimer.Thrown + "; crocodile 3 (across) " + across.Snaps + " / " + across.Thrown);
            }
            else Check("P22 a crocodile beside the bridge bites whoever is on the deck by it", false, "no stand-in on the deck");
            if (crocDodger != null)
            {
                int misses = 0, gaveUp = 0;
                foreach (var cr in crocodiles) { misses += cr.Misses; gaveUp += cr.GaveUp; }
                // 12-22: whoever steps out of the red ring before the bite is missed (the miss: jaws shut on nothing)
                Check("P22 whoever steps out of the crocodile's red ring before the bite is not bitten (the bite shuts on nothing)",
                      crocDodger.Launches.Count == 0 && (crocDodger.Dodges == 0 || misses >= 1),
                      "stepped out " + crocDodger.Dodges + " times" + (crocDodger.Dodges == 0 ? " (no crocodile reared at it in this run)" : "")
                          + ", thrown " + crocDodger.Launches.Count + " times; the crocodiles missed " + misses + " times, gave up " + gaveUp + " tracks");
            }
            Check("P23 on the beach just off the bridge's end (between it and the crab file): nothing", byBridge.Launches.Count == 0, Launches(byBridge));
            var hands = placed.GetComponentInChildren<OrangutanHands>();
            Check("P18 orangutan 1's right hand carries its rider a step up (" + rightHand.Drop + ")", rightHand.Trips >= 1 && rightOff < .3f && rightHand.Right,
                  rightHand.Trips + " trips, came within " + F(rightOff) + " m");
            Check("P19 the wrong hand carries its rider a step down (" + T.WrongDrop(0) + ")", wrongHand.Trips >= 1 && wrongOff < .3f && !wrongHand.Right,
                  wrongHand.Trips + " trips, came within " + F(wrongOff) + " m");
            Check("P20 once orangutan 1 has set someone down it holds out only its right hand (the wrong one at its head)",
                  hands.Shown(0) && wrongHand.Withdrawn && !rightHand.Withdrawn && !hands.Shown(1) && !hands.Shown(2) && !hands.Shown(3),
                  "shown " + hands.Shown(0) + ", wrong hand withdrawn " + wrongHand.Withdrawn);
            Check("P21 a hand nobody is in stays on its step", idleHand.Trips == 0 && !idleHand.Moving, idleHand.Trips + " trips");
            Dressing();
            ZFight();
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check("P8 errors (and leap warnings) logged in Play", errors.Count == 0, errors.Count.ToString());
        }

        static long Triangles(Mesh m)
        {
            long n = 0;
            for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3;
            return n;
        }

        static bool HasArg(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        // R1121 12-21 (the user: "z-fighting 점검 해주고"): RoyalMenagerieZFight over the dressed section, as drawn
        // (-rmZFight) or without the pushes, writing them (-rmZFix): zfight.txt / .csv, zfix.txt in the results folder.
        static void ZFight()
        {
            bool bake = HasArg("-rmZFix");
            if (!bake && !HasArg("-rmZFight")) return;
            var dressing = placed.GetComponentInChildren<RoyalMenagerieDressing>();
            if (dressing == null) { Check("P27 z-fighting scan", false, "no RoyalMenagerieDressing"); return; }
            Log("      " + RoyalMenagerieZFight.Scan(dressing.transform, RoyalMenagerieValidation.Folder, bake) +
                (dressing.ZFixDone ? "" : " (the pushes not all in yet)"));
        }

        // R1121 12-21 (the user: "확정, 시험 한 점"): the test piece - the meat winch's two models on all six lines over the
        // graybox wheel, spoke and post - and two pictures of it in Play (RoyalMenagerieDressing, .T0.cs). Then zone 1
        // (the user: "확정, 유니티에 걸어"): the lines with their posts, the pit rail and a meat lump in every ball (.Z1.cs).
        static readonly string[] DressedGrey =
        {
            "RM winch wheel", "RM winch wheel's spoke", "RM winch post", "RM meat line's rope", "RM meat line's groove",
            "RM meat line's post", "RM pit rail bar", "RM pit rail rail",
            // zones 2 - 6 (12-21, the user "Unity에 걸기"): .Z2Elephants ... .Z6Cage
            "RM board square", "RM board's frame", "RM paddock fence bar", "RM paddock fence rail", "RM paddock gate post",
            "RM paddock gate arch", "RM pit gate post", "RM pit gate arch", "RM hay rack", "RM hay", "RM net's rope",
            "RM wall elephant's saddle net (held)",
            "RM east tier", "RM east tier top", "RM north-east tier", "RM north-east tier top", "RM giraffe pen's floor",
            "RM giraffe pen's floor top", "RM hay store", "RM hay store top", "RM camel pen bars bar", "RM camel pen bars rail",
            "RM komodo pen bars bar", "RM komodo pen bars rail", "RM komodo pen's north bars bar", "RM komodo pen's north bars rail",
            "RM giraffe's trough", "RM giraffe's hay", "RM ha-ha's sign post",
            "RM beach", "RM beach top", "RM beach's rock pile", "RM pond's bed", "RM pond's bed top", "RM pond's lip",
            "RM C bridge's deck", "RM C bridge's post", "RM C bridge's pillar", "RM waterfall pool's rocks",
            "RM orangutans' plate", "RM orangutans' plate top", "RM orangutans' step 1", "RM orangutans' step 1 top",
            "RM orangutans' step 2", "RM orangutans' step 2 top", "RM orangutans' step 3", "RM orangutans' step 3 top",
            "RM north tier (under the observatory)", "RM north tier (under the observatory) top", "RM observatory's base",
            "RM observatory's floor", "RM pavilion pillar", "RM pavilion's ring", "RM pavilion's dome", "RM pavilion's finial",
            "RM great telescope", "RM observatory bridge", "RM observatory bridge's east railing",
            "RM observatory bridge's west railing", "RM north door's lintel",
            "RM cage bar", "RM cage ring", "RM dome rib", "RM crown", "RM gate post", "RM gate arch", "RM cage floor",
            "RM flower bed", "RM carpet", "RM red carpet",
        };

        // zones 2 - 6: five, four, six (the waterfall pool's basin since 12-21, the rocks behind the fall since 12-22), four
        // and four models (rm_export.py), each once in the section's frame
        const int ZoneModels = 5 + 4 + 6 + 4 + 4;

        static void Dressing()
        {
            var dressing = placed.GetComponentInChildren<RoyalMenagerieDressing>();
            int lines = T.LineB.Length;
            int greyLeft = 0;
            foreach (var r in placed.GetComponentsInChildren<MeshRenderer>(true))
                if (r.enabled && r.GetComponentInParent<RoyalMenagerieDressing>() != null
                    && !r.transform.name.EndsWith(" (model)", System.StringComparison.Ordinal)
                    && (System.Array.IndexOf(DressedGrey, r.name) >= 0 || r.name.StartsWith("RM meat ", System.StringComparison.Ordinal) && r.name.Length <= 9))
                    greyLeft++;
            Check("P24 the winch, zone 1's lines and posts, the pit rail, the meat lumps and zones 2 - 6 hang (" + (3 * lines + 2 + ZoneModels) + " models) and every grey piece they cover stops drawing",
                  dressing != null && dressing.Models == 3 * lines + 2 + ZoneModels && greyLeft == 0,
                  dressing == null ? "no RoyalMenagerieDressing" : dressing.Models + " models, " + dressing.Covered.Count + " grey pieces off, " + greyLeft + " still drawing");
            // the far halves (.Lod.cs, rm_export.py): every cell with a half has its LOD group, the halves about half
            Check("P25 the models' 16 m cells of 1,500+ triangles switch to their halves far away (LOD groups, about half the triangles)",
                  dressing != null && dressing.Lods.Count >= 80 && dressing.LodFar > 0 && dressing.LodFar < dressing.LodNear * .6,
                  dressing == null ? "no RoyalMenagerieDressing" : dressing.Lods.Count + " cells, " + dressing.LodNear.ToString("N0") + " -> " + dressing.LodFar.ToString("N0") + " triangles");
            // the meat ropes (12-21, .Z1Rope.cs): one a line, and where a lump is out its rope reaches up to the lashing
            int ropes = 0, tied = 0, out_ = 0;
            string loose = "";
            foreach (var rope in placed.GetComponentsInChildren<RoyalMenagerieDressing.MeatLineRope>(true))
            {
                ropes++;
                var lump = rope.transform.parent.Find("RM meat " + rope.name.Substring(13, 1));
                var stand = lump != null ? lump.Find("RM meat stand " + rope.name.Substring(13, 1)) : null;
                // (12-22: while a tiger has the meat the rope is tied to the copy it holds)
                var held = rope.Holder != null && rope.Holder.gameObject.activeInHierarchy ? rope.Holder : null;
                if (held == null && (lump == null || !lump.gameObject.activeInHierarchy || stand == null)) continue;
                out_++;
                var mesh = rope.GetComponent<MeshFilter>().sharedMesh;
                Vector3 tie = rope.transform.InverseTransformPoint((held != null ? held : stand).TransformPoint(new Vector3(.41f, -.07f, 0f)));
                float best = float.MaxValue;
                foreach (var v in mesh.vertices) best = Mathf.Min(best, (v - tie).magnitude);
                if (best < .1f) tied++; else loose += "; line " + rope.name.Substring(13, 1) + (held != null ? "'s held meat " : "'s lump ") + F(best) + " m off";
            }
            Check("P26 every meat line has its rope, and each rope out with a lump runs up to the lump's lashing",
                  ropes == lines && tied == out_, ropes + " ropes, " + tied + " of " + out_ + " lumps out tied" + loose);
            // the rigged animals (12-21, the user "동물도 유니티에 넣어"; .Animals.cs): one on every grey animal and the wall
            // elephant, drawn, every grey animal picture off; their sizes as drawn (width x height x length, metres)
            int wantAnimals = T.LineB.Length + T.Elephants + 1 + T.RooR.Length + T.NeckR.Length + 4 + T.Crocs + T.Orangs;
            int drawnAnimals = 0, greyAnimals = 0;
            var sizes = new SortedDictionary<string, string>();
            if (dressing != null)
            {
                foreach (var a in dressing.Animals)
                {
                    var skins = a.GetComponentsInChildren<SkinnedMeshRenderer>();
                    if (skins.Length == 0 || !skins[0].enabled || skins[0].sharedMesh == null) continue;
                    drawnAnimals++;
                    var box = skins[0].bounds;
                    foreach (var s in skins) box.Encapsulate(s.bounds);
                    Vector3 size = new Vector3(Vector3.Scale(box.size, a.transform.right).magnitude, box.size.y, Vector3.Scale(box.size, a.transform.forward).magnitude);
                    string key = a.Model != null ? a.Model.name : a.name;
                    if (!sizes.ContainsKey(key)) sizes[key] = key + " " + size.x.ToString("0.0", CultureInfo.InvariantCulture) + " x " + size.y.ToString("0.0", CultureInfo.InvariantCulture) + " x " + size.z.ToString("0.0", CultureInfo.InvariantCulture);
                }
                foreach (var r in dressing.AnimalGrey) if (r.enabled) greyAnimals++;
            }
            Check("P27 a rigged animal on every grey animal (" + wantAnimals + ", with the wall elephant), drawn, and the grey animals' pictures off",
                  dressing != null && dressing.Animals.Count == wantAnimals && drawnAnimals == wantAnimals && greyAnimals == 0 && dressing.AnimalGrey.Count > 0,
                  dressing == null ? "no RoyalMenagerieDressing" : dressing.Animals.Count + " animals, " + drawnAnimals + " drawn, " + dressing.AnimalGrey.Count + " grey pictures off, " + greyAnimals + " still drawing; " + string.Join(", ", sizes.Values));
            // their light LOD (12-21, the user "동물 LOD는 약간만 걸어"; rm_animal_lod.py): a LODGroup on each, the 60 % mesh on
            // the same bones (its box within 5 % of the full one's), never culled
            int lods = 0, bound = 0;
            long fullTris = 0, halfTris = 0;
            if (dressing != null)
                foreach (var a in dressing.Animals)
                {
                    var group = a.GetComponentInChildren<LODGroup>();
                    if (group == null) continue;
                    var levels = group.GetLODs();
                    if (levels.Length != 2 || levels[1].screenRelativeTransitionHeight > 0f || levels[1].renderers.Length == 0) continue;
                    lods++;
                    Bounds full = levels[0].renderers[0].bounds, half = levels[1].renderers[0].bounds;
                    if ((full.size - half.size).magnitude <= .05f * full.size.magnitude && (full.center - half.center).magnitude <= .05f * full.size.magnitude) bound++;
                    foreach (var r in levels[0].renderers) if (r is SkinnedMeshRenderer fullSkin && fullSkin.sharedMesh != null) fullTris += Triangles(fullSkin.sharedMesh);
                    foreach (var r in levels[1].renderers) if (r is SkinnedMeshRenderer halfSkin && halfSkin.sharedMesh != null) halfTris += Triangles(halfSkin.sharedMesh);
                }
            // the way's gold chevron decals (12-21, the user "흐르는 방향으로 길안내 데칼 넣어 왕실 얼음 연못처럼"): one run on
            // every walked line, about one every 5 m, the builder's bar arrows off
            var decals = zoo != null ? zoo.GetComponent<RoyalMenagerieWayDecals>() : null;
            int wantLines = RoyalMenagerieWayDecals.WalkedLines().Count;
            Check("P29 gold chevron decals flow along every walked line of the way, the builder's arrows off",
                  !RoyalMenagerieWayDecals.Active || decals != null && decals.Lines == wantLines && decals.Marks >= 30 && decals.HiddenArrows > 0,
                  decals == null ? (RoyalMenagerieWayDecals.Active ? "no RoyalMenagerieWayDecals on the frame" : "decals off (no URP)")
                                 : decals.Lines + " of " + wantLines + " lines, " + decals.Marks + " chevrons, " + decals.HiddenArrows + " arrow strips off");
            // the tigers' hill (12-21): the slate fills off, its own lawn, the stone walls on its open sides, grass tufts and
            // a kick of dust for every tiger
            var hillAir = zoo != null ? zoo.GetComponentInChildren<RoyalMenagerieDressing.HillAir>(true) : null;
            int hillTigers = zoo != null ? zoo.GetComponentsInChildren<MeatLineTiger>(true).Length : 0;
            bool lawnOn = false;
            if (zoo != null)
                foreach (var hr in zoo.GetComponentsInChildren<MeshRenderer>(true))
                    if (hr.name == "RM tigers' hill" && hr.sharedMaterial != null && hr.sharedMaterial.name.StartsWith("RM_HillGrass", StringComparison.Ordinal)) lawnOn = true;
            Check("P30 the tigers' hill: slate fills off, its lawn, stone walls, grass tufts, a dust kick per tiger",
                  !RoyalMenagerieDressing.HillOn || dressing != null && dressing.HillFillsHidden > 0 && lawnOn && dressing.HillWalls != null
                      && (dressing.HillTufts > 3000 || dressing.Blades != null) && hillAir != null && hillAir.Tigers == hillTigers && hillTigers > 0,
                  dressing == null ? "no dressing" : dressing.HillFillsHidden + " fill pictures off, lawn " + (lawnOn ? "on" : "OFF") + ", walls " + (dressing.HillWalls != null ? "on" : "OFF")
                      + ", " + (dressing.Blades != null ? "blades instead of tufts" : dressing.HillTufts + " tufts in " + dressing.HillTuftChunks + " chunks") + ", kicks for " + (hillAir != null ? hillAir.Tigers : 0) + " of " + hillTigers + " tigers");
            Check("P28 every rigged animal has its light LOD (60 % on the same bones, never culled)",
                  dressing != null && lods == wantAnimals && bound == wantAnimals,
                  lods + " LOD groups, " + bound + " halves where the full ones are; triangles " + fullTris.ToString("N0", CultureInfo.InvariantCulture) + " -> " + halfTris.ToString("N0", CultureInfo.InvariantCulture) + " far off");
            // the crabs' clips (12-21 night, .Crabs.cs): each samples its walk and its gestures on the shared clock, a
            // walking leg turning
            int crabMotions = 0, crabLive = 0, crabClips = 0;
            float crabSwing = float.MaxValue;
            var crabNow = new List<string>();
            if (zoo != null)
                foreach (var cm in zoo.GetComponentsInChildren<CrabMotion>(true))
                {
                    crabMotions++;
                    if (cm.Live) crabLive++;
                    crabSwing = Mathf.Min(crabSwing, cm.LegSwing);
                    crabClips = cm.Clips;
                    crabNow.Add(cm.Now);
                }
            Check("P33 every crab walks, gestures and grips from its clips (33), a walking leg turning",
                  crabMotions == 4 && crabLive == 4 && crabClips == 33 && crabSwing > 5f,
                  crabMotions + " crabs, " + crabLive + " posed, " + crabClips + " clips, the least leg turn " + F(crabMotions > 0 ? crabSwing : 0f)
                      + " deg; playing " + string.Join(", ", crabNow));
            // the kangaroos' and the orangutans' clips (12-22, .Kangaroos.cs / .Orangutans.cs), sampled on the device clocks
            int rooMotions = 0, rooLive = 0, rooClips = 0;
            float rooSwing = float.MaxValue;
            var rooNow = new List<string>();
            if (zoo != null)
                foreach (var km in zoo.GetComponentsInChildren<KangarooMotion>(true))
                {
                    rooMotions++;
                    if (km.Live) rooLive++;
                    rooSwing = Mathf.Min(rooSwing, km.Swing);
                    rooClips = km.Clips;
                    rooNow.Add(km.Now + " at " + F(km.Phase) + " s (most turned " + km.SwingBone + " " + F(km.Swing) + " deg)");
                }
            Check("P34 every kangaroo hops from its clip (3) on its own clock, its bones turning",
                  rooMotions == 3 && rooLive == 3 && rooClips == 3 && rooSwing > 10f,
                  rooMotions + " kangaroos, " + rooLive + " posed, " + rooClips + " clips; hops thrown under " + F(T.RooG) + " m/s2, "
                      + F(T.RooHop) + " s in the air, " + F(T.RooApex(0) - T.L1) + " m over home; " + string.Join("; ", rooNow));
            int orangMotions = 0, orangLive = 0, orangClips = 0;
            float orangSwing = float.MaxValue;
            var orangNow = new List<string>();
            var orangPlayed = new SortedSet<string>(StringComparer.Ordinal);
            if (zoo != null)
                foreach (var om in zoo.GetComponentsInChildren<OrangutanMotion>(true))
                {
                    orangMotions++;
                    if (om.Live) orangLive++;
                    orangSwing = Mathf.Min(orangSwing, om.Swing);
                    orangClips = om.Clips;
                    orangNow.Add(om.Now + " (most turned " + om.SwingBone + " " + F(om.Swing) + " deg)");
                    orangPlayed.UnionWith(om.Played);
                }
            Check("P35 every orangutan sits and works its hands from its clips (9) on its grey hands' clocks, its bones turning",
                  orangMotions == 4 && orangLive == 4 && orangClips == 9 && orangSwing > 10f,
                  orangMotions + " orangutans, " + orangLive + " posed, " + orangClips + " clips; now " + string.Join("; ", orangNow)
                      + "; played " + string.Join(", ", orangPlayed));
            // the tigers' and the crocodiles' clips (12-22, .Tigers.cs / .Crocodiles.cs), sampled on the device clocks
            // the light LOD on the posed bones: the most a corner of the 60 % mesh's baked box stands off the full one's
            // (an FBX with takes comes in posed; the croc's near shot is often behind the bridge's rail)
            float LodGap(Component lodPivot)
            {
                var lodGroup = lodPivot.GetComponentInChildren<LODGroup>(true);
                if (lodGroup == null || lodGroup.lodCount < 2) return float.NaN;
                var lodLevels = lodGroup.GetLODs();
                Bounds? BakedBox(Renderer[] lodRs)
                {
                    Bounds? bakedBox = null;
                    foreach (var lodR in lodRs)
                    {
                        if (!(lodR is SkinnedMeshRenderer lodSkin) || lodSkin.sharedMesh == null) continue;
                        // skinned by hand (bone x bind pose, weighted): the two meshes' own nodes stand at other scales
                        var lodMesh = lodSkin.sharedMesh;
                        var lodBones = lodSkin.bones;
                        var lodBind = lodMesh.bindposes;
                        var lodMats = new Matrix4x4[lodBones.Length];
                        for (int bi = 0; bi < lodMats.Length; bi++)
                            lodMats[bi] = lodBones[bi] != null && bi < lodBind.Length ? lodBones[bi].localToWorldMatrix * lodBind[bi] : lodSkin.transform.localToWorldMatrix;
                        var lodVerts = lodMesh.vertices;
                        var lodPer = lodMesh.GetBonesPerVertex();
                        var lodWeights = lodMesh.GetAllBoneWeights();
                        for (int vi = 0, wi = 0; vi < lodVerts.Length; vi++)
                        {
                            Vector3 lodW = Vector3.zero;
                            for (int j = 0; j < lodPer[vi]; j++, wi++)
                                lodW += lodWeights[wi].weight * lodMats[lodWeights[wi].boneIndex].MultiplyPoint3x4(lodVerts[vi]);
                            if (bakedBox == null) bakedBox = new Bounds(lodW, Vector3.zero);
                            else { var grown = bakedBox.Value; grown.Encapsulate(lodW); bakedBox = grown; }
                        }
                    }
                    return bakedBox;
                }
                var lodFull = BakedBox(lodLevels[0].renderers);
                var lodHalf = BakedBox(lodLevels[1].renderers);
                if (lodFull == null || lodHalf == null) return float.NaN;
                return Mathf.Max((lodFull.Value.min - lodHalf.Value.min).magnitude, (lodFull.Value.max - lodHalf.Value.max).magnitude);
            }
            int tigMotions = 0, tigLive = 0, tigClips = 0, tigWanted = 0, tigMeat = 0, tigCatch = 0;
            float tigBone = 0f, tigBody = 0f;      // 12-22, the user's "튀는 곳": the fastest bone and body from frame to frame
            string tigBoneWhere = "-", tigBodyWhere = "-";
            float tigMeatFast = 0f, tigMeatTurn = 0f, tigWinch = float.PositiveInfinity;      // 12-22: the meat handed over, clear of the winch
            string tigMeatWhere = "-", tigWinchWhat = "-", tigMeatTurnWhere = "-";
            float tigSwing = float.MaxValue, tigFace = 0f, tigLod = 0f, tigGround = 0f;
            var tigNow = new List<string>();
            var tigPlayed = new SortedSet<string>(StringComparer.Ordinal);
            var tigLow = new SortedDictionary<string, float>(StringComparer.Ordinal);      // 12-22: each stage's lowest point
            var tigLowWhere = new SortedDictionary<string, string>(StringComparer.Ordinal);
            if (zoo != null)
                foreach (var tm in zoo.GetComponentsInChildren<TigerMotion>(true))
                {
                    tigMotions++;
                    if (tm.Live) tigLive++;
                    tigSwing = Mathf.Min(tigSwing, tm.Swing);
                    tigClips = tm.Clips;
                    tigWanted = tm.ClipsWanted;
                    tigMeat += tm.MeatFrames;
                    tigCatch += tm.Catches;
                    if (tm.BoneFastest > tigBone) { tigBone = tm.BoneFastest; tigBoneWhere = "tiger " + tm.GetComponentInParent<MeatLineTiger>().Index + " " + tm.BoneFastestWhere; }
                    if (tm.BodyFastest > tigBody) { tigBody = tm.BodyFastest; tigBodyWhere = tm.BodyFastestWhere; }
                    if (tm.MeatFastest > tigMeatFast) { tigMeatFast = tm.MeatFastest; tigMeatWhere = tm.MeatFastestWhere; }
                    if (tm.MeatTurnFastest > tigMeatTurn) { tigMeatTurn = tm.MeatTurnFastest; tigMeatTurnWhere = tm.MeatTurnFastestWhere; }
                    if (tm.WinchClear < tigWinch) { tigWinch = tm.WinchClear; tigWinchWhat = tm.WinchClearWhat; }
                    if (!float.IsNaN(tm.ClipGround)) tigGround = Mathf.Max(tigGround, Mathf.Abs(tm.ClipGround));
                    foreach (var low in tm.Lowest)
                        if (!tigLow.TryGetValue(low.Key, out float was) || low.Value < was)
                        {
                            tigLow[low.Key] = low.Value;
                            tigLowWhere[low.Key] = tm.LowestWhere.TryGetValue(low.Key, out var where) ? where : "?";
                        }
                    if (!float.IsNaN(tm.Refaced)) tigFace = Mathf.Max(tigFace, tm.Refaced);
                    float lodOff = LodGap(tm);
                    tigLod = float.IsNaN(lodOff) ? float.PositiveInfinity : Mathf.Max(tigLod, lodOff);
                    tigNow.Add(tm.Now + " (most turned " + tm.SwingBone + " " + F(tm.Swing) + " deg)");
                    tigPlayed.UnionWith(tm.Played);
                }
            // 12-22 (the user's decision 4): a clip in every stage (the wiggle, the turn, eating at the rail, the rise, eating
            // on the top), the clips' ground on the ground (nothing under it by more than 5 cm while it lies, wiggles or eats)
            int tigBank = 0;
            foreach (var n in new[] { "AN_Tiger_Wiggle", "AN_Tiger_Catch", "AN_Tiger_EatRail", "AN_Tiger_TurnRail", "AN_Tiger_CatchTop", "AN_Tiger_EatTop" })
                if (tigPlayed.Contains(n)) tigBank++;
            float tigSunk = 0f;
            float tigHigh = float.MinValue;      // and resting on it: the lowest point in no stage over 0.3 m (a baked mesh measured)
            foreach (var low in tigLow.Values) { tigSunk = Mathf.Min(tigSunk, low); tigHigh = Mathf.Max(tigHigh, low); }
            var tigLowSaid = new List<string>();
            foreach (var low in tigLow) tigLowSaid.Add(low.Key + " " + F(low.Value) + " m (" + tigLowWhere[low.Key] + ")");
            Check("P36 every tiger moves by its clips (10: the gallop 4, the wiggle, the catch, eating at the rail, the turn round, the catch on the top, eating there) on its own clock, its bones turning, no bone jumping, nothing under the ground",
                  tigMotions == T.LineB.Length && tigLive == tigMotions && tigClips == tigWanted && tigWanted == 10 && tigSwing > 10f && tigLod < .15f
                      && tigBank >= 3 && tigLow.Count >= 3 && tigSunk > -.05f && tigHigh < .3f && tigGround < .05f
                      && tigMeatFast < 40f && tigMeatTurn < 5000f && tigBone < 40f && tigBody < 13f && (float.IsInfinity(tigWinch) || tigWinch > 0f),
                  tigMotions + " tigers, " + tigLive + " posed, " + tigClips + " / " + tigWanted + " clips, turned by its spine up to " + F(tigFace)
                      + " deg, LOD1 off the full mesh at most " + F(tigLod) + " m, the clips' ground off the box's bottom at most " + F(tigGround)
                      + " m; out of the runs " + tigBank + " / 6 clips played, the lowest point over the ground: " + string.Join("; ", tigLowSaid)
                      + "; the eaten meat shown " + tigMeat + " frames, caught " + tigCatch + " times, the fastest bone " + F(tigBone) + " m/s (" + tigBoneWhere + "), the body " + F(tigBody) + " m/s (" + tigBodyWhere + "), the meat seen moving at most "
                      + F(tigMeatFast) + " m/s (" + tigMeatWhere + ") and turning at most " + F(tigMeatTurn) + " deg/s (" + tigMeatTurnWhere + "), laid on the top "
                      + (float.IsInfinity(tigWinch) ? "not seen" : F(tigWinch) + " m clear of the winch's stand (its " + tigWinchWhat + ")")
                      + "; now " + string.Join("; ", tigNow) + "; played " + string.Join(", ", tigPlayed));
            int crocMotions = 0, crocLive = 0, crocClips = 0, crocHunts = 0, crocMeasured = 0;
            float crocSwing = float.MaxValue, crocFace = 0f, crocLod = 0f, crocRear = 0f, crocBent = 0f;
            float crocBone = 0f, crocBoneTurn = 0f, crocRoot = 0f, crocHard = 0f, crocSpin = 0f, crocSlip = 0f;
            string crocBoneAt = "-", crocBoneTurnAt = "-", crocRootAt = "-", crocHardAt = "-", crocSpinAt = "-", crocSlipAt = "-";
            int crocPath = 0;
            var crocNow = new List<string>();
            var crocPlayed = new SortedSet<string>(StringComparer.Ordinal);
            if (zoo != null)
                foreach (var cm in zoo.GetComponentsInChildren<CrocodileMotion>(true))
                {
                    crocMotions++;
                    if (cm.Live) crocLive++;
                    crocSwing = Mathf.Min(crocSwing, cm.Swing);
                    crocClips = cm.Clips;
                    crocHunts += cm.Hunts;
                    if (!float.IsNaN(cm.Refaced)) crocFace = Mathf.Max(crocFace, cm.Refaced);
                    float lodOff = LodGap(cm);
                    crocLod = float.IsNaN(lodOff) ? float.PositiveInfinity : Mathf.Max(crocLod, lodOff);
                    crocNow.Add(cm.Now + " (most turned " + cm.SwingBone + " " + F(cm.Swing) + " deg)");
                    crocPlayed.UnionWith(cm.Played);
                    crocPath += cm.OnPath;
                    crocRear = Mathf.Max(crocRear, cm.Reared);
                    crocBent = Mathf.Max(crocBent, cm.Bent);
                    crocMeasured += cm.Measured;
                    string who = "crocodile " + (cm.Index + 1) + ", ";
                    if (cm.BoneFastest > crocBone) { crocBone = cm.BoneFastest; crocBoneAt = who + cm.BoneFastestAt; }
                    if (cm.BoneTurnFastest > crocBoneTurn) { crocBoneTurn = cm.BoneTurnFastest; crocBoneTurnAt = who + cm.BoneTurnFastestAt; }
                    if (cm.RootFastest > crocRoot) { crocRoot = cm.RootFastest; crocRootAt = who + cm.RootFastestAt; }
                    if (cm.RootHardest > crocHard) { crocHard = cm.RootHardest; crocHardAt = who + cm.RootHardestAt; }
                    if (cm.RootTurnFastest > crocSpin) { crocSpin = cm.RootTurnFastest; crocSpinAt = who + cm.RootTurnFastestAt; }
                    if (cm.Slip > crocSlip) { crocSlip = cm.Slip; crocSlipAt = who + cm.SlipAt; }
                    var dev = cm.Device;
                    if (dev != null)
                        Log("      crocodile " + (cm.Index + 1) + ": hunted " + dev.Snaps + ", bit " + dev.Thrown + ", missed " + dev.Misses + ", gave up " + dev.GaveUp
                            + "; measured " + cm.Measured + " frames: bones up to " + F(cm.BoneFastest) + " m/s and " + F(cm.BoneTurnFastest) + " deg/s, its root "
                            + F(cm.RootFastest) + " m/s, " + F(cm.RootHardest) + " m/s2, turning " + F(cm.RootTurnFastest) + " deg/s, its shoulders sideways " + F(cm.Slip) + " m/s");
                }
            // 12-22 decision 3: a hunt drawn on the test's path - posed on it, rearing over the deck's top (1.0 m over the water).
            // 12-22, the user's video review ("중간에 튀는 부분 전부 자연스럽게 다듬어 프레임별로"): measured frame to frame on the
            // device's clock - no bone and no root jumps (a jump of a few centimetres in one frame is tens of m/s): the root
            // at most CrocRootMost m/s (the test's carry: 7.1), CrocHardMost m/s2 (the test's lunge and yank: 83 at 30 a
            // second), turning at most CrocSpinMost deg/s, its shoulders never sliding sideways over CrocSlipMost m/s
            // while it swims, every bone at most CrocBoneMost m/s and CrocBoneTurnMost deg/s (the death roll).
            const float CrocRootMost = 8f, CrocHardMost = 120f, CrocSpinMost = 300f, CrocSlipMost = .3f, CrocBoneMost = 15f, CrocBoneTurnMost = 1500f;
            Check("P37 every crocodile swims its loop (and hunts) from its clips (11: the deep bite's four with them) on its own clock, its bones turning, nothing jumping frame to frame",
                  crocMotions == T.Crocs && crocLive == crocMotions && crocClips == 11 && crocSwing > 5f && crocLod < .15f
                      && (crocHunts == 0 || crocPath > 0 && crocRear > T.L2 - T.PoolWater)
                      && crocMeasured > 0 && crocRoot <= CrocRootMost && crocHard <= CrocHardMost && crocSpin <= CrocSpinMost && crocSlip <= CrocSlipMost
                      && crocBone <= CrocBoneMost && crocBoneTurn <= CrocBoneTurnMost,
                  crocMotions + " crocodiles, " + crocLive + " posed, " + crocClips + " clips, " + crocHunts + " hunts, "
                      + crocPath + " frames on the test's path (its root up to " + F(crocRear) + " m over the water), bent into a C up to " + F(crocBent)
                      + " deg, turned by its spine up to " + F(crocFace) + " deg, LOD1 off the full mesh at most " + F(crocLod) + " m; measured " + crocMeasured
                      + " frames: the root at most " + F(crocRoot) + " m/s (" + crocRootAt + "), " + F(crocHard) + " m/s2 (" + crocHardAt + "), turning "
                      + F(crocSpin) + " deg/s (" + crocSpinAt + "), its shoulders sideways " + F(crocSlip) + " m/s (" + crocSlipAt + "); bones at most "
                      + F(crocBone) + " m/s (" + crocBoneAt + "), " + F(crocBoneTurn) + " deg/s (" + crocBoneTurnAt + "); now " + string.Join("; ", crocNow)
                      + "; played " + string.Join(", ", crocPlayed));
            // 12-22, third pass (the coordinator: "고리와 판정이 어긋나면 안 됩니다 ... 고리와 턱이 닿는 곳이 맞는지 보는 검사"):
            // the ring is where the jaws shut. Worked out for every ring a crocodile can show (ReachNear .. ReachFar in from
            // its edge, either side, either way along): its middle on the grip point at the bite, the grip point at the
            // jaws' height over the deck; the ring's red disc CrocGripR round; every bite this run posed: the model's head
            // where the test has it at the bite (its base, and its line toward the snout), blended as deep as the device's
            // bite - so the jaws the player sees shut on the ring the player saw.
            // (4th pass: a bite is the shallow clip's or the deep one's, never between - someone anywhere in its reach)
            float ringOff = 0f, ringHigh = float.MaxValue, ringLow = float.MinValue;
            int between = 0;
            for (int k = 0; k < T.Crocs; k++)
            {
                T.CrocReach(k, out float rlo, out float rhi);
                float rside = T.CrocSide(k);
                for (float ra = rlo; ra <= rhi + 1e-3f; ra += (rhi - rlo) / 4f)
                    for (float depth = T.ReachNear - T.CrocGripR; depth <= T.ReachFar + T.CrocGripR + 1e-3f; depth += .05f)
                        for (int way = -1; way <= 1; way += 2)
                        {
                            Vector3 spot = T.BridgeAt(ra, rside * (T.BridgeW * .5f - depth));
                            float deep = T.CrocDeep(T.CrocRing(spot, rside), rside);
                            if (deep != 0f && deep != 1f) between++;
                            Vector3 ring = T.BridgeAt(ra, T.CrocRingY(deep, rside));
                            Vector3 g = T.CrocGripAt(deep, T.CrocBiteH, ra, way, rside);
                            ringOff = Mathf.Max(ringOff, Vector3.ProjectOnPlane(g - ring, Vector3.up).magnitude);
                            ringHigh = Mathf.Min(ringHigh, g.y - T.L2);
                            ringLow = Mathf.Max(ringLow, g.y - T.L2);
                        }
            }
            float discOff = 0f;
            int discs = 0;
            if (zoo != null)
                foreach (var mf in zoo.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.name != "RM ring's danger" || mf.sharedMesh == null || mf.transform.parent == null || !mf.transform.parent.name.StartsWith("RM crocodile")) continue;
                    discs++;
                    float across = mf.sharedMesh.bounds.size.x * mf.transform.lossyScale.x;
                    discOff = Mathf.Max(discOff, Mathf.Abs(across - 2f * T.CrocGripR));
                }
            int bitesPosed = 0;
            float headOff = 0f, headTurn = 0f;
            string headAt = "-";
            if (zoo != null)
                foreach (var cm in zoo.GetComponentsInChildren<CrocodileMotion>(true))
                {
                    bitesPosed += cm.BitesPosed;
                    if (cm.BitesPosed > 0 && cm.BiteHeadOff >= headOff) { headOff = cm.BiteHeadOff; headAt = "crocodile " + (cm.Index + 1) + ", " + cm.BiteHeadAt; }
                    headTurn = Mathf.Max(headTurn, cm.BiteHeadTurn);
                }
            Check("P37b a crocodile's ring is where its jaws shut: the ring's middle on the grip point at the bite (someone " + F(T.ReachNear - T.CrocGripR) + " - " + F(T.ReachFar + T.CrocGripR)
                  + " m in: the shallow bite's line " + F(T.ReachNear) + " m in or the deep one's " + F(T.ReachFar) + ", never between), the ring "
                  + F(2f * T.CrocGripR) + " m across (the bite's reach), the model's head where the test has it as the jaws shut",
                  ringOff < .03f && between == 0 && ringHigh > .2f && ringLow < .5f && discs == T.Crocs && discOff < .02f && headOff < .1f && headTurn < 8f,
                  "the ring's middle at most " + F(ringOff) + " m off the grip point, " + between + " bites between the clips, the grip point " + F(ringHigh) + " - " + F(ringLow) + " m over the deck; " + discs + " red discs, at most "
                      + F(discOff) + " m off " + F(2f * T.CrocGripR) + " m across; " + bitesPosed + " bites posed: the head's base at most " + F(headOff) + " m off the test's (" + headAt
                      + "), its line at most " + F(headTurn) + " deg off" + (bitesPosed == 0 ? " (no bite posed in this run: the model's part unseen)" : ""));
            // the elephants' and the giraffes' clips (12-22, .Elephants.cs / .Giraffes.cs), sampled on the device clocks: the
            // elephants' feet by the metres walked and the degrees turned, their trunks fitted round the one caught or the
            // air from the reach to the let-go; LOD1 skinned by hand on the posed bones
            int eleMotions = 0, eleLive = 0, eleClips = 0, eleActions = 0, eleFits = 0, eleWall = 0;
            float eleSwing = float.MaxValue, eleCoil = 0f, eleEmpty = 0f, eleMiss = 0f, eleStretch = 1f, eleLod = 0f, eleWalk = 0f, eleTurn = 0f, eleSlide = 0f, eleSlideSum = 0f, eleSlideTime = 0f, eleTurnSum = 0f, eleTurnTime = 0f, eleWalkSum = 0f, eleWalkTime = 0f, eleJump = 0f,
                  eleCurveSum = 0f, eleCurveTime = 0f, eleMixSum = 0f, eleMixTime = 0f, eleCurve = 0f,
                  eleSpin = 0f, eleRootV = 0f, eleRootW = 0f, eleRootA = 0f, eleGraze = 0f, eleAlert = 0f, eleEmptyFull = 0f, eleKick = 0f;
            string eleJumpWhat = "", eleSpinWhat = "", eleRootWhat = "", eleKickWhat = "", eleMissWhere = "";
            var eleNow = new List<string>();
            if (zoo != null)
                foreach (var em in zoo.GetComponentsInChildren<ElephantMotion>(true))
                {
                    eleMotions++;
                    if (em.Live) eleLive++;
                    if (em.Wall) eleWall++;
                    eleSwing = Mathf.Min(eleSwing, em.Swing);
                    eleClips = em.Clips;
                    eleActions += em.Actions;
                    eleFits += em.Fits;
                    eleCoil = Mathf.Max(eleCoil, em.Coil);
                    eleEmpty = Mathf.Max(eleEmpty, em.EmptyCoil);
                    eleEmptyFull = Mathf.Max(eleEmptyFull, em.EmptyFullMost);
                    if (em.Miss > eleMiss) eleMissWhere = em.MissWhere;
                    eleMiss = Mathf.Max(eleMiss, em.Miss);
                    eleStretch = Mathf.Max(eleStretch, em.Stretched);
                    eleWalk = Mathf.Max(eleWalk, em.WalkShareMost);
                    eleTurn = Mathf.Max(eleTurn, em.TurnShareMost);
                    eleSlide = Mathf.Max(eleSlide, em.FootSlide);
                    eleSlideSum += em.FootSlideMean * em.SlideTime;
                    eleSlideTime += em.SlideTime;
                    eleTurnSum += em.TurnSlideMean * em.TurnSlideTime;
                    eleTurnTime += em.TurnSlideTime;
                    eleWalkSum += em.WalkSlideMean * em.WalkSlideTime;
                    eleWalkTime += em.WalkSlideTime;
                    eleCurveSum += em.CurveSlideMean * em.CurveSlideTime;
                    eleCurveTime += em.CurveSlideTime;
                    eleMixSum += em.MixSlideMean * em.MixSlideTime;
                    eleMixTime += em.MixSlideTime;
                    eleCurve = Mathf.Max(eleCurve, em.CurveShareMost);
                    if (em.BoneJump > eleJump) { eleJump = em.BoneJump; eleJumpWhat = (em.Wall ? "the wall one: " : "") + em.BoneJumpWhat; }
                    if (em.BoneSpin > eleSpin) { eleSpin = em.BoneSpin; eleSpinWhat = (em.Wall ? "the wall one: " : "") + em.BoneSpinWhat; }
                    if (em.BoneKick > eleKick) { eleKick = em.BoneKick; eleKickWhat = (em.Wall ? "the wall one: " : "") + em.BoneKickWhat; }
                    if (em.RootSpeed > eleRootV || em.RootTurn > eleRootW || em.RootAccel > eleRootA) eleRootWhat = em.RootWhat;
                    eleRootV = Mathf.Max(eleRootV, em.RootSpeed);
                    eleRootW = Mathf.Max(eleRootW, em.RootTurn);
                    eleRootA = Mathf.Max(eleRootA, em.RootAccel);
                    eleGraze = Mathf.Max(eleGraze, em.GrazeMost);
                    eleAlert = Mathf.Max(eleAlert, em.AlertMost);
                    if (!em.Wall) Log("      elephant feet: the fastest slide " + em.SlideWorst + "; mean walk " + F(em.WalkSlideMean) + " (" + F(em.WalkSlideTime) + " s), curve " + F(em.CurveSlideMean) + " (" + F(em.CurveSlideTime)
                                      + " s), spot " + F(em.TurnSlideMean) + " (" + F(em.TurnSlideTime) + " s), blends " + F(em.MixSlideMean) + " (" + F(em.MixSlideTime) + " s)"
                                      + (em.MixWorst.Length > 0 ? "; the fastest in the blends " + em.MixWorst : ""));
                    float lodOff = LodGap(em);
                    eleLod = float.IsNaN(lodOff) ? float.PositiveInfinity : Mathf.Max(eleLod, lodOff);
                    if (em.Actions > 0 || em.Wall) eleNow.Add((em.Wall ? "wall " : "") + em.Now + " (" + em.Actions + " reaches, most turned " + em.SwingBone + " " + F(em.Swing) + " deg)");
                }
            float eleSlideMean = eleSlideTime > 0f ? eleSlideSum / eleSlideTime : 0f;
            float eleWalkSlide = eleWalkTime > 0f ? eleWalkSum / eleWalkTime : 0f, eleSpotSlide = eleTurnTime > 0f ? eleTurnSum / eleTurnTime : 0f;
            float eleCurveSlide = eleCurveTime > 0f ? eleCurveSum / eleCurveTime : 0f, eleMixSlide = eleMixTime > 0f ? eleMixSum / eleMixTime : 0f;
            Log("      elephant bones: the fastest " + eleJumpWhat + "; the fastest turning " + eleSpinWhat + "; the body at its most " + eleRootWhat);
            Log("      elephant bones: the sharpest change of speed " + F(eleKick) + " m/s2: " + eleKickWhat);
            Log("      elephant trunk: short of the coil by up to " + F(eleMiss) + " m" + eleMissWhere);
            Check("P38 every elephant stands, grazes, walks, turns and catches from its clips (8: idle, graze, walk, turn, walking turn left / right, grab, miss) on its own clock (the wall one stands): at rest it grazes and strolls, after someone its head comes up; frame by frame on its clock no bone faster than "
                  + F(EleBoneMost) + " m/s, changing speed by more than " + F(EleKickMost) + " m/s2 between two frames or turning faster than " + F(EleSpinMost) + " deg/s, its body under " + F(EleRootMost) + " m/s, " + F(EleRootTurnMost) + " deg/s and " + F(EleRootAccelMost) + " m/s2 of speed change; its feet by the metres walked and the degrees turned, a planted foot's sole hardly sliding (under 0.3 m/s on average) walking straight, walking round its curve, turning on the spot and in the blends between them, and in all; its trunk wound round the one caught (90 to 260 deg) or round the air when it catches no one",
                  eleMotions == T.Elephants + 1 && eleLive == eleMotions && eleWall == 1 && eleClips == 8 && eleSwing > 3f && eleActions > 0 && eleFits > 0
                      && eleGrazeBeat > 4f && eleGraze > .9f && eleGrazeT > 1f && (eleStrollBeat < 4f || eleStrollM > .5f) && eleAlert > .9f && eleEmptyFull > .4f
                      && eleJump < EleBoneMost && eleKick < EleKickMost && eleSpin < EleSpinMost && eleRootV < EleRootMost && eleRootW < EleRootTurnMost && eleRootA < EleRootAccelMost
                      && eleCoil > 200f && eleEmpty > 250f && eleLod < .15f && eleMiss < .05f && eleStretch < 1.21f && eleWalk > .5f && eleTurn > .2f && eleCurve > .5f && (eleWalkTime < .1f || eleWalkSlide < .3f) && eleSpotSlide < .3f && eleTurnTime > .5f
                      && (eleCurveTime < .1f || eleCurveSlide < .3f) && eleMixSlide < .3f && eleSlideMean < .3f && eleSlideTime > 2f
                      && earGap > 2.5f && idleTrunk < 2.38f,
                  eleMotions + " elephants, " + eleLive + " posed, " + eleClips + " clips, " + eleActions + " reaches, the trunk fitted " + eleFits + " frames, wound up to " + F(eleCoil)
                      + " deg round someone and " + F(eleEmpty) + " round the air (more than once round for " + F(eleEmptyFull) + " s), stretched up to x" + eleStretch.ToString("0.00", CultureInfo.InvariantCulture) + ", short of the coil by up to " + F(eleMiss)
                      + " m; the walk weighed up to " + F(eleWalk) + ", the turn " + F(eleTurn) + ", the walking turn " + F(eleCurve) + "; a planted sole slid " + F(eleWalkSlide) + " m/s on average walking straight (over " + F(eleWalkTime)
                      + " s), " + F(eleCurveSlide) + " walking round its curve (over " + F(eleCurveTime) + " s), " + F(eleSpotSlide) + " turning on the spot (over " + F(eleTurnTime) + " s), "
                      + F(eleMixSlide) + " in the blends (over " + F(eleMixTime) + " s), " + F(eleSlideMean) + " in all (over " + F(eleSlideTime) + " s, fastest "
                      + F(eleSlide) + "); grazed " + F(eleGrazeT) + " s of " + F(eleGrazeBeat) + " s of grazing beats at rest (weighed up to " + F(eleGraze) + "), strolled " + F(eleStrollM) + " m in " + F(eleStrollBeat) + " s of strolling beats at rest, the head up after someone up to " + F(eleAlert)
                      + "; the fastest bone " + F(eleJump) + " m/s, its speed changing by up to " + F(eleKick) + " m/s2, turning " + F(eleSpin) + " deg/s; the body up to " + F(eleRootV) + " m/s, " + F(eleRootW) + " deg/s, " + F(eleRootA) + " m/s2; the ears of two elephants at least " + F(earGap) + " m apart; the trunk before a reach at most " + F(idleTrunk) + " m along its bones (its own 2.358); the least bone turn "
                      + F(eleMotions > 0 ? eleSwing : 0f) + " deg, LOD1 off the full mesh at most " + F(eleLod) + " m; " + string.Join("; ", eleNow));
            // 12-22 (the coordinator, after the user on the crab): the coil closes round the caught one's neck, not anywhere in
            // the ring - drawn and judged; its middle followed them no faster than T.ReachV
            float eleReachMost = 0f;
            if (zoo != null) foreach (var he in zoo.GetComponentsInChildren<HuntingElephant>(true)) eleReachMost = Mathf.Max(eleReachMost, he.ReachMost);
            Check("P38b every elephant's catch closes its coil round the caught one's neck (as this PC draws them): the first frame it holds them their neck within "
                  + F(T.GrabNeck) + " m (+0.03) of the drawn coil's middle across its axis and " + F(T.GrabNeckUp) + " m (+0.03) along it, judged within " + F(T.GrabNeck)
                  + "; the coil's middle after them no faster than " + F(T.ReachV) + " m/s",
                  eleCloses > 0 && eleCloseAcross <= T.GrabNeck + .03f && eleCloseAlong <= T.GrabNeckUp + .03f && eleCloseDevice <= T.GrabNeck + 1e-4f && eleReachMost <= T.ReachV + .01f,
                  eleCloses + " catches; their necks at most " + F(eleCloseAcross) + " m across (" + eleCloseWhat + ") and " + F(eleCloseAlong) + " m along the drawn coil's middle, "
                      + F(eleCloseDevice) + " m judged; the coil's middle at most " + F(eleReachMost) + " m/s");
            int girMotions = 0, girLive = 0, girClips = 0;
            float girSwing = float.MaxValue, girDown = 0f, girUp = 0f, girLod = 0f, girSprig = 0f, girChew = 0f;
            var girNow = new List<string>();
            if (zoo != null)
                foreach (var gm in zoo.GetComponentsInChildren<GiraffeMotion>(true))
                {
                    girMotions++;
                    if (gm.Live) girLive++;
                    girSwing = Mathf.Min(girSwing, gm.Swing);
                    girClips = gm.Clips;
                    girDown = Mathf.Max(girDown, gm.NeckGapDown);
                    girUp = Mathf.Max(girUp, gm.NeckGapUp);
                    girSprig = Mathf.Max(girSprig, gm.SprigShown);
                    girChew = Mathf.Max(girChew, gm.ChewMost);
                    float lodOff = LodGap(gm);
                    girLod = float.IsNaN(lodOff) ? float.PositiveInfinity : Mathf.Max(girLod, lodOff);
                    girNow.Add(gm.Now + " (most turned " + gm.SwingBone + " " + F(gm.Swing) + " deg; its neck off the grey one down "
                               + F(gm.NeckGapDown) + ", up " + F(gm.NeckGapUp) + " deg)");
                }
            Check("P39 both giraffes eat and chew from their clips (2) where their grey necks are in the cycle, the necks along the grey ones, a sprig of leaves in the mouth while they chew",
                  girMotions == T.NeckR.Length && girLive == girMotions && girClips == 2 && girSwing > 10f && girDown < 10f && girUp < 10f && girLod < .15f
                      && girSprig > 3f && girChew > 10f,
                  girMotions + " giraffes, " + girLive + " posed, " + girClips + " clips, the sprig shown up to " + F(girSprig) + " s of a cycle, the jaw turned up to "
                      + F(girChew) + " deg chewing, LOD1 off the full mesh at most " + F(girLod) + " m; "
                      + string.Join("; ", girNow));
            Check("P39a the giraffes' judged back and lowered neck lie on their skin (BakeMesh): the skin's top within 0.06 m of the walked floor all along",
                  girFloorDone[0] && girFloorDone[1] && girRays[0] > 60 && girRays[1] > 70 && Mathf.Max(girSkinAbove[0], girSkinAbove[1], girSkinBelow[0], girSkinBelow[1]) < .06f,
                  "giraffe 0: skin over the floor up to " + F(girSkinAbove[0]) + " m, under it " + F(girSkinBelow[0]) + " m (" + girRays[0] + " rays); giraffe 1: "
                      + F(girSkinAbove[1]) + " / " + F(girSkinBelow[1]) + " m (" + girRays[1] + " rays)");
            Check("P39b the lowered giraffes' mouths in their troughs' greens (inside the trough, 9.3 - 9.8 m up)",
                  girFloorDone[0] && girFloorDone[1] && girMouthOut[0] < .05f && girMouthOut[1] < .05f && girMouthY[0] > 9.3f && girMouthY[0] < 9.8f && girMouthY[1] > 9.3f && girMouthY[1] < 9.8f,
                  "giraffe 0: the mouth's tip " + F(girMouthY[0]) + " m up, " + F(girMouthOut[0]) + " m outside; giraffe 1: " + F(girMouthY[1]) + " m, " + F(girMouthOut[1]) + " m outside");
            if (dressing == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (RenderSettings.sun == null)
            {
                RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1f;
                var sun = new GameObject("Play check sun").AddComponent<Light>();
                sun.type = LightType.Directional; sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(50f, 20f, 0f);
                RenderSettings.sun = sun;
                DynamicGI.UpdateEnvironment();
            }
            int bladesDrawn = 0;
            var cam = new GameObject("Play check camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = .05f; cam.farClipPlane = 900f;
            try
            {
                Vector3 Around(int k, float r, float turn, float above)
                {
                    float y = T.LineGround(k, r).y + above;
                    return T.P(T.LineBearing(k, r) + turn, r, y);
                }
                Vector3 wheel = T.LineGround(0, T.WinchR - .45f, .8f);
                PlayShot(cam, "rm_play_winch_close", Around(0, T.WinchR - 4.6f, 4.5f, 1.9f), wheel, 46f);
                PlayShot(cam, "rm_play_winch_side", Around(0, T.WinchR - 1.4f, 7.5f, 1.4f), wheel, 50f);
                PlayShot(cam, "rm_play_winches_hill", Around(2, T.RailR + 1.5f, 0f, 5.5f), T.LineGround(2, T.WinchR - 2f, 1f), 64f);
                // zone 1: a rope post by the rail, the rail along the lane, a meat lump on its line
                Vector3 post = T.P(T.LineB[2], T.RailR + .45f, .8f);
                PlayShot(cam, "rm_play_z1_post", Around(2, T.LaneR, 5f, 1.5f), post, 50f);
                PlayShot(cam, "rm_play_z1_rail", Around(1, T.LaneR + 2.5f, -9f, 2.2f), T.P(T.LineB[1] + 2f, T.RailR, .7f), 60f);
                Transform lump = null;   // the shown lump farthest from its tiger (which runs at its heels)
                float far = -1f;
                foreach (var t in placed.GetComponentsInChildren<Transform>(false))
                    if (t.name.StartsWith("RM meat stand ", System.StringComparison.Ordinal))
                    {
                        float gap = float.MaxValue;
                        foreach (var g in placed.GetComponentsInChildren<Transform>(false))
                            if (g.name == "RM tiger " + t.name.Substring(14)) gap = Vector3.Distance(g.position, t.position);
                        if (gap > far) { far = gap; lump = t; }
                    }
                if (lump != null)
                {
                    Vector3 m = lump.position;
                    Vector3 side = Vector3.Cross(Vector3.up, lump.right).normalized;
                    PlayShot(cam, "rm_play_z1_meat", m + side * 1.3f + lump.right * .5f + Vector3.up * 3.4f, m, 26f);   // from above
                    // the rope tied to it, low from the side (12-21)
                    PlayShot(cam, "rm_play_z1_rope", m + side * 2.6f - lump.right * .6f + Vector3.up * .9f, m + lump.right * .6f, 45f);
                }
                // the crown seen from the floor (12-21), the flower bed, the trough's greens, the telescope
                PlayShot(cam, "rm_play_z6_crown_under", new Vector3(4f, 22f, 50f), new Vector3(0f, 33.5f, 54f), 40f);
                PlayShot(cam, "rm_play_z6_bed", new Vector3(5.5f, 2.4f, 2f), new Vector3(8.5f, .6f, 6f), 50f);
                PlayShot(cam, "rm_play_z3_trough", new Vector3(16.2f, 11f, 87.6f), new Vector3(18.22f, 9.3f, 89.61f), 50f);
                PlayShot(cam, "rm_play_z5_telescope", new Vector3(-21.5f, 15.2f, 86f), new Vector3(-23.9f, 15f, 90f), 55f);
                // zones 2 - 6 (12-21): one or two views each, from where a runner sees them, and the whole from outside
                PlayShot(cam, "rm_play_z2_board", new Vector3(-12f, 9f, 38f), new Vector3(0f, 0f, 54f), 60f);
                PlayShot(cam, "rm_play_z2_hayrack", new Vector3(28f, 4.5f, 56f), new Vector3(35.4f, 3f, 59f), 50f);
                PlayShot(cam, "rm_play_z2_gate", new Vector3(-18f, 2.5f, 47f), new Vector3(-25.4f, 2.6f, 51.8f), 55f);
                PlayShot(cam, "rm_play_z3_east", new Vector3(22f, 7f, 40f), new Vector3(40.4f, 4.4f, 52f), 60f);
                PlayShot(cam, "rm_play_z3_giraffes", new Vector3(14f, 7f, 82f), new Vector3(25.4f, 3.2f, 90.9f), 60f);
                PlayShot(cam, "rm_play_z4_bridge", new Vector3(-2f, 12f, 86f), new Vector3(6f, 8.6f, 96.7f), 60f);
                PlayShot(cam, "rm_play_z4_rocks", new Vector3(1f, 3f, 62f), new Vector3(1f, .5f, 72.8f), 55f);
                PlayShot(cam, "rm_play_z5_steps", new Vector3(-6f, 14f, 86f), new Vector3(-14.4f, 11f, 96.5f), 60f);
                PlayShot(cam, "rm_play_z5_pavilion", new Vector3(-12f, 16f, 78f), new Vector3(-24.6f, 17f, 90.5f), 60f);
                PlayShot(cam, "rm_play_z6_gate", new Vector3(0f, 2.2f, -12f), new Vector3(0f, 4f, 6f), 60f);
                PlayShot(cam, "rm_play_z6_cage", new Vector3(0f, 3f, 20f), new Vector3(0f, 12f, 70f), 70f);
                PlayShot(cam, "rm_play_overview", new Vector3(30f, 30f, -10f), new Vector3(0f, 5f, 54f), 60f);
                // the tigers' hill (12-21): the user's two views - its south end over the komodo pen from the forecourt, and the
                // north tier's end from the hill's north end - and its lawn close up
                PlayShot(cam, "rm_play_hill_south", RoyalMenagerieTimes.P(203f, 41f, 2.2f), RoyalMenagerieTimes.P(216f, 44f, 2.5f), 70f);
                PlayShot(cam, "rm_play_hill_north", RoyalMenagerieTimes.P(300f, 46f, 6.4f), RoyalMenagerieTimes.P(318f, 44f, 6f), 70f);
                PlayShot(cam, "rm_play_hill_lawn", RoyalMenagerieTimes.P(250f, 40f, 4.6f), RoyalMenagerieTimes.P(262f, 49f, 3.6f), 60f);
                PlayShot(cam, "rm_play_hill_wide", RoyalMenagerieTimes.P(262f, 22f, 9f), RoyalMenagerieTimes.P(262f, 48f, 3f), 70f);
                // the grass blades (12-21, the user: "시험 한 조각 만들기" -> "언덕 전체로 넓히기"): four views of the first test
                // piece and three of the whole hill (behind a runner on the lane, the hill's top, from the board), each with the
                // blades and the same without them, and the time a frame takes with and without from the whole-hill views
                var bladesHere = dressing.Blades;
                if (bladesHere != null)
                {
                    var bladeCentre = RoyalMenagerieDressing.BladeShotCentre;
                    float bladeR = RoyalMenagerieTimes.Radius(bladeCentre), bladeB = RoyalMenagerieTimes.Bearing(bladeCentre) + 360f;
                    Vector3 OnHill(float db, float dr, float up) =>
                        RoyalMenagerieTimes.P(bladeB + db, bladeR + dr, RoyalMenagerieTimes.Ground(Mathf.Clamp(bladeR + dr, 0f, RoyalMenagerieTimes.TierR1), bladeB + db) + up);
                    var bladeViews = new (string name, Vector3 eye, Vector3 at, float fov)[]
                    {
                        ("lane", RoyalMenagerieTimes.P(bladeB, bladeR - 10f, 2.6f), OnHill(0f, 1f, .2f), 60f),
                        ("close", OnHill(-3.5f, -2.5f, 1.4f), OnHill(1f, 1.5f, .1f), 55f),
                        ("down", OnHill(0f, 7f, 1.8f), OnHill(0f, -1f, 0f), 60f),
                        ("side", OnHill(11f, 0f, 1.6f), OnHill(0f, 0f, 0f), 55f),
                        ("game", RoyalMenagerieTimes.P(224f, RoyalMenagerieTimes.LaneR - 1.2f, 3.2f), RoyalMenagerieTimes.P(238f, RoyalMenagerieTimes.LaneR + 2f, 1.2f), 60f),
                        ("top", OnHill(-16f, 8f, 1.9f), OnHill(4f, 6f, .3f), 60f),
                        ("overview", RoyalMenagerieTimes.P(bladeB + 15f, 12f, 10f), RoyalMenagerieTimes.P(bladeB + 15f, 46f, 3f), 70f),
                        // the bank's foot from above the lane (12-21, "풀 넘어오지 말게 해") and the south end's wall
                        ("foot", RoyalMenagerieTimes.P(bladeB + 3f, RoyalMenagerieTimes.BankFoot - 1.4f, 1.6f), RoyalMenagerieTimes.P(bladeB + 3f, RoyalMenagerieTimes.BankFoot + .5f, 0f), 50f),
                        ("foot2", RoyalMenagerieTimes.P(bladeB - 18f, RoyalMenagerieTimes.BankFoot - 2.5f, 2.4f), RoyalMenagerieTimes.P(bladeB - 12f, RoyalMenagerieTimes.BankFoot + .8f, 0f), 50f),
                        ("end", RoyalMenagerieTimes.P(211f, 42f, 5.5f), RoyalMenagerieTimes.P(216.5f, 42f, RoyalMenagerieTimes.Ground(42f, 216.5f)), 55f),
                    };
                    var bladeTimes = new List<string>();
                    foreach (var bladeView in bladeViews)
                    {
                        PlayShot(cam, "rm_play_blades_" + bladeView.name, bladeView.eye, bladeView.at, bladeView.fov);
                        int[] bladeSeen = (int[])bladesHere.LastDrawn.Clone();
                        int seenTris = bladesHere.LastTriangles;
                        // the same with the near mesh in every cell (the same thinning): what changing meshes changes
                        // (12-21, the user: "LOD가 그때그때 바껴서"); compared picture to picture after the run
                        if (bladeView.name == "lane" || bladeView.name == "top" || bladeView.name == "game")
                        {
                            RoyalMenagerieDressing.HillBlades.ForceLod = 0;
                            PlayShot(cam, "rm_play_blades_" + bladeView.name + "_allnear", bladeView.eye, bladeView.at, bladeView.fov);
                            RoyalMenagerieDressing.HillBlades.ForceLod = -1;
                        }
                        bool timed = bladeView.name == "lane" || bladeView.name == "game" || bladeView.name == "top" || bladeView.name == "overview";
                        double onMs = timed ? FrameMs(cam, 20) : 0;
                        bladesHere.enabled = false;
                        PlayShot(cam, "rm_play_blades_" + bladeView.name + "_off", bladeView.eye, bladeView.at, bladeView.fov);
                        double offMs = timed ? FrameMs(cam, 20) : 0;
                        bladesHere.enabled = true;
                        if (timed) bladeTimes.Add(bladeView.name + " " + onMs.ToString("0.00", CultureInfo.InvariantCulture) + " / " + offMs.ToString("0.00", CultureInfo.InvariantCulture));
                        Log("      blades " + bladeView.name + ": cells near " + bladeSeen[0] + " / middle " + bladeSeen[1] + " / far " + bladeSeen[2] + ", " + seenTris.ToString("N0", CultureInfo.InvariantCulture) + " triangles");
                        if (bladeView.name == "lane") bladesDrawn = bladeSeen[0] + bladeSeen[1] + bladeSeen[2];
                    }
                    Log("      blades: a frame with / without, ms (1600 x 900, the copy's GPU): " + string.Join(", ", bladeTimes));
                }
                var bladeShader = bladesHere != null ? Resources.Load<Material>("RoyalMenagerie/Materials/RM_HillBlades") : null;
                Check("P31 grass blades over the whole tigers' hill: its cells, the mask, the shader compiled, drawn from the lane",
                      !RoyalMenagerieDressing.BladesOn || bladesHere != null && bladesHere.Cells >= 1000 && bladesHere.MaskReady && bladeShader != null
                          && bladeShader.shader.isSupported && !ShaderUtil.ShaderHasError(bladeShader.shader) && bladesDrawn > 0,
                      bladesHere == null ? "no HillBlades" : bladesHere.Cells + " cells, mask " + (bladesHere.MaskReady ? "made" : "MISSING") + ", shader "
                          + (bladeShader == null ? "no material" : bladeShader.shader.name + (bladeShader.shader.isSupported ? "" : " UNSUPPORTED") + (ShaderUtil.ShaderHasError(bladeShader.shader) ? " WITH ERRORS" : " ok"))
                          + ", " + bladesDrawn + " cells drawn from the lane, " + bladesHere.Pushers + " pushers now");
                // the water (12-21, the user: "물 표현은 목포수 그에따른 바닥 물 상호작용 물반사 등등 계산하여 물그래픽이 압도하는 현상이
                // 있으면 좋겠어", "입자 30~40만개 도 활용 할 수 있으면 해"): the pool, the pond and the waterfall solved on the GPU,
                // 345,000 particles. Pictures of the fall, the plunge, the brink, the reflections, the pond and a pawn falling in
                // (0.25 s and 0.8 s after); the time a frame takes with and without it, and the solver's own time a frame
                if (RoyalMenagerieDressing.WaterOn)
                {
                    var wat = dressing.Water;
                    string watNote;
                    bool watOk = false;
                    if (wat == null || !wat.Ready) watNote = "no RoyalMenagerieWater (compute shaders " + (SystemInfo.supportsComputeShaders ? "supported" : "NOT supported") + ")";
                    else
                    {
                        var watViews = new (string name, Vector3 eye, Vector3 at, float fov)[]
                        {
                            ("fall", V(5f, 2.6f, 67f), V(5f, 3.4f, 88f), 60f),
                            ("plunge", V(4f, 1.2f, 79f), V(5f, -.4f, 86.2f), 55f),
                            ("side", V(16f, 2.5f, 82.5f), V(3f, 2f, 87.5f), 55f),
                            ("brink", V(3f, 10f, 93f), V(4f, -.6f, 82f), 60f),
                            ("reflect", V(-22f, .7f, 73f), V(6f, 1.5f, 87f), 50f),
                            ("pond", V(0f, 11f, 92f), V(9f, 7.8f, 101f), 60f),
                            ("wide", V(6f, 16f, 62f), V(5f, 0f, 85f), 60f),
                            ("top", V(5f, 13f, 80f), V(5f, -.6f, 86.2f), 50f),
                            // the rocks behind the fall and the water over them (12-22), from near and from its two ends
                            ("near", V(8f, 3f, 76f), V(4f, 3.6f, 87f), 60f),
                            ("west", V(-9f, 2.2f, 78f), V(1f, 3f, 87.5f), 55f),
                            ("east", V(17f, 5f, 76f), V(8f, 3.2f, 87f), 55f),
                        };
                        var watTimes = new List<string>();
                        wat.UpdateSun();                          // this check's sun, lit a moment ago
                        wat.TimeFrames(2);
                        foreach (var watView in watViews)
                        {
                            PlayShot(cam, "rm_play_water_" + watView.name, watView.eye, watView.at, watView.fov);
                            if (watView.name != "fall" && watView.name != "wide") continue;
                            wat.gameObject.SetActive(false);
                            PlayShot(cam, "rm_play_water_" + watView.name + "_off", watView.eye, watView.at, watView.fov);
                            wat.gameObject.SetActive(true);
                            // a frame with it and without, in turns, five pairs: the middle difference of the five (the copy's
                            // GPU is shared - one pair alone swung by 20 ms, a part's share came out -19.5 ms, 12-21 night)
                            double WatPairs(Action watOffNow, Action watBack, out double watWithMs)
                            {
                                var watDiffs = new List<double>();
                                var watWiths = new List<double>();
                                for (int watK = 0; watK < 5; watK++)
                                {
                                    double watA = FrameMs(cam, 6);
                                    watOffNow();
                                    double watB = FrameMs(cam, 6);
                                    watBack();
                                    watDiffs.Add(watA - watB);
                                    watWiths.Add(watA);
                                }
                                watDiffs.Sort();
                                watWiths.Sort();
                                watWithMs = watWiths[2];
                                return watDiffs[2];
                            }
                            double watCost = WatPairs(() => wat.gameObject.SetActive(false), () => wat.gameObject.SetActive(true), out double watOnMs);
                            watTimes.Add(watView.name + " " + watOnMs.ToString("0.00", CultureInfo.InvariantCulture) + " / " + (watOnMs - watCost).ToString("0.00", CultureInfo.InvariantCulture));
                            // what each part costs: the frame again with that part off (the surfaces, the sheet, the cloud at its
                            // foot, the particles, the mist alone, the walls' shimmer, the reflection's march alone), in turns as above
                            var watParts = new List<string>();
                            foreach (var watPart in new[] { "surfaces", "fall", "cloud", "dots", "mist", "shimmer", "march" })
                            {
                                var watOff = new List<GameObject>();
                                var watMats = new List<(Material mat, string prop, float was)>();
                                void PartOff(string watChild)
                                {
                                    var watTr = wat.transform.Find(watChild);
                                    if (watTr != null && watTr.gameObject.activeSelf) { watTr.gameObject.SetActive(false); watOff.Add(watTr.gameObject); }
                                }
                                void PartZero(string watChild, string watProp)
                                {
                                    var watTr = wat.transform.Find(watChild);
                                    var watMr = watTr != null ? watTr.GetComponent<MeshRenderer>() : null;
                                    if (watMr == null || watMr.sharedMaterial == null || !watMr.sharedMaterial.HasProperty(watProp)) return;
                                    watMats.Add((watMr.sharedMaterial, watProp, watMr.sharedMaterial.GetFloat(watProp)));
                                    watMr.sharedMaterial.SetFloat(watProp, 0f);
                                }
                                void PartAllOff()
                                {
                                    if (watPart == "surfaces") { PartOff("RM waterfall pool's water"); PartOff("RM crocodiles' pond's water"); }
                                    else if (watPart == "fall") PartOff("RM waterfall");
                                    else if (watPart == "cloud") PartOff("RM waterfall's spray cloud");
                                    else if (watPart == "dots") PartOff("RM water's spray, drops, foam and mist");
                                    else if (watPart == "mist") PartZero("RM water's spray, drops, foam and mist", "_MistAlpha");
                                    else if (watPart == "shimmer") PartOff("RM pool's walls: wet band and shimmer");
                                    else { PartZero("RM waterfall pool's water", "_SSRSteps"); PartZero("RM crocodiles' pond's water", "_SSRSteps"); }
                                }
                                void PartBack()
                                {
                                    foreach (var watGo in watOff) watGo.SetActive(true);
                                    foreach (var (watM, watP, watV) in watMats) watM.SetFloat(watP, watV);
                                    watOff.Clear();
                                    watMats.Clear();
                                }
                                double partCost = WatPairs(PartAllOff, PartBack, out _);
                                watParts.Add(watPart + " " + partCost.ToString("0.0", CultureInfo.InvariantCulture));
                            }
                            watTimes.Add("(" + watView.name + " by part: " + string.Join(", ", watParts) + ")");
                        }
                        // a pawn falling into the pool: the splash 0.25 s on, its rings 0.8 s on
                        Vector3 watSplash = V(-6f, RoyalMenagerieWater.PoolLevel, 78f);
                        wat.Splash(zoo.TransformPoint(watSplash), 1.2f);
                        wat.TimeFrames(15);
                        PlayShot(cam, "rm_play_water_splash", V(-9.5f, 1.6f, 73.2f), watSplash + V(0f, .3f, .5f), 45f);
                        wat.TimeFrames(33);
                        PlayShot(cam, "rm_play_water_splash_rings", V(-6f, 4.5f, 72.2f), watSplash + V(0f, 0f, 1.5f), 50f);
                        double watSolveMs = wat.TimeFrames(30);
                        var watN = wat.Measure();
                        Log("      water along the fall's middle (r: churn / foam / wave cm):" + watN.profile);
                        string watShaders = "";
                        foreach (var watName in new[] { "RM_PoolWater", "RM_Waterfall", "RM_SprayCloud", "RM_WaterParticles", "RM_WaterShimmer" })
                        {
                            var watSh = Resources.Load<Shader>("RoyalMenagerie/Water/" + watName);
                            if (watSh == null || !watSh.isSupported || ShaderUtil.ShaderHasError(watSh))
                                watShaders += " " + watName + (watSh == null ? " missing" : !watSh.isSupported ? " unsupported" : " with errors");
                        }
                        var watCs = Resources.Load<ComputeShader>("RoyalMenagerie/Water/RM_Water");
                        int watCsErrors = 0;
                        if (watCs == null) watShaders += " RM_Water.compute missing";
                        else
                            foreach (var watMsg in ShaderUtil.GetComputeShaderMessages(watCs))
                                if (watMsg.severity.ToString() == "Error") { watCsErrors++; Log("      RM_Water.compute: " + watMsg.message + " (line " + watMsg.line + ")"); }
                        float watStability = 9.81f * watN.poolMaxSymbol / 3600f;
                        watOk = watShaders.Length == 0 && watCsErrors == 0 && dressing.WaterPicturesHidden > 0
                                && watN.spray >= RoyalMenagerieWater.SprayCount * .8f && watN.drops >= RoyalMenagerieWater.DropCount * .8f
                                && watN.flecks >= RoyalMenagerieWater.FleckCount * .5f && watN.mist >= RoyalMenagerieWater.MistCount * .8f
                                && watN.waveRms > .0008f && watN.waveRms < .08f && watN.waveMax < .59f && watN.pondWaveRms > .0002f && watN.pondWaveRms < .03f
                                && watN.poolTaps == 113 && watN.poolFit < .06f && watStability < 3.2f;
                        watNote = "particles alive: spray " + watN.spray + " / " + RoyalMenagerieWater.SprayCount + ", drops " + watN.drops + " / " + RoyalMenagerieWater.DropCount
                                  + ", foam flecks " + watN.flecks + " / " + RoyalMenagerieWater.FleckCount + ", mist " + watN.mist + " / " + RoyalMenagerieWater.MistCount
                                  + " (highest spray " + F(watN.highestSpray) + " m); the pool's waves rms " + F(watN.waveRms * 100f) + " cm, highest " + F(watN.waveMax * 100f)
                                  + " cm, the pond's rms " + F(watN.pondWaveRms * 100f) + " cm, the pool's foam " + F(watN.foamMean) + "; kernel " + watN.poolTaps + " taps, fit "
                                  + F(watN.poolFit * 100f) + " % (pond " + F(watN.pondFit * 100f) + " %), long waves as over " + F(watN.poolLongDepth) + " m, g G dt^2 "
                                  + F(watStability) + "; " + dressing.WaterPicturesHidden + " grey water pictures off" + (watShaders.Length > 0 ? ";" + watShaders : "")
                                  + (watCsErrors > 0 ? "; RM_Water.compute " + watCsErrors + " errors" : "");
                        Log("      water: a frame with / without it, ms (1600 x 900, the copy's GPU): " + string.Join(", ", watTimes) + "; the solver alone "
                            + watSolveMs.ToString("0.00", CultureInfo.InvariantCulture) + " ms a frame (" + (RoyalMenagerieWater.ParticleCount / 10000) + "만 "
                            + (RoyalMenagerieWater.ParticleCount % 10000 / 1000) + "천 particles)");
                    }
                    Check("P32 the water: the pool, the pond and the waterfall solved on the GPU, 345,000 particles alive, the pond's waves under 3 cm rms, the shaders compiled, the grey pictures off",
                          watOk, watNote);
                }
                // from outside the cage, low and high, all round (12-21, the user: "밖에서 보면 안쪽까지 보임"): nothing hollow
                // may show through the bars
                if (HasArg("-rmOutside"))
                    for (int ob = 0; ob < 360; ob += 30)
                        foreach (float oy in new[] { 2.5f, 9f })
                            PlayShot(cam, "rm_play_out_" + ob.ToString("000") + "_" + (oy < 5f ? "low" : "high"),
                                     RoyalMenagerieTimes.P(ob, RoyalMenagerieTimes.CageR + 7f, oy), RoyalMenagerieTimes.P(ob, RoyalMenagerieTimes.CageR - 14f, oy - 1.5f), 70f);
                // the way's chevron decals (12-21): from behind a runner a third of the way into each walked line
                int wayShot = 0;
                foreach (var wayLine in RoyalMenagerieWayDecals.WalkedLines())
                {
                    float wayLen = 0f;
                    for (int i = 1; i < wayLine.Length; i++) wayLen += Vector3.Distance(wayLine[i - 1], wayLine[i]);
                    float wayAt = wayLen * .3f;
                    Vector3 wayHere = wayLine[0], wayDir = Vector3.forward;
                    for (int i = 1; i < wayLine.Length; i++)
                    {
                        Vector3 wayLeg = wayLine[i] - wayLine[i - 1];
                        if (wayLeg.magnitude < 1e-4f) continue;
                        wayDir = wayLeg.normalized;
                        if (wayAt <= wayLeg.magnitude || i == wayLine.Length - 1) { wayHere = wayLine[i - 1] + wayDir * Mathf.Min(wayAt, wayLeg.magnitude); break; }
                        wayAt -= wayLeg.magnitude;
                    }
                    PlayShot(cam, "rm_play_way_" + wayShot++, wayHere - wayDir * 5f + Vector3.up * 3.6f, wayHere + wayDir * 8f, 60f);
                }
                // the rigged animals (12-21): the first of each, from its side and a little ahead, near and far
                var seen = new HashSet<string>();
                foreach (var a in dressing.Animals)
                {
                    string kind = a.name.Contains("(wall)") ? "Elephant_wall" : a.Model != null ? a.Model.name.Replace("RM_A_", "") : a.name;
                    if (!seen.Add(kind)) continue;
                    float size = kind.StartsWith("Giraffe") ? 16f : kind.StartsWith("Elephant") || kind == "Orangutan" ? 11f : kind == "Crab" ? 5f : 7f;
                    float high = kind.StartsWith("Giraffe") ? 5f : kind.StartsWith("Elephant") || kind == "Orangutan" ? 2.6f : .9f;
                    Vector3 at = a.transform.position + Vector3.up * high;
                    // the wall elephant stands half inside the east tier: seen from the board's pit (its west flank)
                    Vector3 side = a.transform.right * (kind == "Elephant_wall" ? -1f : 1f);
                    Vector3 eye = at + side * size * .8f + a.transform.forward * size * .55f + Vector3.up * size * .2f;
                    PlayShot(cam, "rm_play_a_" + kind.ToLowerInvariant(), zoo.InverseTransformPoint(eye), zoo.InverseTransformPoint(at), 45f);
                    Vector3 away = at + side * size * 1.8f + a.transform.forward * size * 1.2f + Vector3.up * size * .9f;
                    PlayShot(cam, "rm_play_a_" + kind.ToLowerInvariant() + "_far", zoo.InverseTransformPoint(away), zoo.InverseTransformPoint(at), 50f);
                    // the same near shot on the 60 % mesh (the LOD's before / after)
                    var lod = a.GetComponentInChildren<LODGroup>();
                    if (lod != null)
                    {
                        lod.ForceLOD(1);
                        PlayShot(cam, "rm_play_a_" + kind.ToLowerInvariant() + "_lod1", zoo.InverseTransformPoint(eye), zoo.InverseTransformPoint(at), 45f);
                        lod.ForceLOD(-1);
                    }
                }
                // every tiger (12-22, the user's decision 4): the six are spread over the cycle, so between them most stages
                // are in the pictures - from its left, a little ahead, the stage in the log
                foreach (var tm in zoo.GetComponentsInChildren<TigerMotion>(true))
                {
                    var tMover = tm.GetComponentInParent<MeatLineTiger>();
                    var tt = tMover != null ? tMover.transform : tm.transform;
                    Vector3 tAt = tm.transform.position + Vector3.up * .7f;
                    Vector3 tLeft = Vector3.ProjectOnPlane(-tt.right, Vector3.up).normalized, tAhead = Vector3.ProjectOnPlane(tt.forward, Vector3.up).normalized;
                    string tName = "rm_play_a_tiger_k" + (tMover != null ? tMover.Index : 0);
                    PlayShot(cam, tName, zoo.InverseTransformPoint(tAt + tLeft * 5.2f + tAhead * 3.4f + Vector3.up * 1.6f), zoo.InverseTransformPoint(tAt), 45f);
                    Log("      " + tName + ": " + tm.Now);
                }
            }
            finally { Object.Destroy(cam.gameObject); }
        }

        // The time one frame of this camera takes at 1600 x 900 (render and wait for it), n times over.
        static double FrameMs(Camera cam, int n)
        {
            var texture = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var before = RenderTexture.active;
            try
            {
                texture.Create();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < n; i++)
                {
                    var request = new RenderPipeline.StandardRequest { destination = texture };
                    if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(cam, request))
                        RenderPipeline.SubmitRenderRequest(cam, request);
                    else { cam.targetTexture = texture; cam.Render(); cam.targetTexture = null; }
                    RenderTexture.active = texture;
                    one.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);
                }
                watch.Stop();
                return watch.Elapsed.TotalMilliseconds / n;
            }
            finally
            {
                RenderTexture.active = before;
                Object.DestroyImmediate(one);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        static void PlayShot(Camera cam, string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            const int width = 1600, height = 900;
            cam.transform.position = zoo.TransformPoint(eye);
            cam.transform.rotation = Quaternion.LookRotation(zoo.TransformPoint(target) - zoo.TransformPoint(eye), Vector3.up);
            cam.fieldOfView = fieldOfView;
            cam.aspect = (float)width / height;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(cam, request))
                    RenderPipeline.SubmitRenderRequest(cam, request);
                else { cam.targetTexture = texture; cam.Render(); cam.targetTexture = null; }
                RenderTexture.active = texture;
                picture = new Texture2D(width, height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(RoyalMenagerieValidation.Folder, name + ".png"), picture.EncodeToPNG());
                Log("      picture " + name + ".png (in Play)");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        static double MinHitGap(StandIn s)
        {
            double gap = double.PositiveInfinity;
            for (int i = 1; i < s.Hits.Count; i++) gap = Math.Min(gap, s.Hits[i].at - s.Hits[i - 1].at);
            return gap;
        }

        static double MinGap(StandIn s)
        {
            double gap = double.PositiveInfinity;
            for (int i = 1; i < s.Launches.Count; i++) gap = Math.Min(gap, s.Launches[i].at - s.Launches[i - 1].at);
            return gap;
        }

        static string Hits(StandIn s)
        {
            var parts = new List<string>();
            foreach (var h in s.Hits) parts.Add("clock " + F(h.at) + " s push " + h.push.ToString("0.0") + (h.down > 0f ? " down " + F(h.down) + " s" : "") + (h.drop ? " let go" : ""));
            return s.Hits.Count + " hits" + (parts.Count > 0 ? ": " + string.Join(", ", parts.GetRange(0, Math.Min(6, parts.Count))) + (parts.Count > 6 ? ", ..." : "") : "");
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
            ObstacleClock.UseOnlineSize(false);
            RoyalMenagerieWater.RunUnseen = false;
            CrabMotion.PoseUnseen = false;
            CrabMotion.CheckShift = 0.0;
            CrabMotion.CheckQuiet = false;
            CrabRealGone();
            CrabRunGone();
            CrabPhysicsBack();
            KangarooMotion.PoseUnseen = false;
            OrangutanMotion.PoseUnseen = false;
            TigerMotion.PoseUnseen = false;
            CrocodileMotion.PoseUnseen = false;
            CrocodileMotion.Measure = false;
            ElephantMotion.PoseUnseen = false;
            HuntingElephant.CheckRestBeats = 0;
            RealPawnGone();
            CrocRealGone();
            GiraffeMotion.PoseUnseen = false;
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
