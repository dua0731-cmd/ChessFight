using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ChessFight.Game;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>The numbers of a body pressed out of shape (R1260), by hand: Claude's, none confirmed by the user.</summary>
    public static class RookPressFeel
    {
        public static bool On = true;
        /// <summary>Half as thick as this (m) where a block lay on it, so much of its own relief left on top, and its middle so much
        /// lower than the hips lie (level with the floor: its rim then meets the edge of the hole).</summary>
        public static float Thin = 0.036f, Relief = 0.05f, Sink = 0.03f;
        /// <summary>How far it is spread to the sides, times its own width: the trunk, the head, an arm, a hand, a leg, a foot.</summary>
        public static float Trunk = 1.42f, Head = 1.4f, Arm = 1.9f, Hand = 1.55f, Leg = 1.7f, Foot = 1.5f;
        /// <summary>Beside a block's edge: flat to round again within so far (m); swollen by so much with what was pressed out from
        /// under it, over so far. What sticks out no farther than <c>Along</c> is pressed along, all of it: the upper body (the tips of a
        /// crown would else stand up round out of a flat head), the lower one.</summary>
        public static float Edge = 0.07f, Swell = 0.3f, SwellFar = 0.17f, Along = 0.26f, AlongLow = 0.07f;
        /// <summary>How far it has come back by itself once the block is gone (0 flat .. 1 its own shape).</summary>
        public static float Eased = 0.05f;
        /// <summary>Out of the floor it is still flat for so long (s), then back in its own shape: how many swings a second, how fast they
        /// die down (1 at once).</summary>
        public static float FlatOut = 0.38f, Swings = 4.2f, Damp = 0.24f;
        /// <summary>Flat and out of the floor it flaps as a sheet does: its ends this far (m), so many times a second, dying down so fast.</summary>
        public static float Flap = 0.2f, Flaps = 4.6f, FlapDamp = 0.1f;
        /// <summary>Swinging past its own shape it is swollen: to the side, in height, to the front, times its size (at a whole swing past;
        /// it goes not half as far).</summary>
        public static Vector3 Swollen = new Vector3(0.86f, 1.16f, 1.4f);
    }

    /// <summary>
    /// R1260 (dy 2026-12-31: "적이 블록에 깔릴때 바닥 자국뿐아니라 몸통도 물리를 변형하던가 해서 납작해지게 하면 안돼? 납작이 cc기 말고 몸톰
    /// 자체의 모양이 변했으면 좋겠어"): whoever a rook's block presses into the floor is itself pressed out of shape. In the pose it lies in,
    /// every point of the body that was under a block is brought down to a slab a hand thick and pushed out to the side of its own limb, as
    /// dough under a board; what stuck out from under the block stays round and swells next to the edge. It is worked out once, on
    /// every PC for itself, from the body as it lies there and the blocks over it, and laid into the mesh at rest (a blend shape on a copy
    /// of it), so the flat body then moves with its bones: out of the floor it comes as a flat figure and only then
    /// springs back into its own shape. Drawn only: no hindrance of its own, nothing sent. (The knight's 납작이 is another thing: that one
    /// stands and walks as a low drum.)
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        /// <summary>A body's mesh at rest, read once, and what lies on its surface: eyes, cheeks and lashes are thin shells of their own over
        /// the head. Each of their points is held to the spot of the surface under it, or the pressed face would swallow them.</summary>
        sealed class RbBody
        {
            const float Small = 0.16f, Thick = 0.025f;   // (m: such a shell's size at most, and how far out it may stand)

            public Vector3[] v, n;
            public BoneWeight[] w;
            public Matrix4x4[] bind;
            public int[] tri;
            public bool[] used;         // (the bones that hold any of it)

            /// <summary>For each point the triangle under it (its first corner in <see cref="tri"/>; -1: it is the body itself), where on
            /// that, and how far over it (in the mesh's own measure).</summary>
            public int[] under;
            public Vector3[] on;
            public float[] over;

            /// <summary>Once, off the main thread. <paramref name="metre"/>: one of the mesh's own measure (m).</summary>
            public void Look(float metre)
            {
                lock (this)
                {
                    if (under != null) return;
                    int many = v.Length;
                    var root = new int[many];
                    for (int i = 0; i < many; i++) root[i] = i;
                    int Root(int i)
                    {
                        while (root[i] != i) i = root[i] = root[root[i]];
                        return i;
                    }
                    var same = new Dictionary<Vector3, int>(many);
                    for (int i = 0; i < many; i++)
                        if (same.TryGetValue(v[i], out int other)) root[Root(i)] = Root(other);
                        else same[v[i]] = i;
                    for (int t = 0; t + 2 < tri.Length; t += 3)
                    {
                        int a = Root(tri[t]);
                        root[Root(tri[t + 1])] = a;
                        root[Root(tri[t + 2])] = a;
                    }
                    var parts = new Dictionary<int, List<int>>();
                    for (int i = 0; i < many; i++)
                    {
                        int r = Root(i);
                        if (!parts.TryGetValue(r, out var list)) parts[r] = list = new List<int>();
                        list.Add(i);
                    }
                    var small = new HashSet<int>();
                    var boxes = new Dictionary<int, Bounds>();
                    foreach (var part in parts)
                    {
                        var box = new Bounds(v[part.Value[0]], Vector3.zero);
                        foreach (int i in part.Value) box.Encapsulate(v[i]);
                        boxes[part.Key] = box;
                        if (Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z)) * metre < Small) small.Add(part.Key);
                    }
                    var to = new int[many];
                    var spot = new Vector3[many];
                    var high = new float[many];
                    for (int i = 0; i < many; i++) to[i] = -1;
                    var near = new List<int>();
                    float thick = Thick / metre;
                    foreach (int key in small)
                    {
                        var box = boxes[key];
                        box.Expand(thick * 2f);
                        near.Clear();
                        for (int t = 0; t + 2 < tri.Length; t += 3)
                        {
                            if (small.Contains(Root(tri[t]))) continue;
                            Vector3 a = v[tri[t]], b = v[tri[t + 1]], c = v[tri[t + 2]];
                            if (box.Intersects(new Bounds { min = Vector3.Min(a, Vector3.Min(b, c)), max = Vector3.Max(a, Vector3.Max(b, c)) })) near.Add(t);
                        }
                        bool lies = near.Count > 0;
                        foreach (int i in parts[key])
                        {
                            float best = thick * thick;
                            int at = -1;
                            foreach (int t in near)
                            {
                                Vector3 q = Nearest(v[i], v[tri[t]], v[tri[t + 1]], v[tri[t + 2]]);
                                float d = (v[i] - (q.x * v[tri[t]] + q.y * v[tri[t + 1]] + q.z * v[tri[t + 2]])).sqrMagnitude;
                                if (d >= best) continue;
                                best = d;
                                at = t;
                                spot[i] = q;
                            }
                            if (at < 0) { lies = false; break; }
                            to[i] = at;
                            Vector3 p = spot[i].x * v[tri[at]] + spot[i].y * v[tri[at + 1]] + spot[i].z * v[tri[at + 2]];
                            Vector3 up = Vector3.Cross(v[tri[at + 1]] - v[tri[at]], v[tri[at + 2]] - v[tri[at]]);
                            high[i] = Mathf.Sqrt(best) * (Vector3.Dot(up, v[i] - p) >= 0f ? 1f : -1f);
                        }
                        if (!lies) foreach (int i in parts[key]) to[i] = -1;
                    }
                    on = spot;
                    over = high;
                    under = to;
                }
            }

            /// <summary>The nearest spot of a triangle, as its three corners' shares.</summary>
            static Vector3 Nearest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 ab = b - a, ac = c - a, ap = p - a;
                float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
                if (d1 <= 0f && d2 <= 0f) return new Vector3(1f, 0f, 0f);
                Vector3 bp = p - b;
                float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
                if (d3 >= 0f && d4 <= d3) return new Vector3(0f, 1f, 0f);
                float vc = d1 * d4 - d3 * d2;
                if (vc <= 0f && d1 >= 0f && d3 <= 0f) { float t = d1 / (d1 - d3); return new Vector3(1f - t, t, 0f); }
                Vector3 cp = p - c;
                float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
                if (d6 >= 0f && d5 <= d6) return new Vector3(0f, 0f, 1f);
                float vb = d5 * d2 - d1 * d6;
                if (vb <= 0f && d2 >= 0f && d6 <= 0f) { float t = d2 / (d2 - d6); return new Vector3(1f - t, 0f, t); }
                float va = d3 * d6 - d5 * d4;
                if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) { float t = (d4 - d3) / (d4 - d3 + (d5 - d6)); return new Vector3(0f, 1f - t, t); }
                float all = va + vb + vc;
                return Mathf.Abs(all) < 1e-30f ? new Vector3(1f, 0f, 0f) : new Vector3(va / all, vb / all, vc / all);
            }
        }

        static readonly Dictionary<Mesh, RbBody> rbBodies = new Dictionary<Mesh, RbBody>();

        static RbBody RbBodyOf(Mesh mesh)
        {
            if (rbBodies.TryGetValue(mesh, out var body)) return body;
            if (mesh.isReadable)
            {
                body = new RbBody { v = mesh.vertices, n = mesh.normals, w = mesh.boneWeights, bind = mesh.bindposes, tri = mesh.triangles };
                if (body.v.Length == 0 || body.n.Length != body.v.Length || body.w.Length != body.v.Length) body = null;
                else
                {
                    body.used = new bool[body.bind.Length];
                    foreach (var w in body.w)
                    {
                        if (w.weight0 > 0f) body.used[w.boneIndex0] = true;
                        if (w.weight1 > 0f) body.used[w.boneIndex1] = true;
                        if (w.weight2 > 0f) body.used[w.boneIndex2] = true;
                        if (w.weight3 > 0f) body.used[w.boneIndex3] = true;
                    }
                }
            }
            return rbBodies[mesh] = body;
        }

        /// <summary>The working out, off the main thread: a point of the mesh to where it lies on the floor, pressed, and back into the
        /// mesh at rest. The floor's frame: x to the body's side, y towards its head, z up; its origin the hips.</summary>
        sealed class RbPressing
        {
            const int Parts = 11;

            public RbBody body;
            public float[] to;          // (twelve a bone: the mesh to the floor's frame)
            public int[] part;          // (which part of the body a bone belongs to, and its share of the chest)
            public float[] chest;
            public readonly Vector2[] from = new Vector2[Parts], till = new Vector2[Parts];   // (the line each part lies along)
            public readonly float[] wide = new float[Parts];
            public Vector2[] blocks;    // (their middles, from the hips, in the world's x and z)
            public Vector2 side, head;  // (the frame's x and y in those)
            public float half, thin, relief, sink, edge, swell, swellFar, along, alongLow, metre, flap;
            public Vector3 swollen;
            public int hips;            // (a bone of the hips')

            /// <summary>Where each point lies, pressed; what that is to the mesh at rest; the body swollen; and bent, its middle to the front.</summary>
            public Vector3[] at, moved, turned, grown, grownTurned, bent, bentTurned;

            // One point's shares of the parts; how far beside the blocks the upper and the lower body are still pressed (m).
            readonly float[] share = new float[Parts];
            float reach, reachLow;

            public void Go()
            {
                body.Look(metre);
                Grow();
                int n = body.v.Length;
                at = new Vector3[n];
                moved = new Vector3[n];
                turned = new Vector3[n];
                var m = new float[12];
                var faces = new Vector3[n];
                var sum = new Vector2[Parts];
                var many = new float[Parts];
                for (int i = 0; i < n; i++)
                {
                    Blend(i, m);
                    at[i] = Point(m, body.v[i]);
                    int most = Most(i);
                    sum[most] += new Vector2(at[i].x, at[i].y);
                    many[most] += 1f;
                    if (most > (int)BodyId.Head) continue;
                    if (at[i].y > 0f) reach = Mathf.Max(reach, Away(at[i].x, at[i].y));
                    else reachLow = Mathf.Max(reachLow, Away(at[i].x, at[i].y));
                }
                // (Out from under them by a good part: that part stays round.)
                if (reach > along) reach = 0f;
                if (reachLow > alongLow) reachLow = 0f;
                // The head, the hands and the feet spread from their own middles.
                foreach (int p in new[] { (int)BodyId.Head, (int)BodyId.HandL, (int)BodyId.HandR, (int)BodyId.FootL, (int)BodyId.FootR })
                    if (many[p] > 0f) from[p] = till[p] = sum[p] / many[p];
                for (int i = 0; i < n; i++)
                {
                    if (body.under[i] >= 0) continue;
                    Blend(i, m);
                    Shares(i);
                    Vector3 p = at[i], normal = Turn(m, body.n[i]).normalized;
                    if (normal.sqrMagnitude < 0.5f) normal = Vector3.forward;
                    Vector3 q = Press(p);
                    // The surface there, by two steps along it.
                    Vector3 a = Vector3.Cross(normal, Mathf.Abs(normal.z) < 0.8f ? Vector3.forward : Vector3.right).normalized, b = Vector3.Cross(normal, a);
                    Vector3 facing = Vector3.Cross(Press(p + a * 0.004f) - q, Press(p + b * 0.004f) - q);
                    facing = facing.sqrMagnitude > 1e-12f ? facing.normalized : normal;
                    at[i] = q;
                    faces[i] = facing;
                    moved[i] = Back(m, q - p);
                    turned[i] = Back(m, facing).normalized - body.n[i].normalized;
                }
                // The eyes and the cheeks, as far over the face as they were.
                for (int i = 0; i < n; i++)
                {
                    int t = body.under[i];
                    if (t < 0) continue;
                    Blend(i, m);
                    int a = body.tri[t], b = body.tri[t + 1], c = body.tri[t + 2];
                    Vector3 on = body.on[i], up = (faces[a] * on.x + faces[b] * on.y + faces[c] * on.z).normalized;
                    Vector3 flat = Vector3.Cross(at[b] - at[a], at[c] - at[a]).normalized;
                    if (flat.sqrMagnitude < 0.5f) flat = up;
                    Vector3 p = at[i], q = at[a] * on.x + at[b] * on.y + at[c] * on.z + flat * (body.over[i] * metre);
                    at[i] = q;
                    moved[i] = Back(m, q - p);
                    turned[i] = Back(m, up).normalized - body.n[i].normalized;
                }
            }

            /// <summary>The body as it stands at rest: thicker and taller about its hips; its head and its feet bent back.</summary>
            void Grow()
            {
                int n = body.v.Length;
                grown = new Vector3[n];
                grownTurned = new Vector3[n];
                bent = new Vector3[n];
                bentTurned = new Vector3[n];
                var m = new float[12];
                Array.Copy(to, hips * 12, m, 0, 12);
                Vector3 more = swollen - Vector3.one, less = new Vector3(1f / swollen.x, 1f / swollen.y, 1f / swollen.z);
                float low = float.MaxValue, high = float.MinValue;
                for (int i = 0; i < n; i++)
                {
                    float y = Point(m, body.v[i]).y;
                    if (y < low) low = y;
                    if (y > high) high = y;
                }
                float middle = (low + high) * 0.5f, far = Mathf.Max(0.1f, (high - low) * 0.5f);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = Point(m, body.v[i]), normal = Turn(m, body.n[i]), own = body.n[i].normalized;
                    grown[i] = Back(m, Vector3.Scale(p, more));
                    grownTurned[i] = Back(m, Vector3.Scale(normal, less)).normalized - own;
                    float y = (p.y - middle) / far;
                    bent[i] = Back(m, new Vector3(0f, 0f, -flap * y * y));
                    bentTurned[i] = Back(m, new Vector3(normal.x, normal.y + 2f * flap * y / far * normal.z, normal.z)).normalized - own;
                }
                for (int i = 0; i < n; i++)
                {
                    int t = body.under[i];
                    if (t >= 0) bent[i] = bent[body.tri[t]] * body.on[i].x + bent[body.tri[t + 1]] * body.on[i].y + bent[body.tri[t + 2]] * body.on[i].z;
                }
            }

            Vector3 Press(Vector3 p)
            {
                float away = Away(p.x, p.y) - Mathf.Lerp(reachLow, reach, Smooth((p.y + 0.08f) / 0.16f));
                float w = 1f - Smooth(away / edge), beside = away > 0f ? Mathf.Exp(-(away * away) / (swellFar * swellFar)) * swell : 0f;
                float x = 0f, y = 0f;
                for (int k = 0; k < Parts; k++)
                {
                    if (share[k] <= 0f) continue;
                    Vector2 line = till[k] - from[k], d = new Vector2(p.x, p.y) - from[k];
                    float long2 = line.sqrMagnitude, t = long2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(d, line) / long2) : 0f;
                    float more = share[k] * (wide[k] - 1f);
                    x += more * (d.x - line.x * t);
                    y += more * (d.y - line.y * t);
                }
                float spread = Mathf.Max(w, beside);
                float slab = thin * (float)Math.Tanh(p.z / thin) + relief * p.z - sink;
                return new Vector3(p.x + x * spread, p.y + y * spread, Mathf.Lerp(p.z * (1f + beside), slab, w));
            }

            /// <summary>How far beside the blocks (m); less than nothing: under one.</summary>
            float Away(float x, float y)
            {
                float wx = side.x * x + head.x * y, wz = side.y * x + head.y * y, best = float.MaxValue;
                foreach (var b in blocks)
                {
                    float dx = Mathf.Abs(wx - b.x) - half, dz = Mathf.Abs(wz - b.y) - half;
                    float d = dx > 0f && dz > 0f ? Mathf.Sqrt(dx * dx + dz * dz) : Mathf.Max(dx, dz);
                    if (d < best) best = d;
                }
                return best;
            }

            static float Smooth(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);

            int Most(int i)
            {
                var w = body.w[i];
                int bone = w.boneIndex0;
                float most = w.weight0;
                if (w.weight1 > most) { most = w.weight1; bone = w.boneIndex1; }
                if (w.weight2 > most) { most = w.weight2; bone = w.boneIndex2; }
                if (w.weight3 > most) bone = w.boneIndex3;
                return part[bone];
            }

            void Shares(int i)
            {
                Array.Clear(share, 0, Parts);
                var w = body.w[i];
                Share(w.boneIndex0, w.weight0);
                Share(w.boneIndex1, w.weight1);
                Share(w.boneIndex2, w.weight2);
                Share(w.boneIndex3, w.weight3);
            }

            void Share(int bone, float w)
            {
                if (w <= 0f) return;
                share[part[bone]] += w * (1f - chest[bone]);
                share[(int)BodyId.Chest] += w * chest[bone];
            }

            void Blend(int i, float[] m)
            {
                var w = body.w[i];
                int a = w.boneIndex0 * 12, b = w.boneIndex1 * 12, c = w.boneIndex2 * 12, d = w.boneIndex3 * 12;
                float wa = w.weight0, wb = w.weight1, wc = w.weight2, wd = w.weight3;
                for (int k = 0; k < 12; k++) m[k] = to[a + k] * wa + to[b + k] * wb + to[c + k] * wc + to[d + k] * wd;
            }

            static Vector3 Point(float[] m, Vector3 v) => new Vector3(
                m[0] * v.x + m[1] * v.y + m[2] * v.z + m[3], m[4] * v.x + m[5] * v.y + m[6] * v.z + m[7], m[8] * v.x + m[9] * v.y + m[10] * v.z + m[11]);

            static Vector3 Turn(float[] m, Vector3 v) => new Vector3(
                m[0] * v.x + m[1] * v.y + m[2] * v.z, m[4] * v.x + m[5] * v.y + m[6] * v.z, m[8] * v.x + m[9] * v.y + m[10] * v.z);

            /// <summary>A way in the floor's frame, back in the mesh at rest.</summary>
            static Vector3 Back(float[] m, Vector3 v)
            {
                float a = m[0], b = m[1], c = m[2], d = m[4], e = m[5], f = m[6], g = m[8], h = m[9], k = m[10];
                float x = e * k - f * h, y = f * g - d * k, z = d * h - e * g, det = a * x + b * y + c * z;
                if (Mathf.Abs(det) < 1e-20f) return Vector3.zero;
                det = 1f / det;
                return new Vector3(
                    (x * v.x + (c * h - b * k) * v.y + (b * f - c * e) * v.z) * det,
                    (y * v.x + (a * k - c * g) * v.y + (c * d - a * f) * v.z) * det,
                    (z * v.x + (b * g - a * h) * v.y + (a * e - b * d) * v.z) * det);
            }
        }

        /// <summary>One pressed body on this screen: its own skin off, the pressed one on the same bones in its place.</summary>
        sealed class RbPressed
        {
            public RagdollPawn who;
            public SkinnedMeshRenderer skin, flat;
            public Mesh was, mesh;
            public RbPressing work;
            public Task task;
            public Vector3 origin;
            public Quaternion frame;
            /// <summary>1 pressed .. 0 its own shape; under and over that as it springs.</summary>
            public float k, speed, outFor = -1f;
            /// <summary>How far it is bent now, 1 its head and feet back; and how fast that goes.</summary>
            public float bend, bendSpeed;
            /// <summary>The bones of its own, and those the pressed skin hangs on: stiff in the pose it was pressed in, about the hips, as a
            /// figure cut out of card, until it springs back (<see cref="loose"/> 0 stiff .. 1 as its own).</summary>
            public Transform[] bones, still;
            public Vector3[] lay;
            public Quaternion[] turn;
            public GameObject rig;
            public float loose;
            public bool open, sprung;
            public Vector3 hips;

            /// <summary>Where the work is done with: the body's outline for the hole.</summary>
            public bool Worked => task != null && task.IsCompleted;

            public void End()
            {
                if (flat != null) UnityEngine.Object.Destroy(flat.gameObject);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
                if (rig != null) UnityEngine.Object.Destroy(rig);
                if (skin != null && flat != null) skin.forceRenderingOff = false;
                flat = null;
                mesh = null;
            }
        }

        readonly List<RbPressed> rbPressed = new List<RbPressed>();
        int rbDressed = -1;
        static readonly List<Material> rbMats = new List<Material>(), rbMatsNow = new List<Material>();
        static readonly List<Vector2> rbOver = new List<Vector2>();

        /// <summary>The body lies in the floor: its new shape is begun (null: this body has none).</summary>
        RbPressed RbPressBegin(RagdollPawn who, Vector3 at)
        {
            var skin = who != null ? who.skin : null;
            var sync = who != null ? who.VisualSync : null;
            if (!RookPressFeel.On || skin == null || skin.sharedMesh == null || sync == null) return null;
            foreach (var other in rbPressed) if (other.who == who) return null;
            var body = RbBodyOf(skin.sharedMesh);
            var bones = skin.bones;
            if (body == null || bones.Length != body.bind.Length) return null;
            var p = new RbPressed { who = who, skin = skin, was = skin.sharedMesh, origin = who.bodies[0].transform.position, frame = who.RookLies };
            var w = p.work = new RbPressing
            {
                body = body, to = new float[bones.Length * 12], part = new int[bones.Length], chest = new float[bones.Length],
                half = RookBlocks.S * 0.5f, thin = RookPressFeel.Thin, relief = RookPressFeel.Relief, sink = RookPressFeel.Sink,
                edge = RookPressFeel.Edge, swell = RookPressFeel.Swell, swellFar = RookPressFeel.SwellFar, along = RookPressFeel.Along, alongLow = RookPressFeel.AlongLow, swollen = RookPressFeel.Swollen, flap = RookPressFeel.Flap,
            };
            var driven = new Dictionary<Transform, RagdollVisualSync.Entry>();
            foreach (var e in sync.entries) if (e.bone != null) driven[e.bone] = e;
            Matrix4x4 floor = Matrix4x4.TRS(p.origin, p.frame, Vector3.one).inverse;
            for (int i = 0; i < bones.Length; i++)
            {
                var m = bones[i] != null ? floor * bones[i].localToWorldMatrix * body.bind[i] : Matrix4x4.identity;
                for (int row = 0; row < 3; row++) for (int col = 0; col < 4; col++) w.to[i * 12 + row * 4 + col] = m[row, col];
                var b = bones[i];
                if (b != null && b.name.EndsWith("Hips", StringComparison.Ordinal)) w.hips = i;
                while (b != null && !driven.ContainsKey(b)) b = b.parent;
                if (b == null) continue;   // (the hips')
                var e = driven[b];
                w.part[i] = e.driverA;
                if (e.driverB == (int)BodyId.Chest) w.chest[i] = e.blend;
            }
            w.metre = new Vector3(w.to[0], w.to[4], w.to[8]).magnitude;
            if (bones[w.hips] == null) return null;
            p.bones = bones;
            p.lay = new Vector3[bones.Length];
            p.turn = new Quaternion[bones.Length];
            Vector3 mid = bones[w.hips].position;
            Quaternion straight = Quaternion.Inverse(bones[w.hips].rotation);
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                p.lay[i] = straight * (bones[i].position - mid);
                p.turn[i] = straight * bones[i].rotation;
            }
            Vector2 In(BodyId id) => floor.MultiplyPoint3x4(who.bodies[(int)id].transform.position);
            void Line(BodyId id, Vector2 from, Vector2 till, float wide)
            {
                w.from[(int)id] = from;
                w.till[(int)id] = till;
                w.wide[(int)id] = wide;
            }
            Vector2 hips = In(BodyId.Hips), chest = In(BodyId.Chest), head = In(BodyId.Head);
            Line(BodyId.Hips, hips, chest, RookPressFeel.Trunk);
            Line(BodyId.Chest, hips, head, RookPressFeel.Trunk);
            Line(BodyId.Head, head, head, RookPressFeel.Head);
            Line(BodyId.ArmL, In(BodyId.ArmL), In(BodyId.HandL), RookPressFeel.Arm);
            Line(BodyId.ArmR, In(BodyId.ArmR), In(BodyId.HandR), RookPressFeel.Arm);
            Line(BodyId.HandL, In(BodyId.HandL), In(BodyId.HandL), RookPressFeel.Hand);
            Line(BodyId.HandR, In(BodyId.HandR), In(BodyId.HandR), RookPressFeel.Hand);
            Line(BodyId.ThighL, In(BodyId.ThighL), In(BodyId.FootL), RookPressFeel.Leg);
            Line(BodyId.ThighR, In(BodyId.ThighR), In(BodyId.FootR), RookPressFeel.Leg);
            Line(BodyId.FootL, In(BodyId.FootL), In(BodyId.FootL), RookPressFeel.Foot);
            Line(BodyId.FootR, In(BodyId.FootR), In(BodyId.FootR), RookPressFeel.Foot);
            Vector3 side = p.frame * Vector3.right, up = p.frame * Vector3.up;
            w.side = new Vector2(side.x, side.z);
            w.head = new Vector2(up.x, up.z);
            rbOver.Clear();
            foreach (var b in RookBlocks.All)
                if (RbOver(b, at, 1.7f)) rbOver.Add(new Vector2(b.Centre.x - p.origin.x, b.Centre.z - p.origin.z));
            if (rbOver.Count == 0) rbOver.Add(new Vector2(at.x - p.origin.x, at.z - p.origin.z));   // (it has gone to bits already)
            w.blocks = rbOver.ToArray();
            p.task = Task.Run(w.Go);
            rbPressed.Add(p);
            return p;
        }

        /// <summary>A block lying on the floor by a spot, or about to.</summary>
        static bool RbOver(RookBlock b, Vector3 at, float near)
        {
            if (b.go == null || b.y > at.y + (b.state == RookBlock.Falls ? 1.6f : 0.5f) || b.y < at.y - 0.8f) return false;
            Vector3 c = b.Centre;
            return Mathf.Abs(c.x - at.x) < near && Mathf.Abs(c.z - at.z) < near;
        }

        /// <summary>The pressed skin made of what was worked out, on the bones of the body's own.</summary>
        bool RbPressDress(RbPressed p)
        {
            if (p.task.IsFaulted || p.skin == null || p.skin.sharedMesh != p.was)
            {
                if (p.task.IsFaulted) FxFault("rook press", p.task.Exception);
                return false;
            }
            p.mesh = Instantiate(p.was);
            p.mesh.name = p.was.name + " (pressed)";
            p.mesh.hideFlags = HideFlags.HideAndDontSave;
            p.mesh.AddBlendShapeFrame("Pressed", 100f, p.work.moved, p.work.turned, null);
            p.mesh.AddBlendShapeFrame("Swollen", 100f, p.work.grown, p.work.grownTurned, null);
            p.mesh.AddBlendShapeFrame("Bent", 100f, p.work.bent, p.work.bentTurned, null);
            var go = new GameObject("Rook pressed skin") { layer = p.skin.gameObject.layer };
            go.transform.SetParent(p.skin.transform.parent, false);
            go.transform.localPosition = p.skin.transform.localPosition;
            go.transform.localRotation = p.skin.transform.localRotation;
            go.transform.localScale = p.skin.transform.localScale;
            var r = go.AddComponent<SkinnedMeshRenderer>();
            GameCharacters.LeaveBe(r);
            r.sharedMesh = p.mesh;
            p.rig = new GameObject("Rook pressed bones");
            p.still = new Transform[p.bones.Length];
            for (int i = 0; i < p.still.Length; i++)
            {
                if (i != p.work.hips && (p.bones[i] == null || !p.work.body.used[i])) continue;
                p.still[i] = new GameObject(p.bones[i].name).transform;
                p.still[i].SetParent(p.rig.transform, false);
            }
            var held = new Transform[p.still.Length];
            for (int i = 0; i < held.Length; i++) held[i] = p.still[i] != null ? p.still[i] : p.still[p.work.hips];
            RbStill(p);
            r.bones = held;
            r.rootBone = p.skin.rootBone;
            var box = p.skin.localBounds;
            box.Expand(box.size * 0.6f);
            r.localBounds = box;
            r.quality = p.skin.quality;
            r.shadowCastingMode = p.skin.shadowCastingMode;
            r.receiveShadows = p.skin.receiveShadows;
            r.lightProbeUsage = p.skin.lightProbeUsage;
            r.reflectionProbeUsage = p.skin.reflectionProbeUsage;
            p.flat = r;
            return true;
        }

        /// <summary>The pressed skin's bones about the hips of today: in the pose it was pressed in, or on the way back to its own.</summary>
        static void RbStill(RbPressed p)
        {
            var hips = p.bones[p.work.hips];
            if (hips == null) return;
            Vector3 mid = hips.position;
            Quaternion turned = hips.rotation;
            for (int i = 0; i < p.still.Length; i++)
            {
                if (p.still[i] == null || p.bones[i] == null) continue;
                Vector3 at = mid + turned * p.lay[i];
                Quaternion turn = turned * p.turn[i];
                if (p.loose > 0f)
                {
                    at = Vector3.Lerp(at, p.bones[i].position, p.loose);
                    turn = Quaternion.Slerp(turn, p.bones[i].rotation, p.loose);
                }
                p.still[i].SetPositionAndRotation(at, turn);
                p.still[i].localScale = p.bones[i].lossyScale;
            }
        }

        /// <summary>One frame of a pressed body (RbStampStep's: the body is out of the floor, the blocks over it are gone). False: it is
        /// itself again.</summary>
        bool RbPressStep(RbPressed p, float dt, bool open, bool isOut)
        {
            if (p.who == null || p.skin == null || p.skin.sharedMesh != p.was) return false;
            Vector3 hips = p.who.bodies[0].transform.position, from = p.hips;
            p.hips = hips;
            if (p.flat == null)
            {
                if (!p.Worked || rbDressed == Time.frameCount) return true;
                rbDressed = Time.frameCount;   // (one a frame: the blocks lie over them all yet)
                if (!RbPressDress(p)) return false;
            }
            else if ((hips - from).sqrMagnitude > 9f) return false;   // (put somewhere else: a respawn)
            float aim = 1f, swings = 9f, damp = 0.5f;
            if (open)
            {
                aim = 1f - RookPressFeel.Eased;
                swings = 6f;
                damp = 0.13f;
                if (!p.open) p.speed -= 5f;   // (the weight is off it: it quivers)
                p.open = true;
            }
            float flap = RookPressFeel.Flaps * Mathf.PI * 2f;
            if (isOut)
            {
                if (p.outFor < 0f) p.bendSpeed = flap;   // (pulled out by its middle: the ends come after)
                p.outFor = Mathf.Max(0f, p.outFor) + dt;
                if (p.outFor >= RookPressFeel.FlatOut)
                {
                    aim = 0f;
                    swings = RookPressFeel.Swings;
                    damp = RookPressFeel.Damp;
                    p.sprung = true;
                }
            }
            float turn = swings * Mathf.PI * 2f;
            for (float left = Mathf.Min(dt, 0.1f); left > 0f; left -= 1f / 240f)
            {
                float step = Mathf.Min(left, 1f / 240f);
                p.speed += (-turn * turn * (p.k - aim) - 2f * damp * turn * p.speed) * step;
                p.k += p.speed * step;
                p.bendSpeed += (-flap * flap * p.bend - 2f * RookPressFeel.FlapDamp * flap * p.bendSpeed) * step;
                p.bend += p.bendSpeed * step;
            }
            p.k = Mathf.Clamp(p.k, -0.6f, 1.25f);
            if (p.sprung) p.loose = Mathf.Max(p.loose, 1f - Mathf.Clamp01(p.k));
            p.flat.SetBlendShapeWeight(0, Mathf.Max(0f, p.k) * 100f);
            p.flat.SetBlendShapeWeight(1, Mathf.Max(0f, -p.k) * 100f);
            p.flat.SetBlendShapeWeight(2, p.bend * Mathf.Clamp01(p.k) * 100f);
            return !p.sprung || Mathf.Abs(p.k) > 0.012f || Mathf.Abs(p.speed) > 0.35f;
        }

        /// <summary>After every other way of drawing a piece has had its frame: the pressed one is seen, the skin it stands for is not.</summary>
        void RookPressFrame()
        {
            foreach (var p in rbPressed)
            {
                if (p.flat == null || p.skin == null) continue;
                RbStill(p);
                bool drawn = giants.ContainsKey(p.who);   // (at another size, in other paint: drawn from this one, UltGiants)
                p.skin.forceRenderingOff = true;
                p.flat.forceRenderingOff = drawn;
                p.flat.enabled = p.skin.enabled;
                p.flat.renderingLayerMask = p.skin.renderingLayerMask;
                p.skin.GetSharedMaterials(rbMats);
                p.flat.GetSharedMaterials(rbMatsNow);
                bool same = rbMats.Count == rbMatsNow.Count;
                for (int i = 0; i < rbMats.Count && same; i++) same = rbMats[i] == rbMatsNow[i];
                if (!same) p.flat.sharedMaterials = rbMats.ToArray();
                if (p.skin.HasPropertyBlock())
                {
                    if (rbBlock == null) rbBlock = new MaterialPropertyBlock();
                    p.skin.GetPropertyBlock(rbBlock);
                    p.flat.SetPropertyBlock(rbBlock);
                }
                else if (p.flat.HasPropertyBlock()) p.flat.SetPropertyBlock(null);
            }
        }

        void RbPressEnd(ref RbPressed p)
        {
            if (p == null) return;
            p.End();
            rbPressed.Remove(p);
            p = null;
        }

        void DestroyRookPress()
        {
            foreach (var p in rbPressed) p.End();
            rbPressed.Clear();
        }

        /// <summary>The skin a piece is drawn from now: its own, or the pressed one.</summary>
        SkinnedMeshRenderer DrawnSkin(RagdollPawn who)
        {
            foreach (var p in rbPressed) if (p.who == who && p.flat != null) return p.flat;
            return who.skin;
        }
    }
}
