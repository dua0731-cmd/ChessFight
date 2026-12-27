using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Every moving picture of a map at once: where each Transform under the section stands in its parent, how it is turned, how big it
    // is and whether it is shown, held against the host's at the same obstacle time (give or take LooksLag: a picture is set in its own
    // Update, the clock is read in ours). For the shows that are functions of the clock: what differs runs on the PC's own time or on
    // what that PC saw. A plan puts Look into its eachFrame and Report into its pictures; `own`: a part each PC may have as it likes
    // (a flame's waver), said why in the plan.
    public static partial class SectionOnlineCheck
    {
        sealed class Looks
        {
            struct Pose { public double clock; public Vector3 at, size; public Quaternion turn; public bool shown; }
            sealed class Part { public Transform t; public Renderer r; public string key; public float metres; public Pose last; }
            sealed class Off { public float metres, degrees, size, seconds, unseen, run, longest; public double at = double.NaN, last; }

            const double LooksLag = .05;
            const float Far = .1f, Turned = 8f, Sized = .15f, Long = .3f;
            // A shard that bounces turns the other way between two frames, and no straight line from one to the next goes through
            // that: a frame or two at every bounce, added up over the minute. So what is only ever off for less than Blink at a time
            // is told, but no difference - unless it comes to more than Often in all.
            const float Blink = .1f, Often = 1f;
            readonly Func<string, bool> own;
            readonly Dictionary<string, List<Pose>> host = new Dictionary<string, List<Pose>>();
            readonly Dictionary<string, Off> offs = new Dictionary<string, Off>();
            readonly HashSet<string> alone = new HashSet<string>();
            readonly Dictionary<string, float> largest = new Dictionary<string, float>();
            List<Part> parts;
            GameObject of;
            double from = double.NaN;
            bool told;

            public Looks(Func<string, bool> eachPcs = null) { own = eachPcs ?? (_ => false); }

            // Named by its way down from the section; of two alike under one parent the second is "#1".
            static void Gather(Transform t, string way, List<Part> into)
            {
                var seen = new Dictionary<string, int>();
                for (int i = 0; i < t.childCount; i++)
                {
                    var c = t.GetChild(i);
                    seen.TryGetValue(c.name, out int n);
                    seen[c.name] = n + 1;
                    string key = way + "/" + c.name + (n > 0 ? "#" + n : "");
                    into.Add(new Part { t = c, key = key, r = c.GetComponent<Renderer>(), metres = Mathf.Abs(t.lossyScale.x) });
                    Gather(c, key, into);
                }
            }

            static Pose Of(Part p, double clock) => new Pose
            {
                clock = clock, at = p.t.localPosition, turn = p.t.localRotation, size = p.t.localScale,
                shown = p.t.gameObject.activeSelf && (p.r == null || p.r.enabled),
            };

            static bool Same(Pose a, Pose b) => a.at == b.at && a.size == b.size && a.shown == b.shown && Quaternion.Angle(a.turn, b.turn) < .05f;

            public void Look(GameObject section)
            {
                if (told) return;
                double clock = ObstacleClock.Now;
                bool first = of != section;
                if (first)
                {
                    of = section; from = clock; parts = new List<Part>(); Gather(section.transform, "", parts);
                    // (a figure out of the camera's sight stands still as it was last seen: here it goes on, or there is nothing to compare)
                    foreach (var a in section.GetComponentsInChildren<Animation>(true)) a.cullingType = AnimationCullingType.AlwaysAnimate;
                    foreach (var a in section.GetComponentsInChildren<Animator>(true)) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
                foreach (var p in parts)
                {
                    if (p.t == null) continue;
                    var now = Of(p, clock);
                    if (ObstacleClock.Authority)
                    {
                        if (first) host[p.key] = new List<Pose> { now };
                        else
                        {
                            // (against the last one written down, not the last frame: an hour hand creeps less than a frame can tell)
                            var way = host[p.key];
                            if (!Same(now, way[way.Count - 1]))
                            {
                                if (way[way.Count - 1].clock < p.last.clock) way.Add(p.last);
                                way.Add(now);
                            }
                        }
                        p.last = now;
                        continue;
                    }
                    if (clock < from + 1.5) continue;      // (its first second and a half: from how the prefab stands)
                    if (!host.TryGetValue(p.key, out var hosts)) { if (now.shown) alone.Add(p.key); continue; }
                    Compare(p, now, hosts);
                }
            }

            // Nothing to see there (a speaker waiting for its next sound, a crow out of sight, a spent puff): where it is, is no picture.
            static bool Seen(Part p)
            {
                if (!p.t.gameObject.activeInHierarchy) return false;
                bool Shows(Component c)
                {
                    if (!c.gameObject.activeInHierarchy) return false;
                    if (c is ParticleSystemRenderer) return c.TryGetComponent<ParticleSystem>(out var puffs) && puffs.particleCount > 0;
                    if (c is Renderer r) return r.enabled;
                    if (c.GetType().Name == "DecalProjector") return ((Behaviour)c).enabled;
                    return c is Light l ? l.enabled : c is Collider k && k.enabled && !k.isTrigger;
                }
                return p.r != null && Shows(p.r) || p.t.GetComponentsInChildren<Component>(false).Any(c => c != null && Shows(c));
            }

            void Compare(Part p, Pose now, List<Pose> way)
            {
                int lo = Last(way, now.clock - LooksLag), hi = lo;
                while (hi < way.Count - 1 && way[hi].clock < now.clock + LooksLag) hi++;
                // (against the largest it gets: a spark that grows from nothing is as good as unseen while its size is still wide off)
                if (!largest.TryGetValue(p.key, out float whole)) largest[p.key] = whole = Mathf.Max(.01f, way.Max(w => w.size.magnitude));
                bool shown = false;
                float metres = float.MaxValue, degrees = float.MaxValue, size = float.MaxValue;
                for (int i = lo; i <= hi; i++)
                {
                    var b = way[i];
                    shown |= b.shown == now.shown;
                    var a = i > lo ? way[i - 1] : b;
                    Vector3 ab = b.at - a.at;
                    float u = ab.sqrMagnitude > 1e-10f ? Mathf.Clamp01(Vector3.Dot(now.at - a.at, ab) / ab.sqrMagnitude) : 0f;
                    metres = Mathf.Min(metres, Vector3.Distance(now.at, a.at + ab * u) * p.metres);
                    float turns = Quaternion.Angle(a.turn, b.turn), part = Quaternion.Angle(a.turn, now.turn);
                    degrees = Mathf.Min(degrees, turns > .01f ? Quaternion.Angle(now.turn, Quaternion.Slerp(a.turn, b.turn, Mathf.Clamp01(part / turns))) : part);
                    Vector3 grows = b.size - a.size;       // (a star that is there in a tenth of a second grows a third of itself between two frames)
                    float v = grows.sqrMagnitude > 1e-10f ? Mathf.Clamp01(Vector3.Dot(now.size - a.size, grows) / grows.sqrMagnitude) : 0f;
                    size = Mathf.Min(size, (now.size - (a.size + grows * v)).magnitude / whole);
                }
                bool wide = now.shown && shown && (metres > Far || degrees > Turned || size > Sized);
                if (shown && !wide || shown && !Seen(p)) return;
                if (!offs.TryGetValue(p.key, out var off)) offs[p.key] = off = new Off { at = now.clock - from };
                if (!shown) { off.unseen += 1f / 60f; return; }
                off.seconds += 1f / 60f;
                off.run = now.clock - off.last < .03 ? off.run + 1f / 60f : 1f / 60f;
                off.last = now.clock;
                off.longest = Mathf.Max(off.longest, off.run);
                off.metres = Mathf.Max(off.metres, metres); off.degrees = Mathf.Max(off.degrees, degrees); off.size = Mathf.Max(off.size, size);
            }

            static int Last(List<Pose> way, double clock)
            {
                int lo = 0, hi = way.Count - 1;
                while (lo < hi) { int m = (lo + hi + 1) / 2; if (way[m].clock <= clock) lo = m; else hi = m - 1; }
                return lo;
            }

            // Its own name and its parent's without their numbers: alike parts are told once, the worst of them.
            static string Kind(string key)
            {
                var way = key.Split('/');
                return System.Text.RegularExpressions.Regex.Replace(string.Join("/", way.Skip(Mathf.Max(0, way.Length - 2))), "[#0-9. ]+", " ");
            }

            // The client's end: once.
            public void Report()
            {
                if (told || ObstacleClock.Authority || parts == null || double.IsNaN(from) || ObstacleClock.Now < from + 3.0) return;
                told = true;
                int moving = host.Count(h => h.Value.Count > 1);
                string Said(string key, Off o) => key + " (" + F(o.seconds) + " s off by up to " + F(o.metres * 100f) + " cm, " + F(o.degrees) + "°, " + F(o.size * 100f) + " % in size" + (o.unseen > 0f ? "; shown on one side only for " + F(o.unseen) + " s" : "") + ", first at " + F(o.at) + " s)";
                var bad = offs.Where(o => o.Value.seconds > Long && (o.Value.longest > Blink || o.Value.seconds > Often) || o.Value.unseen > Long).OrderByDescending(o => o.Value.seconds + o.Value.unseen).ToArray();
                var not = bad.Where(o => !own(o.Key)).ToArray();
                Check("the pictures move as the host's", not.Length == 0 && moving > 0, moving + " of " + host.Count + " parts move on the host" + (not.Length > 0 ? "; NOT ALIKE " + not.Length + ": " + string.Join("; ", not.GroupBy(o => Kind(o.Key)).Take(24).Select(g => (g.Count() > 1 ? g.Count() + " x " : "") + Said(g.First().Key, g.First().Value))) : ", all alike on the client"));
                if (bad.Length > not.Length) Log("      each PC's own: " + (bad.Length - not.Length) + " parts, " + string.Join("; ", bad.Where(o => own(o.Key)).GroupBy(o => Kind(o.Key)).Take(12).Select(g => (g.Count() > 1 ? g.Count() + " x " : "") + Said(g.First().Key, g.First().Value))));
                if (alone.Count > 0) Log("      shown on the client, made later on the host (not compared): " + alone.Count + ", " + string.Join(", ", alone.Take(6)));
            }
        }
    }
}
