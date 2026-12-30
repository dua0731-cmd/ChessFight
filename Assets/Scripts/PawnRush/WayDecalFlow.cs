using System;
using System.Collections.Generic;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.PawnRush
{
    // The way's gold chevrons flowing along the floor, the same on every map (2026-12-22, the user: "기준을 동물원 길 안내 데칼처럼
    // 흐르는 데칼로 맞추고 간격 5m로 모든 맵 맞춰"). The menagerie's flow, taken out of its RoyalMenagerieWayDecals; the maps'
    // own *WayDecals only say where their lines run.
    //  - The chevrons go along each line at Speed, always Spacing apart (measured along the line, round its turns and up its
    //    stairs); a line shorter than Spacing has one. They come in at the line's start and go out at its end over Ends,
    //    pulsing a little. A line whose length is no multiple of Spacing has none in the rest of it for a while.
    //  - Projected onto the floor only: WayDecalBox.
    // Pictures only, from Time: nothing of the course changes.
    public sealed class WayDecalFlow
    {
        /// <summary>s: the check's, to look at the chevrons further along their lines (WayDecalCheck). 0 in the game.</summary>
        public static float Ahead;

        public const float Spacing = 5f, Speed = .9f, Ends = .6f;   // m, m/s, m

        sealed class Run
        {
            public Vector3[] line;
            public float length, round, step;   // round: m a chevron goes before it starts again
            public Bounds box;                  // round the line, in the frame's coordinates
            public bool laid;                   // its chevrons have been put on it once
            public readonly List<Component> marks = new List<Component>();
            public readonly List<float> pitches = new List<float>();
        }

        readonly List<Run> runs = new List<Run>();
        readonly Transform frame;
        readonly Material material;
        readonly string name;
        readonly float size, drawDistance;

        /// <summary>How much of a chevron shows at a point of the frame (0 .. 1); none: all of it everywhere.</summary>
        public Func<Vector3, float> Shown;

        public int Lines => runs.Count;
        public int Marks { get { int n = 0; foreach (var r in runs) n += r.marks.Count; return n; } }

        /// <summary>The lines given to Add are in <paramref name="frame"/>'s coordinates, and the decals are put under it.</summary>
        public WayDecalFlow(Transform frame, Material material, string name, float size, float drawDistance)
        {
            this.frame = frame;
            this.material = material;
            this.name = name;
            this.size = size;
            this.drawDistance = drawDistance;
        }

        /// <summary>Lines that go on where the one before ends (within <paramref name="near"/> m), as one: the flow and its
        /// spacing run on over the joint.</summary>
        public static List<Vector3[]> Joined(IEnumerable<Vector3[]> lines, float near = .2f)
        {
            var joined = new List<List<Vector3>>();
            foreach (var line in lines)
            {
                var last = joined.Count > 0 ? joined[joined.Count - 1] : null;
                if (last != null && Vector3.Distance(last[last.Count - 1], line[0]) <= near)
                    for (int i = 1; i < line.Length; i++) last.Add(line[i]);
                else joined.Add(new List<Vector3>(line));
            }
            return joined.ConvertAll(l => l.ToArray());
        }

        /// <summary>One line of the way, walked from its first point to its last; <paramref name="step"/> is the height of
        /// its steps where it climbs.</summary>
        public void Add(Vector3[] line, float step = WayDecalBox.StairStep)
        {
#if CF_URP
            float length = 0f;
            for (int i = 1; i < line.Length; i++) length += Vector3.Distance(line[i - 1], line[i]);
            if (length < .8f) return;
            int count = Mathf.Max(1, Mathf.CeilToInt(length / Spacing - .001f));
            var run = new Run { line = line, length = length, step = step, round = count == 1 ? length : count * Spacing };
            run.box = new Bounds(line[0], Vector3.zero);
            foreach (var p in line) run.box.Encapsulate(p);
            for (int k = 0; k < count; k++)
            {
                var go = new GameObject(name);
                go.transform.SetParent(frame, false);
                var mark = go.AddComponent<DecalProjector>();
                mark.material = material;
                mark.drawDistance = drawDistance;
                mark.fadeScale = .85f;
                run.marks.Add(mark);
                run.pitches.Add(float.NaN);
            }
            runs.Add(run);
#endif
        }

        // The point `s` metres along `line` and the direction of the stretch it lies on.
        static void At(Vector3[] line, float s, out Vector3 at, out Vector3 dir)
        {
            at = line[0];
            dir = Vector3.forward;
            for (int i = 1; i < line.Length; i++)
            {
                Vector3 d = line[i] - line[i - 1];
                float l = d.magnitude;
                if (l < 1e-4f) continue;
                dir = d / l;
                at = line[i - 1] + dir * Mathf.Min(s, l);
                if (s <= l) return;
                s -= l;
            }
        }

        public void Tick(float time)
        {
#if CF_URP
            time += Ahead;
            foreach (var run in runs)
            {
                // R1232: past its draw distance no chevron of the line is drawn, and where they lie is a function of the time
                if (run.laid && !SeenNow.Near(frame, run.box, drawDistance + 8f)) continue;
                run.laid = true;
                for (int i = 0; i < run.marks.Count; i++)
                {
                    var p = (DecalProjector)run.marks[i];
                    if (p == null) continue;
                    float s = Mathf.Repeat(i * Spacing + time * Speed, run.round);
                    bool on = s < run.length;
                    if (p.enabled != on) p.enabled = on;
                    if (!on) { p.fadeFactor = 0f; continue; }
                    At(run.line, s, out Vector3 at, out Vector3 dir);
                    // Over a ramp's foot or head the box tips with the chevron's two ends, not all at once.
                    At(run.line, Mathf.Max(0f, s - size * .5f), out Vector3 tail, out _);
                    At(run.line, Mathf.Min(run.length, s + size * .5f), out Vector3 tip, out _);
                    Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up), rise = tip - tail;
                    if (flat.sqrMagnitude < 1e-6f) flat = Vector3.ProjectOnPlane(rise, Vector3.up);
                    float across = Vector3.ProjectOnPlane(rise, Vector3.up).magnitude;
                    Vector3 way = flat.normalized + Vector3.up * (across > 1e-3f ? rise.y / across : 0f);
                    p.transform.SetPositionAndRotation(frame.TransformPoint(at), frame.rotation * WayDecalBox.Turn(way));
                    if (float.IsNaN(run.pitches[i]) || Mathf.Abs(run.pitches[i] - way.y) > .01f)
                    {
                        run.pitches[i] = way.y;
                        WayDecalBox.Fit(p, new Vector2(size, size), way, run.step);
                    }
                    float edge = Mathf.Clamp01(Mathf.Min(s, run.length - s) / Ends);
                    float shown = Shown != null ? Shown(at) : 1f;
                    p.fadeFactor = edge * shown * (.78f + .22f * Mathf.Sin(time * 3.2f + i * 1.7f));
                }
            }
#endif
        }
    }
}
