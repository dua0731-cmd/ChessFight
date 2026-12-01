using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The manifest beside a queen emote model (Resources/Emotes/Queen/*.txt, written by export_unity.py): what FBX
    /// cannot carry. Frames are the preview's (1-based, 30 per second, the first half second is standing). Positions
    /// and sizes are in the preview's Blender units (Z up, the queen faces -Y, +X is her left).
    /// </summary>
    public sealed class QueenEmoteData
    {
        public struct Track
        {
            public float[] frame, value;
            public float At(float f)
            {
                if (frame == null || frame.Length == 0) return 0f;
                if (f <= frame[0]) return value[0];
                for (int i = 1; i < frame.Length; i++)
                    if (f <= frame[i])
                        return Mathf.Lerp(value[i - 1], value[i], (f - frame[i - 1]) / Mathf.Max(1e-3f, frame[i] - frame[i - 1]));
                return value[value.Length - 1];
            }
        }

        public struct Mat
        {
            public string renderer;
            public int slot;
            public Color color;
            public float glow, alpha;
            public bool flat, additive;             // unlit light, not lit like the pieces
            public bool hasAlpha, hasGlow;
            public Track alphaTrack, glowTrack;
        }

        /// <summary>One stand-in effect of the preview: shown from frame first to last, where and how big at its
        /// start, middle and end.</summary>
        public struct Fx
        {
            public string name;
            public int first, last;
            public Vector3 from, middle, to;
            public float sizeFrom, sizeMiddle, sizeTo;
            public Color color;
        }

        /// <summary>A petal's whole flight: a sample every second frame (the last one on the last frame).</summary>
        public sealed class Path
        {
            public int first, last;
            public Color color;
            public Vector3[] at, normal;
            public float[] size;
        }

        /// <summary>A mesh whose corners move (the waltz's light ribbons): one entry each time they change.</summary>
        public sealed class Poly
        {
            public string name;
            public readonly List<Color> colors = new List<Color>();
            public readonly List<int[]> triangles = new List<int[]>();       // one list per colour
            public readonly List<int> frames = new List<int>();
            public readonly List<Vector3[]> corners = new List<Vector3[]>();
        }

        /// <summary>Where the two ball hands were in the preview on a frame (used by the batch check).</summary>
        public struct Hands
        {
            public int frame;
            public Vector3 left, right;
        }

        public int Frames;
        public readonly Dictionary<string, List<Vector2Int>> Visible = new Dictionary<string, List<Vector2Int>>();
        public readonly List<Mat> Materials = new List<Mat>();
        public readonly Dictionary<string, int> Layers = new Dictionary<string, int>();    // draw order of floor light
        public readonly List<Fx> Effects = new List<Fx>();
        public readonly List<Path> Paths = new List<Path>();
        public readonly List<Poly> Polys = new List<Poly>();
        public readonly List<Hands> HandSamples = new List<Hands>();
        public Track Tint;
        public Color TintColor = Color.white;

        public bool ShownAt(string renderer, int frame)
        {
            if (!Visible.TryGetValue(renderer, out var spans)) return true;
            foreach (var s in spans)
                if (frame >= s.x && frame <= s.y) return true;
            return false;
        }

        static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        static int I(string s) => int.Parse(s, CultureInfo.InvariantCulture);
        static readonly char[] Space = { ' ' };

        static Track ReadTrack(string s)
        {
            var parts = s.Split(Space, StringSplitOptions.RemoveEmptyEntries);
            var t = new Track { frame = new float[parts.Length], value = new float[parts.Length] };
            for (int i = 0; i < parts.Length; i++)
            {
                int colon = parts[i].IndexOf(':');
                t.frame[i] = N(parts[i].Substring(0, colon));
                t.value[i] = N(parts[i].Substring(colon + 1));
            }
            return t;
        }

        static Color ReadColor(string s)
        {
            var p = s.Split(' ');
            return new Color(N(p[0]), N(p[1]), N(p[2]), 1f);
        }

        static Vector3 ReadVector(string[] p, int at) => new Vector3(N(p[at]), N(p[at + 1]), N(p[at + 2]));

        public static QueenEmoteData Parse(string text)
        {
            var d = new QueenEmoteData();
            var index = new Dictionary<(string, int), int>();
            foreach (var line in text.Split('\n'))
            {
                var f = line.TrimEnd('\r').Split('\t');
                switch (f[0])
                {
                    case "frames":
                        d.Frames = I(f[1]);
                        break;
                    case "vis":
                        var spans = new List<Vector2Int>();
                        if (f[2] != "-")
                            foreach (var span in f[2].Split(','))
                            {
                                var ab = span.Split('-');
                                spans.Add(new Vector2Int(I(ab[0]), I(ab[1])));
                            }
                        d.Visible[f[1]] = spans;
                        break;
                    case "mat":
                        index[(f[1], I(f[2]))] = d.Materials.Count;
                        d.Materials.Add(new Mat { renderer = f[1], slot = I(f[2]), color = ReadColor(f[3]), glow = N(f[4]), alpha = N(f[5]) });
                        break;
                    case "flat":
                    case "alpha":
                    case "glow":
                        if (!index.TryGetValue((f[1], I(f[2])), out int at)) break;
                        var m = d.Materials[at];
                        if (f[0] == "flat") { m.flat = true; m.additive = f[3] == "add"; }
                        else if (f[0] == "alpha") { m.hasAlpha = true; m.alphaTrack = ReadTrack(f[3]); }
                        else { m.hasGlow = true; m.glowTrack = ReadTrack(f[3]); }
                        d.Materials[at] = m;
                        break;
                    case "layer":
                        d.Layers[f[1]] = I(f[2]);
                        break;
                    case "tint":
                        d.TintColor = ReadColor(f[1]);
                        d.Tint = ReadTrack(f[2]);
                        break;
                    case "poly":
                        var poly = new Poly { name = f[1] };
                        for (int part = 2; part + 1 < f.Length; part += 2)
                        {
                            poly.colors.Add(ReadColor(f[part]));
                            var triangles = new List<int>();
                            foreach (var face in f[part + 1].Split(';'))
                            {
                                var ids = face.Split(',');
                                for (int i = 2; i < ids.Length; i++)
                                {
                                    triangles.Add(I(ids[0]));
                                    triangles.Add(I(ids[i - 1]));
                                    triangles.Add(I(ids[i]));
                                }
                            }
                            poly.triangles.Add(triangles.ToArray());
                        }
                        d.Polys.Add(poly);
                        break;
                    case "pframe":
                        var target = d.Polys.Find(q => q.name == f[1]);
                        var n = f[3].Split(' ');
                        var corners = new Vector3[n.Length / 3];
                        for (int i = 0; i < corners.Length; i++) corners[i] = ReadVector(n, i * 3);
                        target.frames.Add(I(f[2]));
                        target.corners.Add(corners);
                        break;
                    case "fx":
                        var p = f[4].Split(' ');
                        var s = f[5].Split(' ');
                        d.Effects.Add(new Fx
                        {
                            name = f[1], first = I(f[2]), last = I(f[3]),
                            from = ReadVector(p, 0), middle = ReadVector(p, 3), to = ReadVector(p, 6),
                            sizeFrom = N(s[0]), sizeMiddle = N(s[1]), sizeTo = N(s[2]),
                            color = ReadColor(f[6]),
                        });
                        break;
                    case "path":
                        var samples = f[5].Split(';');
                        var path = new Path
                        {
                            first = I(f[2]), last = I(f[3]), color = ReadColor(f[4]),
                            at = new Vector3[samples.Length], normal = new Vector3[samples.Length], size = new float[samples.Length],
                        };
                        for (int i = 0; i < samples.Length; i++)
                        {
                            var q = samples[i].Split(' ');
                            path.at[i] = ReadVector(q, 0);
                            path.normal[i] = ReadVector(q, 3);
                            path.size[i] = N(q[6]);
                        }
                        d.Paths.Add(path);
                        break;
                    case "hand":
                        d.HandSamples.Add(new Hands { frame = I(f[1]), left = ReadVector(f[2].Split(' '), 0), right = ReadVector(f[3].Split(' '), 0) });
                        break;
                }
            }
            return d;
        }
    }
}
