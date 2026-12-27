using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;

namespace ChessFight.PawnRush
{
    // ④ The rope net under the noon chime hammers, worked out as a net (왕실 시계탑, R1098, 2026-12-19; the user: "지금 줄이
    // 텍스쳐로만 보이고 줄에 떨어 졌을 때 딱딱해 실제로 줄 쪽에 떨어졌을 때 수학적으로 줄이 가라앉는 등등 줄에 필요한 요소를 넣어서
    // 계산하여 넣어줘", then "만약 온라인에서도 그쪽에 사람이 많이 몰리면 줄이 온라인에서도 계산되게").
    //
    // The net (x -2 .. 2, z 23.5 .. 51.5, its top at rest 18.9) is a membrane of ropes under tension over a 0.25 m grid,
    // held at the frame (its four sides): each node's sag h (down) obeys
    //     m h'' = sum over its four neighbours of T_edge (h_neighbour - h) - damping
    // (the rope tension's pull towards its neighbours: a weight makes a dip whose sides the tension holds), with the frame's
    // thick ropes (across every 2 m, along at x -1, 0, 1) four times as taut as the mesh - the net gives most between them;
    // past 0.45 m the mesh stretches no further (a stiff limit), and it springs back up no more than 0.3 m over rest.
    // A body (a pawn's limb, a bot's) is something the net cannot come up through: the nodes under it give way to its
    // bottom and go down with it, and what the ropes pull up on those nodes is what holds it up (plus the ropes' friction)
    // - weight against tension, worked out every 2.5 ms. So a pawn landing on it sinks in a little, the ropes
    // around tighten and take the fall without throwing him back, and he rests in a dip as deep as his weight makes it; two or ten
    // pawns in the same place weigh it down together.
    // Online: only the PC that simulates a character pushes its bodies (ImportedObstacleActor: a puppet's are kinematic),
    // and the host simulates every pawn - so the crowd's weight and the bounce are worked out there, for all of them.
    // Every PC also works out its own net from every character it draws (a puppet presses the net down to where the host
    // put him), so the dip everyone sees is the same; nothing goes on the network.
    // The builder's flat net (a collider pawns stood on as on a floor) is switched off in Play; its KillVolume (Course,
    // reaching under the deepest sag) still catches whoever falls in. The net is drawn as ropes: the mesh's two diagonal
    // runs and their knots, and the frame's thick ropes, one mesh per 4 m, rebuilt only where the net moved.
    public sealed class RopeNet : MonoBehaviour
    {
        public const string ColliderName = "CT net under the hammers";
        const float X0 = -B.WellHalf, X1 = B.WellHalf, Z0 = B.WalkZ1, Z1 = B.NorthWalkZ0;
        public const float Top = B.NetY - .1f;           // the net's top at rest (the frame's ropes)
        const float Cell = .25f;
        const int NX = 16, NZ = 112;                     // cells: 4 m x 28 m
        const float Density = 4f;                        // kg per square metre of net (tarred rope)
        // N/m of the mesh (12-19, the user: "지금도 너무 많이 튀어 살짝만 가라 앉으면 돼": a taut net - a 50 kg body dropped 3 m
        // sinks about 0.26 m, eases back without a bounce and rests 0.1 m in; two pawns 0.2 m); the frame's ropes this many
        // times as taut
        const float Tension = 1200f, Thick = 4f;
        const float Damping = 8f;                        // 1/s
        public const float Deepest = .45f;               // the mesh stretches no further
        const float Lift = .3f, LimitStiff = 6000f;
        const int Substeps = 8;                          // a taut net needs short steps to stay steady
        // on a body in it: the most the ropes hold it with (per kg), the ropes' friction on its going down, up and sideways (1/s);
        // going up more (12-19, the user: "너무 많이 튕겨", then "지금도 너무 많이 튀어"): the net takes the fall and lets the body
        // settle, it does not throw it back
        const float MostPull = 250f, Friction = 20f, FrictionUp = 30f, Grip = 2.5f;
        const float LandSpeed = 2.5f, LandAgain = .4f;   // m/s into the net that makes a landing sound; quiet after one

