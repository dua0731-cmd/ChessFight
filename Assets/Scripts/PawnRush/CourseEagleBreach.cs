using System.Collections.Generic;
using System.Threading.Tasks;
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
    // hole (splinters, the crash). A floor is never broken: nothing whose top is at the bodies' feet, nothing named as
    // something walked on (PC check 17: eagles coming for pawns on a lower floor broke the floor over them, and a pawn
    // fell through). An eagle coming for its pawn breaks only what it can be seen to break (what is drawn there can be
    // cut); one carrying breaks what is in its riders' way all the same. What is drawn is cut only where the collider
    // broken was (not the stair beside a wall), a few each frame (PC check 17: up to 1.6 s in one frame).
    // Each PC breaks what its own eagles meet (the host's are what the pawns meet: it moves them).
    // Only what is the section's own is broken (12-25, a bots' round on develop: an eagle that had followed a bot into the
    // mini-game broke the team barrier at its exit; a barrier lets its own team through only by the colliders it held from
    // its start, so the parts left were a wall to both teams, and pawns were shut in): nothing outside the section, nothing
    // of a mini-game, of its court, of a team gate or barrier.
    public sealed class CourseEagleBreach : MonoBehaviour
    {
        /// <summary>The hole round a body that goes through (m, more than its own room on each side).</summary>
        const float Margin = .45f;
        /// <summary>A collider other than a box is broken only whole, and only this small (its largest side, m).</summary>
        const float WholeMax = 6f;
        /// <summary>The top of what is under a body by this much at most is its floor, not broken (m).</summary>
        const float FloorSkip = .4f;
        /// <summary>What is drawn is cut this far round the collider broken (m: a wall's drawn faces lie a little off it).</summary>
        const float DrawPad = .25f;
        /// <summary>Holes one section may make (a way along inside something solid makes one a step).</summary>
        const int MaxHoles = 160;
        /// <summary>A drawn mesh with more triangles than this is not cut (a hitch); hidden only if it is small.</summary>
        const int MaxTriangles = 60000;
        /// <summary>Time a frame may give to cutting what is drawn (ms).</summary>
        const double CutMs = 3;
        /// <summary>Words in a name of something walked on (never broken).</summary>
        static readonly string[] Walked = { "floor", "deck", "ledge", "landing", "stair", "step", "ground", "bridge", "walk", "platform" };

        CourseEaglePlanner planner;
        Transform section;
        System.Func<uint> seed;
        AudioClip crash;
        readonly Collider[] hits = new Collider[48];
        readonly List<Mesh> made = new List<Mesh>();
        readonly List<GameObject> parts = new List<GameObject>();
        readonly List<MeshRenderer> drawn = new List<MeshRenderer>();
        readonly List<MeshRenderer> kept = new List<MeshRenderer>();   // drawn things walked on: never cut
        readonly Dictionary<int, List<MeshRenderer>> keptNear = new Dictionary<int, List<MeshRenderer>>();   // collider: those by it
        readonly Dictionary<int, bool> group = new Dictionary<int, bool>();   // holder: few drawn things under it
        readonly HashSet<int> skip = new HashSet<int>();
        readonly Dictionary<int, bool> seen = new Dictionary<int, bool>();   // collider: what is drawn on it can be cut
        readonly Dictionary<int, bool> mine = new Dictionary<int, bool>();   // collider: the section's own, may be broken
        readonly Queue<(MeshRenderer r, Vector4[] planes)> cuts = new Queue<(MeshRenderer, Vector4[])>();
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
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
            StartCoroutine(ListSlowly());
        }

        /// <summary>Breaks through what stands still in a body's room: a capsule from `bottom` to `top`, `radius` round,
        /// going along `dir`. mustPass: a body that has to get through (a pawn carried); else only what can be seen broken.
        /// True: something was broken.</summary>
        public bool Through(Vector3 top, Vector3 bottom, float radius, Vector3 dir, bool mustPass)
        {
            if (planner == null || Holes >= MaxHoles) return false;
            int n = Physics.OverlapCapsuleNonAlloc(top, bottom, radius, hits, ~0, QueryTriggerInteraction.Ignore);
            if (n == 0) return false;
            float feet = Mathf.Min(top.y, bottom.y) - radius;
            var hole = new HoleBox(top, bottom, radius, dir);
            var faces = hole.Planes();
            bool any = false;
            Material look = null;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i];
                if (c == null || !c.enabled || c is TerrainCollider || skip.Contains(c.GetInstanceID())) continue;
                if (planner.Kind(c) == 0) continue;   // a trigger, what moves, a character, an eagle
                if (!Mine(c)) { skip.Add(c.GetInstanceID()); continue; }
                if (c.bounds.max.y <= feet + FloorSkip) continue;   // its floor
                if (WalkedOn(c)) { skip.Add(c.GetInstanceID()); continue; }
                var region = Region(c);
                if (!mustPass && (!Drawable(c) || KeptIn(c, faces, region, feet))) continue;
                if (look == null && c.TryGetComponent(out Renderer own)) look = own.sharedMaterial;
                bool broke = c is BoxCollider box ? Split(box, hole) : Smash(c);
                if (!broke) { skip.Add(c.GetInstanceID()); continue; }
                Draw(faces, region, ref look);
                any = true;
                Holes++;
                if (Holes >= MaxHoles) break;
            }
            if (!any) return false;
            CourseEagleShards.Burst(transform, hole.mid, look, seed != null ? seed() : 1u);
            Sound(hole.mid);
            return true;
        }

        static bool WalkedOn(Collider c) => WalkedOn(c.name);

        static bool WalkedOn(string name)
        {
            name = name.ToLowerInvariant();
            foreach (string w in Walked) if (name.Contains(w)) return true;
            return false;
        }

        // A drawn thing walked on, by its name or its holder's (PC check 18: the gallery's servants' stair beside a passage
        // wall was drawn cut with it): never cut. A holder's name counts only for a small group (PC check 19: the stair
        // hall's whole model hangs under "Grand stair hall v15 model" - its round wall was taken for something walked on,
        // was not counted as drawn there, and an eagle coming for a pawn broke the wall's collider with its picture whole).
        bool WalkedOn(Renderer r)
        {
            if (WalkedOn(r.name)) return true;
            var t = r.transform.parent;
            for (int up = 0; up < 2 && t != null && t != section; up++, t = t.parent)
                if (WalkedOn(t.name) && Group(t)) return true;
            return false;
        }

        bool Group(Transform holder)
        {
            int id = holder.GetInstanceID();
            if (group.TryGetValue(id, out bool few)) return few;
            few = holder.GetComponentsInChildren<MeshRenderer>(true).Length <= 6;
            group[id] = few;
            return few;
        }

        // Something drawn and walked on (never cut) where an eagle coming for its pawn would break a collider: it is not
        // broken - its picture would stay whole there (a floor under the body's feet does not count).
        bool KeptIn(Collider c, Vector4[] hole, Vector4[] region, float feet)
        {
            int id = c.GetInstanceID();
            if (!keptNear.TryGetValue(id, out var near))
            {
                if (!listed) List();
                near = new List<MeshRenderer>();
                Bounds b = c.bounds;
                b.Expand(DrawPad * 2f);
                foreach (var r in kept) if (r != null && r.bounds.Intersects(b)) near.Add(r);
                keptNear[id] = near;
            }
            if (near.Count == 0) return false;
            var planes = new Vector4[hole.Length + region.Length];
            hole.CopyTo(planes, 0);
            region.CopyTo(planes, hole.Length);
            foreach (var r in near)
                if (r != null && r.enabled && r.bounds.max.y > feet + FloorSkip && Touches(r.bounds, planes)) return true;
            return false;
        }

        bool Mine(Collider c)
        {
            int id = c.GetInstanceID();
            if (mine.TryGetValue(id, out bool ok)) return ok;
            ok = Own(c.transform);
            mine[id] = ok;
            return ok;
        }

        // Under the section, and not a mini-game's (what decides who goes on: a team gate, a barrier, the mini-game, its
        // court - in a round the court stands under the mini-game, in a section on its own under the section).
        bool Own(Transform t)
        {
            if (section == null) return false;
            for (; t != null; t = t.parent)
            {
                if (t == section) return true;
                if (t.name.StartsWith(SectionCourt.HolderName, System.StringComparison.Ordinal)) return false;
                if (t.GetComponent<TeamBarrier>() != null || t.GetComponent<TeamGate>() != null ||
                    t.GetComponent<MiniGameSection>() != null || t.GetComponent<SectionCourtDock>() != null) return false;
            }
            return false;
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

            // its six faces, outward, as world planes (n, -(n . point on it)): a point p is outside one if n . p + w > 0
            public Vector4[] Planes() => new[]
            {
                Plane(f, mid + f * along), Plane(-f, mid - f * along), Plane(s, mid + s * half), Plane(-s, mid - s * half),
                Plane(u, mid + u * hi), Plane(-u, mid - u * lo),
            };
        }

        static Vector4 Plane(Vector3 n, Vector3 on) => new Vector4(n.x, n.y, n.z, -Vector3.Dot(n, on));

        // Where the collider was, DrawPad round, as world planes: a box's own frame; anything else, its world bounds.
        static Vector4[] Region(Collider c)
        {
            if (c is BoxCollider b)
            {
                var t = b.transform;
                Vector3 ls = t.lossyScale, mid = t.TransformPoint(b.center);
                var planes = new Vector4[6];
                for (int a = 0; a < 3; a++)
                {
                    Vector3 axis = a == 0 ? t.right : a == 1 ? t.up : t.forward;
                    float half = Mathf.Abs(b.size[a] * ls[a]) * .5f + DrawPad;
                    planes[a * 2] = Plane(axis, mid + axis * half);
                    planes[a * 2 + 1] = Plane(-axis, mid - axis * half);
                }
                return planes;
            }
            var w = c.bounds;
            w.Expand(DrawPad * 2f);
            return new[]
            {
                Plane(Vector3.right, w.max), Plane(Vector3.left, w.min), Plane(Vector3.up, w.max),
                Plane(Vector3.down, w.min), Plane(Vector3.forward, w.max), Plane(Vector3.back, w.min),
            };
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

        // The section's drawn meshes that stand still, gathered a little each frame from when the ways are planned.
        IEnumerator<object> ListSlowly()
        {
            if (section == null) { listed = true; yield break; }
            var all = section.GetComponentsInChildren<MeshRenderer>(false);
            var spent = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < all.Length; i++)
            {
                Take(all[i]);
                if (!listed && spent.Elapsed.TotalMilliseconds > 2) { yield return null; spent.Restart(); }
            }
            listed = true;
        }

        void Take(MeshRenderer r)
        {
            if (r == null || r.GetComponentInParent<Obstacle>() != null || r.GetComponentInParent<Rigidbody>() != null) return;
            if (r.GetComponentInParent<ICharacterDriver>() != null || r.GetComponentInParent<CourseEagleBird>() != null) return;
            if (r.GetComponent<ParticleSystem>() != null || !r.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) return;
            if (!Own(r.transform)) return;
            if (WalkedOn(r)) kept.Add(r);
            else drawn.Add(r);
        }

        void List()
        {
            // (a breach before the slow gathering is through: the rest at once)
            StopAllCoroutines();
            drawn.Clear();
            kept.Clear();
            keptNear.Clear();
            listed = true;
            if (section != null) foreach (var r in section.GetComponentsInChildren<MeshRenderer>(false)) Take(r);
        }

        // Whether what is drawn on a collider can all be cut (or hidden): an eagle coming for its pawn breaks only that.
        bool Drawable(Collider c)
        {
            int id = c.GetInstanceID();
            if (seen.TryGetValue(id, out bool ok)) return ok;
            if (!listed) List();
            ok = true;
            Bounds near = c.bounds;
            near.Expand(DrawPad * 2f);
            foreach (var r in drawn)
            {
                if (r == null || !r.enabled || !r.bounds.Intersects(near)) continue;
                if (Cuttable(r)) continue;
                Vector3 size = r.bounds.size;
                if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) <= WholeMax) continue;   // (hidden whole)
                ok = false;
                break;
            }
            seen[id] = ok;
            return ok;
        }

        static bool Cuttable(MeshRenderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null || !mesh.isReadable || r.isPartOfStaticBatch) return false;
            long indices = 0;
            for (int sm = 0; sm < mesh.subMeshCount; sm++) indices += mesh.GetIndexCount(sm);
            return indices / 3 <= MaxTriangles;
        }

        // What is drawn in the hole and where the collider was (both): queued to lose its triangles there (Update), or, in
        // a mesh that cannot be cut, hidden if it is small and all there.
        void Draw(Vector4[] hole, Vector4[] region, ref Material look)
        {
            if (!listed) List();
            var planes = new Vector4[hole.Length + region.Length];
            hole.CopyTo(planes, 0);
            region.CopyTo(planes, hole.Length);
            foreach (var r in drawn)
            {
                if (r == null || !r.enabled || !Touches(r.bounds, planes)) continue;
                if (look == null) look = r.sharedMaterial;
                if (!Cuttable(r))
                {
                    Vector3 size = r.bounds.size;
                    if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) <= WholeMax && Inside(r.bounds, hole)) { r.enabled = false; CameraSolids.Drop(r.transform); }
                    continue;
                }
                cuts.Enqueue((r, planes));
            }
        }

        // A box may meet the space inside all the planes: no plane has all its corners outside.
        static bool Touches(Bounds b, Vector4[] planes)
        {
            foreach (var p in planes)
            {
                var n = new Vector3(p.x, p.y, p.z);
                // the corner farthest in against the plane's normal
                Vector3 c = new Vector3(n.x > 0f ? b.min.x : b.max.x, n.y > 0f ? b.min.y : b.max.y, n.z > 0f ? b.min.z : b.max.z);
                if (Vector3.Dot(n, c) + p.w > 0f) return false;
            }
            return true;
        }

        // A box all inside the planes (within a metre).
        static bool Inside(Bounds b, Vector4[] planes)
        {
            foreach (var p in planes)
            {
                var n = new Vector3(p.x, p.y, p.z);
                Vector3 c = new Vector3(n.x > 0f ? b.max.x : b.min.x, n.y > 0f ? b.max.y : b.min.y, n.z > 0f ? b.max.z : b.min.z);
                if (Vector3.Dot(n, c) + p.w > 1f) return false;
            }
            return true;
        }

        // R1199: a big mesh is cut on a worker thread (up to 60000 triangles took one frame of the main one: the stops of
        // 0.11 - 0.16 s in the banquet hall on 12-26, each with an eagle breaking through a moment before); it loses its
        // triangles a frame or a few later. One at a time, in the order they were broken.
        Task<Cutter> working;
        MeshRenderer workingOn;
        Mesh workingMesh;
        /// <summary>A mesh with this many points at most is cut at once.</summary>
        const int AtOnce = 2500;

        void Update()
        {
            if (working != null)
            {
                if (!working.IsCompleted) return;
                var done = working;
                working = null;
                if (done.IsFaulted) Debug.LogException(done.Exception);
                else if (workingOn != null && workingOn.TryGetComponent(out MeshFilter at) && at.sharedMesh == workingMesh) Swap(at, workingMesh, done.Result);
                return;
            }
            if (cuts.Count == 0) return;
            clock.Restart();
            while (cuts.Count > 0 && clock.Elapsed.TotalMilliseconds < CutMs)
            {
                var (r, planes) = cuts.Dequeue();
                if (r == null) continue;
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null || !mesh.isReadable) continue;
                var cutter = new Cutter(mesh, r.transform.localToWorldMatrix, planes);
                if (cutter.Points <= AtOnce) { cutter.Work(); Swap(mf, mesh, cutter); continue; }
                workingOn = r;
                workingMesh = mesh;
                working = Task.Run(() => { cutter.Work(); return cutter; });
                return;
            }
        }

        void Swap(MeshFilter mf, Mesh mesh, Cutter cutter)
        {
            var cut = cutter.Made();
            if (cut == null) return;
            bool ours = made.Contains(mesh);
            made.Add(cut);
            mf.sharedMesh = cut;
            if (ours) { made.Remove(mesh); Destroy(mesh); }   // (cut before: its first cut goes)
            Cut++;
        }

        struct V { public Vector3 p, n; public Vector4 t; public Vector2 uv, uv2; public Color c; }

        static V Lerp(V a, V b, float k) => new V
        {
            p = Vector3.Lerp(a.p, b.p, k), n = Vector3.Lerp(a.n, b.n, k), t = Vector4.Lerp(a.t, b.t, k),
            uv = Vector2.Lerp(a.uv, b.uv, k), uv2 = Vector2.Lerp(a.uv2, b.uv2, k), c = Color.Lerp(a.c, b.c, k),
        };

        // A mesh with what lies inside all the planes taken out of each triangle (the planes into the mesh's own frame: its
        // points are not moved); no new one if nothing was. (PC check 18: the library's typewriter, 6 holes in one frame,
        // 962 ms) each point's planes it is outside of found once; a triangle outside one plane wholly keeps its points.
        // R1199: in three parts - the mesh read (here, the main thread), the cutting (Work: arrays only, any thread), the new
        // mesh (Made, the main thread).
        sealed class Cutter
        {
            readonly string name;
            readonly Vector4[] local;
            readonly Vector3[] pos, nor;
            readonly Vector4[] tan;
            readonly Vector2[] uv, uv2;
            readonly Color[] col;
            readonly int[][] tris;
            readonly bool hasN, hasT, hasUv, hasUv2, hasC;
            bool changed;
            Vector3[] outP, outN;
            Vector4[] outT;
            Vector2[] outUv, outUv2;
            Color[] outC;
            int[][] outTris;

            public int Points => pos.Length;

            public Cutter(Mesh mesh, Matrix4x4 toWorld, Vector4[] world)
            {
                // n . (M x) + w = (M^T n) . x + w   (M affine: its linear part's transpose, its move folded into w)
                name = mesh.name.Replace(" (eagle breach)", "") + " (eagle breach)";
                int planes = Mathf.Min(world.Length, 31);
                local = new Vector4[planes];
                Vector3 move = toWorld.GetColumn(3);
                var lin = toWorld.transpose;
                for (int i = 0; i < planes; i++)
                {
                    var n = new Vector3(world[i].x, world[i].y, world[i].z);
                    Vector3 a = lin.MultiplyVector(n);
                    // a hair's width counted outside: an edge cut before is not cut again
                    local[i] = new Vector4(a.x, a.y, a.z, Vector3.Dot(n, move) + world[i].w + 1e-4f);
                }
                pos = mesh.vertices;
                nor = mesh.normals;
                tan = mesh.tangents;
                uv = mesh.uv;
                uv2 = mesh.uv2;
                col = mesh.colors;
                hasN = nor.Length == pos.Length; hasT = tan.Length == pos.Length; hasUv = uv.Length == pos.Length;
                hasUv2 = uv2.Length == pos.Length; hasC = col.Length == pos.Length;
                tris = new int[mesh.subMeshCount][];
                for (int sm = 0; sm < tris.Length; sm++) tris[sm] = mesh.GetTriangles(sm);
            }

            float Out(Vector3 x, int k) => local[k].x * x.x + local[k].y * x.y + local[k].z * x.z + local[k].w;   // >= 0: outside

            V Vert(int i) => new V
            {
                p = pos[i], n = hasN ? nor[i] : Vector3.zero, t = hasT ? tan[i] : Vector4.zero,
                uv = hasUv ? uv[i] : Vector2.zero, uv2 = hasUv2 ? uv2[i] : Vector2.zero, c = hasC ? col[i] : Color.white,
            };

            public void Work()
            {
                int planes = local.Length;
                var codes = new int[pos.Length];
                for (int i = 0; i < pos.Length; i++)
                {
                    int code = 0;
                    for (int k = 0; k < planes; k++) if (Out(pos[i], k) >= 0f) code |= 1 << k;
                    codes[i] = code;
                }
                foreach (var part in tris)
                    for (int k = 0; k < part.Length && !changed; k += 3)
                        changed = (codes[part[k]] & codes[part[k + 1]] & codes[part[k + 2]]) == 0;
                if (!changed) return;
                var outV = new List<V>(pos.Length);
                var kept = new int[pos.Length];   // a point's place in the new mesh + 1 (0: not yet)
                outTris = new int[tris.Length][];
                var poly = new List<V>(12);
                var inside = new List<V>(12);
                var outside = new List<V>(12);
                int Keep(int i)
                {
                    if (kept[i] == 0) { outV.Add(Vert(i)); kept[i] = outV.Count; }
                    return kept[i] - 1;
                }
                for (int sm = 0; sm < tris.Length; sm++)
                {
                    var from = tris[sm];
                    var into = new List<int>(from.Length);
                    for (int k = 0; k < from.Length; k += 3)
                    {
                        int ia = from[k], ib = from[k + 1], ic = from[k + 2];
                        if ((codes[ia] & codes[ib] & codes[ic]) != 0) { into.Add(Keep(ia)); into.Add(Keep(ib)); into.Add(Keep(ic)); continue; }
                        poly.Clear();
                        poly.Add(Vert(ia)); poly.Add(Vert(ib)); poly.Add(Vert(ic));
                        // each plane in turn: what is outside it kept, what is inside goes on to the next; inside all is the hole
                        for (int fc = 0; fc < planes && poly.Count >= 3; fc++)
                        {
                            inside.Clear();
                            outside.Clear();
                            for (int i = 0; i < poly.Count; i++)
                            {
                                V p = poly[i], q = poly[(i + 1) % poly.Count];
                                float dp = Out(p.p, fc), dq = Out(q.p, fc);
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
                    outTris[sm] = into.ToArray();
                }
                int count = outV.Count;
                outP = new Vector3[count];
                if (hasN) outN = new Vector3[count];
                if (hasT) outT = new Vector4[count];
                if (hasUv) outUv = new Vector2[count];
                if (hasUv2) outUv2 = new Vector2[count];
                if (hasC) outC = new Color[count];
                for (int i = 0; i < count; i++)
                {
                    var v = outV[i];
                    outP[i] = v.p;
                    if (hasN) outN[i] = v.n.normalized;
                    if (hasT) outT[i] = v.t;
                    if (hasUv) outUv[i] = v.uv;
                    if (hasUv2) outUv2[i] = v.uv2;
                    if (hasC) outC[i] = v.c;
                }
            }

            public Mesh Made()
            {
                if (!changed) return null;
                var m = new Mesh { name = name };
                if (outP.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.vertices = outP;
                if (hasN) m.normals = outN;
                if (hasT) m.tangents = outT;
                if (hasUv) m.uv = outUv;
                if (hasUv2) m.uv2 = outUv2;
                if (hasC) m.colors = outC;
                m.subMeshCount = outTris.Length;
                for (int sm = 0; sm < outTris.Length; sm++) m.SetTriangles(outTris[sm], sm);
                m.RecalculateBounds();
                return m;
            }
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
