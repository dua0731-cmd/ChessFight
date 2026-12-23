using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // R1152, a tool's half (-botRouteAnnotate <visits> <marks>, with -botPilot <course key>; Tools/BotRoutes): people's ways
    // through a course as they were recorded (build_routes.py prep), and for every place on them what the course was doing
    // there and then - what they stood on and where on it, whether a moving part met them, how long the spot stayed clear.
    // The moving parts are functions of the match's seed and its clock, so the course is set to the recorded match's and asked.
    // Nothing a match does; the game quits when it is through.
    public sealed class RouteAnnotator : MonoBehaviour
    {
        string from, to;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var a = BotPlayConfig.Args;
            int i = Array.IndexOf(a, "-botRouteAnnotate");
            if (i < 0 || i + 2 >= a.Length || !BotPlayConfig.Current.Active) return;
            var go = new GameObject("BotPlay Route Annotator");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<RouteAnnotator>();
            r.from = a[i + 1];
            r.to = a[i + 2];
        }

        sealed class Visit
        {
            public int Index, Seed, Slot, Size, N;
            public string Section;
            public double Start;
            public int[] T, X, Y, Z, Fl, St;
        }

        static List<Visit> Read(string file)
        {
            var inv = CultureInfo.InvariantCulture;
            var all = new List<Visit>();
            Visit v = null;
            int at = 0;
            foreach (var line in File.ReadLines(file))
            {
                var c = line.Split(' ');
                if (c[0] == "V")
                {
                    int n = int.Parse(c[7], inv);
                    v = new Visit
                    {
                        Index = int.Parse(c[1], inv), Section = c[2], Seed = int.Parse(c[3], inv), Slot = int.Parse(c[4], inv), Size = int.Parse(c[5], inv),
                        Start = double.Parse(c[6], inv), N = n, T = new int[n], X = new int[n], Y = new int[n], Z = new int[n], Fl = new int[n], St = new int[n],
                    };
                    all.Add(v);
                    at = 0;
                    continue;
                }
                if (v == null || c.Length < 6 || at >= v.N) continue;
                v.T[at] = int.Parse(c[0], inv);
                v.X[at] = int.Parse(c[1], inv);
                v.Y[at] = int.Parse(c[2], inv);
                v.Z[at] = int.Parse(c[3], inv);
                v.Fl[at] = int.Parse(c[4], inv);
                v.St[at] = int.Parse(c[5], inv);
                at++;
            }
            return all;
        }

        IEnumerator Start()
        {
            PawnRushBotRunner runner = null;
            while (runner == null || !runner.BenchReady)
            {
                yield return null;
                if (runner == null) runner = PawnRushBotRunner.BenchOffline();
            }
            yield return null;
            var round = PawnRushRound.Current;
            float stand = runner.BenchStand;
            runner.enabled = false;
            var visits = Read(from);
            Debug.Log($"[BotPlay] route annotator: {visits.Count} visits, the pawn stands {stand:0.###} m high");
            using (var o = new StreamWriter(to, false, new UTF8Encoding(false)))
            {
                o.WriteLine("H " + stand.ToString("0.####", CultureInfo.InvariantCulture));
                foreach (var v in visits)
                {
                    PawnRushSection section = null;
                    foreach (var s in round.Sections) if (s != null && s.Id == v.Section) section = s;
                    if (section == null) { Debug.LogWarning("[BotPlay] route annotator: no " + v.Section + " in this round"); continue; }
                    ObstacleClock.SceneOffset = v.Start + v.T[0] / 1000.0 - Time.timeAsDouble;
                    section.Configure(v.Slot, ChessFight.Network.PawnRushSections.SectionSeed(v.Seed, v.Slot), v.Size, v.Start);
                    // (what the seed rebuilds is there two frames on)
                    for (int i = 0; i < 4; i++) yield return null;
                    Physics.SyncTransforms();
                    try { Mark(o, v, section, round, stand); }
                    catch (Exception e) { Debug.LogError("[BotPlay] route annotator: visit " + v.Index + ": " + e); }
                    o.Flush();
                }
                o.WriteLine("END");
            }
            Debug.Log("[BotPlay] route annotator: done");
            Application.Quit(0);
        }

        static void Mark(StreamWriter o, Visit v, PawnRushSection section, PawnRushRound round, float stand)
        {
            var inv = CultureInfo.InvariantCulture;
            var eyes = new BotEyes(new BotWorld(), round);
            var near = new List<BotEyes.Mover>();
            var ids = new Dictionary<BotEyes.Mover, int>();
            var rows = new StringBuilder(v.N * 32);
            var root = section.transform;
            int Id(BotEyes.Mover m)
            {
                if (ids.TryGetValue(m, out int k)) return k;
                k = ids.Count;
                ids[m] = k;
                return k;
            }
            for (int i = 0; i < v.N; i++)
            {
                var hips = root.TransformPoint(new Vector3(v.X[i], v.Y[i], v.Z[i]) * .01f);
                var feet = hips - Vector3.up * stand;
                double t = v.Start + v.T[i] / 1000.0;
                if (i % 5 == 0) eyes.Near(feet, 6f, near);
                bool ground = (v.Fl[i] & 1) != 0, dive = (v.Fl[i] & 2) != 0 || v.St[i] != 0;
                BotEyes.Mover on = null;
                int sup = -2;
                if (ground || dive)
                {
                    var g = eyes.Under(near, feet, t, ground && !dive ? .3f : .45f, out on, out _);
                    sup = g == BotEyes.Ground.Still ? -1 : g == BotEyes.Ground.Mover ? Id(on) : ground ? -3 : -2;
                }
                var hit = eyes.Meets(near, feet, t, BotEyes.RouteRadius, dive ? BotEyes.DiveHeight : BotEyes.BodyHeight, on);
                rows.Append(sup);
                if (on != null)
                {
                    var p = eyes.PoseAt(on, t, out _);
                    var l = Quaternion.Inverse(p.rotation) * (hips - p.position);
                    rows.Append(' ').Append(Mathf.RoundToInt(l.x * 100f)).Append(' ').Append(Mathf.RoundToInt(l.y * 100f)).Append(' ').Append(Mathf.RoundToInt(l.z * 100f));
                }
                else rows.Append(" 0 0 0");
                rows.Append(' ').Append(hit != null ? Id(hit) : -1);
                // (how long one could stand here: every fifth, on still ground only)
                rows.Append(' ').Append(i % 5 == 0 && sup == -1 ? Mathf.RoundToInt(eyes.ClearFor(near, feet, t, 30f, .35f) * 10f) : -1).Append('\n');
            }
            o.Write("V " + v.Index.ToString(inv) + " " + v.N.ToString(inv) + " " + ids.Count.ToString(inv) + "\n");
            var names = new BotEyes.Mover[ids.Count];
            foreach (var kv in ids) names[kv.Value] = kv.Key;
            for (int k = 0; k < names.Length; k++)
                o.Write("M " + k.ToString(inv) + " " + names[k].Type + " " + (names[k].Exact ? "exact" : "watched") + " " + names[k].MaxSpeed.ToString("0.##", inv) + " " + eyes.PathOf(names[k]) + "\n");
            o.Write(rows.ToString());
        }
    }
}
