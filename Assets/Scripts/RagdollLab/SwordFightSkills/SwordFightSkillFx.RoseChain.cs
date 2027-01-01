using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 장미 사슬검 (개편판, the queen's third skill) as it is seen since 2026-12-31 (the user: "사슬이 처음에 사슬처럼 감싸쥐며
    /// 적을 붙잡고 돌아야 하며 주위에 장미색이 풍겨야 해"):
    /// <list type="bullet">
    /// <item>her sword comes apart into a chain of links and blade pieces and runs out of its tip, snaking, petals coming
    /// off it;</item>
    /// <item>it whips round whoever it reaches, coil on coil, wide and then tight, the piece turning in it; roses open on the
    /// coils, petals go round with it and rose-coloured air rises off it;</item>
    /// <item>she hauls it in, still turning, the petals streaming behind;</item>
    /// <item>before her the coils let go: the roses burst into petals, which come down slowly and lie on the board, and the
    /// chain runs back into the sword. A miss falls slack on the floor and is drawn back in.</item>
    /// </list>
    /// All of it is drawn from the skill's state and its clock (every screen has them: SwordWire). The links are real lit
    /// steel, one mesh laid along the chain's way each frame; what is rose is ChessFight/Sword Rose. Its colour is a rose
    /// of its own, not the queen's gold (the user asked for it), with a little of that gold in it since later the same day
    /// ("지금 색이 좋고 여기서 좀만 더 퀸 스킬 색인 금빛을 섞어서 조화롭게"): the petals' lips, the glint down the chain, the steel,
    /// and one petal in seven is gold leaf (<see cref="RoseLip"/>); a foe's turns red as every other skill's does. No sounds
    /// yet. Not seen in Unity by the user yet.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        static readonly Kit.Palette Rose = new Kit.Palette("#E8386C", "#FFC6D6", "#6E0C2C", "#2A0614");
        static readonly Color RoseLamp = new Color(1f, 0.43f, 0.565f);
        /// <summary>The pale of the rose gone to the queen's gold, for the edges and the glints.</summary>
        static readonly Color RoseLip = new Color(1f, 0.80f, 0.50f);

        static readonly int RoseHeatId = Shader.PropertyToID("_Heat");

        Material matPetal, matAura, matGlow, matChain;
        Mesh meshRose, meshAura;
        bool roseLooked;

        bool RoseReady()
        {
            if (roseLooked) return matPetal != null;
            roseLooked = true;
            var shader = Shader.Find("ChessFight/Sword Rose");
            if (shader == null) shader = Resources.Load<Shader>("SwordFightSkillFx/SwordRose");
            if (shader == null || !shader.isSupported) return false;
            Material Made(string look, bool solid)
            {
                var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Sword rose " + look };
                m.EnableKeyword(look);
                m.SetFloat("_Src", (float)BlendMode.One);
                m.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_Write", solid ? 1f : 0f);
                // The petals before the air round them.
                if (solid) m.renderQueue = (int)RenderQueue.Transparent - 10;
                return m;
            }
            matPetal = Made("ROSE_PETAL", true);
            matAura = Made("ROSE_AURA", false);
            matGlow = Made("ROSE_GLOW", false);
            // Bright steel with a breath of rose and gold in it.
            matChain = LitMaterials.NewLit(new Color(0.76f, 0.57f, 0.49f), 0.70f, 0.63f);
            matChain.hideFlags = HideFlags.HideAndDontSave;
            matChain.name = "Rose chain";
            meshRose = RoseBloom();
            meshAura = AuraShell();
            return true;
        }

        void WarmRose(System.Action<Material, Mesh> pair)
        {
            if (!RoseReady()) return;
            pair(matPetal, meshRose);
            pair(matAura, meshAura);
            pair(matGlow, kit.meshQuad);
            pair(matChain, kit.meshBall);
        }

        void DestroyRoseParts()
        {
            foreach (var m in new[] { matPetal, matAura, matGlow, matChain }) if (m != null) Destroy(m);
            if (meshRose != null) Destroy(meshRose);
            if (meshAura != null) Destroy(meshAura);
        }

        // ---------------------------------------------------------------- the meshes made once

        /// <summary>A petal's patch: across -1..1, up 0..1, cupped; one more of them on the lists.</summary>
        static void AddPetal(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> c, List<int> t,
            Vector3 foot, Vector3 up, Vector3 side, Vector3 front, float length, float width, float cup, float curl, Color tint, int across = 4, int tall = 4)
        {
            int first = v.Count;
            for (int j = 0; j < tall; j++)
            {
                float y = j / (float)(tall - 1);
                for (int i = 0; i < across; i++)
                {
                    float x = i / (float)(across - 1) * 2f - 1f;
                    // Cupped toward its front at the sides, its tip curled away from it.
                    float inward = cup * x * x - curl * y * y;
                    v.Add(foot + up * (length * (y - 0.18f * curl * y * y)) + side * (x * width * 0.5f) + front * (inward * length));
                    Vector3 slope = up + front * (-2f * curl * y);
                    Vector3 cross = side + front * (4f * cup * x * length / Mathf.Max(0.01f, width));
                    n.Add(Vector3.Cross(slope, cross).normalized);
                    uv.Add(new Vector2(x, y));
                    c.Add(tint);
                }
            }
            for (int j = 0; j < tall - 1; j++)
                for (int i = 0; i < across - 1; i++)
                {
                    int k = first + j * across + i;
                    t.Add(k); t.Add(k + across); t.Add(k + 1);
                    t.Add(k + 1); t.Add(k + across); t.Add(k + across + 1);
                }
        }

        /// <summary>A rose, open, looking along +z, about 1 m across: petals on a spiral, closed at the heart and wide outside.</summary>
        static Mesh RoseBloom()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
            const int Petals = 19;
            for (int i = 0; i < Petals; i++)
            {
                float k = i / (Petals - 1f), a = i * 137.5f * Mathf.Deg2Rad;
                var way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                float open = Mathf.Lerp(8f, 74f, Mathf.Pow(k, 1.15f)) * Mathf.Deg2Rad;
                Vector3 up = Vector3.forward * Mathf.Cos(open) + way * Mathf.Sin(open);
                Vector3 front = Vector3.forward * Mathf.Sin(open) - way * Mathf.Cos(open);   // toward the heart
                Vector3 side = Vector3.Cross(up, front);
                float length = Mathf.Lerp(0.30f, 0.52f, k), width = Mathf.Lerp(0.20f, 0.56f, k);
                float shade = Mathf.Lerp(0.62f, 1.05f, k);
                AddPetal(v, n, uv, c, t, way * Mathf.Lerp(0.015f, 0.05f, k) - Vector3.forward * 0.05f * k, up, side, front, length, width,
                    Mathf.Lerp(0.34f, 0.10f, k), Mathf.Lerp(0f, 0.24f, k), new Color(shade, shade, shade, 1f));
            }
            var m = new Mesh { name = "Chain rose", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The shell the rose air is drawn on: 1 m high, wider at its foot and again at its top, radius about 1.</summary>
        static Mesh AuraShell()
        {
            const int Round = 40, Tall = 6;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
            for (int j = 0; j <= Tall; j++)
                for (int i = 0; i <= Round; i++)
                {
                    float y = j / (float)Tall, a = i * Mathf.PI * 2f / Round;
                    float r = 1.12f - 0.42f * Mathf.Sin(Mathf.PI * Mathf.Pow(y, 0.8f)) + 0.12f * y;
                    var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    v.Add(way * r + Vector3.up * y);
                    n.Add(way);
                    uv.Add(new Vector2(i / (float)Round, y));
                    c.Add(Color.white);
                }
            for (int j = 0; j < Tall; j++)
                for (int i = 0; i < Round; i++)
                {
                    int k = j * (Round + 1) + i;
                    t.AddRange(new[] { k, k + Round + 1, k + 1, k + 1, k + Round + 1, k + Round + 2 });
                }
            var m = new Mesh { name = "Rose air", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>One part drawn with the rose shader or the chain's steel: its own object, its numbers set each frame.</summary>
        sealed class RosePart
        {
            public readonly Transform t;
            public readonly Mesh own;       // a mesh of its own (the chain, its glow, the petals): laid in the world each frame
            readonly MeshRenderer r;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly bool rose;

            public RosePart(Kit kit, Material material, Mesh mesh, string name, bool rose = true, bool shadow = false)
            {
                var go = new GameObject(name);
                go.transform.SetParent(kit.root, false);
                t = go.transform;
                if (mesh == null)
                {
                    own = mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                    mesh.MarkDynamic();
                    t.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                }
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = shadow;
                r.enabled = false;
                this.rose = rose;
            }

            public void Show(float alpha, float heat, float clock)
            {
                if (r == null) return;
                bool on = alpha > 0.004f;
                if (r.enabled != on) r.enabled = on;
                if (!on || !rose) return;
                block.SetColor(ThirdEdgeId, Rose.main);
                block.SetColor(ThirdLipId, RoseLip);
                block.SetColor(ThirdDeepId, Rose.deep);
                block.SetFloat(ThirdAlphaId, Mathf.Clamp01(alpha));
                block.SetFloat(RoseHeatId, heat);
                block.SetFloat(ThirdClockId, clock);
                r.SetPropertyBlock(block);
            }

            public void Destroy()
            {
                if (own != null) Object.Destroy(own);
                if (t != null) Object.Destroy(t.gameObject);
            }
        }

        // ---------------------------------------------------------------- the chain's links

        // One link (a long ring) and one blade piece, along +z, their flat way +y: worked out once.
        static Vector3[] linkV, linkN, shardV, shardN;
        static int[] linkT, shardT;

        const float LinkPitch = 0.102f, LinkSwell = 1.25f;

        static void MakeLinks()
        {
            if (linkV != null) return;
            const int Round = 10, Wire = 5;
            const float HalfLong = 0.032f, HalfWide = 0.026f, Thick = 0.0105f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < Round; i++)
            {
                // Round a stadium in the x/z plane: two half circles, their middles apart along z.
                float a = i * Mathf.PI * 2f / Round;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 mid = way * HalfWide + Vector3.forward * (Mathf.Sign(Mathf.Sin(a) + 1e-4f) * HalfLong);
                for (int j = 0; j < Wire; j++)
                {
                    float b = j * Mathf.PI * 2f / Wire;
                    Vector3 normal = way * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v.Add(mid + normal * Thick);
                    n.Add(normal);
                }
            }
            for (int i = 0; i < Round; i++)
                for (int j = 0; j < Wire; j++)
                {
                    int a = i * Wire + j, b = i * Wire + (j + 1) % Wire, c = (i + 1) % Round * Wire + j, d = (i + 1) % Round * Wire + (j + 1) % Wire;
                    t.AddRange(new[] { a, b, c, c, b, d });
                }
            linkV = v.ToArray(); linkN = n.ToArray(); linkT = t.ToArray();

            // A piece of the blade: a long flat diamond with a thorn swept back on each side, hard edged (its own corners a face).
            v.Clear(); n.Clear(); t.Clear();
            Vector3 front = Vector3.forward * 0.088f, back = Vector3.back * 0.056f, left = new Vector3(-0.050f, 0f, -0.026f), right = new Vector3(0.050f, 0f, -0.026f);
            Vector3 top = new Vector3(0f, 0.027f, -0.004f), under = new Vector3(0f, -0.027f, -0.004f);
            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(normal, a + b + c) < 0f) { normal = -normal; (b, c) = (c, b); }
                foreach (var p in new[] { a, b, c }) { t.Add(v.Count); v.Add(p); n.Add(normal); }
            }
            foreach (var h in new[] { top, under })
            {
                Face(front, right, h); Face(right, back, h); Face(back, left, h); Face(left, front, h);
            }
            shardV = v.ToArray(); shardN = n.ToArray(); shardT = t.ToArray();
        }

        /// <summary>The way the chain lies this frame: its points from the sword to the tip, each with the way its flat side
        /// looks, and the length up to it.</summary>
        sealed class ChainWay
        {
            public readonly List<Vector3> p = new List<Vector3>(), flat = new List<Vector3>();
            public readonly List<float> at = new List<float>();
            public float Length => at.Count == 0 ? 0f : at[at.Count - 1];

            public void Clear() { p.Clear(); flat.Clear(); at.Clear(); }

            public void Add(Vector3 point, Vector3 up)
            {
                at.Add(p.Count == 0 ? 0f : at[at.Count - 1] + (point - p[p.Count - 1]).magnitude);
                p.Add(point);
                flat.Add(up);
            }

            int cursor;

            public void Sample(float s, out Vector3 point, out Vector3 along, out Vector3 up)
            {
                if (cursor >= p.Count - 1 || at[cursor] > s) cursor = 0;
                while (cursor < p.Count - 2 && at[cursor + 1] < s) cursor++;
                float k = Mathf.Clamp01((s - at[cursor]) / Mathf.Max(1e-5f, at[cursor + 1] - at[cursor]));
                point = Vector3.LerpUnclamped(p[cursor], p[cursor + 1], k);
                along = p[cursor + 1] - p[cursor];
                up = Vector3.LerpUnclamped(flat[cursor], flat[cursor + 1], k);
            }
        }

        // Shared by every chain: filled and handed to its mesh within one step.
        static readonly List<Vector3> bufV = new List<Vector3>(12000), bufN = new List<Vector3>(12000);
        static readonly List<Vector2> bufUv = new List<Vector2>(1200);
        static readonly List<Color> bufC = new List<Color>(1200);
        static readonly List<int> bufT = new List<int>(40000);

        static void ClearBuffers() { bufV.Clear(); bufN.Clear(); bufUv.Clear(); bufC.Clear(); bufT.Clear(); }

        /// <summary>The links laid along the way from <paramref name="tail"/> m on: counted from the tip, so they come out of
        /// the sword as it lengthens. Two links, each turned a quarter from the last, then a piece of the blade.</summary>
        static void LayLinks(Mesh mesh, ChainWay way, float length, float swell)
        {
            MakeLinks();
            ClearBuffers();
            int many = Mathf.Min(230, Mathf.FloorToInt(length / LinkPitch));
            for (int i = 0; i < many; i++)
            {
                float s = length - (i + 0.35f) * LinkPitch;
                if (s < 0f) break;
                way.Sample(s, out var p, out var along, out var up);
                if (along.sqrMagnitude < 1e-10f) continue;
                along.Normalize();
                Vector3 y = up - along * Vector3.Dot(up, along);
                y = y.sqrMagnitude > 1e-8f ? y.normalized : Vector3.Cross(along, Vector3.right).normalized;
                bool shard = i % 3 == 0;
                if (!shard && i % 3 == 2) y = Vector3.Cross(along, y);
                Vector3 x = Vector3.Cross(y, along);
                float size = shard && i == 0 ? 1.9f : swell;   // the tip: the point of the sword
                var sv = shard ? shardV : linkV; var sn = shard ? shardN : linkN; var st = shard ? shardT : linkT;
                int first = bufV.Count;
                for (int k = 0; k < sv.Length; k++)
                {
                    Vector3 a = sv[k], b = sn[k];
                    bufV.Add(new Vector3(p.x + (x.x * a.x + y.x * a.y + along.x * a.z) * size, p.y + (x.y * a.x + y.y * a.y + along.y * a.z) * size,
                        p.z + (x.z * a.x + y.z * a.y + along.z * a.z) * size));
                    bufN.Add(new Vector3(x.x * b.x + y.x * b.y + along.x * b.z, x.y * b.x + y.y * b.y + along.y * b.z, x.z * b.x + y.z * b.y + along.z * b.z));
                }
                for (int k = 0; k < st.Length; k++) bufT.Add(first + st[k]);
            }
            mesh.Clear();
            mesh.SetVertices(bufV);
            mesh.SetNormals(bufN);
            mesh.SetTriangles(bufT, 0, false);
            mesh.bounds = Around(way, 0.4f);
        }

        /// <summary>The soft light along it: a ribbon that faces the eye.</summary>
        void LayGlow(Mesh mesh, ChainWay way, float length, float half)
        {
            ClearBuffers();
            Vector3 eye = Eye;
            int n = way.p.Count;
            for (int i = 0; i < n; i++)
            {
                if (way.at[i] > length) break;
                Vector3 p = way.p[i], along = way.p[Mathf.Min(n - 1, i + 1)] - way.p[Mathf.Max(0, i - 1)];
                Vector3 side = Vector3.Cross(along, eye - p);
                side = side.sqrMagnitude > 1e-9f ? side.normalized * half : Vector3.zero;
                // Thinner out at both ends.
                float a = Mathf.Clamp01(way.at[i] / 0.3f) * Mathf.Clamp01((length - way.at[i]) / 0.25f + 0.15f);
                for (int j = -1; j <= 1; j += 2)
                {
                    bufV.Add(p + side * j);
                    bufN.Add(Vector3.up);
                    bufUv.Add(new Vector2(way.at[i], j));
                    bufC.Add(new Color(1f, 1f, 1f, a));
                }
                if (i > 0)
                {
                    int k = bufV.Count - 4;
                    bufT.Add(k); bufT.Add(k + 1); bufT.Add(k + 2); bufT.Add(k + 2); bufT.Add(k + 1); bufT.Add(k + 3);
                }
            }
            Fill(mesh, Around(way, 0.4f));
        }

        static void Fill(Mesh mesh, Bounds bounds)
        {
            mesh.Clear();
            mesh.SetVertices(bufV);
            mesh.SetNormals(bufN);
            mesh.SetUVs(0, bufUv);
            mesh.SetColors(bufC);
            mesh.SetTriangles(bufT, 0, false);
            mesh.bounds = bounds;
        }

        static Bounds Around(ChainWay way, float room)
        {
            var b = new Bounds(way.p.Count > 0 ? way.p[0] : Vector3.zero, Vector3.zero);
            foreach (var p in way.p) b.Encapsulate(p);
            b.Expand(room);
            return b;
        }

        // ---------------------------------------------------------------- the petals

        struct RosePetal
        {
            public Vector3 pos, vel, axis;
            public Quaternion rot;
            public float spin, size, age, life, phase, shade, floor;
            public bool lying, gold;   // (gold: of gold leaf)
            /// <summary>Going round the piece in the coils: its angle, its way out and up from the middle, its speed. Off once
            /// let go.</summary>
            public bool round;
            public float a, r, h, speed, rise;
        }

        static RosePetal NewPetal(Vector3 at, Vector3 vel, float life, float floor) => new RosePetal
        {
            pos = at, vel = vel, axis = Random.onUnitSphere, rot = Random.rotation, spin = Random.Range(220f, 620f), size = Random.Range(0.045f, 0.082f),
            life = life, phase = Random.Range(0f, 6.283f), shade = Random.Range(0.72f, 1.12f), floor = floor, gold = Random.value < 0.14f,
        };

        /// <summary>One step of every petal, and their mesh: carried round, or falling slowly from side to side, or lying; some
        /// of them gold leaf (<paramref name="gold"/>).</summary>
        static void StepPetals(List<RosePetal> petals, Mesh mesh, float d, Vector3 middle, bool gold)
        {
            ClearBuffers();
            var bounds = new Bounds(petals.Count > 0 ? petals[0].pos : middle, Vector3.one * 0.2f);
            for (int i = petals.Count - 1; i >= 0; i--)
            {
                var q = petals[i];
                q.age += d;
                if (q.age >= q.life) { petals.RemoveAt(i); continue; }
                if (q.round)
                {
                    q.a += q.speed * d;
                    q.h += q.rise * d;
                    Vector3 to = middle + new Vector3(Mathf.Sin(q.a) * q.r, q.h, Mathf.Cos(q.a) * q.r);
                    if (d > 1e-5f) q.vel = Vector3.Lerp(q.vel, (to - q.pos) / d, 0.6f);
                    q.pos = to;
                }
                else if (!q.lying)
                {
                    // A petal: the air stops it at once, then it sinks, slipping from side to side.
                    float held = Mathf.Exp(-3.4f * d);
                    q.vel = new Vector3(q.vel.x * held, Mathf.Lerp(-0.75f, q.vel.y, Mathf.Exp(-3.0f * d)), q.vel.z * held);
                    float slip = Mathf.Sin(q.age * 5.2f + q.phase) * 0.55f;
                    q.pos += (q.vel + new Vector3(Mathf.Cos(q.phase), 0f, Mathf.Sin(q.phase)) * slip) * d;
                    if (q.pos.y < q.floor + 0.012f && OnBoard(q.pos))
                    {
                        q.pos.y = q.floor + 0.012f;
                        q.lying = true;
                        q.rot = Quaternion.Euler(Random.Range(-96f, -84f), q.rot.eulerAngles.y, 0f);
                    }
                }
                if (!q.lying) q.rot = Quaternion.AngleAxis(q.spin * Mathf.Clamp(q.vel.magnitude * 0.6f, 0.35f, 1.6f) * d, q.axis) * q.rot;
                petals[i] = q;
                float size = q.size * Mathf.Min(1f, q.age / 0.07f + 0.2f) * Mathf.Clamp01((q.life - q.age) / 0.22f);
                var tint = q.gold && gold ? new Color(q.shade, 2f * q.shade, q.shade, 1f) : new Color(q.shade, q.shade, q.shade, 1f);
                AddPetal(bufV, bufN, bufUv, bufC, bufT, q.pos - q.rot * Vector3.up * size * 0.5f, q.rot * Vector3.up, q.rot * Vector3.right, q.rot * Vector3.forward,
                    size, size * 0.86f, 0.26f, 0.14f, tint, 3, 3);
                bounds.Encapsulate(q.pos);
            }
            bounds.Expand(0.3f);
            Fill(mesh, bounds);
        }

        // ---------------------------------------------------------------- the chain, each frame

        /// <summary>Called each frame while a queen's 장미 사슬검 runs, on every screen (ThirdPieceMarks).</summary>
        void QueenChainMarks(SwordFightSkills s)
        {
            if (s.Pawn == null || !RoseReady()) return;
            kit.Keep(s, RoseKeys[ThirdUse(s)], () => MakeRoseChain(s));   // (SwordFightSkillFx.KingDecree.cs)
        }

        static readonly string[] RoseKeys = { "queen chain 0", "queen chain 1", "queen chain 2", "queen chain 3" };

        /// <summary>How far round the drawn coils lie from the middle of a piece (m).</summary>
        static float Girth(RagdollPawn p)
        {
            float most = 0f;
            foreach (int i in new[] { (int)BodyId.Hips, (int)BodyId.Chest })
                foreach (var c in p.bodies[i].GetComponents<Collider>())
                    if (c.enabled) most = Mathf.Max(most, (c.bounds.extents.x + c.bounds.extents.z) * 0.5f);
            return Mathf.Clamp(most + 0.05f, 0.2f, 0.42f);
        }

        Kit.Fx MakeRoseChain(SwordFightSkills s)
        {
            const float Whip = 2.3f;         // the coils it throws round by itself; the rest are wound on as the piece turns
            const int Roses = 5;
            var T = SwordFightSkills.Third;
            var links = new RosePart(kit, matChain, null, "Rose chain (links)", false, true);
            var glow = new RosePart(kit, matGlow, null, "Rose chain (light)");
            var leaves = new RosePart(kit, matPetal, null, "Rose chain (petals)");
            var inner = new RosePart(kit, matAura, meshAura, "Rose chain (air)");
            var outer = new RosePart(kit, matAura, meshAura, "Rose chain (outer air)");
            var bloom = new RosePart[Roses];
            for (int i = 0; i < Roses; i++) bloom[i] = new RosePart(kit, matPetal, meshRose, "Rose chain (rose)");
            var lampGo = new GameObject("Rose chain (lamp)");
            lampGo.transform.SetParent(kit.root, false);
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            lamp.range = 3f;
            lamp.intensity = 0f;

            var petals = new List<RosePetal>(120);
            var way = new ChainWay();
            var free = new ChainWay();       // while it is drawn back in: how it lay as it was let go
            RagdollPawn held = null;
            float girth = 0.3f, bound = -1f, away = -1f, awayFor = 0.2f, shed = 0f, mist = 0f, air = 0f, lampOn = 0f;
            bool missed = false, over = false;
            Vector3 hand = s.Pawn.bodies[(int)BodyId.HandR].position, middle = hand, ahead = Kit.FlatDir(s.ThirdDir, Vector3.forward);
            float floor = Kit.FloorUnder(s.Pawn.Hips.position, 1.2f).y;
            SkillDust.Tint(Color.Lerp(Rose.light, Rose.main, 0.5f), Color.Lerp(Rose.main, Rose.deep, 0.35f), out Color hazeLit, out Color hazeShade, 0.92f);
            hazeLit = SideTint(hazeLit);
            hazeShade = SideTint(hazeShade);

            void Haze(Vector3 at, Vector3 vel, float size, float life, float density)
            {
                if (jetDust != null) jetDust.Emit(at, vel, size, life, hazeLit, hazeShade, 1.5f, 0.35f, density, floor, 3f);
            }

            bool foe = DarkFor(s.Pawn);   // (a foe's has no gold leaf: all red)
            var fx = new Kit.Fx();
            fx.step = (x, d) =>
            {
                bool on = kit.Held(x) && s != null && s.Pawn != null && s.ThirdStage != SfThird.None && !over;
                if (!on) over = true;
                var f = s != null ? s.Fighter : null;
                if (f != null && f.SwordBody != null) hand = f.BladeTip;
                bool flying = on && s.ThirdStage == SfThird.Active && s.ThirdDetail != SwordFightSkills.ThirdPullText;
                bool winding = on && s.ThirdStage == SfThird.Active && s.ThirdDetail == SwordFightSkills.ThirdPullText && s.ThirdTarget != null;
                if (on) ahead = Kit.FlatDir(s.ThirdDir, ahead);

                // ---------------- the way it lies
                float length = 0f, wound = 0f, time = 0f, turned = 0f, coils = 0f;
                if (flying)
                {
                    // Out along her aim by the clock (the same on every screen), no further than the host's tip.
                    Vector3 feet = s.Pawn.Hips.position;
                    float gone = Mathf.Clamp01(s.ThirdTime / Mathf.Max(0.05f, T.queenChainTime));
                    Vector3 tip = s.ThirdAt - feet;
                    tip.y = 0f;
                    float reach = Mathf.Max(0.3f, Mathf.Min(T.queenChain * gone, tip.magnitude + 1.5f));
                    Vector3 end = new Vector3(feet.x, Mathf.Lerp(hand.y, feet.y + 0.12f, gone), feet.z) + ahead * reach;
                    way.Clear();
                    Strand(way, hand, end, 0.20f * (1f - 0.55f * gone), s.ThirdTime * 34f, 0f);
                    length = way.Length;
                    middle = end;
                }
                else if (winding)
                {
                    if (held != s.ThirdTarget)
                    {
                        held = s.ThirdTarget;
                        girth = Girth(held);
                        bound = x.age;
                    }
                    time = s.ThirdTime;
                    wound = s.ChainWound;
                    turned = T.queenTurns * wound * wound * (3f - 2f * wound);
                    // The end of it flies round by itself first, wide; then the turning piece winds on what is left.
                    float whip = Kit.EaseOut(time / (T.queenBind * 0.75f));
                    coils = Whip * whip + turned;
                    way.Clear();
                    Vector3 hips = held.Hips.position, chest = held.bodies[(int)BodyId.Chest].position;
                    Vector3 spine = chest - hips;
                    float tall = Mathf.Max(0.12f, spine.magnitude);
                    spine = spine.sqrMagnitude > 1e-6f && spine.y > 0f ? spine.normalized : Vector3.up;
                    middle = hips + spine * tall * 0.5f;
                    var tip = Quaternion.FromToRotation(Vector3.up, spine);
                    // It comes to the piece on its left as she sees it, and goes round clockwise, as the piece turns.
                    float enter = Mathf.Atan2(-ahead.z, ahead.x);
                    Vector3 Coil(float turn, out Vector3 outward)
                    {
                        float a = enter + turn * Mathf.PI * 2f, back = coils - turn;
                        // Its last stretch flies wide till it is all round; every coil closes in, and once more with a jerk.
                        float wide = 0.85f * (1f - whip) * Mathf.Exp(-back * 1.6f) + 0.10f * Mathf.Exp(-Mathf.Abs(time - T.queenBind) / 0.05f) * (time < T.queenBind ? 1f : -0.5f);
                        outward = tip * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                        float h = Mathf.Lerp(tall + 0.10f, -0.10f, turn / (Whip + T.queenTurns));
                        return hips + spine * (h + 0.012f * Mathf.Sin(a * 3f)) + outward * (girth * (1f + wide));
                    }
                    Vector3 on0 = Coil(0f, out _);
                    float shake = 0.03f + 0.10f * Mathf.Exp(-time / 0.08f);
                    Strand(way, hand, on0, shake, x.age * 60f, 0f);
                    int many = Mathf.CeilToInt(coils * 20f);
                    for (int i = 1; i <= many; i++)
                    {
                        Vector3 p = Coil(coils * i / many, out var outward);
                        way.Add(p, outward);
                    }
                    length = way.Length;
                    // The roses open on the coils, going round with the piece.
                    for (int i = 0; i < Roses; i++)
                    {
                        // Two thirds of a turn from one to the next (the angle leaves grow at), so some look out on every side.
                        float turn = coils - 0.25f - i * 0.64f;
                        float open = Kit.EaseOutBack((time - 0.16f - 0.055f * i) / 0.17f);
                        bool there = turn > 0.05f && time > 0.16f + 0.055f * i;
                        if (there)
                        {
                            Vector3 p = Coil(turn, out var outward);
                            bloom[i].t.SetPositionAndRotation(p + outward * 0.012f, Quaternion.LookRotation(outward, spine) * Quaternion.Euler(0f, 0f, i * 73f + 50f * (1f - open)));
                            bloom[i].t.localScale = Vector3.one * ((0.27f + 0.05f * ((i * 7) % 3)) * open);
                        }
                        bloom[i].Show(there ? 1f : 0f, 0.16f, x.age);
                    }
                }

                // ---------------- let go: caught and brought in, missed, or called off
                if (!flying && !winding && away < 0f && way.p.Count > 1)
                {
                    away = x.age;
                    missed = bound < 0f;
                    awayFor = missed ? 0.36f : 0.22f;
                    foreach (var p in way.p) free.Add(p, Vector3.up);
                    if (!missed) RoseBurst(petals, bloom, middle, floor, Haze);
                    foreach (var b in bloom) b.Show(0f, 0f, 0f);
                    if (missed) for (int i = 0; i < 10; i++) petals.Add(NewPetal(Vector3.Lerp(hand, middle, Random.value), Random.insideUnitSphere * 1.2f, Random.Range(0.9f, 1.5f), floor));
                }
                float slack = away < 0f ? 0f : Mathf.Clamp01((x.age - away) / awayFor);
                if (away >= 0f)
                {
                    way.Clear();
                    if (slack < 1f)
                    {
                        // It runs back into the sword; a miss first drops to the floor.
                        float drop = missed ? Mathf.Clamp01((x.age - away) / 0.16f) : 0f;
                        Vector3 move = hand - free.p[0];
                        for (int i = 0; i < free.p.Count; i++)
                        {
                            float k = free.at[i] / Mathf.Max(0.01f, free.Length);
                            Vector3 p = free.p[i] + move * (1f - k);
                            if (missed) p.y = Mathf.Lerp(p.y, floor + 0.03f, drop * drop * Mathf.Clamp01(k * 4f));
                            way.Add(p, Vector3.up);
                        }
                        length = way.Length * (1f - slack * slack);
                    }
                }

                bool shown = length > LinkPitch && way.p.Count > 1;
                if (shown)
                {
                    LayLinks(links.own, way, length, LinkSwell);
                    LayGlow(glow.own, way, length, winding ? 0.085f : 0.11f);
                }
                links.Show(shown ? 1f : 0f, 0f, 0f);
                glow.Show(shown ? (1f - slack) * Mathf.Lerp(0.6f, 1f, GameSettings.FlashScale) : 0f, 0f, x.age);

                // ---------------- the rose air round the piece, and the petals
                float wantAir = winding ? Mathf.Clamp01(time / (T.queenBind * 0.8f)) : 0f;
                air = Mathf.MoveTowards(air, wantAir, d / (wantAir > air ? 0.12f : 0.35f));
                if (held != null && winding) middle = Vector3.Lerp(held.Hips.position, held.bodies[(int)BodyId.Chest].position, 0.5f);
                Vector3 foot = new Vector3(middle.x, middle.y - 0.52f, middle.z);
                inner.t.SetPositionAndRotation(foot, Quaternion.Euler(0f, x.age * 260f, 0f));
                inner.t.localScale = new Vector3(girth * 1.35f, 1.25f, girth * 1.35f);
                outer.t.SetPositionAndRotation(foot, Quaternion.Euler(0f, 120f + x.age * 150f, 0f));
                outer.t.localScale = new Vector3(girth * 2.0f, 1.05f, girth * 2.0f);
                inner.Show(air, 0.25f, x.age);
                outer.Show(air * 0.75f, 0.1f, x.age * 0.8f + 5f);

                if (on && s.ThirdStage == SfThird.Windup)
                {
                    // Drawn back: petals off the blade, more and more.
                    shed += d * 34f;
                    while (shed > 1f && f != null && f.SwordBody != null)
                    {
                        shed -= 1f;
                        petals.Add(NewPetal(Vector3.Lerp(f.BladeRoot, f.BladeTip, Random.value), Random.insideUnitSphere * 0.9f + Vector3.up * 0.3f, Random.Range(0.5f, 0.9f), floor));
                    }
                }
                if (flying)
                {
                    shed += d * 70f;
                    while (shed > 1f)
                    {
                        shed -= 1f;
                        petals.Add(NewPetal(Vector3.Lerp(hand, middle, Mathf.Sqrt(Random.value)), ahead * Random.Range(0.5f, 3f) + Random.insideUnitSphere * 1.1f, Random.Range(0.7f, 1.3f), floor));
                    }
                    mist += d * 26f;
                    while (mist > 1f) { mist -= 1f; Haze(Vector3.Lerp(hand, middle, Random.Range(0.55f, 1f)), ahead * 1.2f + Random.insideUnitSphere * 0.4f, 0.10f, 0.55f, 0.30f); }
                }
                if (winding)
                {
                    int going = 0;
                    foreach (var q in petals) if (q.round) going++;
                    if (going < 34 && time < T.queenBind + T.queenPull * 0.5f)
                    {
                        shed += d * 120f;
                        while (shed > 1f && going < 34)
                        {
                            shed -= 1f;
                            going++;
                            var q = NewPetal(middle, Vector3.zero, 3f, floor);
                            q.round = true;
                            q.size *= 1.4f;   // read from behind her, five metres off
                            q.a = Random.Range(0f, 6.283f);
                            q.r = girth * Random.Range(1.45f, 2.6f);
                            q.h = Random.Range(-0.45f, 0.35f);
                            q.speed = Random.Range(9f, 15f) * girth * 2f / q.r;
                            q.rise = Random.Range(0.1f, 0.7f);
                            q.pos = middle + new Vector3(Mathf.Sin(q.a) * q.r, q.h, Mathf.Cos(q.a) * q.r);
                            petals.Add(q);
                        }
                    }
                    mist += d * 30f;
                    while (mist > 1f)
                    {
                        mist -= 1f;
                        float a = Random.Range(0f, 6.283f);
                        var out0 = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                        // Off the coils and round with them, then let go into the air behind.
                        Haze(middle + out0 * girth * 1.1f + Vector3.up * Random.Range(-0.35f, 0.3f), new Vector3(out0.z, 0.25f, -out0.x) * 1.5f + out0 * 0.5f, 0.13f, 0.7f, 0.28f);
                    }
                }
                StepPetals(petals, leaves.own, d, middle, !foe);
                leaves.Show(petals.Count > 0 ? 1f : 0f, 0.14f, x.age);

                // ---------------- its light
                float want = winding ? 1.2f + 0.25f * Mathf.Sin(x.age * 30f) : flying ? 0.9f : 0f;
                lampOn = Mathf.MoveTowards(lampOn, want, d * (want > lampOn ? 16f : 5f));
                lamp.color = RoseLamp;
                lamp.transform.position = winding ? middle + (hand - middle).normalized * (girth + 0.25f) + Vector3.up * 0.15f : middle + Vector3.up * 0.1f;
                lamp.intensity = lampOn * GameSettings.FlashScale;
                return !over || petals.Count > 0 || slack < 1f && away >= 0f || air > 0.01f;
            };
            fx.end = () =>
            {
                links.Destroy(); glow.Destroy(); leaves.Destroy(); inner.Destroy(); outer.Destroy();
                foreach (var b in bloom) b.Destroy();
                if (lampGo != null) Destroy(lampGo);
            };
            return fx;
        }

        /// <summary>A free length of it from one point to another: a snake that runs down it, stilled at both ends.</summary>
        static void Strand(ChainWay way, Vector3 from, Vector3 to, float swing, float beat, float sag)
        {
            Vector3 along = to - from;
            float len = along.magnitude;
            Vector3 side = Vector3.Cross(Vector3.up, along);
            side = side.sqrMagnitude > 1e-8f ? side.normalized : Vector3.right;
            Vector3 up = len > 1e-4f ? Vector3.Cross(along / len, side) : Vector3.up;
            int many = Mathf.Clamp(Mathf.CeilToInt(len / 0.09f), 6, 90);
            for (int i = 0; i <= many; i++)
            {
                float k = i / (float)many, still = Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.8f));
                float a = k * len * 3.4f - beat;
                way.Add(from + along * k + (side * Mathf.Sin(a) + up * (0.6f * Mathf.Cos(a * 0.8f + 1f))) * (swing * still) - Vector3.up * (sag * still), up);
            }
        }

        /// <summary>The coils let go before her: each rose comes apart, what went round flies on, the rose air is pushed out.</summary>
        void RoseBurst(List<RosePetal> petals, RosePart[] bloom, Vector3 middle, float floor, System.Action<Vector3, Vector3, float, float, float> haze)
        {
            for (int i = 0; i < petals.Count; i++)
            {
                var q = petals[i];
                if (!q.round) continue;
                q.round = false;
                q.vel = Vector3.ClampMagnitude(q.vel, 3.6f) + (q.pos - middle).normalized * 1.4f + Vector3.up * Random.Range(0.4f, 1.6f);
                q.life = q.age + Random.Range(1.1f, 2.1f);
                petals[i] = q;
            }
            foreach (var b in bloom)
            {
                Vector3 at = b.t.position;
                if ((at - middle).sqrMagnitude > 1f) continue;   // it never opened
                for (int i = 0; i < 8; i++)
                {
                    Vector3 way = ((at - middle).normalized + Random.insideUnitSphere * 0.7f).normalized;
                    petals.Add(NewPetal(at, way * Random.Range(1.8f, 4.4f) + Vector3.up * Random.Range(0.4f, 1.8f), Random.Range(1.1f, 2.1f), floor));
                }
            }
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f + Random.Range(-0.2f, 0.2f);
                var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                haze(middle + way * 0.25f + Vector3.up * Random.Range(-0.4f, 0.1f), way * Random.Range(1.6f, 3f) + Vector3.up * 0.3f, 0.15f, 0.7f, 0.24f);
            }
        }

        // ---------------------------------------------------------------- the moments (DrawFx)

        void QueenChainThrowFx(SfFxEvent e)
        {
            var queen = e.by.Pawn;
            if (queen == null) return;
            BladeBlur(e.by.Fighter, 0.14f, 0.9f);
            Punch(queen, null, 2.5f, 8);
            Vector3 way = Kit.FlatDir(e.dir, Vector3.forward);
            Air.Kick(queen.bodies[(int)BodyId.Chest].position + way * 0.6f, way, 1.2f, null, 0.03f, 1.5f, 1.2f);
        }

        /// <summary>It has reached someone: the first coil bites.</summary>
        void QueenChainCatchFx(SfFxEvent e)
        {
            if (e.by.Pawn == null || e.target == null) return;
            HitStop(3, e.by.Pawn, e.target);
            Shake(e.by.Pawn, e.target, 0.12f, 9);
            Punch(e.by.Pawn, e.target, 3f, 10);
            LensShock(e.by.Pawn, e.target, 0.3f, 0.16f);
            SparkLight(e.at, 1.9f, 0.16f, 3f, RoseLamp);
        }

        /// <summary>Brought before her and let go: it goes down.</summary>
        void QueenChainHitFx(SfFxEvent e)
        {
            if (e.by.Pawn == null || e.target == null) return;
            HitStop(3, e.by.Pawn, e.target);
            Shake(e.by.Pawn, e.target, 0.13f, 9);
            Punch(e.by.Pawn, e.target, 3f, 10);
            SparkLight(e.target.bodies[(int)BodyId.Chest].position, 1.9f, 0.22f, 3.4f, RoseLamp);
            Vector3 floor = Kit.FloorUnder(e.target.Hips.position, 1.5f);
            if (OnBoard(floor)) DustSpread(floor, 7, 0.5f, 0.2f, FloorWood(floor));
        }
    }
}
