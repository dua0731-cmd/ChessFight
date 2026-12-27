using System.Collections;
using System.Collections.Generic;
using ChessFight.Gameplay;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChessFight.PawnRush
{
    // R1131 (7) (the user 12-24: "현재 콜라이더가 들어가있지 않은 벽들도 많은데, 독수리가 그런 벽들을 뚫고 가는 경우가 많아.
    // 독수리, 독수리에 매달린 플레이어 캐릭터 모두 자연스럽게 날아가는 것처럼 보이게 여유롭게 공간을 확보해서 비행하도록"):
    // what a section draws, as walls for its eagles' ways. The planner (CourseEaglePlanner) saw colliders only, and a map's
    // models carry none - the grey boxes under them keep the builder's colliders and stop drawing - so where a model reaches
    // past its grey box (a wall up to a roof the grey box never had, an arch, a beam, a chandelier, the gallery's frames)
    // the eagle and the pawn under it flew through it. Copies of the section's drawn models live here, in a physics scene
    // of their own (as CameraSolids' for the camera): nothing of the game meets them; only the planner asks (Room, Ray,
    // Near), next to its own queries of the game's colliders.
    //
    // Taken: MeshRenderers drawn up close (an LOD group's level 1 where it has one, as CameraShells: the shape within a few
    // cm), readable (a player build can only read those; the same models on every PC, so every PC plans the same ways), at
    // least 0.4 m long and 0.12 m across, opaque or glass (a window, a skylight, a glass globe). Not taken: effects, fire,
    // smoke, steam, water, glows and light shafts, people, what moves by itself (an animator, cloth, particles) or with a
    // device (under an Obstacle or a body - the planner keeps clear of those by their colliders' sweep), a grey box still
    // drawn (its collider is there already).
    // Breakable (the user: "초상화 회랑처럼 좁은 공간에서는 벽을 부숴도 상관없어"): a model standing free - no collider of the
    // game mostly inside it, not named as what holds a room up or is stood on (a floor, a wall, a ceiling, a stair ...) -
    // small enough to go whole (SmashSize; in the portrait gallery bigger, and its named partitions and portraits): the way
    // may go through it at a price (CourseEagleHints.WallBreakCost) and the eagle breaks it as it comes (CourseEagleFlights).
    //
    // Built over a few frames from the relief's 5 s notice on (CourseEagles.Prepare; the meshes' collision is baked on
    // worker threads, Physics.BakeMesh), or at the relief itself; the ways are planned once it is done.
    public sealed class CourseEagleWalls : MonoBehaviour
    {
        /// <summary>Off: no walls from models (the planner sees the game's colliders only, as before 12-24).</summary>
        public static bool Build = true;

        /// <summary>What a shell is to the eagle (CourseEaglePlanner's room codes).</summary>
        public const byte Solid = 1, Smash = 3, Through = 4;

        const float MinLength = .4f, MinAcross = .12f;
        /// <summary>A model broken whole is at most this long and this big (m, m³; the portrait gallery's hinted sizes).</summary>
        const float SmashSize = 5f, SmashVolume = 60f, SmashSizeHinted = 8f, SmashVolumeHinted = 160f;
        /// <summary>A collider of the game this much (of its box) inside a model's box: the model draws it - never broken.</summary>
        const float Covered = .4f;
        const double SliceMs = 4;

        // Not walls: what a pawn or the eagle passes through, or what moves by itself (whole words of an object's name or
        // of a parent's, as CameraShells.Skip; glass and curtains are walls here).
        static readonly HashSet<string> Skip = new HashSet<string>
        {
            "fx", "vfx", "fire", "fires", "ember", "embers", "flame", "flames", "smoke", "steam", "spark", "sparks", "sparkle",
            "water", "splash", "splashes", "light", "lights", "glow", "glows", "halo", "shaft", "shafts", "ray", "rays", "godray",
            "godrays", "fog", "mist", "haze", "dust", "cloud", "clouds", "sky", "skybox", "volume", "caustic", "caustics",
            "particle", "particles", "strand", "strands", "trail", "trails", "decal", "decals", "shadow", "shadows", "guide",
            "person", "people", "cook", "cooks", "worker", "workers", "rigged", "guest", "guests", "waiter", "waiters",
        };
        // Drawn see-through but a wall all the same.
        static readonly HashSet<string> Glass = new HashSet<string>
        {
            "glass", "window", "windows", "pane", "panes", "skylight", "skylights", "lens", "dome", "globe", "crystal",
        };
        // Never broken: what holds a room up, what is stood on.
        static readonly HashSet<string> Keep = new HashSet<string>
        {
            "floor", "floors", "wall", "walls", "mass", "rail", "rails", "deck", "ledge", "ceiling", "ceilings", "roof", "roofs",
            "stair", "stairs", "step", "steps", "ground", "platform", "balcony", "bridge", "vault", "dome", "pillar", "pillars",
            "column", "columns", "tower", "shell", "room", "hall", "landing", "ramp", "slab",
        };
        static readonly char[] Split = { ' ', '_', '-', '/', '(', ')', '.', '\'', ',' };

        PawnRushSection section;
        Scene scene;
        PhysicsScene physics;
        IEnumerator work;
        Coroutine running;
        bool hurry;
        readonly Dictionary<int, byte> kinds = new Dictionary<int, byte>();
        readonly Dictionary<int, Renderer> sources = new Dictionary<int, Renderer>();
        readonly List<GameObject> made = new List<GameObject>();
        readonly Collider[] found = new Collider[64];
        readonly Collider[] near = new Collider[64];
        readonly RaycastHit[] rays = new RaycastHit[16];

        public bool Ready { get; private set; }
        /// <summary>Shells made, of them breakable; drawn models left out for being unreadable; the shells' triangles.</summary>
        public int Count => made.Count;
        public int Breakables { get; private set; }
        public int Unreadable { get; private set; }
        /// <summary>Drawn models left out as no more than the grey box under them (Flush).</summary>
        public int Flushed { get; private set; }
        public long Triangles { get; private set; }
        /// <summary>How long it took from asked to ready (s).</summary>
        public float Seconds { get; private set; }

        bool Live => Ready && made.Count > 0 && scene.IsValid() && scene.isLoaded;

        /// <summary>The section's walls, made from now on if they are not (atOnce: finished in this frame).</summary>
        public static CourseEagleWalls For(PawnRushSection section, bool atOnce = false)
        {
            if (section == null) return null;
            if (!section.TryGetComponent(out CourseEagleWalls walls))
            {
                walls = section.gameObject.AddComponent<CourseEagleWalls>();
                walls.section = section;
                walls.work = walls.Make();
                if (!Build || !Application.isPlaying) walls.Ready = true;
                else if (!atOnce) walls.running = walls.StartCoroutine(walls.work);
            }
            if (atOnce && !walls.Ready)
            {
                if (walls.running != null) walls.StopCoroutine(walls.running);
                walls.running = null;
                walls.hurry = true;
                while (walls.work.MoveNext()) { }
                walls.Ready = true;   // (whatever was made, if the work had ended early)
            }
            return walls;
        }

        IEnumerator Make()
        {
            float began = Time.realtimeSinceStartup;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var stage = System.Diagnostics.Stopwatch.StartNew();
            // (PC check 14: the stables' walls 41 s, the flag yard's 60 s, of which work under 0.3 s - the slice's clock ran on
            // through the frame given back, so each frame after took one model: it starts again as the work does)
            bool Spent() => !hurry && clock.Elapsed.TotalMilliseconds >= SliceMs;
            // (PC check 13: the stables' walls took 17.8 s, 1217 shells, the flag yard's 7.7 s) what each part takes, said in the log
            double choosing = 0, checking = 0, bakingMs = 0, making = 0;
            var chosen = new List<(Renderer, Mesh)>();
            var all = section.GetComponentsInChildren<MeshRenderer>(false);
            var lods = Lods();
            for (int i = 0; i < all.Length; i++)
            {
                Take(all[i], lods, chosen);
                if (Spent()) { choosing += stage.Elapsed.TotalMilliseconds; yield return null; stage.Restart(); clock.Restart(); }
            }
            foreach (var r in section.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                TakeSkinned(r, chosen);
                if (Spent()) { choosing += stage.Elapsed.TotalMilliseconds; yield return null; stage.Restart(); clock.Restart(); }
            }
            choosing += stage.Elapsed.TotalMilliseconds;
            stage.Restart();
            string[] named = CourseEagleHints.Breakable(section.Id);
            bool hinted = named != null;
            var vertices = new List<Vector3>();
            var sane = new Dictionary<Mesh, bool>();
            var keep = new List<(Renderer, Mesh, bool)>();
            foreach (var (r, mesh) in chosen)
            {
                if (r == null) continue;
                if (!sane.TryGetValue(mesh, out bool ok))
                {
                    mesh.GetVertices(vertices);
                    sane[mesh] = ok = Sane(mesh, vertices);
                }
                if (!ok) continue;
                if (Flush(r)) { Flushed++; continue; }
                keep.Add((r, mesh, MayBreak(r, named, hinted)));
                if (Spent()) { checking += stage.Elapsed.TotalMilliseconds; yield return null; stage.Restart(); clock.Restart(); }
            }
            checking += stage.Elapsed.TotalMilliseconds;
            stage.Restart();
            // The collision of each mesh once, on two worker threads. (R1199: it was all of them - a big map's bake, 0.1 s, held
            // every worker at the first relief, and the frame's own jobs behind it: "[끊김] ... 첫 낙오자 구제" on the slower
            // PCs of 12-26, none where the bake took 0.06 s. The eagles' ways wait for it as before, a little longer.)
            var unique = new List<Mesh>();
            var seen = new HashSet<Mesh>();
            foreach (var (_, mesh, _) in keep) if (seen.Add(mesh)) unique.Add(mesh);
            foreach (var m in unique) for (int s = 0; s < m.subMeshCount; s++) Triangles += m.GetIndexCount(s) / 3;
            if (unique.Count > 0)
            {
                var ids = new NativeArray<int>(unique.Count, Allocator.Persistent);
                for (int i = 0; i < unique.Count; i++) ids[i] = unique[i].GetInstanceID();
                int half = (unique.Count + 1) / 2;
                var job = JobHandle.CombineDependencies(new BakeJob { ids = ids, from = 0 }.Schedule(half, default),
                                                        new BakeJob { ids = ids, from = 1 }.Schedule(unique.Count - half, default));
                JobHandle.ScheduleBatchedJobs();
                pending = job; pendingIds = ids; baking = true;
                try
                {
                    while (!hurry && !job.IsCompleted) yield return null;
                    clock.Restart();
                }
                finally
                {
                    EndBake();
                }
            }
            bakingMs = stage.Elapsed.TotalMilliseconds;
            stage.Restart();
            if (keep.Count > 0)
            {
                scene = SceneManager.CreateScene("Course eagle walls " + section.Id + " " + GetInstanceID(), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                physics = scene.GetPhysicsScene();
                foreach (var (r, mesh, mayBreak) in keep)
                {
                    if (r == null) continue;
                    var t = r.transform;
                    var go = new GameObject(r.name);
                    SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.SetPositionAndRotation(t.position, t.rotation);
                    // (PC check 14: a skinned model's pose is baked with its scale in it already - scaled again, the banquet
                    // hall's banners stood at y 388 and blocked its whole way, the library's giants at y 1003)
                    go.transform.localScale = posed.Contains(mesh) ? Vector3.one : t.lossyScale;
                    var c = go.AddComponent<MeshCollider>();
                    c.sharedMesh = mesh;
                    int id = c.GetInstanceID();
                    kinds[id] = mayBreak ? Smash : Solid;
                    sources[id] = r;
                    if (mayBreak) Breakables++;
                    made.Add(go);
                    if (Spent()) { making += stage.Elapsed.TotalMilliseconds; yield return null; stage.Restart(); clock.Restart(); }
                }
                Physics.SyncTransforms();
            }
            making += stage.Elapsed.TotalMilliseconds;
            Seconds = Time.realtimeSinceStartup - began;
            Ready = true;
            running = null;
            Debug.Log($"[PawnRush] 독수리가 보는 모델 벽 - {section.DisplayName}: {made.Count}개 (부술 수 있는 것 {Breakables}, 삼각형 {Triangles:N0}), " +
                      $"읽을 수 없어 뺀 모델 {Unreadable}, 회색 상자와 같아 뺀 모델 {Flushed}, {Seconds:0.00}초 " +
                      $"(고르기 {choosing / 1000:0.00}, 살피기 {checking / 1000:0.00}, 굽기 {bakingMs / 1000:0.00}, 만들기 {making / 1000:0.00}초 일함)");
        }

        JobHandle pending;
        NativeArray<int> pendingIds;
        bool baking;

        void EndBake()
        {
            if (!baking) return;
            baking = false;
            pending.Complete();
            pendingIds.Dispose();
        }

        void OnDestroy()
        {
            EndBake();   // (the section went while its meshes were being baked)
            if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
            made.Clear();
            foreach (var pose in poses) if (pose != null) Destroy(pose);
            poses.Clear();
            posed.Clear();
        }

        // ------------------------------------------------------------------ what the planner asks

        /// <summary>The worst a capsule from top to bottom, `radius` round, meets: 0 nothing, Solid, Through (a solid one,
        /// where soft: the planner's last try), Smash (only what may be broken).</summary>
        public byte Room(Vector3 top, Vector3 bottom, float radius, bool soft)
        {
            if (!Live) return 0;
            int n = physics.OverlapCapsule(top, bottom, radius, found, ~0, QueryTriggerInteraction.Ignore);
            byte worst = 0;
            for (int i = 0; i < n; i++)
            {
                if (found[i] == null || !found[i].enabled || !kinds.TryGetValue(found[i].GetInstanceID(), out byte k)) continue;
                if (k == Solid)
                {
                    if (!soft) return Solid;
                    worst = Through;
                }
                else if (worst == 0) worst = Smash;
            }
            return worst;
        }

        /// <summary>Whether anything of the walls is within `radius` of `at`.</summary>
        public bool Near(Vector3 at, float radius)
        {
            if (!Live) return false;
            int n = physics.OverlapSphere(at, radius, near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (near[i] != null && near[i].enabled) return true;
            return false;
        }

        /// <summary>How far a line from `from` along `dir` (unit) goes before the walls (faces from either side), -1 for not
        /// within `reach`; where.</summary>
        public float Ray(Vector3 from, Vector3 dir, float reach, out Vector3 point)
        {
            point = from;
            if (!Live || reach <= 0f) return -1f;
            bool was = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            int n = physics.Raycast(from, dir, rays, reach, ~0, QueryTriggerInteraction.Ignore);
            Physics.queriesHitBackfaces = was;
            float best = -1f;
            for (int i = 0; i < n; i++)
            {
                if (rays[i].collider == null || !rays[i].collider.enabled) continue;
                if (best < 0f || rays[i].distance < best) { best = rays[i].distance; point = rays[i].point; }
            }
            return best;
        }

        public float Ray(Vector3 from, Vector3 dir, float reach) => Ray(from, dir, reach, out _);

        /// <summary>The breakable shells a capsule meets, into `into` (each once); how many it met.</summary>
        public int Breaking(Vector3 top, Vector3 bottom, float radius, List<Collider> into)
        {
            if (!Live) return 0;
            int n = physics.OverlapCapsule(top, bottom, radius, found, ~0, QueryTriggerInteraction.Ignore), met = 0;
            for (int i = 0; i < n; i++)
            {
                var c = found[i];
                if (c == null || !c.enabled || !kinds.TryGetValue(c.GetInstanceID(), out byte k) || k != Smash) continue;
                met++;
                if (!into.Contains(c)) into.Add(c);
            }
            return met;
        }

        /// <summary>How many solid shells a capsule meets (the planner's notes: a way that had to go through a model).</summary>
        public int Solids(Vector3 top, Vector3 bottom, float radius)
        {
            if (!Live) return 0;
            int n = physics.OverlapCapsule(top, bottom, radius, found, ~0, QueryTriggerInteraction.Ignore), met = 0;
            for (int i = 0; i < n; i++)
                if (found[i] != null && found[i].enabled && kinds.TryGetValue(found[i].GetInstanceID(), out byte k) && k == Solid) met++;
            return met;
        }

        /// <summary>The solid shells a capsule meets, into `into` (each once).</summary>
        public void SolidsInto(Vector3 top, Vector3 bottom, float radius, List<Collider> into)
        {
            if (!Live) return;
            int n = physics.OverlapCapsule(top, bottom, radius, found, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (found[i] != null && found[i].enabled && kinds.TryGetValue(found[i].GetInstanceID(), out byte k) && k == Solid && !into.Contains(found[i]))
                    into.Add(found[i]);
        }

        /// <summary>The model a shell was made of (null: not a shell of these walls).</summary>
        public Renderer SourceOf(Collider shell) => shell != null && sources.TryGetValue(shell.GetInstanceID(), out var r) ? r : null;

        /// <summary>Whether a collider is one of these walls' shells.</summary>
        public bool IsShell(Collider c) => c != null && kinds.ContainsKey(c.GetInstanceID());

        // ------------------------------------------------------------------ choosing

        // Per LOD group: its level 0, what is drawn up close (12-24 diagnosis: the gallery's G8 vault and beams of level 1 are
        // not level 0's shape - the pawn touched level 0 3 cm from the way; the observatory's exit arch is level 0 only); the
        // other levels never. Item1: the renderers of any group, Item2: those picked.
        (HashSet<Renderer>, HashSet<Renderer>) Lods()
        {
            var pick = new HashSet<Renderer>();
            var inGroup = new HashSet<Renderer>();
            foreach (var g in section.GetComponentsInChildren<LODGroup>(false))
            {
                if (!g.enabled) continue;
                var lods = g.GetLODs();
                for (int i = 0; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers) if (r != null) inGroup.Add(r);
                if (lods.Length > 0) foreach (var r in lods[0].renderers) if (r != null) pick.Add(r);
            }
            return (inGroup, pick);
        }

        // (12-24 diagnosis: the library's giants beside the chess board, 35 x 45 x 53 m, are skinned - the pawn went 8 s
        // through one) A skinned model at least SkinnedMin long, as it stands as the walls are made (it may sway: it is a body
        // that stays where it is; one moved by a device or thrown about is left out as ever).
        const float SkinnedMin = 6f;
        readonly List<Mesh> poses = new List<Mesh>();
        readonly HashSet<Mesh> posed = new HashSet<Mesh>();

        void TakeSkinned(SkinnedMeshRenderer r, List<(Renderer, Mesh)> into)
        {
            if (r == null || !r.enabled || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly || r.sharedMesh == null) return;
            var size = r.bounds.size;
            if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < SkinnedMin || Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > 500f) return;
            if ((Chain(r.transform) & ChainOut) != 0) return;
            var pose = new Mesh { name = r.name + " (eagle walls pose)" };
            r.BakeMesh(pose);
            poses.Add(pose);
            posed.Add(pose);
            if (!Eligible(r, pose, true)) return;
            into.Add((r, pose));
        }

        void Take(MeshRenderer r, (HashSet<Renderer> inGroup, HashSet<Renderer> pick) lods, List<(Renderer, Mesh)> into)
        {
            if (r == null || !r.enabled || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly || (lods.inGroup.Contains(r) && !lods.pick.Contains(r))) return;
            if (!r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) return;
            if (!Eligible(r, f.sharedMesh)) return;
            if (!f.sharedMesh.isReadable) { Unreadable++; return; }
            into.Add((r, f.sharedMesh));
        }

        bool Eligible(Renderer r, Mesh mesh, bool skinned = false)
        {
            if (mesh.vertexCount < 3) return false;
            for (int i = 0; i < mesh.subMeshCount; i++) if (mesh.GetTopology(i) != MeshTopology.Triangles) return false;
            // positions of its own, three floats a corner (R1118: not a shape a shader builds from a buffer)
            if (mesh.GetVertexAttributeFormat(VertexAttribute.Position) != VertexAttributeFormat.Float32
                || mesh.GetVertexAttributeDimension(VertexAttribute.Position) != 3) return false;
            if (r.TryGetComponent(out Collider own) && own.enabled && !own.isTrigger) return false;   // a grey box still drawn
            var size = r.bounds.size;
            float a = Mathf.Max(size.x, Mathf.Max(size.y, size.z)), c = Mathf.Min(size.x, Mathf.Min(size.y, size.z)), b = size.x + size.y + size.z - a - c;
            if (a < MinLength || b < MinAcross || a > 500f) return false;
            byte chain = Chain(r.transform);
            if ((chain & ChainOut) != 0 || !skinned && (chain & ChainMoves) != 0) return false;
            bool seeThrough = false;
            foreach (var m in r.sharedMaterials) if (m != null && m.renderQueue >= 2900) seeThrough = true;
            if (seeThrough && (chain & ChainGlass) == 0) return false;
            return true;
        }

        // What an object and those over it (up to the section) say of the models under them, once each (12-24: asked of
        // every model's parents in turn, it was most of the choosing): ChainOut - an effect, a person, something moved by a
        // device or thrown about; ChainMoves - what moves by itself (an animator, cloth); ChainGlass - glass.
        const byte ChainOut = 1, ChainGlass = 2, ChainMoves = 4;
        readonly Dictionary<Transform, byte> chains = new Dictionary<Transform, byte>();

        byte Chain(Transform x)
        {
            if (x == null || x == section.transform) return 0;
            if (chains.TryGetValue(x, out byte k)) return k;
            k = Chain(x.parent);
            // (R1178) the mini-game's court the Course Prefab Test builds under the section: in a round it is the mini-game's,
            // not the section's - the test's walls as a round's (and not 50 000 - 240 000 more triangles to bake)
            if (x.name == SectionCourt.HolderName) k |= ChainOut;
            if ((k & ChainOut) == 0)
            {
                if (x.TryGetComponent(out Animator _) || x.TryGetComponent(out Animation _) || x.TryGetComponent(out Cloth _)) k |= ChainMoves;
                if (x.TryGetComponent(out WaterZone _) || x.TryGetComponent(out ParticleSystem _) || x.TryGetComponent(out Rigidbody _)
                    || x.TryGetComponent(out Obstacle _) || x.TryGetComponent(out CourseEagleBird _) || x.TryGetComponent(out ICharacterDriver _))
                    k |= ChainOut;
                else
                    foreach (var word in Words(x.name))
                    {
                        if (Skip.Contains(word)) { k |= ChainOut; break; }
                        if (Glass.Contains(word)) k |= ChainGlass;
                    }
            }
            chains[x] = k;
            return k;
        }

        // (12-24) A model drawn round a grey box of the game within FlushBy - its box's corners all inside one of its
        // colliders (a box, a ball, a capsule, a convex mesh) - adds nothing the planner does not see: no shell for it.
        const float FlushBy = .2f;

        bool Flush(Renderer r)
        {
            var box = r.bounds;
            int n = Physics.OverlapBoxNonAlloc(box.center, box.extents + Vector3.one * FlushBy, near, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = near[i];
                if (c == null || !c.enabled || c.isTrigger || c.attachedRigidbody != null || c is TerrainCollider) continue;
                if (c is MeshCollider mc && !mc.convex) continue;
                var cb = c.bounds;
                cb.Expand(FlushBy * 2f);
                if (!cb.Contains(box.min) || !cb.Contains(box.max)) continue;
                if (c.GetComponentInParent<Obstacle>() != null) continue;
                bool inside = true;
                for (int k = 0; k < 8 && inside; k++)
                {
                    var corner = new Vector3((k & 1) == 0 ? box.min.x : box.max.x, (k & 2) == 0 ? box.min.y : box.max.y, (k & 4) == 0 ? box.min.z : box.max.z);
                    inside = (c.ClosestPoint(corner) - corner).sqrMagnitude <= FlushBy * FlushBy;
                }
                if (inside) return true;
            }
            return false;
        }

        // Whether the eagle may break it (see the head of the file).
        bool MayBreak(Renderer r, string[] named, bool hinted)
        {
            var t = r.transform;
            var box = r.bounds;
            // The gallery's dressed partitions and portraits: a model mostly (60 %) within a collider that the section names as
            // breakable goes with it, whatever it is called or how big (as CourseEaglePlanner.InsideSmashed).
            if (named != null)
            {
                int m = Physics.OverlapBoxNonAlloc(box.center, box.extents, near, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < m; i++)
                    if (near[i] != null && !near[i].isTrigger && Named(near[i].transform, named) && MostlyIn(box, near[i].bounds)) return true;
            }
            foreach (var word in Words(t.name)) if (Keep.Contains(word)) return false;
            bool byName = false;
            if (named != null)
                for (var x = t; x != null && x != section.transform && !byName; x = x.parent)
                {
                    string name = x.name.ToLowerInvariant();
                    foreach (var b in named) if (name.Contains(b)) { byName = true; break; }
                }
            var size = box.size;
            float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z)), volume = size.x * size.y * size.z;
            if (!byName && (longest > (hinted ? SmashSizeHinted : SmashSize) || volume > (hinted ? SmashVolumeHinted : SmashVolume))) return false;
            // What draws a collider of the game (a column round its grey box, a balcony round its floor) stays: broken,
            // its collider would stand there unseen.
            int n = Physics.OverlapBoxNonAlloc(box.center, box.extents, near, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            if (n >= near.Length) return false;
            for (int i = 0; i < n; i++)
            {
                var c = near[i];
                if (c == null || c.isTrigger || c.attachedRigidbody != null) continue;
                var cb = c.bounds;
                if (Inside(cb.min.x, cb.max.x, box.min.x, box.max.x) * Inside(cb.min.y, cb.max.y, box.min.y, box.max.y)
                    * Inside(cb.min.z, cb.max.z, box.min.z, box.max.z) >= Covered) return false;
            }
            return true;
        }

        // How much of [lo, hi] is within [min, max] (a flat one: 1 or 0).
        static float Inside(float lo, float hi, float min, float max)
        {
            if (hi - lo < .02f) return (lo + hi) * .5f >= min && (lo + hi) * .5f <= max ? 1f : 0f;
            return Mathf.Max(0f, Mathf.Min(hi, max) - Mathf.Max(lo, min)) / (hi - lo);
        }

        // A collider the section names as breakable (CourseEaglePlanner.Breakable's rule: not by its own name a floor, wall, ...;
        // a name of its own or of one of three parents over it).
        bool Named(Transform t, string[] named)
        {
            string own = t.name.ToLowerInvariant();
            foreach (string keep in new[] { "floor", "wall", "mass", "rail", "deck", "ledge", "ceiling" })
                if (own.Contains(keep)) return false;
            for (int up = 0; up < 4 && t != null && t != section.transform; up++, t = t.parent)
            {
                string name = t.name.ToLowerInvariant();
                foreach (var b in named) if (name.Contains(b)) return true;
            }
            return false;
        }

        static bool MostlyIn(Bounds picture, Bounds box)
        {
            float volume = picture.size.x * picture.size.y * picture.size.z;
            if (volume <= 1e-6f) return false;
            box.Expand(.6f);
            Vector3 d = Vector3.Max(Vector3.zero, Vector3.Min(box.max, picture.max) - Vector3.Max(box.min, picture.min));
            return d.x * d.y * d.z >= .6f * volume;
        }

        static IEnumerable<string> Words(string name) => name.ToLowerInvariant().Split(Split, System.StringSplitOptions.RemoveEmptyEntries);

        // Its corners are a shape's: finite and inside the mesh's own box (a metre over), the box not past 500 m (as
        // CameraShells.Sane - R1118's straw strands).
        static bool Sane(Mesh mesh, List<Vector3> v)
        {
            var box = mesh.bounds;
            var size = box.size;
            if (!(size.x <= 500f && size.y <= 500f && size.z <= 500f)) return false;
            box.Expand(2f);
            int step = Mathf.Max(1, v.Count / 1024);
            for (int i = 0; i < v.Count; i += step)
            {
                var p = v[i];
                if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || !box.Contains(p)) return false;
            }
            return true;
        }

        // Every other mesh, one after another on one thread (IJobFor.Schedule).
        struct BakeJob : IJobFor
        {
            [ReadOnly] public NativeArray<int> ids;
            public int from;
            public void Execute(int i) => Physics.BakeMesh(ids[from + i * 2], false);
        }
    }
}