        // the drawn ropes
        const float MeshGap = .25f;                      // the mesh's diagonal runs: this far apart (a 0.35 m diamond)
        const float MeshR = .016f, KnotR = .032f, ThickR = .035f, Step = .125f, ThickStep = .25f;
        const int MeshSides = 5, ThickSides = 6;
        const float ChunkLength = 4f;
        const float DrawFrom = 70f;                      // farther than this from the camera the ropes are not redrawn

        // a body landing in the net (where, how fast) on this PC: RoyalClockTowerSound plays the springy bounce
        public static event Action<Vector3, float> Landed;

        float[] h, v, acc, rest, tx, tz;                 // sag (down), its speed; the tension of the edge to +x / +z
        // R1194: the net as it is drawn: h, but never up through a body that is in it. A body thrown up faster than 2.4 m/s goes
        // out of touch for every other physics step, and the freed ropes shot up to 0.8 m through it and were caught again in
        // the next: one PC always drew the one, another always the other. A picture only: what holds a body is h, as before.
        float[] shown;
        bool asleep;
        readonly Collider[] near = new Collider[256];
        readonly HashSet<Rigidbody> seen = new HashSet<Rigidbody>();
        readonly Dictionary<ImportedObstacleActor, float> lastTouch = new Dictionary<ImportedObstacleActor, float>();
        // a puppet's (kinematic: online, someone the host simulates) height, when it was measured and how fast it came down since
        // (R1194: over PuppetSpan, not over one physics step - a puppet moves once a drawn frame, so a step told twice its speed
        // or none, more when a snapshot was lost: the net dipped deeper and the landing sounded harder than on the host)
        readonly Dictionary<Rigidbody, Vector3> lastHeight = new Dictionary<Rigidbody, Vector3>();
        const float PuppetSpan = .033f;
        Chunk[] chunks;
        Material rope;

        public int Contacts { get; private set; }        // bodies in the net this step (the validation reads it)
        public float DeepestNow { get; private set; }    // the deepest sag now, as drawn (m)

        void Awake()
        {
            int n = (NX + 1) * (NZ + 1);
            h = new float[n]; v = new float[n]; acc = new float[n]; rest = new float[n]; shown = new float[n];
            tx = new float[n]; tz = new float[n];
            for (int j = 0; j <= NZ; j++)
                for (int i = 0; i <= NX; i++)
                {
                    int k = Id(i, j);
                    rest[k] = Rest(X0 + i * Cell, Z0 + j * Cell);
                    bool across = j % 8 == 0;            // a thick rope across every 2 m
                    bool along = i % 4 == 0;             // thick ropes along at x -1, 0, 1 (and the sides)
                    tx[k] = Tension * (across ? Thick : 1f);
                    tz[k] = Tension * (along ? Thick : 1f);
                }
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            // the builder's flat net: no longer something to stand on, nor its pictures (the graybox's, if no model covers them)
            foreach (var c in transform.parent.GetComponentsInChildren<Collider>(true))
                if (c.name == ColliderName && !c.isTrigger) c.enabled = false;
            foreach (var r in transform.parent.GetComponentsInChildren<Renderer>(true))
                if (r.name == ColliderName || r.name == "CT net rope") r.enabled = false;
            rope = Resources.Load<Material>("RoyalClockTower/Materials/CT_Rope");
            if (rope == null) rope = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(.78f, .66f, .46f) };
            BuildChunks();
            Draw(true);
        }

        static int Id(int i, int j) => j * (NX + 1) + i;

        static float Rest(float x, float z)
        {
            // the rest shape the model had: a little slack between the frame's ropes and towards the middle
            float across = Mathf.Sin(Mathf.PI * (x - X0) / (X1 - X0));
            float between = Mathf.Abs(Mathf.Sin(Mathf.PI * (z - Z0) / 2f));
            return Top - .12f * across * (.5f + .5f * between);
        }

        // bilinear place on the grid
        static void Place(float x, float z, out int k, out float wx, out float wz)
        {
            float fx = Mathf.Clamp((x - X0) / Cell, 0f, NX - .0001f), fz = Mathf.Clamp((z - Z0) / Cell, 0f, NZ - .0001f);
            int i = (int)fx, j = (int)fz;
            wx = fx - i; wz = fz - j;
            k = Id(i, j);
        }

        float Sample(float[] f, int k, float wx, float wz)
        {
            int r = NX + 1;
            return (f[k] * (1f - wx) + f[k + 1] * wx) * (1f - wz) + (f[k + r] * (1f - wx) + f[k + r + 1] * wx) * wz;
        }

