using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // 12-26 (the user: "소리 사운드까지 다 체크한다"): what is heard at the host's and at the client's, held against each other at the
    // same obstacle time. Three ears:
    //   told      a one-off the map's own code tells as it plays it (Gameplay.SoundTap.Say beside its PlayOneShot): clip, place
    //   seen      a voice under the section that starts without being told (its AudioSource begins to play): its object's name
    //   loops     every looping source under the section: how loud it is, frame by frame
    // A knock-back's sound (CourseHitSound) goes to the clients in the host's effect stream, which is not played here: what the
    // host raised is raised again on the client at its time, so what is missing then is a sound the host kept to itself, and
    // what is there twice one that the client raised as well. The listener goes round the plan's `ear` by the obstacle time, the
    // same on both. Not heard here: how it sounds, Steam's own delay.
    public static partial class SectionOnlineCheck
    {
        sealed class Noise
        {
            public double clock; public string name; public Vector3 at; public float volume; public bool told, taken;
        }

        sealed class Hearing
        {
            public readonly List<Noise> noises = new List<Noise>();
            public readonly List<(double clock, int kind, Vector3 at, float strength)> hits = new List<(double, int, Vector3, float)>();
            public readonly Dictionary<string, List<(double clock, float volume)>> loops = new Dictionary<string, List<(double, float)>>();
            public readonly HashSet<string> outside = new HashSet<string>();
            public int raisedAgain;                                   // hits this side raised by itself while it was a client
        }

        const double EarStay = 5.0;                                    // (s: how long the listener stays at one place)
        static Hearing hearing;
        static bool replaying, tapped;
        static double earBase;
        static Transform earAt;
        static Func<double, Vector3> earWay;
        static readonly Dictionary<AudioSource, (bool on, Vector3 at, string key)> voices = new Dictionary<AudioSource, (bool, Vector3, string)>();
        static readonly List<AudioSource> loopSources = new List<AudioSource>();
        static readonly List<Vector3> toldNow = new List<Vector3>();
        static int listed;

        static void EarOn(Camera cam)
        {
            foreach (var l in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(l);
            cam.gameObject.AddComponent<AudioListener>();
            earAt = cam.transform;
        }

        static void Listen(Hearing into, Plan plan)
        {
            hearing = into;
            voices.Clear(); loopSources.Clear(); toldNow.Clear();
            listed = 0;
            var spots = plan.runners.Select(r => r.from).ToArray();
            earWay = plan.ear ?? (s => spots.Length == 0 ? Vector3.zero : spots[(int)(Math.Max(0.0, s) / EarStay) % spots.Length] + Vector3.up * 2f);
            if (tapped) return;
            tapped = true;
            SoundTap.Heard += OnTold;
            CourseHitSound.Heard += OnHit;
        }

        static void StopListening()
        {
            hearing = null;
            SoundTap.Heard -= OnTold;
            CourseHitSound.Heard -= OnHit;
            tapped = false;
        }

        static void OnTold(string clip, Vector3 at, float volume)
        {
            if (hearing == null) return;
            toldNow.Add(at);
            if (volume <= .005f) return;
            hearing.noises.Add(new Noise { clock = ObstacleClock.Now, name = clip, at = at, volume = volume, told = true });
        }

        static void OnHit(int kind, Vector3 at, float strength)
        {
            if (hearing == null || replaying) return;
            if (ObstacleClock.Authority) hearing.hits.Add((ObstacleClock.Now, kind, at, strength));
            else { hearing.raisedAgain++; Log("      the client raised a hit sound by itself: kind " + kind + " at " + F(at)); }
        }

        // Before a frame: the listener where it is at this obstacle time.
        static void EarTo(double clock)
        {
            if (earAt != null && frame != null) earAt.position = frame.TransformPoint(earWay(clock - earBase));
        }

        // After a frame: the voices that began in it, the loops as they are.
        static void Hark(double clock)
        {
            if (hearing == null) return;
            if (listed++ % 20 == 0) List();
            foreach (var a in voices.Keys.ToArray())
            {
                if (a == null) { voices.Remove(a); continue; }
                var (on, was, key) = voices[a];
                bool now = a.isPlaying;
                if (now && !on && !a.loop && a.volume > .005f && !toldNow.Any(p => (p - a.transform.position).sqrMagnitude < .04f))
                    hearing.noises.Add(new Noise { clock = clock, name = "[" + key + "]" + (a.clip != null ? " " + a.clip.name : ""), at = a.transform.position, volume = a.volume });
                voices[a] = (now, a.transform.position, key);
            }
            foreach (var a in loopSources)
            {
                if (a == null) continue;
                string key = voices.TryGetValue(a, out var v) ? v.key : a.name;
                key += a.clip != null ? " " + a.clip.name : "";
                if (!hearing.loops.TryGetValue(key, out var way)) hearing.loops[key] = way = new List<(double, float)>();
                way.Add((clock, a.isPlaying && a.isActiveAndEnabled ? a.volume : 0f));
            }
            toldNow.Clear();
        }

        // The sources there are now (some are made when their device first sounds): named by where they hang, the same on both sides.
        static void List()
        {
            var seen = new Dictionary<string, int>();
            foreach (var a in placed.GetComponentsInChildren<AudioSource>(true))
            {
                string key = Way(a.transform);
                seen.TryGetValue(key, out int n);
                seen[key] = n + 1;
                if (n > 0) key += " #" + n;
                if (!voices.ContainsKey(a)) voices[a] = (a.isPlaying, a.transform.position, key);
                if (a.loop && !loopSources.Contains(a)) loopSources.Add(a);
            }
            foreach (var a in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (!a.transform.IsChildOf(placed.transform) && a.isPlaying && !runners.Any(r => r.go != null && a.transform.IsChildOf(r.go.transform)))
                    hearing.outside.Add(a.transform.root.name + "/" + a.name + (a.clip != null ? " " + a.clip.name : ""));
        }

        static string Way(Transform t)
        {
            var names = new List<string>();
            for (int i = 0; t != null && t != placed.transform && i < 3; i++, t = t.parent) names.Add(t.name.Replace("(Clone)", ""));
            names.Reverse();
            return string.Join("/", names);
        }

        // "KsHoof_03" and "KsHoof_1" are two takes of one sound: which of them a PC picks is its own.
        static string TakeOff(string name) => name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').TrimEnd('_', '-', ' ');

        static bool EarJust(double clock)
        {
            double s = (clock - earBase) % EarStay;
            return s < .3 || s > EarStay - .3;
        }

        static void CompareSounds(Plan plan, Hearing host, Hearing client, double first, double last)
        {
            Func<string, string> named = n => { n = plan.soundName != null ? plan.soundName(n) : n; return n == null ? null : TakeOff(n); };
            double late = plan.soundLate, from = first + 1.0, to = last - 1.0;
            bool Own(string n) => plan.soundOwn != null && plan.soundOwn(n);
            var a = host.noises.Where(n => named(n.name) != null).ToList(); var b = client.noises.Where(n => named(n.name) != null).ToList();
            if (a.Count + b.Count == 0) Log("      SOUNDS: no one-off was heard on either side (no SoundTap.Say in this map's code, or nothing sounded)");
            foreach (var name in a.Concat(b).Select(n => named(n.name)).Distinct().OrderBy(n => n))
            {
                var hosts = a.Where(n => named(n.name) == name).OrderBy(n => n.clock).ToList(); var clients = b.Where(n => named(n.name) == name).OrderBy(n => n.clock).ToList();
                double worst = 0.0; float apart = 0f; var missing = new List<string>(); var extra = new List<string>(); int met = 0, counted = 0;
                foreach (var h in hosts)
                {
                    var c = clients.Where(n => !n.taken && Math.Abs(n.clock - h.clock) <= late && Vector3.Distance(n.at, h.at) <= plan.soundApart).OrderBy(n => Math.Abs(n.clock - h.clock) + .2 * Vector3.Distance(n.at, h.at)).FirstOrDefault();
                    if (c != null) { c.taken = h.taken = true; met++; worst = Math.Max(worst, Math.Abs(c.clock - h.clock)); apart = Mathf.Max(apart, Vector3.Distance(c.at, h.at)); }
                    if (h.clock < from || h.clock > to || !h.taken && EarJust(h.clock)) continue;
                    counted++;
                    if (!h.taken) missing.Add(F(h.clock - first) + " s " + F(frame.InverseTransformPoint(h.at)));
                }
                foreach (var c in clients) if (!c.taken && c.clock >= from && c.clock <= to && !EarJust(c.clock)) extra.Add(F(c.clock - first) + " s " + F(frame.InverseTransformPoint(c.at)));
                string said = "host " + hosts.Count + ", client " + clients.Count + ", met " + met + ", at most " + F(worst) + " s and " + F(apart) + " m apart"
                    + (missing.Count > 0 ? "; MISSING on the client " + missing.Count + ": " + string.Join("; ", missing.Take(5)) : "") + (extra.Count > 0 ? "; ONLY on the client " + extra.Count + ": " + string.Join("; ", extra.Take(5)) : "");
                if (Own(name)) Log("      sound " + name + " (each PC's own): " + said);
                else Check("sound: " + name, missing.Count == 0 && extra.Count == 0, said);
            }
            var bad = new List<string>(); int same = 0;
            foreach (var key in host.loops.Keys.Union(client.loops.Keys).OrderBy(k => k))
            {
                host.loops.TryGetValue(key, out var h); client.loops.TryGetValue(key, out var c);
                if (named(key) == null || Own(key)) continue;
                if (h == null || c == null)
                {
                    if ((h ?? c).Any(p => p.volume > .02f)) bad.Add(key + ": only on the " + (h != null ? "host" : "client"));
                    continue;
                }
                double began = double.NaN, longest = 0.0, at = 0.0; float most = 0f; int i = 0;
                foreach (var (clock, volume) in c)
                {
                    if (clock < from + .5 || clock > to) continue;
                    while (i < h.Count - 1 && h[i + 1].clock <= clock) i++;
                    float off = Mathf.Abs(volume - h[i].volume);
                    if (i < h.Count - 1) off = Mathf.Min(off, Mathf.Abs(volume - h[i + 1].volume));
                    if (off > most) most = off;
                    bool wide = off > .12f;
                    if (wide && double.IsNaN(began)) began = clock;
                    if ((!wide || clock >= to - .05) && !double.IsNaN(began)) { if (clock - began > longest) { longest = clock - began; at = began - first; } began = double.NaN; }
                }
                if (longest > .3) bad.Add(key + ": " + F(longest) + " s apart at " + F(at) + " s, by up to " + F(most)); else same++;
            }
            Check("the loops are as loud", bad.Count == 0, same + " the same" + (bad.Count > 0 ? "; NOT: " + string.Join("; ", bad.Take(12)) + (bad.Count > 12 ? " and " + (bad.Count - 12) + " more" : "") : ""));
            Check("the client raises no hit sound by itself", client.raisedAgain == 0, "hits the host raised " + host.hits.Count + " (raised again on the client at their time), the client by itself " + client.raisedAgain);
            var outside = host.outside.Union(client.outside).ToArray();
            if (outside.Length > 0) Log("      voices outside the section, not compared: " + string.Join(", ", outside.Take(12)));
        }
    }
}
