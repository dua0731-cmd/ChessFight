using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // 12-25, the user (the Portrait Gallery's way inside its wall: the eagle went through the wall, the pawn hanging from
    // it could not, and was lost): "벽을 뚫는다는게 투명한 것처럼 뚫는게 아니라, 실제로 벽이 부숴져서 통로가 생기게끔 해달라는거야.
    // 초상화 미로구간에서 다 부수고 지나가는 것처럼". What stands still in an eagle's way - carrying (its riders' bodies too) or
    // coming for its pawn - is broken through there: a box collider keeps the parts round a hole (a passage the size of the
    // eagle and the pawn under it), another small collider goes whole, and what is drawn there loses the triangles in the
    // hole (splinters, the crash). The floor under them is never broken (nothing whose top is at the riders' feet).
    // Each PC breaks what its own eagles meet (the host's are what the pawns meet: it moves them).
    public sealed class CourseEagleBreach : MonoBehaviour
    {
        /// <summary>The hole round a body that goes through (m, more than its own room on each side).</summary>
        const float Margin = .45f;
        /// <summary>A collider other than a box is broken only whole, and only this small (its largest side, m).</summary>
        const float WholeMax = 6f;
        /// <summary>The top of what is under a body by this much at most is its floor, not broken (m).</summary>
        const float FloorSkip = .4f;
        /// <summary>Holes one section may make (a way along inside something solid makes one a step).</summary>
        const int MaxHoles = 160;
        /// <summary>A drawn mesh with more triangles than this is not cut (a hitch); hidden only if it is small.</summary>
        const int MaxTriangles = 120000;

        CourseEaglePlanner planner;
        Transform section;
        System.Func<uint> seed;
        AudioClip crash;
        readonly Collider[] hits = new Collider[48];
        readonly List<Mesh> made = new List<Mesh>();
        readonly List<GameObject> parts = new List<GameObject>();
        readonly List<MeshRenderer> drawn = new List<MeshRenderer>();
        readonly HashSet<int> skip = new HashSet<int>();
        bool listed;
        public int Holes { get; private set; }
        public int Whole { get; private set; }
        public int Cut { get; private set; }

        public void Set(CourseEaglePlanner p, Transform sectionRoot, System.Func<uint> nextSeed, AudioClip crashSound)
        {
            planner = p;
            section = sectionRoot;
            seed = nextSeed;
            crash = crashSound;
        }

        /// <summary>Breaks through what stands still in a body's room: a capsule from `bottom` to `top`, `radius` round,
        /// going along `dir`. True: something was broken.</summary>
        public bool Through(Vector3 top, Vector3 bottom, float radius, Vector3 dir)
        {
            if (planner == null || Holes >= MaxHoles) return false;
            int n = Physics.OverlapCapsuleNonAlloc(top, bottom, radius, hits, ~0, QueryTriggerInteraction.Ignore);
            if (n == 0) return false;
            float feet = Mathf.Min(top.y, bottom.y) - radius;
            bool any = false;
            Material look = null;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i];
                if (c == null || !c.enabled || c is TerrainCollider || skip.Contains(c.GetInstanceID())) continue;
                if (planner.Kind(c) == 0) continue;   // a trigger, what moves, a character, an eagle
                if (c.bounds.max.y <= feet + FloorSkip) continue;   // its floor
                if (look == null && c.TryGetComponent(out Renderer own)) look = own.sharedMaterial;
                bool broke = c is BoxCollider box ? Split(box, new HoleBox(top, bottom, radius, dir)) : Smash(c);
                if (!broke) { skip.Add(c.GetInstanceID()); continue; }
                any = true;
                Holes++;
                if (Holes >= MaxHoles) break;
            }
            if (!any) return false;
            var hole = new HoleBox(top, bottom, radius, dir);
            Draw(hole, ref look);
            CourseEagleShards.Burst(transform, hole.mid, look, seed != null ? seed() : 1u);
            Sound(hole.mid);
            return true;
        }

        // The hole: a box round the body's capsule (its end balls and Margin round it, along the way a little more), in a
        // frame along the way (f), across it (s) and up the body (u); where the body is upright, its bottom no lower than a
        // hand over the body's feet (the floor under them is not cut, nor drawn cut).
        struct HoleBox
        {
            public Vector3 mid, f, s, u;
            public float along, half, hi, lo;   // from mid: along f each way, along s each way, up u, down u

            public HoleBox(Vector3 top, Vector3 bottom, float radius, Vector3 dir)
            {
                u = top - bottom;
                float len = u.magnitude;
                u = len > 1e-3f ? u / len : Vector3.up;
                f = dir - u * Vector3.Dot(dir, u);
                if (f.sqrMagnitude < 1e-4f) f = Vector3.Cross(u, Mathf.Abs(u.x) < .9f ? Vector3.right : Vector3.forward);
                f.Normalize();
                s = Vector3.Cross(u, f);
                mid = (top + bottom) * .5f;
                half = radius + Margin;
                along = radius + Margin + .3f;
                hi = len * .5f + radius + Margin;
                lo = hi;
                if (u.y > .7f)
                {
                    float feet = Mathf.Min(top.y, bottom.y) - radius;
                    lo = Mathf.Min(lo, (mid.y - (feet + .05f)) / u.y);
                }
            }

            public IEnumerable<Vector3> Corners()
            {
                for (int i = 0; i < 8; i++)
                    yield return mid + u * ((i & 1) == 0 ? -lo : hi) + s * ((i & 2) == 0 ? -half : half) + f * ((i & 4) == 0 ? -along : along);
            }

            public Bounds World()
            {
                var b = new Bounds(mid, Vector3.zero);
                foreach (var c in Corners()) b.Encapsulate(c);
                return b;
            }

            // its six faces, outward: (normal, how far out from the middle)
            public (Vector3 n, float d)[] Faces() => new[] { (f, along), (-f, along), (s, half), (-s, half), (u, hi), (-u, lo) };
        }

        // ------------------------------------------------------------------ colliders

        // A box: the parts round the hole kept (in the box's own frame: the hole's corners there, as a box), the box let go.
        bool Split(BoxCollider box, HoleBox h)
        {
            var t = box.transform;
            Vector3 bMin = box.center - box.size * .5f, bMax = box.center + box.size * .5f;
            Vector3 hMin = Vector3.positiveInfinity, hMax = Vector3.negativeInfinity;
            foreach (var corner in h.Corners())
            {
                Vector3 l = t.InverseTransformPoint(corner);
                hMin = Vector3.Min(hMin, l);
                hMax = Vector3.Max(hMax, l);
            }
            hMin = Vector3.Max(hMin, bMin);
            hMax = Vector3.Min(hMax, bMax);
            if (hMin.x >= hMax.x || hMin.y >= hMax.y || hMin.z >= hMax.z) return false;
            var keep = new List<(Vector3 min, Vector3 max)>();
            // the slabs either side along x, then y within the hole's x, then z within its x and y
            keep.Add((bMin, new Vector3(hMin.x, bMax.y, bMax.z)));
            keep.Add((new Vector3(hMax.x, bMin.y, bMin.z), bMax));
            keep.Add((new Vector3(hMin.x, bMin.y, bMin.z), new Vector3(hMax.x, hMin.y, bMax.z)));
            keep.Add((new Vector3(hMin.x, hMax.y, bMin.z), new Vector3(hMax.x, bMax.y, bMax.z)));
            keep.Add((new Vector3(hMin.x, hMin.y, bMin.z), new Vector3(hMax.x, hMax.y, hMin.z)));
            keep.Add((new Vector3(hMin.x, hMin.y, hMax.z), new Vector3(hMax.x, hMax.y, bMax.z)));
            foreach (var (min, max) in keep)
            {
                Vector3 size = max - min;
                if (size.x < .02f || size.y < .02f || size.z < .02f) continue;
                var go = new GameObject(box.name + " (eagle breach)");
                go.layer = box.gameObject.layer;
                go.transform.SetParent(t, false);
                var part = go.AddComponent<BoxCollider>();
                part.center = (min + max) * .5f;
                part.size = size;
                part.sharedMaterial = box.sharedMaterial;
                parts.Add(go);
            }
            box.enabled = false;
            return true;
        }

        // Anything else: whole, if it is small; what draws on it with it.
        bool Smash(Collider c)
        {
            Vector3 size = c.bounds.size;
            if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > WholeMax) return false;
            c.enabled = false;
            if (c.TryGetComponent(out Renderer r)) { r.enabled = false; CameraSolids.Drop(r.transform); }
            Whole++;
            return true;
        }

        // ------------------------------------------------------------------ what is drawn

        void List()
        {
            listed = true;
            if (section == null) return;
            foreach (var r in section.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (r == null || r.GetComponentInParent<Obstacle>() != null || r.GetComponentInParent<Rigidbody>() != null) continue;
                if (r.GetComponentInParent<ICharacterDriver>() != null || r.GetComponentInParent<CourseEagleBird>() != null) continue;
                if (r.GetComponent<ParticleSystem>() != null || !r.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) continue;
                drawn.Add(r);
            }
        }

        // What is drawn in the hole loses its triangles there (in a mesh it can read; else, if small, it is hidden).
        void Draw(HoleBox h, ref Material look)
        {
            if (!listed) List();
            Bounds hole = h.World();
            var faces = h.Faces();
            Vector3 mid = h.mid;
            foreach (var r in drawn)
            {
                if (r == null || !r.enabled || !r.bounds.Intersects(hole)) continue;
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;
                if (look == null) look = r.sharedMaterial;
                long indices = 0;
                for (int sm = 0; sm < mesh.subMeshCount; sm++) indices += mesh.GetIndexCount(sm);
                if (!mesh.isReadable || r.isPartOfStaticBatch || indices / 3 > MaxTriangles)
                {
                    Bounds within = hole;
                    within.Expand(1f);
                    if (within.Contains(r.bounds.min) && within.Contains(r.bounds.max)) { r.enabled = false; CameraSolids.Drop(r.transform); }
                    continue;
                }
                var cut = Clip(mesh, r.transform, mid, faces);
                if (cut == null) continue;
                made.Add(cut);
                mf.sharedMesh = cut;
                Cut++;
            }
        }

        struct V { public Vector3 p, n, w; public Vector4 t; public Vector2 uv, uv2; public Color c; }

        static V Lerp(V a, V b, float k) => new V
        {
            p = Vector3.Lerp(a.p, b.p, k), w = Vector3.Lerp(a.w, b.w, k), n = Vector3.Lerp(a.n, b.n, k),
            t = Vector4.Lerp(a.t, b.t, k), uv = Vector2.Lerp(a.uv, b.uv, k), uv2 = Vector2.Lerp(a.uv2, b.uv2, k),
            c = Color.Lerp(a.c, b.c, k),
        };

        // The mesh with what lies inside the hole (a box: inside all six faces) taken out of each triangle; null if none was.
        static Mesh Clip(Mesh mesh, Transform t, Vector3 mid, (Vector3 n, float d)[] faces)
        {
            var pos = mesh.vertices;
            var nor = mesh.normals;
            var tan = mesh.tangents;
            var uv = mesh.uv;
            var uv2 = mesh.uv2;
            var col = mesh.colors;
            bool hasN = nor.Length == pos.Length, hasT = tan.Length == pos.Length, hasUv = uv.Length == pos.Length,
                 hasUv2 = uv2.Length == pos.Length, hasC = col.Length == pos.Length;
            var world = new Vector3[pos.Length];
            for (int i = 0; i < pos.Length; i++) world[i] = t.TransformPoint(pos[i]);
            V Vert(int i) => new V
            {
                p = pos[i], w = world[i], n = hasN ? nor[i] : Vector3.zero, t = hasT ? tan[i] : Vector4.zero,
                uv = hasUv ? uv[i] : Vector2.zero, uv2 = hasUv2 ? uv2[i] : Vector2.zero, c = hasC ? col[i] : Color.white,
            };
            // >= 0: outside that face (a hair's width counted outside: an edge cut before is not cut again)
            float Out(Vector3 w, int face) => Vector3.Dot(w - mid, faces[face].n) - faces[face].d + 1e-4f;

            var outV = new List<V>();
            var subs = new List<List<int>>();
            bool changed = false;
            var poly = new List<V>(8);
            var inside = new List<V>(8);
            var outside = new List<V>(8);
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
            {
                var tris = mesh.GetTriangles(sm);
                var into = new List<int>(tris.Length);
                subs.Add(into);
                for (int k = 0; k < tris.Length; k += 3)
                {
                    V a = Vert(tris[k]), b = Vert(tris[k + 1]), c = Vert(tris[k + 2]);
                    // wholly outside one face: kept as it is
                    bool clear = false;
                    for (int fc = 0; fc < faces.Length && !clear; fc++)
                        clear = Out(a.w, fc) >= 0f && Out(b.w, fc) >= 0f && Out(c.w, fc) >= 0f;
                    if (clear) { Emit(outV, into, a, b, c); continue; }
                    changed = true;
                    poly.Clear();
                    poly.Add(a); poly.Add(b); poly.Add(c);
                    // each face in turn: what is outside it kept, what is inside goes on to the next face; inside all is the hole
                    for (int fc = 0; fc < faces.Length && poly.Count >= 3; fc++)
                    {
                        inside.Clear();
                        outside.Clear();
                        for (int i = 0; i < poly.Count; i++)
                        {
                            V p = poly[i], q = poly[(i + 1) % poly.Count];
                            float dp = Out(p.w, fc), dq = Out(q.w, fc);
                            if (dp >= 0f) outside.Add(p); else inside.Add(p);
                            if ((dp >= 0f) != (dq >= 0f))
                            {
                                V x = Lerp(p, q, dp / (dp - dq));
                                outside.Add(x);
                                inside.Add(x);
                            }
                        }
                        for (int i = 1; i + 1 < outside.Count; i++) Emit(outV, into, outside[0], outside[i], outside[i + 1]);
                        poly.Clear();
                        poly.AddRange(inside);
                    }
                }
            }
            if (!changed) return null;
            var m = new Mesh { name = mesh.name + " (eagle breach)" };
            if (outV.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var p3 = new Vector3[outV.Count];
            for (int i = 0; i < outV.Count; i++) p3[i] = outV[i].p;
            m.vertices = p3;
            if (hasN) { var a = new Vector3[outV.Count]; for (int i = 0; i < a.Length; i++) a[i] = outV[i].n.normalized; m.normals = a; }
            if (hasT) { var a = new Vector4[outV.Count]; for (int i = 0; i < a.Length; i++) a[i] = outV[i].t; m.tangents = a; }
            if (hasUv) { var a = new Vector2[outV.Count]; for (int i = 0; i < a.Length; i++) a[i] = outV[i].uv; m.uv = a; }
            if (hasUv2) { var a = new Vector2[outV.Count]; for (int i = 0; i < a.Length; i++) a[i] = outV[i].uv2; m.uv2 = a; }
            if (hasC) { var a = new Color[outV.Count]; for (int i = 0; i < a.Length; i++) a[i] = outV[i].c; m.colors = a; }
            m.subMeshCount = subs.Count;
            for (int sm = 0; sm < subs.Count; sm++) m.SetTriangles(subs[sm], sm);
            m.RecalculateBounds();
            return m;
        }

        static void Emit(List<V> verts, List<int> into, V a, V b, V c)
        {
            into.Add(verts.Count); verts.Add(a);
            into.Add(verts.Count); verts.Add(b);
            into.Add(verts.Count); verts.Add(c);
        }

        void Sound(Vector3 at)
        {
            if (crash == null) return;
            var go = new GameObject("Eagle breach sound");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var a = go.AddComponent<AudioSource>();
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 6f;
            a.maxDistance = 55f;
            a.dopplerLevel = 0f;
            SectionSoundGate.Gate(a);
            a.PlayOneShot(crash, 1f);
            Destroy(go, crash.length + .2f);
        }

        void OnDestroy()
        {
            foreach (var m in made) if (m != null) Destroy(m);
            made.Clear();
            foreach (var go in parts) if (go != null) Destroy(go);
            parts.Clear();
        }
    }
}
