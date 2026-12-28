using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // R1178: a court's floor, laid in the section's own stone over whatever floors stand in it (SectionCourt). The mini-games'
    // floors differ - a moat across it (C), a chasm (B), basins (J), one board from wall to wall (A), an aisle level with the
    // stations or 0.4 m under them - so it is not modelled: it is laid here from the games' own floor bodies. Every slab's
    // top is its body's top, less a few millimetres so that what a game draws on its floor stays over it.
    //
    // A floor is slabs over a bed of mortar (each slab a piece of its own with worn edges, its own shade), a course round
    // its edge where the look has one, curb stones where it ends higher than what is beside it, walls down into a hole, and
    // the runner up the middle. One mesh a material, no collider, laid once for a game.
    internal sealed class SectionCourtFloor
    {
        public struct Patch
        {
            public float x0, x1, z0, z1, y0, y1;            // y0 at z0, y1 at z1 (a ramp), else the same

            public Patch(float x0, float x1, float z0, float z1, float y) : this(x0, x1, z0, z1, y, y) { }

            public Patch(float x0, float x1, float z0, float z1, float y0, float y1)
            {
                this.x0 = x0; this.x1 = x1; this.z0 = z0; this.z1 = z1; this.y0 = y0; this.y1 = y1;
            }

            public bool Ramp => Mathf.Abs(y1 - y0) > .01f;
            public float At(float z) => Ramp ? Mathf.Lerp(y0, y1, Mathf.InverseLerp(z0, z1, z)) : y0;
            public bool Holds(float x, float z) => x > x0 && x < x1 && z > z0 && z < z1;
        }

        const float Under = .004f;                          // a slab's top under its body's top
        const float Same = .02f;                            // floors this near in height are level
        const float Step = .08f;                            // an edge no higher than this gets no curb (a ramp's top)
        const float Foot = .1f;                             // a passage's mortar goes on in under the walls: their lowest stones are rounded off

        // What a stone has to say in its vertex colour, which two of the floors' materials read, each its own way. To the
        // carriage yard's (RcyTintLit multiplies its colour by it): how light the stone is. To the garden's (Garden
        // Weathered): its own tint, its grime, the water's streaks; white is all dirt and moss there. The others leave it
        // alone.
        readonly struct Face
        {
            readonly float light, tint, grime, streaks;

            public Face(float light, float tint, float grime, float streaks = 0f)
            {
                this.light = light;
                this.tint = tint;
                this.grime = grime;
                this.streaks = streaks;
            }

            public Face Edge => new Face(light * .93f, tint, .5f);
            public Color Colour(bool weathered) => weathered ? new Color(tint, grime, 0f, streaks) : new Color(light, light, light, 1f);
        }

        // One stone in six is darker, as in the carriage yard.
        Face Stone(float darkest, float grime, float streaks = 0f)
        {
            float light = random.NextDouble() < .17 ? Mathf.Lerp(darkest, .9f, (float)random.NextDouble()) : Mathf.Lerp(.95f, 1f, (float)random.NextDouble());
            return new Face(light, (float)random.NextDouble(), grime, streaks);
        }

        sealed class Sheet
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Face> c = new List<Face>();
            public readonly List<int> t = new List<int>();
        }

        readonly SectionCourtKit.Floor look;
        readonly List<Patch> patches;
        readonly Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>();
        readonly System.Random random;
        readonly bool pits;

        SectionCourtFloor(SectionCourtKit.Floor look, List<Patch> patches, bool pits, int seed)
        {
            this.look = look;
            this.patches = patches;
            this.pits = pits;
            random = new System.Random(seed);
        }

        // carpets: the runner's stretches of the way (z from, z to); none: no runner. pits: a hole between the floors gets
        // walls (C's moat; B's chasm and J's basins have their own).
        public static Transform Lay(Transform court, SectionCourtKit.Floor look, List<Patch> patches, List<Vector2> carpets, bool pits)
        {
            var root = SectionCourtKit.Group(court, "Floor");
            if (look == null || look.stones == null || look.stones.Length == 0 || patches.Count == 0) return root;
            var floor = new SectionCourtFloor(look, patches, pits, 1178);
            foreach (var patch in patches)
            {
                if (floor.Covered(patch)) continue;
                floor.Slabs(patch);
                floor.Edges(patch);
            }
            if (!string.IsNullOrEmpty(look.carpet))
                foreach (var stretch in carpets) floor.Carpet(stretch.x, stretch.y);
            floor.Make(root, "Court floor ");
            return root;
        }

        // R1192: the floor of a passage from a court into the next course (SectionPassage), in the court's frame, |x| < half:
        // the court's own from z0 to z1, its joints going on from the court's; from z1 to z2 a chessboard of the two; from z2
        // on the next course's. (The carpets are models.)
        public static Transform Passage(Transform root, SectionCourtKit.Floor from, SectionCourtKit.Floor to, float half, float z0, float z1, float z2, float z3)
        {
            var parent = SectionCourtKit.Group(root, "Floor");
            var board = new Patch(-half, half, z1, z2, 0f);
            for (int next = 0; next < 2; next++)
            {
                var look = next == 0 ? from : to;
                if (look == null || look.stones == null || look.stones.Length == 0) continue;
                float end = look.end > 0f ? look.end : z3;
                var own = next == 0 ? new Patch(-half, half, z0, z1, 0f) : new Patch(-half, half, z2, end, 0f);
                var floor = new SectionCourtFloor(look, new List<Patch> { own }, false, 1191 + next);
                // (a course whose floor is one picture, the wardrobe's, has its last bay's in its model: only its squares are laid)
                if (look.pattern != "model") floor.Framed(own, next != 0, next == 0);
                // The chessboard's mortar lies lower than its neighbours' and goes in under both: the two courses' lie at different
                // depths, and one looks in between them.
                if (next == 0)
                    floor.Bed(new Patch(-half - Foot, half + Foot, z1 - Foot, z2 + Foot, Mathf.Min(0f, look.sink - (to != null ? to.sink : 0f)) - .003f));
                // squares as near to a metre as the board allows; the court's lies in its corner at the walls' foot
                int across = Mathf.RoundToInt(half * 2f), along = Mathf.Max(1, Mathf.RoundToInt((z2 - z1) * across / (half * 2f)));
                for (int i = 0; i < across; i++)
                    for (int j = 0; j < along; j++)
                        if (((i + j) & 1) == next)
                            floor.Slab(string.IsNullOrEmpty(look.board) ? look.stones[floor.random.Next(look.stones.Length)] : look.board,
                                       Rect(Mathf.Lerp(-half, half, i / (float)across), Mathf.Lerp(-half, half, (i + 1f) / across),
                                            Mathf.Lerp(z1, z2, j / (float)along), Mathf.Lerp(z1, z2, (j + 1f) / along)), board);
                floor.Make(parent, "Passage floor ");
            }
            return parent;
        }

        // Slabs over their bed, with the look's course along the sides and, where it is wanted, across the two ends.
        void Framed(Patch p, bool south, bool north)
        {
            float b = string.IsNullOrEmpty(look.border) ? 0f : look.borderWidth, d = Mathf.Max(.2f, look.slab.Length > 1 ? look.slab[1] : 1f);
            Bed(new Patch(p.x0 - Foot, p.x1 + Foot, p.z0, p.z1, p.y0));
            var inner = new Patch(p.x0 + b, p.x1 - b, p.z0 + (south ? b : 0f), p.z1 - (north ? b : 0f), p.y0);
            if (b > 0f) Course(p, inner, look.border, d);
            if (look.pattern == "diagonal") Diagonal(inner, look.slab[0]);
            else Rows(inner, Mathf.Max(.2f, look.slab[0]), d);
        }

        // One mesh a material.
        void Make(Transform root, string title)
        {
            foreach (var pair in sheets)
            {
                var material = SectionCourtKit.Resource(pair.Key);
                if (material == null || pair.Value.t.Count == 0) continue;
                var mesh = new Mesh { name = title + material.name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(pair.Value.v);
                mesh.SetNormals(pair.Value.n);
                mesh.SetUVs(0, pair.Value.uv);
                bool weathered = material.shader != null && material.shader.name == "ChessFight/Garden Weathered";
                mesh.SetColors(pair.Value.c.ConvertAll(face => face.Colour(weathered)));
                mesh.SetTriangles(pair.Value.t, 0);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // Under a higher floor from edge to edge (the aisle under A's dais, or under a raised aisle).
        bool Covered(Patch p)
        {
            foreach (var o in patches)
                if (o.y0 > p.y0 + Same && !o.Ramp && o.x0 <= p.x0 + .01f && o.x1 >= p.x1 - .01f && o.z0 <= p.z0 + .01f && o.z1 >= p.z1 - .01f) return true;
            return false;
        }

        // The floor's height beside a point, or NaN over a hole.
        float Height(float x, float z)
        {
            float best = float.NaN;
            foreach (var o in patches)
                if (o.Holds(x, z) && !(o.At(z) <= best)) best = o.At(z);
            return best;
        }

        // ------------------------------------------------------------------------------------------- slabs
        void Slabs(Patch p)
        {
            float w = Mathf.Max(.2f, look.slab.Length > 0 ? look.slab[0] : 1f), d = Mathf.Max(.2f, look.slab.Length > 1 ? look.slab[1] : w);
            Bed(p);
            var inner = p;
            bool border = !string.IsNullOrEmpty(look.border) && !p.Ramp && p.x1 - p.x0 > 6f && p.z1 - p.z0 > 3f;
            if (border)
            {
                float b = look.borderWidth;
                inner = new Patch(p.x0 + b, p.x1 - b, p.z0 + b, p.z1 - b, p.y0);
                Course(p, inner, look.border, d);
            }
            if (look.pattern == "diagonal") Diagonal(inner, w);
            else Rows(inner, w, d);
        }

        // The mortar the slabs lie in.
        void Bed(Patch p)
        {
            string grout = string.IsNullOrEmpty(look.grout) ? look.stones[0] : look.grout;
            Quad(grout, new Vector3(p.x0, p.y0 - Under - look.sink, p.z0), new Vector3(p.x0, p.y1 - Under - look.sink, p.z1),
                 new Vector3(p.x1, p.y1 - Under - look.sink, p.z1), new Vector3(p.x1, p.y0 - Under - look.sink, p.z0), new Face(.85f, .3f, .7f));
        }

        // A course of long slabs between a floor's edge and its field, on each side where they are apart.
        void Course(Patch p, Patch field, string material, float length)
        {
            float step = Mathf.Max(.8f, length * 1.6f);
            foreach (var z in new[] { new Vector2(p.z0, field.z0), new Vector2(field.z1, p.z1) })
                for (int i = 0, n = Mathf.Max(1, Mathf.RoundToInt((p.x1 - p.x0) / step)); i < n && z.y - z.x > .01f; i++)
                    Slab(material, Rect(Mathf.Lerp(p.x0, p.x1, i / (float)n), Mathf.Lerp(p.x0, p.x1, (i + 1) / (float)n), z.x, z.y), p);
            foreach (var x in new[] { new Vector2(p.x0, field.x0), new Vector2(field.x1, p.x1) })
                for (int i = 0, n = Mathf.Max(1, Mathf.RoundToInt((field.z1 - field.z0) / step)); i < n && x.y - x.x > .01f; i++)
                    Slab(material, Rect(x.x, x.y, Mathf.Lerp(field.z0, field.z1, i / (float)n), Mathf.Lerp(field.z0, field.z1, (i + 1) / (float)n)), p);
        }

        // Rows across the way, laid from the middle of the court out so that both halves match and the floors' joints meet.
        void Rows(Patch p, float w, float d)
        {
            int r0 = Mathf.FloorToInt(p.z0 / d), r1 = Mathf.CeilToInt(p.z1 / d);
            for (int r = r0; r < r1; r++)
            {
                float z0 = Mathf.Max(p.z0, r * d), z1 = Mathf.Min(p.z1, (r + 1) * d);
                if (z1 - z0 < .06f) continue;
                if (look.pattern == "ashlar")
                {
                    // slabs of every length, no joint near the one in the row before
                    float x = p.x0 - (float)random.NextDouble() * w * .8f;
                    while (x < p.x1)
                    {
                        float next = x + w * (.62f + .8f * (float)random.NextDouble());
                        Row(p, x, p.x1 - next < w * .3f ? p.x1 : next, z0, z1, random.Next(look.stones.Length));
                        x = p.x1 - next < w * .3f ? p.x1 : next;
                    }
                    continue;
                }
                float shift = look.pattern == "running" && (r & 1) != 0 ? w * .5f : 0f;
                int c0 = Mathf.FloorToInt((p.x0 - shift) / w), c1 = Mathf.CeilToInt((p.x1 - shift) / w);
                for (int c = c0; c < c1; c++)
                {
                    int kind = look.pattern == "checker" ? ((r + c) & 1) % look.stones.Length : random.Next(look.stones.Length);
                    Row(p, c * w + shift, (c + 1) * w + shift, z0, z1, kind);
                }
            }
        }

        void Row(Patch p, float x0, float x1, float z0, float z1, int kind)
        {
            x0 = Mathf.Max(x0, p.x0);
            x1 = Mathf.Min(x1, p.x1);
            if (x1 - x0 < .06f) return;
            var stones = Stones(p);
            Slab(stones[kind % stones.Length], Rect(x0, x1, z0, z1), p);
        }

        // The slabs of a floor: the teams' raised ones may be laid with another stone (a riding yard's sand) than the way.
        string[] Stones(Patch p) => look.raised != null && look.raised.Length > 0 && Mathf.Max(p.y0, p.y1) > .2f ? look.raised : look.stones;

        // Squares on their corners, two stones by turns.
        void Diagonal(Patch p, float w)
        {
            float h = w * .70711f;
            for (int i = Mathf.FloorToInt(p.x0 / h) - 1; i <= Mathf.CeilToInt(p.x1 / h) + 1; i++)
                for (int j = Mathf.FloorToInt(p.z0 / h) - 1; j <= Mathf.CeilToInt(p.z1 / h) + 1; j++)
                {
                    if (((i + j) & 1) != 0) continue;
                    var middle = new Vector2(i * h, j * h);
                    var square = new List<Vector2> { middle + new Vector2(-h, 0f), middle + new Vector2(0f, h), middle + new Vector2(h, 0f), middle + new Vector2(0f, -h) };
                    var cut = Clip(square, p);
                    if (cut.Count >= 3) Slab(look.stones[(i & 1) % look.stones.Length], cut, p);
                }
        }

        static List<Vector2> Rect(float x0, float x1, float z0, float z1) =>
            new List<Vector2> { new Vector2(x0, z0), new Vector2(x0, z1), new Vector2(x1, z1), new Vector2(x1, z0) };

        static List<Vector2> Clip(List<Vector2> poly, Patch p)
        {
            for (int side = 0; side < 4 && poly.Count > 0; side++)
            {
                var next = new List<Vector2>();
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                    float da = Inside(a, p, side), db = Inside(b, p, side);
                    if (da >= 0f) next.Add(a);
                    if (da >= 0f != db >= 0f) next.Add(Vector2.Lerp(a, b, da / (da - db)));
                }
                poly = next;
            }
            return poly;
        }

        static float Inside(Vector2 v, Patch p, int side) => side == 0 ? v.x - p.x0 : side == 1 ? p.x1 - v.x : side == 2 ? v.y - p.z0 : p.z1 - v.y;

        // One slab: its outline (clockwise from above) drawn in by half a joint, a flat top and worn edges down to the bed.
        void Slab(string material, List<Vector2> outline, Patch p)
        {
            var foot = Inset(outline, look.joint * .5f);
            if (foot == null) return;
            var top = Inset(outline, look.joint * .5f + look.bevel);
            var middle = Vector2.zero;
            foreach (var v in outline) middle += v / outline.Count;
            var shade = Stone(.82f, .06f + .1f * (float)random.NextDouble());
            if (top == null)
            {
                Fan(material, foot, p, 0f, shade);
                return;
            }
            Fan(material, top, p, 0f, shade);
            var worn = shade.Edge;
            for (int i = 0; i < top.Count; i++)
            {
                int j = (i + 1) % top.Count;
                Vector3 a = On(foot[i], p, -look.sink), b = On(top[i], p, 0f), c = On(top[j], p, 0f), e = On(foot[j], p, -look.sink);
                Quad(material, e, c, b, a, worn);
            }
        }

        static Vector3 On(Vector2 v, Patch p, float lift) => new Vector3(v.x, p.At(v.y) - Under + lift, v.y);

        static List<Vector2> Inset(List<Vector2> poly, float by)
        {
            int n = poly.Count;
            var result = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[(i + n - 1) % n], b = poly[i], c = poly[(i + 1) % n];
                Vector2 d1 = (b - a).normalized, d2 = (c - b).normalized;
                // clockwise from above (x right, z up): the inside is on the right of each side
                var n1 = new Vector2(d1.y, -d1.x);
                var n2 = new Vector2(d2.y, -d2.x);
                float k = 1f + Vector2.Dot(n1, n2);
                if (k < .05f) return null;
                result.Add(b + (n1 + n2) * (by / k));
            }
            // drawn in past its own middle: nothing left
            float area = 0f;
            for (int i = 0; i < n; i++) { Vector2 a = result[i], b = result[(i + 1) % n]; area += b.x * a.y - a.x * b.y; }
            return area > .002f ? result : null;
        }

        // ------------------------------------------------------------------------------------------- edges
        // Where a floor ends higher than what is beside it: curb stones down to the lower floor, or a wall down into a hole.
        void Edges(Patch p)
        {
            if (p.Ramp)
            {
                foreach (float side in new[] { p.x0, p.x1 }) RampSide(p, side);
                return;
            }
            float step = Mathf.Max(.5f, look.curbLength);
            // along x (the south and north ends), then along z (the two sides); outward: the way the edge looks
            Edge(p, p.x0, p.x1, step, t => new Vector2(t, p.z0), new Vector2(0f, -1f));
            Edge(p, p.x0, p.x1, step, t => new Vector2(t, p.z1), new Vector2(0f, 1f));
            Edge(p, p.z0, p.z1, step, t => new Vector2(p.x0, t), new Vector2(-1f, 0f));
            Edge(p, p.z0, p.z1, step, t => new Vector2(p.x1, t), new Vector2(1f, 0f));
        }

        void Edge(Patch p, float from, float to, float step, System.Func<float, Vector2> at, Vector2 outward)
        {
            // split where the floor beside it changes
            var cuts = new List<float> { from, to };
            foreach (var o in patches)
                foreach (float c in outward.x != 0f ? new[] { o.z0, o.z1 } : new[] { o.x0, o.x1 })
                    if (c > from + .01f && c < to - .01f && !cuts.Exists(k => Mathf.Abs(k - c) < .01f)) cuts.Add(c);
            cuts.Sort();
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float a = cuts[i], b = cuts[i + 1];
                var probe = at((a + b) * .5f) + outward * .05f;
                float beside = Height(probe.x, probe.y);
                bool hole = float.IsNaN(beside);
                // the court's own walls stand at its rim
                bool rim = Mathf.Abs(probe.x) > 21.9f || probe.y < 0f || probe.y > 35.9f || probe.y > 23.9f && probe.y < 30.1f;
                if (hole && (!pits || rim))
                {
                    // or the game's (B's chasm, J's basins): the slabs' edge reaches down behind them, so that nothing shows between
                    Lip(p, at(a), at(b), outward);
                    continue;
                }
                if (!hole && beside > p.y0 - Step) continue;
                float low = hole ? p.y0 - look.pitDepth : beside - .03f;
                string stone = hole && !string.IsNullOrEmpty(look.pit) ? look.pit : string.IsNullOrEmpty(look.curb) ? look.stones[0] : look.curb;
                // under the slabs, which reach the edge: two faces at one height would flicker
                float top = p.y0 - Under - .006f, height = top - low, course = hole ? .42f : height;
                int rows = Mathf.Max(1, Mathf.RoundToInt(height / course));
                for (int r = 0; r < rows; r++)
                {
                    float y1 = top - height * r / rows, y0 = top - height * (r + 1) / rows;
                    int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / step));
                    bool half = (r & 1) != 0 && n > 1;
                    for (int k = half ? -1 : 0; k < n; k++)
                    {
                        float s0 = Mathf.Max(a, Mathf.Lerp(a, b, (k + (half ? .5f : 0f)) / n)), s1 = Mathf.Min(b, Mathf.LerpUnclamped(a, b, (k + 1 + (half ? .5f : 0f)) / n));
                        if (s1 - s0 > .05f) CurbStone(stone, at(s0), at(s1), outward, y0, y1);
                    }
                }
            }
        }

        // The end of the bed and the slabs where another thing's wall begins: a face from their tops down a little way.
        void Lip(Patch p, Vector2 a, Vector2 b, Vector2 outward)
        {
            var along = b - a;
            if (outward.x * along.y - outward.y * along.x < 0f) (a, b) = (b, a);
            float y1 = p.y0 - Under - .001f, y0 = y1 - .3f;
            Quad(string.IsNullOrEmpty(look.border) ? look.stones[0] : look.border, new Vector3(a.x, y0, a.y), new Vector3(a.x, y1, a.y), new Vector3(b.x, y1, b.y), new Vector3(b.x, y0, b.y), new Face(.95f, .4f, .3f));
        }

        // One stone of an edge, its face on the floor's edge, its arris rounded in two.
        void CurbStone(string material, Vector2 a, Vector2 b, Vector2 outward, float y0, float y1)
        {
            float j = look.joint * .5f, r = Mathf.Min(.03f, (y1 - y0) * .2f);
            var along = (b - a).normalized;
            a += along * j;
            b -= along * j;
            var shade = Stone(.88f, .22f, .25f);
            Vector3 P(Vector2 at, float inward, float y) => new Vector3(at.x - outward.x * inward, y, at.y - outward.y * inward);
            // seen from outside a is on the left, so that every face's front looks outward
            bool swap = outward.x * along.y - outward.y * along.x < 0f;
            if (swap) { var k = a; a = b; b = k; }
            Vector3 a0 = P(a, 0f, y0), b0 = P(b, 0f, y0), a1 = P(a, 0f, y1 - r), b1 = P(b, 0f, y1 - r),
                    a2 = P(a, r * .3f, y1 - r * .3f), b2 = P(b, r * .3f, y1 - r * .3f), a3 = P(a, r, y1), b3 = P(b, r, y1),
                    a4 = P(a, .12f, y1), b4 = P(b, .12f, y1), a5 = P(a, .06f, y0), b5 = P(b, .06f, y0);
            Quad(material, a0, a1, b1, b0, shade, look.curbUv);
            Quad(material, a1, a2, b2, b1, shade, look.curbUv);
            Quad(material, a2, a3, b3, b2, shade, look.curbUv);
            Quad(material, a3, a4, b4, b3, shade, look.curbUv);
            // the joint's two sides, a hair in from the stone's ends: with no joint they would lie in the next edge's face
            var end = new Vector3(along.x, 0f, along.y) * (swap ? -.003f : .003f);
            Quad(material, a5 + end, P(a, .06f, y1 - r) + end, a1 + end, a0 + end, shade, look.curbUv);
            Quad(material, b0 - end, b1 - end, P(b, .06f, y1 - r) - end, b5 - end, shade, look.curbUv);
        }

        void RampSide(Patch p, float x)
        {
            float outward = x <= p.x0 ? -1f : 1f, low = Mathf.Min(p.y0, p.y1) - .03f;
            string stone = string.IsNullOrEmpty(look.curb) ? look.stones[0] : look.curb;
            var shade = new Face(.95f, .5f, .25f, .2f);
            Vector3 a = new Vector3(x, low, p.z0), b = new Vector3(x, p.y0 - Under, p.z0), c = new Vector3(x, p.y1 - Under, p.z1), e = new Vector3(x, low, p.z1);
            if (outward < 0f) Quad(stone, e, c, b, a, shade, look.curbUv);
            else Quad(stone, a, b, c, e, shade, look.curbUv);
        }

        // ------------------------------------------------------------------------------------------- the runner
        // Two centimetres of cloth over the slabs, its border a band of its own; it goes up a ramp with it.
        void Carpet(float from, float to)
        {
            const float thick = .02f;
            var cuts = new List<float> { from, to };
            foreach (var o in patches)
                if (o.x0 < 0f && o.x1 > 0f)
                    foreach (float c in new[] { o.z0, o.z1 })
                        if (c > from + .01f && c < to - .01f && !cuts.Exists(k => Mathf.Abs(k - c) < .01f)) cuts.Add(c);
            cuts.Sort();
            float half = look.carpetHalf, band = string.IsNullOrEmpty(look.carpetEdge) ? 0f : look.carpetEdgeWidth;
            var white = new Face(1f, .5f, 0f);
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float z0 = cuts[i], z1 = cuts[i + 1], y0 = Height(0f, z0 + .01f) + thick, y1 = Height(0f, z1 - .01f) + thick;
                if (float.IsNaN(y0) || float.IsNaN(y1)) continue;
                Strip(look.carpet, -half + band, half - band, z0, z1, y0, y1, white, look.carpetUv);
                if (band > 0f)
                {
                    Strip(look.carpetEdge, -half, -half + band, z0, z1, y0 + .003f, y1 + .003f, white, 1f);
                    Strip(look.carpetEdge, half - band, half, z0, z1, y0 + .003f, y1 + .003f, white, 1f);
                }
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = side * half;
                    Vector3 a = new Vector3(x, y0 - thick, z0), b = new Vector3(x, y0 + .003f, z0), c = new Vector3(x, y1 + .003f, z1), e = new Vector3(x, y1 - thick, z1);
                    string cloth = band > 0f ? look.carpetEdge : look.carpet;
                    if (side < 0f) Quad(cloth, e, c, b, a, white);
                    else Quad(cloth, a, b, c, e, white);
                }
            }
        }

        void Strip(string material, float x0, float x1, float z0, float z1, float y0, float y1, Face c, float uv) =>
            Quad(material, new Vector3(x0, y0, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y0, z0), c, uv);

        // ------------------------------------------------------------------------------------------- the meshes
        Sheet Of(string material)
        {
            if (!sheets.TryGetValue(material, out var sheet)) sheets[material] = sheet = new Sheet();
            return sheet;
        }

        void Fan(string material, List<Vector2> poly, Patch p, float lift, Face shade)
        {
            var s = Of(material);
            int first = s.v.Count;
            var normal = p.Ramp ? new Vector3(0f, p.z1 - p.z0, p.y0 - p.y1).normalized : Vector3.up;
            foreach (var v in poly)
            {
                s.v.Add(On(v, p, lift));
                s.n.Add(normal);
                s.uv.Add(v * look.uv);
                s.c.Add(shade);
            }
            for (int i = 1; i + 1 < poly.Count; i++) { s.t.Add(first); s.t.Add(first + i); s.t.Add(first + i + 1); }
        }

        // a, b, c, d clockwise from in front.
        void Quad(string material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Face shade, float uv = 0f)
        {
            var s = Of(material);
            int first = s.v.Count;
            var normal = Vector3.Cross(b - a, d - a).normalized;
            float k = uv > 0f ? uv : look.uv;
            bool flat = Mathf.Abs(normal.y) > .6f, ends = !flat && Mathf.Abs(normal.z) > Mathf.Abs(normal.x);
            foreach (var v in new[] { a, b, c, d })
            {
                s.v.Add(v);
                s.n.Add(normal);
                s.uv.Add((flat ? new Vector2(v.x, v.z) : ends ? new Vector2(v.x, v.y) : new Vector2(v.z, v.y)) * k);
                s.c.Add(shade);
            }
            s.t.Add(first); s.t.Add(first + 1); s.t.Add(first + 2);
            s.t.Add(first); s.t.Add(first + 2); s.t.Add(first + 3);
        }
    }
}
