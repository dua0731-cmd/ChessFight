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
    // Run on the bench's component (BotHostBench.Boot: a player built before this file knows no new boot method of a
    // swapped bot DLL).
    public sealed class RouteAnnotator
    {
        readonly string from, to;

        RouteAnnotator(string from, string to)
        {
            this.from = from;
            this.to = to;
        }

        public static RouteAnnotator Asked()
        {
            var a = BotPlayConfig.Args;
            int i = Array.IndexOf(a, "-botRouteAnnotate");
            return i < 0 || i + 2 >= a.Length ? null : new RouteAnnotator(a[i + 1], a[i + 2]);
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

        public IEnumerator Run()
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
            // (the other courses' schedules run on from this match's start: at a Steam match's clock that is a billion rolls to
            // draw for the stair hall, and all of the machine's memory)
            foreach (var s in round.Sections) if (s != null && !visits.Exists(v => v.Section == s.Id)) s.gameObject.SetActive(false);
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

        // How far the record's clock and its places are apart. A guest's file has the platforms at the match's clock and the
        // pawns as its own screen showed them, a snapshot or two old: the time at which most steps off the still floor stand
        // on something is the right one.
        static double Offset(BotEyes eyes, List<BotEyes.Mover> near, Visit v, Transform root, float stand, int section, out string how)
        {
            const int Steps = 24;   // each side, 0.05 s apart
            var ok = new int[2 * Steps + 1];
            int asked = 0;
            eyes.Widen(section, v.Start + v.T[0] / 1000.0 - 1.5, v.Start + v.T[v.N - 1] / 1000.0 + 1.5);
            for (int i = 0; i < v.N; i += 2)
            {
                if ((v.Fl[i] & 1) == 0 || (v.Fl[i] & 2) != 0 || v.St[i] != 0) continue;
                var feet = root.TransformPoint(new Vector3(v.X[i], v.Y[i], v.Z[i]) * .01f) - Vector3.up * stand;
                near.Clear();
                if (eyes.Under(near, feet, 0.0, .3f, out _, out _) != BotEyes.Ground.None) continue;
                eyes.Near(feet, 1f, near);
                if (near.Count == 0) continue;
                asked++;
                for (int k = -Steps; k <= Steps; k++)
                    if (eyes.Under(near, feet, v.Start + k * .05 + v.T[i] / 1000.0, .3f, out _, out _) == BotEyes.Ground.Mover) ok[k + Steps]++;
            }
            int best = Steps;
            for (int k = 0; k < ok.Length; k++)
                if (ok[k] > ok[best] || ok[k] == ok[best] && Mathf.Abs(k - Steps) < Mathf.Abs(best - Steps)) best = k;
            // (a handful more is chance)
            if (ok[best] < ok[Steps] + 5) best = Steps;
            how = $"{((best - Steps) * 50).ToString(CultureInfo.InvariantCulture)} {ok[Steps]} {ok[best]} {asked}";
            return (best - Steps) * .05;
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
            int index = 0;
            for (int i = 0; i < round.Sections.Count; i++) if (round.Sections[i] == section) index = i;
            // (floors that come and go are all there while it looks, and whoever stands on one stands nowhere for long: the
            // gallery's louvers and the board walk were "something unknown" wherever they lay another way just then, 12-24)
            var blinks = new HashSet<Collider>(WayBlink.Floors());
            foreach (var c in blinks) c.enabled = true;
            Physics.SyncTransforms();
            // (the gallery's seesaw stood as whoever was on it made it stand: their height on it says how; the stables' knights went
            // when somebody got on)
            void Tell(double shift)
            {
                var stood = new List<KeyValuePair<double, Vector3>>();
                for (int i = 0; i < v.N; i++)
                    if ((v.Fl[i] & 1) != 0 && (v.Fl[i] & 2) == 0 && v.St[i] == 0)
                        stood.Add(new KeyValuePair<double, Vector3>(v.Start + shift + v.T[i] / 1000.0, root.TransformPoint(new Vector3(v.X[i], v.Y[i], v.Z[i]) * .01f) - Vector3.up * stand));
                eyes.TellPlanks(index, stood);
                eyes.TellKnights(index, stood);
            }
            Tell(0.0);
            double off = Offset(eyes, near, v, root, stand, index, out string how);
            if (off != 0.0) Tell(off);
            for (int i = 0; i < v.N; i++)
            {
                var hips = root.TransformPoint(new Vector3(v.X[i], v.Y[i], v.Z[i]) * .01f);
                var feet = hips - Vector3.up * stand;
                double t = v.Start + off + v.T[i] / 1000.0;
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
                bool goes = blinks.Count > 0 && sup == -1 && eyes.SolidFloor(feet.x, feet.z, feet.y + .3f, feet.y - .3f, out _, out _, out var by) && blinks.Contains(by);
                rows.Append(' ').Append(goes ? 0 : i % 5 == 0 && sup == -1 ? Mathf.RoundToInt(eyes.ClearFor(near, feet, t, 30f, .35f) * 10f) : -1).Append('\n');
            }
            o.Write("V " + v.Index.ToString(inv) + " " + v.N.ToString(inv) + " " + ids.Count.ToString(inv) + " " + how + "\n");
            var names = new BotEyes.Mover[ids.Count];
            foreach (var kv in ids) names[kv.Value] = kv.Key;
            for (int k = 0; k < names.Length; k++)
                o.Write("M " + k.ToString(inv) + " " + names[k].Type + " " + (names[k].Exact ? "exact" : "watched") + " " + names[k].MaxSpeed.ToString("0.##", inv) + " " + eyes.PathOf(names[k]) + "\n");
            o.Write(rows.ToString());
        }
    }
}
