using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using B = ChessFight.PawnRush.RoyalIcePondBuilder;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush.Editor
{
    // Checks for the royal ice pond's grey box (왕실 얼음 연못, R1120), in Edit mode only: the prefab built by
    // RoyalIcePondBuilder in a scratch scene, the section checks (SectionValidator), what is there, floors (a ray down),
    // which faces can be held, where the climbs top out (RagdollPawn's probe), the clock's functions over a cycle, the
    // ice house's draw over many seeds, how much of the way the game's camera sees (OrbitCamera from behind every 2 m
    // along the progress path: the next 40 m, R1119's 70 % and 15 % rules, the next landmark at each beat's start), and
    // pictures with every device where the shared clock has it (IRampartPreview, IIcePondPicture). Nobody runs it here.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalIcePondValidation.RunBatch -logFile <file>
    //         (Tools/Run-RoyalIcePond.ps1 does it on a copy of the project)
    // Results: Logs/RoyalIcePondValidation/pond.txt, way.txt and *.png.
    public static class RoyalIcePondValidation
    {
        public const string Folder = "Logs/RoyalIcePondValidation";
        const string Report = "pond.txt", WayReport = "way.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Early_1-6_RoyalIcePond.prefab";
        const float Hug = .23f;   // RagdollTuning climbHug

        static readonly List<string> failures = new List<string>();
        static Transform frame;
        static Camera camera;

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string Vs(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static void Log(string value, string file = Report)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, file), value + "\n");
            if (value.Length > 0 && file == Report) Debug.Log("[RoyalIcePond] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name + ": " + detail);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Ice Pond (Edit)", false, 217)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            File.WriteAllText(Path.Combine(Folder, Report), "R1120 royal ice pond checks (" + stamp + "). Edit mode, not a play test: no pawn runs it.\n");
            File.WriteAllText(Path.Combine(Folder, WayReport), "R1120 royal ice pond: what the game's camera sees of the way (" + stamp + ")\n");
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
            var pond = go.GetComponent<RoyalIcePondSection>();
            var section = go.GetComponent<PawnRushSection>();
            if (pond == null || section == null) { Check("E0 prefab", false, "no RoyalIcePondSection or PawnRushSection"); return; }
            B.Build(pond);
            var content = go.transform.Find(RoyalIcePondSection.ContentName);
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
                  (section.ExitLocal.position - V(0f, T.DeckY - T.BankY, T.ExitZ)).magnitude < .01f,
                  Vs(section.EntryLocal.position) + " -> " + Vs(section.ExitLocal.position));

            Log("");
            Log("== What is there");
            void Count<TC>(string what, int expected) where TC : Component
            {
                int n = content.GetComponentsInChildren<TC>(true).Length;
                Check("E2 " + what, n == expected, n + " (expected " + expected + ")");
            }
            Count<IceSawCart>("saw carts", T.Rails.Length);
            Count<IceSawStrip>("saw strips", T.Rails.Length * T.StripSegments);
            Count<SkateCarousel>("skating carousel", 1);
            Count<PondFloe>("floes", T.RingN[0] + T.RingN[1]);
            Count<EaveSnow>("the eave's snow sweep", 1);
            Count<GlazeBridge>("the bridge's glaze", 1);
            Count<RoofAvalanche>("the ice house's avalanche", 1);
            Count<IceFloor>("the ice's slip (IceSlips " + B.IceSlips + ")", B.IceSlips ? 1 : 0);
            Count<CourseCheckpoint>("checkpoints", 9);
            Count<ProgressPath>("progress path", 1);
            Count<IntendedGap>("crossings in the air (the carousel, the floes)", 2);
            var kills = new List<string>();
            int waters = 0;
            foreach (var k in content.GetComponentsInChildren<KillVolume>(true))
            {
                kills.Add(k.name);
                if (k.name.Contains("water") && Mathf.Abs(k.RespawnDelay - 1.5f) < .01f) waters++;
            }
            Check("E3 the floors that end a run (deep, the pond's water 1.5 s)", kills.Count == 2 && waters == 1,
                  kills.Count + " kill volumes, " + waters + " of them water at 1.5 s");
            // 12-25, the user: "산사태 구간에 두 번 물에 떨어지는 사운드가 있는데": one water only, or a fall through both splashes twice
            var wet = content.GetComponentsInChildren<WaterZone>(true);
            Check("E3 one water over the whole pond (a fall splashes once)", wet.Length == 1 && content.GetComponentsInChildren<GardenSplashPool>(true).Length == 1, wet.Length + " water zones");
            int handles = 0;
            foreach (var c in content.GetComponentInChildren<SkateCarousel>(true).GetComponentsInChildren<GrabOnlySurface>(true)) handles++;
            Check("E3 the carousel's handles are held with the grab button only (GrabOnlySurface)", handles == T.Arms, handles + " grab-only handles");

            // The user, 12-25: "체크포인트가 좁게 있어서 체크포인트 구간으로 안가면 갱신이 안돼": across the whole way there is no gap to run
            // through beside a checkpoint's triggers (a pawn's middle, 0.8 m up, every 0.3 m).
            Log("");
            Log("== Checkpoints over the whole way");
            var points = new Dictionary<int, CourseCheckpoint>();
            foreach (var cp in content.GetComponentsInChildren<CourseCheckpoint>(true)) points[cp.Number] = cp;
            void Across(int number, string where, Vector3 from, Vector3 to)
            {
                points.TryGetValue(number, out var cp);
                int n = Mathf.CeilToInt(Vector3.Distance(from, to) / .3f), missed = 0;
                string first = "";
                for (int i = 0; i <= n; i++)
                {
                    Vector3 at = Vector3.Lerp(from, to, i / (float)n) + Vector3.up * .8f, world = frame.TransformPoint(at);
                    bool inside = false;
                    if (cp != null)
                        foreach (var box in cp.GetComponents<BoxCollider>())
                        {
                            Vector3 p = box.transform.InverseTransformPoint(world) - box.center, h = box.size * .5f;
                            if (box.isTrigger && Mathf.Abs(p.x) <= h.x && Mathf.Abs(p.y) <= h.y && Mathf.Abs(p.z) <= h.z) inside = true;
                        }
                    if (inside) continue;
                    missed++;
                    if (first == "") first = ", first at " + Vs(at);
                }
                Check("E4 checkpoint " + number + " cannot be run round: " + where, missed == 0, (n + 1) + " places across, " + missed + " outside" + first);
            }
            Across(1, "the landing yard, the band's 15 m", T.P(T.RIceIn + .1f, 258f), T.P(T.RIceOut - .1f, 258f));
            Across(2, "between the saws, the band's 15 m", T.P(T.RIceIn + .1f, 227f), T.P(T.RIceOut - .1f, 227f));
            Across(3, "the lane's south edge", V(-34.2f, 0f, 57f), V(-18.8f, 0f, 57f));
            Across(4, "the skating yard, the band's 15 m", T.P(T.RIceIn + .1f, 159f), T.P(T.RIceOut - .1f, 159f));
            Across(5, "the jetty's root", T.P(T.RIceIn + .3f, T.JettyA - 5.5f), T.P(T.RIceIn + .3f, T.JettyA + 5.5f));
            Across(5, "round the jetty's root", T.P(T.RIceIn + .3f, T.JettyA + 13f), T.P(T.RIceOut - .3f, T.JettyA + 7f));
            for (int k = 0; k < 8; k++)
                Across(6, "the pavilion's roof, " + k * 45 + " degrees", T.P(.3f, k * 45f, T.PavRoofY(.3f)), T.P(4.2f, k * 45f, T.PavRoofY(4.2f)));
            Across(6, "the bridge's foot", OnBridge(6.8f, -1.9f), OnBridge(6.8f, 1.9f));
            Across(7, "the east bank before the ice house", T.P(43.2f, 24f, T.BankY), T.P(50.8f, 24f, T.BankY));
            Across(8, "the tower's deck", V(T.TowerX0 + .3f, T.DeckY, 116f), V(T.TowerX1 - .3f, T.DeckY, 116f));
            Vector3 OnBridge(float r, float side) => T.P(r, T.BridgeA, T.BridgeY(r)) + new Vector3(Mathf.Sin(T.BridgeA * Mathf.Deg2Rad), 0f, -Mathf.Cos(T.BridgeA * Mathf.Deg2Rad)) * side;
            // and nobody counts as over the lane while still hanging on a handle
            int early = 0;
            for (int k = 0; k < 72; k++)
            {
                Vector3 at = V(T.K.x + T.RArm * Mathf.Cos(k * 5f * Mathf.Deg2Rad), 0f, T.K.y + T.RArm * Mathf.Sin(k * 5f * Mathf.Deg2Rad));
                foreach (var box in points[4].GetComponents<BoxCollider>())
                {
                    Vector3 p = box.transform.InverseTransformPoint(frame.TransformPoint(at)) - box.center, h = box.size * .5f + V(.45f, 9f, .45f);
                    if (Mathf.Abs(p.x) <= h.x && Mathf.Abs(p.z) <= h.z) { early++; break; }
                }
            }
            Check("E4 checkpoint 4 does not reach whoever still hangs on a handle", early == 0, early + " of 72 places on the handles' ring");

            Log("");
            Log("== The camera behind whoever rides the carousel");
            Ride();
            void Ride()
            {
                var wheel = content.GetComponentInChildren<SkateCarousel>(true).transform;
                var sees = wheel.GetComponentsInChildren<ChessFight.Game.CameraSeeThrough>(true);
                Quaternion was = wheel.localRotation;
                var hit = new RaycastHit[16];
                const float reach = 6f, radius = .2f;          // PawnRush_Round's camera (OrbitCamera)
                // hanging: the hips under the bar and swung a little, all the way round, every 15 degrees of yaw
                (int near, int cut, float least) Look()
                {
                    int near = 0, cut = 0; float least = reach;
                    for (int turn = 0; turn < 36; turn++)
                    {
                        wheel.localRotation = Quaternion.Euler(0f, 10f * turn, 0f);
                        Physics.SyncTransforms();
                        Vector3 bar = wheel.TransformPoint(T.Dir(0f) * T.RArm + Vector3.up * T.HandleY), along = wheel.TransformDirection(Vector3.forward);
                        foreach (float under in new[] { .5f, .75f })
                            foreach (float swing in new[] { -.3f, 0f, .3f })
                                foreach (float pitch in new[] { 0f, 15f, 35f })
                                    for (int yaw = 0; yaw < 360; yaw += 15)
                                    {
                                        var rot = Quaternion.Euler(pitch, yaw, 0f);
                                        Vector3 hips = bar - Vector3.up * under + along * swing, head = hips + Vector3.up * .6f, side = rot * Vector3.right * .45f;
                                        Vector3 pivot = ChessFight.Game.OrbitCamera.Pivot(hips, head, side, radius, null, hit);
                                        if (Vector3.Distance(pivot, head + side) > .06f) cut++;
                                        float free = ChessFight.Game.OrbitCamera.Free(pivot, rot * Vector3.back, reach, radius, null, hit);
                                        if (free < 4.5f) near++;
                                        least = Mathf.Min(least, free);
                                    }
                    }
                    return (near, cut, least);
                }
                const int poses = 36 * 2 * 3 * 3 * 24;
                foreach (var s in sees) s.enabled = false;
                var before = Look();
                foreach (var s in sees) s.enabled = true;
                var after = Look();
                wheel.localRotation = was;
                Physics.SyncTransforms();
                Log("      with the bars as walls (as before 12-25): nearer than 4.5 m in " + before.near + " of " + poses + " views, the aim point pushed off in " + before.cut + ", nearest " + F(before.least) + " m");
                Check("E5 the camera is not pulled in by the carousel's bars", sees.Length == T.Arms && after.near == 0 && after.cut == 0,
                      "nearer than 4.5 m in " + after.near + " of " + poses + " views, the aim point pushed off in " + after.cut + ", nearest " + F(after.least) + " m (the hub)");
            }

            // 12-26, the user: "분홍색으로 칠해진 부분 벽으로 막아주고" - nobody gets past the sled hill in the entry yard: a ball of 0.3 m
            // thrown north every 0.1 m of the yard's width, from the floor to over a jump, stops at the walls.
            {
                Pose(0.0);
                int thrown = 0, past = 0, held = 0; string first = "";
                foreach (float up in new[] { .2f, .9f, 1.6f, 2.3f })
                    for (float x = -17.9f; x <= 17.9f; x += .1f)
                    {
                        if (Mathf.Abs(x) < B.HillX + .05f) continue;
                        thrown++;
                        Vector3 from = V(x, T.BankY + up, B.HillZ1 - 2.5f);
                        if (!Physics.SphereCast(frame.TransformPoint(from), .15f, frame.TransformDirection(Vector3.forward), out var stop, 5f, ~0, QueryTriggerInteraction.Ignore)
                            || !stop.collider.name.StartsWith("IP yard wall", StringComparison.Ordinal) && !stop.collider.name.StartsWith("IP entry yard", StringComparison.Ordinal) && !stop.collider.name.StartsWith("IP sled hill", StringComparison.Ordinal))
                        { past++; if (first == "") first = ", first at x " + F(x) + " and " + F(up) + " m up"; }
                    }
                foreach (var wall in frame.GetComponentsInChildren<Collider>(true))
                    if (wall.name.StartsWith("IP yard wall", StringComparison.Ordinal) && wall.GetComponentInParent<NoClimbSurface>() == null) held++;
                Check("E6 the entry yard is shut beside the sled hill", thrown > 0 && past == 0, past + " of " + thrown + " throws got past" + first);
                Check("E6 its walls cannot be jumped or climbed", held == 0 && B.YardWallY - T.BankY > 1.6f, F(B.YardWallY - T.BankY) + " m high, " + held + " parts that can be held");
            }

            Log("");
            Log("== Floors (a ray down)");
            Pose(0.0);
            Under("the entry yard", V(0f, T.BankY + 2f, 2f), T.BankY);
            Under("the sled hill's top", V(3.5f, T.HillY + 2f, 13f), T.HillY);
            Under("the landing yard (band ice)", T.P(T.RRun, 250f, 3f), 0f);
            Under("the band between the saw rails", T.P(T.RRun, 227f, 3f), 0f);
            double shut = First(t => T.StripOpen(t, 0, T.CrossS + .5f) == 0f && T.SawAt(t, 0) > T.CrossS + 3f);
            Pose(shut);
            Under("saw 1's strip where the way crosses it, shut (clock " + F(shut) + " s)", T.RailPoint(0, T.CrossS + .5f, 3f), 0f);
            double open = First(t => T.StripOpen(t, 0, T.CrossS + .5f) >= 1f);
            Pose(open);
            Under("saw 1's strip open (clock " + F(open) + " s): its top tilted .9 m down", T.RailPoint(0, T.CrossS + .5f, 3f), -T.OpenSink + .07f, .3f);
            Pose(0.0);
            Under("the skating yard", T.P(26f, 160f, 3f), 0f);
            Under("where the carousel lets go (the yard's ice)", ReleaseLanding() + Vector3.up * 3f, 0f);
            NoFloor("the lane under the carousel: water", V(T.K.x + 5.5f, 3f, T.K.y));
            Under("the jetty", T.P(15f, T.JettyA, 3f), 0f);
            Under("the pavilion's roof 2 m from its middle", T.P(2f, 50f, 8f), T.PavRoofY(2f), .15f);
            Under("the bridge's crown", T.P(T.GlazeR1, T.BridgeA, 9f), T.CrownY);
            Under("the east bank's strip", T.P(T.BankRun, 20f, 8f), T.BankY);
            Under("the ice house's rib 1", T.P(T.BankRun, T.RibA(0) + T.Deg(T.RibD * .5f), 9f), T.VaultY);
            Under("the ice house's roof boards", T.P(44.75f, T.RowA(2) + T.Deg(T.MatD * .5f), 9f), T.VaultY + .04f);
            // 12-22: the hatches and their straw mats are gone (the avalanche instead) - no way down into the tank is left.
            int whole = 0;
            for (int row = 0; row < T.Rows; row++)
                foreach (float r in new[] { 44.75f, 48.25f })
                    if (Physics.Raycast(frame.TransformPoint(T.P(r, T.RowA(row) + T.Deg(T.MatD * .5f), 9f)), Vector3.down, out var board, 40f, ~0, QueryTriggerInteraction.Ignore)
                        && Mathf.Abs(frame.InverseTransformPoint(board.point).y - T.VaultY - .04f) < .1f) whole++;
            Check("F the ice house's roof is whole (where each of the ten hatches was)", whole == T.Rows * 2, whole + " of " + T.Rows * 2 + " spots held");
            Under("the ice house's tank (under its water)", T.P(T.BankRun, T.VaultMid, 5.5f), T.TankFloorY);
            Under("the north yard", V(0f, 7f, 107f), T.BankY);
            Under("where the east bank's strip runs into the north yard", T.P(T.BankRun, 59f, 7f), T.BankY);
            Ahead("along the east bank into the north yard: no wall", T.P(T.BankRun, T.VaultA1 + T.StairDeg + .5f, T.BankY + 1f), T.P(T.BankRun, 68f, T.BankY + 1f));
            Under("the tower's deck", V(0f, 11f, 116f), T.DeckY);
            Under("the exit walkway", V(0f, 11f, 128f), T.DeckY);

            Log("");
            Log("== Faces: held or not (a ray at each)");
            Face("the pavilion's lattice wall: held", T.P(7f, 100f, 1.5f), -T.Dir(100f), true);
            Face("the pond's bank wall: not held", T.P(40f, 200f, 2f), T.Dir(200f), false);
            Face("the carousel's hub: not held", V(T.K.x + 3f, 1f, T.K.y), V(-1f, 0f, 0f), false);
            Face("the ice house's pond wall: not held", T.P(41f, T.VaultMid, 5.2f), T.Dir(T.VaultMid), false);
            Face("the tower's lattice: held", V((T.LatticeX0 + T.LatticeX1) * .5f, 6.5f, 107f), Vector3.forward, true);
            Face("the tower's planks: not held", V(-3f, 6.5f, 107f), Vector3.forward, false);
            Face("the north yard's wall: not held", V(B.NorthX - 2f, 6f, 115f), Vector3.right, false);

            Log("");
            Log("== Top-outs (where the climb over the face's top lands)");
            TopOut("over the pavilion's eave onto its roof", T.P(5.7f, 100f, T.EaveY - .6f), -T.Dir(100f), T.RoofTop - (T.RoofTop - T.EaveY) * (T.RPav - .4f) / T.RPav, .15f);
            TopOut("over the lattice onto the tower's deck", V((T.LatticeX0 + T.LatticeX1) * .5f, T.DeckY - .6f, T.TowerZ0 - 1f), Vector3.forward, T.DeckY, .1f);

            Log("");
            Log("== The clock (over a cycle)");
            Clocks();
            Avalanche();

            Way();
            Pictures();
        }

        // ------------------------------------------------------------------ the clock

        static void Clocks()
        {
            // ② Where the way crosses each rail: how long the strip lies open, the longest wait for both to be shut.
            float openFor = 0f, longest = 0f, wait = 0f;
            for (double t = 0; t < T.SawCycle * 4; t += .05)
            {
                bool any = T.StripOpen(t, 0, T.CrossS) > 0f || T.StripOpen(t, 1, T.CrossS) > 0f;
                if (T.StripOpen(t, 0, T.CrossS) > 0f) openFor += .05f;
                wait = any ? wait + .05f : 0f;
                longest = Mathf.Max(longest, wait);
            }
            Check("C2 the saws: each strip lies open " + F(T.SawOpen - T.OpenDelay) + " s twice a cycle", Mathf.Abs(openFor / 4f - 2f * (T.SawOpen - T.OpenDelay)) < .3f,
                  "open " + F(openFor / 4f) + " s of " + F(T.SawCycle) + " s at the crossing; the longest wait for rail 1 open-or-shut " + F(longest) + " s");
            // ③ A handle comes to the grab spot every Turn / Arms, over the lane from 270° to the let-go at 110°.
            double h0 = First(t => Mathf.Abs(Mathf.DeltaAngle(T.ArmAngle(t, 0), T.GrabAt)) < 1f);
            double h1 = First(t => Mathf.Abs(Mathf.DeltaAngle(T.ArmAngle(t, 1), T.GrabAt)) < 1f, h0 + .2);
            Vector3 grab = T.Handle(h0, 0);
            Check("C3 the carousel: a handle at the grab spot every " + F(T.Turn / T.Arms) + " s", Mathf.Abs((float)(h1 - h0) - T.Turn / T.Arms) < .1f || Mathf.Abs((float)(h1 - h0) - (T.Turn - T.Turn / T.Arms)) < .1f,
                  "handle 1 at " + F(h0) + " s, the next at " + F(h1) + " s; the handle at " + Vs(grab) + ", " + F(V(grab.x - T.Grab.x, 0f, grab.z - T.Grab.z).magnitude) + " m from the grab spot; the ride to the let-go " +
                  F((T.GrabAt - 110f) / 360f * T.Turn) + " s at " + F(2f * Mathf.PI * T.RArm / T.Turn) + " m/s");
            // ④ The floes: the gaps they leave (jetty - outer ring - inner ring - the wall), the snow at one spot.
            float jettyGap = T.RMoat - (T.RingR[0] + T.Floe * .5f), ringGap = (T.RingR[0] - T.Floe * .5f) - (T.RingR[1] + T.Floe * .5f), wallGap = T.RingR[1] - T.Floe * .5f - T.RPav;
            Check("C4 the floes: jumps of 1.5 m or less across the moat", jettyGap <= 1.5f && ringGap <= 1.5f && wallGap <= 1.5f,
                  "jetty to the outer ring " + F(jettyGap) + " m, ring to ring " + F(ringGap) + " m, inner ring to the wall " + F(wallGap) + " m; along a ring a floe every " +
                  F(2f * Mathf.PI * T.RingR[0] / T.RingN[0]) + " m (outer) and " + F(2f * Mathf.PI * T.RingR[1] / T.RingN[1]) + " m (inner); the rings pass each other at " + F(Mathf.Abs(T.RingV[0] - T.RingV[1])) + " m/s");
            float falling = 0f;
            for (double t = 0; t < T.SnowTurn; t += .01) if (T.SnowFalling(t, T.JettyA)) falling += .01f;
            Check("C5 the eave's snow: at one spot " + F(T.SnowFall) + " s every " + F(T.SnowTurn) + " s", Mathf.Abs(falling - T.SnowFall) < .05f, F(falling) + " s falling a turn");
            // ... and on the roof (12-26): shorter than the walk across the lane leaves, clear of the crown and of checkpoint 6's spots.
            float onRoof = 0f, furthest = 0f;
            for (double t = 0; t < T.SnowTurn; t += .01) if (T.SnowOnRoof(t, T.JettyA)) onRoof += .01f;
            foreach (var cp in frame.root.GetComponentsInChildren<CourseCheckpoint>(true))
                for (int i = 0; cp.name == "CP6" && i < cp.SpotCount; i++)
                {
                    var p = frame.InverseTransformPoint(cp.SpotWorld(i));
                    furthest = Mathf.Max(furthest, new Vector2(p.x - T.C.x, p.z - T.C.y).magnitude);
                }
            Check("C5b the eave's snow on the roof: half a second at one spot, checkpoint 6's spots clear of it", onRoof > .3f && onRoof < .6f && furthest > 0f && furthest < T.RoofSnowR0 - .2f,
                  F(onRoof) + " s a turn from " + F(T.RoofSnowR0) + " to " + F(T.RoofSnowR1) + " m out; the furthest spot " + F(furthest) + " m out");
            // ⑤ The glaze: dry at its middle between the sand cart and the next sheet.
            float wet = 0f;
            for (double t = 0; t < T.GlazeCycle; t += .01) if (T.Glazed(t, T.GlazeLen * .5f)) wet += .01f;
            Check("C6 the glaze: at its middle wet " + F(T.GlazeHold) + " s a cycle", Mathf.Abs(wet - T.GlazeHold) < .1f,
                  F(wet) + " s wet, " + F(T.GlazeCycle - wet) + " s dry of " + F(T.GlazeCycle) + " s (sheet " + F(T.SheetV) + " m/s, sand " + F(T.SandV) + " m/s)");
        }

        // ⑥ The ice house's avalanche (12-22, instead of the mats): each lane is swept once a cycle and long enough clear to walk
        // it, the two never at once at the walk's line, the middle between them never.
        static void Avalanche()
        {
            const double step = .01;
            float middle = (T.SlideS1[0] + T.SlideS0[1]) * .5f, both = 0f, waiting = 0f;
            var swept = new float[T.SlideS0.Length];
            for (double t = 0; t < T.SlideCycle; t += step)
            {
                int now = 0;
                for (int lane = 0; lane < swept.Length; lane++)
                {
                    float u = T.SlideSince(t, lane);
                    if (T.SlideOverIt(u, lane, (T.SlideS0[lane] + T.SlideS1[lane]) * .5f, T.BankRun)) { swept[lane] += (float)step; now++; }
                    for (float r = T.StripR0; r <= T.StripR1; r += .5f)
                        for (float s = T.SlideS1[0]; s <= T.SlideS0[1]; s += .2f)
                            if (T.SlideOverIt(u, lane, s, r)) waiting += (float)step;
                }
                if (now > 1) both += (float)step;
            }
            Check("C8 the avalanche: each lane swept once a cycle at the walk's line and clear for at least 6 s of its " + F(T.SlideCycle) + " s, never both at once",
                  swept[0] > .3f && swept[1] > .3f && T.SlideCycle - swept[0] >= 6f && T.SlideCycle - swept[1] >= 6f && both == 0f,
                  F(swept[0]) + " s and " + F(swept[1]) + " s swept a cycle, both at once " + F(both) + " s");
            Check("C9 the avalanche: the middle of the roof (" + F(T.SlideS0[1] - T.SlideS1[0]) + " m between the lanes, s " + F(middle) + ") is never swept", waiting == 0f, F(waiting) + " s");
        }

        // ------------------------------------------------------------------ what the game's camera sees of the way

        struct Spot
        {
            public float s;
            public Vector3 at, eye;
            public Quaternion look;
            public string beat;
            public bool movers;
        }

        // OrbitCamera (GfxShots.cs): yaw along the way, pitch 15° down, 6 m back from a pivot 0.6 m over the feet and 0.45 m
        // right, pulled in where a 0.2 m sphere meets something; vertical field 60°, 16:9. `movers`: whether the devices that
        // move (RampartMover: the sleds, the saw strips and carts, the carousel, the floes) count - they pass, so the
        // structure's numbers leave them out and the numbers with them (at clock 1 s) are given beside.
        static Spot GameCamera(List<Vector3> route, List<string> legs, float s, bool movers = false)
        {
            Vector3 p = frame.TransformPoint(PointAt(route, s, out int leg));
            Vector3 a = frame.TransformPoint(PointAt(route, Mathf.Max(0f, s - 3f), out _)), b = frame.TransformPoint(PointAt(route, s + 3f, out _));
            Vector3 way = b - a;
            way.y = 0f;
            way = way.sqrMagnitude > 1e-4f ? way.normalized : frame.forward;
            var look = Quaternion.LookRotation(way, Vector3.up) * Quaternion.Euler(15f, 0f, 0f);
            var pivot = p + Vector3.up * .6f + Vector3.Cross(Vector3.up, way).normalized * .45f;
            float back = 6f;
            float hit = Nearest(pivot, -(look * Vector3.forward), back, movers, .2f);
            if (hit < back) back = Mathf.Max(1.5f, hit - .05f);
            return new Spot { s = s, at = p, eye = pivot - look * Vector3.forward * back, look = look, beat = legs[Mathf.Clamp(leg, 0, legs.Count - 1)], movers = movers };
        }

        static bool InFrame(Spot c, Vector3 world)
        {
            Vector3 l = Quaternion.Inverse(c.look) * (world - c.eye);
            if (l.z < .3f) return false;
            float v = Mathf.Tan(30f * Mathf.Deg2Rad), h = v * 16f / 9f;
            return Mathf.Abs(l.x / l.z) <= h && Mathf.Abs(l.y / l.z) <= v;
        }

        static bool Unhidden(Vector3 eye, Vector3 world, bool movers = false)
        {
            Vector3 d = world - eye;
            float n = d.magnitude;
            return Nearest(eye, d / n, n, movers) >= n - .4f;
        }

        static readonly RaycastHit[] rays = new RaycastHit[128];

        // The nearest thing a ray (or a sphere of `radius`) meets within `distance`, leaving out the moving devices unless
        // `movers`; +inf if nothing. (A sphere's starting overlaps are left out, as Physics.SphereCast does.)
        static float Nearest(Vector3 from, Vector3 dir, float distance, bool movers, float radius = 0f)
        {
            int n = radius > 0f ? Physics.SphereCastNonAlloc(from, radius, dir, rays, distance, ~0, QueryTriggerInteraction.Ignore)
                                : Physics.RaycastNonAlloc(from, dir, rays, distance, ~0, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                if (radius > 0f && rays[i].distance <= 0f) continue;
                if (!movers)
                {
                    var rb = rays[i].collider.attachedRigidbody;
                    if (rb != null && rb.GetComponent<RampartMover>() != null) continue;
                }
                best = Mathf.Min(best, rays[i].distance);
            }
            return best;
        }

        // Every 2 m along the way: of the next 40 m (a point a metre, half a metre over the way), how much is in frame and
        // not hidden, and how far it is seen without a break.
        static void Way()
        {
            var route = new List<Vector3>();
            var legs = new List<string>();
            B.Route(route, legs);
            var path = frame.GetComponentInChildren<ProgressPath>(true);
            float length = Length(route);
            Log("");
            Log("== What the game's camera sees of the way (OrbitCamera every 2 m, the next 40 m; details in " + WayReport + ")");
            Log("      the way " + F(length) + " m, " + route.Count + " points" + (path != null ? "" : " (no ProgressPath!)"));
            Pose(1.0);
            var perBeat = new Dictionary<string, List<(float seen, float run)>>();
            var order = new List<string>();
            float sumSeen = 0f, sumAll = 0f;
            int spots = 0, blind = 0, blindAll = 0, judged = 0;
            Log("  s (m)  beat            seen of the next 40 m   seen without a break   (with the moving devices at 1 s)", WayReport);
            void Look(Spot c, float s, out float share, out float run)
            {
                int seen = 0, total = 0;
                run = 0f;
                bool broken = false;
                for (float d = 1f; d <= 40f && s + d <= length; d += 1f)
                {
                    Vector3 q = frame.TransformPoint(PointAt(route, s + d, out _)) + Vector3.up * .5f;
                    bool ok = InFrame(c, q) && Unhidden(c.eye, q, c.movers);
                    total++;
                    if (ok) seen++;
                    if (!ok) broken = true;
                    else if (!broken) run = d;
                }
                share = total > 0 ? (float)seen / total : -1f;
            }
            for (float s = 0f; s < length - 2f; s += 2f)
            {
                var c = GameCamera(route, legs, s);
                Look(c, s, out float share, out float run);
                if (share < 0f) continue;
                Look(GameCamera(route, legs, s, true), s, out float shareAll, out float runAll);
                sumSeen += share;
                sumAll += shareAll;
                spots++;
                bool far = length - s >= 12f;
                if (far)
                {
                    judged++;
                    if (run < 10f) blind++;
                    if (runAll < 10f) blindAll++;
                }
                if (!perBeat.ContainsKey(c.beat)) { perBeat[c.beat] = new List<(float, float)>(); order.Add(c.beat); }
                perBeat[c.beat].Add((share, far ? run : 40f));
                Log(string.Format(CultureInfo.InvariantCulture, "  {0,5:0}  {1,-16} {2,5:0} %                  {3,4:0} m{4}      ({5:0} %, {6:0} m)", s, c.beat, share * 100f, run,
                    far && run < 10f ? "   < 10 m" : "         ", shareAll * 100f, runAll), WayReport);
            }
            float mean = spots > 0 ? sumSeen / spots : 0f, blindShare = judged > 0 ? (float)blind / judged : 1f;
            Log("      with the moving devices where the clock has them at 1 s (for reference): " + F(100f * sumAll / Mathf.Max(1, spots)) + " % seen, " +
                blindAll + " of " + judged + " spots see under 10 m");
            foreach (var beat in order)
            {
                var list = perBeat[beat];
                float m = 0f;
                int b = 0;
                foreach (var x in list) { m += x.seen; if (x.run < 10f) b++; }
                Log("      " + beat + ": " + F(100f * m / list.Count) + " % seen, " + b + " of " + list.Count + " spots see under 10 m");
            }
            Check("V1 of the next 40 m the game's camera sees 70 % or more on average (R1119)", mean >= .7f, F(100f * mean) + " % over " + spots + " spots");
            Check("V2 spots that see under 10 m ahead: 15 % or fewer (R1119)", blindShare <= .15f, blind + " of " + judged + " (" + F(100f * blindShare) + " %)");

            // At each beat's first point: the next beat's landmark in frame (and whether something hides it). From the entry:
            // the tower, the way's end.
            // A landmark is a few points over it (a long one, the bridge, along its deck): in frame if any is.
            var bridge = new List<Vector3>();
            for (float r = T.RPav + 1f; r < T.RBank; r += 4f) bridge.Add(T.P(r, T.BridgeA, T.BridgeY(r) + 1f));
            var marks = new (string beat, string what, Vector3[] at)[]
            {
                (B.Beat1, "the saw carts", new[] { T.RailPoint(0, T.RailLen * .5f, 1f), T.RailPoint(1, T.RailLen * .5f, 1f) }),
                (B.Beat2, "the carousel's hub", new[] { V(T.K.x, 4f, T.K.y), V(T.K.x, T.ArmY, T.K.y) }),
                (B.Beat3, "the skating yard's mast", new[] { T.P(B.MastR, B.MastA, 1f), T.P(B.MastR, B.MastA, B.MastH * .6f), T.P(B.MastR, B.MastA, B.MastH - 1f) }),
                (B.BeatRest, "the jetty's gate (the pavilion behind it)", new[] { T.P(B.GateR, T.JettyA, B.GateH - .2f), T.P(B.GateR, T.JettyA, B.GateH + 1.4f), V(T.C.x, T.PavCrownTop + .5f, T.C.y) }),
                (B.Beat4, "the bridge (its deck, r " + F(T.RPav + 1f) + " on)", bridge.ToArray()),
                (B.Beat5, "the ice house's roof", new[] { T.P(T.BankRun, T.VaultMid, T.VaultY + .5f), T.P(T.BankRun, T.VaultA0 + 2f, T.VaultY + .5f) }),
                (B.Beat6, "the slide tower", new[] { V(0f, T.TowerTop + 1.5f, 116f), V(0f, T.DeckY + 1f, 116f) }),
                (B.Beat7, "the tower's deck", new[] { V(0f, T.DeckY + 1f, 116f), V(0f, T.DeckY + 1f, T.TowerZ1 + 2f) }),
            };
            int missing = 0;
            var lines = new List<string>();
            foreach (var m in marks)
            {
                float s0 = StartOf(route, legs, m.beat);
                if (s0 < 0f) { missing++; lines.Add(m.beat + ": no such leg"); continue; }
                var c = GameCamera(route, legs, s0);
                int inFrame = 0, clear = 0;
                foreach (var p in m.at)
                {
                    Vector3 w = frame.TransformPoint(p);
                    if (!InFrame(c, w)) continue;
                    inFrame++;
                    if (Unhidden(c.eye, w)) clear++;
                }
                if (inFrame == 0) missing++;
                lines.Add(m.beat + " (" + F(s0) + " m) -> " + m.what + ": " + (inFrame > 0 ? "in frame" : "OUT of frame") + " (" + inFrame + " of " + m.at.Length +
                          " points in frame, " + clear + " of them not hidden)");
            }
            foreach (var l in lines) Log("      " + l);
            Check("V3 at each beat's start the next landmark is in the game camera's frame (R1119)", missing == 0, missing + " of " + marks.Length + " out of frame");
            var entry = GameCamera(route, legs, 0f);
            Vector3 tower = frame.TransformPoint(V(0f, T.TowerTop + 1.5f, 116f));
            Check("V4 from the entry the slide tower (the way's end) is in frame and not hidden", InFrame(entry, tower) && Unhidden(entry.eye, tower),
                  (InFrame(entry, tower) ? "in frame" : "out of frame") + (Unhidden(entry.eye, tower) ? ", clear" : ", hidden"));
        }

        // How far along the way the beat's first point is.
        static float StartOf(List<Vector3> route, List<string> legs, string beat)
        {
            float s = 0f;
            for (int i = 0; i < route.Count; i++)
            {
                if (i > 0) s += Vector3.Distance(route[i - 1], route[i]);
                if (legs[i] == beat) return s;
            }
            return -1f;
        }

        static float Length(List<Vector3> route)
        {
            float l = 0f;
            for (int i = 1; i < route.Count; i++) l += Vector3.Distance(route[i - 1], route[i]);
            return l;
        }

        // The point `distance` along the route, and the index of the point that ends its leg.
        static Vector3 PointAt(List<Vector3> route, float distance, out int leg)
        {
            for (int i = 1; i < route.Count; i++)
            {
                float d = Vector3.Distance(route[i - 1], route[i]);
                if (distance <= d) { leg = i; return Vector3.Lerp(route[i - 1], route[i], d > 0f ? distance / d : 0f); }
                distance -= d;
            }
            leg = route.Count - 1;
            return route[route.Count - 1];
        }

        static Vector3 ReleaseLanding()
        {
            const float letGo = 110f, slide = 2.4f;
            Vector3 release = V(T.K.x + T.RArm * Mathf.Cos(letGo * Mathf.Deg2Rad), 0f, T.K.y + T.RArm * Mathf.Sin(letGo * Mathf.Deg2Rad));
            return release + V(slide * Mathf.Sin(letGo * Mathf.Deg2Rad), 0f, -slide * Mathf.Cos(letGo * Mathf.Deg2Rad));
        }

        // ------------------------------------------------------------------ rays

        // The first clock time from `from` (every 0.05 s, up to two minutes) at which `when` holds.
        static double First(Func<double, bool> when, double from = 0.0)
        {
            for (double t = from; t < from + 120.0; t += .05) if (when(t)) return t;
            return double.NaN;
        }

        // Every device (and its pictures) where the clock has it at `time`.
        static void Pose(double time)
        {
            foreach (var p in frame.GetComponentsInChildren<IRampartPreview>(true)) p.Preview(time);
            foreach (var p in frame.GetComponentsInChildren<IIcePondPicture>(true)) p.PosePicture(time);
            Physics.SyncTransforms();
        }

        static void Under(string name, Vector3 from, float expect, float tolerance = .1f)
        {
            Vector3 o = frame.TransformPoint(from);
            bool hit = Physics.Raycast(o, Vector3.down, out var floor, 40f, ~0, QueryTriggerInteraction.Ignore);
            float at = hit ? frame.InverseTransformPoint(floor.point).y : float.NaN;
            Check("F " + name, hit && Mathf.Abs(at - expect) < tolerance, hit ? floor.collider.name + " at y " + F(at) + " (expected " + F(expect) + ")" : "nothing under " + Vs(from));
        }

        // Nothing solid on the straight line from `from` to `to`.
        static void Ahead(string name, Vector3 from, Vector3 to)
        {
            Vector3 o = frame.TransformPoint(from), d = frame.TransformPoint(to) - o;
            bool hit = Physics.Raycast(o, d.normalized, out var h, d.magnitude, ~0, QueryTriggerInteraction.Ignore);
            Check("F " + name, !hit, hit ? h.collider.name + " at " + Vs(frame.InverseTransformPoint(h.point)) : "clear for " + F(d.magnitude) + " m");
        }

        static void NoFloor(string name, Vector3 from)
        {
            Vector3 o = frame.TransformPoint(from);
            bool hit = Physics.Raycast(o, Vector3.down, out var floor, 30f, ~0, QueryTriggerInteraction.Ignore);
            Check("F " + name, !hit, hit ? floor.collider.name + " at y " + F(frame.InverseTransformPoint(floor.point).y) : "nothing under " + Vs(from));
        }

        static void Face(string name, Vector3 from, Vector3 dir, bool held)
        {
            Vector3 o = frame.TransformPoint(from), d = frame.TransformDirection(dir);
            if (!Physics.Raycast(o, d, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) { Check("H " + name, false, "nothing hit from " + Vs(from)); return; }
            bool climbable = Holdable(hit);
            Check("H " + name, climbable == held, hit.collider.name + " at " + Vs(frame.InverseTransformPoint(hit.point)) + ", normal y " + F(hit.normal.y) +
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

        // TryStartTopOut's probe from a climber whose chest has just passed the top of the face ahead of `from` along `dir`.
        static void TopOut(string name, Vector3 from, Vector3 dir, float expectTop, float tolerance)
        {
            Vector3 o = frame.TransformPoint(from), d = frame.TransformDirection(dir);
            if (!Physics.Raycast(o, d, out var face, 6f, ~0, QueryTriggerInteraction.Ignore)) { Check("T " + name, false, "no face ahead of " + Vs(from)); return; }
            Vector3 anchor = face.point + face.normal * Hug;
            Vector3 over = anchor + Vector3.up * .9f - face.normal * (Hug + .4f);
            bool inside = Physics.CheckSphere(over, .05f, ~0, QueryTriggerInteraction.Ignore);
            bool floor = Physics.Raycast(over, Vector3.down, out var top, 1.5f, ~0, QueryTriggerInteraction.Ignore) && top.normal.y >= .6f;
            float at = floor ? frame.InverseTransformPoint(top.point).y : float.NaN;
            bool ok = !inside && floor && Mathf.Abs(at - expectTop) <= tolerance;
            Check("T " + name, ok, (inside ? "the probe starts inside " : "") + (floor ? "lands on " + top.collider.name + " at y " + F(at) : "no floor under the probe") +
                  " (face " + face.collider.name + ")");
        }

        // ------------------------------------------------------------------ pictures

        static void Pictures()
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
            double saws = First(t => T.StripOpen(t, 0, T.CrossS) >= 1f && T.StripOpen(t, 1, T.CrossS) == 0f);
            double snow = First(t => T.SnowFalling(t, T.JettyA + 6f));
            double glaze = 2.0;
            Shot("ip_01_overview", 1.0, V(0f, 150f, 30f), V(0f, 0f, 64f), 50f);
            Shot("ip_01b_overview_from_the_southwest", 1.0, V(-78f, 62f, -18f), V(0f, 2f, 66f), 52f);
            Shot("ip_02_from_the_entry", 1.0, V(0f, T.BankY + 2.6f, -4f), V(0f, 5f, 60f), 62f);
            Shot("ip_03_sled_hill", 1.0, V(9f, 11f, 6f), V(-2f, 2f, 30f), 62f);
            Shot("ip_04_ice_saws", saws, T.P(31f, 262f, 6f), T.P(24f, 222f, 0f), 64f);
            Shot("ip_05_skating_carousel", 1.0, V(-12f, 7f, 50f), V(T.K.x, 1.5f, T.K.y), 64f);
            Shot("ip_06_skating_yard_to_the_pavilion", 1.0, T.P(30f, 150f, 3f), V(T.C.x, 2f, T.C.y), 62f);
            Shot("ip_07_floes_and_the_eave_snow", snow + .2, T.P(19f, 105f, 5f), V(T.C.x, 1.5f, T.C.y), 62f);
            Shot("ip_08_glaze_bridge", glaze, T.P(9f, 30f, 8f), T.P(22f, T.BridgeA, 4f), 62f);
            Shot("ip_09_ice_house_roof", 1.0, T.P(38f, T.VaultA0 - 4f, 11f), T.P(T.BankRun, T.VaultMid, T.VaultY), 62f);
            Shot("ip_10_ice_house_from_above", 1.0, T.P(36f, T.VaultMid, 22f), T.P(T.BankRun, T.VaultMid, T.VaultY), 58f);
            Shot("ip_11_tower_lattice", 1.0, V(10f, 7f, 100f), V(3.5f, 7f, T.TowerZ0), 62f);
            Shot("ip_12_eye_height_on_the_band", 1.0, T.P(T.RRun, 256f, 1.55f), T.P(T.RRun, 236f, 1.2f), 70f);
            // The game's camera at each beat's start.
            var route = new List<Vector3>();
            var legs = new List<string>();
            B.Route(route, legs);
            int n = 0;
            foreach (var beat in new[] { B.Beat1, B.Beat2, B.Beat3, B.BeatRest, B.Beat4, B.Beat5, B.Beat6, B.Beat7 })
            {
                float s0 = StartOf(route, legs, beat);
                if (s0 < 0f) continue;
                var c = GameCamera(route, legs, s0 + 1f);
                n++;
                Shot("ip_gc_" + n + "_" + beat.Replace(' ', '_').Replace("·", "").Replace("__", "_"), 1.0, frame.InverseTransformPoint(c.eye),
                     frame.InverseTransformPoint(c.eye + c.look * Vector3.forward * 10f), 60f);
            }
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

    // The ice pond in Play Mode for 15 s, offline (the obstacle clock is the scene's time): every mover woken kinematic and
    // where the clock puts it, the sleds solid only off the chain, and stand-ins (StandIn: a body that can be driven, hit,
    // thrown, blown and made slippery) where each device should or should not reach them - on the band's ice and on the
    // chute (not ice), on the pavilion's wall where the snow falls and on a floe below it, two on one floe and one on
    // another, on the glaze and on the bridge below it, in the block chute and on the ice house's roof, on the tower's
    // lattice and beside it. Still nobody runs it.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalIcePondPlayCheck.RunPlayBatch -logFile <file>
    // Results: Logs/RoyalIcePondValidation/play.txt.
    [InitializeOnLoad]
    public static class RoyalIcePondPlayCheck
    {
        const string ActiveKey = "ChessFight.R1120.Pond.Play", ExitKey = "ChessFight.R1120.Pond.Exit", BadKey = "ChessFight.R1120.Pond.Bad";
        const string Report = "play.txt";
        const double Watch = 15.0, Limit = 300.0;

        static readonly List<string> errors = new List<string>();
        static readonly List<string> failures = new List<string>();
        static GameObject placed;
        static Transform pond;
        static double began, placedAt;
        static int steps, stripBad, editorSearch;
        static float stripOff, yawOff;
        static StandIn onIce, onChute, onWall, onFloeBelow, besideCart, onCrown, atSpot, atBridge, floeA, floeB, floeAlone, onGlaze, belowGlaze, onRoof, inSlide, onLattice, besideLattice;
        static PondFloe tippedFloe, loneFloe;
        static float tippedMost, loneMost;

        sealed class StandIn : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable, ISlipReceiver, IFloorSlipReceiver, IWindReceiver
        {
            public float feet;
            public readonly List<(double at, Vector3 push, float down, bool drop)> Hits = new List<(double, Vector3, float, bool)>();
            public readonly List<double> Slips = new List<double>();
            public readonly List<(double at, Vector3 velocity)> Blows = new List<(double, Vector3)>();
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation) { }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) =>
                Hits.Add((ObstacleClock.Now, push, knockdownSeconds, dropFromWallOrRide));
            public Vector3 LaunchFrom => transform.position + Vector3.down * feet;
            public void Launch(Vector3 velocity) { }
            public bool Slip(float seconds) { SkillSlips++; return true; }   // the skills' 미끌미끌: never from the pond
            public bool FloorSlip(float seconds, float grip = 1f) { Slips.Add(ObstacleClock.Now); Grips.Add(grip); return true; }
            public readonly List<float> Grips = new List<float>();
            public int SkillSlips;
            public bool Blow(Vector3 velocity) { Blows.Add((ObstacleClock.Now, velocity)); return true; }
        }

        static StandIn Place(string name, Transform parent, Vector3 localPosition, float height = 1.6f)
        {
            var go = new GameObject("R1120 stand-in " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            var s = go.AddComponent<StandIn>();
            s.feet = height * .5f;
            return s;
        }

        static RoyalIcePondPlayCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += Finish;
        }

        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static void Log(string value)
        {
            Directory.CreateDirectory(RoyalIcePondValidation.Folder);
            File.AppendAllText(Path.Combine(RoyalIcePondValidation.Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[RoyalIcePond] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Ice Pond (Play)", false, 218)]
        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(RoyalIcePondValidation.Folder);
            File.WriteAllText(Path.Combine(RoyalIcePondValidation.Folder, Report), "R1120 royal ice pond in Play (" +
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
                placed = null; pond = null;
                steps = stripBad = editorSearch = 0;
                stripOff = yawOff = 0f;
                tippedMost = loneMost = 0f;
                onIce = onChute = onWall = onFloeBelow = besideCart = onCrown = atSpot = atBridge = floeA = floeB = floeAlone = onGlaze = belowGlaze = onRoof = inSlide = onLattice = besideLattice = null;
                tippedFloe = loneFloe = null;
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
            if (type != LogType.Error && type != LogType.Assert && type != LogType.Exception) return;
            // Unity's own search index starting up in a batch run (UnityEditor.Search.SearchInit), not the pond.
            if (stack != null && stack.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup")) { editorSearch++; return; }
            errors.Add(condition + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (placed == null)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalIcePondValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    pond = placed.transform.Find(RoyalIcePondSection.ContentName + "/" + B.FrameName);
                    var at = pond;
                    onIce = Place("on the band's ice", at, T.P(T.RRun, 230f, .8f));
                    onChute = Place("on the sled chute near its foot", at, Vector3.Lerp(T.Gate, T.ChuteFoot, .85f) + V(0f, .85f, 0f));
                    // The pavilion's wall at 100° (the snow falls there 0.72 of each turn in) and a floe's height below it.
                    onWall = Place("on the pavilion's wall at 100°", at, T.P(T.RPav + .4f, 100f, 1.5f));
                    onFloeBelow = Place("at the wall's foot at 100°, on the ice", at, T.P(T.RPav + .6f, 100f, .85f));
                    // Its roof at 100° (12-26): beside the cart, on the crown, as far out as checkpoint 6's furthest spot; the bridge past its foot.
                    besideCart = Place("on the pavilion's roof beside the cart at 100°", at, T.P(4.7f, 100f, T.PavRoofY(4.7f) + .8f));
                    onCrown = Place("on the roof's crown at 100°", at, T.P(2.4f, 100f, T.PavRoofY(2.4f) + .8f));
                    atSpot = Place("as far out as checkpoint 6's spots at 100°", at, T.P(3.13f, 100f, T.PavRoofY(3.13f) + .8f));
                    atBridge = Place("on the bridge past its foot", at, T.P(T.RPav + 1.2f, T.BridgeA, T.BridgeY(T.RPav + 1.2f) + .8f));
                    // The glaze: 4 m under the crown (wet 0.67 - 4.27 s, 9.67 - 13.27 s), and the bridge below the glaze.
                    float r = T.GlazeR1 - 4f;
                    onGlaze = Place("on the glaze 4 m under the crown", at, T.P(r, T.BridgeA, T.BridgeY(r) + .8f));
                    belowGlaze = Place("on the bridge below the glaze", at, T.P(T.GlazeR0 - 3f, T.BridgeA, T.BridgeY(T.GlazeR0 - 3f) + .8f));
                    // The ice house's roof: in the clear middle between the avalanche's lanes, and in the middle of lane 1.
                    onRoof = Place("on the ice house's roof between the lanes", at, T.P(T.BankRun, T.VaultA0 + T.Deg((T.SlideS1[0] + T.SlideS0[1]) * .5f), T.VaultY + .8f));
                    inSlide = Place("on the ice house's roof in lane 1", at, T.P(T.BankRun, T.VaultA0 + T.Deg((T.SlideS0[0] + T.SlideS1[0]) * .5f), T.VaultY + .8f));
                    // Up the lattice, feet 2 m up (nothing comes up it any more), and 3 m west of it.
                    onLattice = Place("on the tower's lattice", at, V((T.LatticeX0 + T.LatticeX1) * .5f, T.BankY + 2.8f, T.TowerZ0 - .55f));
                    besideLattice = Place("beside the lattice, on the planks", at, V(-3f, T.BankY + 2.8f, T.TowerZ0 - .55f));
                    // Two on one outer floe (riding: children of it, on its outer half) and one on another.
                    var floes = placed.GetComponentsInChildren<PondFloe>();
                    tippedFloe = Array.Find(floes, f => f.Ring == 0 && f.Index == 0);
                    loneFloe = Array.Find(floes, f => f.Ring == 0 && f.Index == 5);
                    floeA = Place("on outer floe 1 (one of two)", tippedFloe.transform, V(.5f, .9f, .35f));
                    floeB = Place("on outer floe 1 (two of two)", tippedFloe.transform, V(.5f, .9f, -.35f));
                    floeAlone = Place("alone on outer floe 6", loneFloe.transform, V(0f, .9f, 0f));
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

        // Each frame: saw 1's crossing strip and the carousel against the clock (the movers step in FixedUpdate: compared
        // with the clock up to 0.06 s back); the floes' tilts.
        static void Sample()
        {
            steps++;
            double now = ObstacleClock.Now;
            IceSawStrip strip = null;
            foreach (var s in placed.GetComponentsInChildren<IceSawStrip>())
                if (s.Rail == 0 && (strip == null || Mathf.Abs(s.Along - T.CrossS) < Mathf.Abs(strip.Along - T.CrossS))) strip = s;
            float y = pond.InverseTransformPoint(strip.transform.position).y, best = float.PositiveInfinity;
            // A batch hitch can leave the editor two physics steps behind: the strip is compared up to 0.1 s back.
            for (double d = 0; d <= .1; d += .005) best = Mathf.Min(best, Mathf.Abs(y + T.OpenSink * T.StripOpen(now - d, 0, strip.Along)));
            stripOff = Mathf.Max(stripOff, best);
            if (best > .05f) stripBad++;
            var carousel = placed.GetComponentInChildren<SkateCarousel>();
            float yaw = (Quaternion.Inverse(pond.rotation) * carousel.transform.rotation).eulerAngles.y, off = float.PositiveInfinity;
            for (double d = 0; d <= .06; d += .005) off = Mathf.Min(off, Mathf.Abs(Mathf.DeltaAngle(yaw, T.CarouselYaw(now - d))));
            yawOff = Mathf.Max(yawOff, off);
            tippedMost = Mathf.Max(tippedMost, tippedFloe.Tilt);
            loneMost = Mathf.Max(loneMost, loneFloe.Tilt);
        }

        // When the eave's snow falls at the pavilion's wall at 100°: the cart comes round to it 260° into its turn.
        static double SnowAt100 => T.SnowTurn * 260.0 / 360.0;

        static void Judge()
        {
            double now = ObstacleClock.Now;
            Log("");
            Log("== After " + F(Time.timeAsDouble - placedAt) + " s in Play (clock " + F(now) + " s, " + steps + " frames)");
            var movers = placed.GetComponentsInChildren<RampartMover>();
            int loose = 0;
            foreach (var m in movers) if (!m.GetComponent<Rigidbody>().isKinematic) loose++;
            int expected = T.Rails.Length * (T.StripSegments + 1) + 1 + T.RingN[0] + T.RingN[1];
            Check("P1 every mover woken kinematic (30 strips, 2 saw carts, the carousel, 17 floes)", movers.Length == expected && loose == 0,
                  movers.Length + " movers (expected " + expected + "), " + loose + " not kinematic");
            // Sampled from the editor's update, not the physics step: a frame after a hitch can see the strip a step behind.
            Check("P2 saw 1's crossing strip where the clock puts it (5 cm, a frame in a thousand may lag)", stripBad * 1000 <= steps,
                  stripBad + " of " + steps + " frames more than 5 cm off; at most " + F(stripOff) + " m");
            Check("P3 the carousel where the clock turns it", yawOff < 2f, "at most " + F(yawOff) + "° off");

            Log("");
            Log("== The stand-ins");
            if (B.IceSlips)
                Check("P10 on the band's ice: slippery all along (every 0.1 s)", onIce.Slips.Count > 100 && onIce.Slips[0] < .4 && MaxGap(onIce.Slips) < .3, SlipSpan(onIce));
            else
                Check("P10 on the band's ice: nothing (IceSlips off)", onIce.Slips.Count == 0, SlipSpan(onIce));
            if (B.IceSlips)
                Check("P10b the ice way slips a little more than 미끌미끌, the bridge's glaze as before", onIce.Grips.Count > 0 && onIce.Grips.TrueForAll(g => g == IceFloor.WayGrip) && onGlaze.Grips.TrueForAll(g => g == 1f),
                      "grip on the band " + F(IceFloor.WayGrip) + ", on the glaze 1");
            Check("P11 on the sled chute (not ice): nothing", onChute.Slips.Count == 0, SlipSpan(onChute));
            Check("P12 the eave's snow knocks whoever climbs the wall under it off, outwards, as it falls (" + F(SnowAt100) + " and " + F(SnowAt100 + T.SnowTurn) + " s)",
                  onWall.Hits.Count == 2 && onWall.Hits.TrueForAll(h => h.drop && h.push.y < 0f) && Math.Abs(onWall.Hits[0].at - SnowAt100) < .3 && Math.Abs(onWall.Hits[1].at - SnowAt100 - T.SnowTurn) < .3,
                  Hits(onWall));
            Check("P13 at the wall's foot (not climbing): no snow", onFloeBelow.Hits.Count == 0, Hits(onFloeBelow));
            double onRoofAt = SnowAt100 - T.RoofSnowAhead / 360.0 * T.SnowTurn;
            Check("P13b on the roof beside the cart: knocked off outwards the same way as its snow comes (" + F(onRoofAt) + " and " + F(onRoofAt + T.SnowTurn) + " s)",
                  besideCart.Hits.Count == 2 && besideCart.Hits.TrueForAll(h => h.drop && h.down > 0f) && Math.Abs(besideCart.Hits[0].at - onRoofAt) < .1 && Math.Abs(besideCart.Hits[1].at - onRoofAt - T.SnowTurn) < .1,
                  Hits(besideCart));
            Check("P13c on the roof's crown, on checkpoint 6's furthest spot and on the bridge past its foot: no snow", onCrown.Hits.Count + atSpot.Hits.Count + atBridge.Hits.Count == 0,
                  Hits(onCrown) + "; " + Hits(atSpot) + "; " + Hits(atBridge));
            Check("P14 two on one floe tip it (" + F(T.TiltMax) + "°)", tippedMost >= T.TiltMax - .5f, "most " + F(tippedMost) + "°");
            Check("P15 one alone on a floe: it stays level", loneMost < .5f, "most " + F(loneMost) + "°");
            double firstSlip = onGlaze.Slips.Count > 0 ? onGlaze.Slips[0] : double.NaN;
            const double wet = 4.0 / T.SheetV, dry = T.GlazeHold + 4.0 / T.SandV;
            bool Wet(double t) { double u = T.Mod(t, T.GlazeCycle); return u > wet - .1 && u < dry + .1; }
            bool dryGap = onGlaze.Slips.TrueForAll(Wet) && onGlaze.Blows.TrueForAll(b => Wet(b.at));
            Check("P16 the glaze 4 m under the crown: slippery underfoot and carried down while wet (" + F(wet) + " - " + F(dry) + " s of each " + F(T.GlazeCycle) + " s), nothing while dry",
                  onGlaze.Slips.Count > 50 && Math.Abs(firstSlip - wet) < .2 && dryGap && onGlaze.Blows.Count > 100 && onGlaze.Blows.TrueForAll(b => b.velocity.y < 0f),
                  SlipSpan(onGlaze) + "; " + onGlaze.Blows.Count + " pushes");
            Check("P17 the bridge below the glaze: nothing", belowGlaze.Slips.Count == 0 && belowGlaze.Blows.Count == 0, belowGlaze.Slips.Count + " slips, " + belowGlaze.Blows.Count + " pushes");
            // The toe reaches the walk's line about 1 s after its lane lets go; one hit as it does, each cycle (Watch: two).
            double toe = 0.0;
            while (toe < T.SlideCycle && !T.SlideOverIt(T.SlideSince(toe, 0), 0, (T.SlideS0[0] + T.SlideS1[0]) * .5f, T.BankRun)) toe += .01;
            Check("P18 in the avalanche's lane 1: knocked down and off towards the pond as it comes (" + F(toe) + " and " + F(toe + T.SlideCycle) + " s)",
                  inSlide.Hits.Count == 2 && inSlide.Hits.TrueForAll(h => h.drop && h.down > 0f) && Math.Abs(inSlide.Hits[0].at - toe) < .2 && Math.Abs(inSlide.Hits[1].at - toe - T.SlideCycle) < .2,
                  Hits(inSlide));
            Check("P19 on the ice house's roof between the lanes: nothing", onRoof.Hits.Count == 0 && onRoof.Blows.Count == 0, Hits(onRoof) + "; " + onRoof.Blows.Count + " pushes");
            Check("P20 on the tower's lattice: nothing knocks a climber off (no lift)", onLattice.Hits.Count == 0, Hits(onLattice));
            Check("P21 beside the lattice: nothing", besideLattice.Hits.Count == 0, Hits(besideLattice));
            int skill = onIce.SkillSlips + onGlaze.SkillSlips + onChute.SkillSlips;
            Check("P22 the pond never gives the skills' 미끌미끌 (its look and sound): only the floor's slip", skill == 0, skill + " skill slips");
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            if (editorSearch > 0) Log("NOTE  not counted: " + editorSearch + " error(s) from Unity's own search index starting up (UnityEditor.Search.SearchInit)");
            Check("P8 errors logged in Play", errors.Count == 0, errors.Count.ToString());
        }

        static string Hits(StandIn s)
        {
            var parts = new List<string>();
            foreach (var h in s.Hits) parts.Add("clock " + F(h.at) + " s push " + h.push.ToString("0.0") + (h.down > 0f ? " down " + F(h.down) + " s" : "") + (h.drop ? " let go" : ""));
            return s.Hits.Count + " hits" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "");
        }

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
