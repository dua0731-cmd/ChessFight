using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // R1200 (12-26, the user: "뚫을 때 약간 프레임 드랍이 있었던 거 같아 좀더 가볍게 모습은 그대로인데 해줬으면 좋겠어"): one drawn
    // mesh the eagles break through (CourseEagleBreach). Cutting it was done in the game's own frame, once for every hole,
    // each time the whole mesh read out of Unity, gone through and made again. Now the mesh is read once, its holes are
    // cut out of that copy on another thread, those that have come meanwhile together, and the frame only hands over what
    // is ready. The cut itself is the same one, in the same order, to the last digit: what is seen is what was seen.
    // R1152 (12-27, the bots' test matches): but for a triangle that has nothing in the hole, or no more than a hair (Clip).
    sealed class CourseEagleCut
    {
        /// <summary>How long a mesh's copy is kept for its next hole (s), and how many buffers are kept for the next mesh.</summary>
        const float KeepFor = 3f;
        const int KeepBuffers = 3;
        /// <summary>What a hole takes of a triangle it does not take whole is this wide at least (m), or stays.</summary>
        const float Hair = .03f;
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        static readonly Stack<Work> spare = new Stack<Work>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => spare.Clear();

        readonly MeshRenderer renderer;
        readonly MeshFilter filter;
        readonly List<Vector4[]> waiting = new List<Vector4[]>();
        Work work;
        Task task;
        Mesh read;      // the mesh the copy is of
        Mesh made;      // the last one made here
        float idleAt;

        public CourseEagleCut(MeshRenderer r)
        {
            renderer = r;
            filter = r.GetComponent<MeshFilter>();
        }

        /// <summary>A hole (world planes, outward): what lies inside all of them goes.</summary>
        public void Add(Vector4[] planes) => waiting.Add(planes);
        /// <summary>On another thread now.</summary>
        public bool Running => task != null && !task.IsCompleted;
        /// <summary>Cut, and to be handed over.</summary>
        public bool Ready => task != null && task.IsCompleted;
        public bool Waiting => task == null && waiting.Count > 0;

        /// <summary>The holes waiting go to another thread (the mesh read first, if this copy is not of it).</summary>
        public void Start()
        {
            var mesh = renderer != null && filter != null ? filter.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) { waiting.Clear(); return; }
            if (work == null || read != mesh)
            {
                work ??= spare.Count > 0 ? spare.Pop() : new Work();
                work.Read(mesh);
                read = mesh;
            }
            work.holes.Clear();
            var to = work.toWorld = renderer.transform.localToWorldMatrix;
            foreach (var planes in waiting) work.holes.Add(Local(to, planes));
            waiting.Clear();
            task = Task.Run(work.Cut);
        }

        /// <summary>What was cut onto the renderer. How many of the holes took something of it.</summary>
        public int HandOver(float now)
        {
            var done = task;
            task = null;
            idleAt = now;
            if (done.IsFaulted)
            {
                Debug.LogException(done.Exception);
                work = null;
                return 0;
            }
            if (renderer == null || filter == null || work.took == 0) return 0;
            // (another mesh put there meanwhile: this one is not of it)
            if (filter.sharedMesh != read) { read = null; return 0; }
            var mesh = work.Make(read.name.Replace(" (eagle breach)", "") + " (eagle breach)");
            filter.sharedMesh = mesh;
            if (made != null) UnityEngine.Object.Destroy(made);   // (cut before: its first cut goes)
            made = read = mesh;
            return work.took;
        }

        /// <summary>Its copy let go when no hole has come for a while. True: nothing is left to do for it.</summary>
        public bool Idle(float now)
        {
            if (task != null || waiting.Count > 0) return false;
            if (renderer != null && work != null && now - idleAt < KeepFor) return false;
            if (work != null && spare.Count < KeepBuffers) spare.Push(work);
            work = null;
            read = null;
            return true;
        }

        public void Destroy()
        {
            if (made != null) UnityEngine.Object.Destroy(made);
            made = null;
            waiting.Clear();
        }

        // The planes into the mesh's own frame: its points are not moved.
        static Vector4[] Local(Matrix4x4 toWorld, Vector4[] world)
        {
            // n . (M x) + w = (M^T n) . x + w   (M affine: its linear part's transpose, its move folded into w)
            var local = new Vector4[Mathf.Min(world.Length, 31)];
            Vector3 move = toWorld.GetColumn(3);
            var lin = toWorld.transpose;
            for (int i = 0; i < local.Length; i++)
            {
                var n = new Vector3(world[i].x, world[i].y, world[i].z);
                Vector3 a = lin.MultiplyVector(n);
                // a hair's width counted outside: an edge cut before is not cut again
                local[i] = new Vector4(a.x, a.y, a.z, Vector3.Dot(n, move) + world[i].w + 1e-4f);
            }
            return local;
        }

        // ------------------------------------------------------------------ on another thread

        struct V { public Vector3 p, n; public Vector4 t; public Vector2 uv, uv2; public Color c; }

        static V Lerp(in V a, in V b, float k) => new V
        {
            p = Vector3.Lerp(a.p, b.p, k), n = Vector3.Lerp(a.n, b.n, k), t = Vector4.Lerp(a.t, b.t, k),
            uv = Vector2.Lerp(a.uv, b.uv, k), uv2 = Vector2.Lerp(a.uv2, b.uv2, k), c = Color.Lerp(a.c, b.c, k),
        };

        // A mesh's points and triangles, in arrays that are used again.
        sealed class Shape
        {
            public int count;
            public Vector3[] p = Array.Empty<Vector3>(), n = Array.Empty<Vector3>();
            public Vector4[] t = Array.Empty<Vector4>();
            public Vector2[] uv = Array.Empty<Vector2>(), uv2 = Array.Empty<Vector2>();
            public Color[] c = Array.Empty<Color>();
            public readonly List<int[]> tris = new List<int[]>();
            public readonly List<int> lengths = new List<int>();

            public void Subs(int many)
            {
                while (tris.Count < many) tris.Add(Array.Empty<int>());
                lengths.Clear();
                for (int i = 0; i < many; i++) lengths.Add(0);
            }

            public void Index(int sub, int i)
            {
                int at = lengths[sub];
                var a = tris[sub];
                if (at == a.Length) { Array.Resize(ref a, Mathf.Max(192, at * 2)); tris[sub] = a; }
                a[at] = i;
                lengths[sub] = at + 1;
            }
        }

        sealed class Work
        {
            // as read (the game's thread)
            readonly List<Vector3> readP = new List<Vector3>(), readN = new List<Vector3>();
            readonly List<Vector4> readT = new List<Vector4>();
            readonly List<Vector2> readUv = new List<Vector2>(), readUv2 = new List<Vector2>();
            readonly List<Color> readC = new List<Color>();
            readonly List<List<int>> readTris = new List<List<int>>();
            int subs;
            bool hasN, hasT, hasUv, hasUv2, hasC, fresh;

            public readonly List<Vector4[]> holes = new List<Vector4[]>();
            public Matrix4x4 toWorld;
            /// <summary>How many of the holes took something.</summary>
            public int took;

            Shape shape = new Shape(), next = new Shape();
            int[] codes = Array.Empty<int>(), kept = Array.Empty<int>();
            readonly List<V> poly = new List<V>(12), inside = new List<V>(12), outside = new List<V>(12), pieces = new List<V>(96);
            // to be handed over
            float[] points = Array.Empty<float>();
            ushort[] small = Array.Empty<ushort>();
            int[] large = Array.Empty<int>();
            int stride, indices;
            Bounds bounds;

            public void Read(Mesh mesh)
            {
                mesh.GetVertices(readP);
                mesh.GetNormals(readN);
                mesh.GetTangents(readT);
                mesh.GetUVs(0, readUv);
                mesh.GetUVs(1, readUv2);
                mesh.GetColors(readC);
                int n = readP.Count;
                hasN = readN.Count == n;
                hasT = readT.Count == n;
                hasUv = readUv.Count == n;
                hasUv2 = readUv2.Count == n;
                hasC = readC.Count == n;
                subs = mesh.subMeshCount;
                while (readTris.Count < subs) readTris.Add(new List<int>());
                for (int sm = 0; sm < subs; sm++) mesh.GetTriangles(readTris[sm], sm);
                fresh = true;
            }

            public void Cut()
            {
                took = 0;
                if (fresh) Unpack();
                fresh = false;
                foreach (var planes in holes)
                {
                    if (!Clip(shape, next, planes)) continue;
                    (shape, next) = (next, shape);
                    took++;
                }
                if (took > 0) Pack();
            }

            void Unpack()
            {
                int n = shape.count = readP.Count;
                Room(shape, n, false);
                readP.CopyTo(shape.p);
                if (hasN) readN.CopyTo(shape.n);
                if (hasT) readT.CopyTo(shape.t);
                if (hasUv) readUv.CopyTo(shape.uv);
                if (hasUv2) readUv2.CopyTo(shape.uv2);
                if (hasC) readC.CopyTo(shape.c);
                shape.Subs(subs);
                for (int sm = 0; sm < subs; sm++)
                {
                    var from = readTris[sm];
                    if (shape.tris[sm].Length < from.Count) shape.tris[sm] = new int[from.Count];
                    from.CopyTo(shape.tris[sm]);
                    shape.lengths[sm] = from.Count;
                }
            }

            // Every array of what this mesh has, all as long as the points' own.
            void Room(Shape s, int n, bool keep)
            {
                int to = s.p.Length >= n ? s.p.Length : keep ? Mathf.Max(n, s.p.Length * 3 / 2) : n + n / 8;
                Grow(ref s.p, to, keep);
                if (hasN) Grow(ref s.n, to, keep);
                if (hasT) Grow(ref s.t, to, keep);
                if (hasUv) Grow(ref s.uv, to, keep);
                if (hasUv2) Grow(ref s.uv2, to, keep);
                if (hasC) Grow(ref s.c, to, keep);
            }

            static void Grow<T>(ref T[] a, int to, bool keep)
            {
                if (a.Length >= to) return;
                if (keep) Array.Resize(ref a, to);
                else a = new T[to];
            }

            V Vert(Shape s, int i) => new V
            {
                p = s.p[i], n = hasN ? s.n[i] : Vector3.zero, t = hasT ? s.t[i] : Vector4.zero,
                uv = hasUv ? s.uv[i] : Vector2.zero, uv2 = hasUv2 ? s.uv2[i] : Vector2.zero, c = hasC ? s.c[i] : Color.white,
            };

            // From `s` into `o`: what lies inside all the planes taken out of each triangle; false if nothing was. (PC check
            // 18: the library's typewriter, 6 holes in one frame, 962 ms) each point's planes it is outside of found once; a
            // triangle outside one plane wholly keeps its points. (R1152) So does one that only goes past the hole's corner, or
            // has no more than a hair in it: cut up along the planes all the same, its pieces were cut up by the next hole's
            // again, a step further on - 32 triangles were 3.7 million after 21 holes, and eight eagles out of one spot (160
            // holes in 3 s) took 8 GB.
            bool Clip(Shape s, Shape o, Vector4[] local)
            {
                int planes = local.Length, n = s.count;
                if (codes.Length < n) { codes = new int[n + n / 4]; kept = new int[n + n / 4]; }
                var p = s.p;
                for (int i = 0; i < n; i++)
                {
                    int code = 0;
                    var x = p[i];
                    for (int k = 0; k < planes; k++) if (Out(local[k], x) >= 0f) code |= 1 << k;
                    codes[i] = code;
                }
                bool changed = false;
                for (int sm = 0; sm < s.lengths.Count && !changed; sm++)
                {
                    var tris = s.tris[sm];
                    for (int k = 0; k < s.lengths[sm]; k += 3)
                        if ((codes[tris[k]] & codes[tris[k + 1]] & codes[tris[k + 2]]) == 0) { changed = true; break; }
                }
                if (!changed) return false;

                changed = false;
                Array.Clear(kept, 0, n);   // a point's place in the new mesh + 1 (0: not yet)
                o.count = 0;
                o.Subs(s.lengths.Count);
                Room(o, n, false);
                for (int sm = 0; sm < s.lengths.Count; sm++)
                {
                    var tris = s.tris[sm];
                    for (int k = 0; k < s.lengths[sm]; k += 3)
                    {
                        int ia = tris[k], ib = tris[k + 1], ic = tris[k + 2];
                        if ((codes[ia] & codes[ib] & codes[ic]) != 0)
                        {
                            Keep(s, o, sm, ia); Keep(s, o, sm, ib); Keep(s, o, sm, ic);
                            continue;
                        }
                        poly.Clear();
                        pieces.Clear();
                        poly.Add(Vert(s, ia)); poly.Add(Vert(s, ib)); poly.Add(Vert(s, ic));
                        // each plane in turn: what is outside it kept, what is inside goes on to the next; inside all is the hole
                        for (int fc = 0; fc < planes && poly.Count >= 3; fc++)
                        {
                            inside.Clear();
                            outside.Clear();
                            for (int i = 0; i < poly.Count; i++)
                            {
                                V a = poly[i], b = poly[(i + 1) % poly.Count];
                                float da = Out(local[fc], a.p), db = Out(local[fc], b.p);
                                if (da >= 0f) outside.Add(a); else inside.Add(a);
                                if ((da >= 0f) != (db >= 0f))
                                {
                                    V x = Lerp(a, b, da / (da - db));
                                    outside.Add(x);
                                    inside.Add(x);
                                }
                            }
                            for (int i = 1; i + 1 < outside.Count; i++)
                            {
                                pieces.Add(outside[0]); pieces.Add(outside[i]); pieces.Add(outside[i + 1]);
                            }
                            poly.Clear();
                            poly.AddRange(inside);
                        }
                        bool stays = poly.Count < 3;   // (nothing of it in the hole)
                        if (!stays && pieces.Count > 0)
                        {
                            float gone = Size(poly, out float wide);
                            if (wide < Hair)
                            {
                                // whole or not at all, by where the more of it is
                                pieces.Clear();
                                poly.Clear();
                                poly.Add(Vert(s, ia)); poly.Add(Vert(s, ib)); poly.Add(Vert(s, ic));
                                stays = gone < .5f * Size(poly, out _);
                            }
                        }
                        if (stays)
                        {
                            Keep(s, o, sm, ia); Keep(s, o, sm, ib); Keep(s, o, sm, ic);
                            continue;
                        }
                        changed = true;
                        foreach (var v in pieces) New(o, sm, v);
                    }
                }
                if (!changed) return false;
                if (hasN) for (int i = 0; i < o.count; i++) o.n[i] = o.n[i].normalized;
                return true;
            }

            // Its size in the world (m2) and how wide it is there (m: twice the size over its longest side or diagonal).
            float Size(List<V> of, out float wide)
            {
                Vector3 sum = Vector3.zero;
                float far = 0f;
                for (int i = 1; i < of.Count; i++)
                {
                    Vector3 a = toWorld.MultiplyVector(of[i].p - of[0].p);
                    if (i + 1 < of.Count) sum += Vector3.Cross(a, toWorld.MultiplyVector(of[i + 1].p - of[0].p));
                    for (int k = 0; k < i; k++) far = Mathf.Max(far, toWorld.MultiplyVector(of[i].p - of[k].p).sqrMagnitude);
                }
                float twice = sum.magnitude;
                wide = far > 0f ? twice / Mathf.Sqrt(far) : 0f;
                return twice * .5f;
            }

            static float Out(in Vector4 k, in Vector3 x) => k.x * x.x + k.y * x.y + k.z * x.z + k.w;   // >= 0: outside

            void Keep(Shape s, Shape o, int sub, int i)
            {
                if (kept[i] == 0)
                {
                    int at = o.count;
                    if (at == o.p.Length) Room(o, at + 1, true);
                    o.p[at] = s.p[i];
                    if (hasN) o.n[at] = s.n[i];
                    if (hasT) o.t[at] = s.t[i];
                    if (hasUv) o.uv[at] = s.uv[i];
                    if (hasUv2) o.uv2[at] = s.uv2[i];
                    if (hasC) o.c[at] = s.c[i];
                    kept[i] = o.count = at + 1;
                }
                o.Index(sub, kept[i] - 1);
            }

            void New(Shape o, int sub, in V v)
            {
                int at = o.count;
                if (at == o.p.Length) Room(o, at + 1, true);
                o.p[at] = v.p;
                if (hasN) o.n[at] = v.n;
                if (hasT) o.t[at] = v.t;
                if (hasUv) o.uv[at] = v.uv;
                if (hasUv2) o.uv2[at] = v.uv2;
                if (hasC) o.c[at] = v.c;
                o.count = at + 1;
                o.Index(sub, at);
            }

            // Point after point as the graphics card takes them, so that one copy hands them over.
            void Pack()
            {
                stride = 3 + (hasN ? 3 : 0) + (hasT ? 4 : 0) + (hasC ? 4 : 0) + (hasUv ? 2 : 0) + (hasUv2 ? 2 : 0);
                int n = shape.count;
                if (points.Length < n * stride) points = new float[n * stride + n * stride / 8];
                Vector3 min = n > 0 ? shape.p[0] : Vector3.zero, max = min;
                int at = 0;
                for (int i = 0; i < n; i++)
                {
                    var p = shape.p[i];
                    if (p.x < min.x) min.x = p.x; else if (p.x > max.x) max.x = p.x;
                    if (p.y < min.y) min.y = p.y; else if (p.y > max.y) max.y = p.y;
                    if (p.z < min.z) min.z = p.z; else if (p.z > max.z) max.z = p.z;
                    points[at++] = p.x; points[at++] = p.y; points[at++] = p.z;
                    if (hasN) { var a = shape.n[i]; points[at++] = a.x; points[at++] = a.y; points[at++] = a.z; }
                    if (hasT) { var a = shape.t[i]; points[at++] = a.x; points[at++] = a.y; points[at++] = a.z; points[at++] = a.w; }
                    if (hasC) { var a = shape.c[i]; points[at++] = a.r; points[at++] = a.g; points[at++] = a.b; points[at++] = a.a; }
                    if (hasUv) { var a = shape.uv[i]; points[at++] = a.x; points[at++] = a.y; }
                    if (hasUv2) { var a = shape.uv2[i]; points[at++] = a.x; points[at++] = a.y; }
                }
                bounds = new Bounds((min + max) * .5f, max - min);
                indices = 0;
                foreach (int length in shape.lengths) indices += length;
                bool wide = n > 65000;
                if (wide && large.Length < indices) large = new int[indices + indices / 8];
                if (!wide && small.Length < indices) small = new ushort[indices + indices / 8];
                at = 0;
                for (int sm = 0; sm < shape.lengths.Count; sm++)
                {
                    var tris = shape.tris[sm];
                    if (wide) Array.Copy(tris, 0, large, at, shape.lengths[sm]);
                    else for (int k = 0; k < shape.lengths[sm]; k++) small[at + k] = (ushort)tris[k];
                    at += shape.lengths[sm];
                }
            }

            /// <summary>(The game's thread.) The cut mesh.</summary>
            public Mesh Make(string name)
            {
                var m = new Mesh { name = name };
                int n = shape.count;
                var layout = new List<VertexAttributeDescriptor>(6) { new VertexAttributeDescriptor(VertexAttribute.Position) };
                if (hasN) layout.Add(new VertexAttributeDescriptor(VertexAttribute.Normal));
                if (hasT) layout.Add(new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4));
                if (hasC) layout.Add(new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4));
                if (hasUv) layout.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
                if (hasUv2) layout.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2));
                m.SetVertexBufferParams(n, layout.ToArray());
                if (n > 0) m.SetVertexBufferData(points, 0, 0, n * stride, 0, Quiet);
                bool wide = n > 65000;
                m.SetIndexBufferParams(indices, wide ? IndexFormat.UInt32 : IndexFormat.UInt16);
                if (indices > 0 && wide) m.SetIndexBufferData(large, 0, 0, indices, Quiet);
                else if (indices > 0) m.SetIndexBufferData(small, 0, 0, indices, Quiet);
                m.subMeshCount = shape.lengths.Count;
                int at = 0;
                for (int sm = 0; sm < shape.lengths.Count; sm++)
                {
                    m.SetSubMesh(sm, new SubMeshDescriptor(at, shape.lengths[sm]) { bounds = bounds, firstVertex = 0, vertexCount = n }, Quiet);
                    at += shape.lengths[sm];
                }
                m.bounds = bounds;
                return m;
            }
        }
    }
}