        // How far under its top at rest (Top) the net is drawn, under a point (world); 0 off the net.
        public float DepthUnder(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            if (h == null || local.x <= X0 || local.x >= X1 || local.z <= Z0 || local.z >= Z1) return 0f;
            Place(local.x, local.z, out int k, out float wx, out float wz);
            return Top - (Rest(local.x, local.z) - Sample(shown, k, wx, wz));
        }

        // A body in the net this step: where its bottom is (the content's frame), how wide, how fast it goes down.
        struct Contact
        {
            public Rigidbody body;
            public ImportedObstacleActor actor;
            public float x, z, bottom, radius, down, push, speed;   // down: the speed the net goes along with; speed: how fast it lands
        }

        readonly List<Contact> contacts = new List<Contact>(), over = new List<Contact>();   // over: every body over the net or in it

        void FixedUpdate()
        {
            if (h == null || !Application.isPlaying) return;
            Gather();
            if (asleep && Contacts == 0) return;
            asleep = false;
            float dt = Time.fixedDeltaTime / Substeps, m = Density * Cell * Cell;
            int r = NX + 1;
            for (int s = 0; s < Substeps; s++)
            {
                for (int j = 1; j < NZ; j++)
                    for (int i = 1; i < NX; i++)
                    {
                        int k = Id(i, j);
                        acc[k] = Force(k, r) / m - Damping * v[k];
                    }
                for (int j = 1; j < NZ; j++)
                    for (int i = 1; i < NX; i++)
                    {
                        int k = Id(i, j);
                        v[k] += acc[k] * dt;
                        h[k] += v[k] * dt;
                    }
                // the bodies: the net cannot come up through them - under each, the ropes give way to its bottom and go
                // down with it; what the ropes pull up on those nodes is what holds the body
                for (int c = 0; c < contacts.Count; c++)
                {
                    var ct = contacts[c];
                    int i0 = Mathf.Max(1, Mathf.FloorToInt((ct.x - ct.radius - X0) / Cell)), i1 = Mathf.Min(NX - 1, Mathf.CeilToInt((ct.x + ct.radius - X0) / Cell));
                    int j0 = Mathf.Max(1, Mathf.FloorToInt((ct.z - ct.radius - Z0) / Cell)), j1 = Mathf.Min(NZ - 1, Mathf.CeilToInt((ct.z + ct.radius - Z0) / Cell));
                    float reach = ct.radius + Cell * .5f, held = 0f;
                    for (int j = j0; j <= j1; j++)
                        for (int i = i0; i <= i1; i++)
                        {
                            float nx = X0 + i * Cell - ct.x, nz = Z0 + j * Cell - ct.z;
                            if (nx * nx + nz * nz > reach * reach) continue;
                            int k = Id(i, j);
                            float least = rest[k] - ct.bottom;          // the sag that puts this node under the body
                            if (h[k] < least)
                            {
                                h[k] = least;
                                if (v[k] < ct.down) v[k] = ct.down;
                            }
                            if (h[k] <= least + .002f) held += Mathf.Max(0f, -Force(k, r));
                        }
                    ct.push += held / Substeps;
                    contacts[c] = ct;
                }
            }
            Hold();
            Show();
            float most = 0f, fastest = 0f, deepest = 0f;
            for (int k = 0; k < h.Length; k++)
            {
                most = Mathf.Max(most, Mathf.Abs(h[k])); fastest = Mathf.Max(fastest, Mathf.Abs(v[k])); deepest = Mathf.Max(deepest, shown[k]);
            }
            DeepestNow = deepest;
            if (Contacts == 0 && most < .001f && fastest < .002f)
            {
                Array.Clear(h, 0, h.Length);
                Array.Clear(v, 0, v.Length);
                Array.Clear(shown, 0, shown.Length);
                asleep = true;
            }
        }

