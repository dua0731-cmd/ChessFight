using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using R = ChessFight.Network.JewelClawRules;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1123 12-22: the royal jewel workshop's claws that pick players and its effects, in Play on a copy of the project
    // (Tools/Run-RoyalJewelWorkshopFx.ps1), in the course test's scene for the game's light, with the game's own pawn: picked
    // standing and running on, missed stopping, turning back and stepping off; the same on the online clock's size; a client
    // fed the host's bytes late; then every device's warning and effects as pictures. Numbers and pictures in
    // <copy>/Logs/RoyalJewelWorkshopFx. A frame is a 60th of a second whatever it takes. Not people, not Steam.
    [InitializeOnLoad]
    public static partial class RoyalJewelWorkshopFxCheck
    {
        const string Active = "ChessFight.R1123.Fx", Bad = "ChessFight.R1123.FxBad", Exit = "ChessFight.R1123.FxExit";
        const string Section = "Assets/Prefabs/PawnRushSections/Mid_2-8_RoyalJewelWorkshop.prefab", PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const string LightScene = "Assets/Scenes/PawnRush_Courses.unity";
        const double Limit = 420.0;
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/RoyalJewelWorkshopFx"));

        static readonly List<string> errors = new List<string>();
        static int failed, lastFrame, mostAlive;
        static double began;
        static IEnumerator script;
        static Transform frame;
        static Camera cam;
        static GameObject placed, pawn;
        static ICharacterDriver driver;
        static RoyalJewelWorkshopFx fx;

        static RoyalJewelWorkshopFxCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(Exit, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Finish;
        }

        static bool Has(string arg) => Array.IndexOf(Environment.GetCommandLineArgs(), arg) >= 0;
        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static void Log(string line)
        {
            File.AppendAllText(Path.Combine(Folder, "fx.txt"), line + "\n");
            Debug.Log("[JewelWorkshopFx] " + line);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failed++;
        }

        public static void RunBatch()
        {
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder)) File.Delete(old);
            File.WriteAllText(Path.Combine(Folder, "fx.txt"), "R1123 jewel workshop effects in Play, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "\n");
            int bad = 0;
            foreach (var path in Directory.GetFiles("Assets/Resources/RoyalJewelWorkshopFx", "*.shader"))
            {
                var s = AssetDatabase.LoadAssetAtPath<Shader>(path.Replace('\\', '/'));
                foreach (var m in ShaderUtil.GetShaderMessages(s))
                    if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) { bad++; Log("      " + s.name + ": " + m.message + " (" + Path.GetFileName(m.file) + ":" + m.line + ")"); }
            }
            foreach (var path in Directory.GetFiles("Assets/Resources/RoyalJewelWorkshopFx/Water", "*.shader").Concat(Directory.GetFiles("Assets/Resources/RoyalJewelWorkshopFx/Gems", "*.shader")).Concat(Directory.GetFiles("Assets/Resources/RoyalJewelWorkshopFx/Light", "*.shader")))
            {
                var s = AssetDatabase.LoadAssetAtPath<Shader>(path.Replace('\\', '/'));
                foreach (var m in ShaderUtil.GetShaderMessages(s))
                    if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) { bad++; Log("      " + s.name + ": " + m.message + " (" + Path.GetFileName(m.file) + ":" + m.line + ")"); }
            }
            foreach (var path in new[] { "Water/JW_WaterSWE", "Gems/JewelPhotons" })
            foreach (var m in ShaderUtil.GetComputeShaderMessages(AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Resources/RoyalJewelWorkshopFx/" + path + ".compute")))
                if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) { bad++; Log("      " + path + ": " + m.message + " (" + Path.GetFileName(m.file) + ":" + m.line + ")"); }
            SessionState.SetInt(Bad, bad);
            EditorSceneManager.OpenScene(LightScene, OpenSceneMode.Single);
            foreach (var t in Object.FindObjectsByType<CoursePrefabTest>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.gameObject.SetActive(false);
            foreach (var t in Object.FindObjectsByType<PlaytestSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.gameObject.SetActive(false);
            SessionState.SetBool(Active, true);
            SessionState.SetBool(Exit, false);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Active, false))
            {
                errors.Clear();
                failed = SessionState.GetInt(Bad, 0);
                began = EditorApplication.timeSinceStartup;
                script = Script();
                lastFrame = -1;
                Application.logMessageReceived += OnLog;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Exit, false)) Finish();
        }

        static void OnLog(string text, string stack, LogType type)
        {
            if (text != null && text.Contains(".urtshader") || stack != null && stack.Contains("UnityEditor.Search.")) return;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception || type == LogType.Warning && text != null && (text.StartsWith("[Obstacle]") || text.StartsWith("[왕실 세공실")))
                errors.Add(text + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            bool more = false;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                more = script.MoveNext();
            }
            catch (Exception e) { Check("run", false, e.ToString()); }
            if (more) return;
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            Check("no errors", errors.Count == 0, errors.Count == 0 ? "none" : errors.Count + ":\n" + string.Join("\n", errors.Take(8)));
            Log("took " + F(EditorApplication.timeSinceStartup - began) + " s in Play, " + F(Time.timeAsDouble) + " s of the game");
            Time.captureDeltaTime = 0f;
            SessionState.SetInt(Bad, failed);
            SessionState.SetBool(Active, false);
            SessionState.SetBool(Exit, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(Exit, false);
            int bad = SessionState.GetInt(Bad, 0);
            Log(bad == 0 ? "ALL PASS" : bad + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(bad == 0 ? 0 : 1);
        }

        // ------------------------------------------------------------------ the run (a step a frame)

        static IEnumerator Wait(float seconds)
        {
            double until = Time.timeAsDouble + seconds;
            while (Time.timeAsDouble < until) { if (fx != null) mostAlive = Mathf.Max(mostAlive, fx.Alive); yield return null; }
        }

        // Until the clock is `at` into a round of `cycle` (a jump of the clock starts the effects again).
        static IEnumerator Until(double at, double cycle)
        {
            double wait = T.Mod(at - ObstacleClock.Now, cycle);
            return Wait((float)wait);
        }

        static Vector3 Hips => frame.InverseTransformPoint(driver.FollowTarget.position);

        // (put somewhere as if it started over: every light takes it again)
        static void Put(Vector3 feet, float yaw = 0f)
        {
            driver.SetCommand(default);
            placed.GetComponentInChildren<LightRides>()?.Forget(driver);
            driver.Teleport(frame.TransformPoint(feet), frame.rotation * Quaternion.Euler(0f, yaw, 0f));
        }

        static void Go(Vector3 way) => driver.SetCommand(new CharacterCommand { Move = frame.TransformDirection(way), Aim = frame.TransformDirection(way) });

        static IEnumerator Script()
        {
            Time.captureDeltaTime = 1f / 60f;
            placed = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Section));
            frame = placed.GetComponentsInChildren<Transform>(true).First(t => t.name == B.FrameName);
            var other = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.CompareTag("MainCamera"));
            cam = new GameObject("fx check camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.nearClipPlane = .05f;
            cam.farClipPlane = 400f;
            if (other != null) { cam.clearFlags = other.clearFlags; cam.backgroundColor = other.backgroundColor; other.enabled = false; }
            cam.targetTexture = new RenderTexture(160, 90, 24);
#if CF_URP
            var extra = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            extra.renderPostProcessing = true;
            extra.requiresDepthTexture = extra.requiresColorTexture = true;
#endif
            Aim(V(-18f, 5f, 8f), V(-24f, 2f, 16f));
            for (int i = 0; i < 40; i++) yield return null;
            fx = placed.GetComponentInChildren<RoyalJewelWorkshopFx>();
            Check("effects made", fx != null, fx != null ? "RoyalJewelWorkshopFx runs" : "none");
            int beams = placed.GetComponentsInChildren<Transform>(true).Count(t => t.name == "JW_ClawBeam (model)");
            Check("the crane's beams", beams == 5, beams + " of 5 (2 runways, 3 bridges)");
            int piles = placed.GetComponentsInChildren<Renderer>(true).Count(r => r.enabled && r.name.StartsWith("machines small -2_"));
            Check("no stone piles left", piles == 0, piles + " drawn");
            pawn = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(V(-28f, 1f, 5f)), Quaternion.identity);
            driver = pawn.GetComponentInChildren<ICharacterDriver>();
            if (driver is ITeamAssignable member) member.AssignTeam(0);
            Put(V(-29.5f, .1f, 7f));
            if (!Has("-jwNoClaws")) { var s = Claws(); while (s.MoveNext()) yield return null; }
            if (!Has("-jwNoRest")) { var s = Rest(); while (s.MoveNext()) yield return null; }
            if (Has("-jwRideOnce")) { var s = RideOnce(); while (s.MoveNext()) yield return null; }
            if (Has("-jwRideView")) { var s = RideView(); while (s.MoveNext()) yield return null; }
            if (Has("-jwCauseView")) { var s = CauseView(); while (s.MoveNext()) yield return null; }
            if (!Has("-jwNoLook")) { var s = Looks(); while (s.MoveNext()) yield return null; }
            if (Has("-jwGems")) { var s = Gems(); while (s.MoveNext()) yield return null; }
            if (Has("-jwPlaces")) { var s = Places(); while (s.MoveNext()) yield return null; }
            if (Has("-jwSounds")) { var s = Sounds(); while (s.MoveNext()) yield return null; }
            if (Has("-jwFalls")) { var s = FallsIn(); while (s.MoveNext()) yield return null; }
            if (Has("-jwWeigh")) { var s = Weigh(); while (s.MoveNext()) yield return null; }
            if (Has("-jwJumps")) { var s = Jumps(); while (s.MoveNext()) yield return null; }
            if (Has("-jwBranch")) { var s = BranchOnly(); while (s.MoveNext()) yield return null; }
            if (Has("-jwLight")) { var s = HallLight(); while (s.MoveNext()) yield return null; }
            Log("      most particles at once " + mostAlive);
            Check("particles", mostAlive < 520, mostAlive + " at once");
        }

        // ------------------------------------------------------------------ ① the claws

        static IEnumerator Claws()
        {
            var claws = placed.GetComponentsInChildren<RawStoneClaw>().OrderBy(c => c.Index).ToArray();
            Check("three claws", claws.Length == 3 && claws.Sum(c => c.NetBytes) == 12, claws.Length + ", " + claws.Sum(c => c.NetBytes) + " bytes");
            Aim(V(-18.5f, 4.2f, 9f), V(-24.6f, 3.2f, 16.5f), 60f);
            var w = Wait(1f); while (w.MoveNext()) yield return null;
            Shot("claw_0_watching");
            const float react = .35f;
            foreach (bool online in new[] { false, true })
            {
                ObstacleClock.UseOnlineSize(online);
                w = Wait(.5f); while (w.MoveNext()) yield return null;
                string at = online ? " (online clock)" : "";
                var cases = new (string name, float z, Func<float, Vector3> move, bool caught)[]
                {
                    ("standing", 16f, t => Vector3.zero, true),
                    ("running on", 10.5f, t => Vector3.forward, true),
                    ("stopping", 10.5f, t => t < react ? Vector3.forward : Vector3.zero, false),
                    ("turning back", 10.5f, t => t < react ? Vector3.forward : Vector3.back, false),
                    ("standing, then off", 16f, t => t < react ? Vector3.zero : Vector3.forward, false),
                };
                foreach (var c in cases)
                {
                    var claw = claws[0];
                    // everybody out, the claws back to watching
                    Put(V(-29.5f, .1f, 7f));
                    for (int i = 0; i < 600 && claws.Any(x => x.State.Phase != JewelClawPhase.Watch); i++) yield return null;
                    w = Wait(1.2f); while (w.MoveNext()) yield return null;
                    int grabs = claw.Grabs, caught = claw.Caught, dropped = claw.Dropped;
                    Put(V(T.ClawX, .05f, c.z));
                    bool pictures = !online && (c.name == "standing" || c.name == "running on" || c.name == "stopping");
                    string shot = "claw_" + (c.name == "standing" ? "1_standing" : c.name == "running on" ? "2_running" : "3_stopping") + "_";
                    var seen = new HashSet<JewelClawPhase>();
                    double began = Time.timeAsDouble, lockAt = -1;
                    float speed = 0f, low = 99f, west = 99f, highest = 0f, shadowOff = 0f; Vector3 lockSpot = Vector3.zero, atGrab = Vector3.zero;
                    bool judged = false;
                    while (Time.timeAsDouble - began < 9.0)
                    {
                        var s = claw.State;
                        double now = Time.timeAsDouble;
                        if (s.Phase == JewelClawPhase.Lock && lockAt < 0) { lockAt = now; lockSpot = V((float)s.X, 0f, (float)s.Z); speed = driver.FollowTarget.GetComponentInParent<Rigidbody>() != null ? driver.FollowTarget.GetComponentInParent<Rigidbody>().linearVelocity.z : 0f; }
                        if (!judged) Go(c.move(lockAt < 0 ? -1f : (float)(now - lockAt)));
                        if (claw.Grabs > grabs && !judged) { judged = true; atGrab = Hips; driver.SetCommand(default); }
                        float since = (float)(ObstacleClock.Now - s.Since);
                        if (s.Phase == JewelClawPhase.Drop || s.Phase == JewelClawPhase.Shut)
                            shadowOff = Mathf.Max(shadowOff, new Vector2(claw.Hub.localPosition.x - (float)s.X, claw.Hub.localPosition.z - (float)s.Z).magnitude);
                        if (claw.Caught > caught) { highest = Mathf.Max(highest, Hips.y); if (s.Phase == JewelClawPhase.Carry || s.Phase == JewelClawPhase.Let) west = Mathf.Min(west, Hips.x); }
                        low = Mathf.Min(low, Hips.y);
                        if (pictures)
                        {
                            void Take(JewelClawPhase p, float from, string name) { if (s.Phase == p && since >= from && seen.Add(p)) { Shot(shot + name); } }
                            Vector3 h = Hips;
                            Aim(V(-23.9f, 2.9f, (s.Phase == JewelClawPhase.Track ? h.z : Mathf.Min((float)s.Z, 17f)) - 5f), V(-24.2f, 1.5f, (float)s.Z + .6f), 62f);
                            Take(JewelClawPhase.Track, .7f, "a_track");
                            Take(JewelClawPhase.Lock, .16f, "b_lock");
                            Take(JewelClawPhase.Drop, .2f, "c_drop");
                            Take(JewelClawPhase.Shut, .2f, "d_shut");
                            Take(JewelClawPhase.Lift, .5f, "e_lift");
                            Take(JewelClawPhase.Carry, .8f, "f_carry");
                            Take(JewelClawPhase.Let, .3f, "g_let");
                        }
                        mostAlive = Mathf.Max(mostAlive, fx.Alive);
                        if (judged && (claw.Caught == caught || s.Phase == JewelClawPhase.Back && low < -2f)) break;
                        yield return null;
                    }
                    bool got = claw.Caught > caught;
                    string detail = (got ? "picked" : judged ? "missed" : "never grabbed at") + ", locked " + F(lockAt - began) + " s after it stood there at " + lockSpot.ToString("F2") + " (pawn " + F(speed) + " m/s), at the grab "
                                    + atGrab.ToString("F2") + ", " + F(new Vector2(atGrab.x - lockSpot.x, atGrab.z - lockSpot.z).magnitude) + " m from its middle, hub off its spot " + F(shadowOff);
                    if (got) detail += "; lifted to " + F(highest) + ", west to " + F(west) + ", down to " + F(low);
                    if (!judged)
                    {
                        var box = new Vector3(1.6f, 1.6f, 4.4f);
                        var all = Physics.OverlapBox(frame.TransformPoint(V(T.ClawX, 1.2f, 14.95f)), box, frame.rotation, ~0, QueryTriggerInteraction.Ignore);
                        detail += "; hips " + Hips.ToString("F2") + ", phase " + claw.State.Phase + ", colliders in its stretch " + all.Length + ", of the pawn " + all.Count(x => x.GetComponentInParent<ICharacterDriver>() != null)
                                  + ", authority " + ObstacleClock.Authority + ", " + string.Join(" ", all.GroupBy(x => x.name).OrderByDescending(g => g.Count()).Take(5).Select(g => g.Key + "x" + g.Count()));
                    }
                    Check("claw: " + c.name + at, judged && got == c.caught && shadowOff < .12f && (!got || highest > (float)R.HighY - T.ClawHang - .5f && west < -27.5f && low < -2f), detail);
                }
            }
            ObstacleClock.UseOnlineSize(false);
            var cl = Client(claws[0], claws); while (cl.MoveNext()) yield return null;
        }

        // The host's bytes of one grab, played again to the same claw as a client, 0.1 s late: where its hub is drawn.
        static IEnumerator Client(RawStoneClaw claw, RawStoneClaw[] claws)
        {
            Put(V(-29.5f, .1f, 7f));
            for (int i = 0; i < 600 && claws.Any(x => x.State.Phase != JewelClawPhase.Watch); i++) yield return null;
            var w = Wait(1f); while (w.MoveNext()) yield return null;
            Put(V(T.ClawX, .05f, 16.6f));
            var packets = new List<(double at, byte[] bytes)>();
            var hubs = new List<(double at, Vector3 hub, JewelClawPhase phase)>();
            double t0 = ObstacleClock.Now, next = t0;
            while (ObstacleClock.Now - t0 < 6.5)
            {
                if (ObstacleClock.Now >= next)
                {
                    var b = new byte[R.NetBytes];
                    var block = new NetBlock(b, 0, b.Length);
                    claw.WriteNet(ref block);
                    packets.Add((ObstacleClock.Now, b));
                    next += .1;
                }
                hubs.Add((ObstacleClock.Now, claw.Hub.localPosition, claw.State.Phase));
                yield return null;
            }
            Put(V(-29.5f, .1f, 7f));
            ObstacleClock.Authority = false;
            ObstacleClock.SceneOffset -= ObstacleClock.Now - t0;
            claw.OnSection(null);   // as one that never saw it: its state of 6.5 s on would hold these packets for stale
            int p = 0; float timed = 0f, following = 0f; int counted = 0;
            var phases = new HashSet<JewelClawPhase>();
            var line = new List<string>();
            while (ObstacleClock.Now - t0 < 6.3)
            {
                double now = ObstacleClock.Now;
                while (p < packets.Count && now >= packets[p].at + .1)
                {
                    var block = new NetBlock(packets[p].bytes, 0, R.NetBytes);
                    claw.ReadNet(ref block);
                    p++;
                }
                yield return null;
                var host = hubs.OrderBy(h => Math.Abs(h.at - ObstacleClock.Now)).First();
                float off = (claw.Hub.localPosition - host.hub).magnitude;
                if (counted % 12 == 0) line.Add(F(ObstacleClock.Now - t0) + ":" + host.phase + F(host.hub.y) + "/" + claw.State.Phase + F(claw.Hub.localPosition.y) + "p" + p);
                if (now - t0 < .6) continue;
                counted++;
                phases.Add(claw.State.Phase);
                if (host.phase == JewelClawPhase.Drop || host.phase == JewelClawPhase.Shut || host.phase == JewelClawPhase.Lift || host.phase == JewelClawPhase.Carry) timed = Mathf.Max(timed, off);
                else following = Mathf.Max(following, off);
            }
            ObstacleClock.Authority = true;
            ObstacleClock.SceneOffset = 0.0;
            Check("claw: a client 0.1 s late", timed < .2f && phases.Contains(JewelClawPhase.Carry), "its hub off the host's at most " + F(timed) + " m from the fall to the pit, " + F(following) + " m while it follows, " + counted + " frames, "
                  + packets.Count + " packets of " + R.NetBytes + " bytes");
            if (timed >= .2f) Log("      host/client: " + string.Join(" ", line));
        }

        // ------------------------------------------------------------------ the others

        static IEnumerator Rest()
        {
            IEnumerator w;
            Put(V(0f, .1f, 3.5f));
            // ① a sieve about to turn back
            Aim(V(-9f, 2.6f, .8f), V(-13f, -.6f, 5f), 60f);
            w = Wait(1f); while (w.MoveNext()) yield return null;
            w = Until(T.SieveT * .25 - .15, T.SieveT * .5); while (w.MoveNext()) yield return null;
            Shot("sieve_1_turning");
            Aim(V(-6f, -2.2f, 1.2f), V(-14f, -1.5f, 5f), 65f);
            w = Until(T.SieveT * .25 + .1, T.SieveT * .5); while (w.MoveNext()) yield return null;
            Shot("sieve_2_below");
            // ② the first light: its ring, somebody going in
            Vector3 plate = B.Plate1;
            Aim(plate + V(-3.6f, 2.3f, 2.6f), plate + V(.2f, .9f, 0f), 58f);
            w = Wait(1.4f); while (w.MoveNext()) yield return null;
            Shot("light_1_ring");
            Put(plate + V(0f, .1f, 0f));
            w = Wait(.22f); while (w.MoveNext()) yield return null;
            Shot("light_2_in");
            Aim(B.Land1 + V(-4.5f, 2.6f, 3.5f), B.Land1 + V(0f, 1.2f, -1.2f), 58f);
            double until = Time.timeAsDouble + 4.0;
            while (Time.timeAsDouble < until && Hips.z < B.Frame1.z - .6f) yield return null;
            w = Wait(.12f); while (w.MoveNext()) yield return null;
            Shot("light_3_out");
            // ④ the polishing arm on the second light
            var arm = placed.GetComponentsInChildren<PolishArm>().OrderBy(a => a.Index).First();
            Vector3 on = arm.Way.Point(arm.S, out Vector3 along);
            Vector3 right = Vector3.Cross(Vector3.up, new Vector3(along.x, 0f, along.z).normalized);
            Aim(on - along * 4f + Vector3.up * .8f + right * 1.2f, on + Vector3.up * .5f, 55f);
            w = Wait(1f); while (w.MoveNext()) yield return null;
            w = Until(T.ArmT * .25 + .1, T.ArmT * .5); while (w.MoveNext()) yield return null;
            Shot("arm_1_end_of_swing");
            w = Until(.08, T.ArmT * .5); while (w.MoveNext()) yield return null;
            Shot("arm_2_through_the_light");
            // ③ the carts: at the saw, the warning, coming back, stopping (cart 2, from the strip's west)
            const int c = 1;
            const double saw = T.CartLoad + T.CartGo, back = saw + T.CartSaw;
            Put(V(26f, B.SawY + .1f, 64f));
            Aim(V(28.2f, B.SawY + 1.9f, 55.75f), V(30.7f, B.SawY + 2.3f, T.CartZ[c]), 65f);
            w = Wait(.5f); while (w.MoveNext()) yield return null;
            w = Until(saw + 1.0 - T.CartAt[c], T.CartT); while (w.MoveNext()) yield return null;
            Shot("cart_1_sawing");
            Aim(V(21.6f, B.SawY + 2.4f, 55.75f), V(27.5f, B.SawY + 1f, 54.2f), 55f);
            w = Until(back - .12 - T.CartAt[c], T.CartT); while (w.MoveNext()) yield return null;
            Shot("cart_2_about_to_come_back");
            w = Until(back + .75 - T.CartAt[c], T.CartT); while (w.MoveNext()) yield return null;
            Shot("cart_3_coming_back");
            w = Until(.18 - T.CartAt[c], T.CartT); while (w.MoveNext()) yield return null;
            Shot("cart_4_stopping");
            // ⑤ the grindstones: against and with the pawn
            Aim(V(B.RowX - 4.6f, B.GrindY + 2.2f, B.Row1Z0 + 4f), V(B.RowX, B.GrindY - .2f, B.Row1Z0 + 8f), 55f);
            w = Wait(1.5f); while (w.MoveNext()) yield return null;
            Shot("stones_1");
            Aim(V(B.RowX, B.GrindY + 2.6f, B.Row1Z0 - .6f), V(B.RowX, B.GrindY, B.Row1Z0 + 5f), 60f);
            w = Wait(1f); while (w.MoveNext()) yield return null;
            Shot("stones_2_game");
            // ⑥ the first prism: a wrong frame, then the right one
            var prisms = placed.GetComponentInChildren<PrismFrames>();
            int good = prisms.RightOf(0), wrong = (good + 1) % PrismFrames.PerPrism;
            foreach (int k in new[] { wrong, good })
            {
                prisms.Mouth(k, out Vector3 mouth, out _, out Quaternion turn);
                Vector3 floor = prisms.FrameFloor(k);
                Aim(mouth + V(-3.6f, 2.2f, -3.4f), mouth + V(0f, .2f, 1f), 60f);
                w = Wait(1f); while (w.MoveNext()) yield return null;
                if (k == wrong) Shot("prism_1_rings");
                Put(V(mouth.x, B.PolishY + .1f, mouth.z));
                Aim(floor + V(-3.6f, 1.7f, -5f), floor + V(0f, .5f, 0f), 55f);
                until = Time.timeAsDouble + 5.0;
                if (k == wrong)
                {
                    double inAt = -1;
                    bool shaken = false;
                    while (Time.timeAsDouble < until && !prisms.Tipped(k))
                    {
                        if (inAt < 0 && (Hips - floor).magnitude < 1.5f) inAt = Time.timeAsDouble;
                        if (inAt > 0 && !shaken && Time.timeAsDouble - inAt > .55) { shaken = true; Shot("prism_2_wrong_about_to_tip"); }
                        yield return null;
                    }
                    Check("prism: the wrong frame tips", prisms.Tipped(k), "after " + F(Time.timeAsDouble - inAt) + " s in it");
                    w = Wait(.12f); while (w.MoveNext()) yield return null;
                    Shot("prism_3_tipped");
                    var o = WrongBranch(prisms, k); while (o.MoveNext()) yield return null;
                }
                else
                {
                    while (Time.timeAsDouble < until && !prisms.Lit(0)) yield return null;
                    w = Wait(.15f); while (w.MoveNext()) yield return null;
                    Check("prism: the right one lights", prisms.Lit(0), "lit");
                    Shot("prism_4_right");
                }
            }
        }

        // ------------------------------------------------------------------ the water and the lights (12-22)

        static IEnumerator Looks()
        {
            IEnumerator w;
            Put(V(0f, .1f, 3.5f));
            var water = placed.GetComponentInChildren<RoyalJewelWorkshopWater>();
            var light = placed.GetComponentInChildren<RoyalJewelWorkshopLight>();
            Check("solved water", water != null && water.Basins.Count == 3 && water.HiddenSlots > 0, water == null ? "none" : string.Join("; ", water.Basins.Select(b => b.Describe())) + "; painted slots hidden " + water.HiddenSlots);
            Check("lights drawn", light != null && light.Drawn > 30, light == null ? "none" : light.Drawn + " pieces, " + light.Flares + " flares");
            if (water == null) yield break;
            RoyalJewelWorkshopWater.RunUnseen = true;
            var start = water.Basins.Select(b => b.Measure()).ToArray();
            // ⑤ the troughs
            Aim(V(B.RowX - 4.6f, B.GrindY + 2.2f, B.Row1Z0 + 4f), V(B.RowX, B.GrindY - .2f, B.Row1Z0 + 8f), 55f);
            w = Wait(4f); while (w.MoveNext()) yield return null;
            Shot("water_1_trough");
            Aim(V(B.RowX - 2.9f, B.GrindY + .75f, B.Row1Z0 + 3.6f), V(B.RowX - .3f, B.GrindY - .3f, B.Row1Z0 + 6.4f), 50f);
            w = Wait(.6f); while (w.MoveNext()) yield return null;
            Shot("water_2_stone_close");
            Aim(V(B.RowX - 1.7f, B.GrindY + .5f, B.Row1Z0 + 4.2f), V(B.RowX - .5f, B.GrindY - .1f, B.Row1Z0 + 6f), 40f);
            w = Wait(.4f); while (w.MoveNext()) yield return null;
            Shot("water_9_drops");
            Vector2 with = T.StoneAt(2);
            Aim(V(with.x - 2.4f, B.GrindY + .35f, with.y + 2.9f), V(with.x, B.GrindY - .25f, with.y + .9f), 45f);
            w = Wait(.6f); while (w.MoveNext()) yield return null;
            Shot("water_3_where_it_goes_in");
            Aim(V(B.Row2X1 + .5f, B.GrindY + 2.5f, B.Row2Z - 1f), V(B.Row2X0 + 8f, B.GrindY - .5f, B.Row2Z + .2f), 60f);
            w = Wait(.6f); while (w.MoveNext()) yield return null;
            Shot("water_4_row_2");
            // somebody in the trough
            Vector3 wade = V(B.RowX - 2.6f, B.GrindY - T.TroughD + .3f, B.Row1Z0 + 9f);
            Aim(wade + V(-1.4f, 2.7f, -3.2f), wade + V(.5f, 1f, 1.2f), 55f);
            Put(wade + Vector3.up * 2.4f);
            w = Wait(.62f); while (w.MoveNext()) yield return null;
            Shot("water_5_falling_in");   // (nobody wades since 12-25: the water takes one - RoyalJewelWorkshopFallCheck)
            Put(V(0f, .1f, 3.5f));
            // the vat
            Aim(V(6f, 2.4f, 32.6f), V(2f, -1.6f, 45f), 60f);
            w = Wait(1.5f); while (w.MoveNext()) yield return null;
            Shot("water_7_vat");
            Aim(V(10f, B.SawY + 2.2f, 61.5f), V(-8f, -2f, 82f), 62f);
            w = Wait(.5f); while (w.MoveNext()) yield return null;
            Shot("water_8_vat_from_the_loft");
            for (int i = 0; i < water.Basins.Count; i++)
            {
                var b = water.Basins[i];
                var n = b.Measure();
                bool sane = n.highest > .002f && n.highest < .45f && n.fastest < 3.9f && Mathf.Abs(n.volume - start[i].volume) < b.WetCells * .002f && !float.IsNaN(n.speed);
                Check("water: " + b.Name, sane, "highest wave " + F(n.highest * 100f) + " cm, flow " + F(n.speed * 100f) + " cm/s (fastest " + F(n.fastest * 100f) + "), volume " + (n.volume - start[i].volume).ToString("0.0000") + " m3 off, drops "
                      + n.drops + ", bubbles " + n.bubbles + ", white water " + F(n.foam * 100f) + " %, " + b.Cost().ToString("0.000") + " ms a frame (GPU, waited for)");
            }
            // a minute of each, quickly: does its water stay the same with nothing topping it up, and with it
            foreach (var b in water.Basins)
                foreach (float refill in new[] { 0f, .02f })
                {
                    b.Refill(refill);
                    string line = "";
                    for (int k = 0; k < 5; k++) { line += " " + b.Measure().volume.ToString("0.000"); if (k < 4) for (int i = 0; i < 900; i++) b.Run(1f / 60f, true); }
                    Log("      volume over the still level, m3, each 15 s, topped up at " + F(refill) + "/s, " + b.Name + ":" + line);
                }
            // ② the lights
            Vector3 plate = B.Plate1;
            Aim(plate + V(-3.6f, 2.3f, 2.6f), plate + V(.2f, .9f, 0f), 58f);
            w = Wait(1f); while (w.MoveNext()) yield return null;
            Shot("beam_1_jewel");
            Aim(plate + V(-4.5f, 2.4f, 1.4f), Vector3.Lerp(plate, B.Frame1, .5f) + Vector3.up * 1.2f, 62f);
            w = Wait(.4f); while (w.MoveNext()) yield return null;
            Shot("beam_2_along");
            Aim(B.Mirror1 + V(-5f, -1.5f, -7f), B.Mirror1 + V(.6f, -.2f, 0f), 50f);
            w = Wait(.4f); while (w.MoveNext()) yield return null;
            Shot("beam_3_mirror");
            Aim(B.Land1 + V(-4.5f, 2.6f, 3.5f), B.Land1 + V(0f, 1.2f, -1.2f), 58f);
            w = Wait(.4f); while (w.MoveNext()) yield return null;
            Shot("beam_4_end");
            var prisms = placed.GetComponentInChildren<PrismFrames>();
            prisms.Mouth(1, out Vector3 mouth, out _, out Quaternion _);
            Aim(mouth + V(-3.6f, 2.2f, -3.4f), mouth + V(0f, .2f, 1f), 60f);
            w = Wait(.4f); while (w.MoveNext()) yield return null;
            Shot("beam_5_prism_rings");
            Aim(B.Prism1 + V(-4.2f, 2.3f, -4.4f), B.Prism1 + V(0f, 1f, 1f), 58f);
            w = Wait(.4f); while (w.MoveNext()) yield return null;
            Shot("beam_6_prism");
            Aim(B.Prism2 + V(3f, 3.4f, -7f), B.Prism2 + V(-5f, 1f, 0f), 62f);
            w = Wait(.4f); while (w.MoveNext()) yield return null;
            Shot("beam_7_prism_2");
            // the way it is seen in play: behind a pawn in the ring, then carried
            Aim(plate + V(-5.2f, 2.2f, -.9f), plate + V(.8f, 1.1f, .6f), 60f);
            Put(plate + V(-1.6f, .1f, -1.3f));
            w = Wait(.6f); while (w.MoveNext()) yield return null;
            Shot("beam_8_play");
            Aim(V(-6f, 9f, 28f), V(14f, 6f, 62f), 65f);
            w = Wait(.4f); while (w.MoveNext()) yield return null;
            Shot("look_1_hall");
            Aim(V(6f, 22.5f, 121f), V(14f, 6f, 70f), 65f);
            w = Wait(.4f); while (w.MoveNext()) yield return null;
            Shot("look_2_hall_back");
            // the light in the jewels, what they mirror and let through
            var gems = placed.GetComponentInChildren<RoyalJewelWorkshopGems>();
            Check("light through the jewels", gems != null && gems.Ready && gems.Jewels == 5 && gems.Wells == 2 && gems.Mirrors > 0, gems == null ? "none" : gems.Jewels + " of 5 (3 jewels, 2 prisms), " + gems.Wells + " of 2 in the ceiling, facets up to " + gems.MostPlanes + ", mirror slots " + gems.Mirrors + ", photons a frame " + RoyalJewelWorkshopGems.Photons + ": " + gems.Cost().ToString("0.000") + " ms");
            var back = placed.GetComponentInChildren<RoyalJewelWorkshopDressing>().Covered.Where(r => r != null && r.enabled && r.gameObject.activeInHierarchy && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly).Select(r => r.name).Distinct().ToArray();
            Check("covered grey pieces stay hidden", back.Length == 0, back.Length == 0 ? "none drawn" : string.Join(", ", back));
            float known = Shader.GetGlobalFloat("_JWLineCount");
            Check("lights the mirrors and the water know", known >= 13f, known + " (5 from the jewels, 8 at the prisms)");
            Put(V(0f, .1f, 3.5f));
            foreach (var (name, eyeAt, to, view) in new[]
            {
                ("gem_1_amethyst", B.Plate1 + V(-2.9f, 1.75f, -.9f), B.Plate1 + V(-1.25f, 1.05f, -1f), 34f),
                ("gem_2_amethyst_floor", B.Plate1 + V(-3.6f, 2.9f, 1.9f), B.Plate1 + V(-1f, .35f, -.7f), 55f),
                ("gem_3_emerald", B.Plate2 + V(1.9f, 1.7f, -3.2f), B.Plate2 + V(.35f, 1.05f, -1.5f), 40f),
                ("gem_4_rose", B.Plate3 + V(-2.8f, 1.9f, -2.8f), B.Plate3 + V(-.6f, .95f, -1.45f), 45f),
                ("gem_5_prism", B.Prism1 + V(-1.7f, 1.5f, -1.9f), B.Prism1 + V(0f, 1.15f, 0f), 45f),
                ("gem_6_prism_floor", B.Prism1 + V(-3.2f, 3.3f, -3.4f), B.Prism1 + V(0f, .3f, .2f), 58f),
                ("gem_7_mirror", B.Mirror1 + V(1.9f, .4f, -4.2f), B.Mirror1, 45f),
            })
            {
                Aim(eyeAt, to, view);
                w = Wait(.7f); while (w.MoveNext()) yield return null;
                Shot(name);
            }
            // what they cost to draw, 1920 x 1080
            foreach (var (name, eyeAt, to) in new[] { ("a prism, close", B.Prism1 + V(-1.7f, 1.5f, -1.9f), B.Prism1 + V(0f, 1.15f, 0f)), ("the troughs", V(B.RowX - 4.6f, B.GrindY + 2.2f, B.Row1Z0 + 4f), V(B.RowX, B.GrindY - .2f, B.Row1Z0 + 8f)), ("the hall", V(-6f, 9f, 28f), V(14f, 6f, 62f)) })
            {
                Aim(eyeAt, to, 60f);
                yield return null;
                var lights = placed.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && r.sharedMaterial != null && (r.sharedMaterial.shader.name == "ChessFight/Jewel Beam" || r.sharedMaterial.shader.name == "ChessFight/Jewel Cast" || r.sharedMaterial.shader.name == "ChessFight/Jewel Gem")).ToArray();
                var waters = placed.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && (r.name == "JW water sheet" || r.name == "JW thrown water")).ToArray();
                float[] all = { 1e9f, 1e9f, 1e9f };
                for (int round = 0; round < 3; round++)
                {
                    all[0] = Mathf.Min(all[0], DrawMs());
                    foreach (var r in lights) r.enabled = false;
                    all[1] = Mathf.Min(all[1], DrawMs());
                    foreach (var r in waters) r.enabled = false;
                    all[2] = Mathf.Min(all[2], DrawMs());
                    foreach (var r in lights.Concat(waters)) r.enabled = true;
                }
                Log("      drawing " + name + " at 1920x1080: " + F(all[0]) + " ms; the lights and jewels " + F(all[0] - all[1]) + ", the water " + F(all[1] - all[2]));
            }
            RoyalJewelWorkshopWater.RunUnseen = false;
        }

        // A frame's drawing, the GPU waited for (ms, of 30).
        static float DrawMs()
        {
            var texture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            texture.Create();
            var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var before = RenderTexture.active;
            cam.aspect = 16f / 9f;
            void Go(int n)
            {
                for (int i = 0; i < n; i++)
                {
                    var request = new RenderPipeline.StandardRequest { destination = texture };
                    RenderPipeline.SubmitRenderRequest(cam, request);
                }
                RenderTexture.active = texture;
                one.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);
            }
            Go(3);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Go(30);
            float ms = (float)clock.Elapsed.TotalMilliseconds / 30f;
            RenderTexture.active = before;
            Object.DestroyImmediate(one);
            texture.Release();
            Object.DestroyImmediate(texture);
            return ms;
        }

        static void Aim(Vector3 eye, Vector3 target, float fieldOfView = 55f)
        {
            cam.transform.position = frame.TransformPoint(eye);
            cam.transform.rotation = Quaternion.LookRotation(frame.TransformPoint(target) - frame.TransformPoint(eye), Vector3.up);
            cam.fieldOfView = fieldOfView;
        }

        // What the camera sees now.
        static void Shot(string name)
        {
            const int width = 1280, height = 720;
            var kept = cam.targetTexture;
            cam.aspect = (float)width / height;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            texture.Create();
            var request = new RenderPipeline.StandardRequest { destination = texture };
            if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
            else { cam.targetTexture = texture; cam.Render(); }
            RenderTexture.active = texture;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            picture.Apply();
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), picture.EncodeToJPG(92));
            RenderTexture.active = before;
            cam.targetTexture = kept;
            Object.DestroyImmediate(picture);
            texture.Release();
            Object.DestroyImmediate(texture);
        }
    }
}
