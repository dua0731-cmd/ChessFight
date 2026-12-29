using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1227 (the user 2026-12-28: "성벽짓기 할때 계단이나 경사로가 있으면 기울기에 따라서 지어져야 하는데 그렇지 않아"): a wall that follows the floor
    /// under it - up and down a ramp at the ramp's own slope, over stairs along their pitch, down a ledge a step lower -
    /// where one kept the height it began at and ran into the ramp. The floor ahead is measured once as the wall is begun
    /// (<see cref="FloorLine"/>), by every PC for itself from the same start: nothing more is sent. The solid wall is upright
    /// boxes along that line, the picture one body sheared to it. Over a level floor there is no line and the wall is the
    /// one box it was.
    /// Also here: the body of the real stone look, on level ground too - its stone measured in metres on every face (its
    /// ends were drawn with a whole wall's length of stone squeezed into their 0.6 m: long upright stripes).
    /// </summary>
    public partial class PawnRushKitWall
    {
        // ---------------------------------------------------------------- the floor's line

        /// <summary>The floor along a wall's way as a few straight stretches: (metres along it, height). Two at one place are a
        /// ledge.</summary>
        public sealed class FloorLine
        {
            readonly List<Vector2> nodes = new List<Vector2>();
            /// <summary>How far under the line the floor lies at the most (the hollows of the stairs, a floor falling away to one
            /// side): the wall goes down this far.</summary>
            public float Sink { get; private set; }
            public IReadOnlyList<Vector2> Nodes => nodes;

            const float Step = 0.25f, Up = 1.2f, Down = 2f, Ledge = 0.5f;

            /// <summary>The floor's height at <paramref name="s"/> metres along.</summary>
            public float At(float s)
            {
                if (s <= nodes[0].x) return nodes[0].y;
                for (int i = 1; i < nodes.Count; i++)
                    if (s <= nodes[i].x)
                    {
                        float d = nodes[i].x - nodes[i - 1].x;
                        return d < 1e-4f ? nodes[i].y : Mathf.Lerp(nodes[i - 1].y, nodes[i].y, (s - nodes[i - 1].x) / d);
                    }
                return nodes[nodes.Count - 1].y;
            }

            /// <summary>How steep it is there (metres up a metre along).</summary>
            public float Slope(float s)
            {
                for (int i = 1; i < nodes.Count; i++)
                {
                    float d = nodes[i].x - nodes[i - 1].x;
                    if (d > 1e-4f && (s <= nodes[i].x || i == nodes.Count - 1)) return (nodes[i].y - nodes[i - 1].y) / d;
                }
                return 0f;
            }

            /// <summary>The floor from <paramref name="a"/> (on it) along <paramref name="dir"/> for <paramref name="max"/> metres,
            /// or as far as there is any (no more than 2 m down at once: over a drop no wall is built). Null: level.</summary>
            public static FloorLine Trace(RagdollPawn by, Vector3 a, Vector3 dir, float max, float thick)
            {
                if (by == null) return null;
                var raw = new List<float>();
                var side = new List<float>();
                Vector3 across = Vector3.Cross(Vector3.up, dir) * (thick * 0.5f);
                int most = Mathf.CeilToInt(max / Step);
                float y = a.y;
                for (int i = 0; i <= most; i++)
                {
                    Vector3 p = a + dir * (i * Step);
                    if (i > 0)
                    {
                        if (!by.WallFloor(new Vector3(p.x, y + Up, p.z), Up + Down, out float found)) break;
                        y = found;
                    }
                    raw.Add(y);
                    float low = 0f;
                    if ((i & 1) == 0)
                        for (int s = -1; s <= 1; s += 2)
                            if (by.WallFloor(new Vector3(p.x, y + 0.6f, p.z) + across * s, 1.4f, out float beside)) low = Mathf.Max(low, y - beside);
                    side.Add(low);
                }
                int n = raw.Count;
                if (n < 2) return null;
                // A post or a rail on the way is not the floor: gone from the line, a ledge stays.
                var flat = new List<float>(raw);
                var five = new float[5];
                for (int i = 2; i < n - 2; i++)
                {
                    for (int k = 0; k < 5; k++) five[k] = raw[i - 2 + k];
                    System.Array.Sort(five);
                    flat[i] = five[2];
                }
                // From ledge to ledge: the stairs evened out to their pitch (a ramp is left as it is), then as few straight stretches as hold it.
                var line = new FloorLine();
                var even = new float[n];
                for (int from = 0; from < n;)
                {
                    int to = from;
                    while (to + 1 < n && Mathf.Abs(flat[to + 1] - flat[to]) <= Ledge) to++;
                    for (int i = from; i <= to; i++)
                    {
                        int w = Mathf.Min(2, Mathf.Min(i - from, to - i));
                        float sum = 0f;
                        for (int k = i - w; k <= i + w; k++) sum += flat[k];
                        even[i] = sum / (2 * w + 1);
                    }
                    // (the ledge stands midway between its two samples)
                    float start = from == 0 ? 0f : (from - 0.5f) * Step, end = to == n - 1 ? to * Step : (to + 0.5f) * Step;
                    line.nodes.Add(new Vector2(start, even[from]));
                    line.Straighten(even, from, to);
                    line.nodes.Add(new Vector2(end, even[to]));
                    from = to + 1;
                }
                bool level = true;
                float sink = 0f;
                for (int i = 0; i < n; i++)
                {
                    if (Mathf.Abs(raw[i] - a.y) > 0.05f) level = false;
                    sink = Mathf.Max(sink, line.At(i * Step) - flat[i] + side[i]);
                }
                if (level && sink < 0.05f) return null;
                line.Sink = Mathf.Clamp(sink + 0.04f, 0.04f, 0.9f);
                return line;
            }

            /// <summary>The samples between <paramref name="a"/> and <paramref name="b"/> that a straight line misses by more than 7 cm.</summary>
            void Straighten(float[] y, int a, int b)
            {
                int worst = -1;
                float by = 0.07f;
                for (int i = a + 1; i < b; i++)
                {
                    float off = Mathf.Abs(y[i] - Mathf.Lerp(y[a], y[b], (i - a) / (float)(b - a)));
                    if (off <= by) continue;
                    by = off;
                    worst = i;
                }
                if (worst < 0) return;
                Straighten(y, a, worst);
                nodes.Add(new Vector2(worst * Step, y[worst]));
                Straighten(y, worst, b);
            }
        }

        FloorLine line;

        public float Thick => thick;

        /// <summary>Follows a floor that is not level.</summary>
        public bool Follows => line != null;
        /// <summary>The floor's height under it <paramref name="s"/> metres from its start.</summary>
        public float FloorAlong(float s) => line != null ? line.At(s) : from.y;
        /// <summary>A point of its foot: 0 its start, 1 its end.</summary>
        public Vector3 LinePoint(float u)
        {
            Vector3 p = Vector3.Lerp(from, to, u);
            if (line != null) p.y = line.At(u * FlatLength);
            return p;
        }
        /// <summary>How far down a tower on its end has to go for no side of it to stand in the air.</summary>
        public float FootDrop => line != null ? Mathf.Max(Mathf.Abs(line.Slope(FlatLength)) * 0.7f, line.Sink * 2f) : 0f;

        float FlatLength => new Vector3(to.x - from.x, 0f, to.z - from.z).magnitude;

        /// <summary>The floor's height under it where it is nearest to <paramref name="p"/>.</summary>
        float FootBy(Vector3 p)
        {
            if (line == null) return Mathf.Min(from.y, to.y);
            Vector3 d = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float s = d.sqrMagnitude > 1e-6f ? Vector3.Dot(new Vector3(p.x - from.x, 0f, p.z - from.z), d.normalized) : 0f;
            return line.At(Mathf.Clamp(s, 0f, d.magnitude));
        }

        // ---------------------------------------------------------------- the solid wall

        /// <summary>An upright box over a stretch of the line; a steep one is many, each a step of 0.3 m at the most (nobody
        /// stands on the top: only its faces count, and those are one plane).</summary>
        struct Block { public BoxCollider box; public float a, b, y, rise; }
        List<Block> blocks;
        readonly List<RagdollPawn> passers = new List<RagdollPawn>();
        bool gone;   // (over or broken: nothing solid in it any more)

        /// <summary><paramref name="p"/> goes through it (its rook, that one's team).</summary>
        public void LetPass(RagdollPawn p)
        {
            if (p == null || !Solid) return;
            passers.Add(p);
            if (box != null) p.IgnoreBody(box, true);
            if (blocks == null) return;
            foreach (var b in blocks)
                if (b.box.enabled) p.IgnoreBody(b.box, true);
        }

        /// <summary><paramref name="c"/> is this wall's.</summary>
        public bool Has(Collider c)
        {
            if (c == null) return false;
            if (c == box) return true;
            if (blocks != null)
                foreach (var b in blocks)
                    if (b.box == c) return true;
            return false;
        }

        bool SolidNow => Solid && !gone && (blocks != null || box != null && box.enabled);

        void NoLongerSolid()
        {
            gone = true;
            if (box != null) box.enabled = false;
            if (blocks == null) return;
            foreach (var b in blocks) b.box.enabled = false;
        }

        void LayBlocks()
        {
            blocks = new List<Block>();
            var nodes = line.Nodes;
            for (int i = 1; i < nodes.Count; i++)
            {
                float d = nodes[i].x - nodes[i - 1].x, up = nodes[i].y - nodes[i - 1].y;
                if (d < 1e-3f) continue;
                int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(up) / 0.3f - 0.01f));
                for (int k = 0; k < n; k++)
                {
                    var b = gameObject.AddComponent<BoxCollider>();
                    b.enabled = false;
                    blocks.Add(new Block { box = b, a = nodes[i - 1].x + d * k / n, b = nodes[i - 1].x + d * (k + 1) / n, y = nodes[i - 1].y + up * (k + 0.5f) / n - from.y, rise = Mathf.Abs(up) / n });
                }
            }
        }

        void FitBlocks(float length)
        {
            if (gone) return;
            float top = height * Mathf.Clamp01(risen);
            foreach (var b in blocks)
            {
                if (b.a >= length - 1e-3f) break;
                float end = Mathf.Min(b.b, length), tall = height + line.Sink + b.rise * 0.5f;
                b.box.size = new Vector3(thick, tall, end - b.a);
                b.box.center = new Vector3(0f, b.y + top - tall * 0.5f, (b.a + end) * 0.5f);
                if (b.box.enabled) continue;
                b.box.enabled = true;   // (a box switched on forgets whom it lets through)
                foreach (var p in passers)
                    if (p != null) p.IgnoreBody(b.box, true);
            }
        }

        /// <summary>Whether <paramref name="p"/> is along its length (0.25 m over): how far off its middle line (+ to its right) and
        /// how far over its top.</summary>
        public bool Over(Vector3 p, out float across, out float above)
        {
            across = above = 0f;
            if (!SolidNow) return false;
            Vector3 d = to - from, f = p - from;
            d.y = f.y = 0f;
            float length = d.magnitude;
            Vector3 along = length > 0.01f ? d / length : Vector3.forward;
            float s = Vector3.Dot(f, along);
            if (s < -0.25f || s > Mathf.Max(0.3f, length) + 0.25f) return false;
            across = Vector3.Dot(f, Vector3.Cross(Vector3.up, along));
            above = p.y - (FootBy(p) + height * Mathf.Clamp01(risen));
            return true;
        }

        // ---------------------------------------------------------------- the body along the line

        static readonly List<Vector3> stripV = new List<Vector3>(), stripN = new List<Vector3>();
        static readonly List<Vector2> stripUv = new List<Vector2>(), stripCut = new List<Vector2>();
        static readonly List<int> stripT = new List<int>();
        static Mesh cubeMesh;
        Mesh wholeBodyMesh, wholeInkMesh, wholeBandMesh;
        Vector3 wholeKey;
        bool stripped;

        static void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = stripV.Count;
            stripV.Add(a);
            stripV.Add(b);
            stripV.Add(c);
            stripV.Add(d);
            for (int k = 0; k < 4; k++) stripN.Add(n);
            stripUv.Add(ua);
            stripUv.Add(ub);
            stripUv.Add(uc);
            stripUv.Add(ud);
            bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f;
            stripT.Add(i);
            stripT.Add(turned ? i + 2 : i + 1);
            stripT.Add(turned ? i + 1 : i + 2);
            stripT.Add(i);
            stripT.Add(turned ? i + 3 : i + 2);
            stripT.Add(turned ? i + 2 : i + 3);
        }

        /// <summary>A body along the wall from <paramref name="s0"/> to <paramref name="s1"/> metres, <paramref name="half"/> to
        /// either side, from <paramref name="lo"/> to <paramref name="hi"/> over the floor's line. A metre of it is a metre of
        /// its texture on every face; <paramref name="tall"/>: heights are counted in these instead (the band's stripes).</summary>
        void Strip(ref Mesh mesh, Transform on, float s0, float s1, float half, float lo, float hi, bool near, bool far, bool top, float tall = 1f)
        {
            stripV.Clear();
            stripN.Clear();
            stripUv.Clear();
            stripT.Clear();
            stripCut.Clear();
            float Y(float s) => line != null ? line.At(s) - from.y : 0f;
            stripCut.Add(new Vector2(s0, Y(s0 + 1e-4f)));
            if (line != null)
                foreach (var node in line.Nodes)
                    if (node.x > s0 + 1e-3f && node.x < s1 - 1e-3f) stripCut.Add(new Vector2(node.x, node.y - from.y));
            stripCut.Add(new Vector2(s1, Y(s1 - 1e-4f)));
            float vLo = lo / tall, vHi = hi / tall;
            void End(Vector2 c, float from0, float to0, float way) =>
                Face(new Vector3(-half, c.y + from0, c.x), new Vector3(half, c.y + from0, c.x), new Vector3(half, c.y + to0, c.x), new Vector3(-half, c.y + to0, c.x), new Vector3(0f, 0f, way),
                     new Vector2(0f, from0 / tall), new Vector2(half * 2f, from0 / tall), new Vector2(half * 2f, to0 / tall), new Vector2(0f, to0 / tall));
            for (int i = 1; i < stripCut.Count; i++)
            {
                Vector2 p = stripCut[i - 1], q = stripCut[i];
                if (q.x - p.x < 1e-3f)
                {
                    // A ledge: the higher part's end, over the lower one's top.
                    if (q.y < p.y) End(p, hi - (p.y - q.y), hi, 1f);
                    else End(q, hi - (q.y - p.y), hi, -1f);
                    continue;
                }
                for (int side = -1; side <= 1; side += 2)
                    Face(new Vector3(half * side, p.y + lo, p.x), new Vector3(half * side, q.y + lo, q.x), new Vector3(half * side, q.y + hi, q.x), new Vector3(half * side, p.y + hi, p.x), new Vector3(side, 0f, 0f),
                         new Vector2(p.x, vLo), new Vector2(q.x, vLo), new Vector2(q.x, vHi), new Vector2(p.x, vHi));
                if (!top) continue;
                Face(new Vector3(-half, p.y + hi, p.x), new Vector3(half, p.y + hi, p.x), new Vector3(half, q.y + hi, q.x), new Vector3(-half, q.y + hi, q.x), new Vector3(0f, q.x - p.x, p.y - q.y).normalized,
                     new Vector2(p.x, 0f), new Vector2(p.x, half * 2f), new Vector2(q.x, half * 2f), new Vector2(q.x, 0f));
            }
            if (near) End(stripCut[0], lo, hi, -1f);
            if (far) End(stripCut[stripCut.Count - 1], lo, hi, 1f);
            if (mesh == null)
            {
                mesh = new Mesh { name = "Wall strip", hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
            }
            mesh.Clear();
            mesh.SetVertices(stripV);
            mesh.SetNormals(stripN);
            mesh.SetUVs(0, stripUv);
            mesh.SetTriangles(stripT, 0);
            mesh.RecalculateBounds();
            var f = on.GetComponent<MeshFilter>();
            if (f.sharedMesh != mesh) f.sharedMesh = mesh;
            on.localPosition = Vector3.zero;
            on.localScale = Vector3.one;
        }

        /// <summary>FitLook for a wall along a line, and for the real stone: the same metres rising one after another, settling into
        /// one body, shaking, tumbling.</summary>
        void FitStrips(float length)
        {
            stripped = true;
            picture.localPosition = new Vector3(0f, 0f, line != null ? 0f : -length * 0.5f);
            int n = Mathf.Max(1, Mathf.CeilToInt(length / PieceLength - 0.01f));
            while (pieces.Count < n) pieces.Add(NewPiece(pieces.Count));
            firstFit = false;
            bool ours = Owner != null && ViewerTeam >= 0 && Owner.Team == ViewerTeam, real = RealLook;
            float now = Time.time, shake = Standing && left < 1f ? 0.03f : 0f;
            bool settled = Settled(n, now, shake);
            float sink = line != null ? line.Sink : 0f, half = thick * 0.5f;
            WallMaterials(ours, out var bodyMat, out var bandMat);
            // (its last second it shakes as one: metre by metre, daylight stood between them)
            Vector3 jolt = shake > 0f ? new Vector3(Random.Range(-shake, shake), 0f, Random.Range(-shake, shake)) : Vector3.zero;
            Color worn = new Color(0.85f, 0.82f, 0.8f, !ours ? 1f : real ? 0.86f : 0.45f);
            for (int i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i];
                float start = i * PieceLength, w = Mathf.Min(PieceLength, length - start);
                float h = i < n && w > 0.01f ? height * PieceRise(p, i, n, now, real ? 1f : 1.1f) : 0f;   // (stone does not spring)
                bool shown = h > 0.02f;
                p.root.gameObject.SetActive(shown);
                if (!shown) continue;
                p.root.localPosition = jolt;
                bool first = i == 0, last = i == n - 1;
                float bh = Mathf.Min(real ? 0.045f : 0.28f, h * 0.3f);
                p.body.gameObject.SetActive(!settled);
                p.band.gameObject.SetActive(!settled);
                p.inkBody.gameObject.SetActive(!settled && !real);
                var key = new Vector4(w, h, last ? 1f : 0f, real ? 1f : 0f);
                if (!settled && key != p.key)
                {
                    p.key = key;
                    Strip(ref p.bodyMesh, p.body, start, start + w, half, -sink, h, first, last, true);
                    Strip(ref p.bandMesh, p.band, start, start + w, half + 0.02f, -0.05f, bh, first, last, !real, bh);
                    if (!real) Strip(ref p.inkMesh, p.inkBody, start - (first ? 0.025f : 0f), start + w + (last ? 0.025f : 0f), half + 0.035f, -sink - 0.03f, h + 0.03f, first, last, true);
                }
                // Its tooth: level on top, its foot in the wall where that slopes.
                float th = Mathf.Min(0.32f, h * 0.2f), tw = w * 0.45f, mid = start + w * 0.5f;
                float y = line != null ? line.At(mid) - from.y : 0f, into = line != null ? Mathf.Abs(line.Slope(mid)) * tw * 0.5f : 0f;
                p.top.localScale = new Vector3(thick * 0.92f, th + into, tw);
                p.top.localPosition = new Vector3(0f, y + h + (th - into) * 0.5f, mid);
                p.inkTop.gameObject.SetActive(!real);
                p.inkTop.localScale = new Vector3(thick * 0.92f + 0.06f, th + into + 0.05f, tw + 0.05f);
                p.inkTop.localPosition = p.top.localPosition;
                p.bodyR.sharedMaterial = bodyMat;
                p.topR.sharedMaterial = bodyMat;
                p.bandR.sharedMaterial = bandMat;
                mpb.Clear();
                if (shake > 0f) mpb.SetColor("_BaseColor", worn);
                p.bodyR.SetPropertyBlock(mpb);
                if (real) mpb.SetVector("_BaseMap_ST", new Vector4(0.55f, th + into, i * 0.37f, 0.02f));
                p.topR.SetPropertyBlock(mpb);
                Flow(p.bandR, now);
            }
            // Risen: one body.
            if (settled && wholeBody == null) MakeWhole();
            if (wholeBody == null) return;
            wholeBody.gameObject.SetActive(settled);
            wholeBand.gameObject.SetActive(settled);
            wholeInk.gameObject.SetActive(settled && !real);
            if (!settled) return;
            var all = new Vector3(length, height, real ? 1f : 0f);
            if (all != wholeKey)
            {
                wholeKey = all;
                float bh = Mathf.Min(real ? 0.045f : 0.28f, height * 0.3f);
                Strip(ref wholeBodyMesh, wholeBody, 0f, length, half, -sink, height, true, true, true);
                Strip(ref wholeBandMesh, wholeBand, 0f, length, half + 0.02f, -0.05f, bh, true, true, !real, bh);
                if (!real) Strip(ref wholeInkMesh, wholeInk, -0.025f, length + 0.025f, half + 0.035f, -sink - 0.03f, height + 0.03f, true, true, true);
            }
            wholeBodyR.sharedMaterial = bodyMat;
            wholeBandR.sharedMaterial = bandMat;
            wholeBodyR.SetPropertyBlock(null);
            Flow(wholeBandR, now);
        }

        /// <summary>The band's stripes flowing along.</summary>
        void Flow(Renderer band, float now)
        {
            mpb.Clear();
            mpb.SetVector("_BaseMap_ST", new Vector4(2f, 1f, -now * 0.8f, 0f));
            mpb.SetVector("_MainTex_ST", new Vector4(2f, 1f, -now * 0.8f, 0f));
            band.SetPropertyBlock(mpb);
        }

        /// <summary>Back to the plain cubes (the test scene's button for the old look).</summary>
        void Unstrip()
        {
            stripped = false;
            picture.localPosition = Vector3.zero;
            foreach (var p in pieces)
            {
                foreach (var t in new[] { p.body, p.band, p.inkBody }) t.GetComponent<MeshFilter>().sharedMesh = cubeMesh;
                p.inkTop.gameObject.SetActive(true);
                p.topR.SetPropertyBlock(null);
                p.key = Vector4.zero;
            }
            if (wholeBody != null)
                foreach (var t in new[] { wholeBody, wholeInk, wholeBand }) t.GetComponent<MeshFilter>().sharedMesh = cubeMesh;
            wholeKey = Vector3.zero;
        }

        void DestroyStrips()
        {
            foreach (var p in pieces)
            {
                if (p.bodyMesh != null) Destroy(p.bodyMesh);
                if (p.bandMesh != null) Destroy(p.bandMesh);
                if (p.inkMesh != null) Destroy(p.inkMesh);
            }
            if (wholeBodyMesh != null) Destroy(wholeBodyMesh);
            if (wholeBandMesh != null) Destroy(wholeBandMesh);
            if (wholeInkMesh != null) Destroy(wholeInkMesh);
        }
    }
}
