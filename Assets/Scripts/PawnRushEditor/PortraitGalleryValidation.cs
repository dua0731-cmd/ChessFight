using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush.Editor
{
    // Checks for the royal portrait gallery's grey box (왕실 초상화 회랑, R1068), in Edit mode only: the prefab built by
    // PortraitGalleryBuilder in a scratch scene, the section checks (SectionValidator), what is there, the online bytes and
    // their round trip, which faces can be held (a ray at each face the design climbs and at walls that must not be), where
    // each climb's top-out lands (RagdollPawn.TryStartTopOut's probe), floors that come and go, the clock's functions at
    // their marked times, the rooms' draw over 400 seeds, and pictures with every device where the shared clock has it
    // (IRampartPreview, IGalleryPicture). Nobody runs the course here: whether a pawn can dive a frame's hole, turn the door
    // or walk with the louvers' band is for a person.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.PortraitGalleryValidation.RunBatch -logFile <file>
    //         (Tools/Run-PortraitGallery.ps1 does it on a copy of the project)
    // Results: Logs/PortraitGalleryValidation/gallery.txt and *.png.
    public static class PortraitGalleryValidation
    {
        const string Folder = "Logs/PortraitGalleryValidation", Report = "gallery.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Mid_2-6_PortraitGallery.prefab";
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
            if (value.Length > 0) Debug.Log("[PortraitGallery] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name + ": " + detail);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Portrait Gallery (Edit)", false, 213)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1068 portrait gallery checks (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "). Edit mode, not a play test: no pawn runs it.\n");
            failures.Clear();
            try { Run(); }
            catch (Exception e) { Check("E0 run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
            Log(failures.Count == 0 ? "ALL PASS" : failures.Count + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
        }

        static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = Find(child, name);
                if (found != null) return found;
            }
            return null;
        }

        static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (prefab == null) { Check("E0 prefab", false, "none at " + SectionPrefab); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var gallery = go.GetComponent<PortraitGallerySection>();
            var section = go.GetComponent<PawnRushSection>();
            if (gallery == null || section == null) { Check("E0 prefab", false, "no PortraitGallerySection or PawnRushSection"); return; }
            B.Build(gallery);
            frame = go.transform;
            var content = frame.Find(PortraitGallerySection.ContentName);
            Physics.SyncTransforms();

            Log("");
            Log("== The section checks (SectionValidator; as built: every board and louver down, the plank level, the racks in)");
            var notes = new List<string>();
            var errors = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("      " + n);
            foreach (var e in errors) Log("      error: " + e);
            Check("E1 section checks", errors.Count == 0, errors.Count + " errors");
            Check("E1 entry and exit", section.EntryLocal.position == Vector3.zero && section.ExitLocal.position == new Vector3(0f, B.SkyY, B.ExitZ),
                  Vs(section.EntryLocal.position) + " -> " + Vs(section.ExitLocal.position));

            Log("");
            Log("== What is there");
            void Count<TC>(string what, int expected) where TC : Component
            {
                int n = content.GetComponentsInChildren<TC>(true).Length;
                Check("E2 " + what, n == expected, n + " (expected " + expected + ")");
            }
            Count<CarriedFrame>("carried frames (3 lanes, 3 each)", 9);
            Count<RevolvingDoor>("revolving portrait door", 1);
            Count<EyeHoles>("eye holes", 1);
            Count<SeesawPlank>("seesaw plank", 1);
            Count<HangingRack>("hanging racks (2 gates, the climbing one)", 3);
            Count<BeamBoards>("frame beam boards", 1);
            Count<Louvers>("louvers", 1);
            Count<PortraitRooms>("portrait rooms", 1);
            Count<CourseCheckpoint>("checkpoints", 8);
            Count<ProgressPath>("progress path", 1);
            var door = content.GetComponentInChildren<RevolvingDoor>();
            var eyes = content.GetComponentInChildren<EyeHoles>();
            var seesaw = content.GetComponentInChildren<SeesawPlank>();
            var boards = content.GetComponentInChildren<BeamBoards>();
            var louvers = content.GetComponentInChildren<Louvers>();
            var rooms = content.GetComponentInChildren<PortraitRooms>();
            Check("E3 the devices' parts", eyes.Count == 5 && boards.Count == 14 && louvers.Count == 21 && rooms.Count == 5,
                  eyes.Count + " eyes, " + boards.Count + " boards, " + louvers.Count + " louvers, " + rooms.Count + " partitions");
            int bytes = 0;
            foreach (var part in content.GetComponentsInChildren<ISectionNetPart>(true)) bytes += part.NetBytes;
            Check("E4 online bytes (the door 2, the plank 2, the rooms 2)", bytes == 6, bytes + " bytes of the course's " + PawnRushNetState.MaxPartBytes);
            NetRoundTrip(door, seesaw, rooms);

            Log("");
            Log("== Faces: held or not (a ray at each, every device where the clock has it)");
            Pose(1.0);   // the climbing rack out, gate 1 in, gate 2 shut
            float gate2Floor = B.StoreFloor(T.GateZ[1]);
            Face("H1 the stair's ladder from the landing", V(12.5f, 7.5f, 68.6f), Vector3.forward, true);
            Face("H2 the upper floor's ladder", V(12.5f, 15.5f, 113.6f), Vector3.forward, true);
            Face("H3 the climbing rack, out (1 s)", V(-12.5f, 12f, 93.9f), Vector3.forward, true);
            Face("H4 gate 2's mesh, shut (1 s)", V(-12.5f, gate2Floor + 1.5f, T.GateZ[1] - .9f), Vector3.forward, true);
            Face("H5 room 1's hatch ladder from the servants' way", V(5.4f, 16.5f, 144.5f), Vector3.forward, true);
            Face("N1 the standing portraits", V(0f, 3f, 44.5f), Vector3.forward, false);
            Face("N2 a crate (row 1)", V(-8.5f, 1.3f, 16.2f), Vector3.back, false);
            Face("N3 the passage's gallery wall from the stair", V(12.5f, B.StairY(58f) + 1.2f, 58f), Vector3.left, false);
            Face("N4 the bridge's doorstep beside the ladder", V(11f, 7.5f, 68.6f), Vector3.forward, false);
            Face("N5 the rack bay's wall from the store", V(-12.5f, 11.5f, 88.5f), Vector3.left, false);
            Face("N6 a door wing (held with the right mouse button, not climbed)", V(10.5f, 1.5f, 42.08f), Vector3.right, false);
            Face("N7 partition 1 beside its portraits", V(-5f, 19.5f, 142.3f), Vector3.forward, false);
            Face("N8 the balcony's front from below", V(0f, 16f, 139f), Vector3.forward, false);
            Pose(11.0);   // the climbing rack in
            Face("N9 the 14 m step's face, the climbing rack in (11 s)", V(-12.5f, 12f, 93.9f), Vector3.forward, false);
            double atMiddle = -T.FrameX0 / T.FrameSpeed + T.FrameAt[0];
            Pose(atMiddle);   // lane 1's first frame in the middle of the floor
            Face("N10 a carried frame's bottom bar", V(-1f, .1f, 17.4f), Vector3.right, false);
            Clear("D1 a carried frame's hole is open at 0.5 m (a dive goes through)", V(-1f, .5f, 17.4f), Vector3.right, 2f);
            Clear("D2 ... and at 1.3 m", V(-1f, 1.3f, 17.4f), Vector3.right, 2f);
            Face("D3 a carried frame's top bar (a run meets it)", V(-1f, 1.55f, 17.4f), Vector3.right, false);

            Log("");
            Log("== Top-outs (where the climb over each face's top lands)");
            Pose(1.0);
            TopOut("T1 the stair's ladder onto the bridge's doorstep", V(12.5f, B.BridgeY - .3f, 68.6f), Vector3.forward, B.BridgeY, .2f);
            TopOut("T2 the upper ladder onto its 17.5 m block", V(12.5f, B.LoftY - .3f, 113.6f), Vector3.forward, B.LoftY, .2f);
            TopOut("T3 the climbing rack onto the 14 m landing", V(-12.5f, B.BeamY - .3f, 93.9f), Vector3.forward, B.BeamY, .2f);
            TopOut("T4 gate 2's mesh onto its carriage (going over a shut gate)", V(-12.5f, gate2Floor + 3.55f, T.GateZ[1] - .9f), Vector3.forward,
                   gate2Floor + .05f + T.PanelH + .2f, .2f);
            TopOut("T5 room 1's hatch ladder onto room 1's floor", V(5.4f, B.SkyY - .3f, 144.6f), Vector3.forward, B.SkyY, .2f);

            Log("");
            Log("== Floors that come and go (a ray down)");
            seesaw.SetAngle(0f, 0.0);
            Physics.SyncTransforms();
            var bridge = Find(content, "PG scaffold bridge");
            UnderWorld("F1 the seesaw level: its middle", bridge.TransformPoint(V(0f, 2f, 0f)), B.BridgeY);
            seesaw.SetAngle(T.SeeMax, 0.0);
            Physics.SyncTransforms();
            float tipped = B.BridgeY - 5.1f * Mathf.Sin(T.SeeMax * Mathf.Deg2Rad);
            UnderWorld("F2 the seesaw at 12 degrees: its west end 1.06 m down", bridge.TransformPoint(V(0f, 2f, 5.1f * Mathf.Cos(T.SeeMax * Mathf.Deg2Rad))), tipped);
            seesaw.SetAngle(0f, 0.0);
            var beam = Find(content, "PG frame beam");
            // (gone once the crew has it up and over: while it rises it is a body, there to throw the feet on it - BeamBoard, 12-19)
            double gone = FirstTime(t => T.Board(7, t) == 2 && T.Lifting(7, t, out _) < 0f), down = FirstTime(t => T.Board(7, t) == 0);
            Pose(down);
            UnderWorld("F3 board 8 down (" + F(down) + " s)", beam.TransformPoint(V(0f, 1f, BeamBoards.SlotZ(7))), B.BeamY);
            Pose(gone);
            Below("F4 board 8 lifted (" + F(gone) + " s): the fall is to the gallery's floor", beam.TransformPoint(V(0f, 1f, BeamBoards.SlotZ(7))), B.BeamY - 8f);
            var walk = Find(content, "PG skylight walk");
            double flat = FirstTime(t => T.Slat(10, t) >= .999), standing = FirstTime(t => T.Slat(10, t) <= .001);
            Pose(flat);
            UnderWorld("F5 louver 11 flat (" + F(flat) + " s)", walk.TransformPoint(V(0f, 1f, Louvers.SlatZ(10))), B.SkyY);
            Pose(standing);
            Below("F6 louver 11 standing (" + F(standing) + " s): nothing to stand on", walk.TransformPoint(V(0f, 1f, Louvers.SlatZ(10))), B.SkyY - 8f);
            rooms.Draw(1);
            int chute1 = 1 - rooms.Door(1);
            float cx = T.DoorX(1, chute1), cz = T.PartitionZ[1] + .5f;
            Under("F7 partition 2's chute before it tears: its box's floor", V(cx, 20f, cz), B.SkyY);
            rooms.Pretend(1, false, true);
            Physics.SyncTransforms();
            Under("F8 partition 2's chute torn: 3.5 m down into the servants' way", V(cx, 20f, cz), B.PocketY);
            Under("F9 partition 2's door's box floor stays", V(T.DoorX(1, 1 - chute1), 20f, cz), B.SkyY);
            Through("F10 from that chute's landing, the way to room 2's hatch ladder (the same room)", V(cx, 15.9f, cz), V(5.4f, 15.9f, 145.45f), "PG servants' way ladder 1");
            rooms.Pretend(1, false, false);
            Under("F11 room 2's hatch: down to the servants' way", V(5.4f, 20f, 144.8f), B.PocketY);
            Under("F12 the stair's eyes set a caught pawn down at the stair's foot", eyes.BackTo(0) + Vector3.up * 2f, 0f);
            Under("F13 the ladder's eye sets it down on the landing", eyes.BackTo(4) + Vector3.up * 2f, B.StairTop);

            Log("");
            Log("== Moves (the clock's functions at their marked times)");
            Moves(rooms);

            Pictures(content, door, rooms);
            Object.DestroyImmediate(go);
        }

        // The state parts write 6 bytes and read them back to the same state.
        static void NetRoundTrip(RevolvingDoor door, SeesawPlank seesaw, PortraitRooms rooms)
        {
            var sent = new byte[8];
            door.SetAngle(123.4f);
            seesaw.SetAngle(-7.5f, 0.0);
            rooms.Pretend(1, true, false);
            rooms.Pretend(3, false, true);
            var write = new NetBlock(sent, 0, 6);
            door.WriteNet(ref write);
            seesaw.WriteNet(ref write);
            rooms.WriteNet(ref write);
            door.SetAngle(0f);
            seesaw.SetAngle(0f, 0.0);
            rooms.Pretend(1, false, false);
            rooms.Pretend(3, false, false);
            var read = new NetBlock(sent, 0, 6);
            door.ReadNet(ref read);
            seesaw.ReadNet(ref read);
            rooms.ReadNet(ref read);
            var again = new byte[8];
            var rewrite = new NetBlock(again, 0, 6);
            door.WriteNet(ref rewrite);
            seesaw.WriteNet(ref rewrite);
            rooms.WriteNet(ref rewrite);
            bool same = true;
            for (int i = 0; i < 6; i++) same &= sent[i] == again[i];
            Check("E5 online round trip (the door at 123.4, the plank at -7.5, partition 2 opened, partition 4 torn)",
                  write.Written == 6 && read.At == 6 && same && Mathf.Abs(door.Angle - 123.4f) < .03f && rooms.Opened(1) && !rooms.Torn(1) && rooms.Torn(3) && !rooms.Opened(3),
                  write.Written + " bytes, read " + read.At + ", the same again " + same + ", the door " + F(door.Angle));
            door.SetAngle(0f);
            seesaw.SetAngle(0f, 0.0);
            rooms.Pretend(1, false, false);
            rooms.Pretend(3, false, false);
        }

        static void Moves(PortraitRooms rooms)
        {
            double atMiddle = -T.FrameX0 / T.FrameSpeed + T.FrameAt[0];
            float closest = float.MaxValue;
            for (double t = 0; t < T.FrameCycle; t += .05)
                for (int l = 0; l < T.LaneZ0.Length; l++)
                    for (int j = 0; j < T.FramesPerLane; j++)
                        for (int k = j + 1; k < T.FramesPerLane; k++)
                            closest = Mathf.Min(closest, Mathf.Abs(T.FrameX(l, j, t) - T.FrameX(l, k, t)));
            Check("M1 the frames: lane 1's first in the middle at " + F(atMiddle) + " s; never closer than 6.5 m in a lane",
                  Mathf.Abs(T.FrameX(0, 0, atMiddle)) < .01f && closest >= 6.5f, "x " + F(T.FrameX(0, 0, atMiddle)) + ", closest " + F(closest) + " m");
            Check("M2 the door's servant: away at 6.5 s, the bell at 7.5 s, pushing at 9 s", T.Servant(6.5) == 0 && T.Servant(7.5) == 1 && T.Servant(9.0) == 2,
                  T.Servant(6.5) + " / " + T.Servant(7.5) + " / " + T.Servant(9.0));
            int mostLit = 0;
            double ladderDark = 0;
            for (double t = 0; t < T.EyeCycle; t += .01)
            {
                int lit = 0;
                for (int i = 0; i < 4; i++) if (T.Eye(i, t) == 2) lit++;
                mostLit = Mathf.Max(mostLit, lit);
                if (T.Eye(4, t) == 0) ladderDark += .01;
            }
            Check("M3 eye 1: glowing at 0.3 s, lit at 1.5 s, dark at 3.5 s; at most two of the stair's four lit at once",
                  T.Eye(0, .3) == 1 && T.Eye(0, 1.5) == 2 && T.Eye(0, 3.5) == 0 && mostLit <= 2,
                  T.Eye(0, .3) + " / " + T.Eye(0, 1.5) + " / " + T.Eye(0, 3.5) + ", most lit " + mostLit + "; the ladder's eye dark " + F(ladderDark) + " s of 6 (the climb takes 2.9 s + 0.45)");
            float lo = 0f, hi = 0f;
            double steppable = 0;
            float step = Mathf.Asin(.6f / T.SeeHalf) * Mathf.Rad2Deg;
            for (double t = 0; t < T.SeeCycle; t += .1)
            {
                float a = T.SeesawAlone(t);
                lo = Mathf.Min(lo, a);
                hi = Mathf.Max(hi, a);
                if (Mathf.Abs(a) <= step) steppable += .1;
            }
            Check("M4 the seesaw by the restorer alone swings to both ends (12 degrees)", lo < -11.5f && hi > 11.5f,
                  F(lo) + " .. " + F(hi) + " degrees; its ends within 0.6 m of the fixed boards (|angle| <= " + F(step) + ") " + F(steppable) + " s of " + F(T.SeeCycle));
            // The two gates' 4 s shut times meet end to end (gate 1 shut 6..10 s, gate 2 10..14 s): they only touch, and
            // the time neither leaves a pawn-wide gap (0.8 m of the 4.5 m slide) is reported, not judged. "Right across" is
            // within 4.5 mm; the eased slides' ends keep both that close for 0.07 s around 10 s.
            double bothShut = 0, neitherGap = 0;
            float narrow = 1f - .8f / T.PanelSlide;
            for (double t = 0; t < T.GateCycle; t += .01)
            {
                if (T.Gate(0, t) >= .999f && T.Gate(1, t) >= .999f) bothShut += .01;
                if (T.Gate(0, t) > narrow && T.Gate(1, t) > narrow) neitherGap += .01;
            }
            Check("M5 the racks: gate 1 in at 1 s and shut at 7 s, gate 2 shut at 1 s, their shut times only touch; the climbing rack out at 1 s, in at 11 s, going in at 9 s",
                  T.Gate(0, 1.0) == 0f && T.Gate(0, 7.0) == 1f && T.Gate(1, 1.0) == 1f && bothShut < .1 && T.Climb(1.0) == 1f && T.Climb(11.0) == 0f && T.ClimbGoingIn(9.0),
                  "both right across " + F(bothShut) + " s of " + F(T.GateCycle) + "; neither leaves a 0.8 m gap " + F(neitherGap) + " s");
            int longest = 0, mostGone = 0;
            double twoWide = 0;
            for (double t = 0; t < T.GapCycle; t += .02)
            {
                int run = 0, n = 0, widest = 0;
                for (int j = 0; j < T.Slots; j++)
                {
                    if (T.Board(j, t) == 2) { run++; n++; widest = Mathf.Max(widest, run); }
                    else run = 0;
                }
                longest = Mathf.Max(longest, widest);
                mostGone = Mathf.Max(mostGone, n);
                if (widest >= 2) twoWide += .02;
            }
            Check("M6 the beam's boards: a gap is one board (two while a board swings over)", longest <= 2,
                  "widest " + longest + " boards, at most " + mostGone + " gone at once, two wide " + F(twoWide / T.GapCycle * 100.0) + " % of the time");
            bool carried = true;
            double start = 2 * T.BandEvery;
            for (double age = 1.0; age * T.WaveV - 2f <= T.BridgeL; age += .02)
            {
                float s = (float)age * T.WaveV - 2f;
                int i = Mathf.Clamp(Mathf.FloorToInt(s / T.SlatL), 0, T.SlatCount - 1);
                carried &= T.Slat(i, start + age) >= .999f;
            }
            Check("M7 the louvers: a walker in the middle of a band at 2 m/s has a flat slat under it all the way", carried,
                  "a band of " + F(T.Band) + " m every " + F(T.BandEvery) + " s");
            var west = new int[rooms.Count];
            for (int seed = 1; seed <= 400; seed++)
            {
                rooms.Draw(seed);
                for (int p = 0; p < rooms.Count; p++) if (rooms.Door(p) == 0) west[p]++;
            }
            bool even = true;
            foreach (int k in west) even &= k > 160 && k < 240;
            rooms.Draw(1);
            var answer = new List<string>();
            for (int p = 0; p < rooms.Count; p++) answer.Add(rooms.Door(p) == 0 ? "서" : "동");
            Check("M8 the rooms over 400 seeds: each partition's door on the west about half", even,
                  string.Join(", ", west) + " of 400 on the west; seed 1's doors [" + string.Join(", ", answer) + "]");
        }

        static double FirstTime(Func<double, bool> ok)
        {
            for (double t = 0; t < 60; t += .05) if (ok(t)) return t + .025;
            return 0;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Every device (and its pictures) where the clock has it at `time`.
        static void Pose(double time)
        {
            foreach (var p in frame.GetComponentsInChildren<IRampartPreview>(true)) p.Preview(time);
            foreach (var p in frame.GetComponentsInChildren<IGalleryPicture>(true)) if (!(p is IRampartPreview)) p.PosePicture(time);
            Physics.SyncTransforms();
        }

        // What a ray straight down from `from` (section frame) lands on: the floor at `expect`.
        static void Under(string name, Vector3 from, float expect) => UnderWorld(name, frame.TransformPoint(from), expect);

        static void UnderWorld(string name, Vector3 o, float expect)
        {
            bool hit = Physics.Raycast(o, Vector3.down, out var floor, 40f, ~0, QueryTriggerInteraction.Ignore);
            float at = hit ? frame.InverseTransformPoint(floor.point).y : float.NaN;
            Check(name, hit && Mathf.Abs(at - expect) < .1f, hit ? floor.collider.name + " at y " + F(at) : "nothing under " + Vs(frame.InverseTransformPoint(o)));
        }

        // Nothing under `o` (world) down to `below` (section frame y).
        static void Below(string name, Vector3 o, float below)
        {
            bool hit = Physics.Raycast(o, Vector3.down, out var floor, 60f, ~0, QueryTriggerInteraction.Ignore);
            float at = hit ? frame.InverseTransformPoint(floor.point).y : float.NegativeInfinity;
            Check(name, at < below, hit ? "the first floor is " + floor.collider.name + " at y " + F(at) : "nothing under");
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

        // Nothing in front of `from` along `dir` within `reach`.
        static void Clear(string name, Vector3 from, Vector3 dir, float reach)
        {
            bool hit = Physics.Raycast(frame.TransformPoint(from), frame.TransformDirection(dir), out var h, reach, ~0, QueryTriggerInteraction.Ignore);
            Check(name, !hit, hit ? "hits " + h.collider.name + " at " + Vs(frame.InverseTransformPoint(h.point)) : "clear for " + F(reach) + " m");
        }

        // The first thing between `from` and `to` (section frame) is the one named.
        static void Through(string name, Vector3 from, Vector3 to, string first)
        {
            Vector3 o = frame.TransformPoint(from), d = frame.TransformPoint(to) - o;
            bool hit = Physics.Raycast(o, d.normalized, out var h, d.magnitude + .5f, ~0, QueryTriggerInteraction.Ignore);
            Check(name, hit && h.collider.name == first, hit ? "first " + h.collider.name + " at " + Vs(frame.InverseTransformPoint(h.point)) : "nothing hit");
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

        static void Pictures(Transform content, RevolvingDoor door, PortraitRooms rooms)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Log("NOT RUN: pictures (no graphics device)"); return; }
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            var sun = new GameObject("Validation sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.2f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(72f, -30f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Validation camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .1f; camera.farClipPlane = 800f;
            // A lamp with the camera: the servants' ways inside the walls have no window.
            var lamp = new GameObject("Validation lamp").AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 30f; lamp.intensity = 1.4f; lamp.shadows = LightShadows.None;
            lamp.transform.SetParent(camera.transform, false);
            // The ceiling and its panes are taken away for the pictures (the sun in a hall 24 m tall).
            var hidden = new List<Renderer>();
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
                if (r.enabled && (r.name == "PG ceiling" || r.name == "PG skylight pane")) { r.enabled = false; hidden.Add(r); }
            Log("");
            Log("== Pictures (each at a clock time: where the shared clock puts every device; the hall's ceiling taken away)");
            double atMiddle = -T.FrameX0 / T.FrameSpeed + T.FrameAt[0];
            Shot("pg_01_overview", 6.0, V(-48f, 78f, 18f), V(0f, 6f, 92f), 60f);
            Shot("pg_02_workshop_frames", atMiddle, V(-6f, 9f, 12f), V(0f, .6f, 30f), 64f);
            Shot("pg_03_frame_hole", atMiddle, V(-3.2f, 1.1f, 17.4f), V(0f, .8f, 17.4f), 60f);
            // From the foot of the servants' stair, looking back south at the door and the servant pushing it back.
            door.SetAngle(20f);
            Shot("pg_04_portrait_door_servant", 9.0, V(12.5f, 1.9f, 49f), V(12.4f, 1.3f, 43f), 70f);
            door.SetAngle(0f);
            Shot("pg_05_servants_stair_eyes", 1.5, V(12.5f, 2.4f, 47.4f), V(12.5f, 6f, 66f), 72f);
            Shot("pg_06_keepers_from_the_gallery", 1.5, V(1f, 7f, 50f), V(10f, 3.5f, 60f), 70f);
            Shot("pg_07_scaffold_seesaw", 4.0, V(11.8f, 11.2f, 74.3f), V(-10f, 9.3f, 80f), 66f);
            Shot("pg_08_seesaw_from_below", 9.0, V(-2f, 5f, 68f), V(0f, 9.5f, 77f), 62f);
            Shot("pg_09_store_racks", 7.0, V(-12.5f, 11.9f, 80.5f), V(-12.5f, 11.6f, 95f), 66f);
            Shot("pg_10_frame_beam", 3.0, V(-12.3f, 16f, 102.8f), V(10f, 13.4f, 110f), 62f);
            Shot("pg_11_beam_from_below", 3.0, V(2f, 5f, 97f), V(0f, 12.5f, 107f), 62f);
            Shot("pg_12_louvers", 5.0, V(11.6f, 20.3f, 128f), V(-10f, 18.3f, 134f), 66f);
            Shot("pg_13_louvers_from_above", 5.0, V(2f, 31f, 119f), V(0f, 18.5f, 131f), 55f);
            // The rooms as if the first runners had been through: partition 1's door opened, partition 2's chute torn and
            // its door opened after, partition 3's chute torn.
            rooms.Draw(1);
            rooms.Pretend(0, true, false);
            rooms.Pretend(1, true, true);
            rooms.Pretend(2, false, true);
            Shot("pg_14_portrait_rooms", 5.0, V(0f, 20.6f, 136f), V(0f, 19.8f, 143f), 62f);
            // Nearly straight down: the partitions are 5.5 m tall and 2.5 m apart.
            Shot("pg_15_rooms_from_above", 5.0, V(0f, 42f, 145f), V(0f, 18.5f, 150f), 52f);
            // The last room with its door opened: the exit under the equestrian portrait through it.
            rooms.Pretend(4, true, false);
            Shot("pg_16_exit", 5.0, V(1.5f, 20.2f, 154.8f), V(0f, 20f, 160f), 62f);
            for (int p = 0; p < 5; p++) rooms.Pretend(p, false, false);
            foreach (var r in hidden) r.enabled = true;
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

    // The gallery in Play Mode for 13.6 s, offline (the obstacle clock is the scene's time): every mover woken kinematic and
    // where the clock puts it, the beam's boards and the louvers' floors switched on time, and stand-ins (StandIn: a body
    // that can be driven, hit, set down and weighed) where each judging device should or should not reach them - one
    // holding a door wing (on the rotor, gripping it), one walking in eye 1's lit beam and one standing still in eye 2's,
    // one in gate 1's closing gap, one hanging on the climbing rack, one on board 11 of the beam, one on the seesaw's east
    // end, one walking through partition 1's door and one through partition 2's chute. Still nobody runs it.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.PortraitGalleryPlayCheck.RunPlayBatch -logFile <file>
    // Results: Logs/PortraitGalleryValidation/play.txt.
    [InitializeOnLoad]
    public static class PortraitGalleryPlayCheck
    {
        const string ActiveKey = "ChessFight.R1068.Gallery.Play", ExitKey = "ChessFight.R1068.Gallery.Exit", BadKey = "ChessFight.R1068.Gallery.Bad";
        const string Folder = "Logs/PortraitGalleryValidation", Report = "play.txt";
        const double Watch = 13.6, Limit = 300.0;

        static readonly List<string> errors = new List<string>();
        static readonly List<string> failures = new List<string>();
        static readonly List<(double at, float angle)> turns = new List<(double, float)>();
        static GameObject placed;
        static double began, placedAt;
        static int steps, boardMismatch, slatMismatch;
        static StandIn pusher, walker, still, squeezed, hanging, onBoard, onPlank, throughDoor, throughChute;
        static int doorP0, chuteP1;

        // A stand-in for a pawn: the devices look for a character (ICharacterDriver) that can be hit (IHitReceiver); this
        // one only notes what it is given. It can walk between two local points at a speed (`once`: then stop).
        sealed class StandIn : MonoBehaviour, ICharacterDriver, IHitReceiver
        {
            public readonly List<(double at, Vector3 push, float down, bool drop)> Hits = new List<(double, Vector3, float, bool)>();
            public readonly List<(double at, Vector3 to)> SetDown = new List<(double, Vector3)>();
            public Vector3 from, to;
            public float speed;
            public bool walking, once;
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation)
            {
                SetDown.Add((ObstacleClock.Now, position));
                walking = false;
                transform.position = position + Vector3.up;
            }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) =>
                Hits.Add((ObstacleClock.Now, push, knockdownSeconds, dropFromWallOrRide));

            void FixedUpdate()
            {
                if (!walking) return;
                transform.localPosition = Vector3.MoveTowards(transform.localPosition, to, speed * Time.fixedDeltaTime);
                if ((transform.localPosition - to).sqrMagnitude > 1e-6f) return;
                if (once) { walking = false; return; }
                var t = to; to = from; from = t;
            }
        }

        static StandIn Place(string name, Transform parent, Vector3 localPosition, float height = 1.6f)
        {
            var go = new GameObject("R1068 stand-in " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            return go.AddComponent<StandIn>();
        }

        static StandIn Walk(StandIn s, Vector3 to, float speed, bool once)
        {
            s.from = s.transform.localPosition;
            s.to = to;
            s.speed = speed;
            s.once = once;
            s.walking = true;
            return s;
        }

        static PortraitGalleryPlayCheck()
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
            if (value.Length > 0) Debug.Log("[PortraitGallery] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Portrait Gallery (Play)", false, 214)]
        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1068 portrait gallery in Play (" +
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
                errors.Clear(); failures.Clear(); turns.Clear();
                placed = null; steps = boardMismatch = slatMismatch = 0;
                pusher = walker = still = squeezed = hanging = onBoard = onPlank = throughDoor = throughChute = null;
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
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PortraitGalleryValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    return;
                }
                if (pusher == null)
                {
                    // After the section's Start (the seed's doors).
                    var at = placed.transform;
                    // Holding a door wing in the gallery's quarter (on the rotor, a grip to it): pushes clockwise, weight 1.
                    // 1.5 m out at -70 degrees, 25 degrees from the wing at -45 (a pawn holds a wing; exactly halfway
                    // between two wings, -90, the wing it pushes would flip from step to step).
                    var door = placed.GetComponentInChildren<RevolvingDoor>();
                    var rotor = door.transform.Find("PG door rotor").GetComponent<Rigidbody>();
                    float side = -70f * Mathf.Deg2Rad;
                    pusher = Place("holding a door wing", rotor.transform, V(1.5f * Mathf.Sin(side), 1f, 1.5f * Mathf.Cos(side)));
                    var grip = pusher.gameObject.AddComponent<FixedJoint>();
                    pusher.GetComponent<Rigidbody>().isKinematic = true;
                    grip.connectedBody = rotor;
                    // Walking to and fro in eye 1's beam (lit 0.8 .. 2.8 s), standing still in eye 2's (lit 3.8 .. 5.8 s).
                    float y1 = B.StairY(T.EyeZ[0]) + .9f, y2 = B.StairY(T.EyeZ[1]) + .9f;
                    walker = Walk(Place("walking in eye 1's beam", at, V(12.5f, y1, T.EyeZ[0] - .7f)), V(12.5f, y1, T.EyeZ[0] + .7f), 1f, false);
                    still = Place("standing still in eye 2's beam", at, V(12.5f, y2, T.EyeZ[1]));
                    // In gate 1's closing gap by the passage's east wall, just south of the gate's line (it closes 4 .. 6 s).
                    squeezed = Place("in gate 1's closing gap", at, V(-11f, B.StoreFloor(T.GateZ[0]) + 1.2f, T.GateZ[0] - .1f));
                    // Hanging on the climbing rack by the bay wall (it goes in 8 .. 10 s).
                    hanging = Place("hanging on the climbing rack", at, V(-14f, 12.5f, T.ClimbZ - .4f), .5f);
                    // On board 11 of the beam (crew 1 lifts it at 8.1 s).
                    var beam = placed.GetComponentInChildren<BeamBoards>().transform;
                    onBoard = Place("on board 11", beam, V(0f, .85f, BeamBoards.SlotZ(10)));
                    // On the seesaw's east end (a child of the plank: weight 1, 4.5 m east of the trestle).
                    var plank = placed.GetComponentInChildren<SeesawPlank>().transform.Find("PG seesaw plank");
                    onPlank = Place("on the seesaw's east end", plank, V(0f, .85f, -4.5f));
                    // Through partition 1's door and partition 2's chute, at 1.5 m/s.
                    var rooms = placed.GetComponentInChildren<PortraitRooms>();
                    doorP0 = rooms.Door(0);
                    chuteP1 = 1 - rooms.Door(1);
                    float sy = B.SkyY + .9f;
                    throughDoor = Walk(Place("through partition 1's door", at, V(T.DoorX(0, doorP0), sy, T.PartitionZ[0] - 1.5f)),
                                       V(T.DoorX(0, doorP0), sy, T.PartitionZ[0] + 1.6f), 1.5f, true);
                    throughChute = Walk(Place("through partition 2's chute", at, V(T.DoorX(1, chuteP1), sy, T.PartitionZ[1] - 1.5f)),
                                        V(T.DoorX(1, chuteP1), sy, T.PartitionZ[1] + .8f), 1.5f, true);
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

        // Each frame: the floors that come and go against the clock (one step's grace), and the door's angle.
        static void Sample()
        {
            steps++;
            double now = ObstacleClock.Now, before = now - .05;
            var beam = placed.GetComponentInChildren<BeamBoards>();
            for (int j = 0; j < T.Slots; j++)
            {
                var c = beam.transform.Find("PG beam board " + (j + 1)).GetComponent<Collider>();
                // 12-19: a lifted board's collider is there through the lift (BeamBoard)
                bool there = T.Board(j, now) != 2 || T.Lifting(j, now, out _) >= 0f, thereBefore = T.Board(j, before) != 2 || T.Lifting(j, before, out _) >= 0f;
                if (c.enabled != there && c.enabled != thereBefore) boardMismatch++;
            }
            var louvers = placed.GetComponentInChildren<Louvers>();
            for (int i = 0; i < T.SlatCount; i++)
            {
                var c = louvers.transform.Find("PG louver floor " + (i + 1)).GetComponent<Collider>();
                bool flat = T.Slat(i, now) >= .999f, flatBefore = T.Slat(i, before) >= .999f;
                if (c.enabled != flat && c.enabled != flatBefore) slatMismatch++;
            }
            turns.Add((now, placed.GetComponentInChildren<RevolvingDoor>().Angle));
        }

        // The door's mean turning rate (degrees a second, + clockwise) between two clock times.
        static float Rate(double from, double to)
        {
            float sum = 0f;
            double t0 = double.NaN, t1 = 0;
            for (int i = 1; i < turns.Count; i++)
            {
                if (turns[i].at < from || turns[i].at > to) continue;
                if (double.IsNaN(t0)) t0 = turns[i - 1].at;
                sum += Mathf.DeltaAngle(turns[i - 1].angle, turns[i].angle);
                t1 = turns[i].at;
            }
            return double.IsNaN(t0) || t1 <= t0 ? 0f : sum / (float)(t1 - t0);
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
            Check("P1 every mover woken kinematic (9 frames, 3 racks)", movers.Length == 12 && loose == 0, movers.Length + " movers, " + loose + " not kinematic");
            var first = placed.GetComponentsInChildren<CarriedFrame>()[0];
            float fx = frame.InverseTransformPoint(first.transform.position).x, fwant = first.X(now);
            Check("P2 lane 1's first frame where the clock puts it", Mathf.Abs(fx - fwant) < .3f, "x " + F(fx) + " (clock " + F(fwant) + ")");
            var rack = Array.Find(placed.GetComponentsInChildren<HangingRack>(), r => r.Gate == 0);
            float rx = frame.InverseTransformPoint(rack.transform.position).x, rwant = rack.EastEdge(now);
            Check("P3 gate 1 where the clock puts it", Mathf.Abs(rx - rwant) < .3f, "east edge x " + F(rx) + " (clock " + F(rwant) + ")");
            Check("P4 the beam's boards on time", boardMismatch == 0, boardMismatch + " mismatches over " + steps + " frames");
            Check("P5 the louvers' floors on time", slatMismatch == 0, slatMismatch + " mismatches over " + steps + " frames");

            Log("");
            Log("== The stand-ins");
            float alone = Rate(1.0, 6.8), back = Rate(8.2, 9.8);
            Check("P10 one pusher on a wing turns the door a quarter in 2 s; the servant (weight 3) turns it back",
                  Mathf.Abs(alone - 45f) < 5f && Mathf.Abs(back + 45f) < 5f, "1 .. 6.8 s: " + F(alone) + " deg/s, 8.2 .. 9.8 s: " + F(back) + " deg/s");
            var eyes = placed.GetComponentInChildren<EyeHoles>();
            bool caughtInBeam = walker.SetDown.Count == 1 && T.Eye(0, walker.SetDown[0].at) == 2 && (frame.InverseTransformPoint(walker.SetDown[0].to) - eyes.BackTo(0)).magnitude < .05f
                                && walker.Hits.Count == 1 && walker.Hits[0].down >= T.CarryDown && walker.Hits[0].drop;
            Check("P11 eye 1 catches whoever moves in its lit beam (about 1.05 s), sets it down at the stair's foot for 2 s",
                  caughtInBeam && walker.SetDown[0].at < 1.4, SetDowns(walker) + "; " + Hits(walker));
            Check("P12 eye 2 leaves whoever stands still in its beam", still.SetDown.Count == 0 && still.Hits.Count == 0, SetDowns(still) + "; " + Hits(still));
            Check("P13 gate 1 pushes whoever is in its closing gap back south, once (about 5 s), no knockdown",
                  squeezed.Hits.Count == 1 && squeezed.Hits[0].push.z < 0f && squeezed.Hits[0].down == 0f && !squeezed.Hits[0].drop && squeezed.Hits[0].at > 4.5 && squeezed.Hits[0].at < 6.0,
                  Hits(squeezed));
            // (R1194: it scraped them off till 12-19, when the wall was made to stop them instead - HangingRack.WallStop)
            Check("P14 the climbing rack going in (8 .. 10 s) leaves whoever hangs on it alone: the bay wall stops them",
                  hanging.Hits.Count == 0 && hanging.SetDown.Count == 0, Hits(hanging) + "; " + SetDowns(hanging));
            Check("P15 the crew lifting board 11 (8.1 s) tips whoever stands on it off the beam",
                  onBoard.Hits.Count == 1 && onBoard.Hits[0].drop && onBoard.Hits[0].down > 0f && Math.Abs(onBoard.Hits[0].at - 8.1) < .2, Hits(onBoard));
            var seesaw = placed.GetComponentInChildren<SeesawPlank>();
            float target = Mathf.Clamp(T.SeeK * (T.RestorerWeight * T.Restorer(now) + seesaw.Load), -T.SeeMax, T.SeeMax);
            Check("P16 the seesaw weighs the one on its east end and follows its target",
                  Mathf.Abs(seesaw.Load + 4.5f) < .3f && Mathf.Abs(seesaw.Angle - target) < 1f, "load " + F(seesaw.Load) + ", angle " + F(seesaw.Angle) + " (target " + F(target) + ")");
            var rooms = placed.GetComponentInChildren<PortraitRooms>();
            Check("P17 partition 1's door opens for whoever goes through it (for good)", rooms.Opened(0) && !rooms.Torn(0),
                  "door " + (doorP0 == 0 ? "west" : "east") + ", opened " + rooms.Opened(0) + ", torn " + rooms.Torn(0));
            Check("P18 partition 2's chute tears for whoever goes through it, its box lets go of its floor", rooms.Torn(1) && !rooms.Opened(1) && rooms.Falls == 1,
                  "chute " + (chuteP1 == 0 ? "west" : "east") + ", torn " + rooms.Torn(1) + ", opened " + rooms.Opened(1) + ", falls " + rooms.Falls);
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check("P8 errors logged in Play", errors.Count == 0, errors.Count.ToString());
        }

        static string Hits(StandIn s)
        {
            var parts = new List<string>();
            foreach (var h in s.Hits) parts.Add("clock " + F(h.at) + " s push " + h.push.ToString("0.0") + (h.down > 0f ? " down " + F(h.down) + " s" : "") + (h.drop ? " let go" : ""));
            return s.Hits.Count + " hits" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "");
        }

        static string SetDowns(StandIn s)
        {
            var parts = new List<string>();
            foreach (var d in s.SetDown) parts.Add("clock " + F(d.at) + " s at " + placed.transform.InverseTransformPoint(d.to).ToString("0.0"));
            return s.SetDown.Count + " set down" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "");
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
