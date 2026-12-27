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
    // hole (splinters, the crash). A floor is never broken: nothing whose top is at the bodies' feet, nothing named as
    // something walked on (PC check 17: eagles coming for pawns on a lower floor broke the floor over them, and a pawn
    // fell through), and, whatever it is called, not the floor under a place pawns are put back on (12-27: Holds). An eagle
    // coming for its pawn breaks only what it can be seen to break (what is drawn there can be cut) and nothing marked as a
    // floor; one carrying breaks what is in its riders' way all the same. What is drawn is cut only where the collider
    // broken was (not the stair beside a wall), a few each frame (PC check 17: up to 1.6 s in one frame).
    // Each PC breaks what its own eagles meet (the host's are what the pawns meet: it moves them).
    // Only what is the section's own is broken (12-25, a bots' round on develop: an eagle that had followed a bot into the
    // mini-game broke the team barrier at its exit; a barrier lets its own team through only by the colliders it held from
    // its start, so the parts left were a wall to both teams, and pawns were shut in): nothing outside the section, nothing
    // of a mini-game, of its court, of a team gate or barrier.
    // R1200 (12-26, the user: "뚫을 때 약간 프레임 드랍이 있었던 거 같아 좀더 가볍게 모습은 그대로인데"): the same holes, cheaper -
    // the drawn meshes are cut on another thread (CourseEagleCut), the splinters and the crash are taken from ones made before,
    // the section's drawn things gone through once a hole.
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
        /// <summary>Time a frame may give to reading what is to be cut and handing over what is (ms; one of each at least),
        /// how many meshes are cut at a time, how many crashes are made ready before the first hole.</summary>
        const double CutMs = 1.5;
        const int CutAtOnce = 2, MadeReady = 3;
        /// <summary>A collider marked as a floor (CourseFloor) is one to an eagle that comes for its pawn up to this thick (m);
        /// thicker, it is a tower or a wall with a walk on top, and broken through as any other.</summary>
        const float Slab = 1.6f;
        /// <summary>Round a place pawns are put back on this much floor stays whole (m), its top this far from the place's own
        /// height at most.</summary>
        const float BackRoom = .8f, BackHigh = .8f;
        /// <summary>Words in a name of something walked on (never broken).</summary>
        static readonly string[] Walked = { "floor", "deck", "ledge", "landing", "stair", "step", "ground", "bridge", "walk", "platform" };

        CourseEaglePlanner planner;
        Transform section;
        System.Func<uint> seed;
        AudioClip crash;
        readonly Collider[] hits = new Collider[48];
        readonly List<GameObject> parts = new List<GameObject>();
        readonly List<MeshRenderer> drawn = new List<MeshRenderer>();
        readonly List<MeshRenderer> kept = new List<MeshRenderer>();   // drawn things walked on: never cut
        readonly Dictionary<int, List<MeshRenderer>> keptNear = new Dictionary<int, List<MeshRenderer>>();   // collider: those by it
        readonly Dictionary<int, bool> group = new Dictionary<int, bool>();   // holder: few drawn things under it
        readonly HashSet<int> skip = new HashSet<int>();
        readonly Dictionary<int, bool> seen = new Dictionary<int, bool>();   // collider: what is drawn on it can be cut
        readonly Dictionary<int, bool> mine = new Dictionary<int, bool>();   // collider: the section's own, may be broken
        readonly List<(MeshRenderer r, Bounds at)> near = new List<(MeshRenderer, Bounds)>();   // what is drawn in the hole being made
        readonly Dictionary<MeshRenderer, CourseEagleCut> cuts = new Dictionary<MeshRenderer, CourseEagleCut>();
        readonly List<CourseEagleCut> cutting = new List<CourseEagleCut>();   // those with something to do, or read
        readonly Stack<AudioSource> quiet = new Stack<AudioSource>();
        readonly Queue<(AudioSource a, float until)> loud = new Queue<(AudioSource, float)>();
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        readonly List<Vector3> backs = new List<Vector3>();   // the places pawns are put back on
        MeshRenderer[] toList;   // the section's drawn things still to be gathered, from `next` on
        int next;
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
            if (section != null)
                foreach (var cp in section.GetComponentsInChildren<Checkpoint>(true))
                {
                    backs.Add(cp.RespawnPosition);
                    if (!cp.TryGetComponent(out CourseCheckpoint spots)) continue;
                    for (int i = 0; i < spots.SpotCount; i++) backs.Add(spots.SpotWorld(i));
                }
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
                if (WalkedOn(c.name)) { skip.Add(c.GetInstanceID()); continue; }
                var region = Region(c);
                if (!mustPass && (Marked(c) || !Drawable(c) || KeptIn(c, faces, region, feet))) continue;
                if (Holds(c, faces)) continue;
                if (look == null && c.TryGetComponent(out Renderer own)) look = own.sharedMaterial;
                bool broke = c is BoxCollider box ? Split(box, hole) : Smash(c);
                if (!broke) { skip.Add(c.GetInstanceID()); continue; }
                if (!any) Near(faces);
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

        // Marked as a floor and as thin as one.
        static bool Marked(Collider c) => c.TryGetComponent(out CourseFloor _)
            && (c is BoxCollider box ? Mathf.Abs(box.size.y * box.transform.lossyScale.y) : c.bounds.size.y) <= Slab;

        // The floor under a place pawns are put back on, there (12-27, the bots' test: the banquet hall's candle beams, a checkpoint
        // each, are no floor by their name - an eagle coming up from the dance floor for a pawn on one broke the board, and
        // whoever was put back there fell through the hole again and again, twelve times on end): a box may be broken further
        // off, its other parts stay; anything else goes whole.
        bool Holds(Collider c, Vector4[] hole)
        {
            var b = c.bounds;
            foreach (var p in backs)
            {
                if (p.x < b.min.x - BackRoom || p.x > b.max.x + BackRoom || p.z < b.min.z - BackRoom || p.z > b.max.z + BackRoom || p.y < b.min.y - BackHigh || p.y > b.max.y + BackHigh) continue;
                if (c.Raycast(new Ray(p + Vector3.up * BackHigh, Vector3.down), out var floor, 2f * BackHigh) && (!(c is BoxCollider) || Reaches(hole, floor.point, BackRoom))) return true;
            }
            return false;
        }

        // Within `by` of the hole.
        static bool Reaches(Vector4[] hole, Vector3 p, float by)
        {
            foreach (var f in hole) if (f.x * p.x + f.y * p.y + f.z * p.z + f.w > by) return false;
            return true;
        }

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
            bool floor = box.TryGetComponent(out CourseFloor _);   // (its parts are walked on as it was)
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
                if (floor) go.AddComponent<CourseFloor>();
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
            toList = section.GetComponentsInChildren<MeshRenderer>(false);
            var spent = System.Diagnostics.Stopwatch.StartNew();
            while (!listed && next < toList.Length)
            {
                Take(toList[next++]);
                if (spent.Elapsed.TotalMilliseconds > 2) { yield return null; spent.Restart(); }
            }
            listed = true;
            toList = null;
            // the first splinters and crashes, one a frame
            for (int i = 0; i < MadeReady; i++)
            {
                yield return null;
                CourseEagleShards.MakeReady(transform);
                if (crash != null) quiet.Push(Voice());
            }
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
            // (a breach before the slow gathering is through: the rest at once. R1200: only the rest - it began again from the
            // first, and the splinters and crashes made after it were never made)
            listed = true;
            if (section == null) return;
            if (toList == null) toList = section.GetComponentsInChildren<MeshRenderer>(false);
            while (next < toList.Length) Take(toList[next++]);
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

        // What is drawn in the hole (R1200: gone through once a hole, not once a collider broken in it).
        void Near(Vector4[] hole)
        {
            if (!listed) List();
            near.Clear();
            foreach (var r in drawn)
            {
                if (r == null || !r.enabled) continue;
                var at = r.bounds;
                if (Touches(at, hole)) near.Add((r, at));
            }
        }

        // What is drawn in the hole and where the collider was (both): given to be cut there (Update), or, in a mesh that
        // cannot be cut, hidden if it is small and all there.
        void Draw(Vector4[] hole, Vector4[] region, ref Material look)
        {
            Vector4[] planes = null;
            foreach (var (r, at) in near)
            {
                if (r == null || !r.enabled || !Touches(at, region)) continue;
                if (look == null) look = r.sharedMaterial;
                if (!Cuttable(r))
                {
                    Vector3 size = at.size;
                    if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) <= WholeMax && Inside(at, hole)) { r.enabled = false; CameraSolids.Drop(r.transform); }
                    continue;
                }
                if (planes == null)
                {
                    planes = new Vector4[hole.Length + region.Length];
                    hole.CopyTo(planes, 0);
                    region.CopyTo(planes, hole.Length);
                }
                if (!cuts.TryGetValue(r, out var cut)) cuts[r] = cut = new CourseEagleCut(r);
                cut.Add(planes);
                if (!cutting.Contains(cut)) cutting.Add(cut);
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

        // R1200: what was cut meanwhile onto its renderers, and the next to another thread. A small mesh is back by the same
        // frame's LateUpdate; a large one a few frames later, behind the splinters.
        void Update()
        {
            while (loud.Count > 0 && Time.time >= loud.Peek().until)
            {
                var a = loud.Dequeue().a;
                if (a == null) continue;
                a.gameObject.SetActive(false);
                quiet.Push(a);
            }
            if (cutting.Count == 0) return;
            clock.Restart();
            HandOver();
            int running = 0;
            foreach (var cut in cutting) if (cut.Running) running++;
            foreach (var cut in cutting)
            {
                if (running >= CutAtOnce) break;
                if (!cut.Waiting) continue;
                cut.Start();
                if (cut.Running) running++;
                if (clock.Elapsed.TotalMilliseconds >= CutMs) break;
            }
        }

        void LateUpdate()
        {
            if (cutting.Count == 0) return;
            clock.Restart();
            HandOver();
            float now = Time.time;
            for (int i = cutting.Count - 1; i >= 0; i--) if (cutting[i].Idle(now)) cutting.RemoveAt(i);
        }

        void HandOver()
        {
            foreach (var cut in cutting)
            {
                if (!cut.Ready) continue;
                Cut += cut.HandOver(Time.time);
                if (clock.Elapsed.TotalMilliseconds >= CutMs) break;
            }
        }

        void Sound(Vector3 at)
        {
            if (crash == null) return;
            AudioSource a = null;
            while (a == null && quiet.Count > 0) a = quiet.Pop();
            if (a == null) a = Voice();
            a.transform.position = at;
            a.gameObject.SetActive(true);
            a.PlayOneShot(crash, 1f);
            loud.Enqueue((a, Time.time + crash.length + .2f));
        }

        AudioSource Voice()
        {
            var go = new GameObject("Eagle breach sound");
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 6f;
            a.maxDistance = 55f;
            a.dopplerLevel = 0f;
            SectionSoundGate.Gate(a);
            return a;
        }

        void OnDestroy()
        {
            foreach (var cut in cuts.Values) cut.Destroy();
            cuts.Clear();
            cutting.Clear();
            foreach (var go in parts) if (go != null) Destroy(go);
            parts.Clear();
        }
    }
}
