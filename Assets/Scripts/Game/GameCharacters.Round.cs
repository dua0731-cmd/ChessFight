using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ChessFight.Network;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.Game
{
    // R1135: a finer shape for the few pieces that stand large on the screen (the lobby's front row, the codex, the name
    // screen); a match's pieces keep Smooth()'s.
    //   shading   Smooth() asks at every corner which faces lie within an angle of its own, so two faces side by side can
    //             end up with different normals along the edge they share: seen large, squares of light stood on the round
    //             skirts. Here every edge is either smooth or crisp, and a corner shares its normal with all the faces it
    //             reaches without crossing a crisp edge. An edge that runs along the body (a facet of the turned wood) is
    //             smooth, one that runs round it (a rim, a collar) crisp from CrispAngle on, and all the way round once a
    //             part of it is. Hands and feet, modelled as large flat patches with thin strips between them, take the
    //             mean direction of all the skin around, by distance.
    //   outline   the outline of a head of sixteen sides shows every one of them. Every edge is cut in two and its middle
    //             lifted onto the curve the normals at its ends describe; along a crisp edge onto the curve that edge runs
    //             in, so both its sides move together. Flat faces and straight edges do not move. What is painted on (eyes,
    //             glints, cheeks) lies a hair over the skin and is moved out by as much as the skin there can have been.
    //   eyes      modelled in two or three flat facets, one of which shone white as a whole: each painted part is shaded as
    //             one low dome, so the shine on an eye is a spot that travels over it.
    // It takes some tenths of a second a piece: RoundAhead works the six out on another thread, one after another, before
    // anyone asks for them.
    public static partial class GameCharacters
    {
        static readonly Dictionary<Mesh, Mesh> roundOf = new Dictionary<Mesh, Mesh>();
        static readonly Queue<PieceKind> ahead = new Queue<PieceKind>();
        static Mesh makingOf;
        static Task<Rounder> making;

        /// <summary>The skinned pieces under it given that shape, now.</summary>
        public static void Round(GameObject body)
        {
            if (body == null || !(On && shown && GameGfx.Upgrade)) return;
            foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var flat = r.sharedMesh;
                if (flat == null || !Striped(r)) continue;
                if (flatOf.TryGetValue(flat, out var own)) flat = own;
                if (!roundOf.TryGetValue(flat, out var round))
                {
                    if (makingOf == flat) { making.Wait(); Finish(); }
                    else Keep(flat, Work(new Rounder(flat, r.bones)));
                    roundOf.TryGetValue(flat, out round);
                }
                if (round == null) continue;   // the sweep makes it smooth, as in a match
                seen.Add(r.GetInstanceID());
                r.sharedMesh = round;
            }
        }

        /// <summary>The menus' pieces worked out in the background, for the moment they are shown.</summary>
        public static void RoundAhead()
        {
            if (!(On && shown && GameGfx.Upgrade) || ahead.Count > 0) return;
            foreach (PieceKind kind in Enum.GetValues(typeof(PieceKind))) ahead.Enqueue(kind);
        }

        // A frame of the background work: takes in what is done, begins the next.
        static void TickAhead()
        {
            if (making != null) { if (making.IsCompleted) Finish(); return; }
            if (ahead.Count == 0) return;
            var prefab = Resources.Load<GameObject>("MenuPieces/" + ahead.Dequeue());
            var r = prefab != null ? prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (r == null || r.sharedMesh == null || !Striped(r) || roundOf.ContainsKey(r.sharedMesh)) return;
            var work = new Rounder(r.sharedMesh, r.bones);
            makingOf = r.sharedMesh;
            making = Task.Run(() => Work(work));
        }

        static bool Striped(Renderer r) => Wears(r) && r.sharedMaterial != null && r.sharedMaterial.GetFloat("_Stripes") > .5f;

        static Rounder Work(Rounder rounder)
        {
            try { rounder.Work(); return rounder; }
            catch (Exception e) { Debug.LogException(e); return null; }
        }

        static void Finish()
        {
            var flat = makingOf;
            var done = making.Result;
            makingOf = null;
            making = null;
            if (flat != null) Keep(flat, done);
        }

        static void Keep(Mesh flat, Rounder done)
        {
            var round = done?.Make();
            roundOf[flat] = round;
            if (round == null) return;
            round.name = flat.name + " (round)";
            round.hideFlags = HideFlags.DontSave;
            flatOf[round] = flat;
        }

        sealed class Rounder
        {
            const float CrispAngle = 28f, CrispIfJoined = 22f, FacetAngle = 40f, LimbAngle = 50f, PaintAngle = 30f;
            const float LimbReach = .2f;    // of a hand's or a foot's size: how far its skin is averaged
            const float Dome = .62f, CheekDome = .16f;   // how far a painted part's normal leans out at its rim
            const float BeadSize = .1f, BeadAngle = 62f; // a part of the body this small is a bead: round all over
            const int Body = 0, Limb = 1, Paint = 2;

            // An edge between two spots: on each side the corner at its lower spot and the one at its higher.
            struct Edge { public int Low0, High0, Low1, High1, Sides; public bool Crisp, Round, Weak; }

            readonly Vector3[] at;
            readonly Vector2[] uv;
            readonly BoneWeight[] weights;
            readonly Matrix4x4[] poses;
            readonly int[] corner;               // three to a face: the vertex
            readonly int[] starts;               // where each submesh's corners begin
            readonly float size;
            readonly string[] bones;
            int[] part, spot;                    // of each vertex: what it is of; its place, one number for all that lie there
            bool[] cheek;
            int[] whole;                         // the spots that hang together (union-find)
            Vector3[] axis;                      // each bone's own way along the body: up, for the arms along the arm
            Vector3[] face;                      // each face's direction
            float[] area;
            readonly List<Edge> edges = new List<Edge>();
            readonly Dictionary<long, int> edgeAt = new Dictionary<long, int>();
            int[] group;                         // corners that share a normal (union-find)
            Vector3[] normal;                    // by group
            readonly Dictionary<int, Vector3> ways = new Dictionary<int, Vector3>();        // which way each part looks
            readonly float[] share = new float[8];
            readonly int[] bone = new int[8];
            // what comes out
            readonly List<Vector3> points = new List<Vector3>(), facing = new List<Vector3>();
            readonly List<Vector2> colour = new List<Vector2>();
            readonly List<BoneWeight> hold = new List<BoneWeight>();
            readonly List<List<int>> parts = new List<List<int>>();

            /// <summary>Reads the mesh (the main thread); the rest needs no engine until Make().</summary>
            public Rounder(Mesh source, Transform[] bones)
            {
                at = source.vertices;
                uv = source.uv;
                weights = source.boneWeights;
                poses = source.bindposes;
                size = Mathf.Max(1e-6f, source.bounds.size.magnitude);
                starts = new int[source.subMeshCount + 1];
                var all = new List<int>();
                for (int s = 0; s < source.subMeshCount; s++) { starts[s] = all.Count; all.AddRange(source.GetTriangles(s)); }
                starts[source.subMeshCount] = all.Count;
                corner = all.ToArray();
                this.bones = new string[bones.Length];
                for (int b = 0; b < bones.Length; b++) this.bones[b] = bones[b] != null ? bones[b].name : "";
            }

            public void Work()
            {
                Places();
                Axes();
                Faces();
                Edges();
                Join();
                Groups();
                for (int limb = 0; limb < 4; limb++) Limbs(limb);
                Painted();
                Cut();
            }

            /// <summary>The finished mesh (the main thread).</summary>
            public Mesh Make()
            {
                var mesh = new Mesh();
                if (points.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetNormals(facing);
                mesh.SetUVs(0, colour);
                mesh.boneWeights = hold.ToArray();
                mesh.bindposes = poses;
                mesh.subMeshCount = parts.Count;
                for (int s = 0; s < parts.Count; s++) mesh.SetTriangles(parts[s], s);
                mesh.RecalculateBounds();
                return mesh;
            }

            void Places()
            {
                part = new int[at.Length];
                spot = new int[at.Length];
                cheek = new bool[at.Length];
                var places = new Dictionary<(Vector3Int, bool), int>(at.Length);
                float grid = 1e4f / size;
                for (int i = 0; i < at.Length; i++)
                {
                    int stripe = Mathf.FloorToInt(Mathf.Clamp01(uv[i].x) * 7.999f);
                    part[i] = stripe == 1 ? Limb : stripe >= 2 && stripe <= 5 ? Paint : Body;
                    cheek[i] = stripe == 4;
                    var key = (Vector3Int.RoundToInt(at[i] * grid), part[i] == Paint);
                    if (!places.TryGetValue(key, out spot[i])) places[key] = spot[i] = places.Count;
                }
                whole = new int[places.Count];
                for (int s = 0; s < whole.Length; s++) whole[s] = s;
            }

            void Axes()
            {
                Vector3 Place(string end, Vector3 otherwise)
                {
                    for (int b = 0; b < bones.Length && b < poses.Length; b++) if (bones[b].EndsWith(end)) return poses[b].inverse.GetColumn(3);
                    return otherwise;
                }
                Vector3 hips = Place("Hips", Vector3.zero), up = Unit(Place("Head", hips + Vector3.up) - hips);
                axis = new Vector3[bones.Length];
                for (int b = 0; b < axis.Length; b++)
                {
                    string side = bones[b].Contains("Left") ? "Left" : "Right";
                    axis[b] = bones[b].EndsWith("Arm") ? Unit(Place(side + "Hand", up) - Place(side + "Arm", Vector3.zero)) : up;
                }
            }

            void Faces()
            {
                face = new Vector3[corner.Length / 3];
                area = new float[face.Length];
                for (int f = 0; f < face.Length; f++)
                {
                    Vector3 a = at[corner[f * 3]] / size, b = at[corner[f * 3 + 1]] / size, c = at[corner[f * 3 + 2]] / size;
                    var cross = Vector3.Cross(b - a, c - a);
                    area[f] = cross.magnitude;
                    face[f] = Unit(cross);
                }
            }

            static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

            void Edges()
            {
                for (int c = 0; c < corner.Length; c++)
                {
                    int low = c, high = c % 3 == 2 ? c - 2 : c + 1;
                    int a = spot[corner[low]], b = spot[corner[high]];
                    if (a == b) continue;
                    if (a > b) (low, high) = (high, low);
                    long key = Key(a, b);
                    if (!edgeAt.TryGetValue(key, out int e)) { edgeAt[key] = edges.Count; edges.Add(new Edge { Low0 = low, High0 = high, Sides = 1 }); continue; }
                    var edge = edges[e];
                    if (++edge.Sides == 2) { edge.Low1 = low; edge.High1 = high; }
                    edges[e] = edge;
                }
                foreach (var edge in edges) whole[Piece(spot[corner[edge.Low0]])] = Piece(spot[corner[edge.High0]]);
                var bead = new Dictionary<int, Bounds>();
                foreach (int v in corner)
                {
                    int of = Piece(spot[v]);
                    if (!bead.TryGetValue(of, out var box)) box = new Bounds(at[v], Vector3.zero);
                    box.Encapsulate(at[v]);
                    bead[of] = box;
                }
                for (int e = 0; e < edges.Count; e++)
                {
                    var edge = edges[e];
                    if (edge.Sides != 2) { edge.Crisp = true; edges[e] = edge; continue; }
                    Vector3 one = face[edge.Low0 / 3], other = face[edge.Low1 / 3];
                    float angle = one == Vector3.zero || other == Vector3.zero ? 0f : Vector3.Angle(one, other);
                    int v = corner[edge.Low0];
                    if (part[v] == Body && bead[Piece(spot[v])].size.magnitude < size * BeadSize) edge.Crisp = angle > BeadAngle;
                    else if (part[v] == Body)
                    {
                        var way = Unit(at[corner[edge.High0]] - at[v]);
                        bool along = Mathf.Abs(Vector3.Dot(way, axis[weights[v].boneIndex0])) > .5f;
                        edge.Round = !along;
                        edge.Crisp = angle > (along ? FacetAngle : CrispAngle);
                        edge.Weak = !along && !edge.Crisp && angle > CrispIfJoined;
                    }
                    else edge.Crisp = angle > (part[v] == Limb ? LimbAngle : PaintAngle);
                    edges[e] = edge;
                }
            }

            // A rim is one rim all the way round: an edge that is nearly crisp enough follows the crisp one it runs on from.
            void Join()
            {
                var weak = new Dictionary<int, List<int>>();
                void Note(int place, int e)
                {
                    if (!weak.TryGetValue(place, out var list)) weak[place] = list = new List<int>(4);
                    list.Add(e);
                }
                var next = new Queue<int>();
                for (int e = 0; e < edges.Count; e++)
                {
                    var edge = edges[e];
                    if (edge.Weak) { Note(spot[corner[edge.Low0]], e); Note(spot[corner[edge.High0]], e); }
                    else if (edge.Crisp && edge.Round) next.Enqueue(e);
                }
                while (next.Count > 0)
                {
                    var from = edges[next.Dequeue()];
                    var way = Unit(at[corner[from.High0]] - at[corner[from.Low0]]);
                    for (int end = 0; end < 2; end++)
                    {
                        if (!weak.TryGetValue(spot[corner[end == 0 ? from.Low0 : from.High0]], out var list)) continue;
                        foreach (int e in list)
                        {
                            var edge = edges[e];
                            if (!edge.Weak || Mathf.Abs(Vector3.Dot(way, Unit(at[corner[edge.High0]] - at[corner[edge.Low0]]))) < .8f) continue;
                            edge.Weak = false;
                            edge.Crisp = true;
                            edges[e] = edge;
                            next.Enqueue(e);
                        }
                    }
                }
            }

            int Root(int c)
            {
                while (group[c] != c) c = group[c] = group[group[c]];
                return c;
            }

            void Groups()
            {
                group = new int[corner.Length];
                for (int c = 0; c < group.Length; c++) group[c] = c;
                foreach (var edge in edges)
                {
                    if (edge.Crisp) continue;
                    group[Root(edge.Low0)] = Root(edge.Low1);
                    group[Root(edge.High0)] = Root(edge.High1);
                }
                normal = new Vector3[corner.Length];
                for (int c = 0; c < corner.Length; c++)
                {
                    int a = c % 3 == 2 ? c - 2 : c + 1, b = c % 3 == 0 ? c + 2 : c - 1;
                    Vector3 to = Unit(at[corner[a]] - at[corner[c]]), and = Unit(at[corner[b]] - at[corner[c]]);
                    normal[Root(c)] += face[c / 3] * Mathf.Acos(Mathf.Clamp(Vector3.Dot(to, and), -1f, 1f));
                }
                for (int c = 0; c < corner.Length; c++) if (group[c] == c) normal[c] = Unit(normal[c]);
            }

            // One hand or foot: every normal the mean of the skin around it that looks roughly its way.
            void Limbs(int limb)
            {
                bool Of(int c)
                {
                    int v = corner[c];
                    if (part[v] != Limb) return false;
                    string name = bones[weights[v].boneIndex0];
                    return (name.Contains("Left") ? 0 : 1) + (name.Contains("Foot") || name.Contains("Toe") || name.Contains("Leg") ? 2 : 0) == limb;
                }
                Vector3 low = Vector3.one * float.MaxValue, high = -low;
                var faces = new List<int>();
                for (int f = 0; f < face.Length; f++)
                {
                    if (!Of(f * 3)) continue;
                    faces.Add(f);
                    for (int k = 0; k < 3; k++) { low = Vector3.Min(low, at[corner[f * 3 + k]]); high = Vector3.Max(high, at[corner[f * 3 + k]]); }
                }
                if (faces.Count == 0) return;
                var box = high - low;
                float reach = Mathf.Max(box.x, Mathf.Max(box.y, box.z)) * LimbReach, cell = reach * .5f;
                var cells = new Dictionary<Vector3Int, (Vector3 way, Vector3 where, float much)>();
                foreach (int f in faces)
                {
                    var middle = (at[corner[f * 3]] + at[corner[f * 3 + 1]] + at[corner[f * 3 + 2]]) / 3f;
                    var key = Vector3Int.RoundToInt(middle / cell);
                    cells.TryGetValue(key, out var have);
                    cells[key] = (have.way + face[f] * area[f], have.where + middle * area[f], have.much + area[f]);
                }
                var done = new HashSet<int>();
                float narrow = -.5f / (reach * reach);
                foreach (int f in faces)
                    for (int k = 0; k < 3; k++)
                    {
                        int root = Root(f * 3 + k);
                        if (!done.Add(root)) continue;
                        Vector3 here = at[corner[f * 3 + k]], own = normal[root], sum = Vector3.zero;
                        foreach (var skin in cells.Values)
                        {
                            if (skin.much <= 0f || Vector3.Dot(skin.way, own) < .3f * skin.way.magnitude) continue;
                            sum += skin.way * Mathf.Exp((skin.where / skin.much - here).sqrMagnitude * narrow);
                        }
                        var mean = Unit(sum);
                        if (mean != Vector3.zero) normal[root] = mean;
                    }
            }

            int Piece(int s)
            {
                while (whole[s] != s) s = whole[s] = whole[whole[s]];
                return s;
            }

            // What hangs together of the painted parts is one: an eye, its glint, a cheek.
            void Painted()
            {
                var middle = new Dictionary<int, (Vector3 where, float much)>();
                for (int f = 0; f < face.Length; f++)
                {
                    int v = corner[f * 3];
                    if (part[v] != Paint) continue;
                    int of = Piece(spot[v]);
                    ways.TryGetValue(of, out var way);
                    ways[of] = way + face[f] * area[f];
                    middle.TryGetValue(of, out var have);
                    middle[of] = (have.where + (at[v] + at[corner[f * 3 + 1]] + at[corner[f * 3 + 2]]) / 3f * area[f], have.much + area[f]);
                }
                foreach (int of in new List<int>(ways.Keys)) ways[of] = Unit(ways[of]);
                Vector3 Off(int c, int of)
                {
                    var (where, much) = middle[of];
                    if (much <= 0f) return Vector3.zero;
                    var off = at[corner[c]] - where / much;
                    return off - ways[of] * Vector3.Dot(off, ways[of]);
                }
                var reach = new Dictionary<int, float>();
                for (int c = 0; c < corner.Length; c++)
                {
                    if (part[corner[c]] != Paint) continue;
                    int of = Piece(spot[corner[c]]);
                    reach.TryGetValue(of, out float far);
                    reach[of] = Mathf.Max(far, Off(c, of).magnitude);
                }
                for (int c = 0; c < corner.Length; c++)
                {
                    if (part[corner[c]] != Paint) continue;
                    int of = Piece(spot[corner[c]]);
                    if (ways[of] == Vector3.zero || reach[of] <= 0f) continue;
                    normal[Root(c)] = Unit(ways[of] + Off(c, of) * ((cheek[corner[c]] ? CheekDome : Dome) / reach[of]));
                }
            }

            // How far the middle of an edge lies off its straight line.
            Vector3 Lift(Edge edge)
            {
                Vector3 along = at[corner[edge.High0]] - at[corner[edge.Low0]];
                bool both = edge.Sides == 2;
                Vector3 a0 = normal[Root(edge.Low0)], b0 = normal[Root(edge.High0)];
                Vector3 a1 = both ? normal[Root(edge.Low1)] : a0, b1 = both ? normal[Root(edge.High1)] : b0;
                return (Along(along, a0, a1) - Along(along, b0, b1)) * .125f;
            }

            // The way the surface runs at one end of an edge, as long as the edge is seen from it: on a smooth place the edge
            // laid into the surface, on a crisp one the line where its two sides cut.
            static Vector3 Along(Vector3 edge, Vector3 one, Vector3 other)
            {
                if (Vector3.Dot(one, other) > .99f)
                {
                    var up = Unit(one + other);
                    return edge - up * Vector3.Dot(edge, up);
                }
                var cut = Unit(Vector3.Cross(one, other));
                return cut * Vector3.Dot(edge, cut);
            }

            // Every face cut in four; what is painted on is fine enough as it is and only moves out.
            void Cut()
            {
                var lift = new Vector3[edges.Count];
                for (int e = 0; e < lift.Length; e++) if (part[corner[edges[e].Low0]] != Paint) lift[e] = Lift(edges[e]);
                Bounds where = default;
                bool any = false;
                foreach (int v in corner)
                {
                    if (part[v] != Paint) continue;
                    if (!any) where = new Bounds(at[v], Vector3.zero);
                    any = true;
                    where.Encapsulate(at[v]);
                }
                float came = 0f;   // how far the skin under the painted parts came out at most
                if (any)
                {
                    where.Expand(where.size.magnitude * .1f);
                    for (int e = 0; e < lift.Length; e++)
                        if (where.Contains((at[corner[edges[e].Low0]] + at[corner[edges[e].High0]]) * .5f)) came = Mathf.Max(came, lift[e].magnitude);
                }

                var known = new Dictionary<long, int>(at.Length * 2);
                int Corner(int c)
                {
                    int v = corner[c], root = Root(c);
                    long key = ((long)root << 32) | (uint)v;
                    if (known.TryGetValue(key, out int i)) return i;
                    known[key] = i = points.Count;
                    points.Add(part[v] == Paint ? at[v] + ways[Piece(spot[v])] * (came * 1.3f) : at[v]);
                    facing.Add(normal[root]);
                    colour.Add(uv[v]);
                    hold.Add(weights[v]);
                    return i;
                }
                var middles = new Dictionary<long, int>(at.Length * 2);
                int Middle(int c, int d, int i, int j)
                {
                    long key = Key(i, j);
                    if (middles.TryGetValue(key, out int m)) return m;
                    middles[key] = m = points.Count;
                    int v = corner[c], w = corner[d];
                    var middle = (at[v] + at[w]) * .5f;
                    if (spot[v] != spot[w]) middle += lift[edgeAt[Key(spot[v], spot[w])]];
                    points.Add(middle);
                    var up = Unit(facing[i] + facing[j]);
                    facing.Add(up != Vector3.zero ? up : facing[i]);
                    colour.Add((uv[v] + uv[w]) * .5f);
                    hold.Add(Between(weights[v], weights[w]));
                    return m;
                }
                for (int s = 0; s + 1 < starts.Length; s++)
                {
                    var finer = new List<int>((starts[s + 1] - starts[s]) * 4);
                    for (int c = starts[s]; c + 2 < starts[s + 1]; c += 3)
                    {
                        int a = Corner(c), b = Corner(c + 1), d = Corner(c + 2);
                        if (part[corner[c]] == Paint) { finer.Add(a); finer.Add(b); finer.Add(d); continue; }
                        int ab = Middle(c, c + 1, a, b), bd = Middle(c + 1, c + 2, b, d), da = Middle(c + 2, c, d, a);
                        finer.Add(a); finer.Add(ab); finer.Add(da);
                        finer.Add(ab); finer.Add(b); finer.Add(bd);
                        finer.Add(da); finer.Add(bd); finer.Add(d);
                        finer.Add(ab); finer.Add(bd); finer.Add(da);
                    }
                    parts.Add(finer);
                }
            }

            // Halfway between two corners' hold on the bones: the four strongest.
            BoneWeight Between(BoneWeight a, BoneWeight b)
            {
                for (int i = 0; i < 8; i++) { share[i] = 0f; bone[i] = 0; }
                int n = 0;
                void Add(int index, float weight)
                {
                    if (weight <= 0f) return;
                    for (int i = 0; i < n; i++) if (bone[i] == index) { share[i] += weight; return; }
                    bone[n] = index;
                    share[n++] = weight;
                }
                Add(a.boneIndex0, a.weight0); Add(a.boneIndex1, a.weight1); Add(a.boneIndex2, a.weight2); Add(a.boneIndex3, a.weight3);
                Add(b.boneIndex0, b.weight0); Add(b.boneIndex1, b.weight1); Add(b.boneIndex2, b.weight2); Add(b.boneIndex3, b.weight3);
                for (int i = 0; i < Mathf.Min(4, n); i++)
                    for (int j = i + 1; j < n; j++)
                        if (share[j] > share[i]) { (share[i], share[j]) = (share[j], share[i]); (bone[i], bone[j]) = (bone[j], bone[i]); }
                float all = share[0] + share[1] + share[2] + share[3];
                if (all <= 0f) return a;
                return new BoneWeight
                {
                    boneIndex0 = bone[0], weight0 = share[0] / all, boneIndex1 = bone[1], weight1 = share[1] / all,
                    boneIndex2 = bone[2], weight2 = share[2] / all, boneIndex3 = bone[3], weight3 = share[3] / all
                };
            }
        }
    }
}
