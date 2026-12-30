using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalAlchemyLabBuilder;
using T = ChessFight.PawnRush.RoyalAlchemyLabTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1122 (2026-12-30): the cooling worm with the real pawn, now that its slug strikes with the shape that is drawn. A leap at the worm every
    // 0.1 s of the pump's cycle, climbing plainly and with the leap up the wall (Space) as well: from which moments does one get over? And
    // whom does it strike at the foot: one who leans on the coil, those who stand by it, and with which part of them.
    //   ./Tools/Run-PlayCheck.ps1 -Method ChessFight.PawnRush.Editor.RoyalAlchemyLabWormCheck.RunBatch -Report RoyalAlchemyLabWorm/worm.txt
    [InitializeOnLoad]
    public static class RoyalAlchemyLabWormCheck
    {
        const string ActiveKey = "ChessFight.R1122.Worm.Play", ExitKey = "ChessFight.R1122.Worm.Exit", BadKey = "ChessFight.R1122.Worm.Bad";
        const string Folder = "Logs/RoyalAlchemyLabWorm", Report = "worm.txt", PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const int Labs = 5, Lanes = 2;
        const double Longest = 9.0, Limit = 240.0;

        sealed class Try
        {
            public double phase, from = -1.0, over = -1.0, struck = -1.0;
            public int way;                       // 0 climbs, 1 leaps up it too, 2 leans on its foot, 3 stands `off` m from it
            public int lab, lane;
            public GameObject go;
            public ICharacterDriver driver;
            public IMiniGamePawn pawn;
            public float high, off = 1.3f, near = 99f;
            public string part = "";
            public double leap, leapt = -1.0;
            public bool done;
        }

        static readonly List<Try> tries = new List<Try>();
        static readonly List<Transform> labs = new List<Transform>();
        static double began, roundFrom;
        static int round, frames, bad;

        static RoyalAlchemyLabWormCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Finish;
        }

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static void Log(string value) { Directory.CreateDirectory(Folder); File.AppendAllText(Path.Combine(Folder, Report), value + "\n"); }
        static void Check(string name, bool ok, string detail) { Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail); if (!ok) bad++; }

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1122 the cooling worm with the real pawn (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ")\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(ActiveKey, true); SessionState.SetBool(ExitKey, false); SessionState.SetInt(BadKey, 1);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                tries.Clear(); labs.Clear(); round = -1; frames = 0; bad = 0;
                began = EditorApplication.timeSinceStartup;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
        }

        static Vector3 Out => new Vector3(Mathf.Cos(B.WormDeg * Mathf.Deg2Rad), 0f, Mathf.Sin(B.WormDeg * Mathf.Deg2Rad));
        static Vector3 Foot => B.Polar(B.EastT, B.TowerR + B.WormDepth, B.WormDeg, B.L2);

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (labs.Count == 0)
                {
                    RoyalAlchemyLabDressing.Enabled = false;
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalAlchemyLabValidation.SectionPrefab);
                    for (int i = 0; i < Labs; i++)
                        labs.Add(Object.Instantiate(prefab, new Vector3(i * 160f, 0f, 0f), Quaternion.identity).transform.Find(RoyalAlchemyLabSection.ContentName + "/" + B.FrameName));
                    int n = 0;
                    foreach (int way in new[] { 0, 1 })
                        for (double p = 0.0; p < T.PumpCycle - .01; p += .1) { tries.Add(new Try { phase = p, way = way, lab = n / Lanes % Labs, lane = n % Lanes }); n++; }
                    foreach (int way in new[] { 2, 3 }) for (int i = 0; i < (way == 2 ? 2 : 8); i++) { tries.Add(new Try { way = way, off = way == 2 ? .6f : .45f + .05f * i, lab = n / Lanes % Labs, lane = n % Lanes }); n++; }
                    return;
                }
                if (++frames < 30) return;
                double now = ObstacleClock.Now;
                int per = Labs * Lanes;
                var these = tries.Skip(Mathf.Max(round, 0) * per).Take(per).ToArray();
                if (round < 0 || these.All(t => t.done))
                {
                    round++;
                    these = tries.Skip(round * per).Take(per).ToArray();
                    if (these.Length == 0) { Judge(); Stop(); return; }
                    roundFrom = Math.Ceiling((now + 1.2) / T.PumpCycle) * T.PumpCycle;
                    foreach (var t in these) Begin(t);
                }
                foreach (var t in these) if (!t.done) Drive(t, now);
            }
            catch (Exception e) { Check("E1 run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); Stop(); }
        }

        static void Begin(Try t)
        {
            var lab = labs[t.lab];
            Vector3 along = new Vector3(-Out.z, 0f, Out.x), at = Foot + Out * t.off + along * ((t.lane - .5f) * 1.4f) + Vector3.up * .05f;
            t.go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), lab.TransformPoint(at), Quaternion.LookRotation(lab.TransformDirection(-Out)));
            t.driver = t.go.GetComponentInChildren<ICharacterDriver>();
            t.pawn = t.go.GetComponentInChildren<IMiniGamePawn>();
            foreach (var m in t.go.GetComponentsInChildren<MonoBehaviour>())
                if (m.GetType().Name == "RagdollPawn")
                {
                    var physics = m.GetType().GetProperty("PawnRushPhysics");
                    physics.SetValue(m, Activator.CreateInstance(physics.PropertyType));
                }
            t.driver.SetCommand(default);
        }

        static void Drive(Try t, double now)
        {
            var lab = labs[t.lab];
            double since = now - roundFrom - t.phase;
            Vector3 into = lab.TransformDirection(-Out), feet = lab.InverseTransformPoint(((ILaunchable)t.driver).LaunchFrom);
            float up = feet.y - B.L2;
            float slug = T.Slug(now);
            if (t.struck < 0.0 && t.part == "" && !float.IsNaN(slug))
            {
                lab.GetComponentInChildren<CoolingWorm>().Ends(slug, out Vector3 a, out Vector3 b);
                foreach (var c in Physics.OverlapCapsule(lab.TransformPoint(a), lab.TransformPoint(b), CoolingWorm.SlugR, ~0, QueryTriggerInteraction.Ignore))
                    if (c.transform.IsChildOf(t.go.transform)) { t.part += (t.part == "" ? "" : " ") + c.name; t.near = Mathf.Min(t.near, Vector3.Dot(lab.InverseTransformPoint(c.bounds.center) - Foot, Out)); }
            }
            if (t.struck < 0.0 && t.pawn.Down) t.struck = now;
            if (t.way >= 2)
            {
                t.driver.SetCommand(t.way == 2 && since > -1.0 ? new CharacterCommand { Move = into } : default);
                if (since > 6.5) End(t);
                return;
            }
            if (since < 0.0) { t.driver.SetCommand(default); return; }
            if (t.from < 0.0) { t.from = now; t.leap = now + .8; }
            t.high = Mathf.Max(t.high, up);
            // (runs in, and leaps when the coil is within reach)
            float before = Vector3.Dot(feet - Foot, Out);
            bool jump = t.leapt < 0.0 && before < .75f;
            if (jump) { t.leapt = now; t.leap = now + .8; }
            if (t.way == 1 && up > .5f && now >= t.leap && B.L3 - feet.y > 1.4f) { jump = true; t.leap = now + .85; }
            t.driver.SetCommand(new CharacterCommand { Move = into, Grab = t.leapt >= 0.0 && now > t.leapt + .08, Jump = jump, Sprint = t.leapt < 0.0 });
            if (up > B.L3 - B.L2 - .3f && t.struck < 0.0) { t.over = now; End(t); }
            else if (t.struck >= 0.0 || since > Longest) End(t);
        }

        static void End(Try t) { t.done = true; Object.Destroy(t.go); }

        static void Judge()
        {
            foreach (int way in new[] { 0, 1 })
            {
                var all = tries.Where(t => t.way == way).ToArray();
                Log("");
                Log(way == 0 ? "== Climbing plainly" : "== With the leap up the wall as well");
                foreach (var t in all)
                    Log("      sets off at " + F(t.phase) + " s of the pump's " + F(T.PumpCycle) + ": " + (t.over >= 0.0 ? "over after " + F(t.over - t.from) + " s" : t.struck >= 0.0 ? "struck after " + F(t.struck - t.from) + " s, its feet at most " + F(t.high) + " m up (" + t.part + ")" : "neither, " + F(t.high) + " m up"));
                double window = all.Count(t => t.over >= 0.0) * .1;
                Check(way == 0 ? "W1 plainly" : "W2 with leaps", window >= .5, F(window) + " s of every " + F(T.PumpCycle) + " s get over");
                Check((way == 0 ? "W3" : "W4") + " the slug strikes those it touches", all.Any(t => t.struck >= 0.0 && t.high > .8f), all.Count(t => t.struck >= 0.0) + " of " + all.Length + " struck, " + all.Count(t => t.struck >= 0.0 && t.high > .8f) + " of them hanging on it");
            }
            var leans = tries.Where(t => t.way == 2).ToArray();
            var stands = tries.Where(t => t.way == 3).ToArray();
            Check("W5 whoever leans on the coil's foot is struck", leans.All(t => t.struck >= 0.0), leans.Count(t => t.struck >= 0.0) + " of " + leans.Length);
            foreach (var t in stands) Log("      stands " + F(t.off) + " m off: " + (t.struck < 0.0 ? "not struck" : "struck (" + t.part + ", from " + F(t.near) + " m off)"));
            Check("W6 whoever stands 0.7 m off it is not", stands.Where(t => t.off > .69f).All(t => t.struck < 0.0), stands.Count(t => t.struck >= 0.0) + " of " + stands.Length + " struck");
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            RoyalAlchemyLabDressing.Enabled = true;
            SessionState.SetInt(BadKey, bad); SessionState.SetBool(ActiveKey, false); SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(ExitKey, false);
            int n = SessionState.GetInt(BadKey, 1);
            Log(n == 0 ? "all passed" : n + " failed");
            if (Application.isBatchMode) EditorApplication.Exit(n == 0 ? 0 : 1);
        }
    }
}
