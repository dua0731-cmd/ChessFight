using System.Collections.Generic;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The grand stair hall's railings (R1191, StairHallRegalia.Rails; the user, 12-25: "난간이 없어. 기획 의도상 서로 밀고
    // 다이빙하며 바닥으로 떨구기 위해 난간이 없는 편이 더 좋지만, '대계단 현관홀'이란 컨셉에서, 계단에 난간이 없이 바닥만 있는건
    // 외관상 어색해"): gilt posts with velvet ropes between them, for the eye only. No colliders, so shoving, diving and the
    // chandeliers still throw pawns over the side as before; the rail answers instead:
    //  - a rope somebody goes through bulges with them, draws straight, slips off over their head and swings back
    //    (HallRope); a slim post in their way bends over and springs up again;
    //  - ropes beside a fan belly out while it blows.
    // Drawn from what each PC sees, nothing is sent. Only ropes that moved are written again, only near posts are full
    // models, and a rail nobody looks at does nothing.
    //
    // Its materials are in the transparent queue though they are solid: the hidden pawn's silhouette (CameraSilhouette,
    // queue 2990) would paint blue dashes on every rope that crosses the pawn.
    [DisallowMultipleComponent]
    public sealed class RopeRail : MonoBehaviour
    {
        const int Rings = 11, Sides = 7, PerChunk = 5;
        const float RopeRadius = .034f, Reach = .3f, Tall = 1f, Hold = .95f;   // a pawn's half width and height; how far a rope goes along with it
        const float NearFor = 16f;                                             // metres to a chunk's middle where the far posts take over
        const float MostLean = .85f;                                           // radians a post bends at most

        // One mesh of posts: where each post's corners lie in it.
        sealed class Skin
        {
            public Mesh mesh;
            public Vector3[] rest, restNormal, live, liveNormal;
            public int[] from;
            public bool moved;
        }

        sealed class Chunk
        {
            public int first, posts, spans;
            public List<Skin> skins = new List<Skin>();
            public Mesh ropes;
            public Renderer drawn;
            public Vector3[] points, normals;
            public Vector3 middle, half;
            public Quaternion turn;
            public bool swung;
        }

        struct Pole
        {
            public Vector3 foot, inward;
            public bool slim;
            public HallRope.Spring lean;   // its top's way out, radians
            public StairHallVault.V3 pull;
            public bool held;
        }

        struct Cord
        {
            public Vector3 a, b;           // its hooks at rest
            public float sag;
            public HallRope.Spring swing;
            public float at, grip;         // where along it, and how tightly it is held there (HallRope.Point)
            public int side;               // which way it is being pushed, 0 let go
            public float free;             // when it may be caught again
            public bool held;
            public StairHallVault.V3 wind;
        }

        Pole[] poles;
        Cord[] cords;                      // two to a span: the upper one, the lower one
        Vector3[] outward;                 // a span's level way out
        Chunk[] chunks;
        AirVent[] vents = new AirVent[0];
        int[][] blown;
        bool awake, vented;
        int phase;                         // its own quarter of the frames to look round in
        static int count;
        static readonly Collider[] hits = new Collider[128];
        readonly HashSet<ImportedObstacleActor> near = new HashSet<ImportedObstacleActor>();

        static readonly Dictionary<StairHallVault.Kind, Material> looks = new Dictionary<StairHallVault.Kind, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            count = 0;
            looks.Clear();
        }

        // ------------------------------------------------------------------ built

        public static int Lay(Transform parent, StairHallRegalia.Rail rail)
        {
            var go = new GameObject("Hall rope rail fx (" + rail.Name + ")");   // "fx": no wall to the course's eagles
            go.transform.SetParent(parent, false);
            return go.AddComponent<RopeRail>().Build(rail);
        }

        static Vector3 V(StairHallVault.V3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);
        static StairHallVault.V3 N(Vector3 p) => new StairHallVault.V3(p.x, p.y, p.z);

        // (the crystal bridge's chains too: Course01v4Builder.GrandStairHallRegalia)
        internal static Material Look(StairHallVault.Kind kind)
        {
            if (looks.TryGetValue(kind, out var m) && m != null) return m;
            // The ropes in a brighter velvet than the doors', without any shine and a little lit from within: as thin as they
            // are, the sky mirrored along their sides turned them into grey plastic pipes wherever the sun does not reach.
            m = kind == StairHallVault.Kind.Velvet ? Course01v4Builder.Glowing(new Color(.64f, .045f, .085f), 0f, new Color(.085f, .003f, .008f))
                                                   : new Material(Course01v4Builder.RegaliaLook(kind));
            m.name = "Hall rope rail " + kind;
            m.renderQueue = (int)RenderQueue.Transparent;
            return looks[kind] = m;
        }

        int Build(StairHallRegalia.Rail rail)
        {
            phase = count++;
            int n = rail.Posts.Count, triangles = 0;
            poles = new Pole[n];
            cords = new Cord[(n - 1) * 2];
            outward = new Vector3[n - 1];
            for (int i = 0; i < n; i++)
            {
                var p = rail.Posts[i];
                poles[i] = new Pole { foot = V(p.Foot), slim = p.Kind == StairHallRegalia.PostKind.Slim };
            }
            for (int i = 0; i + 1 < n; i++)
            {
                StairHallRegalia.Post p = rail.Posts[i], q = rail.Posts[i + 1];
                Vector3 e = poles[i + 1].foot - poles[i].foot, o = Vector3.Cross(Vector3.up, e).normalized;
                float length = new Vector2(e.x, e.z).magnitude;
                if (Vector3.Dot(o, V(p.Out) + V(q.Out)) < 0f) o = -o;
                outward[i] = o;
                for (int k = 0; k < 2; k++)
                {
                    double high = k == 0 ? StairHallRegalia.RopeHigh : StairHallRegalia.RopeLow;
                    Vector3 a = V(StairHallRegalia.Hook(p, q.Foot, high)), b = V(StairHallRegalia.Hook(q, p.Foot, high)), d = (b - a).normalized * .1f;
                    cords[i * 2 + k] = new Cord
                    {
                        a = a + d, b = b - d, at = .5f,
                        sag = (float)HallRope.Sag(length, StairHallRegalia.PostSpacing, StairHallRegalia.RopeSag) * (k == 0 ? 1f : .8f),
                    };
                }
            }
            chunks = new Chunk[Mathf.CeilToInt((n - 1) / (float)PerChunk)];
            for (int c = 0; c < chunks.Length; c++)
            {
                int first = c * PerChunk, spans = Mathf.Min(PerChunk, n - 1 - first), posts = c == chunks.Length - 1 ? spans + 1 : spans;
                var chunk = chunks[c] = new Chunk { first = first, posts = posts, spans = spans };
                var near = new List<Renderer>();
                var far = new List<Renderer>();
                for (int l = 0; l < 2; l++)
                {
                    StairHallVault.Part stone = new StairHallVault.Part(), gold = new StairHallVault.Part(), globe = new StairHallVault.Part();
                    int[] a = new int[posts + 1], b = new int[posts + 1], g = new int[posts + 1];
                    for (int i = 0; i < posts; i++)
                    {
                        var p = rail.Posts[first + i];
                        StairHallRegalia.Build(p, stone, gold, globe, l == 0);
                        for (int e = -1; e <= 1; e += 2)
                            if (first + i + e >= 0 && first + i + e < n)
                                for (int k = 0; k < 2; k++)
                                    StairHallRegalia.Ferrule(gold, p, rail.Posts[first + i + e].Foot, k == 0 ? StairHallRegalia.RopeHigh : StairHallRegalia.RopeLow, l == 0);
                        a[i + 1] = stone.Points.Count; b[i + 1] = gold.Points.Count; g[i + 1] = globe.Points.Count;
                    }
                    var into = l == 0 ? near : far;
                    triangles += Put(chunk, stone, a, StairHallVault.Kind.Stone, into) + Put(chunk, gold, b, StairHallVault.Kind.Gold, into) + Put(chunk, globe, g, StairHallVault.Kind.Globe, into);
                }
                triangles += Cords(chunk);
                var box = near[0].bounds;
                foreach (var r in near) box.Encapsulate(r.bounds);
                var group = new GameObject("Posts LOD").AddComponent<LODGroup>();
                group.transform.SetParent(transform, false);
                float size = Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z));
                group.SetLODs(new[] { new LOD(Mathf.Clamp(size * .866f / NearFor, .01f, .95f), near.ToArray()), new LOD(0f, far.ToArray()) });
                group.RecalculateBounds();
                // where to look for pawns: along the chunk, a man's height, a metre either side
                Vector3 s = poles[first].foot, t = poles[first + spans].foot, along = t - s;
                float bend = 0f;
                for (int i = 1; i < spans; i++) bend = Mathf.Max(bend, Vector3.Cross(along.normalized, poles[first + i].foot - s).magnitude);
                chunk.middle = (s + t) * .5f + Vector3.up * .5f;
                chunk.half = new Vector3(.7f + bend, .7f + Mathf.Abs(along.y) * .5f, along.magnitude * .5f + .4f);
                along.y = 0f;
                chunk.turn = Quaternion.LookRotation(along.sqrMagnitude > .01f ? along : Vector3.forward);
            }
            return triangles;
        }

        int Put(Chunk chunk, StairHallVault.Part part, int[] from, StairHallVault.Kind kind, List<Renderer> into)
        {
            int n = part.Points.Count;
            if (n == 0) return 0;
            var skin = new Skin { from = from, rest = new Vector3[n], restNormal = new Vector3[n] };
            for (int i = 0; i < n; i++) { skin.rest[i] = V(part.Points[i]); skin.restNormal[i] = V(part.Normals[i]); }
            skin.live = (Vector3[])skin.rest.Clone();
            skin.liveNormal = (Vector3[])skin.restNormal.Clone();
            skin.mesh = new Mesh { name = "Hall rail " + kind };
            into.Add(Show(skin.mesh, skin.rest, skin.restNormal, part.Triangles.ToArray(), kind));
            chunk.skins.Add(skin);
            return part.Triangles.Count / 3;
        }

        Renderer Show(Mesh mesh, Vector3[] points, Vector3[] normals, int[] triangles, StairHallVault.Kind kind)
        {
            if (points.Length > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.triangles = triangles;
            var box = mesh.bounds;
            box.Expand(1.6f);   // a bent post, a pulled rope
            mesh.bounds = box;
            var go = new GameObject(mesh.name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Look(kind);
            r.shadowCastingMode = ShadowCastingMode.On;
            return r;
        }

        int Cords(Chunk chunk)
        {
            int ropes = chunk.spans * 2;
            chunk.points = new Vector3[ropes * Rings * Sides];
            chunk.normals = new Vector3[chunk.points.Length];
            var triangles = new int[ropes * (Rings - 1) * Sides * 6];
            int k = 0;
            for (int r = 0; r < ropes; r++)
            {
                Shape(chunk, r);
                int v = r * Rings * Sides;
                for (int i = 0; i + 1 < Rings; i++)
                    for (int j = 0; j < Sides; j++)
                    {
                        int a = v + i * Sides + j, b = v + i * Sides + (j + 1) % Sides, c = a + Sides, d = b + Sides;
                        triangles[k++] = a; triangles[k++] = c; triangles[k++] = b;
                        triangles[k++] = b; triangles[k++] = c; triangles[k++] = d;
                    }
            }
            chunk.ropes = new Mesh { name = "Hall rail ropes" };
            chunk.ropes.MarkDynamic();
            chunk.drawn = Show(chunk.ropes, chunk.points, chunk.normals, triangles, StairHallVault.Kind.Velvet);
            return triangles.Length / 3;
        }

        // One rope as it hangs now.
        void Shape(Chunk chunk, int rope)
        {
            int span = chunk.first + rope / 2;
            ref var c = ref cords[span * 2 + rope % 2];
            StairHallVault.V3 a = N(Lean(span, c.a)), b = N(Lean(span + 1, c.b));
            // held, it is where the pawn is, whatever its posts have already given
            var off = c.swing.X - ((a - N(c.a)) * (1 - c.at) + (b - N(c.b)) * c.at) * c.grip;
            // close to a post it goes with the post: pulled out there it stood in a spike beside it
            off *= Mathf.Min(1f, Mathf.Min(c.at, 1f - c.at) * (c.b - c.a).magnitude / .5f);
            int v = rope * Rings * Sides;
            Vector3 before = Vector3.zero, at = V(HallRope.Point(a, b, c.sag, off, c.at, c.grip, 0));
            for (int i = 0; i < Rings; i++)
            {
                var after = i + 1 < Rings ? V(HallRope.Point(a, b, c.sag, off, c.at, c.grip, (i + 1) / (double)(Rings - 1))) : at;
                Vector3 along = (after - (i > 0 ? before : at)).normalized, x = Vector3.Cross(Vector3.up, along).normalized, y = Vector3.Cross(along, x);
                for (int j = 0; j < Sides; j++)
                {
                    Vector3 n = x * ring[j].x + y * ring[j].y;
                    chunk.normals[v] = n;
                    chunk.points[v++] = at + n * RopeRadius;
                }
                before = at;
                at = after;
            }
        }

        static readonly Vector2[] ring = Ring();

        static Vector2[] Ring()
        {
            var r = new Vector2[Sides];
            for (int i = 0; i < Sides; i++) r[i] = new Vector2(Mathf.Cos(2f * Mathf.PI * i / Sides), Mathf.Sin(2f * Mathf.PI * i / Sides));
            return r;
        }

        // A point of a post, leant with it.
        Vector3 Lean(int post, Vector3 p)
        {
            var l = V(poles[post].lean.X);
            return l.sqrMagnitude < 1e-8f ? p : poles[post].foot + Turn(l) * (p - poles[post].foot);
        }

        static Quaternion Turn(Vector3 lean) => Quaternion.AngleAxis(lean.magnitude * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, lean));

        // ------------------------------------------------------------------ moved

        // Fans beside the rail: which of its ropes each blows on.
        void Start()
        {
            var hall = GetComponentInParent<GrandStairHall>();
            if (hall == null) return;
            var all = new List<AirVent>();
            var ropes = new List<int[]>();
            foreach (var vent in hall.GetComponentsInChildren<AirVent>(true))
            {
                if (vent.WindTrigger == null) continue;
                var box = vent.WindTrigger.bounds;
                box.Expand(1f);
                var on = new List<int>();
                for (int i = 0; i < cords.Length; i++) if (box.Contains(transform.TransformPoint((cords[i].a + cords[i].b) * .5f))) on.Add(i);
                if (on.Count == 0) continue;
                all.Add(vent);
                ropes.Add(on.ToArray());
            }
            vents = all.ToArray();
            blown = ropes.ToArray();
        }

        void LateUpdate()
        {
            bool seen = false;
            foreach (var c in chunks) if (c.drawn.isVisible) seen = true;
            if (!seen) { if (awake) Settle(); return; }
            Wind();
            near.Clear();
            for (int c = 0; c < chunks.Length; c++)
                if ((awake || (Time.frameCount + phase + c & 3) == 0) && chunks[c].drawn.isVisible) Look(chunks[c]);
            if (near.Count == 0 && !awake && !vented) return;
            Step(Mathf.Min(Time.deltaTime, .1f));
        }

        void Look(Chunk c)
        {
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(c.middle), c.half, hits, transform.rotation * c.turn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].attachedRigidbody == null) continue;   // the hall itself
                var actor = ImportedObstacleActor.Find(hits[i]);
                if (actor != null) near.Add(actor);
            }
        }

        void Wind()
        {
            vented = false;
            for (int i = 0; i < vents.Length; i++)
            {
                bool on = vents[i] != null && vents[i].State == AirVentState.Blowing;
                Vector3 way = on ? transform.InverseTransformDirection(vents[i].transform.TransformDirection(vents[i].WindDirection.normalized)) : Vector3.zero;
                foreach (int k in blown[i])
                {
                    float t = Time.time * 13f + k * 1.7f;
                    cords[k].wind = on ? N(way * (.3f + .07f * Mathf.Sin(t)) + Vector3.up * (.05f + .05f * Mathf.Sin(t * 1.31f))) : default;
                }
                vented |= on;
            }
        }

        // Everything the rail has going, a frame on: who drags what, how the rest swings.
        void Step(float dt)
        {
            Loosen();
            foreach (var actor in near) Touch(transform.InverseTransformPoint(actor.Position), transform.InverseTransformDirection(actor.Velocity), dt);
            Swing(dt);
        }

        void Loosen()
        {
            for (int i = 0; i < poles.Length; i++) { poles[i].held = false; poles[i].pull = default; }
            for (int i = 0; i < cords.Length; i++) cords[i].held = false;
        }

        void Swing(float dt)
        {
            bool still = true;
            for (int i = 0; i < cords.Length; i++)
            {
                ref var c = ref cords[i];
                c.grip = Mathf.MoveTowards(c.grip, c.held ? 1f : 0f, 9f * dt);
                if (!c.held)
                {
                    c.side = 0;
                    c.swing.Step(c.wind, 2.2, .42, dt);
                    if (c.swing.Still(c.wind, .004, .03) && c.wind.Length < .001) { c.swing = default; c.grip = 0f; }
                    else still = false;
                }
                else still = false;
                // a pulled rope draws its posts after it
                int s = i / 2;
                poles[s].pull += c.swing.X * (.09 * (1 - c.at));
                poles[s + 1].pull += c.swing.X * (.09 * c.at);
            }
            for (int i = 0; i < poles.Length; i++)
            {
                ref var p = ref poles[i];
                if (!p.slim) continue;
                p.pull.Y = 0;
                if (!p.held) p.lean.Step(p.pull, 2.6, .2, dt);
                if (!p.held && p.lean.Still(default, .003, .03)) p.lean = default;
                else still = false;
            }
            Draw();
            awake = !still;
        }

        // A pawn at p (its feet), going `v`: the ropes and posts it is in.
        void Touch(Vector3 p, Vector3 v, float dt)
        {
            for (int i = 0; i < outward.Length; i++)
            {
                Vector3 a = poles[i].foot, e = poles[i + 1].foot - a, o = outward[i];
                float rise = e.y;
                e.y = 0f;
                float length = e.magnitude, u = Vector3.Dot(p - a, e) / length, w = Vector3.Dot(p - a, o);
                if (u < -Reach || u > length + Reach || Mathf.Abs(w) > Hold + Reach) continue;
                float t = u / length, ground = a.y + rise * t;
                int side = 0;
                float push = 0f;
                for (int k = 0; k < 2; k++)
                {
                    ref var c = ref cords[i * 2 + k];
                    if (u < 0f || u > length) break;
                    float high = ground + (float)(k == 0 ? StairHallRegalia.RopeHigh : StairHallRegalia.RopeLow) - c.sag * 4f * t * (1f - t);
                    bool level = p.y < high + .06f && p.y + Tall > high - .04f;
                    int way = c.side != 0 ? c.side : Side(w, Vector3.Dot(v, o));
                    float far = w * way + Reach;
                    if (!level || far <= 0f) continue;
                    if (c.side == 0 && (Mathf.Abs(w) > Reach + .15f || Time.time < c.free)) continue;
                    if (far > Hold) { c.free = Time.time + .4f; continue; }   // over it, and it slips off
                    // held by the deepest of those in it
                    if (c.held && V(c.swing.X).magnitude >= far) continue;
                    c.at = Mathf.Clamp(c.held || c.side == 0 ? t : Mathf.MoveTowards(c.at, t, 6f * dt), .07f, .93f);
                    var to = N(o * (way * far));
                    var from = c.swing.X;
                    c.swing.X = N(Vector3.MoveTowards(V(from), V(to), 14f * dt));
                    c.swing.V = N(Vector3.ClampMagnitude((V(c.swing.X) - V(from)) / Mathf.Max(dt, .001f), 5f));
                    c.side = side = way;
                    c.held = true;
                    push = Mathf.Max(push, far);
                }
                for (int k = 0; k < 2; k++)
                {
                    ref var pole = ref poles[i + k];
                    float off = Mathf.Abs(k == 0 ? u : length - u);
                    if (!pole.slim || off > Reach || p.y > pole.foot.y + 1f || p.y + Tall < pole.foot.y + .3f) continue;
                    int way = side != 0 ? side : pole.held || pole.lean.X.Length > .1 ? (Vector3.Dot(V(pole.lean.X), o) < 0f ? -1 : 1) : Side(w, Vector3.Dot(v, o));
                    float far = (w * way + Reach) * Mathf.Sqrt(Mathf.Max(0f, 1f - off * off / (Reach * Reach)));
                    if (far <= 0f || far > Hold) continue;
                    // bent from its foot until it is out of the body's way at half a man's height
                    float angle = Mathf.Min(Mathf.Atan2(far, .55f), MostLean);
                    if (pole.held && pole.lean.X.Length >= angle) continue;
                    pole.lean.X = N(Vector3.MoveTowards(V(pole.lean.X), o * (way * angle), 14f * dt));
                    pole.lean.V = default;
                    pole.held = true;
                }
            }
        }

        // Which way a body at w (out positive), moving out at `speed`, pushes what it meets.
        static int Side(float w, float speed) => speed > 1.2f ? 1 : speed < -1.2f ? -1 : w < 0f ? 1 : -1;

        void Settle()
        {
            for (int i = 0; i < cords.Length; i++) { cords[i].swing = default; cords[i].grip = 0f; cords[i].side = 0; }
            for (int i = 0; i < poles.Length; i++) poles[i].lean = default;
            Draw();
            awake = false;
        }

        void Draw()
        {
            const MeshUpdateFlags fast = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            foreach (var c in chunks)
            {
                bool swung = false, bent = false;
                for (int i = c.first * 2; i < (c.first + c.spans) * 2; i++) swung |= cords[i].grip > 0f || cords[i].swing.X.Length > 1e-4;
                for (int i = 0; i <= c.spans; i++) swung |= poles[c.first + i].lean.X.Length > 1e-4;
                if (swung || c.swung)
                {
                    for (int r = 0; r < c.spans * 2; r++) Shape(c, r);
                    c.ropes.SetVertices(c.points, 0, c.points.Length, fast);
                    c.ropes.SetNormals(c.normals, 0, c.normals.Length, fast);
                }
                c.swung = swung;
                for (int i = 0; i < c.posts; i++) bent |= poles[c.first + i].lean.X.Length > 1e-4;
                foreach (var s in c.skins)
                {
                    if (!bent && !s.moved) continue;
                    for (int i = 0; i < c.posts; i++)
                    {
                        var foot = poles[c.first + i].foot;
                        var turn = Turn(V(poles[c.first + i].lean.X));
                        for (int j = s.from[i]; j < s.from[i + 1]; j++)
                        {
                            s.live[j] = foot + turn * (s.rest[j] - foot);
                            s.liveNormal[j] = turn * s.restNormal[j];
                        }
                    }
                    s.mesh.SetVertices(s.live, 0, s.live.Length, fast);
                    s.mesh.SetNormals(s.liveNormal, 0, s.liveNormal.Length, fast);
                    s.moved = bent;
                }
            }
        }

        void OnDestroy()
        {
            if (chunks == null) return;
            foreach (var c in chunks)
            {
                if (c.ropes != null) Destroy(c.ropes);
                foreach (var s in c.skins) if (s.mesh != null) Destroy(s.mesh);
            }
        }
    }
}
