using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChessFight.Game
{
    // Shapes only the follow camera bumps into (12-16, the user: "나이트 마구간 왕궁 주방 시계탑 연무뜰 벽이랑 기물이 가까울 때
    // 카메라가 뚫리는 것 조사 하고 뚫리는 부분이 있으면 고쳐"; R1072 · R1080 · R1097 · R1098, and R1083 the portrait gallery).
    // The camera (OrbitCamera) stops at colliders; a map's Blender models carry none - the grey boxes under them keep the
    // builder's colliders and stop drawing - so where a model stands proud of its grey box (0.2 - 0.9 m on the new maps:
    // timber frames, roofs, arcade piers, the kitchen's columns and vault) the camera came up to it or into it and the
    // player saw through. Copies of those models' meshes live here, in a physics scene of their own: nothing of the game's
    // physics, a piece, a query, a device or the network ever meets them; only OrbitCamera asks (Free, Touches), next to
    // its own query of the game's colliders. CameraShells (PawnRush) chooses the models and adds them; a shell follows its
    // model if that moves (Sync, once a frame before the camera) and goes when its model goes.
    public static class CameraSolids
    {
        // Off: the camera as before (a switch for the scan's comparison, PawnRushCameraClip -ccNoBlockers).
        public static bool Enabled = true;

        sealed class Shell
        {
            public Transform source, body;
            public Vector3 position, scale;
            public Quaternion rotation;
            public int still, next;   // frames it has not moved; the frame it is looked at next
            public int id;            // its collider's (R1127 ⑤: SourceOf)
        }

        static Scene scene;
        static PhysicsScene physics;
        static readonly List<Shell> shells = new List<Shell>();
        static readonly RaycastHit[] hits = new RaycastHit[16];
        static readonly Collider[] found = new Collider[2];
        // R1127 ⑤: each shell's model, by the shell's collider (the round window takes that model out of its picture)
        static readonly Dictionary<int, Transform> sources = new Dictionary<int, Transform>();
        // R1153: the shells that are only some faces of their model (CameraShells.OnlyOut), by their colliders: open, with no
        // inside of their own that faces entered and left would tell (CameraSight.InPart).
        static readonly HashSet<int> parts = new HashSet<int>();
        static int syncedFrame = -1;

        public static int Count => shells.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { shells.Clear(); faces.Clear(); sources.Clear(); parts.Clear(); scene = default; Enabled = true; syncedFrame = -1; }

        // A loaded scene of its own; a single-mode scene load unloads it with the shells in it - made again on the next Add.
        static bool Live => scene.IsValid() && scene.isLoaded;

        // A camera-only copy of `mesh` where `source` stands (mesh in source's space; readable in a player build, or its
        // collision baked already with Physics.BakeMesh). `part`: the mesh is only some of the model's faces. Returns the
        // shell's object, for Remove.
        public static GameObject Add(Transform source, Mesh mesh, bool part = false)
        {
            if (source == null || mesh == null) return null;
            if (!Live)
            {
                scene = SceneManager.CreateScene("Camera solids " + Random.Range(0, 1 << 30), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                physics = scene.GetPhysicsScene();
            }
            var go = new GameObject(source.name);
            SceneManager.MoveGameObjectToScene(go, scene);
            var s = new Shell { source = source, body = go.transform, position = source.position, rotation = source.rotation, scale = source.lossyScale };
            go.transform.SetPositionAndRotation(s.position, s.rotation);
            go.transform.localScale = s.scale;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            s.id = collider.GetInstanceID();
            sources[s.id] = source;
            if (part) parts.Add(s.id);
            shells.Add(s);
            return go;
        }

        // (Sync drops it from the list once it is gone)
        public static void Remove(GameObject shell)
        {
            if (shell != null) Object.Destroy(shell);
        }

        // R1131 (7): every shell of a model that is no longer drawn (a course eagle broke it): gone now.
        public static void Drop(Transform source)
        {
            if (source == null) return;
            for (int i = shells.Count - 1; i >= 0; i--)
            {
                var s = shells[i];
                if (s.source != source) continue;
                if (s.body != null) Object.Destroy(s.body.gameObject);
                sources.Remove(s.id);
                shells.RemoveAt(i);
            }
        }

        // Shells after their models (a model on a moving device), gone ones dropped. Once a frame (the camera calls it). A
        // shell whose model has stood still for 2 s is looked at every 30th frame only (most never move); one that moves
        // is followed every frame again.
        public static void Sync()
        {
            if (syncedFrame == Time.frameCount || shells.Count == 0) return;
            int frame = syncedFrame = Time.frameCount;
            bool moved = false;
            for (int i = shells.Count - 1; i >= 0; i--)
            {
                var s = shells[i];
                if (s.body == null) { sources.Remove(s.id); parts.Remove(s.id); shells.RemoveAt(i); continue; }
                if (frame < s.next) continue;
                if (s.source == null) { Object.Destroy(s.body.gameObject); sources.Remove(s.id); parts.Remove(s.id); shells.RemoveAt(i); continue; }
                Vector3 p = s.source.position;
                Quaternion r = s.source.rotation;
                if (p == s.position && r == s.rotation)
                {
                    s.still++;
                    s.next = frame + (s.still > 120 ? 30 : 1);
                    continue;
                }
                s.still = 0;
                s.next = frame + 1;
                s.position = p; s.rotation = r;
                s.body.SetPositionAndRotation(p, r);
                moved = true;
            }
            if (shells.Count == 0) { faces.Clear(); sources.Clear(); parts.Clear(); }   // the meshes went with their section
            if (moved) Physics.SyncTransforms();
        }

        // How far a sphere of `radius` goes from `from` along `dir` (unit) before a shell, up to `reach`; a shell the sphere
        // already touches at `from` does not count (as OrbitCamera.Free). R1127 ②: nor a thin part standing free - a
        // post, a rail, a rung - and a model merged into one mesh is followed on past such a part to its first wall
        // (CameraThin; `own`: the followed body, whose colliders are no wall behind a part either).
        public static float Free(Vector3 from, float radius, Vector3 dir, float reach, Transform own = null)
        {
            if (!Enabled || shells.Count == 0 || !Live) return reach;
            int n = physics.SphereCast(from, radius, dir, hits, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].distance > 0f && !Front(hits[i], dir)) hits[i].distance = -1f;
            return CameraThin.Sweep(hits, n, from, dir, reach, radius, own);
        }

        // Whether a line from `from` along `dir` (unit) meets a shell within `reach`, and where (CameraThin's lines).
        public static bool Meets(Vector3 from, Vector3 dir, float reach, out RaycastHit hit)
        {
            hit = default;
            return Enabled && shells.Count > 0 && Live && reach > 0f
                && physics.Raycast(from, dir, out hit, reach, ~0, QueryTriggerInteraction.Ignore);
        }

        // R1127 ⑤: every shell a line from `from` along `dir` (unit) meets within `reach` (where it enters each), into
        // `into`; how many.
        public static int All(Vector3 from, Vector3 dir, float reach, RaycastHit[] into) =>
            Enabled && shells.Count > 0 && Live && reach > 0f ? physics.Raycast(from, dir, into, reach, ~0, QueryTriggerInteraction.Ignore) : 0;

        // R1127 ⑤: the model a shell was made of (null: not a shell, or its model is gone).
        public static Transform SourceOf(Collider shell) =>
            shell != null && sources.TryGetValue(shell.GetInstanceID(), out var source) && source != null ? source : null;

        // R1153: whether a shell is only some faces of its model, and whether there is any such shell.
        public static bool IsPart(Collider shell) => parts.Count > 0 && shell != null && parts.Contains(shell.GetInstanceID());
        public static bool AnyParts => Enabled && parts.Count > 0 && Live;

        // A sweep meets a shell's faces from both sides. Seen from behind - the sweep starting inside the model, where a
        // piece stands inside a model wider than its collider - the face is the way out, not a wall: without this the camera
        // stayed in there (the scan: the kitchen's column plinths, 9,880 poses before the shells, 23,592 with them).
        static readonly Dictionary<Mesh, (Vector3[] v, int[] t)> faces = new Dictionary<Mesh, (Vector3[], int[])>();

        static bool Front(RaycastHit hit, Vector3 dir)
        {
            if (!(hit.collider is MeshCollider mc) || mc.sharedMesh == null || hit.triangleIndex < 0) return true;
            var mesh = mc.sharedMesh;
            if (!faces.TryGetValue(mesh, out var f))
            {
                if (!mesh.isReadable) return true;
                faces[mesh] = f = (mesh.vertices, mesh.triangles);
            }
            int k = hit.triangleIndex * 3;
            if (k + 2 >= f.t.Length) return true;
            Vector3 a = f.v[f.t[k]], b = f.v[f.t[k + 1]], c = f.v[f.t[k + 2]];
            // Unity's face normal (clockwise front), into the world with the inverse transpose (any scale)
            Vector3 normal = mc.transform.worldToLocalMatrix.transpose.MultiplyVector(Vector3.Cross(b - a, c - a));
            return Vector3.Dot(normal, dir) <= 0f;
        }

        // Whether a shell is within `radius` of `at` (OrbitCamera.NearFor: then the near plane comes in).
        public static bool Touches(Vector3 at, float radius)
        {
            if (!Enabled || shells.Count == 0 || !Live) return false;
            return physics.OverlapSphere(at, radius, found, ~0, QueryTriggerInteraction.Ignore) > 0;
        }
    }
}
