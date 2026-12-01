using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The manifest beside a rook emote model (Resources/Emotes/Rook/*.txt, written by export_unity.py): what FBX
    /// cannot carry. Frames are the preview's (1-based, 30 per second, the first half second is standing). Positions
    /// and sizes of the "fx" lines are in the preview's Blender units (Z up, the rook faces -Y).
    /// </summary>
    public sealed class RookEmoteData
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
            public bool hasAlpha, hasGlow;
            public Track alphaTrack, glowTrack;
        }

        /// <summary>One stand-in effect of the preview: shown from frame first to last, where and how big at its
        /// start, middle and end.</summary>
        public struct Fx
        {
            public string kind;
            public int first, last;
            public Vector3 from, middle, to;
            public float sizeFrom, sizeMiddle, sizeTo;
            public Color color;
        }

        public int Frames;
        public readonly Dictionary<string, List<Vector2Int>> Visible = new Dictionary<string, List<Vector2Int>>();
        public readonly List<Mat> Materials = new List<Mat>();
        public readonly HashSet<string> Skin = new HashSet<string>();     // parts that wear the rook's own material
        public readonly List<Fx> Effects = new List<Fx>();

        /// <summary>A mesh whose corners move (the dance's pennants): FBX cannot carry it, so it is built and moved
        /// from these lines (corners in preview units, one entry each time they change).</summary>
        public sealed class Poly
        {
            public string name;
            public Color color;
            public int[] triangles;
            public readonly List<int> frames = new List<int>();
            public readonly List<Vector3[]> corners = new List<Vector3[]>();
        }
        public readonly List<Poly> Polys = new List<Poly>();
        public Track Tint;
        readonly List<(int frame, Color color)> tintColors = new List<(int, Color)>();
        public Color TintColor(float f)
        {
            Color c = Color.white;
            foreach (var k in tintColors)
            {
                if (k.frame > f) break;
                c = k.color;
            }
            return c;
        }

        public bool ShownAt(string renderer, int frame)
        {
            if (!Visible.TryGetValue(renderer, out var spans)) return true;
            foreach (var s in spans)
                if (frame >= s.x && frame <= s.y) return true;
            return false;
        }

        static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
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

        static Color ReadColor(string s, char separator = ' ')
        {
            var p = s.Split(separator);
            return new Color(N(p[0]), N(p[1]), N(p[2]), 1f);
        }

        public static RookEmoteData Parse(string text)
        {
            var d = new RookEmoteData();
            var index = new Dictionary<(string, int), int>();
            foreach (var line in text.Split('\n'))
            {
                var f = line.TrimEnd('\r').Split('\t');
                switch (f[0])
                {
                    case "frames":
                        d.Frames = int.Parse(f[1]);
                        break;
                    case "vis":
                        var spans = new List<Vector2Int>();
                        if (f[2] != "-")
                            foreach (var span in f[2].Split(','))
                            {
                                var ab = span.Split('-');
                                spans.Add(new Vector2Int(int.Parse(ab[0]), int.Parse(ab[1])));
                            }
                        d.Visible[f[1]] = spans;
                        break;
                    case "mat":
                        index[(f[1], int.Parse(f[2]))] = d.Materials.Count;
                        d.Materials.Add(new Mat { renderer = f[1], slot = int.Parse(f[2]), color = ReadColor(f[3]), glow = N(f[4]), alpha = N(f[5]) });
                        break;
                    case "alpha":
                    case "glow":
                        if (!index.TryGetValue((f[1], int.Parse(f[2])), out int at)) break;
                        var m = d.Materials[at];
                        if (f[0] == "alpha") { m.hasAlpha = true; m.alphaTrack = ReadTrack(f[3]); }
                        else { m.hasGlow = true; m.glowTrack = ReadTrack(f[3]); }
                        d.Materials[at] = m;
                        break;
                    case "poly":
                        var poly = new Poly { name = f[1], color = ReadColor(f[2]) };
                        var triangles = new List<int>();
                        foreach (var face in f[3].Split(';'))
                        {
                            var ids = face.Split(',');
                            for (int i = 2; i < ids.Length; i++)
                            {
                                triangles.Add(int.Parse(ids[0]));
                                triangles.Add(int.Parse(ids[i - 1]));
                                triangles.Add(int.Parse(ids[i]));
                            }
                        }
                        poly.triangles = triangles.ToArray();
                        d.Polys.Add(poly);
                        break;
                    case "pframe":
                        var target = d.Polys[d.Polys.Count - 1];      // the frames follow their poly line
                        var n = f[3].Split(' ');
                        var corners = new Vector3[n.Length / 3];
                        for (int i = 0; i < corners.Length; i++) corners[i] = new Vector3(N(n[i * 3]), N(n[i * 3 + 1]), N(n[i * 3 + 2]));
                        target.frames.Add(int.Parse(f[2]));
                        target.corners.Add(corners);
                        break;
                    case "skin":
                        d.Skin.Add(f[1]);
                        break;
                    case "tint":
                        d.Tint = ReadTrack(f[2]);
                        break;
                    case "tintcolor":
                        foreach (var key in f[1].Split(Space, StringSplitOptions.RemoveEmptyEntries))
                        {
                            int colon = key.IndexOf(':');
                            d.tintColors.Add((int.Parse(key.Substring(0, colon)), ReadColor(key.Substring(colon + 1), ',')));
                        }
                        break;
                    case "fx":
                        var p = f[4].Split(' ');
                        var s = f[5].Split(' ');
                        // "fw_big3_12" -> "fw_big"
                        string kind = f[1];
                        int end = kind.Length;
                        while (end > 0 && (char.IsDigit(kind[end - 1]) || kind[end - 1] == '_' || kind[end - 1] == '.' || kind[end - 1] == '-')) end--;
                        d.Effects.Add(new Fx
                        {
                            kind = kind.Substring(0, end), first = int.Parse(f[2]), last = int.Parse(f[3]),
                            from = new Vector3(N(p[0]), N(p[1]), N(p[2])),
                            middle = new Vector3(N(p[3]), N(p[4]), N(p[5])),
                            to = new Vector3(N(p[6]), N(p[7]), N(p[8])),
                            sizeFrom = N(s[0]), sizeMiddle = N(s[1]), sizeTo = N(s[2]),
                            color = ReadColor(f[6]),
                        });
                        break;
                }
            }
            d.Effects.Sort((a, b) => a.first.CompareTo(b.first));
            return d;
        }
    }
}
