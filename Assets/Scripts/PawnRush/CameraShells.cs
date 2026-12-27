using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The follow camera's walls from a section's models (12-16, the user: "나이트 마구간 왕궁 주방 시계탑 연무뜰 벽이랑 기물이 가까울
    // 때 카메라가 뚫리는 것 조사 하고 뚫리는 부분이 있으면 고쳐", then "왕실 초상화 회랑도 ... 이 맵도 점검해"; R1072 · R1080 · R1097
    // · R1098 · R1083). A map's builder adds it to Content in Play next to the dressing. Once the dressing has laid its models
    // (the drawn renderers under Content stop changing), each solid-looking model becomes a camera-only shell (CameraSolids):
    // the camera stops in front of it as in front of a grey box, and the near plane comes in beside it, so it no longer
    // goes into a timber frame, a roof, an arcade pier or a column that stands proud of its grey box. Nothing else changes:
    // the shells are in a physics scene of their own - no piece, device, check or packet meets them.
    //
    // Taken: MeshRenderers drawn up close (an LOD group's level 1, the lighter, where it has one - the shape within a few cm
    // - else level 0), opaque, readable (a player build can only use those), at least 0.4 m long and 0.12 m across.
    // Not taken: what a piece or the camera passes through or that moves on its own - effects, fire, water, cloth, nets, flags,
    // banners, ropes, people (rigged, skinned or animated), see-through parts (CameraSeeThrough), water (WaterZone); a
    // grey box still drawn (it has its collider already). Collision is baked on worker threads (Physics.BakeMesh) so the
    // shells cost no frame.
    public sealed class CameraShells : MonoBehaviour
    {
        // Off: no shells (the scan's -ccNoBlockers sets CameraSolids.Enabled instead, which also covers shells made already).
        public static bool Build = true;

        // R1153 (12-25, the rook rampart): over zero, only the part of a model that stands out of the game's colliders by more
        // than this (m) becomes its shell, and to CameraSight that shell is never a wall (its source is a bare transform): what
        // hides the piece stays for the grey boxes to say. For a castle whose models are merged by the stretch: as whole shells
        // each merlon between the camera and the piece was a wall 16 m long, and the camera came in at every one of them, where
        // the grey box's own merlon - an obstacle (R1127) - lets it stay. Zero: whole models, as on the maps before.
        public float OnlyOut;
        // On: whole models whatever OnlyOut says (a switch for the scan's comparison, PawnRushCameraClip -ccWhole).
        public static bool Whole;

        const float MinLength = .4f, MinAcross = .12f;
        static readonly HashSet<string> Skip = new HashSet<string>
        {
            "fx", "fire", "fires", "ember", "embers", "flame", "flames", "smoke", "steam", "spark", "sparks", "water", "cloth",
            "flag", "flags", "banner", "banners", "rope", "ropes", "halyard", "halyards", "person", "people", "cook", "cooks",
            "rigged", "worker", "workers", "curtain", "curtains", "glass", "light", "glow", "net", "nets", "netting",
            // R1118: what a shader lays from a buffer (the stables' straw strands, the splashes)
            "particle", "particles", "strand", "strands",
        };

        readonly List<GameObject> made = new List<GameObject>();
        readonly List<Mesh> cut = new List<Mesh>();   // OnlyOut's own meshes
        public bool Done { get; private set; }
        public int Made => made.Count;
        // the shells' triangles (each mesh once), for the scan's report
        public long Triangles { get; private set; }

        IEnumerator Start()
        {
            if (!Build || !Application.isPlaying) { Done = true; yield break; }
            // the dressing lays its models over the first frames (and swaps meshes for its z-fighting pushes): wait until
            // the drawn renderers under Content have stood still for half a second, two seconds at most... then twelve
            float since = Time.unscaledTime, still = Time.unscaledTime;
            int last = -1;
            while (Time.unscaledTime - since < 12f)
            {
                int now = Signature();
                if (now != last) { last = now; still = Time.unscaledTime; }
                else if (Time.unscaledTime - still > .5f && Time.unscaledTime - since > 2f) break;
                yield return null;
            }
            var chosen = Choose();
            // Only what stands out of the game's own colliders: a model lying on its grey box (a wall's face, a floor) is
            // held off by that box already. Up to 512 of its triangles looked at, their corners and middles (a face can span
            // open air between two walls it touches only at its corners); at most 3 ms a frame.
            var kept = new List<(Transform, Mesh)>();
            var corners = new Dictionary<Mesh, (Vector3[], int[])>();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            bool part = OnlyOut > 0f && !Whole;
            foreach (var (source, mesh) in chosen)
            {
                if (clock.ElapsedMilliseconds > 3) { yield return null; clock.Restart(); }
                if (source == null) continue;
                if (!corners.TryGetValue(mesh, out var vt)) corners[mesh] = vt = (mesh.vertices, mesh.triangles);
                if (!Sane(mesh, vt.Item1)) continue;
                if (!part)
                {
                    if (Proud(source.localToWorldMatrix, vt.Item1, vt.Item2)) kept.Add((source, mesh));
                    continue;
                }
                // OnlyOut: every corner is looked at once, a large face's middle too; the faces with one of them outside stay
                Vector3[] v = vt.Item1;
                int[] t = vt.Item2;
                var to = source.localToWorldMatrix;
                var state = new byte[v.Length];   // 0 not looked at yet, 1 in or on a collider, 2 out
                var faces = new List<int>();
                for (int i = 0; i + 2 < t.Length && source != null; i += 3)
                {
                    if (clock.ElapsedMilliseconds > 3)
                    {
                        yield return null;
                        clock.Restart();
                        if (source == null) break;
                        to = source.localToWorldMatrix;   // a device has moved on, and its colliders with it
                    }
                    bool outside = false;
                    for (int k = 0; k < 3; k++)
                    {
                        int c = t[i + k];
                        if (state[c] == 0) state[c] = (byte)(Off(to, v[c], OnlyOut) ? 2 : 1);
                        outside |= state[c] == 2;
                    }
                    if (!outside)
                    {
                        Vector3 a = to.MultiplyPoint3x4(v[t[i]]), b = to.MultiplyPoint3x4(v[t[i + 1]]), c = to.MultiplyPoint3x4(v[t[i + 2]]);
                        if (Mathf.Max((b - a).sqrMagnitude, Mathf.Max((c - b).sqrMagnitude, (a - c).sqrMagnitude)) > 1f)
                            outside = Off(to, (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f, OnlyOut);
                    }
                    if (outside) { faces.Add(t[i]); faces.Add(t[i + 1]); faces.Add(t[i + 2]); }
                }
                if (source == null || faces.Count == 0) continue;
                var at = new GameObject(source.name + " (camera)").transform;
                at.SetParent(source, false);
                kept.Add((at, Part(mesh.name, v, faces)));
            }
            Flush = chosen.Count - kept.Count;
            chosen = kept;
            var unique = new List<Mesh>();
            var seen = new HashSet<Mesh>();
            foreach (var (_, mesh) in chosen) if (seen.Add(mesh)) unique.Add(mesh);
            foreach (var m in unique) for (int s = 0; s < m.subMeshCount; s++) Triangles += m.GetIndexCount(s) / 3;
            var ids = new NativeArray<int>(unique.Count, Allocator.Persistent);
            for (int i = 0; i < unique.Count; i++) ids[i] = unique[i].GetInstanceID();
            var job = new BakeJob { ids = ids }.Schedule(unique.Count, 1);
            try
            {
                while (!job.IsCompleted) yield return null;
            }
            finally
            {
                job.Complete();
                ids.Dispose();
            }
            foreach (var (source, mesh) in chosen)
                if (source != null) made.Add(CameraSolids.Add(source, mesh, part));
            Done = true;
        }

        // the models left out for lying on their grey boxes (for the scan's report)
        public int Flush { get; private set; }

        const float FlushGap = .06f;

        // R1118: its corners are a shape's: finite and inside the mesh's own box (a metre over), the box itself not past
        // 500 m. A mesh whose shape a shader builds from a buffer keeps whatever its vertex memory held - on some PCs of
        // the 12-18 build test the stables' straw strands ("KS straw particles") became camera walls with triangles over
        // 500 m long ("카메라가 ... 움직일 때마다 걸리고", "어떤 유저는 너무 카메라가 울렁 거린대").
        static bool Sane(Mesh mesh, Vector3[] v)
        {
            var box = mesh.bounds;
            var size = box.size;
            if (!(size.x <= 500f && size.y <= 500f && size.z <= 500f)) return false;
            box.Expand(2f);
            int step = Mathf.Max(1, v.Length / 1024);
            for (int i = 0; i < v.Length; i += step)
            {
                var p = v[i];
                if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || !box.Contains(p)) return false;
            }
            return true;
        }

        static bool Proud(Matrix4x4 toWorld, Vector3[] v, int[] t)
        {
            int count = t.Length / 3, step = Mathf.Max(1, count / 512);
            for (int i = 0; i < count; i += step)
            {
                Vector3 a = v[t[3 * i]], b = v[t[3 * i + 1]], c = v[t[3 * i + 2]];
                if (Off(toWorld, (a + b + c) / 3f) || Off(toWorld, a) || Off(toWorld, b) || Off(toWorld, c)) return true;
            }
            return false;
        }

        static bool Off(Matrix4x4 toWorld, Vector3 p, float gap = FlushGap) => !Physics.CheckSphere(toWorld.MultiplyPoint3x4(p), gap, ~0, QueryTriggerInteraction.Ignore);

        struct BakeJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<int> ids;
            public void Execute(int i) => Physics.BakeMesh(ids[i], false);
        }

        // OnlyOut: a mesh of these faces (three corners each) of a model, with no other corners in it.
        Mesh Part(string name, Vector3[] v, List<int> faces)
        {
            var at = new Dictionary<int, int>();
            var corners = new List<Vector3>();
            for (int i = 0; i < faces.Count; i++)
            {
                if (!at.TryGetValue(faces[i], out int k)) { at[faces[i]] = k = corners.Count; corners.Add(v[faces[i]]); }
                faces[i] = k;
            }
            var mesh = new Mesh { name = name + " (camera)", indexFormat = corners.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(corners);
            mesh.SetTriangles(faces, 0);
            cut.Add(mesh);
            return mesh;
        }

        void OnDestroy()
        {
            foreach (var go in made) CameraSolids.Remove(go);
            made.Clear();
            foreach (var mesh in cut) if (mesh != null) Destroy(mesh);
            cut.Clear();
        }

        int Signature()
        {
            int h = 17;
            foreach (var r in GetComponentsInChildren<MeshRenderer>(false))
                if (r.enabled) h = h * 31 + r.GetInstanceID() + (r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null ? f.sharedMesh.GetInstanceID() : 0);
            return h;
        }

        List<(Transform, Mesh)> Choose()
        {
            // per LOD group: its level 1 if it has one, else level 0; the other levels never
            var pick = new HashSet<Renderer>();
            var inGroup = new HashSet<Renderer>();
            foreach (var g in GetComponentsInChildren<LODGroup>(false))
            {
                if (!g.enabled) continue;
                var lods = g.GetLODs();
                for (int i = 0; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers) if (r != null) inGroup.Add(r);
                int use = lods.Length > 1 && Has(lods[1].renderers) ? 1 : 0;
                if (lods.Length > 0) foreach (var r in lods[use].renderers) if (r != null) pick.Add(r);
            }
            var list = new List<(Transform, Mesh)>();
            foreach (var r in GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled || (inGroup.Contains(r) && !pick.Contains(r))) continue;
                if (Eligible(r, transform)) list.Add((r.transform, r.GetComponent<MeshFilter>().sharedMesh));
            }
            return list;
        }

        // Whether a drawn renderer under `content` makes a shell (all but the LOD choice). PawnRushCameraClip asks it too, to
        // tell what the camera is meant to pass through (fire, water, cloth, people) from a wall it went into.
        public static bool Eligible(Renderer r, Transform content)
        {
            if (!(r is MeshRenderer) || !r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) return false;
            var mesh = f.sharedMesh;
            if (!mesh.isReadable || mesh.vertexCount < 3 || !TriangleList(mesh)) return false;
            // R1118: positions of its own, three floats a corner - not a shape a shader builds from a buffer (the stables'
            // straw strands: four half floats nobody wrote; Sane checks the rest)
            if (mesh.GetVertexAttributeFormat(VertexAttribute.Position) != VertexAttributeFormat.Float32
                || mesh.GetVertexAttributeDimension(VertexAttribute.Position) != 3) return false;
            if (r.TryGetComponent(out Collider own) && own.enabled && !own.isTrigger) return false;   // a grey box still drawn
            var size = r.bounds.size;
            float a = Mathf.Max(size.x, Mathf.Max(size.y, size.z)), c = Mathf.Min(size.x, Mathf.Min(size.y, size.z)), b = size.x + size.y + size.z - a - c;
            if (a < MinLength || b < MinAcross) return false;
            return Opaque(r) && !Passable(r.transform, content);
        }

        // Whether the camera is meant to pass through it: on the way from `content` down, something a piece or the camera
        // passes through, or that moves by itself (the size, the material and readability aside).
        public static bool PassThrough(Renderer r, Transform content) => r is SkinnedMeshRenderer || !Opaque(r) || Passable(r.transform, content);

        static bool Has(Renderer[] rs)
        {
            foreach (var r in rs) if (r != null) return true;
            return false;
        }

        static bool TriangleList(Mesh m)
        {
            for (int i = 0; i < m.subMeshCount; i++) if (m.GetTopology(i) != MeshTopology.Triangles) return false;
            return true;
        }

        static bool Opaque(Renderer r)
        {
            foreach (var m in r.sharedMaterials) if (m != null && m.renderQueue >= 2900) return false;
            return true;
        }

        // something on the way from Content down to it that a piece or the camera passes through, or that moves by itself
        static bool Passable(Transform t, Transform content)
        {
            for (var x = t; x != null && x != content; x = x.parent)
            {
                if (x.TryGetComponent(out CameraSeeThrough _) || x.TryGetComponent(out WaterZone _) || x.TryGetComponent(out Animator _)
                    || x.TryGetComponent(out Animation _) || x.TryGetComponent(out ParticleSystem _) || x.TryGetComponent(out Cloth _)) return true;
                if (Named(x.name)) return true;
            }
            return false;
        }

        static readonly char[] Split = { ' ', '_', '-', '/', '(', ')', '.', '\'' };

        static bool Named(string name)
        {
            foreach (var word in name.ToLowerInvariant().Split(Split, System.StringSplitOptions.RemoveEmptyEntries))
                if (Skip.Contains(word)) return true;
            return false;
        }
    }
}
