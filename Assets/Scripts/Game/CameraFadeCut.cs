using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.Game
{
    // R1240 (12-31, the user on the picture of a pawn behind a balustrade: "이런 난간같은 것도 전부 반투명한 소품으로 보이게
    // 하면 안 돼?"). Most railings are one model with the floor or the balcony they stand on, so the model cannot be faded:
    // the part of it that stands in an obstacle's box (its collider) is taken out while it is faded. The model's renderer is
    // given a copy of its mesh without those triangles, and a renderer of the part's own stands in their place; both are put
    // back afterwards. A floor may have tens of thousands of triangles (all at once it took 40 ms), so it goes in small steps,
    // Budget ms a frame (one step of a big model may take longer), and the sorting of the triangles on another thread; the
    // silhouette shows meanwhile. Pictures only: no collider reads these meshes. A mesh without Read/Write stays whole.
    sealed class CameraFadeCut
    {
        // How far round the box the drawn thing may reach (m): to the sides, over it (a finial), under it (not the floor).
        const float Round = .2f, Over = .35f, Under = .02f, Reach = .4f;
        const int LeastTriangles = 8, MostKept = 12;
        const double Budget = 1.2;

        public struct Box { public Matrix4x4 to; public Vector3 min, max; }

        // A model's mesh as lists, and which of its triangles still are in it.
        internal sealed class Source
        {
            public MeshFilter filter;
            public Mesh whole, rest;
            public Vector3[] at, normals;
            public Vector4[] tangents;
            public Color[] colours;
            public readonly List<Vector4>[] uv = new List<Vector4>[4];
            public int[][] triangles;
            public bool[][] taken;
            public List<int>[] left;   // the triangles still in it
            public int parts;
            public float fine;     // thousandths of a metre in the mesh's own units
            public int[] island;   // of each point: the first point of the connected piece it belongs to
        }

        public sealed class Part
        {
            public MeshRenderer renderer, from;
            internal Source source;
            internal Mesh mesh;
            internal List<int>[] left;
            internal List<Vector2Int> triangles = new List<Vector2Int>();   // submesh, triangle
        }

        readonly Dictionary<MeshRenderer, Source> sources = new Dictionary<MeshRenderer, Source>();
        readonly List<MeshRenderer> gone = new List<MeshRenderer>();
        readonly Queue<IEnumerator> work = new Queue<IEnumerator>();
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();

        // The longest a frame's share of the work has taken (ms; the check).
        public double Longest;

        // A frame's share of what is asked for.
        public void Step()
        {
            if (work.Count == 0) return;
            clock.Restart();
            while (work.Count > 0 && clock.Elapsed.TotalMilliseconds < Budget)
            {
                var one = work.Peek();
                if (!one.MoveNext()) { work.Dequeue(); continue; }
                if (one.Current is Task task && !task.IsCompleted) break;
            }
            Longest = Math.Max(Longest, clock.Elapsed.TotalMilliseconds);
        }

        // All of it at once (it is over with this course).
        public void Finish()
        {
            while (work.Count > 0)
            {
                var one = work.Dequeue();
                while (one.MoveNext()) if (one.Current is Task task) task.Wait();
            }
        }

        // The box of a collider in its own frame's metres, grown by what the drawn thing may stand out of it.
        // Of a rail whose box reaches far down (CameraSight.Rail) only the uppermost `tall` metres (0: all of it).
        public static bool BoxOf(Collider c, float tall, out Box box, out Vector3 sides)
        {
            Vector3 centre, size;
            box = default;
            sides = default;
            switch (c)
            {
                case BoxCollider b: centre = b.center; size = b.size; break;
                case MeshCollider m when m.sharedMesh != null: centre = m.sharedMesh.bounds.center; size = m.sharedMesh.bounds.size; break;
                case CapsuleCollider p:
                    centre = p.center;
                    size = Vector3.one * (2f * p.radius);
                    size[Mathf.Clamp(p.direction, 0, 2)] = Mathf.Max(p.height, 2f * p.radius);
                    break;
                case SphereCollider s: centre = s.center; size = Vector3.one * (2f * s.radius); break;
                default: return false;
            }
            var t = c.transform;
            var scale = t.lossyScale;
            scale = new Vector3(Mathf.Max(Mathf.Abs(scale.x), 1e-4f), Mathf.Max(Mathf.Abs(scale.y), 1e-4f), Mathf.Max(Mathf.Abs(scale.z), 1e-4f));
            sides = Vector3.Scale(size, scale);
            box.to = Matrix4x4.Scale(scale) * t.worldToLocalMatrix;
            var middle = Vector3.Scale(centre, scale);
            var up = Quaternion.Inverse(t.rotation) * Vector3.up;
            int axis = Mathf.Abs(up.x) > Mathf.Abs(up.y) ? (Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : 2) : Mathf.Abs(up.y) > Mathf.Abs(up.z) ? 1 : 2;
            box.min = middle - sides * .5f - Vector3.one * Round;
            box.max = middle + sides * .5f + Vector3.one * Round;
            bool upright = up[axis] > 0f;
            if (tall > 0f && sides[axis] > tall)
            {
                if (upright) box.min[axis] += sides[axis] - tall;
                else box.max[axis] -= sides[axis] - tall;
            }
            box.min[axis] += Round - (upright ? Under : Over);
            box.max[axis] += (upright ? Over : Under) - Round;
            return true;
        }

        static bool In(in Box box, Vector3 p) =>
            p.x >= box.min.x && p.y >= box.min.y && p.z >= box.min.z && p.x <= box.max.x && p.y <= box.max.y && p.z <= box.max.z;

        // Whether a point (in the box's frame) is in it, the room round it left out.
        public static bool Holds(in Box box, Vector3 p) =>
            In(new Box { min = box.min + Vector3.one * Round, max = box.max - Vector3.one * Round }, p);

        // Asks for the part of a model in the box, drawn by a renderer of its own from then on; `done` gets null if next to
        // nothing of the model is there or its mesh cannot be read.
        public void Take(MeshRenderer from, Box box, Action<Part> done) => work.Enqueue(Taking(from, box, done));

        // The part is the model's again.
        public void Back(Part part) => work.Enqueue(Giving(part));

        IEnumerator Taking(MeshRenderer from, Box box, Action<Part> done)
        {
            if (from == null || from.isPartOfStaticBatch || !from.TryGetComponent(out MeshFilter filter)) { done(null); yield break; }
            var mesh = filter.sharedMesh;
            if (!sources.TryGetValue(from, out var s) || s.whole == null || (mesh != s.whole && mesh != s.rest))
            {
                if (mesh == null || !mesh.isReadable) { done(null); yield break; }
                var size = from.transform.lossyScale;
                s = new Source { fine = 1000f * Mathf.Max(Mathf.Abs(size.x), Mathf.Max(Mathf.Abs(size.y), Mathf.Abs(size.z))), filter = filter, whole = mesh, at = mesh.vertices, triangles = new int[mesh.subMeshCount][], taken = new bool[mesh.subMeshCount][], left = new List<int>[mesh.subMeshCount] };
                yield return null;
                for (int m = 0; m < s.triangles.Length && mesh != null; m++)
                {
                    s.triangles[m] = mesh.GetTopology(m) == MeshTopology.Triangles ? mesh.GetTriangles(m) : new int[0];
                    yield return null;
                }
                if (from == null || mesh == null) { done(null); yield break; }
                if (sources.Count >= MostKept) Forget();
                sources[from] = s;
            }
            var to = box.to * from.transform.localToWorldMatrix;
            var part = new Part { source = s, from = from };
            var task = Task.Run(() => Sort(s, box, to, part));
            yield return task;
            if (task.IsFaulted || from == null || s.filter == null || part.triangles == null) { done(null); yield break; }
            // what its own renderer needs of the points
            var whole = s.whole;
            if (s.normals == null)
            {
                s.normals = whole.normals;
                s.tangents = whole.tangents;
                yield return null;
                s.colours = whole.colors;
                for (int i = 0; i < s.uv.Length; i++)
                {
                    if (whole == null) { done(null); yield break; }
                    if (!whole.HasVertexAttribute(VertexAttribute.TexCoord0 + i)) continue;
                    s.uv[i] = new List<Vector4>();
                    whole.GetUVs(i, s.uv[i]);
                    yield return null;
                }
            }
            var own = new Points();
            task = Task.Run(() => own.Pick(s, part.triangles));
            yield return task;
            if (task.IsFaulted || from == null || s.filter == null || s.whole == null) { done(null); yield break; }
            part.mesh = own.ToMesh(s.whole.name + " (part)");
            yield return null;
            if (s.rest == null && s.whole != null)
            {
                s.rest = Object.Instantiate(s.whole);
                s.rest.name = s.whole.name + " (the rest)";
                s.rest.hideFlags = HideFlags.HideAndDontSave;
                yield return null;
            }
            // the triangles go from the one to the other in one frame
            if (from == null || s.filter == null) { Gone(part.mesh); done(null); yield break; }
            foreach (var one in part.triangles) s.taken[one.x][one.y] = true;
            s.parts++;
            for (int m = 0; m < s.left.Length; m++)
                if (part.left[m] != null) { s.left[m] = part.left[m]; s.rest.SetTriangles(s.left[m], m, false); }
            part.left = null;
            s.filter.sharedMesh = s.rest;
            var go = new GameObject(from.name + " (seen through)") { hideFlags = HideFlags.DontSave, layer = from.gameObject.layer };
            go.transform.SetParent(from.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = part.mesh;
            var r = part.renderer = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = from.sharedMaterials;
            r.shadowCastingMode = from.shadowCastingMode;
            r.receiveShadows = from.receiveShadows;
            r.lightProbeUsage = from.lightProbeUsage;
            r.reflectionProbeUsage = from.reflectionProbeUsage;
            r.renderingLayerMask = from.renderingLayerMask;
            if (from.HasPropertyBlock())
            {
                var block = new MaterialPropertyBlock();
                from.GetPropertyBlock(block);
                r.SetPropertyBlock(block);
            }
            done(part);
        }

        IEnumerator Giving(Part part)
        {
            var s = part.source;
            foreach (var one in part.triangles) s.taken[one.x][one.y] = false;
            s.parts--;
            if (s.filter != null && s.parts == 0)
            {
                for (int m = 0; m < s.left.Length; m++) s.left[m] = null;
                if (s.filter.sharedMesh == s.rest) s.filter.sharedMesh = s.whole;
            }
            else if (s.filter != null && s.rest != null)
            {
                foreach (var one in part.triangles)
                    for (int k = 0; k < 3; k++) s.left[one.x].Add(s.triangles[one.x][one.y * 3 + k]);
                for (int m = 0; m < s.left.Length; m++)
                    if (part.triangles.Exists(t => t.x == m)) s.rest.SetTriangles(s.left[m], m, false);
            }
            if (part.renderer != null) { part.renderer.enabled = false; Gone(part.renderer.gameObject); }
            Gone(part.mesh);
            yield break;
        }

        // On another thread: which points hang together (points in one place count as one).
        static int[] Islands(Source s)
        {
            var root = new int[s.at.Length];
            var first = new Dictionary<Vector3Int, int>(root.Length);
            for (int i = 0; i < root.Length; i++)
            {
                var key = Vector3Int.RoundToInt(s.at[i] * s.fine);
                if (first.TryGetValue(key, out int same)) root[i] = same;
                else first[key] = root[i] = i;
            }
            int Of(int i)
            {
                while (root[i] != i) i = root[i] = root[root[i]];
                return i;
            }
            foreach (var t in s.triangles)
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    int a = Of(t[i]);
                    root[Of(t[i + 1])] = a;
                    root[Of(t[i + 2])] = a;
                }
            for (int i = 0; i < root.Length; i++) root[i] = Of(i);
            return root;
        }

        // On another thread: the triangles still in the model that stand in the box, and the lists without them.
        static void Sort(Source s, Box box, Matrix4x4 to, Part part)
        {
            var inside = new bool[s.at.Length];
            for (int i = 0; i < inside.Length; i++) inside[i] = In(box, to.MultiplyPoint3x4(s.at[i]));
            // R1241: a post that stands a little out of the box goes whole, not in slices: a connected piece of which a triangle is
            // in the box and which ends within Reach of it.
            if (s.island == null) s.island = Islands(s);
            var spread = new Dictionary<int, (Vector3 min, Vector3 max)>();
            for (int m = 0; m < s.triangles.Length; m++)
                for (int i = 0, t0; i + 2 < s.triangles[m].Length; i += 3)
                {
                    var t = s.triangles[m];
                    if (inside[t0 = t[i]] && inside[t[i + 1]] && inside[t[i + 2]] && !spread.ContainsKey(s.island[t0]))
                        spread[s.island[t0]] = (Vector3.positiveInfinity, Vector3.negativeInfinity);
                }
            for (int i = 0; i < inside.Length; i++)
                if (spread.TryGetValue(s.island[i], out var b))
                {
                    var p = to.MultiplyPoint3x4(s.at[i]);
                    spread[s.island[i]] = (Vector3.Min(b.min, p), Vector3.Max(b.max, p));
                }
            var wide = new Box { min = box.min - Vector3.one * Reach, max = box.max + Vector3.one * Reach };
            var whole = new HashSet<int>();
            foreach (var pair in spread) if (In(wide, pair.Value.min) && In(wide, pair.Value.max)) whole.Add(pair.Key);
            for (int i = 0; i < inside.Length; i++) inside[i] |= whole.Contains(s.island[i]);
            var found = new List<Vector2Int>();
            part.left = new List<int>[s.triangles.Length];
            for (int m = 0; m < s.triangles.Length; m++)
            {
                var t = s.triangles[m];
                if (s.taken[m] == null) s.taken[m] = new bool[t.Length / 3];
                int before = found.Count;
                var left = new List<int>(t.Length);
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    if (s.taken[m][i / 3]) continue;
                    if (inside[t[i]] && inside[t[i + 1]] && inside[t[i + 2]]) found.Add(new Vector2Int(m, i / 3));
                    else { left.Add(t[i]); left.Add(t[i + 1]); left.Add(t[i + 2]); }
                }
                // (a list the mesh of the rest does not hold yet is laid in it as well)
                if (found.Count > before || (s.left[m] == null && s.rest != null)) part.left[m] = left;
            }
            part.triangles = found.Count >= LeastTriangles ? found : null;
        }

        // Forgets the models read whose parts are all back.
        public void Forget()
        {
            gone.Clear();
            foreach (var pair in sources)
                if (pair.Value.parts == 0) { Gone(pair.Value.rest); gone.Add(pair.Key); }
            foreach (var r in gone) sources.Remove(r);
        }

        // The points of a part, numbered anew.
        sealed class Points
        {
            Vector3[] at, normals;
            Vector4[] tangents;
            Color[] colours;
            readonly Vector4[][] uv = new Vector4[4][];
            List<int>[] lists;

            public void Pick(Source s, List<Vector2Int> triangles)
            {
                var number = new Dictionary<int, int>();
                var from = new List<int>();
                lists = new List<int>[s.triangles.Length];
                for (int m = 0; m < lists.Length; m++) lists[m] = new List<int>();
                foreach (var one in triangles)
                    for (int k = 0; k < 3; k++)
                    {
                        int v = s.triangles[one.x][one.y * 3 + k];
                        if (!number.TryGetValue(v, out int n)) { number[v] = n = from.Count; from.Add(v); }
                        lists[one.x].Add(n);
                    }
                at = Of(s.at, from);
                normals = Of(s.normals, from);
                tangents = Of(s.tangents, from);
                colours = Of(s.colours, from);
                for (int u = 0; u < uv.Length; u++) uv[u] = s.uv[u] == null || s.uv[u].Count != s.at.Length ? null : Of(s.uv[u], from);
            }

            static T[] Of<T>(IList<T> all, List<int> from)
            {
                if (all == null || all.Count == 0) return null;
                var a = new T[from.Count];
                for (int i = 0; i < a.Length; i++) a[i] = all[from[i]];
                return a;
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave, indexFormat = at.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(at);
                if (normals != null) mesh.SetNormals(normals);
                if (tangents != null) mesh.SetTangents(tangents);
                if (colours != null) mesh.SetColors(colours);
                for (int u = 0; u < uv.Length; u++) if (uv[u] != null) mesh.SetUVs(u, uv[u]);
                mesh.subMeshCount = lists.Length;
                for (int m = 0; m < lists.Length; m++) mesh.SetTriangles(lists[m], m, false);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        static void Gone(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