        // The net to draw: where the ropes are, held down under every body.
        void Show()
        {
            Array.Copy(h, shown, h.Length);
            foreach (var ct in over)
            {
                int i0 = Mathf.Max(1, Mathf.FloorToInt((ct.x - ct.radius - X0) / Cell)), i1 = Mathf.Min(NX - 1, Mathf.CeilToInt((ct.x + ct.radius - X0) / Cell));
                int j0 = Mathf.Max(1, Mathf.FloorToInt((ct.z - ct.radius - Z0) / Cell)), j1 = Mathf.Min(NZ - 1, Mathf.CeilToInt((ct.z + ct.radius - Z0) / Cell));
                float reach = ct.radius + Cell * .5f;
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float nx = X0 + i * Cell - ct.x, nz = Z0 + j * Cell - ct.z;
                        if (nx * nx + nz * nz > reach * reach) continue;
                        int k = Id(i, j);
                        shown[k] = Mathf.Max(shown[k], rest[k] - ct.bottom);
                    }
            }
        }

        // A node's pull (down positive): the ropes' tension towards its neighbours, the stretch limit, the spring-back limit.
        float Force(int k, int r)
        {
            float hk = h[k];
            float f = tx[k] * (h[k + 1] - hk) + tx[k - 1] * (h[k - 1] - hk) + tz[k] * (h[k + r] - hk) + tz[k - r] * (h[k - r] - hk);
            if (hk > Deepest) f -= LimitStiff * (hk - Deepest);
            else if (hk < -Lift) f += LimitStiff * (-Lift - hk);
            return f;
        }

        // Every body in the net's surface this step (a pawn's limb, a bot's; a puppet's too - it presses the net where the
        // host put it).
        void Gather()
        {
            contacts.Clear();
            over.Clear();
            Contacts = 0;
            seen.Clear();
            Vector3 centre = transform.TransformPoint(new Vector3(0f, Top - .45f, (Z0 + Z1) * .5f));
            Vector3 half = new Vector3(X1 + .1f, Deepest * .5f + .7f, (Z1 - Z0) * .5f + .1f);
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 up = transform.up;
            for (int q = 0; q < n; q++)
            {
                var c = near[q];
                var rb = c.attachedRigidbody;
                if (rb == null || !seen.Add(rb)) continue;
                var actor = ImportedObstacleActor.Find(c);
                if (actor == null) continue;
                float vy;
                if (!rb.isKinematic) vy = Vector3.Dot(rb.linearVelocity, up);
                else
                {
                    float y = Vector3.Dot(rb.position, up), t = Time.fixedTime;
                    if (lastHeight.Count > 256) lastHeight.Clear();
                    if (!lastHeight.TryGetValue(rb, out var was) || t - was.y > .1f) lastHeight[rb] = was = new Vector3(y, t, 0f);
                    else if (t - was.y > PuppetSpan) lastHeight[rb] = was = new Vector3(y, t, (y - was.x) / (t - was.y));
                    vy = was.z;
                }
                Bounds b = c.bounds;
                Vector3 local = transform.InverseTransformPoint(b.center);
                if (local.x <= X0 || local.x >= X1 || local.z <= Z0 || local.z >= Z1) continue;
                float bottom = local.y - b.extents.y;
                Place(local.x, local.z, out int k, out float wx, out float wz);
                float surface = Rest(local.x, local.z) - Sample(h, k, wx, wz);
                var ct = new Contact
                {
                    body = rb, actor = actor, x = local.x, z = local.z, bottom = bottom,
                    radius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) * .8f, .12f, .45f),
                    down = rb.isKinematic ? 0f : Mathf.Max(0f, -vy),   // (a puppet is where the host has it: the net does not run ahead of it)
                    speed = Mathf.Max(0f, -vy),
                };
                over.Add(ct);
                if (bottom > surface + .02f) continue;
                contacts.Add(ct);
                Contacts++;
            }
        }

        // What the ropes hold each body with goes to it (on the PC that simulates it), with the ropes' friction; a body
        // coming in fast makes the landing sound.
        void Hold()
        {
            Vector3 up = transform.up;
            float now = Time.time;
            for (int c = 0; c < contacts.Count; c++)
            {
                var ct = contacts[c];
                var rb = ct.body;
                if (rb == null) continue;
                if (!rb.isKinematic)
                {
                    Vector3 vel = rb.linearVelocity;
                    float vy = Vector3.Dot(vel, up);
                    float push = Mathf.Min(ct.push, rb.mass * MostPull);
                    rb.AddForce(up * (push - rb.mass * (vy > 0f ? FrictionUp : Friction) * vy), ForceMode.Force);
                    rb.AddForce(-(vel - up * vy) * (rb.mass * Grip), ForceMode.Force);
                }
                lastTouch.TryGetValue(ct.actor, out float last);
                if (ct.speed > LandSpeed && now - last > LandAgain)
                    Landed?.Invoke(transform.TransformPoint(new Vector3(ct.x, ct.bottom, ct.z)), ct.speed);
                lastTouch[ct.actor] = now;
            }
            if (lastTouch.Count > 64) lastTouch.Clear();
        }

        // ------------------------------------------------------------------ the ropes

        sealed class Chunk
        {
            public float z0, z1;
            public Mesh mesh;
            public float drawnMost;                       // the sag it was last drawn with
            public readonly List<int> sampleK = new List<int>();
            public readonly List<float> sampleWx = new List<float>(), sampleWz = new List<float>(), sampleRest = new List<float>();
            public readonly List<float> sampleX = new List<float>(), sampleZ = new List<float>();
            public readonly List<Vector3Int> tubes = new List<Vector3Int>();    // first sample, count, sides
            public readonly List<float> tubeR = new List<float>();
            public readonly List<int> knots = new List<int>();                  // sample index
            public Vector3[] verts, normals;
            public Vector3[] centres;
        }

        void BuildChunks()
        {
            int count = Mathf.CeilToInt((Z1 - Z0) / ChunkLength);
            chunks = new Chunk[count];
            for (int c = 0; c < count; c++)
            {
                var ch = new Chunk { z0 = Z0 + c * ChunkLength, z1 = Mathf.Min(Z1, Z0 + (c + 1) * ChunkLength) };
                Lay(ch);
                chunks[c] = ch;
            }
        }

        int AddSample(Chunk ch, float x, float z)
        {
            Place(x, z, out int k, out float wx, out float wz);
            ch.sampleK.Add(k); ch.sampleWx.Add(wx); ch.sampleWz.Add(wz);
            ch.sampleRest.Add(Rest(x, z)); ch.sampleX.Add(x); ch.sampleZ.Add(z);
            return ch.sampleK.Count - 1;
        }

        void Tube(Chunk ch, Vector2 a, Vector2 b, float step, float radius, int sides)
        {
            float len = Vector2.Distance(a, b);
            if (len < .05f) return;
            int segs = Mathf.Max(1, Mathf.CeilToInt(len / step));
            int first = ch.sampleK.Count;
            for (int s = 0; s <= segs; s++)
            {
                Vector2 p = Vector2.Lerp(a, b, s / (float)segs);
                AddSample(ch, p.x, p.y);
            }
            ch.tubes.Add(new Vector3Int(first, segs + 1, sides));
            ch.tubeR.Add(radius);
        }

        // One chunk's ropes: the mesh's two diagonal runs clipped to it, their knots, the frame's thick ropes.
        void Lay(Chunk ch)
        {
            float r2 = Mathf.Sqrt(2f), x0 = X0 + .02f, x1 = X1 - .02f, z0 = ch.z0, z1 = ch.z1;
            for (int family = 0; family < 2; family++)
            {
                // family 0 runs along (1, 1): q = (x - z) / sqrt2; family 1 along (1, -1): q = (x + z) / sqrt2
                float qMin = family == 0 ? (x0 - z1) / r2 : (x0 + z0) / r2;
                float qMax = family == 0 ? (x1 - z0) / r2 : (x1 + z1) / r2;
                for (int kq = Mathf.CeilToInt(qMin / MeshGap); kq * MeshGap <= qMax; kq++)
                {
                    float q = kq * MeshGap;
                    float tA = r2 * x0 - q, tB = r2 * x1 - q;
                    float tC = family == 0 ? r2 * z0 + q : q - r2 * z1;
                    float tD = family == 0 ? r2 * z1 + q : q - r2 * z0;
                    float t0 = Mathf.Max(tA, tC), t1 = Mathf.Min(tB, tD);
                    if (t1 - t0 < .05f) continue;
                    Vector2 a = Along(family, q, t0), b = Along(family, q, t1);
                    Tube(ch, a, b, Step, MeshR, MeshSides);
                }
            }
            // the knots where the runs cross
            float qa0 = (x0 - z1) / r2, qa1 = (x1 - z0) / r2;
            for (int ka = Mathf.CeilToInt(qa0 / MeshGap); ka * MeshGap <= qa1; ka++)
            {
                float qa = ka * MeshGap;
                float qb0 = (x0 + z0) / r2, qb1 = (x1 + z1) / r2;
                for (int kb = Mathf.CeilToInt(qb0 / MeshGap); kb * MeshGap <= qb1; kb++)
                {
                    float qb = kb * MeshGap;
                    float x = (qa + qb) / r2, z = (qb - qa) / r2;
                    if (x < x0 || x > x1 || z < z0 || z >= z1) continue;
                    ch.knots.Add(AddSample(ch, x, z));
                }
            }
            // the frame's thick ropes
            for (int i = 1; i * 2f < Z1 - Z0; i++)
            {
                float z = Z0 + 2f * i;
                if (z >= z0 && z < z1) Tube(ch, new Vector2(X0, z), new Vector2(X1, z), ThickStep, ThickR, ThickSides);
            }
            foreach (float x in new[] { -1f, 0f, 1f })
                Tube(ch, new Vector2(x, z0), new Vector2(x, z1), ThickStep, ThickR, ThickSides);

            // the mesh: its triangles and texture places are fixed; Draw moves the points
            int nVerts = 0, nTris = 0;
            for (int t = 0; t < ch.tubes.Count; t++) { var tb = ch.tubes[t]; nVerts += tb.y * tb.z; nTris += (tb.y - 1) * tb.z * 6; }
            nVerts += ch.knots.Count * 6; nTris += ch.knots.Count * 24;
            ch.verts = new Vector3[nVerts];
            ch.normals = new Vector3[nVerts];
            ch.centres = new Vector3[ch.sampleK.Count];
            var uv = new Vector2[nVerts];
            var tris = new int[nTris];
            int vi = 0, ti = 0;
            for (int t = 0; t < ch.tubes.Count; t++)
            {
                var tb = ch.tubes[t];
                float along = 0f;
                for (int s = 0; s < tb.y; s++)
                {
                    if (s > 0) along += Vector2.Distance(new Vector2(ch.sampleX[tb.x + s], ch.sampleZ[tb.x + s]), new Vector2(ch.sampleX[tb.x + s - 1], ch.sampleZ[tb.x + s - 1]));
                    for (int a = 0; a < tb.z; a++)
                    {
                        uv[vi + s * tb.z + a] = new Vector2(a / (float)tb.z, along / .3f);
                        if (s == tb.y - 1) continue;
                        int p0 = vi + s * tb.z + a, p1 = vi + s * tb.z + (a + 1) % tb.z;
                        int p2 = p0 + tb.z, p3 = p1 + tb.z;
                        tris[ti++] = p0; tris[ti++] = p1; tris[ti++] = p2;
                        tris[ti++] = p1; tris[ti++] = p3; tris[ti++] = p2;   // outward: (p1 - p0) x (p2 - p0) is the ring's normal
                    }
                }
                vi += tb.y * tb.z;
            }
            for (int q = 0; q < ch.knots.Count; q++)
            {
                int b0 = vi + q * 6;
                for (int a = 0; a < 6; a++) uv[b0 + a] = new Vector2(a / 6f, .5f);
                // an octahedron: 0 +x, 1 -x, 2 +y, 3 -y, 4 +z, 5 -z
                for (int e = 0; e < Octahedron.Length; e++) tris[ti++] = b0 + Octahedron[e];
            }
            var go = new GameObject("CT rope net " + Mathf.RoundToInt(ch.z0) + " - " + Mathf.RoundToInt(ch.z1));
            go.transform.SetParent(transform, false);
            ch.mesh = new Mesh { name = go.name };
            ch.mesh.MarkDynamic();
            ch.mesh.vertices = ch.verts;
            ch.mesh.uv = uv;
            ch.mesh.triangles = tris;
            go.AddComponent<MeshFilter>().sharedMesh = ch.mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rope;
            mr.shadowCastingMode = ShadowCastingMode.On;
            ch.drawnMost = float.NaN;
        }

        static readonly int[] Octahedron = { 0, 2, 4, 4, 2, 1, 1, 2, 5, 5, 2, 0, 0, 4, 3, 4, 1, 3, 1, 5, 3, 5, 0, 3 };

        static Vector2 Along(int family, float q, float t)
        {
            float r2 = Mathf.Sqrt(2f);
            return family == 0 ? new Vector2((q + t) / r2, (t - q) / r2) : new Vector2((q + t) / r2, (q - t) / r2);
        }

        void LateUpdate()
        {
            if (chunks != null) Draw(false);
        }

        // Moves the ropes of the chunks whose part of the net moved since they were drawn (near the camera only).
        void Draw(bool all)
        {
            var cam = Camera.main;
            Vector3 eye = cam != null ? transform.InverseTransformPoint(cam.transform.position) : Vector3.zero;
            foreach (var ch in chunks)
            {
                if (!all && cam != null)
                {
                    float dz = Mathf.Max(0f, Mathf.Max(ch.z0 - eye.z, eye.z - ch.z1));
                    if (new Vector2(eye.x, dz).sqrMagnitude > DrawFrom * DrawFrom && !float.IsNaN(ch.drawnMost)) continue;
                }
                float most = Movement(ch);
                // redrawn while its part of the net is out of rest, and once more as it comes to rest
                if (!all && !float.IsNaN(ch.drawnMost) && most < .0005f && ch.drawnMost < .0005f) continue;
                Redraw(ch);
                ch.drawnMost = most;
            }
        }

        float Movement(Chunk ch)
        {
            int j0 = Mathf.Clamp(Mathf.FloorToInt((ch.z0 - Z0) / Cell), 0, NZ), j1 = Mathf.Clamp(Mathf.CeilToInt((ch.z1 - Z0) / Cell), 0, NZ);
            float most = 0f;
            for (int j = j0; j <= j1; j++)
                for (int i = 0; i <= NX; i++)
                {
                    int k = Id(i, j);
                    most = Mathf.Max(most, Mathf.Abs(shown[k]) + Mathf.Abs(v[k]) * .05f);
                }
            return most;
        }

        void Redraw(Chunk ch)
        {
            for (int s = 0; s < ch.sampleK.Count; s++)
            {
                float y = ch.sampleRest[s] - Sample(shown, ch.sampleK[s], ch.sampleWx[s], ch.sampleWz[s]);
                ch.centres[s] = new Vector3(ch.sampleX[s], y, ch.sampleZ[s]);
            }
            int vi = 0;
            for (int t = 0; t < ch.tubes.Count; t++)
            {
                var tb = ch.tubes[t];
                float rr = ch.tubeR[t];
                for (int s = 0; s < tb.y; s++)
                {
                    Vector3 p = ch.centres[tb.x + s] - new Vector3(0f, rr, 0f);
                    Vector3 prev = ch.centres[tb.x + Mathf.Max(0, s - 1)], next = ch.centres[tb.x + Mathf.Min(tb.y - 1, s + 1)];
                    Vector3 tan = (next - prev).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, tan).normalized;
                    Vector3 lift = Vector3.Cross(tan, side);
                    for (int a = 0; a < tb.z; a++)
                    {
                        float ang = a * Mathf.PI * 2f / tb.z;
                        Vector3 n = side * Mathf.Cos(ang) + lift * Mathf.Sin(ang);
                        ch.verts[vi] = p + n * rr;
                        ch.normals[vi] = n;
                        vi++;
                    }
                }
            }
            for (int q = 0; q < ch.knots.Count; q++)
            {
                Vector3 c = ch.centres[ch.knots[q]] - new Vector3(0f, MeshR, 0f);
                float w = KnotR, ht = KnotR * .75f;
                ch.verts[vi] = c + new Vector3(w, 0f, 0f); ch.normals[vi++] = Vector3.right;
                ch.verts[vi] = c + new Vector3(-w, 0f, 0f); ch.normals[vi++] = Vector3.left;
                ch.verts[vi] = c + new Vector3(0f, ht, 0f); ch.normals[vi++] = Vector3.up;
                ch.verts[vi] = c + new Vector3(0f, -ht, 0f); ch.normals[vi++] = Vector3.down;
                ch.verts[vi] = c + new Vector3(0f, 0f, w); ch.normals[vi++] = Vector3.forward;
                ch.verts[vi] = c + new Vector3(0f, 0f, -w); ch.normals[vi++] = Vector3.back;
            }
            ch.mesh.vertices = ch.verts;
            ch.mesh.normals = ch.normals;
            ch.mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (chunks == null) return;
            foreach (var ch in chunks) if (ch.mesh != null) Destroy(ch.mesh);
        }
    }
}
